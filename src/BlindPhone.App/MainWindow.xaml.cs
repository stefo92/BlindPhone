using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using BlindPhone.Core.Speech;
using BlindPhone.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BlindPhone.App;

/// <summary>Riga dell'elenco delle chiamate in coda.</summary>
/// <param name="Position">Posizione, oppure stringa vuota se non garantita.</param>
/// <param name="Caller">Chiamante, nome o numero.</param>
/// <param name="Wait">Tempo di attesa in forma leggibile.</param>
/// <param name="Queue">Nome della coda.</param>
/// <param name="Flags">Contrassegni: VIP, emergenza.</param>
/// <param name="Id">Identificativo della chiamata lato centralino.</param>
/// <param name="SpokenCaller">Chiamante nella forma pronunciabile, con il numero letto cifra per cifra.</param>
/// <param name="Number">
/// Numero del chiamante, in cifre, quando c'è un nome da mostrare al suo posto; stringa
/// vuota se il chiamante è già il numero.
/// </param>
/// <param name="WaitClock">
/// Tempo di attesa in forma di orologio, per lo schermo: "2:41". Vuoto se non calcolato.
/// </param>
public sealed record QueueRow(
    string Position,
    string Caller,
    string Wait,
    string Queue,
    string Flags,
    string Id,
    string SpokenCaller,
    string Number = "",
    string WaitClock = "")
{
    /// <summary>
    /// L'attesa come si vede, a destra nella voce.
    /// </summary>
    /// <remarks>
    /// A schermo vale la forma dell'orologio, «2:41», che si afferra con un'occhiata e
    /// occupa la stessa larghezza su ogni riga. La forma a parole, «2 minuti e 41»,
    /// resta in <see cref="Wait"/> per la lettura vocale, che non cambia: in una voce
    /// che va a capo una colonna di larghezza variabile spingerebbe il nome su due righe.
    /// </remarks>
    public string WaitShown => string.IsNullOrEmpty(WaitClock) ? Wait : WaitClock;

    /// <summary>
    /// Riga sotto il chiamante: coda, numero e segnalazioni, quelli che ci sono.
    /// </summary>
    /// <remarks>
    /// È la parte della voce che prima stava in tre colonne a larghezza fissa. Le
    /// segnalazioni vengono per ultime a schermo e per prime a voce
    /// (<see cref="AccessibleText"/>): chi guarda le trova accanto al nome, chi ascolta
    /// deve saperle prima di sapere chi è.
    /// </remarks>
    public string Detail
    {
        get
        {
            var parts = new List<string>(3);

            if (!string.IsNullOrWhiteSpace(Queue)) parts.Add($"Coda {Queue}");
            if (!string.IsNullOrWhiteSpace(Number)) parts.Add(Number);
            if (!string.IsNullOrWhiteSpace(Flags)) parts.Add(Flags);

            return string.Join(" · ", parts);
        }
    }

    /// <summary>Il tondino della posizione c'è solo quando la posizione è garantita.</summary>
    public Visibility PositionVisibility
        => string.IsNullOrWhiteSpace(Position) ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>La riga di dettaglio sparisce quando non ha niente da dire.</summary>
    public Visibility DetailVisibility
        => Detail.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>
    /// Testo che la sintesi legge quando il focus arriva sulla voce.
    /// </summary>
    /// <remarks>
    /// I contrassegni vengono per primi: se una chiamata è di emergenza o VIP,
    /// l'operatore deve saperlo prima ancora di sapere chi è, perché è
    /// l'informazione che cambia l'ordine in cui risponde.
    /// </remarks>
    public string AccessibleText
    {
        get
        {
            var parts = new List<string>(5);

            if (!string.IsNullOrWhiteSpace(Flags)) parts.Add(Flags);
            if (!string.IsNullOrWhiteSpace(Position)) parts.Add($"posizione {Position}");

            parts.Add(SpokenCaller);
            parts.Add($"in attesa da {Wait}");

            if (!string.IsNullOrWhiteSpace(Queue)) parts.Add($"coda {Queue}");

            return string.Join(", ", parts);
        }
    }
}

/// <summary>Un cliente in attesa del collega occupato, come riga dell'elenco.</summary>
/// <param name="Id">Identificativo dell'attesa, per i comandi dell'elenco.</param>
/// <param name="AccessibleText">La riga come si legge: chi, per chi, da quanto.</param>
public sealed record WaitingCustomerRow(string Id, string AccessibleText);

/// <summary>Riga dell'elenco dei colleghi in turno.</summary>
/// <param name="Status">Stato in parole, nella pastiglia in testa alla voce.</param>
/// <param name="Name">Nominativo, oppure stringa vuota se non se ne conosce nessuno.</param>
/// <param name="Number">Interno, in cifre.</param>
/// <param name="Since">Ora in cui lo stato è diventato quello, oppure stringa vuota.</param>
/// <param name="AccessibleText">
/// Quello che lo screen reader legge arrivando sulla riga: lo stato per primo, poi chi
/// è, con il numero letto cifra per cifra.
/// </param>
/// <param name="Icon">
/// Pittogramma dello stato, accanto alla parola: un segno che si riconosce senza
/// distinguere i colori. Vedi <see cref="ShiftBoardTexts.StatusIcon"/>.
/// </param>
public sealed record ColleagueRow(
    string Status,
    string Name,
    string Number,
    string Since,
    string AccessibleText,
    string Icon = "")
{
    /// <summary>
    /// L'interno con la sua parola davanti: senza intestazioni di colonna, un numero da
    /// solo in mezzo alla riga non dice che cos'è.
    /// </summary>
    public string NumberText => string.IsNullOrWhiteSpace(Number) ? string.Empty : $"interno {Number}";
}

/// <summary>Contatto proposto sopra il campo di composizione.</summary>
/// <param name="Name">Nominativo.</param>
/// <param name="Number">Interno da comporre.</param>
/// <param name="Presence">
/// Stato dell'interno in una parola, oppure stringa vuota se non è noto.
/// </param>
/// <param name="Contact">Contatto di provenienza.</param>
/// <remarks>
/// Due soli campi, e non è una semplificazione grafica: qui all'operatore serve
/// riconoscere il contatto giusto e chiamarlo, non consultarne la scheda. Tipo,
/// collocazione e struttura allungherebbero la lettura di ogni riga in un momento
/// in cui c'è quasi sempre qualcuno in linea che aspetta. La scheda completa resta
/// in rubrica, a un tasto di distanza.
/// </remarks>
public sealed record DialerSuggestion(string Name, string Number, string Presence, Contact Contact)
{
    /// <summary>
    /// Valore di un campo facoltativo della rubrica, per nome.
    /// </summary>
    /// <param name="id">Chiave del campo, come in <c>DialerFieldCatalog</c>.</param>
    /// <remarks>
    /// L'indicizzatore esiste per legare le colonne facoltative senza una proprietà
    /// per ciascuna: quali colonne ci sono lo decide la rubrica importata, e un
    /// modello con un campo fisso per ognuna andrebbe riscritto ogni volta che se ne
    /// aggiunge uno al catalogo.
    /// </remarks>
    public string? this[string id] => string.Equals(id, "Presence", StringComparison.Ordinal)
        ? Presence
        : DialerFieldCatalog.Find(id)?.Value(Contact);

    /// <summary>Interno nella forma che lo screen reader legge cifra per cifra.</summary>
    public string SpokenNumber => SpeechFormatter.SpacedDigits(Number);

    /// <summary>Rappresentazione testuale breve della riga.</summary>
    /// <remarks>
    /// Impedisce che lo screen reader, non trovando un nome accessibile sulla riga,
    /// ricada sulla resa predefinita del <c>record</c>, che elencherebbe ogni
    /// proprietà compreso il contatto annidato per intero.
    /// </remarks>
    public override string ToString() => Name;
}

/// <summary>
/// Finestra principale del posto operatore.
/// </summary>
/// <remarks>
/// <para>
/// Il code-behind fa tre cose e nient'altro: instrada i tasti verso i servizi del
/// core, riflette lo stato dei servizi nell'interfaccia, e inoltra gli annunci a UI
/// Automation. Nessuna logica telefonica vive qui, il che è ciò che rende
/// collaudabile senza interfaccia tutto il comportamento che conta.
/// </para>
/// <para>
/// <b>Il principio che governa la gestione del focus.</b> Il focus si sposta solo
/// per azione esplicita dell'operatore. Una chiamata in arrivo annuncia ma non
/// sposta il cursore <b>dentro</b> la finestra: se lo facesse, l'operatore che sta
/// scrivendo una nota si ritroverebbe a digitare in un campo diverso senza
/// accorgersene, e per chi non vede il testo finirebbe nel posto sbagliato senza
/// alcun indizio.
/// </para>
/// <para>
/// <b>L'unica deroga</b> riguarda la finestra intera, non il focus interno: una
/// chiamata entrante che inizia a squillare la riporta in primo piano, perché con la
/// finestra riposta nell'area di notifica non ci sarebbe nulla su cui agire e i
/// comandi locali non arriverebbero. Si disattiva dalle impostazioni per chi lavora
/// stabilmente in un altro programma e preferisce rispondere con le scorciatoie
/// globali.
/// </para>
/// </remarks>
public partial class MainWindow : Window
{
    /// <summary>Numero massimo di contatti proposti sopra il campo di composizione.</summary>
    /// <remarks>
    /// Oltre questa soglia scegliere a orecchio costa più che restringere: si dice
    /// che sono troppi e si invita a digitare ancora, invece di far scorrere un
    /// elenco che non finisce.
    /// </remarks>
    private const int MaxSuggestions = 8;

    private readonly CallSessionManager _calls;
    private readonly TransferOrchestrator _transfer;
    private readonly QueueMonitorService _queue;
    private readonly IQueueProvider _queueProvider;
    private readonly DutyStatusService _duty;
    private readonly CallRecordingController _recording;
    private readonly PresenceMonitorService _presence;
    private readonly ShiftBoardService _shift;
    private readonly CallHistoryService _history;
    private readonly ITelephonyEngine _telephony;
    private readonly IAnnouncer _announcer;
    private readonly AnnouncementService _announcements;
    private readonly AnnouncementContext _context;
    private readonly HotkeyProfile _hotkeys;
    private readonly HotkeyProfileStore _hotkeyStore;
    private readonly TransferOptions _transferOptions;
    private readonly ConferenceOptions _conferenceOptions;
    private readonly GlobalHotkeyRegistrar _globalHotkeys;

    /// <summary>Pulsanti e spie della cuffia, collegati quando la finestra è pronta.</summary>
    private HeadsetController? _headset;

    /// <summary>Statistiche d'uso: annotano quale comando, e da dove, senza contarli.</summary>
    private readonly TelemetryService? _telemetry;

    private readonly IContactRepository _contacts;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<MainWindow> _log;
    private readonly ILogger<TrayIcon> _trayLog;
    private readonly SettingsService _settingsService;

    /// <summary>Segreteria telefonica dell'account in uso, se il servizio c'è.</summary>
    private readonly VoicemailService? _voicemail;

    /// <summary>Messaggi istantanei ai colleghi, se il servizio c'è.</summary>
    private readonly InstantMessagingService? _messaging;

    /// <summary>Finestre delle conversazioni a messaggi.</summary>
    private readonly FinestreDeiMessaggi? _chats;

    private readonly ObservableCollection<QueueRow> _queueRows = [];
    private readonly ObservableCollection<ColleagueRow> _colleagueRows = [];
    private readonly ObservableCollection<DialerSuggestion> _suggestions = [];
    private readonly DispatcherTimer _suggestionTimer;

    /// <summary>
    /// Orologio al secondo: tempo in servizio, durata della pausa, tempo di attesa.
    /// </summary>
    /// <remarks>
    /// Uno solo per tutti e tre, e sempre acceso. Il tempo in servizio scorre da
    /// quando la postazione è aperta, quindi non c'è un momento in cui ci sia nulla da
    /// aggiornare, e tre timer separati costerebbero tre risvegli al secondo per
    /// scrivere in tre etichette che stanno nella stessa finestra.
    /// </remarks>
    private readonly DispatcherTimer _clockTimer;

    private CancellationTokenSource? _suggestionSearch;
    private DateTimeOffset _lastQueueCountKeyPress;
    private string? _lastDialedNumber;

    /// <summary>
    /// L'ultima chiamata ricevuta che è terminata, risposta o persa: è quella di cui
    /// si copia il numero quando non c'è più nessuno in linea. Vedi
    /// <see cref="CallerNumberCopy"/>.
    /// </summary>
    private Call? _lastReceivedCall;

    /// <summary>
    /// Testo di aiuto originale del campo di composizione.
    /// </summary>
    /// <remarks>
    /// Si cattura all'avvio perché in pausa viene sostituito con la spiegazione del
    /// blocco: senza una copia, tornando in servizio bisognerebbe riscriverlo a mano
    /// qui, e le due versioni divergerebbero alla prima modifica del XAML.
    /// </remarks>
    private readonly string _dialerHelpText;

    /// <summary>
    /// Se la sezione della coda è a schermo. <c>null</c> finché non è stata decisa
    /// la prima volta.
    /// </summary>
    /// <remarks>
    /// Il terzo valore non è pignoleria: distingue "non ancora applicata" da
    /// "applicata e risultata nascosta", e serve a non annunciare all'avvio una
    /// configurazione che l'operatore non ha appena cambiato.
    /// </remarks>

    /// <summary>
    /// Altezza minima di una sezione a elenco, in pixel indipendenti dal dispositivo.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il titolo della scheda e una voce, e non di più.</b> Le righe elastiche sono le
    /// prime a cedere spazio quando qualcosa sopra cresce, e ridotta a una fessura una
    /// lista mostrerebbe una sezione che c'è e non si legge. Sopra questo minimo invece
    /// la lista cede volentieri, e scorre al suo interno.
    /// </para>
    /// <para>
    /// Prima il minimo era 180 pixel e la finestra si allungava da sé per darli a
    /// ciascuna lista. Con la colonna laterale accanto alla chiamata quello spazio c'è
    /// quasi sempre; dove non c'è, una lista più corta che scorre è meglio di una finestra
    /// che cresce fino al bordo dello schermo. Vedi <see cref="MainWindowLayout.ListFloor"/>
    /// e <see cref="FitWorkRowMinimum"/>.
    /// </para>
    /// </remarks>
    private const double MinimumListHeight = MainWindowLayout.ListFloor;

    private bool? _queueSectionVisible;

    /// <summary>Icona nell'area di notifica, se attiva.</summary>
    private TrayIcon? _tray;

    /// <summary>
    /// Indica che la chiusura è definitiva e non va convertita in "metti via".
    /// </summary>
    private bool _exiting;

    /// <summary>Crea la finestra principale.</summary>
    /// <param name="calls">Gestore delle chiamate.</param>
    /// <param name="transfer">Orchestratore del trasferimento.</param>
    /// <param name="queue">Sorveglianza della coda.</param>
    /// <param name="queueProvider">Connettore verso il centralino.</param>
    /// <param name="duty">Orologio del turno e stato di pausa della postazione.</param>
    /// <param name="recording">Registrazione della conversazione.</param>
    /// <param name="shift">Quadro dei colleghi in turno.</param>
    /// <param name="presence">Stato degli interni: libero, occupato, fuori servizio.</param>
    /// <param name="history">Registrazione delle chiamate nell'elenco delle ultime.</param>
    /// <param name="telephony">Motore telefonico.</param>
    /// <param name="announcer">Pipeline di annuncio.</param>
    /// <param name="announcements">Servizio di annuncio, per gli eventi di emissione.</param>
    /// <param name="context">Contesto operativo condiviso.</param>
    /// <param name="hotkeys">Profilo di scorciatoie attivo.</param>
    /// <param name="hotkeyStore">Deposito dei profili, per seguirne i cambiamenti.</param>
    /// <param name="transferOptions">
    /// Opzioni del trasferimento, di cui va tenuto aggiornato il nome del tasto.
    /// </param>
    /// <param name="conferenceOptions">
    /// Opzioni della conferenza, di cui vanno tenuti aggiornati i nomi dei tasti.
    /// </param>
    /// <param name="globalHotkeys">Registratore delle scorciatoie globali.</param>
    /// <param name="contacts">Rubrica.</param>
    /// <param name="settings">Configurazione.</param>
    /// <param name="settingsService">
    /// Servizio di configurazione, letto al momento dell'uso per le impostazioni che
    /// cambiano a caldo.
    /// </param>
    /// <param name="serviceProvider">Contenitore, per aprire le finestre secondarie.</param>
    /// <param name="logger">Log diagnostico.</param>
    /// <param name="trayLogger">Log dell'icona nell'area di notifica.</param>
    public MainWindow(
        CallSessionManager calls,
        TransferOrchestrator transfer,
        QueueMonitorService queue,
        IQueueProvider queueProvider,
        DutyStatusService duty,
        CallRecordingController recording,
        PresenceMonitorService presence,
        ShiftBoardService shift,
        CallHistoryService history,
        ITelephonyEngine telephony,
        IAnnouncer announcer,
        AnnouncementService announcements,
        AnnouncementContext context,
        HotkeyProfile hotkeys,
        HotkeyProfileStore hotkeyStore,
        TransferOptions transferOptions,
        ConferenceOptions conferenceOptions,
        GlobalHotkeyRegistrar globalHotkeys,
        IContactRepository contacts,
        AppSettings settings,
        SettingsService settingsService,
        IServiceProvider serviceProvider,
        ILogger<MainWindow> logger,
        ILogger<TrayIcon> trayLogger)
    {
        _calls = calls;
        _transfer = transfer;
        _queue = queue;
        _queueProvider = queueProvider;
        _duty = duty;
        _recording = recording;
        _presence = presence;
        _shift = shift;
        _history = history;
        _telephony = telephony;
        _announcer = announcer;
        _announcements = announcements;
        _context = context;
        _hotkeys = hotkeys;
        _hotkeyStore = hotkeyStore;
        _transferOptions = transferOptions;
        _conferenceOptions = conferenceOptions;
        _globalHotkeys = globalHotkeys;
        _contacts = contacts;
        _showHotkeysOnButtons = settings.Accessibility.ShowHotkeysOnButtons;
        _settingsService = settingsService;
        _serviceProvider = serviceProvider;
        _telemetry = serviceProvider.GetService<TelemetryService>();
        _log = logger;
        _trayLog = trayLogger;

        InitializeComponent();

        FitToWorkArea();

        QueueList.ItemsSource = _queueRows;
        ColleaguesList.ItemsSource = _colleagueRows;
        SuggestionsGrid.ItemsSource = _suggestions;

        _dialerHelpText = AutomationProperties.GetHelpText(DialerBox);

        // Il ritardo è lo stesso della rubrica, e per lo stesso motivo: cercare a
        // ogni tasto premuto produrrebbe un annuncio per ogni lettera, che si
        // sovrapporrebbe all'eco delle lettere stesse.
        _suggestionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _suggestionTimer.Tick += async (_, _) =>
        {
            _suggestionTimer.Stop();
            await RunSuggestionSearchAsync().ConfigureAwait(true);
        };

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => TickClocks();

        _announcements.Spoken += OnAnnouncementSpoken;
        _queueProvider.SnapshotUpdated += OnQueueSnapshotUpdated;
        _calls.CallStateChanged += OnCallStateChanged;
        _shift.Changed += OnShiftBoardChanged;
        _transfer.PhaseChanged += OnTransferPhaseChanged;
        _telephony.RegistrationStateChanged += OnRegistrationChanged;
        _globalHotkeys.HotkeyPressed += OnGlobalHotkeyPressed;
        _hotkeyStore.ActiveProfileChanged += OnHotkeyProfileChanged;
        _settingsService.SettingsChanged += OnSettingsChanged;

        // Dal contenitore e non dal costruttore, come le finestre secondarie: la
        // segreteria e' un servizio in piu', e la finestra deve partire anche senza.
        _voicemail = _serviceProvider.GetService<VoicemailService>();
        if (_voicemail is not null) _voicemail.Changed += OnVoicemailChanged;

        // L'attesa su occupato, con la stessa regola: dal contenitore, e la finestra parte
        // anche senza. Vedi docs/ANALISI-ATTESA-SU-OCCUPATO.md.
        _wait = _serviceProvider.GetService<ColleagueWaitService>();
        WaitingList.ItemsSource = _waitingRows;

        if (_wait is not null)
        {
            _wait.CustomersChanged += OnWaitingCustomersChanged;
            ApplyWaitKeyNames(hotkeys);
        }

        // Il passaggio a un altro interno vale finche' il cursore resta nel campo: chi
        // se ne va e poi torna a comporre deve chiamare, non spostare un cliente.
        DialerBox.LostKeyboardFocus += (_, _) => _pendingWaitRedirect = null;

        // I messaggi dei colleghi, con la stessa regola della segreteria: dal
        // contenitore, prima che il motore parta, e la finestra parte anche senza.
        _messaging = _serviceProvider.GetService<InstantMessagingService>();
        if (_messaging is not null) _messaging.ConversationsChanged += OnConversationsChanged;

        _chats = _serviceProvider.GetService<FinestreDeiMessaggi>();
        if (_chats is not null)
        {
            _chats.Principale = this;
            _chats.Dial = CallExtensionAsync;
        }

        AttachExtensionMenus();

        // La gestione a livello di finestra intercetta i tasti prima dei controlli:
        // e' cio' che permette a F2 di rispondere anche mentre il focus e' nel campo
        // di composizione, senza costringere l'operatore a spostarsi.
        PreviewKeyDown += OnWindowPreviewKeyDown;
        PreviewKeyUp += OnWindowPreviewKeyUp;

        Loaded += OnLoaded;
        Closing += OnClosing;
        Closed += OnClosed;

        // La finestra si allarga quando il contenuto non ci sta: vedi GrowToFitContent.
        RootGrid.LayoutUpdated += OnRootLayoutUpdated;

        // Una o due colonne secondo la larghezza: vedi ApplyWorkAreaLayout.
        RootGrid.SizeChanged += (_, _) => ApplyWorkAreaLayout();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Le scorciatoie globali richiedono l'handle della finestra, che esiste solo
        // dopo il caricamento.
        var source = (HwndSource)PresentationSource.FromVisual(this)!;
        _globalHotkeys.Attach(source.Handle);
        source.AddHook(WndProcHook);

        // La cuffia passa dagli stessi comandi delle scorciatoie: vedi HeadsetController.
        _headset = _serviceProvider.GetRequiredService<HeadsetController>();
        _headset.Start(source, CurrentActionContext, command => ExecuteCommandAsync(command, CommandOrigin.Headset));

        // ALL'AVVIO LE GLOBALI RIFIUTATE SI DICONO, come al salvataggio dei tasti.
        //
        // Prima finivano solo nel registro: una combinazione presa da un altro
        // programma partito prima di BlindPhone restava muta fino a quando l'operatore
        // non la premeva, e a quel punto il silenzio sembrava un guasto del telefono.
        var refusedAtStartup = RegisterGlobalHotkeys();
        if (refusedAtStartup.Count > 0)
        {
            // In coda, come gli altri avvisi dell'avvio: arriva insieme alla cuffia e
            // alla registrazione del telefono. Vedi Announcement.Sequential.
            _announcer.Announce(
                Announcement.Normal(RefusedGlobalsWarning(refusedAtStartup), DateTimeOffset.Now) with { Sequential = true });
        }

        ApplyTraySettings(_settingsService.Current);
        ApplyQueueVisibility(_settingsService.Current);
        _ = RefreshSuggestionColumnsAsync();

        // Il turno comincia quando la finestra e' pronta, non quando il processo parte:
        // fra i due momenti c'e' l'avviso di versione, che puo' restare aperto per il
        // tempo che l'operatore impiega a leggerlo.
        _duty.Restart(DateTimeOffset.Now);
        _clockTimer.Start();

        await StartServicesAsync().ConfigureAwait(true);

        // L'ELENCO DEI COLLEGHI VIENE DOPO L'AVVIO DEI SERVIZI, e l'ordine conta.
        //
        // Il sondaggio di raggiungibilita' nasce con il trasporto SIP: prima non c'e'
        // nulla a cui chiedere, e la riga di registro che dice da quale strada arriva
        // lo stato riporterebbe «nessuna» a ogni avvio, cioe' l'informazione sbagliata
        // proprio nel punto in cui la si va a cercare.
        await ApplyColleaguesSettingsAsync(_settingsService.Current).ConfigureAwait(true);

        UpdateRegistrationText();
        UpdateVoicemailText();
        UpdateStatus();
        DialerBox.Focus();

        // Il controllo degli aggiornamenti non si attende: e' una lettura su una rete
        // che puo' non rispondere, e l'avvio della postazione non deve dipenderne. Se
        // trova qualcosa lo dice quando ha finito.
        _ = CheckForUpdatesAsync();
    }

    // -----------------------------------------------------------------------
    // Modalità semplificata: tre tasti del tastierino
    // -----------------------------------------------------------------------

    /// <summary>Se la postazione è configurata per il tastierino.</summary>
    private bool IsSimplifiedMode
        => _settingsService.Current.Interaction == InteractionMode.Simplified;

    /// <summary>
    /// Intercetta i tasti del tastierino, quando la modalità semplificata è attiva.
    /// </summary>
    /// <returns><c>true</c> se il tasto è stato consumato qui.</returns>
    /// <remarks>
    /// <para>
    /// <b>Il tasto viene consumato anche quando non fa niente.</b> Se in questo stato
    /// «+» non ha significato, non deve per questo finire nel campo di composizione:
    /// il chiamante che detta un numero non si aspetta di trovarci dentro un più. È
    /// la funzione che nel requisito «verifica che il tasto + non venga passato alla
    /// composizione», e vale anche per il tasto che non produce alcuna azione.
    /// </para>
    /// <para>
    /// <b>Invio fa eccezione</b>, ed è deliberato: fuori da una chiamata deve tornare
    /// a essere l'Invio di sempre, quello che compone il numero scritto nel campo. Là
    /// il tasto non si consuma e prosegue verso il gestore del campo, che fa il resto.
    /// </para>
    /// </remarks>
    private bool TryHandleSimplifiedKeypad(KeyEventArgs e)
    {
        if (!IsSimplifiedMode) return false;

        // Solo i tasti del tastierino numerico: il "+" della tastiera principale si
        // ottiene con Maiusc e finisce nel testo, e il "/" della riga dei numeri e'
        // un carattere come un altro. La modalita' parla al tastierino, e solo a
        // quello.
        var tasto = e.Key switch
        {
            Key.Add => KeypadKey.Answer,
            Key.Divide => KeypadKey.HangUp,
            Key.Enter => KeypadKey.Confirm,
            Key.Subtract => KeypadKey.Release,
            _ => (KeypadKey?)null,
        };

        if (tasto is not { } premuto) return false;

        var azione = SimplifiedKeypad.Resolve(premuto, CurrentActionContext());

        // Fuori da una chiamata Invio torna a comporre: si lascia proseguire.
        if (azione == KeypadAction.Dial) return false;

        e.Handled = true;

        _log.LogInformation(
            "Tastierino semplificato: tasto {Tasto} -> azione {Azione}", premuto, azione);

        if (azione == KeypadAction.None)
        {
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return true;
        }

        _ = ExecuteKeypadActionAsync(azione);
        return true;
    }

    /// <summary>Esegue l'azione decisa dal tastierino.</summary>
    /// <remarks>
    /// <para>
    /// Ogni azione passa per la stessa strada della tastiera completa o dei pulsanti:
    /// stesso effetto, stesso annuncio, stessa riga di registro. La modalità
    /// semplificata è una <b>disposizione di tasti</b>, non un secondo modo di
    /// gestire le chiamate da tenere allineato al primo.
    /// </para>
    /// <para>
    /// Le due varianti del trasferimento avviano prima la procedura sulla chiamata —
    /// in pausa o ancora in linea, <c>BeginTransferAsync</c> la ripesca da sé — e poi
    /// scelgono la strada: è la stessa coppia di metodi che usano i due pulsanti della
    /// barra.
    /// </para>
    /// </remarks>
    private async Task ExecuteKeypadActionAsync(KeypadAction azione)
    {
        switch (azione)
        {
            case KeypadAction.Answer:
                await ExecuteCommandAsync(HotkeyCommand.Answer, CommandOrigin.Keypad).ConfigureAwait(true);
                break;

            case KeypadAction.HangUp:
                await ExecuteCommandAsync(HotkeyCommand.HangUp, CommandOrigin.Keypad).ConfigureAwait(true);
                break;

            case KeypadAction.Hold:
            case KeypadAction.Resume:
                await ExecuteCommandAsync(HotkeyCommand.ToggleHold, CommandOrigin.Keypad).ConfigureAwait(true);
                break;

            case KeypadAction.StartConsultation:
                _telemetry?.RecordCommand(HotkeyCommand.Transfer, CommandOrigin.Keypad);
                await KeypadStartConsultationAsync().ConfigureAwait(true);
                break;

            case KeypadAction.CompleteTransfer:
                await ExecuteCommandAsync(HotkeyCommand.Transfer, CommandOrigin.Keypad).ConfigureAwait(true);
                break;

            // NON E' UN COMANDO RIFIUTATO, E' UNA RISPOSTA.
            //
            // L'operatore ha premuto Invio con l'interno gia' in linea, cioe' il gesto
            // che fino a ieri completava il trasferimento. Il segnale di comando
            // rifiutato lo lascerebbe a chiedersi se il programma funzioni ancora;
            // dirgli quale tasto serve glielo insegna nel momento in cui gli serve.
            case KeypadAction.AnnounceReleaseKey:
                _announcer.Announce(Announcement.CommandResponse(
                    AnnouncementTexts.ReleaseKeyReminder(SimplifiedKeypad.ReleaseKeyName),
                    DateTimeOffset.Now));
                break;
        }

        UpdateCommandBar();
    }

    /// <summary>
    /// Chiama l'interno composto, perché l'operatore senta cosa risponde.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La procedura va aperta prima: <c>AttendedTransferNowAsync</c> pretende una
    /// sessione già avviata, perché è lì che il chiamante viene messo in attesa e la
    /// destinazione risolta sulla rubrica.
    /// </para>
    /// <para>
    /// <b>Qui il trasferimento non si compie.</b> Si apre soltanto la linea con
    /// l'interno; il chiamante resta in attesa finché l'operatore non preme il tasto
    /// che lo svincola, o finché non chiude la consultazione per riprenderlo.
    /// </para>
    /// </remarks>
    private async Task KeypadStartConsultationAsync()
    {
        await FlushPendingSuggestionSearchAsync().ConfigureAwait(true);

        var destinazione = CurrentDestination();
        if (string.IsNullOrWhiteSpace(destinazione)) return;

        // La digitazione e' finita nell'istante in cui si preme Invio: dichiararlo
        // prima di chiamare e' cio' che permette alla conferma di essere pronunciata
        // invece di finire scartata come annuncio durante la composizione.
        _context.StopTyping();

        if (_transfer.Phase == TransferPhase.Idle)
        {
            await _transfer.HandleTransferKeyAsync(destinazione).ConfigureAwait(true);
        }

        await _transfer.AttendedTransferNowAsync(destinazione).ConfigureAwait(true);
    }

    /// <summary>Fotografia dello stato, condivisa con la barra dei pulsanti.</summary>
    private CallActionContext CurrentActionContext() => new(
        HasRingingCall: _calls.RingingCall is not null,
        HasActiveCall: _calls.ActiveCall is not null,
        HasOutgoingCall: _calls.OutgoingCall is not null,
        HeldCount: _calls.HeldCalls.Count,
        IsConferenceActive: _calls.IsConferenceActive,
        TransferPhase: _transfer.Phase,
        HasTypedDestination: !string.IsNullOrWhiteSpace(CurrentDestination()),
        IsRecording: _recording.IsRecording,
        IsDtmfMode: _dtmfMode,
        IsMuted: _telephony.IsMuted,
        IsServicePaused: _duty.IsPaused,
        HasUpdateAvailable: _updateFound is { HasUpdate: true },
        CanBargeIn: _transfer.CanBargeIn,
        UnreadMessages: _messaging?.UnreadTotal ?? 0);

    /// <summary>
    /// Blocca il campo di composizione mentre una chiamata squilla, in modalità
    /// semplificata.
    /// </summary>
    /// <remarks>
    /// <para>
    /// È il primo passo dello schema: mentre squilla, il campo non accetta testo, così
    /// il <c>+</c> con cui si risponde non può finire scritto da nessuna parte.
    /// Riprende ad accettare testo appena si è risposto — è lì che serve, per comporre
    /// l'interno a cui passare la chiamata.
    /// </para>
    /// <para>
    /// Il blocco della pausa di servizio ha comunque la precedenza: una postazione
    /// fuori servizio ha il campo bloccato per un'altra ragione, e riaprirlo perché la
    /// chiamata è finita sarebbe sbagliato.
    /// </para>
    /// </remarks>
    private void UpdateDialerAvailability()
    {
        var bloccatoPerPausa = _duty.IsPaused;
        var bloccatoPerSquillo = IsSimplifiedMode && _calls.RingingCall is not null;

        DialerBox.IsReadOnly = bloccatoPerPausa || bloccatoPerSquillo;
    }

    // -----------------------------------------------------------------------
    // Aggiornamenti
    // -----------------------------------------------------------------------

    /// <summary>Aggiornamento trovato sul server, o già scaricato, se ce n'è uno.</summary>
    private UpdateCheckResult? _updateFound;

    /// <summary>
    /// Aspetta che la postazione sia libera per proporre l'aggiornamento trovato
    /// all'avvio; spento quando non c'è niente da proporre.
    /// </summary>
    private System.Windows.Threading.DispatcherTimer? _updatePromptTimer;

    /// <summary>Controlli consecutivi in cui la postazione è risultata libera.</summary>
    private int _updatePromptFreeTicks;

    /// <summary>
    /// Chiede al server se c'è una versione più recente, guarda se ce n'è una già
    /// scaricata, e propone l'una o l'altra.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Silenzioso quando non trova niente</b>, che è il caso normale: un annuncio
    /// «nessun aggiornamento» a ogni avvio sarebbe una frase in più da ascoltare tutti
    /// i giorni per non sapere nulla di nuovo. Anche il fallimento resta nel registro:
    /// un server irraggiungibile all'avvio non è un problema dell'operatore, e non c'è
    /// niente che possa farci.
    /// </para>
    /// <para>
    /// <b>Quando trova qualcosa apre la finestra dell'aggiornamento</b>, con «Scarica e
    /// installa ora», «Scarica e installa successivamente» e «Annulla»; se il pacchetto
    /// è già stato scaricato in un turno precedente, la finestra chiede soltanto se
    /// installarlo. La apre <b>quando la postazione è libera</b>: aprirla di prepotenza
    /// sopra una chiamata sarebbe il modo peggiore di dare una notizia che può
    /// aspettare. Vedi <see cref="ProposeUpdateWhenStationIsFree"/>.
    /// </para>
    /// <para>
    /// <b>Un pacchetto scaricato non vince su uno più nuovo.</b> Se fra lo scaricamento
    /// e il riavvio sul server è uscita un'altra versione, si propone quella, e il
    /// pacchetto vecchio si elimina: installarlo vorrebbe dire aggiornare due volte.
    /// Senza rete, invece, il pacchetto scaricato si propone lo stesso — è esattamente
    /// il caso per cui lo si è scaricato prima.
    /// </para>
    /// </remarks>
    private async Task CheckForUpdatesAsync()
    {
        var settings = _settingsService.Current.Updates;
        if (!settings.CheckOnStartup) return;

        var servizio = CreateUpdateService();
        if (!servizio.IsConfigured) return;

        try
        {
            // All'avvio non c'e' nessuno scaricamento in corso: quello che resta a meta'
            // o che e' gia' installato si puo' togliere.
            servizio.PurgeStaleDownloads();
            var scaricato = servizio.FindDownloaded();

            var esito = await servizio.CheckAsync().ConfigureAwait(true);

            if (esito.Update is { } trovato && (scaricato is null || trovato.Version > scaricato.Update.Version))
            {
                if (scaricato is not null)
                {
                    _log.LogInformation(
                        "Il pacchetto scaricato {Scaricato} e' superato dalla versione {Nuova}: eliminato",
                        scaricato.Update.DisplayVersion, trovato.DisplayVersion);
                    servizio.DiscardDownloaded(scaricato);
                }

                _telemetry?.RecordUpdateFound(trovato.Version);
                _updateFound = esito;
            }
            else if (scaricato is not null)
            {
                _log.LogInformation(
                    "Aggiornamento {Versione} gia' scaricato e in attesa di installazione", scaricato.Update.DisplayVersion);
                _updateFound = new UpdateCheckResult(scaricato.Update, scaricato.Notes);
            }
            else
            {
                return;
            }

            UpdateCommandBar();
            ProposeUpdateWhenStationIsFree();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Controllo degli aggiornamenti non riuscito");
        }
    }

    /// <summary>
    /// Apre la finestra dell'aggiornamento adesso, se la postazione è libera, oppure
    /// appena lo diventa.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Libera vuol dire nessuna chiamata, nessuna finestra modale aperta e le
    /// impostazioni chiuse.</b> Una chiamata che squilla, una in corso, una in attesa o
    /// una che si sta componendo tengono la finestra in sospeso; così una finestra
    /// modale — la domanda su un certificato, l'elenco degli account — perché due
    /// finestre modali una sopra l'altra si chiudono entrambe fuori dalla portata di chi
    /// le sta usando. Le impostazioni non sono più modali, ma chi le sta compilando è
    /// nel mezzo di un lavoro come chi risponde a una domanda: la finestra che passa in
    /// primo piano gli toglierebbe il campo da sotto le dita. Vedi
    /// <see cref="IsStationFreeForUpdate"/>.
    /// </para>
    /// <para>
    /// <b>Se la finestra dell'aggiornamento è già aperta, la proposta non la riporta
    /// avanti.</b> Non è modale: chi l'ha lasciata per tornare alla postazione l'ha già
    /// vista e sentita, e ha scelto di lavorare. Riportargliela davanti mentre lavora
    /// interromperebbe lo screen reader per una notizia che ha già. La riportano avanti
    /// solo i gesti con cui la si chiede: il pulsante della barra, la ricerca dall'area
    /// di notifica e quella dalle impostazioni.
    /// </para>
    /// <para>
    /// <b>Dopo una chiamata si aspetta qualche secondo.</b> La postazione deve risultare
    /// libera a due controlli di fila: la finestra non deve comparire nell'istante in
    /// cui si riaggancia, mentre la chiamata successiva della coda sta già arrivando.
    /// </para>
    /// <para>
    /// <b>E si aspetta che la voce abbia finito gli annunci in coda.</b> All'avvio la
    /// ricerca risponde mentre si annunciano la registrazione del telefono e la cuffia,
    /// e la finestra che passa in primo piano fa tacere lo screen reader a metà frase.
    /// Vedi <see cref="AnnouncementService.IsSequenceIdle"/>.
    /// </para>
    /// <para>
    /// Mentre aspetta lo dice una volta, e il pulsante nella barra dei comandi c'è già:
    /// chi vuole aggiornare prima non deve aspettare il programma.
    /// </para>
    /// </remarks>
    private void ProposeUpdateWhenStationIsFree()
    {
        if (_updateFound?.Update is not { } aggiornamento) return;

        if (IsStationFreeForUpdate())
        {
            if (_announcements.IsSequenceIdle)
            {
                ProposeUpdateWindow();
                return;
            }

            // LIBERA, MA LA VOCE STA ANCORA DANDO LE NOTIZIE DELL'AVVIO.
            //
            // La finestra che passa in primo piano fa tacere lo screen reader: aperta
            // adesso taglierebbe a meta' la registrazione del telefono o la cuffia, che
            // all'avvio arrivano proprio in questi secondi. Si aspetta in silenzio — non
            // c'e' niente da dire all'operatore, la finestra arriva fra poco — e il
            // primo controllo libero con la voce ferma la apre.
            _updatePromptFreeTicks = 1;
            _updatePromptTimer ??= CreateUpdatePromptTimer();
            _updatePromptTimer.Start();
            return;
        }

        _announcer.Announce(Announcement.Normal(
            $"Aggiornamento disponibile: versione {aggiornamento.DisplayVersion}. Te lo propongo appena la postazione "
            + "e' libera; il pulsante e' gia' nella barra dei comandi.",
            DateTimeOffset.Now,
            coalesceKey: "update:available") with { Sequential = true });

        _updatePromptFreeTicks = 0;
        _updatePromptTimer ??= CreateUpdatePromptTimer();
        _updatePromptTimer.Start();
    }

    private System.Windows.Threading.DispatcherTimer CreateUpdatePromptTimer()
    {
        var timer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(2),
        };

        timer.Tick += (_, _) =>
        {
            if (!IsStationFreeForUpdate())
            {
                _updatePromptFreeTicks = 0;
                return;
            }

            if (++_updatePromptFreeTicks < 2) return;

            // Libera da abbastanza, ma se la voce sta ancora dicendo qualcosa in coda si
            // aspetta il controllo dopo: la finestra in primo piano la zittirebbe. Il
            // conto non si azzera, la postazione e' rimasta libera.
            if (!_announcements.IsSequenceIdle) return;

            ProposeUpdateWindow();
        };

        return timer;
    }

    private void StopUpdatePrompt()
    {
        _updatePromptTimer?.Stop();
        _updatePromptFreeTicks = 0;
    }

    /// <summary>
    /// Apre la finestra dell'aggiornamento per la proposta automatica, se non è già
    /// aperta.
    /// </summary>
    /// <remarks>
    /// Già aperta, la proposta è soddisfatta e si ferma senza riportarla avanti: vedi
    /// <see cref="ProposeUpdateWhenStationIsFree"/>.
    /// </remarks>
    private void ProposeUpdateWindow()
    {
        if (FinestreNonModali.Aperta<UpdateWindow>() is not null)
        {
            StopUpdatePrompt();
            return;
        }

        ShowUpdateWindow();
    }

    /// <summary>Se si può aprire la finestra dell'aggiornamento senza disturbare.</summary>
    /// <remarks>
    /// Le impostazioni si guardano a parte perché non sono più modali, e
    /// <c>IsThreadModal</c> non le vede: vedi <see cref="ProposeUpdateWhenStationIsFree"/>.
    /// </remarks>
    private bool IsStationFreeForUpdate()
        => _calls.LiveCalls.Count == 0

           // I clienti sull'interno d'appoggio non sono chiamate di questa linea, ma
           // cadrebbero con il programma: l'aggiornamento li aspetta (R11).
           && _wait?.HasWaitingCustomers != true
           && !System.Windows.Interop.ComponentDispatcher.IsThreadModal
           && FinestreNonModali.Aperta<SettingsWindow>() is null;

    /// <summary>Costruisce il servizio degli aggiornamenti con la configurazione corrente.</summary>
    /// <remarks>
    /// Si costruisce al bisogno e non si conserva: l'indirizzo del server e le
    /// credenziali si possono cambiare dalle impostazioni mentre il programma gira, e
    /// un servizio costruito all'avvio continuerebbe a puntare al server vecchio.
    /// </remarks>
    private UpdateService CreateUpdateService()
    {
        var settings = _settingsService.Current;

        return new UpdateService(
            settings.Updates,

            // Legata al server per cui e' stata inserita: cambiare l'indirizzo degli
            // aggiornamenti in settings.json non deve mandare la password del server
            // dell'ente a un indirizzo che l'ente non ha scelto.
            _settingsService.Secrets.GetForHost(
                settings.Updates.PasswordKey,
                settings.Updates.EffectiveServerUrl,
                "la password del server degli aggiornamenti"),

            InstalledVersion(),
            _serviceProvider.GetRequiredService<ILogger<UpdateService>>());
    }

    /// <summary>Versione installata su questa postazione.</summary>
    private static Version InstalledVersion()
        => System.Reflection.Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);

    /// <summary>Apre la finestra dell'aggiornamento trovato, o riporta avanti quella aperta.</summary>
    /// <remarks>
    /// <para>
    /// Da qualunque parte la si apra, la proposta dell'avvio è soddisfatta: chi ha già
    /// visto la finestra dal pulsante della barra e ha scelto «Annulla» non deve
    /// vedersela ricomparire a fine chiamata.
    /// </para>
    /// <para>
    /// <b>Non modale e in ALT+TAB</b> (decisione D5 di docs/ANALISI-FINESTRE-E-FOCUS.md).
    /// Da modale e fuori dalla barra delle applicazioni, ALT+TAB la lasciava per un
    /// altro programma; adesso l'operatore può tornare alla postazione — una chiamata in
    /// coda, un collega che scrive — e ritrovarla prima di decidere se installare.
    /// </para>
    /// <para>
    /// <b>Una sola.</b> Se è già aperta si riporta avanti com'è, senza ricostruirla:
    /// può star scaricando il pacchetto per l'installazione, e una finestra nuova
    /// perderebbe la barra di avanzamento e il seguito dello scaricamento. Il pulsante
    /// «Cerca aggiornamenti» delle impostazioni passa dallo stesso registro, quindi
    /// anche da lì si ritrova questa.
    /// </para>
    /// <para>
    /// <b>Sa se la linea è occupata.</b> Da non modale la postazione resta usabile
    /// mentre il pacchetto si scarica, e l'operatore può rispondere a una chiamata:
    /// l'installazione chiude BlindPhone, e non deve farlo in mezzo alla conversazione.
    /// </para>
    /// </remarks>
    private void ShowUpdateWindow()
    {
        StopUpdatePrompt();

        if (_updateFound is not { HasUpdate: true } esito) return;

        try
        {
            FinestreNonModali.MostraOAttiva(
                () => new UpdateWindow(
                    CreateUpdateService(),
                    esito,
                    UpdateCatalog.Describe(InstalledVersion()),
                    _serviceProvider.GetRequiredService<BackgroundUpdateDownloader>(),
                    _announcer,
                    _serviceProvider.GetRequiredService<ILogger<UpdateWindow>>(),
                    () => _calls.LiveCalls.Count > 0 || _wait?.HasWaitingCustomers == true),
                this);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura della finestra dell'aggiornamento non riuscita");

            _announcer.Announce(Announcement.CommandResponse(
                "Non e' stato possibile aprire la finestra dell'aggiornamento", DateTimeOffset.Now));
        }
    }

    private bool _checkingUpdatesFromTray;

    /// <summary>
    /// Cerca gli aggiornamenti su richiesta, dalla voce del menu dell'area di notifica.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Come il pulsante della scheda Diagnostica, ogni esito si dice</b>, anche
    /// «nessun aggiornamento»: la ricerca l'ha chiesta l'operatore, e il silenzio dopo
    /// una voce di menu sarebbe indistinguibile da una voce che non fa niente.
    /// </para>
    /// <para>
    /// Se trova una versione apre la stessa finestra delle novità del pulsante della
    /// barra dei comandi. La finestra principale resta dov'è: chi cerca gli
    /// aggiornamenti dall'area di notifica non ha chiesto di riaprirla.
    /// </para>
    /// </remarks>
    private async Task CheckForUpdatesFromTrayAsync()
    {
        if (BringOpenDialogForward()) return;

        if (_checkingUpdatesFromTray)
        {
            _announcer.Announce(Announcement.CommandResponse("Ricerca degli aggiornamenti gia' in corso", DateTimeOffset.Now));
            return;
        }

        _checkingUpdatesFromTray = true;
        _announcer.Announce(Announcement.CommandResponse("Ricerca degli aggiornamenti in corso", DateTimeOffset.Now));

        try
        {
            var esito = await CreateUpdateService().CheckAsync().ConfigureAwait(true);

            if (esito.Failed)
            {
                _announcer.Announce(Announcement.CommandResponse(
                    $"Ricerca degli aggiornamenti non riuscita. {esito.Error}", DateTimeOffset.Now));
                return;
            }

            if (esito.Update is not { } trovato)
            {
                _announcer.Announce(Announcement.CommandResponse(
                    $"Nessun aggiornamento: la versione installata, la {UpdateCatalog.Describe(InstalledVersion())}, "
                    + "e' la piu' recente sul server",
                    DateTimeOffset.Now));
                return;
            }

            _telemetry?.RecordUpdateFound(trovato.Version);
            _updateFound = esito;
            UpdateCommandBar();

            // Nel frattempo l'operatore puo' aver aperto un'altra finestra modale:
            // aprirne una seconda sopra la prima le chiuderebbe entrambe fuori dalla sua
            // portata. Si dice dove trovare l'aggiornamento, come fa il controllo
            // all'avvio.
            //
            // Le impostazioni non contano piu': non sono modali, e la finestra
            // dell'aggiornamento nemmeno, quindi si aprono una accanto all'altra e
            // ALT+TAB passa dall'una all'altra. E questa ricerca l'ha chiesta
            // l'operatore, a differenza della proposta dell'avvio, che invece aspetta
            // che le impostazioni siano chiuse.
            if (System.Windows.Interop.ComponentDispatcher.IsThreadModal)
            {
                _announcer.Announce(Announcement.CommandResponse(
                    $"Aggiornamento disponibile: versione {trovato.DisplayVersion}. "
                    + "Il pulsante per installarlo e' nella barra dei comandi della postazione.",
                    DateTimeOffset.Now));
                return;
            }

            ShowUpdateWindow();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Ricerca degli aggiornamenti dall'area di notifica non riuscita");
            _announcer.Announce(Announcement.CommandResponse(
                "Ricerca degli aggiornamenti non riuscita: il dettaglio e' nel registro", DateTimeOffset.Now));
        }
        finally
        {
            _checkingUpdatesFromTray = false;
        }
    }

    /// <summary>
    /// Apre le impostazioni dalla voce del menu dell'area di notifica.
    /// </summary>
    /// <remarks>
    /// Senza riaprire la finestra principale: chi chiede le impostazioni dall'area di
    /// notifica vuole quelle. Il pannello resta raggiungibile da solo, perché compare
    /// nella barra delle applicazioni e in Alt Tab anche con la finestra principale
    /// riposta (vedi FinestreInAltTabTests).
    /// </remarks>
    private void OpenSettingsFromTray()
    {
        if (BringOpenDialogForward()) return;

        OpenSettings();
    }

    /// <summary>
    /// Se una finestra modale è già aperta, la riporta in primo piano e lo dice.
    /// </summary>
    /// <returns><c>true</c> se c'era una finestra aperta, e quindi non se ne apre un'altra.</returns>
    /// <remarks>
    /// Il menu dell'area di notifica funziona anche mentre una finestra modale è aperta.
    /// Senza questo controllo «Impostazioni» ne avrebbe aperta una seconda sopra la
    /// prima, e chiudendo quella di sopra l'operatore si sarebbe ritrovato in una
    /// finestra che non ricordava di aver lasciato aperta.
    /// </remarks>
    private bool BringOpenDialogForward()
    {
        // La ricerca e' quella di FinestraModaleAperta, la stessa con cui RestoreWindow
        // sceglie che cosa portare avanti. Prima qui si prendeva l'ultima finestra
        // visibile, e con la rubrica o la guida aperte poteva essere una di loro.
        if (FinestraModaleAperta.Trova(this) is not { } aperta) return false;

        PortaAvantiIlDialogo(aperta);

        _announcer.Announce(Announcement.CommandResponse(
            $"E' gia' aperta la finestra {aperta.Title}: chiudila prima di aprirne un'altra", DateTimeOffset.Now));

        return true;
    }

    /// <summary>
    /// Porta in primo piano una finestra modale, con la tastiera.
    /// </summary>
    /// <param name="dialogo">La finestra modale.</param>
    /// <returns><c>true</c> se i tasti arrivano alla finestra.</returns>
    /// <remarks>
    /// Come per la principale, <c>Activate</c> da solo non basta quando il processo non ha
    /// ricevuto l'ultimo evento di input, per esempio alla chiamata entrante: il primo
    /// piano lo prende <see cref="ForegroundActivator"/>.
    /// </remarks>
    private bool PortaAvantiIlDialogo(Window dialogo)
    {
        if (dialogo.WindowState == WindowState.Minimized) dialogo.WindowState = WindowState.Normal;

        dialogo.Activate();
        var primoPiano = ForegroundActivator.TryTake(dialogo);

        if (!primoPiano)
        {
            _log.LogWarning("Finestra modale {Titolo} portata davanti senza il primo piano di sistema", dialogo.Title);
        }

        return primoPiano;
    }

    // -----------------------------------------------------------------------
    // Area di notifica e ciclo di vita della finestra
    // -----------------------------------------------------------------------

    /// <summary>
    /// Crea o rimuove l'icona nell'area di notifica secondo la configurazione.
    /// </summary>
    /// <param name="settings">Configurazione corrente.</param>
    /// <remarks>
    /// Si applica a caldo, come i tasti rapidi e la voce: l'operatore che disattiva
    /// l'icona vuole vedere l'effetto adesso. Se la finestra è riposta quando l'icona
    /// viene tolta, viene prima riaperta: togliere l'icona lasciando la finestra
    /// nascosta significherebbe un programma in esecuzione senza alcun modo visibile
    /// di richiamarlo.
    /// </remarks>
    private void ApplyTraySettings(AppSettings settings)
    {
        if (settings.Tray.Enabled && _tray is null)
        {
            _tray = new TrayIcon(_trayLog);
            _tray.OpenRequested += (_, _) => Dispatcher.Invoke(() => RestoreWindow("Riaperto dall'area di notifica"));
            _tray.ExitRequested += (_, _) => Dispatcher.Invoke(QuitApplication);
            _tray.UpdatesRequested += (_, _) => Dispatcher.Invoke(() => _ = CheckForUpdatesFromTrayAsync());
            _tray.SettingsRequested += (_, _) => Dispatcher.Invoke(OpenSettingsFromTray);

            UpdateRegistrationText();
            _log.LogInformation("Icona nell'area di notifica attiva");
            return;
        }

        if (!settings.Tray.Enabled && _tray is not null)
        {
            if (!IsVisible) RestoreWindow(null);

            _tray.Dispose();
            _tray = null;
            _log.LogInformation("Icona nell'area di notifica disattivata");
        }
    }

    private void OnSettingsChanged(object? sender, AppSettings settings)
        => Dispatcher.Invoke(() =>
        {
            ApplyTraySettings(settings);
            ApplyQueueVisibility(settings);

            // L'elenco dei colleghi cambia piu' spesso di tutto il resto di questa
            // funzione, perche' cambia quando cambia il personale: chiedere un riavvio
            // per una riga aggiunta sarebbe sproporzionato.
            _ = ApplyColleaguesSettingsAsync(settings);
            _ = RefreshSuggestionColumnsAsync();

            // La modalita' di interazione si applica subito, e con essa il nome del
            // tasto che gli annunci del trasferimento pronunciano: chi passa al
            // tastierino semplificato deve sentirsi nominare Invio dalla prima
            // chiamata, non dal riavvio successivo.
            ApplyTransferKeyName(settings, _hotkeys);

            // I tasti scritti sui pulsanti si accendono e si spengono subito: e' una
            // scelta di aspetto, e chiedere un riavvio per vederne l'effetto
            // costringerebbe a provarla alla cieca.
            ApplyHotkeysOnButtons(settings);

            // Le cifre negli annunci dei messaggi seguono la stessa scelta del resto.
            if (_messaging is not null) _messaging.DigitGrouping = settings.Accessibility.DigitGrouping;
        });

    /// <summary>
    /// Scrive o toglie la scorciatoia sui pulsanti, se la scelta è cambiata.
    /// </summary>
    /// <param name="settings">Configurazione appena salvata.</param>
    /// <remarks>
    /// Le barre si ricostruiscono solo quando cambia l'elenco dei pulsanti, e qui
    /// l'elenco non cambia: cambia come è scritto ogni pulsante. Azzerare le due firme
    /// è il modo di dire alle barre che quello che mostrano non vale più.
    /// </remarks>
    private void ApplyHotkeysOnButtons(AppSettings settings)
    {
        if (settings.Accessibility.ShowHotkeysOnButtons == _showHotkeysOnButtons) return;

        _showHotkeysOnButtons = settings.Accessibility.ShowHotkeysOnButtons;
        _stationBarSignature = string.Empty;
        _callBarSignature = string.Empty;

        UpdateCommandBar();
        UpdateServicePauseButton();
    }

    /// <summary>
    /// Allinea il nome del tasto pronunciato dagli annunci del trasferimento.
    /// </summary>
    /// <param name="settings">Configurazione corrente, per la modalità di interazione.</param>
    /// <param name="profile">Profilo dei tasti attivo.</param>
    /// <remarks>
    /// Dipende da due cose che cambiano a caldo e in momenti diversi — il profilo dei
    /// tasti e la modalità di interazione — e per questo sta in un metodo solo invece
    /// che ripetuto nei due gestori.
    /// </remarks>
    private void ApplyTransferKeyName(AppSettings settings, HotkeyProfile profile)
        => _transferOptions.TransferKeyName = SimplifiedKeypad.TransferKeyName(
            settings.Interaction == InteractionMode.Simplified,
            profile.Get(HotkeyCommand.Transfer, HotkeyScope.Local)?.SpeechText ?? "F9");

    /// <summary>Campi facoltativi delle colonne a schermo, oppure <c>null</c> prima della prima lettura.</summary>
    private string[]? _suggestionFieldIds;

    /// <summary>
    /// Rilegge dalla rubrica quali campi mostrare fra i contatti proposti, e rifà le
    /// colonne se sono cambiati.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>I campi li decide la rubrica</b>, cioè l'abbinamento delle colonne fatto
    /// all'importazione: vedi <see cref="DialerFieldCatalog.Present"/>. Per questo si
    /// rileggono quando la rubrica può essere cambiata — all'avvio e alla chiusura
    /// delle impostazioni, da cui si importa — e non a ogni ricerca: le colonne
    /// cambiano quando cambia la rubrica, non mentre l'operatore scorre un elenco.
    /// </para>
    /// <para>
    /// Se la rubrica non si lascia leggere resta lo stato da solo, che non viene dalla
    /// rubrica: meglio una colonna in meno che un elenco dei contatti senza colonne.
    /// </para>
    /// </remarks>
    private async Task RefreshSuggestionColumnsAsync()
    {
        IReadOnlyList<DialerField> campi;

        try
        {
            var voci = await _contacts.GetAllAsync(CancellationToken.None).ConfigureAwait(true);
            campi = DialerFieldCatalog.Present(voci);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Lettura dei campi della rubrica non riuscita: resta il solo stato");
            campi = DialerFieldCatalog.Present([]);
        }

        var ids = campi.Select(c => c.Id).ToArray();
        if (_suggestionFieldIds is { } attuali && attuali.SequenceEqual(ids)) return;

        _suggestionFieldIds = ids;
        BuildSuggestionColumns(campi);
    }

    /// <summary>
    /// Costruisce le colonne dei contatti proposti.
    /// </summary>
    /// <param name="fields">Campi facoltativi da mostrare dopo nominativo e interno.</param>
    /// <remarks>
    /// <para>
    /// <b>Nominativo e interno ci sono sempre.</b> Una riga senza nome non si
    /// riconosce e una senza numero non si chiama: non sono una scelta, sono la riga.
    /// Le altre colonne seguono la rubrica importata — vedi
    /// <see cref="RefreshSuggestionColumnsAsync"/> — nell'ordine del catalogo.
    /// </para>
    /// <para>
    /// <b>Il nome accessibile dell'interno resta dichiarato in due punti</b>, cella e
    /// testo, con lo stesso valore: è ciò che fa leggere «4 0 2 1» invece di
    /// «quattromilaventuno» senza farlo dire due volte. Ricostruendo le colonne da
    /// codice quella dichiarazione va rifatta, e dimenticarla non produce nessun
    /// errore — solo un numero che nessuno può trascrivere.
    /// </para>
    /// </remarks>
    private void BuildSuggestionColumns(IReadOnlyList<DialerField> fields)
    {
        SuggestionsGrid.Columns.Clear();

        SuggestionsGrid.Columns.Add(new System.Windows.Controls.DataGridTextColumn
        {
            Header = "Nominativo",
            Binding = new System.Windows.Data.Binding(nameof(DialerSuggestion.Name)),
            Width = new System.Windows.Controls.DataGridLength(1, System.Windows.Controls.DataGridLengthUnitType.Star),
        });

        SuggestionsGrid.Columns.Add(new System.Windows.Controls.DataGridTextColumn
        {
            Header = "Interno",
            Binding = new System.Windows.Data.Binding(nameof(DialerSuggestion.Number)),
            Width = new System.Windows.Controls.DataGridLength(160),
            CellStyle = (Style)FindResource("SpokenNumberCell"),
            ElementStyle = (Style)FindResource("SpokenNumberText"),
        });

        foreach (var campo in fields)
        {
            SuggestionsGrid.Columns.Add(new System.Windows.Controls.DataGridTextColumn
            {
                Header = campo.Label,

                // L'indicizzatore del modello: una colonna per chiave, senza una
                // proprieta' dedicata per ciascun campo del catalogo.
                Binding = new System.Windows.Data.Binding($"[{campo.Id}]"),
                Width = new System.Windows.Controls.DataGridLength(campo.Id == "Presence" ? 130 : 200),
            });
        }

        _log.LogDebug(
            "Contatti proposti: colonne {Colonne}",
            string.Join(", ", SuggestionsGrid.Columns.Select(c => c.Header)));
    }


    // -----------------------------------------------------------------------
    // Colleghi in turno
    // -----------------------------------------------------------------------

    /// <summary>Se la sezione dei colleghi è a schermo, oppure <c>null</c> prima del primo giro.</summary>
    private bool? _colleaguesSectionVisible;

    /// <summary>L'attesa su occupato; <c>null</c> se il contenitore non la offre.</summary>
    private readonly ColleagueWaitService? _wait;

    private readonly ObservableCollection<WaitingCustomerRow> _waitingRows = [];

    /// <summary>L'attesa da passare a un altro interno, mentre l'operatore lo scrive nel campo di composizione.</summary>
    private string? _pendingWaitRedirect;

    private DateTimeOffset _waitingRowsWrittenAt;


    /// <summary>
    /// Riscrive l'elenco dei colleghi quando il quadro cambia.
    /// </summary>
    /// <remarks>
    /// L'evento arriva dal giro di verifica, che gira fuori dal filo dell'interfaccia:
    /// il passaggio dal dispatcher non è una formalità, è ciò che evita di toccare la
    /// tabella da un filo che non è il suo.
    /// </remarks>
    private void OnShiftBoardChanged(object? sender, EventArgs e)
        => Dispatcher.Invoke(() =>
        {
            ApplyColleaguesVisibility();
            RefreshColleagues();
        });

    /// <summary>
    /// Mostra o toglie la sezione dei colleghi secondo quello che l'operatore ha
    /// configurato.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Stessa regola della sezione della coda, e per la stessa ragione: senza interni
    /// da sorvegliare l'elenco resterebbe vuoto per sempre, e un elenco permanentemente
    /// vuoto sul percorso di navigazione costa una tabulazione e un annuncio a ogni
    /// giro, tutti i giorni, per non dire mai nulla.
    /// </para>
    /// <para>
    /// Il minimo di altezza c'è per lo stesso motivo per cui c'è su quella della coda:
    /// è una riga elastica, quindi è la prima a cedere spazio quando qualcosa sopra
    /// cresce, e ridotta a una fessura mostrerebbe una sezione che c'è e non si legge.
    /// A zero quando è nascosta, altrimenti resterebbe una fascia vuota nella colonna
    /// laterale. Se con lei sparisce anche la coda, sparisce la colonna e la chiamata
    /// prende tutta la larghezza: vedi <see cref="ApplyWorkAreaLayout"/>.
    /// </para>
    /// </remarks>
    private void ApplyColleaguesVisibility()
    {
        var visible = _shift.IsConfigured;

        // Va guardato PRIMA di nascondere: quando un elemento diventa Collapsed WPF gli
        // toglie il fuoco da se', e da quel momento la domanda "il cursore era li'
        // dentro?" risponde sempre di no.
        var hadFocus = ColleaguesSection.IsKeyboardFocusWithin;

        ColleaguesSection.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        ColleaguesRow.Height = visible ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        ColleaguesRow.MinHeight = visible ? MinimumListHeight : 0;

        var previous = _colleaguesSectionVisible;
        _colleaguesSectionVisible = visible;

        ApplyWorkAreaLayout();

        if (!visible && hadFocus) DialerBox.Focus();

        if (previous is null || previous == visible) return;

        _announcer.Announce(Announcement.CommandResponse(
            visible
                ? $"Elenco dei colleghi attivo. {LocalKeyName(_hotkeys, HotkeyCommand.FocusColleagues, "Control Alt C")} per consultarlo"
                : "Elenco dei colleghi tolto dalla finestra: nessun interno da sorvegliare",
            DateTimeOffset.Now));
    }

    /// <summary>Riscrive l'elenco dei colleghi con quello che si sa adesso.</summary>
    /// <remarks>
    /// <para>
    /// <b>La riga selezionata si conserva.</b> L'elenco si riscrive a ogni giro di
    /// verifica, e senza questo accorgimento il cursore dell'operatore tornerebbe in
    /// cima ogni minuto — cioè proprio mentre sta scorrendo per trovare qualcuno.
    /// </para>
    /// <para>
    /// <b>Si tocca solo la riga che è cambiata.</b> Il quadro avvisa a ogni giro, anche
    /// quando nessuno si è mosso, perché deve cambiare l'ora della verifica. Svuotare e
    /// riempire l'elenco ogni volta toglierebbe la riga da sotto il cursore di chi lo
    /// sta leggendo, e il lettore di schermo ripartirebbe ogni due minuti. Si ricostruisce
    /// tutto solo quando cambiano i colleghi sorvegliati.
    /// </para>
    /// <para>
    /// <b>Non parla da sé.</b> Un collega che si alza dalla scrivania non è un fatto
    /// che debba interrompere una conversazione in corso, e su una squadra di venti
    /// persone gli annunci sarebbero decine al giorno. Chi vuole sapere come stanno le
    /// cose lo chiede con il tasto rapido.
    /// </para>
    /// </remarks>
    private void RefreshColleagues()
    {
        var selezionato = (ColleaguesList.SelectedItem as ColleagueRow)?.Number;
        var avevaIlCursore = ColleaguesList.IsKeyboardFocusWithin;
        var quadro = _shift.Snapshot();
        var raggruppamento = _settingsService.Current.Accessibility.DigitGrouping;

        var righe = quadro
            .Select(voce => new ColleagueRow(
                ShiftBoardTexts.Status(voce),
                voce.Name,
                voce.Number,
                voce.Since is { } da ? $"dalle {da:HH:mm}" : string.Empty,
                ShiftBoardTexts.Accessible(voce, raggruppamento),
                ShiftBoardTexts.StatusIcon(voce)))
            .ToList();

        if (righe.Select(r => r.Number).SequenceEqual(_colleagueRows.Select(r => r.Number)))
        {
            for (var i = 0; i < righe.Count; i++)
            {
                if (_colleagueRows[i] != righe[i]) _colleagueRows[i] = righe[i];
            }
        }
        else
        {
            _colleagueRows.Clear();
            foreach (var nuova in righe) _colleagueRows.Add(nuova);
        }

        ColleaguesHeaderText.Text = _shift.CanTrustResults
            ? ShiftBoardTexts.Header(quadro, _shift.LastUpdatedAt)
            : ShiftBoardTexts.Header(quadro, _shift.LastUpdatedAt, canTrust: false);

        AutomationProperties.SetHelpText(ColleaguesList, DescribeColleaguesSource());

        if (selezionato is null) return;

        var riga = _colleagueRows.FirstOrDefault(r => r.Number == selezionato);
        if (riga is null || ReferenceEquals(ColleaguesList.SelectedItem, riga)) return;

        ColleaguesList.SelectedItem = riga;

        // La riga sotto il cursore e' stata sostituita: il cursore va riportato sulla
        // nuova, non solo la selezione, altrimenti la freccia successiva riparte dalla
        // cima. Senza un passaggio di impaginazione la riga non ha ancora un contenitore.
        if (!avevaIlCursore) return;

        ColleaguesList.UpdateLayout();
        if (ColleaguesList.ItemContainerGenerator.ContainerFromItem(riga) is System.Windows.Controls.ListViewItem voce) voce.Focus();
    }

    /// <summary>Spiega da dove arriva lo stato, e quando non arriva perché.</summary>
    private string DescribeColleaguesSource()
    {
        if (_shift.MethodRefused) return ShiftBoardTexts.ProbeRefused;
        if (_shift.AnswersForAnyone) return ShiftBoardTexts.CannotDistinguish;

        return "Usa le frecce per scorrere. Invio chiama il collega selezionato, "
               + $"{LocalKeyName(_hotkeys, HotkeyCommand.OpenMessages, "Alt M")} gli scrive un messaggio, "
               + "il tasto Applicazioni apre il menu con le due scelte. "
               + $"Lo stato arriva da: {_shift.SourceName}.";
    }

    /// <summary>
    /// Porta il cursore sull'elenco dei colleghi e dice come sono messi.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Chiede una verifica prima di parlare.</b> Il quadro si aggiorna a intervalli,
    /// e l'operatore preme questo tasto proprio quando sta decidendo a chi passare una
    /// chiamata: un dato di cinquanta secondi fa è vecchio nel momento in cui conta di
    /// più. La verifica non blocca — si annuncia quello che si sa adesso e l'elenco si
    /// riscrive da sé quando le risposte arrivano.
    /// </para>
    /// <para>
    /// <b>Con la sezione assente il comando parla lo stesso.</b> Un tasto muto è
    /// indistinguibile da un tasto che non funziona, e porta a premerlo di nuovo: qui
    /// dice dove si configurano gli interni da sorvegliare.
    /// </para>
    /// </remarks>
    private void FocusColleaguesList()
    {
        if (!_shift.IsConfigured)
        {
            _announcer.Announce(Announcement.CommandResponse(
                ShiftBoardTexts.NotConfigured, DateTimeOffset.Now));

            return;
        }

        ColleaguesList.Focus();

        if (_colleagueRows.Count > 0 && ColleaguesList.SelectedIndex < 0)
        {
            ColleaguesList.SelectedIndex = 0;
        }

        _announcer.Announce(Announcement.CommandResponse(
            ShiftBoardTexts.Summary(_shift.Snapshot(), _shift.CanTrustResults),
            DateTimeOffset.Now));

        // La verifica parte adesso e finisce quando finisce: l'annuncio e' gia' andato
        // con quello che si sapeva, e l'elenco si riallinea da se' all'arrivo delle
        // risposte. Attenderla qui bloccherebbe il cursore per qualche secondo.
        _ = _shift.RefreshAsync();
    }

    // -----------------------------------------------------------------------
    // Clienti in attesa del collega occupato
    // -----------------------------------------------------------------------

    /// <summary>Dà al servizio d'attesa i nomi dei tasti che i suoi annunci nominano.</summary>
    private void ApplyWaitKeyNames(HotkeyProfile profile)
    {
        if (_wait is null) return;

        _wait.CancelKeyName = LocalKeyName(profile, HotkeyCommand.Cancel, "Esc");
        _wait.ResumeKeyName = LocalKeyName(profile, HotkeyCommand.ToggleHold, "F4");
    }

    /// <summary>
    /// Riscrive l'elenco quando un cliente entra, passa, torna o se ne va.
    /// </summary>
    /// <remarks>
    /// L'evento arriva dai fili della telefonia: si passa dal dispatcher, e senza
    /// aspettarlo, perché il servizio può avvisare mentre è dentro un suo passaggio.
    /// </remarks>
    private void OnWaitingCustomersChanged(object? sender, EventArgs e)
        => Dispatcher.BeginInvoke(RefreshWaitingCustomers);

    /// <summary>
    /// Riscrive l'elenco dei clienti in attesa e mostra o toglie la sezione.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>La sezione c'è solo quando qualcuno aspetta.</b> Un elenco vuoto sul percorso
    /// di navigazione costerebbe una tabulazione e un annuncio a ogni giro per non dire
    /// nulla, come per la coda e i colleghi.
    /// </para>
    /// <para>
    /// <b>La riga selezionata si conserva</b>, e si tocca solo la riga che è cambiata: lo
    /// stesso accorgimento dell'elenco dei colleghi, per non togliere la riga da sotto il
    /// cursore di chi la sta leggendo.
    /// </para>
    /// </remarks>
    private void RefreshWaitingCustomers()
    {
        if (_wait is null) return;

        var now = DateTimeOffset.Now;
        var selezionato = (WaitingList.SelectedItem as WaitingCustomerRow)?.Id;
        var avevaIlCursore = WaitingSection.IsKeyboardFocusWithin;

        var righe = _wait.Customers
            .Select(c => new WaitingCustomerRow(c.Id, c.Describe(now)))
            .ToList();

        if (righe.Select(r => r.Id).SequenceEqual(_waitingRows.Select(r => r.Id)))
        {
            for (var i = 0; i < righe.Count; i++)
            {
                if (_waitingRows[i] != righe[i]) _waitingRows[i] = righe[i];
            }
        }
        else
        {
            _waitingRows.Clear();
            foreach (var riga in righe) _waitingRows.Add(riga);
        }

        _waitingRowsWrittenAt = now;

        WaitingHeaderText.Text = righe.Count == 0
            ? "Clienti in attesa del collega"
            : $"Clienti in attesa del collega: {righe.Count}";

        var visibile = righe.Count > 0;

        if ((WaitingSection.Visibility == Visibility.Visible) != visibile)
        {
            WaitingSection.Visibility = visibile ? Visibility.Visible : Visibility.Collapsed;
            WaitingRow.Height = visibile ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            WaitingRow.MinHeight = visibile ? MinimumListHeight : 0;

            ApplyWorkAreaLayout();

            // L'ultimo cliente se n'e' andato mentre il cursore era sull'elenco: si torna al
            // campo di composizione, invece di lasciare il cursore su una sezione sparita.
            if (!visibile && avevaIlCursore)
            {
                DialerBox.Focus();
                _announcer.Announce(Announcement.CommandResponse(
                    $"{ColleagueWaitTexts.NoneWaiting}. Campo di composizione", now));
            }
        }

        if (!visibile) return;

        var daSelezionare = _waitingRows.FirstOrDefault(r => r.Id == selezionato)
                            ?? (avevaIlCursore ? _waitingRows[0] : null);

        if (daSelezionare is null || ReferenceEquals(WaitingList.SelectedItem, daSelezionare)) return;

        WaitingList.SelectedItem = daSelezionare;

        if (!avevaIlCursore) return;

        WaitingList.UpdateLayout();
        if (WaitingList.ItemContainerGenerator.ContainerFromItem(daSelezionare) is System.Windows.Controls.ListViewItem voce) voce.Focus();
    }

    /// <summary>
    /// Porta il cursore sull'elenco dei clienti in attesa e dice quanti sono.
    /// </summary>
    /// <remarks>
    /// Come il tasto dei colleghi, parla anche quando non c'è niente da mostrare: un
    /// tasto muto è indistinguibile da un tasto che non funziona.
    /// </remarks>
    private void FocusWaitingCustomersList()
    {
        var now = DateTimeOffset.Now;

        if (_wait is null || !_wait.Options.IsEnabled)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Attesa su occupato spenta: si attiva in Impostazioni, scheda Attesa su occupato", now));
            return;
        }

        RefreshWaitingCustomers();

        if (_waitingRows.Count == 0)
        {
            _announcer.Announce(Announcement.CommandResponse(ColleagueWaitTexts.NoneWaiting, now));
            return;
        }

        if (WaitingList.SelectedIndex < 0) WaitingList.SelectedIndex = 0;

        WaitingList.UpdateLayout();

        if (WaitingList.ItemContainerGenerator.ContainerFromIndex(WaitingList.SelectedIndex) is System.Windows.Controls.ListViewItem voce)
            voce.Focus();
        else
            WaitingList.Focus();

        _announcer.Announce(Announcement.CommandResponse(ColleagueWaitTexts.Summary(_waitingRows.Count), now));
    }

    /// <summary>
    /// I tasti dell'elenco: più riprende, diviso chiude, meno passa a un altro interno.
    /// </summary>
    /// <remarks>
    /// Invio e Canc fanno lo stesso di più e diviso, per le tastiere senza tastierino
    /// numerico; il meno della riga principale vale come quello del tastierino.
    /// </remarks>
    private async void OnWaitingListKeyDown(object sender, KeyEventArgs e)
    {
        if (_wait is null || WaitingList.SelectedItem is not WaitingCustomerRow riga) return;

        try
        {
            switch (e.Key)
            {
                case Key.Add or Key.OemPlus or Key.Enter:
                    e.Handled = true;
                    await _wait.ResumeAsync(riga.Id).ConfigureAwait(true);
                    break;

                case Key.Divide or Key.Delete:
                    e.Handled = true;
                    await _wait.CloseAsync(riga.Id).ConfigureAwait(true);
                    break;

                case Key.Subtract or Key.OemMinus:
                    e.Handled = true;
                    BeginWaitRedirect(riga);
                    break;
            }
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Comando sull'elenco dei clienti in attesa non riuscito");
            _announcer.Announce(Announcement.High("Comando non riuscito", DateTimeOffset.Now, EarconKind.CommandRejected));
        }
    }

    /// <summary>
    /// Comincia il passaggio di un cliente in attesa a un altro interno: il numero si
    /// scrive nel campo di composizione e si conferma con Invio.
    /// </summary>
    /// <remarks>
    /// Il campo di composizione e non una finestra apposta: è il posto dove l'operatore
    /// scrive i numeri tutto il giorno, con la rubrica che gli suggerisce i nomi.
    /// </remarks>
    private void BeginWaitRedirect(WaitingCustomerRow riga)
    {
        DialerBox.Clear();
        DialerBox.Focus();

        // Dopo il focus: il campo che lo riceve non lo perde, e il passaggio resta in
        // sospeso finche' il cursore e' li'.
        _pendingWaitRedirect = riga.Id;

        _announcer.Announce(Announcement.CommandResponse(
            "Scrivi l'interno a cui passarlo e premi Invio. "
            + $"{LocalKeyName(_hotkeys, HotkeyCommand.Cancel, "Esc")} annulla",
            DateTimeOffset.Now));
    }

    /// <summary>Completa il passaggio con l'interno scritto nel campo di composizione.</summary>
    private async Task CompleteWaitRedirectAsync(string id)
    {
        if (_wait is null) return;

        var numero = new string(DialerBox.Text.Where(c => char.IsDigit(c) || c is '*' or '#').ToArray());

        if (numero.Length == 0)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Scrivi il numero dell'interno, poi Invio", DateTimeOffset.Now));
            return;
        }

        _pendingWaitRedirect = null;

        var voce = $"interno {numero}";

        try
        {
            var trovati = await _contacts.ResolveByNumberAsync(numero, CancellationToken.None).ConfigureAwait(true);
            if (trovati.Count == 1) voce = trovati[0].SpeechName;
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Ricerca in rubrica dell'interno per il passaggio non riuscita");
        }

        DialerBox.Clear();

        if (!await _wait.RedirectAsync(id, numero, voce).ConfigureAwait(true))
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Passaggio non possibile: il cliente non e' piu' in attesa, o lo si sta gia' passando",
                DateTimeOffset.Now));
        }
    }

    private async void OnColleaguesListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;

        e.Handled = true;
        await CallSelectedColleagueAsync().ConfigureAwait(true);
    }

    private async void OnColleaguesDoubleClick(object sender, MouseButtonEventArgs e)
        => await CallSelectedColleagueAsync().ConfigureAwait(true);

    /// <summary>
    /// Chiama il collega selezionato, o lo usa come destinazione del trasferimento.
    /// </summary>
    /// <remarks>
    /// <b>Durante un trasferimento Invio non compone: sceglie.</b> È il gesto per cui
    /// questo elenco viene consultato più spesso — il chiamante è già in attesa e si sta
    /// cercando chi c'è — e comporre una seconda chiamata da qui lascerebbe due linee
    /// aperte al posto di una destinazione scelta.
    /// </remarks>
    private async Task CallSelectedColleagueAsync()
    {
        if (ColleaguesList.SelectedItem is not ColleagueRow riga) return;
        if (string.IsNullOrWhiteSpace(riga.Number)) return;

        if (_transfer.Phase == TransferPhase.EnteringDestination)
        {
            await _transfer.SetDestinationAsync(riga.Number).ConfigureAwait(true);
            await _transfer.AttendedTransferNowAsync(riga.Number).ConfigureAwait(true);
            return;
        }

        DialerBox.Text = riga.Number;
        await DialAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Rilegge dalle impostazioni chi sorvegliare e ogni quanto.
    /// </summary>
    /// <param name="settings">Configurazione corrente.</param>
    /// <remarks>
    /// Va richiamato all'avvio e a ogni salvataggio delle impostazioni: l'elenco dei
    /// colleghi è la cosa che si tocca più spesso di tutta questa funzione — cambia
    /// quando cambia il personale — e chiedere un riavvio per una riga aggiunta sarebbe
    /// sproporzionato.
    /// </remarks>
    private async Task ApplyColleaguesSettingsAsync(AppSettings settings)
    {
        var elenco = ColleagueRoster.Parse(settings.Colleagues.Monitored);
        var intervallo = TimeSpan.FromSeconds(Math.Max(1, settings.Colleagues.RefreshSeconds));

        await _shift.ConfigureAsync(elenco, intervallo).ConfigureAwait(true);

        ApplyColleaguesVisibility();
        RefreshColleagues();
    }

    /// <summary>
    /// Mostra o nasconde la sezione della coda secondo il collegamento all'API del
    /// centralino.
    /// </summary>
    /// <param name="settings">Configurazione corrente.</param>
    /// <remarks>
    /// <para>
    /// <b>Perché una sezione che sparisce.</b> Senza collegamento all'API del
    /// centralino non esiste alcuna coda da mostrare: l'elenco resta vuoto per sempre
    /// e il suo contatore fermo a zero. Tenerlo a schermo non è neutro — è un elemento
    /// sul percorso di navigazione da attraversare a ogni giro di tabulazione, che lo
    /// screen reader annuncia ogni volta come "elenco delle chiamate in attesa in
    /// coda, vuoto" per non dire mai nulla di diverso. Su una postazione senza API è
    /// puro attrito, tutti i giorni.
    /// </para>
    /// <para>
    /// La riga della colonna laterale si azzera insieme alla sezione. Nasconderne il
    /// solo contenuto lascerebbe un vuoto a metà della colonna: chi vede lo troverebbe
    /// fuori posto, e chi ingrandisce lo schermo dovrebbe percorrere quel vuoto per
    /// arrivare ai colleghi. Se non resta nessuna sezione sparisce la colonna intera.
    /// </para>
    /// <para>
    /// Si applica a caldo come le altre impostazioni, e a caldo va anche detto: chi ha
    /// appena tolto la spunta deve sentire che cosa è cambiato nella finestra, perché
    /// una sezione che sparisce in silenzio è indistinguibile da un guasto. All'avvio
    /// invece non si annuncia nulla: nessuno ha cambiato niente, e la prima cosa che
    /// l'operatore sente accendendo il posto operatore non deve essere una nota di
    /// configurazione.
    /// </para>
    /// </remarks>
    private void ApplyQueueVisibility(AppSettings settings)
    {
        var visible = settings.Pbx.Enabled;

        // Va guardato PRIMA di nascondere. Quando un elemento diventa Collapsed WPF
        // gli toglie il fuoco da se', e da quel momento la domanda "il cursore era
        // li' dentro?" risponde sempre di no: chiedendolo dopo, il cursore finirebbe
        // nel nulla e l'operatore non avrebbe modo di sapere dove si trova.
        var hadFocus = QueueSection.IsKeyboardFocusWithin;

        QueueSection.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        QueueRow.Height = visible ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

        // L'ELENCO NON PUO' RIDURSI A UNA FESSURA.
        //
        // E' una riga elastica, quindi e' la prima a cedere spazio quando qualcosa
        // sopra cresce: senza minimo, con un nome di chiamante lungo restava alta sette
        // pixel. La sezione risultava presente e vuota, che e' il modo peggiore di
        // mostrarla — chi guarda non ha modo di sapere se la coda e' vuota o se
        // l'elenco e' stato schiacciato. Sopra il minimo cede, e scorre al suo interno.
        //
        // A zero quando la sezione e' nascosta, altrimenti resterebbe una fascia vuota
        // nella colonna laterale.
        QueueRow.MinHeight = visible ? MinimumListHeight : 0;

        ApplyWorkAreaLayout();

        var previous = _queueSectionVisible;
        if (previous == visible) return;

        _queueSectionVisible = visible;

        _log.LogInformation(
            "Sezione della coda {Stato}: collegamento all'API del centralino {Flag}",
            visible ? "visibile" : "nascosta",
            visible ? "attivo" : "disattivo");

        // Il cursore non puo' restare dentro una sezione che non c'e' piu'.
        if (!visible && hadFocus) DialerBox.Focus();

        // La riga di stato nomina la coda: va rifatta, altrimenti continuerebbe a
        // riportare un conteggio che non ha piu' una sezione a cui riferirsi.
        UpdateStatus();

        // All'avvio non si annuncia: previous vale null solo la prima volta.
        if (previous is null) return;

        // Quando si riattiva si dice anche che il collegamento si sta aprendo: la
        // sezione ricompare subito e resta vuota per il tempo del collegamento, e senza
        // dirlo sembrerebbe una coda ferma. L'esito lo annuncia chi apre il
        // collegamento, vedi LiveSettingsApplier.
        _announcer.Announce(Announcement.CommandResponse(
            visible
                ? "Collegamento al centralino attivo: la sezione delle chiamate in coda torna nella "
                  + "finestra. Collegamento in corso"
                : "Collegamento al centralino disattivato: la sezione delle chiamate in coda "
                  + "e' stata tolta dalla finestra",
            DateTimeOffset.Now));
    }

    /// <summary>
    /// Converte la chiusura della finestra in un "metti via", quando richiesto.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Chiudere la finestra di un softphone significa smettere di ricevere chiamate.
    /// Su un centralino il risultato è che i chiamanti squillano a vuoto e nessuno lo
    /// sa: non c'è nulla a schermo che lo mostri e, per chi non vede, nemmeno il
    /// silenzio è un indizio, perché il silenzio è anche il comportamento normale di
    /// un momento senza traffico.
    /// </para>
    /// <para>
    /// La conversione avviene solo se l'icona nell'area di notifica esiste davvero.
    /// Nascondere la finestra senza icona lascerebbe il programma in esecuzione senza
    /// alcun modo di richiamarlo se non la scorciatoia globale, che un altro
    /// programma può avere occupato.
    /// </para>
    /// <para>
    /// <b>Alt+F4 non arriva qui.</b> Viene intercettato prima, in
    /// <see cref="OnWindowPreviewKeyDown"/>, e chiude davvero. Quello che resta a
    /// questo gestore è la X del titolo e la voce Chiudi del menu di sistema: gesti
    /// da mouse, che è il modo in cui la chiusura viene chiesta per sbaglio.
    /// </para>
    /// </remarks>
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_exiting) return;

        var tray = _settingsService.Current.Tray;
        if (!tray.MinimizeToTrayOnClose || _tray is null) return;

        e.Cancel = true;
        HideToTray();
    }

    private void HideToTray()
    {
        Hide();

        var restore = _hotkeys.Get(HotkeyCommand.ShowWindow, HotkeyScope.Global)?.SpeechText;
        var quit = _hotkeys.Get(HotkeyCommand.QuitApplication, HotkeyScope.Local)?.SpeechText;

        // Si dice che il telefono resta in servizio, e come tornare indietro. Windows
        // B raggiunge l'area di notifica ed e' la via che funziona sempre, anche se la
        // scorciatoia globale risulta occupata da un altro programma.
        var reopen = restore is null
            ? "Per riaprirlo raggiungi l'icona nell'area di notifica con Windows B."
            : $"Premi {restore} per riaprirlo, oppure raggiungi l'icona con Windows B.";

        var exit = quit is null
            ? "Per uscire davvero usa la voce Esci del menu dell'icona."
            : $"Per uscire davvero riapri la finestra e premi {quit}, oppure usa la voce Esci del menu dell'icona.";

        _announcer.Announce(Announcement.High(
            $"BlindPhone resta in servizio nell'area di notifica: le chiamate continuano ad arrivare. "
            + $"{reopen} {exit}",
            DateTimeOffset.Now));

        _log.LogInformation("Finestra riposta nell'area di notifica");
    }

    /// <summary>
    /// Riporta la finestra davanti a tutto e le fa dare la tastiera.
    /// </summary>
    /// <param name="reason">Motivo da annunciare, oppure <c>null</c> per non annunciare.</param>
    /// <returns>
    /// <c>true</c> se al termine i tasti arrivano alla finestra; <c>false</c> se
    /// Windows ha concesso solo di comparire davanti.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <b>Comparire davanti e ricevere i tasti sono due cose diverse</b>, ed è la
    /// distinzione che qui era andata perduta. Il passaggio momentaneo per
    /// <c>Topmost</c> cambia l'ordine di sovrapposizione, che Windows concede a
    /// chiunque; <c>Activate</c> chiede il primo piano, che Windows nega a chi non ha
    /// ricevuto l'ultimo evento di input — e una chiamata che arriva dalla rete non è
    /// un evento di input. Il valore restituito da quella chiamata non veniva
    /// guardato, così la finestra compariva e i tasti restavano al programma di prima.
    /// </para>
    /// <para>
    /// Per un operatore che non vede il difetto era invisibile e pericoloso: F2
    /// premuto dentro Esplora file rinomina il file selezionato. Il primo piano vero
    /// lo prende <see cref="ForegroundActivator"/>, e quando non ci riesce lo dice.
    /// </para>
    /// <para>
    /// <c>Focus</c> viene dopo, e serve all'altra metà del problema: il primo piano
    /// porta i tasti alla finestra, ma se dentro la finestra non ha il fuoco nessun
    /// elemento i comandi non vengono instradati.
    /// </para>
    /// <para>
    /// <b>Con una finestra modale aperta si porta avanti la modale</b>: vedi l'altra
    /// forma di questo metodo.
    /// </para>
    /// </remarks>
    private bool RestoreWindow(string? reason) => RestoreWindow(reason, out _);

    /// <summary>
    /// Riporta la finestra davanti come la forma senza <paramref name="modale"/>, e dice
    /// se al suo posto ha dovuto portare avanti una finestra modale.
    /// </summary>
    /// <param name="reason">Motivo da annunciare, oppure <c>null</c> per non annunciare.</param>
    /// <param name="modale">
    /// La finestra modale portata avanti al posto della principale, oppure <c>null</c>.
    /// </param>
    /// <returns>
    /// <c>true</c> se al termine i tasti arrivano alla postazione. Con una modale aperta è
    /// sempre <c>false</c>: i tasti arrivano, se va bene, alla modale.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <b>Una finestra modale disabilita la principale</b>, e <c>Activate</c> le dà il
    /// primo piano lo stesso: misurato, il primo piano va a una finestra che non accetta
    /// tasti. Lo screen reader leggeva il nome della postazione, l'operatore premeva F2 e
    /// non succedeva niente (docs/ANALISI-FINESTRE-E-FOCUS.md, §6 C). Quando la principale
    /// è bloccata da una modale si porta avanti la modale, che è dove i tasti arrivano, e
    /// lo si dice.
    /// </para>
    /// <para>
    /// <b>Vale per ogni chiamante</b>, perché nessuno di loro ha motivo di dare il primo
    /// piano a una finestra disabilitata: CONTROL+MAIUSC+B, la voce «Apri BlindPhone»
    /// dell'area di notifica e il secondo avvio, che passano un motivo e sentono
    /// <see cref="AvvisoFinestraModale.PerLaPostazione"/> al suo posto; la chiamata entrante
    /// e il link di chiamata, che non passano un motivo e dicono da sé che cosa succede;
    /// la richiesta di uscita e lo spegnimento dell'icona, che vogliono soltanto la
    /// postazione visibile.
    /// </para>
    /// <para>
    /// <b>La principale riposta nell'area di notifica si mostra comunque</b>, anche con la
    /// modale davanti. Chi la chiede vuole la postazione: chiusa la modale deve trovarla
    /// sullo schermo e in ALT+TAB, e non dover ripetere il comando. Nella maggior parte dei
    /// casi, però, una principale riposta non è bloccata affatto: <c>ShowDialog</c>
    /// disabilita solo le finestre visibili, e le impostazioni aperte dall'area di notifica
    /// lasciano la principale abilitata. Allora si porta avanti lei, come sempre, perché lì
    /// i tasti arrivano.
    /// </para>
    /// </remarks>
    private bool RestoreWindow(string? reason, out Window? modale)
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;

        modale = FinestraModaleAperta.CheBloccaLaPostazione(this);

        if (modale is not null)
        {
            _log.LogInformation(
                "Postazione bloccata dalla finestra modale {Titolo}: portata avanti la modale", modale.Title);

            PortaAvantiIlDialogo(modale);

            if (reason is not null)
            {
                _announcer.Announce(Announcement.CommandResponse(
                    AvvisoFinestraModale.PerLaPostazione(modale.Title), DateTimeOffset.Now));
            }

            return false;
        }

        Activate();

        Topmost = true;
        Topmost = false;

        var foreground = ForegroundActivator.TryTake(this);

        Focus();

        if (!foreground)
        {
            _log.LogWarning(
                "Finestra portata davanti senza il primo piano di sistema: i comandi locali non arrivano");
        }

        if (reason is not null)
        {
            _announcer.Announce(Announcement.CommandResponse(reason, DateTimeOffset.Now));
        }

        return foreground;
    }

    /// <summary>
    /// Chiude davvero l'applicazione.
    /// </summary>
    /// <remarks>
    /// Con una chiamata in corso si chiede conferma, perché uscire la farebbe cadere e
    /// la richiesta arriva quasi sempre da una combinazione premuta per sbaglio. La
    /// finestra viene prima riaperta: una domanda posta da una finestra nascosta non
    /// verrebbe letta da nessuno screen reader, e l'operatore sentirebbe una richiesta
    /// di conferma senza sapere di cosa.
    /// </remarks>
    private void QuitApplication()
    {
        // La conferenza viene per prima: li' le chiamate attive sono due e
        // ActiveCall vale null, quindi guardando solo quella si uscirebbe senza
        // chiedere nulla proprio nel caso in cui cadono due linee invece di una.
        var conference = _calls.ConferencedCalls;

        var busy = conference.Count > 0
            ? conference[0]
            : _calls.ActiveCall ?? _calls.RingingCall ?? _calls.OutgoingCall;

        if (busy is not null)
        {
            if (!IsVisible) RestoreWindow(null);

            var chi = conference.Count > 0
                ? "una conferenza a tre con " + string.Join(" e ", conference.Select(c => c.RemoteParty.SpeechName))
                : $"una chiamata in corso con {busy.RemoteParty.SpeechName}";

            var cosaCade = conference.Count > 0 ? "le chiamate cadono" : "la chiamata cade";

            var answer = MessageBox.Show(
                this,
                $"C'e' {chi}.\n\n"
                + $"Uscendo da BlindPhone {cosaCade}.\n\nUscire lo stesso?",
                "Esci da BlindPhone",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (answer != MessageBoxResult.Yes)
            {
                _announcer.Announce(Announcement.CommandResponse(
                    conference.Count > 0
                        ? "Uscita annullata: la conferenza continua"
                        : "Uscita annullata: la chiamata continua",
                    DateTimeOffset.Now));
                return;
            }
        }

        // CLIENTI IN ATTESA DEL COLLEGA (decisione D10 dell'analisi): si chiede conferma,
        // e confermando passano al numero di riserva; senza numero di riserva le loro
        // chiamate si chiudono. Lasciarli dove sono non e' possibile: sulla linea
        // dell'operatore o sull'interno d'appoggio cadrebbero con il programma, senza
        // che nessuno lo dica.
        var clienti = _wait?.Count ?? 0;

        if (clienti > 0)
        {
            if (!IsVisible) RestoreWindow(null);

            var riserva = _wait!.Options.FallbackNumber.Trim();
            var esito = riserva.Length > 0
                ? $"passano al numero {riserva}"
                : clienti == 1 ? "la sua chiamata si chiude" : "le loro chiamate si chiudono";

            var answer = MessageBox.Show(
                this,
                $"{char.ToUpperInvariant(ColleagueWaitTexts.Summary(clienti)[0])}{ColleagueWaitTexts.Summary(clienti)[1..]}.\n\n"
                + $"Uscendo da BlindPhone {esito}.\n\nUscire lo stesso?",
                "Esci da BlindPhone",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (answer != MessageBoxResult.Yes)
            {
                _announcer.Announce(Announcement.CommandResponse(
                    "Uscita annullata: i clienti restano in attesa", DateTimeOffset.Now));
                return;
            }
        }

        _exiting = true;
        _log.LogInformation("Uscita richiesta dall'operatore");

        _announcer.Announce(Announcement.CommandResponse("Chiusura di BlindPhone", DateTimeOffset.Now));

        if (clienti > 0)
        {
            _ = HandOffWaitingAndShutdownAsync();
            return;
        }

        Application.Current.Shutdown();
    }

    /// <summary>Passa i clienti in attesa al numero di riserva, poi chiude.</summary>
    /// <remarks>
    /// Al massimo qualche secondo: un centralino che non risponde non deve tenere aperto
    /// un programma che l'operatore ha deciso di chiudere.
    /// </remarks>
    private async Task HandOffWaitingAndShutdownAsync()
    {
        try
        {
            using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            var passati = await _wait!.HandOffAllAsync(limite.Token).ConfigureAwait(true);
            var riserva = _wait.Options.FallbackNumber.Trim();

            if (riserva.Length > 0 && passati > 0)
            {
                _announcer.Announce(Announcement.CommandResponse(
                    ColleagueWaitTexts.ShutdownHandOff(passati, riserva), DateTimeOffset.Now));

                // Il trasferimento si conclude con la notifica del centralino: un attimo
                // per lasciarla arrivare, prima di chiudere la linea.
                await Task.Delay(TimeSpan.FromSeconds(2), CancellationToken.None).ConfigureAwait(true);
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Passaggio dei clienti in attesa alla chiusura non completato");
        }

        Application.Current.Shutdown();
    }

    /// <summary>
    /// Avvia i servizi di rete, tollerando che non siano configurati.
    /// </summary>
    /// <remarks>
    /// Un errore di configurazione non deve impedire l'avvio: l'operatore deve poter
    /// entrare nelle impostazioni e sistemare, e per farlo l'applicazione deve
    /// essere in esecuzione. Ogni fallimento viene comunque annunciato, perché
    /// nessuno deve credere di essere in servizio quando non lo è.
    /// </remarks>
    private async Task StartServicesAsync()
    {
        // La modalita' simulata va detta subito, con priorita' critica e senza
        // ambiguita': e' l'unico caso in cui l'applicazione funziona perfettamente
        // ma non serve a nulla, e l'operatore non ha modo di accorgersene da solo.
        if (_telephony.IsSimulated)
        {
            _announcer.Announce(Announcement.Critical(
                "Attenzione: account SIP non configurato. Le chiamate sono simulate e nessuna telefonata "
                + "parte davvero. Premi Control virgola per aprire le impostazioni e configurare l'interno.",
                DateTimeOffset.Now,
                EarconKind.RegistrationLost,
                braille: "SIMULATO"));
        }

        try
        {
            await _telephony.StartAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Avvio del motore telefonico non riuscito");
            _announcer.Announce(Announcement.Critical(
                $"Telefono non avviato. {ex.Message}", DateTimeOffset.Now, EarconKind.RegistrationLost));
        }

        // Prima dell'avvio del connettore: gli eventi di presenza arrivano appena il
        // canale si apre, e chi non fosse ancora in ascolto li perderebbe.
        _presence.Start();

        // Registrazione delle chiamate nell'elenco, e pulizia di quelle scadute: la
        // conservazione si applica all'avvio, che e' il momento in cui il posto
        // operatore ha tempo per farlo senza rubarlo a una conversazione.
        _history.Start();

        // Riallineamento della rubrica dal gestionale, se configurato. Parte dopo la
        // presenza e dopo l'elenco chiamate perche' e' la meno urgente delle tre: una
        // rubrica vecchia di un'ora funziona, un posto operatore senza presenza no.
        ((App)Application.Current).Services.GetRequiredService<ContactsSyncService>().Start();

        // Da qui in poi un salvataggio delle impostazioni vale subito: i servizi che
        // aggiorna sono tutti avviati. Prima del centralino, perche' un collegamento
        // fallito all'avvio si corregge proprio cambiando la configurazione.
        ((App)Application.Current).Services.GetRequiredService<LiveSettingsApplier>().Start();

        var conservazione = CallHistoryRetention.ToTimeSpan(
            CallHistoryRetention.Normalize(_settingsService.Current.CallHistoryRetentionDays));

        _ = _history.PurgeAsync(conservazione, DateTimeOffset.Now);

        try
        {
            await _queueProvider.StartAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Collegamento al centralino non riuscito");
            _announcer.Announce(Announcement.High(
                $"Centralino non collegato. {ex.Message}", DateTimeOffset.Now, EarconKind.PbxLinkDegraded));
        }
    }

    /// <summary>
    /// Registra presso Windows tutte le scorciatoie globali del profilo attivo.
    /// </summary>
    /// <returns>Le combinazioni che il sistema non ha concesso.</returns>
    private List<string> RegisterGlobalHotkeys()
    {
        var refused = new List<string>();

        foreach (var binding in _hotkeys.Bindings.Where(b => b.Scope == HotkeyScope.Global))
        {
            var virtualKey = TastiVirtuali.Codice(binding);
            if (virtualKey == 0) continue;

            var conflict = _globalHotkeys.Register(binding, virtualKey);

            if (!conflict.IsClear)
            {
                // Va detto, non nascosto: una scorciatoia globale che non funziona
                // senza spiegazione porta l'operatore a credere che il prodotto sia
                // inaffidabile.
                _log.LogWarning("Scorciatoia globale non registrata: {Message}", conflict.Message);
                refused.Add(binding.SpeechText);
            }
        }

        return refused;
    }

    /// <summary>
    /// Riallinea il posto operatore a una nuova configurazione dei tasti.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Le combinazioni locali seguono da sole: il profilo attivo è un'istanza
    /// condivisa e questa finestra lo interroga a ogni tasto premuto. Le globali no,
    /// perché Windows conosce solo quelle che gli sono state dichiarate: vanno
    /// disdette e registrate di nuovo, altrimenti resterebbero attive le vecchie e le
    /// nuove non funzionerebbero, cioè il caso peggiore per chi sta verificando la
    /// modifica appena fatta.
    /// </para>
    /// <para>
    /// L'esito viene annunciato. Una scorciatoia globale che il sistema rifiuta perché
    /// un altro programma l'ha già registrata è la sola parte della configurazione che
    /// non si può verificare in anticipo, e senza annuncio l'operatore la scoprirebbe
    /// premendo un tasto che non fa niente.
    /// </para>
    /// </remarks>
    private void OnHotkeyProfileChanged(object? sender, HotkeyProfile profile)
        => Dispatcher.Invoke(() =>
        {
            _log.LogInformation(
                "Profilo di scorciatoie cambiato: {Name}, {Count} assegnazioni",
                profile.Name, profile.Bindings.Count);

            _globalHotkeys.UnregisterAll();
            var refused = RegisterGlobalHotkeys();

            // Gli annunci del trasferimento nominano il tasto configurato: senza
            // questo aggiornamento manderebbero a premerne uno non piu' assegnato. In
            // modalita' semplificata nominano Invio, che e' il tasto di quella
            // modalita', qualunque combinazione porti il profilo.
            ApplyTransferKeyName(_settingsService.Current, profile);

            // Stessa cosa per la conferenza, che nomina tre tasti: quello che la apre
            // e la scioglie, e i due che servono a procurarsi la seconda chiamata
            // quando manca.
            _conferenceOptions.ConferenceKeyName = LocalKeyName(profile, HotkeyCommand.Conference, "F7");
            _conferenceOptions.HoldKeyName = LocalKeyName(profile, HotkeyCommand.ToggleHold, "F4");
            _conferenceOptions.DialerKeyName = LocalKeyName(profile, HotkeyCommand.FocusDialer, "F8");

            // E per l'attesa su occupato, che nomina il tasto che riprende il cliente.
            ApplyWaitKeyNames(profile);

            var message = refused.Count == 0
                ? $"Tasti rapidi aggiornati: profilo {profile.Name} attivo"
                : $"Tasti rapidi aggiornati: profilo {profile.Name} attivo. {RefusedGlobalsWarning(refused)}";

            _announcer.Announce(Announcement.CommandResponse(message, DateTimeOffset.Now));
        });

    /// <summary>Avviso pronunciabile per le combinazioni globali che Windows non ha concesso.</summary>
    /// <param name="refused">Combinazioni rifiutate, già in forma pronunciabile.</param>
    private static string RefusedGlobalsWarning(IReadOnlyList<string> refused) => refused.Count == 1
        ? $"Attenzione, la combinazione globale {refused[0]} e' gia' usata da un altro programma "
          + "e non funzionera' fuori da BlindPhone"
        : $"Attenzione, {refused.Count} combinazioni globali sono gia' usate da altri programmi "
          + $"e non funzioneranno fuori da BlindPhone: {string.Join(", ", refused)}";

    /// <summary>Combinazione locale assegnata a un comando, in forma pronunciabile.</summary>
    private static string LocalKeyName(HotkeyProfile profile, HotkeyCommand command, string fallback)
        => profile.Get(command, HotkeyScope.Local)?.SpeechText ?? fallback;

    /// <summary>
    /// Intercetta i messaggi di sistema diretti a questa finestra.
    /// </summary>
    /// <remarks>
    /// Due mittenti, entrambi esterni all'applicazione. Windows, per le scorciatoie
    /// globali registrate presso di lui. E una seconda copia di BlindPhone appena
    /// avviata, che prima di togliersi di mezzo chiede a questa di farsi vedere:
    /// succede quando l'operatore, non trovando la finestra perché è riposta
    /// nell'area di notifica, riapre il collegamento sul desktop.
    /// </remarks>
    private nint WndProcHook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (_globalHotkeys.HandleMessage(msg, wParam))
        {
            handled = true;
            return nint.Zero;
        }

        if (msg == SingleInstanceGuard.ShowWindowMessage)
        {
            handled = true;

            _log.LogInformation("Secondo avvio rilevato: finestra riportata in primo piano");

            // Va detto, altrimenti chi ha appena riaperto il collegamento non capisce
            // perche' non e' successo niente di nuovo: la finestra che torna davanti
            // senza spiegazioni sembra un avvio riuscito, e l'operatore non sa di
            // avere gia' il programma acceso.
            RestoreWindow("BlindPhone era gia' in esecuzione: finestra riportata in primo piano");
        }

        return nint.Zero;
    }

    // -----------------------------------------------------------------------
    // Instradamento dei tasti
    // -----------------------------------------------------------------------

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // ALT+F4 CHIUDE DAVVERO, E NON VIENE DEVIATO NELL'AREA DI NOTIFICA.
        //
        // E' il gesto con cui si chiude qualunque finestra di Windows, e per chi non
        // vede e' l'unico: la X del titolo va cercata con il mouse. Finche' arrivava
        // al gestore di chiusura veniva convertito in un "metti via" esattamente come
        // il clic sulla X, e il risultato era il peggiore dei due possibili — il
        // programma restava acceso e chi l'aveva premuto credeva di averlo chiuso.
        //
        // Da qui passa invece per la stessa via del comando Esci, conferma compresa:
        // con una chiamata in corso viene chiesto prima di farla cadere.
        //
        // Sta davanti a tutto il resto perche' deve funzionare sempre — in modalita'
        // toni, in modalita' semplificata, con la postazione in pausa e con il focus
        // dentro qualunque campo.
        if (IsCloseWindowCombination(e))
        {
            // Senza questa riga Windows chiude comunque per conto suo e la chiusura
            // torna a finire nell'area di notifica, oltre a portarsi via anche il
            // caso in cui la conferma viene annullata.
            e.Handled = true;
            QuitApplication();
            return;
        }

        // ESC con il focus dentro l'elenco dei contatti proposti chiude l'elenco e
        // basta. Se passasse al comando di annullamento svuoterebbe la
        // composizione, e il cursore resterebbe su una riga che non esiste piu':
        // l'operatore non avrebbe modo di sapere dove si trova.
        if (e.Key == Key.Escape && SuggestionsGrid.IsKeyboardFocusWithin)
        {
            e.Handled = true;
            HideSuggestions();
            return;
        }

        // I TONI HANNO LA PRECEDENZA SU TUTTO IL RESTO, MA SOLO IN MODALITA' TONI.
        //
        // E' l'unico punto in cui una cifra puo' significare due cose, e la modalita'
        // decide quale: dentro va in linea, fuori va nel campo di composizione. Il
        // controllo sta prima della risoluzione dei comandi perche' in modalita' toni
        // nemmeno un comando assegnato a una cifra deve rubare il tasto: chi sta
        // rispondendo a un menu automatico ha bisogno che il 4 sia un 4.
        if (_dtmfMode && TryHandleDtmfKey(e)) return;

        // IL TASTIERINO VIENE PRIMA DELLE SCORCIATOIE, e per una ragione sola: in
        // modalita' semplificata "+", "/" e "-" non devono poter essere rubati da un
        // comando che qualcuno ci ha assegnato sopra, ne' finire nel campo di
        // composizione. Sono i tasti su cui si regge l'intera modalita', e devono
        // fare sempre la stessa cosa.
        if (TryHandleSimplifiedKeypad(e)) return;

        var modifiers = TastiModificatori.DaWpf(Keyboard.Modifiers);

        // I TASTI DI SISTEMA ARRIVANO SOTTO FALSO NOME.
        //
        // Quando Windows tratta un tasto come "di sistema" — F10 da solo, e qualunque
        // combinazione con Alt — WPF non lo consegna in e.Key, dove mette il valore
        // segnaposto System, ma in e.SystemKey. Leggendo il solo e.Key si cercava nel
        // profilo un tasto chiamato "System", che non esiste in nessuna mappa: il
        // comando non veniva riconosciuto e il tasto proseguiva verso il gestore
        // predefinito, che per F10 attiva la barra dei menu e porta il cursore sul
        // titolo della finestra.
        //
        // E' il difetto per cui F10 non apriva la rubrica. Riguardava allo stesso modo
        // ogni combinazione con Alt assegnata dal pannello dei tasti rapidi.
        // La normalizzazione serve al tasto Pausa, che con Control premuto arriva sotto
        // il nome Cancel: vedi HotkeyKeyNames.Normalize.
        var keyName = HotkeyKeyNames.Normalize(
            HotkeyKeyNames.ResolveSystemKey(e.Key.ToString(), e.SystemKey.ToString()));

        var command = _hotkeys.Resolve(keyName, modifiers, HotkeyScope.Local);

        // POSTAZIONE IN PAUSA: chi prova a digitare va avvisato, non lasciato a vuoto.
        //
        // Il campo di composizione e' bloccato, quindi le lettere e le cifre non
        // finiscono da nessuna parte. Senza questo ramo il risultato sarebbe una
        // tastiera che non scrive e non dice niente, che per chi non vede lo schermo e'
        // indistinguibile da un guasto: si continuerebbe a digitare un numero intero
        // prima di accorgersi che non e' successo nulla.
        //
        // Sta prima del rientro per comando nullo, cosi' intercetta anche le lettere a
        // cui l'operatore ha assegnato un comando. Tutto il resto — tasti funzione,
        // Esc, le combinazioni con Control o Alt, e ovviamente il tasto che toglie la
        // pausa — continua a funzionare.
        if (_duty.IsPaused && IsTypingKey(keyName, modifiers))
        {
            e.Handled = true;
            AnnouncePausedTyping();
            return;
        }

        if (command is null) return;

        // Il campo di composizione deve poter ricevere le cifre: se il comando e'
        // un tasto singolo senza modificatori e il focus e' nel dialer, si lascia
        // passare solo se non e' un tasto funzione.
        //
        // Il controllo passa da HotkeyKeyNames e non dall'iniziale del nome: anche la
        // lettera F comincia per F, e prima di questa correzione assegnarle un comando
        // le impediva di essere digitata. Con la mappa dei tasti configurabile il caso
        // ha smesso di essere teorico.
        if (modifiers == HotkeyModifiers.None
            && DialerBox.IsKeyboardFocusWithin
            && !HotkeyKeyNames.IsFunctionKey(keyName)
            && e.Key != Key.Escape)
        {
            // Va registrato: e' l'unico caso in cui un tasto riconosciuto NON
            // esegue il comando, e davanti a un "ho premuto e non e' successo
            // niente" e' la prima cosa da escludere.
            _log.LogDebug("Tasto {Key} lasciato al campo di composizione, comando {Command} non eseguito",
                keyName, command.Value);
            return;
        }

        e.Handled = true;
        _ = ExecuteCommandAsync(command.Value, CommandOrigin.Keyboard);
    }

    /// <summary>
    /// Manda in linea il tasto premuto, se è una cifra valida per un menu automatico.
    /// </summary>
    /// <param name="e">Tasto premuto.</param>
    /// <returns><c>true</c> se il tasto è stato consumato dalla modalità toni.</returns>
    /// <remarks>
    /// <para>
    /// Esc esce dalla modalità: è la via d'uscita che si prova per istinto quando si
    /// sospetta di essere nel posto sbagliato, e trovarla funzionante vale più di
    /// qualunque annuncio.
    /// </para>
    /// <para>
    /// I tasti che non sono cifre passano oltre senza essere consumati: in modalità
    /// toni si deve poter continuare a riagganciare, mettere in attesa e chiedere lo
    /// stato, altrimenti l'operatore si troverebbe chiuso dentro un menu automatico
    /// senza comandi.
    /// </para>
    /// </remarks>
    private bool TryHandleDtmfKey(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            LeaveDtmfMode("Modalita' toni disattivata: le cifre tornano nel campo di composizione");
            return true;
        }

        var cifra = DtmfDigitFor(e.Key);
        if (cifra is null) return false;

        e.Handled = true;
        _ = _calls.SendDtmfAsync(cifra.Value);

        return true;
    }

    /// <summary>
    /// Traduce un tasto nella cifra corrispondente, riga superiore e tastierino.
    /// </summary>
    /// <remarks>
    /// Il tastierino numerico va compreso: è quello che un operatore usa per i menu
    /// automatici, perché ha le dita già lì e non deve cercare i numeri sulla riga
    /// superiore. Asterisco e cancelletto sono i due tasti con cui i menu confermano e
    /// annullano, e senza di essi la modalità sarebbe monca.
    /// </remarks>
    private static char? DtmfDigitFor(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 when Keyboard.Modifiers == ModifierKeys.None => (char)('0' + (key - Key.D0)),
        >= Key.NumPad0 and <= Key.NumPad9 => (char)('0' + (key - Key.NumPad0)),
        Key.Multiply => '*',

        // Maiusc 3 su tastiera italiana produce il cancelletto, e il tastierino non ne
        // ha uno: si accetta anche la forma con il modificatore.
        Key.D3 when Keyboard.Modifiers == ModifierKeys.Shift => '#',
        Key.Oem2 or Key.OemQuestion when Keyboard.Modifiers == ModifierKeys.Shift => '#',
        _ => null,
    };

    /// <summary>
    /// Riconosce Alt+F4, la combinazione con cui Windows chiude una finestra.
    /// </summary>
    /// <param name="e">Tasto premuto o rilasciato.</param>
    /// <remarks>
    /// <para>
    /// Arriva sotto falso nome, come ogni combinazione con Alt: WPF mette il
    /// segnaposto <c>System</c> in <c>e.Key</c> e il tasto vero in
    /// <c>e.SystemKey</c>. Leggendo il solo <c>e.Key</c> non si troverebbe mai.
    /// </para>
    /// <para>
    /// Il modificatore si legge da <see cref="Keyboard.Modifiers"/> e non si dà per
    /// scontato: F4 può risultare di sistema anche senza Alt, e chiudere la
    /// postazione per un F4 premuto da solo sarebbe il difetto peggiore di quello
    /// che si sta correggendo.
    /// </para>
    /// </remarks>
    private static bool IsCloseWindowCombination(KeyEventArgs e)
        => e.Key == Key.System
           && e.SystemKey == Key.F4
           && (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;

    /// <summary>
    /// Impedisce che il rilascio di un tasto di sistema assegnato a un comando apra
    /// la modalità menu di Windows.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Non basta gestire la pressione. Per F10 e per le combinazioni con Alt, quello
    /// che fa entrare Windows in modalità menu è il <b>rilascio</b>: il comando viene
    /// eseguito correttamente e subito dopo il cursore salta sul titolo della
    /// finestra, che è il sintomo osservato con F10 assegnato alla rubrica.
    /// </para>
    /// <para>
    /// Si sopprime solo il rilascio dei tasti che risultano assegnati a un comando: un
    /// F10 non assegnato continua a comportarsi come in qualunque altro programma
    /// Windows, e non si toglie all'operatore un comportamento di sistema che potrebbe
    /// aspettarsi.
    /// </para>
    /// </remarks>
    private void OnWindowPreviewKeyUp(object sender, KeyEventArgs e)
    {
        // Alt+F4 non passa dal profilo — non e' assegnabile — quindi il controllo qui
        // sotto non la riconoscerebbe, e il suo rilascio e' esattamente il caso
        // descritto: se la conferma di uscita viene annullata la finestra resta
        // aperta, e senza questa riga il cursore finirebbe sulla barra dei menu.
        if (IsCloseWindowCombination(e))
        {
            e.Handled = true;
            return;
        }

        if (e.Key != Key.System) return;

        var keyName = HotkeyKeyNames.ResolveSystemKey(e.Key.ToString(), e.SystemKey.ToString());
        var modifiers = TastiModificatori.DaWpf(Keyboard.Modifiers);

        if (_hotkeys.Resolve(keyName, modifiers, HotkeyScope.Local) is null) return;

        e.Handled = true;
    }

    /// <summary>
    /// Risponde alla chiamata che squilla per conto di un'altra finestra di BlindPhone.
    /// </summary>
    /// <remarks>
    /// La chiama <see cref="RispostaDaUnAltraFinestra"/> quando il tasto di
    /// <i>Rispondi</i> arriva alla rubrica o alla finestra di un contatto (D14 di
    /// docs/ANALISI-RUBRICA-PERSONALE.md). La postazione viene davanti prima di
    /// rispondere: dopo la risposta il cursore va nel campo di composizione, ed e' da
    /// li' che F3 chiude e F9 trasferisce.
    /// </remarks>
    internal void RispondiDaUnAltraFinestra()
    {
        _log.LogInformation("Rispondi premuto in un'altra finestra: la postazione viene davanti e risponde");
        RestoreWindow(null);
        _ = ExecuteCommandAsync(HotkeyCommand.Answer, CommandOrigin.Keyboard);
    }

    private void OnGlobalHotkeyPressed(object? sender, HotkeyCommand command)
        => Dispatcher.Invoke(() =>
        {
            _log.LogInformation("Scorciatoia globale {Command}", command);
            _ = ExecuteCommandAsync(command, CommandOrigin.GlobalHotkey);
        });

    /// <summary>
    /// Esegue un comando dell'operatore.
    /// </summary>
    /// <param name="command">Comando da eseguire.</param>
    /// <param name="origin">
    /// Da dove è arrivato. Va dichiarato da ogni chiamante, senza un valore predefinito:
    /// un'origine sbagliata non si vede da nessuna parte, e le statistiche direbbero che
    /// un pulsante si usa da tastiera.
    /// </param>
    /// <remarks>
    /// Ogni ramo produce un effetto <b>e</b> un riscontro: non esiste comando muto.
    /// Un comando che non risponde è indistinguibile da un comando che non ha
    /// funzionato, e porta l'operatore a premere di nuovo, spesso peggiorando la
    /// situazione.
    /// </remarks>
    private async Task ExecuteCommandAsync(HotkeyCommand command, CommandOrigin origin)
    {
        // Quale comando e da dove, e nient'altro: niente ora, niente numero di volte.
        // Muto finche' le statistiche non sono accese.
        _telemetry?.RecordCommand(command, origin);

        // UNA RIGA PER OGNI COMANDO, con lo stato al momento in cui arriva.
        //
        // Risponde alla domanda che davanti a una segnalazione non aveva risposta:
        // il tasto e' arrivato? E se e' arrivato, su quale stato ha agito? Senza,
        // "ESC non funziona" e "ESC funziona ma non c'era niente da annullare" sono
        // indistinguibili, e si finisce a correggere per ipotesi.
        _log.LogInformation(
            "Comando {Command}. Trasferimento {Phase}, attiva {Active}, entrante {Ringing}, "
            + "uscente {Outgoing}, in trasferimento {Transferring}, in attesa {Held}",
            command,
            _transfer.Phase,
            _calls.ActiveCall?.Id ?? "-",
            _calls.RingingCall?.Id ?? "-",
            _calls.OutgoingCall?.Id ?? "-",
            _calls.TransferringCall?.Id ?? "-",
            _calls.HeldCalls.Count);

        try
        {
            switch (command)
            {
                // Rispondere e chiudere sono i due momenti in cui l'operatore si
                // prepara a digitare: dopo la risposta per annunciare la chiamata a un
                // interno, dopo la chiusura per la telefonata seguente. Il cursore ci
                // va da solo, con l'eventuale residuo gia' selezionato.
                case HotkeyCommand.Answer:
                    await _calls.AnswerAsync().ConfigureAwait(true);
                    PrepareDialerForNextDestination();
                    break;

                case HotkeyCommand.HangUp:
                    await HandleHangUpKeyAsync().ConfigureAwait(true);
                    PrepareDialerForNextDestination();
                    break;

                case HotkeyCommand.ToggleHold:
                    await _calls.ToggleHoldAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.Swap:
                    await HandleSwapKeyAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.Conference:
                    await _calls.ToggleConferenceAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.Transfer:
                    await HandleTransferKeyAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.Cancel:
                    await HandleCancelAsync().ConfigureAwait(true);
                    break;

                // INCLUSIONE SU INTERNO OCCUPATO.
                //
                // L'orchestratore rifiuta da se' quando le condizioni non ci sono, e
                // lo dice: qui non si duplica il controllo, perche' due risposte
                // diverse alla stessa domanda sono il modo in cui un pulsante finisce
                // per esistere e non funzionare.
                case HotkeyCommand.BargeIn:
                    await _transfer.BargeInAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.ToggleMute:
                    _telephony.SetMuted(!_telephony.IsMuted);
                    _announcer.Announce(Announcement.CommandResponse(
                        _telephony.IsMuted ? "Microfono silenziato" : "Microfono attivo",
                        DateTimeOffset.Now));
                    break;

                case HotkeyCommand.FocusDialer:
                    DialerBox.Focus();
                    DialerBox.SelectAll();
                    _announcer.Announce(Announcement.CommandResponse("Campo di composizione", DateTimeOffset.Now));
                    break;

                case HotkeyCommand.FocusColleagues:
                    FocusColleaguesList();
                    break;

                case HotkeyCommand.FocusWaitingCustomers:
                    FocusWaitingCustomersList();
                    break;

                case HotkeyCommand.FocusQueue:
                    FocusQueueList();
                    break;

                case HotkeyCommand.FocusActiveCall:
                    AnnounceActiveCall();
                    break;

                // Il tasto lo prende PassaggioFraLeFinestre in ogni finestra, prima che
                // arrivi qui. Questo ramo serve a una combinazione globale, se
                // l'operatore gliene assegna una, e ai tasti senza modificatori, che il
                // gestore comune lascia alle finestre per non toglierli ai campi di testo.
                case HotkeyCommand.NextWindow:
                case HotkeyCommand.PreviousWindow:
                    if (PassaggioFraLeFinestre.Corrente is { } passaggio)
                    {
                        passaggio.PassaDallaFinestraAttiva(command);
                        break;
                    }

                    goto default;

                case HotkeyCommand.AnnounceQueueCount:
                    HandleQueueCountKey();
                    break;

                case HotkeyCommand.AnnounceQueueList:
                    _queue.AnnounceWaitingList();
                    break;

                case HotkeyCommand.AnnounceStatusSummary:
                    AnnounceStatusSummary();
                    break;

                case HotkeyCommand.AnnounceCallDuration:
                    AnnounceCallDuration();
                    break;

                case HotkeyCommand.AnnounceLineQuality:
                    AnnounceLineQuality();
                    break;

                case HotkeyCommand.CopyCallerNumber:
                    CopyCallerNumber();
                    break;

                case HotkeyCommand.AnnounceAgentState:
                    _queue.AnnounceAgentState();
                    break;

                case HotkeyCommand.AnnounceExtensionState:
                    await AnnounceExtensionStateAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.RepeatLastAnnouncement:
                    _announcer.RepeatLast();
                    break;

                case HotkeyCommand.SilenceSpeech:
                    _announcer.Silence();
                    break;

                case HotkeyCommand.RedialLast:
                    await RedialAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.ToggleCallForwarding:
                    await ToggleCallForwardingAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.CallVoicemail:
                    await CallVoicemailAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.JoinMeeting:
                    await JoinMeetingAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.ToggleDtmfMode:
                    ToggleDtmfMode();
                    break;

                case HotkeyCommand.SendDialerAsDtmf:
                    await SendDialerAsDtmfAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.ToggleAgentLogin:
                    await ToggleAgentLoginAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.ToggleAgentPause:
                    await ToggleAgentPauseAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.ToggleServicePause:
                    await ToggleServicePauseAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.ToggleCallRecording:
                    await _recording
                        .ToggleAsync(LocalKeyName(_hotkeys, HotkeyCommand.ToggleCallRecording, "Alt R"))
                        .ConfigureAwait(true);
                    break;

                case HotkeyCommand.PickSelectedQueueCall:
                    await PickSelectedQueueCallAsync().ConfigureAwait(true);
                    break;

                case HotkeyCommand.AnnounceHotkeyList:
                    AnnounceHotkeyList();
                    break;

                case HotkeyCommand.OpenSettings:
                    OpenSettings();
                    break;

                case HotkeyCommand.OpenContacts:
                    OpenContacts();
                    break;

                case HotkeyCommand.AddPersonalContact:
                    AddPersonalContact();
                    break;

                case HotkeyCommand.OpenCallHistory:
                    OpenCallHistory();
                    break;

                case HotkeyCommand.OpenMessages:
                    OpenMessages();
                    break;

                case HotkeyCommand.OpenHelp:
                    OpenHelp();
                    break;

                case HotkeyCommand.OpenDiagnostics:
                    OpenSettings(diagnostics: true);
                    break;

                case HotkeyCommand.SendSupportPackage:
                    OpenSupportReport();
                    break;

                case HotkeyCommand.OpenSipAccounts:
                    OpenSipAccounts();
                    break;

                case HotkeyCommand.ShowWindow:
                    RestoreWindow(IsVisible ? "Finestra di BlindPhone in primo piano" : "BlindPhone riaperto");
                    break;

                case HotkeyCommand.QuitApplication:
                    QuitApplication();
                    break;

                default:
                    _announcer.Announce(Announcement.CommandResponse(
                        "Funzione non ancora disponibile", DateTimeOffset.Now));
                    _announcer.PlayEarcon(EarconKind.CommandRejected);
                    break;
            }
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Esecuzione del comando {Command} non riuscita", command);
            _announcer.Announce(Announcement.CommandResponse(
                "Il comando non e' riuscito", DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
        }
        finally
        {
            // Qualunque comando puo' aver cambiato quello che si puo' fare adesso:
            // silenziare il microfono, entrare in modalita' toni, avviare una
            // registrazione. Riallineare qui la barra evita di doversi ricordare di
            // farlo in ciascuno dei trenta rami dello switch — cioe' evita l'unico
            // modo in cui la barra puo' mentire.
            UpdateCommandBar();
        }
    }

    // -----------------------------------------------------------------------
    // Le due barre dei comandi, per chi usa il mouse
    // -----------------------------------------------------------------------

    /// <summary>Firma dei pulsanti della barra della postazione, per non ricostruirla a vuoto.</summary>
    private string _stationBarSignature = string.Empty;

    /// <summary>Firma dei pulsanti della barra della chiamata, per non ricostruirla a vuoto.</summary>
    private string _callBarSignature = string.Empty;

    /// <summary>
    /// Trattiene il clic su Riaggancia o Rifiuta appena comparsi al posto di un altro
    /// pulsante: vedi <see cref="CommandBarSwapGuard"/>.
    /// </summary>
    private readonly CommandBarSwapGuard _callBarSwapGuard = new();

    /// <summary>Se scrivere la scorciatoia sui pulsanti: vedi <see cref="AccessibilitySettings.ShowHotkeysOnButtons"/>.</summary>
    private bool _showHotkeysOnButtons;

    /// <summary>
    /// Rifà le due barre dei pulsanti se le azioni disponibili sono cambiate.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Le barre sono due, e l'elenco è uno.</b> <see cref="CallActionCatalog"/>
    /// decide quali pulsanti esistono, nell'ordine di sempre; qui si dividono secondo la
    /// famiglia. Le finestre della postazione — rubrica, elenco delle chiamate,
    /// impostazioni, account, aggiornamento — vanno nella barra in alto, accanto
    /// all'orologio del turno; tutto il resto nella barra della chiamata. Prima stavano
    /// in coda alla stessa fila, e quattro pulsanti che non cambiano mai si spostavano a
    /// ogni squillo insieme a quelli che cambiano.
    /// </para>
    /// <para>
    /// <b>Ciascuna si ricostruisce solo quando cambia davvero qualcosa, e da sola.</b>
    /// Questo metodo viene richiamato dopo ogni comando, a ogni transizione di chiamata e
    /// a ogni tasto battuto nel campo di composizione: ricostruire ogni volta toglierebbe
    /// il focus dal pulsante su cui si trova l'operatore e farebbe rileggere la barra
    /// alla tecnologia assistiva a ogni cifra digitata. Con due firme separate, una
    /// chiamata che arriva non tocca la barra della postazione, e un aggiornamento
    /// trovato non tocca quella della chiamata.
    /// </para>
    /// </remarks>
    private void UpdateCommandBar()
    {
        var contesto = CurrentActionContext();

        // Le spie della cuffia si aggiornano qui, prima del confronto con la firma che
        // fa uscire presto: la barra puo' restare uguale mentre la cuffia deve cambiare,
        // come quando si silenzia il microfono durante una consultazione.
        _headset?.Reflect(contesto);

        var azioni = CallActionCatalog.Available(contesto);

        RebuildBar(
            StationCommandBar,
            [.. azioni.Where(a => a.Group == CallActionGroup.Station)],
            ref _stationBarSignature);

        RebuildBar(
            CallCommandBar,
            [.. azioni.Where(a => a.Group != CallActionGroup.Station)],
            ref _callBarSignature);

        // La fascia legge lo stesso stato della barra: si riallinea qui per la stessa
        // ragione per cui si riallinea la barra, cioe' per non doversi ricordare di
        // farlo in ciascuno dei rami che cambiano qualcosa.
        UpdateStatusBand(DateTimeOffset.Now);
    }

    /// <summary>
    /// Ricostruisce una barra, se i suoi pulsanti sono cambiati.
    /// </summary>
    /// <param name="bar">La barra.</param>
    /// <param name="azioni">I pulsanti che le spettano, nell'ordine del catalogo.</param>
    /// <param name="firma">Firma dei pulsanti mostrati adesso, aggiornata qui.</param>
    private void RebuildBar(
        System.Windows.Controls.ItemsControl bar,
        IReadOnlyList<CallActionButton> azioni,
        ref string firma)
    {
        // Nella firma entra anche l'acceso e spento: «Registra» disponibile e
        // «Registra» spento sono lo stesso pulsante ma non lo stesso pulsante, e senza
        // questo la barra resterebbe ferma mentre la chiamata va in attesa. Entra anche
        // l'etichetta, per la stessa ragione: «Messaggi (2)» e «Messaggi» sono la stessa
        // azione, e il conteggio dei messaggi da leggere deve comparire appena cambia.
        var signature = string.Join('|', azioni.Select(a => $"{a.Action}:{a.IsEnabled}:{a.Label}"));
        if (signature == firma) return;

        firma = signature;

        // Solo la barra della chiamata ha pulsanti che chiudono, e solo li' un pulsante
        // prende il posto di un altro mentre l'operatore ci sta cliccando sopra.
        if (ReferenceEquals(bar, CallCommandBar)) _callBarSwapGuard.Shown(azioni, DateTimeOffset.Now);

        // Se il cursore era su un pulsante, i pulsanti che sta per sostituire se lo
        // porterebbero via: il focus tornerebbe alla finestra, e chi si muove a
        // tastiera dovrebbe ricominciare il giro di tabulazione da capo proprio nel
        // momento in cui la situazione e' cambiata.
        var focusEraNellaBarra = bar.IsKeyboardFocusWithin;

        bar.Items.Clear();

        // Nella barra della chiamata il tasto scritto va sotto il nome, in quella della
        // postazione accanto: e' la disposizione dell'illustrazione del sito, dove i
        // pulsanti della chiamata sono blocchi grandi e quelli della postazione una
        // riga bassa che non deve crescere in altezza.
        var tastoSotto = ReferenceEquals(bar, CallCommandBar);

        CallActionGroup? gruppoPrecedente = null;

        foreach (var azione in azioni)
        {
            // Un filo verticale fra una famiglia e l'altra: nella barra della chiamata
            // separa i comandi sulla chiamata dagli interruttori della conversazione.
            // Senza, otto pulsanti in fila sono un muro in cui si cerca a occhio invece
            // di andare a colpo sicuro.
            if (gruppoPrecedente is { } precedente && precedente != azione.Group)
            {
                bar.Items.Add(CreateGroupSeparator());
            }

            gruppoPrecedente = azione.Group;
            bar.Items.Add(CreateCommandButton(azione, tastoSotto));
        }

        if (!focusEraNellaBarra) return;

        // I contenitori esistono solo dopo il passaggio di disposizione: chiedere il
        // focus adesso non troverebbe nulla da mettere a fuoco.
        Dispatcher.BeginInvoke(
            DispatcherPriority.Input,
            () =>
            {
                // Il primo elemento e' sempre un pulsante, ma i separatori stanno
                // nella stessa raccolta: si cerca il primo che si possa mettere a
                // fuoco invece di dare per scontata la posizione.
                foreach (var elemento in bar.Items)
                {
                    if (elemento is not System.Windows.Controls.Button { IsEnabled: true } primo) continue;

                    primo.Focus();
                    return;
                }
            });
    }

    /// <summary>Costruisce un pulsante della barra.</summary>
    /// <param name="descriptor">Azione, pittogramma, etichetta e descrizione.</param>
    /// <remarks>
    /// <para>
    /// <b>Sul pulsante c'è il nome della funzione, nel fumetto tutto il resto.</b> Il
    /// tasto rapido scritto accanto all'etichetta raddoppiava la larghezza di ogni
    /// pulsante — «Interrompi registrazione (Alt R)» — e in una barra da dodici voci
    /// quella lunghezza si paga tutta insieme. Nel fumetto ci sta comodo, insieme
    /// alla frase che dice cosa succede premendo.
    /// </para>
    /// <para>
    /// <b>A meno che l'operatore non lo chieda</b>, in Impostazioni, scheda
    /// Accessibilità. Allora il tasto compare in forma corta — «F3», «Ctrl+M» — in
    /// piccolo e attenuato, come nell'illustrazione del sito: sotto il nome nella barra
    /// della chiamata, accanto nella barra della postazione.
    /// </para>
    /// <para>
    /// Il nome accessibile resta la sola etichetta, senza pittogramma: gli screen
    /// reader leggono i pittogrammi per nome — «telefono nero», «tazza calda» — e
    /// davanti a ogni comando sarebbe rumore. Quello che serve sapere sta nel testo di
    /// aiuto, che è dove la tecnologia assistiva lo cerca.
    /// </para>
    /// <para>
    /// <b>Riaggancia è rosso</b>, con lo stile DangerButton: vedi la spiegazione in
    /// MainWindow.xaml.
    /// </para>
    /// </remarks>
    /// <param name="hotkeyBelow">Se il tasto, quando si scrive, va sotto il nome.</param>
    private System.Windows.Controls.Button CreateCommandButton(CallActionButton descriptor, bool hotkeyBelow = false)
    {
        var tasto = HotkeyTextFor(descriptor.Action);
        var spiegazione = tasto is null
            ? descriptor.Description
            : $"{descriptor.Description}.\nScorciatoia: {tasto}";

        var pieno = descriptor.Action == CallAction.HangUp;

        var button = new System.Windows.Controls.Button
        {
            Content = BuildCommandContent(descriptor, VisibleHotkeyFor(descriptor.Action), hotkeyBelow, pieno),
            Style = (Style)FindResource(pieno ? "DangerButton" : "CommandButton"),
            Tag = descriptor.Action,
            IsEnabled = descriptor.IsEnabled,
            ToolTip = spiegazione,
        };

        AutomationProperties.SetName(button, descriptor.Label);
        AutomationProperties.SetHelpText(
            button,
            tasto is null
                ? descriptor.Description
                : $"{descriptor.Description}. Scorciatoia da tastiera: {tasto}");

        button.Click += OnCommandButtonClick;
        return button;
    }

    /// <summary>
    /// Compone pittogramma, etichetta ed eventuale tasto di un pulsante della barra.
    /// </summary>
    /// <param name="descriptor">Azione, pittogramma ed etichetta.</param>
    /// <param name="hotkey">
    /// Scorciatoia da scrivere sul pulsante, in forma corta; <c>null</c> per non
    /// scriverla.
    /// </param>
    /// <param name="hotkeyBelow">
    /// Se la scorciatoia va sotto il nome invece che accanto.
    /// </param>
    /// <param name="hotkeyFollowsButton">
    /// Se la scorciatoia prende il colore del testo del pulsante invece di quello
    /// attenuato: serve sui pulsanti pieni, dove il grigio sul rosso non si leggerebbe.
    /// </param>
    /// <remarks>
    /// <para>
    /// <b>Due caselle di testo e non una stringa sola</b>, perché il pittogramma e la
    /// parola vogliono famiglie di caratteri diverse: il glifo vive in Segoe Fluent
    /// Icons e la parola nel carattere di sistema. Concatenandoli in un'unica stringa
    /// il glifo finirebbe reso dal carattere del testo, che non lo conosce, e al suo
    /// posto comparirebbe un rettangolo vuoto.
    /// </para>
    /// <para>
    /// <b>Il pittogramma è decorativo e va dichiarato tale.</b> Il nome accessibile
    /// vuoto lo rende muto per lo screen reader: senza, il lettore annuncerebbe un
    /// carattere sconosciuto davanti a ogni comando. Il nome accessibile del pulsante
    /// resta la sola etichetta, come prima.
    /// </para>
    /// <para>
    /// La famiglia porta due nomi: il secondo è il font di icone di Windows 10, che
    /// serve se la postazione non è ancora stata aggiornata a Windows 11 — i punti di
    /// codice usati qui esistono in entrambi.
    /// </para>
    /// </remarks>
    private static object BuildCommandContent(
        CallActionButton descriptor,
        string? hotkey = null,
        bool hotkeyBelow = false,
        bool hotkeyFollowsButton = false)
    {
        var (parola, conteggio) = SplitCounter(descriptor);

        if (string.IsNullOrEmpty(descriptor.Icon) && hotkey is null && conteggio is null) return descriptor.Label;

        var riga = new System.Windows.Controls.StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        if (!string.IsNullOrEmpty(descriptor.Icon))
        {
            var glifo = new System.Windows.Controls.TextBlock
            {
                Text = descriptor.Icon,
                FontFamily = IconFont,
                FontSize = 15,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };

            AutomationProperties.SetName(glifo, string.Empty);
            FollowButtonForeground(glifo);
            riga.Children.Add(glifo);
        }

        var etichetta = new System.Windows.Controls.TextBlock
        {
            Text = parola,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // IL COLORE SI PRENDE DAL PULSANTE, non dallo stile comune delle caselle di
        // testo. Quello stile assegna il colore del tema, che qui vincerebbe
        // sull'ereditarieta': su un pulsante colorato il testo diventerebbe
        // illeggibile, e su un pulsante disattivato resterebbe acceso mentre il
        // contorno sbiadisce — cioe' il contrario di quello che deve dire.
        FollowButtonForeground(etichetta);
        riga.Children.Add(etichetta);

        if (conteggio is not null) riga.Children.Add(BuildCounterBadge(conteggio));

        if (hotkey is null) return riga;

        var tasto = BuildHotkeyText(hotkey, hotkeyFollowsButton);

        if (!hotkeyBelow)
        {
            tasto.Margin = new Thickness(8, 0, 0, 0);
            riga.Children.Add(tasto);
            return riga;
        }

        tasto.HorizontalAlignment = HorizontalAlignment.Center;
        tasto.Margin = new Thickness(0, 1, 0, 0);

        var colonna = new System.Windows.Controls.StackPanel();
        colonna.Children.Add(riga);
        colonna.Children.Add(tasto);
        return colonna;
    }

    /// <summary>
    /// La scorciatoia scritta sul pulsante, in piccolo, accanto o sotto il nome.
    /// </summary>
    /// <param name="hotkey">La scorciatoia in forma corta, per esempio «Ctrl+M».</param>
    /// <param name="followsButton">Se prende il colore del testo del pulsante.</param>
    /// <remarks>
    /// <para>
    /// <b>Attenuata, senza riquadro</b>, come nell'illustrazione del sito. Il contrasto
    /// resta sopra il 7 a 1 perche' le facce dei pulsanti sono state scelte per questo:
    /// 7,5 e 7,1 a 1 nel chiaro e nello scuro, da fermo e sotto il mouse. Nel tema di
    /// sistema il testo attenuato e' il testo delle finestre di Windows.
    /// </para>
    /// <para>
    /// <b>Sui pulsanti pieni segue il testo del pulsante</b>: il grigio sul rosso di
    /// Riaggancia starebbe sotto il 3 a 1. Il peso resta normale anche li', perche' la
    /// differenza fra il nome e il tasto la dica la forma e non solo la grandezza.
    /// </para>
    /// <para>
    /// <b>È muta per lo screen reader</b>, come il pittogramma. La scorciatoia la dice
    /// già il testo di aiuto del pulsante: letta anche qui, ogni comando la ripeterebbe
    /// due volte.
    /// </para>
    /// </remarks>
    private static System.Windows.Controls.TextBlock BuildHotkeyText(string hotkey, bool followsButton)
    {
        var testo = new System.Windows.Controls.TextBlock
        {
            Text = hotkey,
            FontWeight = FontWeights.Normal,
            TextWrapping = TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center,
        };

        testo.SetResourceReference(System.Windows.Controls.TextBlock.FontSizeProperty, "FontCaption");

        if (followsButton) FollowButtonForeground(testo);
        else testo.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "MutedTextBrush");

        AutomationProperties.SetName(testo, string.Empty);
        return testo;
    }

    /// <summary>
    /// Separa il conteggio dall'etichetta dei messaggi: «Messaggi (2)» diventa «Messaggi» e «2».
    /// </summary>
    /// <remarks>
    /// <para>
    /// Sul sito il numero dei messaggi da leggere sta in un pallino blu accanto alla
    /// parola. Il catalogo dei comandi scrive invece «Messaggi (2)», ed e' giusto che
    /// resti cosi': e' il nome accessibile del pulsante, e «Messaggi, 2» detto dallo
    /// screen reader non vuol dire niente. Qui si cambia soltanto il disegno.
    /// </para>
    /// <para>
    /// Vale per il solo pulsante dei messaggi: un'altra etichetta che finisse per caso
    /// con un numero fra parentesi deve restare com'e'.
    /// </para>
    /// </remarks>
    private static (string Label, string? Count) SplitCounter(CallActionButton descriptor)
    {
        if (descriptor.Action != CallAction.OpenMessages) return (descriptor.Label, null);

        var trovato = EtichettaConConteggio.Match(descriptor.Label);
        return trovato.Success
            ? (trovato.Groups["parola"].Value, trovato.Groups["numero"].Value)
            : (descriptor.Label, null);
    }

    private static readonly System.Text.RegularExpressions.Regex EtichettaConConteggio =
        new(@"^(?<parola>.+) \((?<numero>\d+)\)$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// Il pallino con il numero dei messaggi da leggere.
    /// </summary>
    /// <remarks>
    /// I colori sono quelli della selezione, bianco su blu, 8,8 a 1 nel chiaro e 7,7
    /// nello scuro; nel tema di sistema la coppia evidenziata di Windows. Muto per lo
    /// screen reader: il numero e' gia' nel nome accessibile del pulsante.
    /// </remarks>
    private static System.Windows.Controls.Border BuildCounterBadge(string count)
    {
        var testo = new System.Windows.Controls.TextBlock
        {
            Text = count,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.NoWrap,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        testo.SetResourceReference(System.Windows.Controls.TextBlock.FontSizeProperty, "FontCaption");
        testo.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, "SelectionTextBrush");
        AutomationProperties.SetName(testo, string.Empty);

        var pallino = new System.Windows.Controls.Border
        {
            Child = testo,
            MinWidth = 22,
            Padding = new Thickness(6, 0, 6, 1),
            Margin = new Thickness(8, 0, 0, 0),
            CornerRadius = new CornerRadius(11),
            VerticalAlignment = VerticalAlignment.Center,
        };

        pallino.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "SelectionBrush");
        return pallino;
    }

    /// <summary>Lega il colore di una casella di testo a quello del pulsante che la contiene.</summary>
    private static void FollowButtonForeground(System.Windows.Controls.TextBlock text)
        => text.SetBinding(
            System.Windows.Controls.TextBlock.ForegroundProperty,
            new System.Windows.Data.Binding(nameof(System.Windows.Controls.Control.Foreground))
            {
                RelativeSource = new System.Windows.Data.RelativeSource(
                    System.Windows.Data.RelativeSourceMode.FindAncestor,
                    typeof(System.Windows.Controls.Button),
                    1),
            });

    /// <summary>Famiglia dei pittogrammi, con il ripiego per Windows 10.</summary>
    private static readonly System.Windows.Media.FontFamily IconFont =
        new("Segoe Fluent Icons, Segoe MDL2 Assets");

    /// <summary>
    /// Filo verticale che separa due famiglie di pulsanti.
    /// </summary>
    /// <remarks>
    /// Decorazione e basta: non è raggiungibile, non ha nome accessibile e non compare
    /// nel giro di tabulazione. Chi non vede non perde nulla — per lui il
    /// raggruppamento non esiste — e chi guarda trova i comandi divisi per famiglia
    /// invece che in un elenco unico.
    /// </remarks>
    private static System.Windows.Controls.Border CreateGroupSeparator() => new()
    {
        Width = 1,
        Height = 24,
        Margin = new Thickness(4, 0, 12, 8),
        VerticalAlignment = VerticalAlignment.Center,
        Background = System.Windows.SystemColors.ControlDarkBrush,
        Opacity = 0.6,
        Focusable = false,
        IsHitTestVisible = false,
    };

    /// <summary>Scorciatoia da tastiera dell'azione, come la legge l'operatore.</summary>
    private string? HotkeyTextFor(CallAction action)
    {
        var command = HotkeyFor(action);
        return command is null ? null : _hotkeys.Get(command.Value, HotkeyScope.Local)?.SpeechText;
    }

    /// <summary>
    /// Scorciatoia da scrivere sul pulsante, in forma corta, se l'operatore lo ha chiesto.
    /// </summary>
    /// <remarks>
    /// La forma corta — «Ctrl+M» e non «Control M» — è quella dei menu di Windows: sul
    /// pulsante si legge con gli occhi, e la forma pronunciabile resta nel testo di
    /// aiuto, dove la cerca lo screen reader.
    /// </remarks>
    private string? VisibleHotkeyFor(CallAction action)
    {
        if (!_showHotkeysOnButtons) return null;

        var command = HotkeyFor(action);
        return command is null ? null : _hotkeys.Get(command.Value, HotkeyScope.Local)?.DisplayText;
    }

    /// <summary>
    /// Comando di tastiera corrispondente a un'azione della barra, se ne ha uno.
    /// </summary>
    /// <remarks>
    /// Le tre voci del trasferimento condividono un tasto solo, che cambia significato
    /// con la fase: sul pulsante si scrive quello, perché è il tasto che in quel
    /// momento fa la stessa cosa. Il trasferimento cieco fa eccezione — da tastiera lo
    /// si manda con Invio dal campo di composizione — e per questo non dichiara
    /// scorciatoia: scrivere il tasto del trasferimento su un pulsante che trasferisce
    /// alla cieca insegnerebbe una cosa falsa.
    /// </remarks>
    private static HotkeyCommand? HotkeyFor(CallAction action) => action switch
    {
        CallAction.FocusDialer => HotkeyCommand.FocusDialer,
        CallAction.Answer => HotkeyCommand.Answer,
        CallAction.Reject or CallAction.HangUp => HotkeyCommand.HangUp,
        CallAction.Hold or CallAction.Resume => HotkeyCommand.ToggleHold,
        CallAction.Swap => HotkeyCommand.Swap,
        CallAction.ConferenceStart or CallAction.ConferenceEnd => HotkeyCommand.Conference,
        CallAction.TransferStart or CallAction.TransferAttended or CallAction.TransferComplete
            => HotkeyCommand.Transfer,
        CallAction.TransferCancel => HotkeyCommand.Cancel,
        CallAction.BargeIn => HotkeyCommand.BargeIn,
        CallAction.RecordStart or CallAction.RecordStop => HotkeyCommand.ToggleCallRecording,
        CallAction.DtmfOn or CallAction.DtmfOff => HotkeyCommand.ToggleDtmfMode,
        CallAction.MuteOn or CallAction.MuteOff => HotkeyCommand.ToggleMute,
        CallAction.ServicePauseOn or CallAction.ServicePauseOff => HotkeyCommand.ToggleServicePause,
        CallAction.OpenContacts => HotkeyCommand.OpenContacts,
        CallAction.OpenCallHistory => HotkeyCommand.OpenCallHistory,
        CallAction.OpenMessages => HotkeyCommand.OpenMessages,
        CallAction.OpenSettings => HotkeyCommand.OpenSettings,
        CallAction.OpenSipAccounts => HotkeyCommand.OpenSipAccounts,
        _ => null,
    };

    private async void OnCommandButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: CallAction action }) return;

        var adesso = DateTimeOffset.Now;

        if (_callBarSwapGuard.Intercept(action, adesso) is { } trattenuto)
        {
            // Va registrato con il tempo: davanti a "la chiamata si chiude da sola" e'
            // la riga che dice se l'operatore ha cliccato sul pulsante appena cambiato.
            _log.LogInformation(
                "Clic su {Action} trattenuto: il pulsante era comparso {Millisecondi} ms prima al posto di {Sostituito}",
                action, (int)trattenuto.SinceArrival.TotalMilliseconds, trattenuto.ReplacedLabel);

            _announcer.Announce(Announcement.CommandResponse(
                AnnouncementTexts.SwappedButtonHeld(trattenuto.Label, trattenuto.ReplacedLabel), adesso));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        _log.LogInformation("Comando dal pulsante {Action}", action);
        await ExecuteCallActionAsync(action).ConfigureAwait(true);
    }

    /// <summary>
    /// Esegue l'azione di un pulsante.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Quasi tutte passano per <see cref="ExecuteCommandAsync"/>, cioè per lo stesso
    /// percorso della tastiera: stesso effetto, stesso annuncio, stessa riga di
    /// registro, e nessun secondo comportamento da tenere allineato al primo.
    /// </para>
    /// <para>
    /// Fanno eccezione le due modalità di trasferimento, che sulla tastiera si
    /// distinguono per la doppia pressione e sul pulsante non possono: vedi
    /// <see cref="TransferOrchestrator.AttendedTransferNowAsync"/>.
    /// </para>
    /// </remarks>
    private async Task ExecuteCallActionAsync(CallAction action)
    {
        switch (action)
        {
            // I due trasferimenti dai pulsanti non passano dal comando, ma sono il
            // comando: per le statistiche sono il trasferimento, dato con un pulsante.
            case CallAction.TransferBlind:
                _telemetry?.RecordCommand(HotkeyCommand.Transfer, CommandOrigin.Button);
                await TransferFromButtonAsync(blind: true).ConfigureAwait(true);
                break;

            case CallAction.TransferAttended:
                _telemetry?.RecordCommand(HotkeyCommand.Transfer, CommandOrigin.Button);
                await TransferFromButtonAsync(blind: false).ConfigureAwait(true);
                break;

            case CallAction.OpenUpdate:
                ShowUpdateWindow();
                break;

            default:
                if (HotkeyFor(action) is { } command)
                {
                    await ExecuteCommandAsync(command, CommandOrigin.Button).ConfigureAwait(true);
                }

                break;
        }

        UpdateCommandBar();
    }

    /// <summary>Manda il trasferimento nella modalità scelta con il pulsante.</summary>
    /// <param name="blind">
    /// <c>true</c> per mandare il chiamante senza annunciarlo, <c>false</c> per
    /// chiamare prima l'interno.
    /// </param>
    /// <remarks>
    /// La digitazione si dichiara conclusa <b>prima</b> di trasferire, come sul
    /// percorso da tastiera: il campo contiene ancora la destinazione mentre il
    /// trasferimento parte, e con la digitazione ancora aperta la conferma — che su
    /// questo percorso è l'unico riscontro — verrebbe soppressa.
    /// </remarks>
    private async Task TransferFromButtonAsync(bool blind)
    {
        await FlushPendingSuggestionSearchAsync().ConfigureAwait(true);

        var destination = CurrentDestination();
        _context.StopTyping();

        if (blind)
        {
            // Dalla conversazione, accanto a «Trasferisci», il pulsante apre anche la
            // procedura; dentro la procedura prosegue da quella, come Invio.
            await _transfer.BlindTransferFromConversationAsync(destination).ConfigureAwait(true);
            DialerBox.Clear();
            return;
        }

        await _transfer.AttendedTransferNowAsync(destination).ConfigureAwait(true);
    }

    /// <summary>
    /// Gestisce il tasto del trasferimento, passando la destinazione dal campo di
    /// composizione.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il numero già digitato non viene buttato via.</b> È il punto che rendeva
    /// scomoda la funzione più usata del posto operatore: il chiamante detta il
    /// numero mentre parla, l'operatore lo scrive nel campo in quel momento, e prima
    /// il tasto di trasferimento svuotava il campo. L'unica sequenza praticabile
    /// diventava annotare il numero su un foglio, premere il tasto e ridigitarlo —
    /// con il chiamante già in attesa e nessuno a cui chiedere conferma.
    /// </para>
    /// <para>
    /// Ora se il campo contiene già qualcosa quel valore diventa la destinazione, e
    /// l'annuncio lo rilegge cifra per cifra prima che parta qualunque cosa.
    /// </para>
    /// </remarks>
    private async Task HandleTransferKeyAsync()
    {
        // Vale anche qui: se nel campo c'e' un nome e la ricerca non e' ancora
        // partita, la destinazione sarebbe le lettere digitate.
        await FlushPendingSuggestionSearchAsync().ConfigureAwait(true);

        if (_transfer.Phase == TransferPhase.EnteringDestination)
        {
            var destination = CurrentDestination();
            if (!string.IsNullOrWhiteSpace(destination))
            {
                await _transfer.SetDestinationAsync(destination).ConfigureAwait(true);
            }
        }

        var wasIdle = _transfer.Phase == TransferPhase.Idle;
        var alreadyTyped = wasIdle ? CurrentDestination() : string.Empty;

        // PREMERE IL TASTO DI TRASFERIMENTO SIGNIFICA AVER FINITO DI DIGITARE, E VALE
        // DA QUALUNQUE FASE.
        //
        // Senza dirlo il campo resta pieno, la soppressione degli annunci durante la
        // digitazione continua a valere e si perde "chiamata a 3491234567, in corso",
        // cioe' il solo modo di sapere che l'interno sta squillando.
        //
        // Stava dentro il ramo della fase di inserimento, dove bastava finche' la
        // consultazione partiva dalla seconda pressione. Adesso parte dalla prima,
        // che avviene a trasferimento fermo: li' quel ramo non passa, e l'annuncio
        // sarebbe stato scartato proprio nel caso piu' frequente.
        _context.StopTyping();

        if (!string.IsNullOrWhiteSpace(alreadyTyped))
        {
            await _transfer.HandleTransferKeyAsync(alreadyTyped).ConfigureAwait(true);
        }
        else
        {
            await _transfer.HandleTransferKeyAsync().ConfigureAwait(true);
        }

        if (wasIdle && _transfer.Phase == TransferPhase.EnteringDestination)
        {
            // Il campo si svuota solo se non c'era nulla da conservare. Il focus ci
            // va comunque: sia per digitare la destinazione, sia per correggere
            // quella appena riletta se una cifra e' sbagliata.
            if (string.IsNullOrWhiteSpace(alreadyTyped)) DialerBox.Clear();

            DialerBox.Focus();
            DialerBox.CaretIndex = DialerBox.Text.Length;
        }
    }

    /// <summary>
    /// Gestisce il tasto di riaggancio, che durante la consultazione ha un
    /// significato diverso.
    /// </summary>
    /// <remarks>
    /// Se l'interno a cui si sta annunciando la chiamata non la vuole, riagganciare
    /// significa chiudere la linea con lui e tornare al chiamante — non chiudere una
    /// delle due linee e lasciare l'altra in sospeso. Fuori dalla consultazione il
    /// tasto mantiene il comportamento di sempre.
    /// </remarks>
    private async Task HandleHangUpKeyAsync()
    {
        if (await _transfer.HandleHangUpKeyAsync().ConfigureAwait(true))
        {
            _log.LogInformation("Riaggancio assorbito dal trasferimento: chiusa la linea con l'interno");
            return;
        }

        var closed = await _calls.HangUpAsync().ConfigureAwait(true);
        _log.LogInformation("Riaggancio sulla chiamata corrente: esito {Closed}", closed);
    }

    /// <summary>
    /// Gestisce il tasto di alternanza, che durante un trasferimento agisce su una
    /// coppia di linee diversa.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Fuori dal trasferimento le due linee sono una in conversazione e una in attesa,
    /// e le alterna il gestore delle chiamate. Durante un trasferimento con annuncio
    /// sono il chiamante parcheggiato dentro la procedura e l'interno che si sta
    /// consultando: il chiamante non risulta «in attesa», quindi l'alternanza
    /// ordinaria non lo trovava e rispondeva che non c'era nulla da alternare.
    /// </para>
    /// <para>
    /// L'orchestratore assorbe il tasto solo quando ha davvero una procedura aperta:
    /// altrimenti restituisce <c>false</c> e si prosegue con il comportamento di
    /// sempre. È la stessa divisione del tasto di riaggancio, che pure cambia
    /// significato durante la consultazione.
    /// </para>
    /// </remarks>
    private async Task HandleSwapKeyAsync()
    {
        if (await _transfer.HandleSwapKeyAsync().ConfigureAwait(true))
        {
            _log.LogInformation("Alternanza assorbita dal trasferimento in corso");
            return;
        }

        await _calls.SwapAsync().ConfigureAwait(true);
    }

    private async Task HandleCancelAsync()
    {
        if (_transfer.Phase != TransferPhase.Idle)
        {
            var cancelled = await _transfer.CancelAsync().ConfigureAwait(true);
            _log.LogInformation("Annullamento del trasferimento: esito {Cancelled}", cancelled);
            return;
        }

        // Il passaggio di un cliente in attesa a un altro interno, mentre lo si scrive.
        if (_pendingWaitRedirect is not null)
        {
            _pendingWaitRedirect = null;
            DialerBox.Clear();
            _announcer.Announce(Announcement.CommandResponse(
                "Passaggio annullato: il cliente aspetta ancora lo stesso collega", DateTimeOffset.Now));
            return;
        }

        // ATTESA SU OCCUPATO: nei primi secondi il tasto di annullamento riprende il
        // cliente appena andato in attesa da solo. E' la via d'uscita promessa
        // dall'annuncio, e viene prima della pulizia del campo, che dopo un
        // trasferimento contiene ancora l'interno del collega.
        if (_wait?.CanTakeBackLatest == true)
        {
            await _wait.TakeBackLatestAsync().ConfigureAwait(true);
            return;
        }

        if (!string.IsNullOrEmpty(DialerBox.Text))
        {
            DialerBox.Clear();
            _announcer.Announce(Announcement.CommandResponse("Composizione annullata", DateTimeOffset.Now));
            return;
        }

        _announcer.Silence();
    }

    /// <summary>
    /// Distingue la pressione singola dalla doppia sul tasto del conteggio coda.
    /// </summary>
    /// <remarks>
    /// La doppia pressione legge l'elenco completo. Si usa lo stesso tasto perché
    /// l'operatore lo percepisce come un unico gesto: prima "quante sono", poi
    /// "chi sono".
    /// </remarks>
    private void HandleQueueCountKey()
    {
        var now = DateTimeOffset.Now;
        var window = TimeSpan.FromMilliseconds(_settingsService.Current.Accessibility.DoubleTapWindowMs);

        if (now - _lastQueueCountKeyPress <= window)
        {
            _lastQueueCountKeyPress = DateTimeOffset.MinValue;
            _queue.AnnounceWaitingList();
            return;
        }

        _lastQueueCountKeyPress = now;
        _queue.AnnounceCount();
    }

    private void FocusQueueList()
    {
        // Con la sezione nascosta non c'e' nulla su cui portare il cursore: WPF
        // rifiuterebbe il focus in silenzio e il comando resterebbe muto, che e'
        // indistinguibile da un tasto che non funziona.
        if (_queueSectionVisible == false)
        {
            _announcer.Announce(Announcement.CommandResponse(
                AnnouncementTexts.QueueLinkDisabled, DateTimeOffset.Now));
            return;
        }

        QueueList.Focus();

        if (_queueRows.Count == 0)
        {
            _announcer.Announce(Announcement.CommandResponse("Elenco coda vuoto", DateTimeOffset.Now));
            return;
        }

        if (QueueList.SelectedIndex < 0) QueueList.SelectedIndex = 0;

        _announcer.Announce(Announcement.CommandResponse(
            $"Elenco coda, {SpeechFormatter.Count(_queueRows.Count, "chiamata", "chiamate")}",
            DateTimeOffset.Now));
    }

    /// <summary>
    /// Chiamate di cui parlano i comandi informativi.
    /// </summary>
    /// <remarks>
    /// In conferenza non esiste una chiamata attiva: ce ne sono due, e i comandi che
    /// chiedono «con chi sono» o «da quanto» devono rispondere di entrambe. Prima che
    /// esistesse la conferenza bastava <c>ActiveCall</c>; oggi usarla da sola
    /// risponderebbe «nessuna chiamata attiva» con due persone in linea, che è il tipo
    /// di bugia che l'operatore non ha modo di verificare.
    /// </remarks>
    private IReadOnlyList<Call> CallsInEar()
    {
        var conference = _calls.ConferencedCalls;
        if (conference.Count > 0) return conference;

        return _calls.ActiveCall is { } active ? [active] : [];
    }

    private void AnnounceActiveCall()
    {
        var calls = CallsInEar();

        if (calls.Count == 0)
        {
            _announcer.Announce(Announcement.CommandResponse("Nessuna chiamata attiva", DateTimeOffset.Now));
            return;
        }

        var now = DateTimeOffset.Now;
        var who = string.Join(" e ", calls.Select(c => c.RemoteParty.SpeechName));
        var since = calls.Max(c => c.TalkDuration(now));

        _announcer.Announce(Announcement.CommandResponse(
            $"{who}, da {SpeechFormatter.Duration(since)}",
            now));
    }

    private void AnnounceStatusSummary()
    {
        // Come per le caselle di riepilogo: chi aspetta, non chi si trova nello stato
        // «in attesa». Il riepilogo si chiede quando si e' persa la misura di quante
        // linee ci sono aperte, ed e' proprio a meta' di un trasferimento che serve.
        var text = AnnouncementTexts.StatusSummary(
            _calls.ActiveCall,
            _calls.WaitingCalls,
            _queueProvider.CurrentSnapshot,
            _queueProvider.AgentState,
            _telephony.RegistrationState,
            DateTimeOffset.Now,
            _calls.ConferencedCalls,
            _voicemail?.Current,
            queueLinked: QueueLinked,
            digitGrouping: _settingsService.Current.Accessibility.DigitGrouping);

        // I messaggi dei colleghi si nominano solo quando ce n'e' da leggere, come la
        // segreteria: «nessun messaggio» a ogni riepilogo sarebbe una frase in piu' da
        // ascoltare per non sapere niente.
        if (_messaging?.UnreadTotal is > 0 and var daLeggere)
        {
            text = $"{text.TrimEnd().TrimEnd('.')}. Messaggi dei colleghi: {InstantMessageTexts.Unread(daLeggere)}.";
        }

        // I clienti in attesa del collega, con la stessa regola: solo se ce ne sono.
        if (_wait?.Count is > 0 and var inAttesa)
        {
            text = $"{text.TrimEnd().TrimEnd('.')}. {ColleagueWaitTexts.Summary(inAttesa)}.";
        }

        _announcer.Announce(Announcement.CommandResponse(text, DateTimeOffset.Now));
    }

    /// <summary>
    /// Se coda e stato di agente sono cose che la postazione può sapere.
    /// </summary>
    /// <remarks>
    /// Servono tutte e due le condizioni. La sezione nascosta dice che l'operatore ha
    /// tolto il collegamento nelle impostazioni, e vale subito; il connettore spento
    /// dice che all'avvio il collegamento non c'era, e vale finché non si riavvia. In
    /// entrambi i casi il connettore risponde con una coda vuota e un agente
    /// «disconnesso» che non descrivono niente di vero.
    /// </remarks>
    private bool QueueLinked
        => _queueSectionVisible != false && _queueProvider.LinkStatus != PbxLinkStatus.Disabled;

    /// <summary>
    /// Risponde alla domanda «da quanto», che cambia oggetto secondo la situazione.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>In linea è la chiamata, fuori è il turno.</b> Non è un tasto con due
    /// significati: è la stessa domanda — da quanto tempo — applicata a ciò che
    /// l'operatore ha davanti in quel momento. Durante una conversazione la durata che
    /// interessa è quella della conversazione; senza nessuno in linea, l'unica durata
    /// che esista è quella del turno.
    /// </para>
    /// <para>
    /// Prima, senza chiamate, il comando rispondeva «nessuna chiamata attiva»: una
    /// risposta corretta e inutile, che diceva all'operatore una cosa che sapeva già e
    /// nessuna di quelle che stava chiedendo.
    /// </para>
    /// <para>
    /// In pausa la risposta parla della pausa. È il tempo che conta lì, e ricordarlo
    /// insieme al modo di uscirne è quello che impedisce alle pause di allungarsi da
    /// sole.
    /// </para>
    /// </remarks>
    private void AnnounceCallDuration()
    {
        var calls = CallsInEar();
        var now = DateTimeOffset.Now;

        // TRE SITUAZIONI, TRE CRONOMETRI, IN QUEST'ORDINE.
        //
        // 1. Una chiamata che squilla ha la precedenza su tutto: e' l'unico tempo che
        //    scade, perche' il chiamante sta per rinunciare o il centralino sta per
        //    ritirargli la chiamata. Chiedere «da quanto» mentre il telefono suona
        //    significa chiedere quello, non da quanto si e' in servizio.
        // 2. Una conversazione in corso: il tempo contato dalla risposta.
        // 3. Postazione libera: il tempo di servizio.
        //
        // LA PAUSA NON HA UN RAMO SUO, ed e' deliberato: in pausa qualunque tasto fa
        // gia' annunciare da quanto dura, con un annuncio accorpato che non si ripete.
        // Un quarto ramo qui direbbe la stessa cosa una seconda volta. Il tempo di
        // servizio che si sente premendo in pausa resta vero: conta il turno al netto
        // delle pause, e dice quanta pausa c'e' stata.
        //
        // Ogni tempo ha il suo verbo davanti. Con lo squillo che ha la precedenza si
        // possono sentire due tempi di fila, e le parole sono l'unica cosa che li
        // distingue.
        var talkTime = calls.Count > 0
            ? AnnouncementTexts.InCallFor(calls.Max(c => c.TalkDuration(now)))
            : null;

        if (_calls.RingingCall is { } ringing)
        {
            var squillo = AnnouncementTexts.RingingFor(now - ringing.CreatedAt);

            _announcer.Announce(Announcement.CommandResponse(
                talkTime is null ? squillo : $"{talkTime}. {squillo}", now));

            return;
        }

        if (talkTime is not null)
        {
            _announcer.Announce(Announcement.CommandResponse(talkTime, now));
            return;
        }

        _announcer.Announce(Announcement.CommandResponse(
            AnnouncementTexts.ServiceTime(_duty.InService(now), _duty.TotalPaused(now)), now));
    }

    /// <summary>
    /// Annuncia la qualità della linea.
    /// </summary>
    /// <remarks>
    /// In conferenza le linee sono due e possono aver negoziato codec diversi: se ne
    /// legge una per volta, nominando l'interlocutore. Dare un unico verdetto
    /// nasconderebbe proprio il caso che interessa, cioè quello in cui una delle due
    /// è a banda stretta e l'altra no.
    /// </remarks>
    private void AnnounceLineQuality()
    {
        var calls = CallsInEar();

        if (calls.Count == 0)
        {
            _announcer.Announce(Announcement.CommandResponse("Nessuna chiamata attiva", DateTimeOffset.Now));
            return;
        }

        var cifrata = _telephony.IsSignallingEncrypted;

        var text = calls.Count == 1
            ? AnnouncementTexts.LineQuality(calls[0], cifrata)
            : string.Join(". ", calls.Select(c =>
                $"{c.RemoteParty.SpeechName}: {AnnouncementTexts.LineQuality(c, cifrata)}"));

        _announcer.Announce(Announcement.CommandResponse(text, DateTimeOffset.Now));
    }

    /// <summary>
    /// Copia negli appunti il numero di chi è in linea, o della chiamata più vicina.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Quale chiamata scegliere lo decide <see cref="CallerNumberCopy"/>, con una regola
    /// fissa che l'operatore può prevedere senza guardare lo schermo. Qui si leggono le
    /// chiamate dal gestore, si scrive negli appunti e si conferma a voce rileggendo il
    /// numero: senza, chi non vede incollerebbe alla cieca.
    /// </para>
    /// <para>
    /// Gli appunti possono essere occupati per un istante da un altro programma, che li
    /// tiene aperti mentre li legge. Non è un guasto di BlindPhone e va detto come tale,
    /// con l'invito a riprovare: tacere farebbe incollare il contenuto precedente.
    /// </para>
    /// <para>
    /// Funziona anche da una combinazione globale, se l'operatore gliene assegna una:
    /// con BlindPhone in secondo piano il numero finisce negli appunti senza lasciare il
    /// programma in cui lo si sta per incollare.
    /// </para>
    /// </remarks>
    private void CopyCallerNumber()
    {
        var now = DateTimeOffset.Now;

        var candidate = CallerNumberCopy.Choose(
            CallsInEar(),
            _calls.RingingCall,
            _calls.OutgoingCall,
            _calls.WaitingCalls,
            _lastReceivedCall);

        if (candidate is null)
        {
            _announcer.Announce(Announcement.CommandResponse(CallerNumberCopy.NothingToCopy, now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        if (CallerNumberCopy.CopyText(candidate.Call.RemoteParty) is not { } number)
        {
            _announcer.Announce(Announcement.CommandResponse(CallerNumberCopy.HiddenNumber(candidate), now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        try
        {
            Clipboard.SetText(number);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Copia del numero negli appunti non riuscita");
            _announcer.Announce(Announcement.CommandResponse(
                "Copia non riuscita: gli appunti sono occupati da un altro programma. Riprova fra un istante",
                now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        _log.LogInformation("Numero della chiamata {CallId} copiato negli appunti", candidate.Call.Id);

        _announcer.Announce(Announcement.CommandResponse(
            CallerNumberCopy.Confirmation(candidate, number, _settingsService.Current.Accessibility.DigitGrouping),
            now,
            braille: $"Copiato {number}"));
    }

    /// <summary>
    /// Legge l'elenco completo delle scorciatoie.
    /// </summary>
    /// <remarks>
    /// Sostituisce il foglietto attaccato al monitor che userebbe un operatore
    /// vedente. È la funzione a cui si ricorre nelle prime settimane e quella che
    /// rende superflua l'assistenza di un collega.
    /// </remarks>
    private void AnnounceHotkeyList()
    {
        // L'ordine e' quello del catalogo, cioe' per gruppo di funzione: chi ascolta
        // trenta voci di seguito ha bisogno che quelle della gestione chiamata
        // arrivino insieme. L'ordine alfabetico dei nomi interni, che si usava prima,
        // le sparpagliava.
        var lines = HotkeyCommandCatalog.All
            .Select(info => (info, binding: _hotkeys.Get(info.Command, HotkeyScope.Local)))
            .Where(entry => entry.binding is not null)
            .Select(entry => $"{entry.info.Label}: {entry.binding!.SpeechText}");

        _announcer.Announce(Announcement.CommandResponse(
            $"Profilo {_hotkeys.Name}. {string.Join(". ", lines)}", DateTimeOffset.Now));
    }

    // -----------------------------------------------------------------------
    // Toni per i menu automatici
    // -----------------------------------------------------------------------

    /// <summary>
    /// Indica che le cifre digitate vanno in linea come toni invece che nel campo di
    /// composizione.
    /// </summary>
    private bool _dtmfMode;

    /// <summary>
    /// Attiva o disattiva la modalità toni.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il conflitto che risolve.</b> Durante una conversazione la stessa tastiera
    /// serve a due cose incompatibili: scrivere il numero che il chiamante sta
    /// dettando — senza che gli arrivi in linea — e rispondere al menu automatico
    /// dell'ente che si è appena chiamato. Le cifre non possono andare in tutti e due
    /// i posti, e indovinare la destinazione sarebbe peggio di sbagliarla sempre: un
    /// tasto che a volte scrive e a volte suona in linea non è usabile da nessuno, e
    /// meno che mai da chi non vede lo schermo.
    /// </para>
    /// <para>
    /// La modalità esplicita toglie l'ambiguità: dentro, ogni cifra parte come tono e
    /// viene detta; fuori, ogni cifra finisce nel campo di composizione e viene detta
    /// lo stesso. In entrambi i casi l'operatore sente cosa è successo, e l'ingresso e
    /// l'uscita sono annunciati.
    /// </para>
    /// <para>
    /// <b>Si spegne da sola alla fine della chiamata.</b> È la protezione contro
    /// l'errore peggiore: restare in modalità toni senza saperlo e ritrovarsi le cifre
    /// del numero successivo mandate in linea invece che nel campo.
    /// </para>
    /// </remarks>
    private void ToggleDtmfMode()
    {
        // In conferenza i toni non partono, perche' andrebbero a una sola delle due
        // linee senza che si possa dire quale. Farci entrare lo stesso significherebbe
        // lasciare l'operatore a premere cifre che vengono rifiutate una per una.
        if (!_dtmfMode && _calls.IsConferenceActive)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "In conferenza i toni non si inviano: sciogli prima la conferenza con "
                + LocalKeyName(_hotkeys, HotkeyCommand.Conference, "F7"),
                DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        if (!_dtmfMode && _calls.ActiveCall is null)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Nessuna chiamata in corso: la modalita' toni serve durante una conversazione",
                DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        _dtmfMode = !_dtmfMode;
        _log.LogInformation("Modalita' toni {Stato}", _dtmfMode ? "attivata" : "disattivata");

        var uscita = _hotkeys.Get(HotkeyCommand.ToggleDtmfMode, HotkeyScope.Local)?.SpeechText ?? "la stessa combinazione";

        _announcer.Announce(Announcement.CommandResponse(
            _dtmfMode
                ? $"Modalita' toni attiva: le cifre che digiti vanno in linea. {uscita} oppure Esc per uscire"
                : "Modalita' toni disattivata: le cifre tornano nel campo di composizione",
            DateTimeOffset.Now));
    }

    /// <summary>Esce dalla modalità toni, se attiva, e lo dice.</summary>
    /// <param name="reason">Motivo dell'uscita, da annunciare.</param>
    private void LeaveDtmfMode(string reason)
    {
        if (!_dtmfMode) return;

        _dtmfMode = false;
        _log.LogInformation("Modalita' toni disattivata: {Motivo}", reason);

        _announcer.Announce(Announcement.CommandResponse(reason, DateTimeOffset.Now));
    }

    /// <summary>
    /// Invia in linea i toni corrispondenti a quanto scritto nel campo di composizione.
    /// </summary>
    /// <remarks>
    /// La via comoda quando la sequenza si conosce già: si scrive con calma, ogni cifra
    /// viene riletta e si può correggere, e parte in un gesto solo. Il campo non viene
    /// svuotato: se il menu automatico chiede di ripetere, la sequenza è ancora lì.
    /// </remarks>
    private async Task SendDialerAsDtmfAsync()
    {
        var sequenza = DialerBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(sequenza))
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Il campo di composizione e' vuoto: scrivi la sequenza da inviare", DateTimeOffset.Now));
            return;
        }

        await _calls.SendDtmfSequenceAsync(sequenza).ConfigureAwait(true);
    }

    /// <summary>
    /// Dice se l'interno che si sta per chiamare è libero, occupato o fuori servizio.
    /// </summary>
    /// <remarks>
    /// <para>
    /// È la domanda che l'operatore si fa prima di passare una chiamata, e finora
    /// aveva risposta solo guardando una colonna di un elenco: chi ha già digitato il
    /// numero non ha alcun elenco davanti.
    /// </para>
    /// <para>
    /// Se lo stato non è ancora noto — sulla via SIP lo si conosce solo dopo aver
    /// sottoscritto quell'interno — si sottoscrive e si attende un attimo la risposta
    /// del centralino. Un secondo e mezzo è il compromesso: abbastanza perché una
    /// risposta di rete locale arrivi, poco abbastanza da non sembrare un blocco.
    /// </para>
    /// <para>
    /// Quando non si sa, si dice <b>perché</b> non si sa. «Sconosciuto» e basta
    /// lascerebbe l'operatore a chiedersi se ha sbagliato il numero, se il programma è
    /// rotto o se l'interno è davvero irraggiungibile: tre ipotesi con tre rimedi
    /// diversi.
    /// </para>
    /// </remarks>
    private async Task AnnounceExtensionStateAsync()
    {
        var interno = CurrentDestination();

        if (string.IsNullOrWhiteSpace(interno))
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Nessun interno indicato. Digita il numero nel campo di composizione, "
                + "oppure evidenzia un contatto, e riprova",
                DateTimeOffset.Now));

            return;
        }

        if (!_presence.IsAvailable)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Lo stato degli interni non e' disponibile: richiede il collegamento all'API del centralino "
                + "oppure un account SIP configurato",
                DateTimeOffset.Now));

            return;
        }

        var parlato = SpeechFormatter.Digits(interno, _settingsService.Current.Accessibility.DigitGrouping);

        var stato = await _presence
            .QueryAsync(interno, TimeSpan.FromMilliseconds(1500), CancellationToken.None)
            .ConfigureAwait(true);

        var descrizione = PresenceMonitorService.Describe(stato);

        _log.LogInformation("Stato richiesto per l'interno {Extension}: {Stato}", interno, stato);

        if (descrizione.Length == 0)
        {
            _announcer.Announce(Announcement.CommandResponse(
                $"Interno {parlato}: stato non ancora noto. Il centralino non ha risposto, "
                + $"oppure quell'interno non e' sorvegliabile. Lo stato arriva tramite {_presence.SourceName}",
                DateTimeOffset.Now));

            return;
        }

        // Il consiglio pratico si aggiunge solo quando cambia la decisione: dire
        // "libero, puoi passare la chiamata" a ogni interrogazione allungherebbe la
        // risposta senza aggiungere nulla.
        var consiglio = PresenceMonitorService.DiscouragesTransfer(stato)
            ? ". Meglio non passargli una chiamata adesso"
            : string.Empty;

        _announcer.Announce(Announcement.CommandResponse(
            $"Interno {parlato}: {descrizione}{consiglio}", DateTimeOffset.Now));
    }

    /// <summary>
    /// Apre la guida sull'argomento che riguarda il punto in cui si trova il cursore.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Chi preme F1 sta chiedendo aiuto adesso, su quello che ha davanti. Aprire
    /// sempre l'indice lo costringerebbe a percorrere quattordici argomenti per
    /// arrivare a quello che il contesto diceva già.
    /// </para>
    /// <para>
    /// La guida viene costruita a ogni apertura dal profilo attivo, così le
    /// combinazioni che cita sono quelle assegnate in questo momento.
    /// </para>
    /// </remarks>
    private void OpenHelp()
    {
        // Con una conferenza aperta l'argomento pertinente e' quello, prima di
        // qualunque considerazione sul punto in cui si trova il cursore: chi chiede
        // aiuto mentre due persone sono in linea ha una domanda su quella situazione,
        // non sul pannello che ha davanti.
        var topic = _calls.IsConferenceActive
            ? HelpBook.ConferenceTopicId
            : DialerBox.IsKeyboardFocusWithin || SuggestionsGrid.IsKeyboardFocusWithin
                ? HelpBook.DialerTopicId
                : QueueList.IsKeyboardFocusWithin
                    ? HelpBook.QueueTopicId
                    : HelpBook.DefaultTopicId;

        try
        {
            // Una guida che impedisce di usare il programma di cui spiega l'uso serve
            // a poco: resta aperta accanto alla postazione, e il tasto di aiuto premuto
            // di nuovo la porta sull'argomento del punto in cui ci si trova.
            FinestreNonModali.MostraOAttiva(
                () => new HelpWindow(HelpBook.Build(_hotkeys, DateTimeOffset.Now), _announcer, topic),
                this,
                finestra => finestra.ShowTopic(topic));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura della guida non riuscita");
            _announcer.Announce(Announcement.CommandResponse(
                "Impossibile aprire la guida", DateTimeOffset.Now));
        }
    }

    // -----------------------------------------------------------------------
    // Messaggi ai colleghi
    // -----------------------------------------------------------------------

    /// <summary>
    /// Apre i messaggi: la conversazione con l'interno che si ha davanti, oppure l'elenco.
    /// </summary>
    /// <remarks>
    /// «Davanti» vuol dire, in quest'ordine: il collega evidenziato nell'elenco dei
    /// colleghi, il contatto evidenziato fra quelli proposti, l'interno scritto nel campo
    /// di composizione. È lo stesso criterio con cui il trasferimento sceglie la
    /// destinazione, ed è quello che l'operatore si aspetta da un tasto premuto sopra un
    /// nome.
    /// </remarks>
    private void OpenMessages()
    {
        if (_chats is null || _messaging is null)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Messaggi non disponibili su questa postazione", DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        if (ExtensionUnderCursor() is { } interno)
        {
            _chats.Show(interno.Number, interno.Name);
            return;
        }

        _chats.ShowList();
    }

    /// <summary>L'interno su cui il tasto dei messaggi deve agire, se ce n'è uno.</summary>
    private Interno? ExtensionUnderCursor()
    {
        if (ColleaguesList.IsKeyboardFocusWithin
            && ColleaguesList.SelectedItem is ColleagueRow collega
            && !string.IsNullOrWhiteSpace(collega.Number))
        {
            return new Interno(collega.Number, NameOrNull(collega.Name));
        }

        if (SuggestionsGrid.IsKeyboardFocusWithin && SuggestionsGrid.SelectedItem is DialerSuggestion proposto)
        {
            return new Interno(proposto.Number, NameOrNull(proposto.Name));
        }

        var scritto = DialerBox.Text.Trim();
        if (scritto.Length == 0) return null;

        // Un nome scritto vale solo se la ricerca ha trovato qualcuno: il contatto
        // evidenziato, o il primo. Scrivere a «Rossi» come se fosse un interno
        // manderebbe il messaggio a un indirizzo che non esiste.
        if (LooksLikeName(scritto))
        {
            var scelto = SuggestionsGrid.Visibility == Visibility.Visible
                ? SuggestionsGrid.SelectedItem as DialerSuggestion ?? _suggestions.FirstOrDefault()
                : null;

            return scelto is null ? null : new Interno(scelto.Number, NameOrNull(scelto.Name));
        }

        var nome = _suggestions.FirstOrDefault(s => s.Number == scritto)?.Name;
        return new Interno(scritto, NameOrNull(nome));
    }

    private static string? NameOrNull(string? name) => string.IsNullOrWhiteSpace(name) ? null : name;

    private void OnConversationsChanged(object? sender, EventArgs e)
        => Dispatcher.BeginInvoke(UpdateCommandBar);

    /// <summary>
    /// Chiama un interno su richiesta esplicita: menu contestuale, finestra dei messaggi.
    /// </summary>
    /// <param name="number">Interno da chiamare.</param>
    /// <remarks>
    /// <para>
    /// <b>Durante un trasferimento sceglie la destinazione</b>, come Invio sull'elenco dei
    /// colleghi: comporre lascerebbe due linee aperte al posto di una destinazione scelta.
    /// </para>
    /// <para>
    /// <b>Con qualcuno in linea non compone, e lo dice.</b> È la differenza con Invio nel
    /// campo di composizione, che in quel caso tace di proposito: lì il tasto premuto è
    /// spesso uno sbaglio di trasferimento, qui l'operatore ha scelto «Chiama» da un menu
    /// o ha premuto un pulsante, e un pulsante che non fa niente senza dire perché è
    /// indistinguibile da un pulsante rotto.
    /// </para>
    /// </remarks>
    private async Task CallExtensionAsync(string number)
    {
        if (string.IsNullOrWhiteSpace(number)) return;

        if (_transfer.Phase == TransferPhase.EnteringDestination)
        {
            await _transfer.SetDestinationAsync(number).ConfigureAwait(true);
            await _transfer.AttendedTransferNowAsync(number).ConfigureAwait(true);
            return;
        }

        if (!CurrentActionContext().CanDial)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Sei in conversazione: metti in attesa prima di chiamare, oppure usa il trasferimento",
                DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        DialerBox.Text = number;
        await DialAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Il menu contestuale «Chiama, Invia messaggio» sugli elenchi di interni della finestra.
    /// </summary>
    /// <remarks>
    /// Sull'elenco dei colleghi e sui contatti proposti sopra il campo di composizione: i
    /// due posti della finestra in cui c'è un interno sotto il cursore. Il tasto accanto a
    /// «Chiama» è Invio, che in entrambi gli elenchi fa la stessa cosa.
    /// </remarks>
    private void AttachExtensionMenus()
    {
        string? TastoMessaggi() => _hotkeys.Get(HotkeyCommand.OpenMessages, HotkeyScope.Local)?.DisplayText;

        void Scrivi(Interno interno)
        {
            if (_chats is null)
            {
                OpenMessages();
                return;
            }

            _chats.Show(interno.Number, interno.Name);
        }

        MenuDellInterno.Collega(
            ColleaguesList,
            () => ColleaguesList.SelectedItem is ColleagueRow r && !string.IsNullOrWhiteSpace(r.Number)
                ? new Interno(r.Number, NameOrNull(r.Name))
                : null,
            interno => CallExtensionAsync(interno.Number),
            Scrivi,
            "Invio",
            TastoMessaggi);

        MenuDellInterno.Collega(
            SuggestionsGrid,
            () => SuggestionsGrid.SelectedItem is DialerSuggestion s
                ? new Interno(s.Number, NameOrNull(s.Name))
                : null,
            interno => CallExtensionAsync(interno.Number),
            Scrivi,
            "Invio",
            TastoMessaggi);
    }

    /// <summary>
    /// Apre l'elenco delle ultime chiamate.
    /// </summary>
    /// <remarks>
    /// La finestra si apre sulle chiamate perse: è la domanda per cui viene aperta
    /// quasi sempre. Come la rubrica non è modale e non ha proprietaria: si passa
    /// dall'una all'altra con ALT+TAB, e una chiamata in arrivo viene comunque
    /// annunciata.
    /// </remarks>
    private void OpenCallHistory()
    {
        try
        {
            // Non modale: i comandi di questo elenco - richiama, usa per il
            // trasferimento - hanno senso proprio con una chiamata in corso, e da
            // finestra modale non erano nemmeno raggiungibili.
            FinestreNonModali.MostraOAttiva(
                _serviceProvider.GetRequiredService<CallHistoryWindow>, this);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura dell'elenco delle chiamate non riuscita");
            _announcer.Announce(Announcement.CommandResponse(
                "Impossibile aprire l'elenco delle chiamate", DateTimeOffset.Now));
        }
    }

    /// <summary>
    /// Apre il pannello delle impostazioni, oppure riporta avanti quello già aperto.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Non modale, come rubrica e guida</b> (decisione D4 di
    /// docs/ANALISI-FINESTRE-E-FOCUS.md). È la finestra in cui l'operatore resta di
    /// più, e da modale teneva disabilitata la postazione: ALT+TAB la portava alla
    /// principale, che però non accettava tasti, e l'unica via di ritorno era chiudere
    /// il pannello. Adesso si passa dall'una all'altra, e una chiamata che arriva mentre
    /// si compila un campo si prende dalla postazione senza perdere il lavoro fatto.
    /// </para>
    /// <para>
    /// <b>Non blocca le chiamate</b>, e non le bloccava nemmeno da modale: il motore
    /// telefonico e il connettore del centralino continuano a girare.
    /// </para>
    /// <para>
    /// <b>Un pannello solo.</b> Si apre da qui, dal menu dell'area di notifica, dal
    /// comando della diagnostica e dalla finestra degli account: da ovunque lo si
    /// chieda, se è già aperto si riporta avanti quello, con le modifiche ancora da
    /// salvare. Due pannelli aperti si salverebbero a vicenda la configurazione addosso.
    /// </para>
    /// </remarks>
    /// <param name="diagnostics">
    /// Se aprire direttamente sulla scheda della diagnostica. Chi preme il comando
    /// dedicato sta cercando quella, non le impostazioni in generale: vale anche quando
    /// il pannello è già aperto su un'altra scheda.
    /// </param>
    private void OpenSettings(bool diagnostics = false)
    {
        try
        {
            // Il pannello chiuso chiede la password prima di aprirsi. Se l'operatore
            // rinuncia o sbaglia, non si apre: aprirlo in sola lettura sarebbe una
            // terza modalita' che nessuno ha configurato, e chi ha scelto "chiuso"
            // intendeva chiuso.
            //
            // Solo alla prima apertura. Il pannello gia' aperto la password l'ha gia'
            // avuta: richiederla per riportarlo avanti sarebbe una domanda senza
            // nessuna protezione dietro, perche' la finestra e' raggiungibile anche con
            // ALT+TAB.
            var criterio = _serviceProvider.GetRequiredService<ConfigurationPolicyService>();

            if (FinestreNonModali.Aperta<SettingsWindow>() is null && !criterio.CanOpenPanel)
            {
                var sblocco = new UnlockSettingsWindow(criterio, _announcer) { Owner = this };
                sblocco.ShowDialog();

                if (!sblocco.Unlocked)
                {
                    _log.LogInformation("Apertura delle impostazioni rifiutata dal criterio di configurazione");
                    return;
                }
            }

            FinestreNonModali.MostraOAttiva(
                () =>
                {
                    var pannello = _serviceProvider.GetRequiredService<SettingsWindow>();

                    // Alla chiusura del pannello, e non piu' al ritorno da ShowDialog:
                    // da non modale Show torna subito, quando l'operatore non ha ancora
                    // cominciato. L'importazione scrive in rubrica anche se poi si
                    // chiude con Annulla: le colonne si rileggono comunque, o un reparto
                    // appena importato comparirebbe solo al riavvio.
                    pannello.Closed += (_, _) =>
                    {
                        if (!_chiusa) _ = RefreshSuggestionColumnsAsync();
                    };

                    return pannello;
                },
                this,
                pannello =>
                {
                    if (diagnostics) pannello.ShowDiagnostics();
                });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura delle impostazioni non riuscita");
            _announcer.Announce(Announcement.CommandResponse(
                "Impossibile aprire le impostazioni", DateTimeOffset.Now));
        }
    }

    /// <summary>
    /// Apre la segnalazione all'assistenza.
    /// </summary>
    /// <remarks>
    /// Il riepilogo diagnostico si costruisce qui e viene passato come funzione:
    /// così viene composto nel momento in cui il pacchetto si crea, e fotografa lo
    /// stato del guasto invece di quello di quando la finestra si è aperta.
    /// </remarks>
    private void OpenSupportReport()
    {
        try
        {
            var window = new SupportReportWindow(
                _serviceProvider.GetRequiredService<SupportPackageService>(),
                _settingsService,
                _serviceProvider.GetRequiredService<CrashReporter>(),
                BuildDiagnosticSummary,
                _announcer,
                _serviceProvider.GetRequiredService<ILogger<SupportReportWindow>>())
            {
                Owner = this,
            };

            window.ShowDialog();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura della segnalazione all'assistenza non riuscita");
            _announcer.Announce(Announcement.CommandResponse(
                "Impossibile aprire la segnalazione. Il riepilogo resta disponibile dalla diagnostica",
                DateTimeOffset.Now));
        }
    }

    /// <summary>
    /// Compone il riepilogo diagnostico da allegare alla segnalazione.
    /// </summary>
    /// <remarks>
    /// Stessa sorgente del pannello di diagnostica, e non una seconda versione: due
    /// riepiloghi che dicessero cose diverse sulla stessa postazione sarebbero
    /// peggio di uno solo.
    /// </remarks>
    private string BuildDiagnosticSummary()
    {
        try
        {
            return DiagnosticReport.Build(DiagnosticSnapshotFactory.Build(_serviceProvider));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Composizione del riepilogo diagnostico non riuscita");
            return $"Riepilogo diagnostico non disponibile: {ex.Message}";
        }
    }

    /// <summary>
    /// Apre l'elenco degli account SIP.
    /// </summary>
    /// <remarks>
    /// Se da lì l'operatore chiede di modificarli, si passa alle impostazioni: sono
    /// due finestre diverse perché servono a due gesti diversi, guardare e cambiare,
    /// ma il passaggio dall'una all'altra deve costare una pressione.
    /// </remarks>
    private void OpenSipAccounts()
    {
        try
        {
            var window = new SipAccountsWindow(
                _serviceProvider.GetRequiredService<SipAccountSwitcher>(),
                _announcer,
                _serviceProvider.GetRequiredService<ILogger<SipAccountsWindow>>())
            {
                Owner = this,
            };

            window.ShowDialog();

            if (window.OpenSettingsRequested) OpenSettings();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura dell'elenco degli account non riuscita");
            _announcer.Announce(Announcement.CommandResponse(
                "Impossibile aprire l'elenco degli account", DateTimeOffset.Now));
        }
    }

    /// <summary>
    /// Apre la rubrica.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Il testo digitato nel campo di composizione viene portato dentro come
    /// ricerca iniziale. È il comportamento che serve nel caso reale: l'operatore
    /// inizia a scrivere un nome nel dialer, si accorge che non ricorda l'interno e
    /// preme F10. Perdere quello che aveva già digitato lo costringerebbe a
    /// ribatterlo.
    /// </para>
    /// <para>
    /// La finestra non è modale e non ha proprietaria, quindi ALT+TAB va e torna fra
    /// lei e la postazione (vedi docs/ANALISI-FINESTRE-E-FOCUS.md). Una chiamata in
    /// arrivo viene comunque annunciata, e i comandi globali continuano a funzionare.
    /// </para>
    /// </remarks>
    private void OpenContacts()
    {
        try
        {
            var typed = DialerBox.Text.Trim();

            // La ricerca digitata arriva alla rubrica anche quando era gia' aperta: chi
            // scrive un nome e preme il tasto della rubrica sta chiedendo quel nome, e
            // trovarsi davanti la ricerca di prima sarebbe una risposta a un'altra
            // domanda.
            FinestreNonModali.MostraOAttiva(
                _serviceProvider.GetRequiredService<ContactsWindow>,
                this,
                finestra =>
                {
                    if (typed.Length >= 2) finestra.SetInitialQuery(typed);
                });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura della rubrica non riuscita");
            _announcer.Announce(Announcement.CommandResponse(
                "Impossibile aprire la rubrica", DateTimeOffset.Now));
        }
    }

    /// <summary>
    /// Apre la finestra <i>Nuovo contatto</i> della rubrica personale, con il numero già scritto.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Il numero è quello del campo di composizione, se è un numero. Con il campo vuoto è
    /// quello di chi è in linea o della chiamata più vicina, scelto come lo sceglie la
    /// copia del numero (Alt C): chi ha appena parlato con qualcuno e vuole salvarlo non
    /// deve ricopiarne il numero a orecchio (docs/ANALISI-RUBRICA-PERSONALE.md, §4.3).
    /// </para>
    /// <para>
    /// Un nome scritto nel campo non diventa niente: la finestra si apre vuota. Il campo
    /// serve anche a cercare, e indovinare se un testo è un nome o una ricerca a metà
    /// riempirebbe il contatto di frammenti.
    /// </para>
    /// </remarks>
    private void AddPersonalContact()
    {
        try
        {
            var numero = NumeroPerIlNuovoContatto();

            _log.LogInformation(
                "Nuovo contatto personale dalla postazione, {Numero}",
                numero is null ? "senza numero" : "con un numero gia' scritto");

            PersonalContactWindow.Apri(
                _serviceProvider.GetRequiredService<PersonalContactWindow>, null, numero, this, null);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura della finestra del nuovo contatto non riuscita");
            _announcer.Announce(Announcement.CommandResponse(
                "Impossibile aprire la finestra del nuovo contatto", DateTimeOffset.Now));
        }
    }

    private string? NumeroPerIlNuovoContatto()
    {
        var scritto = DialerBox.Text.Trim();

        if (scritto.Length > 0) return PersonalContacts.IsValidNumber(scritto) ? scritto : null;

        var candidate = CallerNumberCopy.Choose(
            CallsInEar(),
            _calls.RingingCall,
            _calls.OutgoingCall,
            _calls.WaitingCalls,
            _lastReceivedCall);

        return candidate is null ? null : CallerNumberCopy.CopyText(candidate.Call.RemoteParty);
    }

    private async Task RedialAsync()
    {
        if (string.IsNullOrWhiteSpace(_lastDialedNumber))
        {
            _announcer.Announce(Announcement.CommandResponse("Nessun numero da richiamare", DateTimeOffset.Now));
            return;
        }

        await _calls.DialAsync(_lastDialedNumber).ConfigureAwait(true);
    }

    // -----------------------------------------------------------------------
    // Segreteria telefonica
    // -----------------------------------------------------------------------

    /// <summary>
    /// Chiama la segreteria dell'account su cui la postazione è registrata.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Compone soltanto il numero confermato dall'operatore.</b> Quello che il
    /// centralino indica nelle notifiche può essere il nome del servizio o l'interno
    /// stesso, e comporlo d'ufficio farebbe partire una chiamata che non porta ai
    /// messaggi: vedi <see cref="VoicemailNumbers"/>. Se manca, la risposta dice dove
    /// impostarlo e quale numero propone il centralino.
    /// </para>
    /// <para>
    /// Da lì in poi è una chiamata come le altre, con l'annuncio e i tasti di sempre:
    /// i toni per muoversi nel menu della casella si mandano con la modalità toni.
    /// </para>
    /// </remarks>
    private async Task CallVoicemailAsync()
    {
        var account = ActiveSipSettings();
        var numero = VoicemailNumbers.Normalize(account?.VoicemailNumber);

        if (numero.Length == 0)
        {
            var proposta = account is null ? null : _voicemail?.ProposedNumber(account.Name, account.Username);

            _announcer.Announce(Announcement.CommandResponse(
                AnnouncementTexts.VoicemailNumberMissing(proposta), DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        _log.LogInformation("Chiamata alla segreteria dell'account {Account}", account!.Name);

        await _calls.DialAsync(numero).ConfigureAwait(true);
    }

    /// <summary>
    /// Chiede al centralino di deviare l'interno, o di togliere la deviazione.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>È una chiamata al centralino, non un'impostazione della postazione</b>: si compone
    /// il codice di servizio scritto nell'account, e il centralino risponde con la sua
    /// conferma vocale e chiude. Per questo l'annuncio dice di ascoltarla: la conferma vera
    /// è quella, e BlindPhone non ha modo di leggerla.
    /// </para>
    /// <para>
    /// Lo stato che BlindPhone ricorda è quello che ha chiesto, non quello che il centralino
    /// sa: serve al promemoria, perché una deviazione dimenticata manda le chiamate dell'ente
    /// a una persona che non lo sa. Se la si toglie da un altro telefono, la seconda pressione
    /// qui compone il codice di cancellazione, che il centralino accetta comunque.
    /// </para>
    /// </remarks>
    private async Task ToggleCallForwardingAsync()
    {
        var account = ActiveSipSettings();

        if (account is null || !account.HasForwarding)
        {
            _announcer.Announce(Announcement.CommandResponse(
                AnnouncementTexts.ForwardingNotConfigured, DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        var impostazioni = _settingsService.Current;
        var attiva = impostazioni.ForwardedAccountIds.Contains(account.Id, StringComparer.Ordinal);
        var numero = attiva ? account.ForwardingOffCode : account.ForwardingOnCode + account.ForwardingTarget;

        _log.LogInformation(
            "Deviazione dell'account {Account}: richiesta di {Azione} al centralino",
            account.Name, attiva ? "toglierla" : $"attivarla verso {account.ForwardingTarget}");

        // L'annuncio prima della chiamata: quello della composizione arriva subito dopo, e
        // l'operatore deve sapere che cosa sta componendo prima di sentire un codice.
        _announcer.Announce(Announcement.CommandResponse(
            attiva
                ? AnnouncementTexts.ForwardingCancelRequested
                : AnnouncementTexts.ForwardingRequested(account.ForwardingTarget),
            DateTimeOffset.Now));

        if ((await _calls.DialAsync(numero).ConfigureAwait(true)).Length == 0) return;

        var elenco = attiva
            ? impostazioni.ForwardedAccountIds.Where(id => !string.Equals(id, account.Id, StringComparison.Ordinal))
            : impostazioni.ForwardedAccountIds.Append(account.Id);

        _settingsService.Save(_settingsService.Current with { ForwardedAccountIds = [.. elenco.Distinct()] });
    }

    /// <summary>Se ricordare la deviazione è già stato fatto, per questo avvio.</summary>
    private bool _forwardingReminded;

    /// <summary>
    /// Ricorda la deviazione ancora attiva sull'account in uso, se c'è.
    /// </summary>
    /// <param name="always">
    /// Se ripeterlo anche se è già stato detto: vale al ritorno dalla pausa, che è il momento
    /// in cui si torna a voler ricevere le chiamate.
    /// </param>
    private void RemindForwardingIfActive(bool always)
    {
        if (!always && _forwardingReminded) return;

        var account = ActiveSipSettings();
        if (account is null || !account.HasForwarding) return;
        if (!_settingsService.Current.ForwardedAccountIds.Contains(account.Id, StringComparer.Ordinal)) return;

        _forwardingReminded = true;

        _announcer.Announce(Announcement.High(
            AnnouncementTexts.ForwardingStillActive(account.ForwardingTarget),
            DateTimeOffset.Now,
            coalesceKey: "forwarding:reminder"));
    }

    /// <summary>
    /// Impostazioni dell'account con cui la postazione lavora adesso.
    /// </summary>
    /// <remarks>
    /// Dal motore e non dall'account predefinito: dopo un cambio di account la
    /// segreteria da chiamare è quella dell'ente su cui si è registrati, non quella con
    /// cui la postazione partirà domani mattina.
    /// </remarks>
    private SipSettings? ActiveSipSettings()
    {
        var attivo = _serviceProvider.GetService<SipAccountSwitcher>()?.ActiveAccountId;
        var accounts = _settingsService.Current.SipAccounts;

        return accounts.FirstOrDefault(a => a.Id == attivo)
               ?? (attivo is null ? null : _settingsService.Current.ActiveSipAccount);
    }

    private void OnVoicemailChanged(object? sender, EventArgs e)
        => Dispatcher.BeginInvoke(() =>
        {
            UpdateVoicemailText();

            // Anche l'icona: con la finestra riposta e' l'unico posto in cui la spia dei
            // messaggi si possa vedere.
            UpdateRegistrationText();
        });

    /// <summary>
    /// Aggiorna la riga della segreteria sotto lo stato della registrazione.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Non parla da sola</b>, come le altre righe di riepilogo: l'avviso dei
    /// messaggi nuovi passa dalla pipeline degli annunci, una volta, e una regione
    /// dinamica lo farebbe ripetere allo screen reader a ogni rinnovo. La riga resta da
    /// leggere con il cursore virtuale, quando la si va a cercare.
    /// </para>
    /// <para>
    /// <b>Sparisce quando non si sa niente.</b> Prima della prima notifica, o su un
    /// centralino che non le manda, una riga «nessun messaggio» affermerebbe una cosa
    /// che nessuno ha detto.
    /// </para>
    /// </remarks>
    private void UpdateVoicemailText()
    {
        if (_voicemail?.Current is not { } stato)
        {
            VoicemailText.Text = string.Empty;
            VoicemailText.Visibility = Visibility.Collapsed;
            return;
        }

        var testo = AnnouncementTexts.VoicemailStatus(stato);

        // Il nome accessibile e' la frase intera, che comincia gia' con «Segreteria»:
        // con un nome fisso lo screen reader direbbe «messaggi in segreteria» e non
        // quanti, cioe' proprio la parte che si e' andati a cercare.
        VoicemailText.Text = testo;
        AutomationProperties.SetName(VoicemailText, testo);
        VoicemailText.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// Entra in una riunione Zoom componendo quello che c'è nel campo di composizione.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Che cosa fa davvero, e perché vale la pena.</b> Alla stessa riunione si
    /// arriva anche componendo il numero telefonico dell'invito: si chiama, si ascolta
    /// un messaggio registrato, si digita l'identificativo, cancelletto, si aspetta, si
    /// digita il codice, cancelletto. È un percorso a ostacoli <b>a tempo e tutto in
    /// ascolto</b>, dove un tono premuto troppo presto si perde e non c'è modo di
    /// sapere a che punto si è. Di qui si entra con una composizione sola.
    /// </para>
    /// <para>
    /// <b>Non introduce una modalità.</b> Appena la riunione risponde è una chiamata
    /// come le altre: attesa, conferenza, toni e riaggancio funzionano con i tasti che
    /// l'operatore già conosce. È anche il motivo per cui il caso più utile — mettere
    /// in conferenza un chiamante telefonico e la riunione, cioè fare da ponte fra la
    /// rete telefonica e Zoom — non richiede niente di nuovo.
    /// </para>
    /// <para>
    /// <b>Il codice d'accesso non resta qui.</b> Viene tolto da ciò che si pronuncia e
    /// si conserva un passo più in basso, in <c>CallSessionManager.DialAsync</c>.
    /// </para>
    /// </remarks>
    private async Task JoinMeetingAsync()
    {
        var digitato = DialerBox.Text.Trim();

        if (digitato.Length == 0)
        {
            // Il comando non puo' indovinare la riunione: dire che cosa manca e in
            // quale campo e' l'unica risposta utile.
            _announcer.Announce(Announcement.CommandResponse(
                "Scrivi prima l'identificativo della riunione nel campo di composizione, "
                + "e se serve il codice dopo un punto",
                DateTimeOffset.Now));
            return;
        }

        string destinazione;

        if (digitato.Contains('@', StringComparison.Ordinal))
        {
            // Indirizzo gia' intero: arriva cosi' quando la riunione e' un contatto in
            // rubrica, che e' il modo piu' comodo di tenere quelle ricorrenti.
            destinazione = digitato;
        }
        else
        {
            var (identificativo, codice) = ZoomRoomConnector.Split(digitato);

            if (!ZoomRoomConnector.TryBuild(
                    identificativo, codice, null, out var composizione, out var errore))
            {
                _announcer.Announce(Announcement.High(
                    errore!, DateTimeOffset.Now, EarconKind.CommandRejected));
                return;
            }

            destinazione = composizione.Dial;
        }

        // Stessa regola della composizione ordinaria: con qualcuno in linea non si
        // compone. Qui pero' si dice, invece di fermarsi in silenzio: chi ha appena
        // scritto un identificativo di undici cifre e preme il tasto ha bisogno di
        // sapere perche' non e' successo niente.
        if (!CurrentActionContext().CanDial)
        {
            _announcer.Announce(Announcement.High(
                "C'e' una conversazione in corso: metti in attesa prima di entrare in riunione",
                DateTimeOffset.Now,
                EarconKind.CommandRejected));
            return;
        }

        // La digitazione e' finita: va dichiarato PRIMA di comporre, altrimenti il
        // riscontro dell'avvio viene scartato insieme all'eco delle cifre. Stessa
        // ragione spiegata per esteso in DialAsync.
        _context.StopTyping();

        _lastDialedNumber = destinazione;
        await _calls.DialAsync(destinazione).ConfigureAwait(true);
        DialerBox.Clear();
    }

    private async Task ToggleAgentLoginAsync()
    {
        var loggedIn = _queueProvider.AgentState.Status != AgentStatus.LoggedOut;
        await _queueProvider.SetAgentLoginAsync(!loggedIn, CancellationToken.None).ConfigureAwait(true);
    }

    private async Task ToggleAgentPauseAsync()
    {
        var paused = _queueProvider.AgentState.Status == AgentStatus.Paused;
        await _queueProvider.SetAgentPausedAsync(!paused, null, CancellationToken.None).ConfigureAwait(true);
    }

    // -----------------------------------------------------------------------
    // Postazione fuori servizio
    // -----------------------------------------------------------------------

    /// <summary>
    /// Mette la postazione fuori servizio, o la riporta in servizio.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Due strade verso il centralino, e servono entrambe.</b> Il rifiuto SIP degli
    /// INVITE è quella che funziona sempre, anche dove l'API non c'è: il centralino
    /// riceve un «non disponibile» in millisecondi e passa il chiamante al collega
    /// successivo. La pausa dell'agente in coda, quando l'API c'è, aggiunge quello che
    /// il rifiuto da solo non può dare — il centralino smette di <b>assegnare</b>
    /// chiamate a questa postazione, invece di assegnarle e vederle rifiutate, e lo
    /// stato compare sul pannello di chi supervisiona il servizio.
    /// </para>
    /// <para>
    /// <b>Se la seconda strada fallisce, la pausa vale lo stesso.</b> Il rifiuto SIP è
    /// già attivo e le chiamate non arrivano più: annullare tutto perché il centralino
    /// non ha risposto lascerebbe l'operatore convinto di essere in pausa mentre il
    /// telefono continua a squillare, che è il modo peggiore di sbagliare qui.
    /// </para>
    /// <para>
    /// <b>Le chiamate in corso non si toccano.</b> Mettersi in pausa significa non
    /// prenderne di nuove, non far cadere quella che si ha in mano: chi preme il tasto
    /// mentre sta parlando sta preparando la fine del turno, non chiudendo la
    /// conversazione.
    /// </para>
    /// </remarks>
    private async Task ToggleServicePauseAsync()
    {
        var now = DateTimeOffset.Now;
        var entrando = !_duty.IsPaused;

        // La durata si legge PRIMA di uscire dalla pausa: dopo, l'orologio e' gia'
        // azzerato e l'annuncio direbbe "pausa durata zero secondi".
        var durata = entrando ? TimeSpan.Zero : _duty.CurrentPause(now);

        if (entrando) _duty.Pause(now);
        else _duty.Resume(now);

        _telephony.SetDoNotDisturb(entrando);
        ApplyPausedState(entrando);

        _log.LogInformation(
            "Postazione {Stato} dall'operatore. Chiamate attive {Attive}, in attesa {Attesa}",
            entrando ? "fuori servizio" : "in servizio",
            _calls.LiveCalls.Count,
            _calls.HeldCalls.Count);

        var tasto = LocalKeyName(_hotkeys, HotkeyCommand.ToggleServicePause, "Control Alt Pausa");

        _announcer.Announce(Announcement.Critical(
            entrando
                ? AnnouncementTexts.ServicePauseStarted(tasto)
                : AnnouncementTexts.ServicePauseEnded(durata),
            now,
            entrando ? EarconKind.RegistrationLost : EarconKind.RegistrationRestored,
            coalesceKey: "duty:pause",
            braille: entrando ? "FUORI SERVIZIO" : "in servizio"));

        // Tornando in servizio si torna a voler ricevere le chiamate: e' il momento in cui
        // una deviazione dimenticata fa piu' danno.
        if (!entrando) RemindForwardingIfActive(always: true);

        // La coda per ultima: il rifiuto SIP e' gia' attivo e l'operatore e' gia' stato
        // avvisato, quindi un centralino lento non ritarda ne' l'effetto ne' l'annuncio.
        await SyncQueueAgentPauseAsync(entrando).ConfigureAwait(true);
    }

    /// <summary>
    /// Allinea allo stato della postazione anche la pausa dell'agente in coda.
    /// </summary>
    /// <param name="paused">Se la postazione è andata in pausa.</param>
    /// <remarks>
    /// Silenzioso quando il collegamento al centralino non c'è: il connettore inerte
    /// accetta la richiesta e non fa nulla, ed è il comportamento giusto — la pausa
    /// della postazione non dipende dall'API, e segnalare un errore su una funzione
    /// che non è stata chiesta trasformerebbe una configurazione legittima in un
    /// guasto apparente.
    /// </remarks>
    private async Task SyncQueueAgentPauseAsync(bool paused)
    {
        try
        {
            await _queueProvider
                .SetAgentPausedAsync(paused, null, CancellationToken.None)
                .ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Allineamento della pausa agente sul centralino non riuscito");

            _announcer.Announce(Announcement.High(
                "Il centralino non ha registrato la pausa in coda. Le chiamate entranti vengono comunque "
                + "rifiutate da BlindPhone",
                DateTimeOffset.Now,
                coalesceKey: "duty:pause:queue"));
        }
    }

    /// <summary>
    /// Riflette nella finestra lo stato di postazione fuori servizio.
    /// </summary>
    /// <param name="paused">Se la postazione è in pausa.</param>
    /// <remarks>
    /// <para>
    /// <b>Il campo di composizione si blocca invece di sparire.</b> Un campo che
    /// scompare toglie un punto di riferimento a chi naviga a tastiera e cambia il
    /// numero di tabulazioni per arrivare altrove; un campo che resta e non accetta
    /// testo si trova dove è sempre stato e può spiegare da sé perché non scrive.
    /// </para>
    /// <para>
    /// Il pulsante di chiamata si disabilita davvero, e non solo per coerenza: è
    /// l'unico modo per cui uno screen reader lo annunci come non disponibile invece di
    /// lasciar premere qualcosa che non farà nulla.
    /// </para>
    /// </remarks>
    private void ApplyPausedState(bool paused)
    {
        UpdateDialerAvailability();
        DialButton.IsEnabled = !paused;

        // Il testo di aiuto del campo cambia con lo stato: chi ci arriva con il cursore
        // deve sentire perche' non scrive, senza dover premere un tasto per scoprirlo.
        AutomationProperties.SetHelpText(DialerBox, paused
            ? "Campo bloccato: la postazione e' fuori servizio e non accetta chiamate. "
              + $"Premi {LocalKeyName(_hotkeys, HotkeyCommand.ToggleServicePause, "Control Alt Pausa")} "
              + "per tornare in servizio."
            : _dialerHelpText);

        // IL PULSANTE VA RISCRITTO QUI, e prima non succedeva.
        //
        // Si aggiornava soltanto dentro UpdateStatus, che gira alle transizioni di
        // chiamata e agli aggiornamenti di coda: su una postazione ferma, con l'API
        // del centralino disattivata, non girava affatto. L'operatore premeva la
        // pausa, sentiva l'annuncio, vedeva la fascia diventare rossa — e sul
        // pulsante restava la tazza, come se il comando non fosse arrivato.
        UpdateServicePauseButton();

        UpdateServiceClock(DateTimeOffset.Now);

        // La fascia dice FUORI SERVIZIO, se non c'e' una chiamata che ha la precedenza.
        UpdateStatusBand(DateTimeOffset.Now);

        // Porta la pausa sul suggerimento dell'icona nell'area di notifica.
        UpdateRegistrationText();
    }

    // -----------------------------------------------------------------------
    // La fascia di stato della chiamata
    // -----------------------------------------------------------------------

    /// <summary>Stato mostrato adesso dalla fascia; <c>null</c> prima della prima volta.</summary>
    private LineStatus? _bandStatus;

    /// <summary>Storyboard del lampeggio della fascia, tenuto per poterlo fermare.</summary>
    private Storyboard? _bandFlash;

    /// <summary>Fotografia dello stato da cui dipende la fascia.</summary>
    /// <remarks>
    /// Chi aspetta si conta con <c>WaitingCalls</c> e non con <c>HeldCalls</c>: il
    /// chiamante parcheggiato dentro un trasferimento sta aspettando quanto quello in
    /// attesa, e per tutta la procedura la fascia avrebbe detto LIBERO.
    /// </remarks>
    private LineStatusContext CurrentLineStatusContext() => new(
        HasRingingCall: _calls.RingingCall is not null,
        IsTalking: _calls.IsTalking,
        HasOutgoingCall: _calls.OutgoingCall is not null,
        WaitingCount: _calls.WaitingCalls.Count,
        IsServicePaused: _duty.IsPaused);

    /// <summary>
    /// Riallinea la fascia allo stato della postazione e ne fa avanzare il cronometro.
    /// </summary>
    /// <param name="now">Istante corrente.</param>
    /// <remarks>
    /// <para>
    /// <b>Segue lo stato, non gli eventi.</b> Gli avvisi di prima si accendevano
    /// all'arrivo di una chiamata e si spegnevano altrove, e avevano cinque modi di
    /// restare accesi a vuoto — risposta, rifiuto, rinuncia del chiamante, caduta, cambio
    /// di chiamata in squillo. Qui ogni volta si ricalcola lo stato da capo con
    /// <see cref="LineStatusCatalog.Resolve"/>: la fascia non può dire una cosa che non
    /// è più vera, come la suoneria, che segue la stessa regola
    /// (<c>CallSessionManager.SyncRinger</c>).
    /// </para>
    /// <para>
    /// <b>Colori, parola e lampeggio si toccano solo quando lo stato cambia.</b> Il metodo
    /// gira una volta al secondo per il cronometro e a ogni aggiornamento della coda: far
    /// ripartire l'animazione ogni volta la bloccherebbe sul primo fotogramma.
    /// </para>
    /// <para>
    /// I colori si agganciano alle chiavi del tema per nome, come con
    /// <c>DynamicResource</c>: cambiando tema a programma aperto la fascia si ridipinge
    /// con gli altri elementi, e in contrasto elevato prende i colori di Windows.
    /// </para>
    /// </remarks>
    private void UpdateStatusBand(DateTimeOffset now)
    {
        var status = LineStatusCatalog.Resolve(CurrentLineStatusContext());

        if (status != _bandStatus)
        {
            _bandStatus = status;

            var face = LineStatusCatalog.Face(status);

            StatusBandWord.Text = face.Word;
            StatusBandIcon.Text = face.Icon;
            AutomationProperties.SetName(StatusBandWord, face.AccessibleName);

            var (fondo, testo) = status switch
            {
                LineStatus.Ringing => ("LineRingingBrush", "LineAlertTextBrush"),
                LineStatus.Talking => ("LineTalkingBrush", "LineAlertTextBrush"),
                LineStatus.OnHold => ("LineHoldBrush", "LineAlertTextBrush"),
                LineStatus.OutOfService => ("LineOutOfServiceBrush", "LineAlertTextBrush"),
                _ => ("HeaderBrush", "TextBrush"),
            };

            StatusBand.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, fondo);
            StatusBandContent.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, testo);

            if (face.Flashes) StartBandFlash();
            else StopBandFlash();
        }

        var cronometro = LineStatusCatalog.Elapsed(
            status,
            now,
            ringing: _calls.RingingCall,
            active: _calls.ActiveCall,
            conferenced: _calls.ConferencedCalls,
            waiting: _calls.WaitingCalls,
            currentPause: _duty.CurrentPause(now));

        if (StatusBandTimer.Text != cronometro) StatusBandTimer.Text = cronometro;
    }

    /// <summary>Avvia il lampeggio della fascia.</summary>
    /// <remarks>
    /// La cadenza e la scelta di animare l'opacità sono spiegate accanto allo
    /// storyboard, in MainWindow.xaml: restano sotto i tre lampeggi al secondo che le
    /// linee guida sulle crisi fotosensibili fissano come tetto.
    /// </remarks>
    private void StartBandFlash()
    {
        if (_bandFlash is not null) return;
        if (TryFindResource("BannerFlash") is not Storyboard storyboard) return;

        _bandFlash = storyboard;
        storyboard.Begin(StatusBand, isControllable: true);
    }

    /// <summary>Ferma il lampeggio e riporta la fascia a piena opacità.</summary>
    /// <remarks>
    /// Senza il ripristino esplicito la fascia resterebbe all'opacità in cui
    /// l'animazione è stata fermata: sbiadita, cioè con un contrasto più basso di quello
    /// dichiarato nei temi, fino al prossimo squillo.
    /// </remarks>
    private void StopBandFlash()
    {
        _bandFlash?.Stop(StatusBand);
        _bandFlash = null;

        StatusBand.Opacity = 1.0;
    }

    /// <summary>
    /// Mostra o toglie la riga con chi sta chiamando, nella scheda della chiamata.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Il testo si riscrive comunque: una seconda chiamata che comincia a squillare
    /// mentre la prima è ancora lì prende il posto della prima appena quella viene
    /// risposta, e il nome deve seguirla.
    /// </para>
    /// <para>
    /// È l'unica riga della scheda che compare e scompare. Sta dentro la scheda, sotto
    /// la fascia, e sposta soltanto quello che nella scheda viene dopo: la fascia resta
    /// dov'è, e con lei la coda, i colleghi e il campo di composizione.
    /// </para>
    /// </remarks>
    private void UpdateIncomingCallText()
    {
        var ringing = _calls.RingingCall;

        if (ringing is null)
        {
            if (IncomingCallText.Visibility != Visibility.Collapsed) IncomingCallText.Visibility = Visibility.Collapsed;
            return;
        }

        IncomingCallText.Text = CallBoardTexts.IncomingCall(
            ringing.RemoteParty, ringing.QueueName, ringing.IsTransferRebound);
        IncomingCallText.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// Riflette sul pulsante della pausa lo stato del turno.
    /// </summary>
    /// <remarks>
    /// Il pulsante dice l'azione che si può fare adesso e non lo stato in cui ci si
    /// trova — «Pausa» quando si è in servizio, «Torna in servizio» quando si è
    /// fuori — come tutti gli altri pulsanti del prodotto. Lo stato lo raccontano
    /// l'orologio accanto, che in pausa cambia forma, e la fascia della chiamata, che
    /// diventa rossa e dice FUORI SERVIZIO.
    /// </remarks>
    private void UpdateServicePauseButton()
    {
        var descrittore = CallActionCatalog.ServicePauseButton(_duty.IsPaused);
        var tasto = LocalKeyName(_hotkeys, HotkeyCommand.ToggleServicePause, "Control Alt Pausa");

        // Stessa composizione dei pulsanti della barra: il pittogramma vuole la
        // famiglia dei caratteri di icone, la parola quella del testo.
        ServicePauseButton.Content = BuildCommandContent(descrittore, VisibleHotkeyFor(descrittore.Action));
        ServicePauseButton.ToolTip = $"{descrittore.Description}.\nScorciatoia: {tasto}";

        AutomationProperties.SetName(ServicePauseButton, descrittore.Label);
        AutomationProperties.SetHelpText(
            ServicePauseButton, $"{descrittore.Description}. Scorciatoia da tastiera: {tasto}");
    }

    private async void OnServicePauseButtonClick(object sender, RoutedEventArgs e)
    {
        _log.LogInformation("Comando dal pulsante {Action}", CallAction.ServicePauseOn);
        await ExecuteCommandAsync(HotkeyCommand.ToggleServicePause, CommandOrigin.Button).ConfigureAwait(true);
    }

    /// <summary>
    /// Indica se un tasto, con questi modificatori, sarebbe finito nel campo di
    /// composizione.
    /// </summary>
    /// <param name="keyName">Nome tecnico del tasto.</param>
    /// <param name="modifiers">Modificatori premuti.</param>
    /// <remarks>
    /// Lettere e cifre, riga superiore e tastierino. Maiusc è ammesso perché fa parte
    /// del digitare; Control e Alt no, perché con quelli si compongono i comandi, che
    /// in pausa devono continuare a funzionare.
    /// </remarks>
    private static bool IsTypingKey(string keyName, HotkeyModifiers modifiers)
    {
        if (modifiers is not (HotkeyModifiers.None or HotkeyModifiers.Shift)) return false;
        if (keyName.Length == 1 && char.IsAsciiLetter(keyName[0])) return true;
        if (keyName.Length == 2 && keyName[0] == 'D' && char.IsAsciiDigit(keyName[1])) return true;

        return keyName.StartsWith("NumPad", StringComparison.Ordinal) && keyName.Length == 7;
    }

    /// <summary>Spiega perché la tastiera non scrive.</summary>
    /// <remarks>
    /// Si accorpa su una chiave propria: chi non se ne accorge digita un numero intero
    /// prima di fermarsi, e senza accorpamento sentirebbe la stessa frase dieci volte
    /// di seguito, sovrapposta a se stessa.
    /// </remarks>
    private void AnnouncePausedTyping()
    {
        var now = DateTimeOffset.Now;
        var tasto = LocalKeyName(_hotkeys, HotkeyCommand.ToggleServicePause, "Control Alt Pausa");

        _announcer.Announce(Announcement.High(
            AnnouncementTexts.TypingWhilePaused(_duty.CurrentPause(now), tasto),
            now,
            EarconKind.CommandRejected,
            coalesceKey: "duty:typing"));
    }

    /// <summary>
    /// Invio sull'elenco della coda: preleva la chiamata su cui si trova il cursore.
    /// </summary>
    /// <remarks>
    /// <para>
    /// È un gesto <b>contestuale</b> e non una scorciatoia del profilo, perché Invio
    /// ha già un significato altrove: nel campo di composizione compone il numero.
    /// Assegnarlo nel profilo lo renderebbe un tasto solo per tutta la finestra, e
    /// uno dei due usi dovrebbe sparire. Legato alla lista, ciascuno vale dove il
    /// cursore si trova, che è anche il modo in cui la scheda dei tasti lo descrive.
    /// </para>
    /// <para>
    /// Basta il <c>KeyDown</c> che risale dalla riga: a differenza della
    /// <see cref="System.Windows.Controls.DataGrid"/> dei contatti proposti, la
    /// <see cref="System.Windows.Controls.ListView"/> non consuma Invio per conto
    /// suo, quindi non serve intercettare la fase di anteprima.
    /// </para>
    /// </remarks>
    private void OnQueueListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;

        e.Handled = true;

        // Si passa da ExecuteCommandAsync invece di chiamare il metodo direttamente:
        // il comando lascia cosi' la stessa riga di registro e ricade nella stessa
        // rete di protezione degli errori qualunque sia il tasto che lo ha invocato.
        // Chiamarlo qui di lato significherebbe che un'eccezione del connettore, che
        // per la combinazione assegnata diventa "il comando non e' riuscito", da
        // questa strada chiuderebbe l'applicazione.
        _ = ExecuteCommandAsync(HotkeyCommand.PickSelectedQueueCall, CommandOrigin.Keyboard);
    }

    private async Task PickSelectedQueueCallAsync()
    {
        if (!_queueProvider.Capabilities.CanPickSpecificCall)
        {
            // Si dice perche' non si puo', invece di lasciare un comando muto: e' la
            // differenza fra un limite noto e un difetto apparente.
            _announcer.Announce(Announcement.CommandResponse(
                "Il centralino non consente di prelevare una chiamata specifica dalla coda",
                DateTimeOffset.Now));
            return;
        }

        if (QueueList.SelectedItem is not QueueRow row)
        {
            // Stessa regola: senza riscontro, "non c'e' niente da prelevare" e
            // "il prelievo e' fallito in silenzio" sarebbero la stessa cosa, e la
            // reazione sarebbe premere di nuovo. Le due frasi si distinguono perche'
            // le due situazioni si risolvono in modo diverso: una si aspetta, l'altra
            // si risolve scendendo con le frecce su una riga.
            _announcer.Announce(Announcement.CommandResponse(
                _queueRows.Count == 0 ? "Elenco coda vuoto" : "Nessuna chiamata selezionata",
                DateTimeOffset.Now));
            return;
        }

        // Si annuncia la richiesta, non solo il suo esito. Il prelievo e' un
        // trasferimento cieco verso il proprio interno: fra la pressione del tasto e
        // lo squillo passa un giro di rete, e in quel silenzio l'operatore non
        // saprebbe se il tasto e' stato raccolto. La frase e' breve di proposito,
        // perche' l'annuncio della chiamata entrante le arriva sopra subito dopo.
        _announcer.Announce(Announcement.CommandResponse("Prelievo in corso", DateTimeOffset.Now));

        var picked = await _queueProvider.PickCallAsync(row.Id, CancellationToken.None).ConfigureAwait(true);

        if (!picked)
        {
            _announcer.Announce(Announcement.CommandResponse("Prelievo non riuscito", DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
        }
    }

    // -----------------------------------------------------------------------
    // Link di chiamata
    // -----------------------------------------------------------------------

    /// <summary>
    /// Mette nel campo di composizione il numero di un link <c>tel:</c>, <c>sip:</c> o
    /// <c>callto:</c> cliccato in un gestionale, in una pagina o in un messaggio.
    /// </summary>
    /// <param name="raw">Link così come è arrivato sulla riga di comando.</param>
    /// <remarks>
    /// <para>
    /// <b>Il link non compone, e questa è la regola da cui dipende tutto il resto.</b>
    /// Chiunque può scrivere una pagina con un link di chiamata, e una pagina può far
    /// aprire un link senza che nessuno lo clicchi. Se il link componesse, una pagina
    /// web potrebbe far partire telefonate dal centralino dell'ente — verso numeri a
    /// pagamento, verso chiunque — e su un posto operatore la telefonata partirebbe
    /// con l'operatore in linea con qualcun altro. Il numero va nel campo, la voce lo
    /// legge, e Invio lo preme l'operatore dopo averlo sentito.
    /// </para>
    /// <para>
    /// <b>Il campo si comporta come se il numero fosse stato digitato.</b> Durante un
    /// trasferimento diventa la destinazione, con qualcuno in linea Invio non compone:
    /// sono le regole del campo, e il link non ne ha di sue. In particolare <b>non
    /// mette in attesa nessuno</b>: chi è in conversazione lo resta, e l'annuncio dice
    /// quale tasto premere se vuole chiamare il numero del link.
    /// </para>
    /// <para>
    /// <b>Dove il campo è bloccato, il link non entra.</b> In pausa e, in modalità
    /// semplificata, mentre squilla una chiamata il campo non accetta testo per ragioni
    /// che valgono anche per un numero arrivato da fuori; il link lo dice e spiega
    /// come procedere invece di aggirare il blocco.
    /// </para>
    /// <para>
    /// <b>Il registro non porta il numero.</b> Dice da che schema arriva il link e che
    /// cosa ne è stato: è quello che serve davanti a «ho cliccato e non è successo
    /// niente», e un numero di telefono preso da una pratica è un dato personale che il
    /// registro non ha bisogno di conservare.
    /// </para>
    /// </remarks>
    public void ReceiveCallLink(string raw)
    {
        var now = DateTimeOffset.Now;

        // La finestra viene davanti in ogni caso, anche se il link va scartato:
        // l'operatore ha appena cliccato, e deve sentire la risposta dal programma che
        // l'ha data, con il cursore li' dove puo' fare qualcosa.
        var primoPiano = RestoreWindow(null, out var modale);

        if (!CallLinkParser.TryParse(raw, out var link, out var errore))
        {
            _log.LogWarning("Link di chiamata scartato: {Motivo}", errore);
            _announcer.Announce(Announcement.High(
                CallLinkTexts.Rejected(errore!), now, EarconKind.CommandRejected, coalesceKey: "link:chiamata"));
            return;
        }

        if (_duty.IsPaused)
        {
            _log.LogInformation("Link di chiamata {Schema} non usato: postazione in pausa", link!.Scheme);
            _announcer.Announce(Announcement.High(
                CallLinkTexts.WhilePaused(LocalKeyName(_hotkeys, HotkeyCommand.ToggleServicePause, "Control Alt Pausa")),
                now,
                EarconKind.CommandRejected,
                coalesceKey: "link:chiamata"));
            return;
        }

        if (IsSimplifiedMode && _calls.RingingCall is not null)
        {
            _log.LogInformation("Link di chiamata {Schema} non usato: chiamata entrante in modalita' semplificata", link!.Scheme);
            _announcer.Announce(Announcement.High(
                CallLinkTexts.WhileRinging(), now, EarconKind.CommandRejected, coalesceKey: "link:chiamata"));
            return;
        }

        // Il proprio centralino si riconosce sia dal dominio sia dal registrar: in
        // molti enti il link del gestionale usa il nome del server, non il dominio.
        var account = _settingsService.Current.ActiveSipAccount;
        var campo = link!.Dial([account.Domain, account.EffectiveRegistrar]);

        DialerBox.Text = campo;

        // L'assegnazione qui sopra passa dal gestore della digitazione, che dichiara
        // l'operatore al lavoro sul campo e zittisce per qualche secondo gli annunci
        // non critici: compreso quello che legge il numero, che e' il solo modo di
        // sapere che cosa e' arrivato. Il link non e' una battitura e va detto subito.
        //
        // La ricerca in rubrica che lo stesso gestore ha messo in coda si annulla per
        // la ragione opposta: un terzo di secondo dopo direbbe «nessun contatto» o
        // «tre voci su questo interno» sopra il numero ancora in lettura.
        _context.StopTyping();
        CancelSuggestionSearch();
        HideSuggestions();

        DialerBox.Focus();
        DialerBox.CaretIndex = DialerBox.Text.Length;

        var effetto = CallLinkTexts.EffectOf(CurrentActionContext(), IsSimplifiedMode);

        _log.LogInformation(
            "Link di chiamata {Schema} messo nel campo di composizione, primo piano {PrimoPiano}: Invio -> {Effetto}",
            link.Scheme, primoPiano ? "ottenuto" : "negato", effetto);

        var testo = CallLinkTexts.Inserted(
            campo,
            link.Extension,
            effetto,
            _settingsService.Current.Accessibility.DigitGrouping,
            LocalKeyName(_hotkeys, HotkeyCommand.ToggleHold, "F4"),
            _transferOptions.TransferKeyName);

        // Con una finestra modale aperta il numero e' nel campo, ma la postazione non
        // accetta tasti finche' la modale non si chiude: va detto quella, non il primo
        // piano negato, che rimanderebbe a un tasto che riporta di nuovo alla modale.
        if (modale is not null)
        {
            testo = $"{testo}. {AvvisoFinestraModale.PerLaPostazione(modale.Title)}";
        }
        else if (!primoPiano)
        {
            testo = CallLinkTexts.WithForegroundDenied(
                testo, _hotkeys.Get(HotkeyCommand.ShowWindow, HotkeyScope.Global)?.SpeechText);
        }

        _announcer.Announce(Announcement.CommandResponse(testo, now, CallLinkTexts.Braille(campo)));
    }

    // -----------------------------------------------------------------------
    // Composizione
    // -----------------------------------------------------------------------

    /// <summary>
    /// Freccia giù dal campo di composizione: scende fra i contatti proposti.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Va intercettata in anteprima, e la ragione è che altrimenti non arriva.</b>
    /// Una casella di testo tratta le frecce verticali come spostamento del cursore e
    /// dichiara l'evento gestito nel proprio gestore di classe, che WPF esegue
    /// <i>prima</i> di quelli agganciati alla singola casella. Il ramo che stava in
    /// <c>KeyDown</c> non veniva mai eseguito: misurato in laboratorio, su una casella
    /// di testo <c>PreviewKeyDown</c> riceve Giù e Invio, <c>KeyDown</c> riceve solo
    /// Invio.
    /// </para>
    /// <para>
    /// Il sintomo per l'operatore era doversi spostare con due tabulazioni — una per
    /// il pulsante Chiama, una per l'elenco — invece che con la freccia. Invio
    /// continua a vivere in <c>KeyDown</c> perché lì arriva, e spostarlo qui non
    /// servirebbe a niente.
    /// </para>
    /// <para>
    /// <b>Se la ricerca è ancora in attesa, prima si completa.</b> L'elenco compare
    /// dopo un terzo di secondo dall'ultima lettera digitata: chi scrive in fretta e
    /// preme subito la freccia troverebbe l'elenco vuoto e resterebbe fermo. È lo
    /// stesso motivo per cui Invio fa la stessa cosa.
    /// </para>
    /// </remarks>
    private async void OnDialerPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Down) return;

        e.Handled = true;

        await FlushPendingSuggestionSearchAsync().ConfigureAwait(true);

        if (_suggestions.Count == 0) return;

        GridNavigation.FocusCell(SuggestionsGrid, Math.Max(SuggestionsGrid.SelectedIndex, 0));
    }

    private async void OnDialerKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;

        e.Handled = true;

        if (_pendingWaitRedirect is { } attesa)
        {
            await CompleteWaitRedirectAsync(attesa).ConfigureAwait(true);
            return;
        }

        await FlushPendingSuggestionSearchAsync().ConfigureAwait(true);
        await DialAsync().ConfigureAwait(true);
    }

    private async void OnDialClick(object sender, RoutedEventArgs e)
    {
        await FlushPendingSuggestionSearchAsync().ConfigureAwait(true);
        await DialAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Completa subito una ricerca del nominativo ancora in attesa.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Si compone prima che sia scaduto il conto alla rovescia: senza questo si
    /// comporrebbero le lettere digitate. Chi scrive un nome in fretta e preme
    /// subito Invio deve ottenere lo stesso risultato di chi aspetta, altrimenti la
    /// funzione è affidabile solo per chi digita piano.
    /// </para>
    /// <para>
    /// Senza annuncio: il conteggio dei risultati sarebbe seguito immediatamente da
    /// "chiamata a ...", e la prima frase non farebbe che ritardare la seconda.
    /// </para>
    /// </remarks>
    private async Task FlushPendingSuggestionSearchAsync()
    {
        if (!_suggestionTimer.IsEnabled) return;

        _suggestionTimer.Stop();
        await RunSuggestionSearchAsync(announce: false).ConfigureAwait(true);
    }

    /// <summary>
    /// Annulla la ricerca del nominativo o dell'interno, in attesa o già avviata.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Serve nell'istante in cui si compone o si trasferisce: da quel momento la
    /// risposta della ricerca non interessa più a nessuno, e l'annuncio «Mario Rossi»
    /// arriverebbe sopra «Chiamata a…», che è il solo riscontro dell'avvio.
    /// </para>
    /// <para>
    /// Con i nomi non c'era il problema, perché il campo si riempie a tasti e
    /// Invio completa la ricerca prima di comporre. Con le cifre il campo può essere
    /// riempito dal programma — la ricomposizione di un numero dalle ultime chiamate —
    /// e comporre subito: il conto alla rovescia restava acceso mentre la chiamata
    /// partiva, e allo scadere cercava e parlava.
    /// </para>
    /// </remarks>
    private void CancelSuggestionSearch()
    {
        _suggestionTimer.Stop();
        _suggestionSearch?.Cancel();
    }

    private async Task DialAsync()
    {
        var destination = CurrentDestination();
        if (string.IsNullOrWhiteSpace(destination)) return;

        // In modalita' trasferimento Invio TRASFERISCE SUBITO, alla cieca, senza
        // attese e senza conferme.
        //
        // E' la scelta che rende praticabile lo smaltimento di una coda: digita,
        // Invio, avanti il prossimo. I due gesti restano distinti e non ambigui —
        // Invio manda la chiamata, il tasto di trasferimento chiama prima l'interno
        // per annunciarla — e nessuno dei due dipende piu' dalla velocita' con cui
        // si preme due volte.
        if (_transfer.Phase == TransferPhase.EnteringDestination)
        {
            // Si dichiara conclusa la digitazione PRIMA di trasferire, e non e' un
            // dettaglio di ordine.
            //
            // Durante la digitazione gli annunci sotto la priorita' critica vengono
            // soppressi, perche' l'eco delle cifre ha la precedenza. Ma il campo
            // contiene ancora il numero appena scritto nel momento in cui il
            // trasferimento parte, quindi la conferma "trasferimento cieco a ...
            // inviato" finiva scartata proprio li'. Il registro l'ha mostrato:
            //
            //   DBG AnnouncementService  Annuncio scartato (OperatorTyping):
            //       Trasferimento cieco a tre, quattro, nove, ... inviato
            //
            // Su questo percorso quella frase e' l'UNICO riscontro che esiste: si
            // sono tolte tutte le conferme preventive per guadagnare velocita', e
            // perdere anche quella lascia l'operatore senza sapere se e dove la
            // chiamata sia andata.
            _context.StopTyping();
            CancelSuggestionSearch();

            // Il campo si svuota solo se il trasferimento e' partito: un numero vietato
            // dalle regole dell'account resta li', da correggere, mentre la voce dice perche'.
            if (await _transfer.BlindTransferNowAsync(destination).ConfigureAwait(true)) DialerBox.Clear();
            return;
        }

        // CON QUALCUNO IN LINEA NON SI COMPONE, E INVIO NON FA NIENTE.
        //
        // E' il caso dell'operatore che ha il chiamante in linea, digita l'interno a
        // cui vuole passarlo e preme Invio invece del tasto di trasferimento. In
        // modalita' standard Invio non e' il tasto del trasferimento — lo e' in
        // modalita' semplificata — quindi finiva qui, e qui si componeva: partiva una
        // seconda chiamata in parallelo mentre il chiamante restava in linea, perche'
        // comporre non mette in attesa nessuno.
        //
        // Il danno non e' la seconda linea, e' che non si sente. L'unico riscontro
        // era "Chiamata a 4021", che a chi si aspettava un trasferimento verso il 4021
        // suona come una conferma: l'operatore lo scopriva dal chiamante che
        // protestava, non dal programma.
        //
        // Il tasto viene consumato dal gestore che porta qui, quindi la pressione non
        // prosegue altrove: si ferma, in silenzio, come chiesto. La riga di registro
        // resta perche' "ho premuto e non e' successo niente" dev'essere una domanda
        // con risposta.
        //
        // Con la chiamata IN ATTESA si compone eccome: e' la strada per procurarsi la
        // seconda chiamata di una conferenza. La regola sta in CallActionContext.CanDial.
        if (!CurrentActionContext().CanDial)
        {
            _log.LogDebug(
                "Composizione ignorata: c'e' una conversazione in corso. "
                + "Per passare il chiamante si usa il tasto di trasferimento");
            return;
        }

        // Stessa ragione del ramo del trasferimento, che sta poche righe sopra: la
        // digitazione e' finita nell'istante in cui si preme Invio, e va dichiarato
        // PRIMA di comporre. Il campo contiene ancora il testo mentre la chiamata
        // parte, quindi "chiamata a ..." — che e' il solo riscontro dell'avvio —
        // finirebbe scartato per OperatorTyping insieme a tutto il resto.
        _context.StopTyping();
        CancelSuggestionSearch();

        // Vuoto se le regole dell'account vietano il numero: il divieto e' gia' stato detto,
        // e il numero resta nel campo da correggere invece di diventare «l'ultimo chiamato».
        if ((await _calls.DialAsync(destination).ConfigureAwait(true)).Length == 0) return;

        _lastDialedNumber = destination;
        DialerBox.Clear();

        // Si ripete a ogni composizione, non solo all'avvio: senza, l'operatore
        // sente "chiamata a duecento" e resta ad aspettare una risposta che non
        // puo' arrivare, senza capire perche'.
        if (_telephony.IsSimulated)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Chiamata simulata: nessuna telefonata e' partita. Configura l'account SIP.",
                DateTimeOffset.Now));
        }
    }

    /// <summary>
    /// Segnala alla pipeline che l'operatore sta digitando, per sospendere gli
    /// annunci non critici.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Durante la composizione l'eco delle cifre ha la precedenza: un annuncio di
    /// coda che si sovrappone alla lettura delle cifre fa perdere il filo e produce
    /// numeri sbagliati.
    /// </para>
    /// <para>
    /// <b>Si dichiara la battitura, non il contenuto del campo.</b> Prima qui si
    /// accendeva un interruttore quando la casella conteneva del testo, e restava
    /// acceso finché qualcuno non la svuotava: il numero rimasto dal trasferimento
    /// precedente zittiva la postazione per minuti interi. La battitura scade da sé,
    /// il contenuto no.
    /// </para>
    /// </remarks>
    private void OnDialerTextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        // Il campo svuotato e' un gesto esplicito e vale come fine della composizione:
        // non c'e' nessuna cifra da proteggere, e aspettare la scadenza ritarderebbe
        // il primo annuncio senza motivo.
        if (string.IsNullOrEmpty(DialerBox.Text)) _context.StopTyping();
        else _context.NoteTyping(DateTimeOffset.Now);

        if (_transfer.Phase == TransferPhase.EnteringDestination)
        {
            _ = _transfer.SetDestinationAsync(DialerBox.Text.Trim());
        }

        // I due pulsanti del trasferimento esistono solo quando c'e' una destinazione
        // verso cui trasferire: compaiono alla prima cifra e spariscono se il campo
        // viene svuotato.
        UpdateCommandBar();

        // Ogni battitura riavvia il conto alla rovescia: la ricerca parte quando
        // l'operatore smette di digitare, non mentre digita.
        _suggestionTimer.Stop();

        if (!LooksLikeName(DialerBox.Text) && !ExtensionSearch.IsExtensionQuery(DialerBox.Text))
        {
            HideSuggestions();
            return;
        }

        _suggestionTimer.Start();
    }

    // -----------------------------------------------------------------------
    // Ricerca del nominativo dal campo di composizione
    // -----------------------------------------------------------------------

    /// <summary>
    /// Distingue un nome da cercare da un numero da comporre.
    /// </summary>
    /// <param name="text">Testo del campo di composizione.</param>
    /// <remarks>
    /// <para>
    /// La regola è la più semplice che si possa tenere a mente senza guardare lo
    /// schermo: se ci sono lettere è un nome, se ci sono solo cifre è un numero.
    /// </para>
    /// <para>
    /// <b>Un numero si cerca comunque, ma per uguaglianza.</b> Un nome si cerca per
    /// frammenti; un numero di sole cifre viene confrontato per intero con gli
    /// interni in rubrica — vedi <see cref="ExtensionSearch"/> — e l'elenco compare
    /// solo se qualcuno ha proprio quell'interno. Per questo non intralcia chi digita
    /// una destinazione di trasferimento: finché le cifre non formano un interno
    /// esistente il campo si comporta come sempre.
    /// </para>
    /// </remarks>
    private static bool LooksLikeName(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length >= 2 && trimmed.Any(char.IsLetter);
    }

    /// <summary>
    /// Cerca in rubrica il nome o l'interno digitato e aggiorna l'elenco dei contatti proposti.
    /// </summary>
    /// <param name="announce">Se annunciare l'esito della ricerca.</param>
    /// <remarks>
    /// Le due ricerche hanno regole opposte e non vanno confuse: il nome si cerca per
    /// frammenti, l'interno per uguaglianza esatta. Qui sta solo la scelta di quale
    /// usare; la regola dell'interno è in <see cref="ExtensionSearch"/>.
    /// </remarks>
    private async Task RunSuggestionSearchAsync(bool announce = true)
    {
        var query = DialerBox.Text.Trim();
        var byExtension = ExtensionSearch.IsExtensionQuery(query);

        if (!byExtension && !LooksLikeName(query))
        {
            HideSuggestions();
            return;
        }

        // Una ricerca precedente ancora in corso viene annullata: i risultati di una
        // query obsoleta arriverebbero dopo quelli buoni e proporrebbero contatti
        // che l'operatore non sta piu' cercando.
        if (_suggestionSearch is not null) await _suggestionSearch.CancelAsync().ConfigureAwait(true);

        _suggestionSearch?.Dispose();
        _suggestionSearch = new CancellationTokenSource();
        var token = _suggestionSearch.Token;

        // Ogni voce porta il numero con cui verra' proposta. Per il nome e' quello
        // scelto da DialableNumber; per l'interno e' l'interno digitato, e non un
        // altro recapito della stessa voce: chi ha scritto 4021 e scende nell'elenco
        // deve trovare 4021 sotto ogni riga, non il cellulare della persona.
        List<(Contact Contact, string? Number)> found;

        try
        {
            if (byExtension)
            {
                var matches = await ExtensionSearch
                    .FindAsync(_contacts, query, MaxSuggestions + 1, token)
                    .ConfigureAwait(true);

                found = [.. matches.Select(m => (m.Contact, (string?)m.Number))];
            }
            else
            {
                var contacts = await _contacts
                    .SearchAsync(query, MaxSuggestions + 1, token)
                    .ConfigureAwait(true);

                found = [.. contacts.Select(c => (c, DialableNumber(c)))];
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Ricerca in rubrica dal campo di composizione non riuscita");
            HideSuggestions();
            return;
        }

        if (token.IsCancellationRequested) return;

        // Il campo puo' essere cambiato mentre la ricerca era in corso.
        if (!string.Equals(query, DialerBox.Text.Trim(), StringComparison.Ordinal)) return;

        _suggestions.Clear();

        foreach (var (contact, dialable) in found)
        {
            // Un contatto senza recapito non e' chiamabile: proporlo costringerebbe
            // l'operatore a scoprirlo premendo Invio.
            if (dialable is not { Length: > 0 } number) continue;
            if (_suggestions.Count == MaxSuggestions) break;

            _suggestions.Add(new DialerSuggestion(
                contact.EffectiveDisplayName,
                number,
                PresenceMonitorService.Describe(_presence.Get(number)),
                contact));
        }

        SuggestionsGrid.Visibility = _suggestions.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_suggestions.Count > 0) SuggestionsGrid.SelectedIndex = 0;

        // Si dichiara al servizio cosa l'operatore ha davanti: senza API del
        // centralino lo stato arriva per sottoscrizione SIP, e ogni interno guardato
        // ne costa una. Lo stato arrivera' fra qualche decimo di secondo e la riga si
        // aggiornera' da sola.
        _ = _presence.WatchAsync(PresenceWatcher.Dialer, [.. _suggestions.Select(s => s.Number)], CancellationToken.None);

        if (announce) AnnounceSuggestions(found.Count > MaxSuggestions, query);
    }

    /// <summary>
    /// Numero con cui si raggiunge un contatto dal campo di composizione.
    /// </summary>
    /// <remarks>
    /// L'interno viene prima del recapito predefinito: chi cerca un nome dal posto
    /// operatore vuole quasi sempre passare la chiamata a una scrivania, e un
    /// cellulare contrassegnato come primario manderebbe il chiamante da un'altra
    /// parte senza che nessuno se ne accorga.
    /// </remarks>
    private static string? DialableNumber(Contact contact) => contact.ExtensionNumber ?? contact.PrimaryNumber;

    /// <summary>
    /// Annuncia quanti contatti corrispondono al nome digitato.
    /// </summary>
    /// <param name="truncated">Se i contatti trovati erano più di quelli mostrati.</param>
    /// <param name="query">Testo cercato.</param>
    /// <remarks>
    /// <para>
    /// Senza questo annuncio l'elenco è invisibile: comparirebbe a schermo e nessuno
    /// saprebbe che c'è. È l'informazione che decide il gesto successivo — scendere
    /// con la freccia, continuare a digitare, o premere Invio senz'altro.
    /// </para>
    /// <para>
    /// Si usa <see cref="Announcement.CommandResponse"/> e non un annuncio normale
    /// perché durante la digitazione la pipeline sopprime tutto il resto: qui la
    /// deroga è corretta, perché la ricerca parte solo quando l'operatore ha smesso
    /// di digitare.
    /// </para>
    /// <para>
    /// <b>Con le cifre la deroga costa di più, e si paga solo quando serve.</b> Sulle
    /// lettere l'annuncio arriva dopo un nome che l'operatore ha finito di scrivere;
    /// sulle cifre può arrivare a metà di un numero più lungo, sopra l'eco delle cifre
    /// successive. Per questo con un interno si parla solo se c'è una voce che lo ha —
    /// una conferma che vale la pena sentire, perché dice a chi si sta per passare la
    /// chiamata — e si tace in tutti gli altri casi.
    /// </para>
    /// </remarks>
    private void AnnounceSuggestions(bool truncated, string query)
    {
        string message;

        var byExtension = ExtensionSearch.IsExtensionQuery(query);

        if (_suggestions.Count == 0)
        {
            // Digitando cifre il silenzio e' la risposta giusta. La maggior parte dei
            // numeri che si compongono non e' un interno in rubrica, e a ogni pausa
            // nel digitare — anche a meta' di un numero — si sentirebbe "nessun
            // contatto" sopra l'eco delle cifre, per un'informazione che non serve:
            // l'operatore voleva comporre, e puo' farlo.
            if (byExtension) return;

            message = $"Nessun contatto per {query}";
        }
        else if (_suggestions.Count == 1)
        {
            // Il caso piu' frequente: si dice chi e' e con che interno, cosi' non
            // serve nemmeno scendere nell'elenco per verificare.
            //
            // Lo stato si aggiunge solo quando e' noto e quando sconsiglia di passare
            // la chiamata: sapere che l'interno e' occupato PRIMA di premere Invio
            // cambia la decisione, mentre sentirsi dire "libero" a ogni ricerca
            // allungherebbe l'annuncio piu' frequente del prodotto senza aggiungere
            // nulla. Chi vuole comunque la conferma la trova nella colonna Stato.
            var only = _suggestions[0];
            var state = _presence.Get(only.Number);

            var warning = PresenceMonitorService.DiscouragesTransfer(state)
                ? $", {PresenceMonitorService.Describe(state)}"
                : string.Empty;

            // Se l'interno l'ha appena digitato l'operatore, rileggerglielo e' tempo
            // speso per niente: quello che non sa, e che il campo non dice, e' di chi
            // sia. Con un nome cercato invece l'interno e' la risposta, e si dice.
            message = byExtension
                ? $"{only.Contact.SpeechName}{warning}"
                : $"{only.Contact.SpeechName}, interno "
                  + $"{SpeechFormatter.Digits(only.Number, _settingsService.Current.Accessibility.DigitGrouping)}{warning}";
        }
        else if (truncated)
        {
            // Continuare a digitare non restringe un interno: o le cifre sono quelle
            // o non lo sono. Qui non c'e' niente da affinare, c'e' solo da sapere che
            // l'interno e' condiviso da molte voci.
            message = byExtension
                ? $"Piu' di {MaxSuggestions} voci su questo interno"
                : $"Piu' di {MaxSuggestions} contatti, continua a digitare";
        }
        else
        {
            message = byExtension
                ? $"{_suggestions.Count} voci su questo interno, freccia giu' per scegliere"
                : $"{_suggestions.Count} contatti, freccia giu' per scegliere";
        }

        _announcer.Announce(Announcement.CommandResponse(message, DateTimeOffset.Now));
    }

    /// <summary>
    /// Destinazione su cui agiscono Invio e il tasto di trasferimento.
    /// </summary>
    /// <remarks>
    /// Se l'elenco dei contatti è aperto e nel campo c'è un nome, la destinazione è
    /// l'interno del contatto evidenziato e non le lettere digitate. È il punto in
    /// cui la ricerca per nome diventa una chiamata, e vale per ogni percorso —
    /// composizione, trasferimento cieco, trasferimento con annuncio — proprio
    /// perché sta qui e non dentro a uno di essi.
    /// </remarks>
    private string CurrentDestination()
    {
        var typed = DialerBox.Text.Trim();

        if (SuggestionsGrid.Visibility != Visibility.Visible) return typed;

        // Con le cifre la destinazione sono le cifre, anche se l'elenco e' aperto:
        // l'elenco di un interno contiene solo voci che hanno quell'interno, quindi
        // scegliere una riga o non sceglierla porta allo stesso numero.
        if (!LooksLikeName(typed)) return typed;

        var chosen = SuggestionsGrid.SelectedItem as DialerSuggestion ?? _suggestions.FirstOrDefault();
        return chosen?.Number ?? typed;
    }

    /// <summary>Chiude l'elenco dei contatti proposti.</summary>
    private void HideSuggestions()
    {
        if (SuggestionsGrid.Visibility == Visibility.Collapsed && _suggestions.Count == 0) return;

        // Se il focus e' dentro l'elenco che sta per sparire va riportato al campo:
        // altrimenti resta su una riga che non esiste piu', e chi non vede lo
        // schermo non ha modo di capire dove sia finito il cursore.
        var hadFocus = SuggestionsGrid.IsKeyboardFocusWithin;

        _suggestions.Clear();
        SuggestionsGrid.Visibility = Visibility.Collapsed;

        if (hadFocus) ReturnToDialer();
    }

    private void ReturnToDialer()
    {
        DialerBox.Focus();

        // Il cursore va in fondo e non seleziona tutto: si torna al campo per
        // correggere o continuare il nome, non per sostituirlo.
        DialerBox.CaretIndex = DialerBox.Text.Length;
    }

    /// <summary>
    /// Riporta il cursore nel campo di composizione e seleziona quello che c'è già.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il campo non si svuota: si seleziona.</b> Sono due cose diverse e la
    /// differenza è tutta per chi non vede lo schermo. Svuotarlo perderebbe il numero
    /// che l'operatore aveva appena digitato, e quando un trasferimento non riesce
    /// quel numero serve ancora: rifarlo a memoria con il chiamante in linea è la
    /// scomodità che il campo persistente era nato per evitare. Selezionarlo lascia
    /// tutto dov'è e insieme rende inutile cancellare: la prima cifra del nuovo
    /// interno sostituisce quello vecchio.
    /// </para>
    /// <para>
    /// Senza questo, dopo una risposta o un trasferimento il campo restava con dentro
    /// il numero di prima e il cursore chissà dove. Chi non vede non ha modo di
    /// accorgersene: digitava il nuovo interno e otteneva le cifre attaccate a quelle
    /// vecchie, oppure doveva premere Canc alla cieca finché il campo non taceva.
    /// </para>
    /// <para>
    /// <b>Solo a finestra in primo piano.</b> Il comando può arrivare da una
    /// scorciatoia globale mentre l'operatore sta lavorando nella rubrica o nelle
    /// impostazioni: spostargli il cursore in un'altra finestra sarebbe un salto che
    /// non ha chiesto, e con il lettore di schermo diventa un annuncio che non
    /// spiega dove sia finito.
    /// </para>
    /// </remarks>
    private void PrepareDialerForNextDestination()
    {
        if (!IsActive) return;

        DialerBox.Focus();
        DialerBox.SelectAll();
    }

    /// <summary>
    /// Alla fine di una procedura di trasferimento il campo torna pronto.
    /// </summary>
    /// <remarks>
    /// Vale a trasferimento riuscito e a trasferimento annullato, perché in entrambi
    /// i casi il gesto successivo dell'operatore è digitare una destinazione: la
    /// prossima, oppure la stessa corretta di una cifra.
    /// </remarks>
    private void OnTransferPhaseChanged(object? sender, TransferPhase phase)
        => Dispatcher.Invoke(() =>
        {
            if (phase != TransferPhase.Idle) return;
            PrepareDialerForNextDestination();
        });

    /// <summary>
    /// Comandi dell'elenco dei contatti proposti.
    /// </summary>
    /// <remarks>
    /// Si intercetta la fase di anteprima perché la
    /// <see cref="System.Windows.Controls.DataGrid"/> tratta Invio e le frecce
    /// prima di qualunque gestore registrato sull'evento normale.
    /// Le frecce orizzontali non compaiono: sono il movimento fra le celle, cioè la
    /// lettura di nominativo e interno, e restano alla tabella.
    /// </remarks>
    private async void OnSuggestionsPreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                e.Handled = true;
                await DialAsync().ConfigureAwait(true);
                break;

            case Key.Up when GridNavigation.CurrentRowIndex(SuggestionsGrid) == 0:
                // Dal primo contatto si torna al campo: chiudere il ciclo evita di
                // dover cercare il Tab all'indietro.
                e.Handled = true;
                ReturnToDialer();
                break;
        }
    }

    private async void OnSuggestionsDoubleClick(object sender, MouseButtonEventArgs e)
        => await DialAsync().ConfigureAwait(true);

    // -----------------------------------------------------------------------
    // Riflesso dello stato nell'interfaccia
    // -----------------------------------------------------------------------

    private void OnQueueSnapshotUpdated(object? sender, QueueSnapshot snapshot)
        => Dispatcher.Invoke(() => RefreshQueue(snapshot));

    private void RefreshQueue(QueueSnapshot snapshot)
    {
        var now = DateTimeOffset.Now;
        var selectedId = (QueueList.SelectedItem as QueueRow)?.Id;

        _queueRows.Clear();

        foreach (var caller in snapshot.Waiting)
        {
            _queueRows.Add(new QueueRow(
                caller.Position?.ToString() ?? string.Empty,
                caller.SpeechIdentity ?? "sconosciuto",
                SpeechFormatter.Duration(caller.WaitDuration(now)),
                caller.QueueName,
                caller switch
                {
                    { IsEmergency: true } => "Emergenza",
                    { IsVip: true } => "VIP",
                    _ => string.Empty,
                },
                caller.Id,
                // Il numero va letto cifra per cifra: pronunciato come intero e'
                // inutilizzabile per trascriverlo o richiamarlo.
                SpeechFormatter.Party(
                    caller.CallerName,
                    caller.CallerNumber,
                    _settingsService.Current.Accessibility.DigitGrouping),
                // A schermo il numero va nella riga di dettaglio solo se sopra c'e' un
                // nome: altrimenti il chiamante e' gia' il numero, e lo si leggerebbe due
                // volte nella stessa voce.
                string.IsNullOrWhiteSpace(caller.CallerName) ? string.Empty : caller.CallerNumber ?? string.Empty,
                CallBoardTexts.BandDuration(caller.WaitDuration(now))));
        }

        // Il ripristino della selezione evita che il cursore dell'operatore salti a
        // ogni aggiornamento: su una lista che si ricostruisce ogni tre secondi,
        // perdere la posizione rende impossibile scorrerla.
        if (selectedId is not null)
        {
            var restored = _queueRows.FirstOrDefault(r => r.Id == selectedId);
            if (restored is not null) QueueList.SelectedItem = restored;
        }

        LiveRegion.Update(QueueHeaderText, snapshot.WaitingCount == 0
            ? "Chiamate in coda: nessuna"
            : $"Chiamate in coda: {snapshot.WaitingCount}");

        UpdateStatus();
    }

    private void OnQueueSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        // Nessun annuncio esplicito: la DataGrid e' un controllo standard e lo
        // screen reader legge gia' la riga selezionata attraverso UI Automation.
        // Aggiungere una voce nostra produrrebbe una lettura doppia.
    }

    /// <summary>
    /// Riflette il cambio di stato e, se richiesto, riporta davanti la finestra.
    /// </summary>
    /// <remarks>
    /// <para>
    /// È l'unica deroga alla regola per cui il focus si sposta solo su azione
    /// dell'operatore, ed è necessaria: con la finestra riposta nell'area di notifica
    /// non c'è nulla su cui agire, i comandi locali non arrivano, e l'operatore
    /// dovrebbe cercare l'icona mentre il telefono squilla.
    /// </para>
    /// <para>
    /// Vale solo per le chiamate <b>entranti che iniziano a squillare</b>. Ogni altro
    /// cambio di stato — risposta, attesa, trasferimento, chiusura — non tocca il
    /// primo piano: sono conseguenze di azioni già decise dall'operatore, e portare
    /// avanti la finestra a ogni transizione la renderebbe una finestra che salta
    /// addosso.
    /// </para>
    /// <para>
    /// Chi prende appunti in un altro programma può disattivare la deroga dalle
    /// impostazioni: gli restano le scorciatoie globali, che rispondono senza
    /// cambiare finestra.
    /// </para>
    /// <para>
    /// Con una finestra modale aperta — account SIP, segnalazione, sblocco e le altre —
    /// viene avanti la modale e non la postazione, che è disabilitata e non riceverebbe
    /// F2: l'annuncio dice quale finestra è aperta e la scorciatoia globale di risposta.
    /// </para>
    /// </remarks>
    private void OnCallStateChanged(object? sender, CallStateChangedEventArgs e)
        => Dispatcher.Invoke(() =>
        {
            UpdateStatus();

            // Il numero di chi ha appena riagganciato si copia anche dopo: e' il momento
            // in cui lo si annota. Vale anche per le chiamate perse, che sono proprio
            // quelle da richiamare.
            if (e.Transition.To == CallState.Terminated && e.Call.Direction == CallDirection.Inbound)
            {
                _lastReceivedCall = e.Call;
            }

            // La registrazione non sopravvive alla chiamata che stava registrando: se
            // e' finita, la combinazione deve tornare a significare "avvia".
            _recording.OnCallsChanged();

            // La modalita' toni non sopravvive alla chiamata: restarci senza saperlo
            // significherebbe mandare in linea le cifre del numero successivo invece
            // di scriverle nel campo di composizione.
            // In conferenza la chiamata attiva non c'e', ma la conversazione si':
            // uscire dalla modalita' toni li' sarebbe corretto solo per caso, e
            // rientrarci dopo lo scioglimento costerebbe una pressione in piu' in un
            // menu automatico dove ogni cifra fuori posto porta nel ramo sbagliato.
            if (_dtmfMode && _calls.ActiveCall is null && !_calls.IsConferenceActive)
            {
                LeaveDtmfMode("Chiamata terminata: modalita' toni disattivata");
            }

            if (e.Transition.To != CallState.Alerting) return;
            if (e.Call.Direction != CallDirection.Inbound) return;
            if (!_settingsService.Current.Tray.RestoreOnIncomingCall) return;

            _log.LogInformation("Chiamata entrante: finestra riportata in primo piano");

            // Nessun annuncio proprio: la chiamata entrante ne produce gia' uno con
            // priorita' critica, e dire anche "finestra riaperta" ritarderebbe il nome
            // del chiamante, che e' l'informazione per cui l'operatore sta aspettando.
            //
            // Le eccezioni sono i due casi in cui i tasti locali non arrivano alla
            // postazione, ed e' solo li' che vale la pena rubare qualche decimo di secondo
            // al nome del chiamante: senza, l'operatore preme F2 e non capisce perche' il
            // telefono continui a squillare. Il primo piano negato manda F2 a un altro
            // programma. Una finestra modale aperta tiene disabilitata la postazione:
            // allora viene avanti la modale, e si dice quale e come rispondere lo stesso.
            if (!RestoreWindow(null, out var modale))
            {
                if (modale is not null) AnnunciaFinestraModaleAllaChiamata(modale);
                else AnnounceForegroundDenied();
            }
        });

    /// <summary>
    /// Avverte che i tasti locali non arrivano e dice con che cosa rispondere.
    /// </summary>
    /// <remarks>
    /// Priorità alta e non critica: l'annuncio della chiamata entrante deve restare
    /// il primo: chi chiama e da dove viene prima di come rispondere.
    /// </remarks>
    private void AnnounceForegroundDenied()
        => _announcer.Announce(Announcement.High(
            ForegroundDeniedNotice.Build(_hotkeys), DateTimeOffset.Now));

    /// <summary>
    /// Avverte che squilla con una finestra modale aperta: quale finestra, e il tasto
    /// globale con cui si risponde lo stesso.
    /// </summary>
    /// <param name="modale">La finestra modale portata avanti al posto della postazione.</param>
    /// <remarks>
    /// Priorità alta e non critica, come <see cref="AnnounceForegroundDenied"/>: prima chi
    /// chiama, poi perché F2 non basta. Vedi <see cref="AvvisoFinestraModale"/>.
    /// </remarks>
    private void AnnunciaFinestraModaleAllaChiamata(Window modale)
        => _announcer.Announce(Announcement.High(
            AvvisoFinestraModale.AllaChiamataEntrante(modale.Title, _hotkeys), DateTimeOffset.Now));

    private void OnRegistrationChanged(object? sender, SipRegistrationState state)
        => Dispatcher.Invoke(() =>
        {
            UpdateRegistrationText();

            // Alla prima registrazione riuscita di questo avvio: e' l'istante in cui la
            // postazione si dichiara pronta, e la deviazione rimasta dal turno prima va
            // detta allora, non quando arriva la prima chiamata che non squilla.
            if (state.IsReachable) RemindForwardingIfActive(always: false);
        });

    /// <summary>
    /// Aggiorna la riga di stato della registrazione.
    /// </summary>
    /// <remarks>
    /// La modalità simulata ha la precedenza su qualunque altro stato: è
    /// l'informazione che cambia il significato di tutto il resto, e mostrarla come
    /// un semplice "non registrato" la farebbe confondere con un problema di rete
    /// transitorio.
    /// </remarks>
    private void UpdateRegistrationText()
    {
        var state = _telephony.RegistrationState;

        var text = _telephony.IsSimulated
            ? "MODALITA' SIMULATA - nessuna telefonata reale. Configura l'account SIP con Control virgola."
            : state.IsReachable
                ? state.OnBackupServer
                    ? $"Telefono registrato sul SERVER DI RISERVA ({state.AccountName})"
                    : $"Telefono registrato ({state.AccountName})"
                : $"Telefono NON registrato. {state.FailureReason ?? string.Empty}".Trim();

        LiveRegion.Update(RegistrationText, text);

        // Lo stesso stato finisce sull'icona dell'area di notifica: con la finestra
        // riposta e' l'unico posto in cui si puo' verificare che il telefono sia
        // ancora in servizio.
        //
        // La pausa viene prima di tutto il resto, ed e' il caso che conta di piu':
        // e' proprio con la finestra riposta che si rischia di restare fuori servizio
        // senza ricordarsene, e il suggerimento dell'icona e' l'unico posto in cui
        // guardare per accorgersene.
        //
        // I messaggi in segreteria vengono subito dopo il nome del programma e prima
        // della registrazione: Windows taglia il testo a 63 caratteri, e a cadere deve
        // essere il nome dell'account, non la notizia. La pausa resta da sola, perche'
        // e' l'unica cosa che con la finestra riposta non si deve poter perdere.
        var segreteria = AnnouncementTexts.VoicemailTrayHint(_voicemail?.Current);
        var prefisso = segreteria is null ? "BlindPhone - " : $"BlindPhone - {segreteria} - ";

        _tray?.UpdateStatus(_duty.IsPaused
            ? "BlindPhone - FUORI SERVIZIO, non riceve chiamate"
            : _telephony.IsSimulated
                ? "BlindPhone - modalita' simulata"
                : state.IsReachable
                    ? $"{prefisso}registrato ({state.AccountName})"
                    : $"{prefisso}NON registrato");
    }

    private void UpdateStatus()
    {
        UpdateIncomingCallText();
        UpdateServicePauseButton();

        // Ricostruisce le due barre e, con loro, la fascia di stato.
        UpdateCommandBar();
        UpdateDialerAvailability();

        // CHI ASPETTA, NON CHI E' NELLO STATO "IN ATTESA".
        //
        // Sono due insiemi diversi per una sola riga della macchina a stati: durante
        // un trasferimento con annuncio il chiamante e' parcheggiato dentro la
        // procedura, non «in attesa», e con le sole HeldCalls le righe che parlano di
        // lui — la fascia, il conteggio delle attese e la casella delle attese —
        // dichiaravano tutte insieme che non stava aspettando nessuno. A chi aspetta
        // la distinzione non arriva: sente la stessa musica e conta gli stessi minuti.
        UpdateSecondaryStatus(_calls.WaitingCalls);
    }

    /// <summary>Riga di stato secondaria: coda, attese, stato agente.</summary>
    /// <remarks>
    /// <para>
    /// Il conteggio della coda compare solo se la coda esiste. Senza collegamento
    /// all'API del centralino varrebbe zero per sempre, e comparirebbe a schermo per
    /// non dire mai nulla.
    /// </para>
    /// <para>
    /// <b>Lo stato di agente segue la stessa regola, e prima non la seguiva.</b> Senza
    /// API restava scritto «Agente: disconnesso» per tutto il turno: lo stato di
    /// partenza del connettore spento, che non cambia mai. Era peggio di un dato
    /// inutile, perché in cima alla finestra di un telefono «disconnesso» si legge
    /// come «il telefono non funziona».
    /// </para>
    /// <para>
    /// Non parla da sola: si scrive senza sollevare l'evento di regione dinamica. Un
    /// riepilogo che si legge da sé a ogni chiamata che entra, che si risponde e che si
    /// chiude ripete cose che gli annunci hanno già detto meglio.
    /// </para>
    /// </remarks>
    private void UpdateSecondaryStatus(IReadOnlyList<Call> held)
    {
        var parts = new List<string>(3);

        if (_queueSectionVisible != false)
        {
            parts.Add($"Coda: {_queueProvider.CurrentSnapshot.WaitingCount}");
        }

        parts.Add($"In attesa: {held.Count}");

        if (QueueLinked) parts.Add($"Agente: {DescribeAgent(_queueProvider.AgentState.Status)}");

        StatusText.Text = string.Join("  |  ", parts);

        UpdateCallBoards();
    }

    // -----------------------------------------------------------------------
    // La scheda della chiamata: con chi sono, chi sta aspettando
    // -----------------------------------------------------------------------

    /// <summary>
    /// Riscrive il nome grande, la casella delle attese e la loro cornice.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Le due caselle sono l'equivalente visivo delle spie di linea di un centralino
    /// tradizionale, e servono a chi guarda lo schermo: il collega che affianca
    /// l'operatore, il responsabile che passa dalla postazione, l'operatore ipovedente
    /// che lavora con l'ingrandimento. Gli annunci raccontano ciò che <b>è appena
    /// successo</b> e poi svaniscono; queste righe dicono <b>come si è messi
    /// adesso</b> e restano.
    /// </para>
    /// <para>
    /// <b>Il nome grande è la casella «chiamata in conversazione».</b> Prima la stessa
    /// persona compariva tre volte — nel riquadro verde in cima alla finestra, nella riga
    /// grande della scheda e nella casella «Collegato a» — e adesso una sola. La
    /// didascalia sopra dice in che rapporto si è con lei, la riga sotto da quale ufficio
    /// e da quale coda arriva; la casella tiene nome e numero, che si copiano da lì.
    /// </para>
    /// <para>
    /// Deliberatamente <b>non</b> sono regioni dinamiche e non passano da
    /// <see cref="LiveRegion"/>: il tempo di attesa cambia ogni secondo, e notificarlo
    /// alla tecnologia assistiva significherebbe far parlare lo screen reader
    /// ininterrottamente, sopra la conversazione in corso. Chi non vede ha già
    /// l'annuncio della messa in attesa e il promemoria periodico, che sono dosati per
    /// non coprire la voce del chiamante.
    /// </para>
    /// </remarks>
    private void UpdateCallBoards()
    {
        var now = DateTimeOffset.Now;

        var active = _calls.ActiveCall;
        var conference = _calls.ConferencedCalls;

        // La chiamata uscente conta solo finche' nessuno e' in linea: con qualcuno in
        // linea la casella parla di lui, e la seconda linea che squilla e' un'altra
        // storia che racconta la fascia.
        var outgoing = active is null && conference.Count == 0 ? _calls.OutgoingCall : null;

        var nome = CallBoardTexts.Connected(active, conference, outgoing);
        SetBoardText(ConnectedToBox, nome);

        // Il nome rimpicciolisce e si attenua quando non c'e' nessuno: vedi HeadlineBox.
        var vuota = nome == CallBoardTexts.NoConnectedCall ? "Vuota" : null;
        if (!Equals(ConnectedToBox.Tag, vuota)) ConnectedToBox.Tag = vuota;

        ConnectedCaptionText.Text = CallBoardTexts.ConnectedCaption(active, conference, outgoing);

        var dettaglio = conference.Count > 0 ? string.Empty : CallBoardTexts.ConnectedDetail(active, outgoing);
        ConnectedDetailText.Text = dettaglio;
        ConnectedDetailText.Visibility = dettaglio.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        SetBoardText(OnHoldBox, CallBoardTexts.OnHold(_calls.WaitingCalls, now));
        UpdateServiceClock(now);
    }

    /// <summary>Fa avanzare di un secondo i tempi mostrati.</summary>
    /// <remarks>
    /// Mentre il cursore è dentro la casella delle attese non si riscrive nulla:
    /// l'operatore sta selezionando il numero per copiarlo altrove, e riscrivere il
    /// testo gli cancellerebbe la selezione una volta al secondo, cioè renderebbe
    /// impossibile proprio il gesto per cui la casella è una casella di testo e non
    /// un'etichetta. Alla prima variazione di stato il testo si riallinea da solo.
    /// </remarks>
    private void TickClocks()
    {
        var now = DateTimeOffset.Now;

        UpdateServiceClock(now);
        UpdateStatusBand(now);

        // Il tempo d'attesa dei clienti, ogni quindici secondi e non sotto il cursore: una
        // riga che cambia nome mentre la si legge fa ripartire il lettore di schermo.
        if (_waitingRows.Count > 0 && now - _waitingRowsWrittenAt >= TimeSpan.FromSeconds(15)
            && !WaitingSection.IsKeyboardFocusWithin)
        {
            RefreshWaitingCustomers();
        }

        if (OnHoldBox.IsKeyboardFocusWithin) return;

        SetBoardText(OnHoldBox, CallBoardTexts.OnHold(_calls.WaitingCalls, now));
    }

    /// <summary>Riscrive l'orologio del turno nella scheda della postazione.</summary>
    private void UpdateServiceClock(DateTimeOffset now)
        => ServiceClockText.Text = CallBoardTexts.ServiceClock(_duty.InService(now), _duty.CurrentPause(now));

    // -----------------------------------------------------------------------
    // Una o due colonne
    // -----------------------------------------------------------------------

    /// <summary>Disposizione in vigore; <c>null</c> prima della prima volta.</summary>
    private WorkAreaLayout? _workArea;

    /// <summary>
    /// Mette la colonna di coda e colleghi accanto alla chiamata o sotto, secondo la
    /// larghezza, e la toglie quando non ha niente da mostrare.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Cambiano soltanto riga, colonna e colonne occupate</b> della scheda della
    /// chiamata e della colonna laterale. Nessun elemento cambia contenitore, quindi
    /// l'ordine di tabulazione e quello dell'albero di automazione restano quelli del
    /// XAML qualunque sia la larghezza, e chi ha il cursore in una delle due aree non lo
    /// perde quando la finestra cambia disposizione sotto di lui. La decisione è in
    /// <see cref="MainWindowLayout.ArrangeWorkArea"/>, dove si prova senza finestra.
    /// </para>
    /// <para>
    /// La larghezza è quella del contenuto, cioè del contenitore della griglia meno i
    /// margini: è quella che le due colonne si devono dividere. Cambiare colonna non la
    /// cambia, quindi non c'è un'andata e ritorno da temere vicino alla soglia.
    /// </para>
    /// </remarks>
    private void ApplyWorkAreaLayout()
    {
        if (VisualTreeHelper.GetParent(RootGrid) is not FrameworkElement host || host.ActualWidth <= 0) return;

        var available = host.ActualWidth - RootGrid.Margin.Left - RootGrid.Margin.Right;
        var hasSide = QueueSection.Visibility == Visibility.Visible
                      || ColleaguesSection.Visibility == Visibility.Visible
                      || WaitingSection.Visibility == Visibility.Visible;

        var layout = MainWindowLayout.ArrangeWorkArea(available, hasSide);

        SidePanel.Visibility = hasSide ? Visibility.Visible : Visibility.Collapsed;

        if (layout == _workArea) return;

        _workArea = layout;

        Place(CallCard, layout.Call);
        Place(SidePanel, layout.Side);

        _log.LogDebug(
            "Finestra a {Colonne} su {Larghezza} pixel di contenuto",
            layout.TwoColumns ? "due colonne" : "una colonna",
            (int)available);

        static void Place(UIElement element, GridCell cell)
        {
            System.Windows.Controls.Grid.SetRow(element, cell.Row);
            System.Windows.Controls.Grid.SetColumn(element, cell.Column);
            System.Windows.Controls.Grid.SetColumnSpan(element, cell.ColumnSpan);
        }
    }

    // -----------------------------------------------------------------------
    // La finestra si allarga per contenere quello che c'è scritto
    // -----------------------------------------------------------------------

    /// <summary>
    /// Porta la misura iniziale della finestra dentro l'area di lavoro dello schermo.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>La finestra nasce a 1280 per 800 qualunque sia lo schermo.</b> Su un monitor
    /// basso — un portatile da 768 righe, o un 1080 con la scala al 150 per cento, che in
    /// unità indipendenti dal dispositivo dà 720 — l'area di lavoro è più piccola della
    /// finestra: il bordo basso finirebbe sotto la barra delle applicazioni e con lui il
    /// campo di composizione, cioè la cosa per cui si apre il programma. Lo stesso vale
    /// in larghezza sugli schermi stretti, e con la scala al 300 per cento uno schermo
    /// da 1920 ne dà 640: la misura minima di 600 è scelta perché ci stia.
    /// </para>
    /// <para>
    /// La larghezza iniziale è quella a cui chiamata e colonna laterale stanno
    /// affiancate con margine (<see cref="MainWindowLayout.TwoColumnMinWidth"/>): con la
    /// misura di prima, mille pixel, la finestra sarebbe nata in una colonna sola.
    /// </para>
    /// <para>
    /// Si riduce soltanto, e mai sotto le misure minime dichiarate: la finestra non si
    /// ingrandisce da sé oltre quello che il codice XAML dice, e su uno schermo che non
    /// la contiene nemmeno al minimo non c'è una scelta giusta da fare qui.
    /// </para>
    /// <para>
    /// Va fatto prima della prima visualizzazione: con il centraggio automatico la
    /// posizione si calcola sulla misura che la finestra ha in quel momento, e una
    /// riduzione successiva la lascerebbe decentrata.
    /// </para>
    /// </remarks>
    private void FitToWorkArea()
    {
        var area = SystemParameters.WorkArea;

        Height = Math.Max(MinHeight, Math.Min(Height, area.Height));
        Width = Math.Max(MinWidth, Math.Min(Width, area.Width));
    }

    /// <summary>Ridimensionamento già in coda, per non chiederne uno per fotogramma.</summary>
    private bool _resizePending;

    /// <summary>
    /// Altezza mancante a cui si è già dovuto rinunciare perché lo schermo finisce.
    /// </summary>
    /// <remarks>
    /// Senza, ogni calcolo di impaginazione rimetterebbe in coda un ridimensionamento
    /// che non può riuscire, per tutto il tempo in cui la finestra resta alta quanto lo
    /// schermo. Il valore si supera da sé: se il contenuto cresce ancora, la mancanza
    /// diventa maggiore di quella a cui si era rinunciato e si riprova.
    /// </remarks>
    private double _unreachableGrowth;

    /// <summary>
    /// Si accorge che il contenuto non ci sta più in altezza.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il difetto che chiude</b>: quando il contenuto è più alto della finestra WPF
    /// non lo segnala in alcun modo — non c'è una barra di scorrimento, non c'è un segno
    /// che manchi qualcosa: la finestra taglia, e a sparire è quello che sta in fondo. Su
    /// questa schermata «in fondo» vuol dire il campo di composizione.
    /// </para>
    /// <para>
    /// <b>Succede meno di prima, ma succede ancora.</b> Le liste adesso si accorciano e
    /// scorrono fino al loro pavimento invece di pretendere 180 pixel ciascuna, e gli
    /// avvisi a tutta larghezza che spingevano giù la finestra a ogni chiamata non ci
    /// sono più. Restano due cose che non possono cedere: la scheda della chiamata, che
    /// non scorre perché una barra di scorrimento nasconderebbe proprio i comandi, e i
    /// pavimenti delle liste. Con la finestra stretta la chiamata e le due liste stanno
    /// una sotto l'altra, e su uno schermo basso la somma supera spesso la finestra.
    /// </para>
    /// <para>
    /// <b>Perché di qui e non dai punti che riscrivono i testi</b>: i modi di cambiare
    /// altezza sono molti — la riga di chi squilla, un nome che va a capo, la barra della
    /// chiamata che cambia numero di pulsanti, il passaggio a una colonna — e ricordarsi
    /// di chiamare il controllo in ognuno è il genere di cosa che si dimentica proprio
    /// nel caso nuovo. Qui il controllo è una sottrazione e finisce subito quando non
    /// c'è niente da fare.
    /// </para>
    /// <para>
    /// <b>L'elenco dei contatti proposti non è fra questi</b>: è sovrapposto alle altre
    /// sezioni e non occupa altezza, quindi comparire non richiede nessun allargamento.
    /// </para>
    /// </remarks>
    private void OnRootLayoutUpdated(object? sender, EventArgs e)
    {
        // Prima di tutto il resto, e a finestra ingrandita come a finestra normale: un
        // elenco fuori dalla finestra e una scheda tagliata si presentano in entrambi i
        // casi.
        if (IsLoaded && WindowState != WindowState.Minimized)
        {
            PositionSuggestions();
            ScheduleWorkRowFit();
        }

        if (_resizePending) return;
        if (!IsLoaded || WindowState != WindowState.Normal) return;

        // Un pixel di tolleranza: gli arrotondamenti del calcolo di impaginazione
        // produrrebbero altrimenti un ridimensionamento continuo da frazioni di pixel.
        var missing = MissingHeight();
        if (missing < 1.0) return;
        if (missing <= _unreachableGrowth + 0.5) return;

        // Il ridimensionamento non si fa qui dentro: cambiare l'altezza della finestra
        // durante il calcolo dell'impaginazione ne fa partire un altro dall'interno del
        // primo. Si rimanda al giro successivo del dispatcher, quando questo e' chiuso.
        _resizePending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(GrowToFitContent));
    }

    // -----------------------------------------------------------------------
    // Elenco dei contatti proposti e area di lavoro: stare dentro la finestra
    // -----------------------------------------------------------------------

    /// <summary>Adeguamento dell'altezza minima dell'area di lavoro già in coda.</summary>
    private bool _workRowFitPending;

    /// <summary>
    /// Porta l'elenco dei contatti proposti dentro la finestra.
    /// </summary>
    /// <remarks>
    /// <para>
    /// L'elenco è ancorato al bordo alto del campo di composizione. Quando il campo sta
    /// sotto il bordo della finestra — una finestra bassa su uno schermo che non la
    /// lascia crescere — così ancorato scendeva con lui, e fuori dalla finestra non
    /// restava che la fascia delle intestazioni: i risultati si sentivano e non si
    /// vedevano.
    /// </para>
    /// <para>
    /// Qui, a ogni impaginazione, si riporta il bordo basso dell'elenco al più in basso
    /// che la finestra consente, e se ne limita l'altezza allo spazio che sta sopra. Il
    /// calcolo è in <see cref="MainWindowLayout.PlaceSuggestions"/>. Non cambia altezza
    /// a nessun'altra sezione, quindi non innesca altro: la seconda impaginazione che
    /// questa produce ritrova gli stessi valori e si ferma.
    /// </para>
    /// </remarks>
    private void PositionSuggestions()
    {
        if (SuggestionsGrid.Visibility != Visibility.Visible) return;
        if (!SuggestionsCanvas.IsLoaded) return;
        if (VisualTreeHelper.GetParent(RootGrid) is not FrameworkElement host || host.ActualHeight <= 0) return;

        var canvasTop = SuggestionsCanvas.TranslatePoint(new System.Windows.Point(0, 0), host).Y;

        var placement = MainWindowLayout.PlaceSuggestions(
            canvasTop,
            visibleTop: RootGrid.Margin.Top,
            visibleBottom: host.ActualHeight - RootGrid.Margin.Bottom);

        var bottom = System.Windows.Controls.Canvas.GetBottom(SuggestionsGrid);

        if (double.IsNaN(bottom) || Math.Abs(bottom - placement.Bottom) >= 1)
        {
            System.Windows.Controls.Canvas.SetBottom(SuggestionsGrid, placement.Bottom);
        }

        if (Math.Abs(SuggestionsGrid.MaxHeight - placement.MaxHeight) >= 1)
        {
            SuggestionsGrid.MaxHeight = placement.MaxHeight;
        }
    }

    /// <summary>
    /// Altezza della scheda della chiamata quando ha tutto lo spazio che vuole.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Si somma, non si chiede.</b> Nella riga elastica la scheda viene misurata con
    /// l'altezza che la riga le concede, e la sua misura desiderata non la supera mai: è
    /// proprio il motivo per cui la scheda verrebbe tagliata in silenzio. Le sue righe
    /// interne invece sono quasi tutte ad altezza automatica, e WPF misura i figli di una
    /// riga automatica ad altezza infinita: la somma delle loro misure è l'altezza
    /// naturale, qualunque cosa conceda la riga di fuori.
    /// </para>
    /// <para>
    /// Rimisurare la scheda con un'altezza infinita sarebbe la strada diretta, ma da qui
    /// innescherebbe un'altra impaginazione che la rimisura con l'altezza vera, e così
    /// avanti: l'altezza naturale dipende solo dalla larghezza, e leggerla senza toccare
    /// niente è l'unico modo di non girare in tondo.
    /// </para>
    /// </remarks>
    private double CallCardNaturalHeight()
    {
        var contenuto = CallCardContent.Children
            .OfType<UIElement>()
            .Where(c => c.Visibility != Visibility.Collapsed)
            .Sum(c => c.DesiredSize.Height);

        return contenuto
               + CallCard.Padding.Top + CallCard.Padding.Bottom
               + CallCard.BorderThickness.Top + CallCard.BorderThickness.Bottom
               + CallCard.Margin.Top + CallCard.Margin.Bottom;
    }

    /// <summary>Altezza minima da dare all'area di lavoro, oppure <c>null</c> se è presto per dirlo.</summary>
    private double? PlanWorkRowMinimum()
    {
        if (_workArea is not { } layout) return null;

        var liste = (QueueSection.Visibility == Visibility.Visible ? 1 : 0)
                    + (ColleaguesSection.Visibility == Visibility.Visible ? 1 : 0)
                    + (WaitingSection.Visibility == Visibility.Visible ? 1 : 0);

        return MainWindowLayout.WorkRowMinimum(layout, CallCardNaturalHeight(), liste);
    }

    /// <summary>
    /// Chiede l'adeguamento dell'altezza minima dell'area di lavoro, se serve.
    /// </summary>
    /// <remarks>
    /// Come per l'allargamento della finestra, non si agisce dentro il calcolo
    /// dell'impaginazione ma al giro successivo del dispatcher. Costa un confronto fra
    /// due numeri a ogni impaginazione, e finisce lì quando il minimo è già giusto.
    /// </remarks>
    private void ScheduleWorkRowFit()
    {
        if (_workRowFitPending) return;
        if (PlanWorkRowMinimum() is not { } wanted) return;
        if (Math.Abs(WorkRowDefinition.MinHeight - wanted) < 1) return;

        _workRowFitPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(FitWorkRowMinimum));
    }

    /// <summary>
    /// Impedisce all'area di lavoro di scendere sotto quello che non può cedere.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il difetto che previene.</b> La riga elastica dà ai figli lo spazio che resta,
    /// e un figlio che ne vorrebbe di più viene tagliato in fondo senza nessun segno: con
    /// la finestra larga e bassa sarebbero spariti i comandi della chiamata o la casella
    /// delle attese. Con il minimo dichiarato il contenuto non si taglia ma sfonda la
    /// finestra, <see cref="GrowToFitContent"/> se ne accorge e la allunga fino al bordo
    /// dello schermo.
    /// </para>
    /// <para>
    /// Il minimo è l'altezza naturale della scheda della chiamata, quando sta in questa
    /// riga, oppure i pavimenti delle liste: vedi
    /// <see cref="MainWindowLayout.WorkRowMinimum"/>. Non dipende dall'altezza della
    /// finestra, quindi il conto converge al primo giro.
    /// </para>
    /// </remarks>
    private void FitWorkRowMinimum()
    {
        _workRowFitPending = false;

        if (!IsLoaded || PlanWorkRowMinimum() is not { } wanted) return;
        if (Math.Abs(WorkRowDefinition.MinHeight - wanted) < 1) return;

        WorkRowDefinition.MinHeight = wanted;

        // Con un minimo diverso la mancanza di prima non vale piu': si riprova a
        // contenere il contenuto.
        _unreachableGrowth = 0;

        _log.LogDebug("Altezza minima dell'area di lavoro portata a {Altezza} pixel", (int)wanted);
    }

    /// <summary>
    /// Quanto contenuto è rimasto fuori dalla finestra, in altezza.
    /// </summary>
    /// <returns>Pixel indipendenti dal dispositivo, zero o negativo se ci sta tutto.</returns>
    /// <remarks>
    /// <para>
    /// <b>Misurato, non dedotto</b>, e le due strade più naturali sono state provate e
    /// scartate sul banco di prova del layout.
    /// </para>
    /// <para>
    /// <b>Sommare le altezze delle righe</b> e confrontarle con quella della griglia non
    /// rileva niente: quando le righe non ci stanno <b>la griglia si allarga con loro</b>
    /// e sfonda la finestra invece di comprimersi. Con la finestra a 480 la griglia
    /// stava a 622, e i due numeri coincidevano sempre.
    /// </para>
    /// <para>
    /// <b>Confrontare <c>ActualHeight</c> con <c>DesiredSize</c></b> funziona quando il
    /// contenuto è troppo e sbaglia quando è poco: i due numeri si scambiano i ruoli, e
    /// la differenza resta positiva in tutti e due i casi. Con la sezione della coda
    /// nascosta la finestra cresceva a vuoto, e ogni allargamento ne chiedeva un altro.
    /// </para>
    /// <para>
    /// <b>Il numero giusto ce l'ha chi contiene la griglia</b>: la sua altezza è l'area
    /// utile della finestra, e non segue il contenuto. Nelle tre misure di collaudo —
    /// contenuto in eccesso, contenuto giusto, finestra alla misura minima — il conto
    /// dà rispettivamente 113, 0 e 333, e l'allargamento converge sempre alla prima
    /// correzione, senza scatti.
    /// </para>
    /// </remarks>
    private double MissingHeight()
    {
        if (VisualTreeHelper.GetParent(RootGrid) is not FrameworkElement host) return 0;

        var granted = host.ActualHeight - RootGrid.Margin.Top - RootGrid.Margin.Bottom;

        // Prima del primo calcolo di impaginazione non c'e' ancora niente da confrontare.
        return granted <= 0 ? 0 : RootGrid.ActualHeight - granted;
    }

    /// <summary>
    /// Allarga la finestra di quanto serve, senza uscire dallo schermo.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Cresce e basta: non rimpicciolisce mai da sé.</b> Una finestra che si allarga
    /// alla chiamata e si stringe quando finisce cambierebbe misura decine di volte
    /// per turno, e chi lavora con l'ingrandimento perderebbe ogni volta il punto in
    /// cui stava guardando. Allargarsi è il rimedio a un contenuto tagliato; stringersi
    /// non rimedia a niente.
    /// </para>
    /// <para>
    /// <b>Se cresce oltre il bordo dello schermo, la finestra risale.</b> Crescere verso
    /// il basso oltre l'area di lavoro nasconderebbe proprio la parte che si stava
    /// cercando di mostrare. L'area di lavoro è quella dello schermo principale: su più
    /// schermi il calcolo è approssimato, e il limite serve comunque a non produrre una
    /// finestra più alta di qualunque schermo.
    /// </para>
    /// <para>
    /// <b>Perché c'è ancora, ora che le liste scorrono.</b> Le liste cedono spazio fino
    /// al loro pavimento, ed è la prima difesa; ma la scheda della chiamata non può
    /// scorrere, e a finestra stretta sta sopra le due liste invece che accanto. Su uno
    /// schermo da 768 righe chiamata in conversazione, due liste al pavimento,
    /// postazione e composizione superano i 700 pixel: senza crescere, la finestra
    /// taglierebbe il campo di composizione. Cresce solo fin dove serve, e mai oltre lo
    /// schermo.
    /// </para>
    /// </remarks>
    private void GrowToFitContent()
    {
        _resizePending = false;

        if (!IsLoaded || WindowState != WindowState.Normal) return;

        // Si rimisura adesso: fra la rilevazione e questo momento e' passato un giro di
        // dispatcher, e il contenuto puo' essere gia' cambiato.
        var missing = MissingHeight();
        if (missing < 1.0) return;

        var area = SystemParameters.WorkArea;
        var target = Math.Min(ActualHeight + missing, area.Height);

        if (target <= ActualHeight + 0.5)
        {
            // Lo schermo finisce qui. Si annota per non riprovare a ogni impaginazione.
            _unreachableGrowth = missing;
            _log.LogDebug(
                "Contenuto piu' alto dello schermo: restano fuori {Mancanti} pixel", (int)missing);

            return;
        }

        _log.LogDebug(
            "Finestra allargata da {Prima} a {Dopo} pixel: al contenuto ne mancavano {Mancanti}",
            (int)ActualHeight, (int)target, (int)missing);

        _unreachableGrowth = 0;
        Height = target;

        if (Top + target > area.Bottom) Top = Math.Max(area.Top, area.Bottom - target);
    }

    /// <summary>Scrive una casella solo se il testo è cambiato davvero.</summary>
    /// <remarks>
    /// Riassegnare lo stesso testo azzererebbe la selezione dell'operatore e sposterebbe
    /// il punto di inserimento: su una casella riscritta ogni secondo è la differenza
    /// fra poterci lavorare e non poterci lavorare.
    /// </remarks>
    private static void SetBoardText(System.Windows.Controls.TextBox box, string text)
    {
        if (box.Text == text) return;
        box.Text = text;
    }

    /// <summary>
    /// Riflette l'annuncio pronunciato nella regione dinamica UI Automation.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Serve a due categorie di utenti. Chi usa il cursore virtuale dello screen
    /// reader ritrova a schermo ciò che ha appena sentito e può rileggerlo con
    /// calma. Chi ha configurato la modalità solo UIA non riceve alcuna voce
    /// dall'applicazione, e questa notifica è l'unico canale.
    /// </para>
    /// <para>
    /// Si usa <c>RaiseNotificationEvent</c> e non lo spostamento del focus: l'evento
    /// fa parlare lo screen reader senza muovere il cursore dell'operatore, che è
    /// esattamente il comportamento richiesto dal principio per cui il focus si
    /// sposta solo su azione esplicita.
    /// </para>
    /// </remarks>
    private void OnAnnouncementSpoken(object? sender, Announcement announcement)
        => Dispatcher.Invoke(() =>
        {
            // Qui si usa la notifica e non la regione dinamica: l'annuncio e' un
            // evento puntuale, e la notifica lo fa pronunciare senza spostare il
            // focus. La regione dinamica serve invece ai valori che permangono e
            // che l'operatore puo' rileggere.
            LastAnnouncementText.Text = announcement.Text;

            var peer = UIElementAutomationPeer.FromElement(LastAnnouncementText)
                       ?? UIElementAutomationPeer.CreatePeerForElement(LastAnnouncementText);

            peer?.RaiseNotificationEvent(
                AutomationNotificationKind.Other,
                NotificationProcessing(announcement),
                announcement.Text,
                Guid.NewGuid().ToString());
        });

    /// <summary>Come lo screen reader deve trattare la notifica rispetto a quelle di prima.</summary>
    /// <remarks>
    /// <para>
    /// <b>«La più recente» fa tacere la frase in corso</b>: NVDA, ricevendola, interrompe
    /// quello che sta dicendo. È giusto per gli eventi delle chiamate e per le risposte
    /// ai comandi, dove conta l'ultima notizia, ed era il difetto degli annunci di
    /// stato all'avvio dopo un aggiornamento: registrazione, cuffia e aggiornamento
    /// arrivavano nello stesso secondo e ognuno tagliava a metà quello prima.
    /// </para>
    /// <para>
    /// Gli annunci in coda chiedono invece di essere detti tutti, uno dopo l'altro. La
    /// pipeline li distanzia già da sé, su una stima della durata; questo è il secondo
    /// riparo, per quando la voce dell'operatore è più lenta della stima.
    /// </para>
    /// </remarks>
    private static AutomationNotificationProcessing NotificationProcessing(Announcement announcement)
    {
        if (announcement.Sequential) return AutomationNotificationProcessing.All;

        return announcement.Priority >= AnnouncementPriority.High
            ? AutomationNotificationProcessing.ImportantMostRecent
            : AutomationNotificationProcessing.MostRecent;
    }

    // -----------------------------------------------------------------------
    // Ausiliari
    // -----------------------------------------------------------------------

    private static string DescribeAgent(AgentStatus status) => status switch
    {
        AgentStatus.Available => "disponibile",
        AgentStatus.Paused => "in pausa",
        AgentStatus.LoggedOut => "disconnesso",
        AgentStatus.Busy => "occupato",
        AgentStatus.WrapUp => "post chiamata",
        _ => "sconosciuto",
    };

    /// <summary>
    /// Se la postazione si è chiusa davvero: da qui in avanti le finestre di lavoro che
    /// si chiudono con lei non devono più chiederle niente.
    /// </summary>
    private bool _chiusa;

    private async void OnClosed(object? sender, EventArgs e)
    {
        // LE FINESTRE DI LAVORO SI CHIUDONO CON LA POSTAZIONE.
        //
        // Rubrica, guida, ultime chiamate e messaggi non hanno proprietaria, perche' con
        // la proprietaria ALT+TAB non riportava piu' qui: vedi FinestreNonModali. Quindi
        // nessuno le chiude al posto nostro, e il programma si spegne solo quando si
        // chiude l'ultima finestra. Una rubrica rimasta aperta terrebbe vivo il processo
        // con il telefono fermato qui sotto, e l'operatore crederebbe di essere ancora in
        // servizio. Si arriva qui solo per una chiusura vera: riporre la finestra
        // nell'area di notifica annulla la chiusura in OnClosing, e le lascia aperte.
        //
        // Il segno viene prima della chiusura: il pannello delle impostazioni, chiudendosi,
        // chiede di rileggere le colonne dei suggerimenti, e una postazione che si sta
        // spegnendo non ha piu' niente da rileggere.
        _chiusa = true;
        FinestreNonModali.ChiudiTutte();
        _chats?.ChiudiTutte();

        _suggestionTimer.Stop();
        _clockTimer.Stop();
        StopUpdatePrompt();
        _suggestionSearch?.Dispose();

        _announcements.Spoken -= OnAnnouncementSpoken;
        _queueProvider.SnapshotUpdated -= OnQueueSnapshotUpdated;
        _calls.CallStateChanged -= OnCallStateChanged;
        _transfer.PhaseChanged -= OnTransferPhaseChanged;
        _telephony.RegistrationStateChanged -= OnRegistrationChanged;
        _globalHotkeys.HotkeyPressed -= OnGlobalHotkeyPressed;
        _hotkeyStore.ActiveProfileChanged -= OnHotkeyProfileChanged;
        _settingsService.SettingsChanged -= OnSettingsChanged;
        if (_voicemail is not null) _voicemail.Changed -= OnVoicemailChanged;
        if (_messaging is not null) _messaging.ConversationsChanged -= OnConversationsChanged;

        _globalHotkeys.Dispose();
        _headset?.Dispose();

        // Senza questa riga l'icona resta nell'area di notifica dopo la chiusura,
        // finche' qualcuno non ci passa sopra il mouse: su una postazione dove
        // l'operatore non vede, resterebbe li' per sempre.
        _tray?.Dispose();
        _tray = null;

        try
        {
            await _queueProvider.StopAsync(CancellationToken.None).ConfigureAwait(true);
            await _telephony.StopAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Arresto dei servizi non riuscito");
        }
    }
}
