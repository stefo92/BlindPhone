using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// Verifica che la suoneria abbia una sola strada e la stessa cadenza in ogni caso.
/// </summary>
/// <remarks>
/// <para>
/// Nasce dalla segnalazione «la suoneria non viene riprodotta sempre allo stesso
/// modo» (docs/ANALISI-SUONERIA.md). Il primo squillo lo suonava l'annuncio di arrivo,
/// i successivi la ripetizione, partita quattro secondi dopo l'inizio del primo: con
/// una suoneria personalizzata lunga i primi due squilli si sovrapponevano, e alla
/// risposta il primo non si fermava.
/// </para>
/// <para>
/// Le prove usano un riproduttore e un annunciatore che reggono più thread: la
/// ricerca in rubrica e le chiamate quasi simultanee arrivano da thread diversi, come
/// sulla postazione.
/// </para>
/// </remarks>
public sealed class SuoneriaSuUnaSolaStradaTests
{
    private static readonly TimeSpan Attesa = TimeSpan.FromSeconds(5);

    /// <summary>Riproduttore che registra, sicuro fra thread.</summary>
    private sealed class Riproduttore : IEarconPlayer
    {
        private readonly Lock _gate = new();
        private readonly List<(TimeSpan Interval, TimeSpan? InitialDelay)> _avvii = [];
        private readonly List<EarconKind> _suonati = [];
        private bool _squilla;

        public bool Squilla
        {
            get { lock (_gate) return _squilla; }
        }

        public IReadOnlyList<(TimeSpan Interval, TimeSpan? InitialDelay)> Avvii
        {
            get { lock (_gate) return [.. _avvii]; }
        }

        public IReadOnlyList<EarconKind> Suonati
        {
            get { lock (_gate) return [.. _suonati]; }
        }

        public void Play(EarconKind kind)
        {
            lock (_gate) _suonati.Add(kind);
        }

        public void StartRepeating(EarconKind kind, TimeSpan interval, TimeSpan? initialDelay = null)
        {
            if (kind != EarconKind.IncomingCall) return;

            lock (_gate)
            {
                _avvii.Add((interval, initialDelay));
                _squilla = true;
            }
        }

        public void StopRepeating(EarconKind kind)
        {
            if (kind != EarconKind.IncomingCall) return;

            lock (_gate) _squilla = false;
        }
    }

    /// <summary>Annunciatore che registra, sicuro fra thread.</summary>
    private sealed class Annunciatore : IAnnouncer
    {
        private readonly Lock _gate = new();
        private readonly List<Announcement> _annunci = [];

        public IReadOnlyList<Announcement> Annunci
        {
            get { lock (_gate) return [.. _annunci]; }
        }

        public IReadOnlyList<Announcement> History => Annunci;

        public void Announce(Announcement announcement)
        {
            lock (_gate) _annunci.Add(announcement);
        }

        public void PlayEarcon(EarconKind earcon) { }

        public void Silence() { }

        public void RepeatLast() { }
    }

    /// <summary>
    /// Rubrica che non risponde finché non la si libera, come quando la
    /// sincronizzazione con il gestionale ne tiene il lucchetto.
    /// </summary>
    private sealed class RubricaOccupata : IContactRepository
    {
        private readonly TaskCompletionSource _libera = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Libera() => _libera.TrySetResult();

        public async Task<IReadOnlyList<Contact>> ResolveByNumberAsync(string number, CancellationToken cancellationToken)
        {
            await _libera.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return [];
        }

        public Task<IReadOnlyList<Contact>> SearchAsync(string query, int limit, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Contact>>([]);

        public Task<Contact?> GetBySpeedDialAsync(int slot, CancellationToken cancellationToken)
            => Task.FromResult<Contact?>(null);

        public Task<int> UpsertAsync(IEnumerable<Contact> contacts, string sourceName, CancellationToken cancellationToken)
            => Task.FromResult(0);

        public Task<int> CountAsync(CancellationToken cancellationToken) => Task.FromResult(0);

        public Task<IReadOnlyList<Contact>> GetAllAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Contact>>([]);

        public Task<int> ClearAsync(string? sourceName, CancellationToken cancellationToken) => Task.FromResult(0);
    }

    private sealed class Harness
    {
        public FakeEngine Engine { get; } = new();

        public Annunciatore Announcer { get; } = new();

        public Riproduttore Earcons { get; } = new();

        public CallSessionManager Calls { get; }

        public Harness(IContactRepository? rubrica = null)
        {
            Calls = new CallSessionManager(
                Engine, Announcer, new CallAnnouncementMapper(), new AnnouncementContext(),
                contacts: rubrica, earcons: Earcons);
        }
    }

    private static async Task Aspetta(Func<bool> condizione, string cosa)
    {
        var limite = DateTime.UtcNow + Attesa;

        while (!condizione())
        {
            if (DateTime.UtcNow > limite) Assert.Fail($"Non e' successo entro {Attesa.TotalSeconds} secondi: {cosa}");
            await Task.Delay(10);
        }
    }

    // -----------------------------------------------------------------------
    // Una sola strada
    // -----------------------------------------------------------------------

    [Fact]
    public void IlPrimoSquilloParteSubitoDallaSuoneria()
    {
        var h = new Harness();

        h.Engine.SimulateIncoming("0612347122");

        // Subito e non dopo quattro secondi: il primo squillo non lo suona piu'
        // l'annuncio, e la ripetizione che lo aspettava non deve aspettarlo.
        var avvio = Assert.Single(h.Earcons.Avvii);
        Assert.True(avvio.InitialDelay is null || avvio.InitialDelay == TimeSpan.Zero);
        Assert.Equal(TimeSpan.FromSeconds(4), avvio.Interval);
        Assert.True(h.Earcons.Squilla);
    }

    [Fact]
    public void LAnnuncioDiArrivoNonSuonaUnSecondoSquillo()
    {
        var h = new Harness();

        h.Engine.SimulateIncoming("0612347122");

        var arrivo = Assert.Single(h.Announcer.Annunci);
        Assert.Equal(AnnouncementPriority.Critical, arrivo.Priority);
        Assert.Equal(EarconKind.None, arrivo.Earcon);
        Assert.DoesNotContain(EarconKind.IncomingCall, h.Earcons.Suonati);
    }

    [Fact]
    public void LAnnuncioDiArrivoTieneVoceEBrailleSenzaIlSegnale()
    {
        var now = new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.FromHours(1));
        var call = new Call("c1", CallDirection.Inbound, new CallParty("7122", "Mario Rossi"), now);
        Assert.True(call.TryApply(CallTrigger.IncomingCall, now, out var transizione));

        var annuncio = new CallAnnouncementMapper().Map(transizione, call, now);

        Assert.Equal(EarconKind.None, annuncio.Earcon);
        Assert.False(annuncio.EarconOnly);
        Assert.Contains("Mario Rossi", annuncio.Text, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(annuncio.BrailleText));
    }

    [Fact]
    public async Task RispondendoAllaPrimaLaSecondaRiprendeDopoLaPausa()
    {
        var h = new Harness();
        h.Engine.SimulateIncoming("0612347122");
        h.Engine.SimulateIncoming("0612347123");

        await h.Calls.AnswerAsync();

        // Lo squillo in corso apparteneva alla chiamata risposta e si ferma; la seconda
        // riprende con la pausa di sempre, come se la cadenza continuasse.
        Assert.Equal(2, h.Earcons.Avvii.Count);
        Assert.Equal(TimeSpan.FromSeconds(4), h.Earcons.Avvii[1].InitialDelay);
        Assert.True(h.Earcons.Squilla);
    }

    [Fact]
    public void LaChiusuraFermaLaSuoneriaUnaVoltaSola()
    {
        var h = new Harness();
        var id = h.Engine.SimulateIncoming("0612347122");

        h.Engine.SimulateProgress(id, CallTrigger.RemoteHangUp, CallEndReason.RemoteHangUp);

        Assert.False(h.Earcons.Squilla);
        Assert.Single(h.Earcons.Avvii);
    }

    // -----------------------------------------------------------------------
    // Due chiamate quasi insieme
    // -----------------------------------------------------------------------

    [Fact]
    public async Task UnaChiusuraEUnArrivoQuasiInsiemeLascianoSquillareLaNuova()
    {
        // Il CANCEL di una chiamata e l'arrivo della successiva, su due thread, come
        // quando un gruppo di squillo richiama subito. Prima la lettura dello stato
        // avveniva fuori dal lucchetto: la chiusura, con una lettura vecchia, poteva
        // fermare la suoneria appena avviata per la nuova chiamata.
        for (var giro = 0; giro < 200; giro++)
        {
            var h = new Harness();
            var vecchia = h.Engine.SimulateIncoming("0612347122");
            using var via = new Barrier(2);

            var chiusura = Task.Run(() =>
            {
                via.SignalAndWait();
                h.Engine.SimulateProgress(vecchia, CallTrigger.RemoteHangUp, CallEndReason.RemoteHangUp);
            });

            var arrivo = Task.Run(() =>
            {
                via.SignalAndWait();
                h.Engine.SimulateIncoming("0612347123");
            });

            await Task.WhenAll(chiusura, arrivo).WaitAsync(Attesa);

            Assert.NotNull(h.Calls.RingingCall);
            Assert.True(h.Earcons.Squilla, $"Al giro {giro} la nuova chiamata squilla ma la suoneria e' ferma");
        }
    }

    // -----------------------------------------------------------------------
    // Rubrica lenta
    // -----------------------------------------------------------------------

    [Fact]
    public async Task ConLaRubricaOccupataSquillaSubitoEAnnunciaIlNumeroDopoIlLimite()
    {
        var rubrica = new RubricaOccupata();
        var h = new Harness(rubrica);

        var id = h.Engine.SimulateIncoming("3331234567");

        // La suoneria non aspetta la rubrica.
        Assert.True(h.Earcons.Squilla);
        Assert.Empty(h.Announcer.Annunci);

        // L'annuncio arriva lo stesso, dopo al massimo trecento millisecondi, col
        // numero: la rubrica occupata non lo trattiene oltre.
        await Aspetta(() => h.Announcer.Annunci.Count > 0, "l'annuncio della chiamata entrante");

        Assert.Equal(CallState.Alerting, h.Calls.GetCall(id)?.State);
        Assert.True(h.Earcons.Squilla);
        Assert.Single(h.Earcons.Avvii);

        rubrica.Libera();
    }

    [Fact]
    public async Task UnCancelDuranteLaRicercaFermaLaSuoneriaENonLaRiaccende()
    {
        var rubrica = new RubricaOccupata();
        var h = new Harness(rubrica);

        var id = h.Engine.SimulateIncoming("3331234567");
        Assert.True(h.Earcons.Squilla);

        // Il centralino chiude mentre si cerca il nome: prima l'evento trovava una
        // chiamata sconosciuta e andava perso, e la chiamata registrata dopo squillava
        // per sempre.
        h.Engine.SimulateProgress(id, CallTrigger.RemoteHangUp, CallEndReason.RemoteHangUp);

        Assert.False(h.Earcons.Squilla);

        rubrica.Libera();

        // La chiamata si registra, si chiude, e si annuncia come persa.
        await Aspetta(() => h.Announcer.Annunci.Count >= 2, "l'annuncio della chiamata persa");
        await Aspetta(() => h.Calls.GetCall(id)?.State is null or CallState.Terminated, "la chiusura della chiamata");

        Assert.False(h.Earcons.Squilla);
        Assert.Single(h.Earcons.Avvii);
        Assert.Null(h.Calls.RingingCall);
    }

    [Fact]
    public async Task UnEventoCheNonChiudeDuranteLaRicercaNonFermaLaSuoneria()
    {
        var rubrica = new RubricaOccupata();
        var h = new Harness(rubrica);

        var id = h.Engine.SimulateIncoming("3331234567");
        h.Engine.SimulateProgress(id, CallTrigger.Resume);

        Assert.True(h.Earcons.Squilla);

        rubrica.Libera();
        await Aspetta(() => h.Announcer.Annunci.Count > 0, "l'annuncio della chiamata entrante");

        Assert.Equal(CallState.Alerting, h.Calls.GetCall(id)?.State);
        Assert.True(h.Earcons.Squilla);
    }
}
