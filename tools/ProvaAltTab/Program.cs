using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace ProvaAltTab;

/// <summary>
/// Apre una finestra principale e una seconda finestra nelle configurazioni usate da
/// BlindPhone, preme ALT+TAB due volte con SendInput e scrive quale finestra ha il
/// primo piano dopo ogni pressione.
/// </summary>
/// <remarks>
/// Ruba il primo piano per una ventina di secondi: lo screen reader annuncia le
/// finestre della prova. Alla fine lo restituisce alla finestra che lo aveva prima.
/// Se in qualunque momento il primo piano finisce fuori dalla prova, ALT+TAB non
/// viene premuto: la prova non deve mai spostare le finestre di altri programmi.
/// </remarks>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var esito = 0;

        app.Startup += async (_, _) =>
        {
            try
            {
                esito = await Prove.EseguiAsync(args);
            }
            catch (Exception ex)
            {
                Console.WriteLine("ERRORE: " + ex);
                esito = 2;
            }
            finally
            {
                app.Shutdown();
            }
        };

        app.Run();
        return esito;
    }
}

internal enum Caso
{
    /// <summary>Owner = principale, ShowInTaskbar, Show(): oggi Rubrica, Guida, Ultime chiamate.</summary>
    ProprietariaNonModale,

    /// <summary>Senza Owner, ShowInTaskbar, Show(): l'alternativa senza proprietaria.</summary>
    IndipendenteNonModale,

    /// <summary>Owner = principale, ShowInTaskbar, ShowDialog(): oggi Impostazioni.</summary>
    ProprietariaModale,

    /// <summary>Owner = principale, senza ShowInTaskbar, ShowDialog(): oggi Aggiornamenti.</summary>
    ModaleFuoriBarra,

    /// <summary>ShowDialog() su un secondo thread STA con il suo dispatcher: l'idea dei thread separati.</summary>
    ModaleSuAltroThread,

    /// <summary>Come il precedente, ma senza proprietaria: separa l'effetto del thread da quello della proprietaria.</summary>
    ModaleSuAltroThreadSenzaProprietaria,

    /// <summary>Come ProprietariaNonModale, ma si parte dalla principale riattivata.</summary>
    ProprietariaNonModaleDallaPrincipale,

    /// <summary>Come ProprietariaNonModale, con WS_EX_APPWINDOW forzato anche sulla principale.</summary>
    ProprietariaNonModaleConAppWindowSullaPrincipale,
}

internal static class Prove
{
    public static async Task<int> EseguiAsync(string[] args)
    {
        // --altf6: al posto di ALT+TAB si preme ALT+F6, il passaggio fra le finestre
        // dello stesso programma.
        if (args.Contains("--altf6", StringComparer.OrdinalIgnoreCase)) Win32.UsaAltF6();
        var nomi = args.Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToArray();

        var casi = nomi.Length == 0
            ? Enum.GetValues<Caso>()
            : nomi.Select(a => Enum.Parse<Caso>(a, ignoreCase: true)).ToArray();

        var originale = Win32.GetForegroundWindow();
        var righe = new List<string>();

        foreach (var caso in casi)
        {
            string riga;

            try
            {
                riga = await ProvaAsync(caso);
            }
            catch (Exception ex)
            {
                riga = "eccezione: " + ex.GetType().Name + ": " + ex.Message;
            }

            righe.Add($"{caso}: {riga}");
            Console.WriteLine($"{caso}: {riga}");
            await Attendi(600);
        }

        // Il primo piano torna a chi lo aveva prima della prova.
        if (originale != 0 && Win32.IsWindow(originale)) Win32.PrendiPrimoPiano(originale);

        Console.WriteLine();
        Console.WriteLine("Sistema: " + Environment.OSVersion.VersionString);
        return 0;
    }

    private static async Task<string> ProvaAsync(Caso caso)
    {
        var principale = NuovaFinestra("Prova principale", 120);
        principale.Show();
        var hPrincipale = Handle(principale);

        if (!Win32.PrendiPrimoPiano(hPrincipale))
        {
            principale.Close();
            return "primo piano negato alla prova: caso saltato";
        }

        await Attendi(400);

        Window seconda;
        string? notaOwner = null;

        switch (caso)
        {
            case Caso.ProprietariaNonModale:
            case Caso.ProprietariaNonModaleDallaPrincipale:
            case Caso.ProprietariaNonModaleConAppWindowSullaPrincipale:
                if (caso == Caso.ProprietariaNonModaleConAppWindowSullaPrincipale) Win32.ForzaAppWindow(hPrincipale);
                seconda = NuovaFinestra("Prova rubrica", 320);
                seconda.Owner = principale;
                seconda.ShowInTaskbar = true;
                seconda.Show();
                seconda.Activate();
                break;

            case Caso.IndipendenteNonModale:
                seconda = NuovaFinestra("Prova rubrica indipendente", 320);
                seconda.ShowInTaskbar = true;
                seconda.Show();
                seconda.Activate();
                break;

            case Caso.ProprietariaModale:
            case Caso.ModaleFuoriBarra:
                seconda = NuovaFinestra(
                    caso == Caso.ProprietariaModale ? "Prova impostazioni" : "Prova aggiornamenti", 320);
                seconda.Owner = principale;
                seconda.ShowInTaskbar = caso == Caso.ProprietariaModale;
                var modale = seconda;
                _ = principale.Dispatcher.BeginInvoke(() => modale.ShowDialog());
                break;

            case Caso.ModaleSuAltroThread:
            case Caso.ModaleSuAltroThreadSenzaProprietaria:
                var conProprietaria = caso == Caso.ModaleSuAltroThread;
                var pronta = new TaskCompletionSource<Window>(TaskCreationOptions.RunContinuationsAsynchronously);
                var thread = new Thread(() =>
                {
                    var w = NuovaFinestra("Prova impostazioni su altro thread", 320);
                    w.ShowInTaskbar = true;

                    if (!conProprietaria)
                    {
                        notaOwner = "senza proprietaria";
                    }
                    else try
                    {
                        w.Owner = principale;
                        notaOwner = "Owner WPF accettato";
                    }
                    catch (Exception ex)
                    {
                        notaOwner = $"Owner WPF rifiutato ({ex.GetType().Name}), proprietaria data con WindowInteropHelper";
                        new WindowInteropHelper(w).Owner = hPrincipale;
                    }

                    w.ContentRendered += (_, _) => pronta.TrySetResult(w);
                    w.ShowDialog();
                    Dispatcher.CurrentDispatcher.InvokeShutdown();
                });

                thread.SetApartmentState(ApartmentState.STA);
                thread.IsBackground = true;
                thread.Start();
                seconda = await pronta.Task;
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(caso));
        }

        await Attendi(800);

        if (caso == Caso.ProprietariaNonModaleDallaPrincipale)
        {
            principale.Activate();
            await Attendi(500);
        }

        var hSeconda = seconda.Dispatcher.Invoke(() => Handle(seconda));
        string Nome(nint h) => Win32.Nome(h, hPrincipale, hSeconda);

        var r = new StringBuilder();
        if (notaOwner is not null) r.Append(notaOwner).Append(" | ");

        r.Append($"dopo l'apertura: {Nome(Win32.GetForegroundWindow())}");
        r.Append($" | principale abilitata: {(Win32.IsWindowEnabled(hPrincipale) ? "si" : "NO")}");
        r.Append($" | ultimo popup attivo della principale: {Nome(Win32.GetLastActivePopup(hPrincipale))}");
        r.Append($" | stili: principale {Win32.Stili(hPrincipale)}, seconda {Win32.Stili(hSeconda)}");

        for (var i = 1; i <= 2; i++)
        {
            if (!Win32.DellaProva(Win32.GetForegroundWindow()))
            {
                r.Append($" | {Win32.NomeTasto} {i} NON inviato: il primo piano e' fuori dalla prova");
                break;
            }

            var elenco = await Win32.AltTabAsync(hPrincipale, hSeconda);
            await Attendi(1000);
            r.Append($" | {Win32.NomeTasto} {i} (elenco: {elenco}) -> {Nome(Win32.GetForegroundWindow())}");
        }

        // Il gesto di BlindPhone: Activate() sulla principale, come fa ShowWindow.
        principale.Activate();
        await Attendi(500);
        r.Append($" | Activate() sulla principale -> {Nome(Win32.GetForegroundWindow())}");

        seconda.Dispatcher.Invoke(seconda.Close);
        await Attendi(300);
        principale.Close();

        return r.ToString();
    }

    private static Window NuovaFinestra(string titolo, int sinistra) => new()
    {
        Title = titolo,
        Width = 420,
        Height = 220,
        Left = sinistra,
        Top = 160,
        WindowStartupLocation = WindowStartupLocation.Manual,
        Content = new TextBox { Text = titolo, Margin = new Thickness(16) },
    };

    private static nint Handle(Window w) => new WindowInteropHelper(w).Handle;

    private static Task Attendi(int ms) => Task.Delay(ms);
}

internal static class Win32
{
    private const byte VkMenu = 0x12;
    private static byte _tasto = 0x09;
    private static byte _scansione = 0x0F;
    private const uint KeyUp = 0x0002;

    public static string NomeTasto => _tasto == 0x75 ? "ALT+F6" : "ALT+TAB";

    public static void UsaAltF6()
    {
        _tasto = 0x75;
        _scansione = 0x40;
    }

    /// <summary>
    /// Preme ALT+TAB, legge con UI Automation l'elenco che il commutatore mostra mentre
    /// ALT e' ancora premuto, poi rilascia ALT, cioe' sceglie la voce evidenziata.
    /// </summary>
    /// <remarks>
    /// Dell'elenco si riportano solo le voci della prova: i titoli delle altre finestre
    /// aperte sul PC diventano «altro».
    /// </remarks>
    public static async Task<string> AltTabAsync(nint principale, nint seconda)
    {
        string elenco;

        keybd_event(VkMenu, 0x38, 0, 0);

        try
        {
            await Task.Delay(60);
            keybd_event(_tasto, _scansione, 0, 0);
            await Task.Delay(60);
            keybd_event(_tasto, _scansione, KeyUp, 0);
            await Task.Delay(700);
            elenco = await Task.Run(LeggiCommutatore);
        }
        finally
        {
            keybd_event(VkMenu, 0x38, KeyUp, 0);
        }

        return elenco;
    }

    private static string LeggiCommutatore()
    {
        try
        {
            var figli = System.Windows.Automation.AutomationElement.RootElement.FindAll(
                System.Windows.Automation.TreeScope.Children,
                System.Windows.Automation.Condition.TrueCondition);

            foreach (System.Windows.Automation.AutomationElement figlio in figli)
            {
                string classe;
                try { classe = figlio.Current.ClassName ?? ""; } catch { continue; }
                if (classe is not ("XamlExplorerHostIslandWindow" or "MultitaskingViewFrame" or "TaskSwitcherWnd")) continue;

                var voci = figlio.FindAll(
                    System.Windows.Automation.TreeScope.Descendants,
                    new System.Windows.Automation.PropertyCondition(
                        System.Windows.Automation.AutomationElement.ControlTypeProperty,
                        System.Windows.Automation.ControlType.ListItem));

                if (voci.Count == 0) continue;

                var nomi = new List<string>();
                var altre = 0;

                foreach (System.Windows.Automation.AutomationElement voce in voci)
                {
                    var nome = voce.Current.Name ?? "";
                    if (nome.Contains("Prova", StringComparison.Ordinal))
                    {
                        if (altre > 0) nomi.Add($"[{altre} altro]");
                        altre = 0;
                        nomi.Add($"«{nome}»");
                    }
                    else
                    {
                        altre++;
                    }
                }

                if (altre > 0) nomi.Add($"[{altre} altro]");
                return string.Join(", ", nomi);
            }

            return "commutatore non letto";
        }
        catch (Exception ex)
        {
            return "commutatore non letto: " + ex.GetType().Name;
        }
    }

    public static string Stili(nint h)
    {
        var ex = (long)GetWindowLongPtr(h, GwlExStyle);
        var parti = new List<string>();
        if ((ex & WsExAppWindow) != 0) parti.Add("APPWINDOW");
        if ((ex & WsExToolWindow) != 0) parti.Add("TOOLWINDOW");
        if (GetWindow(h, GwOwner) != 0) parti.Add("con proprietaria");
        return parti.Count == 0 ? "nessuno" : string.Join("+", parti);
    }

    public static void ForzaAppWindow(nint h)
    {
        var ex = (long)GetWindowLongPtr(h, GwlExStyle);
        SetWindowLongPtr(h, GwlExStyle, (nint)(ex | WsExAppWindow));
    }

    private const int GwlExStyle = -20;
    private const uint GwOwner = 4;
    private const long WsExAppWindow = 0x00040000;
    private const long WsExToolWindow = 0x00000080;

    [DllImport("user32.dll")] private static extern nint GetWindowLongPtr(nint hWnd, int index);
    [DllImport("user32.dll")] private static extern nint SetWindowLongPtr(nint hWnd, int index, nint value);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint hWnd, uint cmd);

    public static bool DellaProva(nint h)
    {
        if (h == 0) return false;
        GetWindowThreadProcessId(h, out var pid);
        return pid == (uint)Environment.ProcessId;
    }

    public static string Nome(nint h, nint principale, nint seconda)
    {
        if (h == 0) return "nessuna";
        if (h == principale) return "PRINCIPALE";
        if (h == seconda) return "SECONDA";
        if (!DellaProva(h)) return "fuori dalla prova";

        var testo = new StringBuilder(256);
        GetWindowText(h, testo, testo.Capacity);
        return $"altra finestra della prova ({testo})";
    }

    /// <summary>Stessa strada di ForegroundActivator in BlindPhone.</summary>
    public static bool PrendiPrimoPiano(nint h)
    {
        if (GetForegroundWindow() == h) return true;

        SetForegroundWindow(h);
        if (GetForegroundWindow() == h) return true;

        var davanti = GetForegroundWindow();
        if (davanti == 0 || IsHungAppWindow(davanti)) return false;

        var altrui = GetWindowThreadProcessId(davanti, out _);
        var nostro = GetCurrentThreadId();
        if (altrui == 0 || altrui == nostro) return false;
        if (!AttachThreadInput(altrui, nostro, true)) return false;

        try
        {
            BringWindowToTop(h);
            SetForegroundWindow(h);
        }
        finally
        {
            AttachThreadInput(altrui, nostro, false);
        }

        return GetForegroundWindow() == h;
    }

    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint hWnd);
    [DllImport("user32.dll")] public static extern bool IsWindow(nint hWnd);
    [DllImport("user32.dll")] public static extern bool IsWindowEnabled(nint hWnd);
    [DllImport("user32.dll")] public static extern nint GetLastActivePopup(nint hWnd);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(nint hWnd);
    [DllImport("user32.dll")] private static extern bool IsHungAppWindow(nint hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hWnd, out uint processId);
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint attachTo, uint attachFrom, bool attach);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint hWnd, StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, nuint extra);
}
