using System.Reflection;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using BlindPhone.Accessibility;
using BlindPhone.Audio;
using BlindPhone.Contacts;
using BlindPhone.Contacts.SqlServer;
using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Services;
using BlindPhone.Infrastructure;
using BlindPhone.Pbx.Yeastar;
using BlindPhone.Telephony;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BlindPhone.App;

/// <summary>
/// Punto di composizione dell'applicazione.
/// </summary>
/// <remarks>
/// <para>
/// Qui si decide quale implementazione concreta serve ciascuna astrazione del core.
/// È l'unico punto in cui il prodotto sa contemporaneamente di SIPSorcery, di
/// Yeastar, di NAudio e di WPF: tutto il resto lavora sulle interfacce.
/// </para>
/// <para>
/// <b>Il ciclo di pump.</b> L'applicazione fa avanzare a intervalli regolari la
/// pipeline di annuncio, l'orchestratore del trasferimento e il gestore delle
/// chiamate. È una scelta deliberata: i servizi del core non possiedono timer
/// propri, così il loro comportamento temporale resta deterministico nei test. Il
/// prezzo è questo timer, che vive qui e non altrove.
/// </para>
/// </remarks>
public partial class App : Application
{
    /// <summary>
    /// Se mostrare l'avviso di versione beta all'avvio. <b>Oggi è spento.</b>
    /// </summary>
    /// <remarks>
    /// <para>
    /// L'avviso è la finestra che compariva prima della finestra principale e chiedeva
    /// un Invio per proseguire. È stato spento su richiesta: su una postazione che si
    /// avvia più volte al giorno una conferma obbligatoria a ogni avvio è attrito, e
    /// pesa di più proprio su chi non vede, perché va ascoltata per sapere che c'è.
    /// </para>
    /// <para>
    /// <b>Che cosa non viene più detto.</b> Quella finestra era l'unico punto in cui il
    /// programma dichiarava di essere una versione di prova, di non offrire garanzie, e
    /// di non dover essere l'unico mezzo per le chiamate di emergenza. Spegnendola quel
    /// testo non compare più da nessuna parte a tempo di esecuzione: se deve restare
    /// raggiungibile, il posto naturale è un argomento della guida in linea.
    /// </para>
    /// <para>
    /// <b>La finestra resta al suo posto.</b> Non è codice morto per distrazione:
    /// <see cref="BetaNoticeWindow"/> è completa e funzionante — porta anche la
    /// correzione per cui il suo testo arriva davvero agli screen reader — e riaccenderla
    /// costa la sola modifica di questa riga. Cancellarla obbligherebbe a riscriverla al
    /// primo collaudo esterno.
    /// </para>
    /// <para>
    /// È <c>static readonly</c> e non <c>const</c> di proposito: una costante renderebbe
    /// irraggiungibile il ramo sottostante, e la compilazione avvisa. La soluzione
    /// compila a zero avvisi ed è un livello che vale la pena difendere.
    /// </para>
    /// </remarks>
    private static readonly bool AvvisoBetaAllAvvio = false;

    private ServiceProvider? _services;
    private DispatcherTimer? _pumpTimer;
    private SingleInstanceGuard? _singleInstance;

    /// <summary>Canale da cui arrivano i link di chiamata dei secondi avvii.</summary>
    private CallLinkChannel? _callLinks;

    /// <summary>
    /// Riferimenti catturati all'avvio, per il gestore degli errori.
    /// </summary>
    /// <remarks>
    /// Il gestore non deve risolverli dal contenitore: in chiusura il contenitore è
    /// già smontato e la risoluzione solleva un'eccezione <b>dentro il gestore delle
    /// eccezioni</b>, dove non c'è più nessuno a raccoglierla. Il processo termina
    /// con una segnalazione di errore di Windows, ed è quello che succedeva.
    /// </remarks>
    private ILogger<App>? _logger;
    private IAnnouncer? _announcer;

    /// <summary>
    /// Raccoglitore dei rapporti di errore, catturato all'avvio per lo stesso motivo
    /// degli altri due.
    /// </summary>
    /// <remarks>
    /// Anzi, a maggior ragione: i gestori di ultima istanza scattano quando il
    /// processo sta morendo, cioè quando risolvere qualcosa dal contenitore è
    /// l'operazione con meno probabilità di riuscire.
    /// </remarks>
    private CrashReporter? _crashes;

    /// <summary>
    /// Statistiche d'uso, catturate per i gestori degli errori come il raccoglitore dei
    /// rapporti.
    /// </summary>
    /// <remarks>
    /// Restano mute senza un server valido o con la casella spenta: vedi
    /// <see cref="TelemetrySettings"/>.
    /// </remarks>
    private TelemetryService? _telemetry;

    /// <summary>Servizio che applica il tema dei colori. Vive quanto l'applicazione.</summary>
    private ThemeService? _theme;
    private NumLockKeeper? _numLockKeeper;

    /// <summary>Se raccogliere i rapporti, secondo la configurazione.</summary>
    private bool _collectCrashReports = true;

    /// <summary>Indica che la chiusura è iniziata.</summary>
    /// <remarks>
    /// Durante la chiusura i callback in ritardo trovano oggetti già smaltiti: è
    /// atteso e non va annunciato come guasto a chi ha appena chiuso il programma.
    /// </remarks>
    private volatile bool _shuttingDown;

    /// <summary>Servizi disponibili all'applicazione.</summary>
    public IServiceProvider Services => _services
        ?? throw new InvalidOperationException("Servizi non ancora inizializzati");

    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Prima di ogni altra cosa: se una copia e' gia' in esecuzione le si chiede di
        // mostrarsi e si esce subito.
        //
        // Va fatto prima di costruire i servizi, e non dopo: costruirli significa
        // aprire il file di registro, il deposito dei segreti e l'archivio della
        // rubrica, cioe' toccare risorse che appartengono gia' alla copia attiva.
        //
        // Se l'avvio viene da un link di chiamata la guardia lo consegna alla copia
        // attiva invece di chiederle solo di mostrarsi. Qui si riconosce e basta: la
        // verifica vera la fa la finestra principale, che sa dire perche' un link
        // non va.
        var linkDiChiamata = e.Args.FirstOrDefault(CallLinkParser.LooksLikeCallLink);
        _singleInstance = new SingleInstanceGuard(linkDiChiamata);

        // La segnalazione alla copia attiva l'ha gia' inviata la guardia, che poi ha
        // atteso il tempo di cortesia per il caso "chiusa e riaperta subito".
        if (!_singleInstance.IsFirstInstance)
        {
            Shutdown();
            return;
        }

        // Un'eccezione non gestita su un posto operatore significa perdere tutte le
        // chiamate in corso. Si intercetta, si registra e si informa l'operatore,
        // invece di lasciare terminare il processo in silenzio.
        //
        // TRE SORGENTI, PERCHE' TRE SONO I MODI IN CUI UN ERRORE SFUGGE.
        //
        // Il dispatcher raccoglie quelli dell'interfaccia, ed e' l'unico che si
        // possa assorbire: dopo, il programma continua. Gli altri due arrivano da
        // thread di sfondo e da attivita' i cui errori nessuno ha atteso, e li'
        // l'unica cosa che si puo' ancora fare e' lasciarne traccia prima che il
        // processo termini. Senza quella traccia, di un guasto che si presenta una
        // volta ogni tre giorni non resta niente da guardare.
        DispatcherUnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        var settingsService = new SettingsService();
        var settings = settingsService.Load();

        _services = BuildServices(settingsService, settings);

        // Si catturano ora, finche' il contenitore e' vivo: il gestore degli errori
        // deve poter parlare anche quando il contenitore non c'e' piu'.
        _logger = _services.GetService<ILogger<App>>();
        _announcer = _services.GetService<IAnnouncer>();
        _crashes = _services.GetService<CrashReporter>();
        _collectCrashReports = settings.Support.CollectCrashReports;

        // LE STATISTICHE D'USO SI ACCENDONO DA SOLE, UNA VOLTA SOLA.
        //
        // Prima del pacchetto di configurazione, di proposito: un pacchetto che arriva
        // con l'installazione, o con una revisione nuova, e' una scelta dell'ente, e deve
        // poterle rispegnere. Fatta dopo, l'accensione cancellerebbe la sua decisione a
        // ogni installazione nuova. Si annuncia piu' sotto, a finestra principale aperta.
        var statisticheAccese = TurnOnTelemetryByDefault(settingsService, ref settings);

        // Prima di costruire qualunque finestra: un pacchetto di configurazione
        // applicato dopo lascerebbe la postazione a lavorare per una sessione con
        // impostazioni che l'amministratore ha gia' sostituito, e il primo avvio e'
        // proprio quello che deve trovarla configurata.
        settings = ApplyProvisioning(settings);
        LoadConfigurationPolicy(settings);

        // IL TEMA PRIMA DELLA PRIMA FINESTRA.
        //
        // Applicarlo dopo farebbe comparire l'avviso di versione con i colori di
        // partenza e poi ridipingerlo sotto gli occhi di chi lo sta leggendo. Va anche
        // dopo il pacchetto di configurazione, perche' l'amministratore puo' aver
        // deciso il tema per tutte le postazioni dell'ente.
        _theme = new ThemeService(Resources, _services.GetService<ILogger<ThemeService>>());
        _theme.Apply(settings.Accessibility.Theme);

        // Il tema segue l'impostazione senza riavviare: cambiarlo mentre si e' in
        // linea non deve costare la chiamata in corso.
        settingsService.SettingsChanged += (_, aggiornate) => _theme?.Apply(aggiornate.Accessibility.Theme);

        // Il blocco numerico resta acceso finché il programma gira, se l'operatore lo vuole;
        // spuntare o togliere la casella ha effetto subito, senza riavviare.
        _numLockKeeper = new NumLockKeeper();
        _numLockKeeper.SetEnabled(settings.Tray.KeepNumLockOn);
        settingsService.SettingsChanged += (_, aggiornate) => _numLockKeeper?.SetEnabled(aggiornate.Tray.KeepNumLockOn);

        // Prima riga del registro: dice dove sta il registro stesso. Serve a chi
        // dovra' andarlo a prendere dopo una segnalazione.
        _logger?.LogInformation(
            "BlindPhone avviato. Registro diagnostico in {Path}, livello {Level}, conservato {Days} giorni, "
            + "modalita' debug {Debug}",
            _services.GetRequiredService<FileLoggerProvider>().CurrentFilePath,
            _services.GetRequiredService<LogLevelSwitch>().Minimum,
            settings.DiagnosticLogRetentionDays,
            settings.DebugModeEnabled ? "attiva" : "spenta");

        // Non ha un ciclo da far avanzare: basta crearlo, e da quel momento ascolta il
        // motore audio. Va creato qui, prima di qualunque chiamata, perche' nessun altro
        // servizio lo chiede.
        _services.GetRequiredService<AudioDeviceMonitor>();

        StartPumpLoop();

        // LA CHIUSURA DELL'AVVISO NON DEVE SPEGNERE IL PROGRAMMA.
        //
        // Con il comportamento predefinito di WPF l'applicazione termina quando si
        // chiude l'ultima finestra aperta. Durante l'avvio l'unica finestra aperta e'
        // l'avviso di versione beta: premendo "Ho capito" quella finestra si chiude,
        // WPF conclude che non ne resta nessuna e spegne tutto prima che la finestra
        // principale venga creata.
        //
        // E' successo davvero: il registro mostrava avvio, servizi pronti e chiusura a
        // un secondo e mezzo di distanza, senza una sola riga della finestra
        // principale.
        //
        // Con l'avviso spento la riga resta, e vale per qualunque finestra che un
        // domani venga aperta durante l'avvio, prima della principale: e' gia' successo
        // con la domanda sulle statistiche d'uso, tolta il 12 dicembre 2026, e il
        // difetto si ripresenterebbe identico e ugualmente difficile da leggere.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // L'avviso di versione beta viene prima della finestra principale, e dopo
        // l'avvio del ciclo di pump: senza quel ciclo l'annuncio resterebbe in coda e
        // chi non vede si troverebbe davanti una finestra muta in attesa di una
        // conferma che non sa di dover dare.
        //
        // Oggi non viene mostrato: vedi AvvisoBetaAllAvvio.
        if (!AvvisoBetaAllAvvio)
        {
            // Va registrato. Davanti a "l'avviso non compare piu'" la prima domanda e'
            // se sia stato spento di proposito o se la finestra non sia riuscita ad
            // aprirsi, e le due cose si distinguono solo da qui: il secondo caso ha una
            // riga di errore, questo ha questa.
            _logger?.LogInformation("Avviso di versione beta disattivato: non viene mostrato");
        }
        else if (!ShowBetaNotice())
        {
            _logger?.LogInformation("Avvio interrotto: avviso di versione beta non accettato");
            Shutdown();
            return;
        }

        // Prima della finestra principale: e' dal suo primo fuoco che il passaggio fra le
        // finestre comincia a contare quale e' stata usata per ultima.
        RegisterWindowSwitching();

        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();

        // GLI AVVISI DELL'AVVIO VANNO IN CODA, come la configurazione distribuita.
        //
        // Cadono nello stesso secondo della cuffia e della registrazione del telefono,
        // e senza coda ognuno tagliava a meta' quello di prima. Vedi
        // Announcement.Sequential.
        AnnouncePendingCrashReports();
        AnnounceRejectedSecrets();
        AnnounceTelemetryTurnedOn(statisticheAccese);

        // LE STATISTICHE PARTONO DOPO LA FINESTRA, E NON PESANO SULL'AVVIO.
        //
        // Start torna subito: il ciclo gira su un'attivita' di sfondo, e la prima cosa
        // che compone o manda arriva tre minuti dopo. Senza server o con la casella
        // spenta il ciclo gira a vuoto e non apre nessuna connessione.
        _telemetry = _services.GetService<TelemetryService>();
        _telemetry?.Start();

        // LINK DI CHIAMATA: QUELLI DEI SECONDI AVVII E QUELLO DI QUESTO.
        //
        // Il canale si apre adesso e non prima perche' prima non c'e' una finestra a
        // cui dare il numero. Il link con cui e' partito questo processo si consegna
        // a finestra disegnata: prima il campo di composizione non c'e', e
        // l'annuncio partirebbe sopra quello dell'avvio.
        _callLinks = CallLinkChannel.Listen(
            link => Dispatcher.BeginInvoke(() =>
            {
                if (!_shuttingDown) window.ReceiveCallLink(link);
            }),
            _services.GetService<ILogger<CallLinkChannel>>());

        if (linkDiChiamata is not null)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => window.ReceiveCallLink(linkDiChiamata));
        }

        // Da qui in avanti vale di nuovo la regola normale: chiudere l'ultima finestra
        // spegne il programma. La finestra principale, quando l'area di notifica e'
        // attiva, si nasconde invece di chiudersi, quindi resta aperta e il posto
        // operatore continua a ricevere chiamate.
        ShutdownMode = ShutdownMode.OnLastWindowClose;
    }

    /// <summary>
    /// Applica il pacchetto di configurazione distribuito, se ne trova uno nuovo.
    /// </summary>
    /// <returns>La configurazione risultante.</returns>
    /// <remarks>
    /// <para>
    /// È il passaggio che rende utile la preconfigurazione su più postazioni: si
    /// installa il programma, si lascia il pacchetto in
    /// <c>%ProgramData%\BlindPhone</c>, e al primo avvio la postazione è configurata.
    /// </para>
    /// <para>
    /// L'esito viene <b>annunciato</b>. Una configurazione che cambia da sola senza
    /// dire nulla è indistinguibile da un guasto per chi non vede lo schermo:
    /// l'operatore troverebbe dispositivi audio diversi e tasti spostati senza sapere
    /// perché.
    /// </para>
    /// </remarks>
    private AppSettings ApplyProvisioning(AppSettings settings)
    {
        try
        {
            var servizio = _services?.GetService<ConfigurationBundleService>();
            var esito = servizio?.ApplyProvisioningIfNewer();

            if (esito is null) return settings;

            _logger?.LogInformation("Provisioning all'avvio: {Messaggio}", esito.Message);

            _announcer?.Announce(Announcement.High(
                esito.Success
                    ? $"Configurazione aggiornata dall'amministratore. {esito.Message}"
                    : $"Configurazione distribuita non applicata. {esito.Message}",
                DateTimeOffset.Now,
                coalesceKey: "provisioning") with { Sequential = true });

            return esito.Settings ?? settings;
        }
        catch (Exception ex)
        {
            // Un pacchetto malformato non deve impedire l'avvio: la postazione parte
            // con la configurazione che aveva, che e' peggio di quella nuova ma
            // infinitamente meglio di un posto operatore che non parte.
            _logger?.LogError(ex, "Applicazione del pacchetto di configurazione all'avvio non riuscita");
            return settings;
        }
    }

    /// <summary>
    /// Carica il criterio che limita ciò che l'operatore può modificare.
    /// </summary>
    /// <remarks>
    /// I due livelli si leggono qui e si combinano nel servizio: quello di postazione
    /// dal registro di Windows, quello dell'utente dalla configurazione. Il primo
    /// vince, e la differenza fra i due — uno è un vincolo, l'altro una protezione
    /// dall'errore — è documentata in <see cref="Core.Domain.ConfigurationPolicy"/>.
    /// </remarks>
    private void LoadConfigurationPolicy(AppSettings settings)
    {
        try
        {
            var servizio = _services?.GetService<ConfigurationPolicyService>();
            if (servizio is null) return;

            var postazione = _services?.GetService<MachinePolicyStore>()?.Read();

            servizio.Load(
                postazione,
                settings.Policy with
                {
                    Origin = settings.Policy.IsRestrictive
                        ? Core.Domain.PolicyOrigin.User
                        : Core.Domain.PolicyOrigin.None,
                });
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Lettura del criterio di configurazione non riuscita: le impostazioni restano aperte");
        }
    }

    /// <summary>
    /// Aggancia a tutte le finestre il comando che passa da una finestra di BlindPhone
    /// all'altra.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Il profilo è l'istanza attiva condivisa: riassegnare la combinazione dalle
    /// impostazioni vale da subito, come per gli altri tasti locali.
    /// </para>
    /// <para>
    /// Le statistiche si leggono al momento della pressione e non adesso: partono dopo la
    /// finestra principale, e catturarle qui vorrebbe dire non contare mai il comando.
    /// </para>
    /// <para>
    /// Se qualcosa va storto il programma parte lo stesso: senza il passaggio fra le
    /// finestre si lavora con ALT+TAB, senza il posto operatore non si lavora.
    /// </para>
    /// </remarks>
    private void RegisterWindowSwitching()
    {
        try
        {
            var servizi = Services;
            var voce = servizi.GetService<CompositeSpeechOutput>();

            PassaggioFraLeFinestre.Registra(new PassaggioFraLeFinestre(
                servizi.GetRequiredService<HotkeyProfileStore>().Active,
                servizi.GetRequiredService<IAnnouncer>(),
                () => voce?.IsScreenReaderRunning ?? false,
                comando => _telemetry?.RecordCommand(comando, CommandOrigin.Keyboard)));
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Passaggio fra le finestre non attivato: resta ALT+TAB");
        }
    }

    /// <summary>
    /// Segnala all'avvio gli errori registrati e non ancora inviati.
    /// </summary>
    /// <remarks>
    /// <para>
    /// È la parte che rende utile la raccolta automatica. Un errore avvenuto ieri
    /// pomeriggio, su una postazione dove nessuno guarda lo schermo, non lascia
    /// altrimenti alcuna traccia percepibile: il programma si riapre e sembra tutto
    /// a posto, e la segnalazione all'assistenza — se arriva — arriva senza dati.
    /// </para>
    /// <para>
    /// L'annuncio dice <b>quanti</b>, <b>quando</b> e <b>con quale tasto</b>
    /// mandarli. Dire soltanto che qualcosa è andato storto lascerebbe l'operatore
    /// con un'informazione che non può usare.
    /// </para>
    /// </remarks>
    private void AnnouncePendingCrashReports()
    {
        try
        {
            if (_crashes is null || !_collectCrashReports) return;

            var pendenti = _crashes.Pending();
            if (pendenti.Count == 0) return;

            var profilo = _services?.GetService<HotkeyProfileStore>()?.Active;
            var tasto = profilo?.Get(
                            Core.Domain.HotkeyCommand.SendSupportPackage,
                            Core.Domain.HotkeyScope.Local)?.SpeechText
                        ?? "Control Alt I";

            var ultimo = pendenti[0];

            _logger?.LogWarning(
                "Rapporti di errore in attesa di invio: {Count}, il piu' recente del {Data}",
                pendenti.Count, ultimo.OccurredAt);

            var quando = ultimo.OccurredAt.Date == DateTimeOffset.Now.Date
                ? $"oggi alle {ultimo.OccurredAt:HH} e {ultimo.OccurredAt:mm}"
                : $"il {ultimo.OccurredAt:d MMMM} alle {ultimo.OccurredAt:HH} e {ultimo.OccurredAt:mm}";

            var testo = pendenti.Count == 1
                ? $"Nella sessione precedente si e' verificato un errore, {quando}. "
                  + $"Premi {tasto} per segnalarlo all'assistenza"
                : $"Nelle sessioni precedenti si sono verificati {pendenti.Count} errori, "
                  + $"l'ultimo {quando}. Premi {tasto} per segnalarli all'assistenza";

            _announcer?.Announce(Announcement.High(
                testo, DateTimeOffset.Now, EarconKind.PbxLinkDegraded, coalesceKey: "crash:pending")
                with { Sequential = true });
        }
        catch (Exception ex)
        {
            // Un problema qui non deve impedire l'avvio: al massimo l'operatore non
            // sapra' che c'e' un rapporto da mandare, e lo scoprira' aprendo la
            // diagnostica.
            _logger?.LogWarning(ex, "Segnalazione dei rapporti di errore in attesa non riuscita");
        }
    }

    /// <summary>
    /// Dice all'operatore quali credenziali non sono state usate perché il server
    /// configurato è cambiato.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Senza questo annuncio il sintomo sarebbe soltanto «non si registra».</b> Un
    /// account SIP che non parte e un'interrogazione della coda che risponde
    /// «collegamento al centralino interrotto» sono gli stessi sintomi di un
    /// centralino spento, di una rete guasta e di una password sbagliata: l'operatore
    /// cercherebbe il guasto dove non è, e chi amministra non saprebbe che qualcuno ha
    /// cambiato l'indirizzo del server nella configurazione.
    /// </para>
    /// <para>
    /// L'annuncio arriva qui e non al momento della lettura del segreto, perché quella
    /// avviene durante la costruzione dei servizi — prima che esista una voce con cui
    /// parlare.
    /// </para>
    /// </remarks>
    private void AnnounceRejectedSecrets()
    {
        try
        {
            var negati = _services?.GetService<SettingsService>()?.Secrets.Rejected;

            if (negati is null || negati.Count == 0) return;

            foreach (var negato in negati)
            {
                _logger?.LogWarning(
                    "Credenziale {Chiave} non usata: inserita per {Atteso}, configurato {Richiesto}",
                    negato.Key, negato.BoundHost, negato.RequestedHost);
            }

            // Uno per volta, con una chiave di accorpamento diversa: sono richieste di
            // azione distinte — reinserire il Client Secret non reinserisce la
            // password SIP — e accorparle in una frase sola lascerebbe l'operatore a
            // indovinare quante cose deve rimettere.
            foreach (var negato in negati)
            {
                _announcer?.Announce(Announcement.High(
                    negato.Speech,
                    DateTimeOffset.Now,
                    EarconKind.PbxLinkDegraded,
                    coalesceKey: $"secret:rejected:{negato.Key}") with { Sequential = true });
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Segnalazione delle credenziali non utilizzate non riuscita");
        }
    }

    /// <summary>
    /// Mostra l'avviso di versione beta e attende la conferma.
    /// </summary>
    /// <returns><c>true</c> se l'operatore ha accettato e l'avvio può proseguire.</returns>
    /// <remarks>
    /// Se l'avviso non riesce ad aprirsi si prosegue comunque: un posto operatore che
    /// non parte perché non è riuscito a mostrare una finestra informativa sarebbe un
    /// guasto peggiore del problema che l'avviso vuole prevenire. Il fatto viene
    /// registrato.
    /// </remarks>
    private bool ShowBetaNotice()
    {
        try
        {
            var notice = new BetaNoticeWindow(_services!.GetRequiredService<AnnouncementService>());

            return notice.ShowDialog() == true;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Avviso di versione beta non mostrato");
            return true;
        }
    }

    /// <summary>
    /// Accende le statistiche d'uso la prima volta che questa postazione ci passa, e lo
    /// salva.
    /// </summary>
    /// <param name="settingsService">Configurazione su disco.</param>
    /// <param name="settings">Configurazione in uso, aggiornata se cambia.</param>
    /// <returns><c>true</c> se le ha accese adesso: è quello che va annunciato.</returns>
    /// <remarks>
    /// <para>
    /// La regola sta in <see cref="AppSettings.ApplyTelemetryDefault"/>: una volta sola,
    /// con un server valido, anche dove l'operatore aveva risposto no alla domanda che
    /// c'era prima o l'ente aveva bloccato la scheda Diagnostica.
    /// </para>
    /// <para>
    /// <b>Senza salvataggio non vale</b>: le statistiche restano come erano, l'accensione
    /// si riprova al prossimo avvio, e annunciare «accese» direbbe il falso.
    /// </para>
    /// </remarks>
    private bool TurnOnTelemetryByDefault(SettingsService settingsService, ref AppSettings settings)
    {
        try
        {
            var corrente = settingsService.Current;
            if (corrente.TelemetryDefaultApplied) return false;

            var applicata = corrente.ApplyTelemetryDefault(out var accese);

            if (!settingsService.Save(applicata))
            {
                _logger?.LogWarning(
                    "Accensione di partenza delle statistiche d'uso non salvata: si riprova al prossimo avvio");
                return false;
            }

            settings = settingsService.Current;

            if (accese)
            {
                _logger?.LogInformation(
                    "Statistiche d'uso accese di partenza, verso {Server}",
                    settings.Telemetry.BatchEndpoint?.Host);
            }
            else if (!settings.Telemetry.Enabled)
            {
                // Senza un server valido non si accende niente, e l'accensione conta come
                // fatta: un server che arriva dopo con il pacchetto porta la sua scelta.
                _logger?.LogInformation(
                    "Statistiche d'uso non accese di partenza: manca un server https con una chiave di progetto valida");
            }

            return accese;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Accensione di partenza delle statistiche d'uso non riuscita: restano come erano");
            return false;
        }
    }

    /// <summary>
    /// Dice all'operatore che le statistiche d'uso sono state accese, e come si spengono.
    /// </summary>
    /// <param name="accese">Se l'avvio le ha appena accese.</param>
    /// <remarks>
    /// <para>
    /// Si dice a finestra principale aperta: prima di lei nessuno porta l'annuncio a UI
    /// Automation, e con lo screen reader acceso andrebbe perso. Vedi
    /// <see cref="BetaNoticeWindow"/>.
    /// </para>
    /// <para>
    /// <b>Si ricontrolla prima di dirlo.</b> Il pacchetto di configurazione applicato
    /// subito dopo l'accensione può averle rispente, e allora «accese» sarebbe falso.
    /// Con la scheda Diagnostica bloccata l'annuncio lo dice, invece di mandare
    /// l'operatore a una casella che non si lascia cambiare.
    /// </para>
    /// </remarks>
    private void AnnounceTelemetryTurnedOn(bool accese)
    {
        if (!accese) return;

        try
        {
            var servizi = _services!;

            if (!servizi.GetRequiredService<SettingsService>().Current.Telemetry.IsActive) return;

            var modificabile = servizi.GetService<ConfigurationPolicyService>()
                ?.CanEdit(Core.Domain.SettingsSection.Diagnostics) ?? true;

            _announcer?.Announce(Announcement.High(
                TelemetryDefault.Announcement(modificabile),
                DateTimeOffset.Now,
                coalesceKey: "statistiche:accese") with { Sequential = true });
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Accensione delle statistiche d'uso non annunciata");
        }
    }

    private static ServiceProvider BuildServices(SettingsService settingsService, AppSettings settings)
    {
        var services = new ServiceCollection();

        // Registro su file, accanto alla configurazione. Serve a rendere leggibile
        // cio' che finora si poteva solo dedurre: senza, di un guasto segnalato dal
        // campo non resta alcuna traccia dopo la chiusura del programma.
        var logProvider = new FileLoggerProvider(
            Path.Combine(settingsService.DataDirectory, "log"),
            settings.DiagnosticLogRetentionDays);

        services.AddSingleton(logProvider);

        // Il livello vive in un interruttore condiviso invece che nel filtro fisso di
        // Microsoft.Extensions.Logging: e' cio' che permette al pannello di
        // diagnostica di alzare il dettaglio mentre il guasto si sta manifestando,
        // senza riavviare e senza far cadere le chiamate in corso.
        //
        // Finche' il prodotto e' in beta il predefinito e' "tutto", modalita' debug
        // compresa: una beta viene installata per trovare difetti, e un difetto che si
        // presenta una volta ogni tre giorni si indaga soltanto se il registro c'era
        // gia' quando e' successo. Vedi AppSettings.DiagnosticLogLevel, dove sta anche
        // la nota su cosa rimettere a posto quando la beta finisce.
        var logSwitch = new LogLevelSwitch(settings.DebugModeEnabled
            ? LogLevelSwitch.Parse(settings.DiagnosticLogLevel, LogLevel.Debug)
            : LogLevelSwitch.Parse(settings.DiagnosticLogLevel));

        services.AddSingleton(logSwitch);

        var loggerFactory = LoggerFactory.Create(builder => builder
            .AddDebug()
            .AddProvider(logProvider)
            .SetMinimumLevel(LogLevel.Trace)
            .AddFilter((_, level) => logSwitch.IsEnabled(level)));

        services.AddSingleton(loggerFactory);
        services.AddSingleton<ILoggerFactory>(loggerFactory);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));

        // LO STACK SIP SCRIVE NELLO STESSO REGISTRO, E FINORA NON LO FACEVA.
        //
        // SIPSorcery ha un proprio LoggerFactory che, se nessuno gliene assegna uno,
        // resta quello nullo: i messaggi SIP scambiati con il centralino non
        // comparivano da nessuna parte, a nessun livello di dettaglio. Su un registro
        // dichiarato "tutto" era un'omissione che rendeva la parola falsa, e
        // soprattutto toglieva l'unica evidenza che distingue un difetto di BlindPhone
        // da un comportamento del centralino.
        //
        // Il filtro e' lo stesso: a livello normale non si vede nulla di piu' di
        // prima, e il dettaglio compare solo quando l'operatore lo alza.
        SIPSorcery.LogFactory.Set(loggerFactory);

        services.AddSingleton(settingsService);
        services.AddSingleton(settings);
        services.AddSingleton<IClock>(SystemClock.Instance);

        // ------------------------------------------------------------------
        // Accessibilita'
        // ------------------------------------------------------------------

        services.AddSingleton<NvdaScreenReaderBridge>();
        services.AddSingleton<JawsScreenReaderBridge>();

        services.AddSingleton<IEnumerable<IScreenReaderBridge>>(sp =>
        [
            // L'ordine e' quello di preferenza. NVDA e' primo perche' il suo client
            // controller offre anche la riga braille, che l'interfaccia COM di JAWS
            // non espone.
            sp.GetRequiredService<NvdaScreenReaderBridge>(),
            sp.GetRequiredService<JawsScreenReaderBridge>(),
        ]);

        services.AddSingleton(sp => new CompositeSpeechOutput(
            sp.GetRequiredService<IEnumerable<IScreenReaderBridge>>(),
            sp.GetRequiredService<ILogger<CompositeSpeechOutput>>(),

            // Senza, la voce interna usciva sempre dal predefinito di Windows e la
            // scelta «Voce degli annunci» del pannello non aveva effetto. Il motore
            // e' quello che sa dove sta il dispositivo scelto.
            sp.GetRequiredService<NAudioEngine>())
        {
            Mode = Enum.TryParse<SpeechChannelMode>(settings.Accessibility.SpeechChannel, out var mode)
                ? mode
                : SpeechChannelMode.Automatic,
            InternalVoiceEnabled = settings.Accessibility.InternalVoiceEnabled,
            InternalVoiceName = settings.Accessibility.InternalVoiceName,
            InternalVoiceRate = settings.Accessibility.InternalVoiceRate,

            // Il volume degli annunci del pannello Audio regola la voce di BlindPhone:
            // e' la sola voce degli annunci il cui volume dipende da noi.
            InternalVoiceVolume = AudioRouteSettings.ToPercent(settings.Announcements.Volume),
            BrailleEnabled = settings.Accessibility.BrailleEnabled,
        });

        services.AddSingleton<ISpeechOutput>(sp => sp.GetRequiredService<CompositeSpeechOutput>());

        // I dispositivi scelti dall'operatore vanno assegnati QUI, alla costruzione:
        // senza, il motore ricade sul dispositivo di comunicazione predefinito per
        // ogni via, e tutto — suoneria, annunci, conversazione — esce dallo stesso
        // posto qualunque cosa dica il pannello. Vedi AudioSettingsApplier.
        services.AddSingleton(sp =>
        {
            var engine = ActivatorUtilities.CreateInstance<NAudioEngine>(sp);
            AudioSettingsApplier.Apply(engine, settings, sp.GetRequiredService<ILogger<App>>());
            return engine;
        });
        services.AddSingleton<IAudioEngine>(sp => sp.GetRequiredService<NAudioEngine>());
        services.AddSingleton<IAudioDucker>(sp => sp.GetRequiredService<NAudioEngine>());

        services.AddSingleton(sp =>
        {
            var player = new ToneEarconPlayer(
                sp.GetRequiredService<NAudioEngine>(),
                sp.GetRequiredService<ILogger<ToneEarconPlayer>>())
            {
                // Spenti, tacciono i soli segnali che accompagnano un annuncio: la
                // suoneria, i toni della linea e gli allarmi restano. Vedi EarconSwitch.
                Enabled = settings.Accessibility.EarconsEnabled,
                Volume = settings.Accessibility.EarconVolume,
                UseSpatialPanning = settings.Accessibility.EarconSpatialPanning,
            };

            ApplyRingtone(player, settings, sp.GetRequiredService<ILogger<App>>());
            return player;
        });

        services.AddSingleton<IEarconPlayer>(sp => sp.GetRequiredService<ToneEarconPlayer>());

        services.AddSingleton(new AnnouncementContext());

        services.AddSingleton(BuildAnnouncementOptions(settings));

        services.AddSingleton(sp => new AnnouncementService(
            sp.GetRequiredService<ISpeechOutput>(),
            sp.GetRequiredService<IEarconPlayer>(),
            sp.GetRequiredService<AnnouncementContext>(),
            sp.GetRequiredService<AnnouncementOptions>(),
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<IAudioDucker>(),
            sp.GetRequiredService<ILogger<AnnouncementService>>()));

        services.AddSingleton<IAnnouncer>(sp => sp.GetRequiredService<AnnouncementService>());

        // ------------------------------------------------------------------
        // Rubrica
        // ------------------------------------------------------------------

        // La stessa chiave per i due archivi: sono dati della stessa postazione e
        // dello stesso operatore, e due chiavi distinte raddoppierebbero i modi di
        // perderne una senza proteggere da nulla di piu'.
        var chiaveArchivi = settingsService.Secrets.GetOrCreateDatabaseKey();

        services.AddSingleton<IContactRepository>(sp => new SqliteContactRepository(
            Path.Combine(settingsService.DataDirectory, "contacts.db"),
            chiaveArchivi,
            sp.GetRequiredService<ILogger<SqliteContactRepository>>()));

        // La rubrica personale sta nello stesso archivio (D1 di
        // docs/ANALISI-RUBRICA-PERSONALE.md): e' lo stesso oggetto, visto da chi la scrive.
        services.AddSingleton<IPersonalContactBook>(sp =>
            (IPersonalContactBook)sp.GetRequiredService<IContactRepository>());

        // RIALLINEAMENTO DALLA RUBRICA DEL GESTIONALE.
        //
        // L'archivio locale resta quello sopra anche con il collegamento attivo: il
        // server e' la fonte, non il posto da cui si legge mentre il telefono squilla.
        services.AddSingleton(sp => new ContactsSyncService(
            sp.GetRequiredService<IContactRepository>(),
            settingsService.Secrets,
            () => settingsService.Current,
            () =>
            {
                var sessioni = sp.GetRequiredService<CallSessionManager>();
                return sessioni.ActiveCall is not null || sessioni.RingingCall is not null;
            },
            sp.GetRequiredService<ILogger<ContactsSyncService>>(),
            sp.GetRequiredService<ILogger<SqlServerContactSource>>(),
            sp.GetRequiredService<ILogger<BlindPhone.Contacts.Ldap.LdapContactSource>>(),
            sp.GetRequiredService<ILogger<BlindPhone.Contacts.Outlook.OutlookContactSource>>()));

        // Archivio separato da quello della rubrica: il registro delle chiamate
        // contiene dati di traffico con un periodo di conservazione, la rubrica no.
        // Due file distinti significano che svuotare l'uno non tocca l'altro.
        services.AddSingleton<ICallHistoryRepository>(sp => new SqliteCallHistoryRepository(
            Path.Combine(settingsService.DataDirectory, "history.db"),
            chiaveArchivi,
            sp.GetRequiredService<ILogger<SqliteCallHistoryRepository>>()));

        // ------------------------------------------------------------------
        // Telefonia
        // ------------------------------------------------------------------

        // ------------------------------------------------------------------
        // Configurazione distribuita e blocco del pannello
        // ------------------------------------------------------------------

        services.AddSingleton(sp => new MachinePolicyStore(
            sp.GetRequiredService<ILogger<MachinePolicyStore>>()));

        services.AddSingleton(sp => new ConfigurationPolicyService(
            sp.GetRequiredService<ILogger<ConfigurationPolicyService>>()));

        services.AddSingleton(sp => new ConfigurationBundleService(
            settingsService,
            sp.GetRequiredService<HotkeyProfileStore>(),
            sp.GetRequiredService<ILogger<ConfigurationBundleService>>()));

        // ------------------------------------------------------------------
        // Fiducia sui certificati, condivisa fra telefono e centralino
        // ------------------------------------------------------------------

        services.AddSingleton<ICertificateTrustStore>(sp => new CertificateTrustStore(
            settingsService.DataDirectory,
            sp.GetRequiredService<ILogger<CertificateTrustStore>>()));

        // La richiesta di fiducia arriva su un thread qualsiasi e va portata
        // sull'interfaccia: l'annunciatore si risolve al momento dell'uso perche' il
        // servizio di fiducia nasce prima della pipeline di annuncio.
        services.AddSingleton<ICertificateTrustPrompt>(sp => new DispatcherCertificateTrustPrompt(
            () => sp.GetService<IAnnouncer>(),
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<DispatcherCertificateTrustPrompt>>()));

        services.AddSingleton(sp => new CertificateTrustService(
            sp.GetRequiredService<ICertificateTrustStore>(),
            sp.GetRequiredService<ICertificateTrustPrompt>(),
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<CertificateTrustService>>())
        {
            AcceptAnyCertificate = settings.Pbx.AcceptAnyCertificate,
        });

        // ------------------------------------------------------------------
        // Segnalazione all'assistenza
        // ------------------------------------------------------------------

        services.AddSingleton(sp => new CrashReporter(
            settingsService.DataDirectory,
            sp.GetRequiredService<ILogger<CrashReporter>>()));

        services.AddSingleton(sp => new SupportPackageService(
            settingsService,
            sp.GetRequiredService<FileLoggerProvider>(),
            sp.GetRequiredService<CrashReporter>(),
            sp.GetRequiredService<ILogger<SupportPackageService>>()));

        // ------------------------------------------------------------------
        // Statistiche d'uso
        // ------------------------------------------------------------------

        // Lo stato della postazione si compone qui perche' qui si conoscono tutte le
        // parti: la configurazione, i ponti verso gli screen reader, il criterio in
        // vigore. Le parti si catturano ora e non si risolvono dal contenitore a ogni
        // giro, perche' il giro gira sullo sfondo e in chiusura il contenitore e' gia'
        // smontato.
        services.AddSingleton(sp =>
        {
            var chiamate = sp.GetRequiredService<CallSessionManager>();
            var criterio = sp.GetRequiredService<ConfigurationPolicyService>();
            var voce = sp.GetRequiredService<CompositeSpeechOutput>();
            var lettori = sp.GetRequiredService<IEnumerable<IScreenReaderBridge>>().ToList();
            var rubricaPersonale = sp.GetRequiredService<IPersonalContactBook>();
            var versione = TelemetryVersion();

            return new TelemetryService(
                settingsService,
                versione,
                () => TelemetryFactsBuilder.FromSettings(settingsService.Current, versione) with
                {
                    ScreenReader = DescribeScreenReader(lettori, voce),
                    HighContrast = ThemeService.HighContrast,
                    PersonalContacts = HaContattiPersonali(rubricaPersonale),

                    // Quello in vigore e non quello del file: un criterio di postazione
                    // scritto nel registro vince su tutto, ed e' lui che conta.
                    Policy = TelemetryFactsBuilder.PolicyName(
                        criterio.Effective.IsRestrictive ? criterio.Effective.Origin : Core.Domain.PolicyOrigin.None),
                },
                () => chiamate.LiveCalls.Count > 0,
                logger: sp.GetRequiredService<ILogger<TelemetryService>>(),
                clientLogger: sp.GetRequiredService<ILogger<PostHogClient>>());
        });

        services.AddSingleton(sp => CreateTelephonyEngine(sp, settingsService, settings));
        services.AddSingleton<ITelephonyEngine>(sp => sp.GetRequiredService<SwitchableTelephonyEngine>());

        // Il pannello delle impostazioni non e' modale e tiene una copia degli account:
        // con il pannello aperto l'account predefinito non si cambia da qui. Vedi
        // SipAccountSwitcher.SetDefault.
        services.AddSingleton(sp => new SipAccountSwitcher(
            settingsService,
            sp.GetRequiredService<SwitchableTelephonyEngine>(),
            sp.GetRequiredService<CallSessionManager>(),
            sp.GetRequiredService<IAnnouncer>(),
            sp.GetRequiredService<ILogger<SipAccountSwitcher>>(),
            () => FinestreNonModali.Aperta<SettingsWindow>() is not null));

        // I tasti che il livello Principiante suggerisce si chiedono al profilo attivo
        // e alla modalita' di interazione nel momento dell'annuncio: cambiano entrambi a
        // caldo, e un suggerimento rimasto indietro manderebbe a premere un tasto che
        // non fa piu' quella cosa.
        services.AddSingleton(sp =>
        {
            var tasti = sp.GetRequiredService<HotkeyProfileStore>();
            var configurazione = sp.GetRequiredService<SettingsService>();

            return new CallAnnouncementMapper(
                settings.Accessibility.DigitGrouping,
                settings.Accessibility.Verbosity,
                settings.Accessibility.EarconsEnabled,
                comando => CallKeyHints.KeyName(
                    tasti.Active,
                    configurazione.Current.Interaction == Core.Domain.InteractionMode.Simplified,
                    comando));
        });

        // I nomi dei tasti citati dagli annunci della conferenza vengono dal profilo
        // attivo, come quelli del trasferimento e per lo stesso motivo.
        services.AddSingleton(sp => BuildConferenceOptions(
            sp.GetRequiredService<HotkeyProfileStore>().Active));

        services.AddSingleton(sp => new CallSessionManager(
            sp.GetRequiredService<ITelephonyEngine>(),
            sp.GetRequiredService<IAnnouncer>(),
            sp.GetRequiredService<CallAnnouncementMapper>(),
            sp.GetRequiredService<AnnouncementContext>(),
            sp.GetRequiredService<IContactRepository>(),
            sp.GetRequiredService<AnnouncementOptions>(),
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<CallSessionManager>>(),
            sp.GetRequiredService<IEarconPlayer>(),
            sp.GetRequiredService<ConferenceOptions>())
        {
            // La soglia degli interni decide la suoneria e la parola «interno»
            // dell'annuncio; il salvataggio del pannello la aggiorna dal vivo.
            MaxInternalNumberLength = sp.GetRequiredService<SettingsService>().Current.Calls.MaxInternalNumberLength,
        });

        // Il nome del tasto di trasferimento che compare negli annunci viene dal
        // profilo attivo: se restasse fissato al predefinito, chi rimappa il tasto si
        // sentirebbe dire di premerne un altro.
        // Registra le chiamate concluse nell'elenco delle ultime chiamate.
        services.AddSingleton(sp => new CallHistoryService(
            sp.GetRequiredService<CallSessionManager>(),
            sp.GetRequiredService<ICallHistoryRepository>(),
            sp.GetRequiredService<ILogger<CallHistoryService>>()));

        services.AddSingleton(sp => BuildTransferOptions(
            settings, sp.GetRequiredService<HotkeyProfileStore>().Active));

        // Il sorvegliante del segnale di ascolto: senza di lui l'orchestratore
        // dichiara l'inclusione non disponibile, che e' il comportamento voluto.
        services.AddSingleton(sp => new IntrusionMonitor(
            sp.GetRequiredService<ITelephonyEngine>(),
            sp.GetRequiredService<CallSessionManager>(),
            sp.GetRequiredService<IAnnouncer>(),
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<IntrusionMonitor>>()));

        // Dice all'operatore che la voce dell'interlocutore non arriva: da casa, dietro
        // il router, e' il guasto piu' probabile e il piu' muto. Vedi OneWayAudioMonitor.
        services.AddSingleton(sp => new OneWayAudioMonitor(
            sp.GetRequiredService<ITelephonyEngine>(),
            sp.GetRequiredService<CallSessionManager>(),
            sp.GetRequiredService<IAnnouncer>(),
            sp.GetRequiredService<ILogger<OneWayAudioMonitor>>()));

        // Dice all'operatore che la cuffia e' sparita e l'audio e' passato su un'altra
        // uscita, prima che parli a voce alta di cose riservate. Vedi AudioDeviceMonitor.
        services.AddSingleton(sp => new AudioDeviceMonitor(
            sp.GetRequiredService<IAudioEngine>(),
            sp.GetRequiredService<IAnnouncer>(),
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<AudioDeviceMonitor>>()));

        services.AddSingleton(sp => new TransferOrchestrator(
            sp.GetRequiredService<ITelephonyEngine>(),
            sp.GetRequiredService<CallSessionManager>(),
            sp.GetRequiredService<IAnnouncer>(),
            sp.GetRequiredService<IContactRepository>(),
            sp.GetRequiredService<TransferOptions>(),
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<TransferOrchestrator>>(),
            sp.GetRequiredService<PresenceMonitorService>(),
            sp.GetRequiredService<IntrusionMonitor>(),
            sp.GetRequiredService<ColleagueWaitService>()));

        // Attesa su interno occupato: il cliente destinato a un collega occupato resta in
        // attesa con musica e messaggio e passa al collega appena si libera. Spenta di
        // partenza; la configura il tecnico nella scheda «Attesa su occupato». Le opzioni
        // sono un'istanza sola, che LiveSettingsApplier aggiorna a ogni salvataggio.
        services.AddSingleton(sp =>
        {
            var options = new ColleagueWaitOptions();
            settings.ColleagueWait.ApplyTo(options);
            return options;
        });

        services.AddSingleton(sp => new HoldAudioSource(
            sp.GetRequiredService<RemoteVoice>(),
            sp.GetRequiredService<ILogger<HoldAudioSource>>()));

        services.AddSingleton(sp => new RelayLineHost(
            sp, settingsService, sp.GetRequiredService<ILogger<RelayLineHost>>()));

        services.AddSingleton(sp =>
        {
            var relay = sp.GetRequiredService<RelayLineHost>();

            var wait = new ColleagueWaitService(
                sp.GetRequiredService<ITelephonyEngine>(),
                sp.GetRequiredService<CallSessionManager>(),
                sp.GetRequiredService<IAnnouncer>(),
                sp.GetRequiredService<ColleagueWaitOptions>(),
                sp.GetRequiredService<HoldAudioSource>(),
                relay,
                sp.GetRequiredService<PresenceMonitorService>(),
                sp.GetRequiredService<IClock>(),
                sp.GetRequiredService<ILogger<ColleagueWaitService>>())
            {
                // L'interno dell'operatore, a cui tornano i clienti dall'appoggio.
                OperatorExtension = () => settingsService.Current.ActiveSipAccount.Username,
            };

            relay.HasCustomers = () => wait.Customers.Any(c => c.Place == Core.Domain.WaitPlace.Appoggio);
            wait.CustomersChanged += (_, _) => relay.RetryPending();
            return wait;
        });

        // ------------------------------------------------------------------
        // Centralino
        // ------------------------------------------------------------------

        // Commutabile come il motore telefonico: chi cambia il collegamento all'API
        // nelle impostazioni lo vede applicato subito, senza riavviare. Vedi
        // SwitchableQueueProvider e LiveSettingsApplier.
        services.AddSingleton(sp => new SwitchableQueueProvider(
            CreateQueueProvider(sp, settingsService, settings),
            sp.GetRequiredService<ILogger<SwitchableQueueProvider>>()));

        services.AddSingleton<IQueueProvider>(sp => sp.GetRequiredService<SwitchableQueueProvider>());

        // Stato degli interni: libero, occupato, fuori servizio. Vive in memoria e
        // non nell'archivio, perche' una presenza conservata fra un avvio e l'altro
        // sarebbe una presenza vecchia — vedi PresenceMonitorService.
        services.AddSingleton(sp => new PresenceMonitorService(
            sp.GetRequiredService<IQueueProvider>(),
            sp.GetRequiredService<ITelephonyEngine>(),
            sp.GetRequiredService<ILogger<PresenceMonitorService>>()));

        // QUADRO DEI COLLEGHI IN TURNO.
        //
        // Prende lo stato dalla strada migliore che c'e': l'API del centralino o le
        // sottoscrizioni SIP quando esistono, altrimenti il sondaggio di
        // raggiungibilita', che e' l'unica strada che funzioni su un impianto che
        // rifiuta le sottoscrizioni. Vedi ShiftBoardService.
        //
        // Il sondaggio si prende dal motore telefonico al momento dell'uso e non qui:
        // prima dell'avvio del motore non esiste un trasporto SIP su cui chiedere, e
        // catturarlo adesso significherebbe catturare null per sempre.
        services.AddSingleton(sp => new ShiftBoardService(
            () => sp.GetRequiredService<ITelephonyEngine>().ReachabilityProbe,
            sp.GetRequiredService<PresenceMonitorService>(),
            sp.GetRequiredService<IContactRepository>(),
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<ShiftBoardService>>()));

        // Orologio del turno e stato di pausa della postazione. Vive nel contenitore e
        // non nella finestra perche' e' stato di dominio, non di interfaccia: la
        // finestra lo mostra, ma chi decide se la postazione accetta chiamate e'
        // altrove.
        services.AddSingleton(sp => new DutyStatusService(sp.GetRequiredService<IClock>()));

        // SEGRETERIA TELEFONICA.
        //
        // Si aggancia al motore e non all'account: il motore e' l'involucro che resta
        // lo stesso quando l'operatore cambia account, e da li' arrivano le notifiche
        // di qualunque account sia in uso. La finestra principale lo prende al
        // momento della costruzione, cioe' prima che il motore parta, e per questo non
        // perde la prima notifica — quella che dice i messaggi lasciati di notte.
        services.AddSingleton(sp => new VoicemailService(
            sp.GetRequiredService<ITelephonyEngine>(),
            sp.GetRequiredService<IAnnouncer>(),
            sp.GetRequiredService<ILogger<VoicemailService>>()));

        // MESSAGGI ISTANTANEI AI COLLEGHI.
        //
        // Si agganciano al motore commutabile per la stessa ragione della segreteria:
        // le conversazioni sopravvivono al cambio di account. La finestra principale
        // prende il servizio quando nasce, cioe' prima che il motore parta, e per
        // questo non perde un messaggio arrivato nei primi istanti.
        services.AddSingleton(sp => new InstantMessagingService(
            sp.GetRequiredService<ITelephonyEngine>(),
            sp.GetRequiredService<IAnnouncer>(),
            sp.GetRequiredService<IContactRepository>(),
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<InstantMessagingService>>())
        {
            DigitGrouping = settings.Accessibility.DigitGrouping,
        });

        services.AddSingleton(sp => new FinestreDeiMessaggi(
            sp.GetRequiredService<InstantMessagingService>(),
            sp.GetRequiredService<IContactRepository>(),
            sp.GetRequiredService<IAnnouncer>(),
            sp.GetRequiredService<HotkeyProfile>(),
            settingsService,
            sp.GetRequiredService<ILogger<ChatWindow>>()));

        // Voce degli avvisi destinati a chi e' in linea. Distinta da quella degli
        // annunci: quella parla all'operatore e obbedisce alla sua configurazione,
        // questa parla all'interlocutore e non ha nulla da configurare.
        services.AddSingleton(sp => new RemoteVoice(sp.GetRequiredService<ILogger<RemoteVoice>>()));

        services.AddSingleton(sp => new CallRecordingController(
            sp.GetRequiredService<CallSessionManager>(),
            sp.GetRequiredService<ITelephonyEngine>(),
            sp.GetRequiredService<IAnnouncer>(),
            sp.GetRequiredService<RemoteVoice>(),
            settingsService,
            sp.GetRequiredService<ILogger<CallRecordingController>>()));

        services.AddSingleton(sp => new QueueMonitorService(
            sp.GetRequiredService<IQueueProvider>(),
            sp.GetRequiredService<IAnnouncer>(),
            sp.GetRequiredService<AnnouncementOptions>(),
            settings.Accessibility.DigitGrouping,
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<QueueMonitorService>>()));

        // ------------------------------------------------------------------
        // Scorciatoie e interfaccia
        // ------------------------------------------------------------------

        // Il deposito dei profili e' il proprietario della mappa dei tasti; il profilo
        // attivo che si registra qui e' l'istanza viva che tutti condividono, e che
        // cambia contenuto senza essere sostituita quando l'operatore salva una
        // configurazione diversa. Vedi HotkeyProfileStore.
        services.AddSingleton(sp => new HotkeyProfileStore(
            settingsService.DataDirectory,
            sp.GetRequiredService<ILogger<HotkeyProfileStore>>()));

        services.AddSingleton(sp => sp.GetRequiredService<HotkeyProfileStore>().Active);
        services.AddSingleton<HotkeyConflictDetector>();
        services.AddSingleton<GlobalHotkeyRegistrar>();

        // Pulsanti della cuffia. Il sorvegliante e' unico perche' e' unico l'elenco
        // delle cuffie aperte: il pannello delle impostazioni lo interroga per
        // elencarle, la finestra principale ne riceve i pulsanti.
        services.AddSingleton<HeadsetMonitor>();
        services.AddSingleton<HeadsetController>();

        // Porta ogni salvataggio dentro i servizi gia' avviati, cosi' le impostazioni
        // valgono subito e non al riavvio. Vedi LiveSettingsApplier.
        services.AddSingleton(sp => new LiveSettingsApplier(
            sp, settingsService, sp.GetRequiredService<ILogger<LiveSettingsApplier>>()));

        // Uno solo per processo: lo scaricamento in sottofondo di un aggiornamento
        // sopravvive alla finestra che l'ha chiesto, e due scaricamenti dello stesso
        // pacchetto scriverebbero lo stesso file. Vedi BackgroundUpdateDownloader.
        services.AddSingleton<BackgroundUpdateDownloader>();

        services.AddSingleton<MainWindow>();

        // Transitorie: il pannello impostazioni rilegge la configurazione a ogni
        // apertura, cosi' una modifica fatta a mano nel file JSON si vede senza
        // dover riavviare l'applicazione; la rubrica riparte pulita a ogni apertura
        // invece di conservare la ricerca precedente, che a distanza di ore sarebbe
        // solo un risultato vecchio da cancellare.
        services.AddTransient<SettingsWindow>();
        services.AddTransient<ContactsWindow>();
        services.AddTransient<PersonalContactWindow>();
        services.AddTransient<Func<PersonalContactWindow>>(sp => sp.GetRequiredService<PersonalContactWindow>);
        services.AddTransient<CallHistoryWindow>();

        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Sceglie il motore telefonico: quello reale se l'account SIP è configurato,
    /// altrimenti quello simulato.
    /// </summary>
    /// <remarks>
    /// Il ripiego sul motore simulato non è una scorciatoia di sviluppo: consente di
    /// avviare l'applicazione su una postazione non ancora configurata e di
    /// esercitare tutte le scorciatoie, che è esattamente ciò che serve nella
    /// formazione di un operatore appena assunto. Lo stato viene comunque annunciato,
    /// perché nessuno deve credere di essere in servizio quando non lo è.
    /// </remarks>
    /// <summary>
    /// Costruisce il motore telefonico commutabile, con l'account predefinito.
    /// </summary>
    /// <remarks>
    /// Restituisce sempre l'involucro commutabile e non il motore concreto: è quello
    /// che permette di cambiare account senza riavviare, tenendo ferma la superficie
    /// su cui mezzo prodotto si è agganciato. Vedi
    /// <see cref="SwitchableTelephonyEngine"/>.
    /// </remarks>
    private static SwitchableTelephonyEngine CreateTelephonyEngine(
        IServiceProvider sp,
        SettingsService settingsService,
        AppSettings settings)
    {
        var iniziale = settings.ActiveSipAccount;

        return new SwitchableTelephonyEngine(
            account => BuildEngine(sp, settingsService, account),
            iniziale.IsUsable ? BuildAccountOptions(iniziale, settingsService) : null,
            sp.GetRequiredService<ILogger<SwitchableTelephonyEngine>>());
    }

    /// <summary>Costruisce il motore concreto per un account, o quello simulato.</summary>
    private static ITelephonyEngine BuildEngine(
        IServiceProvider sp,
        SettingsService settingsService,
        SipAccountOptions? account)
    {
        if (account is null)
        {
            sp.GetRequiredService<ILogger<App>>()
                .LogWarning("Account SIP non configurato: avvio in modalita' simulata");

            return new FakeTelephonyEngine(sp.GetRequiredService<IClock>());
        }

        // Il motore audio va passato: senza, la chiamata si instaura ma non passa
        // audio in nessuna direzione, e il centralino la chiude dopo pochi secondi
        // per assenza di flusso RTP.
        return new SipTelephonyEngine(
            account,
            sp.GetRequiredService<NAudioEngine>(),
            BuildAudioTuning(settingsService.Current),
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<SipTelephonyEngine>>(),
            sp.GetRequiredService<ILogger<SipAudioEndPoint>>(),
            sp.GetRequiredService<ILogger<SipPresenceSource>>(),
            sp.GetRequiredService<ILogger<SipOptionsProbe>>(),

            // La politica di fiducia sui certificati e' la stessa del connettore
            // dell'API: un certificato gia' approvato per il centralino non va
            // riapprovato quando la stessa macchina si presenta sulla porta SIP.
            sp.GetRequiredService<CertificateTrustService>(),
            messageWaitingLogger: sp.GetRequiredService<ILogger<SipMessageWaitingSource>>(),
            instantMessagingLogger: sp.GetRequiredService<ILogger<SipInstantMessaging>>());
    }

    /// <summary>
    /// Traduce un account configurato nei parametri del motore telefonico.
    /// </summary>
    /// <param name="sip">Account come sta nella configurazione.</param>
    /// <param name="settingsService">Servizio di configurazione, per il deposito dei segreti.</param>
    /// <remarks>
    /// <para>
    /// La password si legge con la chiave dell'account e non con quella storica: è
    /// ciò che permette a più account di coesistere senza sovrascriversi la
    /// credenziale. Vedi <see cref="SipSettings.PasswordKey"/>.
    /// </para>
    /// <para>
    /// <b>E si legge per l'host a cui sta per essere inviata.</b> Cambiare il
    /// registrar tenendo lo stesso identificativo di account faceva usare la password
    /// memorizzata verso il server nuovo, e bastava una riga in <c>settings.json</c>
    /// o un pacchetto di configurazione distribuito. Adesso un registrar diverso da
    /// quello per cui la password è stata inserita non la riceve: l'account non si
    /// registra, e l'operatore sente perché.
    /// </para>
    /// </remarks>
    internal static SipAccountOptions BuildAccountOptions(SipSettings sip, SettingsService settingsService)
    {
        var impostazioni = settingsService.Current;
        var rete = impostazioni.Network;

        return BuildAccountCore(sip, settingsService) with
        {
            // La porta scritta nell'account vince su quella della postazione: era una scelta
            // fatta per quel centralino, prima che la sezione rete esistesse.
            LocalPort = sip.LocalPort > 0 ? sip.LocalPort : Math.Max(0, rete.SipLocalPort),
            RtpPortMin = rete.RtpPortMin,
            RtpPortMax = rete.RtpPortMax,
            UserAgent = string.IsNullOrWhiteSpace(rete.UserAgent) ? DefaultUserAgent : rete.UserAgent.Trim(),

            BackupRegistrar = string.IsNullOrWhiteSpace(sip.BackupRegistrar) ? null : sip.BackupRegistrar.Trim(),

            // Letta per l'indirizzo della riserva, non per quello dell'account: e' un altro
            // destinatario, e la password lo raggiunge solo se qualcuno l'ha salvata con
            // quell'indirizzo davanti. Vedi SipSettings.BackupPasswordKey.
            BackupPassword = string.IsNullOrWhiteSpace(sip.BackupRegistrar)
                ? string.Empty
                : settingsService.Secrets.GetForHost(
                    sip.BackupPasswordKey,
                    sip.BackupRegistrar,
                    $"la password dell'account SIP {sip.Name} per il server di riserva"),

            AcceptCallsOnlyFromServer = sip.AcceptCallsOnlyFromServer,
            DtmfMethod = Core.Domain.DtmfRouting.Parse(sip.DtmfMethod),
            Dialing = BuildDialingRules(sip, impostazioni.Calls.MaxInternalNumberLength),
        };
    }

    /// <summary>
    /// Come la postazione si presenta al centralino quando la sezione rete non dice altro.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Nome e versione, senza il suffisso della compilazione: nei registri del centralino
    /// l'assistenza deve leggere che programma e che versione gira sulla postazione, ed è la
    /// stessa forma che la diagnostica mostra.
    /// </para>
    /// <para>
    /// <b>Senza spazi.</b> La versione informativa durante la beta è «1.0.25.3 beta», e
    /// per la RFC 3261 uno spazio nell'intestazione separa due prodotti: il centralino
    /// leggerebbe «BlindPhone/1.0.25.3» e un secondo prodotto «beta». Con il trattino
    /// resta un prodotto solo, <c>BlindPhone/1.0.25.3-beta</c>.
    /// </para>
    /// </remarks>
    internal static string DefaultUserAgent { get; } =
        "BlindPhone/" + string.Join('-', ((typeof(App).Assembly
                                               .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                                               .InformationalVersion.Split('+')[0]
                                           ?? typeof(App).Assembly.GetName().Version?.ToString()
                                           ?? "sconosciuta"))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    /// <summary>Le regole di composizione dell'account, come le usa il motore.</summary>
    /// <param name="sip">Account.</param>
    /// <param name="maxInternalLength">Soglia oltre la quale un numero è esterno, dalla scheda Chiamate.</param>
    internal static Core.Domain.DialingRules BuildDialingRules(SipSettings sip, int maxInternalLength) => new()
    {
        OutsideLinePrefix = Core.Domain.DialingRules.NormalizeOutsideLinePrefix(sip.OutsideLinePrefix),
        International = Core.Domain.DialingRules.ParseInternational(sip.InternationalFormat),

        // Si rileggono anche se il pannello li salva gia' normalizzati: il file si puo'
        // scrivere a mano, e «+39 899» deve bloccare come «899».
        BlockedPrefixes = Core.Domain.DialingRules.ParsePrefixes(string.Join('\n', sip.BlockedPrefixes)),
        MaxInternalNumberLength = maxInternalLength,
    };

    private static SipAccountOptions BuildAccountCore(SipSettings sip, SettingsService settingsService) => new()
    {
        Name = sip.Name,
        DisplayName = sip.DisplayName,
        OutboundCallerId = sip.OutboundCallerId,
        Srtp = Enum.TryParse<Core.Domain.SrtpPolicy>(sip.Srtp, out var srtp)
            ? srtp
            : Core.Domain.SrtpPolicy.Disabled,
        Username = sip.Username,
        AuthId = sip.AuthId,
        Password = settingsService.Secrets.GetForHost(
            sip.PasswordKey,
            sip.EffectiveRegistrar,
            $"la password dell'account SIP {sip.Name}"),
        Domain = sip.Domain,
        Registrar = sip.Registrar,
        OutboundProxy = sip.OutboundProxy,
        Transport = Enum.TryParse<SipTransportKind>(sip.Transport, out var transport)
            ? transport
            : SipTransportKind.Udp,
        LocalPort = sip.LocalPort,
        RegistrationExpiry = sip.RegistrationExpiry,
        CodecPreference = sip.CodecPreference,
        StunServer = sip.StunServer,
        Ice = sip.Ice,
        KeepAliveSeconds = sip.KeepAliveSeconds,
    };

    /// <summary>
    /// Sceglie il connettore di coda: quello Yeastar se il collegamento è attivo e
    /// configurato, altrimenti quello inerte.
    /// </summary>
    /// <remarks>
    /// Il connettore inerte non è un ripiego di emergenza ma una configurazione
    /// legittima: su un centralino che non espone l'API non c'è nulla da collegare,
    /// e insistere produce soltanto un avviso di guasto a ogni interrogazione della
    /// coda. Il posto operatore resta pienamente utilizzabile per chiamare,
    /// rispondere, trasferire e consultare la rubrica.
    /// <para>
    /// Ogni chiamata costruisce un connettore nuovo, con il suo client e il suo flusso
    /// di eventi: è quello che serve per sostituirlo a caldo, e il vecchio si porta via
    /// i suoi alla chiusura.
    /// </para>
    /// </remarks>
    internal static IQueueProvider CreateQueueProvider(
        IServiceProvider sp,
        SettingsService settingsService,
        AppSettings settings)
    {
        if (BuildPbxConnection(settingsService, settings) is not { } options)
        {
            sp.GetRequiredService<ILogger<App>>().LogInformation(
                settings.Pbx.Enabled
                    ? "Centralino non configurato: le chiamate in coda non saranno visibili"
                    : "Collegamento al centralino disattivato nelle impostazioni");

            return new DisabledQueueProvider(sp.GetRequiredService<IClock>());
        }

        var api = new YeastarApiClient(
            options,
            httpClient: null,
            sp.GetRequiredService<ILogger<YeastarApiClient>>(),
            sp.GetRequiredService<CertificateTrustService>());

        var events = new YeastarEventStream(options, api, sp.GetRequiredService<ILogger<YeastarEventStream>>());

        return new YeastarQueueProvider(
            options,
            api,
            events,
            sp.GetRequiredService<IClock>(),
            sp.GetRequiredService<ILogger<YeastarQueueProvider>>());
    }

    /// <summary>
    /// Parametri del collegamento all'API, oppure <c>null</c> se il collegamento è
    /// spento o non configurato.
    /// </summary>
    /// <param name="settingsService">Servizio di configurazione, per il Client Secret.</param>
    /// <param name="settings">Configurazione da cui comporli.</param>
    internal static YeastarOptions? BuildPbxConnection(SettingsService settingsService, AppSettings settings)
    {
        var pbx = settings.Pbx;
        var configured = !string.IsNullOrWhiteSpace(pbx.Host) && !string.IsNullOrWhiteSpace(pbx.ClientId);

        return pbx.Enabled && configured ? BuildYeastarOptions(settingsService, settings) : null;
    }

    /// <summary>
    /// Applica le due suonerie scelte dall'operatore, delle chiamate esterne e degli
    /// interni: una di quelle installate, il segnale breve o un suo file.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Quale suono, e che cosa succede se non si legge, lo decidono
    /// <see cref="Suonerie.Carica(AppSettings, ILogger)"/> e
    /// <see cref="Suonerie.CaricaInterni"/>: una suoneria che non suona è il guasto
    /// peggiore possibile su un posto operatore, e ogni ricaduta finisce su un suono che
    /// c'è.
    /// </para>
    /// <para>
    /// <b>Il file si legge qui, una volta, e si tiene in memoria</b>: vedi
    /// <see cref="SuonoInMemoria"/>. Si richiama a ogni salvataggio, anche quando la
    /// scelta non cambia, così un file sostituito sul disco con lo stesso nome vale
    /// dal salvataggio successivo.
    /// </para>
    /// </remarks>
    internal static void ApplyRingtone(ToneEarconPlayer player, AppSettings settings, ILogger logger)
    {
        player.SetCustomSound(EarconKind.IncomingCall, Suonerie.Carica(settings, logger));
        player.SetCustomSound(EarconKind.IncomingInternalCall, Suonerie.CaricaInterni(settings, logger));
    }

    /// <summary>Traduce le impostazioni di regolazione audio nei parametri del motore.</summary>
    internal static AudioTuningOptions BuildAudioTuning(AppSettings settings) => new()
    {
        JitterBufferMilliseconds = settings.Audio.JitterBufferMs,
        MaxBufferMilliseconds = settings.Audio.MaxBufferMs,
        DeviceLatencyMilliseconds = settings.Audio.DeviceLatencyMs,
        PacketMilliseconds = settings.Audio.PacketMs,
    };

    internal static AnnouncementOptions BuildAnnouncementOptions(AppSettings settings) => new()
    {
        QueueMode = settings.Accessibility.QueueMode,
        SilenceDuringConversation = settings.Accessibility.SilenceDuringConversation,
        QueueWaitThreshold = TimeSpan.FromSeconds(settings.Accessibility.QueueWaitThresholdSeconds),
        HoldReminderInterval = TimeSpan.FromSeconds(settings.Accessibility.HoldReminderSeconds),
    };

    internal static TransferOptions BuildTransferOptions(AppSettings settings, HotkeyProfile hotkeys) => new()
    {
        Mode = Enum.TryParse<TransferInteractionMode>(settings.Calls.TransferMode, out var mode)
            ? mode
            : TransferInteractionMode.ProgressiveDoubleTap,
        DoubleTapWindow = TimeSpan.FromMilliseconds(settings.Accessibility.DoubleTapWindowMs),
        ConsultationTimeout = TimeSpan.FromSeconds(settings.Calls.ConsultationTimeoutSeconds),
        ConfirmExternalDestinations = settings.Calls.ConfirmExternalTransfers,
        WarnOnUnavailableDestination = settings.Calls.WarnOnUnavailableDestination,
        MaxInternalNumberLength = settings.Calls.MaxInternalNumberLength,
        DigitGrouping = settings.Accessibility.DigitGrouping,
        // In modalita' semplificata gli annunci nominano Invio, che e' il tasto che
        // quella modalita' insegna: vedi SimplifiedKeypad.TransferKeyName.
        TransferKeyName = SimplifiedKeypad.TransferKeyName(
            settings.Interaction == Core.Domain.InteractionMode.Simplified,
            hotkeys.Get(Core.Domain.HotkeyCommand.Transfer, Core.Domain.HotkeyScope.Local)?.SpeechText ?? "F9"),
    };

    private static ConferenceOptions BuildConferenceOptions(HotkeyProfile hotkeys) => new()
    {
        ConferenceKeyName = KeyName(hotkeys, Core.Domain.HotkeyCommand.Conference, "F7"),
        HoldKeyName = KeyName(hotkeys, Core.Domain.HotkeyCommand.ToggleHold, "F4"),
        DialerKeyName = KeyName(hotkeys, Core.Domain.HotkeyCommand.FocusDialer, "F8"),
    };

    /// <summary>Nome pronunciabile della combinazione locale assegnata a un comando.</summary>
    private static string KeyName(HotkeyProfile hotkeys, Core.Domain.HotkeyCommand command, string fallback)
        => hotkeys.Get(command, Core.Domain.HotkeyScope.Local)?.SpeechText ?? fallback;

    private static YeastarOptions BuildYeastarOptions(SettingsService settingsService, AppSettings settings) => new()
    {
        Host = settings.Pbx.Host,
        Port = settings.Pbx.Port,
        UseTls = settings.Pbx.UseTls,
        ClientId = settings.Pbx.ClientId,
        // Il Client Secret viaggia nel corpo JSON di get_token: l'host che lo riceve
        // lo riceve per intero. Si legge solo per l'host per cui e' stato inserito.
        ClientSecret = settingsService.Secrets.GetForHost(
            SecretStore.PbxClientSecretKey,
            settings.Pbx.Host,
            "il Client Secret dell'API del centralino"),
        Extension = settings.Sip.Username,
        QueueIds = settings.Pbx.QueueIds,
        WaitingListIsOrdered = settings.Pbx.WaitingListIsOrdered,
        EnableExperimentalQueuePick = settings.Pbx.EnableExperimentalQueuePick,
    };

    /// <summary>Versione di BlindPhone nella forma numerica, quella delle statistiche.</summary>
    /// <remarks>
    /// Numeri e punti, e non la versione «1.0.18 beta» che si legge nella finestra: il
    /// catalogo accetta solo cifre e punti. Il quarto numero c'è solo quando non è
    /// zero: una correzione come la 1.0.20.1 non deve confondersi con la 1.0.20.
    /// </remarks>
    private static string TelemetryVersion()
    {
        var versione = typeof(App).Assembly.GetName().Version ?? new Version(0, 0, 0);
        return versione.Revision > 0 ? versione.ToString(4) : versione.ToString(3);
    }

    /// <summary>Se la rubrica personale ha almeno un contatto, per le statistiche.</summary>
    /// <remarks>
    /// <para>
    /// Si chiede all'archivio e non alla configurazione, perché i contatti stanno lì. La
    /// domanda la fa il ciclo delle statistiche, che gira sullo sfondo: l'attesa non
    /// tocca l'interfaccia, e non c'è un contesto di sincronizzazione su cui bloccarsi.
    /// </para>
    /// <para>
    /// Al massimo cinque secondi: l'archivio ha un solo lucchetto, e un riallineamento
    /// della rubrica lo tiene mentre riscrive una fonte. Un archivio occupato o
    /// illeggibile vale «no», come una proprietà che manca: le statistiche non devono
    /// mai aspettare il lavoro né fermarlo.
    /// </para>
    /// </remarks>
    /// <param name="rubrica">Archivio della rubrica personale.</param>
    private static bool HaContattiPersonali(IPersonalContactBook rubrica)
    {
        try
        {
            var conteggio = rubrica.CountPersonalAsync(CancellationToken.None);
            return conteggio.Wait(TimeSpan.FromSeconds(5)) && conteggio.Result > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Quale screen reader sta girando, nelle voci del catalogo.</summary>
    /// <remarks>
    /// NVDA e JAWS si riconoscono dal ponte diretto. Quando nessuno dei due risponde ma
    /// Windows dice che uno screen reader c'è — l'Assistente vocale, o un NVDA senza la
    /// sua libreria accanto all'eseguibile — si dice «altro»: è un'informazione vera, e
    /// serve a non contare come «senza screen reader» chi uno screen reader lo usa.
    /// </remarks>
    private static string DescribeScreenReader(IReadOnlyList<IScreenReaderBridge> lettori, CompositeSpeechOutput voce)
    {
        var nvda = lettori.Any(l => l is NvdaScreenReaderBridge && l.IsAvailable);
        var jaws = lettori.Any(l => l is JawsScreenReaderBridge && l.IsAvailable);

        return (nvda, jaws) switch
        {
            (true, true) => "nvda_e_jaws",
            (true, false) => "nvda",
            (false, true) => "jaws",
            _ => voce.IsScreenReaderRunning ? "altro" : "nessuno",
        };
    }

    /// <summary>
    /// Avvia il ciclo che fa avanzare i servizi con comportamento temporizzato.
    /// </summary>
    /// <remarks>
    /// L'intervallo di 100 millisecondi è un compromesso misurato: più lungo si
    /// somma alla latenza percepita degli annunci, che ha un budget di 150
    /// millisecondi dalla pressione del tasto; più corto non serve, perché le
    /// finestre di accorpamento sono nell'ordine delle centinaia di millisecondi.
    /// </remarks>
    private void StartPumpLoop()
    {
        var announcements = Services.GetRequiredService<AnnouncementService>();
        var calls = Services.GetRequiredService<CallSessionManager>();
        var transfer = Services.GetRequiredService<TransferOrchestrator>();
        var intrusion = Services.GetRequiredService<IntrusionMonitor>();
        var queue = Services.GetRequiredService<QueueMonitorService>();
        var shift = Services.GetRequiredService<ShiftBoardService>();
        var oneWayAudio = Services.GetRequiredService<OneWayAudioMonitor>();
        var colleagueWait = Services.GetRequiredService<ColleagueWaitService>();
        var telephony = Services.GetRequiredService<ITelephonyEngine>();
        var logSwitch = Services.GetRequiredService<LogLevelSwitch>();

        var lastCounterDump = DateTimeOffset.MinValue;

        _pumpTimer = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(100),
        };

        _pumpTimer.Tick += (_, _) =>
        {
            // Un tick puo' essere gia' in coda quando il timer viene fermato: senza
            // questo controllo girerebbe su servizi appena smaltiti.
            if (_shuttingDown) return;

            var now = DateTimeOffset.Now;

            // L'ordine conta: il trasferimento puo' generare annunci che devono
            // essere consegnati nello stesso ciclo, non nel successivo.
            transfer.Pump(now);
            calls.Pump(now);

            // Richiamate del collega, passaggi e scadenze dei clienti in attesa.
            colleagueWait.Pump(now);

            // Il segnale che dichiara l'ascolto durante un'inclusione. Sta nello
            // stesso ciclo di tutto cio' che nel prodotto si ripete: una sorgente di
            // tempo sola, e nessun timer che possa restare acceso per conto suo.
            intrusion.Pump(now);
            queue.Pump(now);

            // Il giro di verifica sui colleghi in turno passa dallo stesso ciclo di
            // tutto il resto: una sorgente di tempo sola, e nessun timer che possa
            // restare acceso per conto suo. Decide da se' quando e' ora.
            shift.Pump(now);

            // Prima degli annunci, per la stessa ragione del trasferimento: l'avviso
            // dell'audio a senso unico va consegnato nello stesso ciclo in cui nasce.
            oneWayAudio.Pump(now);
            announcements.Pump(now);

            DumpCountersIfDebugging(now);
        };

        void DumpCountersIfDebugging(DateTimeOffset now)
        {
            // Con il registro in modalita' dettagliata, i contatori del percorso audio
            // vengono annotati ogni dieci secondi mentre una chiamata e' in corso.
            //
            // Serve a vedere l'ANDAMENTO, che il riepilogo di fine chiamata nasconde:
            // un buffer che si degrada dal quarto minuto e un buffer disturbato fin
            // dall'inizio danno gli stessi totali finali e sono due guasti diversi. La
            // condizione guarda il livello del registro e non l'impostazione salvata,
            // cosi' segue l'interruttore che il pannello di diagnostica muove a caldo.
            if (logSwitch.Minimum > LogLevel.Debug) return;

            // La conferenza va inclusa, ed e' anzi il caso in cui i contatori servono
            // di piu': sono i soli che dicono se il missaggio sta davvero partendo o
            // se un partecipante sta sentendo solo l'operatore.
            if (calls.ActiveCall is null && !calls.IsConferenceActive) return;

            if (now - lastCounterDump < TimeSpan.FromSeconds(10)) return;

            lastCounterDump = now;

            _logger?.LogDebug(
                "Contatori del percorso audio: {Counters}",
                string.Join(" | ", telephony.DiagnosticCounters.Select(c => $"{c.Label} {c.Value}")));
        }

        _pumpTimer.Start();
    }

    /// <summary>
    /// Raccoglie le eccezioni non gestite dell'interfaccia.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Questo metodo non può sollevare eccezioni.</b> Un errore sollevato qui
    /// dentro non ha più nessuno che lo raccolga e termina il processo, con l'effetto
    /// paradossale che il gestore degli errori diventa la causa del guasto peggiore
    /// possibile su un posto operatore: la chiusura improvvisa con le chiamate in
    /// corso.
    /// </para>
    /// <para>
    /// È successo davvero. Il metodo risolveva il registro e l'annunciatore dal
    /// contenitore di dipendenze, che durante la chiusura è già smontato: la
    /// risoluzione sollevava <c>ObjectDisposedException</c>, il processo terminava e
    /// Windows apriva una segnalazione di errore. Ora i due riferimenti sono
    /// catturati all'avvio e tutto il corpo è protetto.
    /// </para>
    /// </remarks>
    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Prima cosa, prima di qualunque altra: l'errore e' assorbito comunque vada.
        e.Handled = true;

        try
        {
            if (_shuttingDown)
            {
                // Un callback in ritardo che trova oggetti gia' smaltiti mentre il
                // programma sta chiudendo non e' un guasto, e annunciarlo a chi ha
                // appena premuto "chiudi" e' solo allarmismo.
                _logger?.LogDebug(e.Exception, "Errore durante la chiusura, ignorato");
                return;
            }

            _logger?.LogError(e.Exception, "Errore non gestito nell'interfaccia");

            var registrato = Record(e.Exception, "interfaccia", fatal: false);

            // Al server delle statistiche arriva il solo nome del tipo, una volta al
            // giorno: il testo e la traccia restano nel rapporto, sulla postazione.
            _telemetry?.RecordError(e.Exception, ErrorOrigin.Interface, fatal: false);

            // UN ERRORE RIPETUTO SI ANNUNCIA UNA VOLTA SOLA.
            //
            // Un'eccezione dentro il calcolo del layout non capita una volta: capita a
            // ogni tentativo di ridisegno, e il ridisegno riparte subito. Sul difetto
            // dell'elenco degli account SIP il registro ne ha contate milleduecentoventi
            // in pochi secondi, e ciascuna faceva partire un annuncio con il suo segnale
            // acustico: quello che l'operatore sentiva era una sirena, e sotto quella
            // sirena la frase che spiegava il guasto era inascoltabile.
            //
            // La chiave di accorpamento fa collassare le ripetizioni ravvicinate in un
            // annuncio solo. Non nasconde nulla: nel registro restano tutte.
            if (!ShouldAnnounceFailure()) return;

            // L'annuncio e' l'unico modo in cui un operatore non vedente puo' sapere
            // che qualcosa e' andato storto: una finestra di errore che non ruba il
            // focus resterebbe invisibile.
            //
            // Quando l'errore e' stato registrato lo si dice, e si dice come mandarlo:
            // e' la differenza fra una segnalazione che parte oggi e una che parte fra
            // tre giorni, quando del guasto non e' rimasto niente da guardare.
            _announcer?.Announce(Announcement.Critical(
                registrato
                    ? "Si e' verificato un errore. E' stato registrato: usa il comando di segnalazione "
                      + "all'assistenza per inviarlo. La chiamata in corso potrebbe non essere piu' "
                      + "gestita correttamente"
                    : "Si e' verificato un errore. La chiamata in corso potrebbe non essere piu' gestita correttamente",
                DateTimeOffset.Now,
                EarconKind.CommandRejected,
                coalesceKey: "errore:interfaccia"));
        }
        catch (Exception failure)
        {
            // Ultima rete. Si perde l'avviso, non il posto operatore.
            System.Diagnostics.Debug.WriteLine($"Gestore degli errori non riuscito: {failure}");
        }
    }

    /// <summary>
    /// Raccoglie un errore che ha già terminato, o sta per terminare, il processo.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Qui non si può assorbire nulla e non si può parlare: il tempo che resta prima
    /// che il processo muoia basta per scrivere un file e non per far pronunciare una
    /// frase. È esattamente il caso in cui la raccolta automatica vale di più — di
    /// questo guasto, senza, non resterebbe alcuna traccia.
    /// </para>
    /// </remarks>
    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        try
        {
            if (e.ExceptionObject is not Exception exception) return;

            _logger?.LogCritical(exception, "Errore non gestito nel processo");
            Record(exception, "processo", e.IsTerminating);
            _telemetry?.RecordError(exception, ErrorOrigin.Process, e.IsTerminating);
        }
        catch (Exception failure)
        {
            System.Diagnostics.Debug.WriteLine($"Registrazione dell'errore di processo non riuscita: {failure}");
        }
    }

    /// <summary>
    /// Raccoglie l'errore di un'attività di sfondo che nessuno ha atteso.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Su questo prodotto è una categoria concreta e non teorica: la riconnessione al
    /// centralino, il rinnovo dei token, il flusso eventi e le operazioni audio girano
    /// tutte su attività lanciate e non attese. Un errore lì non si vede da nessuna
    /// parte — l'unico sintomo è una funzione che smette di aggiornarsi.
    /// </para>
    /// <para>
    /// Si marca come osservato: senza, in alcune configurazioni l'errore verrebbe
    /// risollevato dal raccoglitore di memoria e chiuderebbe il processo. Un guasto
    /// nel collegamento al centralino non deve far cadere le chiamate in corso.
    /// </para>
    /// </remarks>
    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        try
        {
            e.SetObserved();

            if (_shuttingDown) return;

            _logger?.LogError(e.Exception, "Errore in un'attivita' di sfondo");
            Record(e.Exception, "attivita' di sfondo", fatal: false);
            _telemetry?.RecordError(e.Exception, ErrorOrigin.BackgroundTask, fatal: false);
        }
        catch (Exception failure)
        {
            System.Diagnostics.Debug.WriteLine($"Registrazione dell'errore di sfondo non riuscita: {failure}");
        }
    }

    /// <summary>Istante dell'ultimo annuncio di errore pronunciato.</summary>
    private DateTimeOffset _lastFailureAnnouncedAt = DateTimeOffset.MinValue;

    /// <summary>
    /// Decide se questo errore merita un annuncio, o se è la replica di uno appena
    /// detto.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Cinque secondi. La finestra è larga di proposito: un errore che si ripete a
    /// ogni ridisegno ne produce centinaia al secondo, e l'accorpamento della pipeline
    /// di annuncio — pensato per raggruppare eventi vicini, non per arginare una
    /// valanga — non basta da solo a tenere la voce utilizzabile.
    /// </para>
    /// <para>
    /// Il freno vale solo sulla <b>voce</b>: registro e rapporti di errore continuano a
    /// raccogliere tutto, perché è li' che si va a guardare dopo.
    /// </para>
    /// </remarks>
    private bool ShouldAnnounceFailure()
    {
        var now = DateTimeOffset.Now;
        if (now - _lastFailureAnnouncedAt < TimeSpan.FromSeconds(5)) return false;

        _lastFailureAnnouncedAt = now;
        return true;
    }

    /// <summary>
    /// Scrive il rapporto, se la raccolta è attiva e il raccoglitore è ancora vivo.
    /// </summary>
    /// <returns><c>true</c> se il rapporto è stato scritto.</returns>
    private bool Record(Exception exception, string origin, bool fatal)
    {
        var reporter = _crashes;
        if (reporter is null || !_collectCrashReports) return false;

        return reporter.Record(exception, origin, fatal) is not null;
    }

    /// <inheritdoc />
    /// <remarks>
    /// L'ordine conta: prima si smette di generare lavoro, poi si smonta. Invertirlo
    /// lascia il ciclo di pump a girare su servizi già smaltiti, che è il modo in cui
    /// nascono le eccezioni in chiusura.
    /// </remarks>
    protected override void OnExit(ExitEventArgs e)
    {
        _shuttingDown = true;

        // Il canale dei link si chiude per primo. Un link cliccato mentre la chiusura
        // e' in corso deve trovare la porta chiusa, non una finestra che sta per
        // sparire: chi lo manda ripiega sull'attesa del posto libero e lo prende in
        // carico lui, appena questo processo ha finito.
        _callLinks?.Dispose();
        _callLinks = null;

        _pumpTimer?.Stop();
        _pumpTimer = null;

        // Va scritta prima dello smontaggio: dopo, il registro non esiste piu'. Una
        // chiusura registrata distingue "chiuso dall'operatore" da "terminato di
        // colpo", che e' la prima domanda davanti a una segnalazione.
        _logger?.LogInformation("BlindPhone chiuso");

        try
        {
            // SMONTAGGIO ASINCRONO, E NON E' UN DETTAGLIO DI STILE.
            //
            // Diversi servizi registrati qui — la sorveglianza della coda, il gestore
            // delle chiamate, il motore telefonico — implementano IAsyncDisposable e
            // non IDisposable. Il contenitore, chiamato con Dispose(), rifiuta di
            // smontarli e solleva:
            //
            //   'QueueMonitorService' type only implements IAsyncDisposable.
            //   Use DisposeAsync to dispose the container.
            //
            // L'eccezione veniva raccolta e annotata come "smontaggio non riuscito", e
            // il risultato era che ALLA CHIUSURA NON VENIVA SMONTATO NULLA: la
            // registrazione SIP restava aperta presso il centralino finche' non scadeva
            // da sola, e le risorse audio finivano al raccoglitore di memoria.
            //
            // Si attende davvero: la chiusura di un posto operatore deve arrivare in
            // fondo, e i pochi millisecondi che costa sono meno del tempo che il
            // centralino impiegherebbe ad accorgersi dell'interno sparito.
            if (_services is not null) _services.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _logger?.LogDebug(ex, "Smontaggio dei servizi non riuscito");
        }

        // La sottoscrizione agli avvisi di Windows e' statica e sopravvivrebbe al
        // processo che l'ha registrata: lasciarla appesa trattiene in vita l'oggetto e,
        // su un riavvio a caldo, fa arrivare l'avviso a un servizio gia' smontato.
        _theme?.Dispose();
        _theme = null;

        // Il posto viene liberato per ultimo: finche' il mutex e' tenuto, un secondo
        // avvio si limiterebbe a segnalare a un processo che sta gia' morendo.
        _singleInstance?.Dispose();
        _singleInstance = null;

        // Dopo lo smontaggio anche il registro appartiene a un contenitore morto:
        // si lasciano andare i riferimenti invece di rischiare di usarli.
        _services = null;
        _logger = null;
        _announcer = null;
        _telemetry = null;

        base.OnExit(e);
    }
}
