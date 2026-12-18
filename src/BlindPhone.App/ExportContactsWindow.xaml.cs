using System.IO;
using System.Windows;
using BlindPhone.Contacts;
using BlindPhone.Core.Accessibility;

namespace BlindPhone.App;

/// <summary>
/// Chiede in che forma esportare la rubrica e, per il file cifrato, con quale password.
/// </summary>
/// <remarks>
/// <para>
/// Non scrive niente: raccoglie la scelta, e il file lo scrive la scheda Rubrica dopo
/// aver chiesto dove salvarlo. Così chi annulla qui non ha lasciato niente sul disco.
/// </para>
/// <para>
/// <b>La password proposta è generata</b> (<see cref="ContactFilePassword.Generate"/>):
/// sedici caratteri in quattro gruppi, fatti per essere dettati. Una scelta a mano
/// deve avere almeno <see cref="ContactFilePassword.MinimumLength"/> caratteri.
/// </para>
/// </remarks>
public partial class ExportContactsWindow : Window
{
    private readonly IAnnouncer _announcer;

    /// <summary>L'ultima password generata, per sapere se l'operatore l'ha cambiata.</summary>
    private string _generated;

    /// <summary>Crea la finestra.</summary>
    /// <param name="count">Voci presenti in rubrica.</param>
    /// <param name="announcer">Pipeline di annuncio.</param>
    /// <param name="personalCount">
    /// Quante delle voci sono della rubrica personale. La scelta fra tutta la rubrica e
    /// i soli personali si mostra quando ci sono tutte e due le cose: con zero personali
    /// non c'e' niente da scegliere, e con soli personali le due scelte danno lo stesso
    /// file.
    /// </param>
    /// <param name="colleagueCount">
    /// Quanti colleghi ha l'elenco della postazione. Con zero la casella dell'elenco non
    /// compare: non c'e' niente da includere.
    /// </param>
    public ExportContactsWindow(int count, IAnnouncer announcer, int personalCount = 0, int colleagueCount = 0)
    {
        InitializeComponent();

        _announcer = announcer;
        _count = count;
        _personalCount = personalCount;
        _colleagueCount = colleagueCount;

        if (colleagueCount > 0)
        {
            ColleaguesPanel.Visibility = Visibility.Visible;
            IncludeColleagues.Content = colleagueCount == 1
                ? "_Includi l'elenco dei colleghi, un interno"
                : $"_Includi l'elenco dei colleghi, {colleagueCount} interni";
            System.Windows.Automation.AutomationProperties.SetName(
                IncludeColleagues,
                colleagueCount == 1
                    ? "Includi l'elenco dei colleghi, un interno"
                    : $"Includi l'elenco dei colleghi, {colleagueCount} interni");
            UpdateColleagues();
        }

        var conScelta = personalCount > 0 && personalCount < count;

        if (conScelta)
        {
            ScopeGroup.Visibility = Visibility.Visible;
            AllOption.Content = $"_Tutta la rubrica, {count} voci";
            PersonalOption.Content = personalCount == 1
                ? "_Solo i contatti personali, una voce"
                : $"_Solo i contatti personali, {personalCount} voci";
        }

        UpdateSummary();

        _generated = ContactFilePassword.Generate();
        PasswordText.Text = _generated;

        Loaded += (_, _) =>
        {
            if (conScelta) AllOption.Focus();
            else EncryptedOption.Focus();

            UpdateEffect();

            // L'elenco si nomina solo se c'e': e' una casella in piu' sul percorso, e chi
            // ascolta deve sapere che parte se non la tocca.
            var colleghi = colleagueCount switch
            {
                0 => string.Empty,
                1 => "Con il file cifrato parte anche l'elenco dei colleghi, un interno. ",
                _ => $"Con il file cifrato parte anche l'elenco dei colleghi, {colleagueCount} interni. ",
            };

            _announcer.Announce(Announcement.CommandResponse(
                conScelta
                    ? $"Esportazione della rubrica, {count} voci, di cui {personalCount} personali. {colleghi}"
                      + "Frecce per scegliere se esportare tutta la rubrica o solo i contatti personali, "
                      + "Tab per la forma del file e la password, poi Invio"
                    : $"Esportazione della rubrica, {count} voci. Proposto il file cifrato di BlindPhone, "
                      + $"con una password generata. {colleghi}Frecce per scegliere la forma, Tab per la password, poi Invio",
                DateTimeOffset.Now));
        };
    }

    private readonly int _count;
    private readonly int _personalCount;
    private readonly int _colleagueCount;

    /// <summary>La scelta fatta sulla casella dell'elenco, da ritrovare tornando al file cifrato.</summary>
    private bool _includeColleaguesChoice = true;

    /// <summary>Se si sta cambiando la casella dell'elenco da qui, e non per mano dell'operatore.</summary>
    private bool _syncingColleagues;

    /// <summary>Se l'elenco dei colleghi andrà nel file.</summary>
    /// <remarks>Solo nel file cifrato, e solo se la postazione ne ha uno.</remarks>
    public bool IncludesColleagues => _colleagueCount > 0 && Encrypted && IncludeColleagues.IsChecked == true;

    /// <summary>Se l'operatore ha scelto di esportare solo i contatti personali.</summary>
    public bool OnlyPersonal => ScopeGroup.Visibility == Visibility.Visible && PersonalOption.IsChecked == true;

    /// <summary>Quante voci finiranno nel file, con la scelta fatta.</summary>
    public int SelectedCount => OnlyPersonal ? _personalCount : _count;

    private void UpdateSummary()
    {
        if (SummaryText is null) return;

        SummaryText.Text = OnlyPersonal
            ? $"Il file conterra' i {SelectedCount} contatti della rubrica personale, con nomi, numeri, reparti e note: scegli come proteggerlo."
            : $"In rubrica ci sono {SelectedCount} voci. Il file conterra' nomi, numeri, reparti e note: scegli come proteggerlo.";
    }

    /// <summary>Se l'operatore ha scelto il file cifrato.</summary>
    public bool Encrypted => EncryptedOption.IsChecked == true;

    /// <summary>La password del file cifrato; <c>null</c> per il CSV in chiaro.</summary>
    public string? Password { get; private set; }

    /// <summary>Se la password è quella generata da BlindPhone, e non una scritta a mano.</summary>
    public bool PasswordGenerated { get; private set; }

    private void OnOptionChanged(object sender, RoutedEventArgs e)
    {
        UpdateSummary();
        UpdateEffect();
    }

    /// <summary>Accende la password solo per il file cifrato, e dice che cosa comporta la scelta.</summary>
    private void UpdateEffect()
    {
        // Durante InitializeComponent il primo Checked arriva prima che il resto esista.
        if (PasswordPanel is null || EffectText is null) return;

        PasswordPanel.IsEnabled = Encrypted;
        UpdateColleagues();

        LiveRegion.Update(EffectText, Encrypted
            ? "Il file si apre solo da BlindPhone, con la password."
            : "Il file non sara' protetto: chi lo apre legge nomi, numeri e note.");
    }

    /// <summary>
    /// Accende la casella dell'elenco solo per il file cifrato, e dice che cosa comporta.
    /// </summary>
    /// <remarks>
    /// <b>Con il CSV in chiaro la spunta si toglie, e torna con il file cifrato.</b> Una
    /// casella spenta ma spuntata lo screen reader la legge «selezionata, non
    /// disponibile», che fa credere che l'elenco parta lo stesso. La scelta
    /// dell'operatore si ricorda, e si ritrova tornando al file cifrato.
    /// </remarks>
    private void UpdateColleagues()
    {
        if (IncludeColleagues is null || ColleaguesText is null || _colleagueCount == 0) return;

        _syncingColleagues = true;

        try
        {
            IncludeColleagues.IsEnabled = Encrypted;
            IncludeColleagues.IsChecked = Encrypted && _includeColleaguesChoice;
        }
        finally
        {
            _syncingColleagues = false;
        }

        ColleaguesText.Text = !Encrypted
            ? "L'elenco dei colleghi viaggia solo nel file cifrato: nel CSV in chiaro non va."
            : IncludeColleagues.IsChecked == true
                ? "Chi importa il file sceglie se ricevere anche i colleghi: l'elenco prende il posto del suo."
                : "Il file conterra' solo la rubrica.";
    }

    private void OnIncludeColleaguesChanged(object sender, RoutedEventArgs e)
    {
        // Durante InitializeComponent il primo Checked puo' arrivare prima del campo.
        if (_syncingColleagues || IncludeColleagues is null) return;

        _includeColleaguesChoice = IncludeColleagues.IsChecked == true;
        UpdateColleagues();
    }

    private void OnGenerateClick(object sender, RoutedEventArgs e)
    {
        _generated = ContactFilePassword.Generate();
        PasswordText.Text = _generated;

        _announcer.Announce(Announcement.CommandResponse(
            $"Nuova password: {Spelled(_generated)}", DateTimeOffset.Now));
    }

    /// <summary>
    /// Copia la password negli appunti, chiedendo a Windows di non tenerla nella
    /// cronologia e di non mandarla agli altri dispositivi.
    /// </summary>
    /// <remarks>
    /// I due formati sono quelli che Windows legge per la cronologia degli appunti
    /// (Windows+V) e per gli appunti condivisi fra dispositivi: un valore zero dice di
    /// non conservare quel contenuto. Sono gli stessi che usano i gestori di password.
    /// </remarks>
    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        var password = PasswordText.Text.Trim();

        if (password.Length == 0)
        {
            LiveRegion.Update(EffectText, "Non c'e' nessuna password da copiare");
            return;
        }

        try
        {
            var dati = new DataObject();
            dati.SetText(password);
            dati.SetData("CanIncludeInClipboardHistory", new MemoryStream(BitConverter.GetBytes(0)));
            dati.SetData("CanUploadToCloudClipboard", new MemoryStream(BitConverter.GetBytes(0)));

            Clipboard.SetDataObject(dati, copy: true);

            LiveRegion.Update(EffectText, "Password copiata negli appunti");
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or System.Runtime.InteropServices.ExternalException)
        {
            // Gli appunti possono essere occupati da un altro programma: capita, e non
            // e' un guasto di BlindPhone.
            LiveRegion.Update(EffectText, "Copia negli appunti non riuscita: riprova fra un attimo");
        }
    }

    private void OnExportClick(object sender, RoutedEventArgs e)
    {
        if (Encrypted)
        {
            var password = PasswordText.Text.Trim();

            if (!ContactFilePassword.IsLongEnough(password))
            {
                LiveRegion.Update(EffectText,
                    $"La password deve avere almeno {ContactFilePassword.MinimumLength} caratteri: "
                    + "tieni quella generata, o scrivine una piu' lunga");

                _announcer.PlayEarcon(EarconKind.CommandRejected);
                PasswordText.Focus();
                PasswordText.SelectAll();
                return;
            }

            Password = password;
            PasswordGenerated = string.Equals(password, _generated, StringComparison.Ordinal);
        }
        else
        {
            Password = null;
            PasswordGenerated = false;
        }

        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;

    /// <summary>
    /// La password compitata per la voce: un carattere alla volta, una virgola fra i gruppi.
    /// </summary>
    /// <param name="password">La password.</param>
    /// <remarks>
    /// Letta così com'è, «k7qm» la sintesi prova a pronunciarla come una parola.
    /// </remarks>
    internal static string Spelled(string password)
        => string.Join(", ", password.Split('-').Select(g => string.Join(' ', g.ToCharArray())));
}
