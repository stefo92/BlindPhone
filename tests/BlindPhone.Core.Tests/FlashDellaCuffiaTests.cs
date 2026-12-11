using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// Verifica che il tasto Flash mandato da una cuffia in risposta alla spia della linea
/// non metta in attesa la chiamata.
/// </summary>
/// <remarks>
/// <para>
/// Le sequenze e i tempi vengono dal registro di assistenza del 5 dicembre 2026
/// (interno 50): una Jabra Evolve2 75 collegata al PC sia con la chiavetta Link 380 sia
/// per conto suo. A ogni accensione della linea la cuffia alzava il gancio e, un
/// millisecondo dopo, mandava un Flash di quattro millisecondi: ogni chiamata a cui
/// si rispondeva andava in attesa, e ci tornava a ogni ripresa. Analisi in
/// docs/ANALISI-PAUSA-DALLA-CUFFIA.md.
/// </para>
/// <para>
/// Il guasto da evitare ha due facce, come per il gancio: mettere in attesa una
/// chiamata senza che nessuno l'abbia chiesto, oppure ignorare l'operatore che preme
/// davvero il tasto dell'attesa.
/// </para>
/// </remarks>
public sealed class FlashDellaCuffiaTests
{
    private const string Chiavetta = "Jabra Link 380";
    private const string Cuffia = "Jabra Evolve2 75";

    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 7, 51, 4, TimeSpan.FromHours(1));

    private static DateTimeOffset Dopo(int millisecondi) => T0.AddMilliseconds(millisecondi);

    /// <summary>Una Jabra come quelle del registro: gancio a stato, Flash, spie della linea e dell'attesa.</summary>
    private static HeadsetSignalInterpreter Jabra(HeadsetLineWrites scritture) => new(
        new HeadsetCapabilities(
            new HashSet<HeadsetButton>
            {
                HeadsetButton.HookSwitch, HeadsetButton.PhoneMute, HeadsetButton.Flash, HeadsetButton.Redial,
            },
            HookSwitchIsAbsolute: true,
            new HashSet<ushort>
            {
                HidTelephonyUsages.RingLed, HidTelephonyUsages.OffHookLed,
                HidTelephonyUsages.MuteLed, HidTelephonyUsages.HoldLed,
            }),
        scritture);

    /// <summary>
    /// Fa quello che fa la cuffia aperta quando cambia la spia della linea: prima
    /// l'interprete, poi la scrittura, che dura da <paramref name="inizio"/> a
    /// <paramref name="fine"/>.
    /// </summary>
    private static void ScriviLaLinea(
        HeadsetLineWrites scritture, HeadsetSignalInterpreter interprete, string nome,
        bool inLinea, int inizio, int fine)
    {
        interprete.Reflect(new HeadsetIndicators(OffHook: inLinea, Hold: !inLinea), Dopo(inizio));
        var scrittura = scritture.Begin(nome);
        scritture.End(scrittura, Dopo(fine));
    }

    // -----------------------------------------------------------------------
    // Le sequenze del registro
    // -----------------------------------------------------------------------

    [Fact]
    public void LaRipresaNonRimetteInAttesaLaChiamata()
    {
        // 07:51:04: l'operatore riprende la chiamata. La spia si scrive sulla chiavetta
        // in 46 ms e sulla cuffia in 335; 16 ms dopo la cuffia alza il gancio, e un
        // millisecondo dopo manda il Flash, per 4 ms.
        var scritture = new HeadsetLineWrites();
        var chiavetta = Jabra(scritture);
        var cuffia = Jabra(scritture);

        ScriviLaLinea(scritture, chiavetta, Chiavetta, inLinea: true, inizio: 0, fine: 46);
        ScriviLaLinea(scritture, cuffia, Cuffia, inLinea: true, inizio: 0, fine: 335);

        Assert.False(cuffia.Feed(HeadsetButton.HookSwitch, true, Dopo(351)));
        Assert.False(cuffia.Feed(HeadsetButton.Flash, true, Dopo(352), out var eco));
        Assert.False(cuffia.Feed(HeadsetButton.Flash, false, Dopo(356)));

        Assert.Equal(new HeadsetLineEcho(Cuffia, TimeSpan.FromMilliseconds(17)), eco);
    }

    [Fact]
    public void LaRispostaNonMetteInAttesaLaChiamata()
    {
        // 08:18:34: risposta da tastiera, Flash 11 ms dopo la fine della scrittura.
        var scritture = new HeadsetLineWrites();
        var cuffia = Jabra(scritture);

        ScriviLaLinea(scritture, cuffia, Cuffia, inLinea: true, inizio: 0, fine: 131);

        Assert.False(cuffia.Feed(HeadsetButton.HookSwitch, true, Dopo(141)));
        Assert.False(cuffia.Feed(HeadsetButton.Flash, true, Dopo(142)));
        Assert.False(cuffia.Feed(HeadsetButton.Flash, false, Dopo(146)));
    }

    [Fact]
    public void IlFlashPiuLontanoDelRegistroERiconosciutoLoStesso()
    {
        // Nelle riprese il Flash arrivava fino a 212 ms dopo la fine della scrittura.
        var scritture = new HeadsetLineWrites();
        var cuffia = Jabra(scritture);

        ScriviLaLinea(scritture, cuffia, Cuffia, inLinea: true, inizio: 0, fine: 290);

        Assert.False(cuffia.Feed(HeadsetButton.Flash, true, Dopo(290 + 212)));
    }

    [Fact]
    public void IlFlashDellaChiavettaMentreSiScriveSullaCuffiaAppenaCollegataNonConta()
    {
        // 07:42:15: in conversazione da sei minuti, compare la Evolve2 75 e BlindPhone
        // le scrive lo stato della chiamata. 43 ms dopo, a scrittura ancora in corso, il
        // Flash arriva dalla chiavetta, cioe' da un'altra cuffia: per questo le
        // scritture sono comuni a tutte.
        var scritture = new HeadsetLineWrites();
        var chiavetta = Jabra(scritture);
        var cuffia = Jabra(scritture);

        ScriviLaLinea(scritture, chiavetta, Chiavetta, inLinea: true, inizio: -360_000, fine: -359_950);

        cuffia.Reflect(new HeadsetIndicators(OffHook: true), T0);
        var scrittura = scritture.Begin(Cuffia);

        Assert.False(chiavetta.Feed(HeadsetButton.Flash, true, Dopo(43), out var eco));
        Assert.False(chiavetta.Feed(HeadsetButton.Flash, false, Dopo(54)));
        Assert.Equal(new HeadsetLineEcho(Cuffia, SinceWriteEnded: null), eco);

        scritture.End(scrittura, Dopo(532));
    }

    // -----------------------------------------------------------------------
    // Le pressioni vere
    // -----------------------------------------------------------------------

    [Fact]
    public void PassataLaFinestraIlFlashMetteInAttesaComeSempre()
    {
        var scritture = new HeadsetLineWrites();
        var cuffia = Jabra(scritture);

        ScriviLaLinea(scritture, cuffia, Cuffia, inLinea: true, inizio: 0, fine: 300);

        Assert.True(cuffia.Feed(
            HeadsetButton.Flash, true, Dopo(300) + HeadsetSignalInterpreter.EchoWindow));
    }

    [Fact]
    public void DopoUnFlashScartatoLaPressioneVeraSuccessivaConta()
    {
        // Il rilascio dell'impulso scartato va annotato, altrimenti la pressione vera
        // risulterebbe uguale all'ultimo valore e andrebbe persa.
        var scritture = new HeadsetLineWrites();
        var cuffia = Jabra(scritture);

        ScriviLaLinea(scritture, cuffia, Cuffia, inLinea: true, inizio: 0, fine: 300);

        Assert.False(cuffia.Feed(HeadsetButton.Flash, true, Dopo(312)));
        Assert.False(cuffia.Feed(HeadsetButton.Flash, false, Dopo(316)));

        Assert.True(cuffia.Feed(HeadsetButton.Flash, true, Dopo(30_000)));
    }

    [Fact]
    public void SenzaCambiDellaLineaIlFlashContaComePrima()
    {
        // Una cuffia collegata una volta sola: nessuna scrittura recente, e il tasto
        // dell'attesa funziona come nella 1.0.26.1.
        var scritture = new HeadsetLineWrites();
        var cuffia = Jabra(scritture);

        Assert.True(cuffia.Feed(HeadsetButton.Flash, true, T0, out var eco));
        Assert.Null(eco);
    }

    [Fact]
    public void IlTastoDelMicrofonoNonVieneScartato()
    {
        // La protezione vale solo per il Flash (decisione D2): gli altri tasti non hanno
        // mai mostrato echi, e restano com'erano.
        var scritture = new HeadsetLineWrites();
        var cuffia = Jabra(scritture);

        cuffia.Reflect(new HeadsetIndicators(OffHook: true), T0);
        var scrittura = scritture.Begin(Cuffia);

        Assert.True(cuffia.Feed(HeadsetButton.PhoneMute, true, Dopo(10)));

        scritture.End(scrittura, Dopo(300));
    }

    [Fact]
    public void IlRiaggancioDaUnAltraCuffiaNonVieneScartato()
    {
        // Il gancio segue le sue regole e non quelle del Flash: chi chiude dalla
        // chiavetta mentre si scrive la spia sull'altra cuffia chiude davvero.
        var scritture = new HeadsetLineWrites();
        var chiavetta = Jabra(scritture);

        ScriviLaLinea(scritture, chiavetta, Chiavetta, inLinea: true, inizio: 0, fine: 40);

        var scrittura = scritture.Begin(Cuffia);
        Assert.True(chiavetta.Feed(HeadsetButton.HookSwitch, false, Dopo(30_000)));
        scritture.End(scrittura, Dopo(30_300));
    }

    // -----------------------------------------------------------------------
    // Le scritture
    // -----------------------------------------------------------------------

    [Fact]
    public void DueScrittureInsiemeTengonoApertaLaFinestraFinoAllUltima()
    {
        var scritture = new HeadsetLineWrites();

        var prima = scritture.Begin(Chiavetta);
        var seconda = scritture.Begin(Cuffia);

        scritture.End(prima, Dopo(46));
        Assert.Equal(new HeadsetLineEcho(Cuffia, SinceWriteEnded: null), scritture.EchoAt(Dopo(100)));

        scritture.End(seconda, Dopo(335));
        Assert.Equal(new HeadsetLineEcho(Cuffia, TimeSpan.FromMilliseconds(450)), scritture.EchoAt(Dopo(785)));
        Assert.Null(scritture.EchoAt(Dopo(335) + HeadsetSignalInterpreter.EchoWindow));
    }

    [Fact]
    public void UnaLetturaAnnotataUnIstantePrimaDellaFineValeZero()
    {
        // La cuffia legge e scrive su thread diversi da quelli delle altre cuffie: un
        // rapporto puo' avere un orario di poco precedente alla fine annotata.
        var scritture = new HeadsetLineWrites();

        scritture.End(scritture.Begin(Cuffia), Dopo(100));

        Assert.Equal(TimeSpan.Zero, scritture.EchoAt(Dopo(99))?.SinceWriteEnded);
    }

    [Fact]
    public void UnaScritturaChiusaDueVolteNonSpostaLaFinestra()
    {
        var scritture = new HeadsetLineWrites();
        var scrittura = scritture.Begin(Cuffia);

        scritture.End(scrittura, Dopo(100));
        scritture.End(scrittura, Dopo(5_000));

        Assert.Null(scritture.EchoAt(Dopo(5_100)));
    }

    [Fact]
    public void SenzaScrittureNonCeEco()
    {
        Assert.Null(new HeadsetLineWrites().EchoAt(T0));
    }
}
