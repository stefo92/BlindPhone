using BlindPhone.Audio;
using SIPSorcery.Media;
using SIPSorceryMedia.Abstractions;

namespace BlindPhone.Telephony;

/// <summary>
/// I codec della conversazione: quelli della libreria SIP, più Opus di BlindPhone.
/// </summary>
/// <remarks>
/// <para>
/// G.711, G.722 e G.729 restano al codificatore di SIPSorcery, esattamente come prima.
/// Opus passa da <see cref="OpusVoiceCodec"/>, che regola la velocità e ricostruisce i
/// pacchetti persi. La libreria serve comunque anche per Opus, ma solo per l'elenco dei
/// formati: è lei a dichiararlo nella descrizione di sessione (<c>opus/48000/2</c>, tipo
/// 111, <c>useinbandfec=1</c>), come la RFC 7587 chiede.
/// </para>
/// <para>
/// <b>Opus compare fra i formati, ma si offre solo se l'account lo ha attivo:</b> il motore
/// filtra i formati con l'ordine dei codec dell'account, e nessun account ha Opus finché
/// qualcuno non lo accende.
/// </para>
/// <para>
/// Un'istanza per direzione, come il codificatore della libreria che sostituisce: i codec
/// con uno stato interno non tollerano di essere condivisi fra due thread.
/// </para>
/// </remarks>
public sealed class VoiceCodecs : IAudioEncoder, IPacketRecoveryDecoder
{
    private readonly AudioEncoder _library = new(includeLinearFormats: false, includeOpus: true);
    private OpusVoiceCodec? _opus;

    /// <summary>Il codec Opus, creato al primo uso.</summary>
    private OpusVoiceCodec Opus => _opus ??= new OpusVoiceCodec();

    /// <inheritdoc />
    public List<AudioFormat> SupportedFormats => _library.SupportedFormats;

    /// <inheritdoc />
    public byte[] EncodeAudio(short[] pcm, AudioFormat format)
        => IsOpus(format) ? Opus.Encode(pcm) : _library.EncodeAudio(pcm, format);

    /// <inheritdoc />
    /// <remarks>
    /// Per Opus senza informazioni sul pacchetto precedente: è la strada di chi decodifica
    /// un pacchetto alla volta, e non ricostruisce niente.
    /// </remarks>
    public short[] DecodeAudio(byte[] encodedSample, AudioFormat format)
        => IsOpus(format) ? Opus.DecodeAfterElapsed(encodedSample, 0) : _library.DecodeAudio(encodedSample, format);

    /// <inheritdoc />
    public bool Recovers(AudioFormat format) => IsOpus(format);

    /// <inheritdoc />
    public short[] DecodeAfterSequence(byte[] payload, AudioFormat format, uint sequence)
        => IsOpus(format) ? Opus.DecodeAfterSequence(payload, sequence) : _library.DecodeAudio(payload, format);

    /// <inheritdoc />
    public short[] DecodeAfterElapsed(byte[] payload, AudioFormat format, uint elapsedMilliseconds)
        => IsOpus(format) ? Opus.DecodeAfterElapsed(payload, elapsedMilliseconds) : _library.DecodeAudio(payload, format);

    /// <inheritdoc />
    public void ResetRecovery() => _opus?.ResetDecoder();

    /// <inheritdoc />
    public string? DescribeRecovery() => _opus is { PacketsDecoded: > 0 } opus ? opus.Describe() : null;

    /// <summary>Se l'ultimo pacchetto Opus da trasmettere aveva una durata non codificabile.</summary>
    public bool LastOpusFrameUnencodable => _opus?.LastFrameUnencodable == true;

    private static bool IsOpus(AudioFormat format) => format.Codec == AudioCodecsEnum.OPUS;
}
