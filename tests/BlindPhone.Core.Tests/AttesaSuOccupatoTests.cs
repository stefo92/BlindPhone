using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// L'attesa su interno occupato: il cliente destinato a un collega occupato resta in
/// attesa con musica e messaggio, e passa al collega appena si libera.
/// </summary>
/// <remarks>
/// Ogni prova segue i tasti dell'operatore: trasferimento, interno, consultazione, e
/// poi quello che il centralino risponde. Il criterio è sempre lo stesso: il cliente
/// non resta mai senza esito, e con la funzione spenta niente cambia.
/// </remarks>
public sealed class AttesaSuOccupatoTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(1));

    private sealed class AudioFinto : IHoldAudioSource
    {
        public HoldAudio Build(ColleagueWaitOptions options)
            => new(new short[160], 8000, new short[80], 8000, options.MessageInterval);

        public (short[] Pcm, int SampleRate)? RenderSpeech(string text) => (new short[16000], 16000);
    }

    private sealed class AppoggioFinto : IRelayLine
    {
        public FakeEngine Motore { get; } = new();

        public ITelephonyEngine? Engine => Motore;

        public string? Extension { get; set; } = "299";

        public bool IsReady { get; set; } = true;

        public event EventHandler? Changed;

        public void Cambia() => Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Harness
    {
        public FakeEngine Engine { get; } = new();

        public RecordingAnnouncer Announcer { get; } = new();

        public ManualClock Clock { get; } = new(Start);

        public CallSessionManager Calls { get; }

        public TransferOrchestrator Transfer { get; }

        public ColleagueWaitService Wait { get; }

        public AppoggioFinto Appoggio { get; } = new();

        /// <summary>Il BLF del centralino, se la prova lo vuole.</summary>
        public PresenceMonitorTests.FakePresenceProvider? Blf { get; }

        public Harness(ColleagueWaitOptions options, bool conAppoggio = false, bool conBlf = false)
        {
            PresenceMonitorService? presenza = null;
            if (conBlf)
            {
                Blf = new PresenceMonitorTests.FakePresenceProvider();
                presenza = new PresenceMonitorService(Blf);
                presenza.Start();
            }

            Calls = new CallSessionManager(
                Engine, Announcer, new CallAnnouncementMapper(), new AnnouncementContext(), contacts: null,
                options: null, clock: Clock, logger: null, earcons: new RecordingEarconPlayer());

            Wait = new ColleagueWaitService(
                Engine, Calls, Announcer, options, new AudioFinto(),
                conAppoggio ? Appoggio : null, presence: presenza, clock: Clock)
            {
                OperatorExtension = () => "201",
            };

            Transfer = new TransferOrchestrator(
                Engine, Calls, Announcer, contacts: null,
                options: new TransferOptions { ConfirmExternalDestinations = false },
                clock: Clock, colleagueWait: Wait);
        }

        public async Task<string> ConChiamataAttivaAsync(string number = "0212345678", string? name = "Mario Rossi")
        {
            var callId = Engine.SimulateIncoming(number, name);
            await Task.Delay(20);
            await Calls.AnswerAsync();
            Announcer.Clear();
            Engine.Operations.Clear();
            return callId;
        }

        /// <summary>Avvia la consultazione verso l'interno e restituisce la chiamata di consultazione.</summary>
        public async Task<Call> ConsultaAsync(string interno = "4021")
        {
            await Transfer.HandleTransferKeyAsync();
            await Transfer.SetDestinationAsync(interno);
            await Transfer.HandleTransferKeyAsync();
            Clock.AdvanceMilliseconds(500);
            Transfer.Pump(Clock.Now);
            await Task.Delay(50);

            var consultation = Transfer.CurrentSession?.ConsultationCall;
            Assert.NotNull(consultation);
            Announcer.Clear();
            return consultation!;
        }

        /// <summary>Porta un cliente in attesa del collega occupato.</summary>
        public async Task<string> ClienteInAttesaAsync(string interno = "4021")
        {
            var callId = await ConChiamataAttivaAsync();
            var consultation = await ConsultaAsync(interno);
            Engine.SimulateProgress(consultation.Id, CallTrigger.RemoteRejected, CallEndReason.Busy);
            await Task.Delay(50);
            return callId;
        }

        /// <summary>Il BLF dice lo stato dell'interno.</summary>
        public void Stato(string interno, PresenceState stato) => Blf!.Raise(interno, stato, Clock.Now);

        /// <summary>Doppia pressione del tasto di trasferimento: il trasferimento cieco.</summary>
        public async Task DoppiaPressioneAsync(string interno = "4021")
        {
            await Transfer.HandleTransferKeyAsync();
            await Transfer.SetDestinationAsync(interno);
            await Transfer.HandleTransferKeyAsync();
            await Transfer.HandleTransferKeyAsync();
            await Task.Delay(50);
        }

        public async Task AvanzaAsync(TimeSpan quanto)
        {
            Clock.Advance(quanto);
            Wait.Pump(Clock.Now);
            await Task.Delay(30);
        }

        public string UltimaRichiamata(FakeEngine? motore = null)
            => (motore ?? Engine).Operations.Last(o => o.StartsWith("probe:", StringComparison.Ordinal)).Split(':')[2];
    }

    private static ColleagueWaitOptions Linea(Action<ColleagueWaitOptions>? cambia = null)
    {
        var options = new ColleagueWaitOptions { Mode = WaitMode.Linea };
        cambia?.Invoke(options);
        return options;
    }

    [Fact]
    public async Task ConLaFunzioneSpenta_InternoOccupato_RiprendeIlChiamanteComePrima()
    {
        var h = new Harness(new ColleagueWaitOptions());
        var callId = await h.ConChiamataAttivaAsync();
        var consultation = await h.ConsultaAsync();

        h.Engine.SimulateProgress(consultation.Id, CallTrigger.RemoteRejected, CallEndReason.Busy);
        await Task.Delay(50);

        Assert.True(h.Engine.Did($"resume:{callId}"));
        Assert.False(h.Engine.Did("localhold:"));
        Assert.Equal(CallState.Active, h.Calls.GetCall(callId)!.State);
        Assert.Empty(h.Wait.Customers);
    }

    [Fact]
    public async Task ModoLinea_InternoOccupato_IlClienteAspettaEOperatoreELibero()
    {
        var h = new Harness(Linea());
        var callId = await h.ClienteInAttesaAsync();

        Assert.True(h.Engine.Did($"localhold:{callId}"));
        Assert.False(h.Engine.Did($"resume:{callId}"));
        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(callId)!.State);
        Assert.Equal(TransferPhase.Idle, h.Transfer.Phase);

        // L'operatore e' libero: nessuna chiamata attiva, e il cliente non e' fra
        // quelle in attesa normale, che l'alternanza riprenderebbe.
        Assert.Null(h.Calls.ActiveCall);
        Assert.Empty(h.Calls.HeldCalls);

        var cliente = Assert.Single(h.Wait.Customers);
        Assert.Equal("4021", cliente.Colleague);
        Assert.True(h.Announcer.Said("in attesa"));
        Assert.True(h.Announcer.Said("ESC"));
    }

    [Fact]
    public async Task ModoLinea_CollegaLibero_PassaSulloSquillo()
    {
        var h = new Harness(Linea());
        var callId = await h.ClienteInAttesaAsync();

        // Prima dell'intervallo non si richiama: il collega era appena occupato.
        await h.AvanzaAsync(TimeSpan.FromSeconds(10));
        Assert.False(h.Engine.Did("probe:"));

        await h.AvanzaAsync(TimeSpan.FromSeconds(11));
        Assert.True(h.Engine.Did("probe:4021"));
        var probe = h.UltimaRichiamata();

        h.Engine.SimulateRemoteRinging(probe, hasEarlyMedia: false);
        await Task.Delay(30);
        Assert.True(h.Engine.Did($"attended:{callId}:{probe}"));

        h.Announcer.Clear();
        h.Engine.SimulateTransferOutcome(callId, TransferOutcome.Succeeded);
        await Task.Delay(30);

        Assert.Equal(CallState.Terminated, h.Calls.GetCall(callId)?.State ?? CallState.Terminated);
        Assert.Empty(h.Wait.Customers);
        Assert.True(h.Announcer.Said("passato"));
    }

    [Fact]
    public async Task ModoLinea_CollegaAncoraOccupato_RiprovaSenzaToccareLeAltreLinee()
    {
        var h = new Harness(Linea());
        var callId = await h.ClienteInAttesaAsync();

        // Un'altra chiamata, messa in attesa dall'operatore.
        var altra = h.Engine.SimulateIncoming("0698765432", "Anna Bianchi");
        await Task.Delay(20);
        await h.Calls.AnswerAsync();
        await h.Calls.ToggleHoldAsync();
        h.Engine.Operations.Clear();

        await h.AvanzaAsync(TimeSpan.FromSeconds(21));
        var probe = h.UltimaRichiamata();

        h.Engine.SimulateFailureStatus(probe, CallEndReason.Busy, 486);
        await Task.Delay(30);

        // La richiamata chiusa non e' «l'altra linea che ha chiuso»: la chiamata in
        // attesa resta in attesa.
        Assert.False(h.Engine.Did($"resume:{altra}"));
        Assert.Equal(CallState.Held, h.Calls.GetCall(altra)!.State);
        Assert.Single(h.Wait.Customers);

        h.Engine.Operations.Clear();
        await h.AvanzaAsync(TimeSpan.FromSeconds(15));
        Assert.False(h.Engine.Did("probe:"));

        await h.AvanzaAsync(TimeSpan.FromSeconds(6));
        Assert.True(h.Engine.Did("probe:4021"));
        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(callId)!.State);
    }

    [Fact]
    public async Task CodiceAggiuntoDalTecnico_ValeComeOccupato()
    {
        var h = new Harness(Linea(o => o.BusyCodes = [486, 600, 480]));
        var callId = await h.ConChiamataAttivaAsync();
        var consultation = await h.ConsultaAsync();

        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.NoAnswer, 480);
        await Task.Delay(50);

        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(callId)!.State);
    }

    [Fact]
    public async Task TonoDiOccupatoNellaConsultazione_ChiudeLaConsultazioneEMetteInAttesa()
    {
        var h = new Harness(Linea());
        var callId = await h.ConChiamataAttivaAsync();
        var consultation = await h.ConsultaAsync();

        h.Engine.SimulateTone(consultation.Id, InBandTone.Busy);
        await Task.Delay(50);

        Assert.True(h.Engine.Did($"hangup:{consultation.Id}"));
        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(callId)!.State);
    }

    [Fact]
    public async Task NumeroEsterno_NonVaInAttesa()
    {
        var h = new Harness(Linea());
        var callId = await h.ConChiamataAttivaAsync();
        var consultation = await h.ConsultaAsync("0687654321");

        h.Engine.SimulateProgress(consultation.Id, CallTrigger.RemoteRejected, CallEndReason.Busy);
        await Task.Delay(50);

        Assert.Equal(CallState.Active, h.Calls.GetCall(callId)!.State);
        Assert.Empty(h.Wait.Customers);
    }

    [Fact]
    public async Task EscSubitoDopo_RiprendeIlCliente()
    {
        var h = new Harness(Linea());
        var callId = await h.ClienteInAttesaAsync();

        Assert.True(h.Wait.CanTakeBackLatest);
        Assert.True(await h.Wait.TakeBackLatestAsync());

        Assert.True(h.Engine.Did($"localhold-end:{callId}"));
        Assert.Equal(CallState.Active, h.Calls.GetCall(callId)!.State);
        Assert.Empty(h.Wait.Customers);
    }

    [Fact]
    public async Task EscDopoLaFinestra_NonRiprendePiu()
    {
        var h = new Harness(Linea());
        await h.ClienteInAttesaAsync();

        h.Clock.Advance(TimeSpan.FromSeconds(11));
        Assert.False(h.Wait.CanTakeBackLatest);
    }

    [Fact]
    public async Task AttesaPiena_RiprendeIlChiamanteEDiceIlMotivo()
    {
        var h = new Harness(Linea(o => o.MaxWaiting = 1));
        await h.ClienteInAttesaAsync();

        var secondo = await h.ConChiamataAttivaAsync("0611111111", "Luca Verdi");
        var consultation = await h.ConsultaAsync("4022");
        h.Engine.SimulateProgress(consultation.Id, CallTrigger.RemoteRejected, CallEndReason.Busy);
        await Task.Delay(50);

        Assert.Equal(CallState.Active, h.Calls.GetCall(secondo)!.State);
        Assert.True(h.Announcer.Said("Attesa piena"));
        Assert.Single(h.Wait.Customers);
    }

    [Fact]
    public async Task Scadenza_IlClienteTornaInAttesaSullaLineaDellOperatore()
    {
        var h = new Harness(Linea(o => o.MaxWait = TimeSpan.FromSeconds(60)));
        var callId = await h.ClienteInAttesaAsync();

        await h.AvanzaAsync(TimeSpan.FromSeconds(61));

        Assert.Equal(CallState.Held, h.Calls.GetCall(callId)!.State);
        Assert.Empty(h.Wait.Customers);
        Assert.True(h.Announcer.Said("Attesa scaduta"));

        // Ripreso con il tasto dell'attesa, il motore chiude l'attesa locale.
        await h.Calls.ToggleHoldAsync();
        Assert.Equal(CallState.Active, h.Calls.GetCall(callId)!.State);
    }

    [Fact]
    public async Task Scadenza_VersoLaSegreteriaDelCollega()
    {
        var h = new Harness(Linea(o =>
        {
            o.MaxWait = TimeSpan.FromSeconds(60);
            o.Expiry = WaitExpiry.Segreteria;
            o.VoicemailPrefix = "*9";
        }));
        var callId = await h.ClienteInAttesaAsync();

        await h.AvanzaAsync(TimeSpan.FromSeconds(61));
        Assert.True(h.Engine.Did($"blind:{callId}:*94021"));

        h.Engine.SimulateTransferOutcome(callId, TransferOutcome.Succeeded);
        await Task.Delay(30);

        Assert.Equal(CallState.Terminated, h.Calls.GetCall(callId)?.State ?? CallState.Terminated);
        Assert.Empty(h.Wait.Customers);
        Assert.True(h.Announcer.Said("segreteria"));
    }

    [Fact]
    public async Task ConAnnuncio_IlCollegaSentePrimaLaFrase()
    {
        var h = new Harness(Linea(o => o.HandOver = HandOverMoment.Annuncio));
        var callId = await h.ClienteInAttesaAsync();

        await h.AvanzaAsync(TimeSpan.FromSeconds(21));
        var probe = h.UltimaRichiamata();

        h.Engine.SimulateRemoteRinging(probe, hasEarlyMedia: false);
        await Task.Delay(30);
        Assert.False(h.Engine.Did("attended:"));

        h.Engine.SimulateProgress(probe, CallTrigger.RemoteAnswered);
        await Task.Delay(30);
        Assert.Contains(h.Engine.RemoteAnnouncements, a => a.StartsWith(probe, StringComparison.Ordinal));
        Assert.False(h.Engine.Did("attended:"));

        await h.AvanzaAsync(TimeSpan.FromSeconds(2));
        Assert.True(h.Engine.Did($"attended:{callId}:{probe}"));
    }

    [Fact]
    public async Task SquilloRifiutatoDalCentralino_RipiegaSullaRisposta()
    {
        var h = new Harness(Linea());
        var callId = await h.ClienteInAttesaAsync();

        await h.AvanzaAsync(TimeSpan.FromSeconds(21));
        var probe = h.UltimaRichiamata();
        h.Engine.SimulateRemoteRinging(probe, hasEarlyMedia: false);
        await Task.Delay(30);

        h.Engine.SimulateTransferOutcome(callId, TransferOutcome.RejectedByPbx);
        await Task.Delay(30);
        Assert.Single(h.Wait.Customers);

        // Si riprova subito, ma questa volta si aspetta la risposta.
        h.Engine.Operations.Clear();
        await h.AvanzaAsync(TimeSpan.FromMilliseconds(100));
        var secondo = h.UltimaRichiamata();

        h.Engine.SimulateRemoteRinging(secondo, hasEarlyMedia: false);
        await Task.Delay(30);
        Assert.False(h.Engine.Did("attended:"));

        h.Engine.SimulateProgress(secondo, CallTrigger.RemoteAnswered);
        await Task.Delay(30);
        Assert.True(h.Engine.Did($"attended:{callId}:{secondo}"));
    }

    [Fact]
    public async Task IlClienteRiaggancia_EsceDallElenco()
    {
        var h = new Harness(Linea());
        var callId = await h.ClienteInAttesaAsync();

        h.Engine.SimulateProgress(callId, CallTrigger.RemoteHangUp);
        await Task.Delay(30);

        Assert.Empty(h.Wait.Customers);
        Assert.True(h.Announcer.Said("riagganciato"));
    }

    [Fact]
    public async Task PassaAdAltroInterno_LoProvaSubito()
    {
        var h = new Harness(Linea());
        await h.ClienteInAttesaAsync();
        var cliente = Assert.Single(h.Wait.Customers);

        Assert.True(await h.Wait.RedirectAsync(cliente.Id, "4030", "4030"));
        await h.AvanzaAsync(TimeSpan.FromMilliseconds(100));

        Assert.True(h.Engine.Did("probe:4030"));
        Assert.Equal("4030", Assert.Single(h.Wait.Customers).Colleague);
    }

    [Fact]
    public async Task ChiudereIlCliente_RiagganciaLaSuaChiamata()
    {
        var h = new Harness(Linea());
        var callId = await h.ClienteInAttesaAsync();
        var cliente = Assert.Single(h.Wait.Customers);

        Assert.True(await h.Wait.CloseAsync(cliente.Id));

        Assert.True(h.Engine.Did($"hangup:{callId}"));
        Assert.Equal(CallState.Terminated, h.Calls.GetCall(callId)?.State ?? CallState.Terminated);
        Assert.Empty(h.Wait.Customers);
    }

    [Fact]
    public async Task DueClientiPerLoStessoCollega_UnaSolaRichiamataPerVolta()
    {
        var h = new Harness(Linea());
        await h.ClienteInAttesaAsync();
        h.Clock.Advance(TimeSpan.FromSeconds(2));

        var secondo = await h.ConChiamataAttivaAsync("0611111111", "Luca Verdi");
        var consultation = await h.ConsultaAsync();
        h.Engine.SimulateProgress(consultation.Id, CallTrigger.RemoteRejected, CallEndReason.Busy);
        await Task.Delay(50);
        Assert.Equal(2, h.Wait.Customers.Count);

        h.Engine.Operations.Clear();
        await h.AvanzaAsync(TimeSpan.FromSeconds(30));

        Assert.Single(h.Engine.Operations, o => o.StartsWith("probe:4021", StringComparison.Ordinal));
        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(secondo)!.State);
    }

    [Fact]
    public async Task AllaChiusura_IClientiPassanoAlNumeroDiRipiego()
    {
        var h = new Harness(Linea(o => o.FallbackNumber = "200"));
        var callId = await h.ClienteInAttesaAsync();

        Assert.Equal(1, await h.Wait.HandOffAllAsync());
        Assert.True(h.Engine.Did($"blind:{callId}:200"));
    }

    [Fact]
    public async Task ModoCentralino_PassaAllInternoOccupatoConIlCodice()
    {
        var h = new Harness(new ColleagueWaitOptions { Mode = WaitMode.Centralino, PbxPrefix = "*7" });
        var callId = await h.ClienteInAttesaAsync();

        Assert.True(h.Engine.Did($"blind:{callId}:*74021"));
        Assert.Empty(h.Wait.Customers);

        h.Engine.SimulateTransferOutcome(callId, TransferOutcome.Succeeded);
        await Task.Delay(30);
        Assert.Equal(CallState.Terminated, h.Calls.GetCall(callId)?.State ?? CallState.Terminated);
    }

    [Fact]
    public async Task ModoCentralino_PassaggioRifiutato_RiprendeIlChiamante()
    {
        var h = new Harness(new ColleagueWaitOptions { Mode = WaitMode.Centralino });
        var callId = await h.ClienteInAttesaAsync();

        h.Engine.SimulateTransferOutcome(callId, TransferOutcome.Failed);
        await Task.Delay(50);

        Assert.Equal(CallState.Active, h.Calls.GetCall(callId)!.State);
        Assert.True(h.Engine.Did($"resume:{callId}"));
    }

    [Fact]
    public async Task ModoAppoggio_IlClienteArrivaSullAppoggioCheRispondeDaSolo()
    {
        var h = new Harness(new ColleagueWaitOptions { Mode = WaitMode.Appoggio }, conAppoggio: true);
        var callId = await h.ClienteInAttesaAsync();

        Assert.True(h.Engine.Did($"blind:{callId}:299"));
        h.Engine.SimulateTransferOutcome(callId, TransferOutcome.Succeeded);
        await Task.Delay(30);
        Assert.Equal(CallState.Terminated, h.Calls.GetCall(callId)?.State ?? CallState.Terminated);

        var sullAppoggio = h.Appoggio.Motore.SimulateIncoming("0212345678", "Mario Rossi");
        await Task.Delay(30);

        Assert.True(h.Appoggio.Motore.Did($"answer:{sullAppoggio}"));
        Assert.True(h.Appoggio.Motore.Did($"localhold:{sullAppoggio}"));
        Assert.Single(h.Wait.Customers);

        // La richiamata parte dall'appoggio, e il passaggio pure.
        await h.AvanzaAsync(TimeSpan.FromSeconds(21));
        var probe = h.UltimaRichiamata(h.Appoggio.Motore);
        h.Appoggio.Motore.SimulateRemoteRinging(probe, hasEarlyMedia: false);
        await Task.Delay(30);

        Assert.True(h.Appoggio.Motore.Did($"attended:{sullAppoggio}:{probe}"));
        Assert.False(h.Engine.Did("probe:"));
    }

    [Fact]
    public async Task ModoAppoggio_ChiamataNonAttesa_VieneRifiutata()
    {
        var h = new Harness(new ColleagueWaitOptions { Mode = WaitMode.Appoggio }, conAppoggio: true);

        var estranea = h.Appoggio.Motore.SimulateIncoming("0333333333");
        await Task.Delay(30);

        Assert.True(h.Appoggio.Motore.Did($"hangup:{estranea}"));
        Assert.False(h.Appoggio.Motore.Did("answer:"));
    }

    [Fact]
    public async Task ModoAppoggio_NonRegistrato_RiprendeIlChiamanteEDiceIlMotivo()
    {
        var h = new Harness(new ColleagueWaitOptions { Mode = WaitMode.Appoggio }, conAppoggio: true);
        h.Appoggio.IsReady = false;

        var callId = await h.ClienteInAttesaAsync();

        Assert.Equal(CallState.Active, h.Calls.GetCall(callId)!.State);
        Assert.True(h.Announcer.Said("appoggio"));
    }

    [Fact]
    public async Task ModoAuto_SenzaAppoggioRegistrato_UsaLaLinea()
    {
        var h = new Harness(new ColleagueWaitOptions { Mode = WaitMode.Auto }, conAppoggio: true);
        h.Appoggio.IsReady = false;

        var callId = await h.ClienteInAttesaAsync();

        Assert.Equal(WaitMode.Linea, h.Wait.EffectiveMode);
        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(callId)!.State);
    }

    [Fact]
    public async Task ModoAppoggio_RipresaDallOperatore_TornaConRispostaAutomatica()
    {
        var h = new Harness(new ColleagueWaitOptions { Mode = WaitMode.Appoggio }, conAppoggio: true);
        var callId = await h.ClienteInAttesaAsync();
        h.Engine.SimulateTransferOutcome(callId, TransferOutcome.Succeeded);
        var sullAppoggio = h.Appoggio.Motore.SimulateIncoming("0212345678", "Mario Rossi");
        await Task.Delay(30);
        var cliente = Assert.Single(h.Wait.Customers);

        Assert.True(await h.Wait.ResumeAsync(cliente.Id));
        Assert.True(h.Appoggio.Motore.Did($"blind:{sullAppoggio}:201"));

        // Il centralino lo fa squillare sulla postazione, che risponde da sola.
        var ritorno = h.Engine.SimulateIncoming("0212345678", "Mario Rossi");
        await Task.Delay(50);

        Assert.True(h.Engine.Did($"answer:{ritorno}"));
        Assert.Equal(CallState.Active, h.Calls.GetCall(ritorno)!.State);
    }

    // -----------------------------------------------------------------------
    // Riconoscimento dei toni
    // -----------------------------------------------------------------------

    private static short[] Tono(int rate, params (double Seconds, bool On)[] segmenti)
    {
        var samples = new List<short>();
        var n = 0;

        foreach (var (seconds, on) in segmenti)
        {
            var count = (int)(seconds * rate);
            for (var i = 0; i < count; i++, n++)
            {
                samples.Add(on ? (short)(8000 * Math.Sin(2 * Math.PI * 425 * n / rate)) : (short)0);
            }
        }

        return [.. samples];
    }

    [Theory]
    [InlineData(8000)]
    [InlineData(16000)]
    [InlineData(48000)]
    public void IlTonoDiOccupatoSiRiconosce(int rate)
    {
        var detector = new ToneCadenceDetector(ToneCadence.DefaultBusy, ToneCadence.DefaultRingback);

        var audio = Tono(rate, (0.5, true), (0.5, false), (0.5, true), (0.5, false), (0.5, true), (0.1, false));
        var visti = new List<InBandTone>();

        for (var i = 0; i < audio.Length; i += 160)
        {
            var tone = detector.Feed(audio.AsSpan(i, Math.Min(160, audio.Length - i)), rate);
            if (tone != InBandTone.None) visti.Add(tone);
        }

        Assert.Equal([InBandTone.Busy], visti);
    }

    [Fact]
    public void IlTonoDiLiberoSiRiconosceSenzaAspettareLaFineDellaPausa()
    {
        var detector = new ToneCadenceDetector(ToneCadence.DefaultBusy, ToneCadence.DefaultRingback);

        var audio = Tono(8000, (0.2, false), (1.0, true), (1.8, false));
        Assert.Equal(InBandTone.None, detector.Feed(audio.AsSpan(0, 8000), 8000));
        Assert.Equal(InBandTone.Ringback, detector.Feed(audio.AsSpan(8000), 8000));
    }

    [Fact]
    public void LaVoceNonSembraUnTono()
    {
        var detector = new ToneCadenceDetector(ToneCadence.DefaultBusy, ToneCadence.DefaultRingback);
        var random = new Random(7);

        // Rumore e una frequenza diversa da 425 Hz, alternati con la cadenza
        // dell'occupato: la cadenza giusta non basta, serve la frequenza.
        var audio = new short[8000 * 4];
        for (var i = 0; i < audio.Length; i++)
        {
            var acceso = (i / 4000) % 2 == 0;
            audio[i] = acceso
                ? (short)(6000 * Math.Sin(2 * Math.PI * 1000 * i / 8000.0) + random.Next(-2000, 2000))
                : (short)0;
        }

        Assert.Equal(InBandTone.None, detector.Feed(audio, 8000));
        Assert.Equal(InBandTone.None, detector.Detected);
    }

    [Theory]
    [InlineData("0.5/0.5", 0.5, 0.5)]
    [InlineData("1/4", 1, 4)]
    [InlineData("0,25 / 0,25", 0.25, 0.25)]
    public void LaCadenzaSiLeggeComeLaScriveIlTecnico(string testo, double on, double off)
    {
        Assert.True(ToneCadence.TryParse(testo, out var cadenza));
        Assert.Equal(new ToneCadence(on, off), cadenza);
    }

    [Theory]
    [InlineData("")]
    [InlineData("mezzo")]
    [InlineData("0.5")]
    [InlineData("0/0")]
    public void UnaCadenzaSbagliataNonSiAccetta(string testo)
        => Assert.False(ToneCadence.TryParse(testo, out _));

    [Fact]
    public void ICodiciDiOccupatoSiLeggonoIgnorandoIlResto()
        => Assert.Equal([486, 600, 480], ColleagueWaitOptions.ParseCodes("486, 600;480 abc 99"));

    // -----------------------------------------------------------------------
    // Prova sul campo del 10 dicembre 2026 (ANALISI-ATTESA-SU-OCCUPATO §9-bis)
    //
    // Il centralino del committente rifiuta l'interno occupato con 480 (Q.850 19) o
    // 603 (Q.850 21), senza far squillare, e conferma il trasferimento cieco prima di
    // sapere com'è andato.
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(603, 21)]
    [InlineData(480, 19)]
    public async Task D12_RifiutoSenzaSquillo_ConIlBlfOccupato_IlClienteVaInAttesa(int codice, int causa)
    {
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        h.Stato("4021", PresenceState.Busy);
        var consultation = await h.ConsultaAsync();

        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.Rejected, codice, causa);
        await Task.Delay(80);

        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(callId)!.State);
        Assert.Single(h.Wait.Customers);
        Assert.False(h.Engine.Did($"resume:{callId}"));
    }

    [Theory]
    [InlineData(PresenceState.Available, " non raggiungibile. Ripresa")]
    [InlineData(PresenceState.Offline, " fuori servizio. Ripresa")]
    [InlineData(PresenceState.DoNotDisturb, " in non disturbare. Ripresa")]
    public async Task D12_RifiutoSenzaSquillo_ConIlBlfNonOccupato_TornaAllOperatoreEDicePerche(
        PresenceState stato,
        string frase)
    {
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        h.Stato("4021", stato);
        var consultation = await h.ConsultaAsync();

        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.NoAnswer, 480, 19);
        await Task.Delay(80);

        Assert.True(h.Engine.Did($"resume:{callId}"));
        Assert.Equal(CallState.Active, h.Calls.GetCall(callId)!.State);
        Assert.Empty(h.Wait.Customers);
        Assert.True(h.Announcer.Said(frase));
        Assert.True(h.Announcer.Said("Ripresa chiamata con"));
    }

    [Fact]
    public async Task D12_RifiutoSenzaSquillo_SenzaBlf_TornaAllOperatoreOccupatoONonRaggiungibile()
    {
        var h = new Harness(Linea(o => o.PresenceGrace = TimeSpan.Zero));
        var callId = await h.ConChiamataAttivaAsync();
        var consultation = await h.ConsultaAsync();

        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.Rejected, 603, 21);
        await Task.Delay(80);

        Assert.True(h.Engine.Did($"resume:{callId}"));
        Assert.Empty(h.Wait.Customers);
        Assert.True(h.Announcer.Said(" occupato o non raggiungibile. Ripresa"));
    }

    [Fact]
    public async Task D12_IlBlfArrivaDopoIlRifiuto_SiAspettaLaNotifica()
    {
        // Il 10 dicembre il rifiuto e' arrivato 28 ms dopo «100 Trying»: la prima
        // notifica del BLF poteva non essere ancora arrivata.
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        var consultation = await h.ConsultaAsync();

        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.NoAnswer, 480, 19);
        await Task.Delay(150);
        Assert.False(h.Engine.Did($"resume:{callId}"));

        h.Stato("4021", PresenceState.Busy);
        await Task.Delay(300);

        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(callId)!.State);
        Assert.Single(h.Wait.Customers);
    }

    [Fact]
    public async Task D12_RifiutoDopoLoSquillo_ResteNessunaRisposta()
    {
        // Dopo lo squillo, 480 vuol dire che nessuno ha risposto: anche con il BLF
        // occupato non e' un motivo per far aspettare il cliente.
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        h.Stato("4021", PresenceState.Busy);
        var consultation = await h.ConsultaAsync();

        h.Engine.SimulateRemoteRinging(consultation.Id, hasEarlyMedia: false);
        await Task.Delay(20);
        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.NoAnswer, 480, 19);
        await Task.Delay(80);

        Assert.True(h.Engine.Did($"resume:{callId}"));
        Assert.Empty(h.Wait.Customers);
        Assert.True(h.Announcer.Said("non risponde"));
    }

    [Fact]
    public async Task D12_IlCodiceScrittoDalTecnico_ValeSempreComeOccupato()
    {
        var h = new Harness(Linea(o => o.BusyCodes = [486, 600, 480]), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        h.Stato("4021", PresenceState.Available);
        var consultation = await h.ConsultaAsync();

        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.NoAnswer, 480, 19);
        await Task.Delay(80);

        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(callId)!.State);
    }

    [Fact]
    public async Task D12_ConLaFunzioneSpenta_Il603RiprendeIlChiamanteComePrima()
    {
        var h = new Harness(new ColleagueWaitOptions(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        h.Stato("4021", PresenceState.Busy);
        var consultation = await h.ConsultaAsync();

        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.Rejected, 603, 21);
        await Task.Delay(80);

        Assert.True(h.Engine.Did($"resume:{callId}"));
        Assert.True(h.Announcer.Said(" ha rifiutato. Ripresa"));
        Assert.Empty(h.Wait.Customers);
    }

    [Fact]
    public async Task D13_DoppiaPressione_ChiamaPrimaIlCollegaEPassaAlPrimoSquillo()
    {
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        await h.DoppiaPressioneAsync();

        Assert.False(h.Engine.Did("blind:"));
        Assert.True(h.Engine.Did("dial:4021"));
        var consultation = h.Transfer.CurrentSession!.ConsultationCall!;
        Assert.False(h.Engine.Did("attended:"));

        h.Engine.SimulateRemoteRinging(consultation.Id, hasEarlyMedia: false);
        await Task.Delay(50);

        Assert.True(h.Engine.Did($"attended:{callId}:{consultation.Id}"));
    }

    [Fact]
    public async Task D13_DoppiaPressioneVersoUnOccupato_IlClienteVaInAttesaSenzaTrasferimento()
    {
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        h.Stato("4021", PresenceState.Busy);
        await h.DoppiaPressioneAsync();

        var consultation = h.Transfer.CurrentSession!.ConsultationCall!;
        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.Rejected, 603, 21);
        await Task.Delay(80);

        Assert.False(h.Engine.Did("blind:"));
        Assert.False(h.Engine.Did("attended:"));
        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(callId)!.State);
        Assert.Single(h.Wait.Customers);
    }

    [Fact]
    public async Task D13_IlCollegaRispondeSenzaSquillare_IlTrasferimentoParteSubito()
    {
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        await h.DoppiaPressioneAsync();

        var consultation = h.Transfer.CurrentSession!.ConsultationCall!;
        h.Engine.SimulateProgress(consultation.Id, CallTrigger.RemoteAnswered);
        await Task.Delay(50);

        Assert.True(h.Engine.Did($"attended:{callId}:{consultation.Id}"));
    }

    [Fact]
    public async Task D13_ConLaFunzioneSpenta_LaDoppiaPressioneEUnCiecoComePrima()
    {
        var h = new Harness(new ColleagueWaitOptions());
        var callId = await h.ConChiamataAttivaAsync();
        await h.DoppiaPressioneAsync();

        Assert.True(h.Engine.Did($"blind:{callId}:4021"));
        Assert.False(h.Engine.Did("dial:4021"));
    }

    [Fact]
    public async Task D13_VersoUnNumeroEsterno_IlCiecoResteComePrima()
    {
        var h = new Harness(Linea());
        var callId = await h.ConChiamataAttivaAsync();
        await h.DoppiaPressioneAsync("0298765432");

        Assert.True(h.Engine.Did($"blind:{callId}:0298765432"));
    }

    [Fact]
    public async Task D14_SecondaPressionePrimaDelloSquillo_AspettaLoSquillo()
    {
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        var consultation = await h.ConsultaAsync();

        await h.Transfer.HandleTransferKeyAsync();
        await Task.Delay(30);
        Assert.False(h.Engine.Did("attended:"));

        // Una terza pressione non lo fa partire prima.
        await h.Transfer.HandleTransferKeyAsync();
        await Task.Delay(30);
        Assert.False(h.Engine.Did("attended:"));

        h.Engine.SimulateRemoteRinging(consultation.Id, hasEarlyMedia: false);
        await Task.Delay(50);

        Assert.True(h.Engine.Did($"attended:{callId}:{consultation.Id}"));
    }

    [Fact]
    public async Task D14_SecondaPressionePrimaDelloSquillo_PoiOccupato_IlClienteVaInAttesa()
    {
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        h.Stato("4021", PresenceState.Busy);
        var consultation = await h.ConsultaAsync();

        await h.Transfer.HandleTransferKeyAsync();
        await Task.Delay(30);
        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.NoAnswer, 480, 19);
        await Task.Delay(80);

        Assert.False(h.Engine.Did("attended:"));
        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(callId)!.State);
    }

    [Fact]
    public async Task D14_NessunoSquilloEntroCinqueSecondi_IlTrasferimentoParteComunque()
    {
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        var consultation = await h.ConsultaAsync();

        await h.Transfer.HandleTransferKeyAsync();
        await Task.Delay(30);

        h.Clock.AdvanceMilliseconds(4900);
        h.Transfer.Pump(h.Clock.Now);
        await Task.Delay(30);
        Assert.False(h.Engine.Did("attended:"));

        h.Clock.AdvanceMilliseconds(200);
        h.Transfer.Pump(h.Clock.Now);
        await Task.Delay(50);
        Assert.True(h.Engine.Did($"attended:{callId}:{consultation.Id}"));
    }

    [Fact]
    public async Task D14_ConLoSquilloGiaArrivato_IlTrasferimentoParteSubito()
    {
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        var consultation = await h.ConsultaAsync();

        h.Engine.SimulateRemoteRinging(consultation.Id, hasEarlyMedia: false);
        await Task.Delay(20);
        await h.Transfer.HandleTransferKeyAsync();
        await Task.Delay(50);

        Assert.True(h.Engine.Did($"attended:{callId}:{consultation.Id}"));
    }

    [Fact]
    public async Task D14_ConLaFunzioneSpenta_LaSecondaPressioneTrasferisceSubitoComePrima()
    {
        var h = new Harness(new ColleagueWaitOptions());
        var callId = await h.ConChiamataAttivaAsync();
        var consultation = await h.ConsultaAsync();

        await h.Transfer.HandleTransferKeyAsync();
        await Task.Delay(50);

        Assert.True(h.Engine.Did($"attended:{callId}:{consultation.Id}"));
    }

    [Fact]
    public async Task D16_IlBlfDiceLiberoMaLInternoRifiuta_DueVolte_IlClienteTornaAllOperatore()
    {
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        h.Stato("4021", PresenceState.Busy);
        var consultation = await h.ConsultaAsync();
        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.Busy, 486);
        await Task.Delay(80);
        Assert.Single(h.Wait.Customers);

        // Il collega spegne il telefono: il BLF lo da' per libero, il centralino lo rifiuta.
        h.Stato("4021", PresenceState.Available);
        h.Announcer.Clear();

        await h.AvanzaAsync(TimeSpan.FromSeconds(4));
        h.Engine.SimulateFailureStatus(h.UltimaRichiamata(), CallEndReason.NoAnswer, 480, 19);
        await Task.Delay(50);
        Assert.Single(h.Wait.Customers);

        await h.AvanzaAsync(TimeSpan.FromSeconds(4));
        h.Engine.SimulateFailureStatus(h.UltimaRichiamata(), CallEndReason.NoAnswer, 480, 19);
        await Task.Delay(80);

        Assert.Empty(h.Wait.Customers);
        Assert.Equal(CallState.Held, h.Calls.GetCall(callId)!.State);
        Assert.True(h.Announcer.Said(" non raggiungibile: Mario Rossi in attesa sulla tua linea"));
    }

    [Fact]
    public async Task D16_UnoSquilloFraDueRifiuti_AzzeraIlConto()
    {
        var h = new Harness(Linea(o => o.HandOver = HandOverMoment.Risposta), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        h.Stato("4021", PresenceState.Busy);
        var consultation = await h.ConsultaAsync();
        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.Busy, 486);
        await Task.Delay(80);

        h.Stato("4021", PresenceState.Available);

        await h.AvanzaAsync(TimeSpan.FromSeconds(4));
        h.Engine.SimulateFailureStatus(h.UltimaRichiamata(), CallEndReason.NoAnswer, 480, 19);
        await Task.Delay(50);

        // La seconda richiamata squilla e nessuno risponde: il collega c'e'.
        await h.AvanzaAsync(TimeSpan.FromSeconds(4));
        var probe = h.UltimaRichiamata();
        h.Engine.SimulateRemoteRinging(probe, hasEarlyMedia: false);
        await Task.Delay(20);
        h.Engine.SimulateFailureStatus(probe, CallEndReason.NoAnswer, 480, 19);
        await Task.Delay(50);

        await h.AvanzaAsync(TimeSpan.FromSeconds(4));
        h.Engine.SimulateFailureStatus(h.UltimaRichiamata(), CallEndReason.NoAnswer, 480, 19);
        await Task.Delay(80);

        Assert.Single(h.Wait.Customers);
        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(callId)!.State);
    }

    [Fact]
    public async Task D16_IlBlfDiceOccupato_IRifiutiNonChiudonoLAttesa()
    {
        var h = new Harness(Linea(), conBlf: true);
        var callId = await h.ConChiamataAttivaAsync();
        h.Stato("4021", PresenceState.Busy);
        var consultation = await h.ConsultaAsync();
        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.Busy, 486);
        await Task.Delay(80);

        // Con il BLF occupato si richiama solo per il controllo periodico.
        for (var i = 0; i < 3; i++)
        {
            await h.AvanzaAsync(TimeSpan.FromSeconds(61));
            h.Engine.SimulateFailureStatus(h.UltimaRichiamata(), CallEndReason.NoAnswer, 480, 19);
            await Task.Delay(50);
        }

        Assert.Single(h.Wait.Customers);
        Assert.Equal(CallState.AwaitingColleague, h.Calls.GetCall(callId)!.State);
    }

    [Fact]
    public async Task D15_LaCausaQ850ArrivaAllaChiamata()
    {
        var h = new Harness(Linea(o => o.PresenceGrace = TimeSpan.Zero));
        await h.ConChiamataAttivaAsync();
        var consultation = await h.ConsultaAsync();

        h.Engine.SimulateFailureStatus(consultation.Id, CallEndReason.Rejected, 603, 21);
        await Task.Delay(50);

        Assert.Equal(603, consultation.EndStatusCode);
        Assert.Equal(21, consultation.EndQ850Cause);
        Assert.Null(consultation.RemoteRingingAt);
    }
}
