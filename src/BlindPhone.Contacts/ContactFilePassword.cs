using System.Security.Cryptography;
using System.Text;

namespace BlindPhone.Contacts;

/// <summary>
/// La password della rubrica cifrata: quella che BlindPhone propone, e le forme in cui
/// si accetta quando la si riscrive.
/// </summary>
/// <remarks>
/// <para>
/// <b>La password proposta è fatta per essere dettata.</b> Sedici caratteri in quattro
/// gruppi da quattro, lettere minuscole e cifre, senza quelli che si confondono a voce o
/// a vista — zero e o, uno, i ed elle. Si legge al telefono gruppo per gruppo, e lo
/// screen reader la compita carattere per carattere. Con 31 simboli fanno circa 79 bit,
/// che con 600.000 iterazioni di PBKDF2 sono fuori portata di qualunque tentativo.
/// </para>
/// <para>
/// <b>Le minuscole non sono un vezzo.</b> Con le maiuscole lo screen reader dice
/// «maiuscola» davanti a ogni lettera, e la password si ascolta il doppio.
/// </para>
/// </remarks>
public static class ContactFilePassword
{
    /// <summary>Lunghezza minima di una password scelta dall'operatore.</summary>
    /// <remarks>
    /// Con la derivazione lenta di <see cref="EncryptedContactFile"/> dodici caratteri
    /// bastano; meno no, perché la password protegge una rubrica intera fuori dalla
    /// postazione.
    /// </remarks>
    public const int MinimumLength = 12;

    private const string Alphabet = "abcdefghjkmnpqrstuvwxyz23456789";
    private const int Groups = 4;
    private const int GroupLength = 4;

    /// <summary>Genera una password, per esempio «k7qm-4rtx-9pzd-h2wc».</summary>
    public static string Generate()
    {
        var testo = new StringBuilder(Groups * (GroupLength + 1));

        for (var gruppo = 0; gruppo < Groups; gruppo++)
        {
            if (gruppo > 0) testo.Append('-');

            for (var i = 0; i < GroupLength; i++)
            {
                testo.Append(Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]);
            }
        }

        return testo.ToString();
    }

    /// <summary>Se una password scelta dall'operatore è abbastanza lunga.</summary>
    /// <param name="password">La password, già senza spazi in testa e in coda.</param>
    public static bool IsLongEnough(string password) => password.Length >= MinimumLength;

    /// <summary>
    /// Le forme in cui provare una password riscritta dall'operatore.
    /// </summary>
    /// <param name="typed">La password come è stata scritta.</param>
    /// <returns>Al massimo tre forme, senza ripetizioni, la scritta per prima.</returns>
    /// <remarks>
    /// <para>
    /// La prima è la password così com'è: una password scelta si rispetta lettera per
    /// lettera. La seconda è la stessa senza spazi in testa e in coda, che l'esportazione
    /// toglie. La terza vale solo se, tolti spazi e trattini e portata in minuscolo, la
    /// password ha la forma di una generata: allora si prova la sua forma esatta. Così
    /// «K7QM 4RTX 9PZD H2WC», scritta con le maiuscole bloccate e senza trattini, apre lo
    /// stesso il file.
    /// </para>
    /// <para>
    /// Ogni forma costa una derivazione della chiave, circa mezzo secondo: per questo
    /// sono poche, e nessuna indovina.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<string> Candidates(string typed)
    {
        var forme = new List<string>(3);

        void Aggiungi(string forma)
        {
            if (forma.Length > 0 && !forme.Contains(forma, StringComparer.Ordinal)) forme.Add(forma);
        }

        Aggiungi(typed);
        Aggiungi(typed.Trim());

        if (Canonical(typed) is { } generata) Aggiungi(generata);

        return forme;
    }

    /// <summary>La forma esatta di una password generata, se il testo ne ha la forma.</summary>
    private static string? Canonical(string typed)
    {
        var simboli = new StringBuilder(Groups * GroupLength);

        foreach (var c in typed)
        {
            if (c is ' ' or '-' or '\t') continue;

            var minuscola = char.ToLowerInvariant(c);
            if (!Alphabet.Contains(minuscola, StringComparison.Ordinal)) return null;

            simboli.Append(minuscola);
        }

        if (simboli.Length != Groups * GroupLength) return null;

        for (var gruppo = Groups - 1; gruppo > 0; gruppo--) simboli.Insert(gruppo * GroupLength, '-');

        return simboli.ToString();
    }
}
