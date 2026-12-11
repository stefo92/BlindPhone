using System.Collections.Concurrent;
using System.Net;
using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Domain;
using BlindPhone.Telephony;
using SIPSorcery.SIP;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Le prove che avviano il motore telefonico vero, eseguite da sole.
/// </summary>
/// <remarks>
/// Il motore apre il trasporto SIP, la registrazione e i suoi temporizzatori, e lo fa per
/// davvero: in parallelo con le prove che misurano un cronometro — il server STUN muto che
/// deve far rinunciare entro due secondi e mezzo, ICE che deve connettersi entro dieci —
/// le ha fatte sforare sulla suite completa. Da sole, dopo le altre, non tolgono tempo a
/// nessuno.
/// </remarks>
[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class MotoreVeroCollection
{
    /// <summary>Nome della raccolta.</summary>
    public const string Nome = "Motore telefonico vero";
}

/// <summary>
/// Il motore telefonico vero contro un finto centralino sulla rete di loopback.
/// </summary>
/// <remarks>
/// <para>
/// Verifica dal vero tre cose dell'analisi docs/ANALISI-ACCOUNT-SIP.md: che il
/// centralino veda lo User-Agent di BlindPhone (prova V1), che il filtro delle chiamate
/// entranti respinga chi non è il centralino e lasci passare il centralino, e che il numero
/// composto arrivi al centralino con le regole dell'account applicate.
/// </para>
/// <para>
/// Lo «scanner» sta su <c>127.0.0.2</c>: su Windows tutta la rete 127/8 è di loopback, e un
/// mittente con un indirizzo diverso da quello del centralino è proprio il caso da provare.
/// </para>
/// </remarks>
[Collection(MotoreVeroCollection.Nome)]
public sealed class MotoreSulCentralinoFintoTests : IAsyncDisposable
{
    private static readonly TimeSpan Attesa = TimeSpan.FromSeconds(10);

    private readonly SIPTransport _centralino = new();
    private readonly SIPUDPChannel _canale;
    private readonly ConcurrentQueue<(SIPRequest Richiesta, SIPEndPoint Da)> _ricevute = new();
    private SipTelephonyEngine? _motore;
    private SIPTransport? _scanner;

    public MotoreSulCentralinoFintoTests()
    {
        _canale = new SIPUDPChannel(new IPEndPoint(IPAddress.Loopback, 0));
        _centralino.AddSIPChannel(_canale);

        _centralino.SIPTransportRequestReceived += async (_, remoto, richiesta) =>
        {
            _ricevute.Enqueue((richiesta, remoto));

            var codice = richiesta.Method switch
            {
                SIPMethodsEnum.REGISTER => SIPResponseStatusCodesEnum.Ok,
                SIPMethodsEnum.SUBSCRIBE => SIPResponseStatusCodesEnum.Ok,
                SIPMethodsEnum.OPTIONS => SIPResponseStatusCodesEnum.Ok,
                SIPMethodsEnum.INVITE => SIPResponseStatusCodesEnum.BusyHere,
                SIPMethodsEnum.ACK => (SIPResponseStatusCodesEnum?)null,
                _ => SIPResponseStatusCodesEnum.Ok,
            };

            if (codice is not { } c) return;

            var risposta = SIPResponse.GetResponse(richiesta, c, null);
            risposta.Header.To.ToTag ??= "pbx";

            if (richiesta.Method == SIPMethodsEnum.REGISTER)
            {
                risposta.Header.Contact = richiesta.Header.Contact;
                risposta.Header.Expires = 300;
            }

            await _centralino.SendResponseAsync(risposta);
        };
    }

    public async ValueTask DisposeAsync()
    {
        if (_motore is not null) await _motore.StopAsync(CancellationToken.None);
        _scanner?.Shutdown();
        _centralino.Shutdown();
    }

    private SipAccountOptions Account() => new()
    {
        Name = "Comune",
        Username = "200",
        Password = "segreta",
        Domain = $"127.0.0.1:{_canale.Port}",
        KeepAliveSeconds = 0,
        UserAgent = "BlindPhone/prova",
    };

    private async Task<SIPEndPoint> AvviaAsync(SipAccountOptions account)
    {
        _motore = new SipTelephonyEngine(account);
        await _motore.StartAsync(CancellationToken.None);

        Assert.True(await FinoAAsync(() => _motore.RegistrationState.IsReachable), "La registrazione non e' riuscita");

        return _ricevute.First(r => r.Richiesta.Method == SIPMethodsEnum.REGISTER).Da;
    }

    private static async Task<bool> FinoAAsync(Func<bool> condizione)
    {
        var limite = DateTime.UtcNow + Attesa;

        while (DateTime.UtcNow < limite)
        {
            if (condizione()) return true;
            await Task.Delay(50);
        }

        return condizione();
    }

    [Fact]
    public async Task IlCentralinoVedeLoUserAgentDiBlindPhone()
    {
        await AvviaAsync(Account());

        var register = _ricevute.First(r => r.Richiesta.Method == SIPMethodsEnum.REGISTER).Richiesta;

        Assert.Equal("BlindPhone/prova", register.Header.UserAgent);
    }

    [Fact]
    public async Task IlPrefissoDellaLineaEsternaArrivaAlCentralino()
    {
        await AvviaAsync(Account() with { Dialing = new DialingRules { OutsideLinePrefix = "0" } });

        await _motore!.DialAsync("06 1234 5678", CancellationToken.None);

        Assert.True(await FinoAAsync(() => _ricevute.Any(r => r.Richiesta.Method == SIPMethodsEnum.INVITE)),
            "L'invito non e' arrivato al centralino");

        var invite = _ricevute.First(r => r.Richiesta.Method == SIPMethodsEnum.INVITE).Richiesta;

        Assert.Equal("00612345678", invite.URI.User);
    }

    [Fact]
    public async Task ConOpusAttivoLInvitoLoOffrePerPrimo()
    {
        await AvviaAsync(Account() with { CodecPreference = ["OPUS", "G722", "PCMA"] });

        await _motore!.DialAsync("201", CancellationToken.None);

        Assert.True(await FinoAAsync(() => _ricevute.Any(r => r.Richiesta.Method == SIPMethodsEnum.INVITE)),
            "L'invito non e' arrivato al centralino");

        var sdp = _ricevute.First(r => r.Richiesta.Method == SIPMethodsEnum.INVITE).Richiesta.Body;

        Assert.Contains("a=rtpmap:111 opus/48000/2", sdp, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("useinbandfec=1", sdp, StringComparison.Ordinal);
        Assert.Matches(@"m=audio \d+ RTP/AVP 111 9 8", sdp);
    }

    [Fact]
    public async Task SenzaOpusNellAccountLInvitoRestaQuelloDiSempre()
    {
        // Nessuna postazione comincia a offrire Opus da sola a un aggiornamento.
        await AvviaAsync(Account());

        await _motore!.DialAsync("201", CancellationToken.None);

        Assert.True(await FinoAAsync(() => _ricevute.Any(r => r.Richiesta.Method == SIPMethodsEnum.INVITE)),
            "L'invito non e' arrivato al centralino");

        var sdp = _ricevute.First(r => r.Richiesta.Method == SIPMethodsEnum.INVITE).Richiesta.Body;

        Assert.DoesNotContain("opus", sdp, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UnNumeroVietatoNonArrivaAlCentralino()
    {
        await AvviaAsync(Account() with { Dialing = new DialingRules { BlockedPrefixes = ["899"] } });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _motore!.DialAsync("899123456", CancellationToken.None));

        Assert.Equal("899", _motore!.CheckDialing("+39 899 123456").BlockedPrefix);

        await Task.Delay(300);
        Assert.DoesNotContain(_ricevute, r => r.Richiesta.Method == SIPMethodsEnum.INVITE);
    }

    [Fact]
    public async Task ConIlFiltroAccesoChiNonEIlCentralinoVieneRespintoEIlCentralinoPassa()
    {
        var postazione = await AvviaAsync(Account() with { AcceptCallsOnlyFromServer = true });

        var arrivate = new ConcurrentQueue<IncomingCallEventArgs>();
        _motore!.IncomingCall += (_, e) => arrivate.Enqueue(e);

        // Lo scanner, da un altro indirizzo.
        _scanner = new SIPTransport();
        _scanner.AddSIPChannel(new SIPUDPChannel(new IPEndPoint(IPAddress.Parse("127.0.0.2"), 0)));

        var risposteAlloScanner = new ConcurrentQueue<SIPResponse>();
        _scanner.SIPTransportResponseReceived += (_, _, risposta) =>
        {
            risposteAlloScanner.Enqueue(risposta);
            return Task.CompletedTask;
        };

        var destinazione = new SIPEndPoint(SIPProtocolsEnum.udp, IPAddress.Loopback, postazione.Port);

        await _scanner.SendRequestAsync(destinazione, Invito(postazione.Port, "100", "127.0.0.2"));

        Assert.True(
            await FinoAAsync(() => risposteAlloScanner.Any(r => r.Status == SIPResponseStatusCodesEnum.Forbidden)),
            "Lo scanner non ha ricevuto il rifiuto");
        Assert.Empty(arrivate);

        // Il centralino, dal suo indirizzo: passa.
        await _centralino.SendRequestAsync(destinazione, Invito(postazione.Port, "0212345678", "127.0.0.1"));

        Assert.True(await FinoAAsync(() => !arrivate.IsEmpty), "La chiamata del centralino non e' arrivata");
    }

    [Fact]
    public async Task ConIlFiltroSpentoTuttoArrivaComeSempre()
    {
        var postazione = await AvviaAsync(Account());

        var arrivate = new ConcurrentQueue<IncomingCallEventArgs>();
        _motore!.IncomingCall += (_, e) => arrivate.Enqueue(e);

        _scanner = new SIPTransport();
        _scanner.AddSIPChannel(new SIPUDPChannel(new IPEndPoint(IPAddress.Parse("127.0.0.2"), 0)));

        await _scanner.SendRequestAsync(
            new SIPEndPoint(SIPProtocolsEnum.udp, IPAddress.Loopback, postazione.Port),
            Invito(postazione.Port, "100", "127.0.0.2"));

        Assert.True(await FinoAAsync(() => !arrivate.IsEmpty), "Senza filtro la chiamata doveva arrivare");
    }

    /// <summary>Un invito iniziale verso la postazione, con una descrizione di sessione in G.711.</summary>
    private static SIPRequest Invito(int portaPostazione, string chiamante, string indirizzoMittente)
    {
        var uri = SIPURI.ParseSIPURI($"sip:200@127.0.0.1:{portaPostazione}");
        var da = new SIPFromHeader(null, SIPURI.ParseSIPURI($"sip:{chiamante}@{indirizzoMittente}"), CallProperties.CreateNewTag());
        var a = new SIPToHeader(null, uri.CopyOf(), null);

        var invito = SIPRequest.GetRequest(SIPMethodsEnum.INVITE, uri, a, da);
        invito.Header.Contact = [new SIPContactHeader(null, SIPURI.ParseSIPURI($"sip:{chiamante}@{indirizzoMittente}"))];
        invito.Header.ContentType = "application/sdp";
        invito.Body =
            "v=0\r\n"
            + $"o=- 1 1 IN IP4 {indirizzoMittente}\r\n"
            + "s=-\r\n"
            + $"c=IN IP4 {indirizzoMittente}\r\n"
            + "t=0 0\r\n"
            + "m=audio 40000 RTP/AVP 8 101\r\n"
            + "a=rtpmap:8 PCMA/8000\r\n"
            + "a=rtpmap:101 telephone-event/8000\r\n"
            + "a=sendrecv\r\n";

        return invito;
    }
}
