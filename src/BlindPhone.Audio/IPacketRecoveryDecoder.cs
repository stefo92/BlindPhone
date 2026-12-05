using SIPSorceryMedia.Abstractions;

namespace BlindPhone.Audio;

/// <summary>
/// Un decodificatore che, per alcuni codec, ricostruisce i pacchetti persi prima di quello
/// arrivato.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="SipAudioEndPoint"/> lo usa quando il decodificatore che riceve lo implementa
/// e dice di saper ricostruire il codec negoziato. Per tutti gli altri codec, e per i
/// decodificatori che non lo implementano, si decodifica come sempre, un pacchetto alla
/// volta, e un pacchetto perso resta silenzio.
/// </para>
/// <para>
/// Sta qui e non accanto al codec perché il percorso audio non deve sapere quale libreria
/// lo implementa: oggi è Opus su Concentus, nel progetto della telefonia.
/// </para>
/// </remarks>
public interface IPacketRecoveryDecoder
{
    /// <summary>Se per questo formato si sanno ricostruire i pacchetti persi.</summary>
    /// <param name="format">Formato negoziato per la ricezione.</param>
    bool Recovers(AudioFormat format);

    /// <summary>Decodifica conoscendo il numero di sequenza RTP del pacchetto.</summary>
    /// <param name="payload">Contenuto del pacchetto.</param>
    /// <param name="format">Formato negoziato per la ricezione.</param>
    /// <param name="sequence">Numero di sequenza RTP.</param>
    /// <returns>
    /// I campioni dei pacchetti persi ricostruiti seguiti da quelli del pacchetto, oppure
    /// vuoto se il pacchetto è un doppione o è arrivato dopo essere già stato ricostruito.
    /// </returns>
    short[] DecodeAfterSequence(byte[] payload, AudioFormat format, uint sequence);

    /// <summary>Decodifica conoscendo il tempo trascorso dal pacchetto precedente.</summary>
    /// <param name="payload">Contenuto del pacchetto.</param>
    /// <param name="format">Formato negoziato per la ricezione.</param>
    /// <param name="elapsedMilliseconds">Millisecondi dal pacchetto precedente, secondo gli istanti RTP.</param>
    /// <returns>Come <see cref="DecodeAfterSequence"/>.</returns>
    short[] DecodeAfterElapsed(byte[] payload, AudioFormat format, uint elapsedMilliseconds);

    /// <summary>Dimentica lo stato della ricezione, per un flusso o un codec nuovi.</summary>
    void ResetRecovery();

    /// <summary>Descrizione della ricezione per la diagnostica, oppure <c>null</c> se non è mai servita.</summary>
    string? DescribeRecovery();
}
