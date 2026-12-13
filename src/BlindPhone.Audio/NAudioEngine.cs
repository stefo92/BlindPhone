using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace BlindPhone.Audio;

/// <summary>
/// Motore audio su WASAPI, con instradamento indipendente delle quattro vie del
/// posto operatore.
/// </summary>
/// <remarks>
/// <para>
/// Le quattro vie (microfono, conversazione, suoneria, annunci) non sono una
/// comodità di configurazione: sono la soluzione al problema quotidiano numero uno
/// di chi lavora al centralino senza vedere, cioè la voce dello screen reader e la
/// voce dell'interlocutore che arrivano nello stesso auricolare e si sovrappongono.
/// Separare l'uscita degli annunci su un dispositivo diverso da quello della
/// conversazione risolve la sovrapposizione senza chiedere all'operatore di
/// scegliere fra sentire il chiamante e sentire il sistema.
/// </para>
/// <para>
/// <b>Gestione del collegamento a caldo.</b> Se la cuffia viene scollegata durante
/// una chiamata l'audio migra sul dispositivo di riserva e l'evento viene
/// annunciato in priorità critica. Non è una raffinatezza: l'operatore deve sapere
/// che sta parlando dagli altoparlanti <i>prima</i> di dire ad alta voce qualcosa di
/// riservato in un ufficio aperto.
/// </para>
/// </remarks>
public sealed class NAudioEngine : IAudioEngine, IAudioDucker, IAnnouncementAudioOutput
{
    private readonly ILogger<NAudioEngine> _log;
    private readonly MMDeviceEnumerator _enumerator = new();
    private MMDeviceNotificationClient? _notifiche;
    private readonly Lock _gate = new();

    /// <summary>
    /// Il dispositivo scelto dall'operatore per ogni via, <c>null</c> per il
    /// predefinito di comunicazione di Windows.
    /// </summary>
    /// <remarks>
    /// <b>È la scelta, e un guasto non la cancella.</b> Prima un dispositivo che
    /// spariva anche per un attimo — gli altoparlanti di un monitor in standby, una
    /// cuffia Bluetooth sospesa — azzerava l'assegnazione, e la via restava sul
    /// predefinito fino al riavvio: la suoneria usciva da un'altra parte per il resto
    /// della giornata. Adesso il guasto va in <see cref="_unavailable"/>, e la scelta
    /// torna a valere appena il dispositivo torna.
    /// </remarks>
    private readonly Dictionary<AudioRoute, string?> _assignedDeviceIds = new()
    {
        [AudioRoute.Microphone] = null,
        [AudioRoute.Conversation] = null,
        [AudioRoute.Ringer] = null,
        [AudioRoute.Announcements] = null,
    };

    /// <summary>
    /// Le vie il cui dispositivo scelto non risponde: finché ci sono, suonano sul
    /// predefinito.
    /// </summary>
    /// <remarks>
    /// Ci si entra a un guasto, annunciandolo una volta sola; se ne esce quando Windows
    /// dà il dispositivo di nuovo attivo, o quando un segnale riesce di nuovo a
    /// suonarci. Si legge e si scrive dentro <c>_gate</c>.
    /// </remarks>
    private readonly HashSet<AudioRoute> _unavailable = [];

    private readonly Dictionary<AudioRoute, float> _volumes = new()
    {
        [AudioRoute.Microphone] = 1f,
        [AudioRoute.Conversation] = 1f,
        [AudioRoute.Ringer] = 0.8f,
        [AudioRoute.Announcements] = 1f,
    };

    private float _duckFactor = 1f;
    private DateTimeOffset _duckUntil;

    /// <summary>Crea il motore audio.</summary>
    /// <param name="logger">Log diagnostico.</param>
    public NAudioEngine(ILogger<NAudioEngine>? logger = null)
    {
        _log = logger ?? NullLogger<NAudioEngine>.Instance;

        try
        {
            // DA NAUDIO 3.0 NON SI IMPLEMENTA PIU' L'INTERFACCIA COM.
            //
            // IMMNotificationClient e' diventata internal: al suo posto NAudio
            // espone un oggetto che solleva eventi. Cambia la forma, non la
            // sostanza — gli avvisi che interessano restano i due di sempre, il
            // dispositivo che cambia stato e quello che viene tolto.
            _notifiche = _enumerator.CreateNotificationClient(false);

            _notifiche.DeviceStateChanged += OnDeviceStateChanged;
            _notifiche.DeviceRemoved += OnDeviceRemoved;
            _notifiche.DeviceAdded += OnDeviceAdded;
        }
        catch (Exception ex)
        {
            // Senza notifiche di sistema il motore resta funzionante: si perde solo
            // il rilevamento automatico dello scollegamento, che viene comunque
            // intercettato al primo errore di riproduzione.
            _log.LogWarning(ex, "Registrazione delle notifiche sui dispositivi audio non riuscita");
        }
    }

    /// <inheritdoc />
    public event EventHandler<AudioDeviceChangedEventArgs>? DeviceChanged;

    /// <inheritdoc />
    public IReadOnlyList<AudioDeviceInfo> GetPlaybackDevices() => Enumerate(DataFlow.Render);

    /// <inheritdoc />
    public IReadOnlyList<AudioDeviceInfo> GetCaptureDevices() => Enumerate(DataFlow.Capture);

    private IReadOnlyList<AudioDeviceInfo> Enumerate(DataFlow flow)
    {
        try
        {
            var defaultId = TryGetDefaultDeviceId(flow);

            return [.. _enumerator
                .EnumerateAudioEndPoints(flow, DeviceState.Active)
                .Select(d => new AudioDeviceInfo(
                    d.ID,
                    d.FriendlyName,
                    flow == DataFlow.Capture,
                    d.ID == defaultId))];
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Enumerazione dei dispositivi audio non riuscita");
            return [];
        }
    }

    private string? TryGetDefaultDeviceId(DataFlow flow)
    {
        try
        {
            return _enumerator.GetDefaultAudioEndpoint(flow, Role.Communications).ID;
        }
        catch (Exception)
        {
            // Nessun dispositivo predefinito configurato: non e' un errore, capita
            // su macchine senza scheda audio attiva.
            return null;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Riassegnare lo stesso dispositivo non toglie il guasto: le impostazioni si
    /// riapplicano a ogni salvataggio, anche di tutt'altro, e un dispositivo ancora
    /// assente verrebbe riannunciato come scollegato al primo segnale successivo.
    /// </remarks>
    public void AssignDevice(AudioRoute route, string? deviceId)
    {
        lock (_gate)
        {
            if (_assignedDeviceIds[route] != deviceId) _unavailable.Remove(route);
            _assignedDeviceIds[route] = deviceId;
        }

        _log.LogInformation("Via audio {Route} assegnata al dispositivo {DeviceId}", route, deviceId ?? "predefinito");
    }

    /// <inheritdoc />
    /// <remarks>
    /// Il dispositivo che la via usa adesso: quello scelto, oppure il predefinito
    /// mentre quello scelto non risponde. È ciò che apre la conversazione all'inizio di
    /// ogni chiamata.
    /// </remarks>
    public AudioDeviceInfo? GetAssignedDevice(AudioRoute route)
    {
        var id = GetEffectiveDeviceId(route);

        var flow = route == AudioRoute.Microphone ? DataFlow.Capture : DataFlow.Render;

        try
        {
            if (id is null)
            {
                var fallback = _enumerator.GetDefaultAudioEndpoint(flow, Role.Communications);
                return new AudioDeviceInfo(fallback.ID, fallback.FriendlyName, flow == DataFlow.Capture, true);
            }

            var device = _enumerator.GetDevice(id);
            return new AudioDeviceInfo(device.ID, device.FriendlyName, flow == DataFlow.Capture, false);
        }
        catch (Exception)
        {
            // Dispositivo memorizzato ma non piu' presente: si segnala come assente
            // invece di sollevare, cosi' l'interfaccia puo' dirlo all'operatore.
            return null;
        }
    }

    /// <inheritdoc />
    public void SetVolume(AudioRoute route, float volume)
    {
        lock (_gate) _volumes[route] = Math.Clamp(volume, 0f, 1f);
    }

    /// <summary>Volume corrente di una via, da 0 a 1.</summary>
    /// <param name="route">Via da interrogare.</param>
    /// <remarks>
    /// Lo legge la conversazione a ogni pacchetto ricevuto: è così che il volume salvato
    /// dal pannello vale anche sulla chiamata in corso, entro venti millisecondi, invece
    /// che dalla successiva. Chi alza il volume lo fa perché non sente chi sta parlando
    /// <b>adesso</b>.
    /// </remarks>
    public float GetVolume(AudioRoute route)
    {
        lock (_gate) return _volumes[route];
    }

    private MicrophoneProcessing _microphoneProcessing = MicrophoneProcessing.None;

    /// <summary>
    /// Elaborazione richiesta per il microfono, quella che ogni chiamata legge.
    /// </summary>
    /// <remarks>
    /// È un oggetto immutabile che si sostituisce per intero: chi trasmette lo confronta
    /// per riferimento a ogni pacchetto e ricostruisce la catena solo se è un altro. Così
    /// il cambio vale subito anche sulla chiamata in corso, senza blocchi condivisi sul
    /// thread della scheda audio.
    /// </remarks>
    public MicrophoneProcessing MicrophoneProcessing => Volatile.Read(ref _microphoneProcessing);

    /// <inheritdoc />
    public void SetMicrophoneProcessing(MicrophoneProcessing processing)
    {
        var sanitized = processing.Sanitized();

        // Lo stesso valore non si risostituisce: renderebbe il riferimento diverso, e
        // le chiamate in corso ricostruirebbero la catena — cioe' azzererebbero il
        // livello raggiunto — a ogni salvataggio delle impostazioni, anche senza che
        // nessuno avesse toccato questi due controlli.
        if (sanitized == Volatile.Read(ref _microphoneProcessing)) return;

        Volatile.Write(ref _microphoneProcessing, sanitized);

        _log.LogInformation(
            "Elaborazione del microfono: guadagno {Gain}, controllo del livello {AutoGain}, riduzione del rumore {Noise}",
            MicrophoneProcessing.DescribeGain(sanitized.Gain),
            sanitized.AutoGain ? "attivo" : "spento",
            sanitized.Level);
    }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Livello e muto dell'endpoint di cattura, cioè quelli del cursore del microfono
    /// nelle impostazioni audio di Windows. <b>Solo lettura</b>: vedi
    /// <see cref="CaptureSystemLevel"/>.
    /// </para>
    /// <para>
    /// Qualunque errore — dispositivo scollegato, driver che non espone il volume — si
    /// traduce in <c>null</c>: è un'informazione in più per l'operatore, e la sua
    /// mancanza non deve impedire di aprire il pannello o di comporre il rapporto.
    /// </para>
    /// </remarks>
    public CaptureSystemLevel? GetCaptureSystemLevel(string? deviceId)
    {
        try
        {
            using var device = deviceId is null
                ? _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications)
                : _enumerator.GetDevice(deviceId);

            if (device.DataFlow != DataFlow.Capture) return null;

            var volume = device.AudioEndpointVolume;
            var percent = (int)Math.Round(Math.Clamp(volume.MasterVolumeLevelScalar, 0f, 1f) * 100);

            return new CaptureSystemLevel(percent, volume.Mute);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Lettura del livello del microfono in Windows non riuscita");
            return null;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Il file si legge tutto in memoria prima di suonare, con la stessa lettura della
    /// suoneria personalizzata: vedi <see cref="SuonoInMemoria"/>.
    /// </remarks>
    public async Task PlayAsync(AudioRoute route, string filePath, float pan, CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath))
        {
            _log.LogWarning("File audio non trovato: {Path}", filePath);
            return;
        }

        SuonoInMemoria suono;

        try
        {
            suono = SuonoInMemoria.Carica(filePath);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Riproduzione del file {Path} non riuscita", filePath);
            return;
        }

        await PlaySoundAsync(route, suono, pan, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Riproduce un suono già in memoria su una via audio, attendendone la fine.
    /// </summary>
    /// <param name="route">Via audio di destinazione.</param>
    /// <param name="suono">Suono da riprodurre, monofonico.</param>
    /// <param name="pan">Posizione stereo, da -1 (sinistra) a 1 (destra).</param>
    /// <param name="cancellationToken">Annullarlo ferma il suono subito.</param>
    /// <returns><c>true</c> se un dispositivo ha suonato, o se la riproduzione è stata fermata di proposito.</returns>
    /// <remarks>
    /// Volume della via e attenuazione per gli annunci critici, come per i file: il
    /// volume e' gia' dentro <see cref="ApplyGain"/>, e si passa dal percorso che non lo
    /// riapplica, altrimenti un file alla suoneria all'ottanta per cento suonerebbe al
    /// sessantaquattro.
    /// </remarks>
    public Task<bool> PlaySoundAsync(
        AudioRoute route,
        SuonoInMemoria suono,
        float pan,
        CancellationToken cancellationToken)
        => PlayWithFallbackAsync(
            route,
            () => ApplyGain(new PanningSampleProvider(suono.NuovoLettore()) { Pan = Math.Clamp(pan, -1f, 1f) }, route),
            cancellationToken);

    /// <summary>
    /// Riproduce un flusso di campioni su una via audio, al volume della via,
    /// attendendone la fine.
    /// </summary>
    /// <param name="route">Via audio di destinazione.</param>
    /// <param name="source">
    /// Costruisce la sorgente dei campioni. È una funzione e non una sorgente perché,
    /// se il dispositivo scelto non risponde, il suono si ripete dall'inizio sul
    /// predefinito.
    /// </param>
    /// <param name="cancellationToken">Annullarlo ferma il suono subito.</param>
    /// <returns><c>true</c> se un dispositivo ha suonato, o se la riproduzione è stata fermata di proposito.</returns>
    /// <remarks>
    /// <para>
    /// <b>Il volume della via vale anche qui, e prima non valeva.</b> Lo applicava solo
    /// la riproduzione dei file: la suoneria sintetizzata, i segnali di coda e gli altri
    /// toni generati passavano da questo metodo e suonavano sempre pieni, qualunque
    /// cosa dicesse il pannello. Chi abbassava la suoneria sentiva cambiare soltanto
    /// quella caricata da file.
    /// </para>
    /// <para>
    /// Solo il volume, non l'attenuazione per gli annunci critici: quella resta com'era,
    /// sui soli file, dove serve a non coprire la voce con una suoneria lunga.
    /// </para>
    /// </remarks>
    public Task<bool> PlaySampleAsync(
        AudioRoute route,
        Func<ISampleProvider> source,
        CancellationToken cancellationToken)
        => PlayWithFallbackAsync(
            route,
            () => new VolumeSampleProvider(source()) { Volume = GetVolume(route) },
            cancellationToken);

    /// <inheritdoc />
    public bool HasDedicatedDevice => GetEffectiveDeviceId(AudioRoute.Announcements) is not null;

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Senza il volume della via: lo applica già la sintesi, con la sua scala, ed è la
    /// stessa che vale quando la voce esce dal predefinito di sistema. Applicarlo anche
    /// qui abbasserebbe la voce due volte, e solo sul dispositivo scelto.
    /// </para>
    /// <para>
    /// Il canale si raddoppia su entrambe le uscite, come per la conversazione: una voce
    /// su un solo lato di una cuffia stereo si scambia per un guasto.
    /// </para>
    /// <para>
    /// <b>La voce non si ripete qui sul predefinito</b>, come fanno i segnali: lo fa chi
    /// parla, che sa dove ripeterla. Un dispositivo che non si apre mette la via fra
    /// quelle guaste, e da lì <see cref="HasDedicatedDevice"/> è falso finché Windows
    /// non lo dà di nuovo attivo.
    /// </para>
    /// </remarks>
    public async Task<bool> PlaySpeechAsync(byte[] pcm, int sampleRate, CancellationToken cancellationToken)
    {
        if (pcm.Length < 2 || sampleRate <= 0) return true;

        var mono = new RawSourceWaveStream(new MemoryStream(pcm, writable: false), new WaveFormat(sampleRate, 16, 1));
        var stereo = new MonoToStereoSampleProvider(mono.ToSampleProvider());

        var deviceId = GetEffectiveDeviceId(AudioRoute.Announcements);
        var esito = await PlayOnDeviceAsync(AudioRoute.Announcements, deviceId, stereo, cancellationToken)
            .ConfigureAwait(false);

        if (esito == EsitoRiproduzione.AperturaFallita && deviceId is not null)
        {
            MarkUnavailable(AudioRoute.Announcements);
        }

        return esito is EsitoRiproduzione.Suonata or EsitoRiproduzione.Fermata;
    }

    /// <summary>Come è andato un suono su un dispositivo.</summary>
    private enum EsitoRiproduzione
    {
        /// <summary>Suonato fino in fondo.</summary>
        Suonata,

        /// <summary>Fermato di proposito, annullando la riproduzione.</summary>
        Fermata,

        /// <summary>Il dispositivo non si è aperto.</summary>
        AperturaFallita,

        /// <summary>Il dispositivo si è aperto e si è interrotto a metà.</summary>
        InterrottaDalDispositivo,
    }

    /// <summary>
    /// Suona sul dispositivo scelto per la via; se non risponde, ripete subito il
    /// suono dall'inizio sul predefinito.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Un segnale perso è un'informazione persa</b>, e per la suoneria è una
    /// chiamata che arriva senza farsi sentire. Prima il guasto spostava la via sul
    /// predefinito ma lo squillo in cui succedeva non si ripeteva: si sentiva dal
    /// successivo.
    /// </para>
    /// <para>
    /// Un dispositivo già segnato come guasto si riprova solo se Windows lo dà attivo:
    /// può essersi trattato di un errore passeggero, come un altro programma che lo
    /// teneva in uso esclusivo. Uno davvero assente si salta senza perdere tempo.
    /// </para>
    /// </remarks>
    private async Task<bool> PlayWithFallbackAsync(
        AudioRoute route,
        Func<ISampleProvider> source,
        CancellationToken cancellationToken)
    {
        string? scelto;
        bool guasto;

        lock (_gate)
        {
            scelto = _assignedDeviceIds[route];
            guasto = _unavailable.Contains(route);
        }

        if (scelto is not null && (!guasto || IsDeviceActive(scelto)))
        {
            var esito = await PlayOnDeviceAsync(route, scelto, source(), cancellationToken).ConfigureAwait(false);

            switch (esito)
            {
                case EsitoRiproduzione.Suonata:
                    MarkAvailable(route, scelto);
                    return true;

                case EsitoRiproduzione.Fermata:
                    return true;
            }

            MarkUnavailable(route);

            if (cancellationToken.IsCancellationRequested) return true;

            _log.LogInformation("Via audio {Route}: il suono si ripete sul dispositivo predefinito", route);
        }

        var predefinito = await PlayOnDeviceAsync(route, null, source(), cancellationToken).ConfigureAwait(false);
        return predefinito is EsitoRiproduzione.Suonata or EsitoRiproduzione.Fermata;
    }

    /// <summary>
    /// Solo per le prove: chiamata prima di aprire un dispositivo, con la via e
    /// l'identificativo (<c>null</c> per il predefinito). Un'eccezione qui vale come un
    /// dispositivo che non si apre.
    /// </summary>
    internal Action<AudioRoute, string?>? DeviceOpening { get; set; }

    /// <summary>
    /// Solo per le prove: risponde al posto di Windows se un dispositivo è attivo.
    /// </summary>
    internal Func<string, bool>? DeviceActiveProbe { get; set; }

    /// <summary>
    /// Riproduce i campioni così come arrivano, su un dispositivo preciso.
    /// </summary>
    /// <param name="route">Via, per il registro.</param>
    /// <param name="deviceId">Dispositivo, oppure <c>null</c> per il predefinito di comunicazione.</param>
    /// <param name="sample">Campioni da suonare.</param>
    /// <param name="cancellationToken">Annullarlo ferma il suono subito.</param>
    private async Task<EsitoRiproduzione> PlayOnDeviceAsync(
        AudioRoute route,
        string? deviceId,
        ISampleProvider sample,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return EsitoRiproduzione.Fermata;

        try
        {
            DeviceOpening?.Invoke(route, deviceId);

            using var device = deviceId is null
                ? _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Communications)
                : _enumerator.GetDevice(deviceId);

            using var output = new WasapiOut(device, AudioClientShareMode.Shared, useEventSync: true, latency: 100);

            // Un errore che ferma la riproduzione a meta' — il dispositivo staccato
            // mentre suona — arriva qui e non come eccezione.
            var completion = new TaskCompletionSource<bool>();
            output.PlaybackStopped += (_, e) =>
            {
                if (e.Exception is not null)
                {
                    _log.LogWarning(e.Exception, "Riproduzione sulla via {Route} interrotta dal dispositivo", route);
                }

                completion.TrySetResult(e.Exception is null);
            };

            output.Init(sample);
            output.Play();

            await using var registration = cancellationToken.Register(() =>
            {
                // IL TRONCAMENTO SI VEDE NEL REGISTRO, NON SOLO A ORECCHIO.
                //
                // E' cio' che distingue «la suoneria e' stata interrotta e non l'ho
                // sentita finire» da «la suoneria ha continuato a suonare sopra il
                // chiamante»: con una suoneria personalizzata di otto secondi la
                // differenza fra le due e' tutta la conversazione iniziale.
                _log.LogDebug("Riproduzione sulla via {Route} interrotta su richiesta", route);

                try { output.Stop(); } catch { /* gia' fermo */ }
            });

            var finita = await completion.Task.ConfigureAwait(false);

            if (cancellationToken.IsCancellationRequested) return EsitoRiproduzione.Fermata;
            return finita ? EsitoRiproduzione.Suonata : EsitoRiproduzione.InterrottaDalDispositivo;
        }
        catch (Exception ex)
        {
            _log.LogWarning(
                ex, "Riproduzione sulla via {Route} non riuscita sul dispositivo {Device}",
                route, deviceId ?? "predefinito");

            return EsitoRiproduzione.AperturaFallita;
        }
    }

    /// <summary>Il dispositivo che una via usa adesso: <c>null</c> per il predefinito.</summary>
    private string? GetEffectiveDeviceId(AudioRoute route)
    {
        lock (_gate) return _unavailable.Contains(route) ? null : _assignedDeviceIds[route];
    }

    /// <summary>Se Windows dà un dispositivo come attivo.</summary>
    private bool IsDeviceActive(string deviceId)
    {
        if (DeviceActiveProbe is { } prova) return prova(deviceId);

        try
        {
            using var device = _enumerator.GetDevice(deviceId);
            return device.State == DeviceState.Active;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private ISampleProvider ApplyGain(ISampleProvider source, AudioRoute route)
    {
        float volume;
        lock (_gate) volume = _volumes[route];

        // L'ATTENUAZIONE VALE ANCHE PER LA SUONERIA, E NON SOLO PER LA CONVERSAZIONE.
        //
        // Nasce da una segnalazione: «gli annunci cessano da quando squilla la chiamata».
        // Non cessavano — venivano coperti. Su una postazione dove suoneria e annunci
        // escono dallo stesso altoparlante, e con una suoneria personalizzata che dura
        // quasi nove secondi su un ciclo di tredici, la voce che dice chi sta chiamando
        // arriva sotto il segnale che sta suonando in quel momento.
        //
        // Attenuare la sola conversazione risolveva meta' del problema: quella meta'
        // era l'unica che esisteva quando l'attenuazione e' stata scritta, perche' la
        // suoneria di allora durava due decimi di secondo.
        //
        // Si decide all'inizio di ogni squillo e vale per tutto lo squillo: uno che parte
        // entro l'attenuazione suona piu' basso per intero, quello dopo suona pieno.
        if (DateTimeOffset.Now < _duckUntil
            && route is AudioRoute.Conversation or AudioRoute.Ringer)
        {
            volume *= _duckFactor;
        }

        return new VolumeSampleProvider(source) { Volume = volume };
    }

    /// <inheritdoc />
    public void DuckConversation(float attenuationDb, TimeSpan duration)
    {
        _duckFactor = (float)Math.Pow(10, -Math.Abs(attenuationDb) / 20.0);
        _duckUntil = DateTimeOffset.Now.Add(duration);
    }

    /// <inheritdoc />
    void IAudioDucker.Duck(float attenuationDb, TimeSpan duration) => DuckConversation(attenuationDb, duration);

    /// <summary>
    /// Il dispositivo scelto per una via non risponde: da qui suona il predefinito.
    /// </summary>
    /// <remarks>
    /// Si annuncia una volta sola, al primo guasto: le notizie successive dello stesso
    /// dispositivo assente non dicono niente di nuovo. Una via senza dispositivo scelto
    /// non ha dove spostarsi, e non si annuncia: «audio sul predefinito» detto mentre
    /// è proprio il predefinito a non rispondere sarebbe falso.
    /// </remarks>
    private void MarkUnavailable(AudioRoute route)
    {
        string? id;

        lock (_gate)
        {
            id = _assignedDeviceIds[route];
            if (id is null || !_unavailable.Add(route)) return;
        }

        string? previousName = null;

        try
        {
            previousName = _enumerator.GetDevice(id).FriendlyName;
        }
        catch (Exception)
        {
            // Il dispositivo non esiste piu': e' esattamente il caso in gestione.
        }

        var fallbackName = TryGetDefaultDeviceName() ?? "dispositivo predefinito";

        DeviceChanged?.Invoke(this, new AudioDeviceChangedEventArgs(
            route, previousName, fallbackName, WasUnplugged: true));
    }

    /// <summary>Il dispositivo scelto per una via risponde di nuovo.</summary>
    /// <remarks>
    /// Non si annuncia: il ritorno non cambia niente per chi sta lavorando, e un monitor
    /// che si risveglia dallo standby più volte al giorno lo direbbe ogni volta. Resta
    /// nel registro, accanto alla riga del guasto.
    /// </remarks>
    private void MarkAvailable(AudioRoute route, string deviceId)
    {
        lock (_gate)
        {
            if (_assignedDeviceIds[route] != deviceId || !_unavailable.Remove(route)) return;
        }

        _log.LogInformation("Via audio {Route}: il dispositivo {DeviceId} risponde di nuovo", route, deviceId);
    }

    private string? TryGetDefaultDeviceName()
    {
        try
        {
            return _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Communications).FriendlyName;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // -----------------------------------------------------------------------
    // Notifiche di sistema sui dispositivi
    // -----------------------------------------------------------------------

    /// <summary>
    /// Un dispositivo ha cambiato stato: se è uno di quelli scelti e non è più attivo,
    /// la via suona sul predefinito; se torna attivo, la via torna su di lui.
    /// </summary>
    /// <remarks>
    /// Il dispositivo predefinito cambiato e le proprietà modificate non si sottoscrivono:
    /// il predefinito di sistema non è quello che il posto operatore ha scelto.
    /// </remarks>
    private void OnDeviceStateChanged(object? sender, DeviceStateChangedEventArgs e)
        => DeviceStateChangedFor(e.DeviceId, e.NewState);

    private void OnDeviceRemoved(object? sender, DeviceNotificationEventArgs e)
        => DeviceStateChangedFor(e.DeviceId, DeviceState.NotPresent);

    /// <summary>
    /// Un dispositivo appena installato può essere quello scelto, tornato dopo essere
    /// stato tolto del tutto: conta come tornato attivo, se lo è.
    /// </summary>
    private void OnDeviceAdded(object? sender, DeviceNotificationEventArgs e)
    {
        if (IsDeviceActive(e.DeviceId)) DeviceStateChangedFor(e.DeviceId, DeviceState.Active);
    }

    /// <summary>Applica alle vie il nuovo stato di un dispositivo.</summary>
    /// <remarks><b>internal e non private</b>: le prove lo usano al posto di Windows.</remarks>
    internal void DeviceStateChangedFor(string deviceId, DeviceState stato)
    {
        foreach (var route in Enum.GetValues<AudioRoute>())
        {
            string? scelto;
            lock (_gate) scelto = _assignedDeviceIds[route];

            if (scelto != deviceId) continue;

            if (stato == DeviceState.Active) MarkAvailable(route, deviceId);
            else MarkUnavailable(route);
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        try
        {
            if (_notifiche is not null)
            {
                _notifiche.DeviceStateChanged -= OnDeviceStateChanged;
                _notifiche.DeviceRemoved -= OnDeviceRemoved;
                _notifiche.DeviceAdded -= OnDeviceAdded;
                _notifiche.Dispose();
                _notifiche = null;
            }
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Deregistrazione delle notifiche audio non riuscita");
        }

        _enumerator.Dispose();
        return ValueTask.CompletedTask;
    }
}
