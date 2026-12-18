using BlindPhone.Core.Domain;

namespace BlindPhone.Core.Services;

/// <summary>Un argomento della guida in linea.</summary>
/// <param name="Id">Identificativo stabile, usato per aprire la guida sul punto giusto.</param>
/// <param name="Title">Titolo, mostrato nell'elenco degli argomenti e pronunciato.</param>
/// <param name="Text">Testo dell'argomento, già impaginato in righe corte.</param>
public sealed record HelpTopic(string Id, string Title, string Text);

/// <summary>
/// Contenuto della guida in linea.
/// </summary>
/// <remarks>
/// <para>
/// <b>Le combinazioni citate nel testo sono quelle configurate adesso</b>, non quelle
/// predefinite. È il motivo per cui la guida si costruisce a partire dal profilo
/// attivo invece di essere un documento fisso: una guida che dice "premi F9" a chi ha
/// rimappato il trasferimento è peggio di nessuna guida, perché manda a premere
/// qualcosa che non fa nulla mentre un chiamante aspetta.
/// </para>
/// <para>
/// Sta nel core, dove non c'è WPF, per due ragioni. La prima è che il testo si può
/// verificare con dei test: che ogni argomento esista, che nessuno sia vuoto, che le
/// combinazioni citate seguano il profilo. La seconda è che la stessa fonte alimenta
/// sia la finestra della guida sia i documenti esportabili in braille — due testi che
/// dicessero cose diverse sullo stesso prodotto sarebbero peggio di uno solo.
/// </para>
/// <para>
/// <b>Sul tono.</b> Il testo è pensato per essere ascoltato in sequenza, non
/// consultato a colpo d'occhio: una informazione per riga, il verbo prima del
/// dettaglio, nessuna tabella. Chi legge con la sintesi non può saltare con lo sguardo
/// alla parte che gli serve. L'impaginazione in righe corte avviene a runtime, perché
/// i nomi delle combinazioni hanno lunghezza variabile: vedi
/// <see cref="HelpTextLayout"/>.
/// </para>
/// </remarks>
public static class HelpBook
{
    /// <summary>Argomento aperto per primo quando non ne viene indicato uno.</summary>
    public const string DefaultTopicId = "posto-operatore";

    /// <summary>Argomento della rubrica.</summary>
    public const string ContactsTopicId = "rubrica";

    /// <summary>Argomento delle impostazioni.</summary>
    public const string SettingsTopicId = "impostazioni";

    /// <summary>Argomento della composizione del numero.</summary>
    public const string DialerTopicId = "composizione";

    /// <summary>Argomento della coda.</summary>
    public const string QueueTopicId = "coda";

    /// <summary>Argomento dei colleghi in turno.</summary>
    public const string ColleaguesTopicId = "colleghi";

    /// <summary>Argomento dei tasti rapidi.</summary>
    public const string HotkeysTopicId = "tasti-rapidi";

    /// <summary>Argomento dell'elenco delle ultime chiamate.</summary>
    public const string CallHistoryTopicId = "ultime-chiamate";

    /// <summary>Argomento della conferenza a tre.</summary>
    public const string ConferenceTopicId = "conferenza";

    /// <summary>Argomento degli account SIP multipli.</summary>
    public const string AccountsTopicId = "account";

    /// <summary>Argomento della modalità semplificata da tastierino numerico.</summary>
    public const string KeypadTopicId = "tastierino";

    /// <summary>Argomento dei pulsanti della cuffia.</summary>
    public const string HeadsetTopicId = "cuffia";

    /// <summary>Argomento della segreteria telefonica.</summary>
    public const string VoicemailTopicId = "segreteria";

    /// <summary>Argomento dei messaggi istantanei ai colleghi.</summary>
    public const string MessagesTopicId = "messaggi";

    /// <summary>Argomento dei link di chiamata tel:, sip: e callto:.</summary>
    public const string CallLinksTopicId = "link-di-chiamata";

    /// <summary>Argomento del passaggio fra le finestre di BlindPhone.</summary>
    public const string WindowSwitchingTopicId = "passare-fra-le-finestre";

    /// <summary>Argomento delle statistiche d'uso anonime.</summary>
    public const string UsageStatisticsTopicId = "statistiche";

    /// <summary>Argomento della licenza, dell'autore e dei suoi contatti.</summary>
    public const string LicenseTopicId = "licenza";

    /// <summary>Autore e titolare dei diritti.</summary>
    /// <remarks>
    /// È lo stesso nome delle proprietà dei binari (<c>Directory.Build.props</c>), di
    /// <c>publiccode.yml</c> e dell'installatore: le quattro righe vanno tenute allineate.
    /// </remarks>
    public const string AuthorName = "Stefano Curti";

    /// <summary>Indirizzo di posta dell'autore.</summary>
    public const string AuthorEmail = "curti92@live.it";

    /// <summary>
    /// Costruisce la guida sulle combinazioni attualmente assegnate.
    /// </summary>
    /// <param name="profile">Profilo di scorciatoie attivo.</param>
    /// <param name="generatedAt">Momento della generazione, riportato nella scheda dei tasti.</param>
    public static IReadOnlyList<HelpTopic> Build(HotkeyProfile profile, DateTimeOffset generatedAt) =>
    [
        Topic(DefaultTopicId, "Il posto operatore", PostoOperatore(profile)),
        Topic("chiamata", "Rispondere e gestire una chiamata", Chiamata(profile)),
        Topic(KeypadTopicId, "Il tastierino: la modalita' semplificata", Tastierino(profile)),
        Topic(HeadsetTopicId, "Rispondere dal pulsante della cuffia", Cuffia(profile)),
        Topic("trasferimento", "Trasferire una chiamata", Trasferimento(profile)),
        Topic(ConferenceTopicId, "Parlare in tre: la conferenza", Conferenza(profile)),
        Topic("attesa-su-occupato", "Il collega e' occupato: l'attesa", AttesaSuOccupato(profile)),
        Topic(DialerTopicId, "Comporre un numero o cercare un nome", Composizione(profile)),
        Topic(QueueTopicId, "La coda e lo stato agente", Coda(profile)),
        Topic(ColleaguesTopicId, "Sapere chi e' in turno", Colleghi(profile)),
        Topic(MessagesTopicId, "Scrivere un messaggio a un collega", Messaggi(profile)),
        Topic(ContactsTopicId, "La rubrica", Rubrica(profile)),
        Topic(CallHistoryTopicId, "Le ultime chiamate", UltimeChiamate(profile)),
        Topic(VoicemailTopicId, "La segreteria telefonica", Segreteria(profile)),
        Topic("riunioni", "Entrare in una riunione Zoom", Riunioni(profile)),
        Topic(CallLinksTopicId, "Chiamare da un link nel gestionale o in una pagina", LinkDiChiamata(profile)),
        Topic("stato", "Sapere come sta andando", Stato(profile)),
        Topic("voce", "La voce, i segnali acustici e il braille", Voce(profile)),
        Topic("finestra", "Chiudere, riaprire, secondo piano", Finestra(profile)),
        Topic(WindowSwitchingTopicId, "Passare da una finestra di BlindPhone all'altra", PassareFraLeFinestre(profile)),
        Topic(HotkeysTopicId, "Cambiare i tasti rapidi", CambiareTasti(profile)),
        Topic(SettingsTopicId, "Impostazioni e prima configurazione", Impostazioni(profile)),
        Topic(UsageStatisticsTopicId, "Le statistiche d'uso anonime", Statistiche()),
        Topic("problemi", "Quando qualcosa non funziona", Problemi(profile)),
        Topic("lavoro-agile", "Lavorare da casa: router, VPN e voce che non arriva", LavoroAgile(profile)),
        Topic(AccountsTopicId, "Piu' account SIP sulla stessa postazione", Account(profile)),
        Topic("mancante", "Cosa non c'è ancora", Mancante()),
        Topic(LicenseTopicId, "Licenza e autore", Licenza(profile)),

        // L'elenco arriva gia' impaginato dal generatore della scheda dei tasti, che
        // e' lo stesso usato per l'esportazione in braille: si prende com'e' invece di
        // reimpaginarlo, cosi' i due documenti non possono divergere.
        new("elenco-tasti", "Elenco completo delle scorciatoie", HotkeyCardWriter.Build(profile, generatedAt)),
    ];

    private static HelpTopic Topic(string id, string title, string text)
        => new(id, title, HelpTextLayout.Wrap(text));

    /// <summary>
    /// Combinazione assegnata a un comando, in forma pronunciabile.
    /// </summary>
    /// <remarks>
    /// Un comando senza combinazione non viene taciuto: si dice che è libero. Sapere
    /// che una funzione esiste ed è senza tasto è l'informazione che porta a
    /// configurarla; farla sparire dalla guida la renderebbe invisibile.
    /// </remarks>
    private static string K(HotkeyProfile profile, HotkeyCommand command)
        => profile.Get(command, HotkeyScope.Local)?.SpeechText
           ?? profile.Get(command, HotkeyScope.Global)?.SpeechText
           ?? "nessun tasto assegnato";

    private static string G(HotkeyProfile profile, HotkeyCommand command)
        => profile.Get(command, HotkeyScope.Global)?.SpeechText ?? "nessun tasto assegnato";

    private static string PostoOperatore(HotkeyProfile profile) =>
        $"""
        BlindPhone è un posto operatore di centralino pensato per essere usato senza guardare lo schermo. Tutto quello che serve si fa da tastiera, e ogni cosa che succede viene detta a voce.

        Le tre idee da cui discende tutto il resto.

        1. Un tasto, un gesto. I comandi che si usano centinaia di volte al giorno sono tasti singoli: rispondere costa una pressione, non tre dita.

        2. Nessun comando muto. Ogni comando produce un effetto e un riscontro. Se non senti nulla, il comando non è arrivato: non è successo in silenzio.

        3. Il cursore non si sposta da solo. Mentre scrivi una nota, una chiamata in arrivo viene annunciata ma non ti porta via il punto in cui stai scrivendo. L'unica eccezione è la finestra, che torna davanti quando il telefono squilla.

        I quattro tasti da imparare per primi:

        - Rispondi: {K(profile, HotkeyCommand.Answer)}
        - Riaggancia o rifiuta: {K(profile, HotkeyCommand.HangUp)}
        - Trasferisci: {K(profile, HotkeyCommand.Transfer)}
        - Campo di composizione: {K(profile, HotkeyCommand.FocusDialer)}

        Se ti perdi: {K(profile, HotkeyCommand.AnnounceStatusSummary)} legge tutto lo stato in una volta, e {K(profile, HotkeyCommand.AnnounceHotkeyList)} rilegge l'elenco delle scorciatoie.

        Se le scorciatoie ti sembrano troppe, c'è una via più corta: la modalità semplificata governa l'intera chiamata con quattro tasti del tastierino numerico. Ha un argomento suo in questa guida.

        Come è fatta la finestra, nell'ordine in cui la percorre il tabulatore. In alto la scheda della postazione: lo stato del telefono, la segreteria, il pulsante della pausa con l'orologio del turno e i comandi della postazione — rubrica, elenco delle chiamate, impostazioni e account. Poi la scheda della chiamata; poi la coda e i colleghi, quando ci sono; poi il campo di composizione; in fondo l'ultimo annuncio. Con la finestra larga la coda e i colleghi stanno a destra della chiamata, con quella stretta sotto: l'ordine del tabulatore è lo stesso.

        In cima alla scheda della chiamata c'è una fascia colorata che dice in una parola com'è la linea: libero, squilla, in linea, in attesa, fuori servizio, con accanto da quanto tempo. È sempre presente e sempre alta uguale, così quello che sta sotto non si sposta quando arriva una chiamata. Serve a chi guarda lo schermo e non parla da sola: quello che succede te lo dicono gli annunci.

        Sotto la fascia, in grande, una casella di sola lettura con nome e numero di chi hai in linea; mentre una chiamata squilla, sopra compare anche chi sta chiamando. In fondo alla scheda un'altra casella dice chi è in attesa e da quanto tempo aspetta. Fanno per chi guarda quello che le spie luminose fanno su un centralino tradizionale, e sono caselle di testo e non etichette proprio perché il numero che c'è scritto si possa selezionare e copiare. Non parlano da sole: il tempo di attesa cambia ogni secondo e sentirlo ripetere ti coprirebbe la conversazione.

        I pulsanti stanno in due barre. Quella della postazione, in alto, c'è sempre. Quella della chiamata, nella scheda della chiamata, mostra solo quello che si può fare adesso: mentre squilla «rispondi» e «rifiuta», in conversazione l'attesa, il trasferimento e la registrazione, e senza chiamate «componi», che porta al campo di composizione. Servono a chi usa il mouse e non tolgono niente alla tastiera: ogni pulsante esegue lo stesso comando della sua scorciatoia. Per chi si muove con il tabulatore ogni barra conta come una tappa sola, qualunque cosa contenga, e dentro ci si sposta con le frecce: così il numero di tabulazioni per arrivare al campo di composizione non cambia mentre le chiamate vanno e vengono.

        Questa guida si riapre in qualunque momento con {K(profile, HotkeyCommand.OpenHelp)}, e si apre sull'argomento che riguarda il punto in cui ti trovi.
        """;

    private static string Cuffia(HotkeyProfile profile) =>
        $"""
        Con una cuffia USB da ufficio rispondi e chiudi dal pulsante della cuffia, senza cercare la tastiera. Funziona con BlindPhone in primo piano e in secondo piano, come le scorciatoie globali.

        Il pulsante della chiamata fa una cosa sola per ogni momento, quella che farebbe la cornetta di un telefono da tavolo.

        - Se squilla, risponde. Se eri già in linea con qualcuno, lo mette in attesa e risponde, come {K(profile, HotkeyCommand.Answer)}.
        - Se sei in linea, chiude, come {K(profile, HotkeyCommand.HangUp)}. Durante un trasferimento chiude la linea con l'interno e ti riporta al chiamante.
        - Se c'è soltanto qualcuno in attesa, lo riprende. Non lo chiude: il pulsante si tocca anche per sbaglio, e chi aspetta sta aspettando te.
        - A riposo non fa niente, e senti il segnale di comando rifiutato.

        Il tasto del microfono silenzia e riattiva, come {K(profile, HotkeyCommand.ToggleMute)}. Funziona solo durante una chiamata: a riposo farebbe partire muta quella dopo.

        Se la cuffia li ha, il tasto dell'attesa alterna fra le due chiamate o mette in attesa, e quello di richiamata, a riposo, richiama l'ultimo numero composto.

        Ogni pulsante fa esattamente quello che fa il tasto corrispondente della tastiera, e senti gli stessi annunci.

        Le spie della cuffia seguono la chiamata: squillo mentre squilla, linea mentre parli, microfono muto quando sei silenziato. Non sono solo luci. La cuffia si considera in linea finché la spia è accesa, e così il suo pulsante resta d'accordo con BlindPhone anche quando hai risposto dalla tastiera.

        Quando colleghi o scolleghi la cuffia con BlindPhone acceso te lo dice. Se la stacchi durante una chiamata, per chiudere usa {K(profile, HotkeyCommand.HangUp)}.

        La funzione si regola da Impostazioni, scheda Cuffia. È accesa di partenza e vale per qualunque cuffia collegata. Lì puoi sceglierne una sola, se ne colleghi più di una, e provarla: con la scheda aperta premi un pulsante della cuffia e la riga di stato ti dice che cosa è arrivato.

        Cuffie con il solo tasto Play e pausa. Alcune cuffie non hanno il pulsante telefonico e mandano soltanto il tasto della musica. Nella stessa scheda puoi far usare anche quello: mentre una chiamata squilla o è in corso il tasto risponde e chiude, e non arriva più ai lettori musicali e video, da qualunque tastiera tu lo prema. Fra una chiamata e l'altra torna a loro. È spento di partenza per questo motivo.

        Funziona con le cuffie che seguono lo standard USB per la telefonia, cioè quasi tutte quelle da ufficio, di qualunque marca, e con gli adattatori USB delle cuffie senza filo. Se la stessa cuffia serve anche a un altro programma di telefonia, i suoi pulsanti arrivano a tutti e due: in quel caso spegni la funzione in uno dei due.

        Collega la cuffia al computer una volta sola. Se è senza fili e usa la sua chiavetta USB, non collegarla anche con il cavo al computer e non associarla al suo Bluetooth: Windows la vedrebbe come due cuffie, e alcune, appena si accende la spia della linea, mandano da sole il tasto dell'attesa. BlindPhone riconosce quel segnale e lo ignora, ma due collegamenti restano una causa di comportamenti strani. Per ricaricarla usa un alimentatore o la sua base.
        """;

    private static string Tastierino(HotkeyProfile profile) =>
        $"""
        La modalità semplificata governa l'intera chiamata con quattro tasti del tastierino numerico. Si attiva da Impostazioni, scheda Accessibilità, alla voce «modalità di interazione».

        Serve a chi sta al centralino senza il tempo di imparare le scorciatoie, e a chi copre un turno ogni tanto. Non toglie niente: tutte le combinazioni continuano a funzionare, e questa è una via più corta che si affianca a quelle.

        I quattro tasti, sotto la mano destra su qualunque tastiera:

        - PIÙ risponde alla chiamata che squilla. Dopo, mette in pausa chi è in linea e lo riprende: è lo stesso tasto, e fa l'una o l'altra cosa secondo dove sei.
        - DIVISO chiude. Chiude la chiamata in corso, rifiuta quella che squilla, e durante un trasferimento chiude la linea con l'interno riportandoti al chiamante.
        - INVIO chiama l'interno a cui vuoi passare il chiamante.
        - MENO svincola: passa il chiamante all'interno.

        Il trasferimento è sempre lo stesso, e sono tre gesti nell'ordine in cui vengono naturali.

        Uno. Rispondi con PIÙ e parla con chi ha chiamato.

        Due. Componi l'interno e premi INVIO. Il chiamante va in attesa e tu senti cosa fa l'interno: se squilla, se è occupato, se non risponde nessuno. Se il collega risponde, puoi annunciargli la chiamata.

        Tre. Premi MENO e il chiamante passa all'interno. Lo puoi fare sia dopo che il collega ha risposto, sia mentre sta ancora squillando: decidi tu, perché hai sentito.

        Se l'interno è occupato o non risponde, non premere MENO: premi DIVISO. Chiude la linea con il collega e ti riporta al chiamante, che è ancora lì ad aspettare e a cui puoi dire com'è andata.

        È il motivo per cui il trasferimento passa sempre da INVIO prima che da MENO. Mandare il chiamante direttamente all'interno costerebbe un tasto in meno, ma su un interno occupato non ci sarebbe modo di accorgersene: il chiamante finirebbe su un telefono che non può rispondergli, e tu non lo sapresti.

        Se premi INVIO quando l'interno è già in linea, BlindPhone te lo dice e ti ricorda che il tasto per passargli la chiamata è MENO. Non succede nulla di male: è solo il tasto sbagliato per quel momento.

        Mentre una chiamata squilla il campo di composizione non accetta testo, così il PIÙ con cui rispondi non ci finisce dentro per sbaglio. Torna a scrivere appena hai risposto, che è quando ti serve per comporre l'interno.

        PIÙ, DIVISO e MENO non arrivano mai al campo di composizione, in nessun momento: se in quello stato non hanno significato senti il segnale di comando rifiutato e nel numero non compare nulla.

        Fuori da una chiamata INVIO torna a essere quello di sempre: compone il numero che hai scritto.

        In questa modalità i tasti rapidi restano attivi ma non si possono riassegnare. È voluto: la via breve serve se è identica su tutte le postazioni, e un PIÙ che su una macchina risponde e su un'altra fa altro sarebbe peggio di nessuna via breve per chi sostituisce un collega.

        Con due chiamate insieme il tastierino non basta: PIÙ risponde alla seconda mettendo in pausa la prima, ma per alternare fra le due servono {K(profile, HotkeyCommand.Swap)} o i pulsanti. È il caso in cui torna utile sapere che le scorciatoie ci sono ancora.
        """;

    private static string Chiamata(HotkeyProfile profile) =>
        $"""
        REGISTRARE LA CONVERSAZIONE.

        {K(profile, HotkeyCommand.ToggleCallRecording)} avvia la registrazione mentre sei in linea, e la stessa combinazione la ferma. Il file contiene entrambe le voci e finisce nella cartella Documenti, sottocartella «Registrazione Chiamate», con un nome che comincia da data e ora: così l'elenco è già in ordine cronologico e riconosci quella che cerchi sentendone il nome.

        L'interlocutore sente «avvio della registrazione» quando cominci e «registrazione interrotta», con la durata, quando fermi. Non è una cortesia: informare chi è in linea prima che la raccolta cominci è ciò che rende lecita la registrazione. L'avviso si può togliere da Impostazioni, scheda Chiamate, e in quel caso informarlo tocca a te — BlindPhone te lo ricorda a ogni avvio.

        Alla fine senti la durata registrata, e poco dopo il nome del file: la conversione richiede qualche secondo su una conversazione lunga, e nel frattempo il posto operatore resta libero.

        In conferenza la registrazione non è disponibile: le due linee sono due percorsi audio distinti e ne uscirebbe un file con una voce sola.

        Quando arriva una chiamata la senti squillare e la voce ti dice chi è. La suoneria continua finché non rispondi: se smette da sola, la chiamata non c'è più — è il centralino che l'ha ritirata, perché è scaduto il tempo di squillo che ha configurato lui. Per chi guarda lo schermo, la fascia in cima alla scheda della chiamata diventa blu, lampeggia e dice SQUILLA con il tempo dello squillo, e sotto compaiono il nome e il numero di chi chiama.

        Se il numero risulta in rubrica senti il nome e il recapito da cui chiama: «Chiamata da Mario Rossi, interno quattro zero due uno». Il numero viene detto anche avendo il nome, perché è quello che ti serve subito dopo, per richiamare o per riferire a chi passi la chiamata. Si dice «interno» solo quando quel numero è davvero l'interno del contatto: se lo stesso contatto ti sta chiamando dal cellulare senti «numero», che è un'altra cosa e cambia il modo di rispondere.

        Se il numero non è in rubrica senti il solo numero, letto cifra per cifra così com'è, pronto da trascrivere o da ricomporre.

        - Rispondi: {K(profile, HotkeyCommand.Answer)}
        - Rifiuta, oppure chiudi la conversazione in corso: {K(profile, HotkeyCommand.HangUp)}
        - Metti in attesa o riprendi: {K(profile, HotkeyCommand.ToggleHold)}
        - Alterna fra chi è in linea e chi è in attesa: {K(profile, HotkeyCommand.Swap)}
        - Fai parlare tutti e due insieme con te: {K(profile, HotkeyCommand.Conference)}
        - Microfono muto o attivo: {K(profile, HotkeyCommand.ToggleMute)}
        - Richiama l'ultimo numero composto: {K(profile, HotkeyCommand.RedialLast)}
        - Chiama la segreteria per ascoltare i messaggi: {K(profile, HotkeyCommand.CallVoicemail)}

        Con il microfono muto l'interlocutore resta in linea e non ti sente: serve per parlare con un collega senza chiudere e senza mettere in attesa.

        Se il telefono squilla mentre stai chiamando qualcuno, {K(profile, HotkeyCommand.HangUp)} chiude prima la chiamata che hai fatto partire tu; premuto una seconda volta rifiuta quella che squilla. Se invece rispondi a chi squilla, la tua chiamata continua a squillare dall'altra parte, e ha la precedenza: quando risponde passi a lei, chi era in linea con te va in attesa e la voce te lo dice. Per tornare dal chiamante usa {K(profile, HotkeyCommand.Swap)}.

        Con due chiamate aperte hai tre possibilità, e conviene tenerle distinte: alternare significa parlare a uno per volta mentre l'altro aspetta; la conferenza li mette insieme e sentono tutti; il trasferimento ti fa uscire e la linea non è più tua. La conferenza ha un argomento suo in questa guida.

        Rispondere a un menu automatico. Quando chiami un ente che risponde con un centralino automatico — «digita 1 per l'ufficio tecnico» — le cifre della tastiera servono in linea, non nel campo di composizione. Due modi:

        - {K(profile, HotkeyCommand.ToggleDtmfMode)} attiva la modalità toni: da quel momento ogni cifra che premi parte in linea e ti viene detta. La stessa combinazione, oppure {K(profile, HotkeyCommand.Cancel)}, esce. Si spegne da sola quando la chiamata finisce.
        - {K(profile, HotkeyCommand.SendDialerAsDtmf)} manda in linea quello che hai già scritto nel campo di composizione, un tono dopo l'altro. È la via comoda quando la sequenza la conosci: la scrivi con calma, te la rileggi, e parte in un gesto solo.

        Fuori dalla modalità toni le cifre continuano a finire nel campo di composizione, come sempre: serve a scrivere il numero che il chiamante ti sta dettando senza che gli arrivi in linea.

        Durante la conversazione gli annunci non urgenti vengono taciuti, così la voce del sistema non si sovrappone a quella dell'interlocutore. Restano i segnali acustici, che sono brevi e non coprono il parlato. Il comportamento si cambia da Impostazioni, scheda Accessibilità.

        Se ti serve un'informazione mentre parli, chiedila: la durata della chiamata con {K(profile, HotkeyCommand.AnnounceCallDuration)}, la qualità della linea con {K(profile, HotkeyCommand.AnnounceLineQuality)}.

        Per annotare il numero di chi hai in linea in un altro programma, {K(profile, HotkeyCommand.CopyCallerNumber)} lo copia negli appunti, senza spazi, e te lo rilegge cifra per cifra: poi lo incolli dove serve con Control V. Se non c'è nessuno in linea copia quello di chi sta chiamando, poi di chi stai chiamando, poi della chiamata in attesa più recente, e dopo che hai riagganciato quello dell'ultima chiamata ricevuta, anche se persa. Un numero nascosto non si copia, e te lo dice. Funziona con BlindPhone in primo piano; per usarlo dal programma in cui stai scrivendo assegnagli una combinazione globale, da Impostazioni, scheda Tasti rapidi.
        """;

    private static string Trasferimento(HotkeyProfile profile)
    {
        var key = K(profile, HotkeyCommand.Transfer);

        return $"""
        Il trasferimento usa una combinazione sola, {key}, che cambia significato a seconda del punto in cui sei. Non devi scegliere in anticipo fra trasferimento cieco e con annuncio: lo decidi strada facendo.

        Con una chiamata in corso:

        1. Premi {key}. L'esterno va in attesa e ti viene chiesta la destinazione.
        2. Digita l'interno, oppure alcune lettere del nome per cercarlo in rubrica.
        3. Da qui hai due strade.

        Strada rapida, per smaltire la coda: premi Invio. La chiamata parte subito, alla cieca, senza altre conferme. Digita, Invio, avanti il prossimo.

        Se l'interno non la prende, il centralino può restituirti la chiamata: squilla di nuovo, e la voce dice «Torna dal trasferimento non risposto» seguito da chi sta chiamando. Rispondi con {K(profile, HotkeyCommand.Answer)} come a una chiamata qualunque. Succede anche quando il collega sembra occupato ma il suo telefono accetta una seconda chiamata: per lui squilla di sottofondo e, se non la prende, torna a te. Con un collega che sembra occupato conviene la strada con annuncio, che ti dice subito se prende la chiamata.

        Con il mouse scrivi prima la destinazione nel campo di composizione: finché il campo è vuoto il pulsante «trasferisci» è spento. Appena c'è una destinazione le strade sono due pulsanti distinti: «trasferisci» mette in attesa il chiamante e chiama l'interno per annunciargli la chiamata, come {key} premuto una volta; «trasferisci subito» lo manda alla cieca, come Invio. Se invece hai avviato il trasferimento con {key} a campo vuoto, appena scrivi la destinazione compaiono «trasferisci subito» e «annuncia e trasferisci». In tutti e due i casi non serve ricordare quale gesto scelga quale strada, perché il pulsante lo dice.

        Strada con annuncio, per presentare il chiamante: premi {key}. Chiami l'interno e gli parli. Poi:

        - {key} di nuovo completa il trasferimento e ti libera
        - {K(profile, HotkeyCommand.Swap)} torna un attimo dal chiamante e mette l'interno in attesa. Ripremuto ti riporta dall'interno. Il trasferimento resta aperto: la destinazione è ancora in memoria e {key} completa da tutte e due le parti
        - {K(profile, HotkeyCommand.HangUp)} chiude con l'interno che non vuole la chiamata e ti riporta in conversazione con il chiamante
        - {K(profile, HotkeyCommand.Cancel)} annulla tutto e riprende l'esterno
        - {K(profile, HotkeyCommand.Conference)} apre invece una conferenza a tre, quando l'interno chiede di parlare anche lui con il chiamante e tu devi restare

        L'alternanza serve più spesso di quanto sembri: il collega chiede un dato che ha solo il chiamante, e senza di lei l'unica strada era annullare il trasferimento e ricominciare. Finché l'interno non ha risposto non c'è niente da alternare, e la voce te lo dice invece di lasciarti in dubbio.

        Se l'interno è occupato o non risponde, il chiamante torna a te da solo: non resta appeso in attesa senza che nessuno se ne accorga.

        L'interno è occupato e la chiamata è urgente. {K(profile, HotkeyCommand.BargeIn)} ti fa entrare nella conversazione che il collega sta già facendo, per dirgli che c'è una chiamata per lui. Il chiamante resta in attesa dov'è: quando esci con {K(profile, HotkeyCommand.HangUp)} lo trovi lì, e la destinazione è ancora in memoria per completare il trasferimento.

        Tutti sentono che ci sei. Ogni cinque secondi parte un segnale breve che dichiara il tuo ascolto, e lo sentono il collega e la persona con cui sta parlando. Non si può spegnere, e non è una svista: è la differenza fra una funzione da posto operatore e un ascolto di nascosto. Presentati appena entri, come faresti aprendo la porta di una stanza.

        Il comando compare solo quando si può fare davvero: serve che l'interno risulti occupato e che il centralino comunichi i dati della conversazione in corso. Se il tuo centralino non li fornisce, o non sostiene questa funzione, la voce te lo dice invece di lasciarti premere a vuoto.

        Quando è il chiamante a dettarti il numero, non annotarlo da nessuna parte. Mentre lo ascolti premi {K(profile, HotkeyCommand.FocusDialer)} e scrivilo: il chiamante non ti sente digitare e nessuna cifra gli arriva in linea. Poi premi {key} una volta sola: il numero che hai già scritto diventa la destinazione, il chiamante va in attesa e l'interno viene chiamato subito.

        Sono due pressioni in tutto, {key} per chiamare l'interno e {key} per passargli il chiamante. La pressione che serviva a confermare il numero appena riletto non c'è più: l'avevi scritto tu un istante prima, e ripeterla su ogni chiamata del turno costava tempo senza aggiungere nessuna verifica.

        Il numero ti viene riletto cifra per cifra mentre l'interno squilla. Se una cifra è sbagliata sei ancora in tempo: {K(profile, HotkeyCommand.Cancel)} chiude la chiamata all'interno e ti riporta il chiamante. Finché non premi {key} la seconda volta stai parlando tu con l'interno, e il chiamante è ancora tuo.

        Scegliere fra due omonimi. Digitando un nome compare sopra il campo l'elenco dei contatti che corrispondono: freccia giu' scende dentro l'elenco, le frecce su e giu' scorrono i contatti, destra e sinistra leggono i campi di quello su cui ti trovi, Invio chiama. Freccia su dal primo contatto riporta al campo.

        Accanto a ogni contatto vedi nominativo, interno e stato, e poi i campi che la tua rubrica contiene: il tipo, se ci sono fax, emergenze o numeri brevi, e descrizione, reparto, collocazione, riferimento. Li decide l'importazione, in Impostazioni, scheda Rubrica: un campo che non abbini a nessuna colonna non arriva in rubrica e non compare nemmeno qui, cosi' non ti costa una freccia destra in piu' su ogni contatto. L'ordine e' sempre lo stesso: prima quello che ti fa decidere, poi quello che ti aiuta a riconoscere il contatto.

        Il campo non lo devi svuotare mai. Quando rispondi, quando chiudi e quando il trasferimento finisce, il cursore ci torna da solo e quello che era rimasto scritto risulta già selezionato: la prima cifra che digiti prende il posto del numero vecchio. Se invece quel numero ti serve ancora — l'interno era occupato e vuoi riprovare — non toccarlo e premi {key}: è sempre lì.
        """;
    }

    private static string Conferenza(HotkeyProfile profile)
    {
        var key = K(profile, HotkeyCommand.Conference);

        return $"""
        La conferenza a tre mette te e due interlocutori nella stessa conversazione: tutti sentono tutti. Serve quando il chiamante e il collega devono parlarsi e tu devi restare, per esempio per prendere nota di quello che si dicono.

        Non è un trasferimento. Nel trasferimento esci dalla conversazione e la linea non è più tua; in conferenza resti dentro, e chiudendo tu si chiude tutto.

        Come si apre. La conferenza usa le due chiamate che hai già, non ne compone di nuove:

        1. Con il chiamante in linea, mettilo in attesa: {K(profile, HotkeyCommand.ToggleHold)}
        2. Chiama il secondo interlocutore: {K(profile, HotkeyCommand.FocusDialer)}, il numero, Invio
        3. Quando risponde, premi {key}

        La voce ti nomina tutti e due: è la verifica che la conferenza sia partita sulle persone giuste. Se hai aperto quella sbagliata, {key} di nuovo la scioglie subito.

        Ci si arriva anche a metà di un trasferimento con annuncio: hai chiamato l'interno per presentargli la chiamata, lui chiede di parlare anche lui con il chiamante, e da lì la conferenza è una pressione sola.

        Che cosa fanno i tasti mentre la conferenza è aperta:

        - {key} scioglie la conferenza. Resti in linea con chi stavi parlando quando l'hai aperta, e l'altro torna in attesa. Nessuno viene chiuso.
        - {K(profile, HotkeyCommand.HangUp)} chiude entrambe le linee. Fai da ponte fra i due: uscendo tu, smetterebbero comunque di sentirsi. Per congedarne uno solo sciogli prima la conferenza, poi chiudi la linea che vuoi chiudere.
        - {K(profile, HotkeyCommand.ToggleHold)} mette in attesa tutti e due insieme, non uno solo. La stessa combinazione, oppure {key}, li riporta in linea.
        - {K(profile, HotkeyCommand.ToggleMute)} silenzia il tuo microfono e basta: gli altri due continuano a sentirsi fra loro.
        - I toni non si inviano: andrebbero a una sola delle due linee senza che si possa dire quale.

        Se uno dei due riaggancia, la conferenza si scioglie da sola e la voce ti dice chi ha chiuso e con chi sei rimasto. Non ti ritrovi a parlare a due persone di cui una non c'è più.

        Come funziona, e perché conta saperlo. Il missaggio lo fa questa postazione, non il centralino: sei tu il ponte fra le due linee, e a ciascuno arriva la tua voce sommata a quella dell'altro. Il vantaggio è che funziona su qualunque centralino, senza configurazione. La conseguenza è che serve un percorso audio funzionante: se i dispositivi non ci sono, il comando lo dice invece di aprire una conferenza muta.

        Con il motore telefonico simulato la sequenza si prova tutta, come le altre: nessuna telefonata parte davvero e non c'è audio da unire.
        """;
    }

    private static string Composizione(HotkeyProfile profile) =>
        $"""
        Il campo di composizione si raggiunge con {K(profile, HotkeyCommand.FocusDialer)}.

        Ogni cifra che digiti viene pronunciata. Invio compone. {K(profile, HotkeyCommand.Cancel)} cancella quello che hai scritto e annulla la composizione.

        Nel campo le cifre sono un numero e le lettere sono un nome. Se scrivi delle lettere, la rubrica cerca da sola e propone i contatti che corrispondono.

        - Quanti sono te lo dice la voce quando smetti di digitare. Se è uno solo, te lo nomina subito con il suo interno, e ti avverte se quell'interno è occupato o fuori servizio.
        - Freccia giù scende fra i contatti proposti. Frecce su e giù per cambiare contatto, destra e sinistra per leggere nominativo, interno e stato.
        - Invio chiama il contatto su cui ti trovi. Vale anche se resti nel campo: chiama il primo dell'elenco.
        - {K(profile, HotkeyCommand.Transfer)} usa quel contatto come destinazione del trasferimento in corso.
        - Freccia su dal primo contatto, oppure {K(profile, HotkeyCommand.Cancel)}, torna al campo senza cancellare quello che hai scritto.

        La ricerca parte tre decimi di secondo dopo l'ultima lettera, non a ogni tasto: altrimenti sentiresti un conteggio per ogni carattere, sovrapposto all'eco delle lettere stesse. Se premi Invio prima che sia partita, la ricerca viene completata subito e non perdi la chiamata.

        Se cerchi un nome e non c'è nessuno, te lo dice, invece di lasciarti comporre delle lettere.

        Anche un interno viene cercato, ma in un altro modo. Un nome si cerca per pezzi, un interno no: le cifre devono essere quelle di un interno in rubrica, tutte e nell'ordine giusto. Scrivendo 40 non compare nessuno dei 4021 o dei 1402; compare solo chi ha proprio l'interno 40.

        - Se c'è una voce sola, la voce ti dice di chi è, senza ripetere l'interno che hai appena scritto, e ti avverte se è occupato o fuori servizio.
        - Se l'interno è condiviso da più voci - succede con le stanze e gli ambulatori - ti dice quante sono, e con la freccia giù le scorri come i contatti trovati per nome.
        - Se nessuno ha quell'interno la voce tace: stai componendo un numero, e non serve sentirsi dire ogni volta che non è in rubrica.
        - Trovare un interno non cambia quello che fa Invio: compone le cifre che hai scritto, come sempre.
        """;

    private static string Coda(HotkeyProfile profile) =>
        $"""
        La coda è l'elenco di chi sta aspettando di parlare con il centralino. Richiede il collegamento all'API del centralino: senza, il telefono funziona lo stesso ma la coda non c'è.

        Quando il collegamento è disattivato nelle impostazioni, la sezione della coda viene tolta dalla finestra principale: non è un guasto, è la finestra che non ti fa attraversare un elenco che resterebbe vuoto per sempre. I comandi qui sotto continuano a rispondere e ti dicono che il collegamento non è attivo.

        - Quante chiamate aspettano: {K(profile, HotkeyCommand.AnnounceQueueCount)}
        - Chi sono, uno per uno: la stessa combinazione premuta due volte di seguito, oppure {K(profile, HotkeyCommand.AnnounceQueueList)}
        - Vai all'elenco: {K(profile, HotkeyCommand.FocusQueue)}
        - Preleva la chiamata su cui ti trovi: Invio sull'elenco

        Il prelievo di una chiamata specifica dipende da cosa consente il centralino: se non è possibile, te lo dice invece di non fare nulla.

        Stato agente, cioè se sei collegato alla coda e ricevi chiamate:

        - Entra o esci dalla coda: {K(profile, HotkeyCommand.ToggleAgentLogin)}
        - Pausa o ripresa: {K(profile, HotkeyCommand.ToggleAgentPause)}
        - Come sto adesso: {K(profile, HotkeyCommand.AnnounceAgentState)}

        In pausa resti collegato ma non ti vengono assegnate nuove chiamate. È la cosa da fare prima di allontanarti, invece di lasciare squillare.

        Lo stato di agente lo conosce solo il centralino, e la postazione lo sa attraverso la sua API. Senza quel collegamento non compare nella riga di stato né nel riepilogo, e il tasto che lo chiede ti dice che il collegamento non è attivo: le chiamate arrivano lo stesso.

        LE PAUSE SONO DUE E NON VANNO CONFUSE.

        La pausa in coda, qui sopra, riguarda le sole code e passa dall'API del centralino: senza collegamento non fa nulla.

        La pausa della postazione, {K(profile, HotkeyCommand.ToggleServicePause)}, mette fuori servizio il posto operatore per intero. Ogni chiamata entrante — di coda o diretta — viene rifiutata nell'istante in cui arriva, e il centralino la passa subito a un collega invece di lasciarla squillare per venti secondi su una sedia vuota. Funziona anche senza API, perché agisce sulla segnalazione telefonica.

        Mentre sei fuori servizio il campo di composizione è bloccato e la fascia della scheda della chiamata diventa rossa, lampeggia e dice FUORI SERVIZIO, con il tempo della pausa. Se provi a digitare, la voce ti ricorda da quanto sei in pausa e con quale tasto rientrare. Le chiamate che avevi già in corso non vengono toccate: mettersi in pausa significa non prenderne di nuove, non far cadere quella che hai in mano.

        Oltre una certa attesa scatta un avviso, per non lasciare che qualcuno resti in linea dimenticato. La soglia si regola da Impostazioni, scheda Accessibilità.
        """;

    private static string AttesaSuOccupato(HotkeyProfile profile) =>
        $"""
        Quando trasferisci un cliente a un collega occupato, BlindPhone puo' tenerlo in attesa e passarglielo appena si libera, anche se il centralino non mette in coda le chiamate verso un interno occupato. La funzione la attiva il tecnico, in Impostazioni, scheda Attesa su occupato: finche' resta spenta, con il collega occupato il cliente torna in linea con te, come sempre.

        Con la funzione attiva non devi fare niente di diverso. Trasferisci come al solito con {K(profile, HotkeyCommand.Transfer)}: se il collega e' occupato, il cliente va in attesa da solo e la voce ti dice per chi aspetta. Lui sente una musica e, ogni tanto, una frase che lo invita a restare in linea. Tu sei libero di rispondere ad altre chiamate.

        Se lo volevi riprendere subito, premi {K(profile, HotkeyCommand.Cancel)} nei primi dieci secondi: torni in linea con lui.

        Alcuni centralini rifiutano allo stesso modo il collega occupato e quello con il telefono spento. Per non far aspettare un cliente per niente, BlindPhone guarda lo stato del collega sul centralino: se non risulta occupato, il cliente torna da te e la voce ti dice perche', per esempio non raggiungibile, fuori servizio, in non disturbare, oppure occupato o non raggiungibile quando lo stato non si conosce.

        Con la funzione attiva, anche il trasferimento cieco verso un interno chiama prima il collega e gli passa il cliente appena squilla, cosi' un collega occupato non fa perdere il cliente. Se premi {K(profile, HotkeyCommand.Transfer)} la seconda volta prima che il collega squilli, il trasferimento aspetta lo squillo per qualche secondo.

        BlindPhone richiama il collega a intervalli, o ne guarda lo stato sul centralino dove c'e', e gli passa il cliente appena il telefono squilla o appena risponde, secondo come l'ha impostato il tecnico. Te lo dice la voce. Se il cliente riaggancia prima, la voce ti dice anche questo.

        L'attesa non dura per sempre: dopo cinque minuti, se il tecnico non ha scelto un tempo diverso, il cliente torna da te, oppure va alla segreteria del collega.

        I clienti in attesa sono in un elenco che compare nella finestra solo quando qualcuno aspetta. Ci arrivi con {K(profile, HotkeyCommand.FocusWaitingCustomers)}: la voce dice quanti sono, poi con le frecce li scorri, e ogni riga dice chi e', per chi aspetta e da quanto. Sul cliente selezionato:

        - Piu' o Invio: lo riprendi. Se eri in linea con qualcun altro, quella chiamata va in attesa.
        - Diviso o Canc: chiudi la sua chiamata.
        - Meno: lo passi a un altro interno. Scrivi l'interno nel campo di composizione e premi Invio; {K(profile, HotkeyCommand.Cancel)} annulla.

        Il riepilogo della postazione, {K(profile, HotkeyCommand.AnnounceStatusSummary)}, dice quanti clienti aspettano.

        Se chiudi BlindPhone con clienti in attesa, ti viene chiesta conferma: confermando passano al numero di riserva scelto dal tecnico, oppure, se non c'e', le loro chiamate si chiudono. Gli aggiornamenti non si installano finche' qualcuno aspetta.
        """;

    private static string Colleghi(HotkeyProfile profile) =>
        $"""
        L'elenco dei colleghi dice chi e' alla propria postazione in questo momento. Si consulta con {K(profile, HotkeyCommand.FocusColleagues)}: la voce dice subito quanti sono in turno e nomina chi non c'e', poi con le frecce scorri l'elenco riga per riga. Invio chiama il collega su cui ti trovi; se hai un trasferimento in corso, Invio lo sceglie come destinazione invece di comporre una seconda chiamata.

        Ogni riga dice prima lo stato e poi chi e': e' l'ordine giusto per chi sta scorrendo l'elenco a cercare qualcuno, perche' evita di ascoltare il nome di dieci persone per sapere che non ci sono.

        Quali interni sorvegliare lo decidi tu, in Impostazioni, scheda Colleghi: una riga per collega, prima l'interno e poi il nominativo se vuoi scriverlo a mano. Senza nominativo il nome viene cercato in rubrica. Una riga che comincia con il cancelletto viene ignorata, cosi' puoi mettere da parte chi e' in ferie senza cancellarlo. Finche' l'elenco e' vuoto la sezione non compare nella finestra e non parte nessuna verifica.

        Per dare lo stesso elenco a un'altra postazione non serve ricopiarlo: esporta la rubrica nel file cifrato con la casella «Includi l'elenco dei colleghi», e sull'altra postazione importala spuntando «Importa anche l'elenco dei colleghi». Lo trovi spiegato nell'argomento sulla rubrica.

        Da dove arriva l'informazione, e perche' conta saperlo.

        Con il collegamento all'API del centralino attivo lo stato e' completo: dice anche se il collega sta parlando, ed e' la strada migliore.

        Senza API, BlindPhone chiede al centralino se l'interno risponde. E' la stessa domanda che il centralino gira a questa postazione ogni due minuti per sapere se e' viva, e funziona su qualunque impianto. Sa una cosa sola pero': se il telefono c'e' o non c'e'. Per questo la colonna dice "in turno" e non "disponibile" — un collega in turno puo' benissimo essere gia' al telefono.

        Se il centralino risponde di si' a qualunque interno, anche a uno che non esiste, BlindPhone se ne accorge e lo dichiara invece di mostrare tutti presenti. Un elenco che dice il falso e' peggio di un elenco che dice di non sapere, perche' ci si agisce sopra: si passerebbe una chiamata a una scrivania vuota.

        La verifica si ripete da sola a intervalli, un minuto per impostazione predefinita, e riparte anche ogni volta che apri l'elenco con il tasto rapido. L'intestazione dice l'ora dell'ultima verifica riuscita: se resta indietro, il centralino non sta rispondendo.
        """;

    private static string Messaggi(HotkeyProfile profile) =>
        $"""
        Un messaggio serve quando una telefonata sarebbe troppo: «ti passo una chiamata dell'ufficio tributi», «sei libero?», «richiama il 3491234567». Il collega lo legge sul suo telefono o sul suo programma, senza che nessuno squilli.

        Per scrivere a un collega hai tre strade, e portano tutte allo stesso posto.

        - Dall'elenco dei colleghi o dai contatti proposti sopra il campo di composizione: mettiti sul collega e premi {K(profile, HotkeyCommand.OpenMessages)}. Oppure apri il menu contestuale, con il tasto Applicazioni o Maiusc F10, e scegli «Invia messaggio». Lo stesso menu ha anche «Chiama».
        - Dal campo di composizione: scrivi l'interno e premi {K(profile, HotkeyCommand.OpenMessages)}.
        - Dal pulsante «Messaggi» nella barra della postazione, o con {K(profile, HotkeyCommand.OpenMessages)} quando non hai nessuno davanti: si apre l'elenco delle conversazioni. Scrivi un interno nel campo in alto e premi Invio per cominciarne una nuova, oppure scegli una conversazione dall'elenco e premi Invio per riaprirla.

        Ogni conversazione ha la sua finestra, con il nome del collega nel titolo: con più conversazioni aperte le ritrovi con Alt Tab, e il titolo ti dice dove sei arrivato. La finestra si apre con il cursore nella casella in cui si scrive. Invio manda il messaggio; Maiusc Invio va a capo senza mandarlo. Tab porta allo storico della conversazione, che si scorre con le frecce, un messaggio per riga: prima chi l'ha scritto, poi il testo, poi l'ora. La finestra ha anche il pulsante «Chiama», per quando un messaggio non basta. Esc la chiude; la conversazione resta, e riaprendola ritrovi tutto.

        Dopo ogni invio la voce dice «messaggio consegnato», oppure perché non è stato consegnato: l'interno non esiste, il collega non è raggiungibile, il centralino non inoltra i messaggi. Consegnato vuol dire che il telefono del collega l'ha ricevuto, non che qualcuno l'abbia letto.

        Quando un collega ti scrive senti due note acute e la voce dice chi è e che cosa ha scritto. Il cursore non si sposta: se stavi componendo un numero, continui a scriverlo lì. Durante una telefonata la voce tace, per non coprire chi è in linea, e resta il solo segnale acustico. Il messaggio aspetta fra quelli da leggere: il pulsante «Messaggi» ne porta il numero, e l'elenco delle conversazioni mette in cima quelle con messaggi nuovi. Se hai già davanti la conversazione con quel collega, la voce legge subito il messaggio, anche durante una telefonata.

        Le conversazioni durano finché BlindPhone resta aperto: chiudendo il programma si cancellano. Non vengono scritte sul disco, perché su una postazione condivisa a turni resterebbero a disposizione di chi siede dopo di te.

        Se il centralino non risponde affatto senti «consegna non confermata»: il messaggio è partito, ma nessuno ha detto di averlo ricevuto. Non è un rifiuto, e riprovare di solito non serve.

        Perché i messaggi arrivino serve che il centralino li inoltri. Molti lo fanno da sé; altri rispondono «il centralino non inoltra i messaggi», altri ancora non rispondono per niente, e allora la consegna resta senza conferma. Quando succede con due colleghi diversi la voce te lo fa notare, una volta: è il segno che non dipende dal telefono di qualcuno ma dal centralino, e va chiesto a chi lo amministra di abilitare i messaggi SIP fra gli interni.
        """;

    private static string Rubrica(HotkeyProfile profile) =>
        $"""
        La rubrica si apre con {K(profile, HotkeyCommand.OpenContacts)}. Si apre già pronta a cercare: digiti e basta, non c'è un pulsante «cerca».

        Se avevi scritto qualcosa nel campo di composizione, quel testo entra come ricerca iniziale e non devi ribatterlo.

        I risultati sono una tabella e si leggono una cella alla volta:

        - Freccia giù dal campo di ricerca scende nei risultati
        - Frecce su e giù cambiano contatto
        - Frecce destra e sinistra percorrono i campi: nominativo, numero, secondo numero, descrizione, reparto, collocazione, relativo, stato, rubrica
        - Freccia su dal primo contatto torna al campo di ricerca

        La colonna «stato» dice se l'interno è libero, occupato, squilla, in non disturbare, assente o fuori servizio. «Fuori servizio» significa telefono spento o scollegato: è la destinazione peggiore per un trasferimento, perché la chiamata squilla nel vuoto e il chiamante torna indietro quando lo hai già salutato. La cella resta vuota quando lo stato non è noto: lo si sa solo per gli interni di cui il centralino ha segnalato un cambiamento da quando BlindPhone è acceso.

        Lo stato arriva dal centralino per due strade, scelte da sole: le API quando ci sono, altrimenti le sottoscrizioni SIP, che sono la stessa strada con cui i telefoni da tavolo accendono i tasti di occupato e funzionano su qualunque centralino. Se non è disponibile nessuna delle due — per esempio con l'account SIP non ancora configurato — la colonna resta vuota per tutti e BlindPhone lo dice all'apertura della rubrica, una volta sola.

        Sul contatto su cui ti trovi:

        - Invio chiama il numero predefinito
        - Control Invio legge gli altri recapiti
        - {K(profile, HotkeyCommand.Transfer)} lo usa come destinazione del trasferimento in corso
        - Control D legge la scheda completa
        - Control E modifica il contatto, se è della tua rubrica personale
        - Canc lo elimina dalla rubrica personale, dopo una conferma

        La rubrica personale. Oltre alla rubrica dell'ente puoi tenere i tuoi contatti: il collega che chiami spesso, il cellulare del reperibile, a casa l'idraulico. Stanno nello stesso archivio cifrato, si cercano insieme agli altri e riconoscono chi ti chiama allo stesso modo. Nella tabella l'ultima colonna, «rubrica», dice «personale» o «ente»; all'apertura senti quanti sono i contatti personali.

        - Dalla finestra principale, {K(profile, HotkeyCommand.AddPersonalContact)} apre la finestra «Nuovo contatto» con il numero già scritto: quello del campo di composizione, oppure, con il campo vuoto, quello di chi hai in linea o della chiamata più vicina, lo stesso che copierebbe {K(profile, HotkeyCommand.CopyCallerNumber)}
        - Dalla rubrica, Control N o il pulsante «Nuovo contatto»: se stavi cercando un numero che non c'è, il numero è già scritto
        - Dalle ultime chiamate, Control N sulla riga salva il numero di quella chiamata

        La finestra ha undici campi: nome, cognome, descrizione, interno, telefono, cellulare, ente o azienda, reparto, email, pronuncia e note. Servono almeno un nome, un cognome o una descrizione, e almeno un numero. Il numero va da solo nel campo giusto: interno se è corto come gli interni, cellulare se comincia con 3, telefono negli altri casi; puoi spostarlo. «Pronuncia» dice alla voce come leggere un nome che legge male, e la senti anche all'arrivo delle chiamate di quel contatto. Invio salva da qualunque campo, Esc chiude chiedendo conferma se hai scritto qualcosa. Se lo stesso numero è anche nella rubrica dell'ente lo senti dire: le chiamate da quel numero si annunciano con il nome della tua rubrica, perché i contatti personali vengono per primi anche nei risultati di ricerca.

        Campi in più. Dopo le note la finestra può avere campi tuoi, ognuno con il suo nome: un codice cliente, una targa, il telefono di casa. Quelli che servono a tutti i contatti li elenchi nelle impostazioni, scheda Rubrica, «Campi della rubrica personale»: Alt U ne aggiunge uno, Canc sull'elenco lo toglie, Alt freccia su e Alt freccia giù lo spostano. Quelli di un contatto solo li aggiungi dalla finestra con «Aggiungi un campo», Alt U, che chiede il nome, se è un testo o un numero, e il valore, e ti propone i nomi già usati negli altri contatti. Ai campi in più arrivi con Tab: non hanno tasti di accesso. Un campo di testo si trova cercando e si legge con Control D. Un campo numero è un recapito come gli altri: riconosce chi ti chiama, Control Invio lo dice con il suo nome e il menu contestuale lo chiama. Per togliere un campo da un contatto, svuotalo. Togliere un campo dall'elenco delle impostazioni non cancella niente: i contatti che lo avevano compilato lo tengono.

        La finestra non blocca il telefono: se squilla mentre compili, rispondi come sempre e ci torni dopo, con quello che avevi scritto. Anche dalla rubrica il tasto per rispondere, {K(profile, HotkeyCommand.Answer)}, porta avanti la finestra principale e risponde.

        Si modificano e si eliminano solo i contatti personali: quelli dell'ente li riscrive il prossimo riallineamento. Le stesse azioni sono nel menu contestuale della riga, con il tasto Applicazioni o Maiusc F10: «Aggiungi», «Modifica», «Elimina» compaiono solo sui contatti personali, dopo «Chiama» e «Invia messaggio». Sui contatti con campi in più il menu ha anche una voce per campo: «Copia» per un campo di testo, che mette il valore negli appunti e te lo rilegge, «Chiama» per un campo numero.

        I contatti personali non li tocca nessun riallineamento né «Svuota la rubrica». Li perdi solo se l'archivio riparte vuoto, per esempio dopo il ripristino del profilo di Windows: esportali ogni tanto, con «Esporta la rubrica» e la scelta «Solo i contatti personali». Su una postazione dove più operatori usano lo stesso utente di Windows, la rubrica personale è di tutti.

        La ricerca guarda tutte le colonne, non il solo nominativo: nome, cognome, numero, descrizione, reparto, collocazione e interno di riferimento. Serve perche' in una rubrica di ospedale la maggior parte delle voci non ha un nome — ambulatori, sale, guardiole — e si trovano per descrizione.

        Le parole si possono scrivere in qualunque ordine e possono stare in campi diversi: «ambulatorio cardiologia» trova «Ambulatorio di Cardiologia», e trova anche una voce descritta «Ambulatorio» che sta nel reparto di Cardiologia. Ogni parola in piu' restringe il risultato invece di allargarlo, quindi se i risultati sono troppi basta aggiungere una parola che ricordi.

        I contatti arrivano dal centralino, se collegato, da file importati, dal gestionale dell'ente, dalla directory dell'ente o dai contatti di Outlook: si sceglie da Impostazioni, scheda Rubrica, alla voce «da dove arrivano i contatti».

        Con la rubrica collegata a Microsoft SQL Server, BlindPhone legge una tabella o una vista del gestionale e ne copia il contenuto nell'archivio cifrato della postazione, riallineandolo ogni tanto. Il server non viene mai modificato: si legge soltanto.

        La copia locale non e' un ripiego, e' il motivo per cui il collegamento si puo' usare: il nome di chi chiama viene cercato mentre il telefono squilla, e se quella ricerca dovesse attraversare la rete un rallentamento ti lascerebbe senza sapere chi risponde. Con la copia, a rete caduta la rubrica resta quella dell'ultimo riallineamento riuscito e continui a lavorare. Preferiti e numeri rapidi restano tuoi e restano sulla postazione.

        Non serve sapere come si chiama la banca dati. Collegandoti, la casella «Banca dati» propone quelle del server che la tua utenza puo' aprire: se l'hai lasciata vuota, scegline una e le sue tabelle si leggono da sole. Ogni banca dati ha le sue tabelle, quindi una rubrica che non trovi nell'elenco puo' stare in un'altra banca dati dello stesso server.

        La procedura e' la stessa dei file: ci si collega, si sceglie la tabella dallo stesso elenco, si abbinano le stesse colonne e si controlla l'anteprima. Il pulsante «Riallinea adesso» aggiorna la copia quando serve; il riallineamento automatico non parte durante una chiamata.

        Con la rubrica collegata alla directory LDAP o ad Active Directory vale lo stesso: la directory si legge soltanto e i contatti finiscono nella copia locale. Servono il server, che con Active Directory puo' essere il nome del dominio, e la base della ricerca. Filtro e attributi proposti sono gia' quelli di Active Directory: prendono gli utenti attivi e i contatti con almeno un numero, e l'interno dal campo Telefono IP. Il pulsante «Chiedi i contatti alla directory», Alt H, prova il collegamento, dice quanti contatti ha trovato e mostra le prime voci nell'anteprima.

        Il collegamento e' cifrato con LDAPS o StartTLS. In chiaro si puo' scegliere solo se la directory non offre altro, e lo senti dire ogni volta che provi il collegamento: nomi e numeri viaggerebbero leggibili sulla rete, e con un'utenza dedicata anche la sua password. Con l'utenza di Windows non serve nessuna password; quella dell'utenza dedicata sta nel deposito protetto di Windows, legata al server per cui l'hai inserita, e se il server cambia va reinserita.

        Se la directory rifiuta l'accesso senti il motivo: credenziali sbagliate, password scaduta, utenza bloccata o disattivata. Sono quattro cose da risolvere in quattro modi diversi, e riprovare la password su un'utenza bloccata non serve.

        Con i contatti di Outlook, BlindPhone legge le cartelle Contatti di Outlook classico su questa postazione, sottocartelle comprese se lo scegli. Il pulsante «Leggi i contatti di Outlook», Alt K, li conta e mostra l'anteprima. Il nuovo Outlook non permette ad altri programmi di leggere i contatti: se c'e' solo quello, BlindPhone te lo dice, e l'alternativa e' esportare i contatti in un file CSV da Outlook sul web e importare quel file. Posta elettronica, numero di casa e note dei contatti non vengono letti.

        Directory e Outlook scrivono i numeri come li ha scritti una persona, con spazi, parentesi e trattini: BlindPhone li riduce alla forma che si puo' comporre. Se un numero porta l'interno in coda, per esempio «int. 4021», l'interno diventa il recapito predefinito. Quello che non e' un numero, come una nota scritta nel campo del telefono, finisce fra le note del contatto.

        Si importa da file CSV e da backup di banca dati: file SQLite, oppure esportazioni SQL in formato testo prodotte da MySQL, MariaDB, PostgreSQL e SQL Server. Il formato viene riconosciuto dal contenuto e non dall'estensione, quindi non conta come si chiama il file: punto sql, punto bak, punto bkp, punto dmp o senza estensione, se dentro c'e' un backup leggibile viene letto.

        Molte esportazioni non hanno la riga dei titoli: la prima riga e' gia' un contatto. BlindPhone se ne accorge da solo e attiva la casella «il file non ha la riga dei titoli», che puoi comunque correggere. Con quella attiva le colonne si abbinano per posizione e ognuna porta un esempio preso dal file — «Colonna 6, esempio: GIULIA» — cosi' riconosci quale sia senza vedere il file. Serve anche a non perdere nessuno: senza, la prima riga verrebbe presa per un'intestazione e quel contatto sparirebbe dalla rubrica a ogni importazione.

        Se il file distingue i numeri brevi del centralino con una colonna intitolata «Numero breve», che vale Sì oppure No, BlindPhone la riconosce da sola e te lo dice quando analizza il file. Quelle voci si annunciano come numero breve e l'esito dell'importazione le conta a parte dai contatti.

        Il numero per esteso di un numero breve, quando il file lo porta in una colonna a parte come «Telefono», si abbina a «Secondo numero». In rubrica compare nella colonna «Secondo numero», accanto al codice, e Control D lo legge nella scheda completa. L'anteprima si aggiorna da sola ogni volta che cambi un abbinamento, quindi puoi controllare subito la scelta.

        Se il file e' aperto in Excel non si puo' leggere, e BlindPhone te lo dice: Excel tiene i file aperti in modo che nessun altro programma li apra. Chiudi la finestra e riprova.

        Con un backup compare un passo in più, «Tabella da importare»: un backup contiene tutte le tabelle del gestionale e nessuna regola dice quale sia la rubrica. Accanto a ogni nome trovi quante colonne e quante righe contiene, che è il modo più rapido per riconoscerla ascoltando, e viene proposta quella che ha più l'aria di essere la rubrica. La proposta va sempre confermata: una tabella sbagliata produce una rubrica in cui i numeri appartengono alle persone sbagliate, e te ne accorgeresti passando una chiamata a chi non c'entra.

        Il file viene solo letto, mai eseguito, e non viene modificato: un backup resta identico a com'era.

        Un backup nativo di SQL Server, quello con estensione punto bak prodotto dal comando di backup, non si può leggere: è un formato binario che solo SQL Server sa aprire. In quel caso chiedi a chi te l'ha dato un'esportazione in formato testo oppure un CSV della sola tabella della rubrica.

        Per portare la rubrica su un'altra postazione, o consegnarla all'ufficio informatico, c'è il pulsante «Esporta la rubrica», Alt P, in fondo alla scheda Rubrica delle impostazioni. Esporta tutte le voci, da qualunque provenienza arrivino, in una di due forme. Se hai anche contatti personali puoi esportare solo quelli: è il salvataggio della tua rubrica personale.

        La forma proposta è il file cifrato di BlindPhone, con estensione punto bprubrica. Si apre soltanto importandolo in BlindPhone, con la password: chi lo trova su una chiavetta o in un allegato non legge niente. La password la propone BlindPhone, sedici lettere e cifre in quattro gruppi, senza i caratteri che si confondono a voce come zero e o, uno ed elle; puoi generarne un'altra o scriverne una tua di almeno dodici caratteri. BlindPhone non la conserva da nessuna parte: annotala prima di esportare, perché senza password il file non si apre più, nemmeno per l'assistenza.

        La password va comunicata per un'altra via, per esempio a voce al telefono, e mai nello stesso messaggio del file. Il pulsante «Copia la password» la mette negli appunti chiedendo a Windows di non tenerla nella cronologia degli appunti.

        Se nella scheda Colleghi c'è un elenco di colleghi da sorvegliare, il file cifrato può portarlo con sé: la casella «Includi l'elenco dei colleghi», Alt I, è già spuntata e dice quanti interni contiene. Si esporta l'elenco salvato, non una modifica ancora da salvare. Nel CSV in chiaro l'elenco non va mai: scegliendolo la casella si spegne, e torna com'era se torni al file cifrato. Il file con l'elenco si apre soltanto con una versione di BlindPhone che lo conosce: le versioni precedenti dicono di aggiornare BlindPhone. Senza elenco il file resta quello di sempre, e lo apre anche una postazione non aggiornata.

        Per importare il file cifrato si sceglie come un CSV, al passo «File da importare»: BlindPhone lo riconosce dal contenuto e chiede la password. Una password generata si può scrivere anche senza trattini e con le maiuscole. Se la password non apre il file, o è sbagliata o il file è stato modificato dopo l'esportazione: le due cose non si distinguono, ed è voluto. L'abbinamento delle colonne non serve, perché il file l'ha scritto BlindPhone: dopo la password si passa all'anteprima.

        Se il file porta anche l'elenco dei colleghi, all'apertura lo senti dire, e sotto la casella della rubrica personale compare «Importa anche l'elenco dei colleghi». L'elenco del file prende il posto di quello della postazione, non si aggiunge: per questo la casella è spuntata da sola solo se la postazione non ha ancora un elenco, e il testo sotto dice quanti interni hai adesso. Importando, l'elenco arriva insieme alla rubrica, anche nella rubrica personale, e la sezione dei colleghi della finestra principale si aggiorna senza riavviare.

        Per rimettere i contatti nella rubrica personale, spunta «Aggiungi alla rubrica personale», Alt A, prima di importare. Per un salvataggio della rubrica personale si spunta da sola, e lo senti dire. I contatti già presenti non si aggiungono una seconda volta, e l'esito dice quanti erano. Vale anche per un CSV preparato in Excel: è il modo più rapido per caricare una rubrica personale già scritta altrove. «Svuota la rubrica» toglie tutto il resto e lascia i contatti personali. Importando nella rubrica personale, le colonne del file che non sono campi di sempre diventano campi in più, e l'analisi del file te le elenca prima. L'esportazione scrive ogni campo in una sua colonna, dopo quelle di sempre; il titolo di un campo numero finisce con «(numero)».

        L'altra forma è il file CSV in chiaro, che si apre con Excel già diviso in colonne. Non è protetto: chi lo apre legge nomi, numeri e note, e per questo BlindPhone chiede una conferma, e un'altra se la cartella è in rete o sincronizzata con OneDrive. Si reimporta come qualunque CSV, con le colonne abbinate da sole.

        Il file contiene nominativo, nome e cognome, i recapiti, descrizione, reparto, ente, qualifica, padiglione, piano, posta elettronica, pronuncia, note e provenienza. Un interno, un telefono e un cellulare per voce tornano indietro reimportando; gli altri numeri finiscono nella colonna «Altri numeri», che si legge ma non si reimporta, e lo stesso vale per note e provenienza. Preferiti, numeri rapidi, VIP e «non trasferire» restano sulla postazione e non si esportano: li decide l'operatore di ogni postazione.

        Un valore che Excel eseguirebbe come formula, perché comincia con uguale o chiocciola, riceve un apostrofo davanti; reimportando, BlindPhone lo toglie. I numeri di telefono con il più davanti restano come sono. Excel però toglie gli zeri iniziali dei numeri se apri il file con un doppio clic e poi lo salvi: per modificarlo, usa Dati, Da testo o CSV, e indica le colonne dei numeri come testo.
        """;

    private static string UltimeChiamate(HotkeyProfile profile) =>
        $"""
        L'elenco si apre con {K(profile, HotkeyCommand.OpenCallHistory)} ed è diviso in tre pannelli: perse, ricevute, effettuate. Control Tab passa dall'uno all'altro.

        Le perse vengono per prime, e il cursore ci arriva già sopra: sono la ragione per cui questo elenco esiste. Una chiamata persa mentre eri impegnato su un'altra linea non lascia altra traccia.

        Ogni pannello è una tabella e si legge una cella alla volta:

        - Frecce su e giù cambiano chiamata
        - Frecce destra e sinistra percorrono i campi: quando, chi, numero, e poi la durata, l'esito o la coda a seconda del pannello
        - Invio richiama il numero
        - F9 lo usa come destinazione del trasferimento in corso: serve quando il chiamante chiede di essere passato alla persona che lo aveva cercato poco prima

        Quante ne vedi. All'apertura ogni pannello mostra le cinquanta piu' recenti, e la riga di riepilogo in fondo dice quante sono in tutto: per esempio «Perse: 50 di 312». Il pulsante «Mostra le precedenti» ne aggiunge altre cinquanta al pannello aperto, e il cursore resta dov'era.

        Il registro non si riempie e non smette mai di registrare: le chiamate escono solo allo scadere della conservazione oppure quando le elimini tu.

        Il momento della chiamata viene detto in forma discorsiva — «oggi alle 9 e 40», «ieri alle 15» — perché un orario in cifre viene letto in modi diversi da voci diverse.

        Quanto a lungo si conservano. Da Impostazioni, scheda Chiamate, si sceglie fra un giorno, una settimana, un mese, oppure mai: «mai» conserva tutto ed è la scelta giusta quando la conservazione è regolata dall'ente. L'elenco contiene numeri chiamati e chiamanti, cioè dati di traffico: il periodo va allineato alla procedura in vigore, non scelto per comodità.

        Il pulsante «Svuota l'elenco» chiede se eliminare solo il pannello aperto o tutto quanto, e dice quante voci sta per eliminare. Lo stesso si può fare dalle impostazioni, senza aprire l'elenco.
        """;

    private static string Segreteria(HotkeyProfile profile) =>
        $"""
        Sul telefono da tavolo i messaggi in segreteria si vedono: c'è una spia che lampeggia. Qui la spia diventa una frase. Quando arrivano messaggi nuovi la voce dice, per esempio, «2 nuovi messaggi in segreteria», e se qualcuno è urgente lo dice subito dopo.

        Lo dice una volta. Il centralino rimanda lo stato della casella ogni pochi minuti anche quando non è cambiato niente, e ripetere la stessa frase a ogni rinnovo la trasformerebbe in un rumore da ignorare: la voce parla di nuovo solo quando i messaggi nuovi aumentano. All'avvio della postazione senti i messaggi lasciati mentre eri via, se ce ne sono.

        Per ascoltarli premi {K(profile, HotkeyCommand.CallVoicemail)}: BlindPhone chiama la segreteria del tuo account. Da lì è una chiamata come le altre. Per muoverti nel menu della casella — «premi 1 per ascoltare» — usa la modalità toni, {K(profile, HotkeyCommand.ToggleDtmfMode)}, e riaggancia con {K(profile, HotkeyCommand.HangUp)}.

        Il numero della segreteria si scrive in Impostazioni, scheda Account SIP, alla voce «Segreteria: numero da chiamare», che si raggiunge con Alt H. Di solito è un codice come asterisco 97: chiedilo a chi amministra il centralino. Molti centralini lo indicano da sé nei loro avvisi, e in quel caso lo trovi già proposto sotto il campo, con il pulsante «Usa il numero proposto». Non entra da solo nel campo: va confermato e salvato, perché su alcuni centralini quel valore non è il numero da comporre. Ogni account ha il suo numero, e quello giusto segue il cambio di account.

        Se premi il tasto della segreteria senza aver impostato il numero, la voce ti dice dove impostarlo e, se il centralino l'ha indicato, quale numero propone.

        Lo stato della casella si legge anche nella finestra, sotto lo stato della registrazione: «Segreteria: 2 nuovi messaggi. 5 messaggi già ascoltati». La riga non parla da sola, per non ripetere l'avviso a ogni rinnovo: la trovi con il cursore virtuale quando la vai a cercare. Compare solo dopo il primo avviso del centralino, perché prima non si sa niente. Con la finestra riposta i messaggi nuovi compaiono nel testo dell'icona nell'area di notifica, e il riepilogo dello stato con {K(profile, HotkeyCommand.AnnounceStatusSummary)} li nomina quando ce ne sono.

        Se gli avvisi non arrivano mai, la scheda Diagnostica dice alla riga «Segreteria» se il centralino accetta la sottoscrizione, se la rifiuta, e se manda gli avvisi da sé. Alcuni centralini non mandano niente finché l'amministratore non associa una casella all'interno.
        """;

    private static string Stato(HotkeyProfile profile) =>
        $"""
        Sono i comandi con cui si riprende il filo, per esempio dopo essersi allontanati dalla postazione. Non cambiano nulla: chiedono soltanto.

        - Riepilogo completo: {K(profile, HotkeyCommand.AnnounceStatusSummary)}. Dice registrazione, chiamata attiva con nome e numero di chi è in linea, chiamate in attesa, coda e stato agente, e i messaggi nuovi in segreteria quando ce ne sono.
        - Durata della chiamata: {K(profile, HotkeyCommand.AnnounceCallDuration)}
        - Qualità della linea e cifratura: {K(profile, HotkeyCommand.AnnounceLineQuality)}
        - Chiamate in coda: {K(profile, HotkeyCommand.AnnounceQueueCount)}
        - Stato agente: {K(profile, HotkeyCommand.AnnounceAgentState)}
        - Ripeti l'ultimo annuncio: {K(profile, HotkeyCommand.RepeatLastAnnouncement)}
        - Zittisci la voce senza annullare nulla: {K(profile, HotkeyCommand.SilenceSpeech)}
        - Stato di un interno: {K(profile, HotkeyCommand.AnnounceExtensionState)}
        - Elenco delle scorciatoie: {K(profile, HotkeyCommand.AnnounceHotkeyList)}

        «Stato di un interno» risponde sul numero che hai digitato nel campo di composizione o sul contatto evidenziato: dice se è libero, occupato o fuori servizio, e ti avverte quando è meglio non passargli una chiamata. È la domanda da fare prima di trasferire. Se lo stato non è ancora noto attende un istante la risposta del centralino, e se non arriva te lo dice invece di tacere.

        «Qualità della linea» dice due cose sulla cifratura, e sono due cose diverse. «Segnalazione cifrata TLS» riguarda chi chiama chi, quando e verso quale interno: è il trasporto configurato nell'account. «Voce cifrata» riguarda il contenuto della conversazione, e si ottiene con SRTP, che è un'altra cosa e si negozia separatamente. Si può avere la prima senza la seconda, ed è anzi la situazione più comune.

        La cifratura della voce si accende da Impostazioni, scheda Account SIP, voce «Cifratura della voce». Tre scelte: «Disabled» lascia la voce in chiaro; «Preferred» la cifra dove la controparte lo consente e, se rifiuta, fa ripartire la chiamata in chiaro dicendotelo, così nessuna telefonata va persa; «Required» non fa la chiamata se la cifratura non è disponibile, né in uscita né in entrata. Parte disattivata: accenderla cambia il modo in cui le chiamate si instaurano, e va provata su una telefonata prima di adottarla in un turno.

        «Ripeti l'ultimo annuncio» serve quando un rumore copre la voce, ed è più utile di quanto sembri: evita di dover ricostruire cosa è successo.

        «Durata della chiamata», {K(profile, HotkeyCommand.AnnounceCallDuration)}, risponde alla domanda «da quanto» e cambia oggetto secondo la situazione: mentre una chiamata squilla ti dice da quanto sta squillando, mentre parli da quanto dura la conversazione contata dalla risposta, senza nessuno in linea da quanto sei in servizio. Non è un tasto con tre significati: è la stessa domanda applicata a quello che hai davanti.

        Lo squillo viene prima di tutto il resto, ed è l'unico tempo che scade: una chiamata che squilla da tre secondi e una che squilla da venticinque non chiedono la stessa cosa, perché la seconda sta per essere ritirata dal centralino o abbandonata da chi chiama. Se stai già parlando e ne arriva un'altra, senti tutti e due i tempi, ciascuno con la sua parola davanti.

        In pausa non serve chiederlo: qualunque tasto ti dice già da quanto dura la pausa.

        Il tempo in servizio è al netto delle pause, e si vede anche a schermo in alto a destra. Durante la pausa quell'orologio si ferma e ne parte un altro, che conta lo stacco.
        """;

    private static string Voce(HotkeyProfile profile) =>
        $"""
        BlindPhone parla in due modi diversi, e vale la pena distinguerli.

        Con uno screen reader in esecuzione, gli annunci arrivano tramite le notifiche di sistema e li pronuncia lui, con la tua voce e la tua velocità.

        Senza screen reader, BlindPhone parla con una voce propria, che si può mandare su un dispositivo audio diverso da quello della conversazione: è la configurazione che evita di sentire la voce del sistema nello stesso orecchio in cui parla l'interlocutore. Il dispositivo si sceglie in Impostazioni, scheda Audio, «Voce degli annunci»; se non ne scegli uno, la voce esce dal dispositivo predefinito di Windows.

        Se ti capita di sentire ogni annuncio due volte, da due voci diverse, togli la spunta a «Fai parlare BlindPhone con la sua voce» in Impostazioni, scheda Accessibilità. Il cambiamento vale subito, senza riavviare.

        Oltre alla voce ci sono i segnali acustici, brevi e riconoscibili: chiamata in arrivo, chiamata risposta, comando rifiutato, collegamento perduto. Passano anche quando la voce tace, che è il motivo per cui esistono. Si possono posizionare nello spazio stereo per famiglia di evento: coda a sinistra, chiamata al centro, linea a destra.

        Se i segnali che accompagnano gli annunci ti sembrano di troppo, togli la spunta a «Riproduci i segnali acustici». Restano quelli che sono l'unica notizia di qualcosa: la suoneria, i toni di libero, di occupato e di numero inesistente, la registrazione perduta, il promemoria della chiamata in attesa e il comando rifiutato.

        Se hai un display braille, la riga di stato viene aggiornata con la stessa informazione degli annunci, in forma compatta. Se ti copre la riga che stai leggendo, togli la spunta a «Aggiorna la riga di stato sul display braille»: il braille dello screen reader resta com'è. Le due spunte valgono subito, senza riavviare.

        Ripeti l'ultimo annuncio con {K(profile, HotkeyCommand.RepeatLastAnnouncement)}, interrompi la voce con {K(profile, HotkeyCommand.SilenceSpeech)}.
        """;

    private static string Finestra(HotkeyProfile profile) =>
        $"""
        Chiudendo la finestra con la X BlindPhone non si spegne: resta in servizio nell'area di notifica, continua a ricevere chiamate e resta registrato al centralino. È deliberato, perché un softphone chiuso per sbaglio si manifesta come chiamanti che squillano a vuoto, e non c'è nulla che te lo faccia notare.

        Alt F4 invece chiude davvero, come in qualunque altro programma. Il gesto che conosci fa quello che ti aspetti: se vuoi spegnere BlindPhone, quello è il tasto.

        - Chiudi BlindPhone: Alt F4, oppure {K(profile, HotkeyCommand.QuitApplication)}
        - Riapri la finestra da qualunque programma: {G(profile, HotkeyCommand.ShowWindow)}
        - Raggiungi l'icona da tastiera: Windows B, poi il tasto applicazione oppure Maiusc F10 per il menu, con «Apri BlindPhone», «Ricerca aggiornamenti», «Impostazioni» ed «Esci». «Ricerca aggiornamenti» cerca subito e, se trova una versione nuova, apre la finestra delle novità; «Impostazioni» apre il pannello senza riaprire la finestra principale

        Se esci mentre una chiamata è in corso ti viene chiesta conferma, perché uscendo cadrebbe. Vale per tutti e due i modi di uscire.

        Se non trovi la finestra e riapri il collegamento sul desktop non parte una seconda copia: torna davanti quella già in esecuzione, e la voce te lo dice. Due copie registrerebbero lo stesso interno sul centralino, e le chiamate arriverebbero a una sola delle due, non sempre la stessa.

        Quando arriva una chiamata la finestra torna davanti da sola. È l'unico caso in cui si muove senza che tu glielo abbia chiesto, e serve perché su una finestra riposta i comandi locali non arrivano. Se preferisci non essere interrotto mentre lavori in un altro programma, disattivalo da Impostazioni, scheda Accessibilità, sezione Finestra e area di notifica: per rispondere ti restano le scorciatoie globali.

        Le scorciatoie globali funzionano anche con BlindPhone in secondo piano. Se una non risponde, un altro programma l'ha già registrata nel sistema: BlindPhone lo segnala quando succede, e puoi assegnarne un'altra.
        """;

    /// <summary>
    /// Come si passa fra le finestre di BlindPhone senza ALT+TAB.
    /// </summary>
    /// <remarks>
    /// Spiega anche il giro con il modificatore tenuto giù, perché è il punto in cui il
    /// comando si comporta in modo diverso da una semplice «finestra successiva»: chi
    /// non lo sa preme due volte e lasciando il tasto fra una pressione e l'altra torna
    /// sempre alla stessa finestra.
    /// </remarks>
    private static string PassareFraLeFinestre(HotkeyProfile profile) =>
        $"""
        Oltre alla finestra principale BlindPhone ne apre altre: la rubrica, la guida, le ultime chiamate, i messaggi. Alt Tab le mescola con quelle di tutti gli altri programmi; per passare solo fra quelle di BlindPhone c'è un comando apposta, che funziona da qualunque sua finestra.

        - Passa alla finestra successiva di BlindPhone: {K(profile, HotkeyCommand.NextWindow)}
        - Passa alla finestra precedente di BlindPhone: {K(profile, HotkeyCommand.PreviousWindow)}

        Funziona come Alt Tab. Premuto e lasciato, riporta alla finestra in cui eri prima: dalla rubrica alla principale, e di nuovo alla rubrica. Per andare oltre, tieni giù il modificatore e ripremi il tasto; con la combinazione predefinita, tieni giù Alt e premi più volte F6. Le finestre arrivano una dopo l'altra, dalla più recente, e l'ordine non cambia finché non lasci il modificatore. Aggiungendo Maiusc torni indietro di una, se l'hai superata. Lasciato il modificatore, resti nella finestra in cui sei arrivato.

        Quando la finestra viene davanti lo screen reader ne legge il titolo, e la voce di BlindPhone aggiunge a che punto del giro sei, per esempio finestra 2 di 3. Senza screen reader il titolo lo dice lei.

        Una finestra ridotta a icona torna alla sua grandezza. La finestra principale riposta nell'area di notifica non è nel giro: si riapre con {G(profile, HotkeyCommand.ShowWindow)}.

        Se è aperta una finestra che chiede una risposta, come le impostazioni, le altre restano bloccate finché non la chiudi: il comando ti riporta su quella e te lo dice. Se è aperta una sola finestra, la voce dice che non ce ne sono altre.

        Il comando non esce mai da BlindPhone, e funziona anche in desktop remoto, dove Alt Tab spesso passa al computer locale. Si riassegna come gli altri, dalla scheda Tasti rapidi.
        """;

    private static string CambiareTasti(HotkeyProfile profile) =>
        $"""
        Ogni comando è riassegnabile, da Impostazioni, scheda Tasti rapidi.

        Ci sono due ambiti indipendenti. Locale vale con BlindPhone in primo piano. Globale vale anche quando stai lavorando in un altro programma.

        Nell'elenco dei comandi:

        - Frecce su e giù cambiano comando
        - Frecce destra e sinistra passano fra combinazione locale e globale
        - Invio riassegna quella della colonna su cui ti trovi
        - Canc la toglie
        - Backspace la riporta al valore predefinito, senza toccare le altre

        Gli stessi comandi sono pulsanti sotto l'elenco: Riassegna, Alt A; Rimuovi, Alt M; Torna al predefinito, Alt N. Ripristina tutti i predefiniti, Alt D, riporta invece ai valori di BlindPhone l'intero profilo.

        La combinazione non si scrive, si preme: si apre un'area che cattura tutti i tasti e li rilegge a ogni pressione, così senti subito cosa hai registrato. Per uscire dall'area e confermare si preme Tab, che per questo è l'unico tasto non assegnabile.

        Finché l'area è aperta le scorciatoie globali di BlindPhone sono sospese: puoi premere anche quelle, per spostarle da un comando all'altro, ma in quel momento non rispondono. Le combinazioni tenute da altri programmi invece non arrivano: se ne premi una, l'area ti dice che non le è arrivata.

        Prima di accettare, BlindPhone controlla quattro cose: che la combinazione non sia riservata da Windows; che, se è globale, nessun altro programma l'abbia già registrata, provandola subito presso Windows; che non sia già di un altro suo comando, anche nell'altro ambito, perché una globale vale anche con BlindPhone in primo piano e spegnerebbe la locale di un altro comando sugli stessi tasti; e che non sia una di quelle che NVDA o JAWS usano di continuo. Le prime due rifiutano la combinazione; nelle altre decidi tu, e se confermi la combinazione viene tolta al comando che l'aveva.

        Le modifiche valgono solo dopo «Salva la configurazione dei tasti», che offre quattro strade: aggiornare il profilo in uso, crearne uno nuovo, esportarlo su file per un'altra postazione, oppure produrre la scheda dei tasti in testo, da leggere o stampare in braille.

        Un profilo è una mappa completa dei tasti. Serve a due cose: turni diversi sulla stessa postazione, e chi arriva da un altro softphone e vuole ritrovare le proprie abitudini. «Standard» e «Solo primo piano» sono forniti con il prodotto e non si sovrascrivono: modificandoli si salva una copia.

        L'elenco completo delle combinazioni assegnate è l'ultimo argomento di questa guida. A voce lo leggi con {K(profile, HotkeyCommand.AnnounceHotkeyList)}.
        """;

    private static string Impostazioni(HotkeyProfile profile) =>
        $"""
        Le impostazioni si aprono con {K(profile, HotkeyCommand.OpenSettings)}. Le schede stanno in un elenco a sinistra, divise in cinque gruppi, e Control Tab le percorre in quest'ordine: Collegamento, con Account SIP, Rete, Centralino e Configurazione; Dispositivi, con Audio e Cuffia; Lavoro, con Chiamate, Colleghi e Rubrica; Voce e tastiera, con Accessibilità e Tasti rapidi; Assistenza, con Diagnostica. I nomi dei gruppi si vedono ma non si leggono: non sono schede. Alt più la lettera sottolineata porta direttamente a un campo. Salva e Annulla restano sempre in fondo alla finestra.

        Cerca un'impostazione. Se sai che cosa cerchi ma non dove sta, Alt Z porta al campo di ricerca in cima alla finestra, e così anche Control F. Scrivi una parola, per esempio STUN o suoneria: alla prima pausa senti quante impostazioni corrispondono. Invio va alla prima, freccia giù scorre le proposte, e Invio su una proposta apre la scheda giusta, apre la sezione se è chiusa e porta il cursore sul campo. Esc cancella la ricerca.

        Account SIP. È quello che fa funzionare il telefono: interno, password e indirizzo del centralino, forniti da chi amministra il centralino. Finché non è compilato, BlindPhone parte in modalità simulata: tutti i comandi funzionano ma nessuna telefonata parte davvero. Viene detto all'avvio, perché è l'unico caso in cui tutto sembra a posto e non lo è. I campi sono divisi in quattro gruppi — Identità, Centralino, Lavoro agile, Segreteria — e lo screen reader dice il nome del gruppo quando ci entri. Nel Lavoro agile c'è anche «Accetta chiamate solo dal centralino»: da casa ferma le chiamate fantasma, gli squilli di notte da numeri senza senso che arrivano da Internet. Le voci che si toccano di rado stanno nella sezione Avanzate, chiusa all'apertura: server di registrazione e server di riserva, durata della registrazione, proxy in uscita, nome visualizzato, numero presentato, come mandare i toni dei tasti, le regole di composizione, la deviazione e l'ordine dei codec. Si apre con la barra spaziatrice, e Alt R, Alt X, Alt U e Alt G la aprono da soli e portano al loro campo; per le altre voci cerca la parola con Alt Z, per esempio «riserva», «toni», «prefisso» o «deviazione». Il pulsante «Verifica la registrazione», Alt F, resta sempre in fondo alla scheda.

        Server di riserva. Se l'ente ha un secondo server, scrivilo in «Server di registrazione di riserva». Quando il principale non risponde per due volte di seguito, BlindPhone passa sulla riserva e lo dice; ogni cinque minuti controlla se il principale è tornato, e appena risponde ci ritorna. La password è la stessa dell'account: salvando, la autorizzi anche per quel server.

        Regole di composizione. Valgono per i numeri esterni, cioè quelli più lunghi di quanto dice la scheda Chiamate. Il prefisso per la linea esterna, di solito lo zero, viene aggiunto da solo a ogni numero esterno, anche a quelli della rubrica. Per i numeri scritti con il più scegli se lasciarli così, togliere il 39 a quelli italiani, o mettere 00 al posto del più. Nei numeri vietati scrivi un prefisso per riga, per esempio 899 per i numeri a sovrapprezzo: la chiamata e il trasferimento non partono, e la voce dice perché. Gli interni non vengono mai bloccati. Senti sempre il numero come l'hai scritto.

        Codec. Nell'elenco dei codec, in fondo alle Avanzate, c'è anche Opus, spento: voce piena e la migliore tenuta sulle reti che perdono pacchetti, da casa e in VPN, perché un pacchetto perso si ricostruisce invece di diventare silenzio. Attivalo solo se il centralino lo accetta, e provalo con una chiamata interna e una esterna: se il centralino lo converte verso le linee esterne non migliora niente, e conviene lasciarlo dopo G.722. Con Opus attivo la durata dei pacchetti, nella scheda Audio, deve essere un multiplo di 5 millisecondi. Nella scheda Diagnostica, durante una chiamata in Opus, la riga «Pacchetti persi e ricostruiti» dice quanti ne ha perso la rete e quanti sono stati salvati.

        Deviazione. Con i codici del centralino e il numero di un collega, il tasto rapido «Deviazione dell'interno» chiede al centralino di deviare le tue chiamate, e la seconda pressione la toglie. Il tasto non ha una combinazione predefinita: assegnala nella scheda Tasti rapidi. La deviazione resta attiva anche a programma chiuso, e finché c'è la voce la ricorda all'avvio e alla fine di ogni pausa.

        Rete. La porta SIP della postazione e l'intervallo delle porte per l'audio, quando la rete dell'ente filtra il traffico per porta o gli dà la precedenza. Valgono per tutti gli account; lasciali a zero se nessuno te li ha indicati.

        Centralino. Il collegamento all'API serve a vedere le chiamate in coda, la presenza degli interni e la rubrica del centralino. Se il centralino non espone l'API, togli la spunta: telefonare, rispondere e trasferire continuano a funzionare, e il sistema smette di segnalare un guasto che non esiste.

        Configurazione. Serve a chi prepara le postazioni: esporta questa configurazione in un pacchetto da applicare alle altre, e blocca le impostazioni che l'operatore non deve cambiare.

        Audio. Quattro vie separate: microfono, conversazione, suoneria, annunci. Assegnare dispositivi diversi è la configurazione che fa più differenza nell'uso quotidiano, perché evita che la voce degli annunci e la suoneria finiscano nello stesso orecchio dell'interlocutore. Dalla via «suoneria» escono il segnale di chiamata in arrivo, gli eventi di coda e gli allarmi; dalla «conversazione» escono la voce dell'interlocutore e i riscontri di quello che hai appena fatto. Sotto la scelta del microfono c'è il Guadagno del microfono, in decibel da meno 12 a più 18: zero lascia la voce com'è, freccia su o giù sposta di 1, Pagina su e Pagina giù di 6, e ogni 6 decibel la voce raddoppia. È l'unico cursore che vale mentre lo sposti, anche sulla chiamata in corso, così puoi chiedere all'interlocutore se ti sente meglio; se chiudi senza salvare torna com'era. Sotto ogni dispositivo d'uscita c'è il suo volume: Volume della conversazione, Volume di suoneria e segnali di coda, Volume della voce degli annunci. Sono cursori da 10 a 100 per cento, e ci arrivi con Tab dal dispositivo: freccia su o destra alza di 5, freccia giù o sinistra abbassa di 5, Pagina su e Pagina giù spostano di 20, Inizio e Fine portano al minimo e al massimo. Non scendono sotto il 10 per cento, perché una suoneria muta fa perdere le chiamate. Il volume degli annunci regola la voce di BlindPhone, non quella dello screen reader, che si regola dallo screen reader stesso. Dispositivi e volumi valgono da subito, senza riavviare, e il volume della conversazione anche sulla chiamata in corso — solo il dispositivo di una chiamata già cominciata non cambia. Se il dispositivo scelto non risponde, per esempio perché gli altoparlanti sono in standby, quel suono si ripete subito sul dispositivo predefinito e lo senti annunciare; appena il tuo dispositivo torna, BlindPhone torna a usarlo da solo, senza riavviare. Qui stanno anche la scelta della suoneria e la regolazione del buffer audio. Nell'elenco Suoneria delle chiamate esterne, Alt N, trovi tre suonerie di BlindPhone, tutte allo stesso volume, e la Suoneria 3 è quella di partenza; poi il segnale breve di BlindPhone, di un quarto di secondo, e Personalizzata, che abilita il campo del file e il pulsante Scegli. Ascolta la suoneria, Alt T, fa sentire la scelta sul dispositivo della suoneria prima di salvare. La suoneria personalizzata si legge quando salvi: se il file non si legge come audio il pannello te lo dice subito e le chiamate squillano con la Suoneria 3, e di un file più lungo di 30 secondi suonano i primi 30. Sotto c'è la Suoneria delle chiamate degli interni, Alt H, con le stesse scelte, il suo file e Ascolta la suoneria degli interni, che raggiungi con Tab: di partenza è la Suoneria 1, e sono interni i numeri con non più cifre della soglia della scheda Chiamate, senza il più davanti. Se prima di questa versione avevi cambiato la suoneria, gli interni suonano come le chiamate esterne finché non ne scegli un'altra. L'ordine dei codec invece è dell'account: sta in Account SIP, sezione Avanzate.

        Cuffia. I pulsanti della cuffia che rispondono e chiudono, la scelta della cuffia se ne colleghi più di una, e il ripiego sul tasto Play e pausa per le cuffie che non hanno altro. Vale subito, senza riavviare. Vedi l'argomento dedicato.

        Chiamate. Modalità del tasto di trasferimento, tempo di attesa della consultazione, conferme, avviso della registrazione e durata dell'elenco delle ultime chiamate.

        Colleghi. Gli interni dei colleghi di cui vuoi sapere se sono alla postazione, uno per riga, e ogni quanto verificarlo.

        Rubrica. Importazione da file CSV e da backup di banca dati, con scelta della tabella, abbinamento delle colonne e anteprima; collegamento a SQL Server, alla directory LDAP o Active Directory e ai contatti di Outlook classico.

        Accessibilità. Modalità di interazione — standard o semplificata da tastierino, vedi l'argomento dedicato — voce, quantità di dettaglio, lettura dei numeri, segnali acustici, braille, e la sezione Finestra e area di notifica. Qui c'è anche «Mostra i tasti rapidi sui pulsanti», Alt R: scrive accanto a ogni comando della finestra principale il tasto che lo esegue, per esempio F3 accanto a Riaggancia. Serve a chi guarda lo schermo, come un collega che ti affianca: lo screen reader la scorciatoia la dice comunque, nella descrizione del pulsante.

        Tasti rapidi. Vedi l'argomento dedicato.

        Diagnostica, nel gruppo Assistenza. Il dettaglio del registro, il riepilogo da mandare all'assistenza, lo spazio su disco, la segnalazione di un problema, le statistiche d'uso, gli aggiornamenti e i certificati del centralino.

        Statistiche d'uso, nella scheda Diagnostica. Sono accese di partenza: la casella «Invia statistiche d'uso anonime», Alt T, le spegne e le riaccende. Che cosa mandano, e soprattutto che cosa non mandano mai, lo dice l'argomento dedicato.

        Aggiornamenti, nella scheda Diagnostica. All'avvio BlindPhone guarda se è uscita una versione più recente nella cartella dei download del portale, o in quella indicata da chi amministra la postazione; se il campo dell'indirizzo è vuoto vale il portale. Per non cercarli togli la spunta a «Proponi gli aggiornamenti automatici all'avvio», Alt O. Quando la trova, appena non ci sono chiamate e nessun'altra finestra è aperta, si apre la finestra dell'aggiornamento: leggi che versione è e cosa porta di nuovo, e scegli. «Scarica e installa ora», Alt O, scarica il pacchetto e avvia subito l'installazione, chiudendo BlindPhone. «Scarica e installa successivamente», Alt S oppure Invio, lo scarica in sottofondo mentre continui a lavorare, e al prossimo avvio ti chiede se installarlo: rispondi «Sì, installa adesso», Alt S, oppure «No, più tardi», Invio o Esc, e allora te lo richiede all'avvio dopo. «Annulla», Esc, non scarica niente e te lo ripropone al prossimo avvio. Intanto resta il pulsante Aggiornamento disponibile nella barra dei comandi della postazione, in alto, per riaprire la finestra quando vuoi. L'installazione è la stessa procedura della prima volta, con la richiesta di consenso di Windows. Se il server non risponde non succede nulla e la cosa resta nel registro; un aggiornamento già scaricato ti viene proposto lo stesso.

        Tutto quello che salvi vale subito, senza riavviare BlindPhone. L'unica cosa che aspetta è una modifica all'account SIP o al buffer audio fatta mentre sei in linea: per applicarla il telefono rifà la registrazione al centralino, e la chiamata cadrebbe. Te lo dice, e la applica da solo appena chiudi; subito dopo senti la nuova registrazione.
        """;

    /// <summary>
    /// Le statistiche d'uso: accese di partenza, che cosa parte, che cosa no, chi le
    /// riceve, come si spengono.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>L'elenco di che cosa parte non è scritto qui</b>: lo legge dal catalogo, dalla
    /// frase che accompagna ogni evento. È lo stesso principio della scheda dei tasti —
    /// la guida e il programma non possono dire cose diverse — e qui conta di più,
    /// perché è l'unico posto in cui l'operatore legge che cosa parte.
    /// </para>
    /// <para>
    /// <b>Fa da informativa per il server dell'autore</b>, ed è l'unica: dal 12
    /// dicembre 2026 non c'è più la domanda del primo avvio, e le statistiche partono
    /// accese. Titolare, finalità, base, chi tratta i dati per lui, per quanto
    /// tempo, come si esercitano i diritti. Con un altro server l'informativa la dà chi
    /// lo gestisce, e il testo lo dice. Vedi <c>CONFORMITA-PA-ITALIANA.md</c>, §7.2.
    /// </para>
    /// </remarks>
    private static string Statistiche() =>
        $"""
        Le statistiche d'uso servono a chi sviluppa BlindPhone per sapere quante postazioni lo usano e quali funzioni servono davvero.

        Sono accese di partenza. BlindPhone le accende da sé una volta sola: alla prima apertura, oppure al primo avvio dopo l'aggiornamento che le ha rese accese di partenza, anche se prima le avevi spente. Quando lo fa te lo dice. Da quel momento decidi tu: se le spegni restano spente.

        Si spengono e si riaccendono da Impostazioni, scheda Diagnostica, con la casella «Invia statistiche d'uso anonime», Alt T. La riga sotto la casella dice a quale server vanno, o che un server non c'è.

        Che cosa parte. Ogni postazione ha un identificativo fatto di lettere a caso, che non dice niente della macchina né di chi la usa. Con lui partono queste cose, e nessun'altra.

        {string.Join("\n\n", TelemetryCatalog.All.Select(evento => evento.Description))}

        Che cosa non parte mai. Numeri di telefono, nomi, interni, indirizzi SIP, il contenuto della rubrica, il nome del centralino, il testo degli errori. E nemmeno quante chiamate fai o a che ora: ogni cosa porta il giorno e non l'ora, e i comandi arrivano il giorno dopo senza dire quante volte li hai usati.

        Quando parte. Qualche minuto dopo l'avvio, a gruppi, e mai durante una chiamata. Se il server non risponde non succede niente: si riprova più tardi, e la cosa resta nel registro.

        Chi le riceve. Di partenza vanno a {TelemetryDefault.AuthorServerHost}, il server di {AuthorName}, autore di BlindPhone, che le passa a PostHog Cloud, il servizio di statistiche della società statunitense PostHog, nella sua regione europea: gli eventi stanno in Germania. Prima di passarle, il server dell'autore toglie l'indirizzo di rete della postazione. Se chi amministra la postazione ha indicato un altro server, la riga sotto la casella ne dice il nome: le riceve chi gestisce quel server, l'informativa che segue non vale, e te la deve dare lui.

        Informativa, per il server dell'autore. Titolare: {AuthorName}, autore di BlindPhone, che si raggiunge a {AuthorEmail}. Perché: sapere quali funzioni si usano, per decidere che cosa migliorare. Su quale base: l'interesse legittimo dell'autore a migliorare il programma, con dati ridotti al minimo che non dicono chi sei e non misurano il tuo lavoro. Puoi opporti quando vuoi, senza nessuna conseguenza: basta togliere la spunta. Chi le tratta per conto dell'autore: PostHog, che le conserva nella regione europea ma, secondo il suo accordo sul trattamento dei dati, può trattarle anche negli Stati Uniti, con le garanzie previste dalla legge europea. Per quanto tempo: quello fissato dal piano di PostHog, un anno con il piano gratuito. I tuoi diritti: puoi chiedere all'autore quali dati ci sono, e farli correggere o cancellare. Per farli trovare serve l'identificativo della postazione, che sta nel file telemetria.json, nella cartella dei dati di BlindPhone: copialo prima di spegnere le statistiche, perché spegnendole la postazione lo dimentica. Puoi anche rivolgerti al Garante per la protezione dei dati personali.

        Spegnerle. Togli la spunta e salva: la postazione dimentica il proprio identificativo e quello che non era ancora partito, e le statistiche restano spente. Quello che è già arrivato resta sul server, finché non ne chiedi la cancellazione. Se la casella non si lascia cambiare, la scheda è bloccata dall'amministratore: la decisione è dell'ente, ed è a chi amministra che va chiesto.
        """;

    /// <summary>
    /// Licenza, garanzie e contatti dell'autore.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Raccoglie quello che diceva l'avviso di versione beta</b>, oggi spento: era
    /// l'unico punto in cui il programma dichiarava di non offrire garanzie e di non
    /// dover essere l'unico mezzo per le chiamate di emergenza. Vedi
    /// <c>App.AvvisoBetaAllAvvio</c>. Qui si trova quando serve, senza fermare l'avvio.
    /// </para>
    /// <para>
    /// L'indirizzo dell'autore è accompagnato da un avvertimento sui registri: chi scrive
    /// per un guasto è tentato di allegare il pacchetto per l'assistenza, che porta i
    /// numeri chiamati, e la decisione di mandarlo fuori dall'ente non è sua.
    /// </para>
    /// </remarks>
    private static string Licenza(HotkeyProfile profile) =>
        $"""
        BlindPhone è software libero, distribuito con la GNU General Public License, versione 3, nella forma GPL-3.0-only. Puoi usarlo, studiarlo, modificarlo e ridistribuirlo. Chi distribuisce una versione modificata deve pubblicarne il sorgente con la stessa licenza. Il testo integrale è nel file LICENSE, che accompagna il codice sorgente su github.com/stefo92/BlindPhone, ed è quello che fa fede.

        Nessuna garanzia. Il programma è fornito così com'è, senza garanzia di alcun tipo, nei limiti consentiti dalla legge: lo dicono le sezioni 15 e 16 della licenza. È una versione di prova, e non va usato come unico mezzo per le chiamate di emergenza: tieni disponibile un telefono che non dipenda da questo programma.

        Insieme a BlindPhone viaggia la libreria di NV Access che serve a parlare con NVDA. Ha una licenza sua, la LGPL 2.1, e il suo testo sta accanto alla libreria.

        L'autore. BlindPhone è scritto da {AuthorName}, che ne detiene i diritti. Per segnalare un problema, proporre una modifica o chiedere informazioni, scrivi a {AuthorEmail}.

        Prima di allegare qualcosa a quel messaggio, pensa ai dati. Il pacchetto per l'assistenza, che si prepara con {K(profile, HotkeyCommand.SendSupportPackage)}, contiene i registri con i numeri chiamati e chiamanti: mandalo fuori dall'ente solo se chi ne è responsabile lo consente. Una descrizione con parole tue, invece, si manda sempre.
        """;

    private static string Problemi(HotkeyProfile profile) =>
        $"""
        Il telefono non squilla e non parte nessuna chiamata. Controlla la registrazione con {K(profile, HotkeyCommand.AnnounceStatusSummary)}. Se dice «modalità simulata», l'account SIP non è configurato: apri le impostazioni con {K(profile, HotkeyCommand.OpenSettings)}, scheda Account SIP.

        L'interlocutore mi sente a scatti, o io sento a scatti. Impostazioni, scheda Audio, sezione Regolazione del buffer audio: aumenta il cuscinetto. I tre valori preimpostati coprono quasi tutti i casi: rete locale, prudente, rete disturbata. Se invece ti accorgi di sovrapporti all'interlocutore, il cuscinetto è troppo alto.

        Sento l'interlocutore troppo piano o troppo forte, oppure la suoneria è troppo alta. Impostazioni, scheda Audio: sotto ogni dispositivo d'uscita c'è il suo cursore del volume, che si regola con le frecce: ogni freccia cambia il volume della stessa quantità, e a 50 si sente circa la metà. Il volume cambia mentre sposti il cursore, anche sulla chiamata in corso, senza salvare; fuori dalle chiamate, mezzo secondo dopo l'ultima freccia, un segnale breve fa sentire il nuovo livello. Salva per tenerlo: se chiudi senza salvare torna com'era. Il pulsante del suono di prova fa sentire conversazione, suoneria e voce degli annunci, ciascuna sul suo dispositivo e al livello del suo cursore.

        L'interlocutore mi sente piano, oppure sente il rumore dietro di me. Impostazioni, scheda Audio. Subito sotto la scelta del microfono c'è il Guadagno del microfono: alzalo di qualche decibel con la freccia su e chiedi all'interlocutore se ti sente meglio, perché vale subito, anche sulla chiamata in corso. Alza la voce, ma anche il rumore di fondo. Se il commento sotto il cursore dice che in Windows il microfono è silenziato o basso, correggi prima lì, dalle impostazioni audio di Windows: è la causa più frequente, e il guadagno di BlindPhone non la ripara. Poco più sotto c'è la sezione Elaborazione del microfono. Il controllo automatico del livello alza la voce se parli piano e la abbassa se parli forte. La riduzione del rumore ambientale attenua ventole, ronzii e aria condizionata. Sono spente di partenza e si applicano subito, anche sulla chiamata in corso: accendile una alla volta e chiedi all'interlocutore se sente la differenza. La riduzione agisce soprattutto fra una parola e l'altra, quindi mentre parli il rumore resta, e ai livelli alti la voce diventa meno naturale: parti da leggera. Aggiunge circa sedici millisecondi di ritardo a quello che dici.

        Sento gli annunci due volte. Impostazioni, scheda Accessibilità: togli la spunta a «Fai parlare BlindPhone con la sua voce». Gli annunci continuano ad arrivare dallo screen reader.

        Una impostazione non si lascia cambiare. La postazione è configurata dall'amministratore: le schede bloccate lo dicono nel titolo — «Account SIP (bloccata)» — e restano leggibili, così puoi comunque riferire come è configurata quando chiami l'assistenza. Il messaggio che senti aprendo le impostazioni dice a chi rivolgersi. Se hai la password dell'amministratore, il pulsante «Sblocca o riblocca» le apre per questa sessione soltanto.

        Chi chiamo mi richiama sulla postazione invece che al centralino. In Impostazioni, scheda Account SIP, c'è «Numero presentato in uscita»: indica lì il recapito pubblico dell'ente e chi riceve le tue chiamate vedrà quello al posto del tuo interno. Verifica con una chiamata di prova verso un telefono di cui vedi il display, perché l'ultima parola è del centralino: quasi tutti sostituiscono il numero dichiarato da un interno con quello configurato per quell'interno, ed è una protezione contro la falsificazione del chiamante, non un difetto. Se la prova mostra ancora l'interno, l'autorizzazione va data dall'amministratore del centralino.

        Il pulsante della cuffia non fa niente. Apri Impostazioni, scheda Cuffia, e premi il pulsante: la riga di stato dice se è arrivato. Se non arriva niente, la cuffia non ha il pulsante telefonico o non è quella scelta nell'elenco; se la scheda dice che non ne ha trovata nessuna, la cuffia manda solo il tasto Play e pausa, e puoi accendere il ripiego nella stessa scheda. Se arriva e non succede niente, in quel momento il pulsante non ha niente da fare: a riposo, per esempio, si sente il segnale di comando rifiutato.

        Un tasto non fa niente. Verifica che sia ancora assegnato: {K(profile, HotkeyCommand.AnnounceHotkeyList)} legge le combinazioni attive. Se è una combinazione globale, può essere occupata da un altro programma. Se è un tasto singolo senza modificatori, mentre il cursore è nel campo di composizione serve a comporre il numero e non esegue il comando: è normale, e in quel caso vale la versione con i modificatori.

        La coda non c'è. Richiede il collegamento all'API del centralino, che a sua volta richiede un piano di licenza adeguato. Se il collegamento è disattivato nelle impostazioni la sezione viene tolta dalla finestra: è una scelta di configurazione e non un guasto, e si rimette spuntando «Collega BlindPhone all'API del centralino» in Impostazioni, scheda Centralino.

        Mi chiede se fidarmi di un certificato. Succede quando il centralino presenta un certificato che Windows non riesce a verificare: nella maggior parte degli enti è normale, perché il certificato è emesso internamente e non da un'autorità pubblica. Prima di scegliere «fidati sempre», fatti dettare l'impronta da chi amministra il centralino e confrontala con quella che ti viene letta: è l'unico controllo vero che si può fare. Se non ti aspettavi il messaggio, o se l'impronta non corrisponde, scegli «non fidarti». Se il certificato del centralino è cambiato per un motivo legittimo, da Impostazioni, scheda Diagnostica, c'è «Dimentica i certificati approvati» che riporta la domanda.

        Segnalare un problema. {K(profile, HotkeyCommand.SendSupportPackage)} apre la segnalazione: scrivi con parole tue che cosa è successo, e BlindPhone prepara un solo file con la tua descrizione, il riepilogo dello stato, gli errori registrati e i registri recenti. Poi lo manda al recapito dell'assistenza configurato, oppure — se non ce n'è uno — lo salva sul desktop e apre la cartella.

        La descrizione è la parte più utile e l'unica che solo tu puoi scrivere. «Succede quando trasferisco mentre ho una seconda chiamata in attesa» indirizza la ricerca in un modo che nessun contatore può fare. Anche una riga basta.

        Attenzione ai dati personali: i registri riportano i numeri chiamati e chiamanti. Sono dati di traffico e vanno mandati solo a chi è autorizzato a trattarli. Il riepilogo invece non contiene password né credenziali.

        Se BlindPhone si è chiuso da solo o ha segnalato un errore, il rapporto viene registrato da solo e resta sulla postazione. Al riavvio successivo la voce te lo dice e ti ricorda con quale tasto mandarlo: è quello che permette di segnalare un guasto capitato ieri pomeriggio, di cui altrimenti non resterebbe traccia.

        Da riferire all'assistenza senza inviare nulla. Apri {K(profile, HotkeyCommand.OpenDiagnostics)}: il pannello di diagnostica prepara il riepilogo dello stato — versione, configurazione, telefono, audio e contatori — che si copia negli appunti o si salva su file.

        Il registro è già al massimo dettaglio. In questa versione di prova BlindPhone parte con la modalità debug attiva e il registro su «tutto»: annota il dettaglio interno, i contatori del percorso audio e i messaggi scambiati con il centralino. È voluto — un difetto che si presenta una volta ogni tre giorni si indaga soltanto se il registro c'era già quando è successo, e accenderlo dopo la segnalazione significa chiedere di riprodurre un guasto che non si riproduce a comando.

        Il prezzo, e come cambiarlo. A questo livello il file cresce di decine di megabyte per turno e contiene i numeri chiamati e chiamanti per intero. Se la policy dell'ente lo richiede, da Impostazioni, scheda Diagnostica, si abbassa il dettaglio e si spegne la modalità debug: la scelta viene conservata e non torna indietro da sola. Regola anche i giorni di conservazione nello stesso pannello.

        Dove stanno i registri. Nella cartella dei dati dell'applicazione, sotto «log», conservati per il numero di giorni impostato nel pannello. Contengono i comandi premuti e lo stato su cui hanno agito, ed è quello che permette di distinguere «il tasto non è arrivato» da «è arrivato e non c'era nulla da fare». Contengono anche i numeri chiamati, quindi vanno trattati come documenti con dati personali.

        Il disco si sta riempiendo. Nella stessa scheda Diagnostica, in fondo, «Calcola lo spazio recuperabile» ti dice quanto occupano i file che BlindPhone può buttare, e «Libera spazio su disco» li elimina dopo averteli elencati uno per uno. Spariscono i registri dei giorni scorsi, le copie anonimizzate, i rapporti di errore già segnalati e i pacchetti di aggiornamento già scaricati. Non si toccano la configurazione, la rubrica, l'elenco delle chiamate, le registrazioni e il registro di oggi.

        Pensaci prima di premerlo dopo una segnalazione: i registri eliminati non tornano, e se il guasto è di venerdì il registro di venerdì è l'unica traccia che ne resta. Il pulsante serve quando il disco è pieno, non come pulizia di routine — a quella pensano già i giorni di conservazione.
        """;

    private static string LavoroAgile(HotkeyProfile profile) =>
        $"""
        Da casa la postazione lavora dietro il router, e a volte dietro una VPN che porta in ufficio solo una parte del traffico. Le chiamate funzionano come in sede, con due differenze possibili.

        La voce dell'interlocutore non arriva. Tu parli e dall'altra parte ti sentono, ma tu senti silenzio. Dopo sei secondi di conversazione così BlindPhone te lo dice a voce: «non arriva la voce dell'interlocutore». Non è l'interlocutore che tace, è la sua voce che si perde fra il centralino e il tuo router. Conviene dirlo all'interlocutore, richiamarlo da un altro telefono se la chiamata è importante, e segnalarlo all'assistenza con {K(profile, HotkeyCommand.SendSupportPackage)}: i dati che servono sono già pronti.

        Le chiamate smettono di arrivare dopo un po' che non telefoni. La postazione risulta registrata, ma il router ha chiuso il passaggio da cui il centralino ti cerca. Per evitarlo BlindPhone manda un piccolo segnale al centralino ogni venticinque secondi. È già acceso: lo trovi in Impostazioni, scheda Account SIP, sezione Lavoro agile, alla voce «Segnale di mantenimento». Non spegnerlo se lavori da casa.

        Nella stessa sezione c'è «Server STUN per l'indirizzo pubblico». Serve quando la voce dell'interlocutore non arriva: BlindPhone chiede a quel server con quale indirizzo pubblico ti vede, e lo comunica al centralino. Il nome del server lo decide l'ente e te lo dà chi amministra il centralino: non ce n'è uno già scritto, perché mandare traffico a un server esterno è una scelta dell'ente. In sede il campo non fa nulla, quindi puoi lasciarlo compilato.

        Per riferire all'assistenza come stanno le cose, apri {K(profile, HotkeyCommand.OpenDiagnostics)}: le righe «NAT fra postazione e centralino», «Indirizzo pubblico scoperto» e, durante una chiamata, «Verso dell'audio» dicono se c'è un router in mezzo e se la voce viaggia nelle due direzioni.
        """;

    private static string Account(HotkeyProfile profile) =>
        $"""
        Su una stessa postazione possono convivere più account SIP. Serve a chi copre due enti, e a chi lavora su una postazione condivisa a turni con colleghi che hanno interni diversi.

        - Apri l'elenco degli account: {K(profile, HotkeyCommand.OpenSipAccounts)}
        - Frecce per scorrerlo, Invio per attivare quello su cui ti trovi
        - «Usa all'avvio» decide con quale account BlindPhone parte domani mattina

        Attivare e rendere predefinito sono due cose diverse, e conviene tenerle distinte: puoi lavorare un pomeriggio sull'account di un secondo ente senza volerlo ritrovare il giorno dopo.

        Il cambio non funziona con una chiamata in corso, e non è una limitazione tecnica: cambiare account chiude la registrazione a un centralino e ne apre una a un altro, e con essa cadrebbe la conversazione. Il comando lo dice invece di chiedere conferma, perché un tasto premuto per abitudine non deve poter far cadere una chiamata con un secondo tasto premuto altrettanto per abitudine.

        Dopo il cambio la registrazione al nuovo centralino richiede qualche secondo. La voce te lo dice quando è pronta.

        Per aggiungere, modificare o eliminare un account: Impostazioni, scheda Account SIP. In cima c'è l'elenco a discesa che sceglie quale account stai modificando — controlla sempre di essere su quello giusto prima di scrivere, perché i campi sotto cambiano tutti insieme.

        Ogni account ha la sua password, conservata separatamente e cifrata. Rinominare un account non gliela fa perdere.
        """;

    private static string Riunioni(HotkeyProfile profile) =>
        $"""
        Si entra in una riunione Zoom dal campo di composizione: scrivi l'identificativo e premi {K(profile, HotkeyCommand.JoinMeeting)}.

        Se la riunione ha un codice d'accesso, scrivilo dopo un punto: 812345678 punto 4321. L'identificativo lo puoi scrivere a gruppi come sta nell'invito, gli spazi non danno fastidio.

        Attenzione al codice, perché Zoom ne ha due per la stessa riunione. Quello scritto nell'invito può contenere lettere e vale per chi entra dal sito. Quello che serve qui è il codice numerico, lo stesso che si userebbe entrando per telefono. Se scrivi quello con le lettere il programma te lo dice invece di lasciarti provare.

        Una volta dentro è una chiamata come tutte le altre: attesa, conferenza, toni e riaggancio funzionano con i tasti di sempre. Non c'è una modalità riunione da imparare.

        Da qui viene anche la cosa più utile che un centralino può fare con una riunione: se hai un chiamante in linea che deve partecipare, entri in riunione e poi mettete tutti insieme con {K(profile, HotkeyCommand.Conference)}. Il centralino fa da ponte fra il telefono e la riunione.

        Le riunioni che si ripetono — la giunta, il consiglio, la commissione — conviene metterle in rubrica come contatti normali, con tutto l'indirizzo. Da quel momento si chiamano per nome come qualunque altro contatto, e non devi più ricordare undici cifre.

        Il codice d'accesso non viene mai riletto a voce e non resta nelle ultime chiamate: in un centralino dove ci sono altre persone, un codice pronunciato ad alta voce è un codice diffuso.

        Quello che non c'è, perché passa da Zoom e non dal telefono: la chat, la mano alzata, l'elenco dei partecipanti e il comando del microfono dal lato riunione. Hai l'audio e i comandi del tuo telefono.
        """;

    private static string LinkDiChiamata(HotkeyProfile profile) =>
        $"""
        Nel gestionale, in una pagina web o in un messaggio di posta i numeri possono essere link: tel, sip o callto. Se BlindPhone è il programma scelto per quei link, il clic sul numero, o Invio sul link, lo porta a BlindPhone.

        Il link non compone da solo. Il numero va nel campo di composizione, la finestra di BlindPhone viene davanti e la voce lo legge: «Numero da link: zero sei, uno due, e così via. Premi Invio per chiamare». La chiamata parte solo quando premi Invio.

        È una scelta di sicurezza: chiunque può scrivere una pagina con un link di chiamata, e una pagina non deve poter far partire telefonate dal tuo centralino. Prima di premere Invio ascolta il numero: il link l'ha scritto qualcun altro.

        Se sei in conversazione nessuno viene messo in attesa. Il numero resta nel campo e la voce ti dice come procedere: metti in attesa con {K(profile, HotkeyCommand.ToggleHold)} e poi premi Invio per chiamarlo, oppure premi {K(profile, HotkeyCommand.Transfer)} per passargli il chiamante.

        Durante un trasferimento il numero del link diventa la destinazione, come se l'avessi scritto tu. In modalità semplificata, con un chiamante in linea, Invio chiama il numero del link per passargli il chiamante, come per un interno digitato.

        Se il link indica anche un interno, la voce lo dice: va chiesto a chi risponde, oppure digitato con i toni quando il risponditore automatico lo chiede.

        Alcuni link vengono scartati, e la voce dice perché. Quelli con asterisco o cancelletto, che sono i codici dei servizi del centralino, come la deviazione di tutte le chiamate. Quelli con lettere o con caratteri che non fanno parte di un numero. I numeri locali di un altro paese, che composti da qui chiamerebbero un'altra persona.

        In pausa, e in modalità semplificata mentre squilla una chiamata, il link non entra nel campo, come non ci entrerebbero le cifre digitate. La voce dice come procedere.

        Per scegliere BlindPhone come programma dei link: Impostazioni di Windows, App, App predefinite, cerca BlindPhone e assegnagli tel, sip, sips e callto. Su una postazione gestita può averlo già fatto l'ufficio IT.
        """;

    private static string Mancante() =>
        """
        Alcune voci esistono come comando ma non fanno ancora nulla: premendole senti «funzione non ancora disponibile». È deliberato che lo dicano, invece di restare in silenzio.

        - Storico degli annunci

        Nel frattempo, per rileggere un annuncio appena passato c'è «ripeti l'ultimo annuncio».

        Anche parcheggio della chiamata, risposta per assente e conversazione in tempo reale, quella che si digita mentre l'altro legge, non sono ancora disponibili.
        """;
}
