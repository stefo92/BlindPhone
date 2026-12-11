using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace BlindPhone.Contacts;

/// <summary>
/// La rubrica cifrata di BlindPhone: un file che si apre solo importandolo in
/// BlindPhone, con la password con cui è stato esportato.
/// </summary>
/// <remarks>
/// <para>
/// <b>Che cosa contiene.</b> Il CSV di <see cref="ContactCsvExport"/>, cifrato con
/// AES-256-GCM. La chiave si ricava dalla password con PBKDF2-HMAC-SHA256 a 600.000
/// iterazioni, il valore che OWASP raccomanda per questa funzione; il criterio di blocco
/// delle impostazioni ne usa 200.000. Il formato è nostro perché nessuno standard che
/// Windows apra da solo cifra in modo robusto: gli ZIP cifrati vogliono 7-Zip e
/// ricavano la chiave con mille iterazioni fisse, e quelli che Esplora file apre usano
/// una cifratura che si rompe in pochi minuti (docs/ANALISI-ESPORTAZIONE-RUBRICA.md,
/// §5).
/// </para>
/// <para>
/// <b>Com'è fatto il file.</b> Una riga di testo leggibile, che dice a chi lo apre con
/// il Blocco note che cos'è e come si apre; poi un'intestazione binaria — versione,
/// funzione di derivazione, iterazioni, sale, nonce, lunghezza dell'etichetta, tipo del
/// contenuto — poi il contenuto cifrato, e in fondo l'etichetta di autenticazione.
/// </para>
/// <para>
/// <b>L'intestazione è autenticata insieme al contenuto.</b> Entra come dato associato
/// della cifratura: chi abbassasse le iterazioni scritte nel file per rendere più
/// rapido un attacco otterrebbe un file che non si apre più, nemmeno con la password
/// giusta.
/// </para>
/// <para>
/// <b>Una password sbagliata e un file danneggiato non si distinguono</b>, ed è una
/// proprietà della cifratura autenticata, non una mancanza: entrambi danno
/// un'etichetta che non torna. Quello che si può controllare prima — che il file sia
/// una rubrica cifrata, di una versione che sappiamo leggere, completa — si controlla
/// in <see cref="Inspect"/>, prima di chiedere la password.
/// </para>
/// </remarks>
public static class EncryptedContactFile
{
    /// <summary>Estensione proposta per il file.</summary>
    public const string Extension = ".bprubrica";

    /// <summary>Iterazioni di PBKDF2 per i file nuovi.</summary>
    public const int DefaultIterations = 600_000;

    /// <summary>Contenuto più grande che si accetta di cifrare o di decifrare.</summary>
    /// <remarks>
    /// La rubrica di un ospedale, diecimila voci, sta in un paio di megabyte. Il limite
    /// serve a non allocare la memoria che un file malformato dichiara.
    /// </remarks>
    public const int MaximumPayloadBytes = 256 * 1024 * 1024;

    /// <summary>Iterazioni accettate in lettura, al minimo.</summary>
    /// <remarks>Un file con meno iterazioni non l'ha scritto BlindPhone.</remarks>
    internal const int MinimumIterations = 100_000;

    /// <summary>Iterazioni accettate in lettura, al massimo.</summary>
    /// <remarks>
    /// Senza un tetto, un file con quattro miliardi di iterazioni dichiarate terrebbe
    /// occupata la postazione per ore a ogni tentativo di password.
    /// </remarks>
    internal const int MaximumIterations = 10_000_000;

    private const byte FormatVersion = 1;
    private const byte KdfPbkdf2Sha256 = 1;
    private const byte PayloadBlindPhoneCsv = 1;

    private const int SaltLength = 16;
    private const int NonceLength = 12;
    private const int TagLength = 16;
    private const int KeyLength = 32;

    /// <summary>La riga leggibile con cui il file comincia.</summary>
    /// <remarks>
    /// Solo caratteri ASCII: chi la legge con un programma che sbaglia la codifica la
    /// legge comunque. È anche la firma del formato, quindi non va più cambiata.
    /// </remarks>
    private static ReadOnlySpan<byte> Signature
        => "BlindPhone: rubrica cifrata. Si apre importandola in BlindPhone, con la password.\r\n"u8;

    /// <summary>Lunghezza dell'intestazione dopo la firma.</summary>
    /// <remarks>
    /// Versione, funzione di derivazione, iterazioni (quattro byte), lunghezza e valore
    /// del sale, lunghezza e valore del nonce, lunghezza dell'etichetta, tipo del
    /// contenuto.
    /// </remarks>
    private static int HeaderLength => Signature.Length + 1 + 1 + 4 + 1 + SaltLength + 1 + NonceLength + 1 + 1;

    /// <summary>Se il file comincia con la firma della rubrica cifrata.</summary>
    /// <param name="path">Percorso del file.</param>
    /// <remarks>
    /// Legge solo l'inizio del file, ed è il controllo con cui l'importazione decide la
    /// strada prima di guardare l'estensione: un file rinominato si riconosce lo stesso.
    /// Un file che non si apre risponde «no», e il guasto lo dirà la lettura vera.
    /// </remarks>
    public static bool HasSignature(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

            var inizio = new byte[Signature.Length];
            var letti = stream.ReadAtLeast(inizio, inizio.Length, throwOnEndOfStream: false);

            return letti == inizio.Length && inizio.AsSpan().SequenceEqual(Signature);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Se il contenuto comincia con la firma della rubrica cifrata.</summary>
    /// <param name="content">Contenuto del file.</param>
    public static bool HasSignature(ReadOnlySpan<byte> content)
        => content.Length >= Signature.Length && content[..Signature.Length].SequenceEqual(Signature);

    /// <summary>Legge il file in memoria, rifiutando quelli troppo grandi per essere una rubrica.</summary>
    /// <param name="path">Percorso del file.</param>
    /// <exception cref="EncryptedContactFileException">Il file è troppo grande.</exception>
    public static byte[] Read(string path)
    {
        var lunghezza = new FileInfo(path).Length;

        if (lunghezza > (long)MaximumPayloadBytes + HeaderLength + TagLength)
        {
            throw new EncryptedContactFileException(EncryptedContactFileProblem.TooLarge);
        }

        return File.ReadAllBytes(path);
    }

    /// <summary>
    /// Controlla che il contenuto sia una rubrica cifrata leggibile, prima di chiedere
    /// la password.
    /// </summary>
    /// <param name="content">Contenuto del file.</param>
    /// <exception cref="EncryptedContactFileException">
    /// Non è una rubrica cifrata, è di una versione che non si sa leggere, o è
    /// danneggiata.
    /// </exception>
    public static void Inspect(ReadOnlySpan<byte> content) => ReadHeader(content);

    /// <summary>Cifra il contenuto con la password.</summary>
    /// <param name="payload">Il CSV della rubrica.</param>
    /// <param name="password">Password scelta o generata.</param>
    /// <returns>Il file completo.</returns>
    public static byte[] Encrypt(ReadOnlySpan<byte> payload, string password)
        => Encrypt(payload, password, DefaultIterations);

    /// <summary>Cifra il contenuto con un numero di iterazioni dato, per le prove.</summary>
    internal static byte[] Encrypt(ReadOnlySpan<byte> payload, string password, int iterations)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, MinimumIterations);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(iterations, MaximumIterations);

        if (payload.Length > MaximumPayloadBytes)
        {
            throw new EncryptedContactFileException(EncryptedContactFileProblem.TooLarge);
        }

        var sale = RandomNumberGenerator.GetBytes(SaltLength);
        var nonce = RandomNumberGenerator.GetBytes(NonceLength);

        var file = new byte[HeaderLength + payload.Length + TagLength];
        WriteHeader(file, iterations, sale, nonce);

        var intestazione = file.AsSpan(0, HeaderLength);
        var cifrato = file.AsSpan(HeaderLength, payload.Length);
        var etichetta = file.AsSpan(HeaderLength + payload.Length, TagLength);

        var chiave = DeriveKey(password, sale, iterations);

        try
        {
            using var aes = new AesGcm(chiave, TagLength);
            aes.Encrypt(nonce, payload, cifrato, etichetta, intestazione);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(chiave);
        }

        return file;
    }

    /// <summary>
    /// Decifra il file con la password scritta dall'operatore.
    /// </summary>
    /// <param name="content">Contenuto del file.</param>
    /// <param name="typedPassword">La password come l'ha scritta l'operatore.</param>
    /// <returns>
    /// Il CSV della rubrica, oppure <c>null</c> se la password non apre il file: o è
    /// sbagliata, o il file è stato alterato dopo l'esportazione.
    /// </returns>
    /// <exception cref="EncryptedContactFileException">
    /// Il file non è una rubrica cifrata leggibile: lo dice prima di provare la password.
    /// </exception>
    /// <remarks>
    /// Prova le forme della password di <see cref="ContactFilePassword.Candidates"/>:
    /// quella scritta e, se somiglia a una password generata, la sua forma esatta. Chi
    /// detta una password al telefono non detta i trattini, e chi la scrive può avere
    /// le maiuscole bloccate.
    /// </remarks>
    public static byte[]? Decrypt(ReadOnlySpan<byte> content, string typedPassword)
    {
        var intestazione = ReadHeader(content);

        foreach (var candidata in ContactFilePassword.Candidates(typedPassword))
        {
            if (TryDecrypt(content, intestazione, candidata) is { } chiaro) return chiaro;
        }

        return null;
    }

    private static byte[]? TryDecrypt(ReadOnlySpan<byte> content, Header header, string password)
    {
        var lunghezza = content.Length - HeaderLength - TagLength;

        var chiaro = new byte[lunghezza];
        var chiave = DeriveKey(password, header.Salt, header.Iterations);

        try
        {
            using var aes = new AesGcm(chiave, TagLength);

            aes.Decrypt(
                header.Nonce,
                content.Slice(HeaderLength, lunghezza),
                content.Slice(HeaderLength + lunghezza, TagLength),
                chiaro,
                content[..HeaderLength]);

            return chiaro;
        }
        catch (AuthenticationTagMismatchException)
        {
            CryptographicOperations.ZeroMemory(chiaro);
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(chiave);
        }
    }

    private static void WriteHeader(Span<byte> file, int iterations, byte[] salt, byte[] nonce)
    {
        Signature.CopyTo(file);
        var posizione = Signature.Length;

        file[posizione++] = FormatVersion;
        file[posizione++] = KdfPbkdf2Sha256;

        BinaryPrimitives.WriteInt32LittleEndian(file.Slice(posizione, 4), iterations);
        posizione += 4;

        file[posizione++] = SaltLength;
        salt.CopyTo(file[posizione..]);
        posizione += SaltLength;

        file[posizione++] = NonceLength;
        nonce.CopyTo(file[posizione..]);
        posizione += NonceLength;

        file[posizione++] = TagLength;
        file[posizione] = PayloadBlindPhoneCsv;
    }

    private readonly record struct Header(int Iterations, byte[] Salt, byte[] Nonce);

    /// <summary>Legge l'intestazione, rifiutando quello che non si sa leggere.</summary>
    /// <remarks>
    /// Le lunghezze di sale, nonce ed etichetta sono scritte nel file ma devono essere
    /// esattamente quelle della versione 1: un formato che le cambiasse sarebbe una
    /// versione nuova, e accettarle qui vorrebbe dire decifrare con parametri che
    /// nessuno ha deciso.
    /// </remarks>
    private static Header ReadHeader(ReadOnlySpan<byte> content)
    {
        if (!HasSignature(content)) throw new EncryptedContactFileException(EncryptedContactFileProblem.NotEncryptedContacts);

        var posizione = Signature.Length;

        if (content.Length <= posizione) throw Damaged();

        if (content[posizione] != FormatVersion)
        {
            throw new EncryptedContactFileException(EncryptedContactFileProblem.NewerVersion);
        }

        if (content.Length < HeaderLength + TagLength) throw Damaged();

        posizione++;
        if (content[posizione++] != KdfPbkdf2Sha256) throw Damaged();

        var iterazioni = BinaryPrimitives.ReadInt32LittleEndian(content.Slice(posizione, 4));
        posizione += 4;

        if (iterazioni is < MinimumIterations or > MaximumIterations) throw Damaged();

        if (content[posizione++] != SaltLength) throw Damaged();
        var sale = content.Slice(posizione, SaltLength).ToArray();
        posizione += SaltLength;

        if (content[posizione++] != NonceLength) throw Damaged();
        var nonce = content.Slice(posizione, NonceLength).ToArray();
        posizione += NonceLength;

        if (content[posizione++] != TagLength) throw Damaged();
        if (content[posizione] != PayloadBlindPhoneCsv) throw Damaged();

        if (content.Length - HeaderLength - TagLength > MaximumPayloadBytes)
        {
            throw new EncryptedContactFileException(EncryptedContactFileProblem.TooLarge);
        }

        return new Header(iterazioni, sale, nonce);

        static EncryptedContactFileException Damaged() => new(EncryptedContactFileProblem.Damaged);
    }

    /// <summary>Ricava la chiave dalla password.</summary>
    /// <remarks>
    /// La password si normalizza in forma composta prima di diventare byte: la stessa
    /// «à» scritta con un tasto o con l'accento a parte darebbe due chiavi diverse, e il
    /// file non si aprirebbe su una postazione con una tastiera diversa.
    /// </remarks>
    private static byte[] DeriveKey(string password, byte[] salt, int iterations)
    {
        var segreto = Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormC));

        try
        {
            return Rfc2898DeriveBytes.Pbkdf2(segreto, salt, iterations, HashAlgorithmName.SHA256, KeyLength);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(segreto);
        }
    }
}

/// <summary>Perché una rubrica cifrata non si può aprire, prima ancora della password.</summary>
public enum EncryptedContactFileProblem
{
    /// <summary>Il file non è una rubrica cifrata di BlindPhone.</summary>
    NotEncryptedContacts,

    /// <summary>Il file viene da una versione di BlindPhone più recente.</summary>
    NewerVersion,

    /// <summary>Il file è incompleto o alterato.</summary>
    Damaged,

    /// <summary>Il file è troppo grande per essere una rubrica.</summary>
    TooLarge,
}

/// <summary>Una rubrica cifrata che non si può aprire, con il motivo.</summary>
public sealed class EncryptedContactFileException : Exception
{
    /// <summary>Crea l'eccezione.</summary>
    /// <param name="problem">Il motivo.</param>
    public EncryptedContactFileException(EncryptedContactFileProblem problem)
        : base(Describe(problem))
    {
        Problem = problem;
    }

    /// <summary>Il motivo.</summary>
    public EncryptedContactFileProblem Problem { get; }

    /// <summary>Il motivo in una frase da pronunciare, che dice anche che cosa fare.</summary>
    /// <param name="problem">Il motivo.</param>
    public static string Describe(EncryptedContactFileProblem problem) => problem switch
    {
        EncryptedContactFileProblem.NotEncryptedContacts
            => "Il file non e' una rubrica cifrata di BlindPhone",
        EncryptedContactFileProblem.NewerVersion
            => "La rubrica cifrata viene da una versione di BlindPhone piu' recente: aggiorna BlindPhone e riprova",
        EncryptedContactFileProblem.TooLarge
            => "Il file e' troppo grande per essere una rubrica",
        _ => "La rubrica cifrata e' danneggiata o incompleta: chiedi a chi te l'ha data di esportarla di nuovo",
    };
}
