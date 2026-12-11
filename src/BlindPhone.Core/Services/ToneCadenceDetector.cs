using BlindPhone.Core.Domain;

namespace BlindPhone.Core.Services;

/// <summary>
/// Riconosce nell'audio che arriva dalla linea il tono di occupato e quello di libero.
/// </summary>
/// <remarks>
/// <para>
/// <b>Perché serve.</b> Non tutti i centralini dicono «occupato» con una risposta SIP:
/// gli interni di un'altra centrale, raggiunti attraverso una linea, rispondono con un
/// tono nell'audio e basta. Per quegli interni l'unico modo di sapere se il collega si
/// è liberato è ascoltare.
/// </para>
/// <para>
/// <b>Come.</b> L'audio si taglia in blocchi da 20 millisecondi. Per ciascuno l'algoritmo
/// di Goertzel misura quanta parte dell'energia sta a 425 Hz: se è la maggior parte, e
/// l'audio non è silenzio, il blocco è «tono acceso». Le sequenze di blocchi accesi e
/// spenti danno la cadenza, che si confronta con quelle configurate con una tolleranza
/// del 40%: le centrali non sono precise, e un pacchetto perso accorcia un segmento.
/// </para>
/// <para>
/// La classe è pura e non tocca l'audio della postazione: si chiama dal thread che
/// decodifica, un blocco alla volta, e non è pensata per thread diversi insieme.
/// </para>
/// </remarks>
public sealed class ToneCadenceDetector
{
    private const double Frequency = 425;
    private const double BlockSeconds = 0.02;
    private const double Tolerance = 0.4;

    // Sotto questa ampiezza media il blocco e' silenzio, qualunque sia la sua frequenza:
    // il rumore di fondo di una linea muta non deve sembrare un tono.
    private const double MinimumRms = 60;

    // Quota dell'energia che deve stare a 425 Hz perche' il blocco conti come tono.
    private const double MinimumToneShare = 0.45;

    private readonly ToneCadence _busy;
    private readonly ToneCadence _ringback;
    private readonly List<(bool On, double Seconds)> _segments = [];

    private int _sampleRate;
    private int _blockSize;
    private double _coefficient;
    private short[] _block = [];
    private int _filled;

    private bool _currentOn;
    private int _currentBlocks;

    /// <summary>Crea il riconoscitore con le cadenze date.</summary>
    /// <param name="busy">Cadenza dell'occupato.</param>
    /// <param name="ringback">Cadenza del libero.</param>
    public ToneCadenceDetector(ToneCadence busy, ToneCadence ringback)
    {
        _busy = busy;
        _ringback = ringback;
    }

    /// <summary>L'ultimo tono riconosciuto; <see cref="InBandTone.None"/> finché non ce n'è uno.</summary>
    public InBandTone Detected { get; private set; }

    /// <summary>
    /// Aggiunge campioni e restituisce il tono riconosciuto, se proprio con questi
    /// campioni è cambiato; altrimenti <see cref="InBandTone.None"/>.
    /// </summary>
    /// <param name="pcm">Campioni a 16 bit, monofonici.</param>
    /// <param name="sampleRate">Frequenza di campionamento.</param>
    public InBandTone Feed(ReadOnlySpan<short> pcm, int sampleRate)
    {
        if (sampleRate <= 0 || pcm.IsEmpty) return InBandTone.None;
        if (sampleRate != _sampleRate) Configure(sampleRate);

        var changed = InBandTone.None;

        foreach (var sample in pcm)
        {
            _block[_filled++] = sample;
            if (_filled < _blockSize) continue;

            _filled = 0;
            var result = ProcessBlock(IsToneBlock(_block));
            if (result != InBandTone.None) changed = result;
        }

        return changed;
    }

    private void Configure(int sampleRate)
    {
        _sampleRate = sampleRate;
        _blockSize = Math.Max(16, (int)Math.Round(sampleRate * BlockSeconds));
        _coefficient = 2 * Math.Cos(2 * Math.PI * Frequency / sampleRate);
        _block = new short[_blockSize];
        _filled = 0;
        _segments.Clear();
        _currentBlocks = 0;
        _currentOn = false;
    }

    /// <summary>Goertzel a 425 Hz, confrontato con l'energia totale del blocco.</summary>
    private bool IsToneBlock(short[] block)
    {
        double s1 = 0, s2 = 0, energy = 0;

        foreach (var x in block)
        {
            var s0 = x + _coefficient * s1 - s2;
            s2 = s1;
            s1 = s0;
            energy += (double)x * x;
        }

        var n = block.Length;
        if (energy <= 0) return false;
        if (Math.Sqrt(energy / n) < MinimumRms) return false;

        var power = s1 * s1 + s2 * s2 - _coefficient * s1 * s2;

        // Per una sinusoide pura di N campioni la potenza di Goertzel vale energia * N / 2:
        // il rapporto e' 1 per un tono pulito e scende verso 0 per la voce o il rumore.
        var share = power / (energy * n / 2);
        return share >= MinimumToneShare;
    }

    private InBandTone ProcessBlock(bool on)
    {
        if (on == _currentOn || _currentBlocks == 0)
        {
            _currentOn = on;
            _currentBlocks++;

            // Una pausa lunga dopo un secondo di tono e' gia' il libero: non serve
            // aspettare la fine dei quattro secondi per dirlo.
            if (!on) return Classify(pending: _currentBlocks * BlockSeconds);
            return InBandTone.None;
        }

        _segments.Add((_currentOn, _currentBlocks * BlockSeconds));
        if (_segments.Count > 8) _segments.RemoveAt(0);

        _currentOn = on;
        _currentBlocks = 1;

        return Classify(pending: null);
    }

    private InBandTone Classify(double? pending)
    {
        var tone = Recognize(pending);
        if (tone == InBandTone.None || tone == Detected) return InBandTone.None;

        Detected = tone;
        return tone;
    }

    private InBandTone Recognize(double? pendingOff)
    {
        // Libero: un segmento acceso di circa un secondo seguito da una pausa lunga,
        // finita o ancora in corso.
        if (pendingOff is { } off && _segments.Count >= 1)
        {
            var last = _segments[^1];
            if (last.On && Near(last.Seconds, _ringback.On) && off >= Math.Min(1.5, _ringback.Off * (1 - Tolerance)))
                return InBandTone.Ringback;
        }

        if (pendingOff is not null) return InBandTone.None;

        // Occupato: almeno due cicli completi acceso e spento con la cadenza giusta.
        // L'ultimo segmento chiuso e' spento quando si e' appena acceso un nuovo tono.
        if (_segments.Count >= 4)
        {
            var recent = _segments.TakeLast(4).ToArray();
            var matches = recent.All(s => s.On
                ? Near(s.Seconds, _busy.On)
                : Near(s.Seconds, _busy.Off));

            if (matches && recent[0].On != recent[1].On) return InBandTone.Busy;
        }

        return InBandTone.None;
    }

    private static bool Near(double measured, double nominal)
        => Math.Abs(measured - nominal) <= nominal * Tolerance + BlockSeconds;
}
