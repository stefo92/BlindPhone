using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Speech;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BlindPhone.Core.Services;

/// <summary>
/// Gestisce le chiamate del posto operatore: le tiene, ne applica le transizioni,
/// e garantisce che ogni cambiamento venga comunicato all'operatore.
/// </summary>
/// <remarks>
/// <para>
/// È il punto in cui gli eventi del motore telefonico diventano stato di dominio e
/// annunci. La regola che lo governa è una sola e non ammette eccezioni:
/// <b>nessuna transizione applicata senza annuncio prodotto</b>. Tutto passa da
/// <see cref="ApplyTrigger"/>, che è l'unico punto in cui una chiamata cambia stato,
/// e che produce sempre l'annuncio corrispondente.
/// </para>
/// <para>
/// Il servizio è indipendente dall'interfaccia: riceve eventi da
/// <see cref="ITelephonyEngine"/> e comandi dai gestori di scorciatoia, e non sa
/// nulla di WPF. Questo permette di collaudare scenari a più chiamate concorrenti
/// senza avviare la UI.
/// </para>
/// </remarks>
public sealed class CallSessionManager : IAsyncDisposable
{
    private readonly ITelephonyEngine _telephony;
    private readonly IAnnouncer _announcer;
    private readonly CallAnnouncementMapper _mapper;
    private readonly AnnouncementContext _context;
    private readonly IContactRepository? _contacts;
    private readonly IClock _clock;
    private readonly AnnouncementOptions _options;
    private readonly ILogger<CallSessionManager> _log;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Call> _calls = [];

    /// <summary>
    /// Chiamate concluse e già tolte dalla memoria, le più recenti.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Servono a riconoscere l'evento tardivo, che non è un'anomalia. Dopo un
    /// trasferimento riuscito il centralino chiude la linea con il chiamante quando
    /// la destinazione ha finito di squillare: nel registro del 20 novembre 2026 il
    /// <c>BYE</c> è arrivato 32 secondi dopo la conferma, cioè due secondi dopo che
    /// la chiamata era stata tolta dalla memoria. Ne usciva un avviso «chiamata
    /// sconosciuta» in coda a ogni trasferimento andato bene.
    /// </para>
    /// <para>
    /// Un evento per una chiamata che non è mai esistita resta un avviso: lì qualcosa
    /// non torna davvero.
    /// </para>
    /// </remarks>
    private readonly Queue<string> _purgedCallIds = new();

    /// <summary>Quante chiamate concluse ricordare.</summary>
    private const int PurgedCallMemory = 64;

    /// <summary>
    /// Gambe della conferenza in corso, nell'ordine in cui vi sono entrate.
    /// </summary>
    /// <remarks>
    /// L'ordine non è decorativo: sciogliendo la conferenza la prima resta in linea e
    /// le altre passano in attesa, e la prima è quella con cui l'operatore stava
    /// parlando quando ha premuto il tasto. Sciogliere lasciando in linea l'altra
    /// sarebbe corretto quanto arbitrario, e su un'interfaccia sonora l'arbitrario
    /// costa una domanda a voce alta per capire con chi si è rimasti.
    /// </remarks>
    private readonly List<string> _conferenceIds = [];

    private readonly ConferenceOptions _conference;

    private readonly IEarconPlayer? _earcons;

    private string? _activeCallId;
    private DateTimeOffset _lastHoldReminderAt;
    private int _callCounter;

    /// <summary>Chiamata per cui è in corso il tono di libero generato in locale.</summary>
    private string? _ringbackCallId;

    /// <summary>Chiamata entrante per cui la suoneria sta suonando.</summary>
    private string? _ringerCallId;

    /// <summary>
    /// Quale delle due suonerie sta suonando, per fermare quella giusta.
    /// </summary>
    /// <remarks>Si legge e si scrive dentro <c>_ringerGate</c>.</remarks>
    private EarconKind _ringerKind = EarconKind.IncomingCall;

    /// <summary>
    /// Tiene in fila le decisioni sulla suoneria, dalla lettura dello stato fino al
    /// comando al riproduttore. Vedi <see cref="SyncRinger"/>.
    /// </summary>
    private readonly Lock _ringerGate = new();

    /// <summary>
    /// Chiamate entranti già arrivate dal motore e non ancora annunciate, perché si sta
    /// cercando il chiamante in rubrica. Squillano già: vedi <see cref="OnIncomingCall"/>.
    /// </summary>
    /// <remarks>Si legge e si scrive dentro <c>_gate</c>.</remarks>
    private readonly Dictionary<string, IncomingInFlight> _incomingInFlight = [];

    /// <summary>
    /// Quanto si aspetta la rubrica prima di annunciare una chiamata entrante col solo
    /// numero.
    /// </summary>
    /// <remarks>
    /// Di solito la rubrica risponde in pochi millisecondi. Può tardare quando la
    /// sincronizzazione con il gestionale sta riscrivendo una fonte, e allora tiene il
    /// suo lucchetto per tutta la scrittura: senza un limite l'annuncio arrivava con
    /// qualche secondo di ritardo. Il numero si annuncia comunque, come quando la
    /// rubrica non risponde affatto.
    /// </remarks>
    private static readonly TimeSpan IncomingLookupLimit = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// Cadenza del tono di libero italiano: un secondo di tono, quattro di silenzio.
    /// </summary>
    /// <remarks>
    /// Il tono dura un secondo ed è generato dal riproduttore; qui si dichiara solo
    /// la pausa che lo separa dalla ripetizione successiva. Sommate danno i cinque
    /// secondi di periodo che l'operatore riconosce come "sta squillando".
    /// </remarks>
    private static readonly TimeSpan RingbackSilence = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Pausa fra uno squillo e il successivo sulla chiamata entrante.
    /// </summary>
    /// <remarks>
    /// Stessa cadenza del tono di libero, per la stessa ragione: quattro secondi di
    /// silenzio fra due squilli sono la cadenza telefonica italiana, e l'operatore la
    /// riconosce senza doverla imparare. La suoneria dura quanto il segnale scelto —
    /// il file dell'operatore o l'earcon sintetizzato — e la pausa si somma a quella.
    /// </remarks>
    private static readonly TimeSpan RingerSilence = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Quante cifre al massimo ha un interno: la soglia della scheda Chiamate.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Decide, all'arrivo di ogni chiamata, quale suoneria suona e se l'annuncio dice
    /// «interno» o «numero», con la regola di tutto il programma
    /// (<see cref="InternalNumbers"/>). Prima l'annuncio usava cinque cifre fisse, e
    /// con la soglia a 3 un numero di quattro cifre era «interno» all'annuncio ed
    /// «esterno» al trasferimento.
    /// </para>
    /// <para>
    /// Si legge a ogni chiamata: un valore salvato nel pannello vale dalla chiamata
    /// successiva, senza riavviare.
    /// </para>
    /// </remarks>
    public int MaxInternalNumberLength
    {
        get => Volatile.Read(ref _maxInternalNumberLength);
        set => Volatile.Write(ref _maxInternalNumberLength, value);
    }

    private int _maxInternalNumberLength = InternalNumbers.DefaultMaxLength;

    /// <summary>Crea il gestore delle chiamate.</summary>
    /// <param name="telephony">Motore telefonico.</param>
    /// <param name="announcer">Pipeline di annuncio.</param>
    /// <param name="mapper">Mappatore transizione/annuncio.</param>
    /// <param name="context">Contesto operativo condiviso con la pipeline di annuncio.</param>
    /// <param name="contacts">Rubrica per la risoluzione dei nomi, facoltativa.</param>
    /// <param name="options">Parametri di comportamento.</param>
    /// <param name="clock">Sorgente del tempo.</param>
    /// <param name="logger">Log diagnostico.</param>
    /// <param name="earcons">
    /// Riproduttore dei segnali acustici, per il tono di libero locale. Facoltativo:
    /// senza, le chiamate uscenti verso destinazioni che non mandano audio in banda
    /// restano silenziose fino alla risposta.
    /// </param>
    /// <param name="conference">
    /// Nomi dei tasti citati dagli annunci della conferenza a tre.
    /// </param>
    public CallSessionManager(
        ITelephonyEngine telephony,
        IAnnouncer announcer,
        CallAnnouncementMapper mapper,
        AnnouncementContext context,
        IContactRepository? contacts = null,
        AnnouncementOptions? options = null,
        IClock? clock = null,
        ILogger<CallSessionManager>? logger = null,
        IEarconPlayer? earcons = null,
        ConferenceOptions? conference = null)
    {
        _telephony = telephony;
        _announcer = announcer;
        _mapper = mapper;
        _context = context;
        _contacts = contacts;
        _options = options ?? AnnouncementOptions.Default;
        _clock = clock ?? SystemClock.Instance;
        _log = logger ?? NullLogger<CallSessionManager>.Instance;
        _earcons = earcons;
        _conference = conference ?? new ConferenceOptions();

        _telephony.IncomingCall += OnIncomingCall;
        _telephony.CallProgress += OnCallProgress;
        _telephony.RegistrationStateChanged += OnRegistrationStateChanged;
        _telephony.SrtpDowngraded += OnSrtpDowngraded;
    }

    /// <summary>
    /// Annuncia che la chiamata sta ripartendo senza cifratura della voce.
    /// </summary>
    /// <remarks>
    /// Passa dalla pipeline con priorità alta perché deve arrivare <b>mentre la
    /// chiamata parte</b>: è l'ultimo istante in cui l'operatore può decidere di non
    /// dire al telefono quello che stava per dire.
    /// </remarks>
    private void OnSrtpDowngraded(object? sender, string destination)
    {
        _log.LogWarning("Cifratura della voce non accettata da {Destination}: si prosegue in chiaro", destination);

        _announcer.Announce(Announcement.High(
            // Il raggruppamento delle cifre lo conosce il mappatore degli annunci, non
            // le opzioni della pipeline: si legge cifra per cifra, che e' la forma in
            // cui una destinazione va sempre detta.
            AnnouncementTexts.SrtpDowngraded(SpeechFormatter.Digits(destination)),
            _clock.Now,
            EarconKind.PbxLinkDegraded,
            coalesceKey: "srtp:downgrade"));
    }

    /// <summary>Sollevato dopo ogni transizione di stato applicata a una chiamata.</summary>
    public event EventHandler<CallStateChangedEventArgs>? CallStateChanged;

    /// <summary>Chiamata attualmente in conversazione, se presente.</summary>
    public Call? ActiveCall
    {
        get
        {
            lock (_gate)
            {
                return _activeCallId is not null && _calls.TryGetValue(_activeCallId, out var call)
                    ? call
                    : null;
            }
        }
    }

    /// <summary>Chiamate attualmente in attesa.</summary>
    public IReadOnlyList<Call> HeldCalls
    {
        get
        {
            lock (_gate) return [.. _calls.Values.Where(c => c.State == CallState.Held)];
        }
    }

    /// <summary>
    /// Chiamate che dall'altra parte stanno aspettando l'operatore.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>È <see cref="HeldCalls"/> più il chiamante parcheggiato dentro un
    /// trasferimento</b>, e serve a tutto ciò che risponde alla domanda «chi sta
    /// aspettando»: le caselle di riepilogo, il conteggio delle attese, la riga di
    /// stato.
    /// </para>
    /// <para>
    /// La distinzione fra <see cref="CallState.Held"/> e
    /// <see cref="CallState.Transferring"/> è vera e utile dentro la macchina a stati —
    /// dice se sulla chiamata è aperta una procedura — ma <b>a chi aspetta non cambia
    /// niente</b>: sente la stessa musica e conta gli stessi minuti. Mostrando le sole
    /// <see cref="HeldCalls"/>, per tutta la durata di un trasferimento con annuncio la
    /// finestra dichiarava «in attesa: nessuna chiamata» mentre qualcuno era in attesa,
    /// cioè proprio nel momento in cui dimenticarsene costa di più.
    /// </para>
    /// </remarks>
    public IReadOnlyList<Call> WaitingCalls
    {
        get
        {
            lock (_gate)
            {
                return
                [
                    .. _calls.Values.Where(c =>
                        c.State is CallState.Held or CallState.Transferring)
                ];
            }
        }
    }

    /// <summary>Tutte le chiamate non ancora terminate.</summary>
    public IReadOnlyList<Call> LiveCalls
    {
        get
        {
            lock (_gate) return [.. _calls.Values.Where(c => !CallStateMachine.IsTerminal(c.State))];
        }
    }

    /// <summary>Chiamata entrante in squillo, se presente.</summary>
    public Call? RingingCall
    {
        get
        {
            lock (_gate) return _calls.Values.FirstOrDefault(c => c.State == CallState.Alerting);
        }
    }

    /// <summary>
    /// Chiamata coinvolta in una procedura di trasferimento, se presente.
    /// </summary>
    /// <remarks>
    /// Serve a poterla chiudere. Durante un trasferimento il chiamante non è né
    /// attivo né in attesa ma in uno stato suo, e finché quello stato non compariva
    /// fra i bersagli del riaggancio l'operatore si sentiva rispondere <i>"nessuna
    /// chiamata attiva"</i> mentre la conversazione era ancora aperta: il comando
    /// non trovava nulla da chiudere e nessun <c>BYE</c> partiva.
    /// </remarks>
    public Call? TransferringCall
    {
        get
        {
            lock (_gate) return _calls.Values.FirstOrDefault(c => c.State == CallState.Transferring);
        }
    }

    /// <summary>
    /// Chiamata uscente in corso di instaurazione, se presente.
    /// </summary>
    /// <remarks>
    /// È la chiamata che l'operatore ha appena fatto partire e che sta squillando
    /// dall'altra parte. Serve a poterla chiudere: prima non compariva fra i
    /// bersagli del comando di riaggancio, quindi chi ci ripensava mentre l'interno
    /// squillava non aveva modo di rinunciare.
    /// </remarks>
    public Call? OutgoingCall
    {
        get
        {
            lock (_gate) return _calls.Values.FirstOrDefault(c => c.State == CallState.Calling);
        }
    }

    /// <summary>
    /// Partecipanti alla conferenza a tre, nell'ordine in cui vi sono entrati.
    /// </summary>
    /// <remarks>
    /// Vuota quando non c'è nessuna conferenza in corso e anche quando la conferenza
    /// è parcheggiata in attesa: qui compaiono solo le gambe che stanno davvero
    /// sentendo l'operatore. Per il caso parcheggiato c'è
    /// <see cref="ParkedConference"/>.
    /// </remarks>
    public IReadOnlyList<Call> ConferencedCalls => ConferenceLegs(CallState.Conferenced);

    /// <summary>
    /// Partecipanti a una conferenza messa in attesa, che il comando di conferenza o
    /// quello di ripresa possono riportare in linea.
    /// </summary>
    /// <remarks>
    /// La conferenza non si scioglie quando la si mette in attesa: si parcheggia
    /// intera. Riprenderne una gamba sola e lasciare l'altra parcheggiata sarebbe il
    /// comportamento più facile da scrivere e il più difficile da capire ad
    /// orecchio — l'operatore riprende «la chiamata» e si ritrova con metà delle
    /// persone che aveva.
    /// </remarks>
    public IReadOnlyList<Call> ParkedConference
    {
        get
        {
            var legs = ConferenceLegs(CallState.Held);
            return legs.Count >= 2 ? legs : [];
        }
    }

    /// <summary><c>true</c> se una conferenza a tre è in corso in questo momento.</summary>
    public bool IsConferenceActive => ConferencedCalls.Count > 0;

    /// <summary>
    /// <c>true</c> se c'è qualcuno in linea che sente l'operatore.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>È la condizione che vieta di comporre un numero nuovo.</b> Comporre non mette
    /// in attesa nessuno: la conversazione in corso resta aperta e ne parte una seconda
    /// in parallelo, e l'operatore si ritrova con due linee che solo lui può districare.
    /// Chi vuole passare il chiamante a qualcuno usa il trasferimento; chi vuole
    /// telefonare a un collega mette prima in attesa, ed è anche il modo in cui si
    /// procura la seconda chiamata di una conferenza a tre.
    /// </para>
    /// <para>
    /// Una chiamata <b>in attesa</b> non conta, ed è tutta la differenza: chi ha premuto
    /// il tasto dell'attesa ha già dichiarato cosa vuole. Non conta nemmeno una chiamata
    /// che squilla e a cui non si è ancora risposto.
    /// </para>
    /// <para>
    /// È la versione dal vivo di <see cref="CallActionContext.IsTalking"/>, che è una
    /// fotografia: la usano le finestre che devono decidere adesso e non hanno una
    /// fotografia sotto mano — rubrica ed elenco delle ultime chiamate.
    /// </para>
    /// </remarks>
    public bool IsTalking => ActiveCall is not null || IsConferenceActive;

    /// <summary>Gambe della conferenza che si trovano nello stato richiesto.</summary>
    /// <remarks>
    /// L'elenco degli identificativi si ripulisce da sé: una gamba che ha lasciato la
    /// conferenza o che è terminata semplicemente non compare più nel risultato,
    /// senza bisogno di tenere sincronizzate due strutture.
    /// </remarks>
    private IReadOnlyList<Call> ConferenceLegs(CallState state)
    {
        lock (_gate)
        {
            if (_conferenceIds.Count == 0) return [];

            return
            [
                .. _conferenceIds
                    .Select(_calls.GetValueOrDefault)
                    .OfType<Call>()
                    .Where(c => c.State == state)
            ];
        }
    }

    /// <summary>Recupera una chiamata per identificativo.</summary>
    /// <param name="callId">Identificativo locale.</param>
    public Call? GetCall(string callId)
    {
        lock (_gate) return _calls.GetValueOrDefault(callId);
    }

    /// <summary>
    /// Riconosce le chiamate del motore che non appartengono alla postazione, e i cui
    /// eventi vanno quindi ignorati.
    /// </summary>
    /// <remarks>
    /// Sono le richiamate dell'attesa su interno occupato: partono dallo stesso motore
    /// per sapere se il collega si è liberato, ma l'operatore non le ha fatte e non le
    /// sente. Senza il filtro la loro chiusura, che con il collega ancora occupato
    /// avviene ogni venti secondi, contava come «l'altra linea ha chiuso» e riportava
    /// in conversazione da sola la chiamata in attesa.
    /// </remarks>
    public Func<string, bool>? ForeignCallFilter { get; set; }

    /// <summary>
    /// Mette in attesa chi sta parlando con l'operatore — la chiamata attiva o la
    /// conferenza intera — senza annunciarlo.
    /// </summary>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <remarks>
    /// Serve a riprendere un cliente dall'attesa del collega: l'operatore torna da lui,
    /// e chi era in linea aspetta, come quando si risponde a una seconda chiamata.
    /// </remarks>
    public async Task HoldTalkingAsync(CancellationToken cancellationToken = default)
    {
        if (IsConferenceActive)
        {
            await ParkConferenceAsync(announce: false, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (ActiveCall is { } active)
        {
            await _telephony.HoldAsync(active.Id, cancellationToken).ConfigureAwait(false);
            ApplyTrigger(active.Id, CallTrigger.Hold);
        }
    }

    /// <summary>Risponde a una chiamata precisa che sta squillando, mettendo in attesa chi è in linea.</summary>
    /// <param name="callId">Chiamata a cui rispondere.</param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <returns><c>true</c> se la chiamata squillava ed è stata risposta.</returns>
    public async Task<bool> AnswerCallAsync(string callId, CancellationToken cancellationToken = default)
    {
        var call = GetCall(callId);
        if (call is not { State: CallState.Alerting }) return false;

        await HoldTalkingAsync(cancellationToken).ConfigureAwait(false);

        await _telephony.AnswerAsync(callId, cancellationToken).ConfigureAwait(false);
        ApplyTrigger(callId, CallTrigger.Answer);
        return true;
    }

    // -----------------------------------------------------------------------
    // Comandi dell'operatore
    // -----------------------------------------------------------------------

    /// <summary>
    /// Risponde alla chiamata in squillo. Se ce n'è più di una, risponde a quella
    /// che squilla da più tempo.
    /// </summary>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <returns><c>true</c> se c'era una chiamata a cui rispondere.</returns>
    /// <remarks>
    /// Se una conversazione è già in corso, la chiamata attiva viene messa in attesa
    /// automaticamente: è il comportamento atteso su un posto operatore, dove
    /// rispondere a una seconda linea non significa buttare giù la prima.
    /// </remarks>
    public async Task<bool> AnswerAsync(CancellationToken cancellationToken = default)
    {
        var ringing = RingingCall;
        if (ringing is null)
        {
            _announcer.Announce(Announcement.CommandResponse(
                AnnouncementTexts.CommandNotAvailable, _clock.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return false;
        }

        // Con una conferenza in corso non c'e' una "chiamata attiva" da mettere in
        // attesa: ce ne sono due, e vanno parcheggiate insieme. Metterne in attesa una
        // sola lascerebbe l'altra in linea a sentire l'operatore rispondere a un
        // terzo, che e' il modo piu' rapido di far ascoltare a un chiamante una
        // conversazione che non lo riguarda.
        if (IsConferenceActive)
        {
            await ParkConferenceAsync(announce: false, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            var active = ActiveCall;
            if (active is not null && active.Id != ringing.Id)
            {
                await _telephony.HoldAsync(active.Id, cancellationToken).ConfigureAwait(false);
                ApplyTrigger(active.Id, CallTrigger.Hold);
            }
        }

        await _telephony.AnswerAsync(ringing.Id, cancellationToken).ConfigureAwait(false);
        ApplyTrigger(ringing.Id, CallTrigger.Answer);
        return true;
    }

    /// <summary>
    /// Riaggancia la chiamata attiva, annulla quella in uscita o rifiuta quella in
    /// squillo, in quest'ordine.
    /// </summary>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <returns><c>true</c> se c'era una chiamata da chiudere.</returns>
    public async Task<bool> HangUpAsync(CancellationToken cancellationToken = default)
    {
        // La conferenza viene prima di tutto, e si chiude intera. Il posto operatore
        // e' il ponte fra le due linee: uscendo, i due partecipanti smetterebbero
        // comunque di sentirsi, quindi lasciarne una aperta significherebbe lasciare
        // qualcuno da solo in una conversazione che crede ancora a tre.
        //
        // Per congedarne uno solo si scioglie prima la conferenza, e poi si chiude la
        // linea che si vuole chiudere: due gesti, ma nessuno dei due ambiguo.
        var conference = ConferencedCalls;
        if (conference.Count > 0)
        {
            await HangUpConferenceAsync(conference, cancellationToken).ConfigureAwait(false);
            return true;
        }

        // L'ordine e' quello dell'urgenza percepita: prima la conversazione in
        // corso, poi la chiamata che l'operatore ha fatto partire e sta squillando
        // altrove, poi quella che squilla qui, poi quella impegnata in un
        // trasferimento, infine le attese.
        //
        // LA CHIAMATA IN USCITA VIENE PRIMA DI QUELLA CHE SQUILLA. Se il telefono
        // squilla e l'operatore compone lo stesso, ha scelto di telefonare: la linea
        // che ha aperto lui e' quella su cui sta lavorando, e il primo riaggancio e'
        // per lei. Con l'ordine opposto il primo F3 rifiutava il chiamante che lui
        // aveva deciso di lasciar squillare, e la chiamata che voleva annullare
        // restava in piedi. Un secondo F3 rifiuta poi quella che squilla.
        //
        // Le ultime due sono state aggiunte dopo altrettante segnalazioni dal campo,
        // e il sintomo era lo stesso: il comando rispondeva "nessuna chiamata
        // attiva" mentre la linea era aperta. E' la bugia peggiore che questo
        // programma possa dire, perche' l'operatore non ha modo di verificarla e
        // smette di provare a chiudere una chiamata che invece e' ancora in piedi.
        var target = ActiveCall
                     ?? OutgoingCall
                     ?? RingingCall
                     ?? TransferringCall
                     ?? HeldCalls.FirstOrDefault();

        if (target is null)
        {
            _announcer.Announce(Announcement.CommandResponse(
                AnnouncementTexts.CommandNotAvailable, _clock.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return false;
        }

        await _telephony.HangUpAsync(target.Id, cancellationToken).ConfigureAwait(false);
        ApplyTrigger(target.Id, CallTrigger.HangUp);

        // Se resta una sola chiamata in attesa dopo la chiusura, la si riprende:
        // lasciarla in attesa senza che nessuno le parli e' il modo piu' comune per
        // dimenticare qualcuno in linea.
        await ResumeSingleRemainingHeldCallAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Invia una cifra come tono sulla chiamata in corso.
    /// </summary>
    /// <param name="digit">Cifra, oppure asterisco o cancelletto.</param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <returns><c>true</c> se il tono è stato inviato.</returns>
    /// <remarks>
    /// <para>
    /// Serve a rispondere ai menu automatici: «digita 1 per l'ufficio tecnico». Senza,
    /// un operatore che chiama un ente esterno resta bloccato davanti al centralino
    /// automatico dell'altro, e l'unico rimedio è chiamare da un telefono diverso.
    /// </para>
    /// <para>
    /// <b>Ogni tono inviato viene detto.</b> I toni RFC 4733 viaggiano fuori
    /// dall'audio della conversazione: chi li invia non li sente, quindi senza eco
    /// vocale non avrebbe alcun riscontro di cosa è partito. Su un menu automatico,
    /// dove una cifra sbagliata porta nel ramo sbagliato e spesso non si torna
    /// indietro, il riscontro è la differenza fra correggere e ricominciare.
    /// </para>
    /// </remarks>
    public async Task<bool> SendDtmfAsync(char digit, CancellationToken cancellationToken = default)
    {
        if (!IsDtmfDigit(digit))
        {
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return false;
        }

        var active = ActiveCall;

        if (active is null)
        {
            _announcer.Announce(Announcement.CommandResponse(NoLineForDtmf(), _clock.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return false;
        }

        try
        {
            await _telephony.SendDtmfAsync(active.Id, digit, cancellationToken).ConfigureAwait(false);

            _log.LogInformation("Tono {Digit} inviato sulla chiamata {CallId}", digit, active.Id);

            _announcer.Announce(Announcement.CommandResponse(Pronuncia(digit), _clock.Now));
            return true;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Invio del tono {Digit} non riuscito", digit);

            _announcer.Announce(Announcement.CommandResponse("Tono non inviato", _clock.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return false;
        }
    }

    /// <summary>
    /// Invia una sequenza di toni, uno dopo l'altro.
    /// </summary>
    /// <param name="sequence">Cifre da inviare; i caratteri non validi vengono ignorati.</param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <returns>Quanti toni sono stati inviati.</returns>
    /// <remarks>
    /// <para>
    /// È la via comoda quando la sequenza si conosce già: la si scrive con calma nel
    /// campo di composizione, dove ogni cifra viene riletta e si può correggere, e poi
    /// si manda in un gesto solo. Digitare in diretta dentro un menu automatico
    /// significa invece sbagliare e ricominciare.
    /// </para>
    /// <para>
    /// Fra un tono e l'altro passa un intervallo: i centralini automatici che ricevono
    /// due cifre nello stesso istante ne perdono una, e il menu risponde come se
    /// l'operatore avesse premuto altro.
    /// </para>
    /// </remarks>
    public async Task<int> SendDtmfSequenceAsync(string? sequence, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sequence)) return 0;

        var cifre = sequence.Where(IsDtmfDigit).ToList();
        if (cifre.Count == 0) return 0;

        var active = ActiveCall;

        if (active is null)
        {
            _announcer.Announce(Announcement.CommandResponse(NoLineForDtmf(), _clock.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return 0;
        }

        var inviati = 0;

        foreach (var cifra in cifre)
        {
            if (cancellationToken.IsCancellationRequested) break;

            try
            {
                await _telephony.SendDtmfAsync(active.Id, cifra, cancellationToken).ConfigureAwait(false);
                inviati++;

                await Task.Delay(DtmfGapMilliseconds, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Invio della sequenza di toni interrotto al tono {Digit}", cifra);
                break;
            }
        }

        _log.LogInformation("Sequenza di {Count} toni inviata sulla chiamata {CallId}", inviati, active.Id);

        _announcer.Announce(Announcement.CommandResponse(
            inviati == cifre.Count
                ? $"Inviati {inviati} toni: {string.Join(' ', cifre.Select(Pronuncia))}"
                : $"Inviati {inviati} toni su {cifre.Count}: invio interrotto",
            _clock.Now));

        return inviati;
    }

    /// <summary>Motivo per cui non c'è una linea su cui inviare toni.</summary>
    /// <remarks>
    /// In conferenza una linea c'è, ce ne sono due: rispondere «nessuna chiamata in
    /// corso» sarebbe falso, e per un operatore che non vede lo schermo una risposta
    /// falsa è indistinguibile da un guasto. Il tono andrebbe comunque a una sola
    /// delle due linee senza che si possa dire quale, e mandare una cifra a un menu
    /// automatico sbagliato porta in un ramo da cui spesso non si torna.
    /// </remarks>
    private string NoLineForDtmf()
        => IsConferenceActive
            ? $"In conferenza i toni non si inviano: sciogli prima la conferenza con {_conference.ConferenceKeyName}"
            : "Nessuna chiamata in corso: i toni si inviano solo durante una conversazione";

    /// <summary>Intervallo fra due toni consecutivi, in millisecondi.</summary>
    /// <remarks>
    /// Centoventi millisecondi: sopra la durata minima che i centralini automatici
    /// richiedono per distinguere due pressioni, sotto la soglia in cui l'operatore
    /// percepirebbe un'attesa.
    /// </remarks>
    private const int DtmfGapMilliseconds = 120;

    private static bool IsDtmfDigit(char digit)
        => digit is (>= '0' and <= '9') or '*' or '#';

    /// <summary>Nome pronunciabile di un tono.</summary>
    /// <remarks>
    /// Asterisco e cancelletto vanno detti per nome: pronunciati come simboli, la
    /// sintesi li rende in modi diversi fra una voce e l'altra, e su un menu
    /// automatico sono proprio i due tasti che confermano o annullano.
    /// </remarks>
    private static string Pronuncia(char digit) => digit switch
    {
        '*' => "asterisco",
        '#' => "cancelletto",
        _ => digit.ToString(),
    };

    /// <summary>
    /// Alterna fra conversazione e attesa sulla chiamata corrente.
    /// </summary>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <returns><c>true</c> se il comando è stato applicato.</returns>
    public async Task<bool> ToggleHoldAsync(CancellationToken cancellationToken = default)
    {
        // La conferenza si parcheggia e si riprende intera: vedi ParkedConference.
        if (IsConferenceActive)
        {
            await ParkConferenceAsync(announce: true, cancellationToken).ConfigureAwait(false);
            return true;
        }

        if (ParkedConference.Count >= 2)
        {
            return await ResumeConferenceAsync(cancellationToken).ConfigureAwait(false);
        }

        var active = ActiveCall;
        if (active is not null)
        {
            await _telephony.HoldAsync(active.Id, cancellationToken).ConfigureAwait(false);
            ApplyTrigger(active.Id, CallTrigger.Hold);
            return true;
        }

        var held = HeldCalls.FirstOrDefault();
        if (held is null)
        {
            _announcer.Announce(Announcement.CommandResponse(
                AnnouncementTexts.CommandNotAvailable, _clock.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return false;
        }

        await _telephony.ResumeAsync(held.Id, cancellationToken).ConfigureAwait(false);
        ApplyTrigger(held.Id, CallTrigger.Resume);
        return true;
    }

    /// <summary>
    /// Alterna fra due chiamate: mette in attesa quella attiva e riprende quella in
    /// attesa.
    /// </summary>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <returns><c>true</c> se lo scambio è avvenuto.</returns>
    /// <remarks>
    /// È il classico tasto "R" dei centralini tradizionali, e va tenuto ben distinto
    /// dal trasferimento: qui l'operatore resta l'interlocutore di entrambe le
    /// parti, nel trasferimento esce dalla conversazione. Confondere i due comandi è
    /// una delle prime cause di errore operativo, per questo hanno tasti diversi e
    /// annunci diversi.
    /// </remarks>
    public async Task<bool> SwapAsync(CancellationToken cancellationToken = default)
    {
        var active = ActiveCall;
        var held = HeldCalls.FirstOrDefault();

        if (held is null)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Nessuna chiamata in attesa da alternare", _clock.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return false;
        }

        if (active is not null)
        {
            await _telephony.HoldAsync(active.Id, cancellationToken).ConfigureAwait(false);
            ApplyTrigger(active.Id, CallTrigger.Hold, suppressAnnouncement: true);
        }

        await _telephony.ResumeAsync(held.Id, cancellationToken).ConfigureAwait(false);
        ApplyTrigger(held.Id, CallTrigger.Resume, suppressAnnouncement: true);

        // Un unico annuncio per l'intera operazione invece dei due prodotti dalle
        // singole transizioni: l'operatore vuole sapere con chi sta parlando adesso
        // e chi resta in attesa, non sentire due frasi consecutive.
        _announcer.Announce(Announcement.CommandResponse(
            AnnouncementTexts.Swapped(held.RemoteParty, active?.RemoteParty),
            _clock.Now));

        return true;
    }

    // -----------------------------------------------------------------------
    // Conferenza a tre
    // -----------------------------------------------------------------------

    /// <summary>
    /// Apre la conferenza a tre, la scioglie se è già aperta, la riporta in linea se
    /// è parcheggiata.
    /// </summary>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <returns><c>true</c> se il comando ha prodotto un effetto.</returns>
    /// <remarks>
    /// <para>
    /// Un tasto solo con tre significati, come il trasferimento, e per la stessa
    /// ragione: su una tastiera usata senza vista ogni combinazione in più è una cosa
    /// in più da ricordare, e il significato giusto è sempre l'unico sensato nello
    /// stato in cui ci si trova. A differenza del trasferimento non serve distinguere
    /// pressione singola e doppia, quindi non c'è nessuna finestra di attesa: l'effetto
    /// è immediato.
    /// </para>
    /// <para>
    /// La conferenza si costruisce sulle due chiamate che l'operatore ha già — quella
    /// in linea e quella in attesa — e non ne compone di nuove. È la stessa situazione
    /// in cui si arriva a metà di un trasferimento con annuncio, quando l'interno
    /// risponde e chiede di parlare anche lui con il chiamante: da lì la conferenza è
    /// una pressione sola.
    /// </para>
    /// </remarks>
    public async Task<bool> ToggleConferenceAsync(CancellationToken cancellationToken = default)
    {
        var conference = ConferencedCalls;
        if (conference.Count > 0)
        {
            return await SplitConferenceAsync(conference, cancellationToken).ConfigureAwait(false);
        }

        if (ParkedConference.Count >= 2)
        {
            return await ResumeConferenceAsync(cancellationToken).ConfigureAwait(false);
        }

        return await StartConferenceAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Unisce la chiamata in linea e quella in attesa.</summary>
    private async Task<bool> StartConferenceAsync(CancellationToken cancellationToken)
    {
        if (!_telephony.SupportsConference)
        {
            _announcer.Announce(Announcement.CommandResponse(
                AnnouncementTexts.ConferenceNotSupported, _clock.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return false;
        }

        // Chi e' in linea entra per primo, perche' e' quello con cui l'operatore
        // stava parlando: sciogliendo la conferenza sara' quello che gli resta.
        var candidates = new List<Call>();
        if (ActiveCall is { } active) candidates.Add(active);
        candidates.AddRange(HeldCalls);

        if (candidates.Count < 2)
        {
            // Non basta rifiutare: la conferenza e' l'unico comando che richiede una
            // condizione che l'operatore deve costruirsi prima, e un rifiuto secco
            // davanti a una chiamata in corso si legge come un guasto del tasto.
            _announcer.Announce(Announcement.CommandResponse(
                AnnouncementTexts.ConferenceNeedsSecondCall(
                    _conference.HoldKeyName, _conference.DialerKeyName),
                _clock.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return false;
        }

        var legs = candidates.Take(2).ToList();
        var wereHeld = legs.Where(l => l.State == CallState.Held).ToList();

        try
        {
            // Nessuna gamba puo' restare in attesa: in attesa il centralino manda
            // musica al posto della voce, e la conferenza risulterebbe aperta con un
            // partecipante che non sente e non viene sentito.
            foreach (var leg in wereHeld)
            {
                await _telephony.ResumeAsync(leg.Id, cancellationToken).ConfigureAwait(false);
            }

            await _telephony
                .StartConferenceAsync([.. legs.Select(l => l.Id)], cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura della conferenza non riuscita");
            await RestoreAfterFailedConferenceAsync(wereHeld, cancellationToken).ConfigureAwait(false);
            return false;
        }

        lock (_gate)
        {
            _conferenceIds.Clear();
            _conferenceIds.AddRange(legs.Select(l => l.Id));
        }

        // Le due transizioni tacciono e l'annuncio e' uno solo: entrano insieme, e
        // due frasi consecutive direbbero a pezzi una cosa sola.
        foreach (var leg in legs)
        {
            ApplyTrigger(leg.Id, CallTrigger.ConferenceJoined, suppressAnnouncement: true);
        }

        _log.LogInformation(
            "Conferenza aperta fra {First} e {Second}", legs[0].Id, legs[1].Id);

        _announcer.Announce(Announcement.High(
            AnnouncementTexts.ConferenceStarted(
                legs[0].RemoteParty, legs[1].RemoteParty, _conference.ConferenceKeyName),
            _clock.Now,
            EarconKind.ConferenceStarted,
            coalesceKey: "conference:state",
            braille: "CONF"));

        return true;
    }

    /// <summary>
    /// Scioglie la conferenza: la prima gamba resta in linea, le altre vanno in attesa.
    /// </summary>
    private async Task<bool> SplitConferenceAsync(
        IReadOnlyList<Call> conference,
        CancellationToken cancellationToken)
    {
        await StopConferenceBridgeAsync(cancellationToken).ConfigureAwait(false);

        var stays = conference[0];
        var parked = conference.Skip(1).ToList();

        foreach (var leg in parked)
        {
            try
            {
                await _telephony.HoldAsync(leg.Id, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // Se l'attesa non riesce la chiamata resta comunque fuori dalla
                // conferenza: meglio due linee aperte di cui una che sente, che una
                // conferenza che il posto operatore crede sciolta e che invece non lo e'.
                _log.LogWarning(ex, "Messa in attesa della gamba {CallId} non riuscita", leg.Id);
            }

            ApplyTrigger(leg.Id, CallTrigger.Hold, suppressAnnouncement: true);
        }

        ApplyTrigger(stays.Id, CallTrigger.ConferenceLeft, suppressAnnouncement: true);
        lock (_gate) _conferenceIds.Clear();

        _log.LogInformation("Conferenza sciolta: resta in linea {CallId}", stays.Id);

        _announcer.Announce(Announcement.High(
            AnnouncementTexts.ConferenceEnded(stays.RemoteParty, parked.FirstOrDefault()?.RemoteParty),
            _clock.Now,
            EarconKind.ConferenceEnded,
            coalesceKey: "conference:state",
            braille: $"={stays.RemoteParty.DisplayName ?? stays.RemoteParty.Number}"));

        return true;
    }

    /// <summary>Mette in attesa tutti i partecipanti insieme.</summary>
    /// <param name="announce">
    /// Se dirlo. Vale <c>false</c> quando il parcheggio è un passaggio interno di un
    /// altro comando — rispondere a una terza linea — che produce già il proprio
    /// annuncio.
    /// </param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    private async Task ParkConferenceAsync(bool announce, CancellationToken cancellationToken)
    {
        var conference = ConferencedCalls;
        if (conference.Count == 0) return;

        await StopConferenceBridgeAsync(cancellationToken).ConfigureAwait(false);

        foreach (var leg in conference)
        {
            try
            {
                await _telephony.HoldAsync(leg.Id, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Messa in attesa della gamba {CallId} non riuscita", leg.Id);
            }

            ApplyTrigger(leg.Id, CallTrigger.Hold, suppressAnnouncement: true);
        }

        // Gli identificativi NON si azzerano: e' quello che distingue una conferenza
        // parcheggiata da due chiamate in attesa qualsiasi, e permette di riportarla
        // in linea intera invece che una gamba per volta.
        _log.LogInformation("Conferenza parcheggiata: {Count} partecipanti in attesa", conference.Count);

        if (!announce) return;

        _announcer.Announce(Announcement.High(
            AnnouncementTexts.ConferenceParked(_conference.ConferenceKeyName),
            _clock.Now,
            EarconKind.CallHeld,
            coalesceKey: "conference:state",
            braille: "~CONF"));
    }

    /// <summary>Riporta in linea una conferenza parcheggiata.</summary>
    private async Task<bool> ResumeConferenceAsync(CancellationToken cancellationToken)
    {
        var parked = ParkedConference;
        if (parked.Count < 2) return false;

        try
        {
            foreach (var leg in parked)
            {
                await _telephony.ResumeAsync(leg.Id, cancellationToken).ConfigureAwait(false);
            }

            await _telephony
                .StartConferenceAsync([.. parked.Select(l => l.Id)], cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Ripresa della conferenza non riuscita");
            await RestoreAfterFailedConferenceAsync(parked, cancellationToken).ConfigureAwait(false);
            return false;
        }

        foreach (var leg in parked)
        {
            ApplyTrigger(leg.Id, CallTrigger.ConferenceJoined, suppressAnnouncement: true);
        }

        _announcer.Announce(Announcement.High(
            AnnouncementTexts.ConferenceStarted(
                parked[0].RemoteParty, parked[1].RemoteParty, _conference.ConferenceKeyName),
            _clock.Now,
            EarconKind.ConferenceStarted,
            coalesceKey: "conference:state",
            braille: "CONF"));

        return true;
    }

    /// <summary>Chiude tutte le linee della conferenza e lo dice una volta sola.</summary>
    private async Task HangUpConferenceAsync(
        IReadOnlyList<Call> conference,
        CancellationToken cancellationToken)
    {
        await StopConferenceBridgeAsync(cancellationToken).ConfigureAwait(false);

        var parties = conference.Select(c => c.RemoteParty).ToList();

        foreach (var leg in conference)
        {
            try
            {
                await _telephony.HangUpAsync(leg.Id, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Chiusura della gamba {CallId} non riuscita", leg.Id);
            }

            ApplyTrigger(leg.Id, CallTrigger.HangUp, suppressAnnouncement: true);
        }

        lock (_gate) _conferenceIds.Clear();

        _log.LogInformation("Conferenza chiusa dall'operatore: {Count} linee", conference.Count);

        _announcer.Announce(Announcement.High(
            AnnouncementTexts.ConferenceHungUp(parties),
            _clock.Now,
            EarconKind.CallEnded,
            coalesceKey: "conference:state",
            braille: "libero"));

        await ResumeSingleRemainingHeldCallAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Riporta a una conversazione a due la conferenza da cui è uscito un
    /// partecipante.
    /// </summary>
    /// <remarks>
    /// <para>
    /// È il corrispettivo, per la conferenza, del recupero automatico dopo un
    /// trasferimento fallito. Con una gamba caduta il ponte audio non ha più nulla da
    /// mettere in comunicazione, e chi resta va riportato in una conversazione normale:
    /// altrimenti la sua chiamata resterebbe in uno stato che l'operatore non ha modo
    /// di riconoscere, con i comandi di attesa e di trasferimento che non la trovano.
    /// </para>
    /// <para>
    /// L'annuncio è uno solo e dice entrambe le cose — chi ha chiuso e con chi si
    /// resta — perché sono la stessa domanda: senza la seconda metà, l'operatore non
    /// sa se sta ancora parlando con qualcuno, e su una linea silenziosa non ha modo
    /// di scoprirlo se non parlando nel vuoto.
    /// </para>
    /// </remarks>
    private async Task CollapseConferenceAsync(CancellationToken cancellationToken)
    {
        List<string> ids;
        lock (_gate)
        {
            if (_conferenceIds.Count == 0) return;
            ids = [.. _conferenceIds];
        }

        var legs = ids.Select(GetCall).OfType<Call>().ToList();
        var live = legs.Where(c => c.State == CallState.Conferenced).ToList();

        // Conferenza ancora intera: non e' successo niente che la riguardi.
        if (live.Count > 1) return;

        await StopConferenceBridgeAsync(cancellationToken).ConfigureAwait(false);
        lock (_gate) _conferenceIds.Clear();

        if (live.Count == 0)
        {
            // Caso raro ma possibile: un guasto di rete porta via entrambe le gambe.
            // Le transizioni sono state taciute in attesa di questo annuncio, quindi
            // senza di esso la conferenza finirebbe in silenzio.
            _log.LogWarning("Conferenza terminata: nessun partecipante e' rimasto in linea");

            _announcer.Announce(Announcement.Critical(
                "Conferenza terminata: entrambe le linee sono cadute",
                _clock.Now,
                EarconKind.CallEnded,
                coalesceKey: "conference:state",
                braille: "libero"));

            return;
        }

        var survivor = live[0];
        var gone = legs.FirstOrDefault(c => c.Id != survivor.Id);

        ApplyTrigger(survivor.Id, CallTrigger.ConferenceLeft, suppressAnnouncement: true);

        _log.LogInformation(
            "Conferenza sciolta dall'uscita di {Gone}: resta in linea {Survivor}",
            gone?.Id ?? "-", survivor.Id);

        _announcer.Announce(new Announcement
        {
            Text = gone is null
                ? AnnouncementTexts.ConferenceEnded(survivor.RemoteParty, null)
                : AnnouncementTexts.ConferenceParticipantLeft(gone.RemoteParty, survivor.RemoteParty),
            Priority = AnnouncementPriority.High,
            Earcon = EarconKind.ConferenceEnded,
            CoalesceKey = "conference:state",
            BrailleText = $"={survivor.RemoteParty.DisplayName ?? survivor.RemoteParty.Number}",
            CreatedAt = _clock.Now,

            // Stessa deroga del recupero dopo un trasferimento fallito, e per lo stesso
            // motivo: la conversazione a cui si torna e' proprio l'oggetto
            // dell'annuncio. Soppresso perche' "c'e' una conversazione in corso",
            // l'operatore non saprebbe con chi.
            BypassConversationSilence = true,
        });
    }

    /// <summary>Smonta il ponte audio senza far cadere nulla se il motore protesta.</summary>
    private async Task StopConferenceBridgeAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _telephony.StopConferenceAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Il ponte audio e' locale: se non si smonta, il danno e' che i due
            // interlocutori continuano a sentirsi. Fastidioso, ma non vale far
            // fallire un comando che deve chiudere delle chiamate.
            _log.LogWarning(ex, "Chiusura del ponte audio della conferenza non riuscita");
        }
    }

    /// <summary>
    /// Rimette in attesa le chiamate che erano state riprese per una conferenza che
    /// non si è aperta.
    /// </summary>
    /// <remarks>
    /// Senza questo passo un tentativo fallito lascerebbe due linee entrambe in
    /// conversazione, con l'operatore che sente tutti e due e nessuno dei due che
    /// sente l'altro: uno stato che nessun comando successivo sa più raccontare.
    /// </remarks>
    private async Task RestoreAfterFailedConferenceAsync(
        IReadOnlyList<Call> resumed,
        CancellationToken cancellationToken)
    {
        foreach (var leg in resumed)
        {
            try
            {
                await _telephony.HoldAsync(leg.Id, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Ripristino dell'attesa su {CallId} non riuscito", leg.Id);
            }
        }

        _announcer.Announce(Announcement.High(
            "Conferenza non riuscita",
            _clock.Now,
            EarconKind.TransferFailed,
            coalesceKey: "conference:state"));
    }

    /// <summary>Compone un numero.</summary>
    /// <param name="destination">Numero o interno da chiamare.</param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <returns>
    /// Identificativo della chiamata creata; vuoto se le regole dell'account vietano la
    /// destinazione, e in quel caso il divieto è già stato detto all'operatore.
    /// </returns>
    /// <remarks>
    /// <para>
    /// La controparte che viene annunciata e conservata <b>non è sempre quello che si
    /// compone</b>: su una riunione i due differiscono, e la ragione è in
    /// <see cref="ZoomRoomConnector.Redact"/>.
    /// </para>
    /// <para>
    /// <b>Il divieto si chiede prima di comporre</b> e si dice a voce: un numero vietato che
    /// diventasse una chiamata fallita lascerebbe l'operatore a richiamarlo, convinto di un
    /// guasto. Si annuncia come la risposta a un comando, con il segnale del rifiuto, e la
    /// chiamata non esiste nemmeno per l'elenco delle ultime chiamate.
    /// </para>
    /// <para>
    /// L'operatore e l'elenco delle chiamate sentono e conservano la destinazione com'è
    /// scritta in rubrica, non quella riscritta dalle regole: «zero sei...» con lo zero della
    /// linea esterna davanti non è il numero che l'operatore riconosce. Quello composto
    /// davvero lo scrive il motore nel registro.
    /// </para>
    /// </remarks>
    public async Task<string> DialAsync(string destination, CancellationToken cancellationToken = default)
    {
        if (_telephony.CheckDialing(destination) is { IsBlocked: true } vietato)
        {
            _log.LogInformation(
                "Composizione di {Destination} non avviata: le regole dell'account vietano il prefisso {Prefisso}",
                destination, vietato.BlockedPrefix);

            _announcer.Announce(Announcement.CommandResponse(
                AnnouncementTexts.DialingBlocked(vietato.BlockedPrefix!), _clock.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);

            return string.Empty;
        }

        // La risoluzione in rubrica usa la destinazione INTERA, cosi' una riunione
        // ricorrente salvata come contatto — «Giunta settimanale» — viene riconosciuta
        // con il suo nome invece che con undici cifre.
        var resolved = await ResolvePartyAsync(destination, cancellationToken).ConfigureAwait(false);

        // DA QUI IN POI IL CODICE D'ACCESSO NON ESISTE PIU'.
        //
        // Su una riunione viaggia dentro il numero composto, quindi senza questa riga
        // finirebbe nel registro delle chiamate e — questo e' il punto — verrebbe
        // LETTO A VOCE ALTA in un centralino dove ci sono altre persone. L'archivio e'
        // cifrato e il file non e' il problema: il problema e' la voce. Il codice
        // d'accesso della giunta comunale pronunciato in uno stanzone e' un codice
        // diffuso.
        //
        // Su tutto cio' che non e' una riunione non cambia niente.
        resolved = resolved with { Number = ZoomRoomConnector.Redact(resolved.Number) };

        // Senza nome in rubrica, «ottocentododici milioni... chiocciola zoomcrc punto
        // com» e' quello che l'operatore sentirebbe. Dirgli «riunione Zoom» e il solo
        // identificativo e' la stessa informazione in una forma ascoltabile.
        if (string.IsNullOrWhiteSpace(resolved.DisplayName)
            && ZoomRoomConnector.Describe(destination) is { } riunione)
        {
            resolved = resolved with { DisplayName = riunione };
        }

        var callId = await _telephony.DialAsync(destination, cancellationToken).ConfigureAwait(false);

        var call = new Call(callId, CallDirection.Outbound, resolved, _clock.Now);
        lock (_gate) _calls[callId] = call;

        ApplyTrigger(callId, CallTrigger.OutgoingCall);
        return callId;
    }

    /// <summary>
    /// Registra una chiamata creata esternamente, per esempio la consultazione
    /// avviata dall'orchestratore del trasferimento.
    /// </summary>
    /// <param name="callId">Identificativo restituito dal motore telefonico.</param>
    /// <param name="party">Controparte.</param>
    /// <returns>La chiamata registrata.</returns>
    public Call RegisterOutboundCall(string callId, CallParty party)
    {
        var call = new Call(callId, CallDirection.Outbound, party, _clock.Now);
        lock (_gate) _calls[callId] = call;
        ApplyTrigger(callId, CallTrigger.OutgoingCall);
        return call;
    }

    // -----------------------------------------------------------------------
    // Motore della macchina a stati
    // -----------------------------------------------------------------------

    /// <summary>
    /// Applica un evento a una chiamata e produce il relativo annuncio.
    /// </summary>
    /// <param name="callId">Chiamata a cui applicare l'evento.</param>
    /// <param name="trigger">Evento.</param>
    /// <param name="endReason">Motivo di chiusura, se l'evento la comporta.</param>
    /// <param name="suppressAnnouncement">
    /// Se <c>true</c> la transizione avviene senza annuncio, perché chi chiama ne
    /// produrrà uno complessivo. Va usato con parsimonia: è l'unica scappatoia dalla
    /// regola "ogni transizione annuncia", e serve solo per le operazioni composte
    /// come l'alternanza, dove due annunci consecutivi confonderebbero.
    /// </param>
    /// <returns><c>true</c> se la transizione era lecita ed è stata applicata.</returns>
    public bool ApplyTrigger(
        string callId,
        CallTrigger trigger,
        CallEndReason? endReason = null,
        bool suppressAnnouncement = false)
    {
        Call? call;
        CallTransition transition;
        var now = _clock.Now;

        // Qualunque transizione chiude la fase di squillo: risposta, rifiuto,
        // riaggancio remoto o locale. Passa da qui anche il riaggancio dell'operatore,
        // che non arriva dagli eventi del motore telefonico.
        StopRingback(callId);

        lock (_gate)
        {
            if (!_calls.TryGetValue(callId, out call))
            {
                if (_purgedCallIds.Contains(callId))
                {
                    _log.LogDebug(
                        "Evento {Trigger} tardivo per la chiamata {CallId}, gia' conclusa: ignorato",
                        trigger, callId);
                }
                else
                {
                    _log.LogWarning("Evento {Trigger} per chiamata sconosciuta {CallId}", trigger, callId);
                }

                return false;
            }

            if (endReason is not null) call.SetEndReason(endReason.Value);

            if (!call.TryApply(trigger, now, out transition))
            {
                // Non e' un errore: la rete puo' consegnare eventi fuori sequenza
                // (un BYE duplicato, un 486 dopo un 200 OK). Si registra e si ignora.
                _log.LogDebug(
                    "Transizione non ammessa: {State} con {Trigger} sulla chiamata {CallId}",
                    call.State, trigger, callId);
                return false;
            }

            UpdateActiveCallTracking(call);
        }

        // Una transizione e' avvenuta: se ha portato una chiamata in squillo la
        // suoneria parte, se ne ha tolta una si ferma. Sta qui, nell'unico punto in cui
        // una chiamata cambia stato, e non nei singoli casi: i modi di smettere di
        // squillare sono quattro — risposta, rifiuto dell'operatore, CANCEL del
        // centralino, caduta della transazione — e ognuno dimenticato e' una suoneria
        // che non si spegne piu'.
        SyncRinger();

        // La conferenza conta come conversazione in corso: l'operatore sta parlando
        // con due persone, quindi la regola del silenzio durante la conversazione vale
        // a maggior ragione.
        _context.IsConversationActive = ActiveCall is not null || IsConferenceActive;

        if (!suppressAnnouncement)
        {
            _announcer.Announce(_mapper.Map(transition, call, now));
        }

        CallStateChanged?.Invoke(this, new CallStateChangedEventArgs(call, transition, now));

        if (CallStateMachine.IsTerminal(call.State)) SchedulePurge(callId);

        return true;
    }

    /// <summary>
    /// Aggiorna quale chiamata è considerata attiva. Va invocato dentro al lock.
    /// </summary>
    private void UpdateActiveCallTracking(Call call)
    {
        if (call.State == CallState.Active)
        {
            _activeCallId = call.Id;
            _lastHoldReminderAt = _clock.Now;
        }
        else if (_activeCallId == call.Id)
        {
            // SE C'E' UN'ALTRA CONVERSAZIONE APERTA, E' LEI LA CHIAMATA ATTIVA.
            //
            // Per un istante due linee possono essere in conversazione insieme: chi ha
            // risposto alla chiamata fatta da qui mentre l'operatore parlava gia' con
            // un altro, prima che OnCallProgress metta in attesa quest'ultimo. Il
            // riferimento segue l'ultima arrivata, e se una delle due lascia la
            // conversazione deve restare su quella rimasta: azzerarlo lasciava una
            // linea aperta che nessun comando trovava piu', e F3 rispondeva "nessuna
            // chiamata attiva".
            _activeCallId = _calls.Values
                .FirstOrDefault(c => c.Id != call.Id && c.State == CallState.Active)?.Id;
        }

        // IL CONTO DEL PROMEMORIA PARTE QUANDO PARTE L'ATTESA.
        //
        // Senza questa riga l'intervallo si misurava dall'ultimo promemoria o dalla
        // risposta, non dal momento in cui la chiamata e' stata messa in attesa: chi
        // parlava da ventuno secondi e metteva in attesa si sentiva il primo bip dopo
        // nove, chi metteva in attesa subito lo aspettava mezzo minuto. Il promemoria
        // serve a misurare da quanto qualcuno sta aspettando, quindi deve contare da
        // quando ha cominciato ad aspettare.
        if (call.State == CallState.Held) _lastHoldReminderAt = _clock.Now;
    }

    /// <summary>
    /// Fa avanzare i comportamenti temporizzati: al momento il promemoria di
    /// chiamata dimenticata in attesa.
    /// </summary>
    /// <param name="now">Istante corrente; se omesso si usa l'orologio iniettato.</param>
    /// <remarks>
    /// Richiamato dallo stesso ciclo che alimenta
    /// <see cref="AnnouncementService.Pump"/>. Il promemoria esiste perché un
    /// operatore non vedente non ha la spia della linea che lampeggia: senza un
    /// segnale periodico, una chiamata in attesa può restarci per minuti.
    /// </remarks>
    public void Pump(DateTimeOffset? now = null)
    {
        var timestamp = now ?? _clock.Now;

        if (_options.HoldReminderInterval <= TimeSpan.Zero) return;
        if (timestamp - _lastHoldReminderAt < _options.HoldReminderInterval) return;

        var held = HeldCalls;
        if (held.Count == 0) return;

        // Il promemoria non deve mai coprire la conversazione: se l'operatore sta
        // parlando resta il solo earcon, che passa comunque.
        var oldest = held.OrderByDescending(c => c.HoldDuration(timestamp)).First();
        _announcer.Announce(Announcement.Normal(
            AnnouncementTexts.HoldReminder(oldest.RemoteParty, oldest.HoldDuration(timestamp)),
            timestamp,
            EarconKind.HoldReminder,
            coalesceKey: "hold:reminder"));

        _lastHoldReminderAt = timestamp;
    }

    // -----------------------------------------------------------------------
    // Eventi dal motore telefonico
    // -----------------------------------------------------------------------

    /// <summary>Una chiamata entrante arrivata dal motore telefonico.</summary>
    /// <remarks>
    /// <para>
    /// <b>La chiamata squilla prima di sapere chi è.</b> La ricerca in rubrica di solito
    /// dura pochi millisecondi, ma la rubrica ha un solo lucchetto e la sincronizzazione
    /// con il gestionale lo tiene finché riscrive una fonte: in quei momenti il primo
    /// squillo arrivava in ritardo. Adesso la suoneria parte all'arrivo, e l'annuncio
    /// arriva quando la rubrica ha risposto, al massimo dopo
    /// <see cref="IncomingLookupLimit"/>.
    /// </para>
    /// <para>
    /// <b>Un CANCEL che arriva mentre si cerca non va perso.</b> Prima la chiamata non
    /// esisteva ancora per il resto del programma: l'evento veniva scartato come
    /// «chiamata sconosciuta», poi la chiamata veniva registrata in squillo e la
    /// suoneria non si fermava più. Adesso la chiusura aspetta che la chiamata sia
    /// registrata e poi si applica: la suoneria si ferma subito, l'annuncio dice che la
    /// chiamata è persa e il registro chiamate la conta.
    /// </para>
    /// </remarks>
    private async void OnIncomingCall(object? sender, IncomingCallEventArgs e)
    {
        try
        {
            // Interno o esterno si decide qui, con la soglia di adesso, e una volta
            // sola: la suoneria parte subito con quella giusta, senza aspettare la
            // rubrica, e l'annuncio dira' «interno» per lo stesso motivo.
            var interno = InternalNumbers.IsInternal(e.RemoteParty.Number, MaxInternalNumberLength);

            lock (_gate) _incomingInFlight[e.CallId] = new IncomingInFlight(interno);
            SyncRinger();

            // Il trasferimento restituito dal centralino porta la notizia nel nome:
            // «Rebound Transfer Call: Mario Rossi». Si toglie il prefisso PRIMA della
            // rubrica, cosi' il nome che resta e' quello del chiamante e, se dopo il
            // prefisso non c'e' niente, lo trova la rubrica dal numero.
            var remote = e.RemoteParty with { IsInternal = interno };
            var rebound = TransferRebound.TryStrip(remote.DisplayName, out var nomeDelChiamante);
            if (rebound)
            {
                remote = remote with { DisplayName = nomeDelChiamante };
                _log.LogInformation(
                    "Chiamata {CallId}: trasferimento restituito dal centralino, l'interno non l'ha presa",
                    e.CallId);
            }

            CallParty party;
            using (var limite = new CancellationTokenSource(IncomingLookupLimit))
            {
                party = await ResolveIncomingPartyAsync(remote, limite.Token).ConfigureAwait(false);
            }

            var call = new Call(e.CallId, CallDirection.Inbound, party, e.At);
            call.AttachIdentifiers(e.SipCallId);
            call.AttachQueue(e.QueueHint);
            if (rebound) call.MarkAsTransferRebound();

            lock (_gate) _calls[e.CallId] = call;

            ApplyTrigger(e.CallId, CallTrigger.IncomingCall);

            // Fino a qui una chiusura del centralino e' rimasta in attesa: vedi
            // DeferForIncomingInFlight. Adesso la chiamata esiste e la si puo' chiudere.
            CallProgressEventArgs? chiusa;
            lock (_gate)
            {
                chiusa = _incomingInFlight.Remove(e.CallId, out var arrivo) ? arrivo.EarlyEnd : null;
            }

            if (chiusa is not null)
            {
                _log.LogInformation(
                    "Chiamata {CallId}: chiusa dal centralino ({Trigger}) mentre si cercava il chiamante in rubrica",
                    e.CallId, chiusa.Trigger);

                OnCallProgress(this, chiusa);
            }
        }
        catch (Exception ex)
        {
            // Un'eccezione non gestita in un gestore async void terminerebbe il
            // processo. Su un posto operatore significa perdere tutte le chiamate in
            // corso per un errore nella risoluzione di un nome in rubrica.
            _log.LogError(ex, "Errore nella gestione della chiamata entrante {CallId}", e.CallId);
        }
        finally
        {
            // Dopo un errore la chiamata non diventera' mai una chiamata in squillo: la
            // suoneria partita all'arrivo va fermata qui, o non la ferma piu' nessuno.
            bool rimasta;
            lock (_gate) rimasta = _incomingInFlight.Remove(e.CallId);
            if (rimasta) SyncRinger();
        }
    }

    /// <summary>
    /// Trattiene la chiusura di una chiamata entrante che non è ancora stata registrata.
    /// </summary>
    /// <returns><c>true</c> se l'evento è stato trattenuto o scartato qui.</returns>
    /// <remarks>
    /// Vale finché <see cref="OnIncomingCall"/> non ha finito, anche nell'istante fra
    /// la registrazione e la fine: una chiusura che passasse dalla strada normale in
    /// quell'istante troverebbe la chiamata ancora a riposo, dove la tabella delle
    /// transizioni non la ammette, e andrebbe persa.
    /// </remarks>
    private bool DeferForIncomingInFlight(CallProgressEventArgs e)
    {
        lock (_gate)
        {
            if (!_incomingInFlight.TryGetValue(e.CallId, out var arrivo)) return false;

            var chiude = CallStateMachine.TryGetTarget(CallState.Alerting, e.Trigger, out var esito)
                         && CallStateMachine.IsTerminal(esito);

            if (!chiude)
            {
                // Una chiamata gia' registrata segue la strada normale; una che non lo
                // e' ancora non ha niente a cui applicare l'evento.
                if (_calls.ContainsKey(e.CallId)) return false;

                _log.LogDebug(
                    "Evento {Trigger} per la chiamata entrante {CallId} non ancora annunciata: ignorato",
                    e.Trigger, e.CallId);
                return true;
            }

            arrivo.EarlyEnd ??= e;
        }

        // La suoneria si ferma adesso, non quando la rubrica avra' risposto.
        SyncRinger();
        return true;
    }

    /// <summary>Una chiamata entrante che sta squillando ma non è ancora annunciata.</summary>
    /// <param name="isInternal">Se chiama un interno: decide la suoneria prima che la chiamata sia registrata.</param>
    private sealed class IncomingInFlight(bool isInternal)
    {
        /// <summary>Se chiama un interno.</summary>
        public bool IsInternal { get; } = isInternal;

        /// <summary>La chiusura arrivata dal centralino nel frattempo, se è arrivata.</summary>
        public CallProgressEventArgs? EarlyEnd { get; set; }
    }

    private void OnCallProgress(object? sender, CallProgressEventArgs e)
    {
        if (DeferForIncomingInFlight(e)) return;

        var call = GetCall(e.CallId);

        if (call is null && ForeignCallFilter?.Invoke(e.CallId) == true)
        {
            _log.LogDebug("Evento {Trigger} di una chiamata di servizio {CallId}: ignorato", e.Trigger, e.CallId);
            return;
        }

        if (call is not null && e.NegotiatedCodec is not null)
        {
            call.SetMediaProfile(e.NegotiatedCodec, e.IsWideband, e.IsEncrypted);
        }

        if (call is not null && e.SipStatus is { } status) call.SetEndStatusCode(status);
        if (call is not null && e.Q850Cause is { } cause) call.SetEndQ850Cause(cause);

        // Lo squillo della destinazione non e' una transizione: la chiamata resta in
        // Calling. Governa solo il tono di libero, e non produce annunci parlati
        // perche' si sovrapporrebbero al tono che sta per partire.
        if (e.Trigger == CallTrigger.RemoteRinging)
        {
            call?.MarkRemoteRinging(e.At);
            HandleRemoteRinging(e);
            return;
        }

        // Una gamba di conferenza che cade non si annuncia da sola. L'annuncio utile
        // e' quello complessivo, che dice anche con chi si resta in linea: sentendo
        // solo "Mario Rossi ha chiuso" l'operatore non saprebbe se la conferenza e'
        // finita, se ne e' rimasto uno, o se e' rimasto solo.
        var wasConferenced = call?.State == CallState.Conferenced
                             && e.Trigger is CallTrigger.RemoteHangUp or CallTrigger.Failed;

        // Quando risponde la chiamata fatta da qui mentre l'operatore parla gia' con un
        // altro, chi stava parlando va in attesa e l'operatore passa a chi ha appena
        // risposto. Il caso tipico: l'operatore compone, intanto squilla una chiamata e
        // lui risponde con F2. F2 mette in attesa la conversazione in corso, ma una
        // chiamata che sta ancora squillando dall'altra parte non si puo' mettere in
        // attesa: quando poi la destinazione risponde, senza questo ramo le linee in
        // conversazione diventavano due, entrambe sentivano l'operatore e il tasto di
        // chiusura ne trovava una sola.
        //
        // LA PRIORITA' E' DELLA CHIAMATA IN USCITA. E' la stessa regola del tasto di
        // chiusura, che fra la chiamata composta e quella che squilla chiude prima la
        // composta: la linea che l'operatore ha aperto lui e' quella su cui sta
        // lavorando. Chi ha appena sollevato la cornetta sta dicendo "pronto" e deve
        // trovare qualcuno; il chiamante messo in attesa si riprende con l'alternanza,
        // e l'annuncio dice con quale tasto.
        var answeredWhileTalking = e.Trigger == CallTrigger.RemoteAnswered
                                   && call?.State == CallState.Calling
                                   && IsSomeoneElseTalking(e.CallId);

        ApplyTrigger(
            e.CallId,
            e.Trigger,
            e.EndReason,
            suppressAnnouncement: wasConferenced || answeredWhileTalking);

        if (answeredWhileTalking && call is not null)
        {
            _ = HoldOthersForAnsweredCallAsync(call, CancellationToken.None);
            return;
        }

        if (wasConferenced)
        {
            _ = CollapseConferenceAsync(CancellationToken.None);
            return;
        }

        if (e.Trigger is CallTrigger.RemoteHangUp or CallTrigger.Failed)
        {
            _ = ResumeSingleRemainingHeldCallAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// <c>true</c> se l'operatore sta già parlando con qualcuno su una linea diversa
    /// da quella indicata: in conversazione o in conferenza.
    /// </summary>
    /// <param name="callId">Chiamata da escludere dal conto.</param>
    private bool IsSomeoneElseTalking(string callId)
    {
        lock (_gate)
        {
            return _calls.Values.Any(c => c.Id != callId
                                          && c.State is CallState.Active or CallState.Conferenced);
        }
    }

    /// <summary>
    /// Mette in attesa chi stava parlando con l'operatore, perché ha appena risposto
    /// la chiamata fatta da qui, e annuncia il passaggio.
    /// </summary>
    /// <param name="answered">Chiamata uscente appena risposta, già in conversazione.</param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <remarks>
    /// <para>
    /// Una conferenza si parcheggia intera, per la stessa ragione della risposta con
    /// F2: metterne in attesa una gamba sola lascerebbe l'altra a sentire l'operatore
    /// parlare con un terzo.
    /// </para>
    /// <para>
    /// L'annuncio passa anche durante la conversazione: l'operatore stava parlando con
    /// una persona e si ritrova in linea con un'altra, e deve saperlo prima di aprire
    /// bocca. Se l'attesa non riesce lo si dice, perché da quel momento l'operatore
    /// sta parlando a due persone insieme.
    /// </para>
    /// </remarks>
    private async Task HoldOthersForAnsweredCallAsync(Call answered, CancellationToken cancellationToken)
    {
        if (IsConferenceActive)
        {
            await ParkConferenceAsync(announce: false, cancellationToken).ConfigureAwait(false);

            _log.LogInformation(
                "Chiamata {CallId} risposta durante una conferenza: conferenza in attesa", answered.Id);

            _announcer.Announce(_mapper.AnsweredWhileTalking(answered, heldParty: null, _clock.Now));
            return;
        }

        List<Call> others;
        lock (_gate)
        {
            others = [.. _calls.Values.Where(c => c.Id != answered.Id && c.State == CallState.Active)];
        }

        if (others.Count == 0) return;

        var current = others[0];

        try
        {
            foreach (var other in others)
            {
                current = other;
                await _telephony.HoldAsync(other.Id, cancellationToken).ConfigureAwait(false);
                ApplyTrigger(other.Id, CallTrigger.Hold, suppressAnnouncement: true);
            }

            _log.LogInformation(
                "Chiamata {CallId} risposta mentre l'operatore era in conversazione: {Held} in attesa",
                answered.Id, string.Join(", ", others.Select(c => c.Id)));

            _announcer.Announce(_mapper.AnsweredWhileTalking(answered, others[0].RemoteParty, _clock.Now));
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Attesa della chiamata {CallId} non riuscita", current.Id);

            _announcer.Announce(Announcement.Critical(
                AnnouncementTexts.AnsweredWhileTalkingNotHeld(answered.RemoteParty, current.RemoteParty),
                _clock.Now,
                EarconKind.CallAnswered,
                coalesceKey: $"call:{answered.Id}:progress"));
        }
    }

    /// <summary>
    /// Avvia il tono di libero locale quando la rete non lo fornisce.
    /// </summary>
    /// <remarks>
    /// <para>
    /// È la differenza fra chiamare un esterno e chiamare un interno. Verso
    /// l'esterno il gestore manda il proprio tono come audio in banda e si sente;
    /// verso un interno il centralino spesso risponde con un semplice squillo senza
    /// audio, e fino a questa aggiunta l'operatore restava in silenzio senza sapere
    /// se la chiamata fosse partita, se l'interno stesse squillando o se il tasto non
    /// avesse funzionato.
    /// </para>
    /// <para>
    /// Il tono <b>non</b> viene generato quando la rete lo manda già: due toni con
    /// cadenze diverse sovrapposti sono peggio del silenzio, perché nessuno dei due
    /// resta riconoscibile.
    /// </para>
    /// </remarks>
    private void HandleRemoteRinging(CallProgressEventArgs e)
    {
        if (e.HasEarlyMedia)
        {
            _log.LogDebug(
                "Chiamata {CallId}: tono di libero fornito dalla rete, non se ne genera un altro", e.CallId);
            return;
        }

        lock (_gate)
        {
            // Un secondo 180 sulla stessa chiamata non deve far ripartire il tono
            // da capo: la cadenza si spezzerebbe a ogni ritrasmissione.
            if (_ringbackCallId == e.CallId) return;
            _ringbackCallId = e.CallId;
        }

        _log.LogDebug("Chiamata {CallId}: tono di libero generato in locale", e.CallId);
        _earcons?.StartRepeating(EarconKind.RemoteRinging, RingbackSilence);
    }

    /// <summary>Ferma il tono di libero, se stava suonando per questa chiamata.</summary>
    /// <remarks>
    /// Va fermato a qualunque esito, non solo alla risposta: rifiuto, occupato,
    /// riaggancio e annullamento locale lasciano tutti l'operatore con il tono che
    /// continua, e un tono che non finisce vale come informazione sbagliata.
    /// </remarks>
    private void StopRingback(string callId)
    {
        lock (_gate)
        {
            if (_ringbackCallId != callId) return;
            _ringbackCallId = null;
        }

        _earcons?.StopRepeating(EarconKind.RemoteRinging);
    }

    /// <summary>
    /// Allinea la suoneria allo stato delle chiamate: suona finché una chiamata
    /// entrante è in squillo, tace appena non lo è più.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Una chiamata entrante deve squillare finché non le si risponde.</b> Prima
    /// la suoneria era il solo earcon dell'annuncio di arrivo: suonava una volta e poi
    /// silenzio, mentre la chiamata continuava a squillare per il centralino. Per chi
    /// non vede lo schermo quel silenzio è indistinguibile da una chiamata finita, e
    /// dopo qualche secondo l'operatore smette di aspettarla.
    /// </para>
    /// <para>
    /// Quanto a lungo squillare non lo decide il posto operatore: lo decide il
    /// centralino, che chiude la chiamata con un <c>CANCEL</c> quando il suo tempo di
    /// squillo è scaduto. Qui si smette solo quando la chiamata non è più in squillo.
    /// </para>
    /// <para>
    /// La suoneria esce sulla via <see cref="EarconRouting"/> della famiglia, cioè sul
    /// dispositivo della suoneria e non su quello della conversazione: una seconda
    /// chiamata che arriva mentre l'operatore parla squilla negli altoparlanti, non
    /// nell'orecchio impegnato.
    /// </para>
    /// <para>
    /// <b>Tutti gli squilli partono da qui, il primo compreso.</b> Prima il primo lo
    /// suonava l'annuncio di arrivo, e la ripetizione partiva quattro secondi dopo
    /// l'inizio di quello. Con una suoneria personalizzata più lunga di quattro secondi
    /// i primi due squilli si sovrapponevano, la prima pausa era più corta delle altre,
    /// e alla risposta il primo squillo non si fermava: non era della ripetizione, e
    /// non lo poteva interrompere nessuno. Adesso ogni squillo è della ripetizione, si
    /// ferma appena la chiamata smette di squillare, e il successivo parte quattro
    /// secondi dopo la fine del precedente.
    /// </para>
    /// <para>
    /// <b>Dalla lettura dello stato al comando, tutto in fila.</b> Prima si leggeva
    /// quale chiamata squillava fuori dal lucchetto, si decideva dentro e si suonava
    /// fuori. Due transizioni quasi insieme — il CANCEL di una chiamata e l'arrivo della
    /// successiva — potevano incrociarsi: la prima, con una lettura ormai vecchia,
    /// fermava la suoneria appena avviata per la seconda, che squillava una volta sola.
    /// </para>
    /// </remarks>
    private void SyncRinger()
    {
        lock (_ringerGate)
        {
            string? squilla, prima;
            var suoneria = EarconKind.IncomingCall;

            lock (_gate)
            {
                squilla = RingingCallIdLocked();
                prima = _ringerCallId;

                // Riavviarla a ogni transizione spezzerebbe la cadenza: si agisce solo
                // quando cambia la chiamata per cui suona.
                if (squilla == prima) return;

                _ringerCallId = squilla;
                if (squilla is not null) suoneria = RingerKindLocked(squilla);
            }

            // Si ferma quella che suonava, che puo' essere l'altra.
            var suonava = _ringerKind;
            _ringerKind = suoneria;

            // Le righe di registro dicono cosa ha sentito l'operatore, che e' un'altra
            // domanda rispetto a cosa e' successo sulla rete: una suoneria che si ferma
            // mentre la chiamata e' ancora in piedi, o che continua dopo la fine, sono
            // due difetti diversi e nessuno dei due si vede nella traccia SIP.
            if (squilla is null)
            {
                _log.LogInformation(
                    "Suoneria fermata: la chiamata {CallId} non e' piu' in squillo ({Stato})",
                    prima, StatoPerIlRegistro(prima!));

                _earcons?.StopRepeating(suonava);
                return;
            }

            if (prima is null)
            {
                _log.LogInformation(
                    "Suoneria {Quale} avviata per la chiamata {CallId}", QualeSuoneria(suoneria), squilla);
                _earcons?.StartRepeating(suoneria, RingerSilence);
                return;
            }

            // Passa da una chiamata all'altra: la prima ha avuto risposta, o e' stata
            // chiusa, e la seconda squilla ancora. Lo squillo in corso si ferma —
            // apparteneva alla chiamata finita — e la seconda riprende dopo la pausa
            // di sempre, come se la cadenza continuasse.
            // Se la seconda e' dell'altro tipo cambia anche suono: lo squillo della
            // prima si ferma comunque, e la ripetizione nuova parte con l'altra
            // suoneria dopo la stessa pausa.
            _log.LogInformation(
                "Suoneria: la chiamata {Prima} non squilla piu' ({Stato}), continua {Quale} per la chiamata {CallId}",
                prima, StatoPerIlRegistro(prima), QualeSuoneria(suoneria), squilla);

            if (suonava != suoneria) _earcons?.StopRepeating(suonava);
            _earcons?.StartRepeating(suoneria, RingerSilence, RingerSilence);
        }
    }

    /// <summary>Quale suoneria suona per una chiamata in squillo.</summary>
    /// <remarks>
    /// <para>Da chiamare dentro <c>_gate</c>.</para>
    /// <para>
    /// Una chiamata appena arrivata porta con sé la decisione presa all'arrivo; una già
    /// registrata la porta nel chiamante, che è stato segnato interno con la stessa
    /// decisione. Le due strade danno lo stesso esito per la stessa chiamata, quindi il
    /// suono non cambia nell'istante in cui la chiamata viene registrata.
    /// </para>
    /// </remarks>
    private EarconKind RingerKindLocked(string callId)
    {
        var interno = _incomingInFlight.TryGetValue(callId, out var arrivo)
            ? arrivo.IsInternal
            : _calls.TryGetValue(callId, out var call) && call.RemoteParty.IsInternal;

        return interno ? EarconKind.IncomingInternalCall : EarconKind.IncomingCall;
    }

    /// <summary>Come le righe del registro nominano una suoneria.</summary>
    private static string QualeSuoneria(EarconKind kind)
        => kind == EarconKind.IncomingInternalCall ? "degli interni" : "delle chiamate esterne";

    /// <summary>La chiamata per cui deve suonare la suoneria, se ce n'è una.</summary>
    /// <remarks>
    /// <para>Da chiamare dentro <c>_gate</c>.</para>
    /// <para>
    /// Prima le chiamate già annunciate e in squillo, poi quelle appena arrivate e
    /// ancora senza nome (vedi <see cref="OnIncomingCall"/>). Una chiamata che il
    /// centralino ha già chiuso mentre si cercava il nome non squilla più, anche
    /// nell'istante in cui risulta ancora in squillo prima di essere chiusa.
    /// </para>
    /// </remarks>
    private string? RingingCallIdLocked()
    {
        foreach (var call in _calls.Values)
        {
            if (call.State != CallState.Alerting) continue;
            if (_incomingInFlight.TryGetValue(call.Id, out var arrivo) && arrivo.EarlyEnd is not null) continue;

            return call.Id;
        }

        // Registrata ma non ancora in squillo e' l'istante fra la registrazione e la
        // transizione: e' la stessa chiamata, e la suoneria non deve interrompersi.
        foreach (var (id, arrivo) in _incomingInFlight)
        {
            if (arrivo.EarlyEnd is not null) continue;
            if (!_calls.TryGetValue(id, out var call) || call.State == CallState.Idle) return id;
        }

        return null;
    }

    /// <summary>Lo stato di una chiamata come lo scrivono le righe della suoneria.</summary>
    private string StatoPerIlRegistro(string callId)
    {
        var call = GetCall(callId);
        if (call is not null) return call.State.ToString();

        bool appenaArrivata;
        lock (_gate) appenaArrivata = _incomingInFlight.ContainsKey(callId);

        return appenaArrivata ? "chiusa prima dell'annuncio" : "chiamata rimossa";
    }

    /// <summary>Ultimo stato di registrazione già annunciato.</summary>
    private SipRegistrationState? _lastAnnouncedRegistration;

    /// <summary>
    /// Annuncia i cambiamenti della registrazione SIP, una volta per cambiamento.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il controllo qui non è un doppione di quello del motore telefonico</b>,
    /// anche se la domanda che pone è la stessa. Là serve a non mentire sul nome
    /// dell'evento; qui serve a proteggere l'orecchio dell'operatore da qualunque
    /// sorgente — il motore simulato, quello che commuta fra due account e li
    /// rilancia, e qualunque motore venga dopo. È il punto in cui un annuncio di
    /// troppo si sente, e va difeso dove si sente.
    /// </para>
    /// <para>
    /// Perché conta: il segnale acustico dell'annuncio viene suonato <b>prima</b> di
    /// ogni valutazione sulla voce e non è sopprimibile. Una frase di troppo durante
    /// una conversazione viene scartata dalla pipeline; il suono che la accompagna no,
    /// e arriva all'operatore mentre parla al telefono.
    /// </para>
    /// </remarks>
    private void OnRegistrationStateChanged(object? sender, SipRegistrationState state)
    {
        if (state.RepresentsSameStateAs(_lastAnnouncedRegistration)) return;

        _lastAnnouncedRegistration = state;

        var announcement = state.IsReachable
            ? Announcement.High(
                AnnouncementTexts.RegistrationChanged(state),
                _clock.Now,
                EarconKind.RegistrationRestored,
                coalesceKey: "sip:registration")
            : Announcement.Critical(
                AnnouncementTexts.RegistrationChanged(state),
                _clock.Now,
                EarconKind.RegistrationLost,
                coalesceKey: "sip:registration",
                braille: "NON REG");

        // IN CODA, anche quando e' critico. All'avvio la registrazione arriva insieme
        // alla cuffia e all'aggiornamento, e il critico che interrompeva tagliava a
        // meta' la frase di prima: l'operatore sentiva spezzoni e nessuna notizia
        // intera. In coda «in corso» seguito subito da «registrato» si dice una volta
        // sola, e il critico aspetta al piu' la fine di una frase. Vedi
        // Announcement.Sequential.
        _announcer.Announce(announcement with { Sequential = true });
    }

    // -----------------------------------------------------------------------
    // Ausiliari
    // -----------------------------------------------------------------------

    /// <summary>
    /// Se dopo la chiusura di una chiamata ne resta esattamente una in attesa, la
    /// riprende automaticamente.
    /// </summary>
    /// <remarks>
    /// Comportamento deliberato e non ovvio. L'alternativa sarebbe lasciare
    /// l'operatore in silenzio con qualcuno in attesa che non sa di essere stato
    /// dimenticato. Con una sola chiamata residua l'intenzione è inequivocabile;
    /// con due o più non lo è, e infatti in quel caso non si fa nulla e si lascia
    /// scegliere l'operatore.
    /// </remarks>
    private async Task ResumeSingleRemainingHeldCallAsync(CancellationToken cancellationToken)
    {
        if (ActiveCall is not null) return;

        // Durante una conferenza non esiste una "chiamata attiva", ma l'operatore sta
        // parlando: riprendere anche una terza linea gli metterebbe in un orecchio
        // qualcuno che non c'entra con la conversazione in corso.
        if (IsConferenceActive) return;

        var held = HeldCalls;
        if (held.Count != 1) return;

        try
        {
            await _telephony.ResumeAsync(held[0].Id, cancellationToken).ConfigureAwait(false);
            ApplyTrigger(held[0].Id, CallTrigger.Resume);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Ripresa automatica della chiamata {CallId} non riuscita", held[0].Id);
        }
    }

    /// <summary>
    /// Cerca in rubrica il numero di chi sta chiamando e ne completa
    /// l'identificazione.
    /// </summary>
    /// <param name="party">Controparte come l'ha consegnata la segnalazione.</param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <remarks>
    /// <para>
    /// La ricerca si fa <b>sempre</b>, anche quando la segnalazione porta già un nome.
    /// Il nome dichiarato nell'intestazione SIP lo sceglie chi chiama, e su una linea
    /// esterna non c'è nulla che ne garantisca la verità; quello della rubrica è stato
    /// verificato da chi l'ha compilata. Prima si saltava la ricerca appena arrivava un
    /// nome dalla rete, e su un centralino che li fornisce quasi sempre significava non
    /// consultare mai la rubrica: né l'interno né la resa fonetica del cognome
    /// arrivavano all'annuncio.
    /// </para>
    /// <para>
    /// Il nome della segnalazione resta comunque la prima scelta quando c'è: è quello
    /// che il centralino ha deciso di mostrare per quella chiamata, e può essere più
    /// specifico della scheda in rubrica.
    /// </para>
    /// <para>
    /// <b>Salvo quando il nome è il numero stesso.</b> Allora non è una scelta del
    /// centralino ma l'assenza di un nome, e dargli la precedenza nascondeva il
    /// nominativo di rubrica dietro «4021 (4021)». Allo stesso modo una voce di rubrica
    /// senza nome non presta il proprio numero: vedi <see cref="CallParty.MeaningfulName"/>
    /// e <see cref="Contact.NameOrDescription"/>.
    /// </para>
    /// </remarks>
    private async Task<CallParty> ResolveIncomingPartyAsync(CallParty party, CancellationToken cancellationToken)
    {
        if (_contacts is null || string.IsNullOrWhiteSpace(party.Number)) return party;

        try
        {
            var matches = await _contacts.ResolveByNumberAsync(party.Number, cancellationToken)
                .ConfigureAwait(false);

            if (matches.Count == 0)
            {
                // Va registrato quanto il ritrovamento: davanti a "ha annunciato solo
                // il numero" e' la riga che distingue un contatto assente da una
                // rubrica che non ha risposto.
                _log.LogInformation("Chiamante {Number} non presente in rubrica", party.Number);
                return party;
            }

            var contact = matches[0];

            _log.LogInformation(
                "Chiamante {Number} riconosciuto in rubrica: {Name}, interno {Extension}{Altre}",
                party.Number,
                contact.EffectiveDisplayName,
                contact.ExtensionNumber ?? "-",
                matches.Count > 1 ? $", e altre {matches.Count - 1} voci sullo stesso numero" : string.Empty);

            // IL NOME ANNUNCIATO RESTA QUELLO DELLA PRIMA VOCE, ANCHE SU UN INTERNO
            // CONDIVISO.
            //
            // La tentazione era aggiungere "o una di altre sette voci sullo stesso
            // numero". Non si puo': questo nome finisce nel registro chiamate e nel
            // campo braille da sedici caratteri, dove la qualifica occuperebbe tutto lo
            // spazio e il nome verrebbe troncato via. L'ambiguita' resta nel registro
            // diagnostico, e in rubrica l'operatore trova tutte le voci quando gli
            // servono; l'ordinamento dell'archivio garantisce almeno che la prima sia
            // sempre la stessa e la piu' rappresentativa, invece di una a caso.
            return party with
            {
                DisplayName = party.MeaningfulName ?? CallParty.MeaningfulNameOf(contact.NameOrDescription, party.Number),
                PhoneticName = contact.PhoneticName,
                IsKnownContact = true,
                Extension = contact.ExtensionNumber,
                Department = contact.Department,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Non e' un guasto: la rubrica era occupata, di solito da una
            // sincronizzazione. Va scritto, perche' davanti a «ha detto solo il
            // numero» e' la riga che distingue questo caso da un contatto assente.
            _log.LogInformation(
                "Rubrica senza risposta entro {Limite} ms per il chiamante {Number}: si annuncia il numero",
                IncomingLookupLimit.TotalMilliseconds, party.Number);
            return party;
        }
        catch (Exception ex)
        {
            // La rubrica non deve mai impedire di annunciare una chiamata: se la
            // risoluzione fallisce si annuncia il numero, che e' comunque utile.
            _log.LogWarning(ex, "Risoluzione del chiamante {Number} non riuscita", party.Number);
            return party;
        }
    }

    private async Task<CallParty> ResolvePartyAsync(string destination, CancellationToken cancellationToken)
    {
        var party = new CallParty(destination);
        if (_contacts is null) return party;

        try
        {
            var matches = await _contacts.ResolveByNumberAsync(destination, cancellationToken)
                .ConfigureAwait(false);

            if (matches.Count == 0) return party;

            var contact = matches[0];

            return party with
            {
                DisplayName = CallParty.MeaningfulNameOf(contact.NameOrDescription, destination),
                PhoneticName = contact.PhoneticName,
                IsKnownContact = true,
                Extension = contact.ExtensionNumber,
                Department = contact.Department,
            };
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Risoluzione della destinazione {Destination} non riuscita", destination);
            return party;
        }
    }

    /// <summary>
    /// Rimuove dalla memoria una chiamata terminata, dopo una finestra di grazia.
    /// </summary>
    /// <remarks>
    /// La finestra serve perché il motore telefonico può ancora consegnare eventi
    /// tardivi sulla stessa chiamata, e perché l'operatore può chiedere la durata
    /// dell'ultima chiamata subito dopo averla chiusa.
    /// </remarks>
    private void SchedulePurge(string callId)
    {
        _ = Task.Delay(TimeSpan.FromSeconds(30)).ContinueWith(_ =>
        {
            lock (_gate)
            {
                if (_calls.TryGetValue(callId, out var call) && CallStateMachine.IsTerminal(call.State))
                {
                    _calls.Remove(callId);

                    _purgedCallIds.Enqueue(callId);
                    while (_purgedCallIds.Count > PurgedCallMemory) _purgedCallIds.Dequeue();
                }
            }
        }, TaskScheduler.Default);

        // Il contatore serve solo alla diagnostica: quante chiamate ha gestito la
        // sessione. E' l'informazione che l'operatore chiede a fine turno.
        Interlocked.Increment(ref _callCounter);
    }

    /// <summary>Numero di chiamate gestite dall'avvio dell'applicazione.</summary>
    public int HandledCallCount => _callCounter;

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        _telephony.IncomingCall -= OnIncomingCall;
        _telephony.CallProgress -= OnCallProgress;
        _telephony.RegistrationStateChanged -= OnRegistrationStateChanged;
        _telephony.SrtpDowngraded -= OnSrtpDowngraded;

        // Un tono che sopravvive alla chiusura del gestore continuerebbe a suonare
        // per sempre: sono gli earcon ripetuti del prodotto e vanno spenti a mano.
        lock (_gate) _incomingInFlight.Clear();

        _earcons?.StopRepeating(EarconKind.RemoteRinging);
        _earcons?.StopRepeating(EarconKind.IncomingCall);
        _earcons?.StopRepeating(EarconKind.IncomingInternalCall);

        return ValueTask.CompletedTask;
    }
}

/// <summary>Dati dell'evento di cambio stato di una chiamata.</summary>
/// <param name="Call">Chiamata interessata, con lo stato già aggiornato.</param>
/// <param name="Transition">Transizione applicata.</param>
/// <param name="At">Istante della transizione.</param>
public sealed record CallStateChangedEventArgs(Call Call, CallTransition Transition, DateTimeOffset At);
