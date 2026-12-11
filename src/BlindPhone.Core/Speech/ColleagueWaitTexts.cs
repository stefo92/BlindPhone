using BlindPhone.Core.Domain;

namespace BlindPhone.Core.Speech;

/// <summary>
/// Le frasi dell'attesa su interno occupato.
/// </summary>
/// <remarks>
/// <para>
/// Sono brevi per scelta (R9 dell'analisi): arrivano mentre l'operatore lavora su
/// un'altra chiamata, e una frase lunga si sovrappone a chi gli sta parlando. Il nome
/// del cliente viene prima del resto perché è quello che l'operatore deve riconoscere.
/// </para>
/// <para>
/// Sul braille va la stessa frase intera: una sigla da imparare sarebbe un costo per
/// un'informazione che arriva poche volte al giorno.
/// </para>
/// </remarks>
public static class ColleagueWaitTexts
{
    /// <summary>Il cliente è andato in attesa da solo perché l'interno era occupato.</summary>
    /// <param name="customer">Cliente.</param>
    /// <param name="colleague">Interno occupato, come si pronuncia.</param>
    /// <param name="cancelKey">Tasto che lo riprende subito.</param>
    public static string Started(CallParty customer, string colleague, string cancelKey)
        => $"{colleague} occupato: {customer.SpeechName} in attesa, passa appena si libera. {cancelKey} per riprenderlo";

    /// <summary>Il cliente è passato al centralino, che lo tiene in attesa sull'interno occupato.</summary>
    /// <param name="customer">Cliente.</param>
    /// <param name="colleague">Interno occupato, come si pronuncia.</param>
    public static string LeftToPbx(CallParty customer, string colleague)
        => $"{colleague} occupato: {customer.SpeechName} passato in attesa al centralino";

    /// <summary>Il cliente non può andare in attesa: si aggiunge al trasferimento annullato.</summary>
    /// <param name="reason">Perché no.</param>
    public static string NotPossible(WaitRefusal reason) => reason switch
    {
        WaitRefusal.Full => "Attesa piena",
        WaitRefusal.RelayNotReady => "Interno d'appoggio non registrato",
        WaitRefusal.NotInternal => "Attesa solo per gli interni",
        WaitRefusal.NoAudio => "Attesa non disponibile su questa chiamata",
        _ => "Attesa non riuscita",
    };

    /// <summary>
    /// Perché il cliente non è andato in attesa, quando il collega ha rifiutato senza
    /// squillare: la prima metà della frase che riprende il cliente.
    /// </summary>
    /// <param name="verdict">Che cosa vuol dire il rifiuto.</param>
    /// <param name="colleague">Collega, come si pronuncia.</param>
    /// <returns>La frase, oppure <c>null</c> se per quel rifiuto vale la frase di sempre.</returns>
    public static string? RefusalCause(RefusalVerdict verdict, string colleague) => verdict switch
    {
        RefusalVerdict.Unreachable => $"{colleague} non raggiungibile",
        RefusalVerdict.Offline => $"{colleague} fuori servizio",
        RefusalVerdict.DoNotDisturb => $"{colleague} in non disturbare",
        RefusalVerdict.BusyOrUnreachable => $"{colleague} occupato o non raggiungibile",
        _ => null,
    };

    /// <summary>
    /// L'attesa finita prima della scadenza, perché il collega non si raggiunge: il
    /// cliente torna all'operatore.
    /// </summary>
    /// <param name="customer">Il cliente.</param>
    /// <param name="colleague">Il collega come si pronuncia.</param>
    public static string Unreachable(CallParty customer, string colleague)
        => $"{colleague} non raggiungibile: {customer.SpeechName} torna a te";

    /// <summary>
    /// Come <see cref="Unreachable"/>, per il cliente che aspettava sulla linea
    /// dell'operatore.
    /// </summary>
    /// <param name="customer">Il cliente.</param>
    /// <param name="colleague">Il collega come si pronuncia.</param>
    /// <param name="resumeKey">Tasto che lo riprende.</param>
    public static string UnreachableOnLine(CallParty customer, string colleague, string resumeKey)
        => $"{colleague} non raggiungibile: {customer.SpeechName} in attesa sulla tua linea, {resumeKey} per riprenderlo";

    /// <summary>Il cliente è passato al collega.</summary>
    /// <param name="customer">Cliente.</param>
    /// <param name="colleague">Collega, come si pronuncia.</param>
    public static string HandedOver(CallParty customer, string colleague)
        => $"{customer.SpeechName} passato a {colleague}";

    /// <summary>Il passaggio al collega non è riuscito: il cliente resta in attesa.</summary>
    /// <param name="customer">Cliente.</param>
    /// <param name="colleague">Collega, come si pronuncia.</param>
    public static string HandOverFailed(CallParty customer, string colleague)
        => $"Passaggio di {customer.SpeechName} a {colleague} non riuscito, resta in attesa";

    /// <summary>Il cliente ha riagganciato mentre aspettava.</summary>
    /// <param name="customer">Cliente.</param>
    /// <param name="colleague">Collega che aspettava, come si pronuncia.</param>
    public static string CustomerHungUp(CallParty customer, string colleague)
        => $"{customer.SpeechName} ha riagganciato mentre aspettava {colleague}";

    /// <summary>L'attesa è scaduta.</summary>
    /// <param name="customer">Cliente.</param>
    /// <param name="colleague">Collega che aspettava, come si pronuncia.</param>
    /// <param name="expiry">Che cosa succede al cliente.</param>
    public static string Expired(CallParty customer, string colleague, WaitExpiry expiry) => expiry switch
    {
        WaitExpiry.Segreteria => $"Attesa scaduta: {customer.SpeechName} passato alla segreteria di {colleague}",
        _ => $"Attesa scaduta: {customer.SpeechName} torna a te",
    };

    /// <summary>Il cliente scaduto torna in attesa sulla linea dell'operatore.</summary>
    /// <param name="customer">Cliente.</param>
    /// <param name="resumeKey">Tasto che lo riprende.</param>
    public static string ExpiredOnLine(CallParty customer, string resumeKey)
        => $"Attesa scaduta: {customer.SpeechName} in attesa sulla tua linea, {resumeKey} per riprenderlo";

    /// <summary>L'operatore ha ripreso il cliente.</summary>
    /// <param name="customer">Cliente.</param>
    public static string TakenBack(CallParty customer) => $"Di nuovo in linea con {customer.SpeechName}";

    /// <summary>Il cliente sta tornando dall'interno d'appoggio alla postazione.</summary>
    /// <param name="customer">Cliente.</param>
    public static string ComingBack(CallParty customer) => $"{customer.SpeechName} torna da te";

    /// <summary>Ripresa non riuscita.</summary>
    /// <param name="customer">Cliente.</param>
    public static string TakeBackFailed(CallParty customer)
        => $"Non riesco a riprendere {customer.SpeechName}, resta in attesa";

    /// <summary>L'operatore ha chiuso l'attesa del cliente.</summary>
    /// <param name="customer">Cliente.</param>
    public static string Closed(CallParty customer) => $"Chiusa la chiamata con {customer.SpeechName}";

    /// <summary>Il cliente ora aspetta un altro interno.</summary>
    /// <param name="customer">Cliente.</param>
    /// <param name="colleague">Nuovo interno, come si pronuncia.</param>
    public static string Redirected(CallParty customer, string colleague)
        => $"{customer.SpeechName} ora aspetta {colleague}";

    /// <summary>Nessun cliente da riprendere con il tasto di annullamento.</summary>
    public static string NothingToTakeBack => "Nessun cliente in attesa da riprendere";

    /// <summary>Elenco vuoto.</summary>
    public static string NoneWaiting => "Nessun cliente in attesa";

    /// <summary>Quanti clienti aspettano, per il riepilogo.</summary>
    /// <param name="count">Numero di clienti.</param>
    public static string Summary(int count)
        => SpeechFormatter.Count(count, "cliente in attesa del collega", "clienti in attesa del collega");

    /// <summary>Una riga dell'elenco dei clienti in attesa.</summary>
    /// <param name="customer">Cliente.</param>
    /// <param name="colleague">Collega che aspetta, come si pronuncia.</param>
    /// <param name="waited">Da quanto aspetta.</param>
    /// <param name="handingOver">Se lo si sta passando in questo momento.</param>
    public static string ListItem(CallParty customer, string colleague, TimeSpan waited, bool handingOver)
        => handingOver
            ? $"{customer.SpeechName} per {colleague}, in passaggio"
            : $"{customer.SpeechName} per {colleague}, in attesa da {SpeechFormatter.Duration(waited)}";

    /// <summary>La frase che il collega sente prima di ricevere il cliente, nella modalità con annuncio.</summary>
    /// <param name="customer">Cliente.</param>
    public static string AnnounceToColleague(CallParty customer)
        => $"Chiamata in attesa da {customer.SpeechName}, gliela passo";

    /// <summary>Alla chiusura del programma i clienti in attesa passano al numero di ripiego.</summary>
    /// <param name="count">Clienti.</param>
    /// <param name="fallback">Numero di ripiego, come si pronuncia.</param>
    public static string ShutdownHandOff(int count, string fallback)
        => $"{SpeechFormatter.Count(count, "cliente passato", "clienti passati")} a {fallback}";
}

/// <summary>Perché un cliente non può andare in attesa.</summary>
public enum WaitRefusal
{
    /// <summary>Nessun impedimento.</summary>
    None = 0,

    /// <summary>Funzione spenta.</summary>
    Disabled,

    /// <summary>Raggiunto il numero massimo di clienti in attesa.</summary>
    Full,

    /// <summary>Modalità appoggio con l'interno d'appoggio non registrato.</summary>
    RelayNotReady,

    /// <summary>La destinazione non è un interno.</summary>
    NotInternal,

    /// <summary>Il motore non sa mettere la chiamata in attesa locale.</summary>
    NoAudio,

    /// <summary>Il passaggio al centralino o all'appoggio non è riuscito.</summary>
    Failed,
}
