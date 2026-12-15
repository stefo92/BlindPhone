using System.Text;
using System.Xml.Linq;
using BlindPhone.Contacts;
using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Domain;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// La rubrica personale nell'archivio vero, cifrato, e nei file con cui la si salva.
/// </summary>
/// <remarks>
/// <para>
/// Fissa le garanzie che la rubrica personale promette e che prima non scriveva nessuno
/// (docs/ANALISI-RUBRICA-PERSONALE.md, §4.1, §4.5, §4.6 e §4.7): una voce dell'ente non
/// si modifica né si cancella da qui; il riallineamento e la reimportazione non toccano
/// le voci personali, e nemmeno <i>Svuota la rubrica</i>; le voci personali vengono per
/// prime nella ricerca e nel riconoscimento del chiamante; un salvataggio reimportato due
/// volte non raddoppia la rubrica, e riporta indietro anche le note.
/// </para>
/// </remarks>
public sealed class RubricaPersonaleArchivioTests : IDisposable
{
    private const string FonteDellEnte = "CSV: rubrica ente.csv";

    private readonly string _cartella = Path.Combine(
        Path.GetTempPath(), "blindphone-personale-" + Guid.NewGuid().ToString("N"));

    private readonly SqliteContactRepository _archivio;

    public RubricaPersonaleArchivioTests()
    {
        Directory.CreateDirectory(_cartella);
        _archivio = new SqliteContactRepository(Path.Combine(_cartella, "contacts.db"), "chiave-di-prova");
    }

    public void Dispose()
    {
        _archivio.Dispose();
        try { Directory.Delete(_cartella, recursive: true); } catch (IOException) { }
    }

    private static Contact Voce(
        string? nome,
        string? cognome,
        string numero,
        PhoneNumberKind tipo = PhoneNumberKind.Mobile,
        string? descrizione = null,
        ContactKind kind = ContactKind.Person)
        => new()
        {
            Id = Guid.NewGuid(),
            FirstName = nome,
            LastName = cognome,
            Category = descrizione,
            Numbers = [new PhoneNumber(numero, tipo)],
            Kind = kind,
            UpdatedAt = DateTimeOffset.Now,
        };

    private async Task<Contact> UnaPersonaleAsync(string nome, string cognome, string numero)
    {
        var voce = Voce(nome, cognome, numero);
        await _archivio.SavePersonalAsync(voce, CancellationToken.None);
        return voce;
    }

    // -----------------------------------------------------------------------
    // Salva, elimina, conta
    // -----------------------------------------------------------------------

    [Fact]
    public async Task UnContattoSalvatoEPersonaleESiTrova()
    {
        var voce = await UnaPersonaleAsync("Mario", "Rossi", "333 1234567");

        var trovati = await _archivio.SearchAsync("rossi", 10, CancellationToken.None);

        var trovato = Assert.Single(trovati);
        Assert.Equal(voce.Id, trovato.Id);
        Assert.True(trovato.IsPersonal);
        Assert.Equal(1, await _archivio.CountPersonalAsync(CancellationToken.None));
    }

    [Fact]
    public async Task LaCorrezioneSovrascriveAncheLaPronuncia()
    {
        // Il riallineamento non tocca mai la pronuncia (COALESCE). Dalla finestra e'
        // l'operatore che la corregge, e una correzione che non prende sarebbe un
        // campo che non funziona.
        var voce = await UnaPersonaleAsync("Mario", "Ghezzi", "333 1234567") with { PhoneticName = "Ghèzzi" };
        await _archivio.SavePersonalAsync(voce, CancellationToken.None);

        await _archivio.SavePersonalAsync(voce with { PhoneticName = "Ghètsi" }, CancellationToken.None);
        Assert.Equal("Ghètsi", Assert.Single(await _archivio.GetPersonalAsync(CancellationToken.None)).PhoneticName);

        await _archivio.SavePersonalAsync(voce with { PhoneticName = null }, CancellationToken.None);
        Assert.Null(Assert.Single(await _archivio.GetPersonalAsync(CancellationToken.None)).PhoneticName);
    }

    [Fact]
    public async Task UnaVoceDellEnteNonDiventaPersonale()
    {
        var dellEnte = Voce("Ufficio", "Protocollo", "0612345678", PhoneNumberKind.Work);
        await _archivio.UpsertAsync([dellEnte], FonteDellEnte, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _archivio.SavePersonalAsync(dellEnte with { FirstName = "Cambiato" }, CancellationToken.None));

        var rimasta = Assert.Single(await _archivio.GetAllAsync(CancellationToken.None));
        Assert.Equal(FonteDellEnte, rimasta.Source);
        Assert.Equal("Ufficio", rimasta.FirstName);
    }

    [Fact]
    public async Task SiEliminaSoloUnaVocePersonale()
    {
        var dellEnte = Voce("Ufficio", "Protocollo", "0612345678", PhoneNumberKind.Work);
        await _archivio.UpsertAsync([dellEnte], FonteDellEnte, CancellationToken.None);
        var personale = await UnaPersonaleAsync("Mario", "Rossi", "333 1234567");

        // Un errore dell'interfaccia che passa l'identificativo sbagliato non cancella
        // la voce dell'ente.
        Assert.False(await _archivio.DeletePersonalAsync(dellEnte.Id, CancellationToken.None));
        Assert.Equal(2, await _archivio.CountAsync(CancellationToken.None));

        Assert.True(await _archivio.DeletePersonalAsync(personale.Id, CancellationToken.None));
        Assert.Equal(1, await _archivio.CountAsync(CancellationToken.None));

        // Con la voce se ne vanno i numeri: il riconoscimento del chiamante non deve
        // annunciare un contatto che non c'e' piu'.
        Assert.Empty(await _archivio.ResolveByNumberAsync("333 1234567", CancellationToken.None));
    }

    // -----------------------------------------------------------------------
    // Le voci personali non si perdono
    // -----------------------------------------------------------------------

    [Fact]
    public async Task SvuotaLaRubricaTieneIPersonali()
    {
        await _archivio.UpsertAsync(
            [Voce("Ufficio", "Protocollo", "0612345678"), Voce("Sala", "Operatoria", "4021")],
            FonteDellEnte,
            CancellationToken.None);
        var personale = await UnaPersonaleAsync("Mario", "Rossi", "333 1234567");

        var rimossi = await _archivio.ClearAllButPersonalAsync(CancellationToken.None);

        Assert.Equal(2, rimossi);
        var rimasta = Assert.Single(await _archivio.GetAllAsync(CancellationToken.None));
        Assert.Equal(personale.Id, rimasta.Id);
        Assert.Single(await _archivio.ResolveByNumberAsync("3331234567", CancellationToken.None));
        Assert.Empty(await _archivio.ResolveByNumberAsync("0612345678", CancellationToken.None));
    }

    [Fact]
    public async Task IlRiallineamentoELaReimportazioneNonToccanoIPersonali()
    {
        var personale = await UnaPersonaleAsync("Mario", "Rossi", "333 1234567");
        await _archivio.UpsertAsync([Voce("Ufficio", "Protocollo", "0612345678")], FonteDellEnte, CancellationToken.None);

        // «Sostituisci i contatti importati in precedenza» svuota la sola provenienza
        // del file, poi riscrive.
        await _archivio.ClearAsync(FonteDellEnte, CancellationToken.None);
        await _archivio.UpsertAsync([Voce("Ufficio", "Protocollo", "0612345678")], FonteDellEnte, CancellationToken.None);

        Assert.Equal(2, await _archivio.CountAsync(CancellationToken.None));
        Assert.Equal(personale.Id, Assert.Single(await _archivio.GetPersonalAsync(CancellationToken.None)).Id);
    }

    // -----------------------------------------------------------------------
    // L'ordine (D7)
    // -----------------------------------------------------------------------

    [Fact]
    public async Task NellaRicercaIPersonaliVengonoPrimi()
    {
        // In ordine alfabetico Anna verrebbe prima di Zeno.
        await _archivio.UpsertAsync([Voce("Anna", "Rossi", "0612345678")], FonteDellEnte, CancellationToken.None);
        var personale = await UnaPersonaleAsync("Zeno", "Rossi", "333 1234567");

        var trovati = await _archivio.SearchAsync("rossi", 10, CancellationToken.None);

        Assert.Equal(2, trovati.Count);
        Assert.Equal(personale.Id, trovati[0].Id);
    }

    [Fact]
    public async Task IlChiamanteSiAnnunciaConIlNomePersonale()
    {
        // La voce dell'ente e' una persona e quella personale un servizio: senza la
        // precedenza dei personali vincerebbe la persona.
        await _archivio.UpsertAsync(
            [Voce("Anna", "Bianchi", "333 1234567")], FonteDellEnte, CancellationToken.None);

        var personale = Voce(null, null, "+39 333 1234567", descrizione: "Idraulico", kind: ContactKind.Service);
        await _archivio.SavePersonalAsync(personale, CancellationToken.None);

        var voci = await _archivio.ResolveByNumberAsync("3331234567", CancellationToken.None);

        Assert.Equal(2, voci.Count);
        Assert.Equal(personale.Id, voci[0].Id);
    }

    // -----------------------------------------------------------------------
    // Importazione senza doppioni (D11)
    // -----------------------------------------------------------------------

    [Fact]
    public async Task RipristinareDueVolteNonRaddoppia()
    {
        var file = new[]
        {
            Voce("Mario", "Rossi", "333 1234567") with { Source = "Rubrica cifrata: salvataggio.bprubrica" },
            Voce("Anna", "Verdi", "333 7654321") with { Source = "Rubrica cifrata: salvataggio.bprubrica" },
        };

        var prima = await _archivio.AddPersonalAsync(file, CancellationToken.None);
        var seconda = await _archivio.AddPersonalAsync(file, CancellationToken.None);

        Assert.Equal(new PersonalImportResult(2, 0), prima);
        Assert.Equal(new PersonalImportResult(0, 2), seconda);
        Assert.Equal(2, await _archivio.CountPersonalAsync(CancellationToken.None));
        Assert.All(await _archivio.GetAllAsync(CancellationToken.None), c => Assert.True(c.IsPersonal));
    }

    [Fact]
    public async Task UnaRigaDoppiaNelFileEntraUnaVolta()
    {
        var riga = Voce("Mario", "Rossi", "333 1234567");

        var esito = await _archivio.AddPersonalAsync([riga, riga with { LastName = "ROSSI" }], CancellationToken.None);

        Assert.Equal(new PersonalImportResult(1, 1), esito);
    }

    [Fact]
    public async Task LeVociImportateNonPrendonoIlPostoDiQuelleDellEnte()
    {
        // L'identificativo di una riga di file e' ricavato dalla riga: importata come
        // ente e poi come personale, la stessa riga avrebbe lo stesso identificativo.
        var dellEnte = Voce("Mario", "Rossi", "333 1234567");
        await _archivio.UpsertAsync([dellEnte], FonteDellEnte, CancellationToken.None);

        await _archivio.AddPersonalAsync([dellEnte], CancellationToken.None);

        var tutte = await _archivio.GetAllAsync(CancellationToken.None);
        Assert.Equal(2, tutte.Count);
        Assert.Contains(tutte, c => c.Id == dellEnte.Id && c.Source == FonteDellEnte);
        Assert.Contains(tutte, c => c.Id != dellEnte.Id && c.IsPersonal);
    }

    // -----------------------------------------------------------------------
    // Il salvataggio su file (D10) e il ritorno (D2, D11)
    // -----------------------------------------------------------------------

    [Fact]
    public async Task SiEsportanoSoloIPersonali()
    {
        await _archivio.UpsertAsync([Voce("Ufficio", "Protocollo", "0612345678")], FonteDellEnte, CancellationToken.None);
        await UnaPersonaleAsync("Mario", "Rossi", "333 1234567");

        var percorso = Path.Combine(_cartella, "personale.csv");
        var esito = await ContactExport.ExportAsync(_archivio, percorso, null, CancellationToken.None, onlyPersonal: true);

        Assert.Equal(1, esito.Count);
        var righe = File.ReadAllLines(percorso, Encoding.UTF8);
        Assert.Equal(2, righe.Length);
        Assert.Contains("Rossi", righe[1], StringComparison.Ordinal);
        Assert.True(ContactCsvExport.IsPersonalBookExport(() => File.OpenRead(percorso)));
    }

    [Fact]
    public async Task UnFileConAncheVociDellEnteNonEUnSalvataggioPersonale()
    {
        await _archivio.UpsertAsync([Voce("Ufficio", "Protocollo", "0612345678")], FonteDellEnte, CancellationToken.None);
        await UnaPersonaleAsync("Mario", "Rossi", "333 1234567");

        var percorso = Path.Combine(_cartella, "tutta.csv");
        await ContactExport.ExportAsync(_archivio, percorso, null, CancellationToken.None);

        Assert.False(ContactCsvExport.IsPersonalBookExport(() => File.OpenRead(percorso)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Nome;Cognome;Telefono\r\nMario;Rossi;333\r\n")]
    public void UnFileQualunqueNonEUnSalvataggioPersonale(string contenuto)
        => Assert.False(ContactCsvExport.IsPersonalBookExport(
            () => new MemoryStream(Encoding.UTF8.GetBytes(contenuto))));

    [Fact]
    public async Task IlSalvataggioCifratoRiportaTuttiICampiAncheLeNote()
    {
        var voce = Voce("Mario", "Rossi", "201", PhoneNumberKind.Extension) with
        {
            Numbers =
            [
                new PhoneNumber("201", PhoneNumberKind.Extension),
                new PhoneNumber("06 1234567", PhoneNumberKind.Work),
                new PhoneNumber("333 1234567", PhoneNumberKind.Mobile),
            ],
            Category = "Cugino",
            Organization = "Comune",
            Department = "Anagrafe",
            Email = "mario.rossi@example.org",
            PhoneticName = "Màrio Róssi",
            Notes = "Chiamare dopo le 18",
        };
        await _archivio.SavePersonalAsync(voce, CancellationToken.None);

        var percorso = Path.Combine(_cartella, "personale.bprubrica");
        await ContactExport.ExportAsync(_archivio, percorso, "password-di-prova-lunga", CancellationToken.None, onlyPersonal: true);

        var csv = EncryptedContactFile.Decrypt(File.ReadAllBytes(percorso), "password-di-prova-lunga");
        Assert.NotNull(csv);
        Assert.True(ContactCsvExport.IsPersonalBookExport(() => new MemoryStream(csv)));

        var letti = await ContactExport.EncryptedSource(csv, percorso).LoadAsync(CancellationToken.None);

        var letto = Assert.Single(letti);
        Assert.Equal("Mario", letto.FirstName);
        Assert.Equal("Rossi", letto.LastName);
        Assert.Equal("Cugino", letto.Category);
        Assert.Equal("Comune", letto.Organization);
        Assert.Equal("Anagrafe", letto.Department);
        Assert.Equal("mario.rossi@example.org", letto.Email);
        Assert.Equal("Màrio Róssi", letto.PhoneticName);
        Assert.Equal("Chiamare dopo le 18", letto.Notes);
        Assert.Equal("201", letto.ExtensionNumber);
        Assert.Contains(letto.Numbers, n => n is { Kind: PhoneNumberKind.Work, Number: "06 1234567" });
        Assert.Contains(letto.Numbers, n => n is { Kind: PhoneNumberKind.Mobile, Number: "333 1234567" });
    }

    [Fact]
    public void LeNoteSiRiconosconoDaiTitoliComuni()
    {
        Assert.Equal("Note", CsvColumnMapping.Guess(["Nome", "Telefono", "Note"]).Notes);
        Assert.Equal("Notes", CsvColumnMapping.Guess(["Name", "Phone", "Notes"]).Notes);
        Assert.Equal("Annotazioni", CsvColumnMapping.Guess(["Nome", "Telefono", "Annotazioni"]).Notes);
        Assert.Null(CsvColumnMapping.Guess(["Nome", "Telefono"]).Notes);
    }

    [Fact]
    public void UnCsvDiBlindPhoneSiCompletaConLeColonneCheLoSchermoNonMostra()
    {
        Assert.True(ContactCsvExport.IsExportLayout(ContactCsvExport.Headers.Reverse().ToList()));
        Assert.False(ContactCsvExport.IsExportLayout(["Nome", "Cognome", "Telefono"]));

        // Le caselle della scheda Rubrica: numero, secondo numero, nome, cognome...
        var schermo = new CsvColumnMapping
        {
            Extension = "Interno",
            WorkPhone = "Telefono",
            FirstName = "Nome",
            LastName = "Cognome",
            Department = "Reparto",
        };

        var completo = ContactCsvExport.CompleteMapping(schermo);

        Assert.Equal("Cellulare", completo.MobilePhone);
        Assert.Equal("Email", completo.Email);
        Assert.Equal("Ente", completo.Organization);
        Assert.Equal("Pronuncia", completo.PhoneticName);
        Assert.Equal("Note", completo.Notes);

        // Le scelte a schermo vincono.
        Assert.Equal("Interno", completo.Extension);
        Assert.Equal("Reparto", completo.Department);
    }

    // -----------------------------------------------------------------------
    // Le finestre
    // -----------------------------------------------------------------------

    private static string Sorgente(string nome)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidato = Path.Combine(directory.FullName, "src", "BlindPhone.App", nome);
            if (File.Exists(candidato)) return File.ReadAllText(candidato);

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"{nome} non trovato");
    }

    private static IEnumerable<string> TastiDiAccesso(XDocument finestra)
        => finestra.Descendants()
            .Select(e => (string?)e.Attribute("Content"))
            .OfType<string>()
            .Where(c => c.Contains('_', StringComparison.Ordinal))
            .Select(c => char.ToLowerInvariant(c[c.IndexOf('_', StringComparison.Ordinal) + 1]).ToString());

    [Fact]
    public void NellaFinestraDelContattoOgniTastoDiAccessoEUnico()
    {
        var finestra = XDocument.Parse(Sorgente("PersonalContactWindow.xaml"));
        var tasti = TastiDiAccesso(finestra).ToList();

        // Undici campi, Aggiungi un campo, Salva e Annulla. I campi supplementari non
        // hanno tasti di accesso: i loro nomi li sceglie l'operatore (§4.9).
        Assert.Equal(14, tasti.Count);
        Assert.Equal(tasti.Count, tasti.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void LaFinestraDelContattoStaInAltTabEHaSalvaEAnnulla()
    {
        var finestra = XDocument.Parse(Sorgente("PersonalContactWindow.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";

        Assert.Equal("True", (string?)finestra.Root!.Attribute("ShowInTaskbar"));

        var pulsanti = finestra.Descendants().Where(e => e.Name.LocalName == "Button").ToList();
        Assert.Equal("True", (string?)pulsanti.Single(b => (string?)b.Attribute(x + "Name") == "SaveButton").Attribute("IsDefault"));
        Assert.Equal("True", (string?)pulsanti.Single(b => (string?)b.Attribute(x + "Name") == "CancelButton").Attribute("IsCancel"));

        // Le note su una riga sola: Invio salva anche da li'.
        var note = finestra.Descendants().Single(e => (string?)e.Attribute(x + "Name") == "NotesBox");
        Assert.Null(note.Attribute("AcceptsReturn"));
    }

    [Fact]
    public void NellaRubricaLaColonnaRubricaEInFondo()
    {
        var finestra = XDocument.Parse(Sorgente("ContactsWindow.xaml"));

        var colonne = finestra.Descendants().Where(e => e.Name.LocalName == "DataGridTextColumn").ToList();

        Assert.Equal("Rubrica", (string?)colonne[^1].Attribute("Header"));
        Assert.Equal("{Binding Book}", (string?)colonne[^1].Attribute("Binding"));
    }

    [Fact]
    public void NellaRubricaITastiDiAccessoNonSiPestanoIPiedi()
    {
        var finestra = XDocument.Parse(Sorgente("ContactsWindow.xaml"));
        var tasti = TastiDiAccesso(finestra).ToList();

        Assert.Contains("n", tasti);
        Assert.Contains("o", tasti);
        Assert.Contains("e", tasti);
        Assert.Equal(tasti.Count, tasti.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void GliStiliDellaFinestraDelContattoPartonoDaQuelliDelTema()
    {
        // Uno stile con chiave senza BasedOn prende il posto di quello del tema: campi
        // bianchi ed etichette nere anche con il tema scuro.
        var finestra = XDocument.Parse(Sorgente("PersonalContactWindow.xaml"));

        var stili = finestra.Descendants().Where(e => e.Name.LocalName == "Style").ToList();

        Assert.NotEmpty(stili);
        Assert.All(stili, stile => Assert.NotNull(stile.Attribute("BasedOn")));
        Assert.DoesNotContain(finestra.Descendants().Attributes(),
            a => a.Name.LocalName is "Foreground" or "Background"
                && !a.Value.StartsWith("{DynamicResource", StringComparison.Ordinal));
    }

    [Fact]
    public void LaSchedaRubricaHaLaCasellaDellaRubricaPersonaleELeNote()
    {
        var finestra = XDocument.Parse(Sorgente("SettingsWindow.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";

        XElement Elemento(string nome) => finestra.Descendants().Single(e => (string?)e.Attribute(x + "Name") == nome);

        // Alt A era libera nella scheda Rubrica e fra i pulsanti della finestra.
        Assert.Equal("_Aggiungi alla rubrica personale", (string?)Elemento("AddToPersonalBook").Attribute("Content"));
        Assert.Equal("ComboBox", Elemento("MapNotes").Name.LocalName);

        var codice = Sorgente("SettingsWindow.xaml.cs");
        Assert.Contains("(MapNotes, \"Note\")", codice, StringComparison.Ordinal);
        Assert.Contains("Notes = SelectedTag(MapNotes)", codice, StringComparison.Ordinal);
    }

    [Fact]
    public void IlMenuDellaRubricaSiChiamaAzioniSulContatto()
    {
        var codice = Sorgente("ContactsWindow.xaml.cs");

        Assert.Contains("\"Azioni sul contatto\"", codice, StringComparison.Ordinal);
        Assert.Contains("\"_Aggiungi un contatto alla rubrica personale\", \"Ctrl+N\"", codice, StringComparison.Ordinal);
        Assert.Contains("$\"M_odifica {nome}\", \"Ctrl+E\"", codice, StringComparison.Ordinal);
        Assert.Contains("$\"_Elimina {nome} dalla rubrica personale\", \"Canc\"", codice, StringComparison.Ordinal);
    }

    [Fact]
    public void RispondiVinceSuiTastiDellaRubrica()
    {
        // D14: il controllo di Rispondi sta prima di ogni altro tasto della finestra,
        // e la tabella riceve i suoi tasti dopo la finestra.
        var codice = Sorgente("ContactsWindow.xaml.cs");

        var finestra = codice.IndexOf("private void OnWindowPreviewKeyDown", StringComparison.Ordinal);
        var risposta = codice.IndexOf("RispostaDaUnAltraFinestra.Prova", finestra, StringComparison.Ordinal);
        var controlN = codice.IndexOf("Key.N", finestra, StringComparison.Ordinal);

        Assert.True(finestra > 0 && risposta > finestra && risposta < controlN);
    }
}
