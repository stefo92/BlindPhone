using System.Security.Cryptography;
using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Domain;
using Microsoft.Extensions.Logging;

namespace BlindPhone.Contacts;

/// <summary>Esito di un'esportazione della rubrica.</summary>
/// <param name="Count">Voci scritte nel file.</param>
/// <param name="Encrypted">Se il file è la rubrica cifrata di BlindPhone.</param>
/// <param name="Colleagues">Colleghi dell'elenco scritti nel file; zero se l'elenco non c'è.</param>
public sealed record ContactExportResult(int Count, bool Encrypted, int Colleagues = 0);

/// <summary>
/// Esporta la rubrica della postazione in un file, in chiaro o cifrato, e prepara la
/// lettura di una rubrica cifrata da importare.
/// </summary>
/// <remarks>
/// Sta qui e non nella finestra delle impostazioni perché le prove la devono poter
/// esercitare per intero — archivio, file, rilettura — senza aprire finestre.
/// </remarks>
public static class ContactExport
{
    /// <summary>Esporta tutte le voci dell'archivio.</summary>
    /// <param name="contacts">Archivio della postazione.</param>
    /// <param name="path">File di destinazione; se esiste viene sostituito.</param>
    /// <param name="password">
    /// Password della rubrica cifrata, oppure <c>null</c> per il CSV in chiaro.
    /// </param>
    /// <param name="cancellationToken">Token di annullamento.</param>
    /// <param name="onlyPersonal">Se esportare solo i contatti della rubrica personale.</param>
    /// <param name="declared">L'elenco dei campi delle Impostazioni, per l'ordine delle loro colonne.</param>
    /// <param name="colleagues">
    /// L'elenco dei colleghi della scheda Colleghi, da mettere nel file cifrato; <c>null</c>
    /// o vuoto per la sola rubrica. Nel CSV in chiaro non va mai.
    /// </param>
    /// <returns>Quante voci e quanti colleghi sono stati scritti, e in che forma.</returns>
    /// <remarks>
    /// <para>
    /// <b>Con la password il CSV in chiaro non tocca mai il disco.</b> Si compone e si
    /// cifra in memoria, e la copia in chiaro si azzera appena cifrata: sul disco arriva
    /// soltanto il file cifrato.
    /// </para>
    /// <para>
    /// <b>L'elenco dei colleghi si riscrive come lo legge la scheda</b>, con
    /// <see cref="ColleagueRoster"/>: righe messe da parte con il cancelletto e doppioni
    /// restano fuori, e il file porta al più cinquanta colleghi, come la scheda.
    /// </para>
    /// </remarks>
    public static async Task<ContactExportResult> ExportAsync(
        IContactRepository contacts,
        string path,
        string? password,
        CancellationToken cancellationToken,
        bool onlyPersonal = false,
        IReadOnlyList<PersonalFieldDefinition>? declared = null,
        string? colleagues = null)
    {
        ArgumentNullException.ThrowIfNull(contacts);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var tutte = await contacts.GetAllAsync(cancellationToken).ConfigureAwait(false);

        // Solo i contatti personali e' il salvataggio della propria rubrica (D10 di
        // docs/ANALISI-RUBRICA-PERSONALE.md): la rubrica dell'ente torna con il
        // riallineamento, quella personale solo da un file come questo.
        IReadOnlyList<Contact> voci = onlyPersonal ? [.. tutte.Where(c => c.IsPersonal)] : tutte;
        var csv = ContactCsvExport.ToBytes(voci, declared);

        if (password is null)
        {
            WriteReplacing(path, csv);
            return new ContactExportResult(voci.Count, Encrypted: false);
        }

        var elenco = ColleagueRoster.Parse(colleagues);
        byte[] cifrato;

        try
        {
            cifrato = EncryptedContactFile.Encrypt(
                csv,
                elenco.Count > 0 ? ColleagueRoster.Format(elenco) : null,
                password);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(csv);
        }

        WriteReplacing(path, cifrato);

        return new ContactExportResult(voci.Count, Encrypted: true, elenco.Count);
    }

    /// <summary>
    /// Scrive il file passando da uno temporaneo nella stessa cartella.
    /// </summary>
    /// <param name="path">File di destinazione.</param>
    /// <param name="content">Contenuto.</param>
    /// <remarks>
    /// Un'esportazione interrotta — la chiavetta tolta, la cartella di rete caduta — non
    /// lascia un file a metà con il nome giusto, che si scoprirebbe incompleto solo
    /// importandolo su un'altra postazione. E un file esistente con lo stesso nome resta
    /// com'era finché quello nuovo non è scritto per intero.
    /// </remarks>
    public static void WriteReplacing(string path, ReadOnlySpan<byte> content)
    {
        var completo = Path.GetFullPath(path);
        var cartella = Path.GetDirectoryName(completo)
                       ?? throw new ArgumentException("Il percorso non ha una cartella", nameof(path));

        var temporaneo = Path.Combine(cartella, $"{Path.GetFileName(completo)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (var stream = new FileStream(temporaneo, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(content);
                stream.Flush(flushToDisk: true);
            }

            try
            {
                File.Move(temporaneo, completo, overwrite: true);
            }
            catch (UnauthorizedAccessException) when (HeldOpen(completo) is { } aperto)
            {
                // SOSTITUIRE UN FILE APERTO IN EXCEL DICE "ACCESSO NEGATO".
                //
                // Windows risponde cosi' quando il file da sostituire e' tenuto aperto,
                // e l'operatore si sentirebbe dire che non ha i permessi sulla cartella:
                // la causa sbagliata, che manda a cercare dalla parte opposta. Si
                // riferisce invece il guasto vero, che ContactFileErrors sa dire.
                throw aperto;
            }
        }
        catch
        {
            try
            {
                if (File.Exists(temporaneo)) File.Delete(temporaneo);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Il guasto da riferire e' quello della scrittura, non questo.
            }

            throw;
        }
    }

    /// <summary>
    /// Il guasto di condivisione di un file tenuto aperto da un altro programma, oppure
    /// <c>null</c> se il file non c'è o non è aperto.
    /// </summary>
    /// <param name="path">File da controllare.</param>
    private static IOException? HeldOpen(string path)
    {
        if (!File.Exists(path)) return null;

        try
        {
            using var prova = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return null;
        }
        catch (IOException ex) when (ContactFileErrors.IsLocked(ex))
        {
            return ex;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sola lettura o permessi: l'accesso negato era la causa vera.
            return null;
        }
    }

    /// <summary>Il nome con cui le voci di una rubrica cifrata entrano nell'archivio.</summary>
    /// <param name="path">Percorso del file importato.</param>
    /// <remarks>
    /// Come «CSV: nome del file» per i CSV: dice da dove arrivano le voci, e permette di
    /// sostituire quelle importate in precedenza dallo stesso file senza toccare le altre.
    /// </remarks>
    public static string EncryptedSourceName(string path) => $"Rubrica cifrata: {Path.GetFileName(path)}";

    /// <summary>
    /// La sorgente da cui importare il CSV contenuto in una rubrica cifrata già aperta.
    /// </summary>
    /// <param name="csv">Il CSV decifrato. Resta del chiamante, che lo azzera quando ha finito.</param>
    /// <param name="path">Percorso del file cifrato.</param>
    /// <param name="logger">Log diagnostico.</param>
    /// <param name="personalFields">
    /// Per un'importazione nella rubrica personale, l'elenco dei campi delle
    /// Impostazioni: le colonne dei campi supplementari tornano campi (D22). Senza, si
    /// rileggono le sole colonne di sempre.
    /// </param>
    /// <remarks>
    /// L'abbinamento è quello del formato, <see cref="ContactCsvExport.ReadMapping"/>:
    /// il file l'ha scritto BlindPhone, e non c'è niente da chiedere all'operatore.
    /// </remarks>
    public static CsvContactSource EncryptedSource(
        byte[] csv,
        string path,
        ILogger<CsvContactSource>? logger = null,
        IReadOnlyList<PersonalFieldDefinition>? personalFields = null)
    {
        var abbinamento = ContactCsvExport.ReadMapping;

        if (personalFields is not null)
        {
            var titoli = ContactCsvExport.HeadersOf(() => new MemoryStream(csv, writable: false));
            abbinamento = abbinamento with
            {
                PersonalFieldColumns = ContactCsvExport.PersonalFieldColumns(titoli, abbinamento, personalFields),
            };
        }

        return CsvContactSource.FromContent(csv, EncryptedSourceName(path), abbinamento, logger);
    }
}
