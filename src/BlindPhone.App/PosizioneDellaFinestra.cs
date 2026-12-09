using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace BlindPhone.App;

/// <summary>
/// Dove compare una finestra di lavoro senza proprietaria: al centro della finestra da cui
/// la si apre, e sempre dentro l'area di lavoro del suo schermo.
/// </summary>
/// <remarks>
/// <para>
/// <b>Perché serve.</b> Finché Rubrica, Guida, Ultime chiamate e Messaggi avevano come
/// proprietaria la finestra principale, la posizione la decideva WPF:
/// <c>WindowStartupLocation="CenterOwner"</c> le centrava sulla proprietaria. Tolta la
/// proprietaria (vedi <see cref="FinestreNonModali"/>) quella dichiarazione non ha più
/// effetto, e Windows le metterebbe dove capita, di solito in alto a sinistra dello schermo
/// principale anche con la postazione sull'altro monitor. Chi guarda lo schermo si aspetta
/// di trovarle davanti al punto in cui stava lavorando.
/// </para>
/// <para>
/// <b>Dentro l'area di lavoro, sempre.</b> La finestra di riferimento può stare a cavallo
/// del bordo dello schermo, o essere più piccola di quella che si apre: centrare e basta
/// porterebbe la barra del titolo fuori dallo schermo o sotto la barra delle applicazioni,
/// dove nessuno la ritrova con il mouse. Se la finestra non ci sta nemmeno di misura, si
/// rimpicciolisce fino all'area di lavoro.
/// </para>
/// <para>
/// <b>Le unità di misura.</b> Windows dà le coordinate in pixel del dispositivo, WPF le
/// vuole in unità indipendenti dalla risoluzione. La conversione usa la trasformazione
/// della finestra di riferimento, cioè la scala dello schermo su cui si trova. Oggi
/// BlindPhone non dichiara la consapevolezza del DPI per monitor, quindi WPF lavora con la
/// scala di sistema, uguale su tutti gli schermi, e la conversione è esatta su ognuno. Se
/// un giorno la dichiarasse, questo è uno dei punti da riprovare con due schermi a scale
/// diverse.
/// </para>
/// </remarks>
internal static class PosizioneDellaFinestra
{
    /// <summary>
    /// Fissa la posizione di una finestra non ancora mostrata.
    /// </summary>
    /// <param name="finestra">La finestra che sta per comparire.</param>
    /// <param name="riferimento">
    /// La finestra da cui la si apre. Se è visibile e non ridotta a icona, la nuova finestra
    /// le si centra sopra; altrimenti si centra sullo schermo su cui sta il riferimento, o
    /// su quello principale se non ce n'è uno.
    /// </param>
    public static void Centra(Window finestra, Window? riferimento)
    {
        // Senza misure dichiarate la grandezza si conosce solo dopo averla mostrata: il
        // centro dello schermo lo calcola WPF, che a quel punto la conosce.
        if (double.IsNaN(finestra.Width) || double.IsNaN(finestra.Height))
        {
            finestra.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            return;
        }

        var (area, davanti) = Misura(riferimento) ?? (SystemParameters.WorkArea, null);

        var posto = Calcola(
            area,
            davanti,
            new Size(finestra.Width, finestra.Height),
            new Size(finestra.MinWidth, finestra.MinHeight));

        finestra.WindowStartupLocation = WindowStartupLocation.Manual;
        finestra.Left = posto.Left;
        finestra.Top = posto.Top;

        // Si tocca la grandezza solo se non ci stava: una finestra che entra nello schermo
        // conserva quella scritta nel suo XAML.
        if (posto.Width < finestra.Width) finestra.Width = posto.Width;
        if (posto.Height < finestra.Height) finestra.Height = posto.Height;
    }

    /// <summary>
    /// Il posto di una finestra: centrata sul riferimento, o sull'area se non c'è, e
    /// spostata quanto basta per restare dentro l'area.
    /// </summary>
    /// <param name="area">Area di lavoro dello schermo, cioè senza la barra delle applicazioni.</param>
    /// <param name="riferimento">Rettangolo della finestra su cui centrarsi, se è sullo schermo.</param>
    /// <param name="dimensioni">Grandezza voluta della finestra.</param>
    /// <param name="minime">Grandezza sotto la quale la finestra non scende.</param>
    /// <returns>Posizione e grandezza, nelle stesse unità dell'area.</returns>
    /// <remarks>
    /// Funzione pura: le prove la esercitano con rettangoli inventati, senza schermi veri.
    /// </remarks>
    internal static Rect Calcola(Rect area, Rect? riferimento, Size dimensioni, Size minime = default)
    {
        var larghezza = Math.Max(minime.Width, Math.Min(dimensioni.Width, area.Width));
        var altezza = Math.Max(minime.Height, Math.Min(dimensioni.Height, area.Height));

        var centro = riferimento is { IsEmpty: false } davanti
            ? new Point(davanti.Left + davanti.Width / 2, davanti.Top + davanti.Height / 2)
            : new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);

        // Prima il bordo destro e quello in basso, poi il sinistro e quello in alto: se la
        // finestra non ci sta comunque, perché non scende sotto la sua grandezza minima,
        // vince l'angolo in alto a sinistra, dove ci sono il titolo e il pulsante di
        // chiusura.
        var sinistra = Math.Max(area.Left, Math.Min(centro.X - larghezza / 2, area.Right - larghezza));
        var alto = Math.Max(area.Top, Math.Min(centro.Y - altezza / 2, area.Bottom - altezza));

        return new Rect(sinistra, alto, larghezza, altezza);
    }

    /// <summary>
    /// L'area di lavoro dello schermo del riferimento e, se è sullo schermo, il suo
    /// rettangolo; tutto in unità di WPF.
    /// </summary>
    /// <returns><c>null</c> se il riferimento non c'è o non è mai stato mostrato.</returns>
    private static (Rect Area, Rect? Davanti)? Misura(Window? riferimento)
    {
        if (riferimento is null) return null;

        var handle = new WindowInteropHelper(riferimento).Handle;
        if (handle == nint.Zero) return null;

        if (PresentationSource.FromVisual(riferimento)?.CompositionTarget is not { } bersaglio) return null;

        // Anche ridotta a icona o nascosta la finestra ha uno schermo: per una ridotta a
        // icona Windows risponde con quello su cui stava prima.
        var schermo = MonitorFromWindow(handle, MonitorDefaultToNearest);
        var info = new InfoSchermo { Size = Marshal.SizeOf<InfoSchermo>() };

        if (schermo == nint.Zero || !GetMonitorInfo(schermo, ref info)) return null;

        var daPixel = bersaglio.TransformFromDevice;
        var area = InUnitaWpf(info.Lavoro, daPixel);

        // Nascosta nell'area di notifica o ridotta a icona non ha un posto sullo schermo
        // su cui centrarsi: conta solo lo schermo.
        var visibile = riferimento.IsVisible && riferimento.WindowState != WindowState.Minimized;

        Rect? davanti = visibile && GetWindowRect(handle, out var rettangolo)
            ? InUnitaWpf(rettangolo, daPixel)
            : null;

        return (area, davanti);
    }

    private static Rect InUnitaWpf(Rettangolo r, Matrix daPixel)
        => new(daPixel.Transform(new Point(r.Left, r.Top)), daPixel.Transform(new Point(r.Right, r.Bottom)));

    private const uint MonitorDefaultToNearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rettangolo
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct InfoSchermo
    {
        public int Size;
        public Rettangolo Schermo;
        public Rettangolo Lavoro;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint hwnd, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref InfoSchermo info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hwnd, out Rettangolo rect);
}
