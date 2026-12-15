using System.Text.Json.Serialization;

namespace BlindPhone.Core.Domain;

/// <summary>Tipo di recapito telefonico.</summary>
public enum PhoneNumberKind
{
    /// <summary>Interno del centralino.</summary>
    Extension,

    /// <summary>Telefono di ufficio.</summary>
    Work,

    /// <summary>Telefono cellulare.</summary>
    Mobile,

    /// <summary>Telefono di casa.</summary>
    Home,

    /// <summary>Fax.</summary>
    Fax,

    /// <summary>Altro recapito.</summary>
    Other,
}

/// <summary>Stato di presenza di un interno, ricavato dal PBX.</summary>
/// <remarks>
/// Trasforma il trasferimento da tentativo a decisione informata. È l'informazione
/// che l'operatore vedente ottiene guardando i LED del pannello e che senza questa
/// funzione manca del tutto a chi non vede (ANALISI §16.2, S2).
/// </remarks>
public enum PresenceState
{
    /// <summary>Presenza non nota: il provider non la fornisce o non è ancora arrivata.</summary>
    Unknown,

    /// <summary>Interno registrato e libero.</summary>
    Available,

    /// <summary>Interno in conversazione.</summary>
    Busy,

    /// <summary>Interno che sta squillando.</summary>
    Ringing,

    /// <summary>Interno in "non disturbare".</summary>
    DoNotDisturb,

    /// <summary>Interno assente o in pausa.</summary>
    Away,

    /// <summary>
    /// Interno non registrato: il telefono è spento o scollegato. Trasferire qui
    /// significa quasi certamente perdere il chiamante, quindi va avvisato prima.
    /// </summary>
    Offline,
}

/// <summary>Un recapito telefonico di un contatto.</summary>
/// <param name="Number">Numero, nella forma memorizzata.</param>
/// <param name="Kind">Tipo di recapito.</param>
/// <param name="IsPrimary">Se è il recapito da usare per la chiamata rapida.</param>
public sealed record PhoneNumber(string Number, PhoneNumberKind Kind, bool IsPrimary = false)
{
    /// <summary>
    /// Il nome del recapito, quando l'ha scelto l'operatore: un campo numero della
    /// rubrica personale, per esempio «Telefono di casa».
    /// </summary>
    /// <remarks>
    /// Un campo numero è un recapito con un nome, e non una seconda specie di dato: così
    /// si chiama, riconosce chi telefona e si trova cercando il numero per le stesse
    /// strade degli altri (docs/ANALISI-RUBRICA-PERSONALE.md, §4.9). Senza nome non si
    /// scrive nell'archivio, che resta com'era per tutti gli altri recapiti.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Label { get; init; }
}

/// <summary>Un campo di testo aggiunto dall'operatore a un contatto personale.</summary>
/// <param name="Name">Il nome del campo, per esempio «Codice cliente».</param>
/// <param name="Value">Il valore.</param>
public sealed record ContactField(string Name, string Value);

/// <summary>Che cosa risponde a una voce della rubrica.</summary>
/// <remarks>
/// <para>
/// <b>Non è una classificazione anagrafica, è ciò che l'operatore deve sapere prima
/// di comporre.</b> Una rubrica di ente non contiene solo persone: contiene
/// ambulatori, stanze di reparto, apparecchi fax e telefoni che squillano solo
/// quando la telefonia ordinaria è interrotta. Sono tutte righe con un nome e un
/// numero, indistinguibili in un elenco letto a voce, e ognuna cambia il modo in cui
/// ci si presenta — o se convenga chiamare.
/// </para>
/// <para>
/// Il caso che ha motivato il campo è il fax: comporre un numero di fax produce un
/// portante che chi non vede riconosce solo dopo averlo sentito, e nel frattempo la
/// chiamata in attesa è rimasta ferma.
/// </para>
/// </remarks>
public enum ContactKind
{
    /// <summary>Non determinato: la sorgente non dà elementi per deciderlo.</summary>
    Unknown,

    /// <summary>Una persona, con nome e cognome.</summary>
    Person,

    /// <summary>Un servizio, un ambulatorio, una stanza: risponde chi c'è.</summary>
    Service,

    /// <summary>Un apparecchio fax: comporre questo numero non mette in contatto con nessuno.</summary>
    Fax,

    /// <summary>Un recapito di emergenza, da usare solo nella circostanza per cui esiste.</summary>
    Emergency,

    /// <summary>
    /// Un numero breve: un codice abbreviato che il centralino espande su un
    /// recapito esterno.
    /// </summary>
    ShortCode,
}

/// <summary>Un contatto della rubrica.</summary>
/// <remarks>
/// <para>
/// Due campi meritano una nota, perché non compaiono nelle rubriche dei softphone
/// generalisti e sono qui per ragioni operative precise:
/// </para>
/// <list type="bullet">
///   <item>
///     <description>
///     <c>PhoneticName</c>: la sintesi vocale pronuncia male molti cognomi
///     italiani. Un operatore che sente "Ceccherini" letto male lo ripete male al
///     telefono. Il campo consente la resa corretta senza alterare il dato
///     anagrafico usato per la ricerca.
///     </description>
///   </item>
///   <item>
///     <description>
///     <c>DoNotTransfer</c>: alcuni interni non devono ricevere trasferimenti
///     diretti (direzione, uffici riservati). Il contrassegno fa scattare una
///     conferma esplicita invece di lasciare che l'errore accada.
///     </description>
///   </item>
/// </list>
/// </remarks>
public sealed record Contact
{
    /// <summary>Identificativo locale del contatto.</summary>
    public required Guid Id { get; init; }

    /// <summary>Nome.</summary>
    public string? FirstName { get; init; }

    /// <summary>Cognome.</summary>
    public string? LastName { get; init; }

    /// <summary>Nome visualizzato; se assente si compone da nome e cognome.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Resa fonetica del nome per la sintesi vocale.</summary>
    public string? PhoneticName { get; init; }

    /// <summary>Organizzazione o ente di appartenenza.</summary>
    public string? Organization { get; init; }

    /// <summary>Reparto o ufficio.</summary>
    public string? Department { get; init; }

    /// <summary>Qualifica.</summary>
    public string? JobTitle { get; init; }

    /// <summary>
    /// Tipo di voce: distingue per esempio un interno da un reparto, da un
    /// servizio o da un numero di emergenza.
    /// </summary>
    /// <remarks>
    /// In una rubrica di grandi dimensioni è il campo che permette all'operatore di
    /// capire, sentendo un risultato di ricerca, se sta per chiamare una persona o
    /// un servizio. Cambia il modo in cui si presenta al telefono.
    /// </remarks>
    public string? Category { get; init; }

    /// <summary>
    /// Entità a cui la voce fa riferimento: il reparto di un medico, il servizio a
    /// cui appartiene un numero.
    /// </summary>
    public string? RelatedTo { get; init; }

    /// <summary>Edificio o padiglione.</summary>
    /// <remarks>
    /// Insieme a <see cref="Floor"/> risponde alla domanda che un centralino di una
    /// struttura complessa riceve di continuo: non "qual è il numero" ma "dove si
    /// trova". Per questo entrambi sono ricercabili e compaiono nella lettura del
    /// contatto, invece di finire fra le note.
    /// </remarks>
    public string? Building { get; init; }

    /// <summary>Piano.</summary>
    public string? Floor { get; init; }

    /// <summary>Indirizzo di posta elettronica.</summary>
    public string? Email { get; init; }

    /// <summary>Note libere.</summary>
    public string? Notes { get; init; }

    /// <summary>
    /// I campi di testo aggiunti dall'operatore. I campi numero stanno fra i
    /// <see cref="Numbers"/>, con il loro <see cref="PhoneNumber.Label"/>.
    /// </summary>
    public IReadOnlyList<ContactField> ExtraFields { get; init; } = [];

    /// <summary>Recapiti telefonici.</summary>
    public IReadOnlyList<PhoneNumber> Numbers { get; init; } = [];

    /// <summary>Se il contatto è fra i preferiti.</summary>
    public bool IsFavorite { get; init; }

    /// <summary>Slot di chiamata rapida assegnato, da 1 a 20.</summary>
    public int? SpeedDialSlot { get; init; }

    /// <summary>Contrassegno VIP: fa scattare suoneria e priorità dedicate.</summary>
    public bool IsVip { get; init; }

    /// <summary>Se il contatto non deve ricevere trasferimenti senza conferma esplicita.</summary>
    public bool DoNotTransfer { get; init; }

    /// <summary>Che cosa risponde a questa voce.</summary>
    /// <remarks>
    /// Ricavato dalla sorgente al momento dell'importazione — vedi
    /// <c>ContactKindRules</c> — e non modificabile a mano: viene dal dato, e una
    /// correzione manuale sarebbe cancellata al primo riallineamento.
    /// </remarks>
    public ContactKind Kind { get; init; } = ContactKind.Unknown;

    /// <summary>Sorgente da cui il contatto proviene.</summary>
    public string Source { get; init; } = "Locale";

    /// <summary>
    /// La provenienza dei contatti che l'operatore scrive di suo pugno.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Non si confonde con le altre, che hanno tutte un prefisso: «CSV: …», «Rubrica
    /// cifrata: …», «SQL Server: …», «Directory LDAP: …», «Contatti di Outlook». Il
    /// riallineamento e l'importazione svuotano solo la propria provenienza, quindi
    /// queste voci sopravvivono a tutti e due (docs/ANALISI-RUBRICA-PERSONALE.md, §4.1).
    /// </para>
    /// <para>
    /// <b>Si modificano e si cancellano solo loro.</b> Le altre le riscrive il prossimo
    /// riallineamento, e una correzione fatta a mano sparirebbe senza preavviso.
    /// </para>
    /// </remarks>
    public const string PersonalSource = "Rubrica personale";

    /// <summary>Se il contatto è della rubrica personale, cioè scritto dall'operatore.</summary>
    public bool IsPersonal => string.Equals(Source, PersonalSource, StringComparison.Ordinal);

    /// <summary>Istante dell'ultimo aggiornamento.</summary>
    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>Presenza corrente dell'interno, se il contatto ne ha uno monitorato.</summary>
    public PresenceState Presence { get; init; } = PresenceState.Unknown;

    /// <summary>Nome da mostrare, composto se <see cref="DisplayName"/> è assente.</summary>
    /// <remarks>
    /// <para>
    /// <b>Quando non c'è una persona, il nome della voce è la sua descrizione.</b> In
    /// una rubrica ospedaliera le righe senza cognome sono la maggioranza — ambulatori,
    /// stanze di reparto, fax, telefoni di emergenza — e sono proprio quelle che
    /// l'operatore cerca più spesso. Prima si ricadeva direttamente sul numero, e un
    /// elenco di risultati si leggeva «2033, 2091, 2095»: informazione che l'operatore
    /// ha già davanti e che non gli dice quale delle tre sia l'accettazione.
    /// </para>
    /// <para>
    /// L'ultima risorsa resta il numero: restituire una stringa vuota produrrebbe una
    /// riga di elenco che lo screen reader legge come silenzio, cioè una voce
    /// invisibile a chi non vede. Per la stessa ragione non è il nome da dare a una
    /// chiamata, dove il numero c'è già: lì serve <see cref="NameOrDescription"/>.
    /// </para>
    /// </remarks>
    public string EffectiveDisplayName => NameOrDescription ?? PrimaryNumber ?? string.Empty;

    /// <summary>
    /// Nome della voce — nominativo, nome e cognome oppure descrizione — oppure
    /// <c>null</c> se la voce ha soltanto numeri.
    /// </summary>
    /// <remarks>
    /// <para>
    /// È <see cref="EffectiveDisplayName"/> senza l'ultima risorsa. Un elenco ha bisogno
    /// di una riga che si legga sempre, e lì il numero al posto del nome è giusto; il
    /// nome di una chiamata no, perché il numero lo accompagna già. Una voce senza nome
    /// che prestava il proprio numero faceva comparire «Chiamata da: 4021 (4021)».
    /// </para>
    /// <para>
    /// Il recapito dell'ultima risorsa, per giunta, è il primario e non per forza
    /// quello che sta chiamando: per una voce con il cellulare contrassegnato come
    /// primario, una chiamata dall'interno avrebbe mostrato il cellulare come nome.
    /// </para>
    /// <para>
    /// <b>Un campo fatto solo di trattini, punti o spazi vale come vuoto.</b> La rubrica
    /// del centralino scrive «-» in nome e cognome degli interni non assegnati, e la
    /// voce si chiamava «- -»: nell'elenco una riga che lo screen reader legge come
    /// silenzio, e negli annunci «trasferito a - -». Si guarda il campo e non il
    /// risultato, così «-» come nome e «Rossi» come cognome danno «Rossi» e non
    /// «- Rossi». Vale anche per le voci già nell'archivio, senza reimportarle.
    /// </para>
    /// </remarks>
    public string? NameOrDescription
    {
        get
        {
            if (Pronounceable(DisplayName) is { } nome) return nome;

            var composed = string.Join(
                ' ',
                new[] { FirstName, LastName }.Select(Pronounceable).OfType<string>());

            if (composed.Length > 0) return composed;

            return Pronounceable(Category);
        }
    }

    /// <summary>
    /// Il testo, se contiene almeno una lettera o una cifra; altrimenti <c>null</c>.
    /// </summary>
    /// <param name="value">Campo della voce di rubrica.</param>
    /// <remarks>
    /// «-», «- -», «.», «--»: sono i segnaposto con cui le sorgenti riempiono un campo
    /// vuoto, e la sintesi li tace. Trattarli come un nome produce righe ed annunci che
    /// chi non vede sente come vuoti.
    /// </remarks>
    public static string? Pronounceable(string? value)
        => value is not null && value.Any(char.IsLetterOrDigit) ? value : null;

    /// <summary>
    /// Come si pronuncia il tipo di voce, oppure <c>null</c> se non aggiunge nulla.
    /// </summary>
    /// <remarks>
    /// <see cref="ContactKind.Person"/> e <see cref="ContactKind.Service"/> tacciono, e
    /// non è una dimenticanza: sono i due casi ordinari, quelli in cui la descrizione
    /// dice già che cosa si sta chiamando. Dirlo comunque costerebbe una parola su ogni
    /// risultato scorso per informare solo nei casi in cui l'operatore lo sapeva già.
    /// Parlano i tre casi che cambiano una decisione.
    /// </remarks>
    public string? KindSpeech => Kind switch
    {
        ContactKind.Fax => "fax",
        ContactKind.Emergency => "emergenza",
        ContactKind.ShortCode => "numero breve",
        _ => null,
    };

    /// <summary>
    /// L'avvertimento sul tipo di voce, quando il nominativo non lo dà già.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Sui fax il tipo è quasi sempre ridondante, e lo è per costruzione.</b> Una
    /// voce viene riconosciuta come fax proprio perché la sua descrizione comincia con
    /// quella parola, e sulle voci senza persona la descrizione è anche il nominativo:
    /// l'avvertimento produrrebbe «fax, Fax Accettazione DH». Vale lo stesso per
    /// «emergenza», che compare dentro la descrizione da cui è stato ricavato.
    /// </para>
    /// <para>
    /// <b>Resta invece nei due casi in cui informa davvero</b>: il fax intestato a una
    /// persona, dove il nominativo è il cognome e nient'altro direbbe che quel numero è
    /// un apparecchio; e il numero breve, che viene da un contrassegno della sorgente e
    /// non da una parola, quindi «MILANO POLICLINICO» non lo lascia intuire.
    /// </para>
    /// <para>
    /// <see cref="KindSpeech"/> resta la forma grezza e non va sostituita da questa: è
    /// quella che rende cercabile «fax» anche sulle voci dove qui si tace.
    /// </para>
    /// </remarks>
    public string? KindNotice
    {
        get
        {
            if (KindSpeech is not { } tipo) return null;

            return EffectiveDisplayName.Contains(tipo, StringComparison.OrdinalIgnoreCase)
                ? null
                : tipo;
        }
    }

    /// <summary>Nome da pronunciare, con la resa fonetica se presente.</summary>
    public string SpeechName => Pronounceable(PhoneticName) ?? EffectiveDisplayName;

    /// <summary>
    /// Collocazione fisica in forma pronunciabile, oppure <c>null</c> se ignota.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Restituisce per esempio "padiglione B, piano 2". Se un solo campo è
    /// valorizzato compone solo quello: dire "piano 2" senza sapere di quale
    /// edificio è comunque più utile che tacere, mentre una formula fissa con
    /// pezzi vuoti verrebbe letta come "padiglione, piano 2" e confonderebbe.
    /// </para>
    /// <para>
    /// <b>La parola non si aggiunge se il dato la porta già.</b> Molte rubriche
    /// scrivono per esteso "Padiglione Barbieri" e "Piano Secondo", e anteporre
    /// comunque l'etichetta produrrebbe "padiglione Padiglione Barbieri": una
    /// ripetizione che a schermo si perdona e in ascolto no, perché ogni parola
    /// costa tempo e chi ascolta a velocità alta sente due volte la stessa cosa
    /// senza capire se sia un errore del dato.
    /// </para>
    /// </remarks>
    public string? LocationSpeech
    {
        get
        {
            var parts = new List<string>(2);

            if (!string.IsNullOrWhiteSpace(Building)) parts.Add(WithLabel("padiglione", Building));
            if (!string.IsNullOrWhiteSpace(Floor)) parts.Add(WithLabel("piano", Floor));

            return parts.Count == 0 ? null : string.Join(", ", parts);
        }
    }

    /// <summary>
    /// Antepone l'etichetta al valore, a meno che il valore non cominci già con quella.
    /// </summary>
    /// <param name="label">Parola da anteporre, in minuscolo.</param>
    /// <param name="value">Valore letto dalla rubrica.</param>
    /// <remarks>
    /// Il confronto pretende che dopo la parola ci sia un separatore: senza,
    /// "Pianoterra" verrebbe scambiato per un piano già etichettato e resterebbe
    /// senza la sua parola. La forma originale del dato viene conservata — se la
    /// rubrica scrive "Padiglione" con la maiuscola, si legge com'è scritto.
    /// </remarks>
    private static string WithLabel(string label, string value)
    {
        var trimmed = value.Trim();

        if (trimmed.Length > label.Length
            && trimmed.StartsWith(label, StringComparison.OrdinalIgnoreCase)
            && !char.IsLetterOrDigit(trimmed[label.Length]))
        {
            return trimmed;
        }

        return $"{label} {trimmed}";
    }

    /// <summary>
    /// Descrizione completa del contatto per la lettura a richiesta.
    /// </summary>
    /// <remarks>
    /// <para>
    /// L'ordine segue l'utilità decrescente per chi ascolta: che cosa è, chi è, che
    /// cosa fa, dove sta, a chi fa capo. L'operatore interrompe appena ha
    /// l'informazione che cercava, quindi ciò che serve più spesso va detto prima.
    /// </para>
    /// <para>
    /// <b>Il tipo di voce viene prima del nome</b> nei soli casi in cui parla — fax,
    /// emergenza, numero breve — perché è l'unico elemento che può far decidere di
    /// <i>non</i> comporre: sentirlo dopo il nome e la descrizione significa averlo
    /// saputo quando la mano è già sul tastierino.
    /// </para>
    /// <para>
    /// <b>La descrizione non si ripete quando è già il nome.</b> Per le voci senza
    /// persona <see cref="EffectiveDisplayName"/> ricade proprio su
    /// <see cref="Category"/>, e ripeterla produrrebbe «Ambulatorio, Ambulatorio»:
    /// a schermo si perdona, in ascolto è tempo speso due volte per niente.
    /// </para>
    /// </remarks>
    public string FullSpeechDescription
    {
        get
        {
            var parts = new List<string>(6);

            if (KindNotice is { } kind) parts.Add(kind);

            var name = SpeechName;
            parts.Add(name);

            if (!string.IsNullOrWhiteSpace(Category)
                && !string.Equals(Category, name, StringComparison.OrdinalIgnoreCase))
            {
                parts.Add(Category);
            }

            if (!string.IsNullOrWhiteSpace(Department)) parts.Add(Department);
            if (LocationSpeech is { } location) parts.Add(location);
            if (!string.IsNullOrWhiteSpace(Organization)) parts.Add(Organization);
            if (!string.IsNullOrWhiteSpace(RelatedTo)) parts.Add($"riferimento {RelatedTo}");

            return string.Join(", ", parts);
        }
    }

    /// <summary>Recapito predefinito: il primario, altrimenti il primo interno, altrimenti il primo disponibile.</summary>
    public string? PrimaryNumber
        => Numbers.FirstOrDefault(n => n.IsPrimary)?.Number
           ?? Numbers.FirstOrDefault(n => n.Kind == PhoneNumberKind.Extension)?.Number
           ?? Numbers.FirstOrDefault()?.Number;

    /// <summary>Interno del centralino, se il contatto ne ha uno.</summary>
    /// <remarks>
    /// Diverso da <see cref="PrimaryNumber"/>, che privilegia il recapito
    /// contrassegnato come primario anche quando è un cellulare. Dove si cerca un
    /// nome per passargli una chiamata, l'interno è il numero giusto: è quello che
    /// squilla sulla scrivania, ed è l'unico che regge un trasferimento.
    /// </remarks>
    public string? ExtensionNumber
        => Numbers.FirstOrDefault(n => n.Kind == PhoneNumberKind.Extension)?.Number;

    /// <summary>
    /// I recapiti diversi da <see cref="PrimaryNumber"/>, nell'ordine della sorgente.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>È il «secondo numero» della procedura di importazione</b>, e prima non lo
    /// mostrava nessuno. Arrivava in archivio, la ricerca lo trovava, ma la tabella
    /// della rubrica, la scheda e l'anteprima dicevano il solo numero predefinito: chi
    /// abbinava la colonna «Telefono» di un elenco di numeri brevi — il numero per
    /// esteso a cui il codice rimanda, 6000 → 03665635293 — non lo ritrovava da nessuna
    /// parte e concludeva che l'abbinamento non avesse funzionato.
    /// </para>
    /// <para>
    /// Lo stesso numero abbinato a due colonne compare una volta sola: ripeterlo
    /// farebbe pensare a due recapiti dove ce n'è uno.
    /// </para>
    /// <para>
    /// I campi numero della rubrica personale, i recapiti con un
    /// <see cref="PhoneNumber.Label"/>, non ci sono: si dicono e si esportano con il
    /// loro nome, e qui sarebbero detti due volte.
    /// </para>
    /// </remarks>
    public IReadOnlyList<string> OtherNumbers
    {
        get
        {
            var predefinito = PrimaryNumber;

            return
            [
                .. Numbers
                    .Where(n => string.IsNullOrWhiteSpace(n.Label))
                    .Select(n => n.Number)
                    .Where(n => !string.IsNullOrWhiteSpace(n)
                                && !string.Equals(n, predefinito, StringComparison.Ordinal))
                    .Distinct(StringComparer.Ordinal),
            ];
        }
    }
}
