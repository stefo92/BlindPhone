using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Speech;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BlindPhone.Core.Services;

/// <summary>
/// Un cliente che aspetta un collega occupato, come lo vede l'elenco.
/// </summary>
/// <param name="Id">Identificativo dell'attesa, stabile finché il cliente aspetta.</param>
/// <param name="Place">Dove aspetta.</param>
/// <param name="Customer">Il cliente.</param>
/// <param name="Colleague">Numero del collega che aspetta.</param>
/// <param name="ColleagueSpeech">Il collega come si pronuncia.</param>
/// <param name="Since">Da quando aspetta.</param>
/// <param name="IsHandingOver">Se lo si sta passando in questo momento.</param>
public sealed record WaitingCustomer(
    string Id,
    WaitPlace Place,
    CallParty Customer,
    string Colleague,
    string ColleagueSpeech,
    DateTimeOffset Since,
    bool IsHandingOver)
{
    /// <summary>La riga dell'elenco, per esempio «Mario Rossi per 2229, in attesa da 1 minuto».</summary>
    /// <param name="now">Istante corrente.</param>
    public string Describe(DateTimeOffset now)
        => ColleagueWaitTexts.ListItem(Customer, ColleagueSpeech, now - Since, IsHandingOver);
}

/// <summary>
/// Tiene in attesa i clienti destinati a un collega occupato e glieli passa appena si
/// libera.
/// </summary>
/// <remarks>
/// <para>
/// <b>Il problema.</b> Il centralino in uso non mette in coda le chiamate verso un
/// interno occupato: senza questa classe, a un collega occupato non si può passare
/// nessuno, e l'operatore deve tenere il cliente in attesa lui, ricordarsi di riprovare,
/// e intanto non può rispondere ad altri.
/// </para>
/// <para>
/// <b>Che cosa fa.</b> Quando il trasferimento trova l'interno occupato,
/// <see cref="TransferOrchestrator"/> invece di riprendere il cliente lo affida qui. Il
/// cliente sente musica e messaggio, l'operatore è libero, e la classe richiama il
/// collega a intervalli — o lo sorveglia con lo stato del centralino, dove c'è — e gli
/// passa il cliente appena squilla o risponde. Se l'attesa dura troppo, il cliente torna
/// all'operatore o va nella segreteria del collega: non resta mai senza esito.
/// </para>
/// <para>
/// <b>Tre modalità</b> (vedi <see cref="WaitMode"/>): sulla linea dell'operatore, su un
/// secondo interno registrato da BlindPhone, o lasciando l'attesa al centralino. Le
/// prime due tengono il cliente sotto controllo; la terza no, e per questo il cliente
/// non compare nell'elenco.
/// </para>
/// <para>
/// <b>Nessun numero e nessun nome nel registro</b> (R12): il registro dice che cosa è
/// successo a un'attesa, non a chi.
/// </para>
/// </remarks>
public sealed class ColleagueWaitService : IDisposable
{
    private static readonly TimeSpan ArrivalTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(40);
    private static readonly TimeSpan ReturnTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan BlfReaction = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan HandOverTimeout = TimeSpan.FromSeconds(60);

    private readonly ITelephonyEngine _telephony;
    private readonly CallSessionManager _calls;
    private readonly IAnnouncer _announcer;
    private readonly IHoldAudioSource? _holdAudio;
    private readonly IRelayLine? _relay;
    private readonly PresenceMonitorService? _presence;
    private readonly IClock _clock;
    private readonly ILogger<ColleagueWaitService> _log;

    private readonly Lock _gate = new();
    private readonly List<Entry> _entries = [];
    private readonly List<(ITelephonyEngine Engine, CallProgressEventArgs Args)> _orphans = [];
    private readonly List<PbxHandOff> _pbxHandOffs = [];
    private readonly List<ExpectedReturn> _expectedReturns = [];

    private ITelephonyEngine? _relayEngine;
    private int _dialsInFlight;
    private Entry? _lastAutomatic;
    private string[] _watchedColleagues = [];
    private string? _candidate;
    private int _sequence;
    private bool _disposed;

    /// <summary>Crea il servizio.</summary>
    /// <param name="telephony">Motore telefonico della postazione.</param>
    /// <param name="calls">Gestore delle chiamate della postazione.</param>
    /// <param name="announcer">Pipeline degli annunci.</param>
    /// <param name="options">Parametri; la stessa istanza si aggiorna quando cambiano le impostazioni.</param>
    /// <param name="holdAudio">Chi prepara musica e messaggio; senza, l'attesa sulla linea non è disponibile.</param>
    /// <param name="relay">Interno d'appoggio, se configurato.</param>
    /// <param name="presence">Stato degli interni dal centralino, se c'è.</param>
    /// <param name="clock">Sorgente del tempo.</param>
    /// <param name="logger">Registro diagnostico.</param>
    public ColleagueWaitService(
        ITelephonyEngine telephony,
        CallSessionManager calls,
        IAnnouncer announcer,
        ColleagueWaitOptions? options = null,
        IHoldAudioSource? holdAudio = null,
        IRelayLine? relay = null,
        PresenceMonitorService? presence = null,
        IClock? clock = null,
        ILogger<ColleagueWaitService>? logger = null)
    {
        _telephony = telephony;
        _calls = calls;
        _announcer = announcer;
        _holdAudio = holdAudio;
        _relay = relay;
        _presence = presence;
        _clock = clock ?? SystemClock.Instance;
        _log = logger ?? NullLogger<ColleagueWaitService>.Instance;
        Options = options ?? new ColleagueWaitOptions();

        _telephony.CallProgress += OnOperatorProgress;
        _telephony.TransferProgress += OnOperatorTransferProgress;
        _calls.CallStateChanged += OnCallStateChanged;
        _calls.ForeignCallFilter = IsProbeOnOperatorLine;

        if (_relay is not null)
        {
            _relay.Changed += OnRelayChanged;
            AttachRelayEngine(_relay.Engine);
        }
    }

    /// <summary>Parametri correnti.</summary>
    public ColleagueWaitOptions Options { get; }

    /// <summary>Interno dell'operatore, per far tornare i clienti dall'interno d'appoggio.</summary>
    public Func<string?> OperatorExtension { get; set; } = () => null;

    /// <summary>Nome del tasto che annulla, da dire nell'annuncio dell'attesa.</summary>
    public string CancelKeyName { get; set; } = "ESC";

    /// <summary>Nome del tasto che riprende una chiamata in attesa sulla linea.</summary>
    public string ResumeKeyName { get; set; } = "F4";

    /// <summary>Sollevato quando l'elenco dei clienti in attesa cambia; da un thread qualsiasi.</summary>
    public event EventHandler? CustomersChanged;

    /// <summary>I clienti in attesa, dal più vecchio.</summary>
    public IReadOnlyList<WaitingCustomer> Customers
    {
        get
        {
            lock (_gate)
            {
                return [.. _entries.OrderBy(e => e.Since).Select(e => e.Snapshot())];
            }
        }
    }

    /// <summary>Quanti clienti aspettano.</summary>
    public int Count
    {
        get { lock (_gate) return _entries.Count; }
    }

    /// <summary><c>true</c> se c'è almeno un cliente in attesa: aggiornamenti e chiusura devono tenerne conto.</summary>
    public bool HasWaitingCustomers => Count > 0;

    /// <summary>
    /// La modalità in uso adesso: <see cref="WaitMode.Auto"/> diventa appoggio o linea
    /// secondo lo stato dell'interno d'appoggio.
    /// </summary>
    public WaitMode EffectiveMode => Options.Mode switch
    {
        WaitMode.Auto => _relay?.IsReady == true ? WaitMode.Appoggio : WaitMode.Linea,
        var m => m,
    };

    /// <summary>
    /// <c>true</c> se la chiusura vale come «occupato»: il motivo riconosciuto dal motore
    /// o uno dei codici che il tecnico ha aggiunto.
    /// </summary>
    /// <param name="reason">Motivo di chiusura.</param>
    /// <param name="sipStatus">Codice della risposta SIP, se noto.</param>
    public bool IsBusy(CallEndReason? reason, int? sipStatus)
        => reason == CallEndReason.Busy
           || (sipStatus is { } status && Options.BusyCodes.Contains(status));

    /// <summary>
    /// Che cosa vuol dire, per l'attesa, il rifiuto di un collega.
    /// </summary>
    /// <param name="colleague">Numero del collega.</param>
    /// <param name="reason">Motivo di chiusura tradotto dal motore.</param>
    /// <param name="sipStatus">Codice della risposta SIP, se noto.</param>
    /// <param name="rang">Se il telefono del collega aveva squillato prima del rifiuto.</param>
    /// <remarks>
    /// <para>
    /// I codici di occupato valgono sempre come occupato, come prima. I codici ambigui
    /// (<see cref="ColleagueWaitOptions.AmbiguousRefusalCodes"/>) valgono come occupato
    /// solo se arrivano <b>prima di uno squillo</b> e il BLF del collega dice occupato o
    /// in squillo: è l'unico segnale che separa l'occupato dallo spento.
    /// </para>
    /// <para>
    /// Senza BLF per quel collega non si mette in attesa nessuno: un cliente che
    /// aspetta per cinque minuti un interno spento è peggio di un cliente che torna
    /// subito all'operatore.
    /// </para>
    /// </remarks>
    public RefusalVerdict ClassifyRefusal(string colleague, CallEndReason? reason, int? sipStatus, bool rang)
    {
        if (IsBusy(reason, sipStatus)) return RefusalVerdict.Busy;
        if (rang || sipStatus is not { } status || !Options.AmbiguousRefusalCodes.Contains(status))
            return RefusalVerdict.NotBusy;

        return LivePresenceOf(colleague) switch
        {
            PresenceState.Busy or PresenceState.Ringing => RefusalVerdict.Busy,
            PresenceState.DoNotDisturb => RefusalVerdict.DoNotDisturb,
            PresenceState.Offline => RefusalVerdict.Offline,
            null => RefusalVerdict.BusyOrUnreachable,
            _ => RefusalVerdict.Unreachable,
        };
    }

    /// <summary>
    /// Lo stato del collega che il centralino sta dicendo adesso; <c>null</c> se non lo
    /// dice, perché il BLF manca o perché per quell'interno non arriva.
    /// </summary>
    /// <remarks>
    /// Diversamente da <see cref="PresenceOf"/> non guarda come il tecnico ha scelto di
    /// riconoscere il collega libero: qui serve sapere se è occupato adesso, e il BLF,
    /// quando c'è, lo dice comunque.
    /// </remarks>
    internal PresenceState? LivePresenceOf(string colleague)
    {
        if (_presence is null || !_presence.IsAvailable) return null;

        var state = _presence.Get(colleague);
        return state == PresenceState.Unknown ? null : state;
    }

    /// <summary>
    /// Come <see cref="ClassifyRefusal"/>, ma se dal BLF non si sa ancora niente aspetta
    /// la prima notifica per <see cref="ColleagueWaitOptions.PresenceGrace"/>.
    /// </summary>
    /// <param name="colleague">Numero del collega.</param>
    /// <param name="reason">Motivo di chiusura tradotto dal motore.</param>
    /// <param name="sipStatus">Codice della risposta SIP, se noto.</param>
    /// <param name="rang">Se il telefono del collega aveva squillato prima del rifiuto.</param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <remarks>
    /// Nella prova del 10 dicembre 2026 il centralino ha rifiutato un interno occupato
    /// 28 millesimi di secondo dopo «100 Trying»: la notifica del BLF, se la
    /// sottoscrizione era appena partita, poteva non essere ancora arrivata. Il cliente
    /// intanto è in attesa sulla linea dell'operatore, e un secondo e mezzo in più lì è
    /// meglio di un'attesa negata per una notifica in ritardo.
    /// </remarks>
    public async Task<RefusalVerdict> ClassifyRefusalAsync(
        string colleague,
        CallEndReason? reason,
        int? sipStatus,
        bool rang,
        CancellationToken cancellationToken = default)
    {
        var verdict = ClassifyRefusal(colleague, reason, sipStatus, rang);
        if (verdict != RefusalVerdict.BusyOrUnreachable || _presence is not { IsAvailable: true }) return verdict;

        var step = TimeSpan.FromMilliseconds(100);
        for (var waited = TimeSpan.Zero; waited < Options.PresenceGrace; waited += step)
        {
            await Task.Delay(step, cancellationToken).ConfigureAwait(false);

            verdict = ClassifyRefusal(colleague, reason, sipStatus, rang);
            if (verdict != RefusalVerdict.BusyOrUnreachable) return verdict;
        }

        return verdict;
    }

    /// <summary>
    /// Fa sorvegliare con il BLF il collega a cui l'operatore sta trasferendo, perché lo
    /// stato sia noto quando arriva la sua risposta.
    /// </summary>
    /// <param name="colleague">Numero del collega; <c>null</c> per smettere.</param>
    /// <remarks>
    /// Senza, lo stato si conosceva solo per gli interni già guardati per altri motivi
    /// (colleghi del turno, campo di composizione), e per gli altri un rifiuto non
    /// poteva mai valere come occupato.
    /// </remarks>
    public void WatchCandidate(string? colleague)
    {
        var value = string.IsNullOrWhiteSpace(colleague) ? null : colleague.Trim();
        lock (_gate)
        {
            if (string.Equals(_candidate, value, StringComparison.Ordinal)) return;
            _candidate = value;
        }

        UpdatePresenceWatch();
    }

    // -----------------------------------------------------------------------
    // Presa in carico
    // -----------------------------------------------------------------------

    /// <summary>
    /// Prende il cliente in attesa perché il collega è occupato.
    /// </summary>
    /// <param name="customer">Chiamata del cliente, sulla linea dell'operatore.</param>
    /// <param name="colleague">Numero del collega.</param>
    /// <param name="colleagueSpeech">Il collega come si pronuncia.</param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <returns>
    /// <see cref="WaitRefusal.None"/> se il cliente è in attesa (o è partito verso
    /// l'appoggio o il centralino); altrimenti il motivo, e il cliente è rimasto dov'era:
    /// riprenderlo tocca a chi ha chiamato.
    /// </returns>
    public async Task<WaitRefusal> TakeOverAsync(
        Call customer,
        string colleague,
        string colleagueSpeech,
        CancellationToken cancellationToken = default)
    {
        var mode = EffectiveMode;
        if (mode == WaitMode.No) return WaitRefusal.Disabled;

        if (mode != WaitMode.Centralino && Count >= Math.Clamp(Options.MaxWaiting, 1, ColleagueWaitOptions.AbsoluteMaxWaiting))
            return WaitRefusal.Full;

        var now = _clock.Now;

        switch (mode)
        {
            case WaitMode.Centralino:
                return await SendToPbxAsync(customer, colleague, colleagueSpeech, cancellationToken).ConfigureAwait(false);

            case WaitMode.Appoggio:
                return await SendToRelayAsync(customer, colleague, colleagueSpeech, now, cancellationToken).ConfigureAwait(false);

            default:
                return HoldOnLine(customer, colleague, colleagueSpeech, now);
        }
    }

    private WaitRefusal HoldOnLine(Call customer, string colleague, string colleagueSpeech, DateTimeOffset now)
    {
        if (_holdAudio is null) return WaitRefusal.NoAudio;

        HoldAudio audio;
        try
        {
            audio = _holdAudio.Build(Options);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Attesa su occupato: audio dell'attesa non disponibile");
            return WaitRefusal.NoAudio;
        }

        if (!_telephony.BeginLocalHold(customer.Id, audio)) return WaitRefusal.NoAudio;

        if (!_calls.ApplyTrigger(customer.Id, CallTrigger.ColleagueWaitStarted, suppressAnnouncement: true))
        {
            _telephony.EndLocalHold(customer.Id);
            return WaitRefusal.Failed;
        }

        var entry = new Entry(NextId(), WaitPlace.Linea, customer.RemoteParty, colleague, colleagueSpeech, now, Options.HandOver)
        {
            CustomerCallId = customer.Id,
            Phase = Phase.Waiting,
        };

        Add(entry);
        _log.LogInformation("Attesa su occupato {Id}: cliente in attesa sulla linea", entry.Id);

        AnnounceStarted(entry);
        return WaitRefusal.None;
    }

    private async Task<WaitRefusal> SendToRelayAsync(
        Call customer,
        string colleague,
        string colleagueSpeech,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (_relay is not { IsReady: true, Extension: { Length: > 0 } relayExtension }) return WaitRefusal.RelayNotReady;

        var entry = new Entry(NextId(), WaitPlace.Appoggio, customer.RemoteParty, colleague, colleagueSpeech, now, Options.HandOver)
        {
            OperatorCallId = customer.Id,
            Phase = Phase.Arriving,
            Deadline = now + ArrivalTimeout,
        };

        Add(entry);

        if (!await BlindTransferFromOperatorAsync(customer, relayExtension, cancellationToken).ConfigureAwait(false))
        {
            Remove(entry);
            return WaitRefusal.Failed;
        }

        _log.LogInformation("Attesa su occupato {Id}: cliente inviato all'interno d'appoggio", entry.Id);
        AnnounceStarted(entry);
        return WaitRefusal.None;
    }

    private async Task<WaitRefusal> SendToPbxAsync(
        Call customer,
        string colleague,
        string colleagueSpeech,
        CancellationToken cancellationToken)
    {
        lock (_gate) _pbxHandOffs.Add(new PbxHandOff(customer.Id, customer.RemoteParty, colleagueSpeech));

        if (!await BlindTransferFromOperatorAsync(customer, Options.PbxPrefix + colleague, cancellationToken).ConfigureAwait(false))
        {
            lock (_gate) _pbxHandOffs.RemoveAll(h => h.CallId == customer.Id);
            return WaitRefusal.Failed;
        }

        _log.LogInformation("Attesa su occupato: cliente passato al centralino");

        _announcer.Announce(new Announcement
        {
            Text = ColleagueWaitTexts.LeftToPbx(customer.RemoteParty, colleagueSpeech),
            Priority = AnnouncementPriority.High,
            Earcon = EarconKind.TransferSucceeded,
            CoalesceKey = "transfer:result",
            BrailleText = ColleagueWaitTexts.LeftToPbx(customer.RemoteParty, colleagueSpeech),
            CreatedAt = _clock.Now,
            BypassConversationSilence = true,
        });

        return WaitRefusal.None;
    }

    /// <summary>
    /// Trasferimento cieco dalla linea dell'operatore. Il cliente deve stare «in
    /// trasferimento», perché l'esito lo chiuda come trasferito o lo riprenda.
    /// </summary>
    private async Task<bool> BlindTransferFromOperatorAsync(Call customer, string destination, CancellationToken cancellationToken)
    {
        if (customer.State is CallState.Active or CallState.Held)
        {
            _calls.ApplyTrigger(customer.Id, CallTrigger.TransferStarted, suppressAnnouncement: true);
        }

        try
        {
            await _telephony.BlindTransferAsync(customer.Id, destination, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Attesa su occupato: trasferimento del cliente non riuscito");
            return false;
        }
    }

    private void AnnounceStarted(Entry entry)
    {
        lock (_gate) _lastAutomatic = entry;

        var text = ColleagueWaitTexts.Started(entry.Customer, entry.ColleagueSpeech, CancelKeyName);

        // Passa anche durante una conversazione: e' la risposta al tasto che l'operatore
        // ha appena premuto, e senza la frase non saprebbe dove e' finito il cliente.
        _announcer.Announce(new Announcement
        {
            Text = text,
            Priority = AnnouncementPriority.High,
            Earcon = EarconKind.CallHeld,
            CoalesceKey = "transfer:result",
            BrailleText = text,
            CreatedAt = _clock.Now,
            BypassConversationSilence = true,
        });
    }

    // -----------------------------------------------------------------------
    // Azioni dell'operatore
    // -----------------------------------------------------------------------

    /// <summary>
    /// <c>true</c> se il tasto di annullamento riprende l'ultimo cliente andato in attesa
    /// da solo: è passato da poco, ed è ancora in attesa.
    /// </summary>
    public bool CanTakeBackLatest
    {
        get
        {
            lock (_gate)
            {
                return _lastAutomatic is { } last
                       && _entries.Contains(last)
                       && last.Phase is Phase.Waiting or Phase.Probing or Phase.Arriving
                       && _clock.Now - last.Since <= Options.TakeBackWindow;
            }
        }
    }

    /// <summary>Riprende l'ultimo cliente andato in attesa da solo, se si fa ancora in tempo.</summary>
    /// <param name="cancellationToken">Token di annullamento.</param>
    public async Task<bool> TakeBackLatestAsync(CancellationToken cancellationToken = default)
    {
        Entry? last;
        lock (_gate) last = CanTakeBackLatestUnlocked() ? _lastAutomatic : null;

        if (last is null)
        {
            _announcer.Announce(Announcement.CommandResponse(ColleagueWaitTexts.NothingToTakeBack, _clock.Now));
            return false;
        }

        return await ResumeAsync(last.Id, cancellationToken).ConfigureAwait(false);
    }

    private bool CanTakeBackLatestUnlocked()
        => _lastAutomatic is { } last
           && _entries.Contains(last)
           && last.Phase is Phase.Waiting or Phase.Probing or Phase.Arriving
           && _clock.Now - last.Since <= Options.TakeBackWindow;

    /// <summary>
    /// L'operatore riprende il cliente: torna in conversazione con lui, e chi era in
    /// linea va in attesa.
    /// </summary>
    /// <param name="id">Attesa da chiudere.</param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    public async Task<bool> ResumeAsync(string id, CancellationToken cancellationToken = default)
    {
        var entry = Claim(id, Leaving.TakeBack);
        if (entry is null) return false;

        await StopProbeAsync(entry, cancellationToken).ConfigureAwait(false);

        if (entry.Place == WaitPlace.Linea)
        {
            await _calls.HoldTalkingAsync(cancellationToken).ConfigureAwait(false);

            _telephony.EndLocalHold(entry.CustomerCallId!);
            _calls.ApplyTrigger(entry.CustomerCallId!, CallTrigger.Resume, suppressAnnouncement: true);
            Remove(entry);

            Say(ColleagueWaitTexts.TakenBack(entry.Customer), EarconKind.CallResumed);
            return true;
        }

        // Dall'appoggio il cliente torna con un trasferimento verso l'interno
        // dell'operatore, a cui la postazione risponde da sola.
        var operatorExtension = OperatorExtension();
        if (string.IsNullOrWhiteSpace(operatorExtension) || entry.CustomerCallId is null)
        {
            Release(entry);
            Say(ColleagueWaitTexts.TakeBackFailed(entry.Customer), EarconKind.CommandRejected);
            return false;
        }

        lock (_gate)
        {
            _expectedReturns.Add(new ExpectedReturn(entry.Customer, _clock.Now + ReturnTimeout));
        }

        if (!await BlindTransferFromRelayAsync(entry, operatorExtension, cancellationToken).ConfigureAwait(false))
        {
            lock (_gate) _expectedReturns.RemoveAll(r => r.Customer == entry.Customer);
            Release(entry);
            Say(ColleagueWaitTexts.TakeBackFailed(entry.Customer), EarconKind.CommandRejected);
            return false;
        }

        Say(ColleagueWaitTexts.ComingBack(entry.Customer), EarconKind.CallResumed);
        return true;
    }

    /// <summary>L'operatore chiude la chiamata del cliente in attesa.</summary>
    /// <param name="id">Attesa da chiudere.</param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    public async Task<bool> CloseAsync(string id, CancellationToken cancellationToken = default)
    {
        var entry = Claim(id, Leaving.Close);
        if (entry is null) return false;

        await StopProbeAsync(entry, cancellationToken).ConfigureAwait(false);

        try
        {
            if (entry.Place == WaitPlace.Linea)
            {
                await _telephony.HangUpAsync(entry.CustomerCallId!, cancellationToken).ConfigureAwait(false);
                _calls.ApplyTrigger(entry.CustomerCallId!, CallTrigger.HangUp, suppressAnnouncement: true);
            }
            else if (entry.CustomerCallId is { } relayCall && _relayEngine is { } relay)
            {
                await relay.HangUpAsync(relayCall, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Attesa su occupato {Id}: chiusura non riuscita", entry.Id);
        }

        Remove(entry);
        Say(ColleagueWaitTexts.Closed(entry.Customer), EarconKind.CallEnded);
        return true;
    }

    /// <summary>Il cliente aspetta un altro interno, e lo si prova subito.</summary>
    /// <param name="id">Attesa da cambiare.</param>
    /// <param name="colleague">Nuovo interno.</param>
    /// <param name="colleagueSpeech">Il nuovo interno come si pronuncia.</param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    public async Task<bool> RedirectAsync(
        string id,
        string colleague,
        string colleagueSpeech,
        CancellationToken cancellationToken = default)
    {
        Entry? entry;
        lock (_gate)
        {
            entry = _entries.FirstOrDefault(e => e.Id == id && e.Phase is Phase.Waiting or Phase.Probing);
        }

        if (entry is null || string.IsNullOrWhiteSpace(colleague)) return false;

        await StopProbeAsync(entry, cancellationToken).ConfigureAwait(false);

        lock (_gate)
        {
            entry.Colleague = colleague.Trim();
            entry.ColleagueSpeech = colleagueSpeech;
            entry.HandOver = Options.HandOver;
            entry.LastProbeAt = null;
            entry.ProbeNow = true;
            entry.Phase = Phase.Waiting;
        }

        RaiseChanged();
        UpdatePresenceWatch();
        Say(ColleagueWaitTexts.Redirected(entry.Customer, colleagueSpeech), EarconKind.None);
        return true;
    }

    /// <summary>
    /// Passa tutti i clienti in attesa al numero di ripiego, prima che il programma si
    /// chiuda; senza numero di ripiego li chiude.
    /// </summary>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <returns>Quanti clienti sono stati passati o chiusi.</returns>
    public async Task<int> HandOffAllAsync(CancellationToken cancellationToken = default)
    {
        Entry[] all;
        lock (_gate) all = [.. _entries];

        var fallback = Options.FallbackNumber.Trim();
        var done = 0;

        foreach (var entry in all)
        {
            lock (_gate)
            {
                if (!_entries.Contains(entry)) continue;
                entry.Leaving = Leaving.Shutdown;
                entry.Phase = Phase.Leaving;
            }

            await StopProbeAsync(entry, cancellationToken).ConfigureAwait(false);

            try
            {
                var engine = EngineFor(entry);
                var callId = entry.CustomerCallId;

                if (engine is not null && callId is not null)
                {
                    if (fallback.Length > 0)
                        await engine.BlindTransferAsync(callId, fallback, cancellationToken).ConfigureAwait(false);
                    else
                        await engine.HangUpAsync(callId, cancellationToken).ConfigureAwait(false);
                }

                done++;
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Attesa su occupato {Id}: passaggio alla chiusura non riuscito", entry.Id);
            }
        }

        _log.LogInformation("Attesa su occupato: {Count} clienti passati alla chiusura", done);
        return done;
    }

    // -----------------------------------------------------------------------
    // Ciclo periodico
    // -----------------------------------------------------------------------

    /// <summary>
    /// Fa avanzare le attese: richiamate, scadenze, arrivi mancati. Si chiama dal ciclo
    /// dell'applicazione, ogni decimo di secondo.
    /// </summary>
    /// <param name="now">Istante corrente; se assente si usa l'orologio.</param>
    public void Pump(DateTimeOffset? now = null)
    {
        if (_disposed) return;
        var t = now ?? _clock.Now;

        List<Entry> toProbe = [];
        List<Entry> toExpire = [];
        List<Entry> toHandOver = [];
        List<Entry> stuckProbes = [];
        List<Entry> missing = [];
        var changed = false;

        lock (_gate)
        {
            _expectedReturns.RemoveAll(r => r.Deadline < t);

            foreach (var entry in _entries)
            {
                switch (entry.Phase)
                {
                    case Phase.Arriving when entry.Deadline is { } deadline && t > deadline:
                        missing.Add(entry);
                        break;

                    case Phase.Waiting when t - entry.Since >= Options.MaxWait:
                    case Phase.Probing when t - entry.Since >= Options.MaxWait && entry.HandOverAt is null:
                        toExpire.Add(entry);
                        break;

                    case Phase.Probing when entry.HandOverAt is { } at && t >= at:
                        entry.HandOverAt = null;
                        toHandOver.Add(entry);
                        break;

                    case Phase.Probing when entry.ProbeStartedAt is { } started && t - started > ProbeTimeout:
                        stuckProbes.Add(entry);
                        break;

                    // Un passaggio di cui il centralino non ha mai detto l'esito: il
                    // cliente e' ancora qui, quindi torna in attesa.
                    case Phase.HandingOver when entry.HandOverStartedAt is { } handing && t - handing > HandOverTimeout:
                        entry.Phase = Phase.Waiting;
                        entry.LastProbeAt = t;
                        entry.ColleagueRinging = false;
                        changed = true;
                        break;

                    case Phase.Leaving when entry.Deadline is { } retry && t > retry:
                        // Un'uscita (scadenza) che non e' andata a buon fine: si riprova.
                        entry.Phase = Phase.Waiting;
                        entry.Deadline = null;
                        toExpire.Add(entry);
                        break;
                }
            }

            // Un collega alla volta: piu' clienti per lo stesso interno passano in ordine
            // di arrivo (R6), e si richiama solo per il primo della fila.
            foreach (var group in _entries
                         .Where(e => e.Phase is Phase.Waiting or Phase.Probing or Phase.HandingOver)
                         .GroupBy(e => e.Colleague, StringComparer.Ordinal))
            {
                if (group.Any(e => e.Phase is Phase.Probing or Phase.HandingOver)) continue;

                var first = group.OrderBy(e => e.Since).First();
                if (toExpire.Contains(first)) continue;
                if (IsProbeDue(first, t)) toProbe.Add(first);
            }

            foreach (var entry in toProbe)
            {
                entry.Phase = Phase.Probing;
                entry.ProbeStartedAt = t;
                entry.LastProbeAt = t;
                entry.ProbeNow = false;
            }
        }

        if (changed) RaiseChanged();

        foreach (var entry in missing)
        {
            _log.LogWarning("Attesa su occupato {Id}: il cliente non e' arrivato all'interno d'appoggio", entry.Id);
            Remove(entry);
        }

        foreach (var entry in stuckProbes) _ = AbandonProbeAsync(entry, t);
        foreach (var entry in toHandOver) _ = HandOverAsync(entry);
        foreach (var entry in toExpire) _ = ExpireAsync(entry);
        foreach (var entry in toProbe) _ = ProbeAsync(entry);
    }

    private bool IsProbeDue(Entry entry, DateTimeOffset now)
    {
        if (entry.ProbeNow) return true;

        var since = now - (entry.LastProbeAt ?? entry.Since);
        var presence = PresenceOf(entry.Colleague);

        if (presence is { } state)
        {
            // Con lo stato dal centralino si chiama appena dice «libero», e altrimenti
            // solo per il controllo periodico che copre le notifiche perse.
            if (state == PresenceState.Available && since >= BlfReaction) return true;
            return since >= Options.ControlProbeInterval;
        }

        return since >= Options.ProbeInterval;
    }

    private PresenceState? PresenceOf(string colleague)
    {
        if (Options.FreeDetection == FreeDetection.Richiamata) return null;
        if (_presence is null || !_presence.IsAvailable) return null;
        if (Options.ToneOnlyExtensions.Contains(colleague)) return null;

        var state = _presence.Get(colleague);
        return state == PresenceState.Unknown ? null : state;
    }

    // -----------------------------------------------------------------------
    // Richiamata del collega
    // -----------------------------------------------------------------------

    private async Task ProbeAsync(Entry entry)
    {
        var engine = EngineFor(entry);
        if (engine is null || entry.CustomerCallId is null)
        {
            lock (_gate) if (entry.Phase == Phase.Probing) entry.Phase = Phase.Waiting;
            return;
        }

        string probeId;
        Interlocked.Increment(ref _dialsInFlight);

        try
        {
            probeId = await engine.DialSilentAsync(entry.Colleague, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogInformation(ex, "Attesa su occupato {Id}: richiamata non partita", entry.Id);
            lock (_gate) if (entry.Phase == Phase.Probing) entry.Phase = Phase.Waiting;
            return;
        }
        finally
        {
            Interlocked.Decrement(ref _dialsInFlight);
        }

        List<CallProgressEventArgs> early;
        bool stillWanted;

        lock (_gate)
        {
            stillWanted = _entries.Contains(entry) && entry.Phase == Phase.Probing;
            entry.ProbeCallId = probeId;
            entry.ProbeEngine = engine;

            early = [.. _orphans.Where(o => o.Engine == engine && o.Args.CallId == probeId).Select(o => o.Args)];
            _orphans.RemoveAll(o => o.Engine == engine && o.Args.CallId == probeId);
            if (_dialsInFlight == 0) _orphans.Clear();
        }

        if (!stillWanted)
        {
            // L'operatore ha ripreso o chiuso il cliente mentre la chiamata partiva.
            await HangUpQuietlyAsync(engine, probeId).ConfigureAwait(false);
            return;
        }

        _log.LogDebug("Attesa su occupato {Id}: richiamata del collega", entry.Id);

        engine.SetToneListener(
            probeId,
            Options.BusyCadence,
            Options.RingbackCadence,
            tone => OnProbeTone(entry, probeId, tone));

        foreach (var args in early) HandleProbeProgress(entry, args);
    }

    private void OnProbeTone(Entry entry, string probeId, InBandTone tone)
    {
        lock (_gate)
        {
            if (entry.ProbeCallId != probeId || entry.Phase != Phase.Probing) return;
        }

        switch (tone)
        {
            case InBandTone.Busy:
                _log.LogDebug("Attesa su occupato {Id}: tono di occupato", entry.Id);
                _ = AbandonProbeAsync(entry, _clock.Now);
                break;

            case InBandTone.Ringback:
                OnColleagueRinging(entry);
                break;
        }
    }

    private void HandleProbeProgress(Entry entry, CallProgressEventArgs e)
    {
        switch (e.Trigger)
        {
            case CallTrigger.RemoteRinging:
                OnColleagueRinging(entry);
                break;

            case CallTrigger.RemoteAnswered:
                OnColleagueAnswered(entry);
                break;

            case CallTrigger.RemoteRejected:
            case CallTrigger.RemoteHangUp:
            case CallTrigger.Failed:
                OnProbeEnded(entry, e);
                break;
        }
    }

    private void OnColleagueRinging(Entry entry)
    {
        bool handOver;
        lock (_gate)
        {
            if (entry.Phase != Phase.Probing) return;
            entry.ColleagueRinging = true;
            entry.UnreachableStrikes = 0;
            handOver = entry.HandOver == HandOverMoment.Squillo;
        }

        if (handOver) _ = HandOverAsync(entry);
    }

    private void OnColleagueAnswered(Entry entry)
    {
        HandOverMoment moment;
        string? probeId;
        ITelephonyEngine? engine;

        lock (_gate)
        {
            if (entry.Phase != Phase.Probing) return;
            moment = entry.HandOver;
            probeId = entry.ProbeCallId;
            engine = entry.ProbeEngine;
        }

        if (moment != HandOverMoment.Annuncio || probeId is null || engine is null)
        {
            _ = HandOverAsync(entry);
            return;
        }

        // Con l'annuncio il collega sente prima chi gli si passa; il passaggio parte
        // finita la frase, dal ciclo periodico.
        var speech = _holdAudio?.RenderSpeech(ColleagueWaitTexts.AnnounceToColleague(entry.Customer));
        if (speech is not { } s || s.Pcm.Length == 0)
        {
            _ = HandOverAsync(entry);
            return;
        }

        engine.PlayToRemote(probeId, s.Pcm, s.SampleRate);

        lock (_gate)
        {
            entry.HandOverAt = _clock.Now
                               + TimeSpan.FromSeconds((double)s.Pcm.Length / s.SampleRate)
                               + TimeSpan.FromMilliseconds(400);
        }
    }

    private void OnProbeEnded(Entry entry, CallProgressEventArgs e)
    {
        // Lo stato si legge fuori dal blocco: il servizio della presenza ha il suo.
        var presence = LivePresenceOf(entry.Colleague);
        bool unreachable;
        int strikes;

        lock (_gate)
        {
            if (entry.Phase != Phase.Probing) return;

            // IL BLF DICE «LIBERO» E L'INTERNO RIFIUTA SENZA SQUILLARE: NON SI RAGGIUNGE.
            //
            // Succede con un telefono spento o staccato dalla rete: il centralino lo
            // rifiuta come se fosse occupato (480 o 603), mentre il BLF, che guarda
            // solo le conversazioni, lo dà per libero. Senza questo conto il servizio
            // lo richiamava ogni tre secondi fino alla scadenza, e il cliente aspettava
            // cinque minuti per niente. Serve più di un rifiuto di fila, perché uno solo
            // può essere il collega che ha appena preso un'altra chiamata e il BLF che
            // non l'ha ancora detto.
            var refusedWithoutRinging = !entry.ColleagueRinging
                                        && e.SipStatus is { } status
                                        && Options.AmbiguousRefusalCodes.Contains(status)
                                        && !IsBusy(e.EndReason, e.SipStatus);

            entry.UnreachableStrikes = refusedWithoutRinging && (presence is PresenceState.Available or PresenceState.Offline)
                ? entry.UnreachableStrikes + 1
                : 0;
            strikes = entry.UnreachableStrikes;
            unreachable = strikes >= Math.Max(1, Options.UnreachableStrikes);
            if (unreachable) entry.Unreachable = true;

            entry.Phase = Phase.Waiting;
            entry.ProbeCallId = null;
            entry.ProbeEngine = null;
            entry.ProbeStartedAt = null;
            entry.HandOverAt = null;
            entry.ColleagueRinging = false;
            entry.LastProbeAt = _clock.Now;
        }

        _log.LogDebug(
            "Attesa su occupato {Id}: richiamata chiusa ({Reason}, {Status}, causa Q.850 {Cause})",
            entry.Id, e.EndReason, e.SipStatus, e.Q850Cause);

        if (!unreachable) return;

        _log.LogInformation(
            "Attesa su occupato {Id}: il BLF dice {Presence} ma l'interno rifiuta senza squillare ({Status}, causa Q.850 {Cause}) per {Strikes} volte di fila: non raggiungibile, il cliente torna all'operatore",
            entry.Id, presence, e.SipStatus, e.Q850Cause, strikes);

        _ = ExpireAsync(entry);
    }

    private async Task AbandonProbeAsync(Entry entry, DateTimeOffset now)
    {
        string? probeId;
        ITelephonyEngine? engine;

        lock (_gate)
        {
            if (entry.Phase != Phase.Probing) return;
            probeId = entry.ProbeCallId;
            engine = entry.ProbeEngine;
            entry.Phase = Phase.Waiting;
            entry.ProbeCallId = null;
            entry.ProbeEngine = null;
            entry.ProbeStartedAt = null;
            entry.HandOverAt = null;
            entry.ColleagueRinging = false;
            entry.LastProbeAt = now;
        }

        if (engine is not null && probeId is not null)
            await HangUpQuietlyAsync(engine, probeId).ConfigureAwait(false);
    }

    private async Task StopProbeAsync(Entry entry, CancellationToken cancellationToken)
    {
        string? probeId;
        ITelephonyEngine? engine;

        lock (_gate)
        {
            probeId = entry.ProbeCallId;
            engine = entry.ProbeEngine;
            entry.ProbeCallId = null;
            entry.ProbeEngine = null;
            entry.ProbeStartedAt = null;
            entry.HandOverAt = null;
        }

        if (engine is not null && probeId is not null)
            await HangUpQuietlyAsync(engine, probeId).ConfigureAwait(false);
    }

    private async Task HangUpQuietlyAsync(ITelephonyEngine engine, string callId)
    {
        engine.SetToneListener(callId, default, default, null);

        try
        {
            await engine.HangUpAsync(callId, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Chiusura della richiamata non riuscita");
        }
    }

    // -----------------------------------------------------------------------
    // Passaggio al collega
    // -----------------------------------------------------------------------

    private async Task HandOverAsync(Entry entry)
    {
        string? probeId;
        string? customerId;
        ITelephonyEngine? engine;

        lock (_gate)
        {
            if (entry.Phase != Phase.Probing) return;

            probeId = entry.ProbeCallId;
            customerId = entry.CustomerCallId;
            engine = entry.ProbeEngine;
            if (probeId is null || customerId is null || engine is null) return;

            entry.Phase = Phase.HandingOver;
            entry.HandOverStartedAt = _clock.Now;
        }

        RaiseChanged();
        engine.SetToneListener(probeId, default, default, null);
        _log.LogInformation("Attesa su occupato {Id}: il collega e' libero, passaggio del cliente", entry.Id);

        try
        {
            await engine.AttendedTransferAsync(customerId, probeId, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Attesa su occupato {Id}: passaggio non riuscito", entry.Id);
            await HandOverFailedAsync(entry, TransferOutcome.Failed).ConfigureAwait(false);
        }
    }

    private void OnHandOverOutcome(Entry entry, TransferOutcome outcome)
    {
        if (outcome == TransferOutcome.Succeeded)
        {
            if (entry.Place == WaitPlace.Linea && entry.CustomerCallId is { } id)
            {
                _calls.ApplyTrigger(id, CallTrigger.TransferCompleted, suppressAnnouncement: true);
            }

            Remove(entry);
            _log.LogInformation("Attesa su occupato {Id}: cliente passato al collega", entry.Id);

            Say(ColleagueWaitTexts.HandedOver(entry.Customer, entry.ColleagueSpeech), EarconKind.TransferSucceeded);
            return;
        }

        _ = HandOverFailedAsync(entry, outcome);
    }

    private async Task HandOverFailedAsync(Entry entry, TransferOutcome outcome)
    {
        await StopProbeAsync(entry, CancellationToken.None).ConfigureAwait(false);

        bool fellBack;
        lock (_gate)
        {
            if (!_entries.Contains(entry)) return;

            // Il centralino che non accetta il passaggio su una chiamata che squilla lo
            // accetta di solito su una chiamata risposta: per questo cliente si
            // ripiega, e si riprova subito.
            fellBack = outcome == TransferOutcome.RejectedByPbx && entry.HandOver == HandOverMoment.Squillo;
            if (fellBack) entry.HandOver = HandOverMoment.Risposta;

            entry.Phase = Phase.Waiting;
            entry.ColleagueRinging = false;
            entry.LastProbeAt = _clock.Now;
            entry.ProbeNow = fellBack;
        }

        RaiseChanged();

        if (fellBack)
        {
            _log.LogInformation("Attesa su occupato {Id}: passaggio sullo squillo rifiutato, si passa alla risposta", entry.Id);
            return;
        }

        Say(ColleagueWaitTexts.HandOverFailed(entry.Customer, entry.ColleagueSpeech), EarconKind.TransferFailed);
    }

    // -----------------------------------------------------------------------
    // Scadenza
    // -----------------------------------------------------------------------

    private async Task ExpireAsync(Entry entry)
    {
        lock (_gate)
        {
            if (!_entries.Contains(entry) || entry.Phase is Phase.HandingOver or Phase.Leaving or Phase.Arriving) return;
            entry.Phase = Phase.Leaving;
            entry.Leaving = Leaving.Expire;
        }

        await StopProbeAsync(entry, CancellationToken.None).ConfigureAwait(false);

        // Il collega che non si raggiunge non ha nemmeno la segreteria da offrire con
        // certezza: il cliente torna all'operatore, che sa perché e decide lui.
        var unreachable = entry.Unreachable;
        var toVoicemail = !unreachable
                          && Options.Expiry == WaitExpiry.Segreteria
                          && Options.VoicemailPrefix.Trim().Length > 0;

        if (!unreachable) _log.LogInformation("Attesa su occupato {Id}: tempo massimo raggiunto", entry.Id);

        if (toVoicemail)
        {
            var destination = Options.VoicemailPrefix.Trim() + entry.Colleague;
            var sent = entry.Place == WaitPlace.Linea
                ? await BlindTransferOnLineAsync(entry, destination).ConfigureAwait(false)
                : await BlindTransferFromRelayAsync(entry, destination, CancellationToken.None).ConfigureAwait(false);

            if (sent) return;
        }

        if (entry.Place == WaitPlace.Linea)
        {
            // Torna in attesa sulla linea dell'operatore. La musica continua: la cuffia
            // gli si ricollega quando l'operatore lo riprende.
            _calls.ApplyTrigger(entry.CustomerCallId!, CallTrigger.Hold, suppressAnnouncement: true);
            Remove(entry);
            Say(
                unreachable
                    ? ColleagueWaitTexts.UnreachableOnLine(entry.Customer, entry.ColleagueSpeech, ResumeKeyName)
                    : ColleagueWaitTexts.ExpiredOnLine(entry.Customer, ResumeKeyName),
                EarconKind.HoldReminder);
            return;
        }

        var operatorExtension = OperatorExtension();
        if (!string.IsNullOrWhiteSpace(operatorExtension)
            && await BlindTransferFromRelayAsync(entry, operatorExtension, CancellationToken.None).ConfigureAwait(false))
        {
            Say(
                unreachable
                    ? ColleagueWaitTexts.Unreachable(entry.Customer, entry.ColleagueSpeech)
                    : ColleagueWaitTexts.Expired(entry.Customer, entry.ColleagueSpeech, WaitExpiry.Ritorna),
                EarconKind.HoldReminder);
            return;
        }

        // Non si sa dove mandarlo: resta in attesa, e si riprova fra poco. Il cliente
        // non deve mai restare senza esito, ma nemmeno essere chiuso.
        lock (_gate) entry.Deadline = _clock.Now + RetryAfterFailure;
    }

    private async Task<bool> BlindTransferOnLineAsync(Entry entry, string destination)
    {
        try
        {
            lock (_gate) entry.Deadline = _clock.Now + RetryAfterFailure;
            await _telephony.BlindTransferAsync(entry.CustomerCallId!, destination, CancellationToken.None).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Attesa su occupato {Id}: trasferimento non riuscito", entry.Id);
            return false;
        }
    }

    private async Task<bool> BlindTransferFromRelayAsync(Entry entry, string destination, CancellationToken cancellationToken)
    {
        var relay = _relayEngine;
        if (relay is null || entry.CustomerCallId is null) return false;

        try
        {
            lock (_gate) entry.Deadline = _clock.Now + RetryAfterFailure;
            await relay.BlindTransferAsync(entry.CustomerCallId, destination, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Attesa su occupato {Id}: trasferimento dall'appoggio non riuscito", entry.Id);
            return false;
        }
    }

    private void OnLeaveOutcome(Entry entry, TransferOutcome outcome)
    {
        if (outcome == TransferOutcome.Succeeded)
        {
            if (entry.Place == WaitPlace.Linea && entry.CustomerCallId is { } id)
            {
                _calls.ApplyTrigger(id, CallTrigger.TransferCompleted, suppressAnnouncement: true);
            }

            Remove(entry);

            if (entry.Leaving == Leaving.Expire && Options.Expiry == WaitExpiry.Segreteria && entry.Place == WaitPlace.Linea)
            {
                Say(ColleagueWaitTexts.Expired(entry.Customer, entry.ColleagueSpeech, WaitExpiry.Segreteria), EarconKind.TransferSucceeded);
            }

            return;
        }

        _log.LogWarning("Attesa su occupato {Id}: uscita dall'attesa non riuscita ({Outcome})", entry.Id, outcome);

        if (entry.Leaving == Leaving.TakeBack)
        {
            lock (_gate) _expectedReturns.RemoveAll(r => r.Customer == entry.Customer);
            Release(entry);
            Say(ColleagueWaitTexts.TakeBackFailed(entry.Customer), EarconKind.TransferFailed);
            return;
        }

        // Scadenza non riuscita: si torna in attesa, e il ciclo riprova fra poco.
        lock (_gate)
        {
            entry.Phase = Phase.Leaving;
            entry.Deadline = _clock.Now + TimeSpan.FromSeconds(5);
        }
    }

    // -----------------------------------------------------------------------
    // Eventi
    // -----------------------------------------------------------------------

    private void OnOperatorProgress(object? sender, CallProgressEventArgs e)
        => OnEngineProgress(_telephony, e);

    private void OnRelayProgress(object? sender, CallProgressEventArgs e)
    {
        if (_relayEngine is not { } relay) return;
        OnEngineProgress(relay, e);
    }

    private void OnEngineProgress(ITelephonyEngine engine, CallProgressEventArgs e)
    {
        Entry? probeOwner;
        Entry? customerOwner = null;

        lock (_gate)
        {
            probeOwner = _entries.FirstOrDefault(x => x.ProbeEngine == engine && x.ProbeCallId == e.CallId);

            if (probeOwner is null && engine == _relayEngine)
            {
                customerOwner = _entries.FirstOrDefault(x => x.Place == WaitPlace.Appoggio && x.CustomerCallId == e.CallId);
            }

            if (probeOwner is null && customerOwner is null && _dialsInFlight > 0 && _calls.GetCall(e.CallId) is null)
            {
                // Puo' arrivare prima che la composizione restituisca l'identificativo:
                // lo si tiene da parte finche' non si sa di chi e'.
                _orphans.Add((engine, e));
                if (_orphans.Count > 32) _orphans.RemoveAt(0);
                return;
            }
        }

        if (probeOwner is not null)
        {
            HandleProbeProgress(probeOwner, e);
            return;
        }

        if (customerOwner is not null && e.Trigger is CallTrigger.RemoteHangUp or CallTrigger.Failed)
        {
            OnRelayCustomerGone(customerOwner);
        }
    }

    private void OnRelayCustomerGone(Entry entry)
    {
        Leaving leaving;
        Phase phase;
        lock (_gate)
        {
            if (!_entries.Contains(entry)) return;
            leaving = entry.Leaving;
            phase = entry.Phase;
        }

        _ = StopProbeAsync(entry, CancellationToken.None);
        Remove(entry);

        // Uscito perche' lo si stava passando o facendo tornare: la chiusura e' l'esito
        // atteso del trasferimento, non un cliente che se ne va. Di solito l'esito arriva
        // prima con il NOTIFY; se il centralino chiude prima, il passaggio e' riuscito lo
        // stesso.
        if (phase == Phase.HandingOver)
        {
            Say(ColleagueWaitTexts.HandedOver(entry.Customer, entry.ColleagueSpeech), EarconKind.TransferSucceeded);
            return;
        }

        if (leaving != Leaving.None) return;

        _log.LogInformation("Attesa su occupato {Id}: il cliente ha riagganciato", entry.Id);
        Say(ColleagueWaitTexts.CustomerHungUp(entry.Customer, entry.ColleagueSpeech), EarconKind.CallEnded);
    }

    private void OnOperatorTransferProgress(object? sender, TransferProgressEventArgs e)
        => OnEngineTransferProgress(_telephony, e);

    private void OnRelayTransferProgress(object? sender, TransferProgressEventArgs e)
    {
        if (_relayEngine is not { } relay) return;
        OnEngineTransferProgress(relay, e);
    }

    private void OnEngineTransferProgress(ITelephonyEngine engine, TransferProgressEventArgs e)
    {
        if (e.Outcome is not { } outcome) return;

        Entry? entry;
        Entry? arriving = null;
        PbxHandOff? pbx = null;

        lock (_gate)
        {
            if (engine == _telephony)
            {
                pbx = _pbxHandOffs.FirstOrDefault(h => h.CallId == e.CallId);
                if (pbx is not null) _pbxHandOffs.Remove(pbx);

                arriving = _entries.FirstOrDefault(x => x.Place == WaitPlace.Appoggio && x.OperatorCallId == e.CallId);
                if (arriving is not null) arriving.OperatorCallId = null;
            }

            entry = _entries.FirstOrDefault(x => EngineFor(x) == engine && x.CustomerCallId == e.CallId);
        }

        if (pbx is not null)
        {
            OnOperatorHandOffOutcome(e.CallId, pbx.Customer, outcome);
            return;
        }

        if (arriving is not null)
        {
            OnOperatorHandOffOutcome(e.CallId, arriving.Customer, outcome);
            if (outcome != TransferOutcome.Succeeded) Remove(arriving);
            return;
        }

        if (entry is null) return;

        Phase phase;
        lock (_gate) phase = entry.Phase;

        switch (phase)
        {
            case Phase.HandingOver:
                OnHandOverOutcome(entry, outcome);
                break;

            case Phase.Leaving:
                OnLeaveOutcome(entry, outcome);
                break;
        }
    }

    /// <summary>
    /// Esito del trasferimento dalla linea dell'operatore verso l'appoggio o il centralino.
    /// </summary>
    private void OnOperatorHandOffOutcome(string callId, CallParty customer, TransferOutcome outcome)
    {
        if (outcome == TransferOutcome.Succeeded)
        {
            _calls.ApplyTrigger(callId, CallTrigger.TransferCompleted, suppressAnnouncement: true);
            return;
        }

        _log.LogWarning("Attesa su occupato: passaggio del cliente non riuscito ({Outcome})", outcome);
        _ = RecoverOnOperatorLineAsync(callId, customer);
    }

    private async Task RecoverOnOperatorLineAsync(string callId, CallParty customer)
    {
        var call = _calls.GetCall(callId);
        if (call is null || CallStateMachine.IsTerminal(call.State)) return;

        try
        {
            if (call.State == CallState.Transferring)
            {
                await _calls.HoldTalkingAsync(CancellationToken.None).ConfigureAwait(false);
                _calls.ApplyTrigger(callId, CallTrigger.TransferAborted, suppressAnnouncement: true);
                await _telephony.ResumeAsync(callId, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Attesa su occupato: ripresa del cliente non riuscita");
        }

        _announcer.Announce(new Announcement
        {
            Text = $"{ColleagueWaitTexts.NotPossible(WaitRefusal.Failed)}. {ColleagueWaitTexts.TakenBack(customer)}",
            Priority = AnnouncementPriority.High,
            Earcon = EarconKind.TransferFailed,
            CoalesceKey = "transfer:result",
            CreatedAt = _clock.Now,
            BypassConversationSilence = true,
        });
    }

    private void OnCallStateChanged(object? sender, CallStateChangedEventArgs e)
    {
        // Il cliente sulla linea che riaggancia, o che la linea perde: l'attesa finisce.
        // L'annuncio lo fa gia' la transizione.
        if (CallStateMachine.IsTerminal(e.Transition.To))
        {
            Entry? gone;
            lock (_gate)
            {
                gone = _entries.FirstOrDefault(x => x.Place == WaitPlace.Linea && x.CustomerCallId == e.Call.Id);
            }

            if (gone is not null && e.Transition.From == CallState.AwaitingColleague
                                 && e.Transition.Trigger is CallTrigger.RemoteHangUp or CallTrigger.Failed)
            {
                _ = StopProbeAsync(gone, CancellationToken.None);
                Remove(gone);
                _log.LogInformation("Attesa su occupato {Id}: il cliente ha riagganciato", gone.Id);
            }

            return;
        }

        // Il cliente che torna dall'appoggio: la postazione risponde da sola.
        if (e.Transition is { From: CallState.Idle, Trigger: CallTrigger.IncomingCall })
        {
            bool expected;
            lock (_gate)
            {
                var match = _expectedReturns.FirstOrDefault(r => SameNumber(r.Customer.Number, e.Call.RemoteParty.Number));
                expected = match is not null;
                if (match is not null) _expectedReturns.Remove(match);
            }

            if (expected)
            {
                _log.LogInformation("Attesa su occupato: il cliente torna alla postazione, risposta automatica");
                _ = _calls.AnswerCallAsync(e.Call.Id, CancellationToken.None);
            }
        }
    }

    private void OnRelayIncoming(object? sender, IncomingCallEventArgs e)
        => _ = OnRelayIncomingAsync(e);

    private async Task OnRelayIncomingAsync(IncomingCallEventArgs e)
    {
        var relay = _relayEngine;
        if (relay is null) return;

        Entry? entry;
        lock (_gate)
        {
            var arriving = _entries
                .Where(x => x.Place == WaitPlace.Appoggio && x.Phase == Phase.Arriving && x.CustomerCallId is null)
                .OrderBy(x => x.Since)
                .ToList();

            entry = arriving.FirstOrDefault(x => SameNumber(x.Customer.Number, e.RemoteParty.Number))
                    ?? (arriving.Count == 1 ? arriving[0] : null);

            if (entry is not null)
            {
                entry.CustomerCallId = e.CallId;
                entry.Phase = Phase.Waiting;
                entry.Deadline = null;
            }
        }

        if (entry is null)
        {
            // Sull'appoggio arrivano solo i clienti mandati da qui: chi lo chiama
            // direttamente non trova nessuno, e non deve trovare un telefono che squilla
            // a vuoto.
            _log.LogInformation("Interno d'appoggio: chiamata non attesa, rifiutata");
            await HangUpQuietlyAsync(relay, e.CallId).ConfigureAwait(false);
            return;
        }

        try
        {
            await relay.AnswerAsync(e.CallId, CancellationToken.None).ConfigureAwait(false);

            if (_holdAudio is not null) relay.BeginLocalHold(e.CallId, _holdAudio.Build(Options));
            _log.LogInformation("Attesa su occupato {Id}: cliente arrivato all'interno d'appoggio", entry.Id);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Attesa su occupato {Id}: risposta sull'interno d'appoggio non riuscita", entry.Id);
            Remove(entry);
            return;
        }

        RaiseChanged();
    }

    private void OnRelayChanged(object? sender, EventArgs e) => AttachRelayEngine(_relay?.Engine);

    private void AttachRelayEngine(ITelephonyEngine? engine)
    {
        lock (_gate)
        {
            if (ReferenceEquals(engine, _relayEngine)) return;

            if (_relayEngine is { } old)
            {
                old.IncomingCall -= OnRelayIncoming;
                old.CallProgress -= OnRelayProgress;
                old.TransferProgress -= OnRelayTransferProgress;
            }

            _relayEngine = engine;

            if (engine is not null)
            {
                engine.IncomingCall += OnRelayIncoming;
                engine.CallProgress += OnRelayProgress;
                engine.TransferProgress += OnRelayTransferProgress;
            }
        }
    }

    private bool IsProbeOnOperatorLine(string callId)
    {
        lock (_gate)
        {
            return _dialsInFlight > 0
                   || _entries.Any(x => x.ProbeEngine == _telephony && x.ProbeCallId == callId);
        }
    }

    // -----------------------------------------------------------------------
    // Utilità
    // -----------------------------------------------------------------------

    private ITelephonyEngine? EngineFor(Entry entry)
        => entry.Place == WaitPlace.Linea ? _telephony : _relayEngine;

    private Entry? Claim(string id, Leaving leaving)
    {
        lock (_gate)
        {
            var entry = _entries.FirstOrDefault(e => e.Id == id);
            if (entry is null || entry.Phase is Phase.HandingOver or Phase.Leaving or Phase.Arriving) return null;

            entry.Phase = Phase.Leaving;
            entry.Leaving = leaving;
            return entry;
        }
    }

    private void Release(Entry entry)
    {
        lock (_gate)
        {
            if (!_entries.Contains(entry)) return;
            entry.Phase = Phase.Waiting;
            entry.Leaving = Leaving.None;
            entry.Deadline = null;
            entry.LastProbeAt = _clock.Now;
        }

        RaiseChanged();
    }

    private void Add(Entry entry)
    {
        lock (_gate) _entries.Add(entry);
        RaiseChanged();
        UpdatePresenceWatch();
    }

    private void Remove(Entry entry)
    {
        bool removed;
        lock (_gate)
        {
            removed = _entries.Remove(entry);
            if (ReferenceEquals(_lastAutomatic, entry)) _lastAutomatic = null;
        }

        if (!removed) return;

        RaiseChanged();
        UpdatePresenceWatch();
    }

    private void UpdatePresenceWatch()
    {
        if (_presence is null) return;

        string[] colleagues;
        lock (_gate)
        {
            // I colleghi dei clienti in attesa si guardano se il tecnico ha scelto il
            // BLF per sapere quando si liberano; il collega del trasferimento in corso
            // sempre, perché il suo stato decide se il rifiuto è un occupato.
            IEnumerable<string> wanted = Options.FreeDetection == FreeDetection.Richiamata
                ? []
                : _entries.Select(e => e.Colleague).Where(c => !Options.ToneOnlyExtensions.Contains(c));

            if (_candidate is { } candidate) wanted = wanted.Append(candidate);

            colleagues = [.. wanted
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];

            if (colleagues.SequenceEqual(_watchedColleagues)) return;
            _watchedColleagues = colleagues;
        }

        _ = _presence.WatchAsync(PresenceWatcher.ColleagueWait, colleagues, CancellationToken.None);
    }

    private void RaiseChanged()
    {
        try
        {
            CustomersChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Aggiornamento dell'elenco dei clienti in attesa non riuscito");
        }
    }

    private void Say(string text, EarconKind earcon)
    {
        _announcer.Announce(new Announcement
        {
            Text = text,
            Priority = AnnouncementPriority.High,
            Earcon = earcon,
            CoalesceKey = "colleague-wait",
            BrailleText = text,
            CreatedAt = _clock.Now,
        });
    }

    private string NextId() => $"attesa-{Interlocked.Increment(ref _sequence)}";

    private static bool SameNumber(string? a, string? b)
    {
        var x = new string((a ?? "").Where(char.IsAsciiDigit).ToArray());
        var y = new string((b ?? "").Where(char.IsAsciiDigit).ToArray());
        if (x.Length == 0 || y.Length == 0) return false;
        if (x == y) return true;

        // Lo stesso numero con o senza prefisso: bastano le ultime sei cifre.
        var n = Math.Min(6, Math.Min(x.Length, y.Length));
        return n >= 3 && x[^n..] == y[^n..];
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _telephony.CallProgress -= OnOperatorProgress;
        _telephony.TransferProgress -= OnOperatorTransferProgress;
        _calls.CallStateChanged -= OnCallStateChanged;
        if (_calls.ForeignCallFilter == IsProbeOnOperatorLine) _calls.ForeignCallFilter = null;

        if (_relay is not null) _relay.Changed -= OnRelayChanged;
        AttachRelayEngine(null);
    }

    private enum Phase
    {
        /// <summary>Inviato all'appoggio, non ancora arrivato.</summary>
        Arriving,

        /// <summary>In attesa, nessuna richiamata in corso.</summary>
        Waiting,

        /// <summary>Si sta richiamando il collega.</summary>
        Probing,

        /// <summary>Il collega è libero e il cliente gli si sta passando.</summary>
        HandingOver,

        /// <summary>Il cliente sta lasciando l'attesa: ripreso, chiuso, scaduto.</summary>
        Leaving,
    }

    private enum Leaving
    {
        None,
        TakeBack,
        Close,
        Expire,
        Shutdown,
    }

    private sealed class Entry(
        string id,
        WaitPlace place,
        CallParty customer,
        string colleague,
        string colleagueSpeech,
        DateTimeOffset since,
        HandOverMoment handOver)
    {
        public string Id { get; } = id;
        public WaitPlace Place { get; } = place;
        public CallParty Customer { get; } = customer;
        public string Colleague { get; set; } = colleague;
        public string ColleagueSpeech { get; set; } = colleagueSpeech;
        public DateTimeOffset Since { get; } = since;
        public HandOverMoment HandOver { get; set; } = handOver;

        public Phase Phase { get; set; }
        public Leaving Leaving { get; set; }

        /// <summary>Chiamata del cliente sulla linea che lo tiene: operatore o appoggio.</summary>
        public string? CustomerCallId { get; set; }

        /// <summary>Chiamata del cliente sulla linea dell'operatore, mentre va all'appoggio.</summary>
        public string? OperatorCallId { get; set; }

        public string? ProbeCallId { get; set; }
        public ITelephonyEngine? ProbeEngine { get; set; }
        public DateTimeOffset? ProbeStartedAt { get; set; }
        public DateTimeOffset? LastProbeAt { get; set; }
        public bool ProbeNow { get; set; }
        public bool ColleagueRinging { get; set; }

        /// <summary>Richiamate di fila rifiutate senza squillo mentre il BLF diceva «libero».</summary>
        public int UnreachableStrikes { get; set; }

        /// <summary>L'attesa finisce perché il collega non si raggiunge, non per scadenza.</summary>
        public bool Unreachable { get; set; }

        public DateTimeOffset? HandOverAt { get; set; }
        public DateTimeOffset? HandOverStartedAt { get; set; }
        public DateTimeOffset? Deadline { get; set; }

        public WaitingCustomer Snapshot() => new(
            Id,
            Place,
            Customer,
            Colleague,
            ColleagueSpeech,
            Since,
            Phase == Phase.HandingOver);
    }

    private sealed record PbxHandOff(string CallId, CallParty Customer, string ColleagueSpeech);

    private sealed record ExpectedReturn(CallParty Customer, DateTimeOffset Deadline);
}
