using System.Net;
using System.Net.Sockets;
using System.Text;
using BlindPhone.Telephony;
using SIPSorcery.Media;
using SIPSorcery.Net;
using SIPSorcery.SIP.App;
using SIPSorceryMedia.Abstractions;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Il tipo di payload dei pacchetti inviati segue il codec con cui si codifica, anche
/// quando la risposta definitiva cambia il codec di quella anticipata.
/// </summary>
/// <remarks>
/// <para>
/// <b>Nasce dalla prova del 29 novembre 2026 sulla linea TIM portata dal FRITZ!Box
/// 7590.</b> Il centralino risponde all'offerta due volte: con il <c>183 Session
/// Progress</c>, che accetta G.722, G.729 e G.711 A-law e porta il tono di libero in
/// G.722, e con il <c>200 OK</c>, che accetta solo G.729 e G.711 A-law perché la linea
/// verso il cellulare il G.722 non lo porta.
/// </para>
/// <para>
/// La libreria SIP sceglie il tipo di payload al primo pacchetto, durante il 183, e non
/// lo ricalcola più; il codificatore invece passa al G.729 alla risposta. Da lì la
/// postazione mandava G.729 etichettato come G.722, e il FRITZ!Box lo decodificava come
/// G.722 — le sue statistiche dicevano <c>DE=G722</c> — cioè come un rumore metallico
/// senza voce.
/// </para>
/// <para>
/// I pacchetti si leggono da un socket vero sul ritorno, al posto del centralino: è il
/// tipo di payload scritto nell'intestazione RTP quello che l'altra parte usa per
/// decodificare, ed è quello che va controllato.
/// </para>
/// </remarks>
public sealed class TipoDiPayloadTests
{
    private const int G722 = 9;
    private const int G729 = 18;
    private const int Pcma = 8;

    private static readonly TimeSpan Attesa = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Sessione con i codec dell'account del FRITZ!Box, nel suo ordine: G.722, G.729,
    /// G.711 A-law.
    /// </summary>
    /// <remarks>
    /// L'ordine si impone come fa <c>SipTelephonyEngine.ApplyCodecOrder</c>: la libreria
    /// li elencherebbe nel proprio, e in una risposta con più codec sceglie il primo
    /// della preferenza locale.
    /// </remarks>
    private static AudioOnlyMediaSession Sessione()
    {
        var sorgente = new AudioExtrasSource(
            new AudioEncoder(),
            new AudioSourceOptions { AudioSource = AudioSourcesEnum.Silence });

        sorgente.RestrictFormats(f => f.Codec is AudioCodecsEnum.G722 or AudioCodecsEnum.G729 or AudioCodecsEnum.PCMA);

        var sessione = new AudioOnlyMediaSession(new VoIPMediaSessionConfig
        {
            MediaEndPoint = new MediaEndPoints { AudioSource = sorgente },
        });

        var capacita = sessione.AudioLocalTrack.Capabilities;
        var ordinate = capacita
            .OrderBy(c => c.Name().ToUpperInvariant() switch
            {
                "G722" => 0,
                "G729" => 1,
                "PCMA" => 2,
                _ => int.MaxValue,
            })
            .ToList();

        capacita.Clear();
        capacita.AddRange(ordinate);

        return sessione;
    }

    /// <summary>Una risposta del centralino che accetta i codec indicati, nell'ordine dato.</summary>
    private static SDP Risposta(int porta, params int[] codec)
    {
        var testo = new StringBuilder()
            .Append("v=0\r\n")
            .Append("o=user 13007425 13007425 IN IP4 127.0.0.1\r\n")
            .Append("s=-\r\n")
            .Append("c=IN IP4 127.0.0.1\r\n")
            .Append("t=0 0\r\n")
            .Append($"m=audio {porta} RTP/AVP {string.Join(' ', codec)} 101\r\n");

        foreach (var id in codec)
        {
            testo.Append(id switch
            {
                G722 => "a=rtpmap:9 G722/8000\r\n",
                G729 => "a=rtpmap:18 G729/8000\r\na=fmtp:18 annexb=no\r\n",
                Pcma => "a=rtpmap:8 PCMA/8000\r\n",
                _ => throw new ArgumentOutOfRangeException(nameof(codec)),
            });
        }

        testo
            .Append("a=rtpmap:101 telephone-event/8000\r\n")
            .Append("a=fmtp:101 0-15\r\n")
            .Append("a=sendrecv\r\n");

        return SDP.ParseSDPDescription(testo.ToString());
    }

    private static int Porta(UdpClient socket) => ((IPEndPoint)socket.Client.LocalEndPoint!).Port;

    /// <summary>Spedisce un pacchetto e legge, dal lato del centralino, il tipo di payload.</summary>
    private static async Task<int> TipoSpedito(AudioOnlyMediaSession sessione, UdpClient centralino, int byteDiVoce)
    {
        sessione.SendAudio(160, new byte[byteDiVoce]);

        using var limite = new CancellationTokenSource(Attesa);
        var ricevuto = await centralino.ReceiveAsync(limite.Token);

        // Il secondo byte dell'intestazione RTP: il bit di marcatura e i sette bit del
        // tipo di payload (RFC 3550 §5.1).
        return ricevuto.Buffer[1] & 0x7F;
    }

    [Fact]
    public async Task IlTipoDiPayloadSegueIlCodecDellaRispostaDefinitiva()
    {
        using var centralino = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        using var sessione = Sessione();
        sessione.CreateOffer(IPAddress.Loopback);

        // Il 183: tre codec accettati, si parte con il primo della preferenza locale.
        Assert.Equal(SetDescriptionResultEnum.OK, sessione.SetRemoteDescription(SdpType.answer, Risposta(Porta(centralino), G722, G729, Pcma)));
        Assert.Equal(G722, await TipoSpedito(sessione, centralino, 160));

        // Il 200 OK: il G.722 sparisce. Il codificatore passa al G.729, e l'etichetta
        // deve passarci con lui.
        Assert.Equal(SetDescriptionResultEnum.OK, sessione.SetRemoteDescription(SdpType.answer, Risposta(Porta(centralino), G729, Pcma)));

        Assert.Equal(G729, sessione.AudioLocalTrack.Capabilities[0].ID);
        Assert.Equal(G729, await TipoSpedito(sessione, centralino, 20));
        Assert.Equal(G729, sessione.AudioStream.NegotiatedFormat.ID);
    }

    [Fact]
    public async Task LaStessaRispostaRipetutaNonCambiaNulla()
    {
        // E' il caso di Yeastar verso l'esterno: il 183 e il 200 portano la stessa
        // descrizione, e il tipo di payload deve restare quello di prima.
        using var centralino = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        using var sessione = Sessione();
        sessione.CreateOffer(IPAddress.Loopback);

        sessione.SetRemoteDescription(SdpType.answer, Risposta(Porta(centralino), G729, Pcma));
        Assert.Equal(G729, await TipoSpedito(sessione, centralino, 20));

        sessione.SetRemoteDescription(SdpType.answer, Risposta(Porta(centralino), G729, Pcma));
        Assert.Equal(G729, await TipoSpedito(sessione, centralino, 20));
    }

    [Fact]
    public async Task UnaRispostaPrimaDelPrimoPacchettoLasciaLaSceltaAllaLibreria()
    {
        // Nessun pacchetto partito durante il 183: non c'e' niente da riallineare, e la
        // scelta avviene al primo pacchetto sulla risposta definitiva, come sempre.
        using var centralino = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        using var sessione = Sessione();
        sessione.CreateOffer(IPAddress.Loopback);

        sessione.SetRemoteDescription(SdpType.answer, Risposta(Porta(centralino), G722, G729, Pcma));
        sessione.SetRemoteDescription(SdpType.answer, Risposta(Porta(centralino), G729, Pcma));

        Assert.Equal(G729, await TipoSpedito(sessione, centralino, 20));
    }

    [Fact]
    public void LaLibreriaPermetteAncoraDiRiallineareIlFormatoDiInvio()
    {
        // Il riallineamento azzera un campo privato della libreria. Se un aggiornamento
        // di SIPSorcery lo toglie o lo rinomina, il suono metallico torna senza un
        // errore: lo deve dire questa prova.
        Assert.True(AudioOnlyMediaSession.CanRealignSendingFormat);
    }
}
