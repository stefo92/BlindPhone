using System.Globalization;
using System.Text;
using BlindPhone.Core.Domain;
using CsvHelper;
using CsvHelper.Configuration;

namespace BlindPhone.Contacts;

/// <summary>
/// Scrive la rubrica in un file CSV che Excel apre in colonne e che BlindPhone rilegge
/// senza dover rifare l'abbinamento.
/// </summary>
/// <remarks>
/// <para>
/// <b>I titoli delle colonne non sono una scelta di stile.</b> Sono quelli che
/// <see cref="CsvColumnMapping.Guess"/> abbina da solo al primo passo, cioè per
/// corrispondenza esatta: un file esportato da una postazione si importa su un'altra
/// senza toccare una casella. «Ente» e non «Organizzazione», perché il riconoscimento
/// cerca «struttura», «azienda» ed «ente»; nessuna colonna «Tipo» o «Categoria»,
/// perché verrebbe abbinata alla descrizione al posto della colonna «Descrizione». La
/// prova <c>EsportazioneRubricaTests</c> verifica che il riconoscimento dia esattamente
/// <see cref="ReadMapping"/>.
/// </para>
/// <para>
/// <b>Punto e virgola e UTF-8 con BOM, per Excel in italiano.</b> Con le impostazioni
/// italiane il separatore di elenco è il punto e virgola, e a doppio clic Excel apre il
/// file già in colonne; senza BOM leggerebbe il testo come Windows-1252, e «Città»
/// diventerebbe «CittÃ ». L'importazione riconosce entrambe le cose da sola.
/// </para>
/// <para>
/// Restano fuori i campi che l'operatore decide sulla postazione — preferiti, numeri
/// rapidi, VIP, «non trasferire» — perché l'importazione non li rilegge, e farli
/// viaggiare farebbe credere che passino a un'altra postazione insieme alla rubrica.
/// Resta fuori anche lo stato di presenza, che vale solo per un istante. Le ragioni
/// sono in docs/ANALISI-ESPORTAZIONE-RUBRICA.md, §3.
/// </para>
/// </remarks>
public static class ContactCsvExport
{
    /// <summary>Delimitatore dei campi.</summary>
    public const string Delimiter = ";";

    /// <summary>Separatore dei recapiti raccolti nella colonna «Altri numeri».</summary>
    /// <remarks>
    /// Non il punto e virgola, che è il delimitatore: il campo andrebbe fra virgolette
    /// e, letto a voce, sembrerebbe una colonna in più.
    /// </remarks>
    public const string OtherNumbersSeparator = " / ";

    /// <summary>I titoli delle colonne, nell'ordine del file.</summary>
    public static IReadOnlyList<string> Headers { get; } =
    [
        "Nominativo",
        "Nome",
        "Cognome",
        "Interno",
        "Telefono",
        "Cellulare",
        "Altri numeri",
        "Descrizione",
        "Reparto",
        "Ente",
        "Qualifica",
        "Padiglione",
        "Piano",
        "Relativo",
        "Email",
        "Pronuncia",
        "Numero breve",
        "Note",
        "Provenienza",
    ];

    /// <summary>
    /// L'abbinamento con cui si rilegge un file scritto da qui.
    /// </summary>
    /// <remarks>
    /// È quello che <see cref="CsvColumnMapping.Guess"/> ricava da <see cref="Headers"/>,
    /// scritto per esteso: la rubrica cifrata lo usa senza passare dal riconoscimento,
    /// perché il formato è nostro e non c'è niente da indovinare. «Altri numeri», «Note»
    /// e «Provenienza» non si rileggono.
    /// </remarks>
    public static CsvColumnMapping ReadMapping { get; } = new()
    {
        DisplayName = "Nominativo",
        FirstName = "Nome",
        LastName = "Cognome",
        Extension = "Interno",
        WorkPhone = "Telefono",
        MobilePhone = "Cellulare",
        Category = "Descrizione",
        Department = "Reparto",
        Organization = "Ente",
        JobTitle = "Qualifica",
        Building = "Padiglione",
        Floor = "Piano",
        RelatedTo = "Relativo",
        Email = "Email",
        PhoneticName = "Pronuncia",
        ShortCodeFlag = "Numero breve",
    };

    /// <summary>Scrive la rubrica in un flusso.</summary>
    /// <param name="contacts">Le voci da scrivere.</param>
    /// <param name="output">Flusso di destinazione; resta aperto.</param>
    /// <remarks>
    /// Le voci escono in ordine di nominativo, poi di numero: chi apre il file in Excel
    /// lo trova già in ordine alfabetico, e due esportazioni della stessa rubrica danno
    /// lo stesso file.
    /// </remarks>
    public static void Write(IEnumerable<Contact> contacts, Stream output)
    {
        ArgumentNullException.ThrowIfNull(contacts);
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new StreamWriter(output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true);
        using var csv = new CsvWriter(writer, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = Delimiter,
            NewLine = "\r\n",

            // LA PROTEZIONE DALLE FORMULE LA FA GuardFormula, NON CSVHELPER.
            //
            // Quella di CsvHelper mette l'apostrofo davanti a ogni campo che comincia
            // con il piu': «+39 0521 703111» diventerebbe «'+39 0521 703111». Vedi
            // GuardFormula per la regola che lascia stare i numeri di telefono.
            InjectionOptions = InjectionOptions.None,
        });

        foreach (var titolo in Headers) csv.WriteField(titolo);
        csv.NextRecord();

        var ordine = StringComparer.Create(CultureInfo.GetCultureInfo("it-IT"), CompareOptions.IgnoreCase);

        foreach (var voce in contacts
                     .OrderBy(c => c.EffectiveDisplayName, ordine)
                     .ThenBy(c => c.PrimaryNumber ?? string.Empty, StringComparer.Ordinal))
        {
            foreach (var campo in Fields(voce)) csv.WriteField(GuardFormula(campo));
            csv.NextRecord();
        }

        csv.Flush();
        writer.Flush();
    }

    /// <summary>Scrive la rubrica in memoria.</summary>
    /// <param name="contacts">Le voci da scrivere.</param>
    /// <returns>Il contenuto del file, BOM compreso.</returns>
    public static byte[] ToBytes(IEnumerable<Contact> contacts)
    {
        using var memoria = new MemoryStream();
        Write(contacts, memoria);

        return memoria.ToArray();
    }

    /// <summary>I campi di una voce, nell'ordine di <see cref="Headers"/>.</summary>
    /// <param name="contact">La voce.</param>
    /// <remarks>
    /// <para>
    /// <b>Un numero per tipo nelle tre colonne dei recapiti, gli altri in coda.</b>
    /// L'importazione legge un interno, un telefono e un cellulare: sono le tre colonne
    /// che tornano indietro. Gli altri — casa, fax, «altro», il secondo interno della
    /// stessa voce — vanno in «Altri numeri», che si legge in Excel ma non si reimporta.
    /// </para>
    /// <para>
    /// I campi escono come sono in archivio, non come si pronunciano: il nominativo è
    /// quello della sorgente e non quello composto, altrimenti una voce senza nome
    /// tornerebbe indietro con la descrizione al posto del nominativo.
    /// </para>
    /// </remarks>
    internal static IReadOnlyList<string?> Fields(Contact contact)
    {
        var interno = contact.Numbers.FirstOrDefault(n => n.Kind == PhoneNumberKind.Extension);
        var telefono = contact.Numbers.FirstOrDefault(n => n.Kind == PhoneNumberKind.Work);
        var cellulare = contact.Numbers.FirstOrDefault(n => n.Kind == PhoneNumberKind.Mobile);

        var usati = new HashSet<string>(StringComparer.Ordinal);
        foreach (var numero in new[] { interno, telefono, cellulare })
        {
            if (numero is not null) usati.Add(numero.Number);
        }

        // Per riferimento e non per valore: PhoneNumber e' un record, e due recapiti
        // identici sarebbero lo stesso per l'uguaglianza di valore.
        var altri = contact.Numbers
            .Where(n => !ReferenceEquals(n, interno) && !ReferenceEquals(n, telefono) && !ReferenceEquals(n, cellulare))
            .Select(n => n.Number)
            .Where(n => !string.IsNullOrWhiteSpace(n) && usati.Add(n));

        return
        [
            contact.DisplayName,
            contact.FirstName,
            contact.LastName,
            interno?.Number,
            telefono?.Number,
            cellulare?.Number,
            string.Join(OtherNumbersSeparator, altri),
            contact.Category,
            contact.Department,
            contact.Organization,
            contact.JobTitle,
            contact.Building,
            contact.Floor,
            contact.RelatedTo,
            contact.Email,
            contact.PhoneticName,
            contact.Kind == ContactKind.ShortCode ? "Sì" : "No",
            contact.Notes,
            contact.Source,
        ];
    }

    /// <summary>
    /// Mette un apostrofo davanti a un campo che Excel prenderebbe per una formula.
    /// </summary>
    /// <param name="value">Valore del campo.</param>
    /// <returns>Il valore, protetto se serve; stringa vuota se assente.</returns>
    /// <remarks>
    /// <para>
    /// <b>Perché serve.</b> Excel esegue come formula un campo che comincia con
    /// <c>=</c>, <c>+</c>, <c>-</c> o <c>@</c>. La rubrica arriva da sistemi che
    /// l'operatore non controlla — il nominativo scritto nella directory, la
    /// descrizione nel gestionale — e un valore come
    /// <c>=COLLEG.IPERTESTUALE("https://…?"&amp;A2;"Apri")</c> manderebbe fuori i dati
    /// dall'Excel di chi apre il file, di solito l'ufficio informatico.
    /// </para>
    /// <para>
    /// <b>Il più e il meno davanti a un numero di telefono restano.</b> «+39 0521 703111»
    /// e il «-» che il centralino scrive negli interni non assegnati non ricevono
    /// l'apostrofo: una sequenza di cifre, spazi e <c>/ . - ( )</c> non può chiamare
    /// una funzione, e cambiarla guasterebbe ogni numero internazionale della rubrica.
    /// <c>+cmd|…</c> e <c>-2+3+cmd|…</c> invece l'apostrofo lo ricevono.
    /// </para>
    /// <para>
    /// L'importazione toglie l'apostrofo (vedi <see cref="CsvContactSource"/>), quindi
    /// esportare e reimportare non cambia i dati.
    /// </para>
    /// </remarks>
    public static string GuardFormula(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        return value[0] switch
        {
            '=' or '@' or '\t' or '\r' or '\n' => "'" + value,
            '+' or '-' when !IsDialable(value.AsSpan(1)) => "'" + value,
            _ => value,
        };
    }

    /// <summary>Se il resto del campo è fatto solo dei caratteri di un numero di telefono.</summary>
    private static bool IsDialable(ReadOnlySpan<char> rest)
    {
        foreach (var c in rest)
        {
            if (!(char.IsAsciiDigit(c) || c is ' ' or '/' or '.' or '-' or '(' or ')')) return false;
        }

        return true;
    }

    /// <summary>
    /// Toglie l'apostrofo messo da <see cref="GuardFormula"/>.
    /// </summary>
    /// <param name="value">Valore letto da un file CSV.</param>
    /// <returns>Il valore senza l'apostrofo di protezione, se c'era.</returns>
    /// <remarks>
    /// Tocca soltanto un apostrofo seguito da uno dei caratteri che aprono una formula:
    /// è la forma che produce l'esportazione, e in una rubrica scritta a mano non
    /// compare per nessun'altra ragione.
    /// </remarks>
    public static string UnguardFormula(string value)
        => value.Length > 1 && value[0] == '\'' && value[1] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n'
            ? value[1..]
            : value;
}
