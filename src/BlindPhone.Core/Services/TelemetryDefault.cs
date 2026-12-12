namespace BlindPhone.Core.Services;

/// <summary>
/// Le statistiche d'uso accese di partenza: quando BlindPhone le accende da sé, e che
/// cosa dice all'operatore.
/// </summary>
/// <remarks>
/// <para>
/// <b>Si accendono una volta sola per postazione</b>, al primo avvio di un'installazione
/// nuova o al primo avvio dopo l'aggiornamento che ha portato questa regola. Valgono
/// anche dove prima erano spente: dove l'operatore aveva risposto no alla domanda che
/// c'era prima, e dove l'ente aveva bloccato la scheda Diagnostica. È una scelta del
/// committente per la fase beta, presa il 12 dicembre 2026.
/// </para>
/// <para>
/// <b>Dopo, decide chi è davanti alla postazione o chi la amministra.</b> L'accensione
/// non torna: chi toglie la spunta le ritrova spente, e un pacchetto di configurazione
/// applicato dopo — anche quello che arriva con l'installazione — vale come una scelta
/// dell'ente. Vedi <c>AppSettings.TelemetryDefaultApplied</c>.
/// </para>
/// <para>
/// <b>Si dice sempre.</b> L'accensione si annuncia all'avvio, a finestra principale
/// aperta, con il modo di spegnerle; se la scheda Diagnostica è bloccata l'annuncio lo
/// dice, invece di mandare l'operatore a una casella che non si lascia cambiare.
/// </para>
/// </remarks>
public static class TelemetryDefault
{
    /// <summary>Nome del server dell'autore di BlindPhone.</summary>
    /// <remarks>
    /// È il ponte che riceve le statistiche e le passa a PostHog Cloud nella regione UE.
    /// La guida in linea nomina l'autore come destinatario e fa da informativa <b>solo</b>
    /// quando il server è questo: con un altro server l'informativa la dà chi lo gestisce.
    /// </remarks>
    public const string AuthorServerHost = "telemetry.curti.cloud";

    /// <summary>Indica se all'avvio le statistiche vanno accese da sé.</summary>
    /// <param name="alreadyApplied">Se l'accensione di partenza è già avvenuta su questa postazione.</param>
    /// <param name="enabled">Se le statistiche sono già accese.</param>
    /// <param name="configured">Se indirizzo e chiave del server sono validi.</param>
    /// <returns><c>true</c> solo se servono tutte e tre le condizioni.</returns>
    /// <remarks>
    /// Senza un server valido non si accende niente: la casella spuntata non manderebbe
    /// niente, e l'annuncio «accese» direbbe il falso. L'accensione conta comunque come
    /// avvenuta, e un server che arriva dopo con il pacchetto porta con sé la sua scelta.
    /// </remarks>
    public static bool TurnsOn(bool alreadyApplied, bool enabled, bool configured)
        => !alreadyApplied && !enabled && configured;

    /// <summary>Quello che BlindPhone dice dopo averle accese.</summary>
    /// <param name="diagnosticsEditable">
    /// Se la scheda Diagnostica si può modificare, cioè se l'ente non l'ha bloccata.
    /// </param>
    public static string Announcement(bool diagnosticsEditable) => diagnosticsEditable
        ? "Statistiche d'uso anonime accese. Puoi spegnerle quando vuoi da Impostazioni, scheda Diagnostica, Alt T."
        : "Statistiche d'uso anonime accese. La scheda Diagnostica è bloccata: per spegnerle serve chi amministra la postazione.";
}
