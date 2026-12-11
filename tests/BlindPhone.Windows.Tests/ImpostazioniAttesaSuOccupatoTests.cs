using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using BlindPhone.Infrastructure;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// La sezione «colleagueWait» di settings.json: dove sta, che cosa contiene di partenza,
/// come arriva al servizio. Vedi docs/ANALISI-ATTESA-SU-OCCUPATO.md.
/// </summary>
public sealed class ImpostazioniAttesaSuOccupatoTests : IDisposable
{
    private readonly SettingsService _settings = SettingsService.CreateTemporary("attesa-su-occupato");

    public ImpostazioniAttesaSuOccupatoTests() => _settings.Load();

    public void Dispose()
    {
        try { Directory.Delete(_settings.DataDirectory, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public void DiPartenzaESpentaEUnFileSenzaSezioneLaRiceveSpenta()
    {
        // Chi aggiorna ha un settings.json senza la sezione: deve restare tutto come prima.
        Assert.Equal(WaitMode.No, _settings.Current.ColleagueWait.Mode);

        File.WriteAllText(_settings.SettingsPath, """{ "schemaVersion": 6 }""");
        var letto = new SettingsService(_settings.DataDirectory).Load();

        Assert.Equal(WaitMode.No, letto.ColleagueWait.Mode);
        Assert.False(letto.ColleagueWait.Relay.IsConfigured);

        var opzioni = new ColleagueWaitOptions();
        letto.ColleagueWait.ApplyTo(opzioni);
        Assert.False(opzioni.IsEnabled);
    }

    [Fact]
    public void LaSezioneSiSalvaInSettingsJsonConIValoriScrittiPerNome()
    {
        Assert.True(_settings.Save(_settings.Current with
        {
            ColleagueWait = new ColleagueWaitSettings
            {
                Mode = WaitMode.Appoggio,
                Relay = new RelayExtensionSettings { Extension = "4099", LocalPort = 5070 },
                HandOver = HandOverMoment.Annuncio,
                Expiry = WaitExpiry.Segreteria,
                VoicemailPrefix = "*97",
            },
        }));

        var testo = File.ReadAllText(_settings.SettingsPath);

        // Il tecnico che apre il file deve leggere nomi, non numeri.
        Assert.Contains("\"colleagueWait\"", testo, StringComparison.Ordinal);
        Assert.Contains("\"Appoggio\"", testo, StringComparison.Ordinal);
        Assert.Contains("\"Annuncio\"", testo, StringComparison.Ordinal);

        // La password dell'interno d'appoggio non passa mai dal file: sta nell'archivio
        // cifrato dei segreti. Altre sezioni hanno chiavi con «password» nel nome, che
        // indicano dove sta il segreto: qui si guarda solo la sezione nuova.
        using var json = System.Text.Json.JsonDocument.Parse(testo);
        var sezione = json.RootElement.GetProperty("colleagueWait").GetRawText();
        Assert.DoesNotContain("password", sezione, StringComparison.OrdinalIgnoreCase);

        var riletto = new SettingsService(_settings.DataDirectory).Load().ColleagueWait;

        Assert.Equal(WaitMode.Appoggio, riletto.Mode);
        Assert.Equal("4099", riletto.Relay.Extension);
        Assert.Equal(5070, riletto.Relay.LocalPort);
        Assert.Equal(HandOverMoment.Annuncio, riletto.HandOver);
        Assert.Equal(WaitExpiry.Segreteria, riletto.Expiry);
        Assert.Equal("*97", riletto.VoicemailPrefix);
    }

    [Fact]
    public void IValoriFuoriMisuraScrittiAManoSiCorreggonoArrivandoAlServizio()
    {
        var sezione = new ColleagueWaitSettings
        {
            Mode = WaitMode.Linea,
            ProbeSeconds = 1,
            MaxWaitSeconds = 99999,
            MaxWaiting = 50,
            BusyCodes = "abc, 99",
            BusyCadence = "non e' una cadenza",
            Message = "   ",
        };

        var opzioni = new ColleagueWaitOptions();
        sezione.ApplyTo(opzioni);

        Assert.Equal(TimeSpan.FromSeconds(5), opzioni.ProbeInterval);
        Assert.Equal(TimeSpan.FromSeconds(3600), opzioni.MaxWait);
        Assert.Equal(ColleagueWaitOptions.AbsoluteMaxWaiting, opzioni.MaxWaiting);
        Assert.Equal(new[] { 486, 600 }, opzioni.BusyCodes);
        Assert.Equal(ToneCadence.DefaultBusy, opzioni.BusyCadence);
        Assert.Equal(ColleagueWaitOptions.DefaultMessage, opzioni.Message);
    }

    [Fact]
    public void LeOpzioniSiAggiornanoSullaStessaIstanza()
    {
        // Il servizio tiene la sua istanza: il salvataggio deve arrivargli senza ricostruirlo.
        var opzioni = new ColleagueWaitOptions();

        new ColleagueWaitSettings { Mode = WaitMode.Linea, ProbeSeconds = 30 }.ApplyTo(opzioni);
        Assert.Equal(WaitMode.Linea, opzioni.Mode);

        new ColleagueWaitSettings { Mode = WaitMode.No }.ApplyTo(opzioni);
        Assert.Equal(WaitMode.No, opzioni.Mode);
        Assert.Equal(TimeSpan.FromSeconds(20), opzioni.ProbeInterval);
    }
}
