using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BlindPhone.Core.Abstractions;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using BlindPhone.Core.Speech;
using BlindPhone.Infrastructure;
using Microsoft.Extensions.Logging;

namespace BlindPhone.App;

/// <summary>
/// La finestra con cui si scrive un contatto della rubrica personale, nuovo o da correggere.
/// </summary>
/// <remarks>
/// <para>
/// Si apre da tre posti (docs/ANALISI-RUBRICA-PERSONALE.md, §4.3): dalla postazione con
/// Control N, dalla rubrica con Control N, Control E o il menu contestuale, e dalle
/// ultime chiamate con Control N sulla riga. Chi la apre passa il numero da scrivere e
/// la finestra da cui parte, dove il fuoco torna alla chiusura.
/// </para>
/// <para>
/// <b>Una alla volta.</b> Chi preme di nuovo il comando con la finestra già aperta la
/// ritrova davanti con quello che conteneva, e lo sente dire: un contatto scritto a metà
/// non si butta per aver premuto un tasto.
/// </para>
/// </remarks>
public partial class PersonalContactWindow : Window
{
    private readonly IPersonalContactBook _book;
    private readonly IContactRepository _contacts;
    private readonly IAnnouncer _announcer;
    private readonly HotkeyProfile _hotkeys;
    private readonly CallSessionManager _calls;
    private readonly SettingsService _settings;
    private readonly ILogger<PersonalContactWindow> _log;

    private Contact? _esistente;
    private Window? _daDove;
    private Action<Contact>? _dopoIlSalvataggio;
    private Contact? _salvato;
    private bool _preparata;
    private bool _salvataggioInCorso;
    private string _statoIniziale = string.Empty;

    /// <summary>I campi supplementari a schermo, ognuno con la sua casella, nell'ordine di Tab.</summary>
    private readonly List<(PersonalFieldValue Campo, TextBox Casella)> _supplementari = [];

    public PersonalContactWindow(
        IPersonalContactBook book,
        IContactRepository contacts,
        IAnnouncer announcer,
        HotkeyProfile hotkeys,
        CallSessionManager calls,
        SettingsService settings,
        ILogger<PersonalContactWindow> logger)
    {
        _book = book;
        _contacts = contacts;
        _announcer = announcer;
        _hotkeys = hotkeys;
        _calls = calls;
        _settings = settings;
        _log = logger;

        InitializeComponent();

        // Con molti campi supplementari la finestra non supera lo schermo: i campi
        // scorrono, e i pulsanti restano in vista.
        MaxHeight = SystemParameters.WorkArea.Height;

        Loaded += (_, _) =>
        {
            FirstNameBox.Focus();
            FirstNameBox.CaretIndex = FirstNameBox.Text.Length;
        };
    }

    /// <summary>
    /// Apre la finestra, o porta davanti quella già aperta.
    /// </summary>
    /// <param name="crea">Come crearla, se non è aperta.</param>
    /// <param name="esistente">Il contatto personale da modificare, o <c>null</c> per uno nuovo.</param>
    /// <param name="numero">Il numero da scrivere in un contatto nuovo, o <c>null</c>.</param>
    /// <param name="daDove">La finestra da cui si parte.</param>
    /// <param name="dopoIlSalvataggio">Che cosa fare, nella finestra di partenza, a contatto salvato.</param>
    public static PersonalContactWindow Apri(
        Func<PersonalContactWindow> crea,
        Contact? esistente,
        string? numero,
        Window daDove,
        Action<Contact>? dopoIlSalvataggio)
        => FinestreNonModali.MostraOAttiva(
            crea,
            daDove,
            finestra => finestra.Prepara(esistente, numero, daDove, dopoIlSalvataggio));

    /// <summary>Se la finestra sta modificando un contatto, e non creandone uno.</summary>
    public bool IsEditing => _esistente is not null;

    /// <summary>
    /// Riempie la finestra, la prima volta che si apre.
    /// </summary>
    /// <param name="esistente">Il contatto personale da modificare, o <c>null</c> per uno nuovo.</param>
    /// <param name="numero">Il numero da scrivere in un contatto nuovo, o <c>null</c>.</param>
    /// <param name="daDove">La finestra da cui si parte, dove il fuoco torna alla chiusura.</param>
    /// <param name="dopoIlSalvataggio">Che cosa fare, nella finestra di partenza, a contatto salvato.</param>
    /// <remarks>
    /// Con la finestra già aperta non cambia niente e lo dice: si ritrova quello che si
    /// stava scrivendo, che vale più di quello che si è appena chiesto.
    /// </remarks>
    public void Prepara(Contact? esistente, string? numero, Window? daDove, Action<Contact>? dopoIlSalvataggio)
    {
        if (_preparata)
        {
            _log.LogInformation("Finestra del contatto personale gia' aperta: portata davanti senza cambiarla");
            _announcer.Announce(Announcement.CommandResponse(
                $"{Title}. La finestra era gia' aperta, con quello che avevi scritto. "
                + "Salvalo o annullalo, poi riprova",
                DateTimeOffset.Now));
            return;
        }

        _preparata = true;
        _esistente = esistente;
        _daDove = daDove;
        _dopoIlSalvataggio = dopoIlSalvataggio;

        if (esistente is not null)
        {
            Title = $"Modifica contatto: {esistente.EffectiveDisplayName}";
            Riempi(esistente);
        }
        else
        {
            Title = "Nuovo contatto";

            if (!string.IsNullOrWhiteSpace(numero))
            {
                CampoPer(PersonalContacts.KindFor(numero, _settings.Current.Calls.MaxInternalNumberLength))
                    .Text = numero.Trim();
            }
        }

        foreach (var campo in PersonalFields.FieldsOf(esistente, _settings.Current.Contacts.EffectivePersonalFields()))
        {
            AggiungiRiga(campo);
        }

        _statoIniziale = Istantanea();
    }

    private void Riempi(Contact contatto)
    {
        // UN NOME DI FILE FINISCE NEL CAMPO NOME.
        //
        // Una voce importata da un file puo' avere il solo nominativo, senza nome e
        // cognome. La finestra non ha un campo per il nominativo: lo mette nel nome,
        // dove si legge e si corregge, e al salvataggio la voce si chiama allo stesso
        // modo. Con nome o cognome il nominativo si lascia andare, perche' da qui in poi
        // il nome lo decidono i campi che l'operatore vede.
        var senzaNome = Contact.Pronounceable(contatto.FirstName) is null
                        && Contact.Pronounceable(contatto.LastName) is null;

        FirstNameBox.Text = senzaNome && Contact.Pronounceable(contatto.DisplayName) is { } nominativo
            ? nominativo
            : contatto.FirstName ?? string.Empty;

        LastNameBox.Text = contatto.LastName ?? string.Empty;
        DescriptionBox.Text = contatto.Category ?? string.Empty;
        ExtensionBox.Text = PrimoDelTipo(contatto, PhoneNumberKind.Extension);
        WorkBox.Text = PrimoDelTipo(contatto, PhoneNumberKind.Work);
        MobileBox.Text = PrimoDelTipo(contatto, PhoneNumberKind.Mobile);
        OrganizationBox.Text = contatto.Organization ?? string.Empty;
        DepartmentBox.Text = contatto.Department ?? string.Empty;
        EmailBox.Text = contatto.Email ?? string.Empty;
        PhoneticBox.Text = contatto.PhoneticName ?? string.Empty;
        NotesBox.Text = contatto.Notes ?? string.Empty;
    }

    private static string PrimoDelTipo(Contact contatto, PhoneNumberKind tipo)
        => contatto.Numbers.FirstOrDefault(n => n.Kind == tipo)?.Number ?? string.Empty;

    private TextBox CampoPer(PhoneNumberKind tipo) => tipo switch
    {
        PhoneNumberKind.Extension => ExtensionBox,
        PhoneNumberKind.Mobile => MobileBox,
        _ => WorkBox,
    };

    private IEnumerable<(TextBox Campo, string Nome, PhoneNumberKind Tipo)> CampiDeiNumeri()
    {
        yield return (ExtensionBox, "Interno", PhoneNumberKind.Extension);
        yield return (WorkBox, "Telefono", PhoneNumberKind.Work);
        yield return (MobileBox, "Cellulare", PhoneNumberKind.Mobile);
    }

    private string Istantanea() => string.Join(
        '\u001f',
        [
            FirstNameBox.Text, LastNameBox.Text, DescriptionBox.Text,
            ExtensionBox.Text, WorkBox.Text, MobileBox.Text,
            OrganizationBox.Text, DepartmentBox.Text, EmailBox.Text,
            PhoneticBox.Text, NotesBox.Text,
            .. _supplementari.Select(s => $"{s.Campo.Name}\u001e{s.Casella.Text}"),
        ]);

    // -----------------------------------------------------------------------
    // Campi supplementari (§4.9 di docs/ANALISI-RUBRICA-PERSONALE.md)
    // -----------------------------------------------------------------------

    /// <summary>Scrive la riga di un campo supplementare, in fondo a quelli che ci sono.</summary>
    /// <returns>La casella del campo.</returns>
    private TextBox AggiungiRiga(PersonalFieldValue campo)
    {
        var riga = ExtraFieldsGrid.RowDefinitions.Count;
        ExtraFieldsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var casella = new TextBox
        {
            Style = (Style)FindResource("Campo"),
            Text = campo.Value,
        };

        System.Windows.Automation.AutomationProperties.SetName(casella, campo.Name);
        System.Windows.Automation.AutomationProperties.SetHelpText(casella, AiutoDelCampo(campo));

        // Il trattino basso nel nome di un campo e' un carattere, non un tasto di accesso.
        var etichetta = new Label
        {
            Style = (Style)FindResource("Etichetta"),
            Content = campo.Name.Replace("_", "__", StringComparison.Ordinal),
            Target = casella,
        };

        Grid.SetRow(etichetta, riga);
        Grid.SetColumn(etichetta, 0);
        Grid.SetRow(casella, riga);
        Grid.SetColumn(casella, 1);

        ExtraFieldsGrid.Children.Add(etichetta);
        ExtraFieldsGrid.Children.Add(casella);

        _supplementari.Add((campo, casella));
        return casella;
    }

    private static string AiutoDelCampo(PersonalFieldValue campo)
    {
        var tipo = campo.Kind == PersonalFieldKind.Number
            ? "Campo numero: si chiama dalla rubrica con Control Invio e riconosce chi telefona."
            : "Campo di testo: entra nella ricerca della rubrica e nella scheda del contatto.";

        return campo.Declared
            ? $"{tipo} Ce l'hanno tutti i contatti personali."
            : $"{tipo} Solo di questo contatto: per toglierlo, svuotalo.";
    }

    private IReadOnlyList<PersonalFieldValue> CampiSupplementari()
        => [.. _supplementari.Select(s => s.Campo with { Value = s.Casella.Text })];

    private async void OnAddFieldClick(object sender, RoutedEventArgs e)
    {
        if (_supplementari.Count(s => !s.Campo.Declared) >= PersonalFields.MaxPerContact)
        {
            Segnala(
                $"Questo contatto ha gia' {PersonalFields.MaxPerContact} campi suoi, il massimo. "
                + "Per un campo che serve a tutti c'e' l'elenco nelle Impostazioni, scheda Rubrica",
                null);
            return;
        }

        var usati = _supplementari.Select(s => s.Campo.Name).ToList();
        var proposti = (await NomiGiaUsatiAsync().ConfigureAwait(true))
            .Where(p => !usati.Contains(p.Name, StringComparer.OrdinalIgnoreCase))
            .ToList();

        var finestra = new PersonalFieldWindow(usati, proposti, conValore: true, _announcer)
        {
            Owner = this,
        };

        if (finestra.ShowDialog() != true || finestra.Field is not { } campo)
        {
            _announcer.Announce(Announcement.CommandResponse("Nessun campo aggiunto", DateTimeOffset.Now));
            return;
        }

        var casella = AggiungiRiga(new PersonalFieldValue(campo.Name, campo.Kind, finestra.Value, Declared: false));

        _announcer.Announce(Announcement.CommandResponse(
            $"Campo {campo.Name} aggiunto: si salva con il contatto", DateTimeOffset.Now));

        // Il fuoco va sul campo nuovo appena e' nell'albero visuale.
        _ = Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
        {
            casella.Focus();
            casella.CaretIndex = casella.Text.Length;
        });
    }

    /// <summary>I nomi dei campi usati negli altri contatti personali, da proporre.</summary>
    private async Task<IReadOnlyList<PersonalFieldDefinition>> NomiGiaUsatiAsync()
    {
        try
        {
            var personali = await _book.GetPersonalAsync(CancellationToken.None).ConfigureAwait(true);
            return PersonalFields.NamesInUse(personali.Where(c => c.Id != _esistente?.Id));
        }
        catch (Exception ex)
        {
            // Proporre i nomi e' un aiuto: senza, il campo si scrive a mano.
            _log.LogWarning(ex, "Lettura dei campi gia' usati nella rubrica personale non riuscita");
            return [];
        }
    }

    // -----------------------------------------------------------------------
    // Tasti
    // -----------------------------------------------------------------------

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Mentre squilla, il tasto di Rispondi risponde anche da qui (D14).
        if (RispostaDaUnAltraFinestra.Prova(e, _hotkeys, _calls)) return;

        if (e.Key != Key.F1) return;

        e.Handled = true;

        try
        {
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

    // -----------------------------------------------------------------------
    // Salvataggio
    // -----------------------------------------------------------------------

    private async void OnSaveClick(object sender, RoutedEventArgs e) => await SaveAsync().ConfigureAwait(true);

    private async Task SaveAsync()
    {
        if (_salvataggioInCorso) return;

        if (PersonalContactForm.Check(Modulo()) is { } errore)
        {
            Segnala(errore.Message, CampoDellErrore(errore));
            return;
        }

        var contatto = Componi();

        _salvataggioInCorso = true;
        SaveButton.IsEnabled = false;

        try
        {
            await _book.SavePersonalAsync(contatto, CancellationToken.None).ConfigureAwait(true);

            var grouping = _settings.Current.Accessibility.DigitGrouping;
            var messaggio = $"Contatto salvato nella rubrica personale: {contatto.SpeechName}";

            if (contatto.PrimaryNumber is { Length: > 0 } numero)
            {
                messaggio += $", {SpeechFormatter.Digits(numero, grouping)}";
            }

            if (await DescriviDoppioneAsync(contatto).ConfigureAwait(true) is { } doppione)
            {
                messaggio += $". {doppione}";
            }

            _announcer.Announce(Announcement.CommandResponse(messaggio, DateTimeOffset.Now));

            _salvato = contatto;
            _statoIniziale = Istantanea();
            Close();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Salvataggio del contatto personale non riuscito");
            Segnala("Salvataggio non riuscito. Riprova; se succede ancora, segnala il problema all'assistenza", null);
        }
        finally
        {
            _salvataggioInCorso = false;
            SaveButton.IsEnabled = true;
        }
    }

    private PersonalContactForm Modulo() => new(
        FirstNameBox.Text, LastNameBox.Text, DescriptionBox.Text,
        ExtensionBox.Text, WorkBox.Text, MobileBox.Text,
        EmailBox.Text, CampiSupplementari());

    private TextBox? CampoDellErrore(PersonalContactError errore) => errore.Field switch
    {
        PersonalContactField.Extra when errore.ExtraIndex >= 0 && errore.ExtraIndex < _supplementari.Count
            => _supplementari[errore.ExtraIndex].Casella,
        PersonalContactField.Name => FirstNameBox,
        PersonalContactField.Extension => ExtensionBox,
        PersonalContactField.Work => WorkBox,
        PersonalContactField.Mobile => MobileBox,
        PersonalContactField.Email => EmailBox,
        _ => null,
    };

    private void Segnala(string messaggio, TextBox? campo)
    {
        LiveRegion.Update(StatusText, messaggio);
        _announcer.Announce(Announcement.CommandResponse(messaggio, DateTimeOffset.Now));
        _announcer.PlayEarcon(EarconKind.CommandRejected);

        if (campo is null) return;

        campo.Focus();
        campo.SelectAll();
    }

    /// <summary>
    /// Il contatto come risulta dalla finestra.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Una correzione tiene tutto quello che la finestra non mostra: collocazione,
    /// preferito, i numeri di casa e di fax arrivati con un file. Dei numeri si
    /// sostituisce solo il primo di ogni tipo, quello che sta nel campo.
    /// </para>
    /// <para>
    /// I campi supplementari prendono il posto di quelli che il contatto aveva: sono
    /// tutti a schermo, e uno svuotato non si salva (<see cref="PersonalFields.WithFields"/>).
    /// </para>
    /// <para>
    /// Nessun numero è segnato come predefinito: lo diventa l'interno, poi il telefono,
    /// poi il cellulare, con la regola di <see cref="Contact.PrimaryNumber"/>.
    /// </para>
    /// </remarks>
    private Contact Componi()
    {
        var numeri = new List<PhoneNumber>();

        foreach (var (campo, _, tipo) in CampiDeiNumeri())
        {
            if (Testo(campo) is { } numero) numeri.Add(new PhoneNumber(numero, tipo));
        }

        if (_esistente is not null)
        {
            var mostrati = new HashSet<PhoneNumberKind>();

            foreach (var numero in _esistente.Numbers)
            {
                // Un numero con un nome e' un campo supplementare: torna dalla sua casella.
                if (!string.IsNullOrWhiteSpace(numero.Label)) continue;

                if (numero.Kind is PhoneNumberKind.Extension or PhoneNumberKind.Work or PhoneNumberKind.Mobile
                    && mostrati.Add(numero.Kind))
                {
                    continue;
                }

                numeri.Add(numero with { IsPrimary = false });
            }
        }

        var nome = Testo(FirstNameBox);
        var cognome = Testo(LastNameBox);
        var basePerIlContatto = _esistente ?? new Contact { Id = Guid.NewGuid() };

        var contatto = basePerIlContatto with
        {
            FirstName = nome,
            LastName = cognome,
            DisplayName = null,
            Category = Testo(DescriptionBox),
            Organization = Testo(OrganizationBox),
            Department = Testo(DepartmentBox),
            Email = Testo(EmailBox),
            PhoneticName = Testo(PhoneticBox),
            Notes = Testo(NotesBox),
            Numbers = numeri,
            Kind = PersonalContacts.KindOf(nome, cognome),
            Source = Contact.PersonalSource,
            UpdatedAt = DateTimeOffset.Now,
        };

        return PersonalFields.WithFields(contatto, CampiSupplementari());
    }

    private static string? Testo(TextBox campo)
        => string.IsNullOrWhiteSpace(campo.Text) ? null : campo.Text.Trim();

    /// <summary>
    /// Che cosa dire se uno dei numeri è anche su un'altra voce della rubrica (D9).
    /// </summary>
    /// <remarks>
    /// Si salva lo stesso — capita davvero che il cellulare di un collega sia anche
    /// nella rubrica dell'ente — ma lo si dice, insieme al nome con cui si annunceranno
    /// le chiamate da quel numero. Si legge dopo il salvataggio, con lo stesso ordine
    /// del riconoscimento del chiamante, così il nome detto è quello che si sentirà.
    /// </remarks>
    private async Task<string?> DescriviDoppioneAsync(Contact salvato)
    {
        try
        {
            foreach (var numero in salvato.Numbers)
            {
                var voci = await _contacts.ResolveByNumberAsync(numero.Number, CancellationToken.None)
                    .ConfigureAwait(true);

                if (voci.FirstOrDefault(v => v.Id != salvato.Id) is not { } altra) continue;

                var annunciata = voci[0];

                return $"Lo stesso numero e' anche in rubrica come {altra.SpeechName}: "
                       + $"le chiamate da questo numero si annunceranno come {annunciata.SpeechName}";
            }
        }
        catch (Exception ex)
        {
            // Il contatto e' salvato: un controllo dei doppioni non riuscito non deve
            // far credere il contrario.
            _log.LogWarning(ex, "Controllo dei numeri doppi non riuscito");
        }

        return null;
    }

    // -----------------------------------------------------------------------
    // Chiusura
    // -----------------------------------------------------------------------

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        // Con qualcosa di scritto si chiede, con No come risposta predefinita: Esc e'
        // il tasto che si preme per istinto quando non si sa dove si e', e non deve
        // buttare un contatto scritto a meta'.
        if (Istantanea() != _statoIniziale)
        {
            var risposta = MessageBox.Show(
                this,
                "Chiudere senza salvare? Quello che hai scritto andra' perso.",
                Title,
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);

            if (risposta != MessageBoxResult.Yes) return;
        }

        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);

        // Il fuoco torna da dove si era partiti: senza proprietaria Windows lo
        // darebbe alla finestra che gli pare, non per forza a quella da cui si e'
        // aperta questa.
        if (_daDove is { IsVisible: true } partenza)
        {
            partenza.Activate();
        }

        if (_salvato is not null) _dopoIlSalvataggio?.Invoke(_salvato);
    }
}
