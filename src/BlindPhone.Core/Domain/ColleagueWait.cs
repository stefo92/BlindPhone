using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Services;

namespace BlindPhone.Core.Domain;

/// <summary>
/// Come si tiene il cliente quando l'interno a cui lo si passa è occupato.
/// </summary>
/// <remarks>
/// <para>
/// I nomi dei valori sono in italiano perché finiscono così in
/// <c>settings.json</c>, dove li scrive il tecnico: «linea» e «appoggio» sono le
/// parole dell'analisi, e un tecnico che le ha lette lì non deve impararne altre.
/// </para>
/// <para>
/// Il valore di partenza è <see cref="No"/>: una postazione già installata non
/// cambia comportamento finché qualcuno non lo decide.
/// </para>
/// </remarks>
public enum WaitMode
{
    /// <summary>Funzione spenta: l'interno occupato annulla il trasferimento, come sempre.</summary>
    No = 0,

    /// <summary>
    /// <see cref="Appoggio"/> se l'interno d'appoggio è configurato e registrato,
    /// altrimenti <see cref="Linea"/>.
    /// </summary>
    Auto,

    /// <summary>
    /// Il cliente si passa comunque all'interno occupato, eventualmente con un codice
    /// davanti, e l'attesa la tiene il centralino. Da lì in poi BlindPhone non lo vede
    /// più.
    /// </summary>
    Centralino,

    /// <summary>
    /// Il cliente si passa a un secondo interno registrato da BlindPhone, che risponde
    /// da solo, gli fa sentire musica e messaggio e lo passa al collega appena è libero.
    /// </summary>
    Appoggio,

    /// <summary>
    /// Il cliente resta sulla linea dell'operatore, con microfono e cuffia staccati e un
    /// lettore di musica e messaggio al loro posto. Non servono interni in più.
    /// </summary>
    Linea,
}

/// <summary>Come capire che il collega si è liberato.</summary>
public enum FreeDetection
{
    /// <summary>
    /// Stato dell'interno dal centralino dove c'è (BLF), richiamata altrove; con il BLF
    /// resta comunque una richiamata di controllo, per le notifiche perse.
    /// </summary>
    Auto = 0,

    /// <summary>Solo lo stato dell'interno dal centralino, con la richiamata di controllo.</summary>
    Blf,

    /// <summary>Solo la richiamata periodica, riconoscendo occupato e libero.</summary>
    Richiamata,
}

/// <summary>Quando il cliente in attesa passa al collega che si è liberato.</summary>
public enum HandOverMoment
{
    /// <summary>
    /// Appena il telefono del collega squilla. È il più rapido; se il centralino rifiuta
    /// il passaggio su una chiamata che squilla, per quel cliente si ripiega da solo su
    /// <see cref="Risposta"/>.
    /// </summary>
    Squillo = 0,

    /// <summary>Quando il collega risponde, senza dirgli niente.</summary>
    Risposta,

    /// <summary>Quando il collega risponde, dopo una frase breve che gli dice chi gli si passa.</summary>
    Annuncio,
}

/// <summary>Che cosa succede al cliente quando l'attesa supera il tempo massimo.</summary>
public enum WaitExpiry
{
    /// <summary>Il cliente torna all'operatore.</summary>
    Ritorna = 0,

    /// <summary>Il cliente va nella segreteria del collega che aspettava.</summary>
    Segreteria,
}

/// <summary>Dove sta un cliente in attesa.</summary>
public enum WaitPlace
{
    /// <summary>Sulla linea dell'operatore, con il lettore di musica al posto della cuffia.</summary>
    Linea,

    /// <summary>Sull'interno d'appoggio registrato da BlindPhone.</summary>
    Appoggio,
}

/// <summary>
/// Che cosa vuol dire il rifiuto di un collega, per l'attesa su occupato.
/// </summary>
/// <remarks>
/// Il centralino del committente rifiuta con 480 o 603, senza far squillare, sia
/// l'interno occupato sia quello spento (prova del 10 dicembre 2026). Il codice da solo
/// non li separa: li separa lo stato BLF del collega, dove c'è.
/// </remarks>
public enum RefusalVerdict
{
    /// <summary>Non è un rifiuto che riguarda l'attesa: nessuna risposta, rifiuto dopo lo squillo, chiusura.</summary>
    NotBusy = 0,

    /// <summary>Occupato: il cliente può aspettare.</summary>
    Busy,

    /// <summary>Rifiuto senza squillo, e il BLF dice che il collega è libero: l'interno non si raggiunge.</summary>
    Unreachable,

    /// <summary>Rifiuto senza squillo, e il BLF dice che l'interno è fuori servizio.</summary>
    Offline,

    /// <summary>Rifiuto senza squillo, e il BLF dice «non disturbare».</summary>
    DoNotDisturb,

    /// <summary>Rifiuto senza squillo, e del collega non si sa lo stato: occupato o non raggiungibile.</summary>
    BusyOrUnreachable,
}

/// <summary>Il tono riconosciuto nell'audio che arriva dalla linea.</summary>
public enum InBandTone
{
    /// <summary>Nessun tono riconoscibile, o un tono che non è né occupato né libero.</summary>
    None = 0,

    /// <summary>Tono di occupato: 425 Hz a mezzo secondo acceso e mezzo spento.</summary>
    Busy,

    /// <summary>Tono di libero: 425 Hz un secondo acceso e quattro spento.</summary>
    Ringback,
}

/// <summary>
/// L'audio che un cliente in attesa sente al posto dell'operatore.
/// </summary>
/// <param name="Music">Musica, in ciclo. Monofonica, 16 bit.</param>
/// <param name="MusicRate">Frequenza di campionamento della musica.</param>
/// <param name="Message">
/// Messaggio parlato, che prende il posto della musica subito e poi a ogni intervallo;
/// <c>null</c> se non c'è.
/// </param>
/// <param name="MessageRate">Frequenza di campionamento del messaggio.</param>
/// <param name="MessageInterval">Ogni quanto ripetere il messaggio.</param>
public sealed record HoldAudio(
    short[] Music,
    int MusicRate,
    short[]? Message,
    int MessageRate,
    TimeSpan MessageInterval);

/// <summary>
/// Chi prepara l'audio dell'attesa e le frasi da far sentire al collega.
/// </summary>
/// <remarks>
/// Lo implementa l'applicazione, che ha la sintesi vocale e sa leggere i file WAV: il
/// dominio sa solo che cosa chiedere, non come si produce.
/// </remarks>
public interface IHoldAudioSource
{
    /// <summary>Musica e messaggio per un cliente in attesa.</summary>
    /// <param name="options">Impostazioni correnti dell'attesa.</param>
    HoldAudio Build(ColleagueWaitOptions options);

    /// <summary>Sintetizza una frase da far sentire al collega, o <c>null</c> se non si può.</summary>
    /// <param name="text">Frase da dire.</param>
    /// <returns>Campioni e frequenza, oppure <c>null</c>.</returns>
    (short[] Pcm, int SampleRate)? RenderSpeech(string text);
}

/// <summary>
/// L'interno d'appoggio: un secondo interno registrato da BlindPhone su cui i clienti
/// aspettano.
/// </summary>
public interface IRelayLine
{
    /// <summary>Motore telefonico dell'interno d'appoggio, <c>null</c> se non è avviato.</summary>
    ITelephonyEngine? Engine { get; }

    /// <summary>Numero dell'interno d'appoggio, come lo si compone dal centralino.</summary>
    string? Extension { get; }

    /// <summary><c>true</c> se l'interno è registrato e può ricevere clienti.</summary>
    bool IsReady { get; }

    /// <summary>Sollevato quando l'interno si registra, si stacca o viene sostituito.</summary>
    event EventHandler? Changed;
}
