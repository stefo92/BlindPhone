namespace BlindPhone.Core.Domain;

/// <summary>Che cosa contiene un campo supplementare della rubrica personale.</summary>
public enum PersonalFieldKind
{
    /// <summary>Un'informazione da leggere: si cerca, si legge e si copia.</summary>
    Text,

    /// <summary>Un recapito: si chiama e riconosce chi telefona.</summary>
    Number,
}

/// <summary>Un campo dell'elenco delle Impostazioni, che hanno tutti i contatti personali.</summary>
/// <param name="Name">Il nome del campo, per esempio «Telefono di casa».</param>
/// <param name="Kind">Testo o numero.</param>
public sealed record PersonalFieldDefinition(string Name, PersonalFieldKind Kind);

/// <summary>Una colonna di un file che, importata nella rubrica personale, diventa un campo.</summary>
/// <param name="Column">Il titolo della colonna, come sta nel file.</param>
/// <param name="Field">Il campo in cui va il valore.</param>
public sealed record PersonalFieldColumn(string Column, PersonalFieldDefinition Field);

/// <summary>Un campo supplementare di un contatto, come lo mostra la finestra.</summary>
/// <param name="Name">Il nome del campo.</param>
/// <param name="Kind">Testo o numero.</param>
/// <param name="Value">Il valore; vuoto se il contatto non ne ha uno.</param>
/// <param name="Declared">Se viene dall'elenco delle Impostazioni o è del solo contatto.</param>
public sealed record PersonalFieldValue(string Name, PersonalFieldKind Kind, string Value, bool Declared);

/// <summary>
/// Le regole dei campi supplementari della rubrica personale.
/// </summary>
/// <remarks>
/// <para>
/// Le decisioni sono D19–D25 di docs/ANALISI-RUBRICA-PERSONALE.md, §4.9. Un campo di
/// testo sta in <see cref="Contact.ExtraFields"/>; un campo numero sta fra i
/// <see cref="Contact.Numbers"/>, con il suo nome in <see cref="PhoneNumber.Label"/>.
/// </para>
/// <para>
/// <b>I campi si salvano nel contatto, con il loro nome.</b> L'elenco delle Impostazioni
/// dice soltanto quali campi la finestra mostra a tutti, e in che ordine: togliere un
/// campo dall'elenco non tocca nessun contatto (D23), che continua a mostrarlo come
/// campo proprio.
/// </para>
/// </remarks>
public static class PersonalFields
{
    /// <summary>Quanti campi può avere l'elenco delle Impostazioni.</summary>
    public const int MaxDeclared = 15;

    /// <summary>Quanti campi propri può avere un contatto, oltre a quelli dell'elenco.</summary>
    public const int MaxPerContact = 10;

    /// <summary>Quanto può essere lungo il nome di un campo.</summary>
    public const int MaxNameLength = 40;

    /// <summary>
    /// La coda del titolo di colonna di un campo numero, nei file: «Telefono di casa
    /// (numero)». Senza, un codice fatto di cifre tornerebbe indietro come un recapito.
    /// </summary>
    public const string NumberColumnSuffix = " (numero)";

    /// <summary>
    /// I nomi che un campo non può avere: quelli dei campi della finestra e delle
    /// colonne dei file esportati.
    /// </summary>
    public static IReadOnlyList<string> ReservedNames { get; } =
    [
        "Nome", "Cognome", "Descrizione", "Interno", "Telefono", "Cellulare", "Ente o azienda",
        "Ente", "Reparto", "Email", "Pronuncia", "Note", "Nominativo", "Altri numeri", "Qualifica",
        "Padiglione", "Piano", "Relativo", "Numero breve", "Provenienza",
    ];

    /// <summary>Il nome ripulito: spazi in testa e in coda tolti, spazi interni uniti.</summary>
    /// <param name="name">Il nome come l'ha scritto l'operatore.</param>
    public static string Normalize(string? name)
        => string.Join(' ', (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Perché un nome non va bene, oppure <see langword="null"/> se va bene.</summary>
    /// <param name="name">Il nome proposto.</param>
    /// <param name="alreadyUsed">I nomi già usati nello stesso elenco o nello stesso contatto.</param>
    public static string? CheckName(string? name, IEnumerable<string> alreadyUsed)
    {
        var nome = Normalize(name);

        if (nome.Length == 0) return "Scrivi il nome del campo";
        if (nome.Length > MaxNameLength) return $"Il nome del campo e' troppo lungo: al massimo {MaxNameLength} caratteri";
        if (nome.Any(char.IsControl)) return "Nel nome del campo c'e' un carattere che non si puo' usare";

        if (nome.EndsWith(NumberColumnSuffix.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return "Il nome del campo non puo' finire con (numero): per un recapito scegli il tipo Numero";
        }

        if (ReservedNames.Contains(nome, StringComparer.OrdinalIgnoreCase))
        {
            return $"{nome} e' gia' un campo della finestra: scegli un altro nome";
        }

        if (alreadyUsed.Any(usato => string.Equals(Normalize(usato), nome, StringComparison.OrdinalIgnoreCase)))
        {
            return $"C'e' gia' un campo che si chiama {nome}";
        }

        return null;
    }

    /// <summary>
    /// L'elenco delle Impostazioni senza le voci che non possono essere un campo: vuote,
    /// con un nome riservato o già usato, oltre il massimo.
    /// </summary>
    /// <param name="declared">L'elenco come sta in <c>settings.json</c>.</param>
    public static IReadOnlyList<PersonalFieldDefinition> Clean(IEnumerable<PersonalFieldDefinition?>? declared)
    {
        var risultato = new List<PersonalFieldDefinition>();

        foreach (var campo in declared ?? [])
        {
            if (campo is null || !Enum.IsDefined(campo.Kind)) continue;
            if (CheckName(campo.Name, risultato.Select(r => r.Name)) is not null) continue;

            risultato.Add(campo with { Name = Normalize(campo.Name) });

            if (risultato.Count == MaxDeclared) break;
        }

        return risultato;
    }

    /// <summary>
    /// I nomi dei campi già usati nei contatti, con il loro tipo, da proporre a chi ne
    /// aggiunge uno: in ordine alfabetico, uno per nome senza distinguere maiuscole.
    /// </summary>
    /// <param name="contacts">I contatti personali.</param>
    public static IReadOnlyList<PersonalFieldDefinition> NamesInUse(IEnumerable<Contact> contacts)
        => contacts
            .SelectMany(StoredFields)
            .GroupBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new PersonalFieldDefinition(g.First().Name, g.First().Kind))
            .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    /// <summary>Il titolo di colonna di un campo, nei file esportati.</summary>
    /// <param name="name">Nome del campo.</param>
    /// <param name="kind">Testo o numero.</param>
    public static string ColumnTitle(string name, PersonalFieldKind kind)
        => kind == PersonalFieldKind.Number ? name + NumberColumnSuffix : name;

    /// <summary>
    /// Il campo che corrisponde a un titolo di colonna di un file importato nella
    /// rubrica personale.
    /// </summary>
    /// <remarks>
    /// Numero se il titolo finisce con «(numero)», oppure se il nome è un campo numero
    /// dell'elenco delle Impostazioni; testo negli altri casi. Un titolo che non può
    /// essere il nome di un campo, come «Note», dà <see langword="null"/>.
    /// </remarks>
    /// <param name="title">Titolo della colonna.</param>
    /// <param name="declared">L'elenco delle Impostazioni.</param>
    public static PersonalFieldDefinition? FromColumnTitle(string? title, IReadOnlyList<PersonalFieldDefinition> declared)
    {
        var titolo = Normalize(title);
        var numero = titolo.EndsWith(NumberColumnSuffix.Trim(), StringComparison.OrdinalIgnoreCase);
        var nome = numero ? Normalize(titolo[..^NumberColumnSuffix.Trim().Length]) : titolo;

        if (CheckName(nome, []) is not null) return null;

        if (numero) return new PersonalFieldDefinition(nome, PersonalFieldKind.Number);

        var dichiarato = declared.FirstOrDefault(d => string.Equals(d.Name, nome, StringComparison.OrdinalIgnoreCase));
        return new PersonalFieldDefinition(dichiarato?.Name ?? nome, dichiarato?.Kind ?? PersonalFieldKind.Text);
    }

    /// <summary>
    /// I campi supplementari di un contatto, come li mostra la finestra: prima quelli
    /// dell'elenco, nel suo ordine, poi quelli del solo contatto.
    /// </summary>
    /// <remarks>
    /// Un valore salvato con il nome di un campo dell'elenco va al suo posto, anche se è
    /// di un altro tipo: è il caso di un campo tolto e rimesso con il tipo cambiato. Il
    /// valore tiene il suo tipo, perché i valori restano quelli del contatto (D23).
    /// </remarks>
    /// <param name="contact">Il contatto; <see langword="null"/> per uno nuovo.</param>
    /// <param name="declared">L'elenco delle Impostazioni.</param>
    public static IReadOnlyList<PersonalFieldValue> FieldsOf(Contact? contact, IReadOnlyList<PersonalFieldDefinition> declared)
    {
        var salvati = StoredFields(contact);
        var risultato = new List<PersonalFieldValue>();

        foreach (var campo in declared)
        {
            var salvato = salvati.FirstOrDefault(s => string.Equals(s.Name, campo.Name, StringComparison.OrdinalIgnoreCase));

            risultato.Add(salvato is null
                ? new PersonalFieldValue(campo.Name, campo.Kind, string.Empty, Declared: true)
                : salvato with { Name = campo.Name, Declared = true });
        }

        risultato.AddRange(salvati.Where(s => !declared.Any(
            d => string.Equals(d.Name, s.Name, StringComparison.OrdinalIgnoreCase))));

        return risultato;
    }

    /// <summary>I campi salvati in un contatto, testo prima e numeri poi.</summary>
    /// <param name="contact">Il contatto.</param>
    public static IReadOnlyList<PersonalFieldValue> StoredFields(Contact? contact)
    {
        if (contact is null) return [];

        return
        [
            .. contact.ExtraFields
                .Where(f => !string.IsNullOrWhiteSpace(f.Value))
                .Select(f => new PersonalFieldValue(f.Name, PersonalFieldKind.Text, f.Value, Declared: false)),
            .. contact.Numbers
                .Where(n => !string.IsNullOrWhiteSpace(n.Label))
                .Select(n => new PersonalFieldValue(n.Label!, PersonalFieldKind.Number, n.Number, Declared: false)),
        ];
    }

    /// <summary>
    /// Il contatto con i campi supplementari dati al posto di quelli che aveva. I campi
    /// vuoti non si salvano: è così che si toglie un campo da un contatto.
    /// </summary>
    /// <param name="contact">Il contatto, con i recapiti di sempre già scritti.</param>
    /// <param name="fields">I campi, come li ha lasciati la finestra.</param>
    public static Contact WithFields(Contact contact, IEnumerable<PersonalFieldValue> fields)
    {
        var pieni = fields.Where(f => !string.IsNullOrWhiteSpace(f.Value)).ToList();

        return contact with
        {
            ExtraFields =
            [
                .. pieni.Where(f => f.Kind == PersonalFieldKind.Text)
                    .Select(f => new ContactField(Normalize(f.Name), f.Value.Trim())),
            ],
            Numbers =
            [
                .. contact.Numbers.Where(n => string.IsNullOrWhiteSpace(n.Label)),
                .. pieni.Where(f => f.Kind == PersonalFieldKind.Number)
                    .Select(f => new PhoneNumber(f.Value.Trim(), PhoneNumberKind.Other) { Label = Normalize(f.Name) }),
            ],
        };
    }
}
