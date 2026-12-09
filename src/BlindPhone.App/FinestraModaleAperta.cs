using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace BlindPhone.App;

/// <summary>
/// Trova la finestra modale aperta, cioè quella a cui arrivano i tasti mentre la
/// postazione è bloccata.
/// </summary>
/// <remarks>
/// <para>
/// <b>Perché serve.</b> <c>ShowDialog</c> di WPF disabilita tutte le finestre visibili
/// del thread, la principale compresa. Portare avanti la principale in quel momento —
/// con CONTROL+MAIUSC+B, o perché squilla il telefono — le dà comunque il primo piano:
/// misurato, <c>Activate</c> riesce anche su una finestra disabilitata. Lo screen reader
/// legge il nome della postazione, l'operatore preme F2 e il tasto non arriva a niente.
/// La finestra da portare avanti è la modale, ed è questa classe a dire qual è (vedi
/// docs/ANALISI-FINESTRE-E-FOCUS.md, §6 C).
/// </para>
/// <para>
/// <b>Come la si riconosce.</b> La modale attiva è l'unica finestra visibile del thread
/// che <c>ShowDialog</c> ha lasciato abilitata; con due dialoghi uno dentro l'altro —
/// le impostazioni e, sopra, la cattura di una combinazione — quello interno ha
/// disabilitato anche l'esterno. Prima si prendeva semplicemente l'ultima finestra
/// visibile, e con la rubrica o la guida aperte poteva essere quella sbagliata.
/// </para>
/// <para>
/// <b>Perché conta anche la proprietaria.</b> Una finestra aperta <i>dopo</i> il dialogo
/// non è stata disabilitata, ed è abilitata anche lei: succede con la rubrica aperta dal
/// suo tasto globale mentre le impostazioni sono aperte. I dialoghi modali di BlindPhone
/// hanno tutti una proprietaria — la principale, o la finestra da cui si aprono — mentre
/// le finestre di lavoro non ne hanno più (vedi <see cref="FinestreNonModali"/>). Fra le
/// candidate vince quindi l'ultima con la proprietaria, e solo se non ce n'è nessuna
/// l'ultima abilitata.
/// </para>
/// <para>
/// Restano modali, anche dopo che le impostazioni e gli aggiornamenti smetteranno di
/// esserlo: account SIP, segnalazione all'assistenza, sblocco delle impostazioni,
/// cattura e salvataggio dei tasti, certificato non verificato. I riquadri di
/// <c>MessageBox</c> non sono finestre WPF e qui non si vedono.
/// </para>
/// </remarks>
internal static class FinestraModaleAperta
{
    /// <summary>Una finestra fra cui scegliere, con quello che di lei conta per la scelta.</summary>
    /// <typeparam name="T">Tipo della finestra: <see cref="Window"/> nel programma, altro nelle prove.</typeparam>
    /// <param name="Finestra">La finestra.</param>
    /// <param name="Visibile">Se è sullo schermo.</param>
    /// <param name="Abilitata">Se accetta i tasti, secondo Windows.</param>
    /// <param name="HaProprietaria">Se ha una finestra proprietaria.</param>
    internal readonly record struct Candidata<T>(T Finestra, bool Visibile, bool Abilitata, bool HaProprietaria);

    /// <summary>
    /// Sceglie la finestra modale attiva fra quelle del thread, nell'ordine in cui sono
    /// state aperte.
    /// </summary>
    /// <typeparam name="T">Tipo della finestra.</typeparam>
    /// <param name="finestre">Le finestre, senza la principale.</param>
    /// <returns>La modale, oppure <c>null</c> se nessuna finestra è visibile e abilitata.</returns>
    /// <remarks>Funzione pura: le prove la esercitano senza finestre vere.</remarks>
    internal static T? Scegli<T>(IReadOnlyList<Candidata<T>> finestre)
        where T : class
    {
        T? abilitata = null;

        for (var i = finestre.Count - 1; i >= 0; i--)
        {
            var candidata = finestre[i];
            if (!candidata.Visibile || !candidata.Abilitata) continue;

            if (candidata.HaProprietaria) return candidata.Finestra;

            abilitata ??= candidata.Finestra;
        }

        return abilitata;
    }

    /// <summary>
    /// La finestra modale aperta, se ce n'è una.
    /// </summary>
    /// <param name="principale">
    /// La finestra principale, che non è mai la risposta. Chi non la conosce, come il
    /// giro delle finestre con ALT+F6, può ometterla: da disabilitata non sarebbe
    /// comunque scelta.
    /// </param>
    /// <returns><c>null</c> se nessuna finestra modale è aperta.</returns>
    /// <remarks>
    /// È l'unico punto in cui BlindPhone cerca la finestra modale: lo usano chi deve
    /// evitare di aprirne una seconda sopra la prima, chi deve riportare avanti la
    /// postazione e il giro delle finestre (<see cref="PassaggioFraLeFinestre"/>).
    /// </remarks>
    public static Window? Trova(Window? principale = null) => Trova(principale, FinestreDelProgramma());

    /// <summary>
    /// Come <see cref="Trova(Window)"/>, sulle finestre date invece che su quelle
    /// dell'applicazione: le prove non hanno un'applicazione WPF.
    /// </summary>
    /// <param name="principale">La finestra principale.</param>
    /// <param name="finestre">Le finestre del thread, nell'ordine in cui sono state aperte.</param>
    internal static Window? Trova(Window? principale, IEnumerable<Window> finestre)
    {
        if (!ComponentDispatcher.IsThreadModal) return null;

        var candidate = finestre
            .Where(w => !ReferenceEquals(w, principale))
            .Select(w => new Candidata<Window>(w, w.IsVisible, Abilitata(w), HaProprietaria(w)))
            .ToList();

        return Scegli(candidate);
    }

    /// <summary>
    /// La finestra modale che tiene bloccata la postazione: c'è solo se la principale è
    /// davvero disabilitata.
    /// </summary>
    /// <param name="principale">La finestra principale.</param>
    /// <returns>
    /// La modale da portare avanti al posto della principale, oppure <c>null</c> se i
    /// tasti arriverebbero alla principale.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <b>Non basta che una modale sia aperta.</b> <c>ShowDialog</c> disabilita solo le
    /// finestre visibili in quel momento. Se le impostazioni sono state aperte dal menu
    /// dell'area di notifica con la postazione riposta, la principale è rimasta abilitata:
    /// riaperta, accetta i tasti come sempre, e F2 risponde. Portare avanti la modale al
    /// suo posto toglierebbe all'operatore una postazione che funziona.
    /// </para>
    /// </remarks>
    public static Window? CheBloccaLaPostazione(Window principale)
        => CheBloccaLaPostazione(principale, FinestreDelProgramma());

    /// <summary>
    /// Come <see cref="CheBloccaLaPostazione(Window)"/>, sulle finestre date invece che su
    /// quelle dell'applicazione.
    /// </summary>
    /// <param name="principale">La finestra principale.</param>
    /// <param name="finestre">Le finestre del thread, nell'ordine in cui sono state aperte.</param>
    internal static Window? CheBloccaLaPostazione(Window principale, IEnumerable<Window> finestre)
    {
        // Mai mostrata non ha ancora una finestra di Windows: non c'e' niente da bloccare.
        var handle = new WindowInteropHelper(principale).Handle;
        if (handle == nint.Zero || IsWindowEnabled(handle)) return null;

        return Trova(principale, finestre);
    }

    /// <summary>Le finestre dell'applicazione, nell'ordine in cui sono state create.</summary>
    private static IEnumerable<Window> FinestreDelProgramma()
        => Application.Current?.Windows.OfType<Window>() ?? [];

    /// <summary>Se Windows considera la finestra abilitata, cioè se le arrivano i tasti.</summary>
    /// <remarks>
    /// Si chiede a Windows e non alla proprietà <c>IsEnabled</c> di WPF: <c>ShowDialog</c>
    /// disabilita le finestre con le funzioni di Windows, ed è quello lo stato che decide
    /// se i tasti arrivano.
    /// </remarks>
    private static bool Abilitata(Window finestra)
    {
        var handle = new WindowInteropHelper(finestra).Handle;
        return handle != nint.Zero && IsWindowEnabled(handle);
    }

    /// <summary>Se qualcuno ha dichiarato una proprietaria per la finestra.</summary>
    /// <remarks>
    /// Si guarda la proprietà <c>Owner</c> di WPF e non la proprietaria di Windows, e non è
    /// indifferente: a una finestra senza proprietaria e con <c>ShowInTaskbar</c> falso WPF
    /// ne dà una sua, nascosta, per toglierla dalla barra delle applicazioni. Misurato in
    /// FinestraModaleApertaTests: letta da Windows, una finestra qualunque aperta dopo il
    /// dialogo risultava di proprietà e veniva scelta al posto del dialogo.
    /// </remarks>
    private static bool HaProprietaria(Window finestra) => finestra.Owner is not null;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(nint hWnd);
}
