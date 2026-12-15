using BlindPhone.Audio;
using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Accessibility;
using BlindPhone.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Verifica che la suoneria suoni dal dispositivo scelto anche dopo un guasto, e dal
/// file scelto anche se il disco cambia.
/// </summary>
/// <remarks>
/// <para>
/// Nasce dalla segnalazione «la suoneria non viene riprodotta sempre allo stesso
/// modo» (docs/ANALISI-SUONERIA.md). Due delle cause stavano qui: un dispositivo che
/// spariva anche per un attimo spostava la suoneria sul predefinito fino al riavvio,
/// e il file della suoneria si riapriva dal disco a ogni squillo.
/// </para>
/// <para>
/// <b>Nessuna prova apre un dispositivo vero</b>: l'apertura la intercetta
/// <see cref="NAudioEngine.DeviceOpening"/>, che la fa fallire. Non suona niente e non
/// si sposta il fuoco.
/// </para>
/// </remarks>
public sealed class SuoneriaEDispositiviTests : IDisposable
{
    private const string Scelto = "{0.0.0.00000000}.{suoneria-scelta}";

    private readonly string _cartella = Directory.CreateTempSubdirectory("blindphone-suoneria-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_cartella, recursive: true); } catch (IOException) { }
    }

    /// <summary>Un motore audio in cui ogni apertura di dispositivo fallisce, e viene registrata.</summary>
    private static (NAudioEngine Motore, List<string?> Tentativi, List<AudioDeviceChangedEventArgs> Cambi) MotoreSenzaDispositivi()
    {
        var motore = new NAudioEngine();
        var tentativi = new List<string?>();
        var cambi = new List<AudioDeviceChangedEventArgs>();

        motore.DeviceChanged += (_, e) => { lock (cambi) cambi.Add(e); };
        motore.DeviceOpening = (_, id) =>
        {
            lock (tentativi) tentativi.Add(id);
            throw new InvalidOperationException("dispositivo finto");
        };

        return (motore, tentativi, cambi);
    }

    private static ISampleProvider Squillo() => new ToneEarconPlayer.StereoToneProvider(new float[64], 0f);

    // -----------------------------------------------------------------------
    // Il dispositivo scelto non si perde (D3)
    // -----------------------------------------------------------------------

    [Fact]
    public async Task UnoSquilloSulDispositivoCheNonRispondeSiRipeteSulPredefinito()
    {
        var (motore, tentativi, cambi) = MotoreSenzaDispositivi();
        await using var _ = motore;
        motore.AssignDevice(AudioRoute.Ringer, Scelto);

        await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, CancellationToken.None);

        // Prima quello scelto, poi subito il predefinito: lo squillo non va perso.
        Assert.Equal([Scelto, null], tentativi);

        var cambio = Assert.Single(cambi);
        Assert.Equal(AudioRoute.Ringer, cambio.Route);
        Assert.True(cambio.WasUnplugged);
    }

    [Fact]
    public async Task UnDispositivoAssenteSiSaltaESiAnnunciaUnaVoltaSola()
    {
        var (motore, tentativi, cambi) = MotoreSenzaDispositivi();
        await using var _ = motore;
        motore.AssignDevice(AudioRoute.Ringer, Scelto);
        motore.DeviceActiveProbe = _ => false;

        await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, CancellationToken.None);
        tentativi.Clear();

        await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, CancellationToken.None);
        await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, CancellationToken.None);

        // Windows lo da' assente: si va dritti al predefinito, senza riannunciarlo.
        Assert.Equal([null, null], tentativi);
        Assert.Single(cambi);
    }

    [Fact]
    public async Task UnDispositivoCheWindowsDaAttivoSiRiprovaAlloSquilloSuccessivo()
    {
        // Il guasto puo' essere stato passeggero, come un altro programma che teneva
        // il dispositivo in uso esclusivo: lo squillo dopo ci riprova.
        var (motore, tentativi, cambi) = MotoreSenzaDispositivi();
        await using var _ = motore;
        motore.AssignDevice(AudioRoute.Ringer, Scelto);
        motore.DeviceActiveProbe = _ => true;

        await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, CancellationToken.None);
        tentativi.Clear();

        await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, CancellationToken.None);

        Assert.Equal([Scelto, null], tentativi);
        Assert.Single(cambi);
    }

    [Fact]
    public async Task QuandoIlDispositivoTornaLaViaTornaSuDiLui()
    {
        var (motore, tentativi, _) = MotoreSenzaDispositivi();
        await using var __ = motore;
        motore.AssignDevice(AudioRoute.Ringer, Scelto);
        motore.DeviceActiveProbe = _ => false;

        // Gli altoparlanti del monitor vanno in standby...
        motore.DeviceStateChangedFor(Scelto, DeviceState.Unplugged);
        await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, CancellationToken.None);
        Assert.Equal([null], tentativi);

        // ...e si risvegliano: la suoneria torna li', senza riavviare ne' salvare.
        tentativi.Clear();
        motore.DeviceStateChangedFor(Scelto, DeviceState.Active);
        await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, CancellationToken.None);

        Assert.Equal(Scelto, tentativi[0]);
    }

    [Fact]
    public async Task LaVoceDegliAnnunciTornaSulDispositivoSceltoQuandoTorna()
    {
        var (motore, _, cambi) = MotoreSenzaDispositivi();
        await using var __ = motore;
        motore.AssignDevice(AudioRoute.Announcements, Scelto);

        var suonata = await motore.PlaySpeechAsync(new byte[4410], 22050, CancellationToken.None);

        // Come prima: falso, cosi' la voce ripete la frase altrove, e da li' gli
        // annunci non cercano piu' il dispositivo scelto.
        Assert.False(suonata);
        Assert.False(motore.HasDedicatedDevice);
        Assert.Single(cambi);

        // Prima la scelta restava persa fino al riavvio; adesso torna con il dispositivo.
        motore.DeviceStateChangedFor(Scelto, DeviceState.Active);
        Assert.True(motore.HasDedicatedDevice);
    }

    [Fact]
    public async Task RiassegnareLoStessoDispositivoNonRiannunciaIlGuasto()
    {
        // Le impostazioni si riapplicano a ogni salvataggio, anche di tutt'altro.
        var (motore, _, cambi) = MotoreSenzaDispositivi();
        await using var __ = motore;
        motore.AssignDevice(AudioRoute.Ringer, Scelto);
        motore.DeviceActiveProbe = _ => true;

        await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, CancellationToken.None);
        motore.AssignDevice(AudioRoute.Ringer, Scelto);
        await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, CancellationToken.None);

        Assert.Single(cambi);

        // Un altro dispositivo e' un'altra scelta: il suo guasto si annuncia.
        motore.AssignDevice(AudioRoute.Ringer, "{0.0.0.00000000}.{altro}");
        await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, CancellationToken.None);

        Assert.Equal(2, cambi.Count);
    }

    [Fact]
    public async Task UnaViaSenzaDispositivoSceltoNonAnnunciaUnoSpostamentoCheNonCe()
    {
        var (motore, tentativi, cambi) = MotoreSenzaDispositivi();
        await using var _ = motore;

        var suonato = await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, CancellationToken.None);

        Assert.False(suonato);
        Assert.Equal([null], tentativi);
        Assert.Empty(cambi);
    }

    [Fact]
    public async Task UnoSquilloFermatoNonSiRipeteSulPredefinito()
    {
        // La chiamata risposta mentre il dispositivo scelto non si apre: lo squillo
        // non deve ripartire altrove dopo la risposta.
        await using var motore = new NAudioEngine();
        using var ferma = new CancellationTokenSource();
        var tentativi = new List<string?>();

        motore.AssignDevice(AudioRoute.Ringer, Scelto);
        motore.DeviceOpening = (_, id) =>
        {
            tentativi.Add(id);
            ferma.Cancel();
            throw new InvalidOperationException("dispositivo finto");
        };

        var esito = await motore.PlaySampleAsync(AudioRoute.Ringer, Squillo, ferma.Token);

        Assert.True(esito);
        Assert.Equal([Scelto], tentativi);
    }

    // -----------------------------------------------------------------------
    // La suoneria letta una volta (D4)
    // -----------------------------------------------------------------------

    private string ScriviWav(string nome, int frequenza, int canali, double secondi, Func<int, int, float> campione)
    {
        var percorso = Path.Combine(_cartella, nome);
        using var scrittore = new WaveFileWriter(percorso, WaveFormat.CreateIeeeFloatWaveFormat(frequenza, canali));

        var quanti = (int)(frequenza * secondi);
        var dati = new float[quanti * canali];
        for (var i = 0; i < quanti; i++)
        {
            for (var c = 0; c < canali; c++) dati[i * canali + c] = campione(i, c);
        }

        scrittore.WriteSamples(dati, 0, dati.Length);
        return percorso;
    }

    [Fact]
    public void UnFileStereoSiTieneInMemoriaMonofonico()
    {
        var percorso = ScriviWav("stereo.wav", 44100, 2, 1.0, (_, c) => c == 0 ? 0.5f : 0.1f);

        var suono = SuonoInMemoria.Carica(percorso);

        Assert.Equal(44100, suono.Frequenza);
        Assert.Equal(1.0, suono.Durata.TotalSeconds, 2);
        Assert.False(suono.Troncato);

        // Le due uscite si mediano, come faceva la riproduzione da file.
        var buffer = new float[100];
        Assert.Equal(100, suono.NuovoLettore().Read(buffer.AsSpan()));
        Assert.All(buffer, v => Assert.Equal(0.3f, v, 3));
    }

    [Fact]
    public void UnFileTroppoLungoSiTagliaAllaDurataMassima()
    {
        var percorso = ScriviWav("lungo.wav", 8000, 1, 31.0, (_, _) => 0.2f);

        var suono = SuonoInMemoria.Carica(percorso);

        Assert.True(suono.Troncato);
        Assert.Equal(SuonoInMemoria.DurataMassima.TotalSeconds, suono.Durata.TotalSeconds, 2);
    }

    [Fact]
    public void UnFileCheNonEAudioNonSiLegge()
    {
        var percorso = Path.Combine(_cartella, "finto.wav");
        File.WriteAllText(percorso, "questo non e' un file audio");

        Assert.ThrowsAny<Exception>(() => SuonoInMemoria.Carica(percorso));
    }

    [Fact]
    public void UnFileSenzaAudioNonSiLegge()
    {
        var percorso = ScriviWav("vuoto.wav", 44100, 1, 0, (_, _) => 0f);

        Assert.Throws<InvalidDataException>(() => SuonoInMemoria.Carica(percorso));
    }

    [Fact]
    public void IlLettoreRiempieDiSilenzioLUltimoPacchettoEPoiFinisce()
    {
        var percorso = ScriviWav("corto.wav", 8000, 1, 10 / 8000.0, (_, _) => 0.4f);
        var lettore = SuonoInMemoria.Carica(percorso).NuovoLettore();

        // Un pacchetto finale corto farebbe suonare a WASAPI memoria non
        // inizializzata: uno schiocco alla fine di ogni squillo.
        var buffer = new float[16];
        Array.Fill(buffer, 9f);

        Assert.Equal(16, lettore.Read(buffer.AsSpan()));
        Assert.All(buffer[..10], v => Assert.Equal(0.4f, v, 3));
        Assert.All(buffer[10..], v => Assert.Equal(0f, v));
        Assert.Equal(0, lettore.Read(buffer.AsSpan()));
    }

    [Fact]
    public void OgniSquilloHaIlSuoLettoreDallInizio()
    {
        var percorso = ScriviWav("due.wav", 8000, 1, 0.01, (i, _) => i / 1000f);
        var suono = SuonoInMemoria.Carica(percorso);

        var primo = new float[40];
        var secondo = new float[40];
        suono.NuovoLettore().Read(primo.AsSpan());
        suono.NuovoLettore().Read(secondo.AsSpan());

        Assert.Equal(primo, secondo);
    }

    // -----------------------------------------------------------------------
    // Applicazione della suoneria scelta
    // -----------------------------------------------------------------------

    private static async Task Riproduttore(Func<ToneEarconPlayer, Task> prova)
    {
        var motore = new NAudioEngine();
        var segnali = new ToneEarconPlayer(motore);

        try
        {
            await prova(segnali);
        }
        finally
        {
            await segnali.DisposeAsync();
            await motore.DisposeAsync();
        }
    }

    [Fact]
    public async Task UnaSuoneriaLeggibileVaInMemoria()
    {
        var percorso = ScriviWav("suoneria.wav", 44100, 2, 0.5, (_, _) => 0.1f);

        await Riproduttore(segnali =>
        {
            App.App.ApplyRingtone(segnali, new AppSettings { RingtonePath = percorso }, NullLogger.Instance);

            Assert.Equal(percorso, segnali.GetCustomSound(EarconKind.IncomingCall)?.Percorso);
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task LeDueSuonerieVannoInMemoriaInsieme()
    {
        var esterne = ScriviWav("esterne.wav", 44100, 1, 0.5, (_, _) => 0.1f);
        var interni = ScriviWav("interni.wav", 44100, 1, 0.5, (_, _) => 0.1f);

        await Riproduttore(segnali =>
        {
            App.App.ApplyRingtone(
                segnali,
                new AppSettings
                {
                    Ringtone = RingtoneChoice.Custom,
                    RingtonePath = esterne,
                    InternalRingtone = RingtoneChoice.Custom,
                    InternalRingtonePath = interni,
                },
                NullLogger.Instance);

            // Tutte e due lette all'avvio e al salvataggio: allo squillo non si apre
            // nessun file, qualunque delle due suoni.
            Assert.Equal(esterne, segnali.GetCustomSound(EarconKind.IncomingCall)?.Percorso);
            Assert.Equal(interni, segnali.GetCustomSound(EarconKind.IncomingInternalCall)?.Percorso);
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task UnaSuoneriaCheNonSiLeggeFaSuonareLaPredefinitaEToglieQuellaDiPrima()
    {
        var buona = ScriviWav("buona.wav", 44100, 1, 0.5, (_, _) => 0.1f);
        var rotta = Path.Combine(_cartella, "rotta.mp3");
        File.WriteAllText(rotta, "non e' audio");

        await Riproduttore(segnali =>
        {
            App.App.ApplyRingtone(segnali, new AppSettings { RingtonePath = buona }, NullLogger.Instance);
            App.App.ApplyRingtone(segnali, new AppSettings { RingtonePath = rotta }, NullLogger.Instance);

            // Prima la si scopriva allo squillo, che restava muto. Adesso suona la
            // suoneria predefinita, installata con il programma.
            var suono = segnali.GetCustomSound(EarconKind.IncomingCall);
            Assert.NotNull(suono);
            Assert.Equal("ringtone3.wav", Path.GetFileName(suono.Percorso));
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task UnaSuoneriaSostituitaSulDiscoSiRileggeAlSalvataggio()
    {
        var percorso = ScriviWav("cambia.wav", 8000, 1, 1.0, (_, _) => 0.1f);

        await Riproduttore(segnali =>
        {
            App.App.ApplyRingtone(segnali, new AppSettings { RingtonePath = percorso }, NullLogger.Instance);

            ScriviWav("cambia.wav", 8000, 1, 2.0, (_, _) => 0.1f);
            App.App.ApplyRingtone(segnali, new AppSettings { RingtonePath = percorso }, NullLogger.Instance);

            Assert.Equal(2.0, segnali.GetCustomSound(EarconKind.IncomingCall)!.Durata.TotalSeconds, 2);
            return Task.CompletedTask;
        });
    }

    [Fact]
    public void IlSalvataggioRileggeLaSuoneriaAncheConLoStessoPercorso()
    {
        var codice = Sorgente("LiveSettingsApplier.cs");

        Assert.Contains("App.ApplyRingtone(segnali, next, _log);", codice, StringComparison.Ordinal);
        Assert.DoesNotContain("previous.RingtonePath", codice, StringComparison.Ordinal);
    }

    // -----------------------------------------------------------------------
    // La prova del pannello non sposta la suoneria (D5)
    // -----------------------------------------------------------------------

    [Fact]
    public void LaChiusuraDelPannelloRimetteIDispositiviSalvati()
    {
        var codice = Sorgente("SettingsWindow.xaml.cs");

        Assert.Contains("Closed += (_, _) => RestoreTestedDevices();", codice, StringComparison.Ordinal);

        // Ogni assegnazione fatta dal pannello passa da ProvaDispositivo, che se la
        // ricorda, o dal ripristino stesso: un'assegnazione diretta tornerebbe a
        // lasciare la suoneria sul dispositivo provato.
        var dirette = codice.Split("_audio.AssignDevice(").Length - 1;
        Assert.Equal(2, dirette);
    }

    private static string Sorgente(string nome)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidato = Path.Combine(directory.FullName, "src", "BlindPhone.App", nome);
            if (File.Exists(candidato)) return File.ReadAllText(candidato);

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"{nome} non trovato");
    }
}
