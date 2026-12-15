using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using BlindPhone.App;
using BlindPhone.Audio;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using NAudio.Wave;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Verifica la scelta della suoneria: tre installate con il programma, il segnale
/// breve e un file dell'operatore.
/// </summary>
/// <remarks>
/// <para>
/// Prima la suoneria era un percorso: vuoto voleva dire il segnale sintetizzato. Le
/// prove più importanti sono quelle dell'aggiornamento: chi aveva un file lo tiene,
/// chi non l'aveva passa alla Suoneria 3, e un pacchetto di una versione precedente
/// continua a voler dire quello che diceva.
/// </para>
/// <para>
/// Nessuna prova suona: le suonerie si leggono dalla cartella <c>Suonerie</c> che la
/// compilazione copia accanto alle prove, come la copia accanto al programma.
/// </para>
/// </remarks>
public sealed class SceltaDellaSuoneriaTests : IDisposable
{
    private readonly string _cartella = Directory.CreateTempSubdirectory("blindphone-scelta-suoneria-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_cartella, recursive: true); } catch (IOException) { }
    }

    private string Wav(string nome)
    {
        var percorso = Path.Combine(_cartella, nome);
        using var scrittore = new WaveFileWriter(percorso, WaveFormat.CreateIeeeFloatWaveFormat(8000, 1));
        var dati = Enumerable.Repeat(0.2f, 4000).ToArray();
        scrittore.WriteSamples(dati, 0, dati.Length);
        return percorso;
    }

    private static string? FileSuonato(AppSettings impostazioni)
    {
        var suono = Suonerie.Carica(impostazioni, NullLogger.Instance);
        return suono is null ? null : Path.GetFileName(suono.Percorso);
    }

    private static string? FileSuonatoDagliInterni(AppSettings impostazioni)
    {
        var suono = Suonerie.CaricaInterni(impostazioni, NullLogger.Instance);
        return suono is null ? null : Path.GetFileName(suono.Percorso);
    }

    // -----------------------------------------------------------------------
    // Quale suona
    // -----------------------------------------------------------------------

    [Fact]
    public void SenzaSceltaESenzaFileSuonaLaSuoneria3()
    {
        // Installazione nuova, e postazione aggiornata che usava il segnale breve.
        Assert.Equal(RingtoneChoice.Bundled3, new AppSettings().EffectiveRingtone());
        Assert.Equal("ringtone3.wav", FileSuonato(new AppSettings()));
    }

    [Fact]
    public void ChiAvevaUnFileLoTieneAllAggiornamento()
    {
        var mio = Wav("mia.wav");
        var impostazioni = new AppSettings { RingtonePath = mio };

        Assert.Equal(RingtoneChoice.Custom, impostazioni.EffectiveRingtone());
        Assert.Equal("mia.wav", FileSuonato(impostazioni));
    }

    [Theory]
    [InlineData(RingtoneChoice.Bundled1, "ringtone1.wav")]
    [InlineData(RingtoneChoice.Bundled2, "ringtone2.wav")]
    [InlineData(RingtoneChoice.Bundled3, "ringtone3.wav")]
    public void OgniSuoneriaInstallataSiLeggeDallaCartellaDelProgramma(RingtoneChoice scelta, string file)
    {
        // Anche con un file personalizzato salvato: la scelta esplicita vince.
        var impostazioni = new AppSettings { Ringtone = scelta, RingtonePath = Wav("mia.wav") };

        Assert.Equal(file, FileSuonato(impostazioni));
    }

    [Fact]
    public void IlSegnaleBreveNonHaFile()
    {
        var impostazioni = new AppSettings { Ringtone = RingtoneChoice.Signal, RingtonePath = Wav("mia.wav") };

        Assert.Null(FileSuonato(impostazioni));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(@"\\host\share\suoneria.wav")]
    [InlineData(@"C:\non-esiste\suoneria.wav")]
    public void UnaPersonalizzataCheNonSuonaFaSuonareLaPredefinita(string? percorso)
    {
        var impostazioni = new AppSettings { Ringtone = RingtoneChoice.Custom, RingtonePath = percorso };

        Assert.Equal("ringtone3.wav", FileSuonato(impostazioni));
    }

    // -----------------------------------------------------------------------
    // La suoneria degli interni
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData(RingtoneChoice.Bundled3)]
    public void DoveLaSuoneriaNonEraStataCambiataGliInterniHannoLaSuoneria1(RingtoneChoice? esterne)
    {
        // Installazione nuova, oppure postazione con la Suoneria 3, scelta o di partenza.
        var impostazioni = new AppSettings { Ringtone = esterne };

        Assert.False(impostazioni.InternalRingtoneFollowsExternal());
        Assert.Equal(RingtoneChoice.Bundled1, impostazioni.EffectiveInternalRingtone());
        Assert.Equal("ringtone1.wav", FileSuonatoDagliInterni(impostazioni));
        Assert.Equal("ringtone3.wav", FileSuonato(impostazioni));
    }

    [Theory]
    [InlineData(RingtoneChoice.Bundled1, "ringtone1.wav")]
    [InlineData(RingtoneChoice.Bundled2, "ringtone2.wav")]
    [InlineData(RingtoneChoice.Signal, null)]
    public void DoveLaSuoneriaEraStataCambiataGliInterniSuonanoComeGliEsterni(RingtoneChoice esterne, string? file)
    {
        // D18: nessuna postazione cambia suono all'aggiornamento se l'operatore aveva
        // deciso qualcosa.
        var impostazioni = new AppSettings { Ringtone = esterne };

        Assert.True(impostazioni.InternalRingtoneFollowsExternal());
        Assert.Equal(esterne, impostazioni.EffectiveInternalRingtone());
        Assert.Equal(file, FileSuonatoDagliInterni(impostazioni));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(RingtoneChoice.Custom)]
    public void ChiAvevaUnFileLoSenteAncheDagliInterni(RingtoneChoice? esterne)
    {
        // Con la scelta vuota e il solo percorso, come le postazioni di prima della
        // 1.0.28.1, oppure con la personalizzata scelta.
        var impostazioni = new AppSettings { Ringtone = esterne, RingtonePath = Wav("mia.wav") };

        Assert.True(impostazioni.InternalRingtoneFollowsExternal());
        Assert.Equal("mia.wav", FileSuonatoDagliInterni(impostazioni));
    }

    [Fact]
    public void UnFileDegliEsterniCheNonSuonaFaSuonareAgliInterniLaSuoneria1()
    {
        var impostazioni = new AppSettings
        {
            Ringtone = RingtoneChoice.Custom,
            RingtonePath = Path.Combine(_cartella, "sparita.wav"),
        };

        Assert.Equal("ringtone3.wav", FileSuonato(impostazioni));
        Assert.Equal("ringtone1.wav", FileSuonatoDagliInterni(impostazioni));
    }

    [Theory]
    [InlineData(RingtoneChoice.Bundled2, "ringtone2.wav")]
    [InlineData(RingtoneChoice.Bundled3, "ringtone3.wav")]
    [InlineData(RingtoneChoice.Signal, null)]
    public void LaSceltaDegliInterniVinceSuQuellaDegliEsterni(RingtoneChoice interni, string? file)
    {
        var impostazioni = new AppSettings
        {
            Ringtone = RingtoneChoice.Custom,
            RingtonePath = Wav("mia.wav"),
            InternalRingtone = interni,
            InternalRingtonePath = Wav("interni.wav"),
        };

        Assert.False(impostazioni.InternalRingtoneFollowsExternal());
        Assert.Equal(file, FileSuonatoDagliInterni(impostazioni));
        Assert.Equal("mia.wav", FileSuonato(impostazioni));
    }

    [Fact]
    public void GliInterniPossonoAvereUnFileProprio()
    {
        var impostazioni = new AppSettings
        {
            InternalRingtone = RingtoneChoice.Custom,
            InternalRingtonePath = Wav("interni.wav"),
        };

        Assert.Equal("interni.wav", FileSuonatoDagliInterni(impostazioni));
        Assert.Equal("ringtone3.wav", FileSuonato(impostazioni));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(@"\\host\share\interni.wav")]
    [InlineData(@"C:\non-esiste\interni.wav")]
    public void UnFileDegliInterniCheNonSuonaFaSuonareLaSuoneria1(string? percorso)
    {
        var impostazioni = new AppSettings { InternalRingtone = RingtoneChoice.Custom, InternalRingtonePath = percorso };

        Assert.Equal("ringtone1.wav", FileSuonatoDagliInterni(impostazioni));
    }

    // -----------------------------------------------------------------------
    // Le tre suonerie
    // -----------------------------------------------------------------------

    [Fact]
    public void LeTreSuonerieSonoBreviEHannoLoStessoLivello()
    {
        // La seconda e' registrata circa dieci decibel piu' forte: si abbassa alla
        // lettura. La prova misura i file veri, cosi' vale anche se uno viene
        // sostituito.
        var livelli = Suonerie.Proposte.ToDictionary(p => p.Nome, p => LivelloDb(Suonerie.CaricaProposta(p)));

        Assert.True(
            livelli.Values.Max() - livelli.Values.Min() <= 1.5,
            "Livelli troppo diversi: " + string.Join(", ", livelli.Select(l => $"{l.Key} {l.Value:0.0} dB")));

        foreach (var proposta in Suonerie.Proposte)
        {
            var durata = Suonerie.CaricaProposta(proposta).Durata;
            Assert.InRange(durata.TotalSeconds, 0.5, 4);
        }
    }

    [Fact]
    public void IlGuadagnoAbbassaIlSuonoDiQuantoDetto()
    {
        var file = Wav("livello.wav");

        var pieno = LivelloDb(SuonoInMemoria.Carica(file));
        var abbassato = LivelloDb(SuonoInMemoria.Carica(file, guadagnoDb: -10));

        Assert.Equal(pieno - 10, abbassato, 1);
    }

    /// <summary>Livello medio delle parti che suonano, in decibel.</summary>
    private static double LivelloDb(SuonoInMemoria suono)
    {
        var lettore = suono.NuovoLettore();
        var campioni = new List<float>();
        var blocco = new float[4096];
        int letti;
        while ((letti = lettore.Read(blocco.AsSpan())) > 0) campioni.AddRange(blocco.Take(letti));

        // A finestre di 50 millesimi, lasciando fuori i silenzi: le tre suonerie hanno
        // pause diverse, e contarle abbasserebbe il livello di chi ne ha di piu'.
        var finestra = Math.Max(1, suono.Frequenza / 20);
        var energie = new List<double>();
        for (var i = 0; i + finestra <= campioni.Count; i += finestra)
        {
            var energia = 0.0;
            for (var j = i; j < i + finestra; j++) energia += campioni[j] * campioni[j];
            energia /= finestra;
            if (energia > Math.Pow(10, -50 / 10.0)) energie.Add(energia);
        }

        return 10 * Math.Log10(energie.Average());
    }

    // -----------------------------------------------------------------------
    // Salvataggio, aggiornamento e pacchetti
    // -----------------------------------------------------------------------

    [Fact]
    public void UnaConfigurazioneScrittaPrimaDellaSceltaLasciaDecidereIlPercorso()
    {
        var cartella = Directory.CreateDirectory(Path.Combine(_cartella, "vecchia")).FullName;
        File.WriteAllText(
            Path.Combine(cartella, "settings.json"),
            """{ "schemaVersion": 4, "language": "it-IT", "ringtonePath": "C:\\suoni\\mia.wav" }""",
            Encoding.UTF8);

        var impostazioni = new SettingsService(cartella).Load();

        Assert.Null(impostazioni.Ringtone);
        Assert.Equal(RingtoneChoice.Custom, impostazioni.EffectiveRingtone());
    }

    [Fact]
    public void LaSceltaSalvataSopravviveAlRiavvio()
    {
        var cartella = Directory.CreateDirectory(Path.Combine(_cartella, "riavvio")).FullName;
        var servizio = new SettingsService(cartella);

        Assert.True(servizio.Save(servizio.Load() with { Ringtone = RingtoneChoice.Signal }));

        Assert.Equal(RingtoneChoice.Signal, new SettingsService(cartella).Load().Ringtone);
        Assert.Contains("\"Signal\"", File.ReadAllText(Path.Combine(cartella, "settings.json")), StringComparison.Ordinal);
    }

    [Fact]
    public void LaSceltaDegliInterniSopravviveAlRiavvio()
    {
        var cartella = Directory.CreateDirectory(Path.Combine(_cartella, "riavvio-interni")).FullName;
        var servizio = new SettingsService(cartella);
        var file = Wav("interni.wav");

        Assert.True(servizio.Save(servizio.Load() with
        {
            InternalRingtone = RingtoneChoice.Custom,
            InternalRingtonePath = file,
        }));

        var riletta = new SettingsService(cartella).Load();
        Assert.Equal(RingtoneChoice.Custom, riletta.InternalRingtone);
        Assert.Equal(file, riletta.InternalRingtonePath);
    }

    [Fact]
    public void UnaConfigurazioneDiPrimaNonHaLaSceltaDegliInterni()
    {
        var cartella = Directory.CreateDirectory(Path.Combine(_cartella, "vecchia-interni")).FullName;
        File.WriteAllText(
            Path.Combine(cartella, "settings.json"),
            """{ "schemaVersion": 4, "language": "it-IT", "ringtone": "Bundled3" }""",
            Encoding.UTF8);

        var impostazioni = new SettingsService(cartella).Load();

        Assert.Null(impostazioni.InternalRingtone);
        Assert.Equal(RingtoneChoice.Bundled1, impostazioni.EffectiveInternalRingtone());
    }

    [Fact]
    public void IlPacchettoAudioPortaLaScelta()
    {
        var origine = SettingsService.CreateTemporary("suoneria-origine");
        var destinazione = SettingsService.CreateTemporary("suoneria-destinazione");

        try
        {
            origine.Load();
            destinazione.Load();
            origine.Save(origine.Current with { Ringtone = RingtoneChoice.Bundled1 });

            var pacchetto = new ConfigurationBundleService(origine, new HotkeyProfileStore(origine.DataDirectory))
                .Compose([SettingsSection.Audio], includeHotkeys: false, policy: null, revision: 1, description: null);

            Assert.True(new ConfigurationBundleService(destinazione, new HotkeyProfileStore(destinazione.DataDirectory))
                .Apply(pacchetto).Success);

            Assert.Equal(RingtoneChoice.Bundled1, destinazione.Current.Ringtone);
        }
        finally
        {
            try { Directory.Delete(origine.DataDirectory, recursive: true); } catch (IOException) { }
            try { Directory.Delete(destinazione.DataDirectory, recursive: true); } catch (IOException) { }
        }
    }

    [Theory]
    [InlineData(@"C:\suoni\interni.wav", @"C:\suoni\interni.wav")]
    [InlineData(@"\\host\share\interni.wav", @"C:\locale\mia.wav")]
    public void IlPacchettoAudioPortaLaSuoneriaDegliInterniMaNonUnPercorsoDiRete(string proposto, string atteso)
    {
        var origine = SettingsService.CreateTemporary("suoneria-interni-origine");
        var destinazione = SettingsService.CreateTemporary("suoneria-interni-destinazione");

        try
        {
            origine.Load();
            destinazione.Load();
            destinazione.Save(destinazione.Current with { InternalRingtonePath = @"C:\locale\mia.wav" });
            origine.Save(origine.Current with
            {
                InternalRingtone = RingtoneChoice.Custom,
                InternalRingtonePath = proposto,
            });

            var pacchetto = new ConfigurationBundleService(origine, new HotkeyProfileStore(origine.DataDirectory))
                .Compose([SettingsSection.Audio], includeHotkeys: false, policy: null, revision: 1, description: null);

            Assert.True(new ConfigurationBundleService(destinazione, new HotkeyProfileStore(destinazione.DataDirectory))
                .Apply(pacchetto).Success);

            // Aprire un file su \\host fa partire un'autenticazione verso quell'host
            // con l'identita' dell'operatore: il percorso di rete si scarta e resta
            // quello che c'era.
            Assert.Equal(RingtoneChoice.Custom, destinazione.Current.InternalRingtone);
            Assert.Equal(atteso, destinazione.Current.InternalRingtonePath);
        }
        finally
        {
            try { Directory.Delete(origine.DataDirectory, recursive: true); } catch (IOException) { }
            try { Directory.Delete(destinazione.DataDirectory, recursive: true); } catch (IOException) { }
        }
    }

    // -----------------------------------------------------------------------
    // Il pannello
    // -----------------------------------------------------------------------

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

    [Theory]
    [InlineData("RingtoneList")]
    [InlineData("InternalRingtoneList")]
    public void LElencoHaTutteLeScelteENessunaInPiu(string nome)
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var finestra = XDocument.Parse(Sorgente("SettingsWindow.xaml"));
        var elenco = finestra.Descendants().Single(e => (string?)e.Attribute(x + "Name") == nome);

        var etichette = elenco.Elements().Select(e => (string?)e.Attribute("Tag")).ToList();

        Assert.Equal(Enum.GetNames<RingtoneChoice>().Order(), etichette.Order());
        Assert.False(string.IsNullOrWhiteSpace((string?)elenco.Attribute(
            XName.Get("AutomationProperties.Name"))));

        // L'etichetta con il tasto di accesso porta all'elenco.
        Assert.Contains(finestra.Descendants(), e =>
            e.Name.LocalName == "Label"
            && (string?)e.Attribute("Target") == $"{{Binding ElementName={nome}}}"
            && ((string?)e.Attribute("Content"))?.Contains('_') == true);
    }

    [Fact]
    public void IlPannelloCaricaESalvaLaScelta()
    {
        var codice = Sorgente("SettingsWindow.xaml.cs");

        Assert.Matches(new Regex(@"SelectByTag\(RingtoneList,\s*settings\.EffectiveRingtone\(\)\.ToString\(\)\)"), codice);
        Assert.Matches(new Regex(@"Ringtone\s*=\s*SelectedRingtone\(\)"), codice);

        // Gli interni si aprono su quello che suona davvero, anche quando seguono gli
        // esterni, e si salvano con la loro scelta e il loro file.
        Assert.Matches(new Regex(@"SelectByTag\(InternalRingtoneList,\s*settings\.EffectiveInternalRingtone\(\)\.ToString\(\)\)"), codice);
        Assert.Matches(new Regex(@"InternalRingtonePath\.Text\s*=\s*settings\.EffectiveInternalRingtonePath\(\)"), codice);
        Assert.Matches(new Regex(@"InternalRingtone\s*=\s*SelectedInternalRingtone\(\)"), codice);
        Assert.Matches(new Regex(@"InternalRingtonePath\s*=\s*NullIfEmpty\(InternalRingtonePath\.Text\)"), codice);
    }
}
