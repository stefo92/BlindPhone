using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// Regole di composizione dell'account: prefisso della linea esterna, numeri con il più,
/// numeri vietati.
/// </summary>
/// <remarks>
/// <para>
/// Lotto 2 dell'analisi docs/ANALISI-ACCOUNT-SIP.md, nella forma decisa con D2:
/// tre campi semplici al posto di una sintassi a regole.
/// </para>
/// <para>
/// Le prove sui confini contano quanto quelle sulla regola: un prefisso aggiunto a un
/// interno, o un divieto che blocca un collega perché il suo interno comincia con 899,
/// toglierebbe all'operatore proprio le chiamate che fa di più.
/// </para>
/// </remarks>
public sealed class RegoleDiComposizioneTests
{
    private static readonly DialingRules ConZero = new() { OutsideLinePrefix = "0" };

    [Fact]
    public void SenzaRegoleParteQuelloCheEScritto()
    {
        var decisione = DialingRules.None.Apply("+39 06 1234 567");

        Assert.False(decisione.IsBlocked);
        Assert.False(decisione.IsRewritten);
        Assert.Equal("+39 06 1234 567", decisione.Dialed);
    }

    [Fact]
    public void IlPrefissoVaDavantiAiNumeriEsterni()
    {
        Assert.Equal("00612345678", ConZero.Apply("06 1234 5678").Dialed);
        Assert.Equal("03491234567", ConZero.Apply("349-123-4567").Dialed);
    }

    [Theory]
    [InlineData("200")]
    [InlineData("4021")]
    [InlineData("12345")]
    public void IlPrefissoNonToccaGliInterni(string interno)
    {
        Assert.Equal(interno, ConZero.Apply(interno).Dialed);
    }

    [Theory]
    [InlineData("*97")]
    [InlineData("*71200")]
    [InlineData("#21#")]
    [InlineData("sip:200@pbx.ente.it")]
    [InlineData("812345678@zoomcrc.com")]
    [InlineData("Mario Rossi")]
    public void LeRegoleNonToccanoCodiciIndirizziENomi(string destinazione)
    {
        var regole = ConZero with { BlockedPrefixes = ["8"], International = InternationalNumberFormat.DoubleZero };

        var decisione = regole.Apply(destinazione);

        Assert.False(decisione.IsBlocked);
        Assert.Equal(destinazione, decisione.Dialed);
    }

    [Fact]
    public void LaSogliaDegliInterniELaStessaDellaSchedaChiamate()
    {
        var regole = ConZero with { MaxInternalNumberLength = 3 };

        Assert.Equal("200", regole.Apply("200").Dialed);
        Assert.Equal("04021", regole.Apply("4021").Dialed);
    }

    [Fact]
    public void INumeriItalianiTornanoNazionali()
    {
        var regole = new DialingRules { International = InternationalNumberFormat.National };

        Assert.Equal("0612345678", regole.Apply("+39 06 1234 5678").Dialed);
        Assert.Equal("0612345678", regole.Apply("0039 06 1234 5678").Dialed);
        Assert.Equal("3491234567", regole.Apply("+393491234567").Dialed);
    }

    [Fact]
    public void GliAltriPaesiPrendonoIlDoppioZero()
    {
        var regole = new DialingRules { International = InternationalNumberFormat.National };

        Assert.Equal("00442079460000", regole.Apply("+44 20 7946 0000").Dialed);
    }

    [Fact]
    public void ConIlDoppioZeroAncheGliItalianiLoPrendono()
    {
        var regole = new DialingRules { International = InternationalNumberFormat.DoubleZero };

        Assert.Equal("00390612345678", regole.Apply("+39 06 1234 5678").Dialed);
        Assert.Equal("00390612345678", regole.Apply("0039 06 1234 5678").Dialed);
    }

    [Fact]
    public void FormaNazionaleEPrefissoSiSommano()
    {
        var regole = ConZero with { International = InternationalNumberFormat.National };

        Assert.Equal("00612345678", regole.Apply("+39 06 1234 5678").Dialed);
        Assert.Equal("000442079460000", regole.Apply("+44 20 7946 0000").Dialed);
    }

    [Fact]
    public void IlPrefissoNonVaDavantiAlPiu()
    {
        // «0+39...» non e' un numero, e un centralino che riceve il piu' sa da se' che la
        // chiamata e' esterna.
        Assert.Equal("+390612345678", ConZero.Apply("+39 06 1234 5678").Dialed);
    }

    [Theory]
    [InlineData("899123456")]
    [InlineData("899 12 34 56")]
    [InlineData("+39 899 123456")]
    [InlineData("0039899123456")]
    public void UnNumeroVietatoSiBloccaComunqueSiaScritto(string numero)
    {
        var regole = new DialingRules { BlockedPrefixes = DialingRules.ParsePrefixes("899") };

        var decisione = regole.Apply(numero);

        Assert.True(decisione.IsBlocked);
        Assert.Equal("899", decisione.BlockedPrefix);
    }

    [Fact]
    public void IlDoppioZeroBloccaGliEsteriENonGliItaliani()
    {
        var regole = new DialingRules { BlockedPrefixes = ["00"] };

        Assert.True(regole.Apply("+44 20 7946 0000").IsBlocked);
        Assert.True(regole.Apply("0033 1 23 45 67 89").IsBlocked);
        Assert.False(regole.Apply("+39 06 1234 5678").IsBlocked);
        Assert.False(regole.Apply("06 1234 5678").IsBlocked);
    }

    [Fact]
    public void UnInternoNonSiBloccaMai()
    {
        // L'interno 8990 non e' un numero a sovrapprezzo: bloccarlo toglierebbe un collega.
        var regole = new DialingRules { BlockedPrefixes = ["899"] };

        Assert.False(regole.Apply("8990").IsBlocked);
    }

    [Fact]
    public void ConISoliDivietiUnNumeroAmmessoParteComEScritto()
    {
        // Chi ha configurato solo i divieti non deve vedere cambiare nient'altro, neanche
        // gli spazi.
        var regole = new DialingRules { BlockedPrefixes = ["899"] };

        var decisione = regole.Apply("06 1234 5678");

        Assert.False(decisione.IsRewritten);
        Assert.Equal("06 1234 5678", decisione.Dialed);
    }

    [Fact]
    public void LElencoDeiDivietiSiScriveComeVieneEDiventaNazionale()
    {
        var prefissi = DialingRules.ParsePrefixes("899\r\n +44 ; 0039\n899, 1 9 9\nnon valido");

        Assert.Equal(["899", "0044", "199"], prefissi);
    }

    [Fact]
    public void IlPrefissoDellaLineaEsternaTieneLeSoleCifre()
    {
        Assert.Equal("0", DialingRules.NormalizeOutsideLinePrefix(" 0 "));
        Assert.Equal("90", DialingRules.NormalizeOutsideLinePrefix("9-0"));
        Assert.Equal(string.Empty, DialingRules.NormalizeOutsideLinePrefix(null));
    }

    [Theory]
    [InlineData(null, InternationalNumberFormat.Keep)]
    [InlineData("sconosciuto", InternationalNumberFormat.Keep)]
    [InlineData("national", InternationalNumberFormat.National)]
    [InlineData("DoubleZero", InternationalNumberFormat.DoubleZero)]
    public void LaFormaInternazionaleSiLeggeOppureRestaComE(string? valore, InternationalNumberFormat attesa)
    {
        Assert.Equal(attesa, DialingRules.ParseInternational(valore));
    }

    // -----------------------------------------------------------------------
    // Il divieto detto all'operatore
    // -----------------------------------------------------------------------

    private static (FakeEngine Engine, RecordingAnnouncer Announcer, CallSessionManager Calls) Postazione()
    {
        var engine = new FakeEngine { Dialing = new DialingRules { BlockedPrefixes = ["899"] } };
        var announcer = new RecordingAnnouncer();
        var calls = new CallSessionManager(engine, announcer, new CallAnnouncementMapper(), new AnnouncementContext());

        return (engine, announcer, calls);
    }

    [Fact]
    public async Task UnNumeroVietatoNonSiComponeESiSentePerche()
    {
        var (engine, announcer, calls) = Postazione();

        var id = await calls.DialAsync("899 123 456");

        Assert.Equal(string.Empty, id);
        Assert.DoesNotContain(engine.Operations, o => o.StartsWith("dial:", StringComparison.Ordinal));
        Assert.True(announcer.Said("Numero non consentito"));
        Assert.Contains(EarconKind.CommandRejected, announcer.Earcons);
        Assert.Empty(calls.LiveCalls);
    }

    [Fact]
    public async Task UnNumeroAmmessoSiComponeComeSempre()
    {
        var (engine, announcer, calls) = Postazione();

        var id = await calls.DialAsync("06 1234 5678");

        Assert.NotEqual(string.Empty, id);
        Assert.Contains(engine.Operations, o => o.StartsWith("dial:06 1234 5678", StringComparison.Ordinal));
        Assert.False(announcer.Said("Numero non consentito"));
    }

    [Fact]
    public async Task UnTrasferimentoVersoUnNumeroVietatoNonParteELaProceduraResta()
    {
        var engine = new FakeEngine { Dialing = new DialingRules { BlockedPrefixes = ["899"] } };
        var announcer = new RecordingAnnouncer();
        var calls = new CallSessionManager(engine, announcer, new CallAnnouncementMapper(), new AnnouncementContext());
        var transfer = new TransferOrchestrator(
            engine, calls, announcer,
            options: new TransferOptions { ConfirmExternalDestinations = true });

        engine.SimulateIncoming("0212345678", "Mario Rossi");
        await Task.Delay(20);
        await calls.AnswerAsync();

        await transfer.HandleTransferKeyAsync();
        var partito = await transfer.BlindTransferNowAsync("899123456");

        Assert.False(partito);
        Assert.DoesNotContain(engine.Operations, o => o.StartsWith("blind:", StringComparison.Ordinal)
                                                       || o.StartsWith("dial:899", StringComparison.Ordinal));
        Assert.True(announcer.Said("Numero non consentito"));

        // Si resta sulla scelta della destinazione, con il chiamante in attesa: basta
        // scrivere un altro numero.
        Assert.Equal(TransferPhase.EnteringDestination, transfer.Phase);
    }
}
