using System.Text;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using BlindPhone.Infrastructure;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Le statistiche d'uso al primo avvio: il server predefinito, l'accensione di partenza
/// e chi può rispegnerle.
/// </summary>
/// <remarks>
/// <para>
/// <b>Il server c'è di partenza, e la casella la accende l'avvio, una volta sola.</b>
/// Vale per le installazioni nuove e per quelle che si aggiornano, anche dove
/// l'operatore aveva risposto no alla domanda di prima o l'ente aveva bloccato la scheda
/// Diagnostica: è la scelta del committente del 12 dicembre 2026.
/// </para>
/// <para>
/// <b>Dopo, decide chi è davanti o chi amministra.</b> Le prove lo seguono dalla
/// configurazione vera: il file su disco, la voce delle versioni precedenti, la
/// migrazione, il pacchetto di configurazione applicato dopo. Le tre condizioni una per
/// una stanno nelle prove del core, <c>AccensioneDelleStatisticheTests</c>.
/// </para>
/// <para>
/// Nessuna di queste prove apre una connessione: la configurazione punta al server
/// vero, ma qui nessuno avvia il servizio delle statistiche.
/// </para>
/// </remarks>
public sealed class PrimoAvvioStatisticheTests : IDisposable
{
    /// <summary>
    /// Una chiave di progetto con la forma giusta e nessun valore, scritta in due pezzi
    /// come nelle altre prove: vedi <c>StatisticheDusoReteTests</c>.
    /// </summary>
    private const string ChiaveFinta = "phc_" + "ProvaProvaProvaProvaProvaProvaProvaProvaPro";

    /// <summary>Una chiave personale, che il programma rifiuta: anche lei in due pezzi.</summary>
    private const string ChiavePersonale = "phx_" + "ProvaProvaProvaProvaProvaProvaProvaProvaPro";

    private readonly List<SettingsService> _postazioni = [];

    public void Dispose()
    {
        foreach (var cartella in _postazioni.Select(s => s.DataDirectory))
        {
            try
            {
                Directory.Delete(cartella, recursive: true);
            }
            catch (IOException)
            {
                // La cartella temporanea si puo' lasciare: e' sotto %TEMP%.
            }
        }
    }

    private SettingsService Postazione(string etichetta)
    {
        var postazione = SettingsService.CreateTemporary(etichetta);
        _postazioni.Add(postazione);
        return postazione;
    }

    private static AppSettings Precedente(int schema, string indirizzo, string chiave, bool consenso = false) => new()
    {
        SchemaVersion = schema,
        Telemetry = new TelemetrySettings { ServerUrl = indirizzo, ProjectKey = chiave, Enabled = consenso },
    };

    // -----------------------------------------------------------------------
    // Il server predefinito
    // -----------------------------------------------------------------------

    [Fact]
    public void IlServerPredefinitoEQuelloDellAutore()
    {
        var predefinite = new AppSettings().Telemetry;

        Assert.Equal(TelemetrySettings.DefaultServerUrl, predefinite.ServerUrl);
        Assert.Equal(TelemetrySettings.DefaultProjectKey, predefinite.ProjectKey);
        Assert.Equal(
            "https://" + TelemetryDefault.AuthorServerHost + "/batch/",
            predefinite.BatchEndpoint?.AbsoluteUri);

        Assert.True(TelemetrySettings.IsProjectKey(TelemetrySettings.DefaultProjectKey), "la chiave predefinita deve essere una chiave di progetto");
        Assert.True(predefinite.IsConfigured);
        Assert.True(predefinite.IsAuthorServer);
    }

    [Fact]
    public void UnAltroServerNonEQuelloDellAutore()
    {
        var ente = new TelemetrySettings { ServerUrl = "https://statistiche.example.it/", ProjectKey = ChiaveFinta };

        Assert.True(ente.IsConfigured);
        Assert.False(ente.IsAuthorServer);
    }

    // -----------------------------------------------------------------------
    // L'accensione di partenza, sulla configurazione vera
    // -----------------------------------------------------------------------

    [Fact]
    public void UnaPostazioneNuovaLeAccendeUnaVoltaSola()
    {
        var postazione = Postazione("accensione-nuova");
        var impostazioni = postazione.Load();

        Assert.False(impostazioni.TelemetryDefaultApplied);
        Assert.False(impostazioni.Telemetry.IsActive);

        var accese = impostazioni.ApplyTelemetryDefault(out var appenaAccese);

        Assert.True(appenaAccese);
        Assert.True(accese.Telemetry.IsActive);
        Assert.True(accese.TelemetryDefaultApplied);
        Assert.True(postazione.Save(accese));

        // Si rilegge dal disco: l'accensione fatta deve sopravvivere al riavvio, e non
        // ripetersi.
        var riletta = postazione.Load();

        Assert.True(riletta.TelemetryDefaultApplied);
        Assert.True(riletta.Telemetry.IsActive);
        Assert.Same(riletta, riletta.ApplyTelemetryDefault(out var dinuovo));
        Assert.False(dinuovo, "l'accensione non va annunciata una seconda volta");
    }

    [Fact]
    public void ChiLeSpegneDopoLAccensioneLeRitrovaSpente()
    {
        var postazione = Postazione("accensione-spente");
        postazione.Save(postazione.Load().ApplyTelemetryDefault(out _));

        // Quello che fa la scheda Diagnostica quando l'operatore toglie la spunta.
        postazione.Save(postazione.Current with
        {
            Telemetry = postazione.Current.Telemetry with { Enabled = false },
        });

        var riletta = postazione.Load().ApplyTelemetryDefault(out var accese);

        Assert.False(accese);
        Assert.False(riletta.Telemetry.Enabled);
    }

    [Fact]
    public void UnaPostazioneAggiornataLeAccendeAncheSeAvevaRispostoNo()
    {
        // Il caso reale: un settings.json scritto dalla 1.0.28 dopo un no alla domanda
        // del primo avvio. La voce di allora non vale piu', e l'accensione arriva.
        var postazione = Postazione("accensione-dopo-un-no");

        File.WriteAllText(
            postazione.SettingsPath,
            $$"""
            {
              "schemaVersion": 6,
              "telemetryConsentAsked": true,
              "telemetry": {
                "serverUrl": "{{TelemetrySettings.DefaultServerUrl}}",
                "projectKey": "{{TelemetrySettings.DefaultProjectKey}}",
                "enabled": false
              }
            }
            """,
            Encoding.UTF8);

        var letta = postazione.Load();

        Assert.False(letta.TelemetryDefaultApplied);

        var accese = letta.ApplyTelemetryDefault(out var appenaAccese);

        Assert.True(appenaAccese);
        Assert.True(accese.Telemetry.IsActive);

        // La voce delle versioni precedenti sparisce al primo salvataggio.
        Assert.True(postazione.Save(accese));
        Assert.DoesNotContain("telemetryConsentAsked", File.ReadAllText(postazione.SettingsPath), StringComparison.Ordinal);
        Assert.Contains("\"telemetryDefaultApplied\": true", File.ReadAllText(postazione.SettingsPath), StringComparison.Ordinal);
    }

    [Fact]
    public void LeAccendeAncheDoveLEnteAvevaBloccatoLaDiagnostica()
    {
        // Scelta del committente: l'accensione di partenza vale anche qui, una volta.
        var bloccata = new AppSettings
        {
            SchemaVersion = 6,
            AppliedConfigurationRevision = 2,
            Policy = new ConfigurationPolicy { LockedSections = [SettingsSection.Diagnostics], Origin = PolicyOrigin.User },
            Telemetry = new TelemetrySettings { Enabled = false },
        };

        Assert.False(bloccata.Policy.CanEdit(SettingsSection.Diagnostics));

        var accese = bloccata.ApplyTelemetryDefault(out var appenaAccese);

        Assert.True(appenaAccese);
        Assert.True(accese.Telemetry.IsActive);
    }

    [Fact]
    public void ConLeStatisticheGiaAcceseNonSiAnnunciaNiente()
    {
        var gia = new AppSettings { Telemetry = new TelemetrySettings { Enabled = true } };

        var dopo = gia.ApplyTelemetryDefault(out var appenaAccese);

        Assert.False(appenaAccese);
        Assert.True(dopo.Telemetry.Enabled);
        Assert.True(dopo.TelemetryDefaultApplied);
    }

    [Theory]
    [InlineData("", TelemetrySettings.DefaultProjectKey, "senza indirizzo")]
    [InlineData("http://telemetry.curti.cloud/", TelemetrySettings.DefaultProjectKey, "con un indirizzo che non e' https")]
    [InlineData(TelemetrySettings.DefaultServerUrl, "", "senza chiave")]
    [InlineData(TelemetrySettings.DefaultServerUrl, ChiavePersonale, "con una chiave personale")]
    public void SenzaUnServerValidoNonSiAccendono(string indirizzo, string chiave, string come)
    {
        // Spuntata senza server non manderebbe niente, e «accese» sarebbe falso.
        // L'accensione conta comunque come fatta: un server che arriva dopo con il
        // pacchetto porta la propria casella.
        var impostazioni = new AppSettings
        {
            Telemetry = new TelemetrySettings { ServerUrl = indirizzo, ProjectKey = chiave },
        };

        var dopo = impostazioni.ApplyTelemetryDefault(out var appenaAccese);

        Assert.False(appenaAccese, come);
        Assert.False(dopo.Telemetry.Enabled, come);
        Assert.True(dopo.TelemetryDefaultApplied, come);
    }

    // -----------------------------------------------------------------------
    // Il pacchetto di configurazione
    // -----------------------------------------------------------------------

    /// <summary>
    /// Compone il pacchetto sulla postazione dell'amministratore, già passata
    /// dall'accensione di partenza, con la casella scelta da lui.
    /// </summary>
    private ConfigurationBundle PacchettoDellEnte(bool accese, ConfigurationPolicy? criterio)
    {
        var amministratore = Postazione("accensione-admin");
        var sua = amministratore.Load().ApplyTelemetryDefault(out _);
        amministratore.Save(sua with { Telemetry = sua.Telemetry with { Enabled = accese } });

        return new ConfigurationBundleService(amministratore, new HotkeyProfileStore(amministratore.DataDirectory))
            .Compose([SettingsSection.Diagnostics], includeHotkeys: false, policy: criterio, revision: 2, description: null);
    }

    private static void Applica(SettingsService postazione, ConfigurationBundle pacchetto)
    {
        var esito = new ConfigurationBundleService(postazione, new HotkeyProfileStore(postazione.DataDirectory))
            .Apply(pacchetto);

        Assert.True(esito.Success, esito.Message);
    }

    [Fact]
    public void LAccensioneDellAmministratoreNonViaggiaNelPacchetto()
    {
        // Se viaggiasse, le postazioni che ricevono il pacchetto non passerebbero mai
        // dall'accensione di partenza.
        var postazione = Postazione("accensione-operatore");
        postazione.Load();

        Applica(postazione, PacchettoDellEnte(accese: true, criterio: null));

        Assert.False(postazione.Current.TelemetryDefaultApplied);
    }

    [Theory]
    [InlineData(false, "senza blocco")]
    [InlineData(true, "con la Diagnostica bloccata")]
    public void UnPacchettoApplicatoDopoLAccensioneLeSpegneEResta(bool blocca, string come)
    {
        // E' l'ordine dell'avvio: prima l'accensione, poi il pacchetto. Un ente che le
        // vuole spente distribuisce una revisione nuova, e la sua scelta resta.
        var postazione = Postazione("accensione-poi-pacchetto");
        postazione.Save(postazione.Load().ApplyTelemetryDefault(out _));
        Assert.True(postazione.Current.Telemetry.IsActive, come);

        Applica(postazione, PacchettoDellEnte(
            accese: false,
            criterio: blocca ? new ConfigurationPolicy { LockedSections = [SettingsSection.Diagnostics] } : null));

        Assert.False(postazione.Current.Telemetry.Enabled, come);

        var avvioDopo = postazione.Load().ApplyTelemetryDefault(out var accese);

        Assert.False(accese, come);
        Assert.False(avvioDopo.Telemetry.Enabled, come);
    }

    // -----------------------------------------------------------------------
    // Le postazioni già installate
    // -----------------------------------------------------------------------

    [Fact]
    public void UnaPostazioneGiaInstallataRiceveIlServerAllAggiornamento()
    {
        var migrata = Precedente(schema: 4, indirizzo: string.Empty, chiave: string.Empty).Migrate();

        Assert.Equal(TelemetrySettings.DefaultServerUrl, migrata.Telemetry.ServerUrl);
        Assert.Equal(TelemetrySettings.DefaultProjectKey, migrata.Telemetry.ProjectKey);
        Assert.Equal(AppSettings.CurrentSchemaVersion, migrata.SchemaVersion);

        // La migrazione lascia la casella spenta: la accende l'avvio, e lo annuncia.
        Assert.False(migrata.Telemetry.Enabled);
        Assert.True(migrata.ApplyTelemetryDefault(out var accese).Telemetry.IsActive);
        Assert.True(accese);
    }

    [Fact]
    public void UnaPostazioneConLa1_0_21_1RiceveIlServerDelleStatisticheMaNonRifaLaMigrazioneDegliAggiornamenti()
    {
        // La 1.0.21.1 ha gia' portato lo schema a 5 con la migrazione degli
        // aggiornamenti, nata in parallelo a questa. Le statistiche sono la 6: se avessero
        // preso anche loro il 5, queste postazioni non le avrebbero mai ricevute.
        var dalla1_0_21_1 = Precedente(schema: 5, indirizzo: string.Empty, chiave: string.Empty) with
        {
            // Svuotato dopo la migrazione 5, per esempio perche' gli aggiornamenti li
            // distribuisce l'ente: non deve tornare pieno.
            Updates = new UpdateSettings { ServerUrl = string.Empty },
        };

        var migrata = dalla1_0_21_1.Migrate();

        Assert.Equal(TelemetrySettings.DefaultServerUrl, migrata.Telemetry.ServerUrl);
        Assert.Equal(TelemetrySettings.DefaultProjectKey, migrata.Telemetry.ProjectKey);
        Assert.False(migrata.Telemetry.Enabled);
        Assert.Equal(string.Empty, migrata.Updates.ServerUrl);
        Assert.Equal(AppSettings.CurrentSchemaVersion, migrata.SchemaVersion);
    }

    [Fact]
    public void IlFileDiUnaVersionePrecedenteRiceveIlServerAllaLettura()
    {
        // Il caso reale: un settings.json scritto dalla 1.0.20, con indirizzo e chiave
        // vuoti perche' quelli erano i valori predefiniti.
        var postazione = Postazione("domanda-aggiornata");

        File.WriteAllText(
            postazione.SettingsPath,
            """
            {
              "schemaVersion": 4,
              "telemetry": {
                "serverUrl": "",
                "projectKey": "",
                "enabled": false
              }
            }
            """,
            Encoding.UTF8);

        var letta = postazione.Load();

        Assert.Equal(TelemetrySettings.DefaultServerUrl, letta.Telemetry.ServerUrl);
        Assert.Equal(TelemetrySettings.DefaultProjectKey, letta.Telemetry.ProjectKey);
        Assert.False(letta.TelemetryDefaultApplied);
        Assert.True(letta.ApplyTelemetryDefault(out _).Telemetry.IsActive);
    }

    [Theory]
    [InlineData("https://statistiche.example.it/", ChiaveFinta, "un server e una chiave dell'ente")]
    [InlineData("https://statistiche.example.it/", "", "un server senza chiave")]
    [InlineData("", ChiaveFinta, "una chiave senza server")]
    public void UnServerSceltoDaQualcunoNonSiTocca(string indirizzo, string chiave, string che)
    {
        // Anche scritti a meta', sono una scelta di chi amministra: la migrazione li
        // lascia come sono.
        var migrata = Precedente(schema: 4, indirizzo, chiave).Migrate();

        Assert.True(indirizzo == migrata.Telemetry.ServerUrl, $"{che}: l'indirizzo e' cambiato");
        Assert.True(chiave == migrata.Telemetry.ProjectKey, $"{che}: la chiave e' cambiata");
    }

    [Fact]
    public void UnaCasellaSpuntataSenzaServerRiparteSpentaELaRiaccendeLAvvio()
    {
        // La migrazione 6 la spegne, come prima; poi l'accensione di partenza la
        // riaccende, e questa volta lo annuncia.
        var migrata = Precedente(schema: 4, string.Empty, string.Empty, consenso: true).Migrate();

        Assert.False(migrata.Telemetry.Enabled);
        Assert.True(migrata.ApplyTelemetryDefault(out var accese).Telemetry.IsActive);
        Assert.True(accese);
    }

    [Fact]
    public void UnConsensoAccesoVersoUnServerSceltoNonSiTocca()
    {
        var migrata = Precedente(schema: 4, "https://statistiche.example.it/", ChiaveFinta, consenso: true).Migrate();

        Assert.True(migrata.Telemetry.Enabled);
        migrata.ApplyTelemetryDefault(out var accese);
        Assert.False(accese, "erano gia' accese: non c'e' niente da annunciare");
    }

    [Fact]
    public void ChiSvuotaIlServerDopoLAggiornamentoLoRitrovaVuoto()
    {
        // La migrazione avviene una volta: dopo, un indirizzo vuoto e' una scelta.
        var svuotata = Precedente(AppSettings.CurrentSchemaVersion, string.Empty, string.Empty).Migrate();

        Assert.True(svuotata.Telemetry.ServerUrl.Length == 0, "l'indirizzo svuotato deve restare vuoto");
        Assert.True(svuotata.Telemetry.ProjectKey.Length == 0, "la chiave svuotata deve restare vuota");
        Assert.False(svuotata.ApplyTelemetryDefault(out _).Telemetry.IsActive);
    }

    [Fact]
    public void LaMigrazioneEIdempotente()
    {
        var una = Precedente(schema: 4, string.Empty, string.Empty).Migrate();
        var due = una.Migrate();

        Assert.Equal(una.Telemetry, due.Telemetry);
        Assert.Equal(una.SchemaVersion, due.SchemaVersion);
    }

    // -----------------------------------------------------------------------
    // L'avvio
    // -----------------------------------------------------------------------

    private static string CartellaApp()
    {
        var cartella = new DirectoryInfo(AppContext.BaseDirectory);

        while (cartella is not null)
        {
            var candidato = Path.Combine(cartella.FullName, "src", "BlindPhone.App");
            if (Directory.Exists(candidato)) return candidato;

            cartella = cartella.Parent;
        }

        throw new DirectoryNotFoundException("Cartella dell'applicazione non trovata");
    }

    [Fact]
    public void LAvvioLeAccendePrimaDelPacchettoELoDiceAFinestraAperta()
    {
        var codice = File.ReadAllText(Path.Combine(CartellaApp(), "App.xaml.cs"));

        var accensione = codice.IndexOf("var statisticheAccese = TurnOnTelemetryByDefault(", StringComparison.Ordinal);
        var pacchetto = codice.IndexOf("settings = ApplyProvisioning(settings);", StringComparison.Ordinal);
        var principale = codice.IndexOf("window.Show();", StringComparison.Ordinal);
        var annuncio = codice.IndexOf("AnnounceTelemetryTurnedOn(statisticheAccese);", StringComparison.Ordinal);

        Assert.True(accensione >= 0 && pacchetto > accensione, "l'accensione va fatta prima del pacchetto di configurazione");
        Assert.True(principale > pacchetto, "la finestra principale si apre dopo il pacchetto");
        Assert.True(annuncio > principale, "l'accensione si dice a finestra principale aperta");
    }

    [Fact]
    public void LaFinestraDellaDomandaNonCePiu()
        => Assert.False(File.Exists(Path.Combine(CartellaApp(), "TelemetryConsentWindow.xaml")));
}
