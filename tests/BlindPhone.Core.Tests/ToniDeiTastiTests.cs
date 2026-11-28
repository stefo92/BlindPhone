using BlindPhone.Core.Domain;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// Come partono i toni dei tasti premuti in linea.
/// </summary>
/// <remarks>
/// <para>
/// Nasce dalla prova V3 dell'analisi docs/ANALISI-ACCOUNT-SIP.md: verso una
/// controparte che non dichiarava <c>telephone-event</c>, i toni partivano come eventi RFC
/// 4733 sul tipo 101, che nessuno aveva negoziato, e andavano persi senza alcun segnale.
/// </para>
/// <para>
/// I toni in banda si verificano con l'algoritmo di Goertzel, che è quello con cui un
/// risponditore li riconosce: le due frequenze del tasto devono esserci, le altre no.
/// </para>
/// </remarks>
public sealed class ToniDeiTastiTests
{
    [Theory]
    [InlineData(DtmfMethod.Auto, true, DtmfTransport.Rfc4733)]
    [InlineData(DtmfMethod.Auto, false, DtmfTransport.InBand)]
    [InlineData(DtmfMethod.Rfc4733, false, DtmfTransport.Rfc4733)]
    [InlineData(DtmfMethod.InBand, true, DtmfTransport.InBand)]
    [InlineData(DtmfMethod.SipInfo, true, DtmfTransport.SipInfo)]
    [InlineData(DtmfMethod.SipInfo, false, DtmfTransport.SipInfo)]
    public void IlTrasportoDipendeDalMetodoEDallaControparte(
        DtmfMethod metodo, bool controparteDichiaraEventi, DtmfTransport atteso)
    {
        Assert.Equal(atteso, DtmfRouting.Choose(metodo, controparteDichiaraEventi));
    }

    [Fact]
    public void LAutomaticoNonCambiaNullaVersoChiDichiaraGliEventi()
    {
        // E' la garanzia data all'aggiornamento: dove i toni funzionavano, partono come prima.
        Assert.Equal(DtmfTransport.Rfc4733, DtmfRouting.Choose(DtmfRouting.Parse(null), remoteDeclaresEvents: true));
    }

    [Theory]
    [InlineData(null, DtmfMethod.Auto)]
    [InlineData("", DtmfMethod.Auto)]
    [InlineData("qualcosa", DtmfMethod.Auto)]
    [InlineData("99", DtmfMethod.Auto)]
    [InlineData("inband", DtmfMethod.InBand)]
    [InlineData("SipInfo", DtmfMethod.SipInfo)]
    [InlineData("Rfc4733", DtmfMethod.Rfc4733)]
    public void UnValoreScrittoAManoSiLeggeOppureValeAutomatico(string? valore, DtmfMethod atteso)
    {
        Assert.Equal(atteso, DtmfRouting.Parse(valore));
    }

    [Theory]
    [InlineData('0', 0)]
    [InlineData('9', 9)]
    [InlineData('*', 10)]
    [InlineData('#', 11)]
    [InlineData('A', -1)]
    [InlineData(' ', -1)]
    public void IlCodiceDellEventoSegueLaRfc4733(char tasto, int atteso)
    {
        Assert.Equal(atteso, DtmfRouting.EventCode(tasto));
    }

    [Theory]
    [InlineData('1', 697, 1209)]
    [InlineData('5', 770, 1336)]
    [InlineData('9', 852, 1477)]
    [InlineData('0', 941, 1336)]
    [InlineData('*', 941, 1209)]
    [InlineData('#', 941, 1477)]
    public void IlTonoInBandaContieneLeDueFrequenzeDelTasto(char tasto, int bassa, int alta)
    {
        const int Frequenza = 8000;
        var campioni = DtmfTones.Generate(tasto, Frequenza);
        var tono = campioni.AsSpan(0, Frequenza * DtmfTones.ToneMilliseconds / 1000).ToArray();

        var energiaBassa = Goertzel(tono, bassa, Frequenza);
        var energiaAlta = Goertzel(tono, alta, Frequenza);

        // Ogni altra frequenza della tabella deve stare molto sotto: e' quello che fa
        // riconoscere il tasto giusto e non quello accanto.
        int[] tutte = [697, 770, 852, 941, 1209, 1336, 1477, 1633];

        foreach (var altra in tutte.Where(f => f != bassa && f != alta))
        {
            var energia = Goertzel(tono, altra, Frequenza);
            Assert.True(energia * 20 < energiaBassa, $"{altra} Hz troppo presente nel tasto {tasto}");
            Assert.True(energia * 20 < energiaAlta, $"{altra} Hz troppo presente nel tasto {tasto}");
        }
    }

    [Fact]
    public void IlTonoDuraCentoMillisecondiESeguitoDaSilenzio()
    {
        const int Frequenza = 8000;
        var campioni = DtmfTones.Generate('5', Frequenza);

        Assert.Equal(Frequenza * (DtmfTones.ToneMilliseconds + DtmfTones.PauseMilliseconds) / 1000, campioni.Length);

        var pausa = campioni.AsSpan(Frequenza * DtmfTones.ToneMilliseconds / 1000);
        foreach (var campione in pausa) Assert.Equal(0, campione);
    }

    [Fact]
    public void IlTonoNonSatura()
    {
        // Una sinusoide tagliata in cima non e' piu' una sinusoide: il ricevitore sente
        // armoniche che non c'erano e puo' scartarla.
        var campioni = DtmfTones.Generate('D', 16000);

        Assert.All(campioni, c => Assert.InRange(c, short.MinValue + 1, short.MaxValue - 1));
        Assert.Contains(campioni, c => Math.Abs((int)c) > short.MaxValue / 2);
    }

    [Theory]
    [InlineData('x')]
    [InlineData('+')]
    public void UnCarattereCheNonEUnTastoNonProduceNiente(char carattere)
    {
        Assert.Empty(DtmfTones.Generate(carattere, 8000));
    }

    /// <summary>Energia di una frequenza nel segnale, con l'algoritmo di Goertzel.</summary>
    private static double Goertzel(short[] campioni, int frequenza, int campionamento)
    {
        var coefficiente = 2 * Math.Cos(2 * Math.PI * frequenza / campionamento);
        double precedente = 0, piuPrecedente = 0;

        foreach (var campione in campioni)
        {
            var attuale = campione + coefficiente * precedente - piuPrecedente;
            piuPrecedente = precedente;
            precedente = attuale;
        }

        return (precedente * precedente) + (piuPrecedente * piuPrecedente) - (coefficiente * precedente * piuPrecedente);
    }
}
