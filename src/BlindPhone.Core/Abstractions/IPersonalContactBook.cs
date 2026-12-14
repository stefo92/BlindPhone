using BlindPhone.Core.Domain;

namespace BlindPhone.Core.Abstractions;

/// <summary>
/// La rubrica personale: i contatti che l'operatore scrive, corregge e cancella da sé.
/// </summary>
/// <remarks>
/// <para>
/// Stanno nello stesso archivio della rubrica dell'ente, con la provenienza
/// <see cref="Contact.PersonalSource"/>: si cercano insieme, riconoscono il chiamante
/// insieme e si esportano insieme senza nessun lavoro in più (D1 di
/// docs/ANALISI-RUBRICA-PERSONALE.md).
/// </para>
/// <para>
/// <b>Un'interfaccia a parte</b> e non metodi nuovi di <see cref="IContactRepository"/>:
/// chi legge la rubrica — il riconoscimento del chiamante, le proposte del campo di
/// composizione, le prove con le rubriche finte — non ha bisogno di saper scrivere una
/// voce sola, e non deve doverlo imparare.
/// </para>
/// <para>
/// Ogni operazione tocca <b>solo</b> le voci personali: chiedere di cancellare o di
/// sovrascrivere una voce dell'ente non fa niente, anche se l'interfaccia sbagliasse
/// riga.
/// </para>
/// </remarks>
public interface IPersonalContactBook
{
    /// <summary>
    /// Scrive un contatto personale, nuovo o corretto, con tutti i suoi campi.
    /// </summary>
    /// <param name="contact">Il contatto; la provenienza si imposta qui.</param>
    /// <param name="cancellationToken">Annullamento.</param>
    /// <remarks>
    /// A differenza del riallineamento sovrascrive anche la pronuncia: qui è
    /// l'operatore che la corregge.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// Esiste già una voce con lo stesso identificativo e non è personale.
    /// </exception>
    Task SavePersonalAsync(Contact contact, CancellationToken cancellationToken);

    /// <summary>Elimina un contatto personale.</summary>
    /// <param name="id">Identificativo del contatto.</param>
    /// <param name="cancellationToken">Annullamento.</param>
    /// <returns>Se c'era un contatto personale con quell'identificativo.</returns>
    Task<bool> DeletePersonalAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Quanti contatti personali ci sono.</summary>
    /// <param name="cancellationToken">Annullamento.</param>
    Task<int> CountPersonalAsync(CancellationToken cancellationToken);

    /// <summary>Tutti i contatti personali.</summary>
    /// <param name="cancellationToken">Annullamento.</param>
    Task<IReadOnlyList<Contact>> GetPersonalAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Aggiunge alla rubrica personale contatti letti da un file, senza doppioni.
    /// </summary>
    /// <param name="contacts">I contatti del file.</param>
    /// <param name="cancellationToken">Annullamento.</param>
    /// <returns>Quanti sono entrati, e quanti c'erano già.</returns>
    /// <remarks>
    /// Un contatto con lo stesso nome e gli stessi numeri di uno personale già presente
    /// non si aggiunge: ripristinare due volte lo stesso salvataggio non raddoppia la
    /// rubrica. Quelli che entrano ricevono un identificativo nuovo, così non possono
    /// prendere il posto di una voce dell'ente con lo stesso.
    /// </remarks>
    Task<PersonalImportResult> AddPersonalAsync(IEnumerable<Contact> contacts, CancellationToken cancellationToken);

    /// <summary>
    /// Svuota la rubrica tranne i contatti personali.
    /// </summary>
    /// <param name="cancellationToken">Annullamento.</param>
    /// <returns>Quanti contatti sono stati eliminati.</returns>
    /// <remarks>
    /// È il pulsante <i>Svuota la rubrica</i> delle impostazioni (D12): la rubrica dell'ente
    /// torna con il riallineamento, quella personale non la ricarica nessuno.
    /// </remarks>
    Task<int> ClearAllButPersonalAsync(CancellationToken cancellationToken);
}

/// <summary>L'esito di un'aggiunta di contatti alla rubrica personale.</summary>
/// <param name="Added">Quanti sono entrati.</param>
/// <param name="AlreadyPresent">Quanti c'erano già, e sono stati lasciati fuori.</param>
public sealed record PersonalImportResult(int Added, int AlreadyPresent);
