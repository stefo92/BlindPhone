using BlindPhone.Core.Domain;

namespace BlindPhone.Audio;

/// <summary>
/// Il lettore che un cliente in attesa sente al posto dell'operatore: musica in ciclo
/// e, subito e poi a ogni intervallo, il messaggio.
/// </summary>
/// <remarks>
/// <para>
/// Il messaggio prende il posto della musica invece di sovrapporsi: una voce sopra la
/// musica, in un canale telefonico a banda stretta, non si capisce. Finito il messaggio
/// la musica riprende da dove si era fermata.
/// </para>
/// <para>
/// Tutto si porta alla frequenza del codec una volta sola, alla creazione: il lettore
/// gira cinquanta volte al secondo per tutta l'attesa, e ricampionare a ogni pacchetto
/// sarebbe lavoro buttato.
/// </para>
/// </remarks>
public sealed class HoldAudioPlayer
{
    private readonly short[] _music;
    private readonly short[]? _message;
    private readonly long _messageEvery;

    private int _musicPosition;
    private int _messagePosition;
    private bool _speaking;
    private long _sinceMessage;

    /// <summary>Prepara il lettore alla frequenza del codec.</summary>
    /// <param name="audio">Musica e messaggio.</param>
    /// <param name="rate">Frequenza di campionamento del codec.</param>
    public HoldAudioPlayer(HoldAudio audio, int rate)
    {
        Rate = rate;

        var music = audio.Music.Length > 0 && audio.MusicRate > 0
            ? Resample(audio.Music, audio.MusicRate, rate)
            : [];

        // Senza musica si manda comunque un segnale debolissimo e non silenzio digitale:
        // alcuni apparati di rete chiudono le chiamate mute.
        _music = music.Length > 0 ? music : ComfortNoise(rate);

        _message = audio.Message is { Length: > 0 } message && audio.MessageRate > 0
            ? Resample(message, audio.MessageRate, rate)
            : null;

        var interval = (long)(Math.Max(5, audio.MessageInterval.TotalSeconds) * rate);
        _messageEvery = _message is null ? long.MaxValue : Math.Max(interval, _message.Length + rate);

        // Il messaggio si sente subito: il cliente deve sapere che cosa sta succedendo
        // prima di chiedersi se la chiamata è caduta.
        _speaking = _message is not null;
    }

    /// <summary>Frequenza a cui il lettore produce i campioni.</summary>
    public int Rate { get; }

    /// <summary>Riempie un pacchetto con i campioni successivi.</summary>
    /// <param name="frame">Pacchetto da riempire.</param>
    public void Fill(Span<short> frame)
    {
        for (var i = 0; i < frame.Length; i++)
        {
            if (_speaking && _message is { } message)
            {
                frame[i] = message[_messagePosition++];

                if (_messagePosition >= message.Length)
                {
                    _messagePosition = 0;
                    _speaking = false;
                }
            }
            else
            {
                frame[i] = _music[_musicPosition++];
                if (_musicPosition >= _music.Length) _musicPosition = 0;
            }

            if (++_sinceMessage >= _messageEvery)
            {
                _sinceMessage = 0;
                _speaking = true;
                _messagePosition = 0;
            }
        }
    }

    /// <summary>Riporta i campioni a un'altra frequenza.</summary>
    /// <param name="pcm">Campioni.</param>
    /// <param name="from">Frequenza di partenza.</param>
    /// <param name="to">Frequenza di arrivo.</param>
    public static short[] Resample(short[] pcm, int from, int to)
    {
        if (from == to || pcm.Length == 0) return pcm;

        var resampler = new NAudio.Dsp.WdlResampler();
        resampler.SetMode(true, 2, true, 128);
        resampler.SetFilterParms();
        resampler.SetFeedMode(true);
        resampler.SetRates(from, to);

        var wanted = (int)((long)pcm.Length * to / from) + 64;
        var output = new float[wanted];

        var needed = resampler.ResamplePrepare(pcm.Length, 1, out var input);
        var supplied = Math.Min(needed, pcm.Length);

        for (var i = 0; i < supplied; i++) input[i] = pcm[i] / 32768f;

        var produced = resampler.ResampleOut(output, supplied, wanted, 1);
        var result = new short[produced];

        for (var i = 0; i < produced; i++)
        {
            result[i] = (short)Math.Clamp(output[i] * 32767f, short.MinValue, short.MaxValue);
        }

        return result;
    }

    private static short[] ComfortNoise(int rate)
    {
        var random = new Random(425);
        var noise = new short[rate];
        for (var i = 0; i < noise.Length; i++) noise[i] = (short)random.Next(-24, 25);
        return noise;
    }
}
