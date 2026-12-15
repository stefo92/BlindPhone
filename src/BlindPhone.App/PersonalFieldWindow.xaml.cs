using System.Windows;
using System.Windows.Controls;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;

namespace BlindPhone.App;

/// <summary>
/// Chiede nome e tipo di un campo supplementare della rubrica personale, e il valore
/// quando il campo è del solo contatto (docs/ANALISI-RUBRICA-PERSONALE.md, §4.9).
/// </summary>
/// <remarks>
/// La finestra si chiude solo con un nome che va bene: un nome sbagliato lo dice, porta
/// il cursore sulla casella e la lascia lì, come la richiesta della password della
/// rubrica cifrata.
/// </remarks>
public partial class PersonalFieldWindow : Window
{
    private readonly IReadOnlyCollection<string> _usati;
    private readonly IReadOnlyList<PersonalFieldDefinition> _proposti;
    private readonly bool _conValore;
    private readonly IAnnouncer _announcer;

    /// <summary>Crea la finestra.</summary>
    /// <param name="usati">I nomi che il campo non può avere perché ci sono già.</param>
    /// <param name="proposti">I nomi da proporre, con il loro tipo.</param>
    /// <param name="conValore">
    /// Se chiedere anche il valore: sì dalla finestra del contatto, no dalle Impostazioni.
    /// </param>
    /// <param name="announcer">Pipeline di annuncio.</param>
    public PersonalFieldWindow(
        IReadOnlyCollection<string> usati,
        IReadOnlyList<PersonalFieldDefinition> proposti,
        bool conValore,
        IAnnouncer announcer)
    {
        InitializeComponent();

        _usati = usati;
        _proposti = proposti;
        _conValore = conValore;
        _announcer = announcer;

        foreach (var proposto in proposti) NameBox.Items.Add(proposto.Name);

        if (!conValore)
        {
            ValueLabel.Visibility = Visibility.Collapsed;
            ValueBox.Visibility = Visibility.Collapsed;
        }

        IntroText.Text = conValore
            ? "Un campo in piu' per questo contatto. Compare nella finestra dopo i campi di tutti; per toglierlo, svuotalo."
            : "Un campo in piu' per tutti i contatti personali. Compare nella finestra del contatto dopo le note.";

        Loaded += (_, _) =>
        {
            NameBox.Focus();

            var invito = proposti.Count > 0
                ? "Scrivi il nome del campo, oppure scegli con Alt freccia giu' fra quelli gia' usati negli altri contatti"
                : "Scrivi il nome del campo";

            _announcer.Announce(Announcement.CommandResponse($"{Title}. {invito}", DateTimeOffset.Now));
        };
    }

    /// <summary>Il campo scelto; <c>null</c> se la finestra è stata chiusa senza aggiungerlo.</summary>
    public PersonalFieldDefinition? Field { get; private set; }

    /// <summary>Il valore scritto, dalla finestra del contatto; vuoto altrimenti.</summary>
    public string Value { get; private set; } = string.Empty;

    private PersonalFieldKind SceltoIlTipo
        => (KindBox.SelectedItem as ComboBoxItem)?.Tag as string == nameof(PersonalFieldKind.Number)
            ? PersonalFieldKind.Number
            : PersonalFieldKind.Text;

    /// <summary>Un nome scelto fra quelli proposti porta con sé il suo tipo.</summary>
    private void OnNameChosen(object sender, SelectionChangedEventArgs e)
    {
        if (NameBox.SelectedItem is not string nome) return;

        if (_proposti.FirstOrDefault(p => p.Name == nome) is { } proposto)
        {
            KindBox.SelectedIndex = proposto.Kind == PersonalFieldKind.Number ? 1 : 0;
        }
    }

    private void OnAddClick(object sender, RoutedEventArgs e)
    {
        var nome = PersonalFields.Normalize(NameBox.Text);

        // Un nome gia' usato altrove con maiuscole diverse prende la forma di prima.
        if (_proposti.FirstOrDefault(p => string.Equals(p.Name, nome, StringComparison.OrdinalIgnoreCase)) is { } uguale)
        {
            nome = uguale.Name;
        }

        if (PersonalFields.CheckName(nome, _usati) is { } errore)
        {
            Segnala(errore);
            NameBox.Focus();
            return;
        }

        var tipo = SceltoIlTipo;
        var valore = _conValore ? ValueBox.Text.Trim() : string.Empty;

        if (tipo == PersonalFieldKind.Number && valore.Length > 0 && !PersonalContacts.IsValidNumber(valore))
        {
            Segnala(valore.Any(char.IsLetter)
                ? $"Il campo {nome} e' un numero, e nel valore ci sono lettere: {valore}"
                : $"Il campo {nome} e' un numero, e nel valore c'e' un carattere che in un numero non sta: {valore}");
            ValueBox.Focus();
            ValueBox.SelectAll();
            return;
        }

        Field = new PersonalFieldDefinition(nome, tipo);
        Value = valore;
        DialogResult = true;
    }

    private void Segnala(string messaggio)
    {
        // Anche a voce: lo stesso errore detto due volte di seguito non cambia il testo
        // della regione dinamica, che allora resterebbe muta.
        LiveRegion.Update(StatusText, messaggio);
        _announcer.Announce(Announcement.CommandResponse(messaggio, DateTimeOffset.Now));
        _announcer.PlayEarcon(EarconKind.CommandRejected);
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
}
