using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Domain;
using Microsoft.Extensions.Logging;

namespace BlindPhone.Infrastructure;

/// <summary>
/// Porta la configurazione audio dentro il motore che suona.
/// </summary>
/// <remarks>
/// <para>
/// <b>Il difetto che questa classe corregge.</b> Le quattro vie audio — microfono,
/// conversazione, suoneria, annunci — erano configurabili, salvate correttamente nel
/// file e mostrate correttamente nel pannello, ma <b>non venivano mai applicate</b>:
/// nessuno chiamava <c>AssignDevice</c> all'avvio. Il motore, non avendo alcuna
/// assegnazione, ricadeva sul dispositivo di comunicazione predefinito di Windows per
/// ogni via, e tutto finiva nello stesso posto.
/// </para>
/// <para>
/// Il sintomo era perfettamente coerente e per questo difficile da attribuire alla
/// configurazione: l'operatore impostava gli altoparlanti per la suoneria, salvava,
/// riavviava, e continuava a sentire tutto in cuffia. Il pannello mostrava la scelta
/// giusta, il file la conteneva, e il suono usciva dalla parte sbagliata.
/// </para>
/// <para>
/// Anche i volumi per via erano nella stessa condizione: <c>SetVolume</c> non veniva
/// invocato da nessuno, quindi il volume della suoneria configurato all'ottanta per
/// cento non aveva alcun effetto.
/// </para>
/// </remarks>
public static class AudioSettingsApplier
{
    /// <summary>
    /// Assegna dispositivi e volumi delle quattro vie.
    /// </summary>
    /// <param name="audio">Motore audio.</param>
    /// <param name="settings">Configurazione da applicare.</param>
    /// <param name="log">Log diagnostico.</param>
    /// <remarks>
    /// Da richiamare all'avvio e a ogni salvataggio: il cambio di dispositivo è una
    /// delle poche impostazioni che l'operatore prova subito dopo averla cambiata, e
    /// chiedergli un riavvio per sentirne l'effetto significa fargli credere che non
    /// funzioni.
    /// </remarks>
    public static void Apply(IAudioEngine audio, AppSettings settings, ILogger? log = null)
    {
        // IL MICROFONO NON HA UN VOLUME DI VIA, MA UN GUADAGNO.
        //
        // Il campo Volume di settings.Microphone esiste nel file da sempre, ma la
        // cattura non l'ha mai letto, e andava solo da 0 a 1: poteva soltanto
        // abbassare. Il livello della voce trasmessa e' il guadagno in decibel
        // dell'elaborazione del microfono, che passa da SetMicrophoneProcessing qui
        // sotto. Il vecchio campo resta ignorato, e il registro smette di dichiarare un
        // «volume 100 %» che non voleva dire niente.
        audio.AssignDevice(AudioRoute.Microphone, settings.Microphone.DeviceId);

        log?.LogInformation(
            "Via audio {Route}: dispositivo {Device}, guadagno {Gain}",
            AudioRoute.Microphone,
            settings.Microphone.DeviceName ?? "predefinito di sistema",
            MicrophoneProcessing.DescribeGain(settings.MicrophoneProcessing.Gain));

        Assign(audio, AudioRoute.Conversation, settings.Conversation, log);
        Assign(audio, AudioRoute.Ringer, settings.Ringer, log);
        Assign(audio, AudioRoute.Announcements, settings.Announcements, log);

        // L'elaborazione del microfono segue la stessa strada dei dispositivi e vale
        // anche per la chiamata in corso: chi sente il rumore se ne accorge parlando, e
        // verifica l'effetto subito dopo aver salvato.
        audio.SetMicrophoneProcessing(settings.MicrophoneProcessing);
    }

    private static void Assign(IAudioEngine audio, AudioRoute route, AudioRouteSettings via, ILogger? log)
    {
        audio.AssignDevice(route, via.DeviceId);
        audio.SetVolume(route, via.Volume);

        // La posizione del cursore e non la frazione: e' il numero che l'operatore ha
        // sentito dallo screen reader, e quello che dira' all'assistenza. I decibel
        // accanto sono quello che il motore applica davvero.
        log?.LogInformation(
            "Via audio {Route}: dispositivo {Device}, volume {Position} % del cursore ({Decibels})",
            route,
            via.DeviceName ?? "predefinito di sistema",
            AudioRouteSettings.ToSliderPosition(via.Volume),
            AudioRouteSettings.DescribeDecibels(via.Volume));
    }
}
