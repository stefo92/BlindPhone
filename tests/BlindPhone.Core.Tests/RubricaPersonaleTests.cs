using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// Le regole della rubrica personale che non dipendono dall'archivio né dalle finestre.
/// </summary>
/// <remarks>
/// <para>
/// In quale campo va un numero proposto, quando un contatto si può salvare, quando due
/// contatti sono lo stesso, che cosa si dice all'apertura della rubrica e dopo
/// un'importazione, e il tasto del comando nuovo (docs/ANALISI-RUBRICA-PERSONALE.md,
/// §4.2, §4.3, §4.5 e §4.6).
/// </para>
/// <para>
/// Le prove sull'archivio vero stanno in <c>RubricaPersonaleArchivioTests</c>, fra le
/// prove di Windows, perché l'archivio è cifrato con SQLCipher.
/// </para>
/// </remarks>
public sealed class RubricaPersonaleTests
{
    // -----------------------------------------------------------------------
    // La provenienza
    // -----------------------------------------------------------------------

    [Fact]
    public void LaProvenienzaPersonaleNonSiConfondeConLeAltre()
    {
        // Le altre hanno tutte un prefisso con i due punti: nessuna sorgente puo'
        // chiamarsi cosi' per caso.
        Assert.Equal("Rubrica personale", Contact.PersonalSource);
        Assert.DoesNotContain(':', Contact.PersonalSource);
    }

    [Theory]
    [InlineData("Rubrica personale", true)]
    [InlineData("rubrica personale", false)]
    [InlineData("CSV: Rubrica personale.csv", false)]
    [InlineData("Locale", false)]
    public void PersonaleSoloConLaProvenienzaEsatta(string source, bool personale)
    {
        var contatto = new Contact { Id = Guid.NewGuid(), Source = source };

        Assert.Equal(personale, contatto.IsPersonal);
    }

    // -----------------------------------------------------------------------
    // In quale campo va il numero
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData("201", 5, PhoneNumberKind.Extension)]
    [InlineData("12345", 5, PhoneNumberKind.Extension)]
    [InlineData("123456", 5, PhoneNumberKind.Work)]
    [InlineData("4021", 3, PhoneNumberKind.Work)]
    [InlineData("333 1234567", 5, PhoneNumberKind.Mobile)]
    [InlineData("+39 333 1234567", 5, PhoneNumberKind.Mobile)]
    [InlineData("0039 333 1234567", 5, PhoneNumberKind.Mobile)]
    [InlineData("06 1234567", 5, PhoneNumberKind.Work)]
    [InlineData("+44 20 7946 0958", 5, PhoneNumberKind.Work)]
    [InlineData("+300", 5, PhoneNumberKind.Work)]
    public void IlNumeroVaNelCampoCheGliCorrisponde(string numero, int soglia, PhoneNumberKind atteso)
    {
        // Interno con la regola di tutto il programma, cellulare se in forma nazionale
        // comincia con 3, telefono negli altri casi. «+300» non e' un interno, perche'
        // ha il piu', e non e' un cellulare, perche' tolto il piu' non e' italiano.
        Assert.Equal(atteso, PersonalContacts.KindFor(numero, soglia));
    }

    [Theory]
    [InlineData("201", true)]
    [InlineData("06 12.34-56", true)]
    [InlineData("(06) 123/456", true)]
    [InlineData("+39 333 1234567", true)]
    [InlineData("06 12AB", false)]
    [InlineData("3+33", false)]
    [InlineData("+", false)]
    [InlineData("- -", false)]
    [InlineData("*72", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void UnNumeroAccettaCifreESeparatori(string? numero, bool valido)
        => Assert.Equal(valido, PersonalContacts.IsValidNumber(numero));

    [Theory]
    [InlineData("Mario", null, ContactKind.Person)]
    [InlineData(null, "Rossi", ContactKind.Person)]
    [InlineData(null, null, ContactKind.Service)]
    [InlineData("-", " ", ContactKind.Service)]
    public void PersonaConNomeOCognomeServizioConLaSolaDescrizione(string? nome, string? cognome, ContactKind atteso)
        => Assert.Equal(atteso, PersonalContacts.KindOf(nome, cognome));

    // -----------------------------------------------------------------------
    // Il controllo dei campi
    // -----------------------------------------------------------------------

    private static PersonalContactForm Modulo(
        string? nome = "Mario",
        string? cognome = "Rossi",
        string? descrizione = null,
        string? interno = null,
        string? telefono = null,
        string? cellulare = "333 1234567",
        string? email = null)
        => new(nome, cognome, descrizione, interno, telefono, cellulare, email);

    [Fact]
    public void UnContattoCompilatoSiSalva()
        => Assert.Null(PersonalContactForm.Check(Modulo()));

    [Fact]
    public void BastaLaDescrizione()
        => Assert.Null(PersonalContactForm.Check(Modulo(nome: null, cognome: null, descrizione: "Farmacia comunale")));

    [Fact]
    public void SenzaNomeIlCursoreVaSulNome()
    {
        var errore = PersonalContactForm.Check(Modulo(nome: " ", cognome: "-", descrizione: null));

        Assert.NotNull(errore);
        Assert.Equal(PersonalContactField.Name, errore.Field);
        Assert.Equal("Scrivi un nome, un cognome o una descrizione", errore.Message);
    }

    [Fact]
    public void SenzaNumeriIlCursoreVaSullInterno()
    {
        var errore = PersonalContactForm.Check(Modulo(cellulare: "  "));

        Assert.NotNull(errore);
        Assert.Equal(PersonalContactField.Extension, errore.Field);
        Assert.Contains("almeno un numero", errore.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConLeLettereNelNumeroLoDiceELoRipete()
    {
        var errore = PersonalContactForm.Check(Modulo(cellulare: null, telefono: "06 12AB"));

        Assert.NotNull(errore);
        Assert.Equal(PersonalContactField.Work, errore.Field);
        Assert.Equal("Nel campo Telefono ci sono lettere: 06 12AB", errore.Message);
    }

    [Fact]
    public void UnCarattereCheNonStaInUnNumeroSiSpiega()
    {
        var errore = PersonalContactForm.Check(Modulo(interno: "2#01"));

        Assert.NotNull(errore);
        Assert.Equal(PersonalContactField.Extension, errore.Field);
        Assert.Contains("Vanno bene cifre", errore.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnErroreAllaVoltaNellOrdineDeiCampi()
    {
        // Nome mancante e numero sbagliato: prima il nome, che sta piu' in alto.
        var errore = PersonalContactForm.Check(Modulo(nome: null, cognome: null, cellulare: "abc"));

        Assert.Equal(PersonalContactField.Name, errore?.Field);
    }

    [Fact]
    public void LEmailVuoleLaChiocciola()
    {
        Assert.Equal(PersonalContactField.Email, PersonalContactForm.Check(Modulo(email: "mario.rossi"))?.Field);
        Assert.Null(PersonalContactForm.Check(Modulo(email: "mario.rossi@example.org")));
        Assert.Null(PersonalContactForm.Check(Modulo(email: "  ")));
    }

    // -----------------------------------------------------------------------
    // I doppioni
    // -----------------------------------------------------------------------

    private static Contact Voce(string? nome, string? cognome, params string[] numeri) => new()
    {
        Id = Guid.NewGuid(),
        FirstName = nome,
        LastName = cognome,
        Numbers = [.. numeri.Select(n => new PhoneNumber(n, PhoneNumberKind.Mobile))],
    };

    [Fact]
    public void LoStessoContattoScrittoDiversoESempreLoStesso()
    {
        var a = Voce("Mario", "Rossi", "333 1234567", "06 1234");
        var b = Voce("MARIO", " rossi ", "06-1234", "+39 333 1234567");

        Assert.Equal(PersonalContacts.DuplicateKey(a), PersonalContacts.DuplicateKey(b));
    }

    [Fact]
    public void StessoNomeNumeriDiversiSonoDueContatti()
    {
        var a = Voce("Mario", "Rossi", "333 1234567");
        var b = Voce("Mario", "Rossi", "333 7654321");

        Assert.NotEqual(PersonalContacts.DuplicateKey(a), PersonalContacts.DuplicateKey(b));
    }

    [Fact]
    public void StessiNumeriNomeDiversoSonoDueContatti()
    {
        var a = Voce("Mario", "Rossi", "333 1234567");
        var b = Voce("Anna", "Rossi", "333 1234567");

        Assert.NotEqual(PersonalContacts.DuplicateKey(a), PersonalContacts.DuplicateKey(b));
    }

    // -----------------------------------------------------------------------
    // Che cosa si dice
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(0, 0, "Rubrica vuota. Control N aggiunge un contatto, oppure importa un file dalle impostazioni")]
    [InlineData(1240, 0, "Rubrica, 1240 contatti. Digita per cercare, freccia giu' per scendere nei risultati")]
    [InlineData(1240, 12, "Rubrica, 1240 contatti, di cui 12 personali. Digita per cercare, freccia giu' per scendere nei risultati")]
    [InlineData(1240, 1, "Rubrica, 1240 contatti, di cui uno personale. Digita per cercare, freccia giu' per scendere nei risultati")]
    [InlineData(12, 12, "Rubrica, 12 contatti, tutti personali. Digita per cercare, freccia giu' per scendere nei risultati")]
    [InlineData(1, 1, "Rubrica, un contatto, personale. Digita per cercare, freccia giu' per scendere nei risultati")]
    public void LAperturaDellaRubricaDiceQuantiSonoPersonali(int totale, int personali, string atteso)
        => Assert.Equal(atteso, PersonalContacts.ContactsOpening(totale, personali));

    [Theory]
    [InlineData(12, 0, 40, "Aggiunti 12 contatti alla rubrica personale. In rubrica ci sono 40 voci")]
    [InlineData(1, 0, 1, "Aggiunto un contatto alla rubrica personale. In rubrica c'e' una voce")]
    [InlineData(0, 12, 40, "Nessun contatto aggiunto alla rubrica personale: 12 c'erano gia'. In rubrica ci sono 40 voci")]
    [InlineData(3, 1, 40, "Aggiunti 3 contatti alla rubrica personale: uno c'era gia'. In rubrica ci sono 40 voci")]
    public void LImportazioneDiceQuantiCErano(int aggiunti, int presenti, int totale, string atteso)
        => Assert.Equal(atteso, PersonalContacts.ImportOutcome(aggiunti, presenti, totale));

    // -----------------------------------------------------------------------
    // Il comando e i tasti
    // -----------------------------------------------------------------------

    [Fact]
    public void AggiungiAllaRubricaStaSuControlNSoloLocale()
    {
        var profilo = HotkeyProfile.CreateDefault();

        var locale = profilo.Get(HotkeyCommand.AddPersonalContact, HotkeyScope.Local);

        Assert.NotNull(locale);
        Assert.Equal("N", locale.Key);
        Assert.Equal(HotkeyModifiers.Control, locale.Modifiers);

        // Una globale toglierebbe Control N agli altri programmi, dove apre un
        // documento nuovo.
        Assert.Null(profilo.Get(HotkeyCommand.AddPersonalContact, HotkeyScope.Global));
        Assert.Equal(HotkeyCommand.AddPersonalContact, profilo.Resolve("N", HotkeyModifiers.Control, HotkeyScope.Local));
    }

    [Fact]
    public void ControlEECancNonSonoDiNessunComandoLocale()
    {
        // Sono i tasti fissi della rubrica per modificare ed eliminare un contatto
        // personale (§4.4): nel profilo predefinito non devono significare altro.
        var profilo = HotkeyProfile.CreateDefault();

        Assert.Null(profilo.Resolve("E", HotkeyModifiers.Control, HotkeyScope.Local));
        Assert.Null(profilo.Resolve("Delete", HotkeyModifiers.None, HotkeyScope.Local));
    }

    [Fact]
    public void UnProfiloDiPrimaRiceveControlNSeELibera()
    {
        var profilo = HotkeyProfile.CreateDefault();
        profilo.Remove(HotkeyCommand.AddPersonalContact, HotkeyScope.Local);
        profilo.KnownCommands.Remove(HotkeyCommand.AddPersonalContact);

        Assert.Contains(HotkeyCommand.AddPersonalContact, profilo.AddMissingDefaults());
        Assert.Equal("N", profilo.Get(HotkeyCommand.AddPersonalContact, HotkeyScope.Local)?.Key);
    }

    [Fact]
    public void IlCatalogoDescriveIlComando()
    {
        var voce = Assert.Single(HotkeyCommandCatalog.All, c => c.Command == HotkeyCommand.AddPersonalContact);

        Assert.Equal("Aggiungi alla rubrica", voce.Label);
        Assert.Contains("rubrica personale", voce.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void LeStatisticheContanoIlComandoSenzaPortareDati()
    {
        // Le statistiche contano i comandi per nome: il nome nuovo deve passare il
        // controllo del catalogo, che rifiuta numeri e nomi di persona.
        var evento = TelemetryCatalog.CommandUsed(
            new DateOnly(2026, 12, 14), "1.0.28.1", HotkeyCommand.AddPersonalContact, CommandOrigin.Keyboard);

        Assert.Empty(TelemetryCatalog.Check(evento));
    }
}
