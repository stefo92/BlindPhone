using System.Collections.Concurrent;
using BlindPhone.Audio;
using BlindPhone.Telephony;
using SIPSorcery.Media;
using SIPSorceryMedia.Abstractions;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Opus di BlindPhone: codifica da telefonata e ricostruzione dei pacchetti persi.
/// </summary>
/// <remarks>
/// <para>
/// Decisioni D1 e D2 di docs/ANALISI-CODEC-AUDIO.md. La prova di laboratorio aveva mostrato
/// due limiti dell'Opus della libreria SIP: velocità fissa intorno ai 49 kbit/s, e nessuna
/// ricostruzione dei pacchetti persi, che diventavano silenzio. Queste prove tengono il
/// contrario.
/// </para>
/// <para>
/// La voce si simula con un tono a 1 kHz, e la sua presenza si misura con l'algoritmo di
/// Goertzel: un pacchetto ricostruito deve contenere il tono, non il silenzio.
/// </para>
/// </remarks>
public sealed class CodecOpusTests
{
    private const int Frame = 960; // 20 ms a 48 kHz

    private static short[] Tono(int campioni, int offset, double frequenza = 1000)
    {
        var pcm = new short[campioni];
        for (var i = 0; i < campioni; i++)
        {
            pcm[i] = (short)(8000 * Math.Sin(2 * Math.PI * frequenza * (offset + i) / OpusVoiceCodec.SampleRate));
        }

        return pcm;
    }

    /// <summary>Energia di una frequenza nel segnale.</summary>
    private static double Energia(ReadOnlySpan<short> campioni, double frequenza)
    {
        var coefficiente = 2 * Math.Cos(2 * Math.PI * frequenza / OpusVoiceCodec.SampleRate);
        double s1 = 0, s2 = 0;

        foreach (var c in campioni)
        {
            var s0 = c + coefficiente * s1 - s2;
            s2 = s1;
            s1 = s0;
        }

        return s1 * s1 + s2 * s2 - coefficiente * s1 * s2;
    }

    /// <summary>Codifica <paramref name="quanti"/> pacchetti consecutivi di tono.</summary>
    private static List<byte[]> Pacchetti(int quanti)
    {
        var codificatore = new OpusVoiceCodec();
        return [.. Enumerable.Range(0, quanti).Select(n => codificatore.Encode(Tono(Frame, n * Frame)))];
    }

    [Fact]
    public void LaVoceTornaUgualeDopoCodificaEDecodifica()
    {
        var pacchetti = Pacchetti(50);
        var decodificatore = new OpusVoiceCodec();
        short[] ultimo = [];

        for (var i = 0; i < pacchetti.Count; i++)
        {
            ultimo = decodificatore.DecodeAfterSequence(pacchetti[i], (uint)(1000 + i));
            Assert.Equal(Frame, ultimo.Length);
        }

        // Il tono a 1 kHz c'e', e domina su una frequenza che nel segnale non c'era.
        Assert.True(Energia(ultimo, 1000) > 100 * Energia(ultimo, 3000));
    }

    [Fact]
    public void LaVelocitaEQuellaDiUnaTelefonataEDiscendeDaQuellaDellaLibreria()
    {
        var pacchetti = Pacchetti(100);
        var kbit = pacchetti.Sum(p => p.Length) * 8 / 2.0 / 1000; // 100 pacchetti = 2 secondi

        // La libreria SIP usava circa 49 kbit/s. Qui il bersaglio e' 32, con la copia del
        // pacchetto precedente compresa.
        Assert.InRange(kbit, 8, 42);
    }

    [Fact]
    public void UnPacchettoPersoSiRicostruisceConLaCopiaPortataDalSuccessivo()
    {
        var pacchetti = Pacchetti(20);
        var decodificatore = new OpusVoiceCodec();

        for (var i = 0; i < 10; i++) decodificatore.DecodeAfterSequence(pacchetti[i], (uint)i);

        // Il pacchetto 10 non arriva.
        var dopo = decodificatore.DecodeAfterSequence(pacchetti[11], 11);

        Assert.Equal(2 * Frame, dopo.Length);
        Assert.Equal(1, decodificatore.PacketsRecovered);
        Assert.Equal(0, decodificatore.PacketsConcealed);

        // Al posto del pacchetto perso c'e' la voce, non il silenzio.
        var ricostruito = dopo.AsSpan(0, Frame);
        Assert.True(Energia(ricostruito, 1000) > 100 * Energia(ricostruito, 3000));
    }

    [Fact]
    public void TrePacchettiPersiDiFilaSiRicostruisconoTutti()
    {
        var pacchetti = Pacchetti(20);
        var decodificatore = new OpusVoiceCodec();

        for (var i = 0; i < 10; i++) decodificatore.DecodeAfterSequence(pacchetti[i], (uint)i);

        // Persi il 10, l'11 e il 12.
        var dopo = decodificatore.DecodeAfterSequence(pacchetti[13], 13);

        Assert.Equal(4 * Frame, dopo.Length);
        Assert.Equal(2, decodificatore.PacketsConcealed);
        Assert.Equal(1, decodificatore.PacketsRecovered);
        Assert.True(Energia(dopo.AsSpan(0, Frame), 1000) > 0);
    }

    [Fact]
    public void UnBucoTroppoLungoNonSiRiempieDiVoceInventata()
    {
        var pacchetti = Pacchetti(30);
        var decodificatore = new OpusVoiceCodec();

        for (var i = 0; i < 5; i++) decodificatore.DecodeAfterSequence(pacchetti[i], (uint)i);

        // Dieci pacchetti mancano: e' una pausa del flusso, non una perdita.
        var dopo = decodificatore.DecodeAfterSequence(pacchetti[15], 15);

        Assert.Equal(Frame, dopo.Length);
        Assert.Equal(1, decodificatore.GapsNotRecovered);
        Assert.Equal(0, decodificatore.PacketsRecovered + decodificatore.PacketsConcealed);
    }

    [Fact]
    public void UnPacchettoArrivatoDopoEssereStatoRicostruitoSiScarta()
    {
        var pacchetti = Pacchetti(10);
        var decodificatore = new OpusVoiceCodec();

        for (var i = 0; i < 5; i++) decodificatore.DecodeAfterSequence(pacchetti[i], (uint)i);

        decodificatore.DecodeAfterSequence(pacchetti[6], 6);   // il 5 si ricostruisce

        Assert.Empty(decodificatore.DecodeAfterSequence(pacchetti[5], 5)); // arriva in ritardo
        Assert.Empty(decodificatore.DecodeAfterSequence(pacchetti[6], 6)); // doppione
        Assert.Equal(2, decodificatore.LatePacketsDropped);
    }

    [Fact]
    public void IlGiroDelNumeroDiSequenzaNonEUnaPerdita()
    {
        var pacchetti = Pacchetti(4);
        var decodificatore = new OpusVoiceCodec();
        uint[] sequenze = [65534, 65535, 0, 1];

        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(Frame, decodificatore.DecodeAfterSequence(pacchetti[i], sequenze[i]).Length);
        }

        Assert.Equal(0, decodificatore.PacketsRecovered + decodificatore.PacketsConcealed + decodificatore.LatePacketsDropped);
    }

    [Fact]
    public void LaPerditaSiVedeAncheDallaSolaDurataDalPacchettoPrecedente()
    {
        // E' la strada della libreria SIP in uso, che non da' il numero di sequenza: un
        // pacchetto perso fa arrivare il successivo con 40 ms invece di 20.
        var pacchetti = Pacchetti(10);
        var decodificatore = new OpusVoiceCodec();

        Assert.Equal(Frame, decodificatore.DecodeAfterElapsed(pacchetti[0], 20).Length);
        Assert.Equal(Frame, decodificatore.DecodeAfterElapsed(pacchetti[1], 20).Length);
        Assert.Equal(2 * Frame, decodificatore.DecodeAfterElapsed(pacchetti[3], 40).Length);
        Assert.Equal(1, decodificatore.PacketsRecovered);
    }

    [Fact]
    public void UnPacchettoInRitardoHaUnaDurataAssurdaESiScarta()
    {
        var pacchetti = Pacchetti(5);
        var decodificatore = new OpusVoiceCodec();

        decodificatore.DecodeAfterElapsed(pacchetti[0], 20);
        decodificatore.DecodeAfterElapsed(pacchetti[2], 40);

        // La libreria calcola la durata senza segno: venti millisecondi indietro diventano
        // quasi novanta milioni.
        var inRitardo = (uint)((uint.MaxValue - 959) / 48);

        Assert.Empty(decodificatore.DecodeAfterElapsed(pacchetti[1], inRitardo));
        Assert.Equal(1, decodificatore.LatePacketsDropped);
    }

    [Fact]
    public void IlPrimoPacchettoNonRicostruisceNiente()
    {
        var pacchetti = Pacchetti(2);
        var decodificatore = new OpusVoiceCodec();

        Assert.Equal(Frame, decodificatore.DecodeAfterElapsed(pacchetti[0], 40).Length);
        Assert.Equal(0, decodificatore.PacketsRecovered);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(40)]
    [InlineData(60)]
    public void OgniDurataMultiplaDiCinqueMillisecondiSiCodifica(int millisecondi)
    {
        // Trenta non e' un frame Opus: diventa un pacchetto di tre frame da 10 ms.
        var campioni = OpusVoiceCodec.SampleRate * millisecondi / 1000;
        var codificatore = new OpusVoiceCodec();
        var decodificatore = new OpusVoiceCodec();

        var pacchetto = codificatore.Encode(Tono(campioni, 0));

        Assert.NotEmpty(pacchetto);
        Assert.False(codificatore.LastFrameUnencodable);
        Assert.Equal(campioni, decodificatore.DecodeAfterSequence(pacchetto, 1).Length);
    }

    [Fact]
    public void UnaDurataNonMultiplaDiCinqueNonSiCodificaELoDice()
    {
        var codificatore = new OpusVoiceCodec();

        Assert.Empty(codificatore.Encode(Tono(OpusVoiceCodec.SampleRate * 23 / 1000, 0)));
        Assert.True(codificatore.LastFrameUnencodable);
    }

    // -----------------------------------------------------------------------
    // L'adattatore accanto ai codec della libreria
    // -----------------------------------------------------------------------

    [Fact]
    public void GliAltriCodecRestanoQuelliDellaLibreria()
    {
        var nostri = new VoiceCodecs();
        var libreria = new AudioEncoder();
        var pcma = new AudioFormat(SDPWellKnownMediaFormatsEnum.PCMA);
        var pcm = Tono(160, 0);

        Assert.Equal(libreria.EncodeAudio(pcm, pcma), nostri.EncodeAudio(pcm, pcma));
        Assert.False(nostri.Recovers(pcma));
    }

    [Fact]
    public void OpusFraIFormatiConLaDichiarazioneDellaLibreria()
    {
        var opus = new VoiceCodecs().SupportedFormats.Single(f => f.Codec == AudioCodecsEnum.OPUS);

        Assert.Equal(111, opus.FormatID);
        Assert.Equal(48000, opus.ClockRate);
        Assert.Contains("useinbandfec=1", opus.Parameters, StringComparison.Ordinal);
    }

    [Fact]
    public void LaDiagnosticaParlaSoloQuandoOpusHaRicevuto()
    {
        var codec = new VoiceCodecs();
        var opus = codec.SupportedFormats.Single(f => f.Codec == AudioCodecsEnum.OPUS);

        Assert.Null(codec.DescribeRecovery());

        var pacchetti = Pacchetti(3);
        codec.DecodeAfterSequence(pacchetti[0], opus, 1);
        codec.DecodeAfterSequence(pacchetti[2], opus, 3);

        Assert.Contains("1 ricostruiti con la copia", codec.DescribeRecovery(), StringComparison.Ordinal);
    }

    // -----------------------------------------------------------------------
    // Il percorso audio vero
    // -----------------------------------------------------------------------

    [Fact]
    public async Task IlPercorsoAudioConsegnaLaVoceRicostruitaAlPostoDelPacchettoPerso()
    {
        // Dalla porta che la libreria usa davvero, senza numero di sequenza: la durata dal
        // pacchetto precedente basta a ricostruire il buco.
        await using var motore = new NAudioEngine();
        var codec = new VoiceCodecs();
        using var puntoAudio = new SipAudioEndPoint(new VoiceCodecs(), codec, motore);
        var opus = codec.SupportedFormats.Single(f => f.Codec == AudioCodecsEnum.OPUS);

        var consegnati = new ConcurrentQueue<int>();
        puntoAudio.DecodedAudioReady += (_, pcm, frequenza) =>
        {
            Assert.Equal(48000, frequenza);
            consegnati.Enqueue(pcm.Length);
        };

        var pacchetti = Pacchetti(6);

        puntoAudio.GotEncodedMediaFrame(new EncodedAudioFrame(0, opus, 20, pacchetti[0]));
        puntoAudio.GotEncodedMediaFrame(new EncodedAudioFrame(0, opus, 20, pacchetti[1]));
        puntoAudio.GotEncodedMediaFrame(new EncodedAudioFrame(0, opus, 40, pacchetti[3])); // il 2 e' perso
        puntoAudio.GotEncodedMediaFrame(new EncodedAudioFrame(0, opus, 20, pacchetti[4]));

        Assert.Equal([Frame, Frame, 2 * Frame, Frame], consegnati.ToArray());
        Assert.Contains("1 ricostruiti con la copia", puntoAudio.PacketRecoveryDescription, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConGliAltriCodecIlPercorsoAudioNonCambia()
    {
        await using var motore = new NAudioEngine();
        using var puntoAudio = new SipAudioEndPoint(new VoiceCodecs(), new VoiceCodecs(), motore);
        var pcma = new AudioFormat(SDPWellKnownMediaFormatsEnum.PCMA);

        var consegnati = new ConcurrentQueue<int>();
        puntoAudio.DecodedAudioReady += (_, pcm, _) => consegnati.Enqueue(pcm.Length);

        puntoAudio.GotEncodedMediaFrame(new EncodedAudioFrame(0, pcma, 20, new byte[160]));
        puntoAudio.GotEncodedMediaFrame(new EncodedAudioFrame(0, pcma, 40, new byte[160]));

        // Con G.711 la durata doppia non fa inventare niente: come prima, un pacchetto alla
        // volta, e il buco resta al buffer di riproduzione.
        Assert.Equal([160, 160], consegnati.ToArray());
        Assert.Null(puntoAudio.PacketRecoveryDescription);
    }
}
