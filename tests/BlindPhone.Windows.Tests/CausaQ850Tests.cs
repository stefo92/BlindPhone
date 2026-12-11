using BlindPhone.Telephony;
using SIPSorcery.SIP;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// La causa Q.850 che il centralino scrive nell'intestazione <c>Reason</c> di un rifiuto
/// arriva al resto del programma.
/// </summary>
/// <remarks>
/// Nasce dalla prova del 10 dicembre 2026 dell'attesa su occupato: il centralino
/// rifiutava l'interno occupato con 480 e causa 19, e un altro con 603 e causa 21. Il
/// registro diceva solo il codice, e per capire che cosa stesse succedendo si sono
/// dovute rileggere le risposte SIP per intero.
/// </remarks>
public sealed class CausaQ850Tests
{
    [Theory]
    [InlineData("SIP/2.0 603 Decline\r\nTo: <sip:4021@pbx.example>\r\nReason: Q.850;cause=21\r\nContent-Length: 0\r\n\r\n", 21)]
    [InlineData("SIP/2.0 480 Temporarily Unavailable\r\nReason: Q.850;cause=19\r\n\r\n", 19)]
    [InlineData("SIP/2.0 480 Temporarily Unavailable\r\nreason: Q.850 ; cause = 31 ; text=\"Normal\"\r\n\r\n", 31)]
    [InlineData("SIP/2.0 486 Busy Here\r\nReason: SIP;cause=486, Q.850;cause=17\r\n\r\n", 17)]
    public void LaCausaSiLeggeDallIntestazioneReason(string risposta, int causa)
        => Assert.Equal(causa, SipTelephonyEngine.Q850Cause(risposta));

    [Theory]
    [InlineData("SIP/2.0 486 Busy Here\r\nContent-Length: 0\r\n\r\n")]
    [InlineData("SIP/2.0 486 Busy Here\r\nReason: SIP;cause=486\r\n\r\n")]
    [InlineData("SIP/2.0 486 Busy Here\r\nX-Note: Reason: Q.850;cause=17\r\n\r\n")]
    [InlineData("")]
    [InlineData(null)]
    public void SenzaCausaQ850NonSiInventaNiente(string? risposta)
        => Assert.Null(SipTelephonyEngine.Q850Cause(risposta));

    [Fact]
    public void LaCausaSiLeggeAncheDaUnaRispostaDellaLibreria()
    {
        var risposta = SIPResponse.ParseSIPResponse(
            "SIP/2.0 603 Decline\r\n"
            + "Via: SIP/2.0/TLS 192.0.2.10:60931;branch=z9hG4bK1;rport\r\n"
            + "To: <sip:4021@pbx.example>;tag=a\r\n"
            + "From: <sip:201@pbx.example>;tag=b\r\n"
            + "Call-ID: prova\r\n"
            + "CSeq: 2 INVITE\r\n"
            + "Reason: Q.850;cause=21\r\n"
            + "Content-Length: 0\r\n\r\n");

        Assert.Equal(21, SipTelephonyEngine.Q850Cause(risposta));
        Assert.Null(SipTelephonyEngine.Q850Cause((SIPResponse?)null));
    }
}
