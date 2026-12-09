using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls.Primitives;
using BlindPhone.App;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Services;
using BlindPhone.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Verifica la finestra dell'aggiornamento diventata non modale.
/// </summary>
/// <remarks>
/// <para>
/// <b>Da dove viene.</b> Decisione D5 di docs/ANALISI-FINESTRE-E-FOCUS.md, nella versione
/// piena. Da modale e fuori dalla barra delle applicazioni, ALT+TAB la lasciava per un
/// altro programma. Adesso si apre come la rubrica: una sola, in ALT+TAB, senza bloccare
/// la postazione.
/// </para>
/// <para>
/// <b>Che cosa provano queste prove.</b> I casi che da modale non esistevano: i pulsanti
/// che chiudevano con <c>DialogResult</c>, le due strade che la aprono con argomenti
/// diversi, la proposta automatica che non deve riportarla avanti a chi lavora, e
/// l'installazione che chiude BlindPhone mentre, nel frattempo, l'operatore ha risposto
/// a una chiamata dalla postazione.
/// </para>
/// <para>
/// La finestra si costruisce davvero, in un thread STA, ma non si mostra: nessuna
/// finestra compare sullo schermo e niente passa allo screen reader.
/// </para>
/// </remarks>
public sealed class AggiornamentiNonModaliTests : IDisposable
{
    private static readonly Version Installata = new(1, 0, 24);

    private readonly string _cartella = Path.Combine(
        Path.GetTempPath(), "BlindPhone.Test", $"aggiornamento-non-modale-{Guid.NewGuid():N}");

    public AggiornamentiNonModaliTests() => Directory.CreateDirectory(_cartella);

    public void Dispose()
    {
        if (Directory.Exists(_cartella)) Directory.Delete(_cartella, recursive: true);
    }

    private static string Sorgente(string file)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidato = Path.Combine(directory.FullName, "src", "BlindPhone.App", file);
            if (File.Exists(candidato)) return File.ReadAllText(candidato);

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Sorgente {file} non trovato");
    }

    /// <summary>Il corpo di un metodo, dalla firma alla graffa che lo chiude.</summary>
    private static string Corpo(string file, string firma)
    {
        var codice = Sorgente(file);

        var inizio = codice.IndexOf(firma, StringComparison.Ordinal);
        Assert.True(inizio >= 0, $"{firma} non esiste piu' in {file}");

        var fine = Regex.Match(codice[inizio..], @"\r?\n    \}\r?\n");
        Assert.True(fine.Success, $"La fine di {firma} non e' piu' riconoscibile");

        return codice.Substring(inizio, fine.Index + fine.Length);
    }

    /// <summary>Esegue un'azione in un thread STA, come vogliono le finestre WPF.</summary>
    private static void InSta(Action azione)
    {
        Exception? errore = null;

        var thread = new Thread(() =>
        {
            try { azione(); }
            catch (Exception ex) { errore = ex; }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (errore is not null) throw new InvalidOperationException("Errore nel thread STA", errore);
    }

    /// <summary>
    /// Costruisce la finestra senza mostrarla, sulla cartella di scaricamento della prova.
    /// </summary>
    /// <remarks>
    /// L'indirizzo del server non si raggiunge mai: le prove non premono niente che
    /// scarichi.
    /// </remarks>
    private UpdateWindow Finestra(Annunci annunci, Func<bool>? lineaOccupata = null)
    {
        var servizio = new UpdateService(
            new UpdateSettings { ServerUrl = "https://aggiornamenti.invalid/blindphone/" },
            password: string.Empty,
            Installata,
            architecture: "x64",
            downloadDirectory: _cartella);

        var trovato = new AvailableUpdate(
            new Version(1, 0, 25), "BlindPhone-1.0.25-x64.msi", UpdateCatalog.NotesFileNameFor("BlindPhone-1.0.25-x64.msi"));

        return new UpdateWindow(
            servizio,
            new UpdateCheckResult(trovato, new UpdateNotes(["Una novita'"])),
            UpdateCatalog.Describe(Installata),
            new BackgroundUpdateDownloader(annunci, NullLogger<BackgroundUpdateDownloader>.Instance),
            annunci,
            NullLogger<UpdateWindow>.Instance,
            lineaOccupata);
    }

    /// <summary>Deposita un pacchetto come lo lascia lo scaricamento: pacchetto, firma e novità.</summary>
    private string DepositaPacchetto()
    {
        var percorso = Path.Combine(_cartella, "BlindPhone-1.0.25-x64.msi");

        File.WriteAllBytes(percorso, new byte[1024]);
        File.WriteAllBytes(percorso + ".sig", new byte[72]);
        File.WriteAllText(Path.Combine(_cartella, UpdateCatalog.NotesFileNameFor("BlindPhone-1.0.25-x64.msi")), "- Una novita'\n");

        return percorso;
    }

    // -----------------------------------------------------------------------
    // Chiusura
    // -----------------------------------------------------------------------

    [Fact]
    public void LaFinestraSiChiudeConCloseENonConDialogResult()
    {
        Assert.DoesNotMatch(@"(?<![\w.])DialogResult\s*=(?!=)", Sorgente("UpdateWindow.xaml.cs"));
    }

    [Fact]
    public void AnnullaChiudeLaFinestraSenzaEccezioni()
    {
        // Da non modale la finestra non e' aperta con ShowDialog, e DialogResult
        // solleverebbe InvalidOperationException proprio premendo Annulla. Qui la
        // finestra non e' nemmeno mostrata: e' il caso in cui DialogResult rifiuta
        // sempre, e Close chiude.
        var chiusa = false;

        InSta(() =>
        {
            var finestra = Finestra(new Annunci());
            finestra.Closed += (_, _) => chiusa = true;

            finestra.CancelButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        });

        Assert.True(chiusa);
    }

    [Fact]
    public void ConLaLineaOccupataLInstallazioneNonChiudeBlindPhone()
    {
        // La finestra non e' modale: mentre il pacchetto si scarica, o mentre la
        // domanda del riavvio aspetta, l'operatore puo' rispondere dalla postazione.
        // L'installazione chiude BlindPhone e farebbe cadere la chiamata: non parte, il
        // pacchetto resta, e lo si dice.
        var pacchetto = DepositaPacchetto();
        var annunci = new Annunci();
        var chiusa = false;
        string? stato = null;
        var pulsanteAttivo = false;

        InSta(() =>
        {
            var finestra = Finestra(annunci, lineaOccupata: () => true);
            finestra.Closed += (_, _) => chiusa = true;

            // Il pacchetto e' gia' scaricato: la finestra fa la domanda del riavvio, e
            // il pulsante installa senza scaricare niente.
            finestra.InstallNowButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

            stato = finestra.ProgressText.Text;
            pulsanteAttivo = finestra.InstallNowButton.IsEnabled;
        });

        Assert.False(chiusa);
        Assert.Contains("chiamata in corso", stato, StringComparison.Ordinal);
        Assert.Contains(annunci.History, a => a.Text.Contains("chiamata in corso", StringComparison.Ordinal));
        Assert.DoesNotContain(annunci.History, a => a.Text.Contains("non riuscito", StringComparison.Ordinal));

        // Il pacchetto non e' stato toccato: ne' installato ne' scartato.
        Assert.True(File.Exists(pacchetto));

        // E a fine chiamata si preme di nuovo, senza riaprire la finestra.
        Assert.True(pulsanteAttivo);
    }

    // -----------------------------------------------------------------------
    // Apertura
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData("MainWindow.xaml.cs")]
    [InlineData("SettingsWindow.xaml.cs")]
    public void LaFinestraSiApreSoltantoDalRegistroDelleFinestre(string file)
    {
        // Le due strade costruiscono la finestra con argomenti diversi - la postazione
        // con il server salvato, le impostazioni con quello scritto nella scheda - ma
        // passano dallo stesso registro: se e' gia' aperta si riporta avanti quella,
        // che puo' star scaricando il pacchetto.
        var codice = Sorgente(file);
        var costruzioni = Regex.Matches(codice, @"new UpdateWindow\(");

        Assert.NotEmpty(costruzioni);

        foreach (Match costruzione in costruzioni)
        {
            var prima = codice[Math.Max(0, costruzione.Index - 120)..costruzione.Index];
            Assert.Contains("FinestreNonModali.MostraOAttiva(", prima, StringComparison.Ordinal);
        }

        // Il posto in ALT+TAB lo dichiara la finestra, sempre: non dipende piu' dal fatto
        // che la principale sia visibile.
        Assert.DoesNotContain("ShowInTaskbar = !IsVisible", codice, StringComparison.Ordinal);
    }

    [Fact]
    public void LaPropostaAutomaticaNonRiportaAvantiLaFinestraGiaAperta()
    {
        // Chi l'ha lasciata per tornare alla postazione l'ha gia' sentita: riportargliela
        // davanti mentre lavora interromperebbe lo screen reader per una notizia che ha
        // gia'. La riportano avanti solo i gesti con cui la si chiede.
        Assert.Contains(
            "FinestreNonModali.Aperta<UpdateWindow>() is not null",
            Corpo("MainWindow.xaml.cs", "private void ProposeUpdateWindow("),
            StringComparison.Ordinal);

        foreach (var firma in new[] { "private void ProposeUpdateWhenStationIsFree(", "private System.Windows.Threading.DispatcherTimer CreateUpdatePromptTimer(" })
        {
            var corpo = Corpo("MainWindow.xaml.cs", firma);

            Assert.Contains("ProposeUpdateWindow();", corpo, StringComparison.Ordinal);
            Assert.DoesNotContain("ShowUpdateWindow();", corpo, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void LeImpostazioniAperteRimandanoLaPropostaAutomatica()
    {
        // Da modali le teneva fuori IsThreadModal. Non lo sono piu', e chi le sta
        // compilando e' nel mezzo di un lavoro: la finestra che passa in primo piano gli
        // toglierebbe il campo da sotto le dita.
        Assert.Contains(
            "FinestreNonModali.Aperta<SettingsWindow>() is null",
            Corpo("MainWindow.xaml.cs", "private bool IsStationFreeForUpdate("),
            StringComparison.Ordinal);
    }

    [Fact]
    public void EntrambeLeStradeSannoSeLaLineaEOccupata()
    {
        // Senza, la finestra considera la linea libera: aperta da una delle due strade
        // installerebbe in mezzo a una chiamata.
        Assert.Contains("() => _calls.LiveCalls.Count > 0", Corpo("MainWindow.xaml.cs", "private void ShowUpdateWindow("), StringComparison.Ordinal);
        Assert.Contains("LiveCalls.Count > 0", Corpo("SettingsWindow.xaml.cs", "private async void OnCheckUpdatesClick("), StringComparison.Ordinal);
    }

    /// <summary>Raccoglie gli annunci invece di pronunciarli.</summary>
    private sealed class Annunci : IAnnouncer
    {
        private readonly List<Announcement> _detti = [];

        public IReadOnlyList<Announcement> History
        {
            get
            {
                lock (_detti) return [.. _detti];
            }
        }

        public void Announce(Announcement announcement)
        {
            lock (_detti) _detti.Add(announcement);
        }

        public void PlayEarcon(EarconKind earcon)
        {
        }

        public void Silence()
        {
        }

        public void RepeatLast()
        {
        }
    }
}
