namespace BlindPhone.Core.Domain;

/// <summary>
/// Quando un numero è un interno del centralino: la regola unica del programma.
/// </summary>
/// <remarks>
/// <para>
/// <b>Una regola, scritta una volta.</b> Prima c'erano due regole con due soglie: il
/// trasferimento contava le cifre fino alla soglia della scheda Chiamate, il motore
/// SIP accettava solo cifre fino a cinque, fisse. Con la soglia a 3 un chiamante di
/// quattro cifre era «esterno» per il trasferimento e «interno» per l'annuncio. Adesso
/// trasferimento, suoneria e annuncio delle chiamate in arrivo chiedono qui, con la
/// soglia configurata (docs/ANALISI-RUBRICA-PERSONALE.md, §5.1 e D15).
/// </para>
/// <para>
/// <b>Un numero è interno se ha almeno una cifra, non più cifre della soglia, e non
/// comincia con il più.</b> Si contano le cifre e non i caratteri, così «20 1» o
/// «*201» restano interni; il più in testa è un numero internazionale anche se corto.
/// Un numero nascosto o anonimo non ha cifre, e non è interno.
/// </para>
/// <para>
/// Le regole di composizione (<see cref="DialingRules"/>) usano la stessa soglia ma
/// non questa regola: lavorano sulla forma nazionale del numero già compattato, dopo
/// aver tolto il prefisso internazionale, che è un'altra domanda.
/// </para>
/// </remarks>
public static class InternalNumbers
{
    /// <summary>La soglia di partenza della scheda Chiamate.</summary>
    public const int DefaultMaxLength = 5;

    /// <summary>Se un numero è un interno.</summary>
    /// <param name="number">Numero come arriva o come è scritto, anche con separatori.</param>
    /// <param name="maxLength">Quante cifre al massimo ha un interno: la soglia della scheda Chiamate.</param>
    public static bool IsInternal(string? number, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(number)) return false;

        var cifre = number.Count(char.IsAsciiDigit);
        return cifre > 0
               && cifre <= maxLength
               && !number.TrimStart().StartsWith('+');
    }
}
