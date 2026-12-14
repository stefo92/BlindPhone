using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// Verifica che le chiamate degli interni suonino con la loro suoneria, e le esterne
/// con l'altra.
/// </summary>
/// <remarks>
/// <para>
/// Nasce dalla richiesta di un utente che usa BlindPhone a casa: distinguere a orecchio
/// una chiamata di un collega, cioè di un interno di tre cifre, da una chiamata
/// dall'esterno (docs/ANALISI-RUBRICA-PERSONALE.md, §5). La regola è quella del
/// trasferimento, con la soglia della scheda Chiamate.
/// </para>
/// <para>
/// La suoneria si sceglie all'arrivo, prima della rubrica: per questo le prove
/// guardano il primo avvio della ripetizione, che parte senza aspettare niente.
/// </para>
/// </remarks>
public sealed class SuoneriaDegliInterniTests
{
    private static readonly TimeSpan Pausa = TimeSpan.FromSeconds(4);

    private sealed class Harness
    {
        public FakeEngine Engine { get; } = new();

        public RecordingEarconPlayer Earcons { get; } = new();

        public CallSessionManager Calls { get; }

        public Harness(int soglia = 3)
        {
            Calls = new CallSessionManager(
                Engine, new RecordingAnnouncer(), new CallAnnouncementMapper(), new AnnouncementContext(),
                earcons: Earcons)
            {
                MaxInternalNumberLength = soglia,
            };
        }
    }

    [Theory]
    [InlineData("201")]
    [InlineData("12")]
    public void UnInternoSuonaConLaSuoneriaDegliInterni(string numero)
    {
        var h = new Harness();

        h.Engine.SimulateIncoming(numero);

        Assert.Equal([EarconKind.IncomingInternalCall], h.Earcons.Started);
        Assert.Contains(EarconKind.IncomingInternalCall, h.Earcons.Repeating);
    }

    [Theory]
    [InlineData("1234")]
    [InlineData("0612345678")]
    [InlineData("3331234567")]
    [InlineData("+39 06 1234567")]
    [InlineData("+201")]
    [InlineData("")]
    [InlineData("anonymous")]
    public void UnNumeroEsternoONascostoSuonaConLaSuoneriaDelleEsterne(string numero)
    {
        var h = new Harness();

        h.Engine.SimulateIncoming(numero);

        Assert.Equal([EarconKind.IncomingCall], h.Earcons.Started);
    }

    [Fact]
    public void LaSogliaCambiataValeDallaChiamataSuccessiva()
    {
        var h = new Harness(soglia: 3);

        var prima = h.Engine.SimulateIncoming("1234");
        h.Engine.SimulateProgress(prima, CallTrigger.RemoteHangUp, CallEndReason.RemoteHangUp);

        // Salvata nel pannello: il gestore la riceve senza riavviare.
        h.Calls.MaxInternalNumberLength = 4;
        h.Engine.SimulateIncoming("1234");

        Assert.Equal([EarconKind.IncomingCall, EarconKind.IncomingInternalCall], h.Earcons.Started);
    }

    [Fact]
    public void LAnnuncioDiceInternoConLaStessaRegolaDellaSuoneria()
    {
        // Prima il motore usava cinque cifre fisse: con la soglia a 3, «1234» era un
        // interno per l'annuncio e un esterno per il trasferimento.
        var h = new Harness(soglia: 3);

        var interno = h.Engine.SimulateIncoming("201");
        var esterno = h.Engine.SimulateIncoming("1234");

        Assert.True(h.Calls.GetCall(interno)!.RemoteParty.IsInternal);
        Assert.False(h.Calls.GetCall(esterno)!.RemoteParty.IsInternal);
    }

    [Fact]
    public async Task PassandoAUnaChiamataDellAltroTipoCambiaSuono()
    {
        var h = new Harness();
        var prima = h.Engine.SimulateIncoming("201");
        h.Engine.SimulateIncoming("0612345678");

        await h.Calls.AnswerAsync();
        h.Engine.SimulateProgress(prima, CallTrigger.RemoteHangUp, CallEndReason.RemoteHangUp);

        // La suoneria degli interni si ferma, e quella delle esterne riprende dopo la
        // pausa di sempre: niente due suonerie insieme, niente squillo sovrapposto.
        Assert.Contains(EarconKind.IncomingInternalCall, h.Earcons.Stopped);
        Assert.DoesNotContain(EarconKind.IncomingInternalCall, h.Earcons.Repeating);
        Assert.Contains(EarconKind.IncomingCall, h.Earcons.Repeating);
        Assert.Equal((EarconKind.IncomingCall, Pausa, (TimeSpan?)Pausa), h.Earcons.StartCalls[^1]);
    }

    [Fact]
    public async Task PassandoAUnaChiamataDelloStessoTipoNonCambiaSuono()
    {
        var h = new Harness();
        var prima = h.Engine.SimulateIncoming("201");
        h.Engine.SimulateIncoming("202");

        await h.Calls.AnswerAsync();
        h.Engine.SimulateProgress(prima, CallTrigger.RemoteHangUp, CallEndReason.RemoteHangUp);

        Assert.All(h.Earcons.Started, k => Assert.Equal(EarconKind.IncomingInternalCall, k));
        Assert.Contains(EarconKind.IncomingInternalCall, h.Earcons.Repeating);
    }

    [Theory]
    [InlineData("201")]
    [InlineData("0612345678")]
    public void LaChiusuraFermaLaSuoneriaCheSuonava(string numero)
    {
        var h = new Harness();
        var id = h.Engine.SimulateIncoming(numero);

        h.Engine.SimulateProgress(id, CallTrigger.RemoteHangUp, CallEndReason.RemoteHangUp);

        Assert.Empty(h.Earcons.Repeating);
    }

    [Fact]
    public async Task LaChiusuraDelGestoreFermaTutteEDueLeSuonerie()
    {
        var h = new Harness();
        h.Engine.SimulateIncoming("201");

        await h.Calls.DisposeAsync();

        Assert.Contains(EarconKind.IncomingCall, h.Earcons.Stopped);
        Assert.Contains(EarconKind.IncomingInternalCall, h.Earcons.Stopped);
        Assert.Empty(h.Earcons.Repeating);
    }
}
