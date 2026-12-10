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
    public ExportContactsWindow(int count, IAnnouncer announcer)
    {
        InitializeComponent();

        _announcer = announcer;

        SummaryText.Text = $"In rubrica ci sono {count} voci. Il file conterra' nomi, numeri, reparti e note: scegli come proteggerlo.";

        _generated = ContactFilePassword.Generate();
        PasswordText.Text = _generated;

        Loaded += (_, _) =>
        {
            EncryptedOption.Focus();
            UpdateEffect();

            _announcer.Announce(Announcement.CommandResponse(
                $"Esportazione della rubrica, {count} voci. Proposto il file cifrato di BlindPhone, "
                + "con una password generata. Frecce per scegliere la forma, Tab per la password, poi Invio",
                DateTimeOffset.Now));
        };
    }

    /// <summary>Se l'operatore ha scelto il file cifrato.</summary>
    public bool Encrypted => EncryptedOption.IsChecked == true;

    /// <summary>La password del file cifrato; <c>null</c> per il CSV in chiaro.</summary>
    public string? Password { get; private set; }

    /// <summary>Se la password è quella generata da BlindPhone, e non una scritta a mano.</summary>
    public bool PasswordGenerated { get; private set; }

    private void OnOptionChanged(object sender, RoutedEventArgs e) => UpdateEffect();

    /// <summary>Accende la password solo per il file cifrato, e dice che cosa comporta la scelta.</summary>
    private void UpdateEffect()
    {
        // Durante InitializeComponent il primo Checked arriva prima che il resto esista.
        if (PasswordPanel is null || EffectText is null) return;

        PasswordPanel.IsEnabled = Encrypted;

        LiveRegion.Update(EffectText, Encrypted
            ? "Il file si apre solo da BlindPhone, con la password."
            : "Il file non sara' protetto: chi lo apre legge nomi, numeri e note.");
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
