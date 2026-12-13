using NAudio.Wave;

namespace BlindPhone.Audio;

/// <summary>
/// Un file audio letto una volta e tenuto in memoria, pronto da suonare quante volte
/// serve.
/// </summary>
/// <remarks>
/// <para>
/// <b>Serve alla suoneria personalizzata.</b> Prima il file si riapriva dal disco a
/// ogni squillo, e lo squillo dipendeva da quello che succedeva al disco in quel
/// momento: un antivirus che lo stava esaminando, una cartella sincronizzata con
/// OneDrive che lo teneva solo nel cloud, una chiavetta tolta. Se il file mancava
/// suonava la suoneria sintetizzata, con un altro suono e un altro volume; se c'era
/// ma non si apriva, lo squillo restava muto. Adesso il file si legge all'avvio e a
/// ogni salvataggio delle impostazioni, e gli squilli suonano dalla memoria.
/// </para>
/// <para>
/// Il suono si tiene <b>monofonico</b>, come lo suonava già la riproduzione da file: il
/// posizionamento stereo lo decide chi lo suona.
/// </para>
/// </remarks>
public sealed class SuonoInMemoria
{
    /// <summary>
    /// La durata massima tenuta in memoria. Il resto del file non si suona.
    /// </summary>
    /// <remarks>
    /// Una suoneria di trenta secondi suona una volta ogni trentaquattro: è già più
    /// lunga di qualunque tempo di squillo ragionevole. Il limite protegge la memoria
    /// da un file scelto per sbaglio, come un brano intero: un minuto a 48 kHz
    /// occuperebbe più di undici megabyte.
    /// </remarks>
    public static readonly TimeSpan DurataMassima = TimeSpan.FromSeconds(30);

    private readonly float[] _campioni;

    private SuonoInMemoria(string percorso, float[] campioni, int frequenza, bool troncato)
    {
        Percorso = percorso;
        _campioni = campioni;
        Frequenza = frequenza;
        Troncato = troncato;
    }

    /// <summary>Il file da cui è stato letto.</summary>
    public string Percorso { get; }

    /// <summary>Frequenza di campionamento del file, in hertz.</summary>
    public int Frequenza { get; }

    /// <summary>Quanto dura il suono tenuto in memoria.</summary>
    public TimeSpan Durata => TimeSpan.FromSeconds((double)_campioni.Length / Frequenza);

    /// <summary>Se il file era più lungo di <see cref="DurataMassima"/> ed è stato tagliato.</summary>
    public bool Troncato { get; }

    /// <summary>Legge un file audio e lo tiene in memoria.</summary>
    /// <param name="percorso">File da leggere: WAV, MP3, AIFF, o un formato che Windows sa leggere.</param>
    /// <param name="durataMassima">Oltre questa durata il file si taglia. Di partenza <see cref="DurataMassima"/>.</param>
    /// <param name="guadagnoDb">
    /// Di quanto alzare o abbassare il suono, in decibel. Serve a portare allo stesso
    /// livello le suonerie installate con il programma; un file dell'operatore suona
    /// com'è, a zero.
    /// </param>
    /// <returns>Il suono pronto da suonare.</returns>
    /// <exception cref="InvalidDataException">Il file non contiene audio.</exception>
    /// <remarks>
    /// Qualunque altro errore — file che non si apre, formato che non si sa leggere —
    /// arriva a chi chiama così com'è: è chi chiama che sa dire all'operatore che cosa
    /// fare.
    /// </remarks>
    public static SuonoInMemoria Carica(string percorso, TimeSpan? durataMassima = null, double guadagnoDb = 0)
    {
        var guadagno = (float)Math.Pow(10, guadagnoDb / 20);

        using var lettore = new AudioFileReader(percorso);

        var canali = lettore.WaveFormat.Channels;
        var frequenza = lettore.WaveFormat.SampleRate;
        var massimo = (int)Math.Min(int.MaxValue / 2, frequenza * (durataMassima ?? DurataMassima).TotalSeconds);

        var mono = new List<float>(Math.Min(massimo, frequenza * 10));
        // Un decimo di secondo alla volta, in un numero intero di campioni per canale.
        var blocco = new float[Math.Max(1, frequenza / 10) * canali];
        var troncato = false;

        while (true)
        {
            var letti = lettore.Read(blocco.AsSpan());
            if (letti <= 0) break;

            // Le uscite si mediano, come faceva la riproduzione da file: un file stereo
            // suona alla stessa altezza di uno monofonico.
            for (var i = 0; i + canali <= letti; i += canali)
            {
                if (mono.Count >= massimo)
                {
                    troncato = true;
                    break;
                }

                var somma = 0f;
                for (var c = 0; c < canali; c++) somma += blocco[i + c];
                mono.Add(Math.Clamp(somma / canali * guadagno, -1f, 1f));
            }

            if (troncato) break;
        }

        if (mono.Count == 0)
        {
            throw new InvalidDataException("Il file non contiene audio");
        }

        return new SuonoInMemoria(percorso, [.. mono], frequenza, troncato);
    }

    /// <summary>Un lettore nuovo, dall'inizio del suono.</summary>
    /// <remarks>Ogni squillo ne prende uno suo: due squilli non si contendono la posizione.</remarks>
    public ISampleProvider NuovoLettore() => new Lettore(_campioni, Frequenza);

    /// <summary>Legge il suono in memoria dall'inizio alla fine, una volta.</summary>
    internal sealed class Lettore(float[] campioni, int frequenza) : ISampleProvider
    {
        private int _posizione;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(frequenza, 1);

        public int Read(Span<float> buffer)
        {
            var quanti = Math.Min(buffer.Length, campioni.Length - _posizione);

            // Zero significa "flusso finito": va detto solo quando non c'e' davvero
            // piu' niente da suonare.
            if (quanti <= 0) return 0;

            campioni.AsSpan(_posizione, quanti).CopyTo(buffer);
            _posizione += quanti;

            // Come per i toni sintetizzati: un pacchetto finale piu' corto del
            // richiesto fa suonare a WASAPI memoria non inizializzata, cioe' uno
            // schiocco alla fine di ogni squillo. Il resto si riempie di silenzio.
            buffer[quanti..].Clear();
            return buffer.Length;
        }
    }
}
