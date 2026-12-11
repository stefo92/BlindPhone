using BlindPhone.Core.Domain;

namespace BlindPhone.Core.Services;

/// <summary>
/// Che cosa dire all'operatore quando chiede la postazione, o il telefono squilla, mentre
/// una finestra modale la tiene bloccata.
/// </summary>
/// <remarks>
/// <para>
/// <b>Il caso.</b> Una finestra modale — account SIP, segnalazione all'assistenza, sblocco
/// delle impostazioni e le altre — disabilita la finestra principale finché resta aperta.
/// Portare avanti la principale in quel momento le dà il primo piano ma non i tasti: lo
/// screen reader legge il nome della postazione, l'operatore preme F2 e non succede
/// niente. BlindPhone porta avanti la modale al suo posto, e queste frasi dicono perché.
/// </para>
/// <para>
/// Come <see cref="ForegroundDeniedNotice"/>, sono testo verificabile e non stringhe
/// infilate nell'interfaccia: alla chiamata entrante la frase deve nominare il tasto che
/// <b>funziona comunque</b>, cioè la scorciatoia globale di risposta, e deve seguire il
/// profilo dei tasti attivo adesso.
/// </para>
/// </remarks>
public static class AvvisoFinestraModale
{
    /// <summary>
    /// Quando l'operatore chiede la postazione e trova la finestra modale.
    /// </summary>
    /// <param name="titolo">Titolo della finestra modale.</param>
    /// <remarks>
    /// Vale per CONTROL+MAIUSC+B, per la voce «Apri BlindPhone» dell'area di notifica e per
    /// il secondo avvio: in tutti e tre i casi chi ascolta voleva la postazione, e deve
    /// sapere che cosa c'è davanti e come uscirne.
    /// </remarks>
    public static string PerLaPostazione(string? titolo)
        => $"{Aperta(titolo)}: chiudila per tornare alla postazione";

    /// <summary>
    /// Quando squilla il telefono e la finestra modale tiene bloccata la postazione.
    /// </summary>
    /// <param name="titolo">Titolo della finestra modale.</param>
    /// <param name="profilo">Profilo dei tasti attivo.</param>
    /// <remarks>
    /// <para>
    /// La risposta con il tasto locale non arriva: la postazione è disabilitata. Arriva la
    /// scorciatoia globale, che Windows consegna a BlindPhone qualunque finestra sia
    /// davanti, ed è quella che si nomina. Il tasto locale non si nomina affatto: è proprio
    /// quello che non funziona.
    /// </para>
    /// <para>
    /// Se «Rispondi» non ha una scorciatoia globale si dice solo quale finestra è aperta e
    /// che va chiusa: chiusa quella, la postazione torna ad accettare i tasti.
    /// </para>
    /// </remarks>
    public static string AllaChiamataEntrante(string? titolo, HotkeyProfile profilo)
    {
        var rispondi = profilo.Get(HotkeyCommand.Answer, HotkeyScope.Global)?.SpeechText;

        return rispondi is null
            ? $"{Aperta(titolo)}: chiudila per rispondere dalla postazione"
            : $"{Aperta(titolo)}: rispondi con {rispondi}, che funziona da qualunque finestra";
    }

    private static string Aperta(string? titolo)
        => string.IsNullOrWhiteSpace(titolo)
            ? "E' aperta una finestra di BlindPhone"
            : $"E' aperta la finestra {titolo.Trim()}";
}
