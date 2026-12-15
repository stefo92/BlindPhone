using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using BlindPhone.Core.Speech;
using BlindPhone.Infrastructure;
using Microsoft.Extensions.Logging;

namespace BlindPhone.App;

/// <summary>Riga della tabella dei risultati di ricerca in rubrica.</summary>
/// <param name="Name">Nominativo.</param>
/// <param name="Number">Numero predefinito.</param>
/// <param name="SecondNumber">
/// Gli altri recapiti, separati da virgola: il «secondo numero» abbinato
/// all'importazione, per esempio il numero per esteso di un numero breve.
/// </param>
/// <param name="Description">Descrizione della voce: che cosa e' e chi risponde.</param>
/// <param name="Department">Reparto o unita' operativa.</param>
/// <param name="Location">Collocazione fisica in forma breve.</param>
/// <param name="RelatedTo">Interno di riferimento a cui la voce fa capo.</param>
/// <param name="Presence">Stato di presenza dell'interno.</param>
/// <param name="Contact">Contatto completo, per le azioni.</param>
public sealed record ContactRow(
    string Name,
    string Number,
    string SecondNumber,
    string Description,
    string Department,
    string Location,
    string RelatedTo,
    string Presence,
    Contact Contact)
{
    /// <summary>
    /// Numero nella forma che lo screen reader legge cifra per cifra.
    /// </summary>
    /// <remarks>
    /// È il nome accessibile della cella del numero. Il contenuto letterale
    /// "4021" verrebbe pronunciato "quattromilaventuno", che è inutilizzabile per
    /// trascriverlo o ricomporlo; le cifre separate da spazi vengono lette una per
    /// una e sulla riga braille restano quattro caratteri.
    /// </remarks>
    public string SpokenNumber => SpeechFormatter.SpacedDigits(Number);

    /// <summary>Gli altri recapiti, cifra per cifra, separati da virgola.</summary>
    /// <remarks>
    /// Ogni numero si spazia da solo: spaziare la stringa intera fonderebbe
    /// «2876, 2877» in un'unica sequenza di otto cifre, che nessuno saprebbe
    /// ricomporre.
    /// </remarks>
    public string SpokenSecondNumber
        => string.Join(", ", Contact.OtherNumbers.Select(SpeechFormatter.SpacedDigits));

    /// <summary>Interno di riferimento, cifra per cifra.</summary>
    /// <remarks>
    /// Ha un nome suo e non quello del numero: la cella «Relativo» usava lo stesso
    /// stile della cella «Numero», e lo screen reader vi leggeva il numero
    /// predefinito della voce al posto dell'interno di riferimento.
    /// </remarks>
    public string SpokenRelatedTo => SpeechFormatter.SpacedDigits(RelatedTo);

    /// <summary>
    /// Da quale rubrica viene la voce: «personale» o «ente» (D8 di
    /// docs/ANALISI-RUBRICA-PERSONALE.md).
    /// </summary>
    /// <remarks>
    /// E' l'ultima colonna: chi scorre i campi con le frecce la incontra solo se ci va.
    /// Dice se la voce si puo' modificare, che e' l'unica differenza che conta qui.
    /// </remarks>
    public string Book => Contact.IsPersonal ? "personale" : "ente";

    /// <summary>Rappresentazione testuale breve della riga.</summary>
    /// <remarks>
    /// Non è un dettaglio estetico. Quando lo screen reader non trova un nome
    /// accessibile sulla riga ricade su questa stringa, e la resa predefinita di un
    /// <c>record</c> è l'elenco di tutte le proprietà — compreso il contatto
    /// annidato per intero. Sarebbe una lettura di decine di secondi al posto di un
    /// nome.
    /// </remarks>
    public override string ToString() => Name;
}

/// <summary>
/// Rubrica: ricerca e azioni sui contatti.
/// </summary>
/// <remarks>
/// <para>
/// Il modello di interazione è quello che un operatore non vedente usa davvero:
/// si apre, si digita, si scende con la freccia, si preme Invio. Non c'è un
/// pulsante "cerca", perché aggiungerebbe un passaggio a un'operazione che si
/// ripete centinaia di volte al giorno.
/// </para>
/// <para>
/// <b>Il ritardo di ricerca è una scelta di accessibilità.</b> Cercare a ogni
/// tasto premuto produrrebbe un annuncio del conteggio per ogni lettera, che si
/// sovrapporrebbe all'eco delle lettere stesse rendendo illeggibile ciò che si sta
/// digitando. Trecento millisecondi di pausa sono abbastanza per distinguere la
/// fine di una parola dalla battitura in corso.
/// </para>
/// </remarks>
public partial class ContactsWindow : Window
{
    /// <summary>Numero massimo di risultati mostrati.</summary>
    /// <remarks>
    /// Oltre questa soglia l'elenco smette di essere navigabile a orecchio: si
    /// annuncia il totale e si invita a restringere la ricerca, che è più veloce
    /// che scorrere duecento voci.
    /// </remarks>
    private const int MaxResults = 50;

    private readonly IContactRepository _contacts;
    private readonly CallSessionManager _calls;
    private readonly TransferOrchestrator _transfer;
    private readonly IAnnouncer _announcer;
    private readonly HotkeyProfile _hotkeys;
    private readonly PresenceMonitorService _presence;
    private readonly FinestreDeiMessaggi _chats;
    private readonly ILogger<ContactsWindow> _log;
    private readonly IPersonalContactBook _book;
    private readonly Func<PersonalContactWindow> _nuovaFinestraDelContatto;
    private readonly SettingsService _settings;

    private readonly ObservableCollection<ContactRow> _results = [];
    private readonly DispatcherTimer _searchTimer;

    private CancellationTokenSource? _searchCancellation;

    /// <summary>Crea il pannello rubrica.</summary>
    /// <param name="contacts">Archivio dei contatti.</param>
    /// <param name="calls">Gestore delle chiamate.</param>
    /// <param name="transfer">Orchestratore del trasferimento.</param>
    /// <param name="announcer">Pipeline di annuncio.</param>
    /// <param name="hotkeys">Profilo di scorciatoie attivo, per la guida in linea.</param>
    /// <param name="presence">Stato degli interni: libero, occupato, fuori servizio.</param>
    /// <param name="chats">Finestre dei messaggi, per scrivere al contatto selezionato.</param>
    /// <param name="logger">Log diagnostico.</param>
    /// <param name="book">Rubrica personale, per contare, modificare ed eliminare le sue voci.</param>
    /// <param name="nuovaFinestraDelContatto">Crea la finestra di un contatto personale.</param>
    /// <param name="settings">Impostazioni, per l'ordine dei campi supplementari.</param>
    public ContactsWindow(
        IContactRepository contacts,
        CallSessionManager calls,
        TransferOrchestrator transfer,
        IAnnouncer announcer,
        HotkeyProfile hotkeys,
        PresenceMonitorService presence,
        FinestreDeiMessaggi chats,
        ILogger<ContactsWindow> logger,
        IPersonalContactBook book,
        Func<PersonalContactWindow> nuovaFinestraDelContatto,
        SettingsService settings)
    {
        _settings = settings;
        _chats = chats;
        _contacts = contacts;
        _calls = calls;
        _transfer = transfer;
        _announcer = announcer;
        _hotkeys = hotkeys;
        _presence = presence;
        _log = logger;
        _book = book;
        _nuovaFinestraDelContatto = nuovaFinestraDelContatto;

        // Lo stato di un interno cambia mentre l'operatore sta guardando l'elenco:
        // un elenco che mostra lo stato di dieci minuti prima e' peggio di uno che
        // non lo mostra affatto.
        _presence.PresenceChanged += OnPresenceChanged;
        Closed += (_, _) =>
        {
            _presence.PresenceChanged -= OnPresenceChanged;

            // I risultati della ricerca non li guarda piu' nessuno: le loro
            // sottoscrizioni si lasciano andare, quelle dei colleghi restano.
            _ = _presence.WatchAsync(PresenceWatcher.Contacts, [], CancellationToken.None);
        };

        InitializeComponent();

        ResultsGrid.ItemsSource = _results;
        ResultsGrid.SelectionChanged += OnSelectionChanged;

        // Lo stesso menu degli elenchi di interni della finestra principale: chiama, o
        // scrivi. «Chiama» fa quello che fa Invio in questa tabella.
        MenuDellInterno.Collega(
            ResultsGrid,
            () => SelectedContact() is { } c && MessageNumber(c) is { } numero
                ? new Interno(numero, c.NameOrDescription)
                : null,
            _ => CallSelectedAsync(),
            interno => _chats.Show(interno.Number, interno.Name),
            "Invio",
            () => "Alt+M",
            // Nella rubrica non tutte le voci sono interni. Le voci della rubrica
            // personale ci sono solo sulle sue righe, dopo le due di sempre (§4.4.1).
            "Azioni sul contatto",
            VociDellaRubricaPersonale);

        _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _searchTimer.Tick += async (_, _) =>
        {
            _searchTimer.Stop();
            await RunSearchAsync().ConfigureAwait(true);
        };

        Loaded += OnLoaded;
    }

    /// <summary>
    /// Imposta il testo di ricerca iniziale, prima che la finestra si apra.
    /// </summary>
    /// <param name="query">Testo da cercare.</param>
    /// <remarks>
    /// Serve a non far perdere all'operatore quello che aveva già digitato nel
    /// campo di composizione prima di premere il tasto della rubrica.
    /// </remarks>
    public void SetInitialQuery(string query) => SearchBox.Text = query;

    /// <summary>
    /// Apre la guida in linea sull'argomento della rubrica.
    /// </summary>
    /// <remarks>
    /// La rubrica ha un modello di navigazione tutto suo — la tabella che si legge
    /// cella per cella — ed è il punto in cui F1 viene premuto più spesso da chi sta
    /// imparando.
    /// </remarks>
    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Prima di ogni altro tasto: mentre squilla, il tasto di Rispondi risponde
        // anche da qui, anche se l'operatore l'ha messo su Control E o su Canc (D14).
        if (RispostaDaUnAltraFinestra.Prova(e, _hotkeys, _calls)) return;

        // Control N da qualunque punto della finestra, campo di ricerca compreso: e' la'
        // che si scopre che un numero non c'e', ed e' da li' che lo si aggiunge.
        if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            NewContact();
            return;
        }

        if (e.Key != Key.F1) return;

        e.Handled = true;

        try
        {
            // La guida e' una sola in tutto il programma e non e' modale: se e' gia'
            // aperta si porta avanti sull'argomento di questa finestra. Non ha
            // proprietaria, cosi' chiudendo questa la guida resta dov'e' invece di
            // sparire con lei: questa finestra serve solo a deciderne la posizione.
            FinestreNonModali.MostraOAttiva(
                () => new HelpWindow(
                    HelpBook.Build(_hotkeys, DateTimeOffset.Now), _announcer, HelpBook.ContactsTopicId),
                this,
                finestra => finestra.ShowTopic(HelpBook.ContactsTopicId));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura della guida non riuscita");
            _announcer.Announce(Announcement.CommandResponse("Impossibile aprire la guida", DateTimeOffset.Now));
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        SearchBox.Focus();
        SearchBox.SelectAll();

        var total = await SafeCountAsync().ConfigureAwait(true);
        var personali = total == 0 ? 0 : await SafeCountPersonalAsync().ConfigureAwait(true);

        // L'annuncio di apertura dice due cose: quanti contatti ci sono, e cosa
        // fare adesso. Senza la seconda, l'operatore che apre la rubrica per la
        // prima volta non sa se deve digitare o navigare.
        _announcer.Announce(Announcement.CommandResponse(
            PersonalContacts.ContactsOpening(total, personali),
            DateTimeOffset.Now));

        // Una colonna Stato sempre vuota sembra un guasto. Detto una volta
        // all'apertura, e' invece un limite noto: la presenza degli interni arriva
        // dall'API del centralino, e senza quel collegamento non esiste.
        if (total > 0 && !_presence.IsAvailable)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Lo stato degli interni non e' disponibile: richiede il collegamento all'API del centralino. "
                + "La colonna Stato restera' vuota",
                DateTimeOffset.Now));
        }

        // Se c'e' un trasferimento in corso lo si ricorda: la rubrica aperta in
        // quel contesto serve a scegliere la destinazione, non a chiamare.
        if (_transfer.Phase == TransferPhase.EnteringDestination)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Trasferimento in corso: F9 su un contatto lo usa come destinazione",
                DateTimeOffset.Now));
        }
    }

    // -----------------------------------------------------------------------
    // Ricerca
    // -----------------------------------------------------------------------

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        // Ogni battitura riavvia il conto alla rovescia: la ricerca parte quando
        // l'operatore smette di digitare, non mentre digita.
        _searchTimer.Stop();
        _searchTimer.Start();
    }

    private async Task RunSearchAsync(bool annuncia = true)
    {
        var query = SearchBox.Text.Trim();

        if (query.Length < 2)
        {
            _results.Clear();
            LiveRegion.Update(ResultCountText, query.Length == 0
                ? string.Empty
                : "Digita almeno due caratteri");
            return;
        }

        // Una ricerca precedente ancora in corso viene annullata: su un archivio
        // grande, i risultati di una query obsoleta arriverebbero dopo quelli
        // buoni e sovrascriverebbero l'elenco con qualcosa che l'operatore non ha
        // piu' chiesto.
        if (_searchCancellation is not null) await _searchCancellation.CancelAsync().ConfigureAwait(true);

        _searchCancellation?.Dispose();
        _searchCancellation = new CancellationTokenSource();
        var token = _searchCancellation.Token;

        try
        {
            var found = await _contacts.SearchAsync(query, MaxResults + 1, token).ConfigureAwait(true);
            if (token.IsCancellationRequested) return;

            _results.Clear();

            foreach (var contact in found.Take(MaxResults))
            {
                _results.Add(ToRow(contact));
            }

            AnnounceResultCount(found.Count, query, annuncia);

            // Si dichiara quali interni interessano adesso: senza API del centralino
            // lo stato arriva per sottoscrizione SIP, e ogni interno guardato ne costa
            // una. Quelli della ricerca precedente vengono lasciati andare.
            _ = _presence.WatchAsync(
                PresenceWatcher.Contacts,
                [.. _results.Select(r => r.Contact.ExtensionNumber ?? r.Contact.PrimaryNumber ?? string.Empty)],
                CancellationToken.None);

            // Si seleziona senza spostare il focus: l'operatore sta ancora
            // digitando, e portargli via il cursore dal campo di ricerca gli
            // farebbe finire le lettere successive dentro la tabella.
            if (_results.Count > 0) ResultsGrid.SelectedIndex = 0;
            else DetailText.Text = "Nessun contatto trovato.";
        }
        catch (OperationCanceledException)
        {
            // Ricerca superata da una piu' recente: nulla da fare.
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Ricerca in rubrica non riuscita");
            LiveRegion.Update(ResultCountText, "Ricerca non riuscita");
            _announcer.Announce(Announcement.CommandResponse("Ricerca non riuscita", DateTimeOffset.Now));
        }
    }

    /// <summary>
    /// Annuncia quanti risultati sono stati trovati.
    /// </summary>
    /// <remarks>
    /// Il conteggio è l'informazione che permette di decidere se scendere
    /// nell'elenco o restringere la ricerca, ed è invisibile a chi non vede finché
    /// non lo si dice. Quando c'è un solo risultato lo si nomina direttamente: è il
    /// caso più frequente e risparmia all'operatore un passaggio.
    /// </remarks>
    private void AnnounceResultCount(int found, string query, bool annuncia)
    {
        string message;

        if (found == 0)
        {
            message = $"Nessun risultato per {query}";
        }
        else if (found == 1)
        {
            message = $"Un risultato: {_results[0].Contact.FullSpeechDescription}";
        }
        else if (found > MaxResults)
        {
            message = $"Piu' di {MaxResults} risultati, restringi la ricerca";
        }
        else
        {
            message = $"{found} risultati";
        }

        // Doppio canale, con scopi diversi: la regione dinamica lascia il testo a
        // schermo perche' l'operatore possa rileggerlo col cursore virtuale,
        // l'annuncio lo pronuncia subito anche se il focus e' altrove.
        //
        // Dopo un salvataggio o un'eliminazione la ricerca si ripete in silenzio: il
        // testo cambia a schermo, ma a voce resta l'esito di quello che si e' appena
        // fatto, che il conteggio dei risultati coprirebbe.
        if (!annuncia)
        {
            ResultCountText.Text = message;
            return;
        }

        LiveRegion.Update(ResultCountText, message);
        _announcer.Announce(Announcement.CommandResponse(message, DateTimeOffset.Now));
    }

    /// <summary>
    /// Aggiorna la riga dell'interno che ha cambiato stato.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Si ricostruisce la sola riga interessata, e solo se è fra i risultati che
    /// l'operatore ha davanti. Ricostruire l'elenco intero farebbe perdere il posto
    /// del cursore: chi sta percorrendo venti contatti si ritroverebbe riportato in
    /// cima ogni volta che un interno qualunque squilla.
    /// </para>
    /// <para>
    /// Il cambiamento non viene annunciato. L'operatore sta cercando un contatto, non
    /// sorvegliando il centralino: una voce che interrompe per dire che un interno
    /// estraneo si è liberato coprirebbe proprio la lettura in corso. Lo stato nuovo
    /// si sente arrivando sulla cella, che è il momento in cui serve.
    /// </para>
    /// </remarks>
    private void OnPresenceChanged(object? sender, PresenceChangedEventArgs e)
        => Dispatcher.Invoke(() =>
        {
            for (var i = 0; i < _results.Count; i++)
            {
                var contact = _results[i].Contact;
                var numero = contact.ExtensionNumber ?? contact.PrimaryNumber;

                if (!SameExtension(numero, e.Extension)) continue;

                var selezionata = ResultsGrid.SelectedIndex == i;
                _results[i] = ToRow(contact);

                if (selezionata) ResultsGrid.SelectedIndex = i;
                return;
            }
        });

    /// <summary>Confronta due numeri guardando le sole cifre.</summary>
    private static bool SameExtension(string? left, string? right)
    {
        var a = PhoneDigits.Only(left);
        return a.Length > 0 && a == PhoneDigits.Only(right);
    }

    private ContactRow ToRow(Contact contact) => new(
        contact.EffectiveDisplayName,
        contact.PrimaryNumber ?? string.Empty,
        string.Join(", ", contact.OtherNumbers),
        contact.Category ?? string.Empty,
        contact.Department ?? string.Empty,
        contact.LocationSpeech ?? string.Empty,
        contact.RelatedTo ?? string.Empty,
        DescribePresence(contact),
        contact);

    /// <summary>
    /// Rende lo stato di presenza in forma testuale.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Lo stato viene dal servizio che ascolta il centralino, non dal campo salvato
    /// nell'archivio. Il campo salvato è vecchio per definizione: al primo avvio del
    /// mattino direbbe "libero" perché così era la sera prima, e l'operatore
    /// trasferirebbe una chiamata a un telefono spento fidandosi di un dato scritto.
    /// </para>
    /// <para>
    /// Testo e non colore: nessuna informazione va veicolata dal solo colore, e uno
    /// stato mostrato con un pallino verde sarebbe muto per lo screen reader e
    /// invisibile in contrasto elevato.
    /// </para>
    /// </remarks>
    private string DescribePresence(Contact contact)
    {
        var numero = contact.ExtensionNumber ?? contact.PrimaryNumber;
        return PresenceMonitorService.Describe(_presence.Get(numero));
    }

    // -----------------------------------------------------------------------
    // Navigazione
    // -----------------------------------------------------------------------

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        // Freccia giu' dal campo di ricerca scende nei risultati senza toccare il
        // mouse: e' il gesto centrale di tutta la finestra.
        if (e.Key == Key.Down && _results.Count > 0)
        {
            e.Handled = true;
            FocusResult(ResultsGrid.SelectedIndex < 0 ? 0 : ResultsGrid.SelectedIndex);
            return;
        }

        if (e.Key == Key.Enter && _results.Count > 0)
        {
            // Invio dal campo di ricerca chiama il primo risultato: con una ricerca
            // che ha prodotto una sola voce, e' cio' che l'operatore si aspetta.
            ResultsGrid.SelectedIndex = 0;
            e.Handled = true;
            _ = CallSelectedAsync();
        }
    }

    /// <summary>
    /// Comandi della tabella dei risultati.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Si intercetta la fase di anteprima, non quella di risalita, perché la
    /// <see cref="DataGrid"/> tratta questi tasti prima di qualunque gestore
    /// registrato sull'evento normale: Invio sposta il cursore alla riga
    /// successiva, e la freccia su viene consumata anche quando non c'è nulla sopra.
    /// In anteprima i tasti arrivano qui per primi, e ciò che non serve prosegue.
    /// </para>
    /// <para>
    /// Le frecce orizzontali non compaiono: sono il movimento fra le celle, cioè la
    /// lettura campo per campo, e vanno lasciate alla tabella.
    /// </para>
    /// </remarks>
    private void OnResultsPreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter when Keyboard.Modifiers == ModifierKeys.Control:
                e.Handled = true;
                AnnounceAllNumbers();
                break;

            case Key.Enter:
                e.Handled = true;
                _ = CallSelectedAsync();
                break;

            // I due tasti della rubrica personale sono fissi della finestra, come
            // Invio, F9 e Control D. Non F2 per modificare: in BlindPhone F2 risponde
            // (docs/ANALISI-RUBRICA-PERSONALE.md, §4.4).
            case Key.E when Keyboard.Modifiers == ModifierKeys.Control:
                e.Handled = true;
                EditSelected();
                break;

            case Key.Delete when Keyboard.Modifiers == ModifierKeys.None:
                e.Handled = true;
                _ = DeleteSelectedAsync();
                break;

            case Key.F9:
                e.Handled = true;
                _ = UseAsTransferDestinationAsync();
                break;

            case Key.D when Keyboard.Modifiers == ModifierKeys.Control:
                e.Handled = true;
                AnnounceFullDetails();
                break;

            case Key.Up when GridNavigation.CurrentRowIndex(ResultsGrid) == 0:
                // Dalla prima riga si torna al campo di ricerca: chiudere il ciclo
                // evita di dover cercare il Tab all'indietro.
                e.Handled = true;
                SearchBox.Focus();
                SearchBox.SelectAll();
                break;
        }
    }

    /// <summary>
    /// Seleziona una riga della tabella e le porta il focus della tastiera.
    /// </summary>
    /// <param name="index">Indice della riga.</param>
    private void FocusResult(int index) => GridNavigation.FocusCell(ResultsGrid, index);

    private void OnResultsDoubleClick(object sender, MouseButtonEventArgs e) => _ = CallSelectedAsync();

    /// <summary>
    /// Aggiorna la scheda del contatto selezionato.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Il testo si scrive senza notificare nulla, e la scheda non è più una regione
    /// dinamica. Notificarla farebbe pronunciare la descrizione completa del
    /// contatto a ogni pressione della freccia, subito dopo il contenuto della
    /// cella: sarebbe la lettura lunga che la navigazione per celle serve appunto a
    /// evitare.
    /// </para>
    /// <para>
    /// Resta a schermo perché l'operatore possa rileggerla col cursore virtuale
    /// senza perdere la posizione nella tabella, e Control D la pronuncia quando
    /// serve davvero.
    /// </para>
    /// </remarks>
    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        var contact = SelectedContact();
        DetailText.Text = contact?.FullSpeechDescription ?? string.Empty;

        // Modifica ed Elimina sono per chi usa il mouse, e agiscono solo sulle voci
        // personali: spenti sulle altre, non promettono quello che non fanno.
        var personale = contact?.IsPersonal == true;
        EditButton.IsEnabled = personale;
        DeleteButton.IsEnabled = personale;
    }

    // -----------------------------------------------------------------------
    // Azioni
    // -----------------------------------------------------------------------

    private Contact? SelectedContact() => (ResultsGrid.SelectedItem as ContactRow)?.Contact;

    private async void OnCallClick(object sender, RoutedEventArgs e) => await CallSelectedAsync().ConfigureAwait(true);

    private async void OnTransferClick(object sender, RoutedEventArgs e)
        => await UseAsTransferDestinationAsync().ConfigureAwait(true);

    private Task CallSelectedAsync() => CallAsync(SelectedContact()?.PrimaryNumber);

    /// <summary>Chiama un numero del contatto selezionato: il predefinito, o un campo numero dal menu.</summary>
    private async Task CallAsync(string? numero)
    {
        if (numero is not { Length: > 0 } number)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Il contatto selezionato non ha un numero", DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        // Se un trasferimento e' in corso, chiamare creerebbe una terza linea e
        // confonderebbe lo stato: si usa il contatto come destinazione, che e'
        // quello che serve in quel momento.
        if (_transfer.Phase == TransferPhase.EnteringDestination)
        {
            await UseAsTransferDestinationAsync(number).ConfigureAwait(true);
            return;
        }

        // CON QUALCUNO IN LINEA INVIO NON FA NIENTE.
        //
        // Il controllo qui sopra copriva il trasferimento gia' avviato. Restava
        // scoperto il caso piu' comune: il chiamante in linea e nessun trasferimento
        // iniziato. Li' Invio componeva, e siccome comporre non mette in attesa
        // nessuno partiva una seconda chiamata in parallelo mentre il chiamante
        // restava in conversazione; per giunta questa finestra si chiudeva, quindi
        // l'operatore perdeva anche il contatto che stava guardando.
        //
        // Su questo elenco il tasto del trasferimento c'e' gia' ed e' F9: Invio non
        // serve a niente mentre si sta parlando con qualcuno, e non deve fare danni.
        // Fuori da una conversazione resta quello di sempre e chiama il contatto.
        //
        // La regola sta in CallSessionManager.IsTalking.
        if (_calls.IsTalking)
        {
            _log.LogDebug(
                "Chiamata dalla rubrica ignorata: c'e' una conversazione in corso. "
                + "Per passare il chiamante si usa F9");

            return;
        }

        try
        {
            await _calls.DialAsync(number).ConfigureAwait(true);
            Close();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Chiamata dalla rubrica non riuscita");
            _announcer.Announce(Announcement.CommandResponse("Chiamata non riuscita", DateTimeOffset.Now));
        }
    }

    private void OnMessageClick(object sender, RoutedEventArgs e) => MessageSelected();

    /// <summary>
    /// Apre la conversazione a messaggi con il contatto selezionato.
    /// </summary>
    /// <remarks>
    /// La rubrica resta aperta, al contrario di quando si chiama: chi scrive a un collega
    /// spesso cerca subito dopo il prossimo, e la ricerca fatta non va persa.
    /// </remarks>
    private void MessageSelected()
    {
        var contact = SelectedContact();

        if (contact is null || MessageNumber(contact) is not { } numero)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Il contatto selezionato non ha un numero", DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        _chats.Show(numero, contact.NameOrDescription);
    }

    /// <summary>
    /// Il numero a cui scrivere: l'interno se c'è, altrimenti il numero principale.
    /// </summary>
    /// <remarks>
    /// I messaggi viaggiano fra telefoni dello stesso centralino, quindi l'interno viene
    /// prima: il numero principale di un collega è spesso la linea diretta dall'esterno,
    /// che il centralino non sa a quale telefono consegnare.
    /// </remarks>
    private static string? MessageNumber(Contact contact)
        => contact.ExtensionNumber is { Length: > 0 } interno
            ? interno
            : contact.PrimaryNumber is { Length: > 0 } numero ? numero : null;

    private async Task UseAsTransferDestinationAsync(string? numero = null)
    {
        var contact = SelectedContact();

        if (contact is null || (numero ?? contact.PrimaryNumber) is not { Length: > 0 } number)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Il contatto selezionato non ha un numero", DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        if (_transfer.Phase != TransferPhase.EnteringDestination)
        {
            _announcer.Announce(Announcement.CommandResponse(
                "Nessun trasferimento in corso", DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        await _transfer.SetDestinationAsync(number).ConfigureAwait(true);

        _announcer.Announce(Announcement.CommandResponse(
            $"Destinazione: {contact.SpeechName}, {SpeechFormatter.Digits(number)}. F9 per procedere",
            DateTimeOffset.Now));

        // Si chiude per riportare il focus alla finestra principale, dove il tasto
        // di trasferimento continua la procedura.
        Close();
    }

    /// <summary>
    /// Legge tutti i recapiti del contatto selezionato.
    /// </summary>
    /// <remarks>
    /// L'elenco compare come annuncio invece che come finestra di scelta: aprire
    /// un'altra finestra per due numeri costringerebbe a navigarla e chiuderla,
    /// mentre nella pratica l'operatore ascolta e ricompone.
    /// </remarks>
    private void AnnounceAllNumbers()
    {
        var contact = SelectedContact();
        if (contact is null) return;

        if (contact.Numbers.Count == 0)
        {
            _announcer.Announce(Announcement.CommandResponse("Nessun recapito", DateTimeOffset.Now));
            return;
        }

        // Un campo numero della rubrica personale si presenta con il suo nome.
        var lines = contact.Numbers.Select(n =>
            $"{(string.IsNullOrWhiteSpace(n.Label) ? DescribeNumberKind(n.Kind) : n.Label)}: {SpeechFormatter.Digits(n.Number)}");

        _announcer.Announce(Announcement.CommandResponse(
            $"{contact.SpeechName}. {string.Join(". ", lines)}", DateTimeOffset.Now));
    }

    private static string DescribeNumberKind(PhoneNumberKind kind) => kind switch
    {
        PhoneNumberKind.Extension => "interno",
        PhoneNumberKind.Work => "ufficio",
        PhoneNumberKind.Mobile => "cellulare",
        PhoneNumberKind.Home => "casa",
        PhoneNumberKind.Fax => "fax",
        _ => "altro",
    };

    private void AnnounceFullDetails()
    {
        var contact = SelectedContact();
        if (contact is null) return;

        var parts = new List<string> { contact.FullSpeechDescription };

        if (contact.PrimaryNumber is { Length: > 0 } number)
            parts.Add($"numero {SpeechFormatter.Digits(number)}");

        // La scheda completa diceva il solo numero predefinito: il secondo numero
        // abbinato all'importazione si sentiva solo con Control Invio.
        if (contact.OtherNumbers.Count > 0)
            parts.Add($"secondo numero {string.Join(", ", contact.OtherNumbers.Select(n => SpeechFormatter.Digits(n)))}");

        // I campi supplementari dopo quelli di sempre, ognuno con il suo nome (D21).
        foreach (var campo in CampiSupplementari(contact))
        {
            parts.Add(campo.Kind == PersonalFieldKind.Number
                ? $"{campo.Name} {SpeechFormatter.Digits(campo.Value)}"
                : $"{campo.Name}: {campo.Value}");
        }

        if (DescribePresence(contact) is { Length: > 0 } stato) parts.Add(stato);

        if (contact.DoNotTransfer) parts.Add("non riceve trasferimenti diretti");
        if (contact.IsPersonal) parts.Add("rubrica personale");
        if (contact.IsVip) parts.Add("contatto VIP");

        _announcer.Announce(Announcement.CommandResponse(string.Join(". ", parts), DateTimeOffset.Now));
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    // -----------------------------------------------------------------------
    // Rubrica personale
    // -----------------------------------------------------------------------

    private void OnNewContactClick(object sender, RoutedEventArgs e) => NewContact();

    private void OnEditClick(object sender, RoutedEventArgs e) => EditSelected();

    private async void OnDeleteClick(object sender, RoutedEventArgs e) => await DeleteSelectedAsync().ConfigureAwait(true);

    /// <summary>
    /// Le voci del menu contestuale per la riga selezionata, se è della rubrica personale.
    /// </summary>
    /// <remarks>
    /// Sulle righe dell'ente non ci sono, nemmeno spente: il menu resta quello che
    /// l'operatore conosce dagli altri elenchi (§4.4.1). Le voci nominano il contatto,
    /// tranne Aggiungi che ne crea uno nuovo: sentire il nome è il modo, per chi non
    /// vede, di accorgersi che la selezione era rimasta su un'altra riga.
    /// </remarks>
    private IReadOnlyList<VoceDelMenu> VociDellaRubricaPersonale()
    {
        if (SelectedContact() is not { IsPersonal: true } contatto) return [];

        var nome = MenuDellInterno.Letterale(contatto.EffectiveDisplayName);

        return
        [
            new("_Aggiungi un contatto alla rubrica personale", "Ctrl+N", () =>
            {
                NewContact();
                return Task.CompletedTask;
            }),
            new($"M_odifica {nome}", "Ctrl+E", () =>
            {
                EditSelected();
                return Task.CompletedTask;
            }),
            new($"_Elimina {nome} dalla rubrica personale", "Canc", DeleteSelectedAsync),

            // Un campo di testo si copia e si rilegge, un campo numero si chiama (D24).
            // Senza tasto di accesso: i nomi li sceglie l'operatore.
            .. CampiSupplementari(contatto).Select(campo => campo.Kind == PersonalFieldKind.Number
                ? new VoceDelMenu($"Chiama {nome}, {MenuDellInterno.Letterale(campo.Name)}", null, () => CallAsync(campo.Value))
                : new VoceDelMenu($"Copia {MenuDellInterno.Letterale(campo.Name)}", null, () =>
                {
                    CopiaCampo(campo);
                    return Task.CompletedTask;
                })),
        ];
    }

    /// <summary>I campi supplementari compilati di un contatto, nell'ordine della sua finestra.</summary>
    private IReadOnlyList<PersonalFieldValue> CampiSupplementari(Contact contatto)
        =>
        [
            .. PersonalFields.FieldsOf(contatto, _settings.Current.Contacts.EffectivePersonalFields())
                .Where(c => !string.IsNullOrWhiteSpace(c.Value)),
        ];

    private void CopiaCampo(PersonalFieldValue campo)
    {
        try
        {
            Clipboard.SetText(campo.Value);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Copia di un campo negli appunti non riuscita");
            _announcer.Announce(Announcement.CommandResponse(
                "Copia non riuscita: gli appunti sono occupati da un altro programma. Riprova fra un istante",
                DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        _announcer.Announce(Announcement.CommandResponse($"Copiato {campo.Name}: {campo.Value}", DateTimeOffset.Now));
    }

    /// <summary>
    /// Apre la finestra <i>Nuovo contatto</i>, con il testo della ricerca se è un numero.
    /// </summary>
    /// <remarks>
    /// Si cerca un numero, non c'è, e lo si aggiunge: il numero cercato è già scritto.
    /// Un nome cercato invece non si porta, perché la ricerca è spesso un pezzo di nome.
    /// </remarks>
    private void NewContact()
    {
        var cercato = SearchBox.Text.Trim();
        var numero = PersonalContacts.IsValidNumber(cercato) ? cercato : null;

        ApriLaFinestraDelContatto(null, numero);
    }

    private void EditSelected()
    {
        if (SelectedContact() is not { } contatto)
        {
            _announcer.Announce(Announcement.CommandResponse("Nessun contatto selezionato", DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        if (!contatto.IsPersonal)
        {
            AnnunciaVoceDellEnte();
            return;
        }

        ApriLaFinestraDelContatto(contatto, null);
    }

    private void ApriLaFinestraDelContatto(Contact? esistente, string? numero)
    {
        try
        {
            PersonalContactWindow.Apri(
                _nuovaFinestraDelContatto,
                esistente,
                numero,
                this,
                salvato => _ = MostraIlContattoAsync(salvato));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Apertura della finestra del contatto personale non riuscita");
            _announcer.Announce(Announcement.CommandResponse(
                "Impossibile aprire la finestra del contatto", DateTimeOffset.Now));
        }
    }

    /// <summary>
    /// Una voce dell'ente non si modifica né si cancella da qui, e lo si dice con la strada giusta.
    /// </summary>
    /// <remarks>
    /// Le voci dell'ente le riscrive il prossimo riallineamento: una correzione a mano
    /// sparirebbe senza preavviso, e una cancellazione tornerebbe indietro.
    /// </remarks>
    private void AnnunciaVoceDellEnte()
    {
        _announcer.Announce(Announcement.CommandResponse(
            "Questo contatto arriva dalla rubrica dell'ente e non si modifica qui. "
            + "Control N ne crea uno personale",
            DateTimeOffset.Now));
        _announcer.PlayEarcon(EarconKind.CommandRejected);
    }

    /// <summary>
    /// Elimina il contatto personale selezionato, dopo la conferma.
    /// </summary>
    /// <remarks>
    /// La conferma ha No come risposta predefinita: Canc è un tasto che si preme per
    /// sbaglio, anche nella tabella. Dopo, la ricerca si ripete e il cursore resta
    /// sulla riga dov'era, o sull'ultima se era l'ultima.
    /// </remarks>
    private async Task DeleteSelectedAsync()
    {
        if (SelectedContact() is not { } contatto)
        {
            _announcer.Announce(Announcement.CommandResponse("Nessun contatto selezionato", DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        if (!contatto.IsPersonal)
        {
            AnnunciaVoceDellEnte();
            return;
        }

        var riga = Math.Max(0, ResultsGrid.SelectedIndex);

        var risposta = MessageBox.Show(
            this,
            $"Eliminare {contatto.EffectiveDisplayName} dalla rubrica personale?",
            "Elimina contatto",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);

        if (risposta != MessageBoxResult.Yes)
        {
            _announcer.Announce(Announcement.CommandResponse("Eliminazione annullata", DateTimeOffset.Now));
            FocusResult(riga);
            return;
        }

        try
        {
            var eliminato = await _book.DeletePersonalAsync(contatto.Id, CancellationToken.None).ConfigureAwait(true);

            _announcer.Announce(Announcement.CommandResponse(
                eliminato
                    ? $"Contatto eliminato dalla rubrica personale: {contatto.SpeechName}"
                    : "Il contatto non c'era piu': forse era gia' stato eliminato",
                DateTimeOffset.Now));
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Eliminazione del contatto personale non riuscita");
            _announcer.Announce(Announcement.CommandResponse("Eliminazione non riuscita", DateTimeOffset.Now));
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }

        _searchTimer.Stop();
        await RunSearchAsync(annuncia: false).ConfigureAwait(true);

        if (_results.Count > 0)
        {
            FocusResult(Math.Min(riga, _results.Count - 1));
        }
        else
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
        }
    }

    /// <summary>
    /// Dopo un salvataggio: ripete la ricerca e porta il cursore sul contatto salvato.
    /// </summary>
    /// <remarks>
    /// Se la ricerca in corso non lo trova — un contatto nuovo aggiunto da una ricerca
    /// vuota, o un nome cambiato — si cerca il suo nome: l'operatore deve ritrovarsi
    /// sulla voce appena scritta, non su un elenco che non la contiene.
    /// </remarks>
    private async Task MostraIlContattoAsync(Contact salvato)
    {
        try
        {
            _searchTimer.Stop();
            await RunSearchAsync(annuncia: false).ConfigureAwait(true);

            var indice = IndiceDi(salvato.Id);

            if (indice < 0 && (salvato.NameOrDescription ?? salvato.PrimaryNumber) is { Length: > 0 } testo)
            {
                SearchBox.Text = testo;
                _searchTimer.Stop();
                await RunSearchAsync(annuncia: false).ConfigureAwait(true);
                indice = IndiceDi(salvato.Id);
            }

            if (indice < 0) return;

            ResultsGrid.SelectedIndex = indice;
            FocusResult(indice);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Ritorno sul contatto salvato non riuscito");
        }
    }

    private int IndiceDi(Guid id)
    {
        for (var i = 0; i < _results.Count; i++)
        {
            if (_results[i].Contact.Id == id) return i;
        }

        return -1;
    }

    private async Task<int> SafeCountPersonalAsync()
    {
        try
        {
            return await _book.CountPersonalAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Conteggio dei contatti personali non riuscito");
            return 0;
        }
    }

    private async Task<int> SafeCountAsync()
    {
        try
        {
            return await _contacts.CountAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Conteggio dei contatti non riuscito");
            return 0;
        }
    }

    /// <inheritdoc />
    protected override void OnClosed(EventArgs e)
    {
        _searchTimer.Stop();
        _searchCancellation?.Dispose();
        ResultsGrid.SelectionChanged -= OnSelectionChanged;
        base.OnClosed(e);
    }
}
