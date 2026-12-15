using System.Text;
using System.Xml.Linq;
using BlindPhone.Contacts;
using BlindPhone.Core.Domain;
using BlindPhone.Infrastructure;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// I campi supplementari della rubrica personale nell'archivio vero, nei file, nelle
/// impostazioni e nelle finestre (docs/ANALISI-RUBRICA-PERSONALE.md, §4.9, D19–D25).
/// </summary>
/// <remarks>
/// <para>
/// Un campo di testo si salva, si rilegge e si trova cercando; un campo numero riconosce
/// chi telefona. Esportati, i campi escono una colonna per campo dopo quelle di sempre,
/// e tornano campi reimportando nella rubrica personale, dal CSV e dalla rubrica
/// cifrata; nella rubrica dell'ente le colonne in più restano fuori, come sempre.
/// </para>
/// <para>
/// L'elenco delle Impostazioni si salva in <c>settings.json</c> e il pacchetto
/// dell'ente non lo tocca.
/// </para>
/// </remarks>
public sealed class CampiSupplementariArchivioTests : IDisposable
{
    private const int IterazioniDiProva = EncryptedContactFile.MinimumIterations;

    private static readonly PersonalFieldDefinition CodiceCliente = new("Codice cliente", PersonalFieldKind.Text);
    private static readonly PersonalFieldDefinition TelefonoDiCasa = new("Telefono di casa", PersonalFieldKind.Number);

    private readonly string _cartella = Path.Combine(
        Path.GetTempPath(), "blindphone-campi-" + Guid.NewGuid().ToString("N"));

    private readonly SqliteContactRepository _archivio;

    public CampiSupplementariArchivioTests()
    {
        Directory.CreateDirectory(_cartella);
        _archivio = new SqliteContactRepository(Path.Combine(_cartella, "contacts.db"), "chiave-di-prova");
    }

    public void Dispose()
    {
        _archivio.Dispose();
        try { Directory.Delete(_cartella, recursive: true); } catch (IOException) { }
    }

    private static Contact ConICampi() => new()
    {
        Id = Guid.NewGuid(),
        FirstName = "Mario",
        LastName = "Rossi",
        Numbers =
        [
            new PhoneNumber("333 1234567", PhoneNumberKind.Mobile),
            new PhoneNumber("0521 111222", PhoneNumberKind.Other) { Label = "Telefono di casa" },
        ],
        ExtraFields = [new ContactField("Codice cliente", "C-42"), new ContactField("Targa", "AB123CD")],
        Source = Contact.PersonalSource,
        UpdatedAt = DateTimeOffset.Now,
    };

    private static void AssertStessiCampi(Contact atteso, Contact letto)
        => Assert.Equal(PersonalFields.StoredFields(atteso), PersonalFields.StoredFields(letto));

    // -----------------------------------------------------------------------
    // L'archivio
    // -----------------------------------------------------------------------

    [Fact]
    public async Task ICampiSiSalvanoESiRileggono()
    {
        var voce = ConICampi();
        await _archivio.SavePersonalAsync(voce, CancellationToken.None);

        var letta = Assert.Single(await _archivio.GetPersonalAsync(CancellationToken.None));

        AssertStessiCampi(voce, letta);
    }

    [Fact]
    public async Task UnValoreDiTestoSiTrovaCercando()
    {
        await _archivio.SavePersonalAsync(ConICampi(), CancellationToken.None);

        var trovata = Assert.Single(await _archivio.SearchAsync("AB123CD", 10, CancellationToken.None));

        Assert.Equal("Rossi", trovata.LastName);
    }

    [Fact]
    public async Task UnCampoNumeroRiconosceChiTelefona()
    {
        await _archivio.SavePersonalAsync(ConICampi(), CancellationToken.None);

        var chiamante = Assert.Single(await _archivio.ResolveByNumberAsync("0521111222", CancellationToken.None));

        Assert.Equal("Rossi", chiamante.LastName);
    }

    [Fact]
    public async Task UnaVoceSenzaCampiNonScriveNienteDiNuovo()
    {
        // Le voci dell'ente e i recapiti senza nome restano come prima nell'archivio.
        var voce = ConICampi() with
        {
            ExtraFields = [],
            Numbers = [new PhoneNumber("201", PhoneNumberKind.Extension)],
        };

        await _archivio.SavePersonalAsync(voce, CancellationToken.None);
        var letta = Assert.Single(await _archivio.GetPersonalAsync(CancellationToken.None));

        Assert.Empty(letta.ExtraFields);
        Assert.Null(Assert.Single(letta.Numbers).Label);
        Assert.DoesNotContain("Label", System.Text.Json.JsonSerializer.Serialize(letta.Numbers), StringComparison.Ordinal);
    }

    // -----------------------------------------------------------------------
    // L'esportazione: una colonna per campo, dopo quelle di sempre (D22)
    // -----------------------------------------------------------------------

    private static string[] Titoli(byte[] csv)
        => [.. ContactCsvExport.HeadersOf(() => new MemoryStream(csv, writable: false))];

    [Fact]
    public void ICampiEsconoDopoLeColonneDiSempreNellOrdineDellElenco()
    {
        var csv = ContactCsvExport.ToBytes([ConICampi()], [TelefonoDiCasa, CodiceCliente]);

        Assert.Equal(
            [.. ContactCsvExport.Headers, "Telefono di casa (numero)", "Codice cliente", "Targa"],
            Titoli(csv));

        // Un file con i campi resta un file di BlindPhone.
        Assert.True(ContactCsvExport.IsExportLayout(Titoli(csv)));
    }

    [Fact]
    public void UnCampoNumeroNonFinisceAncheInAltriNumeri()
    {
        var testo = Encoding.UTF8.GetString(ContactCsvExport.ToBytes([ConICampi()]));

        Assert.Equal(1, testo.Split("0521 111222").Length - 1);
    }

    [Fact]
    public void SenzaCampiIlFileEQuelloDiSempre()
    {
        var voce = ConICampi() with { ExtraFields = [], Numbers = [new PhoneNumber("201", PhoneNumberKind.Extension)] };

        Assert.Equal(ContactCsvExport.Headers, Titoli(ContactCsvExport.ToBytes([voce])));
    }

    // -----------------------------------------------------------------------
    // L'importazione nella rubrica personale (D22)
    // -----------------------------------------------------------------------

    [Fact]
    public async Task UnSalvataggioReimportatoNellaRubricaPersonaleRiportaICampi()
    {
        var voce = ConICampi();
        var percorso = Path.Combine(_cartella, "personale.csv");
        ContactExport.WriteReplacing(percorso, ContactCsvExport.ToBytes([voce]));

        // La strada della procedura guidata: riconoscimento, poi le colonne in piu'.
        var titoli = CsvContactSource.ReadHeaders(percorso);
        var abbinamento = ContactCsvExport.CompleteMapping(CsvColumnMapping.Guess(titoli));
        abbinamento = abbinamento with
        {
            PersonalFieldColumns = ContactCsvExport.PersonalFieldColumns(titoli, abbinamento, []),
        };

        var letta = Assert.Single(await new CsvContactSource(percorso, abbinamento).LoadAsync(CancellationToken.None));

        AssertStessiCampi(voce, letta);
    }

    [Fact]
    public async Task NellaRubricaDellEnteLeColonneInPiuRestanoFuori()
    {
        var percorso = Path.Combine(_cartella, "ente.csv");
        ContactExport.WriteReplacing(percorso, ContactCsvExport.ToBytes([ConICampi()]));

        var abbinamento = CsvColumnMapping.Guess(CsvContactSource.ReadHeaders(percorso));
        var letta = Assert.Single(await new CsvContactSource(percorso, abbinamento).LoadAsync(CancellationToken.None));

        Assert.Empty(PersonalFields.StoredFields(letta));
    }

    [Fact]
    public void LeColonneDiUnFoglioDiExcelDiventanoCampiTranneQuelleAbbinate()
    {
        string[] titoli = ["Nome", "Cognome", "Cellulare", "Codice cliente", "Fisso", "Casa (numero)", "Altri numeri", "", "Note"];

        // L'abbinamento delle caselle della procedura guidata, come lo compone la scheda.
        var abbinamento = new CsvColumnMapping { FirstName = "Nome", LastName = "Cognome", Extension = "Cellulare", Notes = "Note" };

        var colonne = ContactCsvExport.PersonalFieldColumns(
            titoli, abbinamento, [new PersonalFieldDefinition("Fisso", PersonalFieldKind.Number)]);

        Assert.Equal(
            [
                new PersonalFieldColumn("Codice cliente", CodiceCliente),
                new PersonalFieldColumn("Fisso", new PersonalFieldDefinition("Fisso", PersonalFieldKind.Number)),
                new PersonalFieldColumn("Casa (numero)", new PersonalFieldDefinition("Casa", PersonalFieldKind.Number)),
            ],
            colonne);
    }

    [Fact]
    public async Task UnaRigaConIlSoloCampoNumeroSiImporta()
    {
        var percorso = Path.Combine(_cartella, "excel.csv");
        await File.WriteAllTextAsync(percorso, "Nome;Telefono di casa (numero)\r\nGiulia;0521 333444\r\n", new UTF8Encoding(true));

        var titoli = CsvContactSource.ReadHeaders(percorso);
        var abbinamento = CsvColumnMapping.Guess(titoli);
        abbinamento = abbinamento with
        {
            PersonalFieldColumns = ContactCsvExport.PersonalFieldColumns(titoli, abbinamento, []),
        };

        var letta = Assert.Single(await new CsvContactSource(percorso, abbinamento).LoadAsync(CancellationToken.None));

        Assert.Equal("0521 333444", letta.PrimaryNumber);
        Assert.Equal("Telefono di casa", Assert.Single(letta.Numbers).Label);
    }

    [Fact]
    public async Task LaRubricaCifrataRiportaICampiSoloNellaRubricaPersonale()
    {
        var voce = ConICampi();
        var cifrato = EncryptedContactFile.Encrypt(ContactCsvExport.ToBytes([voce]), "una password lunga", IterazioniDiProva);
        var chiaro = EncryptedContactFile.Decrypt(cifrato, "una password lunga")!;

        var personale = await ContactExport.EncryptedSource(chiaro, "salvataggio.bprubrica", personalFields: [])
            .LoadAsync(CancellationToken.None);
        var ente = await ContactExport.EncryptedSource(chiaro, "salvataggio.bprubrica")
            .LoadAsync(CancellationToken.None);

        AssertStessiCampi(voce, Assert.Single(personale));
        Assert.Empty(PersonalFields.StoredFields(Assert.Single(ente)));
    }

    // -----------------------------------------------------------------------
    // L'elenco delle Impostazioni (D19, D25)
    // -----------------------------------------------------------------------

    [Fact]
    public void LElencoSiSalvaInSettingsJsonESiRilegge()
    {
        var impostazioni = SettingsService.CreateTemporary("campi");

        try
        {
            impostazioni.Load();
            impostazioni.Save(impostazioni.Current with
            {
                Contacts = impostazioni.Current.Contacts with { PersonalFields = [CodiceCliente, TelefonoDiCasa] },
            });

            var testo = File.ReadAllText(impostazioni.SettingsPath);
            Assert.Contains("\"personalFields\"", testo, StringComparison.Ordinal);
            Assert.Contains("\"Number\"", testo, StringComparison.Ordinal);

            var riletta = new SettingsService(impostazioni.DataDirectory).Load();
            Assert.Equal([CodiceCliente, TelefonoDiCasa], riletta.Contacts.EffectivePersonalFields());
        }
        finally
        {
            try { Directory.Delete(impostazioni.DataDirectory, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void IlPacchettoDellEnteNonToccaLElenco()
    {
        var impostazioni = SettingsService.CreateTemporary("campi-pacchetto");

        try
        {
            impostazioni.Load();
            impostazioni.Save(impostazioni.Current with
            {
                Contacts = impostazioni.Current.Contacts with { PersonalFields = [CodiceCliente] },
            });

            var servizio = new ConfigurationBundleService(impostazioni, new HotkeyProfileStore(impostazioni.DataDirectory));
            var pacchetto = new ConfigurationBundle
            {
                Formato = ConfigurationBundle.FormatMarker,
                Revisione = 1,
                Sezioni = [SettingsSection.Contacts],
                Impostazioni = new AppSettings
                {
                    CallHistoryRetentionDays = 7,
                    Contacts = new ContactsSettings { PersonalFields = [TelefonoDiCasa] },
                },
            };

            Assert.True(servizio.Apply(pacchetto).Success);

            Assert.Equal(7, impostazioni.Current.CallHistoryRetentionDays);
            Assert.Equal([CodiceCliente], impostazioni.Current.Contacts.PersonalFields);
        }
        finally
        {
            try { Directory.Delete(impostazioni.DataDirectory, recursive: true); } catch (IOException) { }
        }
    }

    // -----------------------------------------------------------------------
    // Le finestre, lette dal sorgente
    // -----------------------------------------------------------------------

    private static XDocument Finestra(string nome)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidato = Path.Combine(directory.FullName, "src", "BlindPhone.App", nome);
            if (File.Exists(candidato)) return XDocument.Load(candidato);

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"{nome} non trovato");
    }

    private static XElement PerNome(XDocument documento, string nome)
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        return documento.Descendants().Single(e => (string?)e.Attribute(x + "Name") == nome);
    }

    [Fact]
    public void NellaFinestraDelContattoICampiVengonoDopoLeNoteEPrimaDiSalva()
    {
        var finestra = Finestra("PersonalContactWindow.xaml");
        var ordine = finestra.Descendants().Select(e => (string?)e.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml")))
            .OfType<string>()
            .ToList();

        Assert.True(ordine.IndexOf("NotesBox") < ordine.IndexOf("ExtraFieldsGrid"));
        Assert.True(ordine.IndexOf("ExtraFieldsGrid") < ordine.IndexOf("AddFieldButton"));
        Assert.True(ordine.IndexOf("AddFieldButton") < ordine.IndexOf("SaveButton"));

        // I campi scorrono, i pulsanti restano in vista; il riquadro non e' una fermata di Tab.
        var riquadro = PerNome(finestra, "ExtraFieldsGrid").Ancestors().Single(a => a.Name.LocalName == "ScrollViewer");
        Assert.Equal("False", (string?)riquadro.Attribute("Focusable"));
        Assert.DoesNotContain(PerNome(finestra, "SaveButton"), riquadro.Descendants());

        Assert.Equal("Aggi_ungi un campo...", (string?)PerNome(finestra, "AddFieldButton").Attribute("Content"));
    }

    [Fact]
    public void LaFinestraDelCampoChiedeIlTipoConDueVociCheDiconoACheCosaServono()
    {
        var finestra = Finestra("PersonalFieldWindow.xaml");

        var voci = PerNome(finestra, "KindBox").Elements().Where(e => e.Name.LocalName == "ComboBoxItem")
            .Select(v => ((string?)v.Attribute("Tag"), (string?)v.Attribute("Content")))
            .ToList();

        Assert.Equal([("Text", "Testo da leggere"), ("Number", "Numero da chiamare")], voci);
        Assert.Equal("True", (string?)PerNome(finestra, "NameBox").Attribute("IsEditable"));
    }

    [Fact]
    public void LaSchedaRubricaHaLElencoDeiCampiConLaSuaSpiegazione()
    {
        var finestra = Finestra("SettingsWindow.xaml");
        var elenco = PerNome(finestra, "PersonalFieldsList");

        Assert.False(string.IsNullOrWhiteSpace((string?)elenco.Attribute("AutomationProperties.HelpText")));
        Assert.Equal("ContactsTab", (string?)elenco.Ancestors().First(a => a.Name.LocalName == "TabItem")
            .Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml")));
    }
}
