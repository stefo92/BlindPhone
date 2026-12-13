using System.IO;
using BlindPhone.Audio;
using BlindPhone.Infrastructure;
using Microsoft.Extensions.Logging;

namespace BlindPhone.App;

/// <summary>
/// Le suonerie installate con BlindPhone, e quale suona davvero.
/// </summary>
/// <remarks>
/// <para>
/// I file stanno in <c>assets/ringtone</c> nel repository e arrivano nella cartella
/// <c>Suonerie</c> accanto al programma (vedi <c>BlindPhone.App.csproj</c>). Il
/// pacchetto di installazione porta tutta la cartella di pubblicazione, quindi anche
/// loro, senza righe da aggiungere.
/// </para>
/// <para>
/// <b>Lo stesso volume per tutte e tre.</b> La seconda è registrata circa dieci
/// decibel più forte delle altre: suonata com'è, chi la sceglie avrebbe una suoneria
/// molto più alta del cursore che ha regolato con un'altra. La si abbassa alla
/// lettura e non nel file, così i file restano quelli consegnati. Le prove
/// controllano che i tre livelli restino vicini anche se un file viene sostituito.
/// </para>
/// </remarks>
internal static class Suonerie
{
    /// <summary>Una suoneria installata con il programma.</summary>
    /// <param name="Scelta">Il valore che la sceglie nelle impostazioni.</param>
    /// <param name="Nome">Come la chiamano l'elenco e la voce.</param>
    /// <param name="File">Il file, nella cartella <see cref="NomeCartella"/>.</param>
    /// <param name="GuadagnoDb">Di quanto si alza o si abbassa alla lettura.</param>
    internal sealed record Proposta(RingtoneChoice Scelta, string Nome, string File, double GuadagnoDb);

    /// <summary>La cartella accanto al programma in cui stanno i file.</summary>
    internal const string NomeCartella = "Suonerie";

    /// <summary>Le tre suonerie, nell'ordine dell'elenco.</summary>
    internal static IReadOnlyList<Proposta> Proposte { get; } =
    [
        new(RingtoneChoice.Bundled1, "Suoneria 1", "ringtone1.wav", 0),
        new(RingtoneChoice.Bundled2, "Suoneria 2", "ringtone2.wav", -10),
        new(RingtoneChoice.Bundled3, "Suoneria 3", "ringtone3.wav", 0),
    ];

    /// <summary>Il nome della suoneria che suona quando nessuno ne ha scelta un'altra.</summary>
    internal static string NomeDellaPredefinita => Di(AppSettings.DefaultRingtone)!.Nome;

    /// <summary>La suoneria installata corrispondente alla scelta, se è una di loro.</summary>
    internal static Proposta? Di(RingtoneChoice scelta) => Proposte.FirstOrDefault(p => p.Scelta == scelta);

    /// <summary>Dove sta il file della suoneria sulla postazione.</summary>
    internal static string Percorso(Proposta proposta)
        => Path.Combine(AppContext.BaseDirectory, NomeCartella, proposta.File);

    /// <summary>Legge una suoneria installata, al suo livello.</summary>
    internal static SuonoInMemoria CaricaProposta(Proposta proposta)
        => SuonoInMemoria.Carica(Percorso(proposta), guadagnoDb: proposta.GuadagnoDb);

    /// <summary>
    /// Il suono della suoneria scelta nelle impostazioni, oppure <c>null</c> per il
    /// segnale sintetizzato.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Non resta mai senza suono. Un file personalizzato che manca, che sta su un
    /// percorso di rete o che non si legge fa suonare la suoneria predefinita; una
    /// suoneria installata che non si trova, il segnale sintetizzato, che non ha file.
    /// Ogni ricaduta ha la sua riga nel registro, con il motivo.
    /// </para>
    /// </remarks>
    internal static SuonoInMemoria? Carica(AppSettings settings, ILogger logger)
    {
        var scelta = settings.EffectiveRingtone();

        if (scelta == RingtoneChoice.Signal)
        {
            logger.LogInformation("Suoneria: il segnale breve di BlindPhone");
            return null;
        }

        if (scelta == RingtoneChoice.Custom)
        {
            var personale = CaricaPersonalizzata(settings.RingtonePath, logger);
            if (personale is not null) return personale;
        }

        var proposta = Di(scelta) ?? Di(AppSettings.DefaultRingtone)!;

        try
        {
            var suono = CaricaProposta(proposta);
            logger.LogInformation(
                "Suoneria: {Nome}, {Durata:0.0} secondi", proposta.Nome, suono.Durata.TotalSeconds);
            return suono;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex, "{Nome} non leggibile in {Path}: si usa il segnale breve di BlindPhone",
                proposta.Nome, Percorso(proposta));
            return null;
        }
    }

    private static SuonoInMemoria? CaricaPersonalizzata(string? path, ILogger logger)
    {
        var predefinita = NomeDellaPredefinita;

        if (string.IsNullOrWhiteSpace(path))
        {
            logger.LogWarning("Suoneria personalizzata scelta senza un file: suona la {Predefinita}", predefinita);
            return null;
        }

        // Un percorso di rete viene rifiutato anche qui, e non solo dove la
        // configurazione viene letta: aprire \\host\share\suoneria.wav fa partire
        // un'autenticazione verso host con l'identita' dell'operatore, e il valore puo'
        // arrivare anche da settings.json modificato a mano. Questo e' l'unico punto
        // che vede tutte le provenienze.
        if (!ProtectedLocation.IsLocalPath(path))
        {
            logger.LogWarning(
                "Suoneria {Path} ignorata: non e' un percorso locale. Suona la {Predefinita}", path, predefinita);
            return null;
        }

        if (!File.Exists(path))
        {
            logger.LogWarning(
                "Suoneria personalizzata non trovata in {Path}: suona la {Predefinita}", path, predefinita);
            return null;
        }

        try
        {
            var suono = SuonoInMemoria.Carica(path);
            logger.LogInformation(
                "Suoneria personalizzata: {Path}, {Durata:0.0} secondi{Taglio}",
                path,
                suono.Durata.TotalSeconds,
                suono.Troncato ? $", tagliata ai primi {SuonoInMemoria.DurataMassima.TotalSeconds:0}" : string.Empty);
            return suono;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex, "Suoneria personalizzata {Path} non leggibile come audio: suona la {Predefinita}",
                path, predefinita);
            return null;
        }
    }
}
