using Concentus.Enums;
using Concentus.Structs;

namespace BlindPhone.Telephony;

/// <summary>
/// Opus per la voce, con la ricostruzione dei pacchetti persi.
/// </summary>
/// <remarks>
/// <para>
/// <b>Perché non quello della libreria SIP.</b> SIPSorcery codifica Opus con Concentus,
/// ma decodifica un pacchetto alla volta e non chiede mai la ricostruzione di quello che
/// manca: la correzione che dichiara nella descrizione di sessione resterebbe inutile, e
/// un pacchetto perso diventerebbe silenzio come con G.711. La sua velocità, intorno ai 49
/// kbit/s, non si regola. Qui si usa la stessa Concentus, già negli installer, con le
/// impostazioni di una telefonata: la prova di docs/ANALISI-CODEC-AUDIO.md (§3) lo ha
/// mostrato, e le decisioni D1 e D2 lo hanno chiesto.
/// </para>
/// <para>
/// <b>Codifica.</b> Mono a 48 kHz, profilo voce, 32 kbit/s, con la correzione in banda: ogni
/// pacchetto porta una copia ridotta del precedente. Il flusso resta continuo anche nei
/// silenzi, senza trasmissione discontinua, perché diversi centralini chiudono la chiamata
/// quando l'audio smette di arrivare, e perché un router domestico dimentica il passaggio
/// aperto.
/// </para>
/// <para>
/// <b>Decodifica.</b> Prima del pacchetto arrivato ricostruisce quelli persi: l'ultimo con
/// la copia che il pacchetto stesso porta, gli altri con la ricostruzione del
/// decodificatore, che prolunga la voce invece di tacere. Oltre
/// <see cref="MaxRecoveredPackets"/> pacchetti non ricostruisce niente: un buco così lungo
/// non è una perdita ma una pausa del flusso, e riempirlo inventerebbe voce.
/// </para>
/// <para>
/// Un'istanza per direzione e per chiamata, usata da un thread solo. Codificatore e
/// decodificatore nascono al primo uso: chi riceve non paga il codificatore.
/// </para>
/// </remarks>
public sealed class OpusVoiceCodec
{
    /// <summary>Frequenza di campionamento della voce, quella dell'orologio RTP di Opus.</summary>
    public const int SampleRate = 48000;

    /// <summary>Velocità del codificatore, in bit al secondo.</summary>
    /// <remarks>
    /// Trentaduemila bastano a Opus per la banda intera della voce, e sono metà di G.711 e
    /// di G.722. Sotto i ventiquattromila la correzione in banda ruba spazio alla voce.
    /// </remarks>
    public const int Bitrate = 32000;

    /// <summary>Perdita attesa dichiarata al codificatore, in percentuale.</summary>
    /// <remarks>
    /// È ciò che fa includere la copia del pacchetto precedente: a zero il codificatore non
    /// la manda. Dieci è il valore delle reti domestiche e delle VPN, dove la correzione
    /// serve; su una rete cablata costa qualche kbit/s.
    /// </remarks>
    public const int ExpectedLossPercent = 10;

    /// <summary>Quanti pacchetti di fila si ricostruiscono al massimo, prima di arrendersi.</summary>
    /// <remarks>Cinque pacchetti da 20 ms sono un decimo di secondo.</remarks>
    public const int MaxRecoveredPackets = 5;

    /// <summary>Durata massima di un pacchetto Opus, 120 ms a 48 kHz, in campioni.</summary>
    private const int MaxPacketSamples = 5760;

    /// <summary>Durate di frame che Opus codifica in un colpo solo, in campioni a 48 kHz.</summary>
    private static readonly int[] SingleFrameSizes = [120, 240, 480, 960, 1920, 2880];

    /// <summary>Durate in cui si spezza un pacchetto che Opus non codifica in un frame solo.</summary>
    private static readonly int[] SubFrameSizes = [960, 480, 240, 120];

    private OpusEncoder? _encoder;
    private OpusDecoder? _decoder;
    private readonly byte[] _encodeBuffer = new byte[4000];
    private readonly short[] _decodeBuffer = new short[MaxPacketSamples];

    private uint? _lastSequence;
    private int _lastPacketSamples;

    private long _decoded;
    private long _recovered;
    private long _concealed;
    private long _lateDropped;
    private long _gapsNotRecovered;

    /// <summary>Pacchetti arrivati e decodificati.</summary>
    public long PacketsDecoded => Interlocked.Read(ref _decoded);

    /// <summary>Pacchetti persi ricostruiti con la copia portata dal pacchetto successivo.</summary>
    public long PacketsRecovered => Interlocked.Read(ref _recovered);

    /// <summary>Pacchetti persi ricostruiti prolungando la voce, senza copia.</summary>
    public long PacketsConcealed => Interlocked.Read(ref _concealed);

    /// <summary>Pacchetti arrivati in ritardo, dopo essere già stati ricostruiti, e scartati.</summary>
    public long LatePacketsDropped => Interlocked.Read(ref _lateDropped);

    /// <summary>Buchi troppo lunghi per essere una perdita, lasciati com'erano.</summary>
    public long GapsNotRecovered => Interlocked.Read(ref _gapsNotRecovered);

    /// <summary>
    /// Se l'ultimo pacchetto da codificare aveva una durata che Opus non sa codificare.
    /// </summary>
    /// <remarks>
    /// Opus codifica frame di 2,5, 5, 10, 20, 40 o 60 ms, e un pacchetto che ne contiene
    /// più d'uno: una durata che non è multipla di 2,5 ms non si può codificare. La scheda
    /// Audio accetta da 10 a 60 ms, e il pannello rifiuta quelle che Opus non regge quando
    /// un account lo ha attivo.
    /// </remarks>
    public bool LastFrameUnencodable { get; private set; }

    // -----------------------------------------------------------------------
    // Codifica
    // -----------------------------------------------------------------------

    /// <summary>Codifica un pacchetto di voce mono a 48 kHz.</summary>
    /// <param name="pcm">Campioni del pacchetto.</param>
    /// <returns>Il pacchetto Opus, oppure vuoto se la durata non è codificabile.</returns>
    public byte[] Encode(ReadOnlySpan<short> pcm)
    {
        var encoder = _encoder ??= CreateEncoder();

        if (Array.IndexOf(SingleFrameSizes, pcm.Length) >= 0)
        {
            LastFrameUnencodable = false;
            var length = encoder.Encode(pcm, pcm.Length, _encodeBuffer, _encodeBuffer.Length);
            return _encodeBuffer.AsSpan(0, length).ToArray();
        }

        // Una durata come 30 ms non è un frame Opus, ma è un pacchetto: tre frame da 10 ms
        // messi insieme, come prevede la RFC 6716 §3.2.
        var lunghezza = pcm.Length;
        var sub = SubFrameSizes.FirstOrDefault(s => lunghezza > s && lunghezza % s == 0);

        if (sub == 0 || pcm.Length / sub > 48)
        {
            LastFrameUnencodable = true;
            return [];
        }

        LastFrameUnencodable = false;

        var repacketizer = new OpusRepacketizer();
        var frames = new List<byte[]>();

        for (var offset = 0; offset < pcm.Length; offset += sub)
        {
            var length = encoder.Encode(pcm.Slice(offset, sub), sub, _encodeBuffer, _encodeBuffer.Length);
            frames.Add(_encodeBuffer.AsSpan(0, length).ToArray());
        }

        foreach (var frame in frames)
        {
            repacketizer.AddPacket(frame, 0, frame.Length);
        }

        var packet = new byte[frames.Sum(f => f.Length) + 16];
        var total = repacketizer.CreatePacket(packet, 0, packet.Length);
        return packet.AsSpan(0, total).ToArray();
    }

    private static OpusEncoder CreateEncoder()
    {
        // Il costruttore gestito e non la fabbrica di Concentus: la fabbrica cerca anche una
        // libreria nativa installata sul sistema, e un componente che si carica da solo da
        // una cartella che non controlliamo non è una cosa da lasciare decidere a lei.
#pragma warning disable CS0618 // Il costruttore e' sconsigliato a favore della fabbrica: vedi sopra.
        var encoder = new OpusEncoder(SampleRate, 1, OpusApplication.OPUS_APPLICATION_VOIP)
#pragma warning restore CS0618
        {
            Bitrate = Bitrate,
            SignalType = OpusSignal.OPUS_SIGNAL_VOICE,
            UseInbandFEC = true,
            PacketLossPercent = ExpectedLossPercent,
            UseDTX = false,
            UseVBR = true,
            Complexity = 5,
        };

        return encoder;
    }

    // -----------------------------------------------------------------------
    // Decodifica
    // -----------------------------------------------------------------------

    /// <summary>
    /// Decodifica un pacchetto conoscendone il numero di sequenza RTP.
    /// </summary>
    /// <param name="packet">Pacchetto Opus.</param>
    /// <param name="sequence">Numero di sequenza RTP, a 16 bit.</param>
    /// <returns>
    /// I campioni dei pacchetti persi ricostruiti, seguiti da quelli del pacchetto; vuoto
    /// se il pacchetto è arrivato dopo essere già stato ricostruito, o è un doppione.
    /// </returns>
    public short[] DecodeAfterSequence(byte[] packet, uint sequence)
    {
        var current = sequence & 0xFFFF;
        int lost;

        if (_lastSequence is not { } last)
        {
            lost = 0;
        }
        else
        {
            var delta = (current - last) & 0xFFFF;

            // Zero è un doppione; dalla metà in su è un numero più vecchio dell'ultimo, cioè
            // un pacchetto arrivato fuori ordine, che al suo posto è già stato ricostruito.
            if (delta == 0 || delta >= 0x8000)
            {
                Interlocked.Increment(ref _lateDropped);
                return [];
            }

            lost = (int)delta - 1;
        }

        _lastSequence = current;
        return DecodeCore(packet, lost);
    }

    /// <summary>
    /// Decodifica un pacchetto conoscendo solo il tempo trascorso dal precedente, secondo
    /// gli istanti RTP.
    /// </summary>
    /// <param name="packet">Pacchetto Opus.</param>
    /// <param name="elapsedMilliseconds">
    /// Millisecondi fra l'istante RTP del pacchetto precedente e quello di questo, come li
    /// calcola la libreria SIP. Un pacchetto più vecchio del precedente dà un numero
    /// enorme, perché la differenza è negativa e la libreria la tratta come senza segno.
    /// </param>
    /// <returns>Come <see cref="DecodeAfterSequence"/>.</returns>
    /// <remarks>
    /// È la strada che la libreria SIP in uso percorre davvero: consegna i pacchetti senza
    /// numero di sequenza, con la sola durata dal precedente. Un pacchetto perso si vede lo
    /// stesso, perché il successivo arriva con il doppio della durata: la prova di
    /// laboratorio di docs/ANALISI-CODEC-AUDIO.md lo ha verificato.
    /// </remarks>
    public short[] DecodeAfterElapsed(byte[] packet, uint elapsedMilliseconds)
    {
        int lost;

        if (_lastPacketSamples <= 0)
        {
            lost = 0;
        }
        else if (elapsedMilliseconds >= LateThresholdMilliseconds)
        {
            Interlocked.Increment(ref _lateDropped);
            return [];
        }
        else
        {
            var packetMilliseconds = _lastPacketSamples * 1000.0 / SampleRate;
            lost = Math.Max(0, (int)Math.Round(elapsedMilliseconds / packetMilliseconds) - 1);
        }

        return DecodeCore(packet, lost);
    }

    /// <summary>
    /// Oltre questa durata il tempo trascorso è una differenza negativa letta senza segno.
    /// </summary>
    /// <remarks>
    /// Metà dell'orologio RTP a 32 bit, in millisecondi a 48 kHz: dodici ore. Nessuna pausa
    /// di una chiamata dura tanto, e un pacchetto in ritardo di 20 ms ci arriva vicino a
    /// ventiquattro.
    /// </remarks>
    private const uint LateThresholdMilliseconds = (uint)(int.MaxValue / (SampleRate / 1000));

    /// <summary>Dimentica lo stato della ricezione: nuovo flusso, nuovo codec.</summary>
    public void ResetDecoder()
    {
        _decoder = null;
        _lastSequence = null;
        _lastPacketSamples = 0;
    }

    private short[] DecodeCore(byte[] packet, int lost)
    {
        var decoder = _decoder ??= CreateDecoder();
        var output = new List<short>(MaxPacketSamples);

        if (lost > MaxRecoveredPackets)
        {
            // Un buco così lungo non è una perdita: è un flusso che si è fermato e ripreso,
            // per un'attesa o una trasmissione discontinua. Riempirlo inventerebbe voce.
            Interlocked.Increment(ref _gapsNotRecovered);
            lost = 0;
        }

        if (lost > 0 && _lastPacketSamples > 0)
        {
            var frame = _lastPacketSamples;

            // Tutti tranne l'ultimo: la sola ricostruzione del decodificatore, che prolunga la
            // voce attenuandola.
            for (var i = 0; i < lost - 1; i++)
            {
                var concealed = decoder.Decode(ReadOnlySpan<byte>.Empty, _decodeBuffer, frame, false);
                if (concealed > 0) output.AddRange(_decodeBuffer.AsSpan(0, concealed).ToArray());
                Interlocked.Increment(ref _concealed);
            }

            // L'ultimo perso è quello di cui il pacchetto arrivato porta la copia ridotta. Se
            // la copia non c'è, il decodificatore ricostruisce come sopra.
            var recovered = decoder.Decode(packet, _decodeBuffer, frame, true);
            if (recovered > 0) output.AddRange(_decodeBuffer.AsSpan(0, recovered).ToArray());
            Interlocked.Increment(ref _recovered);
        }

        var samples = decoder.Decode(packet, _decodeBuffer, MaxPacketSamples, false);

        if (samples > 0)
        {
            output.AddRange(_decodeBuffer.AsSpan(0, samples).ToArray());
            _lastPacketSamples = samples;
        }

        Interlocked.Increment(ref _decoded);
        return [.. output];
    }

    private static OpusDecoder CreateDecoder()
    {
#pragma warning disable CS0618 // Vedi CreateEncoder: il costruttore gestito, non la fabbrica.
        return new OpusDecoder(SampleRate, 1);
#pragma warning restore CS0618
    }

    /// <summary>Descrizione della ricezione per la diagnostica.</summary>
    public string Describe() =>
        $"{PacketsDecoded} ricevuti, {PacketsRecovered} ricostruiti con la copia, "
        + $"{PacketsConcealed} ricostruiti senza copia, {LatePacketsDropped} arrivati in ritardo e scartati, "
        + $"{GapsNotRecovered} interruzioni del flusso lasciate in silenzio";
}
