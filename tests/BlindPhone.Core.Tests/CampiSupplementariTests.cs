using BlindPhone.Core.Domain;
using Xunit;

namespace BlindPhone.Core.Tests;

/// <summary>
/// Le regole dei campi supplementari della rubrica personale che non dipendono
/// dall'archivio né dalle finestre (docs/ANALISI-RUBRICA-PERSONALE.md, §4.9, D19–D25).
/// </summary>
/// <remarks>
/// Quali nomi un campo può avere, dove va un valore salvato quando l'elenco delle
/// Impostazioni cambia, che cosa diventa un campo numero, quale colonna di un file
/// diventa quale campo, e quando un contatto con i campi si può salvare.
/// </remarks>
public sealed class CampiSupplementariTests
{
    private static readonly PersonalFieldDefinition CodiceCliente = new("Codice cliente", PersonalFieldKind.Text);
    private static readonly PersonalFieldDefinition TelefonoDiCasa = new("Telefono di casa", PersonalFieldKind.Number);

    private static Contact Personale(params PhoneNumber[] numeri) => new()
    {
        Id = Guid.NewGuid(),
        FirstName = "Mario",
        LastName = "Rossi",
        Numbers = numeri,
        Source = Contact.PersonalSource,
        UpdatedAt = DateTimeOffset.Now,
    };

    // -----------------------------------------------------------------------
    // I nomi
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData("", "Scrivi il nome del campo")]
    [InlineData("   ", "Scrivi il nome del campo")]
    [InlineData("Note", "e' gia' un campo della finestra")]
    [InlineData("telefono", "e' gia' un campo della finestra")]
    [InlineData("Provenienza", "e' gia' un campo della finestra")]
    [InlineData("Casa (numero)", "non puo' finire con (numero)")]
    [InlineData("codice CLIENTE", "C'e' gia' un campo che si chiama")]
    public void UnNomeCheNonVaBeneLoDiceInItaliano(string nome, string attesa)
    {
        var errore = PersonalFields.CheckName(nome, ["Codice cliente"]);

        Assert.NotNull(errore);
        Assert.Contains(attesa, errore, StringComparison.Ordinal);
    }

    [Fact]
    public void UnNomeTroppoLungoNonVaBene()
    {
        var errore = PersonalFields.CheckName(new string('a', PersonalFields.MaxNameLength + 1), []);

        Assert.Contains("troppo lungo", errore, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Codice cliente")]
    [InlineData("Telefono di casa")]
    [InlineData("Targa_auto")]
    public void UnNomeNuovoVaBene(string nome) => Assert.Null(PersonalFields.CheckName(nome, ["Fisso"]));

    [Fact]
    public void GliSpaziDelNomeSiRipuliscono()
        => Assert.Equal("Codice cliente", PersonalFields.Normalize("  Codice   cliente "));

    // -----------------------------------------------------------------------
    // L'elenco delle Impostazioni
    // -----------------------------------------------------------------------

    [Fact]
    public void LElencoScrittoAManoPerdeLeVociCheNonPossonoEssereUnCampo()
    {
        var pulito = PersonalFields.Clean(
        [
            new(" Codice  cliente ", PersonalFieldKind.Text),
            null,
            new("", PersonalFieldKind.Text),
            new("Note", PersonalFieldKind.Text),
            new("codice cliente", PersonalFieldKind.Number),
            new("Strano", (PersonalFieldKind)42),
            TelefonoDiCasa,
        ]);

        Assert.Equal([CodiceCliente, TelefonoDiCasa], pulito);
    }

    [Fact]
    public void LElencoSiFermaAlMassimo()
    {
        var tanti = Enumerable.Range(1, PersonalFields.MaxDeclared + 5)
            .Select(i => new PersonalFieldDefinition($"Campo {i}", PersonalFieldKind.Text));

        Assert.Equal(PersonalFields.MaxDeclared, PersonalFields.Clean(tanti).Count);
    }

    // -----------------------------------------------------------------------
    // Dove sta un valore (D19, D23)
    // -----------------------------------------------------------------------

    [Fact]
    public void UnContattoNuovoHaICampiDellElencoVuotiENellOrdine()
    {
        var campi = PersonalFields.FieldsOf(null, [TelefonoDiCasa, CodiceCliente]);

        Assert.Equal(
            [
                new PersonalFieldValue("Telefono di casa", PersonalFieldKind.Number, "", Declared: true),
                new PersonalFieldValue("Codice cliente", PersonalFieldKind.Text, "", Declared: true),
            ],
            campi);
    }

    [Fact]
    public void IValoriVannoAlPostoDelCampoDellElencoEGliAltriInFondo()
    {
        var contatto = Personale(
                new PhoneNumber("333 1234567", PhoneNumberKind.Mobile),
                new PhoneNumber("0521 111222", PhoneNumberKind.Other) { Label = "telefono di casa" })
            with
            {
                ExtraFields = [new ContactField("Targa", "AB123CD"), new ContactField("Codice cliente", "C-42")],
            };

        var campi = PersonalFields.FieldsOf(contatto, [CodiceCliente, TelefonoDiCasa]);

        Assert.Equal(
            [
                new PersonalFieldValue("Codice cliente", PersonalFieldKind.Text, "C-42", Declared: true),

                // Il nome lo da' l'elenco, anche se il valore era salvato con le minuscole.
                new PersonalFieldValue("Telefono di casa", PersonalFieldKind.Number, "0521 111222", Declared: true),
                new PersonalFieldValue("Targa", PersonalFieldKind.Text, "AB123CD", Declared: false),
            ],
            campi);
    }

    [Fact]
    public void UnCampoToltoDallElencoRestaNelContattoComeCampoProprio()
    {
        var contatto = Personale(new PhoneNumber("333 1234567", PhoneNumberKind.Mobile))
            with { ExtraFields = [new ContactField("Codice cliente", "C-42")] };

        var campo = Assert.Single(PersonalFields.FieldsOf(contatto, []));

        Assert.Equal(new PersonalFieldValue("Codice cliente", PersonalFieldKind.Text, "C-42", Declared: false), campo);
    }

    [Fact]
    public void ICampiVuotiNonSiSalvanoEINumeriDiventanoRecapitiConIlLoroNome()
    {
        var prima = Personale(
            new PhoneNumber("333 1234567", PhoneNumberKind.Mobile),
            new PhoneNumber("0521 000000", PhoneNumberKind.Other) { Label = "Vecchio" });

        var dopo = PersonalFields.WithFields(prima,
        [
            new PersonalFieldValue("Codice cliente", PersonalFieldKind.Text, "  C-42 ", Declared: true),
            new PersonalFieldValue("Targa", PersonalFieldKind.Text, "   ", Declared: false),
            new PersonalFieldValue("Telefono di casa", PersonalFieldKind.Number, "0521 111222", Declared: true),
        ]);

        Assert.Equal([new ContactField("Codice cliente", "C-42")], dopo.ExtraFields);

        // Il cellulare resta; il campo numero di prima se ne va, al suo posto quello nuovo.
        Assert.Equal(2, dopo.Numbers.Count);
        Assert.Equal(new PhoneNumber("333 1234567", PhoneNumberKind.Mobile), dopo.Numbers[0]);
        Assert.Equal("0521 111222", dopo.Numbers[1].Number);
        Assert.Equal(PhoneNumberKind.Other, dopo.Numbers[1].Kind);
        Assert.Equal("Telefono di casa", dopo.Numbers[1].Label);
    }

    [Fact]
    public void UnCampoNumeroNonEUnSecondoNumero()
    {
        // Si dice e si esporta con il suo nome: fra gli «altri numeri» sarebbe detto due volte.
        var contatto = Personale(
            new PhoneNumber("201", PhoneNumberKind.Extension),
            new PhoneNumber("333 1234567", PhoneNumberKind.Mobile),
            new PhoneNumber("0521 111222", PhoneNumberKind.Other) { Label = "Telefono di casa" });

        Assert.Equal(["333 1234567"], contatto.OtherNumbers);
    }

    [Fact]
    public void UnContattoConIlSoloCampoNumeroSiChiamaSuQuello()
    {
        var contatto = Personale(new PhoneNumber("0521 111222", PhoneNumberKind.Other) { Label = "Telefono di casa" });

        Assert.Equal("0521 111222", contatto.PrimaryNumber);
    }

    [Fact]
    public void INomiGiaUsatiSiPropongonoUnaVoltaSolaInOrdineAlfabetico()
    {
        var uno = Personale(new PhoneNumber("1", PhoneNumberKind.Other) { Label = "Telefono di casa" })
            with { ExtraFields = [new ContactField("Targa", "X")] };
        var due = Personale(new PhoneNumber("2", PhoneNumberKind.Mobile))
            with { ExtraFields = [new ContactField("codice cliente", "Y"), new ContactField("TARGA", "Z")] };

        var nomi = PersonalFields.NamesInUse([uno, due]);

        Assert.Equal(
            [
                new PersonalFieldDefinition("codice cliente", PersonalFieldKind.Text),
                new PersonalFieldDefinition("Targa", PersonalFieldKind.Text),
                TelefonoDiCasa,
            ],
            nomi);
    }

    // -----------------------------------------------------------------------
    // Le colonne dei file (D22)
    // -----------------------------------------------------------------------

    [Fact]
    public void IlTitoloDiUnCampoNumeroFinisceConNumero()
    {
        Assert.Equal("Telefono di casa (numero)", PersonalFields.ColumnTitle("Telefono di casa", PersonalFieldKind.Number));
        Assert.Equal("Codice cliente", PersonalFields.ColumnTitle("Codice cliente", PersonalFieldKind.Text));
    }

    [Theory]
    [InlineData("Telefono di casa (numero)", "Telefono di casa", PersonalFieldKind.Number)]
    [InlineData("Codice cliente", "Codice cliente", PersonalFieldKind.Text)]

    // Un nome dell'elenco porta il suo tipo e la sua forma anche senza «(numero)».
    [InlineData("FISSO", "Fisso", PersonalFieldKind.Number)]
    public void UnaColonnaDiventaIlCampoGiusto(string titolo, string nome, PersonalFieldKind tipo)
    {
        var campo = PersonalFields.FromColumnTitle(titolo, [new PersonalFieldDefinition("Fisso", PersonalFieldKind.Number)]);

        Assert.Equal(new PersonalFieldDefinition(nome, tipo), campo);
    }

    [Theory]
    [InlineData("Note")]
    [InlineData("")]
    [InlineData(" (numero)")]
    public void UnTitoloCheNonPuoEssereUnCampoNonLoDiventa(string titolo)
        => Assert.Null(PersonalFields.FromColumnTitle(titolo, []));

    // -----------------------------------------------------------------------
    // Il controllo prima di salvare (D20)
    // -----------------------------------------------------------------------

    [Fact]
    public void UnCampoNumeroBastaComeNumero()
    {
        var modulo = new PersonalContactForm("Mario", null, null, null, null, null, null,
            [new PersonalFieldValue("Telefono di casa", PersonalFieldKind.Number, "0521 111222", Declared: true)]);

        Assert.Null(PersonalContactForm.Check(modulo));
    }

    [Fact]
    public void UnCampoDiTestoNonBastaComeNumeroELaFraseNominaICampiNumero()
    {
        var modulo = new PersonalContactForm("Mario", null, null, null, null, null, null,
        [
            new PersonalFieldValue("Codice cliente", PersonalFieldKind.Text, "C-42", Declared: true),
            new PersonalFieldValue("Telefono di casa", PersonalFieldKind.Number, "", Declared: true),
        ]);

        var errore = PersonalContactForm.Check(modulo);

        Assert.NotNull(errore);
        Assert.Equal(PersonalContactField.Extension, errore.Field);
        Assert.Contains("o un campo numero", errore.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SenzaCampiNumeroLaFraseEQuellaDiSempre()
    {
        var errore = PersonalContactForm.Check(new PersonalContactForm("Mario", null, null, null, null, null, null));

        Assert.Equal("Scrivi almeno un numero: interno, telefono o cellulare", errore?.Message);
    }

    [Fact]
    public void UnCampoNumeroConLeLettereRimandaAQuelCampo()
    {
        var modulo = new PersonalContactForm("Mario", null, null, null, null, "333 1234567", null,
        [
            new PersonalFieldValue("Codice cliente", PersonalFieldKind.Text, "abc", Declared: true),
            new PersonalFieldValue("Telefono di casa", PersonalFieldKind.Number, "casa mia", Declared: true),
        ]);

        var errore = PersonalContactForm.Check(modulo);

        Assert.NotNull(errore);
        Assert.Equal(PersonalContactField.Extra, errore.Field);
        Assert.Equal(1, errore.ExtraIndex);
        Assert.Equal("Nel campo Telefono di casa ci sono lettere: casa mia", errore.Message);
    }
}
