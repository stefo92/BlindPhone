namespace BlindPhone.Audio;

/// <summary>
/// La musica d'attesa di BlindPhone, generata dal programma.
/// </summary>
/// <remarks>
/// <para>
/// <b>Perché generata.</b> Un brano registrato porta con sé i diritti d'autore, e un
/// ente pubblico che fa sentire musica ai cittadini in attesa deve poter dire da dove
/// viene. Una melodia scritta qui, nota per nota, non ha questo problema; chi vuole un
/// brano suo lo indica nelle impostazioni.
/// </para>
/// <para>
/// <b>Com'è fatta.</b> Un giro di quattro accordi (do, la minore, fa, sol), due secondi
/// ciascuno, suonati ad arpeggio con un attacco morbido e una coda che si spegne, sopra
/// un accordo tenuto molto più piano. Le note stanno fra 170 e 530 Hz, dove anche il
/// codec a banda stretta le passa senza deformarle. Il volume è moderato: in cuffia il
/// cliente non deve abbassare.
/// </para>
/// <para>
/// Ogni nota si spegne del tutto prima della fine del giro, così il ciclo si ripete
/// senza scatti.
/// </para>
/// </remarks>
public static class HoldMusicSynth
{
    /// <summary>Frequenza di campionamento della musica generata.</summary>
    public const int SampleRate = 16000;

    private const double ChordSeconds = 2.0;
    private const int NotesPerChord = 8;

    // Accordi in Hz: basso, terza, quinta, ottava.
    private static readonly double[][] Chords =
    [
        [261.63, 329.63, 392.00, 523.25], // do
        [220.00, 261.63, 329.63, 440.00], // la minore
        [174.61, 220.00, 261.63, 349.23], // fa
        [196.00, 246.94, 293.66, 392.00], // sol
    ];

    // L'ordine delle note dentro l'accordo: sale e ridiscende.
    private static readonly int[] Pattern = [0, 1, 2, 3, 2, 1, 2, 1];

    private static readonly Lazy<short[]> Cached = new(Generate);

    /// <summary>Il giro completo, sedici secondi a <see cref="SampleRate"/> Hz, da ripetere in ciclo.</summary>
    public static short[] Loop => Cached.Value;

    private static short[] Generate()
    {
        var chordSamples = (int)(ChordSeconds * SampleRate);
        var noteSamples = chordSamples / NotesPerChord;
        var total = chordSamples * Chords.Length;
        var mix = new double[total];

        for (var c = 0; c < Chords.Length; c++)
        {
            var chord = Chords[c];
            var chordStart = c * chordSamples;

            // L'arpeggio: ogni nota suona un po' più a lungo del suo turno, e si spegne
            // dolcemente sotto la successiva.
            for (var n = 0; n < NotesPerChord; n++)
            {
                var frequency = chord[Pattern[n]];
                var start = chordStart + n * noteSamples;
                var length = Math.Min((int)(noteSamples * 2.2), total - start);
                AddNote(mix, start, length, frequency, 0.16);
            }

            // L'accordo tenuto, piano: basso e quinta per tutta la durata.
            AddNote(mix, chordStart, chordSamples, chord[0] / 2, 0.05);
            AddNote(mix, chordStart, chordSamples, chord[2] / 2, 0.035);
        }

        var pcm = new short[total];
        for (var i = 0; i < total; i++)
        {
            pcm[i] = (short)Math.Clamp(mix[i] * 32767, short.MinValue, short.MaxValue);
        }

        return pcm;
    }

    private static void AddNote(double[] mix, int start, int length, double frequency, double amplitude)
    {
        if (length <= 0) return;

        var attack = Math.Min(length / 4, SampleRate / 50);

        for (var i = 0; i < length; i++)
        {
            // Attacco di venti millisecondi e coda esponenziale che arriva a zero alla
            // fine della nota: nessuno scatto né all'inizio né alla fine.
            var envelope = i < attack
                ? (double)i / attack
                : Math.Exp(-3.0 * (i - attack) / (length - attack)) * (1 - (double)(i - attack) / (length - attack));

            var t = (double)i / SampleRate;
            var tone = Math.Sin(2 * Math.PI * frequency * t)
                       + 0.25 * Math.Sin(2 * Math.PI * frequency * 2 * t);

            mix[start + i] += amplitude * envelope * tone;
        }
    }
}
