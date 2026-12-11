using System.IO;
using BlindPhone.Accessibility;
using BlindPhone.Audio;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using Microsoft.Extensions.Logging;
using NAudio.Wave;

namespace BlindPhone.App;

/// <summary>
/// Prepara la musica e il messaggio che il cliente in attesa del collega sente.
/// </summary>
/// <remarks>
/// <para>
/// <b>La musica</b> è quella di BlindPhone, generata dal programma e quindi senza diritti
/// d'autore (vedi <see cref="HoldMusicSynth"/>), oppure un file WAV indicato dal tecnico.
/// Un file che non si legge non lascia il cliente nel silenzio: si torna alla melodia di
/// BlindPhone, e il registro dice perché.
/// </para>
/// <para>
/// <b>Il messaggio</b> lo legge la stessa voce degli avvisi per l'interlocutore.
/// </para>
/// <para>
/// Musica e messaggio si preparano una volta e si tengono finché le impostazioni non
/// cambiano: sintetizzare la frase a ogni cliente vorrebbe dire un secondo di attesa in
/// più ogni volta, proprio nel momento in cui l'operatore ha premuto il tasto.
/// </para>
/// </remarks>
public sealed class HoldAudioSource : IHoldAudioSource
{
    // Dieci minuti di musica bastano: oltre, un file sbagliato riempirebbe la memoria.
    private const int MaxMusicSeconds = 600;

    private readonly RemoteVoice _voice;
    private readonly ILogger<HoldAudioSource> _log;
    private readonly Lock _gate = new();

    private (string Path, DateTime Written, short[] Pcm, int Rate)? _music;
    private (string Text, short[] Pcm)? _message;

    /// <summary>Crea la sorgente.</summary>
    /// <param name="voice">Voce degli avvisi per l'interlocutore.</param>
    /// <param name="logger">Registro diagnostico.</param>
    public HoldAudioSource(RemoteVoice voice, ILogger<HoldAudioSource> logger)
    {
        _voice = voice;
        _log = logger;
    }

    /// <inheritdoc />
    public HoldAudio Build(ColleagueWaitOptions options)
    {
        var (music, rate) = Music(options.MusicFile);
        var message = Message(options.Message);

        return new HoldAudio(music, rate, message.Length > 0 ? message : null, RemoteVoice.SampleRate, options.MessageInterval);
    }

    /// <inheritdoc />
    public (short[] Pcm, int SampleRate)? RenderSpeech(string text)
    {
        var pcm = _voice.Render(text, logText: false);
        return pcm.Length == 0 ? null : (pcm, RemoteVoice.SampleRate);
    }

    private short[] Message(string text)
    {
        lock (_gate)
        {
            if (_message is { } cached && cached.Text == text) return cached.Pcm;
        }

        var pcm = _voice.Render(text);

        lock (_gate) _message = (text, pcm);
        return pcm;
    }

    private (short[] Pcm, int Rate) Music(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return (HoldMusicSynth.Loop, HoldMusicSynth.SampleRate);

        try
        {
            var written = File.GetLastWriteTimeUtc(path);

            lock (_gate)
            {
                if (_music is { } cached && cached.Path == path && cached.Written == written)
                    return (cached.Pcm, cached.Rate);
            }

            var (pcm, rate) = ReadWave(path);

            lock (_gate) _music = (path, written, pcm, rate);
            _log.LogInformation("Musica d'attesa letta dal file: {Secondi} secondi a {Rate} Hz", pcm.Length / rate, rate);
            return (pcm, rate);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Musica d'attesa non leggibile, si usa quella di BlindPhone");
            return (HoldMusicSynth.Loop, HoldMusicSynth.SampleRate);
        }
    }

    /// <summary>Legge un WAV e lo porta a monofonico, 16 bit, alla sua frequenza.</summary>
    internal static (short[] Pcm, int Rate) ReadWave(string path)
    {
        using var reader = new AudioFileReader(path);
        var channels = reader.WaveFormat.Channels;
        var rate = reader.WaveFormat.SampleRate;

        var max = (long)MaxMusicSeconds * rate;
        var samples = new List<short>((int)Math.Min(max, reader.Length / 4 / Math.Max(1, channels)));
        var buffer = new float[rate * channels];

        ISampleProvider provider = reader;

        int read;
        while (samples.Count < max && (read = provider.Read(buffer.AsSpan())) > 0)
        {
            for (var i = 0; i + channels <= read && samples.Count < max; i += channels)
            {
                var sum = 0f;
                for (var c = 0; c < channels; c++) sum += buffer[i + c];
                samples.Add((short)Math.Clamp(sum / channels * 32767f, short.MinValue, short.MaxValue));
            }
        }

        if (samples.Count < rate / 2) throw new InvalidDataException("Il file contiene meno di mezzo secondo di audio");
        return ([.. samples], rate);
    }
}
