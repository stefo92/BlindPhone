using System.Globalization;
using System.Text;
using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BlindPhone.Contacts;

/// <summary>
/// Mappatura fra le colonne di un file CSV e i campi del contatto.
/// </summary>
/// <remarks>
/// La mappatura è salvabile come profilo riutilizzabile. Serve perché l'importazione
/// della rubrica è quasi sempre un'operazione ricorrente, non una tantum: l'ufficio
/// personale riesporta il file a ogni cambio di organico, e rifare la mappatura ogni
/// volta è il motivo per cui, nella pratica, le rubriche smettono di essere
/// aggiornate dopo pochi mesi.
/// </remarks>
public sealed record CsvColumnMapping
{
    /// <summary>Colonna del nome.</summary>
    public string? FirstName { get; init; }

    /// <summary>Colonna del cognome.</summary>
    public string? LastName { get; init; }

    /// <summary>Colonna del nome visualizzato.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Colonna dell'interno.</summary>
    public string? Extension { get; init; }

    /// <summary>Colonna del telefono di ufficio.</summary>
    public string? WorkPhone { get; init; }

    /// <summary>Colonna del cellulare.</summary>
    public string? MobilePhone { get; init; }

    /// <summary>Colonna della posta elettronica.</summary>
    public string? Email { get; init; }

    /// <summary>Colonna dell'organizzazione.</summary>
    public string? Organization { get; init; }

    /// <summary>Colonna del reparto.</summary>
    public string? Department { get; init; }

    /// <summary>Colonna della qualifica.</summary>
    public string? JobTitle { get; init; }

    /// <summary>Colonna della resa fonetica del nome.</summary>
    public string? PhoneticName { get; init; }

    /// <summary>Colonna del tipo di voce.</summary>
    public string? Category { get; init; }

    /// <summary>Colonna delle note.</summary>
    /// <remarks>
    /// Serve alla rubrica personale (D2 di docs/ANALISI-RUBRICA-PERSONALE.md): le note
    /// si esportano, e un salvataggio reimportato non deve perderle. Dove la sorgente
    /// scarta valori che non sono numeri, la nota del file viene prima e quelli dopo.
    /// </remarks>
    public string? Notes { get; init; }

    /// <summary>Colonna dell'entità di riferimento.</summary>
    public string? RelatedTo { get; init; }

    /// <summary>Colonna dell'edificio o padiglione.</summary>
    public string? Building { get; init; }

    /// <summary>Colonna del piano.</summary>
    public string? Floor { get; init; }

    /// <summary>
    /// Le colonne che diventano campi supplementari dei contatti personali (D22 di
    /// docs/ANALISI-RUBRICA-PERSONALE.md).
    /// </summary>
    /// <remarks>
    /// Le sceglie <see cref="ContactCsvExport.PersonalFieldColumns"/>, e solo per
    /// un'importazione nella rubrica personale: nella rubrica dell'ente le colonne non
    /// abbinate restano fuori, come sempre.
    /// </remarks>
    public IReadOnlyList<PersonalFieldColumn> PersonalFieldColumns { get; init; } = [];

    /// <summary>I titoli delle colonne abbinate a un campo di sempre, strutturali comprese.</summary>
    public IEnumerable<string> MappedColumns()
        => new[]
            {
                FirstName, LastName, DisplayName, Extension, WorkPhone, MobilePhone, Email,
                Organization, Department, JobTitle, PhoneticName, Category, Notes, RelatedTo,
                Building, Floor, EntryKey, ShortCodeFlag, InactiveFlag, UpdatedAt,
            }
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c!.Trim());

    // -----------------------------------------------------------------------
    // Colonne strutturali
    //
    // NON SONO SCELTE DELL'OPERATORE, E PER QUESTO NON STANNO NELLA PROCEDURA
    // GUIDATA.
    //
    // Le voci qui sopra rispondono a "da quale colonna prendo il reparto", che e'
    // una domanda a cui l'operatore sa rispondere guardando il file. Queste
    // rispondono a "come e' fatta questa rubrica", che e' un fatto della sorgente:
    // le riempie il profilo riconosciuto, e chiederle a chi importa significherebbe
    // pretendere che conosca lo schema del gestionale dell'ente.
    // -----------------------------------------------------------------------

    /// <summary>
    /// Colonna che identifica la voce nella sorgente, in modo stabile nel tempo.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>È la colonna che tiene i preferiti attaccati alla voce giusta.</b> Senza,
    /// l'identità si compone da nome e primo numero, e in una rubrica dove più voci
    /// condividono un interno — l'accettazione e la stanza infermieri sullo stesso
    /// apparecchio — due righe diverse producono la stessa identità e si
    /// sovrascrivono a vicenda: una delle due sparisce dalla rubrica senza che nulla
    /// lo segnali.
    /// </para>
    /// </remarks>
    public string? EntryKey { get; init; }

    /// <summary>
    /// Colonna che marca la voce come codice abbreviato invece che come contatto.
    /// </summary>
    /// <remarks>
    /// <para>
    /// I numeri brevi sono l'elenco esterno del centralino — altri ospedali, ditte,
    /// cellulari di reperibili — e nelle rubriche dei gestionali stanno nella stessa
    /// tabella dei contatti interni. Tenerli distinti evita che chi cerca un reparto
    /// se li ritrovi in mezzo ai risultati.
    /// </para>
    /// <para>
    /// È l'unica colonna strutturale che si riconosce anche dal nome, oltre che dal
    /// profilo: un CSV preparato a mano non ha un profilo, e una colonna «Numero
    /// breve» con «Sì» e «No» dice da sola che cosa contiene. Il nome deve
    /// corrispondere per intero, vedi <see cref="Guess"/>.
    /// </para>
    /// </remarks>
    public string? ShortCodeFlag { get; init; }

    /// <summary>Colonna che marca la voce come non più in uso.</summary>
    /// <remarks>
    /// Una voce disattivata resta in tabella perché il gestionale ne conserva lo
    /// storico. In rubrica sarebbe un numero che non risponde più, indistinguibile
    /// dagli altri finché non lo si compone.
    /// </remarks>
    public string? InactiveFlag { get; init; }

    /// <summary>Colonna con la data dell'ultima modifica nella sorgente.</summary>
    public string? UpdatedAt { get; init; }

    /// <summary>
    /// Mappatura che tenta di indovinare le colonne dai nomi più comuni.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>I profili noti vengono prima dell'euristica.</b> Il riconoscimento per nome
    /// di colonna funziona sulle esportazioni scritte per essere lette da un umano, e
    /// fallisce sulle tabelle vere dei gestionali, dove le colonne si chiamano
    /// <c>_extn_num</c> e <c>_initials</c>. Su quelle non fallisce in modo evidente:
    /// abbina la colonna sbagliata, e la rubrica risulta importata.
    /// </para>
    /// <para>
    /// Il rilevamento automatico va sempre mostrato e confermato dall'operatore, mai
    /// applicato in silenzio: un file mappato male produce una rubrica in cui i
    /// numeri appartengono alle persone sbagliate, e l'errore si scopre solo
    /// trasferendo una chiamata alla persona sbagliata.
    /// </para>
    /// </remarks>
    public static CsvColumnMapping Guess(IEnumerable<string> headers)
    {
        var columnsForProfile = headers as IReadOnlyList<string> ?? [.. headers];

        if (ContactSourceProfile.Recognize(columnsForProfile) is { } profilo) return profilo.Mapping;

        return GuessByName(columnsForProfile);
    }

    /// <summary>Mappatura indovinata dai soli nomi delle colonne.</summary>
    /// <param name="headers">Intestazioni della sorgente.</param>
    private static CsvColumnMapping GuessByName(IEnumerable<string> headers)
    {
        // LE INTESTAZIONI DI UNA RUBRICA VERA NON SONO UN INSIEME ORDINATO E DISTINTO.
        //
        // Capita che una colonna si ripeta, che qualcuna resti senza nome e che fra i
        // titoli finiscano residui dell'esportazione. Costruire un dizionario dando per
        // scontato il contrario faceva fallire l'importazione con un'eccezione, prima
        // ancora di mostrare la mappatura da confermare: l'operatore vedeva un errore
        // tecnico e non aveva modo di sapere che bastava rinominare una colonna.
        //
        // Vince la prima occorrenza, ed e' un ordine che si puo' spiegare: e' quella
        // che si incontra per prima scorrendo il file. Per questo si conserva l'ordine
        // delle colonne invece di affidarsi a quello di un dizionario, che non e'
        // garantito e renderebbe la scelta imprevedibile fra un'esecuzione e l'altra.
        var columns = new List<(string Key, string Words, string Header)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var header in headers)
        {
            var key = header?.Trim().ToLowerInvariant();

            // Una colonna senza nome non e' mappabile, e va scartata prima del
            // confronto parziale: la stringa vuota e' contenuta in qualunque
            // intestazione, quindi verrebbe accettata per il primo campo cercato e
            // mapperebbe una colonna a caso.
            if (string.IsNullOrEmpty(key)) continue;
            if (!seen.Add(key)) continue;

            // «Telefono di casa (numero)» e' un campo numero della rubrica personale,
            // scritto cosi' dall'esportazione (D22 di docs/ANALISI-RUBRICA-PERSONALE.md):
            // non e' il telefono ne' l'interno di nessuno. Lasciata qui, il confronto per
            // parole la prenderebbe per l'uno o per l'altro.
            if (key.EndsWith(PersonalFields.NumberColumnSuffix.Trim(), StringComparison.Ordinal)) continue;

            columns.Add((key, Words(header!), header!));
        }

        // IL CONFRONTO VA DAL PIU' SICURO AL MENO SICURO, IN TRE PASSI.
        //
        // 1. Il titolo, letto a parole, e' la parola cercata: "_Nome" e' "nome".
        // 2. Il titolo contiene la parola cercata all'inizio di una delle sue parole:
        //    "_NumeroInterno" e' "numero interno", e contiene "interno".
        // 3. Il titolo contiene la parola cercata in un punto qualunque, com'era prima:
        //    resta per i titoli scritti tutti attaccati, "telefonoufficio".
        //
        // Prima c'erano solo il primo e il terzo, e il primo confrontava il titolo
        // grezzo. Sulle tabelle dei gestionali, dove i titoli portano un prefisso, il
        // primo non scattava mai e decideva il terzo: "nome" si trovava dentro
        // "_Cognome", e il cognome finiva anche nella casella del nome.
        string? Find(params string[] candidates)
        {
            foreach (var candidate in candidates)
            {
                var parole = Words(candidate);

                foreach (var (_, words, header) in columns)
                {
                    if (string.Equals(words, parole, StringComparison.Ordinal)) return header;
                }
            }

            foreach (var candidate in candidates)
            {
                var parole = Words(candidate);

                foreach (var (_, words, header) in columns)
                {
                    if (StartsAWord(words, parole)) return header;
                }
            }

            foreach (var candidate in candidates)
            {
                foreach (var (key, _, header) in columns)
                {
                    if (key.Contains(candidate, StringComparison.Ordinal)) return header;
                }
            }

            return null;
        }

        string? FindExact(params string[] candidates)
        {
            foreach (var candidate in candidates)
            {
                var parole = Words(candidate);

                foreach (var (_, words, header) in columns)
                {
                    if (string.Equals(words, parole, StringComparison.Ordinal)) return header;
                }
            }

            return null;
        }

        // "numero" copre il caso in cui la rubrica non distingua fra interno e
        // numero diretto, che e' la norma nelle esportazioni dai gestionali.
        var extension = Find("interno", "numero", "extension", "ext");

        // "alternativo" ed "esterno" sono i titoli con cui le rubriche degli enti
        // chiamano il secondo recapito: l'apparecchio alternativo della postazione, il
        // numero da fuori. Vengono dopo quelli che dicono "telefono", che restano
        // preferiti dove ci sono entrambi.
        var workPhone = Find("telefono", "phone", "business", "diretto", "alternativo", "esterno");
        var mobilePhone = Find("cellulare", "mobile", "cell");

        // Una colonna e' un recapito solo: abbinata due volte darebbe alla voce lo
        // stesso numero come principale e come secondo.
        if (workPhone == extension) workPhone = null;
        if (mobilePhone == extension || mobilePhone == workPhone) mobilePhone = null;

        // LA COLONNA DEI NUMERI BREVI SI RICONOSCE SOLO PER NOME ESATTO, E SOLO SE NON
        // E' GIA' LA COLONNA DEL NUMERO.
        //
        // "Numero breve" e' il titolo naturale tanto del contrassegno ("Si'") quanto
        // del codice stesso ("6206"). Nel secondo caso la colonna porta il numero da
        // comporre, e trattarla anche come contrassegno non farebbe danni, perche' un
        // codice non vale come "si'", ma farebbe dire all'operatore che il file
        // distingue i numeri brevi quando non e' vero.
        var shortCodeFlag = FindExact("numero breve", "numero_breve", "breve", "codice breve", "shortcode", "short code");

        if (shortCodeFlag is not null
            && (shortCodeFlag == extension || shortCodeFlag == workPhone || shortCodeFlag == mobilePhone))
        {
            shortCodeFlag = null;
        }

        var firstName = Find("nome", "firstname", "first_name", "given");
        var lastName = Find("cognome", "lastname", "last_name", "surname");

        // Una colonna sola per nome e cognome e' il cognome, oppure il nominativo
        // intero: in nessuno dei due casi va ripetuta come nome, che produrrebbe
        // «Rossi Rossi».
        if (firstName == lastName) firstName = null;

        // "struttura" e' il reparto nelle rubriche ospedaliere — la struttura
        // complessa, la struttura semplice — ed e' li' che chi importa la abbina. Come
        // organizzazione resta solo se il reparto ha una colonna sua: la stessa
        // colonna in due campi verrebbe letta due volte in ogni scheda.
        var department = Find("reparto", "unita", "department", "servizio", "struttura");
        var organization = Find("struttura", "azienda", "ente", "organization", "company");
        if (organization == department) organization = null;

        return new CsvColumnMapping
        {
            // "nominativo" viene cercato per primo fra i nomi visualizzati perche'
            // e' l'intestazione tipica delle rubriche degli enti italiani, dove il
            // nome non e' spezzato in nome e cognome.
            DisplayName = Find("nominativo", "displayname", "display_name", "fullname", "denominazione"),
            FirstName = firstName,
            LastName = lastName,

            Extension = extension,
            WorkPhone = workPhone,
            MobilePhone = mobilePhone,
            ShortCodeFlag = shortCodeFlag,

            Email = Find("email", "mail", "posta"),
            Organization = organization,
            Department = department,
            JobTitle = Find("qualifica", "ruolo", "title", "mansione"),
            PhoneticName = Find("fonetico", "phonetic", "pronuncia"),

            // "descrizione" e' il titolo con cui le rubriche degli enti indicano che
            // cos'e' una voce — "Ambulatorio", "Sala operatoria", "Reperibile" — ed e'
            // l'informazione che dice all'operatore chi gli rispondera'. Viene dopo
            // "tipo" e "categoria": dove ci sono entrambe le colonne, quella dedicata
            // vince su quella descrittiva.
            //
            // Non sta fra i titoli del nome visualizzato, e non e' una svista: il nome
            // visualizzato, quando c'e', vince sulla composizione di nome e cognome, e
            // una descrizione finita li' cancellerebbe "Mario Rossi" dalla rubrica.
            //
            // "destinazione d'uso" e' lo stesso dato scritto dagli uffici tecnici:
            // che cosa c'e' in quel locale. Si cerca per intero, perche' "destinazione"
            // da sola, in un elenco di numeri brevi, e' il numero a cui il codice porta.
            Category = Find("tipo", "categoria", "descrizione", "category", "kind", "destinazione uso", "destinazione d uso"),
            RelatedTo = Find("relativo", "riferimento", "afferenza", "related"),
            Building = Find("padiglione", "edificio", "building", "blocco", "sede"),
            Floor = Find("piano", "floor", "livello"),
            Notes = Find("note", "notes", "annotazioni", "nota"),
        };
    }

    /// <summary>
    /// Il titolo di una colonna letto a parole: minuscolo, con uno spazio fra una
    /// parola e l'altra.
    /// </summary>
    /// <param name="header">Titolo come sta nella sorgente.</param>
    /// <remarks>
    /// Separano le parole i trattini bassi, i trattini, i punti, gli apostrofi e gli
    /// spazi, e il passaggio da minuscola a maiuscola. Sono i modi in cui i gestionali
    /// scrivono un titolo di più parole: <c>_NumeroInterno</c>,
    /// <c>_Destinazione_uso</c>, <c>first_name</c>, <c>Destinazione d'uso</c>.
    /// </remarks>
    internal static string Words(string header)
    {
        var parole = new System.Text.StringBuilder(header.Length + 4);
        var precedente = '\0';

        foreach (var c in header.Trim())
        {
            if (!char.IsLetterOrDigit(c))
            {
                if (parole.Length > 0 && parole[^1] != ' ') parole.Append(' ');
            }
            else
            {
                if (char.IsUpper(c) && char.IsLower(precedente) && parole.Length > 0 && parole[^1] != ' ')
                    parole.Append(' ');

                parole.Append(char.ToLowerInvariant(c));
            }

            precedente = c;
        }

        return parole.ToString().Trim();
    }

    /// <summary>Il testo contiene le parole cercate all'inizio di una delle sue parole.</summary>
    /// <param name="words">Titolo letto a parole.</param>
    /// <param name="wanted">Parole cercate.</param>
    /// <remarks>
    /// «interno» si trova in «numero interno», mentre «nome» non si trova in
    /// «cognome»: è la differenza fra una parola del titolo e un pezzo di parola.
    /// </remarks>
    private static bool StartsAWord(string words, string wanted)
    {
        if (wanted.Length == 0) return false;

        for (var i = words.IndexOf(wanted, StringComparison.Ordinal);
             i >= 0;
             i = words.IndexOf(wanted, i + 1, StringComparison.Ordinal))
        {
            if (i == 0 || words[i - 1] == ' ') return true;
        }

        return false;
    }
}

/// <summary>
/// Sorgente di contatti da file CSV.
/// </summary>
/// <remarks>
/// <para>
/// Prevista dal capitolato e mantenuta anche con Yeastar come sorgente primaria:
/// serve per i contatti esterni al centralino, che nella pratica di una PA sono
/// molti (altri enti, fornitori, numeri di servizio) e non vivono nel PBX.
/// </para>
/// <para>
/// Il rilevamento di delimitatore e codifica è automatico ma sempre sovrascrivibile:
/// i file esportati dai gestionali italiani usano quasi sempre il punto e virgola e
/// non di rado Windows-1252, e un rilevamento sbagliato produce una rubrica di
/// caratteri illeggibili che la sintesi vocale pronuncia in modo incomprensibile.
/// </para>
/// </remarks>
public sealed class CsvContactSource : IContactSource
{
    /// <summary>Percorso del file, oppure <c>null</c> se il contenuto è in memoria.</summary>
    private readonly string? _path;

    /// <summary>Apre il contenuto dall'inizio, a ogni lettura.</summary>
    /// <remarks>
    /// Un file sul disco oppure un contenuto in memoria: la rubrica cifrata si decifra
    /// in memoria e non deve passare da un file in chiaro solo perché questa classe
    /// sappia leggerla.
    /// </remarks>
    private readonly Func<Stream> _open;

    private readonly string _name;
    private readonly CsvColumnMapping _mapping;
    private readonly ILogger<CsvContactSource> _log;
    private readonly Encoding _encoding;
    private readonly string _delimiter;

    /// <summary>Crea la sorgente.</summary>
    /// <param name="path">Percorso del file CSV.</param>
    /// <param name="mapping">Mappatura delle colonne.</param>
    /// <param name="encoding">Codifica; se omessa viene rilevata.</param>
    /// <param name="delimiter">Delimitatore; se omesso viene rilevato.</param>
    /// <param name="logger">Log diagnostico.</param>
    /// <param name="hasHeaderRecord">
    /// <c>false</c> se il file non ha la riga dei titoli: in quel caso la mappatura
    /// porta le posizioni delle colonne e la prima riga è un contatto.
    /// </param>
    public CsvContactSource(
        string path,
        CsvColumnMapping mapping,
        Encoding? encoding = null,
        string? delimiter = null,
        ILogger<CsvContactSource>? logger = null,
        bool hasHeaderRecord = true)
        : this(path, () => OpenFile(path), $"CSV: {Path.GetFileName(path)}", mapping, encoding, delimiter, logger, hasHeaderRecord)
    {
    }

    private CsvContactSource(
        string? path,
        Func<Stream> open,
        string name,
        CsvColumnMapping mapping,
        Encoding? encoding,
        string? delimiter,
        ILogger<CsvContactSource>? logger,
        bool hasHeaderRecord)
    {
        _path = path;
        _open = open;
        _name = name;
        _mapping = mapping;
        _log = logger ?? NullLogger<CsvContactSource>.Instance;
        _encoding = encoding ?? DetectEncoding(open);
        _delimiter = delimiter ?? DetectDelimiter(open, _encoding);
        _hasHeaderRecord = hasHeaderRecord;
    }

    /// <summary>
    /// Sorgente da un contenuto già in memoria, con la riga dei titoli.
    /// </summary>
    /// <param name="content">
    /// Il contenuto del CSV. Non viene copiato: resta di chi chiama, che non deve
    /// azzerarlo finché la sorgente serve.
    /// </param>
    /// <param name="name">Nome della sorgente, pronunciato e scritto come provenienza delle voci.</param>
    /// <param name="mapping">Mappatura delle colonne.</param>
    /// <param name="logger">Log diagnostico.</param>
    /// <remarks>
    /// Serve alla rubrica cifrata di BlindPhone, che si decifra in memoria: scriverla in
    /// chiaro in un file temporaneo per poterla leggere da qui annullerebbe la cifratura.
    /// </remarks>
    public static CsvContactSource FromContent(
        byte[] content,
        string name,
        CsvColumnMapping mapping,
        ILogger<CsvContactSource>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(content);

        return new CsvContactSource(
            path: null,
            () => new MemoryStream(content, writable: false),
            name,
            mapping,
            encoding: null,
            delimiter: null,
            logger,
            hasHeaderRecord: true);
    }

    /// <summary>Apre il file in sola lettura, lasciandolo leggere anche agli altri.</summary>
    /// <remarks>
    /// È la condivisione con cui lo apriva <see cref="StreamReader(string, Encoding)"/>:
    /// un file aperto in Excel continua a non lasciarsi leggere, e il motivo lo dice
    /// <see cref="ContactFileErrors"/>.
    /// </remarks>
    private static FileStream OpenFile(string path)
        => new(path, FileMode.Open, FileAccess.Read, FileShare.Read);

    /// <summary>
    /// Il file dichiara i titoli delle colonne nella prima riga.
    /// </summary>
    /// <remarks>
    /// Quando è <c>false</c> la mappatura non contiene nomi di colonna ma <b>posizioni
    /// in base uno</b>, e la prima riga del file è un contatto come tutti gli altri.
    /// </remarks>
    private readonly bool _hasHeaderRecord;

    /// <inheritdoc />
    public string Name => _name;

    /// <summary>
    /// Nome sotto cui vengono archiviati i numeri brevi del file.
    /// </summary>
    /// <remarks>
    /// È la stessa separazione delle tabelle, e per la stessa ragione: i codici
    /// abbreviati sono l'elenco esterno dell'ente, non la sua rubrica, e devono poter
    /// essere svuotati e contati per conto loro. Vedi
    /// <see cref="SqlBackup.TabularContactSource.ShortCodeSourceName"/>.
    /// </remarks>
    public string ShortCodeSourceName => $"{Name} (numeri brevi)";

    /// <summary>
    /// Tutti i nomi di sorgente che questo file può produrre.
    /// </summary>
    /// <remarks>
    /// Chi sostituisce i contatti importati in precedenza deve svuotarli tutti: un
    /// file che oggi non ha più numeri brevi lascerebbe altrimenti sulla postazione
    /// quelli di ieri, che nessuna importazione successiva nominerebbe più.
    /// </remarks>
    public IReadOnlyList<string> SourceNames => [Name, ShortCodeSourceName];

    /// <summary>
    /// Come si presentano le colonne di un file nella procedura guidata.
    /// </summary>
    /// <param name="Columns">
    /// Identificativo di ogni colonna: il titolo dichiarato, oppure la posizione in
    /// base uno quando il file non ha intestazioni.
    /// </param>
    /// <param name="Labels">
    /// Come la colonna va mostrata e pronunciata. Senza intestazioni porta un esempio
    /// preso dalla prima riga, perché «Colonna 6» da sola non dice niente mentre
    /// «Colonna 6, esempio GIULIA» dice tutto.
    /// </param>
    /// <param name="LooksHeaderless">
    /// La prima riga sembra un contatto e non una riga di titoli.
    /// </param>
    public sealed record CsvLayout(
        IReadOnlyList<string> Columns,
        IReadOnlyList<string> Labels,
        bool LooksHeaderless);

    /// <summary>
    /// Esamina il file e prepara le colonne da abbinare.
    /// </summary>
    /// <param name="path">Percorso del file.</param>
    /// <param name="hasHeaderRecord">
    /// <c>true</c> per leggere la prima riga come titoli, <c>false</c> per trattarla
    /// come un contatto. Se omesso lo decide l'euristica, che resta una proposta da
    /// confermare.
    /// </param>
    /// <remarks>
    /// <para>
    /// <b>Molte esportazioni non hanno la riga dei titoli</b>, e il danno non è solo
    /// che le colonne restano senza nome: la prima riga viene consumata come
    /// intestazione, cioè un contatto sparisce dalla rubrica a ogni importazione. Su
    /// duemila voci non si nota dal totale, e chi non c'è non risponde al telefono.
    /// </para>
    /// </remarks>
    public static CsvLayout Inspect(string path, bool? hasHeaderRecord = null)
    {
        var encoding = DetectEncoding(() => OpenFile(path));
        var delimiter = DetectDelimiter(() => OpenFile(path), encoding);

        var prime = ReadFirstRows(path, encoding, delimiter, 2);

        if (prime.Count == 0) return new CsvLayout([], [], false);

        var senzaTitoli = hasHeaderRecord is { } scelto
            ? !scelto
            : LooksLikeData(prime);

        if (!senzaTitoli)
        {
            var titoli = prime[0];
            return new CsvLayout(titoli, titoli, LooksHeaderless: false);
        }

        var colonne = new List<string>(prime[0].Count);
        var etichette = new List<string>(prime[0].Count);

        for (var i = 0; i < prime[0].Count; i++)
        {
            colonne.Add((i + 1).ToString(CultureInfo.InvariantCulture));

            var esempio = prime[0][i];
            etichette.Add(string.IsNullOrWhiteSpace(esempio)
                ? $"Colonna {i + 1} (vuota)"
                : $"Colonna {i + 1}, esempio: {esempio}");
        }

        return new CsvLayout(colonne, etichette, LooksHeaderless: true);
    }

    /// <summary>
    /// Decide se la prima riga contenga dati invece che titoli.
    /// </summary>
    /// <remarks>
    /// Il segnale è un campo di sole cifre nella stessa posizione in due righe di
    /// fila: i numeri di telefono e i codici stanno nei dati, mentre un titolo di
    /// colonna fatto di sole cifre è una rarità. Resta un'euristica, e per questo
    /// produce una proposta che l'operatore conferma, non una decisione presa da sola.
    /// </remarks>
    private static bool LooksLikeData(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        if (rows.Count < 2) return false;

        for (var i = 0; i < rows[0].Count && i < rows[1].Count; i++)
        {
            if (IsDigits(rows[0][i]) && IsDigits(rows[1][i])) return true;
        }

        return false;

        static bool IsDigits(string value)
            => !string.IsNullOrWhiteSpace(value) && value.Trim().All(char.IsAsciiDigit);
    }

    private static List<IReadOnlyList<string>> ReadFirstRows(
        string path,
        Encoding encoding,
        string delimiter,
        int count)
    {
        using var reader = new StreamReader(path, encoding);
        using var csv = new CsvReader(reader, BuildConfiguration(delimiter, hasHeaderRecord: false));

        var righe = new List<IReadOnlyList<string>>(count);

        while (righe.Count < count && csv.Read())
        {
            var riga = new List<string>();
            for (var i = 0; i < csv.Parser.Count; i++) riga.Add(csv.GetField(i) ?? string.Empty);

            righe.Add(riga);
        }

        return righe;
    }

    /// <summary>Legge le intestazioni del file, per la procedura guidata di mappatura.</summary>
    /// <param name="path">Percorso del file.</param>
    /// <returns>
    /// Le intestazioni trovate. L'elenco è vuoto <b>solo</b> se il file non ha una
    /// riga di intestazione.
    /// </returns>
    /// <exception cref="IOException">
    /// Il file non è leggibile: manca, è aperto in un altro programma, sta su una
    /// risorsa non raggiungibile.
    /// </exception>
    /// <remarks>
    /// <b>Gli errori di lettura non vengono più inghiottiti.</b> Prima qualunque
    /// eccezione diventava un elenco vuoto, e la procedura guidata concludeva che il
    /// file non avesse intestazioni: un file aperto in Excel produceva così una
    /// diagnosi sul formato, cioè un invito a cercare dalla parte sbagliata. Chi
    /// chiama traduce l'eccezione con <see cref="ContactFileErrors.Describe"/>.
    /// </remarks>
    public static IReadOnlyList<string> ReadHeaders(string path)
    {
        var encoding = DetectEncoding(() => OpenFile(path));
        var delimiter = DetectDelimiter(() => OpenFile(path), encoding);

        using var reader = new StreamReader(path, encoding);
        using var csv = new CsvReader(reader, BuildConfiguration(delimiter));

        try
        {
            csv.Read();
            csv.ReadHeader();
            return csv.HeaderRecord ?? [];
        }
        catch (Exception ex) when (ex is not IOException and not UnauthorizedAccessException)
        {
            // Un file che si legge ma non ha una riga di intestazione utilizzabile:
            // qui l'elenco vuoto e' la risposta giusta, ed e' l'unico caso in cui lo e'.
            return [];
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Contact>> LoadAsync(CancellationToken cancellationToken)
    {
        var contacts = new List<Contact>();

        using var reader = new StreamReader(_open(), _encoding);
        using var csv = new CsvReader(reader, BuildConfiguration(_delimiter, _hasHeaderRecord));

        // SENZA INTESTAZIONE LA PRIMA RIGA E' UN CONTATTO, NON UN TITOLO.
        //
        // Consumarla come intestazione faceva sparire una persona dalla rubrica a
        // ogni importazione, in silenzio: un contatto in meno su duemila non si nota
        // guardando il totale, e chi non c'e' non risponde al telefono.
        if (_hasHeaderRecord)
        {
            await csv.ReadAsync().ConfigureAwait(false);
            csv.ReadHeader();
        }

        var skipped = 0;

        while (await csv.ReadAsync().ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var contact = BuildContact(csv);

            // Un contatto senza recapiti telefonici non serve a un centralino e
            // occuperebbe posizioni nell'elenco dei risultati: su un'interfaccia
            // sonora ogni voce inutile costa tempo di ascolto.
            if (contact is null)
            {
                skipped++;
                continue;
            }

            contacts.Add(contact);
        }

        if (skipped > 0) _log.LogInformation("CSV: {Count} righe ignorate perche' prive di numeri", skipped);

        return contacts;
    }

    private Contact? BuildContact(CsvReader csv)
    {
        var numbers = new List<PhoneNumber>();

        AddNumber(csv, _mapping.Extension, PhoneNumberKind.Extension, numbers, primary: true);
        AddNumber(csv, _mapping.WorkPhone, PhoneNumberKind.Work, numbers, primary: numbers.Count == 0);
        AddNumber(csv, _mapping.MobilePhone, PhoneNumberKind.Mobile, numbers, primary: numbers.Count == 0);

        // I campi supplementari della rubrica personale (D22). Un campo numero e' un
        // recapito come gli altri, e da solo basta a tenere la riga.
        var testi = new List<ContactField>();

        foreach (var (colonna, campo) in _mapping.PersonalFieldColumns)
        {
            if (Read(csv, colonna) is not { } valore) continue;

            if (campo.Kind == PersonalFieldKind.Number)
            {
                numbers.Add(new PhoneNumber(valore, PhoneNumberKind.Other, IsPrimary: numbers.Count == 0) { Label = campo.Name });
            }
            else
            {
                testi.Add(new ContactField(campo.Name, valore));
            }
        }

        if (numbers.Count == 0) return null;

        var firstName = Read(csv, _mapping.FirstName);
        var lastName = Read(csv, _mapping.LastName);
        var displayName = Read(csv, _mapping.DisplayName);
        var category = Read(csv, _mapping.Category);

        // Il tipo di voce si ricava con le stesse regole delle tabelle, della
        // directory e di Outlook. Lasciato indefinito, un numero breve importato da
        // file non si annunciava come tale e, quando chiama, competeva alla pari con
        // la persona che condivide lo stesso numero.
        var shortCode = SourceFlags.IsTrue(Read(csv, _mapping.ShortCodeFlag));

        var kind = ContactKindRules.Derive(
            hasPersonName: !string.IsNullOrWhiteSpace(firstName) || !string.IsNullOrWhiteSpace(lastName),
            isShortCode: shortCode,
            description: category);

        // L'identificativo e' deterministico: reimportare lo stesso file aggiorna i
        // contatti esistenti invece di duplicarli, e i preferiti e i numeri rapidi
        // assegnati dall'operatore restano attaccati alla persona giusta.
        //
        // La chiave include il nome visualizzato perche' in molte rubriche di enti
        // il nome non e' spezzato in nome e cognome: senza, tutte le voci con quei
        // due campi vuoti collasserebbero su pochi identificativi e si
        // sovrascriverebbero a vicenda.
        var key = $"{firstName}|{lastName}|{displayName}|{numbers[0].Number}";

        return new Contact
        {
            Id = DeterministicId(key),
            FirstName = firstName,
            LastName = lastName,
            DisplayName = displayName,
            PhoneticName = Read(csv, _mapping.PhoneticName),
            Email = Read(csv, _mapping.Email),
            Organization = Read(csv, _mapping.Organization),
            Department = Read(csv, _mapping.Department),
            JobTitle = Read(csv, _mapping.JobTitle),
            Category = category,
            RelatedTo = Read(csv, _mapping.RelatedTo),
            Building = Read(csv, _mapping.Building),
            Floor = Read(csv, _mapping.Floor),
            Notes = Read(csv, _mapping.Notes),
            ExtraFields = testi,
            Numbers = numbers,
            Kind = kind,
            Source = shortCode ? ShortCodeSourceName : Name,
            UpdatedAt = DateTimeOffset.Now,
        };
    }

    /// <summary>
    /// Legge le prime righe del file, per l'anteprima nella procedura di
    /// importazione.
    /// </summary>
    /// <param name="rows">Numero di righe da leggere.</param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <returns>I contatti che verrebbero importati, nell'ordine del file.</returns>
    /// <remarks>
    /// L'anteprima è indispensabile in un'interfaccia sonora: chi non vede non può
    /// controllare a colpo d'occhio se le colonne sono finite nei campi giusti, e
    /// scoprire una mappatura sbagliata dopo aver importato ottomila voci significa
    /// dover ripulire l'archivio.
    /// </remarks>
    public async Task<IReadOnlyList<Contact>> PreviewAsync(int rows, CancellationToken cancellationToken)
    {
        var contacts = new List<Contact>();

        using var reader = new StreamReader(_open(), _encoding);
        using var csv = new CsvReader(reader, BuildConfiguration(_delimiter, _hasHeaderRecord));

        if (_hasHeaderRecord)
        {
            await csv.ReadAsync().ConfigureAwait(false);
            csv.ReadHeader();
        }

        while (contacts.Count < rows && await csv.ReadAsync().ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var contact = BuildContact(csv);
            if (contact is not null) contacts.Add(contact);
        }

        return contacts;
    }

    /// <summary>Codifica rilevata o imposta, mostrata all'operatore.</summary>
    public string EncodingName => _encoding.WebName;

    /// <summary>Delimitatore rilevato o imposto, in forma leggibile.</summary>
    public string DelimiterDescription => _delimiter switch
    {
        ";" => "punto e virgola",
        "," => "virgola",
        "\t" => "tabulazione",
        "|" => "barra verticale",
        _ => _delimiter,
    };

    private void AddNumber(
        CsvReader csv,
        string? column,
        PhoneNumberKind kind,
        List<PhoneNumber> target,
        bool primary)
    {
        var value = Read(csv, column);
        if (string.IsNullOrWhiteSpace(value)) return;

        target.Add(new PhoneNumber(value.Trim(), kind, primary));
    }

    private string? Read(CsvReader csv, string? column)
    {
        if (string.IsNullOrWhiteSpace(column)) return null;

        try
        {
            // Senza intestazione la mappatura porta la posizione della colonna, in
            // base uno perche' e' cosi' che la si conta leggendo il file.
            var value = _hasHeaderRecord
                ? csv.GetField(column)
                : csv.GetField(int.Parse(column, CultureInfo.InvariantCulture) - 1);

            if (string.IsNullOrWhiteSpace(value)) return null;

            // L'apostrofo davanti a "=", "+", "-" e "@" e' quello che l'esportazione
            // mette per non far eseguire formule a Excel: tolto qui, esportare e
            // reimportare non cambia i dati. Vedi ContactCsvExport.GuardFormula.
            var senzaProtezione = ContactCsvExport.UnguardFormula(value.Trim()).Trim();

            return senzaProtezione.Length == 0 ? null : senzaProtezione;
        }
        catch (Exception)
        {
            // Colonna dichiarata nella mappatura ma assente in questa riga: capita
            // con i CSV a righe irregolari, e non deve interrompere l'importazione.
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<SourceTestResult> TestAsync(CancellationToken cancellationToken)
    {
        if (_path is not null && !File.Exists(_path)) return new SourceTestResult(false, "File non trovato");

        try
        {
            var contacts = await LoadAsync(cancellationToken).ConfigureAwait(false);

            return contacts.Count == 0
                ? new SourceTestResult(false, "Nessun contatto con numero telefonico trovato nel file", 0)
                : new SourceTestResult(true, $"{contacts.Count} contatti trovati nel file", contacts.Count);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Lettura del file CSV non riuscita");
            return new SourceTestResult(false, "Il file non e' leggibile come CSV");
        }
    }

    private static CsvConfiguration BuildConfiguration(string delimiter, bool hasHeaderRecord = true) => new(CultureInfo.InvariantCulture)
    {
        Delimiter = delimiter,
        HasHeaderRecord = hasHeaderRecord,
        // I file esportati dai gestionali hanno spesso righe con un numero di campi
        // diverso dall'intestazione: fermarsi al primo produrrebbe un'importazione
        // parziale senza spiegazione.
        MissingFieldFound = null,
        BadDataFound = null,
        TrimOptions = TrimOptions.Trim,
    };

    /// <summary>
    /// Rileva la codifica del file.
    /// </summary>
    /// <remarks>
    /// I gestionali italiani esportano spesso in Windows-1252, e leggere quel file
    /// come UTF-8 produce cognomi con caratteri illeggibili che la sintesi vocale
    /// pronuncia in modo incomprensibile.
    /// </remarks>
    private static Encoding DetectEncoding(Func<Stream> open)
    {
        try
        {
            byte[] content;

            using (var stream = open())
            using (var copia = new MemoryStream())
            {
                stream.CopyTo(copia);
                content = copia.ToArray();
            }

            if (content.Length >= 3 && content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF) return Encoding.UTF8;

            // Senza BOM si verifica se il contenuto e' UTF-8 valido; in caso
            // contrario si ricade sulla codifica ANSI occidentale.
            var strict = new UTF8Encoding(false, throwOnInvalidBytes: true);

            try
            {
                strict.GetString(content);
                return new UTF8Encoding(false);
            }
            catch (DecoderFallbackException)
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(1252);
            }
        }
        catch (Exception)
        {
            return Encoding.UTF8;
        }
    }

    /// <summary>Rileva il delimitatore contando le occorrenze nella riga di intestazione.</summary>
    private static string DetectDelimiter(Func<Stream> open, Encoding encoding)
    {
        try
        {
            using var reader = new StreamReader(open(), encoding);
            var header = reader.ReadLine();
            if (string.IsNullOrWhiteSpace(header)) return ";";

            var candidates = new[] { ";", ",", "\t", "|" };
            var best = candidates
                .Select(d => (Delimiter: d, Count: header.Split(d).Length))
                .OrderByDescending(x => x.Count)
                .First();

            return best.Count > 1 ? best.Delimiter : ";";
        }
        catch (Exception)
        {
            return ";";
        }
    }

    private static Guid DeterministicId(string key)
    {
        var bytes = System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes($"csv:{key}"));
        return new Guid(bytes);
    }
}
