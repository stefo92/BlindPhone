using BlindPhone.Core.Abstractions;

namespace BlindPhone.App;

/// <summary>
/// Il commento che il pannello legge sotto il cursore del guadagno del microfono.
/// </summary>
/// <remarks>
/// <para>
/// <b>Non contiene il numero, di proposito.</b> Il valore lo dice già lo screen reader
/// sul cursore, a ogni pressione della freccia; il commento sta in un'area dinamica che
/// parla quando il suo testo cambia. Se ci fosse il numero cambierebbe a ogni pressione,
/// e ogni pressione verrebbe letta due volte. Così parla solo quando cambia qualcosa che
/// vale la pena sentire: lo zero attraversato, il controllo automatico acceso o spento,
/// un microfono diverso.
/// </para>
/// <para>
/// <b>Dice anche quello che il cursore non può fare.</b> Un microfono silenziato o
/// tenuto basso in Windows non si recupera bene da qui: il guadagno di BlindPhone alza
/// la voce ma anche il fruscio, e non ridà niente a un microfono muto. Chi si sente dire
/// «mi senti piano» deve sapere dove guardare prima.
/// </para>
/// </remarks>
internal static class CommentoGuadagnoMicrofono
{
    /// <summary>Compone il commento.</summary>
    /// <param name="guadagnoDb">Il valore del cursore, in decibel.</param>
    /// <param name="controlloAutomatico">Se la casella del controllo automatico del livello è spuntata.</param>
    /// <param name="windows">Livello e muto del microfono scelto in Windows, se si sono potuti leggere.</param>
    internal static string Testo(double guadagnoDb, bool controlloAutomatico, CaptureSystemLevel? windows)
    {
        var parti = new List<string>(3)
        {
            guadagnoDb switch
            {
                > 0 => "La voce che trasmetti viene alzata, e con lei il rumore di fondo. I picchi vengono contenuti, così non gracchiano.",
                < 0 => "La voce che trasmetti viene abbassata.",
                _ => "La voce che trasmetti passa com'è.",
            },
        };

        if (controlloAutomatico && guadagnoDb != 0)
        {
            parti.Add("Il controllo automatico del livello è acceso: il livello finale lo decide lui, e il cursore conta poco.");
        }

        if (windows is { IsMuted: true })
        {
            parti.Add("Attenzione: in Windows questo microfono è silenziato, e l'interlocutore non ti sente. Riattivalo dalle impostazioni audio di Windows.");
        }
        else if (windows is { NeedsAttention: true } basso)
        {
            parti.Add($"In Windows questo microfono è al {basso.Percent} per cento: se ti sentono piano, alzalo prima lì, dalle impostazioni audio di Windows.");
        }

        return string.Join(" ", parti);
    }
}
