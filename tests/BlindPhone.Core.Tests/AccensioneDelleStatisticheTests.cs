using BlindPhone.Core.Services;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// Le statistiche d'uso accese di partenza: quando BlindPhone le accende da sé, che cosa
/// dice, e che cosa dice la guida.
/// </summary>
/// <remarks>
/// <para>
/// <b>Quando si accendono è una regola di tre condizioni</b>, e le prove le girano tutte
/// e otto: una volta sola, se sono spente, con un server valido. La scheda Diagnostica
/// bloccata non conta, per scelta del committente.
/// </para>
/// <para>
/// <b>Che cosa dice deve essere vero.</b> L'annuncio manda alla casella solo quando la
/// casella si può cambiare; la guida non parla più di un consenso che non c'è.
/// </para>
/// </remarks>
public sealed class AccensioneDelleStatisticheTests
{
    private static string Piatto(string testo) => string.Join(' ', testo.Split('\n').Select(r => r.Trim()));

    private static string ArgomentoDellaGuida() => Piatto(HelpBook.Build(HotkeyProfile.CreateDefault(), DateTimeOffset.Now)
        .Single(t => t.Id == HelpBook.UsageStatisticsTopicId).Text);

    // -----------------------------------------------------------------------
    // Quando si accendono
    // -----------------------------------------------------------------------

    [Fact]
    public void SiAccendonoUnaVoltaSolaSeSonoSpenteEConUnServer()
    {
        foreach (var giaFatta in new[] { false, true })
        foreach (var accese in new[] { false, true })
        foreach (var server in new[] { false, true })
        {
            var atteso = !giaFatta && !accese && server;

            Assert.True(
                atteso == TelemetryDefault.TurnsOn(giaFatta, accese, server),
                $"già fatta {giaFatta}, accese {accese}, server {server}: "
                + (atteso ? "andavano accese" : "non andavano accese"));
        }
    }

    // -----------------------------------------------------------------------
    // Che cosa dice
    // -----------------------------------------------------------------------

    [Fact]
    public void LAnnuncioDiceCheSonoAcceseEComeSiSpengono()
    {
        var annuncio = TelemetryDefault.Announcement(diagnosticsEditable: true);

        Assert.Contains("accese", annuncio, StringComparison.Ordinal);
        Assert.Contains("scheda Diagnostica", annuncio, StringComparison.Ordinal);
        Assert.Contains("Alt T", annuncio, StringComparison.Ordinal);
    }

    [Fact]
    public void ConLaDiagnosticaBloccataLAnnuncioNonMandaAUnaCasellaChiusa()
    {
        // La casella non si lascia cambiare: mandarci l'operatore sarebbe una promessa
        // falsa, e lui resterebbe a cercare un comando che non risponde.
        var annuncio = TelemetryDefault.Announcement(diagnosticsEditable: false);

        Assert.Contains("accese", annuncio, StringComparison.Ordinal);
        Assert.Contains("chi amministra la postazione", annuncio, StringComparison.Ordinal);
        Assert.DoesNotContain("Alt T", annuncio, StringComparison.Ordinal);
    }

    [Fact]
    public void LaGuidaDiceCheSonoAcceseDiPartenzaEFaDaInformativa()
    {
        var argomento = ArgomentoDellaGuida();

        Assert.Contains("Sono accese di partenza", argomento, StringComparison.Ordinal);
        Assert.Contains("se le spegni restano spente", argomento, StringComparison.Ordinal);
        Assert.Contains("Informativa, per il server dell'autore", argomento, StringComparison.Ordinal);
        Assert.Contains(TelemetryDefault.AuthorServerHost, argomento, StringComparison.Ordinal);
        Assert.Contains(HelpBook.AuthorEmail, argomento, StringComparison.Ordinal);
        Assert.Contains("Garante per la protezione dei dati personali", argomento, StringComparison.Ordinal);
    }

    [Fact]
    public void LInformativaNonParlaPiuDiUnConsensoCheNonCe()
    {
        // Accese di partenza, il sì dell'operatore non c'è: un'informativa che dicesse
        // «su quale base: il tuo consenso» direbbe il falso proprio sulla base giuridica.
        var argomento = ArgomentoDellaGuida();

        Assert.DoesNotContain("il tuo consenso", argomento, StringComparison.Ordinal);
        Assert.DoesNotContain("domanda del primo avvio", argomento, StringComparison.Ordinal);
        Assert.Contains("interesse legittimo", argomento, StringComparison.Ordinal);
        Assert.Contains("Puoi opporti quando vuoi", argomento, StringComparison.Ordinal);
    }
}
