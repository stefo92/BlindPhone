using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using BlindPhone.Accessibility;
using BlindPhone.Audio;
using BlindPhone.Contacts;
using BlindPhone.Contacts.Ldap;
using BlindPhone.Contacts.Outlook;
using BlindPhone.Contacts.SqlBackup;
using BlindPhone.Contacts.SqlServer;
using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using BlindPhone.Core.Speech;
using BlindPhone.Infrastructure;
using BlindPhone.Pbx.Yeastar;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BlindPhone.App;

/// <summary>
/// Pannello delle impostazioni.
/// </summary>
/// <remarks>
/// <para>
/// È il punto in cui un operatore non vedente resta bloccato più facilmente: molti
/// campi, spesso senza etichetta letta correttamente, ed errori di validazione che
/// compaiono solo a schermo. Le contromisure applicate qui sono tre, e vanno
/// mantenute in ogni campo aggiunto in futuro.
/// </para>
/// <list type="number">
///   <item><description>
///   <b>Ogni campo ha una Label con Target.</b> Lo screen reader legge l'etichetta
///   quando il focus entra nel campo, e la lettera di accesso porta direttamente al
///   campo senza doverci arrivare a forza di Tab.
///   </description></item>
///   <item><description>
///   <b>Le password si possono rivelare.</b> Un utente vedente controlla a schermo
///   cosa ha digitato; chi non vede ha bisogno di poter far leggere il valore
///   carattere per carattere, altrimenti un errore di battitura nella password SIP
///   diventa un'ora di telefonate all'assistenza.
///   </description></item>
///   <item><description>
///   <b>Ogni esito è annunciato, non solo scritto.</b> Le verifiche di connessione
///   e il salvataggio parlano, con messaggi in linguaggio naturale e mai codici di
///   errore.
///   </description></item>
/// </list>
/// </remarks>
public partial class SettingsWindow : Window
{
    private readonly IServiceProvider _serviceProvider;
    private readonly SettingsService _settingsService;
    private readonly ConfigurationPolicyService _policy;
    private readonly IAnnouncer _announcer;
    private readonly IAudioEngine _audio;
    private readonly IContactRepository _contacts;
    private readonly ICallHistoryRepository _history;
    private readonly CompositeSpeechOutput _speech;
    private readonly ShiftBoardService _shift;
    private readonly FileLoggerProvider _logProvider;
    private readonly LogLevelSwitch _logSwitch;
    private readonly HotkeyProfileStore _hotkeyStore;
    private readonly HotkeyConflictDetector _hotkeyConflicts;
    private readonly GlobalHotkeyRegistrar _globalHotkeys;
    private readonly ILogger<SettingsWindow> _log;
    private readonly ILogger<CsvContactSource> _csvLogger;

    private IReadOnlyList<AudioDeviceInfo> _playbackDevices = [];
    private IReadOnlyList<AudioDeviceInfo> _captureDevices = [];

    private readonly ObservableCollection<CodecEntry> _codecs = [];

    /// <summary>Crea il pannello.</summary>
    /// <param name="settingsService">Servizio di configurazione.</param>
    /// <param name="announcer">Pipeline di annuncio.</param>
    /// <param name="audio">Motore audio, per l'elenco dei dispositivi e le prove.</param>
    /// <param name="contacts">Archivio della rubrica.</param>
    /// <param name="history">Archivio delle ultime chiamate.</param>
    /// <param name="speech">
    /// Destinazione della voce, per rilevare lo screen reader e applicare subito le
    /// modifiche all'instradamento.
    /// </param>
    /// <param name="shift">Quadro dei colleghi in turno, per dire da dove arriva lo stato.</param>
    /// <param name="logProvider">Registro su file, per posizione e rotazione.</param>
    /// <param name="logSwitch">Livello del registro, modificabile a caldo.</param>
    /// <param name="hotkeyStore">Deposito dei profili di scorciatoie.</param>
    /// <param name="hotkeyConflicts">Rilevatore dei conflitti fra combinazioni.</param>
    /// <param name="globalHotkeys">
    /// Registratore delle scorciatoie globali: si sospende mentre si cattura una
    /// combinazione, e prova presso Windows quelle globali prima di accettarle.
    /// </param>
    /// <param name="logger">Log diagnostico.</param>
    /// <param name="policy">
    /// Criterio che limita ciò che l'operatore può modificare.
    /// </param>
    /// <param name="serviceProvider">
    /// Contenitore, per comporre il riepilogo diagnostico dagli stessi servizi che
    /// usa la segnalazione all'assistenza.
    /// </param>
    /// <param name="csvLogger">Log delle importazioni da file.</param>
    public SettingsWindow(
        SettingsService settingsService,
        IAnnouncer announcer,
        IAudioEngine audio,
        IContactRepository contacts,
        ICallHistoryRepository history,
        CompositeSpeechOutput speech,
        ShiftBoardService shift,
        FileLoggerProvider logProvider,
        LogLevelSwitch logSwitch,
        HotkeyProfileStore hotkeyStore,
        HotkeyConflictDetector hotkeyConflicts,
        GlobalHotkeyRegistrar globalHotkeys,
        ConfigurationPolicyService policy,
        IServiceProvider serviceProvider,
        ILogger<SettingsWindow> logger,
        ILogger<CsvContactSource> csvLogger)
    {
        _globalHotkeys = globalHotkeys;
        _serviceProvider = serviceProvider;
        _policy = policy;
        _settingsService = settingsService;
        _announcer = announcer;
        _audio = audio;
        _contacts = contacts;
        _history = history;
        _speech = speech;
        _shift = shift;
        _logProvider = logProvider;
        _logSwitch = logSwitch;
        _hotkeyStore = hotkeyStore;
        _hotkeyConflicts = hotkeyConflicts;
        _log = logger;
        _csvLogger = csvLogger;

        InitializeComponent();

        CodecList.ItemsSource = _codecs;
        HotkeyGrid.ItemsSource = _hotkeyRows;

        // Le etichette originali si conservano prima di toccarle: il criterio vi
        // appende "(bloccata)", e senza l'originale una scheda sbloccata a meta'
        // sessione resterebbe con la parola attaccata.
        foreach (var tab in Tabs.Items.OfType<TabItem>())
        {
            _tabLabels[tab] = tab.Header as string ?? string.Empty;
        }

        // L'indice della ricerca si costruisce adesso, prima che il criterio aggiunga
        // "(bloccata)" alle schede: la proposta deve dire il nome della scheda, non il
        // suo stato di quel momento.
        _searchIndex = RicercaImpostazioni.Indice(Tabs);
        SearchResults.ItemsSource = _searchResults;
        _searchAnnouncement.Tick += OnSearchAnnouncementTick;
        Closed += (_, _) => _searchAnnouncement.Stop();

        // L'anteprima della rubrica segue gli abbinamenti scelti a mano: vedi
        // OnMappingSelectionChanged.
        foreach (var (combo, _) in MappingCombos) combo.SelectionChanged += OnMappingSelectionChanged;
        _mappingPreviewTimer.Tick += OnMappingPreviewTick;
        Closed += (_, _) => _mappingPreviewTimer.Stop();

        // La banca dati scelta dall'elenco fa leggere le sue tabelle: vedi
        // OnSqlServerDatabaseChanged.
        _sqlServerDatabaseTimer.Tick += OnSqlServerDatabaseTick;
        Closed += (_, _) => _sqlServerDatabaseTimer.Stop();

        // Il guadagno del microfono si prova mentre si sposta il cursore: chiudendo
        // senza salvare va tolto. Vedi OnMicGainChanged.
        Closed += (_, _) => RestoreMicGainPreview();

        // Anche i volumi delle uscite, con il segnale al nuovo livello. Vedi OnVolumeChanged.
        _segnaleDelVolume.Tick += OnSegnaleDelVolumeTick;
        Closed += (_, _) => RestoreVolumePreview();

        // Lo stesso per il livello del registro. Vedi RestoreLogLevelIfNotSaved.
        Closed += (_, _) => RestoreLogLevelIfNotSaved();

        // E per i dispositivi provati con i pulsanti di prova. Vedi RestoreTestedDevices.
        Closed += (_, _) => RestoreTestedDevices();

        // Una rubrica cifrata aperta e non importata non resta in chiaro in memoria
        // dopo la chiusura. Vedi ForgetEncryptedContacts.
        Closed += (_, _) => ForgetEncryptedContacts();

        LoadDevices();
        LoadSettings(_settingsService.Current);
        LoadProductInfo();
        LoadHeadset(_settingsService.Current.Headset);
        LoadHotkeys();
        LoadProvisioning(_settingsService.Current);
        ApplyPolicyToPanel();

        Loaded += async (_, _) =>
        {
            SipUsername.Focus();

            var criterio = _policy.Effective;

            // Con un criterio attivo lo si annuncia per primo. Un operatore che trova
            // i campi che non rispondono, e nessuno che glielo dica, conclude che il
            // programma si e' bloccato — e chiama l'assistenza per un guasto che non
            // c'e'.
            _announcer.Announce(Announcement.CommandResponse(
                criterio.IsRestrictive
                    ? $"Impostazioni. {criterio.Describe()} Control Tab per cambiare scheda"
                    : "Impostazioni. Control Tab per cambiare scheda, Alt piu' la lettera sottolineata "
                      + "per andare a un campo, Alt Z per cercarne uno per nome",
                DateTimeOffset.Now));

            await RefreshContactCountAsync().ConfigureAwait(true);
        };
    }

    // -----------------------------------------------------------------------
    // Caricamento
    // -----------------------------------------------------------------------

    private void LoadDevices()
    {
        _playbackDevices = _audio.GetPlaybackDevices();
        _captureDevices = _audio.GetCaptureDevices();

        FillDeviceCombo(MicDevice, _captureDevices);
        FillDeviceCombo(ConversationDevice, _playbackDevices);
        FillDeviceCombo(RingerDevice, _playbackDevices);
        FillDeviceCombo(AnnouncementDevice, _playbackDevices);
    }

    /// <summary>
    /// Popola un elenco di dispositivi, con la voce "predefinito di sistema" in
    /// testa.
    /// </summary>
    /// <remarks>
    /// La voce esplicita per il predefinito serve perché "nessuna selezione" e
    /// "usa il predefinito" sono due cose diverse che, in un elenco letto a voce,
    /// sarebbero indistinguibili.
    /// </remarks>
    private static void FillDeviceCombo(ComboBox combo, IReadOnlyList<AudioDeviceInfo> devices)
    {
        combo.Items.Clear();
        combo.Items.Add(new ComboBoxItem { Content = "Dispositivo predefinito di sistema", Tag = null });

        foreach (var device in devices)
        {
            combo.Items.Add(new ComboBoxItem
            {
                Content = device.IsDefault ? $"{device.Name} (predefinito)" : device.Name,
                Tag = device.Id,
            });
        }

        combo.SelectedIndex = 0;
    }

    // -----------------------------------------------------------------------
    // Cuffia
    // -----------------------------------------------------------------------

    /// <summary>Sorveglianza delle cuffie, condivisa con la finestra principale.</summary>
    private HeadsetMonitor? _headsetMonitor;

    /// <summary>
    /// Nome di ogni cuffia elencata, per marca e modello.
    /// </summary>
    /// <remarks>
    /// Il testo della voce porta anche che cosa sa fare la cuffia, o che non è
    /// collegata: è quello che serve sentire scorrendo l'elenco, ma non è il nome da
    /// conservare per dirla più tardi.
    /// </remarks>
    private readonly Dictionary<string, string> _headsetNames = new(StringComparer.OrdinalIgnoreCase);

    private void LoadHeadset(HeadsetSettings settings)
    {
        _headsetMonitor = _serviceProvider.GetService(typeof(HeadsetMonitor)) as HeadsetMonitor;

        HeadsetEnabled.IsChecked = settings.Enabled;
        HeadsetMediaFallback.IsChecked = settings.MediaKeyFallback;
        HeadsetStatus.Text = FillHeadsetCombo(settings.DeviceKey, settings.DeviceName);

        if (_headsetMonitor is null) return;

        _headsetMonitor.ButtonPressed += OnHeadsetButtonPressed;
        Closed += (_, _) => _headsetMonitor.ButtonPressed -= OnHeadsetButtonPressed;
    }

    /// <summary>
    /// Elenca le cuffie collegate, e restituisce la frase che dice che cosa si è
    /// trovato.
    /// </summary>
    /// <param name="chosenKey">Cuffia scelta, da tenere selezionata.</param>
    /// <param name="chosenName">Nome con cui dirla se non è collegata.</param>
    private string FillHeadsetCombo(string? chosenKey, string? chosenName)
    {
        // Una cuffia sola puo' esporre piu' di un canale telefonico, e due cuffie
        // dello stesso modello sono, per questa scelta, la stessa cuffia.
        var trovate = (_headsetMonitor?.Detect() ?? [])
            .GroupBy(c => c.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        HeadsetDevice.Items.Clear();
        _headsetNames.Clear();
        HeadsetDevice.Items.Add(new ComboBoxItem { Content = "Qualunque cuffia collegata", Tag = null });

        foreach (var cuffia in trovate)
        {
            _headsetNames[cuffia.Key] = cuffia.Name;
            HeadsetDevice.Items.Add(new ComboBoxItem
            {
                Content = $"{cuffia.Name}: {cuffia.Capabilities.Describe()}",
                Tag = cuffia.Key,
            });
        }

        // LA CUFFIA SCELTA RESTA NELL'ELENCO ANCHE SE NON E' COLLEGATA.
        //
        // Toglierla farebbe ricadere la scelta su «qualunque cuffia», e il primo
        // salvataggio — magari fatto per cambiare tutt'altro — la cancellerebbe senza
        // che l'operatore l'abbia toccata.
        if (chosenKey is not null && !_headsetNames.ContainsKey(chosenKey))
        {
            var nome = string.IsNullOrWhiteSpace(chosenName) ? $"cuffia {chosenKey}" : chosenName;
            _headsetNames[chosenKey] = nome;
            HeadsetDevice.Items.Add(new ComboBoxItem { Content = $"{nome}: non collegata", Tag = chosenKey });
        }

        SelectByTag(HeadsetDevice, chosenKey);

        return trovate.Count switch
        {
            0 => "Nessuna cuffia con pulsanti telefonici collegata. Se la tua cuffia ha solo il tasto Play e pausa, "
                 + "accendi la casella qui sotto.",
            1 => $"Trovata una cuffia: {trovate[0].Name}. Premi un suo pulsante per provarla.",
            _ => $"Trovate {trovate.Count} cuffie: {string.Join(", ", trovate.Select(c => c.Name))}. "
                 + "Premi un pulsante per provarle.",
        };
    }

    private void OnHeadsetRefreshClick(object sender, RoutedEventArgs e)
        => LiveRegion.Update(HeadsetStatus, FillHeadsetCombo(SelectedTag(HeadsetDevice), SelectedHeadsetName()));

    /// <summary>
    /// Dice quale pulsante è arrivato, mentre il pannello è aperto.
    /// </summary>
    /// <remarks>
    /// Il pulsante intanto fa il suo lavoro: a riposo si sente il segnale di comando
    /// rifiutato, e qui si legge il perché. Se la cuffia è spenta o non è quella scelta,
    /// qui non arriva niente, ed è esattamente la cosa da scoprire.
    /// </remarks>
    private void OnHeadsetButtonPressed(object? sender, HeadsetButtonPressedEventArgs e)
        => Dispatcher.InvokeAsync(() => LiveRegion.Update(
            HeadsetStatus,
            $"Ricevuto dalla cuffia {e.Device.Name}: {HeadsetButtons.Describe(e.Button)}."));

    private string? SelectedHeadsetName()
        => SelectedTag(HeadsetDevice) is { } chiave ? _headsetNames.GetValueOrDefault(chiave) : null;

    // -----------------------------------------------------------------------
    // Account SIP multipli
    // -----------------------------------------------------------------------

    /// <summary>
    /// Account in corso di modifica, con le modifiche non ancora salvate.
    /// </summary>
    /// <remarks>
    /// I campi del pannello scrivono qui a ogni cambio di selezione, e da qui vanno
    /// nel file solo al salvataggio. È ciò che permette di confrontare due account
    /// senza che il pannello chieda «vuoi salvare?» a ogni passaggio, cioè senza
    /// mettere una domanda in mezzo all'operazione più normale del pannello.
    /// </remarks>
    private readonly List<SipSettings> _sipAccounts = [];

    /// <summary>Password per account, tenute a parte perché non stanno nel record.</summary>
    private readonly Dictionary<string, string> _sipPasswords = [];

    private string? _defaultSipAccountId;
    private int _selectedSipIndex = -1;

    /// <summary>Impedisce che il riempimento dell'elenco scateni il salvataggio dei campi.</summary>
    private bool _loadingSipAccounts;

    private void LoadSipAccounts(AppSettings settings)
    {
        _loadingSipAccounts = true;

        try
        {
            _sipAccounts.Clear();
            _sipPasswords.Clear();
            _sipAccounts.AddRange(settings.SipAccounts.Count > 0 ? settings.SipAccounts : [settings.Sip]);

            // Si legge per il registrar dell'account, non in assoluto. Se qualcuno ha
            // spostato il registrar fuori da qui — settings.json a mano, un pacchetto
            // distribuito — il campo resta vuoto: l'operatore si accorge che la
            // password va rimessa, invece di salvarla inconsapevolmente verso il
            // server nuovo.
            foreach (var account in _sipAccounts)
            {
                _sipPasswords[account.Id] = _settingsService.Secrets.GetForHost(
                    account.PasswordKey,
                    account.EffectiveRegistrar,
                    $"la password dell'account SIP {account.Name}");
            }

            _defaultSipAccountId = settings.DefaultSipAccountId;
            _selectedSipIndex = -1;

            RefreshSipAccountSelector();

            var attivo = Math.Max(0, _sipAccounts.FindIndex(a => a.Id == _defaultSipAccountId));
            SipAccountSelector.SelectedIndex = attivo;
        }
        finally
        {
            _loadingSipAccounts = false;
        }

        ShowSipAccount(SipAccountSelector.SelectedIndex);
    }

    private void RefreshSipAccountSelector()
    {
        var precedente = SipAccountSelector.SelectedIndex;

        SipAccountSelector.ItemsSource = _sipAccounts
            .Select(a => new
            {
                a.Id,
                Label = (a.Id == _defaultSipAccountId ? "* " : string.Empty)
                        + (string.IsNullOrWhiteSpace(a.Name) ? "senza nome" : a.Name)
                        + (string.IsNullOrWhiteSpace(a.Username) ? string.Empty : $" - interno {a.Username}"),
            })
            .ToList();

        if (precedente >= 0 && precedente < _sipAccounts.Count) SipAccountSelector.SelectedIndex = precedente;
    }

    /// <summary>Porta nei campi l'account indicato.</summary>
    private void ShowSipAccount(int index)
    {
        if (index < 0 || index >= _sipAccounts.Count)
        {
            _selectedSipIndex = -1;
            return;
        }

        _loadingSipAccounts = true;

        try
        {
            var account = _sipAccounts[index];

            SipAccountName.Text = account.Name;
            SipUsername.Text = account.Username;
            SipAuthId.Text = account.AuthId ?? string.Empty;
            SipDomain.Text = account.Domain;
            SipRegistrar.Text = account.Registrar ?? string.Empty;
            SipOutboundProxy.Text = account.OutboundProxy ?? string.Empty;
            SipDisplayName.Text = account.DisplayName;
            SipOutboundCallerId.Text = account.OutboundCallerId;
            SipVoicemailNumber.Text = account.VoicemailNumber;
            ShowVoicemailProposal(account);
            SelectByTag(SipTransport, account.Transport);
            SelectByTag(SipSrtp, account.Srtp);
            UpdateSrtpHint();
            SipStunServer.Text = account.StunServer ?? string.Empty;
            SipIce.IsChecked = account.Ice;
            SipKeepAlive.Text = account.KeepAliveSeconds.ToString(CultureInfo.InvariantCulture);
            SipAcceptOnlyFromServer.IsChecked = account.AcceptCallsOnlyFromServer;
            SipBackupRegistrar.Text = account.BackupRegistrar ?? string.Empty;
            SipRegistrationExpiry.Text = account.RegistrationExpiry.ToString(CultureInfo.InvariantCulture);
            SelectByTag(SipDtmfMethod, DtmfRouting.Parse(account.DtmfMethod).ToString());
            SipOutsideLinePrefix.Text = account.OutsideLinePrefix;
            SelectByTag(SipInternationalFormat, DialingRules.ParseInternational(account.InternationalFormat).ToString());
            SipBlockedPrefixes.Text = DialingRules.FormatPrefixes(account.BlockedPrefixes);
            SipForwardingOnCode.Text = account.ForwardingOnCode;
            SipForwardingOffCode.Text = account.ForwardingOffCode;
            SipForwardingTarget.Text = account.ForwardingTarget;

            var password = _sipPasswords.GetValueOrDefault(account.Id, string.Empty);
            SipPassword.Password = password;
            SipPasswordPlain.Text = password;

            _selectedSipIndex = index;

            UpdateSipAccountHint();
        }
        finally
        {
            _loadingSipAccounts = false;
        }
    }

    /// <summary>Riporta i campi nell'account che si sta lasciando.</summary>
    private void CaptureSipAccount()
    {
        if (_loadingSipAccounts) return;
        if (_selectedSipIndex < 0 || _selectedSipIndex >= _sipAccounts.Count) return;

        var account = _sipAccounts[_selectedSipIndex];

        _sipAccounts[_selectedSipIndex] = account with
        {
            Name = string.IsNullOrWhiteSpace(SipAccountName.Text) ? account.Name : SipAccountName.Text.Trim(),
            Username = SipUsername.Text.Trim(),
            AuthId = NullIfEmpty(SipAuthId.Text),
            Domain = SipDomain.Text.Trim(),
            Registrar = NullIfEmpty(SipRegistrar.Text),
            OutboundProxy = NullIfEmpty(SipOutboundProxy.Text),
            DisplayName = SipDisplayName.Text.Trim(),

            // Si conservano le sole cifre e il piu' iniziale: vedi CallerIdentity.
            // La stessa pulizia la rifa' il motore telefonico, perche' la
            // configurazione puo' arrivare anche da un file scritto a mano.
            OutboundCallerId = CallerIdentity.Normalize(SipOutboundCallerId.Text),

            // Qui asterisco e cancelletto restano: sono il numero, non decorazioni.
            VoicemailNumber = VoicemailNumbers.Normalize(SipVoicemailNumber.Text),
            Transport = SelectedTag(SipTransport) ?? "Udp",
            Srtp = SelectedTag(SipSrtp) ?? "Disabled",
            CodecPreference = [.. _codecs.Where(c => c.IsEnabled).Select(c => c.Info.ShortName)],
            StunServer = NullIfEmpty(SipStunServer.Text),
            Ice = SipIce.IsChecked == true,

            // Un valore che non si legge lascia quello di prima: e' Validate a dirlo
            // all'operatore, al salvataggio, invece di cambiarlo senza avvisare.
            KeepAliveSeconds = ParseInt(SipKeepAlive.Text, account.KeepAliveSeconds),
            RegistrationExpiry = ParseInt(SipRegistrationExpiry.Text, account.RegistrationExpiry),

            AcceptCallsOnlyFromServer = SipAcceptOnlyFromServer.IsChecked == true,
            BackupRegistrar = NullIfEmpty(SipBackupRegistrar.Text),
            DtmfMethod = SelectedTag(SipDtmfMethod) ?? "Auto",

            // Si salvano gia' normalizzati, come il numero presentato: chi rilegge il file
            // vede quello che il motore applichera'.
            OutsideLinePrefix = DialingRules.NormalizeOutsideLinePrefix(SipOutsideLinePrefix.Text),
            InternationalFormat = SelectedTag(SipInternationalFormat) ?? "Keep",
            BlockedPrefixes = DialingRules.ParsePrefixes(SipBlockedPrefixes.Text),

            // I codici restano con asterisco e cancelletto, che sono il codice e non
            // decorazioni; gli spazi invece vanno, perche' codice e numero si compongono
            // attaccati e «*71 200» diventerebbe un numero che il centralino non capisce.
            ForwardingOnCode = DialableOnly(SipForwardingOnCode.Text),
            ForwardingOffCode = DialableOnly(SipForwardingOffCode.Text),
            ForwardingTarget = DialableOnly(SipForwardingTarget.Text),
        };

        _sipPasswords[account.Id] = ShowSipPassword.IsChecked == true
            ? SipPasswordPlain.Text
            : SipPassword.Password;
    }

    /// <summary>Tiene di un codice o di un numero le sole cifre, l'asterisco, il cancelletto e il più.</summary>
    private static string DialableOnly(string? text)
        => string.IsNullOrWhiteSpace(text)
            ? string.Empty
            : new string([.. text.Where(c => char.IsAsciiDigit(c) || c is '*' or '#' or '+')]);

    /// <summary>Numero della segreteria proposto dal centralino per l'account mostrato.</summary>
    private string? _voicemailProposal;

    /// <summary>
    /// Mostra il numero della segreteria che il centralino indica, se è diverso da quello scritto.
    /// </summary>
    /// <param name="account">Account appena portato nei campi.</param>
    /// <remarks>
    /// Il centralino lo dice soltanto per l'account su cui la postazione è registrata, e
    /// soltanto dopo la prima notifica: per gli altri account la riga resta nascosta, e
    /// non è un difetto.
    /// </remarks>
    private void ShowVoicemailProposal(SipSettings account)
    {
        _voicemailProposal = _serviceProvider.GetService<VoicemailService>()
            ?.ProposedNumber(account.Name, account.Username);

        var daProporre = _voicemailProposal is not null
                         && !string.Equals(_voicemailProposal, VoicemailNumbers.Normalize(SipVoicemailNumber.Text),
                             StringComparison.Ordinal);

        SipVoicemailProposal.Text = daProporre
            ? $"Il centralino indica come segreteria il numero {_voicemailProposal}."
            : string.Empty;

        SipVoicemailProposal.Visibility = daProporre ? Visibility.Visible : Visibility.Collapsed;
        UseVoicemailProposalButton.Visibility = SipVoicemailProposal.Visibility;
    }

    private void OnUseVoicemailProposalClick(object sender, RoutedEventArgs e)
    {
        if (_voicemailProposal is not { } numero) return;

        SipVoicemailNumber.Text = numero;

        SipVoicemailProposal.Visibility = Visibility.Collapsed;
        UseVoicemailProposalButton.Visibility = Visibility.Collapsed;

        // Il pulsante sparisce sotto il cursore: il fuoco va sul campo appena riempito,
        // che e' anche il modo di rileggere il numero prima di salvare.
        SipVoicemailNumber.Focus();
        SipVoicemailNumber.SelectAll();

        _announcer.Announce(Announcement.CommandResponse(
            $"Numero della segreteria: {SpeechFormatter.Digits(numero)}. Salva per confermarlo.",
            DateTimeOffset.Now));
    }

    private void OnSipAccountSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSipAccounts) return;

        // Prima si conserva quello che si lascia, poi si mostra quello che si prende:
        // invertire l'ordine farebbe perdere le modifiche in corso a ogni cambio di
        // selezione, senza che nulla lo dica.
        CaptureSipAccount();
        ShowSipAccount(SipAccountSelector.SelectedIndex);
    }

    private void OnAddSipAccountClick(object sender, RoutedEventArgs e)
    {
        CaptureSipAccount();

        // Identificativo nuovo, quindi chiave del segreto nuova: la password di
        // questo account non tocca quella degli altri.
        var account = new SipSettings
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            Name = $"Account {_sipAccounts.Count + 1}",
        };

        _sipAccounts.Add(account);
        _sipPasswords[account.Id] = string.Empty;

        _loadingSipAccounts = true;
        try
        {
            RefreshSipAccountSelector();
            SipAccountSelector.SelectedIndex = _sipAccounts.Count - 1;
        }
        finally
        {
            _loadingSipAccounts = false;
        }

        ShowSipAccount(_sipAccounts.Count - 1);
        SipAccountName.Focus();
        SipAccountName.SelectAll();

        Report($"Nuovo account aggiunto. Compila nome, interno, password e centralino, poi salva");
    }

    private void OnRemoveSipAccountClick(object sender, RoutedEventArgs e)
    {
        if (_selectedSipIndex < 0 || _selectedSipIndex >= _sipAccounts.Count) return;

        if (_sipAccounts.Count == 1)
        {
            // Restare senza account significa restare senza telefono: si svuotano i
            // campi invece di togliere l'ultima voce dall'elenco.
            Report("Non si puo' eliminare l'unico account. Svuota i campi se vuoi azzerarlo");
            return;
        }

        var account = _sipAccounts[_selectedSipIndex];

        var risposta = MessageBox.Show(
            this,
            $"Eliminare l'account {account.Name}, interno {account.Username}?\n\n"
            + "La password verra' rimossa dal deposito protetto e dovra' essere reinserita.",
            "Elimina account SIP",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (risposta != MessageBoxResult.Yes)
        {
            Report("Eliminazione annullata");
            return;
        }

        _sipAccounts.RemoveAt(_selectedSipIndex);
        _sipPasswords.Remove(account.Id);
        _settingsService.Secrets.Remove(account.PasswordKey);
        _settingsService.Secrets.Remove(account.BackupPasswordKey);

        if (_defaultSipAccountId == account.Id) _defaultSipAccountId = _sipAccounts[0].Id;

        _loadingSipAccounts = true;
        try
        {
            _selectedSipIndex = -1;
            RefreshSipAccountSelector();
            SipAccountSelector.SelectedIndex = 0;
        }
        finally
        {
            _loadingSipAccounts = false;
        }

        ShowSipAccount(0);
        Report($"Account {account.Name} eliminato. Salva per rendere definitiva la modifica");
    }

    private void OnDefaultSipAccountClick(object sender, RoutedEventArgs e)
    {
        CaptureSipAccount();

        if (_selectedSipIndex < 0 || _selectedSipIndex >= _sipAccounts.Count) return;

        var account = _sipAccounts[_selectedSipIndex];

        if (!account.IsUsable)
        {
            Report($"L'account {account.Name} non e' completo: mancano interno o centralino");
            return;
        }

        _defaultSipAccountId = account.Id;
        RefreshSipAccountSelector();
        UpdateSipAccountHint();

        Report($"{account.Name} sara' l'account usato all'avvio. Salva per rendere definitiva la scelta");
    }

    /// <summary>Descrive lo stato dell'account selezionato.</summary>
    private void UpdateSipAccountHint()
    {
        if (SipAccountHint is null) return;
        if (_selectedSipIndex < 0 || _selectedSipIndex >= _sipAccounts.Count)
        {
            SipAccountHint.Text = string.Empty;
            return;
        }

        var account = _sipAccounts[_selectedSipIndex];

        var parti = new List<string>
        {
            $"Account {_selectedSipIndex + 1} di {_sipAccounts.Count}",
            account.Id == _defaultSipAccountId ? "usato all'avvio" : "non usato all'avvio",
        };

        if (!account.IsUsable) parti.Add("incompleto: mancano interno o centralino");

        LiveRegion.Update(SipAccountHint, string.Join(". ", parti) + ".");
    }

    // -----------------------------------------------------------------------
    // Segnalazione all'assistenza e certificati
    // -----------------------------------------------------------------------

    private void OnSendSupportClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var window = new SupportReportWindow(
                _serviceProvider.GetRequiredService<SupportPackageService>(),
                _settingsService,
                _serviceProvider.GetRequiredService<CrashReporter>(),
                () => DiagnosticReport.Build(BuildSnapshot()),
                _announcer,
                _serviceProvider.GetRequiredService<ILogger<SupportReportWindow>>())
            {
                Owner = this,
            };

            window.ShowDialog();
            UpdateCrashReportsHint();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura della segnalazione non riuscita");
            Report("Impossibile aprire la segnalazione");
        }
    }

    private void OnClearCrashReportsClick(object sender, RoutedEventArgs e)
    {
        var reporter = _serviceProvider.GetRequiredService<CrashReporter>();
        var pendenti = reporter.Pending().Count;

        if (pendenti == 0)
        {
            Report("Non ci sono rapporti di errore da eliminare");
            return;
        }

        var risposta = MessageBox.Show(
            this,
            $"Eliminare {pendenti} rapporti di errore senza inviarli?\n\n"
            + "Sono l'unica traccia dei guasti che si sono verificati: una volta eliminati, "
            + "l'assistenza non potra' piu' vederli.",
            "Elimina i rapporti di errore",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (risposta != MessageBoxResult.Yes)
        {
            Report("Eliminazione annullata");
            return;
        }

        Report($"{reporter.Clear()} rapporti di errore eliminati");
        UpdateCrashReportsHint();
    }

    private void OnTelemetryEnabledChanged(object sender, RoutedEventArgs e) => UpdateTelemetryHint();

    /// <summary>
    /// Dice dove andrebbero le statistiche, e se ci vanno davvero.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La casella da sola non basta a capirlo: spuntata su una postazione senza server
    /// non manda niente, e chi la spunta deve saperlo invece di credere di aver acceso
    /// qualcosa. L'indirizzo si dice per nome del server e non per esteso: è l'unica
    /// parte che serve a capire verso chi.
    /// </para>
    /// <para>
    /// Un indirizzo che non è <c>https://</c> e una chiave che non è di progetto si
    /// dicono con il loro difetto: sono gli errori che chi configura il server commette
    /// davvero, e «nessun server» lo manderebbe a cercare dalla parte sbagliata.
    /// </para>
    /// </remarks>
    private void UpdateTelemetryHint()
    {
        if (TelemetryHint is null || TelemetryEnabled is null) return;

        var telemetria = _settingsService.Current.Telemetry;
        var spuntata = TelemetryEnabled.IsChecked == true;

        string testo;

        if (string.IsNullOrWhiteSpace(telemetria.ServerUrl))
        {
            testo = "Su questa postazione non e' indicato un server delle statistiche: anche con la casella "
                    + "spuntata non parte niente.";
        }
        else if (telemetria.BatchEndpoint is not { } indirizzo)
        {
            testo = "L'indirizzo del server delle statistiche non e' un indirizzo https: le statistiche restano "
                    + "spente finche' chi amministra la postazione non lo corregge.";
        }
        else if (!TelemetrySettings.IsProjectKey(telemetria.ProjectKey))
        {
            testo = $"Il server delle statistiche e' {indirizzo.Host}, ma la chiave del progetto manca o non e' "
                    + "quella che comincia con phc_: le statistiche restano spente finche' chi amministra la "
                    + "postazione non la corregge.";
        }
        else
        {
            testo = spuntata
                ? $"Accese: partono verso {indirizzo.Host}, a gruppi, qualche minuto dopo l'avvio e mai durante "
                  + "una chiamata."
                : $"Spente. Spuntando la casella partirebbero verso {indirizzo.Host}.";
        }

        LiveRegion.Update(TelemetryHint, testo);
    }

    private void UpdateCrashReportsHint()
    {
        if (CrashReportsHint is null) return;

        try
        {
            var pendenti = _serviceProvider.GetRequiredService<CrashReporter>().Pending();

            LiveRegion.Update(CrashReportsHint, pendenti.Count switch
            {
                0 => "Nessun errore registrato in attesa di invio.",
                1 => $"C'e' un errore registrato, del {pendenti[0].OccurredAt:d MMMM alle HH:mm}, in attesa di essere inviato.",
                _ => $"Ci sono {pendenti.Count} errori registrati in attesa di essere inviati, "
                     + $"l'ultimo del {pendenti[0].OccurredAt:d MMMM alle HH:mm}.",
            });
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Lettura dei rapporti di errore non riuscita");
        }
    }

    private void OnForgetCertificatesClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var store = _serviceProvider.GetRequiredService<ICertificateTrustStore>();
            var approvati = store.Trusted;

            if (approvati.Count == 0)
            {
                Report("Nessun certificato approvato da dimenticare");
                return;
            }

            var risposta = MessageBox.Show(
                this,
                $"Dimenticare {approvati.Count} certificati approvati?\n\n"
                + "Al prossimo collegamento BlindPhone tornera' a chiedere se fidarsi. "
                + "E' l'operazione da fare quando il certificato del centralino e' cambiato.",
                "Dimentica i certificati approvati",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);

            if (risposta != MessageBoxResult.Yes)
            {
                Report("Operazione annullata");
                return;
            }

            foreach (var certificato in approvati) store.Revoke(certificato.TrustKey);

            // Anche le decisioni "solo per adesso" vanno dimenticate: altrimenti il
            // collegamento in corso continuerebbe a valere su una fiducia appena
            // revocata, e la differenza si vedrebbe solo al riavvio.
            _serviceProvider.GetService<CertificateTrustService>()?.ForgetSessionDecisions();

            Report($"{approvati.Count} certificati dimenticati. Al prossimo collegamento verra' chiesto di nuovo");
            UpdateTrustedCertificatesHint();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Revoca dei certificati approvati non riuscita");
            Report("Revoca non riuscita");
        }
    }

    private void UpdateTrustedCertificatesHint()
    {
        if (TrustedCertificatesHint is null) return;

        try
        {
            var approvati = _serviceProvider.GetRequiredService<ICertificateTrustStore>().Trusted;

            LiveRegion.Update(TrustedCertificatesHint, approvati.Count switch
            {
                0 => "Nessun certificato approvato a mano su questa postazione.",
                1 => $"Un certificato approvato: {approvati[0].Subject} per {approvati[0].Host}.",
                _ => $"{approvati.Count} certificati approvati: "
                     + string.Join(", ", approvati.Select(c => $"{c.Subject} per {c.Host}")) + ".",
            });
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Lettura dei certificati approvati non riuscita");
        }
    }

    /// <summary>
    /// Descrive la conseguenza di accettare qualunque certificato.
    /// </summary>
    /// <remarks>
    /// L'avviso compare mentre si accende la casella e non al salvataggio: è una
    /// scelta che si fa senza immaginarne la conseguenza, e dirla dopo servirebbe
    /// solo a spiegare un errore già commesso.
    /// </remarks>
    private void OnAcceptAnyCertificateChanged(object sender, RoutedEventArgs e)
    {
        if (AcceptAnyCertificateHint is null) return;

        var attivo = AcceptAnyCertificate.IsChecked == true;

        LiveRegion.Update(AcceptAnyCertificateHint, attivo
            ? "ATTENZIONE: con questa opzione BlindPhone non verifica piu' l'identita' del centralino. "
              + "La segnalazione resta cifrata, ma nessuno garantisce che dall'altra parte ci sia il "
              + "centralino giusto. La scelta compare nel riepilogo diagnostico e nel registro."
            : "BlindPhone verifica l'identita' del centralino e, quando non ci riesce, ti mostra il "
              + "certificato e ti chiede se fidarti.");

        if (attivo)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Attenzione: verifica dei certificati disattivata", DateTimeOffset.Now));
        }
    }

    private void LoadSettings(AppSettings settings)
    {
        // Account SIP
        LoadSipAccounts(settings);

        // Centralino
        PbxEnabled.IsChecked = settings.Pbx.Enabled;
        UpdatePbxEnabledHint();
        PbxHost.Text = settings.Pbx.Host;
        PbxPort.Text = settings.Pbx.Port.ToString(CultureInfo.InvariantCulture);
        PbxUseTls.IsChecked = settings.Pbx.UseTls;
        PbxClientId.Text = settings.Pbx.ClientId;
        PbxClientSecret.Password = _settingsService.Secrets.GetForHost(
            SecretStore.PbxClientSecretKey,
            settings.Pbx.Host,
            "il Client Secret dell'API del centralino");
        PbxQueueIds.Text = string.Join(',', settings.Pbx.QueueIds);

        CaricaRubricaCollegata(settings.Contacts);
        PbxOrderedList.IsChecked = settings.Pbx.WaitingListIsOrdered;
        PbxQueuePick.IsChecked = settings.Pbx.EnableExperimentalQueuePick;

        // Assistenza e certificati
        SupportEmail.Text = settings.Support.Email ?? string.Empty;
        SupportUploadUrl.Text = settings.Support.UploadUrl ?? string.Empty;
        CollectCrashReports.IsChecked = settings.Support.CollectCrashReports;
        AcceptAnyCertificate.IsChecked = settings.Pbx.AcceptAnyCertificate;

        // Statistiche d'uso: solo il consenso. Il commento sotto la casella dice se un
        // server c'e', e si aggiorna da se' quando la casella cambia.
        TelemetryEnabled.IsChecked = settings.Telemetry.Enabled;
        UpdateTelemetryHint();

        // Modalita' di interazione: decide anche se il pannello dei tasti rapidi si
        // puo' usare, quindi va applicata subito dopo averla letta.
        SelectByTag(InteractionMode, settings.Interaction.ToString());
        OnInteractionModeChanged(this, null!);

        // Aggiornamenti. La password si legge dal deposito protetto e si riscrive nel
        // campo: lasciarlo vuoto quando una password c'e' farebbe credere che non sia
        // configurata, e salvando la si cancellerebbe senza volerlo.
        //
        // Il campo mostra la cartella che si usa davvero: con l'indirizzo vuoto nel file
        // e' quella del portale, e un campo vuoto si leggeva come «nessun server».
        UpdateServerUrl.Text = settings.Updates.EffectiveServerUrl;
        UpdateUsername.Text = settings.Updates.Username ?? string.Empty;
        UpdatePassword.Password = _settingsService.Secrets.GetForHost(
            settings.Updates.PasswordKey,
            settings.Updates.EffectiveServerUrl,
            "la password del server degli aggiornamenti");
        UpdateCheckOnStartup.IsChecked = settings.Updates.CheckOnStartup;

        OnAcceptAnyCertificateChanged(this, new RoutedEventArgs());
        UpdateCrashReportsHint();
        UpdateTrustedCertificatesHint();

        // Audio
        SelectByTag(MicDevice, settings.Microphone.DeviceId);
        SelectByTag(ConversationDevice, settings.Conversation.DeviceId);
        SelectByTag(RingerDevice, settings.Ringer.DeviceId);
        SelectByTag(AnnouncementDevice, settings.Announcements.DeviceId);

        // Senza applicarli e senza segnale: sono i volumi salvati, gia' sul motore. Vedi
        // OnVolumeChanged.
        _caricandoVolumi = true;

        try
        {
            CaricaVolume(ConversationVolume, settings.Conversation.Volume);
            CaricaVolume(RingerVolume, settings.Ringer.Volume);
            CaricaVolume(AnnouncementVolume, settings.Announcements.Volume);
        }
        finally
        {
            _caricandoVolumi = false;
        }

        // L'elaborazione del microfono si carica prima di agganciare il commento
        // sull'effetto: la casella e l'elenco lo aggiornano a ogni cambio, e a finestra
        // in costruzione leggerebbero l'una il valore nuovo e l'altro quello vecchio.
        MicAutoGain.IsChecked = settings.MicrophoneProcessing.AutoGain;
        SelectByTag(MicNoiseSuppression, settings.MicrophoneProcessing.Level.ToString());
        MicGain.Value = settings.MicrophoneProcessing.Gain;
        UpdateMicProcessingHint();
        UpdateMicGainHint();

        LoadRingtones(settings);

        JitterBuffer.Text = settings.Audio.JitterBufferMs.ToString(CultureInfo.InvariantCulture);
        DeviceLatency.Text = settings.Audio.DeviceLatencyMs.ToString(CultureInfo.InvariantCulture);
        MaxBuffer.Text = settings.Audio.MaxBufferMs.ToString(CultureInfo.InvariantCulture);
        PacketSize.Text = settings.Audio.PacketMs.ToString(CultureInfo.InvariantCulture);
        UpdateBufferHint();

        LoadCodecs(settings.Sip.CodecPreference);

        // Accessibilita'
        // La casella va impostata prima del canale: il commento sull'effetto della
        // configurazione le legge entrambe, e il canale ne provoca l'aggiornamento.
        InternalVoiceEnabled.IsChecked = settings.Accessibility.InternalVoiceEnabled;
        SelectByTag(SpeechChannel, settings.Accessibility.SpeechChannel);
        UpdateSpeechRoutingHint();
        SelectByTag(Theme, settings.Accessibility.Theme.ToString());
        UpdateThemeHint();
        ShowHotkeysOnButtons.IsChecked = settings.Accessibility.ShowHotkeysOnButtons;
        SelectByTag(Verbosity, settings.Accessibility.Verbosity.ToString());
        SelectByTag(QueueMode, settings.Accessibility.QueueMode.ToString());
        SelectByTag(DigitGrouping, settings.Accessibility.DigitGrouping.ToString());
        SilenceDuringCall.IsChecked = settings.Accessibility.SilenceDuringConversation;
        EarconsEnabled.IsChecked = settings.Accessibility.EarconsEnabled;
        SpatialPanning.IsChecked = settings.Accessibility.EarconSpatialPanning;
        BrailleEnabled.IsChecked = settings.Accessibility.BrailleEnabled;
        DoubleTapWindow.Text = settings.Accessibility.DoubleTapWindowMs.ToString(CultureInfo.InvariantCulture);
        HoldReminder.Text = settings.Accessibility.HoldReminderSeconds.ToString(CultureInfo.InvariantCulture);

        // Finestra e area di notifica
        TrayEnabled.IsChecked = settings.Tray.Enabled;
        TrayMinimizeOnClose.IsChecked = settings.Tray.MinimizeToTrayOnClose;
        TrayRestoreOnCall.IsChecked = settings.Tray.RestoreOnIncomingCall;
        KeepNumLockOn.IsChecked = settings.Tray.KeepNumLockOn;
        UpdateTrayHint();

        // Ultime chiamate. Il valore letto viene ricondotto a una delle quattro scelte:
        // un file scritto a mano puo' contenerne altri, e il menu deve mostrare
        // qualcosa di vero.
        SelectByTag(
            HistoryRetention,
            CallHistoryRetention.Normalize(settings.CallHistoryRetentionDays)
                .ToString(CultureInfo.InvariantCulture));

        _ = RefreshHistoryHintAsync();

        // Diagnostica
        _logLevelOnOpen = _logSwitch.Minimum;

        DebugModeEnabled.IsChecked = settings.DebugModeEnabled;
        SelectByTag(LogLevel, settings.DiagnosticLogLevel);
        LogRetention.Text = settings.DiagnosticLogRetentionDays.ToString(CultureInfo.InvariantCulture);

        UpdateDebugHint();
        RefreshDiagnostics();

        // Chiamate
        SelectByTag(TransferMode, settings.Calls.TransferMode);
        ConsultationTimeout.Text = settings.Calls.ConsultationTimeoutSeconds.ToString(CultureInfo.InvariantCulture);
        ConfirmExternal.IsChecked = settings.Calls.ConfirmExternalTransfers;
        WarnUnavailable.IsChecked = settings.Calls.WarnOnUnavailableDestination;
        MaxInternalLength.Text = settings.Calls.MaxInternalNumberLength.ToString(CultureInfo.InvariantCulture);

        AnnounceRecording.IsChecked = settings.Calls.AnnounceRecording;
        UpdateAnnounceRecordingHint();

        // Rete della postazione
        NetSipLocalPort.Text = settings.Network.SipLocalPort.ToString(CultureInfo.InvariantCulture);
        NetRtpPortMin.Text = settings.Network.RtpPortMin.ToString(CultureInfo.InvariantCulture);
        NetRtpPortMax.Text = settings.Network.RtpPortMax.ToString(CultureInfo.InvariantCulture);

        // Attesa su occupato
        LoadColleagueWait(settings);

        // Colleghi in turno
        ColleaguesMonitored.Text = settings.Colleagues.Monitored;
        ColleaguesRefresh.Text = settings.Colleagues.RefreshSeconds.ToString(CultureInfo.InvariantCulture);
        UpdateColleaguesSourceText();
    }

    /// <summary>
    /// Spiega che cosa comporta ciascuna politica di cifratura della voce.
    /// </summary>
    /// <remarks>
    /// La terza riga è quella che conta: <c>Required</c> è l'unica impostazione del
    /// pannello che può <b>impedire</b> una telefonata, e chi la sceglie deve saperlo
    /// prima e non scoprirlo durante un turno.
    /// </remarks>
    private void UpdateSrtpHint()
    {
        SipSrtpHint.Text = SelectedTag(SipSrtp) switch
        {
            "Preferred" => "La voce viene cifrata dove la controparte lo consente. Se rifiuta, la chiamata "
                           + "riparte automaticamente in chiaro e la voce te lo dice: nessuna chiamata va persa.",

            "Required" => "ATTENZIONE: senza cifratura la chiamata NON si fa, ne' in uscita ne' in entrata. "
                          + "Verifica con una chiamata di prova che il centralino esponga SRTP, altrimenti la "
                          + "postazione risultera' irraggiungibile.",

            _ => "La voce viaggia in chiaro. Il trasporto TLS, se attivo, protegge comunque la segnalazione: "
                 + "chi chiama chi, quando e verso quale interno.",
        };
    }

    private void OnSipSrtpChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        => UpdateSrtpHint();

    private void OnAnnounceRecordingChanged(object sender, RoutedEventArgs e) => UpdateAnnounceRecordingHint();

    // -----------------------------------------------------------------------
    // Attesa su occupato
    // -----------------------------------------------------------------------

    /// <summary>Riempie la scheda «Attesa su occupato».</summary>
    /// <param name="settings">Impostazioni correnti.</param>
    /// <remarks>
    /// La password dell'interno d'appoggio si legge per il server dell'account in uso,
    /// che è quello verso cui partirà: se l'account è cambiato da quando è stata
    /// inserita, il campo resta vuoto e va reinserita, come per le password degli account.
    /// </remarks>
    private void LoadColleagueWait(AppSettings settings)
    {
        var attesa = settings.ColleagueWait;

        SelectByTag(ColleagueWaitMode, attesa.Mode.ToString());
        ColleagueWaitPbxPrefix.Text = attesa.PbxPrefix;

        ColleagueWaitRelayExtension.Text = attesa.Relay.Extension;
        ColleagueWaitRelayAuthId.Text = attesa.Relay.AuthId;
        ColleagueWaitRelayPort.Text = attesa.Relay.LocalPort.ToString(CultureInfo.InvariantCulture);
        ColleagueWaitRelayPassword.Password = _settingsService.Secrets.GetForHost(
            RelayExtensionSettings.PasswordKey,
            settings.ActiveSipAccount.EffectiveRegistrar,
            "la password dell'interno d'appoggio");

        SelectByTag(ColleagueWaitFreeDetection, attesa.FreeDetection.ToString());
        ColleagueWaitProbeSeconds.Text = attesa.ProbeSeconds.ToString(CultureInfo.InvariantCulture);
        ColleagueWaitControlProbeSeconds.Text = attesa.ControlProbeSeconds.ToString(CultureInfo.InvariantCulture);
        ColleagueWaitToneOnly.Text = attesa.ToneOnlyExtensions;
        SelectByTag(ColleagueWaitHandOver, attesa.HandOver.ToString());

        ColleagueWaitMessage.Text = attesa.Message;
        ColleagueWaitMessageSeconds.Text = attesa.MessageSeconds.ToString(CultureInfo.InvariantCulture);
        ColleagueWaitMusicFile.Text = attesa.MusicFile;

        ColleagueWaitMaxSeconds.Text = attesa.MaxWaitSeconds.ToString(CultureInfo.InvariantCulture);
        SelectByTag(ColleagueWaitExpiry, attesa.Expiry.ToString());
        ColleagueWaitVoicemailPrefix.Text = attesa.VoicemailPrefix;

        ColleagueWaitMaxWaiting.Text = attesa.MaxWaiting.ToString(CultureInfo.InvariantCulture);
        ColleagueWaitBusyCodes.Text = attesa.BusyCodes;
        ColleagueWaitFallbackNumber.Text = attesa.FallbackNumber;
        ColleagueWaitBusyCadence.Text = attesa.BusyCadence;
        ColleagueWaitRingbackCadence.Text = attesa.RingbackCadence;

        UpdateColleagueWaitHint();
    }

    /// <summary>La sezione come la scheda la descrive adesso, per il salvataggio.</summary>
    /// <param name="current">Sezione salvata, di cui conservare ciò che la scheda non mostra.</param>
    private ColleagueWaitSettings BuildColleagueWait(ColleagueWaitSettings current) => current with
    {
        Mode = ParseEnum(SelectedTag(ColleagueWaitMode), Core.Domain.WaitMode.No),
        PbxPrefix = ColleagueWaitPbxPrefix.Text.Trim(),
        Relay = current.Relay with
        {
            Extension = ColleagueWaitRelayExtension.Text.Trim(),
            AuthId = ColleagueWaitRelayAuthId.Text.Trim(),
            LocalPort = ParseInt(ColleagueWaitRelayPort.Text, 0),
        },
        FreeDetection = ParseEnum(SelectedTag(ColleagueWaitFreeDetection), FreeDetection.Auto),
        ProbeSeconds = ParseInt(ColleagueWaitProbeSeconds.Text, 20),
        ControlProbeSeconds = ParseInt(ColleagueWaitControlProbeSeconds.Text, 60),
        ToneOnlyExtensions = string.Join(", ", ColleagueWaitOptions.ParseExtensions(ColleagueWaitToneOnly.Text)),
        HandOver = ParseEnum(SelectedTag(ColleagueWaitHandOver), HandOverMoment.Squillo),
        Message = string.IsNullOrWhiteSpace(ColleagueWaitMessage.Text)
            ? ColleagueWaitOptions.DefaultMessage
            : ColleagueWaitMessage.Text.Trim(),
        MessageSeconds = ParseInt(ColleagueWaitMessageSeconds.Text, 30),
        MusicFile = ColleagueWaitMusicFile.Text.Trim(),
        MaxWaitSeconds = ParseInt(ColleagueWaitMaxSeconds.Text, 300),
        Expiry = ParseEnum(SelectedTag(ColleagueWaitExpiry), WaitExpiry.Ritorna),
        VoicemailPrefix = ColleagueWaitVoicemailPrefix.Text.Trim(),
        MaxWaiting = ParseInt(ColleagueWaitMaxWaiting.Text, 5),
        BusyCodes = string.Join(", ", ColleagueWaitOptions.ParseCodes(ColleagueWaitBusyCodes.Text)),
        FallbackNumber = ColleagueWaitFallbackNumber.Text.Trim(),
        BusyCadence = ColleagueWaitBusyCadence.Text.Trim(),
        RingbackCadence = ColleagueWaitRingbackCadence.Text.Trim(),
    };

    /// <summary>
    /// Controlla la scheda «Attesa su occupato».
    /// </summary>
    /// <remarks>
    /// <b>Con la modalità spenta non si controlla niente</b>: la scheda la apre solo il
    /// tecnico, e un operatore che salva il tema non deve trovarsi fermato da un campo che
    /// non ha mai visto.
    /// </remarks>
    private IEnumerable<string> ValidateColleagueWait()
    {
        var modo = ParseEnum(SelectedTag(ColleagueWaitMode), Core.Domain.WaitMode.No);
        if (modo == Core.Domain.WaitMode.No) yield break;

        static bool InRange(string text, int min, int max)
            => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= min && v <= max;

        var interno = ColleagueWaitRelayExtension.Text.Trim();

        if (modo == Core.Domain.WaitMode.Appoggio && interno.Length == 0)
            yield return "Attesa su occupato: manca l'interno d'appoggio";

        if (interno.Length > 0)
        {
            if (string.Equals(interno, SipUsername.Text.Trim(), StringComparison.OrdinalIgnoreCase))
                yield return "Attesa su occupato: l'interno d'appoggio deve essere diverso da quello dell'operatore";

            if (!InRange(ColleagueWaitRelayPort.Text, 0, 65535))
            {
                yield return "Attesa su occupato: la porta dell'interno d'appoggio deve essere fra 0 e 65535";
            }
            else if (ParseInt(ColleagueWaitRelayPort.Text, 0) is var porta and > 0
                     && (porta == ParseInt(NetSipLocalPort.Text, 0) || _sipAccounts.Any(a => a.LocalPort == porta)))
            {
                yield return "Attesa su occupato: la porta dell'interno d'appoggio deve essere diversa da quella dell'account";
            }
        }

        if (modo == Core.Domain.WaitMode.Centralino && ColleagueWaitPbxPrefix.Text.Trim().Length == 0)
            yield return "Attesa su occupato: manca il codice del centralino per la coda su occupato";

        if (!InRange(ColleagueWaitProbeSeconds.Text, 5, 600))
            yield return "Attesa su occupato: la richiamata del collega deve essere fra 5 e 600 secondi";

        if (!InRange(ColleagueWaitControlProbeSeconds.Text, 10, 3600))
            yield return "Attesa su occupato: la richiamata di controllo deve essere fra 10 e 3600 secondi";

        if (!InRange(ColleagueWaitMessageSeconds.Text, 10, 600))
            yield return "Attesa su occupato: la ripetizione della frase deve essere fra 10 e 600 secondi";

        if (!InRange(ColleagueWaitMaxSeconds.Text, 30, 3600))
            yield return "Attesa su occupato: la durata massima deve essere fra 30 e 3600 secondi";

        if (!InRange(ColleagueWaitMaxWaiting.Text, 1, ColleagueWaitOptions.AbsoluteMaxWaiting))
            yield return $"Attesa su occupato: i clienti in attesa insieme devono essere fra 1 e {ColleagueWaitOptions.AbsoluteMaxWaiting}";

        if (ParseEnum(SelectedTag(ColleagueWaitExpiry), WaitExpiry.Ritorna) == WaitExpiry.Segreteria
            && ColleagueWaitVoicemailPrefix.Text.Trim().Length == 0)
        {
            yield return "Attesa su occupato: manca il codice della segreteria, che serve se alla scadenza il cliente va in segreteria";
        }

        if (ColleagueWaitOptions.ParseCodes(ColleagueWaitBusyCodes.Text).Count == 0)
            yield return "Attesa su occupato: scrivi almeno un codice SIP di occupato, per esempio 486";

        if (!ToneCadence.TryParse(ColleagueWaitBusyCadence.Text, out _))
            yield return "Attesa su occupato: la cadenza del tono di occupato va scritta come 0.5/0.5";

        if (!ToneCadence.TryParse(ColleagueWaitRingbackCadence.Text, out _))
            yield return "Attesa su occupato: la cadenza del tono di libero va scritta come 1/4";

        var musica = ColleagueWaitMusicFile.Text.Trim();
        if (musica.Length > 0 && !File.Exists(musica))
            yield return "Attesa su occupato: il file della musica non esiste";
    }

    private void OnColleagueWaitChanged(object sender, SelectionChangedEventArgs e) => UpdateColleagueWaitHint();

    private void OnColleagueWaitTextChanged(object sender, TextChangedEventArgs e) => UpdateColleagueWaitHint();

    /// <summary>Dice che cosa fa la modalità scelta e come sta l'interno d'appoggio.</summary>
    private void UpdateColleagueWaitHint()
    {
        // I gestori partono anche mentre la finestra si costruisce.
        if (ColleagueWaitHint is null || ColleagueWaitRelayStatus is null || ColleagueWaitRelayExtension is null) return;

        var modo = ParseEnum(SelectedTag(ColleagueWaitMode), Core.Domain.WaitMode.No);
        var interno = ColleagueWaitRelayExtension.Text.Trim();

        LiveRegion.Update(ColleagueWaitHint, modo switch
        {
            Core.Domain.WaitMode.Linea => "Il cliente aspetta su questa postazione: la linea resta occupata finché passa al collega, "
                                          + "e alla chiusura di BlindPhone i clienti vanno passati altrove.",
            Core.Domain.WaitMode.Appoggio => interno.Length == 0
                ? "Scrivi qui sotto l'interno d'appoggio, creato sul centralino solo per l'attesa."
                : "Il cliente aspetta sull'interno d'appoggio, e la linea dell'operatore resta libera.",
            Core.Domain.WaitMode.Centralino => "Il cliente passa al centralino con il codice di coda su occupato: da lì "
                                               + "BlindPhone non lo vede più, e non lo può riprendere.",
            Core.Domain.WaitMode.Auto => interno.Length == 0
                ? "Senza interno d'appoggio il cliente aspetta sempre su questa postazione."
                : "Il cliente aspetta sull'interno d'appoggio quando è registrato, altrimenti su questa postazione.",
            _ => "Spenta: con il collega occupato il cliente torna in linea, come prima.",
        });

        var relay = _serviceProvider.GetService(typeof(RelayLineHost)) as RelayLineHost;

        LiveRegion.Update(ColleagueWaitRelayStatus, modo is Core.Domain.WaitMode.Appoggio or Core.Domain.WaitMode.Auto
                                                    && interno.Length > 0
            ? $"Interno d'appoggio adesso: {relay?.Status ?? "non attivo"}. Le modifiche valgono al salvataggio."
            : string.Empty);
    }

    private void OnBrowseHoldMusicClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Scegli il file della musica d'attesa",
            Filter = "File WAV (*.wav)|*.wav|Tutti i file|*.*",
            CheckFileExists = true,
        };

        if (dialog.ShowDialog(this) != true) return;

        ColleagueWaitMusicFile.Text = dialog.FileName;
        Report($"Musica d'attesa scelta: {Path.GetFileName(dialog.FileName)}");
    }


    /// <summary>
    /// Dice da dove sta arrivando lo stato dei colleghi, adesso.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Serve a chiudere la domanda «perché la colonna è vuota».</b> Le strade sono
    /// tre e non tutte sono disponibili su tutti gli impianti: senza questa riga
    /// l'operatore vedrebbe una tabella che non si popola e non avrebbe modo di sapere
    /// se il problema sia l'elenco che ha scritto, il centralino, o BlindPhone.
    /// </para>
    /// <para>
    /// I due casi negativi si dicono per esteso perché si risolvono in modo diverso: un
    /// centralino che rifiuta il metodo non si convince insistendo, mentre uno che
    /// risponde per chiunque si aggira collegando l'API.
    /// </para>
    /// </remarks>
    private void UpdateColleaguesSourceText()
    {
        var elenco = ColleagueRoster.Parse(ColleaguesMonitored.Text);

        ColleaguesSourceText.Text = elenco.Count switch
        {
            0 => "Nessun interno dichiarato: la sezione non compare nella finestra principale.",
            _ when _shift.MethodRefused => ShiftBoardTexts.ProbeRefused,
            _ when _shift.AnswersForAnyone => ShiftBoardTexts.CannotDistinguish,
            1 => $"Un interno sorvegliato. Lo stato arriva da: {_shift.SourceName}.",
            _ => $"{elenco.Count} interni sorvegliati. Lo stato arriva da: {_shift.SourceName}.",
        };
    }

    /// <summary>
    /// Spiega che cosa comporta togliere l'avviso di registrazione.
    /// </summary>
    /// <remarks>
    /// La seconda metà conta quanto la prima: senza, togliere la spunta sembra
    /// disattivare un fastidio, mentre sposta su chi lavora un adempimento che prima
    /// era automatico.
    /// </remarks>
    private void UpdateAnnounceRecordingHint()
    {
        var attivo = AnnounceRecording.IsChecked == true;

        AnnounceRecordingHint.Text = attivo
            ? "L'interlocutore sente «avvio della registrazione» quando cominci e «registrazione interrotta», con la durata, quando fermi."
            : "L'interlocutore NON verra' avvisato. Informare l'interessato prima che la registrazione cominci resta obbligatorio: assicurati che l'informativa arrivi per un'altra via, e BlindPhone te lo ricordera' a ogni avvio di registrazione.";
    }

    // -----------------------------------------------------------------------
    // Collegamento al centralino
    // -----------------------------------------------------------------------

    private void OnPbxEnabledChanged(object sender, RoutedEventArgs e) => UpdatePbxEnabledHint();

    /// <summary>
    /// Spiega cosa comporta disattivare il collegamento, e cosa continua a
    /// funzionare.
    /// </summary>
    /// <remarks>
    /// La seconda parte conta quanto la prima: senza, disattivare il collegamento
    /// sembra rinunciare al centralino, e nessuno lo farebbe.
    /// </remarks>
    private void UpdatePbxEnabledHint()
    {
        var enabled = PbxEnabled.IsChecked == true;

        PbxEnabledHint.Text = enabled
            ? "Collegamento attivo: le chiamate in coda vengono annunciate. Se il centralino non espone l'API, il sistema segnalera' ripetutamente il collegamento come interrotto."
            : "Collegamento disattivato: telefonare, rispondere, trasferire e la rubrica funzionano normalmente. Non si vedono le chiamate in coda e non vengono piu' segnalati errori di collegamento.";

        // I campi restano modificabili anche a collegamento disattivato: si compila
        // la configurazione oggi e la si attiva quando l'API viene esposta, senza
        // doverla ridigitare.
    }

    // -----------------------------------------------------------------------
    // Voce degli annunci
    // -----------------------------------------------------------------------

    private void OnSpeechRoutingChanged(object sender, RoutedEventArgs e) => UpdateSpeechRoutingHint();

    private void OnSpeechChannelChanged(object sender, SelectionChangedEventArgs e) => UpdateSpeechRoutingHint();

    /// <summary>
    /// Riflette la modalità scelta: descrizione dei tasti e blocco della rimappatura.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il pannello dei tasti rapidi si disattiva in modalità semplificata</b>, ed è
    /// la parte che l'operatore deve vedere prima di salvare. La via breve del
    /// tastierino ha senso se è identica su tutte le postazioni: un «più» che su una
    /// macchina risponde e su un'altra fa altro è peggio di nessuna via breve, perché
    /// chi copre il turno di un collega si porta dietro l'abitudine sbagliata.
    /// </para>
    /// <para>
    /// La scheda resta visibile e leggibile: nascondere una scheda cambierebbe il
    /// numero di tabulazioni per raggiungere le altre, e chi la cerca per capire
    /// perché non risponde più non la troverebbe. Si disattiva la tabella, non la
    /// scheda, e l'avviso accanto dice perché.
    /// </para>
    /// </remarks>
    private void OnInteractionModeChanged(object sender, SelectionChangedEventArgs e)
    {
        // Chiamato anche mentre la finestra si sta costruendo, quando i controlli
        // della scheda dei tasti non esistono ancora.
        if (InteractionModeHint is null || HotkeyGrid is null) return;

        // Il testo di aiuto originale si conserva alla prima passata: e' quello da
        // rimettere se l'operatore torna alla modalita' standard senza chiudere la
        // finestra.
        if (_hotkeyGridHelpText.Length == 0)
        {
            _hotkeyGridHelpText = System.Windows.Automation.AutomationProperties.GetHelpText(HotkeyGrid) ?? string.Empty;
        }

        var semplificata = string.Equals(SelectedTag(InteractionMode), "Simplified", StringComparison.Ordinal);

        InteractionModeHint.Text = semplificata
            ? "Con il tastierino: PIU' risponde alla chiamata che squilla, e poi alterna fra linea e pausa. "
              + "DIVISO riaggancia, e durante un trasferimento chiude la linea con l'interno riportando il chiamante. "
              + "INVIO chiama l'interno composto, cosi' si sente se squilla o se e' occupato. MENO svincola, "
              + "cioe' passa il chiamante all'interno. Le altre scorciatoie continuano a funzionare, ma non si "
              + "possono riassegnare."
            : "Tutte le scorciatoie sono attive e si possono riassegnare dalla scheda Tasti rapidi.";

        HotkeyGrid.IsEnabled = !semplificata;

        System.Windows.Automation.AutomationProperties.SetHelpText(
            HotkeyGrid,
            semplificata
                ? "Riassegnazione bloccata: la postazione e' in modalita' semplificata, dove la disposizione dei tasti e' fissa."
                : _hotkeyGridHelpText);
    }

    /// <summary>Testo di aiuto originale della tabella dei tasti, per poterlo rimettere.</summary>
    private string _hotkeyGridHelpText = string.Empty;

    /// <summary>
    /// Descrive che cosa l'operatore sentirà con la configurazione scelta.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Include il rilevamento dello screen reader fatto <b>adesso</b>, ed è la parte
    /// che serve davvero: la scelta giusta dipende da cosa è in esecuzione sulla
    /// postazione, e finora non c'era modo di saperlo dall'interfaccia. Chi sente
    /// gli annunci doppi non ha modo di capire quale delle due voci sia quale.
    /// </para>
    /// <para>
    /// Avvisa anche della sola combinazione che lascerebbe il posto operatore quasi
    /// muto — voce propria spenta e canale impostato sulla sola voce propria — invece
    /// di limitarsi a correggerla in silenzio al salvataggio.
    /// </para>
    /// </remarks>
    private void UpdateSpeechRoutingHint()
    {
        // Chiamato dai gestori di evento anche mentre la finestra si sta costruendo.
        if (SpeechRoutingHint is null || InternalVoiceEnabled is null || SpeechChannel is null) return;

        var enabled = InternalVoiceEnabled.IsChecked == true;
        var channel = SelectedTag(SpeechChannel) ?? "Automatic";
        var detected = _speech.DetectedScreenReader;

        var reader = detected is null
            ? "Nessuno screen reader rilevato in questo momento."
            : $"Screen reader rilevato: {detected}.";

        var effect = (enabled, channel) switch
        {
            (false, "InternalVoiceOnly") =>
                "Attenzione: voce di BlindPhone spenta ma canale impostato sulla sola voce di BlindPhone. "
                + "Al salvataggio il canale verra' riportato ad Automatica, altrimenti resterebbero solo "
                + "le notifiche di sistema.",
            (false, _) when detected is not null =>
                "Gli annunci arrivano solo dallo screen reader: nessuna sovrapposizione.",
            (false, _) =>
                "Attenzione: la voce di BlindPhone e' spenta e non risulta alcuno screen reader in esecuzione. "
                + "Gli annunci resterebbero affidati alle sole notifiche di sistema, che senza screen reader "
                + "nessuno pronuncia.",
            (true, _) when detected is not null =>
                "Con uno screen reader in esecuzione BlindPhone tace e lascia parlare lui: la voce propria "
                + "interviene solo se lo screen reader viene chiuso.",
            _ =>
                "BlindPhone pronuncia gli annunci con la propria voce, sul dispositivo scelto nella scheda Audio.",
        };

        LiveRegion.Update(SpeechRoutingHint, $"{reader} {effect}");
    }

    // -----------------------------------------------------------------------
    // Elenco delle ultime chiamate
    // -----------------------------------------------------------------------

    private void OnHistoryRetentionChanged(object sender, SelectionChangedEventArgs e)
        => _ = RefreshHistoryHintAsync();

    /// <summary>
    /// Dice quante chiamate ci sono in elenco e cosa comporta la scelta.
    /// </summary>
    /// <remarks>
    /// Il conteggio serve prima di premere «cancella»: l'elenco non si vede da qui, e
    /// una cancellazione irreversibile fatta senza sapere cosa si sta eliminando è
    /// esattamente il gesto che si rimpiange.
    /// </remarks>
    private async Task RefreshHistoryHintAsync()
    {
        if (HistoryHint is null) return;

        var giorni = ParseInt(SelectedTag(HistoryRetention), CallHistoryRetention.Default);

        var effetto = giorni == CallHistoryRetention.Forever
            ? "Nessuna chiamata viene eliminata automaticamente."
            : $"Le chiamate piu' vecchie di {CallHistoryRetention.Describe(giorni)} vengono eliminate all'avvio.";

        try
        {
            var totale = await _history.CountAsync(null, CancellationToken.None).ConfigureAwait(true);

            LiveRegion.Update(
                HistoryHint,
                totale == 0
                    ? $"L'elenco e' vuoto. {effetto}"
                    : $"In elenco: {totale} chiamate. {effetto}");
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Conteggio delle chiamate in elenco non riuscito");
            LiveRegion.Update(HistoryHint, effetto);
        }
    }

    private async void OnClearHistoryClick(object sender, RoutedEventArgs e)
    {
        var totale = await _history.CountAsync(null, CancellationToken.None).ConfigureAwait(true);

        if (totale == 0)
        {
            Report("L'elenco delle chiamate e' gia' vuoto");
            return;
        }

        var answer = MessageBox.Show(
            this,
            $"Stai per eliminare {totale} chiamate dall'elenco: perse, ricevute ed effettuate.\n\n"
            + "L'operazione non si puo' annullare.\n\nProcedere?",
            "Cancella l'elenco delle chiamate",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (answer != MessageBoxResult.Yes)
        {
            Report("Cancellazione annullata");
            return;
        }

        var rimosse = await _history.ClearAsync(null, CancellationToken.None).ConfigureAwait(true);
        await RefreshHistoryHintAsync().ConfigureAwait(true);

        Report($"Elenco delle chiamate svuotato: {rimosse} voci eliminate");
    }

    // -----------------------------------------------------------------------
    // Diagnostica
    // -----------------------------------------------------------------------

    /// <summary>Livello del registro all'apertura, per poterlo ripristinare annullando.</summary>
    private Microsoft.Extensions.Logging.LogLevel _logLevelOnOpen;

    /// <summary>Porta il pannello sulla scheda della diagnostica.</summary>
    /// <remarks>
    /// Chiamato dal comando dedicato della finestra principale: chi lo preme sta
    /// cercando la diagnostica, non le impostazioni in generale, e farlo arrivare
    /// sulla prima scheda gli costerebbe dieci pressioni di Control Tab. La scheda si
    /// sceglie per nome e non per posizione: le schede sono state riordinate in
    /// gruppi, e lo saranno ancora.
    /// </remarks>
    public void ShowDiagnostics()
    {
        Tabs.SelectedItem = DiagnosticsTab;

        // A priorita' Input, cioe' dopo il gestore di Loaded, che porta il cursore sul
        // primo campo dell'account SIP: senza questo passaggio la scheda sarebbe
        // quella giusta ma il cursore starebbe altrove, e chi non vede si troverebbe
        // in un punto che non corrisponde a quello che gli e' stato annunciato.
        Dispatcher.BeginInvoke(
            new Action(() =>
            {
                DebugModeEnabled.Focus();

                _announcer.Announce(Announcement.CommandResponse(
                    $"Diagnostica. BlindPhone {ProductVersionText.Text}. "
                    + (DebugModeEnabled.IsChecked == true
                        ? "Modalita' debug attiva."
                        : "Modalita' debug spenta.")
                    + " Sopra trovi il pulsante Cerca aggiornamenti, sotto il riepilogo da mandare all'assistenza",
                    DateTimeOffset.Now));
            }),
            DispatcherPriority.Input);
    }

    // -----------------------------------------------------------------------
    // Versione, autore e ricerca degli aggiornamenti
    // -----------------------------------------------------------------------

    /// <summary>Una ricerca degli aggiornamenti è in corso.</summary>
    private bool _checkingUpdates;

    /// <summary>Versione numerica di questa copia di BlindPhone.</summary>
    private static Version InstalledVersion()
        => typeof(App).Assembly.GetName().Version ?? new Version(0, 0, 0);

    /// <summary>
    /// Versione leggibile di BlindPhone, con il processore per cui è fatto il pacchetto.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La versione informativa, come nel riepilogo diagnostico: è quella che porta la
    /// parola «beta», ed è quella che chi riceve una segnalazione deve sentire.
    /// </para>
    /// <para>
    /// Il processore conta perché i pacchetti x64 e arm64 sono due pacchetti distinti,
    /// e un guasto che dipende dall'audio si indaga in modo diverso se il programma gira
    /// sotto emulazione. Un pacchetto x64 su Windows on ARM dice «x64», ed è giusto
    /// così: è il pacchetto installato, ed è quello che va sostituito.
    /// </para>
    /// </remarks>
    private static string ProductVersion()
    {
        var informativa = typeof(App).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        // Il compilatore puo' appendere l'identificativo della revisione dopo un segno
        // piu': all'operatore non serve.
        var versione = string.IsNullOrWhiteSpace(informativa)
            ? UpdateCatalog.Describe(InstalledVersion())
            : informativa.Split('+')[0];

        var processore = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture switch
        {
            System.Runtime.InteropServices.Architecture.X64 => "x64",
            System.Runtime.InteropServices.Architecture.Arm64 => "arm64",
            var altro => altro.ToString().ToLowerInvariant(),
        };

        return $"{versione} ({processore})";
    }

    /// <summary>Riempie i campi della versione e dell'autore.</summary>
    /// <remarks>
    /// L'autore è lo stesso della guida e delle proprietà dei binari: si prende da
    /// <see cref="HelpBook"/> e non si riscrive qui, perché quelle righe vanno tenute
    /// allineate e una copia in più è una copia che prima o poi resta indietro.
    /// </remarks>
    private void LoadProductInfo()
    {
        ProductVersionText.Text = ProductVersion();
        AuthorText.Text = $"{HelpBook.AuthorName}, {HelpBook.AuthorEmail}";
    }

    /// <summary>
    /// Cerca subito una versione più recente sul server scritto nella scheda.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Usa i campi come sono scritti, non come sono salvati.</b> Chi ha appena scritto
    /// indirizzo e password vuole sapere se funzionano prima di salvarli, come con le
    /// prove di collegamento delle altre schede. Da qui non si salva niente.
    /// </para>
    /// <para>
    /// <b>Al contrario del controllo all'avvio, ogni esito si dice</b>, anche «nessun
    /// aggiornamento»: la ricerca l'ha chiesta l'operatore, e il silenzio sarebbe
    /// indistinguibile da un pulsante che non ha fatto niente.
    /// </para>
    /// <para>
    /// Se trova una versione nuova apre la stessa finestra del pulsante della barra dei
    /// comandi, con le novità, la verifica della firma e i tre pulsanti: da qui non si
    /// scarica e non si installa niente senza un'altra conferma. Se il server è quello
    /// scritto nella scheda e non ancora salvato, anche lo scaricamento in sottofondo
    /// usa quello: è il server che l'operatore ha appena provato.
    /// </para>
    /// </remarks>
    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        if (_checkingUpdates) return;

        // Un campo vuoto vale come la cartella del portale, come all'avvio: prima qui
        // rispondeva «nessun server», e chi aveva cancellato il vecchio indirizzo per
        // passare al portale restava senza aggiornamenti. Vedi
        // UpdateSettings.EffectiveServerUrl.
        var indirizzo = UpdateServerUrl.Text.Trim();
        var cartella = indirizzo.Length == 0 ? UpdateSettings.DefaultServerUrl : indirizzo;

        var installata = InstalledVersion();

        var servizio = new UpdateService(
            _settingsService.Current.Updates with
            {
                ServerUrl = indirizzo,
                Username = NullIfEmpty(UpdateUsername.Text),
            },
            UpdatePassword.Password,
            installata,
            _serviceProvider.GetRequiredService<ILogger<UpdateService>>());

        _checkingUpdates = true;
        CheckUpdatesButton.IsEnabled = false;
        ReportUpdateCheck(indirizzo.Length == 0
            ? $"Indirizzo vuoto: ricerca degli aggiornamenti nella cartella del portale, {cartella}"
            : "Ricerca degli aggiornamenti in corso");

        try
        {
            var esito = await servizio.CheckAsync().ConfigureAwait(true);

            if (esito.Failed)
            {
                ReportUpdateCheck($"Ricerca degli aggiornamenti non riuscita. {esito.Error}");
                return;
            }

            if (esito.Update is not { } trovato)
            {
                ReportUpdateCheck(
                    $"Nessun aggiornamento: la versione installata, la {UpdateCatalog.Describe(installata)}, "
                    + "e' la piu' recente sul server.");
                return;
            }

            // UNA FINESTRA DELL'AGGIORNAMENTO SOLA, ANCHE DA QUI.
            //
            // Non e' modale: puo' essere gia' aperta, dalla proposta dell'avvio o dal
            // pulsante della barra, e magari star scaricando il pacchetto. Si riporta
            // avanti quella, com'e', e lo si dice: costruirne una nuova con questo
            // servizio perderebbe lo scaricamento in corso.
            var giaAperta = FinestreNonModali.Aperta<UpdateWindow>() is not null;

            ReportUpdateCheck(giaAperta
                ? $"Trovata la versione {trovato.DisplayVersion}. La finestra dell'aggiornamento e' gia' aperta: "
                  + "la porto davanti."
                : $"Trovata la versione {trovato.DisplayVersion}. Si apre la finestra con le novita'.");

            var chiamate = _serviceProvider.GetService<CallSessionManager>();

            // Il pannello serve solo a decidere dove centrarla: come ogni finestra di
            // lavoro non ha proprietaria, quindi salvando il pannello si chiude e una
            // finestra che sta scaricando l'aggiornamento resta aperta.
            FinestreNonModali.MostraOAttiva(
                () => new UpdateWindow(
                    servizio,
                    esito,
                    UpdateCatalog.Describe(installata),
                    _serviceProvider.GetRequiredService<BackgroundUpdateDownloader>(),
                    _announcer,
                    _serviceProvider.GetRequiredService<ILogger<UpdateWindow>>(),
                    () => chiamate?.LiveCalls.Count > 0),
                this);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Ricerca degli aggiornamenti dalle impostazioni non riuscita");
            ReportUpdateCheck("Ricerca degli aggiornamenti non riuscita: il dettaglio e' nel registro.");
        }
        finally
        {
            _checkingUpdates = false;
            CheckUpdatesButton.IsEnabled = true;
        }
    }

    /// <summary>Scrive l'esito della ricerca accanto al pulsante e lo annuncia.</summary>
    private void ReportUpdateCheck(string message)
    {
        LiveRegion.Update(CheckUpdatesResult, message);
        _announcer.Announce(Announcement.CommandResponse(message, DateTimeOffset.Now));
    }

    /// <summary>
    /// Accende o spegne la modalità debug, portandosi dietro il livello del registro.
    /// </summary>
    /// <remarks>
    /// La casella è il comando semplice, il menu del dettaglio è quello fine, e la
    /// casella muove il menu: accendendo si scende a «dettagliato» se si era più in
    /// alto, spegnendo si risale a «normale» se si era più in basso. Senza questo
    /// legame le due impostazioni si contraddirebbero — modalità debug accesa con
    /// registro «solo errori» non registra nulla di utile — e l'operatore non avrebbe
    /// modo di accorgersene.
    /// </remarks>
    private void OnDebugModeChanged(object sender, RoutedEventArgs e)
    {
        if (LogLevel is null) return;

        var attiva = DebugModeEnabled.IsChecked == true;
        var corrente = LogLevelSwitch.Parse(SelectedTag(LogLevel));

        if (attiva && corrente > Microsoft.Extensions.Logging.LogLevel.Debug)
        {
            SelectByTag(LogLevel, nameof(Microsoft.Extensions.Logging.LogLevel.Debug));
        }
        else if (!attiva && corrente < Microsoft.Extensions.Logging.LogLevel.Information)
        {
            SelectByTag(LogLevel, nameof(Microsoft.Extensions.Logging.LogLevel.Information));
        }

        ApplyLogLevel();
        UpdateDebugHint();
    }

    private void OnLogLevelChanged(object sender, SelectionChangedEventArgs e)
    {
        ApplyLogLevel();
        UpdateDebugHint();
    }

    /// <summary>
    /// Applica subito il livello scelto al registro in esecuzione.
    /// </summary>
    /// <remarks>
    /// Senza attendere il salvataggio: il momento in cui serve alzare il dettaglio è
    /// quello in cui il guasto si sta manifestando, e chiedere prima di salvare e poi
    /// di riprodurre il problema significa perdere l'occasione. Se si chiude con
    /// Annulla il livello torna com'era.
    /// </remarks>
    private void ApplyLogLevel()
    {
        if (LogLevel is null) return;

        _logSwitch.Minimum = LogLevelSwitch.Parse(SelectedTag(LogLevel));
        _log.LogInformation("Dettaglio del registro portato a {Level}", _logSwitch.Minimum);
    }

    private void UpdateDebugHint()
    {
        if (DebugModeHint is null || LogLevel is null) return;

        var attiva = DebugModeEnabled.IsChecked == true;
        var livello = LogLevelSwitch.Parse(SelectedTag(LogLevel));

        var testo = attiva
            ? "Modalita' debug attiva: il registro annota il dettaglio interno, e mentre una chiamata e' in "
              + "corso vi aggiunge i contatori del percorso audio ogni dieci secondi. Contiene i numeri "
              + "chiamati e chiamanti, e cresce di parecchi megabyte per turno."
            : "Modalita' debug spenta: il registro annota comandi, chiamate e stato, quanto basta a capire "
              + "un guasto grave senza accumulare dati di traffico.";

        // In beta il registro parte su "tutto" ed e' voluto: un difetto che si presenta
        // una volta ogni tre giorni si indaga solo se il registro c'era gia' quando e'
        // successo. Ma va detto che e' cosi' di proposito, altrimenti l'operatore che
        // trova il dettaglio al massimo pensa a una dimenticanza e lo abbassa —
        // togliendo alla beta l'unica cosa che le serve.
        var beta = attiva && livello <= Microsoft.Extensions.Logging.LogLevel.Trace
            ? " In questa versione di prova il dettaglio massimo e' l'impostazione predefinita, "
              + "perche' un difetto raro si indaga solo se il registro c'era gia' quando si e' "
              + "presentato. Puoi abbassarlo se la policy dell'ente lo richiede: la scelta viene "
              + "conservata."
            : string.Empty;

        LiveRegion.Update(
            DebugModeHint,
            $"{testo} Dettaglio in uso: {LogLevelSwitch.Describe(livello)}.{beta}");
    }

    private void OnRefreshDiagnosticsClick(object sender, RoutedEventArgs e)
    {
        RefreshDiagnostics();
        Report("Riepilogo diagnostico aggiornato");
    }

    private void RefreshDiagnostics()
    {
        try
        {
            DiagnosticText.Text = DiagnosticReport.Build(BuildSnapshot());
            DiagnosticText.CaretIndex = 0;
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Composizione del riepilogo diagnostico non riuscita");
            DiagnosticText.Text = "Riepilogo non disponibile.";
        }

        UpdateLogFolderText();
    }

    /// <summary>
    /// Raccoglie lo stato dai servizi vivi.
    /// </summary>
    /// <remarks>
    /// Delega alla fabbrica condivisa: lo stesso riepilogo serve anche alla
    /// segnalazione all'assistenza, e due versioni che dicessero cose diverse sulla
    /// stessa postazione sarebbero peggio di una sola. L'unica cosa che questo
    /// pannello sa e la fabbrica no e' lo stato della casella della modalita' debug,
    /// che puo' essere stato cambiato e non ancora salvato.
    /// </remarks>
    private DiagnosticSnapshot BuildSnapshot()
        => DiagnosticSnapshotFactory.Build(_serviceProvider, DebugModeEnabled.IsChecked == true);

    private void UpdateLogFolderText()
    {
        try
        {
            var cartella = Path.GetDirectoryName(_logProvider.CurrentFilePath)!;
            var file = Directory.Exists(cartella)
                ? Directory.GetFiles(cartella, "blindphone-*.log")
                : [];

            var totale = file.Sum(f => new FileInfo(f).Length);

            LiveRegion.Update(
                LogFolderText,
                $"{file.Length} file di registro in {cartella}, {totale / 1024.0 / 1024.0:F1} megabyte in tutto.");
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Lettura della cartella dei registri non riuscita");
            LiveRegion.Update(LogFolderText, "Cartella dei registri non leggibile.");
        }
    }

    private void OnCopyDiagnosticsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            RefreshDiagnostics();
            Clipboard.SetText(DiagnosticText.Text);

            Report("Riepilogo copiato negli appunti: incollalo nel messaggio all'assistenza con Control V");
        }
        catch (Exception ex)
        {
            // Gli appunti possono essere occupati da un altro programma: capita, e non
            // e' un guasto di BlindPhone.
            _log.LogWarning(ex, "Copia negli appunti non riuscita");
            Report("Copia negli appunti non riuscita. Usa il pulsante Salva su file");
        }
    }

    private void OnSaveDiagnosticsClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Salva il riepilogo diagnostico",
            Filter = "Testo semplice (*.txt)|*.txt|Tutti i file|*.*",
            FileName = $"BlindPhone-diagnostica-{DateTime.Now:yyyyMMdd-HHmm}.txt",
            AddExtension = true,
            DefaultExt = ".txt",
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            RefreshDiagnostics();
            File.WriteAllText(dialog.FileName, DiagnosticText.Text, Encoding.UTF8);

            Report($"Riepilogo salvato in {Path.GetFileName(dialog.FileName)}");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Salvataggio del riepilogo non riuscito");
            Report("Salvataggio non riuscito. Verifica i permessi sulla cartella scelta");
        }
    }

    private void OnOpenLogFolderClick(object sender, RoutedEventArgs e)
    {
        var cartella = Path.GetDirectoryName(_logProvider.CurrentFilePath);

        if (string.IsNullOrWhiteSpace(cartella) || !Directory.Exists(cartella))
        {
            Report("La cartella dei registri non esiste ancora");
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(cartella)
            {
                UseShellExecute = true,
            });

            Report("Cartella dei registri aperta in Esplora risorse");
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Apertura della cartella dei registri non riuscita");
            Report($"Non e' stato possibile aprire la cartella. Si trova in {cartella}");
        }
    }

    // -----------------------------------------------------------------------
    // Spazio su disco
    // -----------------------------------------------------------------------

    /// <summary>
    /// Dice quanto si può recuperare, senza eliminare niente.
    /// </summary>
    /// <remarks>
    /// Esiste come pulsante suo perché la domanda «quanto sto occupando?» è legittima
    /// da sola: chi la fa non ha ancora deciso di cancellare, e non deve trovarsi
    /// davanti una conferma di eliminazione per ottenere una risposta.
    /// </remarks>
    private void OnInspectCleanupClick(object sender, RoutedEventArgs e)
    {
        var preview = InspectCleanup();
        if (preview is null) return;

        if (preview.IsEmpty)
        {
            Report("Non c'e' niente da eliminare: nessun file temporaneo e nessun registro dei giorni scorsi");
            return;
        }

        Report($"Si possono liberare {DiskCleanupService.DescribeSize(preview.TotalBytes)} "
               + $"eliminando {preview.TotalFiles} file");
    }

    /// <summary>
    /// Elimina i file temporanei, dopo averli elencati.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>La conferma elenca le famiglie una per una, con quanto pesano.</b> Non è
    /// burocrazia: fra i file che spariscono ci sono i registri dei giorni scorsi, che
    /// sono l'unica traccia di quello che è successo. Se la segnalazione di un
    /// operatore arriva lunedì e il registro di venerdì è stato eliminato la domenica,
    /// il guasto non si indaga più. Chi preme deve sapere prima che cosa perde, e su
    /// una postazione che si usa a orecchio l'unico modo è sentirselo dire.
    /// </para>
    /// <para>
    /// La risposta predefinita è No, come per il pacchetto di assistenza: un Invio
    /// premuto per abitudine non deve cancellare niente.
    /// </para>
    /// </remarks>
    private void OnCleanupClick(object sender, RoutedEventArgs e)
    {
        var preview = InspectCleanup();
        if (preview is null) return;

        if (preview.IsEmpty)
        {
            Report("Non c'e' niente da eliminare: nessun file temporaneo e nessun registro dei giorni scorsi");
            return;
        }

        var elenco = string.Join(
            Environment.NewLine,
            preview.Categories.Select(c => $"- {c.Describe()}"));

        var answer = MessageBox.Show(
            this,
            $"Verranno eliminati {preview.TotalFiles} file, per "
            + $"{DiskCleanupService.DescribeSize(preview.TotalBytes)}:\n\n"
            + elenco
            + "\n\nI registri eliminati non si recuperano: sono la sola traccia di quello che e' "
            + "successo nei giorni scorsi, e servono a indagare una segnalazione.\n\n"
            + "Restano dove sono la configurazione, la rubrica, l'elenco delle chiamate, le "
            + "registrazioni e il registro di oggi.\n\n"
            + "Procedere?",
            "Libera spazio su disco",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (answer != MessageBoxResult.Yes)
        {
            Report("Pulizia annullata: non e' stato eliminato niente");
            return;
        }

        try
        {
            var esito = BuildCleanupService().Clean();

            // I file rimasti indietro si dicono, non si nascondono dietro un "fatto":
            // quasi sempre e' un antivirus che tiene aperto un registro, e la seconda
            // pressione fra qualche minuto li porta via.
            var coda = esito.SkippedFiles > 0
                ? $". {esito.SkippedFiles} file erano in uso e sono rimasti: riprova fra qualche minuto"
                : string.Empty;

            Report($"Eliminati {esito.DeletedFiles} file, liberati "
                   + $"{DiskCleanupService.DescribeSize(esito.BytesFreed)}{coda}");

            UpdateLogFolderText();
            LiveRegion.Update(CleanupText, string.Empty);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Pulizia del disco non riuscita");
            Report("Pulizia non riuscita. Verifica i permessi sulla cartella dati di BlindPhone");
        }
    }

    /// <summary>Legge che cosa si può eliminare, riportandolo nella regione dinamica.</summary>
    /// <returns>L'anteprima, oppure <c>null</c> se la lettura non è riuscita.</returns>
    private CleanupPreview? InspectCleanup()
    {
        try
        {
            var preview = BuildCleanupService().Inspect();

            LiveRegion.Update(
                CleanupText,
                preview.IsEmpty
                    ? "Niente da eliminare."
                    : $"Recuperabili {DiskCleanupService.DescribeSize(preview.TotalBytes)} da "
                      + $"{preview.TotalFiles} file: "
                      + string.Join("; ", preview.Categories.Select(c => c.Describe())) + ".");

            return preview;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Lettura dello spazio recuperabile non riuscita");
            Report("Non e' stato possibile leggere la cartella dati di BlindPhone");
            return null;
        }
    }

    private DiskCleanupService BuildCleanupService()
        => new(
            _settingsService,
            _logProvider,
            _serviceProvider.GetService<ILogger<DiskCleanupService>>());

    /// <summary>
    /// Prepara un file compresso con riepilogo e registri recenti.
    /// </summary>
    /// <remarks>
    /// <para>
    /// È quello che serve davvero a chi riceve una segnalazione: lo stato della
    /// postazione e le righe che raccontano cosa è successo, in un allegato solo.
    /// Senza, la richiesta di assistenza comincia con due giorni di scambi per farsi
    /// mandare i file giusti.
    /// </para>
    /// <para>
    /// <b>Il pacchetto lo costruisce <see cref="SupportPackageService"/>, e non questo
    /// pannello.</b> Fino alla 1.0.8 qui c'era una seconda costruzione dell'archivio,
    /// scritta prima e mai riallineata: copiava i registri così com'erano, con dentro
    /// i numeri chiamati e chiamanti in chiaro. Nel frattempo l'altra strada — la
    /// segnalazione all'assistenza — aveva imparato ad anonimizzarli, e le note di
    /// versione dichiaravano che i registri allegati escono anonimi. Da questo
    /// pulsante non era vero.
    /// </para>
    /// <para>
    /// Due implementazioni della stessa cosa divergono sempre, e quando quella cosa è
    /// una misura di protezione dei dati la divergenza non si vede finché il file non
    /// è già uscito dall'ente. Ne resta una sola.
    /// </para>
    /// <para>
    /// La conferma non è burocrazia: anche anonimizzato il pacchetto racconta il
    /// traffico della postazione, e chi lo invia deve sapere <b>prima</b> che cosa
    /// contiene.
    /// </para>
    /// </remarks>
    private void OnSupportPackageClick(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(
            this,
            "Il pacchetto conterra' il riepilogo diagnostico, i rapporti di errore e i "
            + "file di registro recenti.\n\n"
            + "Numeri e nominativi vengono sostituiti da etichette stabili prima di finire "
            + "nell'archivio, ma il pacchetto racconta comunque il traffico di questa "
            + "postazione: va inviato solo a chi e' autorizzato a riceverlo.\n\n"
            + "Procedere?",
            "Pacchetto per l'assistenza",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (answer != MessageBoxResult.Yes)
        {
            Report("Creazione del pacchetto annullata");
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Salva il pacchetto per l'assistenza",
            Filter = "Archivio compresso (*.zip)|*.zip|Tutti i file|*.*",
            FileName = SupportPackageService.SuggestedFileName,
            AddExtension = true,
            DefaultExt = ".zip",
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            RefreshDiagnostics();

            var esito = _serviceProvider
                .GetRequiredService<SupportPackageService>()
                .Build(dialog.FileName, DiagnosticText.Text);

            Report(esito.Message);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Creazione del pacchetto per l'assistenza non riuscita");
            Report("Creazione del pacchetto non riuscita. Verifica i permessi sulla cartella scelta");
        }
    }

    // -----------------------------------------------------------------------
    // Guida in linea
    // -----------------------------------------------------------------------

    /// <summary>
    /// Apre la guida sull'argomento della scheda in cui ci si trova.
    /// </summary>
    /// <remarks>
    /// F1 è il tasto della guida in ogni programma Windows, e qui serve più che
    /// altrove: le impostazioni sono il punto in cui un operatore resta bloccato più
    /// facilmente, e la domanda che si fa non è "come funziona questo pannello" ma
    /// "cosa devo mettere in questo campo".
    /// </remarks>
    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Control F porta alla ricerca: e' il tasto che in Windows si prova per primo.
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            SearchBox.Focus();
            SearchBox.SelectAll();
            return;
        }

        // Alt piu' la lettera di un campo che sta in una sezione chiusa: vedi
        // CampoInSezioneChiusa. Solo Alt, perche' Control Alt e' anche Alt Gr.
        if (e.Key == Key.System
            && Keyboard.Modifiers == ModifierKeys.Alt
            && CampoInSezioneChiusa(e.SystemKey) is { } campo)
        {
            e.Handled = true;
            PortaAlCampo(campo);
            return;
        }

        if (e.Key != Key.F1) return;

        e.Handled = true;

        var topic = Tabs.SelectedItem switch
        {
            var tab when ReferenceEquals(tab, HotkeyTab) => HelpBook.HotkeysTopicId,
            _ => HelpBook.SettingsTopicId,
        };

        try
        {
            // La guida e' una sola in tutto il programma e non e' modale, come quella
            // aperta dalla rubrica: se e' gia' aperta si porta avanti sull'argomento di
            // questo pannello. Prima qui se ne apriva una seconda copia, modale, che
            // bloccava il pannello di cui spiegava i campi.
            //
            // Il pannello serve solo a decidere dove centrarla: la guida non ha
            // proprietaria, quindi resta aperta anche quando il pannello si chiude
            // salvando.
            FinestreNonModali.MostraOAttiva(
                () => new HelpWindow(HelpBook.Build(_hotkeyStore.Active, DateTimeOffset.Now), _announcer, topic),
                this,
                finestra => finestra.ShowTopic(topic));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura della guida non riuscita");
            Report("Impossibile aprire la guida");
        }
    }

    // -----------------------------------------------------------------------
    // Ricerca di un'impostazione e sezioni chiuse
    // -----------------------------------------------------------------------

    /// <summary>Tutte le impostazioni del pannello, nell'ordine delle schede.</summary>
    private readonly IReadOnlyList<VoceDiRicerca> _searchIndex;

    /// <summary>Le proposte per la ricerca in corso.</summary>
    private readonly ObservableCollection<VoceDiRicerca> _searchResults = [];

    /// <summary>
    /// Ritarda l'annuncio del numero di proposte alla prima pausa di scrittura.
    /// </summary>
    /// <remarks>
    /// Annunciare a ogni lettera farebbe parlare la voce sopra l'eco della tastiera
    /// dello screen reader, con numeri che smettono di essere veri prima di essere
    /// finiti di dire. Il numero che conta è quello di quando l'operatore si ferma.
    /// </remarks>
    private readonly DispatcherTimer _searchAnnouncement = new() { Interval = TimeSpan.FromMilliseconds(450) };

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        var domanda = SearchBox.Text;

        _searchResults.Clear();

        foreach (var voce in _searchIndex)
        {
            if (RicercaImpostazioni.Corrisponde(voce.Testo, domanda)
                && RicercaImpostazioni.Raggiungibile(voce.Destinazione))
            {
                _searchResults.Add(voce);
            }
        }

        SearchResults.Visibility = _searchResults.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        _searchAnnouncement.Stop();
        if (!string.IsNullOrWhiteSpace(domanda)) _searchAnnouncement.Start();
    }

    private void OnSearchAnnouncementTick(object? sender, EventArgs e)
    {
        _searchAnnouncement.Stop();
        Report(DescribeSearchResults());
    }

    /// <summary>
    /// Quante proposte ci sono, e che cosa fare adesso.
    /// </summary>
    /// <remarks>
    /// Con una proposta sola la si dice per intero: e' quasi sempre quella cercata, e
    /// sentirla risparmia di scendere nell'elenco per sapere se lo e'.
    /// </remarks>
    private string DescribeSearchResults() => _searchResults.Count switch
    {
        0 => "Nessuna impostazione trovata",
        1 => $"Una impostazione trovata: {_searchResults[0]}. Invio per andarci",
        var n => $"{n} impostazioni trovate. Freccia giu' per scorrerle, Invio per andare alla prima",
    };

    private void OnSearchBoxPreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            // Invio non deve arrivare a Salva, che e' il pulsante predefinito.
            case Key.Enter:
                e.Handled = true;
                _searchAnnouncement.Stop();

                if (_searchResults.Count > 0)
                {
                    PortaAlCampo(_searchResults[0].Destinazione);
                }
                else
                {
                    Report(string.IsNullOrWhiteSpace(SearchBox.Text)
                        ? "Scrivi il nome di un'impostazione, per esempio STUN o suoneria"
                        : DescribeSearchResults());
                }

                break;

            case Key.Down when _searchResults.Count > 0:
                e.Handled = true;
                _searchAnnouncement.Stop();
                FocusSearchResult(0);
                break;

            // Esc con il campo pieno lo svuota; con il campo vuoto chiude la finestra
            // come sempre.
            case Key.Escape when SearchBox.Text.Length > 0:
                e.Handled = true;
                SearchBox.Clear();
                Report("Ricerca cancellata");
                break;
        }
    }

    private void OnSearchResultsPreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                e.Handled = true;
                if (SearchResults.SelectedItem is VoceDiRicerca voce) PortaAlCampo(voce.Destinazione);
                break;

            case Key.Up when SearchResults.SelectedIndex <= 0:
            case Key.Escape:
                e.Handled = true;
                SearchBox.Focus();
                break;
        }
    }

    private void OnSearchResultsDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (SearchResults.SelectedItem is VoceDiRicerca voce) PortaAlCampo(voce.Destinazione);
    }

    /// <summary>Seleziona una proposta e ci porta il cursore, non solo la selezione.</summary>
    private void FocusSearchResult(int index)
    {
        SearchResults.SelectedIndex = index;

        // L'elenco e' appena comparso: senza un passaggio di impaginazione la voce
        // non ha ancora un contenitore a cui dare il focus.
        SearchResults.UpdateLayout();
        SearchResults.ScrollIntoView(SearchResults.SelectedItem);

        if (SearchResults.ItemContainerGenerator.ContainerFromIndex(index) is ListBoxItem voce) voce.Focus();
    }

    /// <summary>
    /// Apre la scheda e le sezioni che contengono un campo, e ci porta il cursore.
    /// </summary>
    /// <param name="campo">Campo da raggiungere.</param>
    /// <remarks>
    /// <para>
    /// Lo usano la ricerca e il tasto di accesso di un campo che sta in una sezione
    /// chiusa: in tutti e due i casi l'operatore ha chiesto un campo preciso, e
    /// arrivare sulla scheda giusta ma non sul campo lo lascerebbe a cercarlo di nuovo,
    /// questa volta a forza di Tab.
    /// </para>
    /// <para>
    /// Il cursore si sposta perché è l'operatore ad averlo chiesto, e lo screen reader
    /// legge il campo all'arrivo: è il riscontro del comando. Se il campo non prende il
    /// cursore — la scheda è bloccata dal criterio, e un contenitore disattivato non lo
    /// accetta — il cursore va sulla scheda, il cui nome dice «bloccata», e il cambio di
    /// scheda ha già detto come sbloccarla.
    /// </para>
    /// </remarks>
    private void PortaAlCampo(FrameworkElement campo)
    {
        var antenati = RicercaImpostazioni.Antenati(campo).ToList();

        if (antenati.OfType<TabItem>().FirstOrDefault() is { } scheda) Tabs.SelectedItem = scheda;

        foreach (var sezione in antenati.OfType<Expander>()) sezione.IsExpanded = true;

        // La scheda appena scelta e la sezione appena aperta non hanno ancora
        // costruito i loro controlli: senza impaginazione il campo non c'e'.
        UpdateLayout();

        if (campo.Focus())
        {
            campo.BringIntoView();
            return;
        }

        (Tabs.SelectedItem as TabItem)?.Focus();
    }

    /// <summary>
    /// Il campo della scheda corrente che ha questa lettera di accesso e sta in una
    /// sezione chiusa, se c'è.
    /// </summary>
    /// <param name="tasto">Il tasto premuto insieme ad Alt.</param>
    /// <remarks>
    /// <para>
    /// <b>Il difetto che evita.</b> WPF consegna Alt piu' la lettera soltanto agli
    /// elementi visibili, e il contenuto di una sezione chiusa non lo è: Alt R,
    /// con «Avanzate» chiusa, non farebbe niente, senza un suono né una parola. Per chi
    /// non vede è indistinguibile da un tasto sbagliato, e la lettera sottolineata che
    /// ha imparato smetterebbe di funzionare a seconda di una sezione che non sa
    /// nemmeno essere chiusa.
    /// </para>
    /// <para>
    /// Si è scelto di aprire la sezione e non di lasciare quei campi fuori: le voci
    /// che si toccano una volta all'anno restano raccolte, e chi conosce la lettera ci
    /// arriva come prima. Le lettere si leggono dal testo delle etichette e dei
    /// pulsanti, perché una sezione mai aperta non ha ancora costruito i suoi
    /// controlli, e quindi non ha ancora registrato i tasti.
    /// </para>
    /// </remarks>
    private FrameworkElement? CampoInSezioneChiusa(Key tasto)
    {
        char? lettera = tasto switch
        {
            >= Key.A and <= Key.Z => (char)('A' + (tasto - Key.A)),
            >= Key.D0 and <= Key.D9 => (char)('0' + (tasto - Key.D0)),
            _ => null,
        };

        if (lettera is null || Tabs.SelectedItem is not TabItem { Content: DependencyObject contenuto }) return null;

        foreach (var sezione in RicercaImpostazioni.Discendenti(contenuto).OfType<Expander>().Where(x => !x.IsExpanded))
        {
            foreach (var elemento in RicercaImpostazioni.Discendenti(sezione))
            {
                switch (elemento)
                {
                    case Label { Content: string testo, Target: FrameworkElement destinazione }
                        when RicercaImpostazioni.TastoDiAccesso(testo) == lettera:
                        return destinazione;

                    case ButtonBase { Content: string testo } pulsante
                        when RicercaImpostazioni.TastoDiAccesso(testo) == lettera:
                        return pulsante;
                }
            }
        }

        return null;
    }

    // -----------------------------------------------------------------------
    // Finestra e area di notifica
    // -----------------------------------------------------------------------

    private void OnTraySettingChanged(object sender, RoutedEventArgs e) => UpdateTrayHint();

    /// <summary>
    /// Descrive che cosa succederà chiudendo la finestra.
    /// </summary>
    /// <remarks>
    /// La combinazione da segnalare è "chiusura che mette via" senza icona: la
    /// finestra sparirebbe e resterebbe solo la scorciatoia globale per riaverla, che
    /// un altro programma può avere occupato. Al salvataggio viene corretta, ma va
    /// detto prima, perché è il tipo di configurazione che si sceglie senza
    /// immaginarne la conseguenza.
    /// </remarks>
    private void UpdateTrayHint()
    {
        if (TrayHint is null || TrayEnabled is null) return;

        var icon = TrayEnabled.IsChecked == true;
        var minimize = TrayMinimizeOnClose.IsChecked == true;
        var restore = TrayRestoreOnCall.IsChecked == true;

        var closing = (icon, minimize) switch
        {
            (true, true) => "Chiudendo la finestra con la X BlindPhone resta in servizio nell'area di notifica. "
                            + "Con Alt piu' F4 si chiude davvero.",
            (true, false) => "Chiudendo la finestra BlindPhone si chiude davvero e smette di ricevere chiamate.",
            (false, true) => "Attenzione: senza icona nell'area di notifica la chiusura non puo' mettere via "
                             + "la finestra, e chiuderla fermera' il telefono. Al salvataggio l'opzione verra' "
                             + "riportata a chiusura normale.",
            _ => "Chiudendo la finestra BlindPhone si chiude davvero e smette di ricevere chiamate.",
        };

        var call = restore
            ? "Una chiamata entrante riporta la finestra in primo piano."
            : "Una chiamata entrante viene annunciata ma la finestra resta dov'e': si risponde con le scorciatoie globali.";

        LiveRegion.Update(TrayHint, $"{closing} {call}");
    }

    // -----------------------------------------------------------------------
    // Suoneria
    // -----------------------------------------------------------------------

    /// <summary>
    /// I controlli di una delle due suonerie, delle chiamate esterne o degli interni.
    /// </summary>
    /// <param name="Elenco">L'elenco delle scelte.</param>
    /// <param name="Percorso">Il file della personalizzata.</param>
    /// <param name="Scegli">Il pulsante che sceglie il file.</param>
    /// <param name="Ascolta">Il pulsante che la fa sentire.</param>
    /// <param name="Stato">Il commento che dice che cosa suonerà.</param>
    /// <param name="Predefinita">Quella che suona quando il file non suona.</param>
    /// <param name="Chiamate">Per quali chiamate suona, come lo dicono le frasi: «le chiamate esterne».</param>
    /// <param name="Personalizzata">Come le frasi chiamano la sua personalizzata.</param>
    /// <param name="PulsanteAscolta">Il nome del pulsante Ascolta, come lo citano le frasi.</param>
    /// <remarks>
    /// Le due suonerie si comportano allo stesso modo, e il codice è uno solo: due copie
    /// divergerebbero al primo ritocco, e l'operatore troverebbe due gruppi uguali che
    /// rispondono in modo diverso.
    /// </remarks>
    private sealed record GruppoSuoneria(
        ComboBox? Elenco,
        TextBox? Percorso,
        Button? Scegli,
        Button? Ascolta,
        TextBlock? Stato,
        RingtoneChoice Predefinita,
        string Chiamate,
        string Personalizzata,
        string PulsanteAscolta)
    {
        /// <summary>Il nome della suoneria che suona quando il file non suona.</summary>
        public string NomeDellaPredefinita => Suonerie.Di(Predefinita)!.Nome;
    }

    /// <summary>La suoneria delle chiamate esterne.</summary>
    /// <remarks>Una proprietà e non un campo: a finestra in costruzione i controlli arrivano uno alla volta.</remarks>
    private GruppoSuoneria SuoneriaEsterne => new(
        RingtoneList, RingtonePath, BrowseRingtoneButton, TestRingtoneButton, RingtoneHint,
        AppSettings.DefaultRingtone,
        "le chiamate esterne",
        "Suoneria personalizzata",
        "Ascolta la suoneria");

    /// <summary>La suoneria delle chiamate degli interni.</summary>
    private GruppoSuoneria SuoneriaInterni => new(
        InternalRingtoneList, InternalRingtonePath, BrowseInternalRingtoneButton, TestInternalRingtoneButton,
        InternalRingtoneHint,
        AppSettings.DefaultInternalRingtone,
        "le chiamate degli interni",
        "Suoneria personalizzata degli interni",
        "Ascolta la suoneria degli interni");

    /// <summary>
    /// Se all'apertura gli interni seguivano le chiamate esterne, e con quale scelta e
    /// quale file.
    /// </summary>
    /// <remarks>
    /// Serve alla frase che lo dice, finché l'operatore non cambia la scelta: vedi
    /// <see cref="AppSettings.InternalRingtoneFollowsExternal"/>.
    /// </remarks>
    private (RingtoneChoice Scelta, string Percorso)? _interniSeguivanoGliEsterni;

    /// <summary>La suoneria scelta nell'elenco delle chiamate esterne.</summary>
    private RingtoneChoice SelectedRingtone() => Scelta(SuoneriaEsterne);

    /// <summary>La suoneria scelta nell'elenco degli interni.</summary>
    private RingtoneChoice SelectedInternalRingtone() => Scelta(SuoneriaInterni);

    private static RingtoneChoice Scelta(GruppoSuoneria gruppo)
        => ParseEnum(SelectedTag(gruppo.Elenco!), gruppo.Predefinita);

    /// <summary>Carica le due suonerie nel pannello.</summary>
    private void LoadRingtones(AppSettings settings)
    {
        RingtonePath.Text = settings.RingtonePath ?? string.Empty;
        SelectByTag(RingtoneList, settings.EffectiveRingtone().ToString());

        // Gli interni si aprono su quello che suona davvero: sulle postazioni che
        // seguono gli esterni, la loro scelta e il loro file. Salvando, si scrive
        // cosi' com'e', quindi non cambia niente finche' l'operatore non cambia
        // l'elenco.
        InternalRingtonePath.Text = settings.EffectiveInternalRingtonePath() ?? string.Empty;
        SelectByTag(InternalRingtoneList, settings.EffectiveInternalRingtone().ToString());

        _interniSeguivanoGliEsterni = settings.InternalRingtoneFollowsExternal()
            ? (settings.EffectiveInternalRingtone(), InternalRingtonePath.Text.Trim())
            : null;

        UpdateRingtoneHint(SuoneriaEsterne);
        UpdateRingtoneHint(SuoneriaInterni);
    }

    private void OnRingtoneChoiceChanged(object sender, SelectionChangedEventArgs e) => UpdateRingtoneHint(SuoneriaEsterne);

    private void OnRingtonePathChanged(object sender, TextChangedEventArgs e) => UpdateRingtoneHint(SuoneriaEsterne);

    private void OnInternalRingtoneChoiceChanged(object sender, SelectionChangedEventArgs e) => UpdateRingtoneHint(SuoneriaInterni);

    private void OnInternalRingtonePathChanged(object sender, TextChangedEventArgs e) => UpdateRingtoneHint(SuoneriaInterni);

    private void OnBrowseRingtoneClick(object sender, RoutedEventArgs e) => ChooseRingtoneFile(SuoneriaEsterne);

    private void OnBrowseInternalRingtoneClick(object sender, RoutedEventArgs e) => ChooseRingtoneFile(SuoneriaInterni);

    private void OnTestRingtoneClick(object sender, RoutedEventArgs e) => TestRingtone(SuoneriaEsterne);

    private void OnTestInternalRingtoneClick(object sender, RoutedEventArgs e) => TestRingtone(SuoneriaInterni);

    private void ChooseRingtoneFile(GruppoSuoneria gruppo)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = $"Scegli il file della {gruppo.Personalizzata.ToLowerInvariant()}",
            Filter = "File audio (*.wav;*.mp3;*.wma;*.aiff)|*.wav;*.mp3;*.wma;*.aiff|Tutti i file|*.*",
            CheckFileExists = true,
        };

        if (dialog.ShowDialog(this) != true) return;

        gruppo.Percorso!.Text = dialog.FileName;
        SelectByTag(gruppo.Elenco!, nameof(RingtoneChoice.Custom));
        UpdateRingtoneHint(gruppo);

        // Si legge adesso, come la leggera' la postazione al salvataggio: un file che
        // non si legge come audio va detto qui, non scoperto alla prima chiamata.
        var nome = Path.GetFileName(dialog.FileName);
        var suono = ReadRingtone(dialog.FileName, gruppo);
        if (suono is null) return;

        Report($"{gruppo.Personalizzata} scelta: {nome}, {DescribeRingtone(suono)}. "
               + $"Premi {gruppo.PulsanteAscolta} per provarla");
    }

    /// <summary>
    /// Legge il file della suoneria come lo leggerà la postazione, e dice che cosa non va.
    /// </summary>
    /// <returns>Il suono, oppure <c>null</c> se il file non si legge come audio.</returns>
    private SuonoInMemoria? ReadRingtone(string path, GruppoSuoneria gruppo)
    {
        try
        {
            return SuonoInMemoria.Carica(path);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Suoneria {Path} non leggibile come audio", path);
            Report($"Il file {Path.GetFileName(path)} non si legge come audio: salvandolo, {gruppo.Chiamate} "
                   + $"suoneranno con la {gruppo.NomeDellaPredefinita}. Prova con un file WAV");
            return null;
        }
    }

    /// <summary>Quanto dura la suoneria, e se è stata tagliata.</summary>
    private static string DescribeRingtone(SuonoInMemoria suono)
    {
        var secondi = Math.Max(1, (int)Math.Round(suono.Durata.TotalSeconds));
        var durata = secondi == 1 ? "un secondo" : $"{secondi} secondi";

        return suono.Troncato
            ? $"più lunga di {SuonoInMemoria.DurataMassima.TotalSeconds:0} secondi: suoneranno i primi {durata}"
            : durata;
    }

    /// <summary>
    /// Riproduce la suoneria scelta nell'elenco sulla via su cui suonera' davvero.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La prova usa <see cref="AudioRoute.Ringer"/> perché è da lì che esce il segnale
    /// di chiamata in arrivo. Provarla altrove darebbe una falsa idea di dove la
    /// sentirà.
    /// </para>
    /// <para>
    /// Prima usciva dalla conversazione, con la motivazione che chi riceve una
    /// chiamata non sta parlando. Su un posto operatore non è vero: la chiamata
    /// successiva arriva mentre la precedente è ancora in corso, ed è esattamente il
    /// momento in cui uno squillo nell'orecchio copre la voce dell'interlocutore.
    /// </para>
    /// <para>
    /// <b>Suona come suonerà</b>: le suonerie installate con lo stesso livello che
    /// avranno alla chiamata, e il segnale breve con il suo generatore. Le due suonerie
    /// escono dallo stesso dispositivo, quindi si provano allo stesso modo.
    /// </para>
    /// </remarks>
    private async void TestRingtone(GruppoSuoneria gruppo)
    {
        var scelta = Scelta(gruppo);
        SuonoInMemoria? suono = null;

        if (scelta == RingtoneChoice.Custom)
        {
            var path = gruppo.Percorso!.Text.Trim();

            if (string.IsNullOrWhiteSpace(path))
            {
                Report($"Nessun file scelto per la {gruppo.Personalizzata.ToLowerInvariant()}. Usa il pulsante Scegli");
                return;
            }

            if (!ProtectedLocation.IsLocalPath(path))
            {
                Report("Il file e' su un percorso di rete e non verra' usato. Copialo sul disco della postazione");
                return;
            }

            if (!File.Exists(path))
            {
                Report("Il file indicato non esiste. Controlla il percorso oppure usa il pulsante Scegli");
                return;
            }

            // Prima si legge, come la leggera' la postazione: prima la prova diceva
            // «riprodotta» anche quando il file non si apriva, perche' l'errore restava
            // dentro il motore audio.
            suono = ReadRingtone(path, gruppo);
            if (suono is null) return;
        }
        else if (Suonerie.Di(scelta) is { } proposta)
        {
            try
            {
                suono = Suonerie.CaricaProposta(proposta);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "{Nome} non leggibile in {Path}", proposta.Nome, Suonerie.Percorso(proposta));
                Report($"La {proposta.Nome} non si trova nella cartella di BlindPhone: alla chiamata suonera' il "
                       + "segnale breve. Reinstallare BlindPhone la rimette al suo posto");
                return;
            }
        }

        try
        {
            gruppo.Ascolta!.IsEnabled = false;
            Report(suono is null
                ? "Riproduzione del segnale breve di BlindPhone"
                : $"Riproduzione della suoneria in corso, {DescribeRingtone(suono)}");

            // Si applica prima la scelta corrente dei dispositivi: la prova deve
            // suonare dove suonera' davvero, anche se le impostazioni non sono ancora
            // state salvate. Chiudendo senza salvare torna quello salvato.
            ProvaDispositivo(AudioRoute.Ringer, SelectedTag(RingerDevice));

            // Al livello del cursore, che il motore ha gia': il cursore vale mentre lo si
            // sposta. Vedi OnVolumeChanged.
            var suonata = await _serviceProvider.GetRequiredService<ToneEarconPlayer>()
                .PlayRingtonePreviewAsync(suono, CancellationToken.None);

            Report(suonata
                ? "Suoneria riprodotta sul dispositivo della suoneria. "
                  + "Se non l'hai sentita, controlla quale dispositivo hai scelto per la suoneria"
                : "Nessun dispositivo audio ha suonato la suoneria. Controlla il dispositivo della suoneria");
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Riproduzione della suoneria di prova non riuscita");
            Report("Non e' stato possibile riprodurre la suoneria");
        }
        finally
        {
            gruppo.Ascolta!.IsEnabled = true;
        }
    }

    /// <summary>
    /// Dice che cosa suonerà, e abilita il percorso del file solo per la suoneria
    /// personalizzata.
    /// </summary>
    private void UpdateRingtoneHint(GruppoSuoneria gruppo)
    {
        // A finestra in costruzione l'elenco cambia prima che il commento esista.
        if (gruppo is not { Elenco: not null, Stato: not null, Percorso: not null, Scegli: not null }) return;

        var scelta = Scelta(gruppo);
        var personalizzata = scelta == RingtoneChoice.Custom;

        gruppo.Percorso.IsEnabled = personalizzata;
        gruppo.Scegli.IsEnabled = personalizzata;

        gruppo.Stato.Text = SeguonoGliEsterni(gruppo) + StatoDellaSuoneria(gruppo, scelta, personalizzata);
    }

    /// <summary>
    /// La frase delle postazioni in cui gli interni suonano come le chiamate esterne,
    /// finché l'operatore non cambia la loro scelta.
    /// </summary>
    private string SeguonoGliEsterni(GruppoSuoneria gruppo)
    {
        if (gruppo.Elenco != InternalRingtoneList || _interniSeguivanoGliEsterni is not { } apertura) return string.Empty;
        if (Scelta(gruppo) != apertura.Scelta || gruppo.Percorso!.Text.Trim() != apertura.Percorso) return string.Empty;

        return "Finora gli interni hanno suonato come le chiamate esterne, e l'elenco parte da quella scelta. "
               + "Scegline un'altra per distinguerli. ";
    }

    private static string StatoDellaSuoneria(GruppoSuoneria gruppo, RingtoneChoice scelta, bool personalizzata)
    {
        // «Alle chiamate esterne», «alle chiamate degli interni».
        var alle = "Al" + gruppo.Chiamate;
        var alleMinuscolo = "al" + gruppo.Chiamate;

        if (!personalizzata)
        {
            return scelta == RingtoneChoice.Signal
                ? $"{alle} suona il segnale breve di BlindPhone, di un quarto di secondo."
                : $"{alle} suona la {Suonerie.Di(scelta)!.Nome}.";
        }

        var path = gruppo.Percorso!.Text.Trim();
        var predefinita = gruppo.NomeDellaPredefinita;

        if (string.IsNullOrWhiteSpace(path))
        {
            return $"Nessun file scelto: premi Scegli. Finche' manca, {alleMinuscolo} suona la {predefinita}.";
        }

        // Un percorso di rete non viene usato: aprirlo manderebbe un'autenticazione
        // all'host che lo ospita. Lo si dice qui, dove il percorso si sceglie, perche'
        // scoprirlo al primo squillo mancato e' il modo peggiore.
        if (!ProtectedLocation.IsLocalPath(path))
        {
            return "Attenzione: e' un percorso di rete e non verra' usato. Copia il file sul disco della "
                   + "postazione e scegli quello: aprirlo dalla rete fa partire un'autenticazione verso "
                   + $"il server che lo ospita. Finche' resta cosi', {alleMinuscolo} suona la {predefinita}.";
        }

        return File.Exists(path)
            ? $"File scelto: {Path.GetFileName(path)}."
            : $"Attenzione: il file indicato non esiste. Finche' manca, {alleMinuscolo} suona la {predefinita}.";
    }

    private void OnMaxInternalLengthChanged(object sender, TextChangedEventArgs e) => UpdateInternalThresholdHint();

    /// <summary>
    /// Dice, sotto la suoneria degli interni, quali numeri sono interni, con la soglia
    /// scritta adesso nella scheda Chiamate, anche se non ancora salvata.
    /// </summary>
    private void UpdateInternalThresholdHint()
    {
        if (InternalThresholdHint is null || MaxInternalLength is null) return;

        var soglia = ParseInt(MaxInternalLength.Text, InternalNumbers.DefaultMaxLength);
        var cifre = soglia == 1 ? "una cifra" : $"{soglia} cifre";

        InternalThresholdHint.Text =
            $"Sono interni i numeri fino a {cifre}, senza il piu' davanti. La soglia si cambia nella scheda Chiamate.";
    }

    // -----------------------------------------------------------------------
    // Elaborazione del microfono
    // -----------------------------------------------------------------------

    private void OnMicProcessingChanged(object sender, RoutedEventArgs e)
    {
        UpdateMicProcessingHint();

        // Il commento del guadagno dice se il controllo automatico e' acceso: con lui
        // acceso il cursore conta poco, e chi lo sposta deve saperlo.
        UpdateMicGainHint();
    }

    // -----------------------------------------------------------------------
    // Guadagno del microfono
    // -----------------------------------------------------------------------

    /// <summary>Livello e muto in Windows del microfono scelto nell'elenco, se leggibili.</summary>
    private CaptureSystemLevel? _micSystemLevel;

    /// <summary>Se il cursore del guadagno è stato provato sul motore audio.</summary>
    private bool _micGainPreviewed;

    /// <summary>
    /// Rilegge il livello di Windows del microfono appena scelto.
    /// </summary>
    /// <remarks>
    /// Del microfono scelto nell'elenco, anche se non ancora salvato: è quello di cui
    /// l'operatore sta decidendo, e il commento deve parlare di lui. Si legge qui e non
    /// a ogni spostamento del cursore, perché il livello di Windows non cambia mentre
    /// si preme una freccia.
    /// </remarks>
    private void OnMicDeviceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MicDevice is null) return;

        _micSystemLevel = _audio.GetCaptureSystemLevel(SelectedTag(MicDevice));
        UpdateMicGainHint();
    }

    /// <summary>
    /// Applica subito il guadagno del cursore, anche alla chiamata in corso.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A differenza degli altri cursori, vale mentre lo si sposta.</b> Il microfono
    /// si regola ascoltando un'altra persona: si chiede all'interlocutore se sente
    /// meglio, si sposta di un passo, si richiede. Con il valore applicato solo da
    /// Salva, che chiude la finestra, bisognerebbe riaprire il pannello e ritrovare il
    /// cursore a ogni tentativo.
    /// </para>
    /// <para>
    /// Si prova il solo guadagno, sopra l'elaborazione <b>salvata</b>: la casella del
    /// controllo automatico e l'elenco della riduzione del rumore valgono, come prima,
    /// dal salvataggio.
    /// </para>
    /// <para>
    /// <b>Chiudendo senza salvare torna il valore salvato, sempre</b>: vedi
    /// <see cref="RestoreMicGainPreview"/>. È la stessa regola della prova dei volumi:
    /// un guadagno provato a +18 e lasciato lì con Annulla resterebbe attivo mentre il
    /// pannello, riaperto, mostrerebbe il valore di prima.
    /// </para>
    /// </remarks>
    private void OnMicGainChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateMicGainHint();

        // Durante la costruzione della finestra il cursore si sta solo caricando.
        if (!IsLoaded || MicGain is null) return;

        var salvata = _settingsService.Current.MicrophoneProcessing;
        _audio.SetMicrophoneProcessing(salvata with { GainDb = (float)Math.Round(MicGain.Value) });
        _micGainPreviewed = true;
    }

    /// <summary>
    /// Rimette sul motore l'elaborazione salvata, se il cursore è stato provato.
    /// </summary>
    /// <remarks>
    /// Si chiama alla chiusura della finestra, comunque avvenga: Salva, Annulla, Esc o
    /// la crocetta. Dopo un salvataggio non cambia niente, perché il valore salvato è
    /// quello appena applicato e il motore ignora un'elaborazione uguale a quella che
    /// ha; dopo un Annulla toglie la prova.
    /// </remarks>
    private void RestoreMicGainPreview()
    {
        if (!_micGainPreviewed) return;

        _micGainPreviewed = false;
        _audio.SetMicrophoneProcessing(_settingsService.Current.MicrophoneProcessing);
    }

    /// <summary>Aggiorna il commento sotto il cursore del guadagno.</summary>
    /// <remarks>
    /// Chiamato anche mentre la finestra si sta costruendo, quando uno dei controlli può
    /// non esistere ancora: in quel caso non fa niente.
    /// </remarks>
    private void UpdateMicGainHint()
    {
        if (MicGainHint is null || MicGain is null || MicAutoGain is null) return;

        // Il numero accanto al cursore, per chi guarda: non e' focalizzabile, e lo
        // screen reader legge il valore dal cursore stesso.
        if (MicGainValue is not null) MicGainValue.Text = MicrophoneProcessing.DescribeGain((float)Math.Round(MicGain.Value));

        LiveRegion.Update(MicGainHint, CommentoGuadagnoMicrofono.Testo(
            Math.Round(MicGain.Value),
            MicAutoGain.IsChecked == true,
            _micSystemLevel));
    }

    /// <summary>
    /// Descrive a voce che cosa produce la scelta fatta.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Una casella e un elenco con nomi tecnici — AGC, riduzione del rumore — non dicono
    /// a chi li cambia che cosa sentirà l'interlocutore. Il commento lo traduce, e
    /// ripete l'unico costo che c'è: il ritardo, che con la riduzione del rumore
    /// accesa passa da zero a circa sedici millisecondi e non si percepisce, ma è
    /// meglio saperlo.
    /// </para>
    /// <para>
    /// Chiamato anche mentre la finestra si sta costruendo, quando uno dei due
    /// controlli può non esistere ancora: in quel caso non fa niente.
    /// </para>
    /// </remarks>
    private void UpdateMicProcessingHint()
    {
        if (MicProcessingHint is null || MicAutoGain is null || MicNoiseSuppression is null) return;

        var gain = MicAutoGain.IsChecked == true;
        var level = ParseEnum(SelectedTag(MicNoiseSuppression), NoiseSuppressionLevel.Off);

        var gainText = gain
            ? "Il livello della voce viene regolato in automatico."
            : "Il livello della voce non viene toccato.";

        var noiseText = level switch
        {
            NoiseSuppressionLevel.Light => "Riduzione del rumore leggera: ritardo aggiunto circa sedici millisecondi.",
            NoiseSuppressionLevel.Medium => "Riduzione del rumore media: ritardo aggiunto circa sedici millisecondi, qualche effetto sulla voce.",
            NoiseSuppressionLevel.Strong => "Riduzione del rumore forte: ritardo aggiunto circa sedici millisecondi, la voce diventa meno naturale.",
            _ => "Nessuna riduzione del rumore.",
        };

        LiveRegion.Update(MicProcessingHint, $"{gainText} {noiseText}");
    }

    // -----------------------------------------------------------------------
    // Regolazione del buffer audio
    // -----------------------------------------------------------------------

    private void OnBufferPresetLanClick(object sender, RoutedEventArgs e)
        => ApplyBufferPreset(50, 60, 400, "rete locale cablata");

    private void OnBufferPresetSafeClick(object sender, RoutedEventArgs e)
        => ApplyBufferPreset(100, 100, 500, "prudente");

    private void OnBufferPresetSlowClick(object sender, RoutedEventArgs e)
        => ApplyBufferPreset(200, 150, 800, "rete disturbata o geografica");

    /// <summary>
    /// Applica una configurazione preimpostata del buffer.
    /// </summary>
    /// <remarks>
    /// I valori preimpostati esistono perché la regolazione richiede di capire un
    /// compromesso — interruzioni contro ritardo — che non si può chiedere a ogni
    /// operatore di padroneggiare. Tre punti di partenza ragionevoli coprono la
    /// quasi totalità dei casi, e chi vuole affinare può comunque digitare i valori.
    /// </remarks>
    private void ApplyBufferPreset(int jitter, int latency, int maxBuffer, string label)
    {
        JitterBuffer.Text = jitter.ToString(CultureInfo.InvariantCulture);
        DeviceLatency.Text = latency.ToString(CultureInfo.InvariantCulture);
        MaxBuffer.Text = maxBuffer.ToString(CultureInfo.InvariantCulture);

        UpdateBufferHint();
        Report($"Preimpostazione {label}: cuscinetto {jitter} millisecondi, latenza {latency}");
    }

    /// <summary>
    /// Descrive l'effetto atteso della configurazione corrente.
    /// </summary>
    /// <remarks>
    /// Un numero da solo non dice nulla a chi non conosce il dominio. Tradurlo in
    /// una conseguenza percepibile — "ritardo non percepibile", "possibile
    /// sovrapposizione" — permette di regolare consapevolmente invece che a caso.
    /// </remarks>
    private void UpdateBufferHint()
    {
        var jitter = ParseInt(JitterBuffer.Text, 100);
        var latency = ParseInt(DeviceLatency.Text, 100);
        var total = jitter + latency;

        var effect = total switch
        {
            < 100 => "ritardo minimo, ma poco margine contro le irregolarita' della rete",
            < 200 => "buon compromesso: ritardo non percepibile in conversazione",
            < 350 => "ritardo lieve ma avvertibile, buona tenuta su reti irregolari",
            _ => "ritardo percepibile: possibile sovrapposizione con l'interlocutore",
        };

        LiveRegion.Update(BufferHintText, $"Ritardo complessivo stimato {total} millisecondi. {effect}");
    }

    // -----------------------------------------------------------------------
    // Codec
    // -----------------------------------------------------------------------

    /// <summary>
    /// Popola l'elenco dei codec: prima quelli attivi nell'ordine configurato, poi
    /// i restanti disattivati.
    /// </summary>
    /// <remarks>
    /// L'elenco unico con le caselle di spunta, invece di due liste separate
    /// "disponibili" e "selezionati", è una scelta di accessibilità: due liste
    /// costringerebbero l'operatore a spostare il focus avanti e indietro per
    /// capire lo stato complessivo, mentre qui una sola passata con le frecce dice
    /// contemporaneamente quali sono attivi e in che ordine.
    /// </remarks>
    private void LoadCodecs(IReadOnlyList<string> preference)
    {
        _codecs.Clear();

        var enabled = AudioCodecCatalog.ParseList(preference);

        foreach (var codec in enabled)
        {
            _codecs.Add(new CodecEntry(AudioCodecCatalog.Describe(codec), isEnabled: true, OnCodecEnabledChanged));
        }

        foreach (var info in AudioCodecCatalog.All)
        {
            if (enabled.Contains(info.Codec)) continue;
            _codecs.Add(new CodecEntry(info, isEnabled: false, OnCodecEnabledChanged));
        }

        RenumberCodecs();
        if (_codecs.Count > 0) CodecList.SelectedIndex = 0;
    }

    /// <summary>
    /// Aggiorna le posizioni mostrate e l'avviso di conformità.
    /// </summary>
    private void RenumberCodecs()
    {
        var position = 1;

        foreach (var entry in _codecs)
        {
            entry.Position = entry.IsEnabled ? position++ : null;
        }

        UpdateCodecWarning();
    }

    /// <summary>
    /// Verifica la selezione e avvisa quando compromette la conformità o la
    /// possibilità stessa di telefonare.
    /// </summary>
    /// <remarks>
    /// L'avviso non blocca: ci sono centralini che non offrono G.722, e in quel caso
    /// disattivarlo è la scelta giusta. Ma l'operatore deve saperlo, perché la
    /// conseguenza — perdere la conformità a EN 301 549 §6.1, che nel mercato della
    /// PA è un requisito contrattuale — non è deducibile dall'interfaccia.
    /// </remarks>
    private void UpdateCodecWarning()
    {
        var active = _codecs.Where(c => c.IsEnabled).Select(c => c.Info.Codec).ToList();

        if (active.Count == 0)
        {
            SetCodecWarning("Attenzione: nessun codec attivo. Senza almeno un codec non e' possibile telefonare.");
            return;
        }

        if (!AudioCodecCatalog.IncludesWideband(active))
        {
            SetCodecWarning(
                "Attenzione: nessun codec a banda larga attivo. La norma europea sull'accessibilita' EN 301 549 "
                + "richiede il supporto della banda larga: senza G.722 questa conformita' non e' piu' dimostrabile.");
            return;
        }

        if (!active.Contains(AudioCodec.PCMA) && !active.Contains(AudioCodec.PCMU))
        {
            SetCodecWarning(
                "Attenzione: nessun codec G.711 attivo. E' la riserva universale: senza, alcune chiamate "
                + "potrebbero non essere instaurate.");
            return;
        }

        // Opus non e' un errore, ma va provato: serve solo se il centralino lo accetta, e
        // rende solo se non lo converte. Lo si dice quando lo si accende, una volta.
        if (active.Contains(AudioCodec.Opus))
        {
            SetCodecWarning(active[0] == AudioCodec.Opus
                ? "Opus e' primo: le chiamate lo useranno quando il centralino lo accetta. Provalo con una "
                  + "chiamata interna e una esterna: verso le linee esterne, se il centralino lo converte, non "
                  + "migliora niente e conviene metterlo dopo G.722."
                : "Opus attivo: si usa quando il centralino lo preferisce agli altri. Provalo con una chiamata "
                  + "prima di lasciarlo attivo sul turno.");
            return;
        }

        SetCodecWarning(string.Empty);
    }

    private string _lastCodecWarning = string.Empty;

    private void SetCodecWarning(string message)
    {
        LiveRegion.Update(CodecWarningText, message);

        // Si annuncia solo il cambiamento: ripetere lo stesso avviso a ogni
        // spunta lo renderebbe rumore di fondo che l'operatore impara a ignorare.
        if (message == _lastCodecWarning) return;

        _lastCodecWarning = message;
        if (!string.IsNullOrEmpty(message)) Report(message);
    }

    private void OnCodecEnabledChanged() => RenumberCodecs();

    private void OnCodecSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Nessun annuncio: la ListBox e' un controllo standard e lo screen reader
        // legge gia' la voce selezionata. Una lettura nostra sarebbe doppia.
    }

    /// <summary>
    /// Gestisce barra spaziatrice e Alt più frecce sull'elenco dei codec.
    /// </summary>
    /// <remarks>
    /// Il riordino da tastiera è indispensabile: trascinare con il mouse è l'unico
    /// modo previsto dalla maggior parte dei softphone, ed è esattamente il gesto
    /// che un operatore non vedente non può fare.
    /// </remarks>
    private void OnCodecListKeyDown(object sender, KeyEventArgs e)
    {
        if (CodecList.SelectedItem is not CodecEntry entry) return;

        if (e.Key == Key.Space)
        {
            entry.IsEnabled = !entry.IsEnabled;
            Report(entry.IsEnabled
                ? $"{entry.Info.Label} attivato"
                : $"{entry.Info.Label} disattivato");
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.Alt) return;

        if (e.Key == Key.Up)
        {
            MoveSelectedCodec(-1);
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            MoveSelectedCodec(1);
            e.Handled = true;
        }
    }

    private void OnCodecUpClick(object sender, RoutedEventArgs e) => MoveSelectedCodec(-1);

    private void OnCodecDownClick(object sender, RoutedEventArgs e) => MoveSelectedCodec(1);

    private void MoveSelectedCodec(int delta)
    {
        var index = CodecList.SelectedIndex;
        if (index < 0) return;

        var target = index + delta;
        if (target < 0 || target >= _codecs.Count)
        {
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        var entry = _codecs[index];
        _codecs.Move(index, target);
        CodecList.SelectedIndex = target;

        RenumberCodecs();

        // La posizione va detta: dopo lo spostamento l'operatore deve sapere dove e'
        // finito il codec, e su una lista letta a voce contare le voci scorse a
        // ritroso e' lento e soggetto a errore.
        Report(entry.Position is { } position
            ? $"{entry.Info.Label} spostato in posizione {position}"
            : $"{entry.Info.Label} spostato, non attivo");
    }

    private void OnCodecResetClick(object sender, RoutedEventArgs e)
    {
        LoadCodecs([.. AudioCodecCatalog.DefaultPreference.Select(c => AudioCodecCatalog.Describe(c).ShortName)]);
        // L'ELENCO SI COMPONE DAL CATALOGO, NON SI SCRIVE A MANO.
        //
        // Scritto a mano diceva "G.722 banda larga, G.711 A-law, G.729 compresso"
        // mentre l'ordine caricato era ed e' G.729, G.722, G.711: il pulsante
        // dichiarava una cosa e ne faceva un'altra. Per un operatore che non vede
        // lo schermo quell'annuncio e' l'unico riscontro che riceve, quindi era la
        // meta' peggiore da sbagliare. Componendolo dalla stessa fonte che il
        // pulsante carica, le due cose non possono piu' divergere.
        var ordine = string.Join(", ", AudioCodecCatalog.DefaultPreference
            .Select(c => AudioCodecCatalog.Describe(c).Label));

        Report($"Ordine consigliato ripristinato: {ordine}");
    }

    /// <summary>
    /// Dice all'operatore che cosa sta effettivamente comandando i colori.
    /// </summary>
    /// <remarks>
    /// Con il contrasto elevato attivo la scelta nell'elenco non ha effetto, e un
    /// comando che non fa niente senza dire perché porta a premerlo di nuovo. La
    /// riga lo spiega invece di lasciarlo scoprire.
    /// </remarks>
    private void UpdateThemeHint()
        => LiveRegion.Update(
            ThemeHint,
            System.Windows.SystemParameters.HighContrast
                ? "Windows e' in contrasto elevato: i colori li decide il sistema e questa scelta resta in attesa. "
                  + "Tornera' valida spegnendo il contrasto elevato."
                : "La scelta vale subito, senza riavviare.");

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e) => UpdateThemeHint();


    private static void SelectByTag(ComboBox combo, string? deviceId)
    {
        foreach (ComboBoxItem item in combo.Items)
        {
            // Senza distinguere maiuscole e minuscole: i valori scritti a mano nel file di
            // configurazione («udp», «TLS») erano accettati quando la scelta si cercava per
            // testo, e non devono smettere di esserlo.
            if (string.Equals(item.Tag as string, deviceId, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = item;
                return;
            }
        }

        combo.SelectedIndex = 0;
    }

    // -----------------------------------------------------------------------
    // Preconfigurazione: pacchetto esportabile
    // -----------------------------------------------------------------------

    /// <summary>Voce con casella di spunta per una sezione.</summary>
    /// <remarks>
    /// Serve a due elenchi che sembrano uguali e non lo sono: quello delle sezioni da
    /// mettere nel pacchetto e quello delle sezioni da bloccare. Tenerli separati
    /// costa una classe e evita l'errore che li unirebbe — esportare una sezione e
    /// bloccarla sono decisioni diverse, e capita spesso di volere l'una senza
    /// l'altra.
    /// </remarks>
    private sealed class SectionChoice(SettingsSection section, bool included)
        : System.ComponentModel.INotifyPropertyChanged
    {
        private bool _included = included;

        public SettingsSection Section { get; } = section;

        public string Label { get; } = ConfigurationPolicy.DescribeSection(section);

        public bool IsIncluded
        {
            get => _included;
            set
            {
                if (_included == value) return;

                _included = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsIncluded)));
            }
        }

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private readonly ObservableCollection<SectionChoice> _bundleSections = [];
    private readonly ObservableCollection<SectionChoice> _policySections = [];

    private void LoadProvisioning(AppSettings settings)
    {
        _bundleSections.Clear();
        _policySections.Clear();

        var criterio = settings.Policy;

        foreach (var sezione in ConfigurationBundleService.AllSections)
        {
            // L'account SIP non e' spuntato di partenza: e' la sezione che cambia da
            // una postazione all'altra, e includerla per errore sovrascriverebbe
            // l'interno di chi riceve il pacchetto.
            _bundleSections.Add(new SectionChoice(sezione, sezione != SettingsSection.SipAccounts));
            _policySections.Add(new SectionChoice(sezione, criterio.LockedSections.Contains(sezione)));
        }

        BundleSections.ItemsSource = _bundleSections;
        PolicySections.ItemsSource = _policySections;

        BundleRevision.Text = Math.Max(1, settings.AppliedConfigurationRevision + 1)
            .ToString(CultureInfo.InvariantCulture);

        SelectByTag(PanelAccessBox, criterio.Access.ToString());

        PolicyNote.Text = criterio.Note ?? string.Empty;
        PolicyPassword.Clear();

        UpdateProvisioningHints();
    }

    private void UpdateProvisioningHints()
    {
        if (BundleHint is null || PolicyOriginHint is null) return;

        var applicata = _settingsService.Current.AppliedConfigurationRevision;

        LiveRegion.Update(BundleHint, applicata > 0
            ? $"Su questa postazione e' stata applicata la revisione {applicata}. "
              + "Per distribuire un aggiornamento, esporta con una revisione piu' alta."
            : "Nessun pacchetto di configurazione e' mai stato applicato a questa postazione.");

        var postazione = _policy.MachinePolicy;

        LiveRegion.Update(PolicyOriginHint, postazione.Origin == PolicyOrigin.Machine
            ? "ATTENZIONE: su questa postazione e' attivo un criterio di sistema, che ha la precedenza "
              + $"su quanto imposti qui. {postazione.Describe()}"
            : "Nessun criterio di sistema su questa postazione: vale quello impostato qui sotto, che "
              + "protegge dalla modifica accidentale ma non da un utente determinato.");
    }

    private void OnPanelAccessChanged(object sender, SelectionChangedEventArgs e) => UpdateProvisioningHints();

    private void OnExportBundleClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Esporta la configurazione",
            Filter = $"Configurazione BlindPhone (*{ConfigurationBundle.FileExtension})"
                     + $"|*{ConfigurationBundle.FileExtension}|Tutti i file|*.*",
            FileName = ConfigurationBundle.ProvisioningFileName,
            AddExtension = true,
            DefaultExt = ConfigurationBundle.FileExtension,
        };

        if (dialog.ShowDialog(this) != true)
        {
            Report("Esportazione annullata");
            return;
        }

        try
        {
            // Si salva prima: il pacchetto deve contenere quello che si vede nei
            // campi, non quello che c'era all'apertura del pannello. Senza, si
            // esporterebbe una configurazione che nessuno ha mai visto.
            if (SaveButton.IsEnabled) OnSaveClick(this, new RoutedEventArgs());

            var servizio = _serviceProvider.GetRequiredService<ConfigurationBundleService>();

            var sezioni = _bundleSections.Where(s => s.IsIncluded).Select(s => s.Section).ToList();

            var bundle = servizio.Compose(
                sezioni,
                BundleIncludeHotkeys.IsChecked == true,
                BundleIncludePolicy.IsChecked == true ? ComposePolicy() : null,
                ParseInt(BundleRevision.Text, 1),
                NullIfEmpty(BundleDescription.Text));

            var esito = servizio.Save(bundle, dialog.FileName);

            Report(esito.Success
                ? $"{esito.Message}. Mettilo in ProgramData BlindPhone sulle altre postazioni: "
                  + "al primo avvio si configurano da sole"
                : esito.Message);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Esportazione della configurazione non riuscita");
            Report("Esportazione non riuscita");
        }
    }

    private void OnImportBundleClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Importa una configurazione",
            Filter = $"Configurazione BlindPhone (*{ConfigurationBundle.FileExtension})"
                     + $"|*{ConfigurationBundle.FileExtension}|Tutti i file|*.*",
            CheckFileExists = true,
        };

        if (dialog.ShowDialog(this) != true)
        {
            Report("Importazione annullata");
            return;
        }

        try
        {
            var servizio = _serviceProvider.GetRequiredService<ConfigurationBundleService>();
            var bundle = servizio.Read(dialog.FileName);

            if (bundle is null)
            {
                Report("Il file non e' un pacchetto di configurazione di BlindPhone");
                return;
            }

            // Si dice che cosa contiene PRIMA di applicarlo: un pacchetto sovrascrive
            // sezioni intere, e chi lo applica deve sapere quali. La conferma non e'
            // una formalita' — l'errore tipico e' applicare il pacchetto sbagliato e
            // perdere la configurazione dell'account SIP.
            var risposta = MessageBox.Show(
                this,
                $"{bundle.Describe()}\n\n"
                + "Le sezioni contenute nel pacchetto verranno sovrascritte. "
                + "Le altre restano come sono.\n\nProcedere?",
                "Importa una configurazione",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (risposta != MessageBoxResult.Yes)
            {
                Report("Importazione annullata");
                return;
            }

            var esito = servizio.Apply(bundle);

            if (esito.Success)
            {
                // I campi vanno ricaricati: quelli a schermo sono ancora quelli di
                // prima, e un salvataggio successivo riscriverebbe la configurazione
                // appena importata con quella vecchia.
                LoadSettings(_settingsService.Current);
                LoadHotkeys();
                LoadConfigurationPolicy();
            }

            Report(esito.Message);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Importazione della configurazione non riuscita");
            Report("Importazione non riuscita");
        }
    }

    /// <summary>Compone il criterio dai campi del pannello.</summary>
    private ConfigurationPolicy ComposePolicy()
    {
        var corrente = _settingsService.Current.Policy;

        var accesso = Enum.TryParse<PanelAccess>(SelectedTag(PanelAccessBox), out var scelto)
            ? scelto
            : PanelAccess.Open;

        var criterio = corrente with
        {
            Access = accesso,
            LockedSections = [.. _policySections.Where(s => s.IsIncluded).Select(s => s.Section)],
            Note = NullIfEmpty(PolicyNote.Text),
            Origin = PolicyOrigin.User,
        };

        // Campo vuoto significa "non cambiare": chi apre il pannello per correggere
        // un'altra impostazione non deve cancellare la password di sblocco solo
        // perche' non l'ha ridigitata.
        if (!string.IsNullOrEmpty(PolicyPassword.Password))
        {
            var (hash, salt) = ConfigurationPolicyService.HashPassword(PolicyPassword.Password);
            criterio = criterio with { PasswordHash = hash, PasswordSalt = salt };
        }

        return criterio;
    }

    /// <summary>Rilegge il criterio dopo che è cambiato, e riapplica il pannello.</summary>
    private void LoadConfigurationPolicy()
    {
        var postazione = _serviceProvider.GetRequiredService<MachinePolicyStore>().Read();
        var utente = _settingsService.Current.Policy;

        _policy.Load(
            postazione,
            utente with { Origin = utente.IsRestrictive ? PolicyOrigin.User : PolicyOrigin.None });

        LoadProvisioning(_settingsService.Current);
        ApplyPolicyToPanel();
    }

    // -----------------------------------------------------------------------
    // Criterio di blocco
    // -----------------------------------------------------------------------

    /// <summary>
    /// Sezioni che il criterio non consente di modificare.
    /// </summary>
    /// <remarks>
    /// Restituisce le sezioni bloccate <b>e modificate</b>? No, e la distinzione è
    /// deliberata: confrontare i valori campo per campo per capire se qualcosa è
    /// cambiato sarebbe fragile — un decimale riformattato, uno spazio in coda — e
    /// produrrebbe rifiuti che l'operatore non sa spiegarsi. Con una sezione bloccata
    /// il salvataggio viene rifiutato e basta, e il messaggio dice quale.
    /// </remarks>
    private IReadOnlyList<SettingsSection> BlockedSections()
        => [.. ConfigurationBundleService.AllSections.Where(s => !_policy.CanEdit(s))];

    /// <summary>
    /// Disabilita i campi delle sezioni bloccate e lo dice.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Si disabilitano le schede intere e non i singoli campi. Una scheda con metà
    /// dei campi grigi costringe l'operatore a percorrerla per scoprire quali: con lo
    /// screen reader significa sentire «non disponibile» venti volte prima di capire
    /// che quella sezione non si tocca.
    /// </para>
    /// <para>
    /// La scheda resta <b>raggiungibile e leggibile</b>: è la differenza fra
    /// «bloccata» e «nascosta». Quando l'operatore chiama l'assistenza, la prima cosa
    /// che gli viene chiesta è come è configurata la sua postazione, e una scheda
    /// nascosta gli toglie la possibilità di rispondere.
    /// </para>
    /// </remarks>
    private void ApplyPolicyToPanel()
    {
        var criterio = _policy.Effective;

        SetSectionEnabled(SipTab, SettingsSection.SipAccounts);
        SetSectionEnabled(NetworkTab, SettingsSection.Network);
        SetSectionEnabled(PbxTab, SettingsSection.Pbx);
        SetSectionEnabled(AudioTab, SettingsSection.Audio);

        // La cuffia e' un dispositivo audio: chi blocca l'audio blocca anche lei.
        SetSectionEnabled(HeadsetTab, SettingsSection.Audio);
        SetSectionEnabled(AccessibilityTab, SettingsSection.Accessibility);
        SetSectionEnabled(CallsTab, SettingsSection.Calls);

        // L'attesa su occupato e' un modo di trasferire: chi blocca le chiamate blocca anche lei.
        SetSectionEnabled(ColleagueWaitTab, SettingsSection.Calls);
        SetSectionEnabled(HotkeyTab, SettingsSection.Hotkeys);
        SetSectionEnabled(ContactsTab, SettingsSection.Contacts);
        SetSectionEnabled(DiagnosticsTab, SettingsSection.Diagnostics);

        var bloccate = BlockedSections();

        SaveButton.IsEnabled = bloccate.Count == 0;
        UnlockButton.Visibility = criterio.IsRestrictive ? Visibility.Visible : Visibility.Collapsed;

        LiveRegion.Update(PolicyBanner, bloccate.Count == 0
            ? string.Empty
            : criterio.Describe());

        PolicyBanner.Visibility = bloccate.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        if (bloccate.Count > 0)
        {
            _log.LogInformation(
                "Pannello aperto con criterio attivo: sezioni bloccate {Sezioni}",
                string.Join(", ", bloccate));
        }
    }

    /// <summary>Abilita o disabilita una scheda secondo il criterio.</summary>
    /// <remarks>
    /// L'etichetta della scheda dice che è bloccata: senza, lo screen reader annuncia
    /// «Account SIP» e poi silenzio, e l'operatore conclude che il programma non
    /// risponde.
    /// </remarks>
    private void SetSectionEnabled(TabItem tab, SettingsSection section)
    {
        _tabSections[tab] = section;

        var editable = _policy.CanEdit(section);

        // Il contenuto si disabilita, la scheda no: una scheda disabilitata non si
        // raggiunge con Control Tab, e quello che l'operatore perde e' la possibilita'
        // di leggere come e' configurata la sua postazione.
        if (tab.Content is UIElement contenuto) contenuto.IsEnabled = editable;

        // LE SEZIONI CHIUSE DI UNA SCHEDA BLOCCATA SI APRONO. Una sezione disattivata
        // non si apre piu', e quello che c'e' dentro — il proxy, l'ordine dei codec —
        // non si potrebbe nemmeno leggere: la scheda bloccata deve restare leggibile.
        if (!editable && tab.Content is DependencyObject radice)
        {
            foreach (var sezione in RicercaImpostazioni.Discendenti(radice).OfType<Expander>())
            {
                sezione.IsExpanded = true;
            }
        }

        var etichetta = _tabLabels.GetValueOrDefault(tab, tab.Header as string ?? string.Empty);

        tab.Header = editable ? etichetta : etichetta + " (bloccata)";

        System.Windows.Automation.AutomationProperties.SetName(
            tab,
            editable
                ? etichetta.Replace("_", string.Empty, StringComparison.Ordinal)
                : etichetta.Replace("_", string.Empty, StringComparison.Ordinal)
                  + ", bloccata dall'amministratore");
    }

    /// <summary>Etichette originali delle schede, per rimetterle allo sblocco.</summary>
    private readonly Dictionary<TabItem, string> _tabLabels = [];

    /// <summary>Sezione del criterio a cui corrisponde ciascuna scheda.</summary>
    private readonly Dictionary<TabItem, SettingsSection> _tabSections = [];

    /// <summary>
    /// Dice a voce che la scheda appena aperta è bloccata, e come sbloccarla.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Senza, il blocco è indistinguibile da un guasto.</b> Il contenuto di una
    /// scheda bloccata è disattivato, e un contenitore disattivato in Windows non si
    /// raggiunge nemmeno con il TAB: chi non vede ci passa sopra e trova il pannello
    /// muto, chi guarda ci clicca sopra e non succede niente. La parola «(bloccata)»
    /// è nell'etichetta della scheda, ma la si sente solo passando di scheda in scheda
    /// con Control TAB — non arrivandoci da un'altra parte, e non provando a usarla.
    /// </para>
    /// <para>
    /// È il difetto per cui la tabella dei tasti rapidi risultava irraggiungibile
    /// anche con il mouse: la sezione era bloccata da un criterio, e nulla lo diceva
    /// nel momento in cui l'operatore provava a riassegnare una combinazione.
    /// </para>
    /// <para>
    /// Il messaggio dell'amministratore viene ripetuto qui perché è la parte che dice
    /// a chi rivolgersi, e nel banner in cima al pannello è già scorso via.
    /// </para>
    /// </remarks>
    private void OnTabsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // IL CAMBIO DI SELEZIONE RISALE ANCHE DAGLI ELENCHI CONTENUTI NELLE SCHEDE.
        //
        // Un TabControl riceve il SelectionChanged di ogni ComboBox e di ogni elenco
        // che ha dentro: senza questo controllo l'annuncio partirebbe a ogni scelta
        // di un dispositivo audio o di un codec. Misurato: cambiando scheda l'origine
        // e' il TabControl, scegliendo nella casella e' la ComboBox.
        //
        // Si guarda "sender" e non il campo della finestra perche' il primo cambio di
        // selezione arriva mentre la finestra si sta costruendo, quando quel campo
        // puo' non essere ancora assegnato.
        if (sender is not TabControl schede) return;
        if (!ReferenceEquals(e.OriginalSource, schede)) return;

        if (schede.SelectedItem is not TabItem tab) return;
        if (!_tabSections.TryGetValue(tab, out var sezione)) return;
        if (_policy.CanEdit(sezione)) return;

        var nome = ConfigurationPolicy.DescribeSection(sezione);
        var nota = _policy.Effective.Note;

        var testo = $"Sezione {nome} bloccata dall'amministratore: i campi non rispondono."
                    + (string.IsNullOrWhiteSpace(nota) ? string.Empty : $" {nota.Trim()}")
                    + " Il pulsante Sblocca o riblocca, in fondo al pannello, la apre per questa sessione.";

        Report(testo);
    }

    private void OnUnlockClick(object sender, RoutedEventArgs e)
    {
        if (_policy.IsUnlockedForSession)
        {
            _policy.Relock();
            ApplyPolicyToPanel();
            Report("Impostazioni ribloccate");
            return;
        }

        var finestra = new UnlockSettingsWindow(_policy, _announcer) { Owner = this };
        finestra.ShowDialog();

        if (!finestra.Unlocked) return;

        ApplyPolicyToPanel();
        Report("Impostazioni sbloccate per questa sessione. Il pulsante le riblocca subito");
    }

    // -----------------------------------------------------------------------
    // Salvataggio
    // -----------------------------------------------------------------------

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        // Il criterio si verifica anche qui e non solo disabilitando i campi. I campi
        // disabilitati sono la parte che si vede; questa e' quella che regge, e serve
        // perche' fra l'apertura del pannello e il salvataggio l'amministratore puo'
        // aver ribloccato, e perche' un campo che sfugge alla disabilitazione e' un
        // difetto che si scopre solo quando qualcuno ci scrive dentro.
        if (BlockedSections() is { Count: > 0 } bloccate)
        {
            var elenco = string.Join(", ", bloccate.Select(ConfigurationPolicy.DescribeSection));

            Report($"Salvataggio rifiutato: {elenco} sono bloccate dall'amministratore. "
                   + _policy.Effective.Describe());

            return;
        }

        var errors = Validate();

        if (errors.Count > 0)
        {
            // Gli errori si annunciano tutti insieme e in linguaggio naturale: una
            // finestra di avviso che ruba il focus costringerebbe l'operatore a
            // ritrovare il campo da correggere, e un errore alla volta lo
            // costringerebbe a fare il giro tante volte quanti sono gli errori.
            var message = errors.Count == 1
                ? $"Impossibile salvare. {errors[0]}"
                : $"Impossibile salvare, {errors.Count} campi da correggere. {string.Join(". ", errors)}";

            Report(message);
            return;
        }

        // Prima dei campi: la scrittura del profilo aggiorna il nome del profilo
        // attivo nella configurazione, e quella qui sotto deve partire da un valore
        // gia' aggiornato invece di sovrascriverlo con il precedente.
        var hotkeyNote = SaveHotkeysIfChanged();

        // Voce propria spenta e canale impostato sulla sola voce propria e' l'unica
        // combinazione che lascerebbe il posto operatore senza nulla di pronunciato.
        // Si corregge invece di rifiutare il salvataggio, e lo si dice: rifiutarlo
        // costringerebbe a capire l'instradamento per poter salvare il resto.
        var internalVoice = InternalVoiceEnabled.IsChecked == true;
        var speechChannel = SelectedTag(SpeechChannel) ?? "Automatic";
        var speechNote = string.Empty;

        if (!internalVoice && speechChannel == "InternalVoiceOnly")
        {
            speechChannel = "Automatic";
            SelectByTag(SpeechChannel, speechChannel);

            speechNote = " Canale della voce riportato ad Automatica: era impostato sulla sola voce di "
                         + "BlindPhone, che hai appena spento.";
        }

        // Senza icona nell'area di notifica, "chiudendo lascia in servizio" farebbe
        // sparire la finestra lasciando come sola via di ritorno la scorciatoia
        // globale, che un altro programma puo' avere occupato. Si corregge e si dice.
        var trayEnabled = TrayEnabled.IsChecked == true;
        var trayMinimize = TrayMinimizeOnClose.IsChecked == true;
        var trayNote = string.Empty;

        if (!trayEnabled && trayMinimize)
        {
            trayMinimize = false;
            TrayMinimizeOnClose.IsChecked = false;

            trayNote = " Senza icona nell'area di notifica la chiusura torna a chiudere davvero: "
                       + "altrimenti la finestra sparirebbe senza un modo sicuro di riaverla.";
        }

        // Un indirizzo degli aggiornamenti che non puo' funzionare non blocca il
        // salvataggio: correggerlo spetta a chi amministra il server, e chi sta
        // salvando un cambio della voce non deve restare fermo su un campo che non sa
        // correggere. Ma si dice adesso, invece di lasciarlo scoprire dal registro:
        // all'avvio il controllo fallito resta muto per scelta.
        var updateNote = UpdateService.DescribeAddressProblem(UpdateServerUrl.Text) is { } problemaAggiornamenti
            ? $" Attenzione, gli aggiornamenti non verranno cercati: {problemaAggiornamenti}."
            : string.Empty;

        var current = _settingsService.Current;

        // I campi appartengono all'account selezionato: si riportano dentro prima di
        // comporre l'elenco, altrimenti l'ultima modifica andrebbe persa proprio
        // perche' l'operatore ha premuto Salva senza cambiare selezione.
        CaptureSipAccount();

        var updated = current with
        {
            SipAccounts = [.. _sipAccounts],
            DefaultSipAccountId = _defaultSipAccountId,

            // Lo User-Agent non ha campo nel pannello e resta quello del file: vedi
            // NetworkSettings.UserAgent.
            Network = current.Network with
            {
                SipLocalPort = ParseInt(NetSipLocalPort.Text, current.Network.SipLocalPort),
                RtpPortMin = ParseInt(NetRtpPortMin.Text, current.Network.RtpPortMin),
                RtpPortMax = ParseInt(NetRtpPortMax.Text, current.Network.RtpPortMax),
            },
            Pbx = current.Pbx with
            {
                Enabled = PbxEnabled.IsChecked == true,
                Host = PbxHost.Text.Trim(),
                Port = ParseInt(PbxPort.Text, 8088),
                UseTls = PbxUseTls.IsChecked == true,
                ClientId = PbxClientId.Text.Trim(),
                QueueIds = ParseQueueIds(PbxQueueIds.Text),
                WaitingListIsOrdered = PbxOrderedList.IsChecked == true,
                EnableExperimentalQueuePick = PbxQueuePick.IsChecked == true,
                AcceptAnyCertificate = AcceptAnyCertificate.IsChecked == true,
            },
            Support = current.Support with
            {
                Email = NullIfEmpty(SupportEmail.Text),
                UploadUrl = NullIfEmpty(SupportUploadUrl.Text),
                CollectCrashReports = CollectCrashReports.IsChecked == true,
            },

            // Indirizzo e chiave restano quelli che ci sono: da qui si decide solo se
            // mandare.
            Telemetry = current.Telemetry with
            {
                Enabled = TelemetryEnabled.IsChecked == true,
            },

            // Chi cambia la casella ha deciso da se', e l'accensione di partenza non gli
            // va piu' applicata: e' il caso di chi l'ha spenta qui prima che la
            // postazione ricevesse un server. Chi salva senza toccarla non ha deciso
            // niente, e il ricordo resta com'era.
            TelemetryDefaultApplied = current.TelemetryDefaultApplied
                                      || (TelemetryEnabled.IsChecked == true) != current.Telemetry.Enabled,
            Updates = current.Updates with
            {
                ServerUrl = UpdateServerUrl.Text.Trim(),
                Username = NullIfEmpty(UpdateUsername.Text),
                CheckOnStartup = UpdateCheckOnStartup.IsChecked == true,
            },
            Contacts = ComponiRubricaCollegata(current.Contacts),
            Policy = ComposePolicy(),
            Microphone = current.Microphone with { DeviceId = SelectedTag(MicDevice), DeviceName = SelectedName(MicDevice) },
            Conversation = current.Conversation with
            {
                DeviceId = SelectedTag(ConversationDevice),
                DeviceName = SelectedName(ConversationDevice),
                Volume = VolumeDelCursore(ConversationVolume),
            },
            Ringer = current.Ringer with
            {
                DeviceId = SelectedTag(RingerDevice),
                DeviceName = SelectedName(RingerDevice),
                Volume = VolumeDelCursore(RingerVolume),
            },
            Announcements = current.Announcements with
            {
                DeviceId = SelectedTag(AnnouncementDevice),
                DeviceName = SelectedName(AnnouncementDevice),
                Volume = VolumeDelCursore(AnnouncementVolume),
            },
            Ringtone = SelectedRingtone(),
            RingtonePath = NullIfEmpty(RingtonePath.Text),
            InternalRingtone = SelectedInternalRingtone(),
            InternalRingtonePath = NullIfEmpty(InternalRingtonePath.Text),
            MicrophoneProcessing = new MicrophoneProcessing
            {
                AutoGain = MicAutoGain.IsChecked == true,
                NoiseSuppression = ParseEnum(SelectedTag(MicNoiseSuppression), NoiseSuppressionLevel.Off),
                GainDb = (float)Math.Round(MicGain.Value),
            },
            Headset = current.Headset with
            {
                Enabled = HeadsetEnabled.IsChecked == true,
                DeviceKey = SelectedTag(HeadsetDevice),
                DeviceName = SelectedHeadsetName(),
                MediaKeyFallback = HeadsetMediaFallback.IsChecked == true,
            },
            Audio = current.Audio with
            {
                JitterBufferMs = ParseInt(JitterBuffer.Text, 100),
                DeviceLatencyMs = ParseInt(DeviceLatency.Text, 100),
                MaxBufferMs = ParseInt(MaxBuffer.Text, 500),
                PacketMs = ParseInt(PacketSize.Text, 20),
            },
            Accessibility = current.Accessibility with
            {
                SpeechChannel = speechChannel,
                InternalVoiceEnabled = internalVoice,
                Theme = ParseEnum(SelectedTag(Theme), AppTheme.FollowSystem),
                ShowHotkeysOnButtons = ShowHotkeysOnButtons.IsChecked == true,
                Verbosity = ParseEnum(SelectedTag(Verbosity), VerbosityLevel.Standard),
                QueueMode = ParseEnum(SelectedTag(QueueMode), QueueAnnouncementMode.CountOnly),
                DigitGrouping = ParseEnum(SelectedTag(DigitGrouping), Core.Speech.DigitGrouping.Single),
                SilenceDuringConversation = SilenceDuringCall.IsChecked == true,
                EarconsEnabled = EarconsEnabled.IsChecked == true,
                EarconSpatialPanning = SpatialPanning.IsChecked == true,
                BrailleEnabled = BrailleEnabled.IsChecked == true,
                DoubleTapWindowMs = ParseInt(DoubleTapWindow.Text, 400),
                HoldReminderSeconds = ParseInt(HoldReminder.Text, 30),
            },
            DebugModeEnabled = DebugModeEnabled.IsChecked == true,
            DiagnosticLogLevel = SelectedTag(LogLevel) ?? "Information",
            DiagnosticLogRetentionDays = ParseInt(LogRetention.Text, 14),
            Tray = current.Tray with
            {
                Enabled = trayEnabled,
                MinimizeToTrayOnClose = trayMinimize,
                RestoreOnIncomingCall = TrayRestoreOnCall.IsChecked == true,
                KeepNumLockOn = KeepNumLockOn.IsChecked == true,
            },
            Calls = current.Calls with
            {
                TransferMode = SelectedTag(TransferMode) ?? "ProgressiveDoubleTap",
                ConsultationTimeoutSeconds = ParseInt(ConsultationTimeout.Text, 20),
                ConfirmExternalTransfers = ConfirmExternal.IsChecked == true,
                WarnOnUnavailableDestination = WarnUnavailable.IsChecked == true,
                MaxInternalNumberLength = ParseInt(MaxInternalLength.Text, 5),
                AnnounceRecording = AnnounceRecording.IsChecked == true,
            },
            ColleagueWait = BuildColleagueWait(current.ColleagueWait),
            Colleagues = current.Colleagues with
            {
                Monitored = ColleagueRoster.Format(ColleagueRoster.Parse(ColleaguesMonitored.Text)),
                RefreshSeconds = ParseInt(ColleaguesRefresh.Text, 60),
            },
            CallHistoryRetentionDays = ParseInt(SelectedTag(HistoryRetention), CallHistoryRetention.Default),
            Interaction = ParseEnum(SelectedTag(InteractionMode), BlindPhone.Core.Domain.InteractionMode.Standard),
        };

        // I segreti non passano dal file di configurazione: vanno nel deposito
        // cifrato con DPAPI, che e' legato a questo utente e a questa macchina.
        //
        // Una password per account, sotto la chiave dell'account: e' quello che
        // permette a piu' account di coesistere senza sovrascriversi la credenziale.
        //
        // OGNUNA VIENE LEGATA AL SERVER PER CUI VALE.
        //
        // Qui il legame si puo' rifare, e deve: chi salva ha davanti il campo
        // dell'indirizzo e quello della password, quindi e' una scelta presa da una
        // persona. Quello che non deve poter spostare il destinatario di una
        // credenziale e' una modifica silenziosa della configurazione — settings.json
        // aperto con un editor di testo, un pacchetto distribuito — e quella passa
        // dalla lettura, che non rilega niente e lascia la credenziale dov'era.
        //
        // Lo spostamento viene detto, perche' e' l'unica traccia che l'operatore ha
        // di una credenziale che da ora parte verso un server diverso.
        var spostamenti = new List<string>();

        foreach (var account in _sipAccounts)
        {
            var password = _sipPasswords.GetValueOrDefault(account.Id, string.Empty);

            SaveSecretForHost(
                account.PasswordKey,
                password,
                account.EffectiveRegistrar,
                $"La password dell'account {account.Name}",
                spostamenti);

            // IL SERVER DI RISERVA E' UN SECONDO DESTINATARIO, e riceve la password solo da
            // qui: salvare l'account con la riserva scritta davanti e' il gesto con cui la si
            // autorizza. Una riserva scritta a mano nel file non la riceve, perche' la
            // lettura non rilega niente. Vedi SipSettings.BackupPasswordKey.
            //
            // Senza riserva la voce si toglie, e cosi' anche quando la password dell'account
            // e' vuota perche' vale per un altro server: legarla alla riserva sarebbe proprio
            // lo spostamento silenzioso che il deposito esiste per impedire.
            if (string.IsNullOrWhiteSpace(account.BackupRegistrar) || password.Length == 0)
            {
                _settingsService.Secrets.Remove(account.BackupPasswordKey);
            }
            else
            {
                SaveSecretForHost(
                    account.BackupPasswordKey,
                    password,
                    account.BackupRegistrar,
                    $"La password dell'account {account.Name} per il server di riserva",
                    spostamenti);
            }
        }

        var pbxSecret = ShowPbxSecret.IsChecked == true ? PbxClientSecretPlain.Text : PbxClientSecret.Password;

        SaveSecretForHost(
            SecretStore.PbxClientSecretKey,
            pbxSecret,
            updated.Pbx.Host,
            "Il Client Secret dell'API del centralino",
            spostamenti);

        // La password del server degli aggiornamenti segue la stessa strada di quelle
        // SIP: nel deposito protetto e mai nel file di configurazione, che finisce nel
        // pacchetto per l'assistenza e nei backup.
        SaveSecretForHost(
            updated.Updates.PasswordKey,
            UpdatePassword.Password,
            updated.Updates.EffectiveServerUrl,
            "La password del server degli aggiornamenti",
            spostamenti);

        // La password del server della rubrica segue la stessa strada. Resta la
        // condizione sul campo vuoto: questa scheda si salva anche da chi non ha mai
        // aperto quella della rubrica, e li' il campo e' vuoto perche' non e' stato
        // caricato, non perche' la password vada cancellata.
        if (SqlServerPassword.Password.Length > 0)
        {
            SaveSecretForHost(
                updated.Contacts.SqlServer.PasswordSecretKey,
                SqlServerPassword.Password,
                updated.Contacts.SqlServer.Server,
                "La password del server della rubrica",
                spostamenti);
        }

        // La password della directory, con la stessa condizione e lo stesso legame:
        // solo l'utenza dedicata ne usa una, e da qui in poi parte soltanto verso il
        // server indicato in questo momento.
        if (LdapPassword.Password.Length > 0 && updated.Contacts.Ldap.Bind == ContactsLdapBind.Simple)
        {
            SaveSecretForHost(
                updated.Contacts.Ldap.PasswordSecretKey,
                LdapPassword.Password,
                updated.Contacts.Ldap.Server,
                "La password della directory della rubrica",
                spostamenti);
        }

        // La password dell'interno d'appoggio parte verso il server dell'account in uso:
        // e' a quello che si lega, come le password degli account.
        SaveSecretForHost(
            RelayExtensionSettings.PasswordKey,
            ColleagueWaitRelayPassword.Password,
            updated.ActiveSipAccount.EffectiveRegistrar,
            "La password dell'interno d'appoggio",
            spostamenti);

        var secretNote = spostamenti.Count == 0 ? string.Empty : " " + string.Join(" ", spostamenti);

        if (!_settingsService.Save(updated))
        {
            Report("Salvataggio non riuscito. Verifica i permessi sulla cartella dati");
            return;
        }

        // NESSUN RIAVVIO DA CHIEDERE.
        //
        // Il salvataggio arriva ai servizi gia' avviati — voce, dispositivi audio,
        // annunci, centralino, account SIP — tramite LiveSettingsApplier, che rimanda a
        // fine chiamata solo cio' che la farebbe cadere e lo dice. Prima si chiedeva di
        // riavviare a ogni salvataggio, anche dopo aver cambiato soltanto il tema: una
        // domanda che compare sempre si impara a rifiutarla senza leggerla.
        Report($"Impostazioni salvate e applicate.{speechNote}{trayNote}{hotkeyNote}{secretNote}{updateNote}");

        // Close e non DialogResult: il pannello non e' modale, e su una finestra
        // aperta con Show impostare DialogResult solleva un'eccezione. Vedi
        // docs/ANALISI-FINESTRE-E-FOCUS.md, decisione D4.
        _salvato = true;
        Close();
    }

    /// <summary>
    /// Scrive un segreto legandolo al server per cui vale, e annota quando quel
    /// server cambia.
    /// </summary>
    /// <param name="key">Chiave del segreto nel deposito protetto.</param>
    /// <param name="value">Valore da conservare. Vuoto rimuove la credenziale.</param>
    /// <param name="host">Server per cui il segreto vale.</param>
    /// <param name="what">Come si chiama la credenziale, per l'annuncio.</param>
    /// <param name="notices">Elenco a cui aggiungere la frase, se c'è da dirne una.</param>
    /// <remarks>
    /// <para>
    /// L'annotazione serve a chi non vede lo schermo. Chi vede si ricorda di aver
    /// cambiato il campo dell'indirizzo un momento prima; chi non vede ha salvato una
    /// scheda con una cinquantina di campi, e «la password del centralino ora vale
    /// per un altro indirizzo» è l'unica conferma che quel cambio è stato capito come
    /// lo intendeva.
    /// </para>
    /// <para>
    /// Non si annota il primo inserimento, dove non c'è nessuno spostamento da
    /// riferire: sarebbe una frase in più su ogni salvataggio di una postazione
    /// nuova.
    /// </para>
    /// </remarks>
    private void SaveSecretForHost(
        string key, string value, string? host, string what, List<string> notices)
    {
        var precedente = _settingsService.Secrets.BoundHostOf(key);

        _settingsService.Secrets.SetForHost(key, value, host);

        var adesso = _settingsService.Secrets.BoundHostOf(key);

        if (value.Length == 0)
        {
            // Il campo era vuoto perche' la credenziale vale per un altro server: il
            // deposito l'ha conservata, e l'operatore deve sapere che non viene usata
            // qui — altrimenti il sintomo sara' soltanto un collegamento che non parte.
            if (adesso is not null)
            {
                notices.Add(
                    $"{what} resta quella inserita per {adesso} e non viene usata con il server "
                    + "configurato adesso: per usarla qui va reinserita.");
            }

            return;
        }

        if (precedente is null) return;

        if (string.Equals(precedente, adesso, StringComparison.Ordinal)) return;

        _log.LogInformation(
            "Credenziale {Chiave} rilegata dal pannello: da {Prima} a {Adesso}", key, precedente, adesso);

        notices.Add($"{what} ora vale per {adesso ?? "nessun server"} e non piu' per {precedente}.");
    }

    /// <summary>
    /// Verifica i campi dell'account aggiunti con docs/ANALISI-ACCOUNT-SIP.md: durata della
    /// registrazione, server di riserva, deviazione.
    /// </summary>
    /// <remarks>
    /// Come per il segnale di mantenimento, si verifica l'account mostrato: è quello che
    /// l'operatore ha davanti e può correggere senza cambiare scelta.
    /// </remarks>
    private IEnumerable<string> ValidateAccountExtras()
    {
        const int Minima = Telephony.SipAccountOptions.MinRegistrationExpiry;
        const int Massima = Telephony.SipAccountOptions.MaxRegistrationExpiry;

        if (!int.TryParse(SipRegistrationExpiry.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var durata)
            || durata is < Minima or > Massima)
        {
            yield return $"La durata della registrazione deve essere fra {Minima} e {Massima} secondi";
        }

        var riserva = SipBackupRegistrar.Text.Trim();
        var principale = string.IsNullOrWhiteSpace(SipRegistrar.Text) ? SipDomain.Text.Trim() : SipRegistrar.Text.Trim();

        if (riserva.Length > 0 && string.Equals(riserva, principale, StringComparison.OrdinalIgnoreCase))
        {
            yield return "Il server di riserva coincide con quello principale: indica un altro server, oppure lascia vuoto";
        }

        // Mezza deviazione non serve: il tasto direbbe «non impostata» e l'operatore non
        // saprebbe quale dei tre campi manca.
        var campiDeviazione = new[] { SipForwardingOnCode.Text, SipForwardingOffCode.Text, SipForwardingTarget.Text }
            .Count(t => DialableOnly(t).Length > 0);

        if (campiDeviazione is > 0 and < 3)
        {
            yield return "Per la deviazione servono tutti e tre i campi: codice per attivarla, codice per toglierla e numero a cui deviare";
        }
    }

    /// <summary>Verifica la scheda Rete.</summary>
    /// <remarks>
    /// Le porte sotto la 1024 sono dei servizi di sistema, e un intervallo audio troppo
    /// stretto finisce le porte con una conferenza e una consultazione aperte: lo si dice
    /// adesso, invece di lasciarlo scoprire alla terza chiamata contemporanea.
    /// </remarks>
    private IEnumerable<string> ValidateNetwork()
    {
        if (!int.TryParse(NetSipLocalPort.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var sip)
            || (sip != 0 && sip is < 1024 or > 65535))
        {
            yield return "La porta SIP della postazione deve essere fra 1024 e 65535, oppure zero per sceglierla in automatico";
        }

        var primaLetta = int.TryParse(NetRtpPortMin.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var prima);
        var ultimaLetta = int.TryParse(NetRtpPortMax.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ultima);

        if (!primaLetta || !ultimaLetta)
        {
            yield return "Le porte per l'audio devono essere numeri; zero e zero per sceglierle in automatico";
            yield break;
        }

        if (prima == 0 && ultima == 0) yield break;

        const int Minima = Telephony.SipAccountOptions.MinRtpPort;
        const int Ampiezza = Telephony.SipAccountOptions.MinRtpPortSpan;

        if (prima < Minima || ultima > 65535 || ultima - prima + 1 < Ampiezza)
        {
            yield return $"Le porte per l'audio devono stare fra {Minima} e 65535, con almeno {Ampiezza} porte "
                         + "fra la prima e l'ultima; zero e zero per sceglierle in automatico";
        }
        else if (sip != 0 && sip >= prima && sip <= ultima)
        {
            yield return "La porta SIP della postazione cade dentro l'intervallo delle porte per l'audio: scegline una fuori";
        }
    }

    /// <summary>
    /// Verifica i campi e restituisce gli errori in linguaggio naturale.
    /// </summary>
    /// <remarks>
    /// I messaggi dicono <b>quale campo</b> e <b>cosa manca</b>, perché vengono
    /// pronunciati e l'operatore deve poter tornare al campo giusto senza cercarlo.
    /// </remarks>
    private List<string> Validate()
    {
        var errors = new List<string>();

        var hasSip = !string.IsNullOrWhiteSpace(SipUsername.Text) || !string.IsNullOrWhiteSpace(SipDomain.Text);

        if (hasSip)
        {
            if (string.IsNullOrWhiteSpace(SipUsername.Text)) errors.Add("Manca l'interno SIP");
            if (string.IsNullOrWhiteSpace(SipDomain.Text)) errors.Add("Manca il dominio del centralino");
        }

        // Si verificano i campi dell'account mostrato, come per l'interno e il dominio:
        // sono quelli che l'operatore ha davanti e puo' correggere senza cambiare scelta.
        if (!StunServerAddress.TryParse(SipStunServer.Text, out _, out var stunError)) errors.Add(stunError);

        const int MinKeepAlive = Telephony.SipAccountOptions.MinKeepAliveSeconds;
        const int MaxKeepAlive = Telephony.SipAccountOptions.MaxKeepAliveSeconds;

        if (!int.TryParse(SipKeepAlive.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var keepAlive)
            || (keepAlive != 0 && keepAlive is < MinKeepAlive or > MaxKeepAlive))
        {
            errors.Add($"Il segnale di mantenimento deve essere fra {MinKeepAlive} e {MaxKeepAlive} secondi, oppure zero per spegnerlo");
        }

        // A collegamento disattivato i campi del centralino non vengono verificati:
        // restano compilabili in anticipo, per essere pronti quando l'API verra'
        // esposta, senza che una compilazione parziale impedisca di salvare il resto.
        var hasPbx = PbxEnabled.IsChecked == true
                     && (!string.IsNullOrWhiteSpace(PbxHost.Text) || !string.IsNullOrWhiteSpace(PbxClientId.Text));

        if (hasPbx)
        {
            if (string.IsNullOrWhiteSpace(PbxHost.Text)) errors.Add("Manca l'indirizzo del centralino");
            if (string.IsNullOrWhiteSpace(PbxClientId.Text)) errors.Add("Manca il Client ID dell'API");
            if (ParseQueueIds(PbxQueueIds.Text).Count == 0)
                errors.Add("Manca almeno un numero di coda da sorvegliare");
        }

        if (!int.TryParse(PbxPort.Text, out var port) || port is < 1 or > 65535)
            errors.Add("La porta del centralino non e' un numero valido");

        errors.AddRange(ValidateAccountExtras());
        errors.AddRange(ValidateNetwork());
        errors.AddRange(ValidateColleagueWait());

        if (!int.TryParse(DoubleTapWindow.Text, out var window) || window is < 100 or > 1500)
            errors.Add("La finestra della doppia pressione deve essere fra 100 e 1500 millisecondi");

        if (!int.TryParse(ConsultationTimeout.Text, out var timeout) || timeout is < 5 or > 120)
            errors.Add("Il tempo di attesa della consultazione deve essere fra 5 e 120 secondi");

        // Un elenco di codec vuoto rende impossibile qualunque chiamata: e' l'unico
        // caso della sezione codec che blocca il salvataggio, mentre le scelte
        // sconsigliate ma legittime producono solo un avviso.
        if (!_codecs.Any(c => c.IsEnabled))
            errors.Add("Attiva almeno un codec audio, altrimenti non e' possibile telefonare");

        // Opus codifica pacchetti di 5, 10, 20, 40 o 60 millisecondi, o loro somme: una
        // durata che non e' multipla di 5 non si codifica, e la voce non partirebbe.
        // L'account mostrato si legge dai campi, gli altri dal loro elenco salvato.
        var opusAttivo = _codecs.Any(c => c.IsEnabled && c.Info.Codec == AudioCodec.Opus)
                         || _sipAccounts.Where((_, i) => i != _selectedSipIndex)
                             .Any(a => a.CodecPreference.Any(n => AudioCodecCatalog.Parse(n) == AudioCodec.Opus));

        if (opusAttivo && int.TryParse(PacketSize.Text, out var pacchetto) && pacchetto % 5 != 0)
            errors.Add("Con Opus attivo la durata dei pacchetti, nella scheda Audio, deve essere un multiplo di 5 millisecondi, per esempio 20");

        // I limiti del buffer non sono arbitrari: sotto i 20 millisecondi il
        // cuscinetto e' piu' corto di un pacchetto e non assorbe nulla, sopra i 500
        // il ritardo rende la conversazione impraticabile.
        if (!int.TryParse(JitterBuffer.Text, out var jitter) || jitter is < 20 or > 500)
            errors.Add("Il cuscinetto audio deve essere fra 20 e 500 millisecondi");

        if (!int.TryParse(DeviceLatency.Text, out var latency) || latency is < 30 or > 500)
            errors.Add("La latenza del dispositivo deve essere fra 30 e 500 millisecondi");

        if (!int.TryParse(MaxBuffer.Text, out var maxBuffer) || maxBuffer is < 100 or > 2000)
            errors.Add("La capienza massima del buffer deve essere fra 100 e 2000 millisecondi");

        if (!int.TryParse(PacketSize.Text, out var packet) || packet is < 10 or > 60)
            errors.Add("La durata dei pacchetti deve essere fra 10 e 60 millisecondi");

        // Zero giorni cancellerebbe i registri appena scritti, cioe' proprio quelli
        // che servono a indagare la segnalazione in corso.
        if (!int.TryParse(LogRetention.Text, out var retention) || retention is < 1 or > 365)
            errors.Add("I giorni di conservazione dei registri devono essere fra 1 e 365");

        return errors;
    }

    /// <remarks>
    /// Le modifiche ai tasti si perdono come tutte le altre, ma vanno chieste a parte:
    /// hanno un pulsante di salvataggio proprio, e chi le ha appena fatte può non
    /// collegarle al pulsante Annulla generale. Sono anche le più lunghe da rifare,
    /// perché ogni combinazione va premuta una per una.
    /// </remarks>
    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        if (HasHotkeyChanges())
        {
            var answer = MessageBox.Show(
                this,
                $"Ci sono {CountHotkeyChanges()} modifiche ai tasti rapidi non salvate.\n\n"
                + "Chiudendo ora vanno perse.\n\nChiudere lo stesso?",
                "Modifiche ai tasti non salvate",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (answer != MessageBoxResult.Yes)
            {
                // Si torna sulla scheda dei tasti: chi ha appena scelto di non
                // perdere le modifiche deve trovarsele davanti, non doverle cercare.
                Tabs.SelectedItem = HotkeyTab;
                Report("Chiusura annullata. Le modifiche ai tasti sono ancora in corso");
                return;
            }
        }

        // Il livello del registro torna com'era alla chiusura, comunque avvenga: vedi
        // RestoreLogLevelIfNotSaved.
        _announcer.Announce(Announcement.CommandResponse("Impostazioni chiuse senza salvare", DateTimeOffset.Now));

        // Close e non DialogResult: il pannello non e' modale. Per la stessa ragione,
        // con la risposta «no» qui sopra il pannello resta aperto davvero: da modale,
        // dopo questo gestore il pulsante Annulla chiudeva la finestra per conto suo.
        Close();
    }

    /// <summary>Se la finestra si sta chiudendo dopo un salvataggio riuscito.</summary>
    private bool _salvato;

    /// <summary>
    /// Riporta il livello del registro a quello dell'apertura, se si chiude senza
    /// salvare.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Il livello si applica mentre lo si cambia, per poter riprodurre subito il guasto:
    /// chiudendo senza salvare va riportato com'era, altrimenti la postazione resterebbe
    /// a scrivere in dettaglio senza che nessuno lo sappia.
    /// </para>
    /// <para>
    /// <b>Alla chiusura e non nel pulsante Annulla</b>, come il guadagno del microfono:
    /// la X, ALT+F4 e la chiusura della postazione non passano da Annulla, e prima
    /// lasciavano il livello provato. Da non modale c'è un modo in più di chiudere il
    /// pannello senza toccarlo, e la regola deve valere per tutti.
    /// </para>
    /// </remarks>
    private void RestoreLogLevelIfNotSaved()
    {
        if (_salvato || _logSwitch.Minimum == _logLevelOnOpen) return;

        _logSwitch.Minimum = _logLevelOnOpen;
        _log.LogInformation("Dettaglio del registro riportato a {Level}", _logLevelOnOpen);
    }

    /// <summary>Le vie a cui un pulsante di prova ha assegnato il dispositivo della casella.</summary>
    private readonly HashSet<AudioRoute> _dispositiviProvati = [];

    /// <summary>
    /// Assegna al motore il dispositivo scelto nella casella, per una prova, e se lo
    /// ricorda per rimettere quello salvato alla chiusura.
    /// </summary>
    private void ProvaDispositivo(AudioRoute route, string? deviceId)
    {
        _audio.AssignDevice(route, deviceId);
        _dispositiviProvati.Add(route);
    }

    /// <summary>
    /// Rimette sul motore i dispositivi salvati per le vie provate.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Il volume provato tornava già com'era (vedi <see cref="RestoreVolumePreview"/>),
    /// il dispositivo no: chi provava un altro dispositivo per la suoneria e chiudeva
    /// con Annulla restava con la suoneria sul dispositivo provato fino al riavvio,
    /// mentre il pannello mostrava quello salvato.
    /// </para>
    /// <para>
    /// Alla chiusura, comunque avvenga, come il guadagno del microfono. Dopo un
    /// salvataggio non cambia niente: i dispositivi salvati sono quelli appena
    /// applicati.
    /// </para>
    /// </remarks>
    private void RestoreTestedDevices()
    {
        if (_dispositiviProvati.Count == 0) return;

        var salvate = _settingsService.Current;

        foreach (var route in _dispositiviProvati)
        {
            _audio.AssignDevice(route, route switch
            {
                AudioRoute.Microphone => salvate.Microphone.DeviceId,
                AudioRoute.Conversation => salvate.Conversation.DeviceId,
                AudioRoute.Ringer => salvate.Ringer.DeviceId,
                _ => salvate.Announcements.DeviceId,
            });
        }

        _dispositiviProvati.Clear();
    }

    // -----------------------------------------------------------------------
    // Verifiche
    // -----------------------------------------------------------------------

    private void OnTestSipClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SipUsername.Text) || string.IsNullOrWhiteSpace(SipDomain.Text))
        {
            Report("Compila prima interno e dominio");
            return;
        }

        // La verifica reale della registrazione ricostruisce il motore telefonico, che
        // porterebbe giu' le chiamate in corso: la fa il salvataggio, a linea libera.
        // Qui si conferma solo la completezza dei dati, dicendolo con chiarezza invece
        // di lasciar credere a una verifica che non e' avvenuta.
        Report($"Dati SIP completi per l'interno {SpeechFormatter.Digits(SipUsername.Text)} "
               + $"sul centralino {SipDomain.Text}. La registrazione viene provata al salvataggio");
    }

    private async void OnTestPbxClick(object sender, RoutedEventArgs e)
    {
        var secret = ShowPbxSecret.IsChecked == true ? PbxClientSecretPlain.Text : PbxClientSecret.Password;

        if (string.IsNullOrWhiteSpace(PbxHost.Text)
            || string.IsNullOrWhiteSpace(PbxClientId.Text)
            || string.IsNullOrWhiteSpace(secret))
        {
            Report("Compila prima indirizzo, Client ID e Client Secret");
            return;
        }

        TestPbxButton.IsEnabled = false;
        Report("Verifica in corso");

        try
        {
            var options = new YeastarOptions
            {
                Host = PbxHost.Text.Trim(),
                Port = ParseInt(PbxPort.Text, 8088),
                UseTls = PbxUseTls.IsChecked == true,
                ClientId = PbxClientId.Text.Trim(),
                ClientSecret = secret,
                Extension = SipUsername.Text.Trim(),
                QueueIds = ParseQueueIds(PbxQueueIds.Text),
            };

            using var client = new YeastarApiClient(options);
            var source = new YeastarContactSource(client);

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var result = await source.TestAsync(timeout.Token).ConfigureAwait(true);

            Report(result.Success
                ? $"Collegamento riuscito. {result.Message}"
                : $"Collegamento non riuscito. {result.Message}");
        }
        catch (OperationCanceledException)
        {
            Report("Il centralino non ha risposto entro venti secondi. Verifica indirizzo, porta e firewall");
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Verifica del collegamento al centralino non riuscita");
            Report("Centralino non raggiungibile. Verifica indirizzo e porta");
        }
        finally
        {
            TestPbxButton.IsEnabled = true;
        }
    }

    private async void OnTestAudioClick(object sender, RoutedEventArgs e)
    {
        TestAudioButton.IsEnabled = false;

        try
        {
            // Ogni via viene provata singolarmente e annunciata prima di suonare:
            // e' l'unico modo per capire, sentendo, quale dispositivo e' assegnato
            // a cosa.
            await TestRouteAsync(AudioRoute.Conversation, SelectedTag(ConversationDevice), "conversazione")
                .ConfigureAwait(true);

            await TestRouteAsync(AudioRoute.Ringer, SelectedTag(RingerDevice), "suoneria")
                .ConfigureAwait(true);

            await TestAnnouncementVoiceAsync().ConfigureAwait(true);

            Report("Prova audio completata");
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Prova audio non riuscita");
            Report("Prova audio non riuscita");
        }
        finally
        {
            TestAudioButton.IsEnabled = true;
        }
    }

    private async Task TestRouteAsync(AudioRoute route, string? deviceId, string label)
    {
        ProvaDispositivo(route, deviceId);
        Report($"Suono di prova sulla via {label}");

        // Al livello del cursore, che il motore ha gia': vedi OnVolumeChanged.
        SuonaSegnaleDiProva(route);

        await Task.Delay(900).ConfigureAwait(true);
    }

    /// <summary>Il segnale breve con cui si prova una via: lo stesso del pulsante e del cursore.</summary>
    /// <remarks>
    /// Direttamente dal riproduttore e non dagli annunci: la prova deve suonare anche con
    /// i segnali acustici spenti, o sembrerebbe un dispositivo guasto.
    /// </remarks>
    private void SuonaSegnaleDiProva(AudioRoute route)
        => _serviceProvider.GetRequiredService<ToneEarconPlayer>().PlayPreview(route == AudioRoute.Ringer
            ? EarconKind.QueueCallArrived
            : EarconKind.CallAnswered);

    /// <summary>
    /// Fa parlare la voce di BlindPhone sul dispositivo e al volume scelti nel pannello.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La frase dice da sé che cosa si sta provando, e non la precede un annuncio:
    /// annuncio e frase di prova uscirebbero dalla stessa voce, una sopra l'altra.
    /// </para>
    /// <para>
    /// Con la voce di BlindPhone spenta non si prova niente, e lo si dice: farla parlare
    /// qui farebbe credere che sia accesa.
    /// </para>
    /// </remarks>
    private async Task TestAnnouncementVoiceAsync()
    {
        if (InternalVoiceEnabled.IsChecked != true)
        {
            Report("Voce degli annunci non provata: la voce di BlindPhone è spenta nella scheda Accessibilità");
            await Task.Delay(900).ConfigureAwait(true);
            return;
        }

        ProvaDispositivo(AudioRoute.Announcements, SelectedTag(AnnouncementDevice));

        // Al volume del cursore, che la voce ha gia': vedi OnVolumeChanged.
        _speech.SpeakWithInternalVoice("Questa è la voce degli annunci");
        await Task.Delay(2500).ConfigureAwait(true);
    }

    // -----------------------------------------------------------------------
    // Volumi delle uscite
    // -----------------------------------------------------------------------

    /// <summary>Il volume letto dal file per ciascun cursore, all'apertura o all'importazione.</summary>
    private readonly Dictionary<Slider, float> _volumiCaricati = [];

    /// <summary>Le vie il cui volume è stato cambiato dal cursore e non ancora salvato.</summary>
    private readonly HashSet<AudioRoute> _volumiProvati = [];

    /// <summary>Vero mentre i cursori ricevono i volumi salvati: non si applicano e non suonano.</summary>
    private bool _caricandoVolumi;

    /// <summary>
    /// Aspetta che le frecce si fermino prima del segnale al nuovo livello. Vedi
    /// <see cref="OnSegnaleDelVolumeTick"/>.
    /// </summary>
    private readonly DispatcherTimer _segnaleDelVolume = new() { Interval = TimeSpan.FromMilliseconds(500) };

    /// <summary>La via del cursore spostato per ultimo, che il segnale deve far sentire.</summary>
    private AudioRoute? _viaDelSegnale;

    /// <summary>Mette sul cursore il volume salvato, e se lo ricorda.</summary>
    private void CaricaVolume(Slider cursore, float volume)
    {
        _volumiCaricati[cursore] = volume;
        cursore.Value = AudioRouteSettings.ToSliderPosition(volume);
    }

    /// <summary>
    /// Il volume che il cursore indica: quello del file, finché il cursore resta dove il
    /// file lo aveva messo.
    /// </summary>
    /// <remarks>
    /// Serve sia al salvataggio sia all'applicazione dal vivo: aprire il pannello,
    /// spostare un cursore e riportarlo dov'era non deve lasciare il volume di un
    /// soffio diverso da quello salvato. Vedi
    /// <see cref="AudioRouteSettings.FromSliderPosition(double, float)"/>.
    /// </remarks>
    private float VolumeDelCursore(Slider cursore)
        => _volumiCaricati.TryGetValue(cursore, out var caricato)
            ? AudioRouteSettings.FromSliderPosition(cursore.Value, caricato)
            : AudioRouteSettings.FromSliderPosition(cursore.Value);

    /// <summary>
    /// Applica subito il volume del cursore, anche alla chiamata in corso, e prepara il
    /// segnale al nuovo livello.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Vale mentre lo si sposta</b>, come il guadagno del microfono. Prima valeva solo
    /// da Salva, che chiude la finestra: chi abbassava la conversazione durante una
    /// chiamata non sentiva niente cambiare, e concludeva che il cursore non fosse
    /// collegato. La conversazione rilegge il volume a ogni pacchetto, quindi la voce
    /// dell'interlocutore cambia entro venti millisecondi.
    /// </para>
    /// <para>
    /// <b>Chiudendo senza salvare torna il volume salvato, sempre</b>: vedi
    /// <see cref="RestoreVolumePreview"/>. Una suoneria abbassata al minimo per prova e
    /// lasciata lì con Annulla resterebbe al minimo mentre il pannello, riaperto,
    /// mostrerebbe il valore di prima: è il genere di guasto che fa perdere chiamate
    /// senza lasciare traccia.
    /// </para>
    /// </remarks>
    private void OnVolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        // Durante la costruzione e il caricamento i cursori ricevono i volumi salvati,
        // che il motore ha gia'.
        if (!IsLoaded || _caricandoVolumi || sender is not Slider cursore) return;

        var route = ViaDelCursore(cursore);

        ApplicaVolume(route, VolumeDelCursore(cursore));
        _volumiProvati.Add(route);

        // La voce degli annunci si prova con il pulsante: una frase a ogni freccia si
        // sovrapporrebbe alla lettura del valore da parte dello screen reader.
        if (route == AudioRoute.Announcements) return;

        _viaDelSegnale = route;
        _segnaleDelVolume.Stop();
        _segnaleDelVolume.Start();
    }

    /// <summary>La via di cui un cursore regola il volume.</summary>
    private AudioRoute ViaDelCursore(Slider cursore)
        => cursore == ConversationVolume ? AudioRoute.Conversation
            : cursore == RingerVolume ? AudioRoute.Ringer
            : AudioRoute.Announcements;

    /// <summary>Porta un volume sul motore e, per gli annunci, sulla voce di BlindPhone.</summary>
    /// <remarks>
    /// La voce degli annunci esce dalla sintesi e non dal motore: il volume della via,
    /// da solo, non la raggiunge. Le stesse due righe dell'avvio e del salvataggio.
    /// </remarks>
    private void ApplicaVolume(AudioRoute route, float volume)
    {
        _audio.SetVolume(route, volume);

        if (route == AudioRoute.Announcements) _speech.InternalVoiceVolume = AudioRouteSettings.ToPercent(volume);
    }

    /// <summary>
    /// Fa sentire il nuovo livello con un segnale breve, mezzo secondo dopo l'ultima freccia.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Dopo e non a ogni freccia</b>: lo screen reader legge il valore a ogni
    /// pressione, e un segnale insieme a ogni lettura la coprirebbe. Chi tiene premuta la
    /// freccia sente un segnale solo, al livello dove si è fermato.
    /// </para>
    /// <para>
    /// Sul dispositivo scelto nell'elenco della via, anche se non ancora salvato, come i
    /// pulsanti di prova: chiudendo senza salvare torna quello salvato.
    /// </para>
    /// <para>
    /// <b>Mai con una chiamata in corso, in squillo o in attesa.</b> La voce
    /// dell'interlocutore fa già sentire il livello, e un segnale nell'orecchio la
    /// coprirebbe; sugli altoparlanti lo sentirebbe anche chi è in linea, attraverso il
    /// microfono.
    /// </para>
    /// </remarks>
    private void OnSegnaleDelVolumeTick(object? sender, EventArgs e)
    {
        _segnaleDelVolume.Stop();

        if (_viaDelSegnale is not { } route) return;
        _viaDelSegnale = null;

        if (_serviceProvider.GetService<CallSessionManager>()?.LiveCalls.Count > 0) return;

        try
        {
            ProvaDispositivo(route, SelectedTag(route == AudioRoute.Ringer ? RingerDevice : ConversationDevice));
            SuonaSegnaleDiProva(route);
        }
        catch (Exception ex)
        {
            // Il volume e' gia' applicato: un segnale che non parte non deve dire il
            // contrario. Lo dice il registro.
            _log.LogWarning(ex, "Segnale al nuovo volume della via {Route} non riprodotto", route);
        }
    }

    /// <summary>
    /// Rimette sul motore e sulla voce i volumi salvati, per le vie cambiate dal cursore.
    /// </summary>
    /// <remarks>
    /// Alla chiusura, comunque avvenga: Salva, Annulla, Esc o la crocetta. Dopo un
    /// salvataggio non cambia niente, perché i volumi salvati sono quelli dei cursori;
    /// dopo un Annulla toglie la prova.
    /// </remarks>
    private void RestoreVolumePreview()
    {
        _segnaleDelVolume.Stop();
        _viaDelSegnale = null;

        if (_volumiProvati.Count == 0) return;

        var salvate = _settingsService.Current;

        foreach (var route in _volumiProvati)
        {
            ApplicaVolume(route, route switch
            {
                AudioRoute.Conversation => salvate.Conversation.Volume,
                AudioRoute.Ringer => salvate.Ringer.Volume,
                _ => salvate.Announcements.Volume,
            });
        }

        _volumiProvati.Clear();
    }

    // -----------------------------------------------------------------------
    // Rivelazione delle password
    // -----------------------------------------------------------------------

    /// <summary>
    /// Alterna fra campo mascherato e campo in chiaro per la password SIP.
    /// </summary>
    /// <remarks>
    /// Non è una comodità: chi non vede non può controllare a schermo cosa ha
    /// digitato, e un errore di battitura in una password si manifesta come
    /// "il telefono non si registra", sintomo che non punta alla causa.
    /// </remarks>
    private void OnShowSipPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (ShowSipPassword.IsChecked == true)
        {
            SipPasswordPlain.Text = SipPassword.Password;
            SipPasswordPlain.Visibility = Visibility.Visible;
            SipPassword.Visibility = Visibility.Collapsed;
            SipPasswordPlain.Focus();
            _announcer.Announce(Announcement.CommandResponse("Password visibile", DateTimeOffset.Now));
        }
        else
        {
            SipPassword.Password = SipPasswordPlain.Text;
            SipPassword.Visibility = Visibility.Visible;
            SipPasswordPlain.Visibility = Visibility.Collapsed;
            SipPassword.Focus();
            _announcer.Announce(Announcement.CommandResponse("Password mascherata", DateTimeOffset.Now));
        }
    }

    private void OnShowPbxSecretChanged(object sender, RoutedEventArgs e)
    {
        if (ShowPbxSecret.IsChecked == true)
        {
            PbxClientSecretPlain.Text = PbxClientSecret.Password;
            PbxClientSecretPlain.Visibility = Visibility.Visible;
            PbxClientSecret.Visibility = Visibility.Collapsed;
            PbxClientSecretPlain.Focus();
            _announcer.Announce(Announcement.CommandResponse("Client Secret visibile", DateTimeOffset.Now));
        }
        else
        {
            PbxClientSecret.Password = PbxClientSecretPlain.Text;
            PbxClientSecret.Visibility = Visibility.Visible;
            PbxClientSecretPlain.Visibility = Visibility.Collapsed;
            PbxClientSecret.Focus();
            _announcer.Announce(Announcement.CommandResponse("Client Secret mascherato", DateTimeOffset.Now));
        }
    }

    // -----------------------------------------------------------------------
    // Ausiliari
    // -----------------------------------------------------------------------

    /// <summary>Scrive un esito nella regione dinamica e lo annuncia.</summary>
    private void Report(string message)
    {
        LiveRegion.Update(ResultText, message);
        _announcer.Announce(Announcement.CommandResponse(message, DateTimeOffset.Now));
    }

    private static string? SelectedTag(ComboBox combo)
        => (combo.SelectedItem as ComboBoxItem)?.Tag as string;

    private static string? SelectedName(ComboBox combo)
    {
        var item = combo.SelectedItem as ComboBoxItem;
        return item?.Tag is null ? null : item.Content?.ToString();
    }

    private static string? NullIfEmpty(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static int ParseInt(string? text, int fallback)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;

    private static TEnum ParseEnum<TEnum>(string? text, TEnum fallback) where TEnum : struct
        => Enum.TryParse<TEnum>(text, ignoreCase: true, out var value) ? value : fallback;

    // -----------------------------------------------------------------------
    // Tasti rapidi
    // -----------------------------------------------------------------------

    /// <summary>Righe della tabella dei comandi, una per comando assegnabile.</summary>
    /// <remarks>
    /// L'insieme delle righe non cambia mai: sono i comandi del catalogo, sempre
    /// tutti e sempre nello stesso ordine. Cambiano soltanto le due celle delle
    /// combinazioni, aggiornate sul posto. È una scelta di accessibilità: ricostruire
    /// la collezione a ogni modifica farebbe perdere il focus alla tabella, e
    /// l'operatore si ritroverebbe il cursore all'inizio dell'elenco dopo ogni
    /// assegnazione, cioè trenta righe più in alto di dove stava lavorando.
    /// </remarks>
    private readonly ObservableCollection<HotkeyRow> _hotkeyRows = [];

    /// <summary>Profilo in modifica: una bozza, finché non viene salvata.</summary>
    private HotkeyProfile _hotkeyWorking = HotkeyProfile.CreateDefault();

    /// <summary>Contenuto del profilo all'ultimo salvataggio, per contare le modifiche.</summary>
    private HotkeyProfile _hotkeySaved = HotkeyProfile.CreateDefault();

    /// <summary>Sospende la reazione al cambio di voce mentre l'elenco viene ricostruito.</summary>
    private bool _hotkeyComboLoading;

    private void LoadHotkeys()
    {
        foreach (var category in HotkeyCommandCatalog.Categories)
        {
            foreach (var info in HotkeyCommandCatalog.InCategory(category))
            {
                _hotkeyRows.Add(new HotkeyRow(info));
            }
        }

        FillHotkeyProfileCombo(_hotkeyStore.Active.Name);
        LoadHotkeyProfile(_hotkeyStore.Active.Name);

        if (_hotkeyStore.IgnoredBindings > 0)
        {
            // Va detto all'apertura del pannello: una scorciatoia sparita in silenzio
            // si manifesta come "quel tasto non fa piu' niente", sintomo che nessuno
            // riconduce a un file di configurazione letto a meta'.
            LiveRegion.Update(
                HotkeyProfileHint,
                $"Attenzione: {_hotkeyStore.IgnoredBindings} assegnazioni del file dei tasti non erano "
                + "interpretabili e sono state ignorate. Controlla i comandi senza combinazione.");
        }
    }

    private void FillHotkeyProfileCombo(string? selected)
    {
        _hotkeyComboLoading = true;

        HotkeyProfileCombo.Items.Clear();

        foreach (var name in _hotkeyStore.ProfileNames)
        {
            var active = string.Equals(name, _hotkeyStore.Active.Name, StringComparison.CurrentCultureIgnoreCase);

            HotkeyProfileCombo.Items.Add(new ComboBoxItem
            {
                // Quale profilo sia attivo va detto nell'elenco stesso: in un menu
                // letto a voce non c'e' modo di dedurlo guardando altrove.
                Content = active ? $"{name} (attivo)" : name,
                Tag = name,
            });
        }

        SelectByTag(HotkeyProfileCombo, selected);
        _hotkeyComboLoading = false;
    }

    private void LoadHotkeyProfile(string? name)
    {
        _hotkeyWorking = _hotkeyStore.Get(name) ?? HotkeyProfile.CreateDefault();
        _hotkeySaved = _hotkeyWorking.Clone();

        SyncHotkeyRows();
        UpdateHotkeyProfileHint();

        if (HotkeyGrid.Items.Count > 0 && HotkeyGrid.SelectedIndex < 0) HotkeyGrid.SelectedIndex = 0;
    }

    /// <summary>Riporta nelle righe le combinazioni del profilo in modifica.</summary>
    private void SyncHotkeyRows()
    {
        foreach (var row in _hotkeyRows)
        {
            row.Local = _hotkeyWorking.Get(row.Command, HotkeyScope.Local);
            row.Global = _hotkeyWorking.Get(row.Command, HotkeyScope.Global);
        }

        UpdateHotkeyProfileHint();
    }

    private void UpdateHotkeyProfileHint()
    {
        var changes = CountHotkeyChanges();
        var assigned = _hotkeyRows.Count(r => r.Local is not null || r.Global is not null);

        var state = changes == 0
            ? "nessuna modifica da salvare"
            : changes == 1 ? "una modifica da salvare" : $"{changes} modifiche da salvare";

        var activeNote = string.Equals(
            _hotkeyWorking.Name, _hotkeyStore.Active.Name, StringComparison.CurrentCultureIgnoreCase)
            ? "e' il profilo attivo"
            : $"non e' attivo: il profilo in uso e' {_hotkeyStore.Active.Name}";

        LiveRegion.Update(
            HotkeyProfileHint,
            $"Profilo {_hotkeyWorking.Name}: {activeNote}. Comandi con almeno una combinazione: "
            + $"{assigned} su {_hotkeyRows.Count}. Stato: {state}.");
    }

    /// <summary>
    /// Conta le assegnazioni che differiscono dall'ultimo salvataggio.
    /// </summary>
    /// <remarks>
    /// Si contano le differenze in entrambe le direzioni: una combinazione rimossa è
    /// una modifica esattamente come una aggiunta, e chi chiude il pannello deve
    /// sapere che sta per perderla.
    /// </remarks>
    private int CountHotkeyChanges()
    {
        var before = _hotkeySaved.Bindings.Select(Signature).ToHashSet(StringComparer.Ordinal);
        var after = _hotkeyWorking.Bindings.Select(Signature).ToHashSet(StringComparer.Ordinal);

        return before.Except(after).Count() + after.Except(before).Count();

        static string Signature(HotkeyBinding binding)
            => $"{binding.Command}|{binding.Scope}|{binding.Modifiers}|{binding.Key.ToUpperInvariant()}";
    }

    private bool HasHotkeyChanges() => CountHotkeyChanges() > 0;

    // ---------------------------- selezione ----------------------------

    private void OnHotkeyProfileSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_hotkeyComboLoading) return;

        var name = SelectedTag(HotkeyProfileCombo);
        if (name is null) return;
        if (string.Equals(name, _hotkeyWorking.Name, StringComparison.CurrentCultureIgnoreCase)) return;

        if (HasHotkeyChanges())
        {
            var answer = MessageBox.Show(
                this,
                $"Hai {CountHotkeyChanges()} modifiche non salvate sul profilo {_hotkeyWorking.Name}.\n\n"
                + $"Caricando il profilo {name} andranno perse.\n\nProcedere?",
                "Modifiche ai tasti non salvate",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (answer != MessageBoxResult.Yes)
            {
                FillHotkeyProfileCombo(_hotkeyWorking.Name);
                Report("Cambio di profilo annullato: resti sulle modifiche in corso");
                return;
            }
        }

        LoadHotkeyProfile(name);

        Report($"Profilo {name} caricato nell'elenco. Non e' ancora attivo: "
               + "premi Salva la configurazione dei tasti per applicarlo");
    }

    private void OnHotkeySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Nessun annuncio: la tabella e' un controllo standard e lo screen reader
        // legge gia' la cella su cui arriva il cursore. La descrizione resta a
        // schermo per chi la rilegge con il cursore virtuale.
        if (HotkeyGrid.SelectedItem is HotkeyRow row) HotkeyDescriptionText.Text = row.Description;
    }

    /// <summary>
    /// Ricava l'ambito dalla colonna su cui si trova il cursore.
    /// </summary>
    /// <remarks>
    /// È il meccanismo che permette due assegnazioni per riga senza raddoppiare le
    /// righe. Sulle colonne che non sono combinazioni si ricade sull'ambito locale,
    /// che è quello che si modifica quasi sempre.
    /// </remarks>
    private HotkeyScope CurrentHotkeyScope()
        => HotkeyGrid.CurrentCell.Column?.DisplayIndex == 2 ? HotkeyScope.Global : HotkeyScope.Local;

    private HotkeyRow? CurrentHotkeyRow()
        => HotkeyGrid.CurrentCell.Item as HotkeyRow ?? HotkeyGrid.SelectedItem as HotkeyRow;

    // ---------------------------- modifica ----------------------------

    private void OnHotkeyGridPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (CurrentHotkeyRow() is not { } row) return;

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            EditHotkey(row, CurrentHotkeyScope());
            return;
        }

        if (e.Key == Key.Delete)
        {
            e.Handled = true;
            ClearHotkey(row, CurrentHotkeyScope());
            return;
        }

        // Backspace come "torna indietro": riporta la cella al valore di partenza di
        // BlindPhone. E' un tasto che la tabella non usa, e non cambia nulla finche'
        // non si salva.
        if (e.Key == Key.Back)
        {
            e.Handled = true;
            ResetHotkeyToDefault(row, CurrentHotkeyScope());
        }
    }

    private void OnHotkeyGridDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (CurrentHotkeyRow() is { } row) EditHotkey(row, CurrentHotkeyScope());
    }

    private void OnHotkeyEditClick(object sender, RoutedEventArgs e)
    {
        if (CurrentHotkeyRow() is { } row) EditHotkey(row, CurrentHotkeyScope());
        else Report("Scegli prima un comando nell'elenco");
    }

    private void OnHotkeyClearClick(object sender, RoutedEventArgs e)
    {
        if (CurrentHotkeyRow() is { } row) ClearHotkey(row, CurrentHotkeyScope());
        else Report("Scegli prima un comando nell'elenco");
    }

    private void OnHotkeyResetOneClick(object sender, RoutedEventArgs e)
    {
        if (CurrentHotkeyRow() is { } row) ResetHotkeyToDefault(row, CurrentHotkeyScope());
        else Report("Scegli prima un comando nell'elenco");
    }

    /// <summary>
    /// Assegna una nuova combinazione a un comando, verificando i conflitti.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Il conflitto va risolto <b>prima</b> di salvare e va detto a parole. Per un
    /// operatore non vedente una combinazione assegnata due volte non si manifesta
    /// come un avviso ma come un comando che ne esegue un altro, e il collegamento
    /// con la configurazione fatta settimane prima non lo fa nessuno.
    /// </para>
    /// <para>
    /// Quando l'operatore conferma la sostituzione, la combinazione viene <b>tolta</b>
    /// al comando che la occupava, in qualunque ambito. Lasciarla a entrambi renderebbe
    /// non deterministico quale dei due parte, che su "Riaggancia" contro "Rispondi" è
    /// un guaio serio.
    /// </para>
    /// <para>
    /// La finestra di cattura riceve il registratore delle scorciatoie globali e le
    /// sospende finché resta aperta: altrimenti una combinazione che BlindPhone tiene
    /// già come globale non arriverebbe all'area di cattura, e premerla eseguirebbe il
    /// comando invece di farla rileggere.
    /// </para>
    /// </remarks>
    private void EditHotkey(HotkeyRow row, HotkeyScope scope)
    {
        var current = _hotkeyWorking.Get(row.Command, scope);

        var dialog = new HotkeyCaptureWindow(row.CommandLabel, scope, current, _announcer, _globalHotkeys)
        {
            Owner = this,
        };

        if (dialog.ShowDialog() != true || string.IsNullOrEmpty(dialog.CapturedKey))
        {
            Report($"{row.CommandLabel}: combinazione invariata");
            return;
        }

        var candidate = new HotkeyBinding(row.Command, dialog.CapturedKey, dialog.CapturedModifiers, scope);

        if (current is not null && current.ConflictKey == candidate.ConflictKey)
        {
            Report($"{row.CommandLabel}: {candidate.SpeechText} era gia' la combinazione assegnata");
            return;
        }

        if (!AssignHotkey(row, candidate)) return;

        Report($"{row.CommandLabel}: combinazione {ScopeLabel(scope)} {candidate.SpeechText}.{DialerAdvisory(candidate)} "
               + "Premi Salva la configurazione dei tasti per applicarla");
    }

    /// <summary>
    /// Verifica i conflitti di una combinazione e, se l'operatore la conferma, la mette
    /// nella bozza al posto delle assegnazioni che occupava.
    /// </summary>
    /// <returns><c>true</c> se la combinazione è entrata nella bozza.</returns>
    /// <remarks>
    /// La usano sia la riassegnazione sia il ritorno al predefinito di un comando: il
    /// predefinito può essere stato dato a un altro comando, o preso da un altro
    /// programma, e va controllato esattamente come una combinazione premuta.
    /// </remarks>
    private bool AssignHotkey(HotkeyRow row, HotkeyBinding candidate)
    {
        var conflict = _hotkeyConflicts.Check(
            candidate, _hotkeyWorking, HotkeyCommandCatalog.Labels, IsTakenElsewhere);

        if (!conflict.IsClear)
        {
            if (!conflict.CanOverride)
            {
                Report(conflict.Message);
                return false;
            }

            var answer = MessageBox.Show(
                this,
                conflict.Message,
                "Conflitto di combinazione",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (answer != MessageBoxResult.Yes)
            {
                Report($"{row.CommandLabel}: assegnazione annullata, la combinazione resta com'era");
                return false;
            }

            foreach (var other in _hotkeyWorking.FindCollisions(candidate))
            {
                _hotkeyWorking.Remove(other.Command, other.Scope);
            }
        }

        _hotkeyWorking.Set(candidate);
        SyncHotkeyRows();
        return true;
    }

    /// <summary>
    /// Prova presso Windows se una combinazione globale è tenuta da un altro programma.
    /// </summary>
    /// <remarks>
    /// Il codice del tasto si calcola come lo calcola la finestra principale quando
    /// registra: se le due strade divergessero, la prova direbbe «libera» per una
    /// combinazione che poi non si registra.
    /// </remarks>
    private bool IsTakenElsewhere(HotkeyBinding binding)
        => _globalHotkeys.IsTakenElsewhere(binding, TastiVirtuali.Codice(binding));

    private static string ScopeLabel(HotkeyScope scope) => scope == HotkeyScope.Global ? "globale" : "locale";

    /// <summary>
    /// Avviso per un tasto singolo che il campo di composizione userebbe per comporre.
    /// </summary>
    /// <remarks>
    /// L'avviso non blocca ed è deliberato: un tasto singolo può essere la scelta
    /// giusta per chi non usa mai il dialer. Ma scoprirlo da soli richiederebbe di
    /// collegare "il comando a volte non parte" alla posizione del cursore, cosa che
    /// nessuno fa.
    /// </remarks>
    private static string DialerAdvisory(HotkeyBinding candidate)
        => candidate.Scope == HotkeyScope.Local
           && candidate.Modifiers == HotkeyModifiers.None
           && HotkeyKeyNames.IsSwallowedByDialer(candidate.Key)
            ? " Attenzione: senza modificatori questo tasto compone il numero, quindi il comando "
              + "non parte mentre il cursore e' nel campo di composizione."
            : string.Empty;

    /// <summary>
    /// Riporta al valore predefinito di BlindPhone la sola combinazione della colonna
    /// su cui si trova il cursore.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Il ripristino di tutto il profilo c'era già, ma è il gesto sbagliato per chi ha
    /// spostato un tasto e vuole rimetterlo dov'era: per tornare indietro su una cella
    /// perdeva tutte le altre personalizzazioni.
    /// </para>
    /// <para>
    /// Il predefinito passa dagli stessi controlli di una combinazione premuta. Nel
    /// frattempo può essere diventato di un altro comando, o di un altro programma: in
    /// quel caso si dice, e si decide come per ogni conflitto.
    /// </para>
    /// <para>
    /// Se il predefinito non prevede una combinazione in quell'ambito, tornare al
    /// predefinito significa togliere quella che c'è: è quello che chiede chi lo usa,
    /// e lo si dice con le parole giuste invece di rispondere che non c'è nulla da fare.
    /// </para>
    /// </remarks>
    private void ResetHotkeyToDefault(HotkeyRow row, HotkeyScope scope)
    {
        var current = _hotkeyWorking.Get(row.Command, scope);
        var standard = HotkeyProfile.DefaultFor(row.Command, scope);

        if (standard is null)
        {
            if (current is null)
            {
                Report($"{row.CommandLabel}: non ha una combinazione {ScopeLabel(scope)} predefinita, "
                       + "e non ne ha nemmeno adesso");
                return;
            }

            _hotkeyWorking.Remove(row.Command, scope);
            SyncHotkeyRows();

            Report($"{row.CommandLabel}: il predefinito non prevede una combinazione {ScopeLabel(scope)}, "
                   + "quindi e' stata tolta. Premi Salva la configurazione dei tasti per applicare");
            return;
        }

        if (current is not null && current.ConflictKey == standard.ConflictKey)
        {
            Report($"{row.CommandLabel}: {standard.SpeechText} e' gia' la combinazione "
                   + $"{ScopeLabel(scope)} predefinita");
            return;
        }

        if (!AssignHotkey(row, standard)) return;

        Report($"{row.CommandLabel}: combinazione {ScopeLabel(scope)} riportata al predefinito, "
               + $"{standard.SpeechText}.{DialerAdvisory(standard)} "
               + "Premi Salva la configurazione dei tasti per applicarla");
    }

    private void ClearHotkey(HotkeyRow row, HotkeyScope scope)
    {
        var scopeLabel = scope == HotkeyScope.Global ? "globale" : "locale";

        if (_hotkeyWorking.Get(row.Command, scope) is null)
        {
            Report($"{row.CommandLabel}: non c'era nessuna combinazione {scopeLabel} da togliere");
            return;
        }

        _hotkeyWorking.Remove(row.Command, scope);
        SyncHotkeyRows();

        Report($"{row.CommandLabel}: combinazione {scopeLabel} rimossa. "
               + "Il comando resta disponibile ma senza tasto assegnato");
    }

    private void OnHotkeyResetClick(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(
            this,
            "Tutte le combinazioni tornano ai valori predefiniti di BlindPhone.\n\n"
            + "Le modifiche non salvate vanno perse. I profili gia' salvati non vengono toccati.\n\n"
            + "Procedere?",
            "Ripristina i tasti predefiniti",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (answer != MessageBoxResult.Yes)
        {
            Report("Ripristino annullato");
            return;
        }

        _hotkeyWorking.ReplaceAll(HotkeyProfile.CreateDefault().Bindings);
        SyncHotkeyRows();

        // Le globali predefinite si provano subito presso Windows, come quelle
        // assegnate una per una: su una postazione dove un altro programma ne tiene
        // qualcuna, e' meglio saperlo adesso che sentirselo dire al salvataggio. Restano
        // comunque nella bozza, perche' e' il predefinito che l'operatore ha chiesto; la
        // sospensione unica evita di disdire e registrare tutto a ogni prova.
        List<string> taken;
        using (_globalHotkeys.Suspend())
        {
            taken = [.. _hotkeyWorking.Bindings
                .Where(b => b.Scope == HotkeyScope.Global && IsTakenElsewhere(b))
                .Select(b => b.SpeechText)];
        }

        var warning = taken.Count switch
        {
            0 => string.Empty,
            1 => $" Attenzione: la combinazione globale predefinita {taken[0]} e' tenuta da un altro "
                 + "programma e non funzionera'.",
            _ => $" Attenzione: {taken.Count} combinazioni globali predefinite sono tenute da altri programmi "
                 + $"e non funzioneranno: {string.Join(", ", taken)}.",
        };

        Report("Combinazioni riportate ai valori predefiniti." + warning
               + " Premi Salva la configurazione dei tasti per applicarle");
    }

    // ---------------------------- salvataggio ----------------------------

    /// <summary>
    /// Apre la scelta di come salvare la configurazione dei tasti.
    /// </summary>
    /// <remarks>
    /// Quattro destinazioni dietro un solo pulsante: aggiornare il profilo in uso,
    /// crearne uno nuovo, produrre un file per un'altra postazione, produrre la scheda
    /// da leggere o stampare in braille. Sono quattro esigenze diverse dello stesso
    /// momento — "ho finito di configurare" — e tenerle in un unico punto evita di
    /// costringere l'operatore a percorrere quattro pulsanti per capire quali sono.
    /// </remarks>
    private void OnHotkeySaveClick(object sender, RoutedEventArgs e)
    {
        var isBuiltIn = HotkeyProfile.IsBuiltIn(_hotkeyWorking.Name);

        var proposed = _hotkeyStore.ProposeName(
            isBuiltIn ? $"{_hotkeyWorking.Name} personalizzato" : _hotkeyWorking.Name);

        var dialog = new HotkeySaveWindow(
            _hotkeyWorking.Name, isBuiltIn, proposed, CountHotkeyChanges(), _announcer)
        {
            Owner = this,
        };

        if (dialog.ShowDialog() != true)
        {
            Report("Salvataggio dei tasti annullato: nulla e' cambiato");
            return;
        }

        switch (dialog.Kind)
        {
            case HotkeySaveKind.UpdateCurrent:
                ApplyHotkeyProfile(_hotkeyWorking.Name);
                break;

            case HotkeySaveKind.SaveAsNew:
                ApplyHotkeyProfile(_hotkeyStore.ProposeName(dialog.NewProfileName));
                break;

            case HotkeySaveKind.ExportProfile:
                ExportHotkeyProfile();
                break;

            case HotkeySaveKind.ExportCard:
                ExportHotkeyCard();
                break;
        }
    }

    /// <summary>
    /// Registra il profilo in modifica e lo rende attivo.
    /// </summary>
    /// <remarks>
    /// Le combinazioni diventano operative subito, senza riavviare: quelle locali
    /// perché il profilo attivo è un'istanza condivisa, quelle globali perché la
    /// finestra principale le registra di nuovo presso Windows quando il deposito
    /// segnala il cambiamento. È il comportamento che serve: una scorciatoia si
    /// verifica provandola, e chiedere un riavvio dopo ogni tentativo renderebbe la
    /// configurazione impraticabile.
    /// </remarks>
    /// <param name="name">Nome con cui registrare il profilo.</param>
    /// <param name="report">
    /// Se annunciare l'esito. Va disattivato quando il salvataggio avviene dentro
    /// quello generale delle impostazioni, dove l'esito viene detto una volta sola
    /// per tutto: due annunci ravvicinati si accavallano e il secondo copre il primo.
    /// </param>
    /// <returns><c>true</c> se il profilo è stato scritto su disco.</returns>
    private bool ApplyHotkeyProfile(string name, bool report = true)
    {
        var toSave = _hotkeyWorking.Clone(name);
        var saved = _hotkeyStore.SaveAndActivate(toSave);

        _hotkeyWorking = toSave;
        _hotkeySaved = toSave.Clone();

        // Il nome del profilo attivo lo registra il deposito dentro hotkeys.json, ed
        // e' l'unico posto in cui vive: vedi il commento in AppSettings.

        FillHotkeyProfileCombo(name);
        SyncHotkeyRows();

        if (report)
        {
            Report(saved
                ? $"Profilo {name} salvato e attivo: le combinazioni funzionano da subito"
                : $"Profilo {name} attivato, ma la scrittura su disco non e' riuscita: "
                  + "alla chiusura di BlindPhone andrebbe perso. Verifica i permessi sulla cartella dati");
        }

        return saved;
    }

    /// <summary>
    /// Salva le modifiche ai tasti insieme al salvataggio generale.
    /// </summary>
    /// <returns>Frase da aggiungere all'esito, oppure stringa vuota se non c'era nulla da salvare.</returns>
    /// <remarks>
    /// La scheda dei tasti ha un pulsante proprio, ma chi preme Salva si aspetta che
    /// salvi tutto quello che ha toccato. Perdere in silenzio venti minuti di
    /// riassegnazioni perché si è usato il pulsante "sbagliato" è il tipo di
    /// comportamento che fa perdere fiducia in un pannello di configurazione.
    /// Un profilo predefinito non si sovrascrive: le modifiche finiscono in una copia
    /// con un nome libero, e il nome viene detto.
    /// </remarks>
    private string SaveHotkeysIfChanged()
    {
        if (!HasHotkeyChanges()) return string.Empty;

        var isBuiltIn = HotkeyProfile.IsBuiltIn(_hotkeyWorking.Name);

        var name = isBuiltIn
            ? _hotkeyStore.ProposeName($"{_hotkeyWorking.Name} personalizzato")
            : _hotkeyWorking.Name;

        var saved = ApplyHotkeyProfile(name, report: false);

        if (!saved) return $" Attenzione: i tasti rapidi del profilo {name} sono attivi ma non salvati su disco.";

        return isBuiltIn
            ? $" Tasti rapidi salvati nel nuovo profilo {name}, gia' attivo."
            : $" Tasti rapidi del profilo {name} salvati e gia' attivi.";
    }

    private void ExportHotkeyProfile()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Esporta il profilo dei tasti rapidi",
            Filter = "Profilo BlindPhone (*.json)|*.json|Tutti i file|*.*",
            FileName = $"BlindPhone-tasti-{Sanitize(_hotkeyWorking.Name)}.json",
            AddExtension = true,
            DefaultExt = ".json",
        };

        if (dialog.ShowDialog(this) != true)
        {
            Report("Esportazione annullata");
            return;
        }

        Report(_hotkeyStore.ExportProfile(_hotkeyWorking, dialog.FileName)
            ? $"Profilo esportato in {Path.GetFileName(dialog.FileName)}. "
              + "Sull'altra postazione usa il pulsante Importa di questa stessa scheda"
            : "Esportazione non riuscita. Verifica i permessi sulla cartella scelta");
    }

    private void ExportHotkeyCard()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Esporta la scheda dei tasti rapidi",
            Filter = "Testo semplice (*.txt)|*.txt|Tutti i file|*.*",
            FileName = $"BlindPhone-scheda-tasti-{Sanitize(_hotkeyWorking.Name)}.txt",
            AddExtension = true,
            DefaultExt = ".txt",
        };

        if (dialog.ShowDialog(this) != true)
        {
            Report("Esportazione annullata");
            return;
        }

        Report(_hotkeyStore.ExportCard(_hotkeyWorking, dialog.FileName, DateTimeOffset.Now)
            ? $"Scheda dei tasti scritta in {Path.GetFileName(dialog.FileName)}. "
              + "E' testo semplice: si legge con lo screen reader e si manda a una stampante braille"
            : "Scrittura della scheda non riuscita. Verifica i permessi sulla cartella scelta");
    }

    private void OnHotkeyImportClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Importa un profilo di tasti rapidi",
            Filter = "Profilo BlindPhone (*.json)|*.json|Tutti i file|*.*",
            CheckFileExists = true,
        };

        if (dialog.ShowDialog(this) != true) return;

        var imported = _hotkeyStore.Import(dialog.FileName);

        if (imported is null)
        {
            Report("Il file non contiene un profilo di tasti rapidi leggibile");
            return;
        }

        FillHotkeyProfileCombo(imported.Name);
        LoadHotkeyProfile(imported.Name);

        // Non viene attivato da solo: un profilo che arriva da un'altra postazione
        // va guardato prima di ritrovarselo sotto le dita durante un turno.
        Report($"Profilo {imported.Name} importato e caricato nell'elenco. "
               + "Controllalo, poi premi Salva la configurazione dei tasti per attivarlo");
    }

    private void OnHotkeyDeleteProfileClick(object sender, RoutedEventArgs e)
    {
        var name = SelectedTag(HotkeyProfileCombo);

        if (name is null)
        {
            Report("Scegli prima un profilo");
            return;
        }

        if (HotkeyProfile.IsBuiltIn(name))
        {
            Report($"Il profilo {name} e' fornito con BlindPhone e non si puo' eliminare. "
                   + "Puoi modificarlo e salvarne una copia con un nome tuo");
            return;
        }

        var answer = MessageBox.Show(
            this,
            $"Stai per eliminare il profilo di tasti rapidi {name}.\n\n"
            + "L'operazione non si puo' annullare.\n\nProcedere?",
            "Elimina il profilo",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (answer != MessageBoxResult.Yes)
        {
            Report("Eliminazione annullata");
            return;
        }

        if (_hotkeyStore.Delete(name) is { } error)
        {
            Report(error);
            return;
        }

        FillHotkeyProfileCombo(_hotkeyStore.Active.Name);
        LoadHotkeyProfile(_hotkeyStore.Active.Name);

        Report($"Profilo {name} eliminato. Ora e' in uso il profilo {_hotkeyStore.Active.Name}");
    }

    /// <summary>Ripulisce un nome di profilo per usarlo come nome di file.</summary>
    private static string Sanitize(string name)
    {
        var cleaned = new string([.. name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c)]);
        return string.IsNullOrWhiteSpace(cleaned) ? "profilo" : cleaned.Trim();
    }

    // -----------------------------------------------------------------------
    // Rubrica: importazione da CSV
    // -----------------------------------------------------------------------

    /// <summary>L'operatore ha deciso lui se il file abbia la riga dei titoli.</summary>
    private bool _csvHeaderModeChosen;

    /// <summary>Evita che l'allineamento della spunta si scambi per una scelta.</summary>
    private bool _settingHeaderMode;

    /// <summary>Elenco delle caselle di abbinamento, per iterarle senza ripetersi.</summary>
    private IEnumerable<(ComboBox Combo, string Label)> MappingCombos =>
    [
        (MapNumber, "Numero"),
        (MapSecondNumber, "Secondo numero"),
        (MapRelatedTo, "Relativo"),
        (MapCategory, "Descrizione"),
        (MapFirstName, "Nome"),
        (MapLastName, "Cognome"),
        (MapDepartment, "Reparto"),
        (MapBuilding, "Padiglione"),
        (MapFloor, "Piano"),
        (MapNotes, "Note"),
    ];

    /// <summary>
    /// Colonne che la sorgente dichiara di sé e che la procedura guidata non chiede.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Arrivano dal profilo riconosciuto o dalle impostazioni già salvate, e vanno
    /// conservate qui perché <see cref="BuildMappingFromUi"/> compone la mappatura
    /// dalle sole caselle a schermo: senza questo, ogni passaggio dalla procedura
    /// guidata cancellerebbe l'identificativo stabile delle voci, e al
    /// riallineamento successivo l'intera rubrica si presenterebbe come nuova —
    /// preferiti e numeri rapidi compresi.
    /// </para>
    /// </remarks>
    private CsvColumnMapping _structuralMapping = new();

    /// <summary>Profilo riconosciuto nell'ultima analisi, se ce n'è uno.</summary>
    private ContactSourceProfile? _recognizedProfile;

    /// <summary>Tabelle trovate nel backup, quando il file è un backup.</summary>
    private IReadOnlyList<SqlTableInfo> _backupTables = [];

    /// <summary>Impedisce che il riempimento dell'elenco scateni una rianalisi.</summary>
    private bool _fillingBackupTables;

    /// <summary>Il file scelto è un backup di banca dati e non un CSV.</summary>
    private bool IsBackupSelected => _backupTables.Count > 0;

    private async void OnBrowseCsvClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Scegli il file della rubrica",
            Filter =
                $"Tutti i formati supportati|*.csv;*.txt;*{EncryptedContactFile.Extension};*.sql;*.db;*.sqlite;*.sqlite3;*.bak;*.bkp;*.dump;*.dmp;*.backup"
                + "|File CSV (*.csv;*.txt)|*.csv;*.txt"
                + $"|Rubrica cifrata di BlindPhone (*{EncryptedContactFile.Extension})|*{EncryptedContactFile.Extension}"
                + "|Backup di banca dati (*.sql;*.db;*.sqlite;*.bak;*.bkp)|*.sql;*.db;*.sqlite;*.sqlite3;*.bak;*.bkp;*.dump;*.dmp;*.backup"
                + "|Tutti i file (*.*)|*.*",
            CheckFileExists = true,
        };

        if (dialog.ShowDialog(this) != true) return;

        CsvPath.Text = dialog.FileName;

        // Un file nuovo merita un rilevamento nuovo: la scelta fatta sul precedente
        // non ha motivo di valere anche per questo.
        _csvHeaderModeChosen = false;

        // L'analisi parte da sola dopo la scelta del file: chiedere una seconda
        // azione esplicita costringerebbe a cercare un altro pulsante senza che
        // nulla sia cambiato nel frattempo.
        await AnalyzeCsvAsync().ConfigureAwait(true);
    }

    /// <summary>Percorso dell'ultima analisi, per non ripeterla su un percorso che non è cambiato.</summary>
    private string? _analyzedPath;

    /// <summary>Il percorso a schermo non è quello dell'ultima analisi.</summary>
    private bool IsCsvPathPending
        => !string.IsNullOrWhiteSpace(CsvPath.Text)
           && !string.Equals(CsvPath.Text.Trim(), _analyzedPath, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Invio sul percorso analizza il file, invece di salvare e chiudere le impostazioni.
    /// </summary>
    /// <remarks>
    /// Analizza anche se il percorso non è cambiato: è il modo di rileggere un file
    /// corretto nel frattempo, che prima chiedeva il pulsante «Analizza il file».
    /// </remarks>
    private async void OnCsvPathPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;

        e.Handled = true;
        await AnalyzeTypedPathAsync().ConfigureAwait(true);
    }

    /// <summary>Uscendo dalla casella con un percorso nuovo, il file si analizza da solo.</summary>
    private async void OnCsvPathLostFocus(object sender, RoutedEventArgs e)
    {
        if (!IsCsvPathPending) return;

        await AnalyzeTypedPathAsync().ConfigureAwait(true);
    }

    private async Task AnalyzeTypedPathAsync()
    {
        // Stessa regola di Sfoglia: un file nuovo merita un rilevamento nuovo.
        if (IsCsvPathPending) _csvHeaderModeChosen = false;

        await AnalyzeCsvAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Mostra i passi che servono alla provenienza scelta e a quella preparata, e li
    /// numera di seguito.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il file solo per la rubrica da file.</b> Con server, directory o Outlook i
    /// contatti arrivano dal pannello della provenienza, e un percorso da compilare in
    /// mezzo mandava a cercare un file che in quella modalità non serve.
    /// </para>
    /// <para>
    /// L'abbinamento compare solo quando ci sono colonne da abbinare: dopo l'analisi
    /// di un file o di un backup, o dopo essersi collegati al server. Directory e
    /// Outlook i campi li hanno già per nome, e prima di aver scelto qualcosa le nove
    /// caselle erano vuote: in entrambi i casi erano tabulazioni spese per niente.
    /// </para>
    /// <para>
    /// <b>I numeri si ricontano ogni volta</b>: la sequenza resta 1, 2, 3 per chi la
    /// ascolta, perché il conteggio dei passi è l'unico modo che ha per sapere a che
    /// punto è, e un passo che manca sembrerebbe un passo saltato.
    /// </para>
    /// </remarks>
    private void AggiornaPassi()
    {
        // Durante InitializeComponent gli elementi non ci sono ancora; questo e'
        // l'ultimo dei passi nella scheda, quindi se c'e' lui ci sono tutti. La casella
        // della rubrica personale gli sta subito sotto.
        if (ReplaceExisting is null || AddToPersonalBook is null) return;

        var conFile = SelectedContactsMode() == ContactsMode.LocalFile;
        var conColonne = CurrentImport is ImportKind.Csv or ImportKind.Backup or ImportKind.SqlServer
                         && MapNumber.Items.Count > 0;

        FileStep.Visibility = conFile ? Visibility.Visible : Visibility.Collapsed;

        // La rubrica personale si riempie solo da un file: CSV o rubrica cifrata. Da un
        // server o da una directory arriva la rubrica dell'ente, che si riallinea.
        AddToPersonalBook.Visibility = conFile && CurrentImport is ImportKind.Csv or ImportKind.Encrypted
            ? Visibility.Visible
            : Visibility.Collapsed;
        ReplaceExisting.IsEnabled = !ImportsIntoPersonalBook;
        MappingStep.Visibility = conColonne ? Visibility.Visible : Visibility.Collapsed;
        CsvNoHeader.Visibility = conColonne && CurrentImport == ImportKind.Csv
            ? Visibility.Visible
            : Visibility.Collapsed;

        var passo = 1;
        if (conFile) StepFileHeading.Text = $"{passo++}. File da importare";
        if (conColonne) StepMappingHeading.Text = $"{passo++}. Abbinamento delle colonne";
        StepPreviewHeading.Text = $"{passo++}. Anteprima";
        StepImportHeading.Text = $"{passo}. Importazione";

        // "Dallo stesso file" e' la frase giusta solo quando si importa un file.
        var stessa = conFile ? "dallo stesso file" : "dalla stessa provenienza";
        ReplaceExisting.Content = $"Sostituisci i contatti importati in precedenza {stessa}";
        System.Windows.Automation.AutomationProperties.SetName(
            ReplaceExisting, $"Sostituisci i contatti gia' importati {stessa} invece di duplicarli");

        AggiornaColleghiDaImportare();
    }

    /// <summary>Se il file analizzato ha le colonne di un'esportazione di BlindPhone.</summary>
    /// <remarks>
    /// Con queste colonne l'abbinamento a schermo si completa con quelle che lo schermo
    /// non mostra: vedi <see cref="ContactCsvExport.CompleteMapping"/>.
    /// </remarks>
    private bool _isBlindPhoneExport;

    /// <summary>Se l'importazione va nella rubrica personale.</summary>
    private bool ImportsIntoPersonalBook
        => AddToPersonalBook.Visibility == Visibility.Visible && AddToPersonalBook.IsChecked == true;

    private void OnAddToPersonalBookChanged(object sender, RoutedEventArgs e)
    {
        // Durante InitializeComponent la casella arriva prima di quella accanto.
        if (ReplaceExisting is null) return;

        ReplaceExisting.IsEnabled = !ImportsIntoPersonalBook;

        // Spuntata a mano, si dice quali colonne diventeranno campi: l'analisi lo
        // aveva detto per la rubrica dell'ente, dove non ne diventa nessuna.
        if (!_allineandoLaRubricaPersonale && ImportsIntoPersonalBook && ConAvvisoDeiCampi() is { Length: > 0 } avviso)
        {
            Report("Le voci entreranno come contatti personali" + avviso);
        }
    }

    /// <summary>
    /// Spunta o toglie la casella della rubrica personale secondo il file appena aperto,
    /// e restituisce che cosa aggiungere a quello che si dice.
    /// </summary>
    /// <param name="salvataggioPersonale">Se il file è un salvataggio della rubrica personale.</param>
    /// <remarks>
    /// Va in tutte e due le direzioni: un file dell'ente analizzato dopo un salvataggio
    /// personale non deve finire nella rubrica personale per una spunta rimasta.
    /// </remarks>
    private string AllineaLaRubricaPersonale(bool salvataggioPersonale)
    {
        _allineandoLaRubricaPersonale = true;
        try { AddToPersonalBook.IsChecked = salvataggioPersonale; }
        finally { _allineandoLaRubricaPersonale = false; }

        return salvataggioPersonale
            ? ". E' un salvataggio della rubrica personale: le voci entreranno come contatti personali"
            : string.Empty;
    }

    /// <summary>
    /// Toglie colonne e anteprima di una provenienza che non è più quella scelta.
    /// </summary>
    private void SvuotaAbbinamento()
    {
        _isBlindPhoneExport = false;

        _fillingMapping = true;
        try { foreach (var (combo, _) in MappingCombos) combo.Items.Clear(); }
        finally { _fillingMapping = false; }

        // Un'anteprima chiesta poco prima non deve riapparire dopo lo svuotamento.
        _mappingPreviewTimer.Stop();
        _previewTurn++;

        PreviewText.Text = string.Empty;
        _analyzedPath = null;
        ForgetEncryptedContacts();

        AggiornaPassi();
    }

    /// <summary>
    /// Legge le intestazioni del file, propone l'abbinamento e mostra l'anteprima.
    /// </summary>
    private async Task AnalyzeCsvAsync()
    {
        var path = CsvPath.Text.Trim();

        // Anche quando il file non c'e': uscire di nuovo dalla casella senza averla
        // toccata non deve ripetere lo stesso avviso.
        _analyzedPath = path;

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            Report("File non trovato. Verifica il percorso");
            return;
        }

        // UN BACKUP E UN CSV SI DISTINGUONO PRIMA DI LEGGERLI COME TABELLA.
        //
        // Il riconoscimento binario ha la precedenza sull'estensione, perche' un
        // mysqldump rinominato .bak e' comunissimo negli uffici. Fra i file di testo
        // decide invece l'estensione: un CSV e un dump SQL sono entrambi testo, e
        // stabilire quale sia scandendo il contenuto costringerebbe ad attraversare
        // per intero ogni CSV solo per non trovarci istruzioni SQL.
        // LA RUBRICA CIFRATA SI RICONOSCE PER PRIMA, DALLA FIRMA E NON DAL NOME.
        //
        // Un file rinominato si apre lo stesso, e un CSV qualunque chiamato
        // .bprubrica non chiede una password che non ha.
        if (EncryptedContactFile.HasSignature(path))
        {
            await OpenEncryptedContactsAsync(path).ConfigureAwait(true);
            return;
        }

        if (LooksLikeBackup(path))
        {
            CurrentImport = ImportKind.Backup;
            await AnalyzeBackupAsync(path).ConfigureAwait(true);
            return;
        }

        CurrentImport = ImportKind.Csv;
        _isBlindPhoneExport = false;

        try
        {
            ShowBackupTables([]);

            // La spunta ha la precedenza sull'euristica solo dopo che l'operatore
            // l'ha toccata: alla prima analisi decide il rilevamento, e la spunta si
            // allinea a quello che ha deciso.
            var layout = CsvContactSource.Inspect(path, _csvHeaderModeChosen ? CsvNoHeader.IsChecked != true : null);

            if (layout.Columns.Count == 0)
            {
                Report("Il file e' vuoto: non c'e' nessuna colonna da abbinare");
                return;
            }

            if (!_csvHeaderModeChosen)
            {
                _settingHeaderMode = true;
                try { CsvNoHeader.IsChecked = layout.LooksHeaderless; }
                finally { _settingHeaderMode = false; }
            }

            FillMappingCombos(layout.Columns, layout.Labels);
            _csvColumns = layout.Columns;

            // Senza titoli non c'e' niente da riconoscere: i nomi delle colonne sono
            // posizioni, e l'abbinamento lo fa l'operatore.
            var senzaTitoli = CsvNoHeader.IsChecked == true;

            if (senzaTitoli)
            {
                _recognizedProfile = null;
                _structuralMapping = new CsvColumnMapping();
            }
            else
            {
                ApplyMappingFor(layout.Columns);
            }

            _isBlindPhoneExport = !senzaTitoli && ContactCsvExport.IsExportLayout(layout.Columns);

            var personale = AllineaLaRubricaPersonale(
                _isBlindPhoneExport && ContactCsvExport.IsPersonalBookExport(() => File.OpenRead(path)));

            var source = BuildCsvSource(path);
            LiveRegion.Update(
                CsvFormatText,
                $"Formato: delimitatore {source.DelimiterDescription}, codifica {source.EncodingName}, "
                + $"{layout.Columns.Count} colonne"
                + (senzaTitoli ? ", senza riga dei titoli" : string.Empty));

            await RefreshPreviewAsync((righe, token) => source.PreviewAsync(righe, token)).ConfigureAwait(true);

            // Si dice quante colonne sono state riconosciute: e' l'informazione che
            // permette di capire, senza guardare, se il riconoscimento automatico ha
            // funzionato o se c'e' da rimettere le mani sugli abbinamenti.
            var recognized = MappingCombos.Count(m => SelectedTag(m.Combo) is not null);

            Report(senzaTitoli
                ? $"File analizzato: {layout.Columns.Count} colonne, senza riga dei titoli. "
                  + "Abbina le colonne per posizione: ognuna porta un esempio preso dalla prima riga"
                : $"File analizzato: {layout.Columns.Count} colonne, {recognized} abbinate automaticamente"
                  + $"{ShortCodeColumnNotice()}{personale}{ConAvvisoDeiCampi()}. Controlla l'anteprima prima di importare");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Analisi del file CSV non riuscita");
            Report(ContactFileErrors.Describe(ex));
        }
    }

    // -----------------------------------------------------------------------
    // Rubrica collegata a Microsoft SQL Server
    // -----------------------------------------------------------------------

    /// <summary>
    /// Da dove la procedura guidata sta leggendo in questo momento.
    /// </summary>
    /// <remarks>
    /// La procedura e' una sola per tutte e tre le provenienze: cambia solo chi
    /// fornisce le righe. Tenere il tipo qui, invece di dedurlo ogni volta dallo stato
    /// dei controlli, evita che due percorsi si contraddicano su cosa stia importando.
    /// </remarks>
    private enum ImportKind
    {
        Csv,
        Backup,
        SqlServer,
        Ldap,
        Outlook,

        /// <summary>
        /// Rubrica cifrata di BlindPhone: un CSV di formato noto, quindi senza
        /// abbinamento delle colonne, che si apre con la password.
        /// </summary>
        Encrypted,
    }

    private ImportKind _importKind = ImportKind.Csv;

    /// <summary>
    /// Da dove si sta importando; cambiarlo rifà i passi a schermo.
    /// </summary>
    /// <remarks>
    /// I passi dipendono dalla provenienza — l'abbinamento c'è per file, backup e
    /// server, non per directory e Outlook — e legarli all'assegnazione evita di
    /// doverlo ricordare in ognuno dei punti che la cambiano.
    /// </remarks>
    private ImportKind CurrentImport
    {
        get => _importKind;
        set
        {
            _importKind = value;

            // Lasciando la rubrica cifrata il suo contenuto in chiaro non serve piu'.
            if (value != ImportKind.Encrypted) ForgetEncryptedContacts();

            AggiornaPassi();
        }
    }

    /// <summary>
    /// Servizio di riallineamento, preso dal contenitore.
    /// </summary>
    /// <remarks>
    /// Si risolve qui invece di aggiungerlo al costruttore: serve solo a chi apre la
    /// scheda della rubrica, e la finestra delle impostazioni ha gia' otto dipendenze.
    /// </remarks>
    private ContactsSyncService _contactsSync
        => _serviceProvider.GetRequiredService<ContactsSyncService>();

    /// <summary>Riporta a schermo il collegamento salvato.</summary>
    /// <param name="settings">Impostazioni della rubrica.</param>
    private void CaricaRubricaCollegata(ContactsSettings settings)
    {
        // Il valore di ogni voce e' il nome della modalita': una modalita' che questa
        // versione non conosce ricade sui file, che e' la scelta che non tocca niente.
        SelectByTag(ContactsSourceMode, Enum.IsDefined(settings.Mode) ? settings.Mode.ToString() : nameof(ContactsMode.LocalFile));
        CaricaDirectory(settings.Ldap);
        CaricaOutlook(settings.Outlook);
        CaricaCampiPersonali(settings);
        MostraPannelloProvenienza(settings.Mode);

        var server = settings.SqlServer;

        SqlServerHost.Text = server.Server;
        SqlServerDatabase.Text = server.Database;
        SelectByTag(SqlServerAuth, server.UseWindowsAuthentication ? "Windows" : "SqlLogin");
        SqlServerUser.Text = server.Username ?? string.Empty;
        SqlServerPassword.Password = _settingsService.Secrets.GetForHost(
            server.PasswordSecretKey,
            server.Server,
            "la password del server della rubrica");
        SqlServerTrustCertificate.IsChecked = server.TrustServerCertificate;
        SelectByTag(SqlServerInterval, server.SyncIntervalMinutes.ToString(CultureInfo.InvariantCulture));

        // Le colonne strutturali salvate tornano in memoria anche se le caselle
        // restano vuote: non hanno una casella, e senza questo un salvataggio fatto
        // dopo essersi ricollegati alla stessa tabella le perderebbe.
        _structuralMapping = new CsvColumnMapping
        {
            EntryKey = server.Mapping.EntryKey,
            ShortCodeFlag = server.Mapping.ShortCodeFlag,
            InactiveFlag = server.Mapping.InactiveFlag,
            UpdatedAt = server.Mapping.UpdatedAt,
        };

        // La tabella salvata non compare finche' non ci si collega: l'elenco lo
        // fornisce il server, e mostrarne una sola voce presa dalle impostazioni
        // farebbe credere che il collegamento sia gia' stato verificato.
        OnSqlServerAuthChanged(this, null!);
    }

    /// <summary>Compone le impostazioni della rubrica da salvare.</summary>
    /// <remarks>
    /// La tabella e l'abbinamento si conservano solo se ci si e' collegati in questa
    /// sessione: altrimenti resterebbero quelli salvati, che e' cio' che si vuole
    /// quando si apre la finestra per cambiare tutt'altro.
    /// </remarks>
    private ContactsSettings ComponiRubricaCollegata(ContactsSettings precedenti)
    {
        var corrente = CurrentSqlServerSettings();

        // UNA TABELLA SALVATA APPARTIENE ALLA SUA BANCA DATI.
        //
        // Cambiata la banca dati senza ricollegarsi, tabella e abbinamento salvati sono
        // quelli dell'altra: conservarli produrrebbe un riallineamento che cerca una
        // tabella che li' non c'e'. Si lasciano vuoti, e il collegamento risulta da
        // completare finche' non se ne leggono le tabelle.
        var stessaBancaDati = string.Equals(
            precedenti.SqlServer.Database, corrente.Database, StringComparison.OrdinalIgnoreCase);

        var server = CurrentImport == ImportKind.SqlServer
            ? corrente
            : precedenti.SqlServer with
            {
                Server = corrente.Server,
                Database = corrente.Database,
                UseWindowsAuthentication = corrente.UseWindowsAuthentication,
                Username = corrente.Username,
                TrustServerCertificate = corrente.TrustServerCertificate,
                SyncIntervalMinutes = corrente.SyncIntervalMinutes,
                Table = stessaBancaDati ? precedenti.SqlServer.Table : string.Empty,
                Mapping = stessaBancaDati ? precedenti.SqlServer.Mapping : new ContactsColumnMapping(),
            };

        return new ContactsSettings
        {
            Mode = SelectedContactsMode(),
            SqlServer = server,

            // Directory e Outlook non hanno passi di procedura guidata da conservare:
            // quello che si salva e' quello che si vede a schermo.
            Ldap = CurrentLdapSettings(),
            Outlook = CurrentOutlookSettings(),

            PersonalFields = [.. _campiPersonali],
        };
    }

    // -----------------------------------------------------------------------
    // Campi della rubrica personale (D19-D25 di docs/ANALISI-RUBRICA-PERSONALE.md)
    // -----------------------------------------------------------------------

    /// <summary>I campi di tutti come stanno a schermo; si salvano con il resto della finestra.</summary>
    private List<PersonalFieldDefinition> _campiPersonali = [];

    private void CaricaCampiPersonali(ContactsSettings settings)
    {
        _campiPersonali = [.. settings.EffectivePersonalFields()];
        MostraCampiPersonali(0, fuocoSullElenco: false);
    }

    private static string DescriviCampo(PersonalFieldDefinition campo)
        => campo.Kind == PersonalFieldKind.Number ? $"{campo.Name}, numero" : $"{campo.Name}, testo";

    /// <summary>Riscrive l'elenco a schermo e sceglie una voce.</summary>
    /// <param name="scelta">La voce da scegliere.</param>
    /// <param name="fuocoSullElenco">
    /// Se riportarci il fuoco: spostando un campo con Alt e le frecce, la voce riscritta
    /// deve restare quella su cui si sta.
    /// </param>
    private void MostraCampiPersonali(int scelta, bool fuocoSullElenco)
    {
        PersonalFieldsList.Items.Clear();

        foreach (var campo in _campiPersonali)
        {
            PersonalFieldsList.Items.Add(new ListBoxItem { Content = DescriviCampo(campo) });
        }

        var indice = Math.Clamp(scelta, 0, Math.Max(0, _campiPersonali.Count - 1));

        if (_campiPersonali.Count > 0) PersonalFieldsList.SelectedIndex = indice;

        if (!fuocoSullElenco) return;

        // Le voci appena scritte non sono ancora nell'albero visuale: il fuoco ci va
        // appena ci sono. Con l'elenco vuoto resta sull'elenco, non sulla finestra.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (indice < PersonalFieldsList.Items.Count && PersonalFieldsList.Items[indice] is ListBoxItem voce)
            {
                voce.Focus();
            }
            else
            {
                PersonalFieldsList.Focus();
            }
        });
    }

    private async void OnAddPersonalFieldClick(object sender, RoutedEventArgs e)
    {
        if (_campiPersonali.Count >= PersonalFields.MaxDeclared)
        {
            Report($"L'elenco ha gia' {PersonalFields.MaxDeclared} campi, il massimo: togline uno prima di aggiungerne un altro");
            return;
        }

        var nomi = _campiPersonali.Select(c => c.Name).ToList();
        var proposti = (await NomiGiaUsatiAsync().ConfigureAwait(true))
            .Where(p => !nomi.Contains(p.Name, StringComparer.OrdinalIgnoreCase))
            .ToList();

        var finestra = new PersonalFieldWindow(nomi, proposti, conValore: false, _announcer)
        {
            Owner = this,
            Title = "Aggiungi un campo per tutti i contatti personali",
        };

        if (finestra.ShowDialog() != true || finestra.Field is not { } campo)
        {
            Report("Nessun campo aggiunto");
            return;
        }

        _campiPersonali.Add(campo);
        MostraCampiPersonali(_campiPersonali.Count - 1, fuocoSullElenco: false);

        Report($"Campo {DescriviCampo(campo)} aggiunto in fondo all'elenco. Vale per tutti i contatti personali dopo il salvataggio delle impostazioni");
    }

    /// <summary>I nomi già usati nei contatti personali, da proporre.</summary>
    private async Task<IReadOnlyList<PersonalFieldDefinition>> NomiGiaUsatiAsync()
    {
        if (_contacts is not IPersonalContactBook rubrica) return [];

        try
        {
            var personali = await rubrica.GetPersonalAsync(CancellationToken.None).ConfigureAwait(true);
            return PersonalFields.NamesInUse(personali);
        }
        catch (Exception ex)
        {
            // Proporre i nomi e' un aiuto: senza, il campo si scrive a mano.
            _log.LogWarning(ex, "Lettura dei campi gia' usati nella rubrica personale non riuscita");
            return [];
        }
    }

    private void OnRemovePersonalFieldClick(object sender, RoutedEventArgs e) => TogliCampoPersonale(fuocoSullElenco: false);

    private void TogliCampoPersonale(bool fuocoSullElenco)
    {
        if (CampoPersonaleScelto() is not { } indice) return;

        var campo = _campiPersonali[indice];
        _campiPersonali.RemoveAt(indice);
        MostraCampiPersonali(indice, fuocoSullElenco);

        Report($"Campo {campo.Name} tolto dall'elenco. I contatti che lo avevano compilato lo tengono come campo proprio. "
               + "Vale dopo il salvataggio delle impostazioni");
    }

    private void OnMovePersonalFieldUpClick(object sender, RoutedEventArgs e) => SpostaCampoPersonale(-1, fuocoSullElenco: false);

    private void OnMovePersonalFieldDownClick(object sender, RoutedEventArgs e) => SpostaCampoPersonale(+1, fuocoSullElenco: false);

    private void SpostaCampoPersonale(int verso, bool fuocoSullElenco)
    {
        if (CampoPersonaleScelto() is not { } indice) return;

        var arrivo = indice + verso;

        if (arrivo < 0 || arrivo >= _campiPersonali.Count)
        {
            Report(verso < 0 ? "E' gia' il primo campo" : "E' gia' l'ultimo campo");
            return;
        }

        var campo = _campiPersonali[indice];
        _campiPersonali.RemoveAt(indice);
        _campiPersonali.Insert(arrivo, campo);
        MostraCampiPersonali(arrivo, fuocoSullElenco);

        Report($"{campo.Name}, {arrivo + 1} di {_campiPersonali.Count}");
    }

    /// <summary>La posizione del campo scelto nell'elenco; se non ce n'è uno lo dice.</summary>
    private int? CampoPersonaleScelto()
    {
        if (_campiPersonali.Count == 0)
        {
            Report("L'elenco dei campi e' vuoto");
            return null;
        }

        if (PersonalFieldsList.SelectedIndex is var indice && indice >= 0 && indice < _campiPersonali.Count)
        {
            return indice;
        }

        Report("Scegli prima un campo dall'elenco");
        return null;
    }

    /// <summary>Canc toglie il campo scelto; Alt e le frecce lo spostano, restando sull'elenco.</summary>
    private void OnPersonalFieldsListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            TogliCampoPersonale(fuocoSullElenco: true);
            return;
        }

        if (e.Key == Key.System && Keyboard.Modifiers == ModifierKeys.Alt && e.SystemKey is Key.Up or Key.Down)
        {
            e.Handled = true;
            SpostaCampoPersonale(e.SystemKey == Key.Up ? -1 : +1, fuocoSullElenco: true);
        }
    }

    private void OnContactsModeChanged(object sender, SelectionChangedEventArgs e)
    {
        var modalita = SelectedContactsMode();

        MostraPannelloProvenienza(modalita);

        if (modalita != ContactsMode.SqlServer && CurrentImport == ImportKind.SqlServer)
        {
            // Tornando alla rubrica da file l'elenco delle tabelle del server non ha
            // piu' significato: lasciarlo a schermo inviterebbe a importare da un
            // collegamento che non e' piu' quello scelto.
            ShowBackupTables([]);
            CurrentImport = ImportKind.Csv;

            // Per la stessa ragione se ne vanno le colonne e l'anteprima del server:
            // abbinate a un file che non le ha, sarebbero un'importazione sbagliata
            // gia' pronta.
            SvuotaAbbinamento();
        }

        // Lo stesso per directory e Outlook: il pulsante di importazione non deve
        // continuare a leggere da una provenienza che non e' piu' quella scelta.
        if ((modalita != ContactsMode.Ldap && CurrentImport == ImportKind.Ldap)
            || (modalita != ContactsMode.Outlook && CurrentImport == ImportKind.Outlook))
        {
            CurrentImport = ImportKind.Csv;
            SvuotaAbbinamento();
        }

        // E il file preparato resta indietro quando si passa a una provenienza
        // collegata: il suo passo non c'e' piu', e il pulsante di importazione non
        // deve leggere da un percorso che a schermo non si vede.
        if (modalita != ContactsMode.LocalFile
            && ((CurrentImport is ImportKind.Csv or ImportKind.Backup && (MapNumber.Items.Count > 0 || IsBackupSelected))
                || CurrentImport == ImportKind.Encrypted))
        {
            ShowBackupTables([]);
            CurrentImport = ImportKind.Csv;
            SvuotaAbbinamento();
        }
    }

    /// <summary>La provenienza scelta nella casella, come valore delle impostazioni.</summary>
    private ContactsMode SelectedContactsMode()
        => ParseEnum(SelectedTag(ContactsSourceMode), ContactsMode.LocalFile);

    /// <summary>Mostra il solo pannello della provenienza scelta.</summary>
    /// <remarks>
    /// Un pannello alla volta, e non tutti e tre: chi scorre la scheda con Tab
    /// attraverserebbe altrimenti una trentina di campi che non riguardano la
    /// provenienza scelta, senza poter sapere a quale appartengano. Vale anche per il
    /// passo del file, che c'è solo con la rubrica da file: vedi
    /// <see cref="AggiornaPassi"/>.
    /// </remarks>
    private void MostraPannelloProvenienza(ContactsMode modalita)
    {
        SqlServerPanel.Visibility = modalita == ContactsMode.SqlServer ? Visibility.Visible : Visibility.Collapsed;
        LdapPanel.Visibility = modalita == ContactsMode.Ldap ? Visibility.Visible : Visibility.Collapsed;
        OutlookPanel.Visibility = modalita == ContactsMode.Outlook ? Visibility.Visible : Visibility.Collapsed;

        AggiornaPassi();
    }

    private void OnSqlServerAuthChanged(object sender, SelectionChangedEventArgs e)
    {
        var conPassword = string.Equals(SelectedTag(SqlServerAuth), "SqlLogin", StringComparison.Ordinal);

        SqlServerUser.IsEnabled = conPassword;
        SqlServerPassword.IsEnabled = conPassword;
    }

    /// <summary>Impostazioni del collegamento come stanno a schermo.</summary>
    private ContactsSqlServerSettings CurrentSqlServerSettings() => new()
    {
        Server = SqlServerHost.Text.Trim(),
        Database = SqlServerDatabase.Text.Trim(),
        UseWindowsAuthentication = !string.Equals(SelectedTag(SqlServerAuth), "SqlLogin", StringComparison.Ordinal),
        Username = SqlServerUser.Text.Trim(),

        // La tabella vale solo per la banca dati da cui e' stata letta: vedi
        // _sqlTablesDatabase.
        Table = _backupTables.Count > 0 && BackupTable.SelectedIndex >= 0 && !IsSqlServerDatabaseChanged
            ? _backupTables[BackupTable.SelectedIndex].Name
            : string.Empty,
        TrustServerCertificate = SqlServerTrustCertificate.IsChecked == true,
        SyncIntervalMinutes = ParseInt(SelectedTag(SqlServerInterval), 60),
        Mapping = new ContactsColumnMapping
        {
            Extension = SelectedTag(MapNumber),
            WorkPhone = SelectedTag(MapSecondNumber),
            RelatedTo = SelectedTag(MapRelatedTo),
            Category = SelectedTag(MapCategory),
            FirstName = SelectedTag(MapFirstName),
            LastName = SelectedTag(MapLastName),
            Department = SelectedTag(MapDepartment),
            Building = SelectedTag(MapBuilding),
            Floor = SelectedTag(MapFloor),
            Notes = SelectedTag(MapNotes),

            // Non vengono da caselle a schermo: le porta il profilo riconosciuto, e
            // vanno salvate perche' senza l'identificativo stabile ogni
            // riallineamento presenterebbe l'intera rubrica come nuova.
            EntryKey = _structuralMapping.EntryKey,
            ShortCodeFlag = _structuralMapping.ShortCodeFlag,
            InactiveFlag = _structuralMapping.InactiveFlag,
            UpdatedAt = _structuralMapping.UpdatedAt,
        },
    };

    private async void OnSqlServerConnectClick(object sender, RoutedEventArgs e)
        => await ConnectSqlServerAsync().ConfigureAwait(true);

    /// <summary>
    /// Si collega al server, propone le banche dati e riempie l'elenco delle tabelle.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La password digitata viene depositata prima del tentativo: se il collegamento
    /// riesce, la prova successiva parte gia' configurata senza doverla ridigitare.
    /// </para>
    /// <para>
    /// <b>La banca dati non va piu' saputa a memoria.</b> Il collegamento chiede
    /// prima al server quali banche dati l'utenza puo' aprire e le mette nella
    /// casella «Banca dati». Se la casella e' vuota ci si ferma li': con una sola
    /// banca dati la si sceglie da se', con piu' d'una la scelta e' dell'operatore,
    /// perche' indovinare quale contenga la rubrica vorrebbe dire leggere le tabelle
    /// di tutte.
    /// </para>
    /// <para>
    /// Se l'elenco non si puo' avere — un'utenza che non entra in <c>master</c>, per
    /// esempio — e la banca dati e' scritta, si prosegue con quella: l'elenco e' un
    /// aiuto, non una condizione.
    /// </para>
    /// </remarks>
    private async Task ConnectSqlServerAsync()
    {
        var impostazioni = CurrentSqlServerSettings();

        if (string.IsNullOrWhiteSpace(impostazioni.Server))
        {
            Report("Indica prima il server");
            SqlServerHost.Focus();
            return;
        }

        if (!impostazioni.UseWindowsAuthentication && SqlServerPassword.Password.Length > 0)
        {
            // Legata al server appena indicato: la prova di collegamento e' la
            // richiesta esplicita di usarla verso quell'indirizzo.
            _settingsService.Secrets.SetForHost(
                impostazioni.PasswordSecretKey, SqlServerPassword.Password, impostazioni.Server);
        }

        SqlServerConnectButton.IsEnabled = false;
        Report("Collegamento al server in corso");

        try
        {
            var password = impostazioni.UseWindowsAuthentication
                ? null
                : _settingsService.Secrets.GetForHost(
                    impostazioni.PasswordSecretKey,
                    impostazioni.Server,
                    "la password del server della rubrica");

            var opzioni = ContactsSyncService.ToOptions(impostazioni);

            IReadOnlyList<string> banche;

            try
            {
                banche = await Task.Run(() => SqlServerReader.ListDatabases(opzioni, password)).ConfigureAwait(true);
            }
            catch (SqlException ex) when (!string.IsNullOrWhiteSpace(impostazioni.Database))
            {
                _log.LogInformation(ex, "Elenco delle banche dati non disponibile: si prosegue con quella indicata");
                banche = [];
            }

            ShowSqlServerDatabases(banche);

            if (string.IsNullOrWhiteSpace(impostazioni.Database))
            {
                if (banche.Count != 1)
                {
                    var invito = banche.Count == 0
                        ? "Collegamento riuscito, ma l'utenza non puo' aprire nessuna banca dati. Scrivi il nome di quella che contiene la rubrica"
                        : $"Collegamento riuscito: {banche.Count} banche dati, {string.Join(", ", banche)}. "
                          + "Scegli nella casella Banca dati quella che contiene la rubrica";

                    LiveRegion.Update(SqlServerStatusText, invito);
                    Report(invito);
                    SqlServerDatabase.Focus();
                    return;
                }

                SelectSqlServerDatabase(banche[0]);
                impostazioni = CurrentSqlServerSettings();
                opzioni = ContactsSyncService.ToOptions(impostazioni);
            }

            var tabelle = await Task.Run(() =>
            {
                using var lettore = new SqlServerReader(opzioni, password);
                return lettore.Tables;
            }).ConfigureAwait(true);

            if (tabelle.Count == 0)
            {
                // Le tabelle a schermo sono di un'altra banca dati: lasciarle li'
                // inviterebbe a importare una tabella che in questa non esiste.
                ForgetSqlServerTables();

                var vuota = $"Collegamento riuscito, ma nella banca dati {impostazioni.Database} l'utenza non vede nessuna tabella";
                LiveRegion.Update(SqlServerStatusText, vuota);
                Report(vuota);
                return;
            }

            CurrentImport = ImportKind.SqlServer;
            ShowBackupTables(tabelle);
            _sqlTablesDatabase = impostazioni.Database;

            var scelta = PickLikelyTable(tabelle);

            _fillingBackupTables = true;
            try { BackupTable.SelectedIndex = tabelle.ToList().IndexOf(scelta); }
            finally { _fillingBackupTables = false; }

            FillMappingCombos(scelta.Columns);
            var riconoscimento = ApplyMappingFor(scelta.Columns);

            await RefreshServerPreviewAsync().ConfigureAwait(true);

            LiveRegion.Update(
                SqlServerStatusText,
                $"Collegamento riuscito: banca dati {impostazioni.Database}, {tabelle.Count} fra tabelle e viste");

            Report($"Collegamento riuscito: banca dati {impostazioni.Database}, {tabelle.Count} fra tabelle e viste. "
                   + $"Proposta {scelta.Name}: {riconoscimento}. Controlla la tabella e l'anteprima, poi salva");
        }
        catch (SqlException ex)
        {
            _log.LogWarning(ex, "Collegamento a SQL Server non riuscito");

            var motivo = SqlServerContactSource.DescribeSqlFailure(ex);
            LiveRegion.Update(SqlServerStatusText, motivo);
            Report(motivo);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Collegamento a SQL Server non riuscito");
            LiveRegion.Update(SqlServerStatusText, "Collegamento al server non riuscito");
            Report("Collegamento al server non riuscito");
        }
        finally
        {
            SqlServerConnectButton.IsEnabled = true;
        }
    }

    /// <summary>Banca dati da cui vengono le tabelle a schermo, se ce ne sono.</summary>
    /// <remarks>
    /// La casella «Banca dati» si puo' cambiare senza ricollegarsi. Senza questo
    /// riferimento la configurazione salvata e l'importazione mettevano insieme la
    /// banca dati nuova con la tabella della vecchia: un collegamento che non trova
    /// la tabella e non importa niente, senza dire perche'.
    /// </remarks>
    private string? _sqlTablesDatabase;

    /// <summary>Le tabelle a schermo sono di una banca dati diversa da quella scritta.</summary>
    private bool IsSqlServerDatabaseChanged
        => _sqlTablesDatabase is not null
           && !string.Equals(_sqlTablesDatabase, SqlServerDatabase.Text.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Impedisce che il riempimento dell'elenco delle banche dati faccia ricollegare.</summary>
    private bool _fillingSqlServerDatabases;

    /// <summary>
    /// Ritarda la lettura delle tabelle dopo la scelta di una banca dati.
    /// </summary>
    /// <remarks>
    /// Una casella chiusa cambia scelta a ogni freccia, e ogni lettura conta le righe
    /// di tutte le tabelle: chi scorre le banche dati ascoltandole non deve pagare un
    /// collegamento per ognuna di quelle che attraversa.
    /// </remarks>
    private readonly DispatcherTimer _sqlServerDatabaseTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };

    /// <summary>Mette nella casella le banche dati del server, senza perdere quella scritta.</summary>
    private void ShowSqlServerDatabases(IReadOnlyList<string> databases)
    {
        var scritta = SqlServerDatabase.Text.Trim();

        _fillingSqlServerDatabases = true;

        try
        {
            SqlServerDatabase.Items.Clear();
            foreach (var nome in databases) SqlServerDatabase.Items.Add(nome);

            SqlServerDatabase.Text = scritta;

            var uguale = databases.FirstOrDefault(d => string.Equals(d, scritta, StringComparison.OrdinalIgnoreCase));
            if (uguale is not null) SqlServerDatabase.SelectedItem = uguale;
        }
        finally
        {
            _fillingSqlServerDatabases = false;
        }
    }

    /// <summary>Sceglie una banca dati dal codice, senza far partire un altro collegamento.</summary>
    private void SelectSqlServerDatabase(string database)
    {
        _fillingSqlServerDatabases = true;

        try
        {
            SqlServerDatabase.SelectedItem = database;
            SqlServerDatabase.Text = database;
        }
        finally
        {
            _fillingSqlServerDatabases = false;
        }
    }

    /// <summary>
    /// Toglie tabelle, abbinamenti e anteprima di una banca dati che non è più quella scelta.
    /// </summary>
    private void ForgetSqlServerTables()
    {
        _sqlTablesDatabase = null;

        if (CurrentImport != ImportKind.SqlServer) return;

        ShowBackupTables([]);
        SvuotaAbbinamento();
    }

    /// <summary>
    /// L'operatore ha scelto un'altra banca dati: se ne leggono le tabelle.
    /// </summary>
    /// <remarks>
    /// È la stessa regola del file: scelto il file, l'analisi parte da sola.
    /// Chiedere di premere di nuovo «Collegati» costringerebbe a cercare un pulsante
    /// senza che ci sia altro da decidere.
    /// </remarks>
    private void OnSqlServerDatabaseChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_fillingSqlServerDatabases) return;
        if (SqlServerDatabase.SelectedItem is not string scelta) return;
        if (string.Equals(scelta, _sqlTablesDatabase, StringComparison.OrdinalIgnoreCase)) return;

        _sqlServerDatabaseTimer.Stop();
        _sqlServerDatabaseTimer.Start();
    }

    private async void OnSqlServerDatabaseTick(object? sender, EventArgs e)
    {
        _sqlServerDatabaseTimer.Stop();

        // Un collegamento gia' in corso finisce prima: due letture incrociate
        // riempirebbero l'elenco delle tabelle con quelle della banca dati sbagliata.
        if (!SqlServerConnectButton.IsEnabled)
        {
            _sqlServerDatabaseTimer.Start();
            return;
        }

        if (!IsSqlServerDatabaseChanged && _sqlTablesDatabase is not null) return;

        await ConnectSqlServerAsync().ConfigureAwait(true);
    }

    private async void OnSqlServerSyncClick(object sender, RoutedEventArgs e)
    {
        SqlServerSyncButton.IsEnabled = false;
        Report("Riallineamento della rubrica in corso");

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            var esito = await _contactsSync.SyncAsync(timeout.Token).ConfigureAwait(true);

            LiveRegion.Update(SqlServerStatusText, esito.Message);
            Report(esito.Message);

            await RefreshContactCountAsync().ConfigureAwait(true);
        }
        finally
        {
            SqlServerSyncButton.IsEnabled = true;
        }
    }

    private async Task RefreshServerPreviewAsync()
    {
        var sorgente = _contactsSync.BuildSource(CurrentSqlServerSettings());

        await RefreshPreviewAsync((righe, token) => Task.Run(
            () => sorgente.PreviewAsync(righe, token), token)).ConfigureAwait(true);
    }

    // -----------------------------------------------------------------------
    // Rubrica collegata a una directory LDAP o Active Directory
    // -----------------------------------------------------------------------

    /// <summary>
    /// Il collegamento salvato, per i valori che non hanno un campo a schermo.
    /// </summary>
    /// <remarks>
    /// L'identificativo stabile e la data di modifica sono fatti della directory e non
    /// scelte dell'operatore, come le colonne strutturali delle tabelle: non hanno una
    /// casella, e senza questo un salvataggio li riporterebbe ai valori predefiniti.
    /// </remarks>
    private ContactsLdapSettings _ldapSalvata = new();

    /// <summary>Evita che il caricamento delle impostazioni pronunci l'avviso sul chiaro.</summary>
    private bool _caricamentoDirectory;

    /// <summary>Riporta a schermo il collegamento alla directory salvato.</summary>
    private void CaricaDirectory(ContactsLdapSettings settings)
    {
        _ldapSalvata = settings;
        _caricamentoDirectory = true;

        try
        {
            LdapServer.Text = settings.Server;
            LdapPort.Text = settings.Port > 0 ? settings.Port.ToString(CultureInfo.InvariantCulture) : string.Empty;
            SelectByTag(LdapSecurityChoice, settings.Security.ToString());
            LdapBaseDn.Text = settings.BaseDn;
            LdapFilter.Text = settings.Filter;
            SelectByTag(LdapScopeChoice, settings.OneLevelOnly ? "OneLevel" : "Subtree");
            SelectByTag(LdapBindChoice, settings.Bind.ToString());
            LdapUser.Text = settings.BindUser ?? string.Empty;
            LdapPassword.Password = _settingsService.Secrets.GetForHost(
                settings.PasswordSecretKey,
                settings.Server,
                ContactsSyncService.LdapPasswordDescription);
            SelectByTag(LdapInterval, settings.SyncIntervalMinutes.ToString(CultureInfo.InvariantCulture));
            MostraAttributi(settings.Attributes);
        }
        finally
        {
            _caricamentoDirectory = false;
        }

        OnLdapBindChanged(this, null!);
        LdapPlainWarning.Visibility = settings.Security == ContactsLdapSecurity.Plain
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void MostraAttributi(ContactsLdapAttributes attributi)
    {
        LdapAttrExtension.Text = attributi.Extension ?? string.Empty;
        LdapAttrWorkPhone.Text = attributi.WorkPhone ?? string.Empty;
        LdapAttrMobile.Text = attributi.MobilePhone ?? string.Empty;
        LdapAttrDisplayName.Text = attributi.DisplayName ?? string.Empty;
        LdapAttrFirstName.Text = attributi.FirstName ?? string.Empty;
        LdapAttrLastName.Text = attributi.LastName ?? string.Empty;
        LdapAttrDepartment.Text = attributi.Department ?? string.Empty;
        LdapAttrJobTitle.Text = attributi.JobTitle ?? string.Empty;
        LdapAttrBuilding.Text = attributi.Building ?? string.Empty;
        LdapAttrOrganization.Text = attributi.Organization ?? string.Empty;
        LdapAttrEmail.Text = attributi.Email ?? string.Empty;
    }

    /// <summary>Collegamento alla directory come sta a schermo.</summary>
    /// <remarks>
    /// Una porta fuori dall'intervallo valido vale «predefinita»: tentare la porta
    /// settantamila produrrebbe un errore di rete che non dice dove sta lo sbaglio.
    /// </remarks>
    private ContactsLdapSettings CurrentLdapSettings()
    {
        var porta = ParseInt(LdapPort.Text.Trim(), 0);

        return _ldapSalvata with
        {
            Server = LdapServer.Text.Trim(),
            Port = porta is > 0 and <= 65535 ? porta : 0,
            Security = ParseEnum(SelectedTag(LdapSecurityChoice), ContactsLdapSecurity.Ldaps),
            Bind = ParseEnum(SelectedTag(LdapBindChoice), ContactsLdapBind.Windows),
            BindUser = NullIfEmpty(LdapUser.Text),
            BaseDn = LdapBaseDn.Text.Trim(),

            // Svuotato vuol dire «quello proposto», non «tutto»: vedi
            // ContactsSyncService.ToLdapOptions.
            Filter = string.IsNullOrWhiteSpace(LdapFilter.Text) ? new ContactsLdapSettings().Filter : LdapFilter.Text.Trim(),
            OneLevelOnly = string.Equals(SelectedTag(LdapScopeChoice), "OneLevel", StringComparison.Ordinal),
            SyncIntervalMinutes = ParseInt(SelectedTag(LdapInterval), 60),
            Attributes = _ldapSalvata.Attributes with
            {
                Extension = NullIfEmpty(LdapAttrExtension.Text),
                WorkPhone = NullIfEmpty(LdapAttrWorkPhone.Text),
                MobilePhone = NullIfEmpty(LdapAttrMobile.Text),
                DisplayName = NullIfEmpty(LdapAttrDisplayName.Text),
                FirstName = NullIfEmpty(LdapAttrFirstName.Text),
                LastName = NullIfEmpty(LdapAttrLastName.Text),
                Department = NullIfEmpty(LdapAttrDepartment.Text),
                JobTitle = NullIfEmpty(LdapAttrJobTitle.Text),
                Building = NullIfEmpty(LdapAttrBuilding.Text),
                Organization = NullIfEmpty(LdapAttrOrganization.Text),
                Email = NullIfEmpty(LdapAttrEmail.Text),
            },
        };
    }

    private void OnLdapSecurityChanged(object sender, SelectionChangedEventArgs e)
    {
        var inChiaro = string.Equals(SelectedTag(LdapSecurityChoice), nameof(ContactsLdapSecurity.Plain), StringComparison.Ordinal);

        LdapPlainWarning.Visibility = inChiaro ? Visibility.Visible : Visibility.Collapsed;

        // L'avviso si pronuncia quando la scelta la fa una persona, non quando la
        // finestra si apre: in apertura lo si legge comunque arrivando al campo.
        if (inChiaro && !_caricamentoDirectory) Report(LdapContactSource.PlainTextWarning);
    }

    private void OnLdapBindChanged(object sender, SelectionChangedEventArgs e)
    {
        var dedicata = string.Equals(SelectedTag(LdapBindChoice), nameof(ContactsLdapBind.Simple), StringComparison.Ordinal);

        LdapUser.IsEnabled = dedicata;
        LdapPassword.IsEnabled = dedicata;
    }

    private void OnLdapAttributesResetClick(object sender, RoutedEventArgs e)
    {
        var predefiniti = new ContactsLdapAttributes();

        MostraAttributi(predefiniti);
        _ldapSalvata = _ldapSalvata with
        {
            Attributes = _ldapSalvata.Attributes with
            {
                EntryKey = predefiniti.EntryKey,
                UpdatedAt = predefiniti.UpdatedAt,
            },
        };

        Report("Rimessi gli attributi di Active Directory. Salva per conservarli");
    }

    /// <summary>
    /// Si collega alla directory, conta i contatti e mostra l'anteprima.
    /// </summary>
    /// <remarks>
    /// La password digitata viene depositata prima del tentativo, legata al server
    /// appena indicato: la prova è la richiesta esplicita di usarla verso quel server,
    /// come per SQL Server.
    /// </remarks>
    private async void OnLdapTestClick(object sender, RoutedEventArgs e)
    {
        var impostazioni = CurrentLdapSettings();

        if (!impostazioni.IsConfigured)
        {
            Report("Indica prima il server della directory e la base della ricerca");
            (string.IsNullOrWhiteSpace(impostazioni.Server) ? LdapServer : LdapBaseDn).Focus();
            return;
        }

        if (impostazioni.Bind == ContactsLdapBind.Simple && LdapPassword.Password.Length > 0)
        {
            _settingsService.Secrets.SetForHost(
                impostazioni.PasswordSecretKey, LdapPassword.Password, impostazioni.Server);
        }

        LdapTestButton.IsEnabled = false;
        Report("Collegamento alla directory in corso");

        try
        {
            var sorgente = _contactsSync.BuildLdapSource(impostazioni);

            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            var esito = await sorgente.TestAsync(timeout.Token).ConfigureAwait(true);

            LiveRegion.Update(LdapStatusText, esito.Message);
            Report(esito.Message);

            if (!esito.Success) return;

            CurrentImport = ImportKind.Ldap;
            ShowBackupTables([]);

            await RefreshPreviewAsync((righe, token) => sorgente.PreviewAsync(righe, token)).ConfigureAwait(true);
        }
        finally
        {
            LdapTestButton.IsEnabled = true;
        }
    }

    private async void OnLdapSyncClick(object sender, RoutedEventArgs e)
        => await SyncNowAsync(LdapSyncButton, LdapStatusText).ConfigureAwait(true);

    /// <summary>
    /// Riallinea adesso con la configurazione salvata e riferisce l'esito.
    /// </summary>
    /// <param name="button">Pulsante premuto, da disattivare durante il lavoro.</param>
    /// <param name="status">Riga di esito del pannello.</param>
    private async Task SyncNowAsync(Button button, TextBlock status)
    {
        button.IsEnabled = false;
        Report("Riallineamento della rubrica in corso");

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            var esito = await _contactsSync.SyncAsync(timeout.Token).ConfigureAwait(true);

            LiveRegion.Update(status, esito.Message);
            Report(esito.Message);

            await RefreshContactCountAsync().ConfigureAwait(true);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    // -----------------------------------------------------------------------
    // Rubrica dai contatti di Outlook
    // -----------------------------------------------------------------------

    private void CaricaOutlook(ContactsOutlookSettings settings)
    {
        OutlookIncludeSubfolders.IsChecked = settings.IncludeSubfolders;
        SelectByTag(OutlookInterval, settings.SyncIntervalMinutes.ToString(CultureInfo.InvariantCulture));
    }

    private ContactsOutlookSettings CurrentOutlookSettings() => new()
    {
        IncludeSubfolders = OutlookIncludeSubfolders.IsChecked == true,
        SyncIntervalMinutes = ParseInt(SelectedTag(OutlookInterval), 240),
    };

    /// <summary>
    /// Legge i contatti di Outlook, li conta e mostra l'anteprima.
    /// </summary>
    /// <remarks>
    /// Prima di tutto si guarda che cosa c'è di Outlook sulla postazione: se c'è solo
    /// il nuovo, o nessuno, la frase lo dice subito invece di far aspettare un
    /// tentativo destinato a fallire.
    /// </remarks>
    private async void OnOutlookTestClick(object sender, RoutedEventArgs e)
    {
        if (OutlookContactReader.Explain(OutlookContactReader.Probe()) is { } assente)
        {
            LiveRegion.Update(OutlookStatusText, assente);
            Report(assente);
            return;
        }

        OutlookTestButton.IsEnabled = false;
        Report("Lettura dei contatti di Outlook in corso");

        try
        {
            var sorgente = _contactsSync.BuildOutlookSource(CurrentOutlookSettings());

            var esito = await sorgente.TestAsync(CancellationToken.None).ConfigureAwait(true);

            LiveRegion.Update(OutlookStatusText, esito.Message);
            Report(esito.Message);

            if (!esito.Success) return;

            CurrentImport = ImportKind.Outlook;
            ShowBackupTables([]);

            await RefreshPreviewAsync((righe, token) => sorgente.PreviewAsync(righe, token)).ConfigureAwait(true);
        }
        finally
        {
            OutlookTestButton.IsEnabled = true;
        }
    }

    private async void OnOutlookSyncClick(object sender, RoutedEventArgs e)
        => await SyncNowAsync(OutlookSyncButton, OutlookStatusText).ConfigureAwait(true);

    // -----------------------------------------------------------------------
    // Importazione da backup di banca dati
    // -----------------------------------------------------------------------

    /// <summary>
    /// Estensioni che dichiarano un backup senza bisogno di guardarci dentro.
    /// </summary>
    /// <remarks>
    /// Non sono un elenco di ammissione: un file con un'estensione diversa viene
    /// comunque riconosciuto dal contenuto. Servono a evitare la lettura delle prime
    /// pagine quando il nome del file basta già.
    /// </remarks>
    private static readonly string[] BackupExtensions =
        [".sql", ".db", ".sqlite", ".sqlite3", ".bak", ".bkp", ".dump", ".dmp", ".backup"];

    /// <summary>
    /// Decide se trattare il file come backup invece che come CSV.
    /// </summary>
    /// <remarks>
    /// <para>
    /// L'ordine è quello della certezza decrescente: prima l'impronta binaria, che non
    /// mente; poi l'estensione, che di solito dice il vero; infine il contenuto, che
    /// risolve i casi in cui il file si chiama in un modo qualsiasi.
    /// </para>
    /// <para>
    /// <b>L'estensione non è più una condizione necessaria.</b> I backup arrivano dagli
    /// uffici con i nomi più vari, e un elenco chiuso rifiuterebbe file validi finché
    /// qualcuno non segnala il nome mancante — cioè al primo cliente che ne ha uno.
    /// </para>
    /// </remarks>
    private static bool LooksLikeBackup(string path)
    {
        try
        {
            if (SqlBackupFile.Detect(path) is SqlBackupFormat.Sqlite or SqlBackupFormat.SqlServerBackup)
                return true;
        }
        catch (IOException)
        {
            return false;
        }

        if (BackupExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            return true;

        // Un CSV non contiene CREATE TABLE ne' INSERT INTO nelle sue prime pagine:
        // il rischio di scambiarlo per un dump e' teorico, quello di rifiutare un
        // dump chiamato male era quotidiano.
        return SqlBackupFile.ContainsSqlStatements(path);
    }

    /// <summary>
    /// Apre il backup, ne elenca le tabelle e propone quella che sembra la rubrica.
    /// </summary>
    /// <remarks>
    /// La tabella proposta va sempre confermata, mai applicata in silenzio: vale la
    /// stessa ragione dell'abbinamento delle colonne. Una tabella sbagliata produce
    /// una rubrica in cui i numeri appartengono alle persone sbagliate, e l'errore si
    /// scopre trasferendo una chiamata a chi non c'entra.
    /// </remarks>
    private async Task AnalyzeBackupAsync(string path)
    {
        try
        {
            IReadOnlyList<SqlTableInfo> tabelle;
            string formato;

            using (var lettore = SqlBackupFile.Open(path))
            {
                tabelle = lettore.Tables;
                formato = lettore.FormatDescription;
            }

            if (tabelle.Count == 0)
            {
                ShowBackupTables([]);
                Report("Il backup non contiene tabelle leggibili");
                return;
            }

            ShowBackupTables(tabelle);

            LiveRegion.Update(
                CsvFormatText,
                $"Formato: {formato}, {tabelle.Count} "
                + (tabelle.Count == 1 ? "tabella" : "tabelle"));

            var scelta = PickLikelyTable(tabelle);

            _fillingBackupTables = true;
            try { BackupTable.SelectedIndex = tabelle.ToList().IndexOf(scelta); }
            finally { _fillingBackupTables = false; }

            var riconoscimento = await ApplyBackupTableAsync(path, scelta).ConfigureAwait(true);

            Report($"Backup analizzato: {tabelle.Count} tabelle. Proposta {scelta.Name}: "
                   + $"{riconoscimento}. Controlla la tabella e l'anteprima prima di importare");
        }
        catch (NotSupportedException ex)
        {
            ShowBackupTables([]);

            // Il messaggio dice cosa chiedere a chi ha prodotto il file, e viene
            // pronunciato: un "formato non supportato" lascerebbe l'operatore senza
            // nessuna mossa successiva.
            Report(ex.Message);
        }
        catch (Exception ex)
        {
            ShowBackupTables([]);
            _log.LogError(ex, "Analisi del backup {Percorso} non riuscita", path);
            Report(ContactFileErrors.Describe(ex));
        }
    }

    /// <summary>
    /// Sceglie la tabella che ha più l'aria di essere una rubrica.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Il punteggio è il numero di campi che il riconoscimento automatico saprebbe
    /// riempire, con la colonna del numero che pesa quanto tutte le altre insieme:
    /// senza numero non si importa nulla, quindi una tabella che ce l'ha batte
    /// sempre una che ha solo nomi e indirizzi.
    /// </para>
    /// <para>
    /// <b>Contano anche tre cose che il solo elenco delle colonne non dice</b>, e la
    /// ragione per cui contano è che si sono verificate tutte e tre su una rubrica di
    /// centralino vera:
    /// </para>
    /// <list type="bullet">
    ///   <item><description>
    ///   <b>Un oggetto vuoto o non leggibile non è la rubrica.</b> La vista pubblicata
    ///   per i sistemi esterni univa la rubrica alla segreteria di ciascuna voce, e in
    ///   quell'ente nessuna voce aveva una segreteria: restituiva zero righe su
    ///   duemila. Aveva le colonne giuste e il nome giusto, e veniva proposta per
    ///   prima.
    ///   </description></item>
    ///   <item><description>
    ///   <b>Un profilo riconosciuto vale più di qualunque punteggio</b>: significa che
    ///   la tabella è stata identificata per quello che è, non indovinata dai nomi
    ///   delle colonne.
    ///   </description></item>
    ///   <item><description>
    ///   <b>A parità di tutto, la tabella batte la vista.</b> Una vista filtra, unisce
    ///   o restringe, e sulla rubrica di quell'ente le viste facevano tutte e tre.
    ///   </description></item>
    /// </list>
    /// </remarks>
    private static SqlTableInfo PickLikelyTable(IReadOnlyList<SqlTableInfo> tables)
    {
        SqlTableInfo? migliore = null;
        var punteggioMigliore = int.MinValue;

        foreach (var tabella in tables)
        {
            var punteggio = Punteggio(tabella);

            // A parità di punteggio vince la tabella con più righe: fra "anagrafica"
            // e "anagrafica_storico" la rubrica in uso è quasi sempre la più popolata.
            var vince = punteggio > punteggioMigliore
                        || (punteggio == punteggioMigliore
                            && (tabella.RowCount ?? 0) > (migliore?.RowCount ?? 0));

            if (!vince) continue;

            migliore = tabella;
            punteggioMigliore = punteggio;
        }

        return migliore ?? tables[0];

        static int Punteggio(SqlTableInfo tabella)
        {
            // Non leggibile e vuoto vanno in fondo, e non semplicemente in basso: una
            // proposta sbagliata qui costa un'importazione che non produce nulla e non
            // spiega perche'.
            if (!tabella.IsReadable) return -1000;
            if (tabella.RowCount == 0) return -500;

            if (ContactSourceProfile.IsKnown(tabella.Columns)) return 1000 - (tabella.IsView ? 1 : 0);

            var ipotesi = CsvColumnMapping.Guess(tabella.Columns);

            var punteggio = new[]
            {
                ipotesi.FirstName, ipotesi.LastName, ipotesi.DisplayName,
                ipotesi.Department, ipotesi.Organization, ipotesi.Building,
                ipotesi.Floor, ipotesi.Email, ipotesi.JobTitle,
            }.Count(v => v is not null);

            if (ipotesi.Extension is not null || ipotesi.WorkPhone is not null || ipotesi.MobilePhone is not null)
                punteggio += 10;

            return tabella.IsView ? punteggio * 2 : punteggio * 2 + 1;
        }
    }

    private void ShowBackupTables(IReadOnlyList<SqlTableInfo> tables)
    {
        _backupTables = tables;
        _fillingBackupTables = true;

        try
        {
            BackupTable.Items.Clear();

            foreach (var tabella in tables)
            {
                BackupTable.Items.Add(new ComboBoxItem
                {
                    Content = tabella.Description,
                    Tag = tabella.Name,
                });
            }
        }
        finally
        {
            _fillingBackupTables = false;
        }

        BackupTablePanel.Visibility = tables.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnBackupTableChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_fillingBackupTables) return;
        if (BackupTable.SelectedIndex < 0 || BackupTable.SelectedIndex >= _backupTables.Count) return;

        var path = CsvPath.Text.Trim();
        if (CurrentImport != ImportKind.SqlServer && !File.Exists(path)) return;

        var tabella = _backupTables[BackupTable.SelectedIndex];

        if (CurrentImport == ImportKind.SqlServer)
        {
            FillMappingCombos(tabella.Columns);
            var riconoscimentoServer = ApplyMappingFor(tabella.Columns);

            await RefreshServerPreviewAsync().ConfigureAwait(true);

            Report($"{tabella.Description}. {riconoscimentoServer}");
            return;
        }

        var riconoscimento = await ApplyBackupTableAsync(path, tabella).ConfigureAwait(true);

        Report($"{tabella.Description}. {riconoscimento}");
    }

    /// <summary>Riempie abbinamenti e anteprima per la tabella scelta.</summary>
    /// <param name="path">Percorso del backup.</param>
    /// <param name="table">Tabella scelta.</param>
    /// <returns>Come riferire all'operatore che cosa è stato riconosciuto.</returns>
    private async Task<string> ApplyBackupTableAsync(string path, SqlTableInfo table)
    {
        FillMappingCombos(table.Columns);
        var riconoscimento = ApplyMappingFor(table.Columns);

        var sorgente = BuildBackupSource(path, table.Name);

        await RefreshPreviewAsync((righe, token) => sorgente.PreviewAsync(righe, token)).ConfigureAwait(true);

        return riconoscimento;
    }

    /// <summary>
    /// Log dedicato alla lettura dei backup, preso dal contenitore.
    /// </summary>
    /// <remarks>
    /// Si risolve qui invece di aggiungerlo al costruttore: il registro serve quando
    /// un backup di un ente non si lascia leggere, ed e' un caso che si diagnostica
    /// sul pacchetto di assistenza, non in laboratorio.
    /// </remarks>
    private ILogger<SqlBackupContactSource> BackupLogger
        => _serviceProvider.GetService<ILogger<SqlBackupContactSource>>()
           ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<SqlBackupContactSource>.Instance;

    private SqlBackupContactSource BuildBackupSource(string path, string table)
        => new(path, table, BuildMappingFromUi(), BackupLogger);

    /// <summary>
    /// Popola le caselle di abbinamento con le colonne trovate.
    /// </summary>
    /// <remarks>
    /// La voce "nessuna colonna" è esplicita e prima in elenco: in un menu letto a
    /// voce, "nessuna selezione" e "non usare questo campo" devono essere
    /// distinguibili, altrimenti l'operatore non sa se ha dimenticato qualcosa.
    /// </remarks>
    private void FillMappingCombos(IReadOnlyList<string> headers)
        => FillMappingCombos(headers, headers);

    /// <summary>
    /// Popola le caselle di abbinamento tenendo distinto il valore dall'etichetta.
    /// </summary>
    /// <param name="columns">Identificativi da salvare nella mappatura.</param>
    /// <param name="labels">Come le colonne vanno mostrate e pronunciate.</param>
    /// <remarks>
    /// I due elenchi coincidono quando il file ha i titoli. Senza titoli il valore e'
    /// la posizione e l'etichetta porta un esempio: "Colonna 6, esempio GIULIA" dice
    /// a chi ascolta che cosa contiene quella colonna, cosa che "Colonna 6" da sola
    /// non farebbe.
    /// </remarks>
    private void FillMappingCombos(IReadOnlyList<string> columns, IReadOnlyList<string> labels)
    {
        _fillingMapping = true;

        try
        {
            foreach (var (combo, _) in MappingCombos)
            {
                combo.Items.Clear();
                combo.Items.Add(new ComboBoxItem { Content = "(nessuna colonna)", Tag = null });

                for (var i = 0; i < columns.Count; i++)
                {
                    combo.Items.Add(new ComboBoxItem
                    {
                        Content = i < labels.Count ? labels[i] : columns[i],
                        Tag = columns[i],
                    });
                }

                combo.SelectedIndex = 0;
            }
        }
        finally
        {
            _fillingMapping = false;
        }

        // Adesso c'e' qualcosa da abbinare: il passo compare.
        AggiornaPassi();
    }

    /// <summary>L'operatore ha cambiato idea sulla riga dei titoli: si rianalizza.</summary>
    private async void OnCsvHeaderModeChanged(object sender, RoutedEventArgs e)
    {
        if (_settingHeaderMode) return;

        _csvHeaderModeChosen = true;
        await AnalyzeCsvAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Porta una mappatura a schermo, conservandone le colonne strutturali.
    /// </summary>
    /// <param name="mapping">Mappatura proposta o già salvata.</param>
    private void ApplyMapping(CsvColumnMapping mapping)
    {
        // Chi chiama rifa' l'anteprima subito dopo: le scelte allineate qui non
        // devono chiederne un'altra.
        _fillingMapping = true;

        try
        {
            SelectByTag(MapNumber, mapping.Extension);
            SelectByTag(MapSecondNumber, mapping.WorkPhone);
            SelectByTag(MapRelatedTo, mapping.RelatedTo);
            SelectByTag(MapCategory, mapping.Category);
            SelectByTag(MapFirstName, mapping.FirstName);
            SelectByTag(MapLastName, mapping.LastName);
            SelectByTag(MapDepartment, mapping.Department);
            SelectByTag(MapBuilding, mapping.Building);
            SelectByTag(MapFloor, mapping.Floor);
            SelectByTag(MapNotes, mapping.Notes);
        }
        finally
        {
            _fillingMapping = false;
        }

        _structuralMapping = new CsvColumnMapping
        {
            EntryKey = mapping.EntryKey,
            ShortCodeFlag = mapping.ShortCodeFlag,
            InactiveFlag = mapping.InactiveFlag,
            UpdatedAt = mapping.UpdatedAt,
        };
    }

    /// <summary>
    /// Riconosce il profilo della sorgente e ne applica la mappatura.
    /// </summary>
    /// <param name="columns">Colonne della tabella o del file.</param>
    /// <returns>Come riferire all'operatore che cosa è stato riconosciuto.</returns>
    /// <remarks>
    /// <b>Il profilo si dice, non si applica in silenzio.</b> Riconoscere una rubrica
    /// di gestionale significa abbinare colonne il cui nome non corrisponde al
    /// contenuto — la descrizione dentro un campo che si chiama «iniziali» — e chi
    /// importa deve poterlo verificare nell'anteprima invece di scoprirlo trasferendo
    /// una chiamata.
    /// </remarks>
    private string ApplyMappingFor(IReadOnlyList<string> columns)
    {
        _recognizedProfile = ContactSourceProfile.Recognize(columns);

        ApplyMapping(CsvColumnMapping.Guess(columns));

        if (_recognizedProfile is { } profilo) return $"{profilo.Name}. {profilo.Description}";

        var abbinate = MappingCombos.Count(m => SelectedTag(m.Combo) is not null);
        return $"{abbinate} colonne abbinate automaticamente{ShortCodeColumnNotice()}";
    }

    /// <summary>
    /// Il seguito della frase di riconoscimento, quando la sorgente distingue i
    /// numeri brevi.
    /// </summary>
    /// <remarks>
    /// La colonna dei numeri brevi non ha una casella a schermo, perché è un fatto
    /// della sorgente e non una scelta. Proprio per questo va detta: cambia come le
    /// voci si annunciano e dove finiscono, e l'anteprima lo mostra solo se fra le
    /// prime righe capita un numero breve.
    /// </remarks>
    private string ShortCodeColumnNotice()
        => _structuralMapping.ShortCodeFlag is { } colonna
            ? $", e la colonna «{colonna}» indica i numeri brevi"
            : string.Empty;

    /// <summary>
    /// Compone la mappatura dalle scelte a schermo.
    /// </summary>
    /// <remarks>
    /// <para>
    /// I campi sono quelli che la rubrica dell'ente dichiara, e non uno di piu'. Le
    /// voci che il modello del contatto prevede ma che questa rubrica non ha —
    /// posta elettronica, cellulare, struttura, resa fonetica — restano vuote
    /// all'importazione da file: continuano a esistere perche' le riempiono le altre
    /// sorgenti, il centralino e la directory LDAP.
    /// </para>
    /// <para>
    /// Alle scelte a schermo si aggiungono le colonne strutturali, che non sono a
    /// schermo perche' non sono scelte: vedi <see cref="_structuralMapping"/>.
    /// </para>
    /// </remarks>
    private CsvColumnMapping BuildMappingFromUi() => new()
    {
        Extension = SelectedTag(MapNumber),
        WorkPhone = SelectedTag(MapSecondNumber),
        RelatedTo = SelectedTag(MapRelatedTo),
        Category = SelectedTag(MapCategory),
        FirstName = SelectedTag(MapFirstName),
        LastName = SelectedTag(MapLastName),
        Department = SelectedTag(MapDepartment),
        Building = SelectedTag(MapBuilding),
        Floor = SelectedTag(MapFloor),
        Notes = SelectedTag(MapNotes),

        EntryKey = _structuralMapping.EntryKey,
        ShortCodeFlag = _structuralMapping.ShortCodeFlag,
        InactiveFlag = _structuralMapping.InactiveFlag,
        UpdatedAt = _structuralMapping.UpdatedAt,
    };

    private CsvContactSource BuildCsvSource(string path)
    {
        var abbinamento = _isBlindPhoneExport ? ContactCsvExport.CompleteMapping(BuildMappingFromUi()) : BuildMappingFromUi();

        return new(path,
                   abbinamento with { PersonalFieldColumns = ColonneDeiCampi(abbinamento) },
                   logger: _csvLogger,
                   hasHeaderRecord: CsvNoHeader.IsChecked != true);
    }

    // -----------------------------------------------------------------------
    // Colonne che diventano campi della rubrica personale (D22)
    // -----------------------------------------------------------------------

    /// <summary>I titoli delle colonne del file analizzato.</summary>
    private IReadOnlyList<string>? _csvColumns;

    /// <summary>La casella della rubrica personale si sta spuntando dal codice, non dall'operatore.</summary>
    private bool _allineandoLaRubricaPersonale;

    /// <summary>L'elenco dei campi da dare all'importazione, solo se va nella rubrica personale.</summary>
    private IReadOnlyList<PersonalFieldDefinition>? CampiPerLImportazione()
        => ImportsIntoPersonalBook ? [.. _campiPersonali] : null;

    /// <summary>
    /// Le colonne del file che, importate nella rubrica personale, diventano campi; nessuna
    /// per la rubrica dell'ente e per un file senza riga dei titoli.
    /// </summary>
    private IReadOnlyList<PersonalFieldColumn> ColonneDeiCampi(CsvColumnMapping abbinamento)
    {
        if (CampiPerLImportazione() is not { } campi) return [];

        if (CurrentImport == ImportKind.Encrypted)
        {
            return _encryptedCsv is { } csv
                ? ContactCsvExport.PersonalFieldColumns(
                    ContactCsvExport.HeadersOf(() => new MemoryStream(csv, writable: false)),
                    ContactCsvExport.ReadMapping,
                    campi)
                : [];
        }

        if (CsvNoHeader.IsChecked == true || _csvColumns is not { } colonne) return [];

        return ContactCsvExport.PersonalFieldColumns(colonne, abbinamento, campi);
    }

    /// <summary>
    /// Che cosa dire delle colonne che diventeranno campi: prima di importare si deve
    /// sapere che cosa entrerà, non scoprirlo aprendo un contatto. Vuoto se non ce ne sono.
    /// </summary>
    private string ConAvvisoDeiCampi()
    {
        var abbinamento = _isBlindPhoneExport ? ContactCsvExport.CompleteMapping(BuildMappingFromUi()) : BuildMappingFromUi();
        var nomi = ColonneDeiCampi(abbinamento).Select(c => c.Column.Trim()).ToList();

        return nomi.Count switch
        {
            0 => string.Empty,
            1 => $". La colonna {nomi[0]} diventera' un campo dei contatti personali",
            _ => $". Le colonne {string.Join(", ", nomi.Take(nomi.Count - 1))} e {nomi[^1]} "
                 + "diventeranno campi dei contatti personali",
        };
    }

    /// <summary>
    /// Mostra le prime voci come verrebbero importate.
    /// </summary>
    /// <remarks>
    /// Il testo è composto in righe leggibili una per una con le frecce, non in una
    /// tabella: chi non vede controlla l'anteprima ascoltandola in sequenza, e una
    /// griglia richiederebbe di navigare cella per cella per ricostruire ogni voce.
    /// </remarks>
    private async Task RefreshPreviewAsync(
        Func<int, CancellationToken, Task<IReadOnlyList<Contact>>> preview5)
    {
        // Con l'anteprima che segue gli abbinamenti, due letture possono incrociarsi:
        // scrive solo l'ultima chiesta, altrimenti una lettura lenta partita prima
        // rimetterebbe a schermo l'abbinamento appena cambiato.
        var turno = ++_previewTurn;

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var preview = await preview5(5, timeout.Token).ConfigureAwait(true);

            if (turno != _previewTurn) return;

            if (preview.Count == 0)
            {
                PreviewText.Text =
                    "Nessuna voce importabile. Verifica di aver abbinato la colonna del numero: "
                    + "le righe senza numero vengono ignorate.";
                return;
            }

            PreviewText.Text = string.Join(Environment.NewLine, preview.Select(PreviewLine));
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Anteprima del file CSV non riuscita");
            if (turno == _previewTurn) PreviewText.Text = "Anteprima non disponibile.";
        }
    }

    /// <summary>Ultima anteprima chiesta: le precedenti non scrivono più.</summary>
    private int _previewTurn;

    /// <summary>
    /// Una riga dell'anteprima: la voce, il numero e il secondo numero se c'è.
    /// </summary>
    /// <remarks>
    /// <b>Il secondo numero mancava</b>, e l'anteprima è il punto in cui chi importa
    /// controlla gli abbinamenti: chi sceglieva la colonna «Telefono» come secondo
    /// numero non la ritrovava qui, e non aveva modo di sapere se la scelta fosse
    /// stata presa.
    /// </remarks>
    private static string PreviewLine(Contact contact, int index)
    {
        var riga = $"{index + 1}. {contact.FullSpeechDescription} - numero {contact.PrimaryNumber}";

        return contact.OtherNumbers.Count > 0
            ? $"{riga}, secondo numero {string.Join(", ", contact.OtherNumbers)}"
            : riga;
    }

    /// <summary>
    /// Ritarda la nuova anteprima dopo un cambio di abbinamento.
    /// </summary>
    /// <remarks>
    /// Una casella chiusa cambia scelta a ogni freccia: chi scorre le colonne
    /// ascoltandole ne attraversa dieci prima di fermarsi, e rileggere il file — o
    /// interrogare il server — a ogni passaggio sarebbe lavoro buttato.
    /// </remarks>
    private readonly DispatcherTimer _mappingPreviewTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };

    /// <summary>
    /// Le caselle si stanno riempiendo o allineando dal codice, non dall'operatore.
    /// </summary>
    private bool _fillingMapping;

    /// <summary>
    /// L'operatore ha cambiato un abbinamento: l'anteprima lo segue.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Prima l'anteprima restava quella dell'analisi.</b> La scheda promette che
    /// «l'anteprima mostra come verranno importate le voci», ma un abbinamento
    /// corretto a mano non la toccava: l'importazione usava la scelta nuova e
    /// l'anteprima continuava a mostrare quella vecchia. Chi controlla ascoltando non
    /// ha altro modo di verificare la propria scelta.
    /// </para>
    /// </remarks>
    private void OnMappingSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_fillingMapping) return;

        _mappingPreviewTimer.Stop();
        _mappingPreviewTimer.Start();
    }

    private async void OnMappingPreviewTick(object? sender, EventArgs e)
    {
        _mappingPreviewTimer.Stop();

        try
        {
            await RefreshPreviewForMappingAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Aggiornamento dell'anteprima dopo un cambio di abbinamento non riuscito");
            PreviewText.Text = "Anteprima non disponibile.";
        }
    }

    /// <summary>
    /// Rifà l'anteprima con gli abbinamenti a schermo, dalla provenienza preparata.
    /// </summary>
    private async Task RefreshPreviewForMappingAsync()
    {
        if (MapNumber.Items.Count == 0) return;

        switch (CurrentImport)
        {
            case ImportKind.SqlServer:
                if (string.IsNullOrWhiteSpace(CurrentSqlServerSettings().Table)) return;

                await RefreshServerPreviewAsync().ConfigureAwait(true);
                return;

            case ImportKind.Csv or ImportKind.Backup:
                // Un percorso scritto e non ancora analizzato non ha niente a che
                // vedere con le caselle a schermo, che vengono dal file precedente.
                if (IsCsvPathPending) return;

                var path = CsvPath.Text.Trim();
                if (!File.Exists(path)) return;

                if (CurrentImport == ImportKind.Csv)
                {
                    var csv = BuildCsvSource(path);
                    await RefreshPreviewAsync((righe, token) => csv.PreviewAsync(righe, token)).ConfigureAwait(true);
                    return;
                }

                if (BackupTable.SelectedIndex < 0 || BackupTable.SelectedIndex >= _backupTables.Count) return;

                var backup = BuildBackupSource(path, _backupTables[BackupTable.SelectedIndex].Name);
                await RefreshPreviewAsync((righe, token) => backup.PreviewAsync(righe, token)).ConfigureAwait(true);
                return;
        }
    }

    /// <summary>
    /// Importa adesso quello che è a schermo, da qualunque provenienza arrivi.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il pulsante presumeva un file.</b> Con la rubrica collegata a un server non
    /// c'è nessun percorso da controllare, e il primo controllo rispondeva «Scegli
    /// prima un file da importare» a chi si era appena collegato, aveva scelto la
    /// tabella e aveva controllato l'anteprima. Il messaggio non era solo inutile: era
    /// fuorviante, perché indicava un campo che in quella modalità non va compilato.
    /// </para>
    /// <para>
    /// <b>Questo pulsante e «Riallinea adesso» non fanno la stessa cosa</b>, e la
    /// differenza va detta perché sono uno accanto all'altro. Questo importa la
    /// configurazione che si vede a schermo, anche se non è ancora stata salvata: è
    /// quello che serve subito dopo aver controllato l'anteprima. «Riallinea adesso»
    /// rifà il riallineamento con la configurazione salvata, cioè quella che userà
    /// anche il riallineamento periodico.
    /// </para>
    /// </remarks>
    private async void OnImportCsvClick(object sender, RoutedEventArgs e)
    {
        // Directory e Outlook non passano dall'abbinamento delle colonne: i loro
        // campi hanno gia' un nome, e la casella del numero resta vuota di proposito.
        var conColonne = CurrentImport is ImportKind.Csv or ImportKind.Backup or ImportKind.SqlServer;

        if (SelectedContactsMode() == ContactsMode.LocalFile
            && (CurrentImport is ImportKind.Csv or ImportKind.Backup or ImportKind.Encrypted)
            && IsCsvPathPending)
        {
            // Un percorso scritto e non ancora analizzato: con il tasto di accesso il
            // fuoco non lascia la casella, e l'analisi non partirebbe. Si analizza e ci
            // si ferma, perche' l'anteprima va ascoltata prima di importare.
            await AnalyzeTypedPathAsync().ConfigureAwait(true);
            return;
        }

        if (CurrentImport == ImportKind.Encrypted && _encryptedCsv is null)
        {
            // La password e' stata chiusa senza aprire il file, oppure la rubrica e'
            // gia' stata importata e il suo contenuto in chiaro dimenticato: si chiede
            // di nuovo, e ci si ferma all'anteprima come la prima volta.
            await AnalyzeCsvAsync().ConfigureAwait(true);
            return;
        }

        if (conColonne && MapNumber.Items.Count == 0)
        {
            // Non c'e' ancora niente da abbinare: il motivo e' la provenienza, non la
            // colonna del numero, che a schermo non c'e' nemmeno.
            ReportNothingPrepared();
            return;
        }

        if (conColonne && SelectedTag(MapNumber) is null)
        {
            // Senza numero un contatto non serve a un centralino, e importarne
            // migliaia di inutilizzabili riempirebbe i risultati di ricerca. Il
            // controllo viene prima di quelli sulla provenienza perche' vale per
            // tutte e tre.
            Report("Abbina la colonna del numero: senza, non c'e' nulla da importare");
            MapNumber.Focus();
            return;
        }

        var sorgente = BuildSourceFromUi();
        if (sorgente is null) return;

        ImportCsvButton.IsEnabled = false;
        Report("Importazione in corso");

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));

            // La lettura di una tabella di server o di backup e' sincrona sotto:
            // portarla fuori dal filo dell'interfaccia evita che la finestra smetta di
            // rispondere allo screen reader per tutta la durata dell'importazione.
            var contacts = await Task.Run(
                () => sorgente.LoadAsync(timeout.Token), timeout.Token).ConfigureAwait(true);

            if (contacts.Count == 0)
            {
                Report(CurrentImport switch
                {
                    ImportKind.Csv => "Nessun contatto con numero telefonico trovato nel file",
                    ImportKind.Encrypted => "Nessun contatto con numero telefonico trovato nella rubrica cifrata",
                    ImportKind.Ldap => "Nessun contatto con numero telefonico trovato nella directory",
                    ImportKind.Outlook => "Nessun contatto con numero telefonico trovato in Outlook",
                    _ => "Nessun contatto con numero telefonico trovato nella tabella scelta",
                });
                return;
            }

            if (ImportsIntoPersonalBook && _contacts is IPersonalContactBook rubricaPersonale)
            {
                // Nella rubrica personale, senza doppioni e senza sostituire niente: i
                // personali si cancellano solo uno per uno (D11).
                var esito = await rubricaPersonale.AddPersonalAsync(contacts, timeout.Token).ConfigureAwait(true);
                var totale = await _contacts.CountAsync(timeout.Token).ConfigureAwait(true);

                // L'elenco dei colleghi viaggia con il file, non con la rubrica in cui
                // entrano le voci: arriva anche quando vanno nella rubrica personale.
                var colleghiPersonali = CurrentImport == ImportKind.Encrypted ? ImportaIColleghi() : string.Empty;

                Report(PersonalContacts.ImportOutcome(esito.Added, esito.AlreadyPresent, totale) + colleghiPersonali);

                if (CurrentImport == ImportKind.Encrypted) ForgetEncryptedContacts();

                await RefreshContactCountAsync().ConfigureAwait(true);
                return;
            }

            var written = await _contactsSync
                .WriteAsync(sorgente, contacts, ReplaceExisting.IsChecked == true, timeout.Token)
                .ConfigureAwait(true);

            var total = await _contacts.CountAsync(timeout.Token).ConfigureAwait(true);

            var colleghi = CurrentImport == ImportKind.Encrypted ? ImportaIColleghi() : string.Empty;

            Report($"Importati {ContactsSyncService.Describe(contacts)}. In rubrica ci sono {total} voci{colleghi}");

            // Importata, la rubrica cifrata non deve restare in chiaro nella memoria
            // delle impostazioni: per importarla di nuovo si richiede la password.
            if (CurrentImport == ImportKind.Encrypted) ForgetEncryptedContacts();

            await RefreshContactCountAsync().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            Report("Importazione interrotta: la rubrica e' troppo grande o non risponde");
        }
        catch (SqlException ex)
        {
            _log.LogError(ex, "Importazione della rubrica dal server non riuscita");
            Report(SqlServerContactSource.DescribeSqlFailure(ex));
        }
        catch (Exception ex) when (CurrentImport == ImportKind.Ldap)
        {
            _log.LogError(ex, "Importazione della rubrica dalla directory non riuscita");
            Report(LdapContactSource.DescribeFailure(ex, ContactsSyncService.ToLdapOptions(CurrentLdapSettings())));
        }
        catch (Exception ex) when (CurrentImport == ImportKind.Outlook)
        {
            _log.LogError(ex, "Importazione dei contatti di Outlook non riuscita");
            Report(OutlookContactSource.DescribeFailure(ex));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Importazione della rubrica non riuscita");
            Report(ContactFileErrors.Describe(ex));
        }
        finally
        {
            ImportCsvButton.IsEnabled = true;
        }
    }

    /// <summary>
    /// Dice che cosa preparare quando non è stato preparato niente, e porta il fuoco
    /// dove si comincia.
    /// </summary>
    /// <remarks>
    /// Segue la provenienza scelta in cima alla scheda: a chi ha scelto il server,
    /// «scegli prima un file» indicava un campo che in quella modalità non va
    /// compilato.
    /// </remarks>
    private void ReportNothingPrepared()
    {
        switch (SelectedContactsMode())
        {
            case ContactsMode.SqlServer:
                Report("Collegati prima al server e scegli la tabella da importare");
                SqlServerConnectButton.Focus();
                break;

            case ContactsMode.Ldap:
                Report("Chiedi prima i contatti alla directory");
                LdapTestButton.Focus();
                break;

            case ContactsMode.Outlook:
                Report("Leggi prima i contatti di Outlook");
                OutlookTestButton.Focus();
                break;

            default:
                Report("Scegli prima un file da importare");
                CsvPath.Focus();
                break;
        }
    }

    /// <summary>
    /// Costruisce la sorgente corrispondente a ciò che è a schermo.
    /// </summary>
    /// <returns>
    /// La sorgente, oppure <c>null</c> se manca qualcosa: in quel caso il motivo è già
    /// stato riferito e il fuoco spostato dove si rimedia.
    /// </returns>
    private IContactSource? BuildSourceFromUi()
    {
        if (CurrentImport == ImportKind.SqlServer)
        {
            if (IsSqlServerDatabaseChanged)
            {
                // Le tabelle a schermo sono di un'altra banca dati: dirlo, invece di
                // «scegli la tabella», manda a fare la cosa giusta.
                Report($"La banca dati e' cambiata: collegati di nuovo per leggere le tabelle di {SqlServerDatabase.Text.Trim()}");
                SqlServerConnectButton.Focus();
                return null;
            }

            var collegamento = CurrentSqlServerSettings();

            if (string.IsNullOrWhiteSpace(collegamento.Table))
            {
                Report("Scegli prima la tabella del server da importare");
                BackupTable.Focus();
                return null;
            }

            return _contactsSync.BuildSource(collegamento);
        }

        if (CurrentImport == ImportKind.Ldap) return _contactsSync.BuildLdapSource(CurrentLdapSettings());
        if (CurrentImport == ImportKind.Outlook) return _contactsSync.BuildOutlookSource(CurrentOutlookSettings());

        if (CurrentImport == ImportKind.Encrypted)
        {
            if (_encryptedCsv is null || _encryptedPath is null)
            {
                Report("Apri prima la rubrica cifrata, con la sua password");
                CsvPath.Focus();
                return null;
            }

            return ContactExport.EncryptedSource(_encryptedCsv, _encryptedPath, _csvLogger, CampiPerLImportazione());
        }

        var path = CsvPath.Text.Trim();

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            Report("Scegli prima un file da importare");
            CsvPath.Focus();
            return null;
        }

        if (!IsBackupSelected) return BuildCsvSource(path);

        if (BackupTable.SelectedIndex < 0)
        {
            Report("Scegli prima la tabella del backup da importare");
            BackupTable.Focus();
            return null;
        }

        return BuildBackupSource(path, _backupTables[BackupTable.SelectedIndex].Name);
    }

    // -----------------------------------------------------------------------
    // Rubrica cifrata di BlindPhone: apertura per l'importazione
    // -----------------------------------------------------------------------

    /// <summary>Il CSV della rubrica cifrata aperta, finché non la si importa o si cambia file.</summary>
    /// <remarks>
    /// Tenuto in un vettore di byte e non in una stringa perché si possa azzerare: vedi
    /// <see cref="ForgetEncryptedContacts"/>.
    /// </remarks>
    private byte[]? _encryptedCsv;

    /// <summary>Il file da cui viene <see cref="_encryptedCsv"/>.</summary>
    private string? _encryptedPath;

    /// <summary>
    /// L'elenco dei colleghi della rubrica cifrata aperta, se il file lo porta; si
    /// dimentica con il CSV.
    /// </summary>
    private string? _encryptedColleagues;

    /// <summary>Quanti colleghi porta la rubrica cifrata aperta.</summary>
    private int ColleaguesInFile => ColleagueRoster.Parse(_encryptedColleagues).Count;

    /// <summary>Quanti colleghi ha adesso l'elenco della scheda Colleghi.</summary>
    private int ColleaguesHere => ColleagueRoster.Parse(ColleaguesMonitored.Text).Count;

    /// <summary>
    /// Mostra la casella dell'elenco dei colleghi quando la rubrica cifrata aperta lo
    /// porta, e ne scrive l'effetto.
    /// </summary>
    /// <param name="preset">
    /// Se spuntarla secondo la regola di partenza (E3): solo quando si apre un file, non
    /// a ogni ridisegno dei passi, che cancellerebbe la scelta dell'operatore.
    /// </param>
    /// <remarks>
    /// Modalità E di docs/ANALISI-ELENCO-COLLEGHI-CLOUD.md, §13.5. Spuntata di partenza
    /// solo dove la postazione non ha ancora un elenco: l'elenco del file prende il posto
    /// di quello che c'è (E2), e sostituirlo resta una scelta deliberata.
    /// </remarks>
    private void AggiornaColleghiDaImportare(bool preset = false)
    {
        // Durante InitializeComponent la casella puo' non esserci ancora.
        if (ImportColleagues is null || ImportColleaguesText is null || ColleaguesMonitored is null) return;

        var nelFile = ColleaguesInFile;
        var visibile = nelFile > 0
                       && CurrentImport == ImportKind.Encrypted
                       && SelectedContactsMode() == ContactsMode.LocalFile;

        ImportColleagues.Visibility = visibile ? Visibility.Visible : Visibility.Collapsed;
        ImportColleaguesText.Visibility = ImportColleagues.Visibility;

        if (!visibile) return;

        var qui = ColleaguesHere;

        if (preset)
        {
            _aggiornandoIColleghi = true;
            try { ImportColleagues.IsChecked = qui == 0; }
            finally { _aggiornandoIColleghi = false; }
        }

        var etichetta = ColleaguesImportTexts.CheckBoxLabel(nelFile);
        var effetto = ColleaguesImportTexts.Effect(nelFile, qui, ImportColleagues.IsChecked == true);

        ImportColleagues.Content = etichetta;
        System.Windows.Automation.AutomationProperties.SetName(ImportColleagues, etichetta);
        System.Windows.Automation.AutomationProperties.SetHelpText(ImportColleagues, effetto);
        ImportColleaguesText.Text = effetto;
    }

    /// <summary>Se si sta spuntando la casella dei colleghi da qui, e non per mano dell'operatore.</summary>
    private bool _aggiornandoIColleghi;

    private void OnImportColleaguesChanged(object sender, RoutedEventArgs e)
    {
        if (_aggiornandoIColleghi) return;

        AggiornaColleghiDaImportare();

        // Chi la cambia sente che cosa ha scelto: il testo accanto non si raggiunge con
        // Tab, e quanti interni si perdono va detto prima di Importa, non dopo.
        if (ImportColleaguesText.Visibility == Visibility.Visible) Report(ImportColleaguesText.Text);
    }

    /// <summary>
    /// Mette l'elenco dei colleghi della rubrica cifrata al posto di quello della
    /// postazione, se la casella è spuntata, e dice che cosa è successo.
    /// </summary>
    /// <returns>Che cosa aggiungere all'esito dell'importazione; niente se l'elenco non c'era o non era scelto.</returns>
    /// <remarks>
    /// <para>
    /// <b>Si salva subito</b>, come i contatti, che entrano nell'archivio senza aspettare
    /// il pulsante Salva: chiudere poi il pannello senza salvare non deve togliere
    /// l'elenco appena importato insieme alla rubrica. Il salvataggio arriva alla
    /// finestra principale come ogni altro, e la sezione dei colleghi si ridisegna senza
    /// riavvio.
    /// </para>
    /// <para>
    /// Si scrive anche nella scheda Colleghi, così un Salva successivo salva lo stesso
    /// elenco invece di quello di prima. Nel registro finisce quanti colleghi, mai quali.
    /// </para>
    /// </remarks>
    private string ImportaIColleghi()
    {
        if (ImportColleagues.Visibility != Visibility.Visible || ImportColleagues.IsChecked != true) return string.Empty;

        var elenco = ColleagueRoster.Parse(_encryptedColleagues);
        if (elenco.Count == 0) return string.Empty;

        var prima = ColleaguesHere;
        var testo = ColleagueRoster.Format(elenco);
        var attuali = _settingsService.Current;

        if (!_settingsService.Save(attuali with { Colleagues = attuali.Colleagues with { Monitored = testo } }))
        {
            _log.LogWarning("Elenco dei colleghi della rubrica cifrata non salvato");
            return ColleaguesImportTexts.NotSaved;
        }

        ColleaguesMonitored.Text = testo;
        UpdateColleaguesSourceText();

        _log.LogInformation(
            "Elenco dei colleghi importato dalla rubrica cifrata: {Colleghi} colleghi, al posto di {Prima}",
            elenco.Count,
            prima);

        return ColleaguesImportTexts.Outcome(elenco.Count, prima);
    }

    /// <summary>
    /// Controlla la rubrica cifrata, chiede la password e mostra l'anteprima.
    /// </summary>
    /// <param name="path">Percorso del file.</param>
    /// <remarks>
    /// <para>
    /// <b>Il file si controlla prima di chiedere la password.</b> Una versione più
    /// recente o un file troncato lo si dice subito: chiedere la password per poi
    /// rispondere che il file è guasto farebbe pensare a una password sbagliata.
    /// </para>
    /// <para>
    /// <b>Niente abbinamento delle colonne.</b> Il file l'ha scritto BlindPhone, e i
    /// titoli sono quelli dell'esportazione: il passo si salta, e dopo la password si
    /// arriva direttamente all'anteprima.
    /// </para>
    /// </remarks>
    private async Task OpenEncryptedContactsAsync(string path)
    {
        ShowBackupTables([]);
        SvuotaAbbinamento();
        CurrentImport = ImportKind.Encrypted;

        // SvuotaAbbinamento dimentica il percorso analizzato: questo lo e'.
        _analyzedPath = path;

        byte[] contenuto;

        try
        {
            contenuto = EncryptedContactFile.Read(path);
            EncryptedContactFile.Inspect(contenuto);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Rubrica cifrata non leggibile: {File}", Path.GetFileName(path));
            LiveRegion.Update(CsvFormatText, "Formato: rubrica cifrata di BlindPhone");
            Report(ContactFileErrors.Describe(ex));
            return;
        }

        LiveRegion.Update(CsvFormatText, "Formato: rubrica cifrata di BlindPhone, protetta da password");

        // L'analisi puo' partire uscendo dalla casella del percorso: la finestra della
        // password si apre dopo che lo spostamento del fuoco e' finito, non nel mezzo.
        await Dispatcher.Yield(DispatcherPriority.Input);

        var finestra = new ContactsPasswordWindow(path, contenuto, _announcer) { Owner = this };

        if (finestra.ShowDialog() != true || finestra.Csv is not { } csv)
        {
            Report("Rubrica cifrata non aperta: senza la password non si importa. "
                   + "Per riprovare premi Importa la rubrica");
            return;
        }

        _encryptedCsv = csv;
        _encryptedPath = path;
        _encryptedColleagues = finestra.Colleagues;

        AggiornaColleghiDaImportare(preset: true);

        var personale = AllineaLaRubricaPersonale(
            ContactCsvExport.IsPersonalBookExport(() => new MemoryStream(csv, writable: false)));

        var sorgente = ContactExport.EncryptedSource(csv, path, _csvLogger, CampiPerLImportazione());
        await RefreshPreviewAsync((righe, token) => sorgente.PreviewAsync(righe, token)).ConfigureAwait(true);

        var colleghi = ColleaguesImportTexts.OnOpen(ColleaguesInFile, ColleaguesHere);

        Report($"Rubrica cifrata aperta{personale}{ConAvvisoDeiCampi()}{colleghi}. Controlla l'anteprima prima di importare");
    }

    /// <summary>Azzera e dimentica il contenuto in chiaro della rubrica cifrata aperta.</summary>
    /// <remarks>
    /// Le voci lette restano in memoria come stringhe, che non si possono azzerare:
    /// quello che si può fare è non tenere anche l'intero file decifrato più del
    /// necessario.
    /// </remarks>
    private void ForgetEncryptedContacts()
    {
        if (_encryptedCsv is { } csv) System.Security.Cryptography.CryptographicOperations.ZeroMemory(csv);

        _encryptedCsv = null;
        _encryptedPath = null;
        _encryptedColleagues = null;

        AggiornaColleghiDaImportare();
    }

    // -----------------------------------------------------------------------
    // Esportazione della rubrica
    // -----------------------------------------------------------------------

    /// <summary>
    /// Esporta tutta la rubrica, cifrata o in chiaro, dopo aver chiesto come e dove.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il pulsante segue il blocco della scheda Rubrica</b>: chi non può modificare
    /// la rubrica non può nemmeno portarsela via. Le decisioni sono in
    /// docs/ANALISI-ESPORTAZIONE-RUBRICA.md.
    /// </para>
    /// <para>
    /// <b>Il file in chiaro chiede una conferma in più</b>, che dice quante voci escono
    /// senza protezione, e un'altra ancora se la cartella è in rete o sincronizzata con
    /// OneDrive: il file cifrato in quelle cartelle resta illeggibile, quello in chiaro
    /// no.
    /// </para>
    /// <para>
    /// Nel registro diagnostico finiscono il numero delle voci, la forma e il nome del
    /// file, mai il percorso, il contenuto o la password.
    /// </para>
    /// </remarks>
    private async void OnExportContactsClick(object sender, RoutedEventArgs e)
    {
        int totale;

        try
        {
            totale = await _contacts.CountAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Conteggio della rubrica per l'esportazione non riuscito");
            Report("La rubrica non si lascia leggere: esportazione non possibile");
            return;
        }

        if (totale == 0)
        {
            Report("La rubrica e' vuota: non c'e' niente da esportare");
            return;
        }

        var personali = await ContaPersonaliAsync().ConfigureAwait(true);

        // L'elenco dei colleghi e' quello in uso, cioe' quello salvato: una modifica
        // ancora da salvare nella scheda Colleghi non parte, perche' il file deve dire
        // quello che la postazione sta usando (modalita' E di
        // docs/ANALISI-ELENCO-COLLEGHI-CLOUD.md, §13.4).
        var elencoColleghi = _settingsService.Current.Colleagues.Monitored;
        var colleghi = ColleagueRoster.Parse(elencoColleghi).Count;

        var scelta = new ExportContactsWindow(totale, _announcer, personali, colleghi) { Owner = this };

        if (scelta.ShowDialog() != true)
        {
            Report("Esportazione annullata");
            return;
        }

        var cifrata = scelta.Encrypted;
        var soloPersonali = scelta.OnlyPersonal;

        if (!cifrata)
        {
            var conferma = MessageBox.Show(
                this,
                $"Stai per esportare {scelta.SelectedCount} voci con nomi e numeri.\n\n"
                + "Il file non e' protetto: chi lo apre legge tutto.\n\nProcedere?",
                "Esporta la rubrica in chiaro",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (conferma != MessageBoxResult.Yes)
            {
                Report("Esportazione annullata");
                return;
            }
        }

        var estensione = cifrata ? EncryptedContactFile.Extension : ".csv";

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = cifrata ? "Salva la rubrica cifrata" : "Salva la rubrica in chiaro",
            FileName = soloPersonali
                ? $"Rubrica personale BlindPhone {DateTime.Now:yyyy-MM-dd}{estensione}"
                : $"Rubrica BlindPhone {DateTime.Now:yyyy-MM-dd}{estensione}",
            DefaultExt = estensione,
            AddExtension = true,
            OverwritePrompt = true,
            Filter = cifrata
                ? $"Rubrica cifrata di BlindPhone (*{estensione})|*{estensione}"
                : "File CSV (*.csv)|*.csv",
        };

        if (dialog.ShowDialog(this) != true)
        {
            Report("Esportazione annullata");
            return;
        }

        var percorso = dialog.FileName;

        if (!cifrata && SharedFolderWarning(percorso) is { } avviso)
        {
            var risposta = MessageBox.Show(
                this,
                $"{avviso}\n\nSalvare comunque il file in chiaro in questa cartella?",
                "Esporta la rubrica in chiaro",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (risposta != MessageBoxResult.Yes)
            {
                Report("Esportazione annullata");
                return;
            }
        }

        ExportContactsButton.IsEnabled = false;
        Report("Esportazione in corso");

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));

            var campi = _campiPersonali.ToList();

            var conColleghi = scelta.IncludesColleagues ? elencoColleghi : null;

            var esito = await Task.Run(
                () => ContactExport.ExportAsync(
                    _contacts, percorso, scelta.Password, timeout.Token, soloPersonali, campi, conColleghi),
                timeout.Token).ConfigureAwait(true);

            // Quanti colleghi, mai quali: i nomi del personale non vanno nel registro.
            _log.LogInformation(
                "Rubrica esportata: {Voci} voci{Quali}, {Colleghi} colleghi, {Forma}, file {File}",
                esito.Count,
                soloPersonali ? " della rubrica personale" : string.Empty,
                esito.Colleagues,
                esito.Encrypted ? "cifrata" : "in chiaro",
                Path.GetFileName(percorso));

            var eColleghi = esito.Colleagues switch
            {
                0 => string.Empty,
                1 => " e l'elenco dei colleghi, un interno,",
                _ => $" e l'elenco dei colleghi, {esito.Colleagues} interni,",
            };

            Report(esito.Encrypted
                ? $"Rubrica esportata: {esito.Count} voci{eColleghi} nel file cifrato {Path.GetFileName(percorso)}. "
                  + "Comunica la password per un'altra via, mai insieme al file"
                : $"Rubrica esportata: {esito.Count} voci nel file {Path.GetFileName(percorso)}, in chiaro");
        }
        catch (OperationCanceledException)
        {
            Report("Esportazione interrotta: la rubrica non risponde");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Esportazione della rubrica non riuscita: {File}", Path.GetFileName(percorso));
            Report(ContactFileErrors.DescribeWrite(ex));
        }
        finally
        {
            ExportContactsButton.IsEnabled = true;
        }
    }

    /// <summary>
    /// L'avviso per un file in chiaro salvato dove lo leggono anche altri, oppure
    /// <c>null</c>.
    /// </summary>
    /// <param name="path">Percorso scelto.</param>
    /// <remarks>
    /// Le cartelle di rete le riconosce <see cref="ProtectedLocation.IsLocalPath"/>;
    /// quelle sincronizzate con OneDrive si riconoscono dalle variabili d'ambiente che
    /// OneDrive scrive per ogni account collegato. Su molte installazioni di Microsoft
    /// 365 la cartella Documenti è fra queste, senza che l'operatore lo sappia.
    /// </remarks>
    internal static string? SharedFolderWarning(string path)
    {
        if (!ProtectedLocation.IsLocalPath(path))
        {
            return "La cartella scelta e' in rete: il file sara' leggibile da chi accede alla cartella.";
        }

        string completo;
        try { completo = Path.GetFullPath(path); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }

        foreach (var variabile in new[] { "OneDrive", "OneDriveCommercial", "OneDriveConsumer" })
        {
            var cartella = Environment.GetEnvironmentVariable(variabile);
            if (string.IsNullOrWhiteSpace(cartella)) continue;

            var radice = Path.TrimEndingDirectorySeparator(cartella.Trim()) + Path.DirectorySeparatorChar;

            if (completo.StartsWith(radice, StringComparison.OrdinalIgnoreCase))
            {
                return "La cartella scelta e' sincronizzata con OneDrive: il file finira' anche nel cloud, "
                       + "e sara' leggibile da chi ha accesso a quello spazio.";
            }
        }

        return null;
    }

    private async void OnClearContactsClick(object sender, RoutedEventArgs e)
    {
        // Cancellare la rubrica e' irreversibile e toglie all'operatore la
        // possibilita' di trasferire per nome: la conferma e' obbligatoria, e la
        // finestra dice quanti contatti sta per eliminare.
        var total = await _contacts.CountAsync(CancellationToken.None).ConfigureAwait(true);
        var personali = await ContaPersonaliAsync().ConfigureAwait(true);
        var daEliminare = total - personali;

        if (total == 0)
        {
            Report("La rubrica e' gia' vuota");
            return;
        }

        // I CONTATTI PERSONALI RESTANO (D12 di docs/ANALISI-RUBRICA-PERSONALE.md). La
        // rubrica dell'ente torna con il riallineamento, quella personale non la
        // ricarica nessuno: si cancellano uno per uno dalla rubrica.
        if (daEliminare <= 0)
        {
            Report(personali == 1
                ? "In rubrica c'e' solo un contatto personale, che non si elimina da qui: si elimina dalla rubrica"
                : $"In rubrica ci sono solo i {personali} contatti personali, che non si eliminano da qui: "
                  + "si eliminano uno per uno dalla rubrica");
            return;
        }

        var restano = personali switch
        {
            0 => string.Empty,
            1 => "Il contatto della rubrica personale resta.\n\n",
            _ => $"I {personali} contatti della rubrica personale restano.\n\n",
        };

        var answer = MessageBox.Show(
            this,
            $"Stai per eliminare {daEliminare} contatti dalla rubrica locale.\n\n"
            + restano
            + "I contatti del centralino verranno ricaricati al prossimo avvio, "
            + "quelli importati da file no.\n\nProcedere?",
            "Svuota la rubrica",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (answer != MessageBoxResult.Yes)
        {
            Report("Operazione annullata");
            return;
        }

        var removed = _contacts is IPersonalContactBook rubricaPersonale
            ? await rubricaPersonale.ClearAllButPersonalAsync(CancellationToken.None).ConfigureAwait(true)
            : await _contacts.ClearAsync(null, CancellationToken.None).ConfigureAwait(true);

        Report(personali > 0
            ? $"Rimossi {removed} contatti. La rubrica personale e' rimasta"
            : $"Rimossi {removed} contatti");
        await RefreshContactCountAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Quanti contatti ha la rubrica personale; zero se l'archivio non la conosce o non risponde.
    /// </summary>
    private async Task<int> ContaPersonaliAsync()
    {
        if (_contacts is not IPersonalContactBook rubricaPersonale) return 0;

        try
        {
            return await rubricaPersonale.CountPersonalAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Conteggio dei contatti personali non riuscito");
            return 0;
        }
    }

    private async Task RefreshContactCountAsync()
    {
        try
        {
            var total = await _contacts.CountAsync(CancellationToken.None).ConfigureAwait(true);
            var personali = total == 0 ? 0 : await ContaPersonaliAsync().ConfigureAwait(true);

            LiveRegion.Update(ContactCountText, total == 0
                ? "Rubrica vuota"
                : personali switch
                {
                    0 => $"In rubrica: {total} contatti",
                    1 => $"In rubrica: {total} contatti, di cui uno personale",
                    _ => $"In rubrica: {total} contatti, di cui {personali} personali",
                });
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Conteggio dei contatti non riuscito");
            LiveRegion.Update(ContactCountText, "Conteggio dei contatti non disponibile");
        }
    }

    /// <summary>
    /// Interpreta l'elenco delle code, tollerando separatori e spazi diversi.
    /// </summary>
    /// <remarks>
    /// Chi digita "1, 2" e chi digita "1;2" intende la stessa cosa. Rifiutare una
    /// delle due forme costringerebbe a indovinare quale separatore vuole il
    /// programma, informazione che a schermo si legge e ad ascolto no.
    /// </remarks>
    private static List<int> ParseQueueIds(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];

        return [.. text
            .Split([',', ';', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(part => int.TryParse(part.Trim(), out var id) ? id : (int?)null)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()];
    }
}

/// <summary>
/// Una riga della tabella dei tasti rapidi: un comando con le sue due combinazioni.
/// </summary>
/// <remarks>
/// <para>
/// Due assegnazioni per riga, e non due righe, perché locale e globale sono lo
/// <b>stesso</b> comando visto da due situazioni diverse: chi cerca "Rispondi" vuole
/// vedere subito con che tasto si risponde in entrambi i casi, non trovarne due voci
/// distanti nell'elenco.
/// </para>
/// <para>
/// Il testo esposto a UI Automation è la forma pronunciabile della combinazione,
/// diversa da quella mostrata a schermo. "Ctrl+Maiusc+F9" si legge bene con gli
/// occhi; letto a voce diventa una sequenza in cui i segni di punteggiatura si
/// sentono e le parole no.
/// </para>
/// </remarks>
internal sealed class HotkeyRow : INotifyPropertyChanged
{
    private HotkeyBinding? _local;
    private HotkeyBinding? _global;

    /// <summary>Crea la riga di un comando.</summary>
    /// <param name="info">Descrizione del comando.</param>
    public HotkeyRow(HotkeyCommandInfo info) => Info = info;

    /// <summary>Descrizione del comando.</summary>
    public HotkeyCommandInfo Info { get; }

    /// <summary>Comando della riga.</summary>
    public HotkeyCommand Command => Info.Command;

    /// <summary>Etichetta del comando.</summary>
    public string CommandLabel => Info.Label;

    /// <summary>Gruppo di appartenenza.</summary>
    public string CategoryLabel => HotkeyCommandCatalog.CategoryLabel(Info.Category);

    /// <summary>Rappresentazione testuale della riga.</summary>
    /// <remarks>
    /// <b>È il nome che lo screen reader dà alla riga della tabella.</b> WPF, non
    /// trovandone uno dichiarato, ricade su questo metodo: senza, la riga si chiamava
    /// «BlindPhone.App.HotkeyRow» e l'operatore se lo sentiva ripetere per ogni
    /// comando dell'elenco. Il comando è ciò che identifica la riga; le combinazioni
    /// stanno nelle celle e le dicono da sé.
    /// </remarks>
    public override string ToString() => CommandLabel;

    /// <summary>Spiegazione estesa del comando.</summary>
    public string Description => Info.Description;

    /// <summary>Combinazione attiva con l'applicazione in primo piano.</summary>
    public HotkeyBinding? Local
    {
        get => _local;
        set
        {
            _local = value;
            Raise(nameof(Local));
            Raise(nameof(LocalDisplay));
            Raise(nameof(LocalSpeech));
        }
    }

    /// <summary>Combinazione attiva anche con l'applicazione in secondo piano.</summary>
    public HotkeyBinding? Global
    {
        get => _global;
        set
        {
            _global = value;
            Raise(nameof(Global));
            Raise(nameof(GlobalDisplay));
            Raise(nameof(GlobalSpeech));
        }
    }

    /// <summary>Forma compatta della combinazione locale.</summary>
    public string LocalDisplay => _local?.DisplayText ?? "non assegnata";

    /// <summary>Forma pronunciabile della combinazione locale.</summary>
    public string LocalSpeech => _local?.SpeechText ?? "non assegnata";

    /// <summary>Forma compatta della combinazione globale.</summary>
    public string GlobalDisplay => _global?.DisplayText ?? "non assegnata";

    /// <summary>Forma pronunciabile della combinazione globale.</summary>
    public string GlobalSpeech => _global?.SpeechText ?? "non assegnata";

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>
/// Una voce dell'elenco dei codec, con il suo stato di attivazione e la sua
/// posizione nell'ordine di preferenza.
/// </summary>
/// <remarks>
/// <para>
/// Il testo esposto a UI Automation è deliberatamente più esteso di quello mostrato
/// a schermo. A schermo bastano poche parole perché l'occhio coglie anche la
/// posizione nella lista e la spunta; nell'ascolto quelle informazioni vanno dette,
/// e per capire se un codec conviene serve sapere che banda occupa e che qualità
/// dà — dati che un operatore non ha modo di ricavare altrove.
/// </para>
/// </remarks>
internal sealed class CodecEntry : INotifyPropertyChanged
{
    private readonly Action _onEnabledChanged;
    private bool _isEnabled;
    private int? _position;

    /// <summary>Crea la voce.</summary>
    /// <param name="info">Descrizione del codec.</param>
    /// <param name="isEnabled">Se il codec è offerto in negoziazione.</param>
    /// <param name="onEnabledChanged">Azione da eseguire quando l'attivazione cambia.</param>
    public CodecEntry(AudioCodecInfo info, bool isEnabled, Action onEnabledChanged)
    {
        Info = info;
        _isEnabled = isEnabled;
        _onEnabledChanged = onEnabledChanged;
    }

    /// <summary>Descrizione del codec.</summary>
    public AudioCodecInfo Info { get; }

    /// <summary>Se il codec viene offerto in negoziazione.</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value) return;

            _isEnabled = value;
            Raise();
            Raise(nameof(Display));
            Raise(nameof(AccessibleName));
            _onEnabledChanged();
        }
    }

    /// <summary>Posizione nell'ordine di preferenza, oppure <c>null</c> se disattivato.</summary>
    public int? Position
    {
        get => _position;
        set
        {
            if (_position == value) return;

            _position = value;
            Raise();
            Raise(nameof(Display));
            Raise(nameof(AccessibleName));
        }
    }

    /// <summary>Testo mostrato a schermo.</summary>
    public string Display => Position is { } position
        ? $"{position}. {Info.Label}"
        : Info.Label;

    /// <summary>
    /// Testo letto dallo screen reader: include posizione, banda e qualità.
    /// </summary>
    public string AccessibleName
    {
        get
        {
            var band = Info.IsWideband ? "banda larga" : "banda stretta";
            var state = Position is { } position
                ? $"attivo, posizione {position}"
                : "non attivo";

            return $"{Info.Label}, {state}, {band}, {Info.BitrateKbps} kilobit al secondo";
        }
    }

    /// <summary>Spiegazione estesa, esposta come testo di aiuto.</summary>
    public string Description => Info.Description;

    /// <summary>Rappresentazione testuale della voce.</summary>
    /// <remarks>
    /// Stessa ragione della riga dei tasti: senza, sulla voce dell'elenco lo screen
    /// reader pronunciava il nome della classe.
    /// </remarks>
    public override string ToString() => AccessibleName;

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    private void Raise([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
