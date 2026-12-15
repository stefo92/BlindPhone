namespace BlindPhone.Core.Domain;

/// <summary>
/// Le regole della rubrica personale che non dipendono dall'archivio né dalla finestra.
/// </summary>
/// <remarks>
/// Stanno nel core per poterle provare senza aprire niente: in quale campo va un numero,
/// quando un numero è scritto bene, quando due contatti sono lo stesso
/// (docs/ANALISI-RUBRICA-PERSONALE.md, §4.2, §4.3 e §4.6).
/// </remarks>
public static class PersonalContacts
{
    /// <summary>
    /// In quale campo della finestra va un numero proposto: interno, cellulare o telefono.
    /// </summary>
    /// <param name="number">Il numero proposto.</param>
    /// <param name="maxInternalLength">La soglia degli interni della scheda Chiamate.</param>
    /// <remarks>
    /// Interno se rientra nella soglia, con la regola di tutto il programma
    /// (<see cref="InternalNumbers"/>); cellulare se nella forma nazionale comincia con 3;
    /// telefono negli altri casi. Chi compila lo può spostare.
    /// </remarks>
    public static PhoneNumberKind KindFor(string number, int maxInternalLength)
    {
        if (InternalNumbers.IsInternal(number, maxInternalLength)) return PhoneNumberKind.Extension;

        return DialingRules.TryCompact(number, out var compatto)
               && DialingRules.Canonical(compatto).StartsWith('3')
            ? PhoneNumberKind.Mobile
            : PhoneNumberKind.Work;
    }

    /// <summary>
    /// L'annuncio di apertura della rubrica: quanti contatti, di cui quanti personali, e che cosa fare.
    /// </summary>
    /// <param name="total">I contatti in rubrica.</param>
    /// <param name="personal">Quanti di questi sono della rubrica personale.</param>
    /// <remarks>
    /// Con la rubrica vuota dice come riempirla, e Control N viene prima del file: a
    /// casa, senza rubrica dell'ente, è la strada di tutti i giorni.
    /// </remarks>
    public static string ContactsOpening(int total, int personal)
    {
        if (total <= 0)
        {
            return "Rubrica vuota. Control N aggiunge un contatto, oppure importa un file dalle impostazioni";
        }

        var quanti = total == 1 ? "un contatto" : $"{total} contatti";

        var diCui = personal switch
        {
            <= 0 => string.Empty,
            _ when personal == total => total == 1 ? ", personale" : ", tutti personali",
            1 => ", di cui uno personale",
            _ => $", di cui {personal} personali",
        };

        return $"Rubrica, {quanti}{diCui}. Digita per cercare, freccia giu' per scendere nei risultati";
    }

    /// <summary>
    /// L'esito di un'importazione nella rubrica personale, da dire a voce.
    /// </summary>
    /// <param name="added">Quanti contatti sono entrati.</param>
    /// <param name="alreadyPresent">Quanti c'erano già, e sono stati lasciati fuori.</param>
    /// <param name="total">Le voci in rubrica dopo l'importazione.</param>
    /// <remarks>
    /// Quanti c'erano già si dice sempre, se ce n'erano: chi ripristina due volte lo
    /// stesso salvataggio deve sentire che non ha raddoppiato niente.
    /// </remarks>
    public static string ImportOutcome(int added, int alreadyPresent, int total)
    {
        var entrati = added switch
        {
            0 => "Nessun contatto aggiunto alla rubrica personale",
            1 => "Aggiunto un contatto alla rubrica personale",
            _ => $"Aggiunti {added} contatti alla rubrica personale",
        };

        var presenti = alreadyPresent switch
        {
            0 => string.Empty,
            1 => ": uno c'era gia'",
            _ => $": {alreadyPresent} c'erano gia'",
        };

        var inRubrica = total == 1 ? "In rubrica c'e' una voce" : $"In rubrica ci sono {total} voci";

        return $"{entrati}{presenti}. {inRubrica}";
    }

    /// <summary>Se un numero scritto a mano è un numero.</summary>
    /// <param name="number">Il numero com'è scritto.</param>
    /// <remarks>
    /// Cifre, spazi, trattini, punti, barre, parentesi e il più in testa, come per le
    /// regole di composizione: il numero si salva poi com'è scritto.
    /// </remarks>
    public static bool IsValidNumber(string? number)
        => !string.IsNullOrWhiteSpace(number) && DialingRules.TryCompact(number, out _);

    /// <summary>
    /// Che cosa risponde a un contatto scritto a mano: una persona se ha nome o cognome,
    /// un servizio se ha la sola descrizione.
    /// </summary>
    /// <param name="firstName">Nome.</param>
    /// <param name="lastName">Cognome.</param>
    public static ContactKind KindOf(string? firstName, string? lastName)
        => Contact.Pronounceable(firstName) is not null || Contact.Pronounceable(lastName) is not null
            ? ContactKind.Person
            : ContactKind.Service;

    /// <summary>
    /// La chiave con cui due contatti si riconoscono come lo stesso: il nome, senza
    /// badare a maiuscole e spazi, e i numeri, senza badare a separatori e ordine.
    /// </summary>
    /// <param name="contact">Il contatto.</param>
    /// <remarks>
    /// Serve a non raddoppiare la rubrica personale ripristinandone due volte lo stesso
    /// salvataggio. Due contatti con lo stesso nome e numeri diversi sono due contatti.
    /// </remarks>
    public static string DuplicateKey(Contact contact)
    {
        var nome = string.Join(
            ' ',
            (contact.NameOrDescription ?? string.Empty)
                .ToLowerInvariant()
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        var numeri = contact.Numbers
            .Select(n => PhoneDigits.MatchKey(n.Number))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

        return $"{nome}|{string.Join(',', numeri)}";
    }
}

/// <summary>I campi della finestra di un contatto personale a cui un errore può rimandare.</summary>
public enum PersonalContactField
{
    /// <summary>Nome, cognome o descrizione: il cursore va sul nome.</summary>
    Name,

    /// <summary>Interno.</summary>
    Extension,

    /// <summary>Telefono.</summary>
    Work,

    /// <summary>Cellulare.</summary>
    Mobile,

    /// <summary>Email.</summary>
    Email,

    /// <summary>Un campo supplementare: quale lo dice <see cref="PersonalContactError.ExtraIndex"/>.</summary>
    Extra,
}

/// <summary>Un errore nella finestra di un contatto personale: che cosa dire, e dove portare il cursore.</summary>
/// <param name="Message">La frase da dire.</param>
/// <param name="Field">Il campo da correggere.</param>
/// <param name="ExtraIndex">
/// Per <see cref="PersonalContactField.Extra"/>, la posizione del campo supplementare
/// nell'elenco dato al controllo.
/// </param>
public sealed record PersonalContactError(string Message, PersonalContactField Field, int ExtraIndex = -1);

/// <summary>
/// I campi della finestra di un contatto personale che si controllano prima di salvare.
/// </summary>
/// <param name="FirstName">Nome.</param>
/// <param name="LastName">Cognome.</param>
/// <param name="Description">Descrizione.</param>
/// <param name="Extension">Interno.</param>
/// <param name="Work">Telefono.</param>
/// <param name="Mobile">Cellulare.</param>
/// <param name="Email">Email.</param>
/// <param name="Extra">
/// I campi supplementari (§4.9 di docs/ANALISI-RUBRICA-PERSONALE.md). Quelli numero si
/// controllano come interno, telefono e cellulare, e bastano come «almeno un numero».
/// </param>
/// <remarks>
/// Gli altri campi — ente, reparto, pronuncia, note, campi supplementari di testo —
/// accettano qualunque testo.
/// </remarks>
public sealed record PersonalContactForm(
    string? FirstName,
    string? LastName,
    string? Description,
    string? Extension,
    string? Work,
    string? Mobile,
    string? Email,
    IReadOnlyList<PersonalFieldValue>? Extra = null)
{
    /// <summary>
    /// Il primo errore da correggere, o <c>null</c> se il contatto si può salvare.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Uno solo alla volta, nell'ordine dei campi: la voce dice una cosa, il cursore va
    /// lì, e il prossimo Invio dice la successiva. Un elenco di tre errori detto di
    /// seguito non si ricorda, e il cursore può stare in un posto solo.
    /// </para>
    /// <para>
    /// Un nome fatto di soli trattini o punti vale come vuoto, con la regola di
    /// <see cref="Contact.Pronounceable"/>: una voce che si chiama «-» è una riga che lo
    /// screen reader legge come silenzio.
    /// </para>
    /// </remarks>
    public static PersonalContactError? Check(PersonalContactForm form)
    {
        ArgumentNullException.ThrowIfNull(form);

        if (Contact.Pronounceable(form.FirstName) is null
            && Contact.Pronounceable(form.LastName) is null
            && Contact.Pronounceable(form.Description) is null)
        {
            return new("Scrivi un nome, un cognome o una descrizione", PersonalContactField.Name);
        }

        var numeri = new[]
        {
            (Testo: form.Extension, Nome: "Interno", Campo: PersonalContactField.Extension),
            (Testo: form.Work, Nome: "Telefono", Campo: PersonalContactField.Work),
            (Testo: form.Mobile, Nome: "Cellulare", Campo: PersonalContactField.Mobile),
        };

        var supplementari = form.Extra ?? [];
        var numeriSupplementari = supplementari
            .Select((Campo, Posizione) => (Campo, Posizione))
            .Where(c => c.Campo.Kind == PersonalFieldKind.Number)
            .ToList();

        if (numeri.All(n => string.IsNullOrWhiteSpace(n.Testo))
            && numeriSupplementari.All(c => string.IsNullOrWhiteSpace(c.Campo.Value)))
        {
            return new(
                numeriSupplementari.Count == 0
                    ? "Scrivi almeno un numero: interno, telefono o cellulare"
                    : "Scrivi almeno un numero: interno, telefono, cellulare o un campo numero",
                PersonalContactField.Extension);
        }

        foreach (var (testo, nome, campo) in numeri)
        {
            if (NumeroSbagliato(testo, nome) is { } errore) return new(errore, campo);
        }

        if (!string.IsNullOrWhiteSpace(form.Email) && !form.Email.Contains('@', StringComparison.Ordinal))
        {
            return new("Nell'email manca la chiocciola", PersonalContactField.Email);
        }

        foreach (var (supplementare, posizione) in numeriSupplementari)
        {
            if (NumeroSbagliato(supplementare.Value, supplementare.Name) is { } errore)
            {
                return new(errore, PersonalContactField.Extra, posizione);
            }
        }

        return null;
    }

    private static string? NumeroSbagliato(string? testo, string nome)
    {
        if (string.IsNullOrWhiteSpace(testo) || PersonalContacts.IsValidNumber(testo)) return null;

        var scritto = testo.Trim();

        return scritto.Any(char.IsLetter)
            ? $"Nel campo {nome} ci sono lettere: {scritto}"
            : $"Nel campo {nome} c'e' un carattere che in un numero non sta: {scritto}. "
              + "Vanno bene cifre, spazi, trattini, punti, barre, parentesi e il piu' all'inizio";
    }
}
