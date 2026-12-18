namespace BlindPhone.Core.Speech;

/// <summary>
/// I testi dell'elenco dei colleghi che arriva con la rubrica cifrata: la casella
/// dell'importazione, il suo effetto, e quello che si dice all'apertura e alla fine.
/// </summary>
/// <remarks>
/// <para>
/// È la modalità E di docs/ANALISI-ELENCO-COLLEGHI-CLOUD.md (§13). L'elenco del file
/// <b>prende il posto</b> di quello della postazione (E2), e la casella è spuntata di
/// partenza solo dove l'elenco manca (E3): per questo ogni testo dice quanti interni ha
/// la postazione adesso, cioè che cosa si perde spuntando.
/// </para>
/// <para>
/// Gli interni si contano e non si nominano: i nomi sono nell'anteprima della scheda
/// Colleghi dopo l'importazione, e detti qui allungherebbero una frase che serve a
/// decidere.
/// </para>
/// </remarks>
public static class ColleaguesImportTexts
{
    /// <summary>Il testo della casella, con quanti colleghi porta il file.</summary>
    /// <param name="inFile">Colleghi dell'elenco nel file.</param>
    public static string CheckBoxLabel(int inFile)
        => $"Importa anche l'elenco dei colleghi, {Interni(inFile)}";

    /// <summary>Che cosa succede con la casella com'è adesso.</summary>
    /// <param name="inFile">Colleghi dell'elenco nel file.</param>
    /// <param name="here">Colleghi dell'elenco della postazione, adesso.</param>
    /// <param name="chosen">Se la casella è spuntata.</param>
    public static string Effect(int inFile, int here, bool chosen)
    {
        if (here == 0)
        {
            return chosen
                ? "Questa postazione non ha ancora un elenco dei colleghi: arriva insieme alla rubrica."
                : "Questa postazione non ha un elenco dei colleghi, e restera' senza.";
        }

        return chosen
            ? $"L'elenco del file, {Interni(inFile)}, prende il posto di quello di questa postazione, che ha {Interni(here)}."
            : $"Resta l'elenco di questa postazione, {Interni(here)}. Spunta la casella per sostituirlo con quello del file.";
    }

    /// <summary>Che cosa si aggiunge a quello che si dice quando la rubrica cifrata si apre.</summary>
    /// <param name="inFile">Colleghi dell'elenco nel file; zero se il file non lo porta.</param>
    /// <param name="here">Colleghi dell'elenco della postazione, adesso.</param>
    /// <returns>Una frase che comincia con il punto, oppure niente se il file non porta l'elenco.</returns>
    public static string OnOpen(int inFile, int here)
    {
        if (inFile == 0) return string.Empty;

        return here == 0
            ? $". Contiene anche l'elenco dei colleghi, {Interni(inFile)}, che arrivera' insieme alla rubrica"
            : $". Contiene anche l'elenco dei colleghi, {Interni(inFile)}: per sostituire quello di questa postazione, "
              + $"che ha {Interni(here)}, spunta Importa anche l'elenco dei colleghi, sotto l'anteprima";
    }

    /// <summary>Che cosa si aggiunge all'esito dell'importazione quando l'elenco è arrivato.</summary>
    /// <param name="imported">Colleghi importati.</param>
    /// <param name="before">Colleghi che la postazione aveva prima.</param>
    /// <returns>Una frase che comincia con il punto.</returns>
    public static string Outcome(int imported, int before) => before switch
    {
        0 => $". Importato anche l'elenco dei colleghi: {Interni(imported)}",
        1 => $". Importato anche l'elenco dei colleghi: {Interni(imported)}, al posto di quello di prima",
        _ => $". Importato anche l'elenco dei colleghi: {Interni(imported)}, al posto dei {before} di prima",
    };

    /// <summary>Detto quando l'elenco non si è potuto salvare.</summary>
    public const string NotSaved =
        ". L'elenco dei colleghi non e' stato salvato: verifica i permessi sulla cartella dati e importa di nuovo";

    private static string Interni(int count) => count == 1 ? "un interno" : $"{count} interni";
}
