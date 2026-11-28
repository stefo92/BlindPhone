using BlindPhone.App;
using BlindPhone.Core.Domain;
using BlindPhone.Infrastructure;
using BlindPhone.Telephony;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Le impostazioni nate dall'analisi docs/ANALISI-ACCOUNT-SIP.md, dal file al
/// motore telefonico.
/// </summary>
/// <remarks>
/// <para>
/// Il punto più delicato è la password del server di riserva: è un secondo destinatario, e
/// deve riceverla solo se qualcuno l'ha salvata con quell'indirizzo davanti. Un indirizzo
/// scritto a mano nel file non la riceve, come per il registrar principale.
/// </para>
/// <para>
/// L'altro è la riapplicazione a caldo: l'elenco dei prefissi vietati è una lista, e due
/// liste uguali lette in due momenti diversi non sono lo stesso oggetto. Senza la cautela
/// che hanno già i codec, ogni salvataggio del pannello rifarebbe la registrazione.
/// </para>
/// </remarks>
public sealed class ImpostazioniAnalisiAccountSipTests : IDisposable
{
    private readonly SettingsService _settings = SettingsService.CreateTemporary("analisi-account-sip");

    public ImpostazioniAnalisiAccountSipTests() => _settings.Load();

    public void Dispose()
    {
        try { Directory.Delete(_settings.DataDirectory, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static SipSettings Account() => new()
    {
        Id = "comune",
        Name = "Comune",
        Username = "200",
        Domain = "pbx.ente.it",
    };

    [Fact]
    public void DiPartenzaNienteCambiaVersoIlCentralino()
    {
        // La promessa fatta all'aggiornamento: nessuna porta nuova, nessun filtro, nessuna
        // regola di composizione, nessuna riserva.
        var opzioni = App.App.BuildAccountOptions(Account(), _settings);

        Assert.Equal(0, opzioni.LocalPort);
        Assert.False(opzioni.HasRtpPortRange);
        Assert.False(opzioni.AcceptCallsOnlyFromServer);
        Assert.True(opzioni.Dialing.IsEmpty);
        Assert.Null(opzioni.BackupRegistrar);
        Assert.False(opzioni.HasUsableBackup);
        Assert.Equal(DtmfMethod.Auto, opzioni.DtmfMethod);
        Assert.Equal(SipAccountOptions.DefaultRegistrationExpiry, opzioni.EffectiveRegistrationExpiry);
    }

    [Fact]
    public void LaPostazioneSiPresentaComeBlindPhoneConLaVersione()
    {
        var opzioni = App.App.BuildAccountOptions(Account(), _settings);

        Assert.StartsWith("BlindPhone/", opzioni.UserAgent, StringComparison.Ordinal);
        Assert.DoesNotContain("+", opzioni.UserAgent, StringComparison.Ordinal);

        // Uno spazio separerebbe due prodotti per la RFC 3261: «1.0.25.3 beta» diventa
        // «1.0.25.3-beta».
        Assert.DoesNotContain(" ", opzioni.UserAgent, StringComparison.Ordinal);
        Assert.DoesNotContain("sipsorcery", opzioni.UserAgent, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LoUserAgentSiSostituisceDalFile()
    {
        _settings.Save(_settings.Current with { Network = new NetworkSettings { UserAgent = "  Telefono/1.0  " } });

        Assert.Equal("Telefono/1.0", App.App.BuildAccountOptions(Account(), _settings).UserAgent);
    }

    [Fact]
    public void LePorteDellaReteArrivanoAlMotore()
    {
        _settings.Save(_settings.Current with
        {
            Network = new NetworkSettings { SipLocalPort = 5062, RtpPortMin = 16384, RtpPortMax = 16483 },
        });

        var opzioni = App.App.BuildAccountOptions(Account(), _settings);

        Assert.Equal(5062, opzioni.LocalPort);
        Assert.True(opzioni.HasRtpPortRange);
        Assert.Equal(16384, opzioni.RtpPortMin);
        Assert.Equal(16483, opzioni.RtpPortMax);
    }

    [Fact]
    public void LaPortaScrittaNellAccountVinceSuQuellaDellaPostazione()
    {
        _settings.Save(_settings.Current with { Network = new NetworkSettings { SipLocalPort = 5062 } });

        var opzioni = App.App.BuildAccountOptions(Account() with { LocalPort = 5070 }, _settings);

        Assert.Equal(5070, opzioni.LocalPort);
    }

    [Theory]
    [InlineData(16384, 16390)]
    [InlineData(80, 200)]
    [InlineData(65000, 70000)]
    public void UnIntervalloAudioInutilizzabileNonSiApplica(int prima, int ultima)
    {
        var opzioni = new SipAccountOptions { RtpPortMin = prima, RtpPortMax = ultima };

        Assert.False(opzioni.HasRtpPortRange);
    }

    [Theory]
    [InlineData(0, SipAccountOptions.DefaultRegistrationExpiry)]
    [InlineData(1, SipAccountOptions.MinRegistrationExpiry)]
    [InlineData(600, 600)]
    [InlineData(999999, SipAccountOptions.MaxRegistrationExpiry)]
    public void LaDurataDellaRegistrazioneRestaNeiLimiti(int scritta, int attesa)
    {
        Assert.Equal(attesa, new SipAccountOptions { RegistrationExpiry = scritta }.EffectiveRegistrationExpiry);
    }

    [Fact]
    public void LeRegoleDiComposizioneArrivanoAlMotoreConLaSogliaDegliInterni()
    {
        _settings.Save(_settings.Current with { Calls = _settings.Current.Calls with { MaxInternalNumberLength = 4 } });

        var account = Account() with
        {
            OutsideLinePrefix = "0",
            InternationalFormat = "National",
            BlockedPrefixes = ["+39 899", "199"],
        };

        var regole = App.App.BuildAccountOptions(account, _settings).Dialing;

        Assert.Equal("0", regole.OutsideLinePrefix);
        Assert.Equal(InternationalNumberFormat.National, regole.International);
        Assert.Equal(["899", "199"], regole.BlockedPrefixes);
        Assert.Equal(4, regole.MaxInternalNumberLength);
    }

    [Fact]
    public void LoStessoAccountConIDivietiLettoDueVolteNonRifaLaRegistrazione()
    {
        var account = Account() with { BlockedPrefixes = ["899", "00"], OutsideLinePrefix = "0" };

        var prima = App.App.BuildAccountOptions(account, _settings);
        var dopo = App.App.BuildAccountOptions(account with { BlockedPrefixes = ["899", "00"] }, _settings);

        Assert.True(LiveSettingsApplier.SameAccount(prima, dopo));
    }

    [Fact]
    public void UnDivietoNuovoRifaLaRegistrazione()
    {
        var prima = App.App.BuildAccountOptions(Account() with { BlockedPrefixes = ["899"] }, _settings);
        var dopo = App.App.BuildAccountOptions(Account() with { BlockedPrefixes = ["899", "00"] }, _settings);

        Assert.False(LiveSettingsApplier.SameAccount(prima, dopo));
    }

    // -----------------------------------------------------------------------
    // Server di riserva
    // -----------------------------------------------------------------------

    [Fact]
    public void LaRiservaRiceveLaPasswordSoloSeLeEStataAutorizzata()
    {
        var account = Account() with { BackupRegistrar = "pbx2.ente.it" };

        _settings.Secrets.SetForHost(account.PasswordKey, "segreta", account.EffectiveRegistrar);

        // Riserva scritta nel file, senza il gesto del pannello: niente password per lei.
        var senza = App.App.BuildAccountOptions(account, _settings);

        Assert.Equal("segreta", senza.Password);
        Assert.Equal(string.Empty, senza.BackupPassword);
        Assert.False(senza.HasUsableBackup);

        // Il pannello la salva per l'indirizzo della riserva.
        _settings.Secrets.SetForHost(account.BackupPasswordKey, "segreta", account.BackupRegistrar);

        var con = App.App.BuildAccountOptions(account, _settings);

        Assert.Equal("segreta", con.BackupPassword);
        Assert.True(con.HasUsableBackup);
    }

    [Fact]
    public void UnaRiservaSpostataAManoNonRiceveLaPassword()
    {
        var account = Account() with { BackupRegistrar = "pbx2.ente.it" };
        _settings.Secrets.SetForHost(account.BackupPasswordKey, "segreta", account.BackupRegistrar);

        var spostata = App.App.BuildAccountOptions(account with { BackupRegistrar = "altro.server.it" }, _settings);

        Assert.Equal(string.Empty, spostata.BackupPassword);
        Assert.False(spostata.HasUsableBackup);
    }

    [Fact]
    public void UnaRiservaUgualeAlPrincipaleNonEUnaRiserva()
    {
        var opzioni = new SipAccountOptions
        {
            Domain = "pbx.ente.it",
            BackupRegistrar = "PBX.ente.it",
            BackupPassword = "segreta",
        };

        Assert.False(opzioni.HasUsableBackup);
    }

    // -----------------------------------------------------------------------
    // Persistenza e pacchetto
    // -----------------------------------------------------------------------

    [Fact]
    public void ICampiNuoviSopravvivonoAlRiavvio()
    {
        var account = Account() with
        {
            BackupRegistrar = "pbx2.ente.it",
            AcceptCallsOnlyFromServer = true,
            DtmfMethod = "SipInfo",
            OutsideLinePrefix = "0",
            InternationalFormat = "DoubleZero",
            BlockedPrefixes = ["899", "00"],
            ForwardingOnCode = "*71",
            ForwardingOffCode = "*071",
            ForwardingTarget = "201",
            RegistrationExpiry = 600,
        };

        Assert.True(_settings.Save(_settings.Current with
        {
            SipAccounts = [account],
            DefaultSipAccountId = account.Id,
            Network = new NetworkSettings { SipLocalPort = 5062, RtpPortMin = 16384, RtpPortMax = 16483 },
            ForwardedAccountIds = [account.Id],
        }));

        var riletto = new SettingsService(_settings.DataDirectory).Load();
        var a = riletto.SipAccounts.Single();

        Assert.Equal("pbx2.ente.it", a.BackupRegistrar);
        Assert.True(a.AcceptCallsOnlyFromServer);
        Assert.Equal("SipInfo", a.DtmfMethod);
        Assert.Equal("0", a.OutsideLinePrefix);
        Assert.Equal("DoubleZero", a.InternationalFormat);
        Assert.Equal(["899", "00"], a.BlockedPrefixes);
        Assert.True(a.HasForwarding);
        Assert.Equal(600, a.RegistrationExpiry);
        Assert.Equal(5062, riletto.Network.SipLocalPort);
        Assert.Equal(16384, riletto.Network.RtpPortMin);
        Assert.Equal(["comune"], riletto.ForwardedAccountIds);
    }

    [Fact]
    public void UnFileScrittoPrimaDellAnalisiSiLeggeConIValoriDiSempre()
    {
        File.WriteAllText(_settings.SettingsPath, """
            {
              "schemaVersion": 6,
              "sipAccounts": [ { "id": "a", "name": "Vecchio", "username": "200", "domain": "pbx" } ]
            }
            """);

        var letto = new SettingsService(_settings.DataDirectory).Load();
        var a = letto.SipAccounts.Single();

        Assert.Null(a.BackupRegistrar);
        Assert.False(a.AcceptCallsOnlyFromServer);
        Assert.Equal("Auto", a.DtmfMethod);
        Assert.Empty(a.BlockedPrefixes);
        Assert.False(a.HasForwarding);
        Assert.Equal(0, letto.Network.RtpPortMin);
        Assert.Empty(letto.ForwardedAccountIds);
    }

    [Fact]
    public void IlPacchettoPortaLaReteSoloSeLaSezioneEDichiarata()
    {
        var servizio = new ConfigurationBundleService(_settings, new HotkeyProfileStore(_settings.DataDirectory));

        var pacchetto = new ConfigurationBundle
        {
            Formato = ConfigurationBundle.FormatMarker,
            Revisione = 5,
            Sezioni = [SettingsSection.Network],
            Impostazioni = new AppSettings
            {
                Network = new NetworkSettings { RtpPortMin = 20000, RtpPortMax = 20099 },
                ForwardedAccountIds = ["non-deve-arrivare"],
            },
        };

        Assert.True(servizio.Apply(pacchetto).Success);

        Assert.Equal(20000, _settings.Current.Network.RtpPortMin);

        // Lo stato della deviazione e' della postazione, non del pacchetto.
        Assert.Empty(_settings.Current.ForwardedAccountIds);
    }

    [Fact]
    public void LoStatoDellaDeviazioneNonViaggiaNelPacchettoDegliAccount()
    {
        var servizio = new ConfigurationBundleService(_settings, new HotkeyProfileStore(_settings.DataDirectory));

        var pacchetto = new ConfigurationBundle
        {
            Formato = ConfigurationBundle.FormatMarker,
            Revisione = 6,
            Sezioni = [SettingsSection.SipAccounts],
            Impostazioni = new AppSettings
            {
                SipAccounts = [Account()],
                DefaultSipAccountId = "comune",
                ForwardedAccountIds = ["comune"],
            },
        };

        Assert.True(servizio.Apply(pacchetto).Success);

        Assert.Empty(_settings.Current.ForwardedAccountIds);
    }
}
