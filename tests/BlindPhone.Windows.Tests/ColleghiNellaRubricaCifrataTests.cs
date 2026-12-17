using System.Buffers.Binary;
using System.Text;
using BlindPhone.Contacts;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Speech;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// L'elenco dei colleghi dentro la rubrica cifrata: la modalità E di
/// docs/ANALISI-ELENCO-COLLEGHI-CLOUD.md, §13.
/// </summary>
/// <remarks>
/// <para>
/// Due promesse da tenere. La prima è per le postazioni installate: <b>senza elenco il
/// file resta quello di prima</b>, versione 1, che le versioni di BlindPhone dalla 1.0.27
/// in poi aprono come sempre. La seconda è per chi riceve il file: <b>l'elenco che arriva
/// è quello che è partito</b>, letto con le regole della scheda Colleghi, protetto dalla
/// stessa password e dalla stessa etichetta della rubrica.
/// </para>
/// <para>
/// Le prove del formato usano il minimo delle iterazioni, come
/// <see cref="EsportazioneRubricaTests"/>; una sola, quella dell'esportazione dall'archivio,
/// usa il valore vero.
/// </para>
/// </remarks>
public sealed class ColleghiNellaRubricaCifrataTests : IDisposable
{
    private const int IterazioniDiProva = EncryptedContactFile.MinimumIterations;
    private const string Password = "una password lunga";

    private const byte ParteCsv = 1;
    private const byte ParteColleghi = 2;

    private static readonly byte[] Firma =
        Encoding.ASCII.GetBytes("BlindPhone: rubrica cifrata. Si apre importandola in BlindPhone, con la password.\r\n");

    /// <summary>Posizione del byte della versione: subito dopo la firma.</summary>
    private static int PosizioneVersione => Firma.Length;

    /// <summary>
    /// Posizione del tipo del contenuto, l'ultimo byte dell'intestazione: versione,
    /// derivazione, iterazioni, sale con la lunghezza, nonce con la lunghezza, etichetta.
    /// </summary>
    private static int PosizioneTipo => Firma.Length + 1 + 1 + 4 + 1 + 16 + 1 + 12 + 1;

    private const string Elenco = "4021 Mario Rossi\r\n4022 Lucia Verdi\r\n4030";

    private readonly string _cartella = Path.Combine(
        Path.GetTempPath(), "blindphone-colleghi-cifrati-" + Guid.NewGuid().ToString("N"));

    public ColleghiNellaRubricaCifrataTests() => Directory.CreateDirectory(_cartella);

    public void Dispose()
    {
        try { Directory.Delete(_cartella, recursive: true); } catch (IOException) { }
    }

    // -----------------------------------------------------------------------
    // Il formato
    // -----------------------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \r\n ")]
    public void SenzaElencoIlFileRestaDiVersioneUno(string? colleghi)
    {
        var csv = Csv();
        var cifrato = EncryptedContactFile.Encrypt(csv, colleghi, Password, IterazioniDiProva);

        Assert.Equal(1, cifrato[PosizioneVersione]);
        Assert.Equal(1, cifrato[PosizioneTipo]);

        // Stessa lunghezza del file di sempre: niente parti, solo il CSV.
        Assert.Equal(EncryptedContactFile.Encrypt(csv, Password, IterazioniDiProva).Length, cifrato.Length);

        var aperto = EncryptedContactFile.Open(cifrato, Password);

        Assert.NotNull(aperto);
        Assert.Equal(csv, aperto.Csv);
        Assert.Null(aperto.Colleagues);
    }

    [Fact]
    public void ConLElencoIlFileEDiVersioneDueERiportaRubricaEColleghi()
    {
        var csv = Csv();
        var cifrato = EncryptedContactFile.Encrypt(csv, Elenco, Password, IterazioniDiProva);

        // Una postazione dalla 1.0.27 alla 1.0.29.1 legge questo byte, vede che non e'
        // 1 e dice di aggiornare BlindPhone, invece di dire il file danneggiato.
        Assert.Equal(2, cifrato[PosizioneVersione]);
        Assert.Equal(2, cifrato[PosizioneTipo]);
        EncryptedContactFile.Inspect(cifrato);

        var aperto = EncryptedContactFile.Open(cifrato, Password);

        Assert.NotNull(aperto);
        Assert.Equal(csv, aperto.Csv);
        Assert.Equal(Elenco, aperto.Colleagues);
    }

    [Fact]
    public void DecryptDaLaSolaRubricaAncheDaUnFileConIColleghi()
    {
        var csv = Csv();
        var cifrato = EncryptedContactFile.Encrypt(csv, Elenco, Password, IterazioniDiProva);

        Assert.Equal(csv, EncryptedContactFile.Decrypt(cifrato, Password));
    }

    [Fact]
    public void NelFileNonSiLeggonoIColleghi()
    {
        var cifrato = EncryptedContactFile.Encrypt(Csv(), Elenco, Password, IterazioniDiProva);
        var comeTesto = Encoding.UTF8.GetString(cifrato);

        Assert.DoesNotContain("Rossi", comeTesto);
        Assert.DoesNotContain("4021", comeTesto);
    }

    [Fact]
    public void LaPasswordSbagliataNonApreNemmenoIColleghi()
    {
        var cifrato = EncryptedContactFile.Encrypt(Csv(), Elenco, Password, IterazioniDiProva);

        Assert.Null(EncryptedContactFile.Open(cifrato, "un'altra password lunga"));
    }

    [Fact]
    public void UnByteCambiatoNelFileConIColleghiNonLoApre()
    {
        var cifrato = EncryptedContactFile.Encrypt(Csv(), Elenco, Password, IterazioniDiProva);
        cifrato[^20] ^= 0x01;

        Assert.Null(EncryptedContactFile.Open(cifrato, Password));
    }

    [Fact]
    public void UnaVersioneOltreLaDueDiceDiAggiornare()
    {
        var cifrato = EncryptedContactFile.Encrypt(Csv(), Elenco, Password, IterazioniDiProva);
        cifrato[PosizioneVersione] = 3;

        var errore = Assert.Throws<EncryptedContactFileException>(() => EncryptedContactFile.Inspect(cifrato));

        Assert.Equal(EncryptedContactFileProblem.NewerVersion, errore.Problem);
        Assert.Contains("aggiorna BlindPhone", errore.Message);
    }

    [Fact]
    public void VersioneETipoDelContenutoDevonoAndareInsieme()
    {
        // Una versione 1 che dichiara le parti, o una 2 che dichiara il solo CSV, non
        // le scrive BlindPhone: si dicono danneggiate prima di chiedere la password.
        var uno = EncryptedContactFile.Encrypt(Csv(), Password, IterazioniDiProva);
        uno[PosizioneTipo] = 2;

        var due = EncryptedContactFile.Encrypt(Csv(), Elenco, Password, IterazioniDiProva);
        due[PosizioneTipo] = 1;

        foreach (var file in new[] { uno, due })
        {
            var errore = Assert.Throws<EncryptedContactFileException>(() => EncryptedContactFile.Inspect(file));
            Assert.Equal(EncryptedContactFileProblem.Damaged, errore.Problem);
        }
    }

    [Fact]
    public void UnaParteSconosciutaSiSalta()
    {
        // E' il posto per quello che una versione futura vorra' aggiungere senza
        // chiedere a tutti di aggiornare.
        var csv = Csv();
        var parti = Parti(
            (9, [1, 2, 3, 4]),
            (ParteCsv, csv),
            (200, []),
            (ParteColleghi, Encoding.UTF8.GetBytes(Elenco)));

        var aperto = EncryptedContactFile.Open(EncryptedContactFile.EncryptParts(parti, Password, IterazioniDiProva), Password);

        Assert.NotNull(aperto);
        Assert.Equal(csv, aperto.Csv);
        Assert.Equal(Elenco, aperto.Colleagues);
    }

    [Fact]
    public void LeDuePartiInOrdineInversoSiLeggonoUgualmente()
    {
        var csv = Csv();
        var parti = Parti((ParteColleghi, Encoding.UTF8.GetBytes(Elenco)), (ParteCsv, csv));

        var aperto = EncryptedContactFile.Open(EncryptedContactFile.EncryptParts(parti, Password, IterazioniDiProva), Password);

        Assert.NotNull(aperto);
        Assert.Equal(csv, aperto.Csv);
        Assert.Equal(Elenco, aperto.Colleagues);
    }

    [Fact]
    public void UnaParteColleghiVuotaNonPortaUnElenco()
    {
        var parti = Parti((ParteCsv, Csv()), (ParteColleghi, Encoding.UTF8.GetBytes(" \r\n")));

        var aperto = EncryptedContactFile.Open(EncryptedContactFile.EncryptParts(parti, Password, IterazioniDiProva), Password);

        Assert.NotNull(aperto);
        Assert.Null(aperto.Colleagues);
    }

    public static TheoryData<string> PartiCheBlindPhoneNonScrive => new()
    {
        "senza il CSV",
        "il CSV due volte",
        "l'elenco due volte",
        "una lunghezza che sfora",
        "una lunghezza negativa",
        "un'intestazione di parte a meta'",
        "un elenco che non e' UTF-8",
    };

    [Theory]
    [MemberData(nameof(PartiCheBlindPhoneNonScrive))]
    public void LePartiCheNonTornanoDiconoIlFileDanneggiato(string caso)
    {
        var csv = Csv();
        var elenco = Encoding.UTF8.GetBytes(Elenco);

        var parti = caso switch
        {
            "senza il CSV" => Parti((ParteColleghi, elenco)),
            "il CSV due volte" => Parti((ParteCsv, csv), (ParteCsv, csv)),
            "l'elenco due volte" => Parti((ParteCsv, csv), (ParteColleghi, elenco), (ParteColleghi, elenco)),
            "una lunghezza che sfora" => ConLunghezza(Parti((ParteCsv, csv)), csv.Length + 1),
            "una lunghezza negativa" => ConLunghezza(Parti((ParteCsv, csv)), -1),
            "un'intestazione di parte a meta'" => [.. Parti((ParteCsv, csv)), ParteColleghi, 0, 0],
            "un elenco che non e' UTF-8" => Parti((ParteCsv, csv), (ParteColleghi, [0x34, 0x30, 0xC3, 0x28])),
            _ => throw new ArgumentOutOfRangeException(nameof(caso)),
        };

        var cifrato = EncryptedContactFile.EncryptParts(parti, Password, IterazioniDiProva);

        // L'intestazione e' giusta: il guasto si vede solo dopo la password.
        EncryptedContactFile.Inspect(cifrato);

        var errore = Assert.Throws<EncryptedContactFileException>(() => EncryptedContactFile.Open(cifrato, Password));
        Assert.Equal(EncryptedContactFileProblem.Damaged, errore.Problem);

        static byte[] ConLunghezza(byte[] parti, int lunghezza)
        {
            BinaryPrimitives.WriteInt32LittleEndian(parti.AsSpan(1, 4), lunghezza);
            return parti;
        }
    }

    // -----------------------------------------------------------------------
    // L'esportazione dall'archivio
    // -----------------------------------------------------------------------

    [Fact]
    public async Task LEsportazioneCifrataPortaLElencoComeLoLeggeLaScheda()
    {
        var percorso = Path.Combine(_cartella, "rubrica" + EncryptedContactFile.Extension);

        // Come lo scrive chi lo compila a mano: un collega in ferie messo da parte, un
        // doppione, una riga vuota.
        const string scritto = "4021 Mario Rossi\r\n# 4025 Anna Neri, in ferie\r\n\r\n4022 Lucia Verdi\r\n4021 Mario Rossi\r\n4030";

        // Con le iterazioni vere: e' la strada del pulsante.
        var esito = await ContactExport.ExportAsync(
            new RubricaInMemoria([Voce()]), percorso, Password, CancellationToken.None, colleagues: scritto);

        Assert.Equal(new ContactExportResult(1, Encrypted: true, Colleagues: 3), esito);

        var aperto = EncryptedContactFile.Open(EncryptedContactFile.Read(percorso), Password);

        Assert.NotNull(aperto);
        Assert.Equal(ColleagueRoster.Format(ColleagueRoster.Parse(scritto)), aperto.Colleagues);
        Assert.DoesNotContain("Anna Neri", aperto.Colleagues);

        var voci = await ContactExport.EncryptedSource(aperto.Csv, percorso).LoadAsync(CancellationToken.None);
        Assert.Equal("Bianchi Niccolò", Assert.Single(voci).DisplayName);
    }

    [Fact]
    public async Task LEsportazioneNonPortaPiuDiCinquantaColleghi()
    {
        var percorso = Path.Combine(_cartella, "rubrica" + EncryptedContactFile.Extension);
        var sessanta = string.Join("\r\n", Enumerable.Range(4000, 60).Select(n => $"{n} Collega {n}"));

        var esito = await ContactExport.ExportAsync(
            new RubricaInMemoria([Voce()]), percorso, Password, CancellationToken.None, colleagues: sessanta);

        Assert.Equal(ColleagueRoster.MaxEntries, esito.Colleagues);

        var aperto = EncryptedContactFile.Open(EncryptedContactFile.Read(percorso), Password);

        Assert.NotNull(aperto);
        Assert.Equal(ColleagueRoster.MaxEntries, ColleagueRoster.Parse(aperto.Colleagues).Count);
        Assert.DoesNotContain("4050", aperto.Colleagues);
    }

    [Fact]
    public async Task UnElencoFattoSoloDiRigheMesseDaParteLasciaIlFileDiVersioneUno()
    {
        var percorso = Path.Combine(_cartella, "rubrica" + EncryptedContactFile.Extension);

        var esito = await ContactExport.ExportAsync(
            new RubricaInMemoria([Voce()]), percorso, Password, CancellationToken.None, colleagues: "# 4021 Mario Rossi");

        Assert.Equal(0, esito.Colleagues);
        Assert.Equal(1, File.ReadAllBytes(percorso)[PosizioneVersione]);
    }

    [Fact]
    public async Task NelCsvInChiaroLElencoNonVaMai()
    {
        var percorso = Path.Combine(_cartella, "rubrica.csv");

        var esito = await ContactExport.ExportAsync(
            new RubricaInMemoria([Voce()]), percorso, password: null, CancellationToken.None, colleagues: Elenco);

        Assert.Equal(new ContactExportResult(1, Encrypted: false), esito);
        Assert.Equal(ContactCsvExport.ToBytes([Voce()]), await File.ReadAllBytesAsync(percorso));
        Assert.DoesNotContain("Rossi", Encoding.UTF8.GetString(await File.ReadAllBytesAsync(percorso)));
    }

    // -----------------------------------------------------------------------
    // Quello che si dice all'importazione
    // -----------------------------------------------------------------------

    [Fact]
    public void SenzaElencoNellaPostazioneLaCasellaDiceCheArriva()
    {
        Assert.Equal("Importa anche l'elenco dei colleghi, 14 interni", ColleaguesImportTexts.CheckBoxLabel(14));
        Assert.Equal("Importa anche l'elenco dei colleghi, un interno", ColleaguesImportTexts.CheckBoxLabel(1));

        Assert.Contains("non ha ancora un elenco", ColleaguesImportTexts.Effect(14, 0, chosen: true));
        Assert.Contains("restera' senza", ColleaguesImportTexts.Effect(14, 0, chosen: false));
    }

    [Fact]
    public void ConUnElencoNellaPostazioneLaCasellaDiceQuantiInterniSiPerdono()
    {
        // E2: l'elenco del file sostituisce, e chi spunta deve sapere che cosa perde.
        Assert.Equal(
            "L'elenco del file, 14 interni, prende il posto di quello di questa postazione, che ha 9 interni.",
            ColleaguesImportTexts.Effect(14, 9, chosen: true));

        Assert.StartsWith("Resta l'elenco di questa postazione, un interno.", ColleaguesImportTexts.Effect(14, 1, chosen: false));
    }

    [Fact]
    public void LAperturaDiUnFileSenzaElencoNonAggiungeNiente()
    {
        Assert.Equal(string.Empty, ColleaguesImportTexts.OnOpen(0, 9));
        Assert.Contains("arrivera' insieme alla rubrica", ColleaguesImportTexts.OnOpen(14, 0));
        Assert.Contains("spunta Importa anche l'elenco dei colleghi", ColleaguesImportTexts.OnOpen(14, 9));
    }

    [Fact]
    public void LEsitoDiceQuantiColleghiSonoArrivatiEAlPostoDiQuanti()
    {
        Assert.Equal(". Importato anche l'elenco dei colleghi: 14 interni", ColleaguesImportTexts.Outcome(14, 0));
        Assert.Equal(
            ". Importato anche l'elenco dei colleghi: 14 interni, al posto dei 9 di prima",
            ColleaguesImportTexts.Outcome(14, 9));
        Assert.EndsWith("al posto di quello di prima", ColleaguesImportTexts.Outcome(1, 1));
    }

    // -----------------------------------------------------------------------
    // Ausiliari
    // -----------------------------------------------------------------------

    private static Contact Voce() => new()
    {
        Id = Guid.Parse("8d1f7c2e-5b8a-4f0e-9c1d-3a2b4c5d6e7f"),
        FirstName = "Niccolò",
        LastName = "Bianchi",
        DisplayName = "Bianchi Niccolò",
        Numbers = [new PhoneNumber("2127", PhoneNumberKind.Extension, true)],
    };

    private static byte[] Csv() => ContactCsvExport.ToBytes([Voce()]);

    /// <summary>Compone le parti come le compone BlindPhone: tipo, lunghezza, valore.</summary>
    private static byte[] Parti(params (byte Tipo, byte[] Valore)[] parti)
    {
        var uscita = new List<byte>();

        foreach (var (tipo, valore) in parti)
        {
            var lunghezza = new byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(lunghezza, valore.Length);

            uscita.Add(tipo);
            uscita.AddRange(lunghezza);
            uscita.AddRange(valore);
        }

        return [.. uscita];
    }

    /// <summary>Un archivio che restituisce le voci date, per l'esportazione.</summary>
    private sealed class RubricaInMemoria(IReadOnlyList<Contact> voci) : BlindPhone.Core.Abstractions.IContactRepository
    {
        public Task<IReadOnlyList<Contact>> GetAllAsync(CancellationToken cancellationToken) => Task.FromResult(voci);

        public Task<int> CountAsync(CancellationToken cancellationToken) => Task.FromResult(voci.Count);

        public Task<IReadOnlyList<Contact>> SearchAsync(string query, int limit, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<Contact>> ResolveByNumberAsync(string number, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<Contact?> GetBySpeedDialAsync(int slot, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> UpsertAsync(IEnumerable<Contact> contacts, string sourceName, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> ClearAsync(string? sourceName, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }
}
