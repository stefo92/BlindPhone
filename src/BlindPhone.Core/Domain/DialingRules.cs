using System.Text;

namespace BlindPhone.Core.Domain;

/// <summary>Come comporre i numeri scritti in forma internazionale.</summary>
public enum InternationalNumberFormat
{
    /// <summary>Come sono scritti: il centralino riceve il <c>+</c>. È il comportamento di sempre.</summary>
    Keep,

    /// <summary>
    /// I numeri italiani tornano nazionali (<c>+39 06…</c> diventa <c>06…</c>), gli altri
    /// prendono <c>00</c> al posto del <c>+</c>.
    /// </summary>
    National,

    /// <summary>Il <c>+</c> diventa <c>00</c> per tutti, italiani compresi.</summary>
    DoubleZero,
}

/// <summary>Esito delle regole di composizione su una destinazione.</summary>
/// <param name="Requested">La destinazione come l'ha scritta l'operatore o come sta in rubrica.</param>
/// <param name="Dialed">Quella che parte davvero verso il centralino.</param>
/// <param name="BlockedPrefix">Il prefisso vietato che la blocca, oppure <c>null</c>.</param>
public sealed record DialingDecision(string Requested, string Dialed, string? BlockedPrefix = null)
{
    /// <summary>Se la chiamata non deve partire.</summary>
    public bool IsBlocked => BlockedPrefix is not null;

    /// <summary>Se il numero che parte è diverso da quello richiesto.</summary>
    public bool IsRewritten => !string.Equals(Requested, Dialed, StringComparison.Ordinal);

    /// <summary>Nessuna regola applicata: parte quello che è stato chiesto.</summary>
    /// <param name="destination">Destinazione richiesta.</param>
    public static DialingDecision Unchanged(string destination) => new(destination, destination);
}

/// <summary>
/// Regole di composizione di un account: prefisso per la linea esterna, forma dei numeri
/// internazionali, numeri vietati.
/// </summary>
/// <remarks>
/// <para>
/// <b>Stanno nell'account e non nella postazione</b>, come il numero della segreteria: due
/// enti hanno due centralini, e uno vuole lo <c>0</c> davanti mentre l'altro no.
/// </para>
/// <para>
/// <b>Sono tre campi semplici e non una sintassi a regole</b> (decisione D2 dell'analisi
/// docs/ANALISI-ACCOUNT-SIP.md): <c>&lt;0:+39&gt;|[2-9]xx.</c> non si detta e non
/// si rilegge con lo screen reader.
/// </para>
/// <para>
/// <b>Dove non si applicano</b>, ed è l'errore classico di queste regole, applicate anche
/// dove non servono. Non toccano gli indirizzi SIP completi, i codici con asterisco o cancelletto, i
/// numeri interni. Le sottoscrizioni dello stato degli interni non passano di qui, perché
/// compongono i propri indirizzi da sé.
/// </para>
/// <para>
/// <b>I numeri vietati valgono solo per i numeri esterni.</b> Un interno 8990 non è un
/// numero a sovrapprezzo, e bloccarlo perché comincia con 899 toglierebbe all'operatore un
/// collega. Il confronto si fa sulla forma nazionale del numero, così <c>899</c> blocca
/// anche <c>+39 899…</c> e <c>0039 899…</c>, e <c>00</c> blocca ogni numero internazionale
/// comunque sia scritto.
/// </para>
/// <para>
/// Questa protezione si aggiunge a quella del centralino e non la sostituisce: chi vuole
/// aggirarla usa un altro telefono. Serve a dire all'operatore, subito e a voce, perché la
/// chiamata non parte.
/// </para>
/// </remarks>
public sealed record DialingRules
{
    /// <summary>Cifre da anteporre ai numeri esterni per prendere la linea, per esempio <c>0</c>.</summary>
    public string OutsideLinePrefix { get; init; } = string.Empty;

    /// <summary>Come comporre i numeri scritti con il <c>+</c> o con <c>00</c>.</summary>
    public InternationalNumberFormat International { get; init; } = InternationalNumberFormat.Keep;

    /// <summary>Prefissi dei numeri esterni da non comporre, già normalizzati.</summary>
    public IReadOnlyList<string> BlockedPrefixes { get; init; } = [];

    /// <summary>
    /// Lunghezza massima di un numero interno: oltre, il numero è esterno. È la stessa
    /// soglia della scheda Chiamate.
    /// </summary>
    public int MaxInternalNumberLength { get; init; } = 5;

    /// <summary>Nessuna regola.</summary>
    public static DialingRules None { get; } = new();

    /// <summary>Se non c'è nessuna regola da applicare.</summary>
    public bool IsEmpty =>
        OutsideLinePrefix.Length == 0
        && International == InternationalNumberFormat.Keep
        && BlockedPrefixes.Count == 0;

    /// <summary>Applica le regole a una destinazione.</summary>
    /// <param name="destination">Destinazione richiesta.</param>
    public DialingDecision Apply(string destination)
    {
        if (IsEmpty || string.IsNullOrWhiteSpace(destination)) return DialingDecision.Unchanged(destination);

        if (!TryCompact(destination, out var compatto)) return DialingDecision.Unchanged(destination);

        var nazionale = Canonical(compatto);

        // Interno: nessuna regola, nemmeno i divieti. Vedi le note della classe.
        if (nazionale.Length <= MaxInternalNumberLength) return DialingDecision.Unchanged(destination);

        foreach (var vietato in BlockedPrefixes)
        {
            if (vietato.Length > 0 && nazionale.StartsWith(vietato, StringComparison.Ordinal))
            {
                return new DialingDecision(destination, destination, vietato);
            }
        }

        // Senza riscritture configurate parte la destinazione com'era scritta, separatori
        // compresi: chi ha configurato solo i divieti non deve vedere cambiare nient'altro.
        if (OutsideLinePrefix.Length == 0 && International == InternationalNumberFormat.Keep)
        {
            return DialingDecision.Unchanged(destination);
        }

        var composto = International switch
        {
            InternationalNumberFormat.National => nazionale,
            InternationalNumberFormat.DoubleZero => compatto.StartsWith('+') ? "00" + compatto[1..] : compatto,
            _ => compatto,
        };

        // Il prefisso della linea esterna non va davanti al «+»: «0+39…» non è un numero, e
        // un centralino che riceve il «+» sa da sé che la chiamata è esterna.
        if (OutsideLinePrefix.Length > 0 && !composto.StartsWith('+')) composto = OutsideLinePrefix + composto;

        return new DialingDecision(destination, composto);
    }

    /// <summary>
    /// Legge l'elenco dei prefissi vietati come lo scrive l'operatore: uno per riga, oppure
    /// separati da virgola o punto e virgola.
    /// </summary>
    /// <param name="text">Testo del campo.</param>
    /// <returns>Prefissi in forma nazionale, senza doppioni, nell'ordine scritto.</returns>
    /// <remarks>
    /// Un prefisso scritto con il <c>+</c> si confronta come se avesse <c>00</c>, e
    /// <c>+39</c> o <c>0039</c> da soli non significano niente in forma nazionale:
    /// vengono tolti invece di bloccare tutto.
    /// </remarks>
    public static IReadOnlyList<string> ParsePrefixes(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];

        var risultato = new List<string>();

        foreach (var parte in text.Split(['\r', '\n', ',', ';'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!TryCompact(parte, out var compatto)) continue;

            var nazionale = Canonical(compatto);
            if (nazionale.Length == 0) continue;

            if (!risultato.Contains(nazionale, StringComparer.Ordinal)) risultato.Add(nazionale);
        }

        return risultato;
    }

    /// <summary>Riscrive l'elenco dei prefissi per il campo del pannello, uno per riga.</summary>
    /// <param name="prefixes">Prefissi normalizzati.</param>
    public static string FormatPrefixes(IEnumerable<string> prefixes) => string.Join(Environment.NewLine, prefixes);

    /// <summary>Ripulisce il prefisso della linea esterna: si tengono le sole cifre.</summary>
    /// <param name="value">Valore scritto nel campo.</param>
    public static string NormalizeOutsideLinePrefix(string? value)
        => string.IsNullOrWhiteSpace(value) ? string.Empty : new string([.. value.Where(char.IsAsciiDigit)]);

    /// <summary>Legge la forma internazionale come sta nella configurazione.</summary>
    /// <param name="value">Valore scritto nel file.</param>
    public static InternationalNumberFormat ParseInternational(string? value)
        => Enum.TryParse<InternationalNumberFormat>(value, ignoreCase: true, out var forma) && Enum.IsDefined(forma)
            ? forma
            : InternationalNumberFormat.Keep;

    /// <summary>
    /// Riduce un numero di telefono a cifre, con il <c>+</c> iniziale se c'era.
    /// </summary>
    /// <returns>
    /// <c>false</c> se non è un numero di telefono: un indirizzo SIP, un nome, un codice di
    /// servizio con asterisco o cancelletto.
    /// </returns>
    /// <summary>
    /// Toglie i separatori da un numero scritto a mano, e dice se è un numero.
    /// </summary>
    /// <param name="value">Il numero come è scritto: cifre, spazi, trattini, punti, barre, parentesi e il più in testa.</param>
    /// <param name="compact">Le sole cifre, con il più se c'era.</param>
    /// <returns><c>false</c> se c'è un carattere che in un numero non sta, o se non ci sono cifre.</returns>
    /// <remarks>La usa anche la finestra dei contatti personali, per accettare un numero com'è scritto.</remarks>
    public static bool TryCompact(string value, out string compact)
    {
        var testo = value.Trim();
        var sb = new StringBuilder(testo.Length);

        for (var i = 0; i < testo.Length; i++)
        {
            var c = testo[i];

            if (char.IsAsciiDigit(c)) sb.Append(c);
            else if (c == '+' && sb.Length == 0 && i == 0) sb.Append(c);
            else if (c is ' ' or '-' or '.' or '/' or '(' or ')') continue;
            else
            {
                compact = string.Empty;
                return false;
            }
        }

        compact = sb.ToString();
        return compact.Length > 0 && compact != "+";
    }

    /// <summary>
    /// Toglie spazi e parentesi tonde da un numero scritto a mano, così «(06) 1234 5678»
    /// parte come «0612345678». Il resto non si tocca.
    /// </summary>
    /// <param name="destination">La destinazione come è stata scritta o come esce dalle regole.</param>
    /// <returns>
    /// La destinazione ripulita se è un numero di telefono; invariata se è un indirizzo SIP,
    /// un nome o un codice con asterisco o cancelletto.
    /// </returns>
    public static string RemoveSpacesAndParentheses(string destination)
    {
        if (string.IsNullOrEmpty(destination) || !TryCompact(destination, out _)) return destination;

        return string.Concat(destination.Where(c => c is not (' ' or '(' or ')')));
    }

    /// <summary>
    /// Forma nazionale: <c>+39</c> e <c>0039</c> si tolgono, gli altri prefissi
    /// internazionali si scrivono con <c>00</c>.
    /// </summary>
    /// <param name="compact">Un numero già compattato da <see cref="TryCompact"/>.</param>
    public static string Canonical(string compact)
    {
        if (compact.StartsWith("+39", StringComparison.Ordinal)) return compact[3..];
        if (compact.StartsWith("0039", StringComparison.Ordinal)) return compact[4..];
        if (compact.StartsWith('+')) return "00" + compact[1..];
        return compact;
    }
}
