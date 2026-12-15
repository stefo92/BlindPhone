using BlindPhone.Infrastructure;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Le due proprietà dell'avvio aggiunte con la 1.0.29: se la rubrica personale ha
/// contatti, e se gli interni suonano diversi dalle chiamate esterne.
/// </summary>
/// <remarks>
/// La suoneria si traduce dalla configurazione, quindi qui si prova la traduzione. La
/// rubrica personale si chiede all'archivio, con un'attesa limitata: lo fissa la
/// lettura del sorgente, perché la composizione sta nel contenitore dell'applicazione.
/// </remarks>
public sealed class StatisticheFunzioniNuoveTests
{
    [Fact]
    public void DiPartenzaGliInterniSuonanoDiversi()
    {
        // Suoneria 3 per le esterne, Suoneria 1 per gli interni: il sì e' anche di chi
        // non ha mai aperto l'elenco.
        Assert.True(TelemetryFactsBuilder.FromSettings(new AppSettings(), "1.0.29").DistinctInternalRingtone);
    }

    [Fact]
    public void UnaPostazioneCheSegueLeEsterneSuonaUguale()
    {
        // La Suoneria 2 scelta prima della 1.0.29, e gli interni mai toccati: seguono.
        var impostazioni = new AppSettings { Ringtone = RingtoneChoice.Bundled2 };

        Assert.False(TelemetryFactsBuilder.InternalRingtoneDiffers(impostazioni));
    }

    [Theory]
    [InlineData(RingtoneChoice.Bundled1, RingtoneChoice.Bundled1, false)]
    [InlineData(RingtoneChoice.Bundled3, RingtoneChoice.Bundled3, false)]
    [InlineData(RingtoneChoice.Bundled3, RingtoneChoice.Signal, true)]
    [InlineData(RingtoneChoice.Signal, RingtoneChoice.Bundled1, true)]
    public void LaSceltaDelPannelloDecide(RingtoneChoice esterne, RingtoneChoice interni, bool diverse)
    {
        var impostazioni = new AppSettings { Ringtone = esterne, InternalRingtone = interni };

        Assert.Equal(diverse, TelemetryFactsBuilder.InternalRingtoneDiffers(impostazioni));
    }

    [Theory]
    [InlineData(@"C:\Suonerie\squillo.wav", @"C:\Suonerie\squillo.wav", false)]
    [InlineData(@"C:\Suonerie\squillo.wav", @"c:\suonerie\SQUILLO.wav", false)]
    [InlineData(@"C:\Suonerie\squillo.wav", @"C:\Suonerie\interni.wav", true)]
    public void DuePersonalizzateSonoUgualiSoloConLoStessoFile(string esterne, string interni, bool diverse)
    {
        var impostazioni = new AppSettings
        {
            Ringtone = RingtoneChoice.Custom,
            RingtonePath = esterne,
            InternalRingtone = RingtoneChoice.Custom,
            InternalRingtonePath = interni,
        };

        Assert.Equal(diverse, TelemetryFactsBuilder.InternalRingtoneDiffers(impostazioni));
    }

    [Fact]
    public void LaRubricaPersonaleSiChiedeAllArchivioSenzaAspettareTroppo()
    {
        // La configurazione non sa se ci sono contatti personali: li conosce solo
        // l'archivio, e la domanda non deve fermare le statistiche su un archivio occupato.
        Assert.False(TelemetryFactsBuilder.FromSettings(new AppSettings(), "1.0.29").PersonalContacts);

        var codice = SorgenteDellApplicazione();

        Assert.Contains("PersonalContacts = HaContattiPersonali(rubricaPersonale)", codice, StringComparison.Ordinal);
        Assert.Contains("conteggio.Wait(TimeSpan.FromSeconds(5)) && conteggio.Result > 0", codice, StringComparison.Ordinal);
    }

    private static string SorgenteDellApplicazione()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidato = Path.Combine(directory.FullName, "src", "BlindPhone.App", "App.xaml.cs");
            if (File.Exists(candidato)) return File.ReadAllText(candidato);
            directory = directory.Parent;
        }

        throw new FileNotFoundException("App.xaml.cs non trovato risalendo dalla cartella delle prove");
    }
}
