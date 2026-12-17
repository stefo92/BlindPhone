using System.IO;
using System.Windows;
using BlindPhone.Contacts;
using BlindPhone.Core.Accessibility;

namespace BlindPhone.App;

/// <summary>
/// Chiede la password di una rubrica cifrata di BlindPhone e la apre.
/// </summary>
/// <remarks>
/// <para>
/// La finestra decifra da sé, e si chiude solo quando il file è aperto: una password
/// sbagliata svuota la casella e la lascia lì, come lo sblocco delle impostazioni,
/// invece di chiudere e costringere a ricominciare dalla scelta del file.
/// </para>
/// <para>
/// <b>Il contenuto decifrato è di chi apre la finestra</b>, che lo azzera quando ha
/// finito: qui non se ne tiene copia.
/// </para>
/// </remarks>
public partial class ContactsPasswordWindow : Window
{
    private readonly byte[] _content;
    private readonly IAnnouncer _announcer;

    /// <summary>Una decifratura è in corso: Invio ripetuto non ne avvia un'altra.</summary>
    private bool _busy;

    /// <summary>Crea la finestra.</summary>
    /// <param name="path">Percorso del file, per dirne il nome.</param>
    /// <param name="content">Contenuto del file, già controllato con <see cref="EncryptedContactFile.Inspect"/>.</param>
    /// <param name="announcer">Pipeline di annuncio.</param>
    public ContactsPasswordWindow(string path, byte[] content, IAnnouncer announcer)
    {
        InitializeComponent();

        _content = content;
        _announcer = announcer;

        var nome = Path.GetFileName(path);
        TitleText.Text = $"Rubrica cifrata: {nome}";

        Loaded += (_, _) =>
        {
            PasswordBox.Focus();

            _announcer.Announce(Announcement.CommandResponse(
                $"Rubrica cifrata {nome}. Scrivi la password con cui e' stata esportata, poi Invio",
                DateTimeOffset.Now));
        };
    }

    /// <summary>Il CSV della rubrica, dopo l'apertura; <c>null</c> se la finestra è stata chiusa senza aprire.</summary>
    public byte[]? Csv { get; private set; }

    /// <summary>
    /// L'elenco dei colleghi, se il file lo porta; <c>null</c> se non lo porta o se la
    /// finestra è stata chiusa senza aprire.
    /// </summary>
    public string? Colleagues { get; private set; }

    /// <summary>La password scritta, dalla casella visibile in quel momento.</summary>
    private string Typed => ShowPasswordCheck.IsChecked == true ? PasswordText.Text : PasswordBox.Password;

    /// <summary>
    /// Passa la password da una casella all'altra senza perderla, e porta il fuoco su
    /// quella visibile.
    /// </summary>
    private void OnShowPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (ShowPasswordCheck.IsChecked == true)
        {
            PasswordText.Text = PasswordBox.Password;
            PasswordBox.Clear();
            PasswordBox.Visibility = Visibility.Collapsed;
            PasswordText.Visibility = Visibility.Visible;
        }
        else
        {
            PasswordBox.Password = PasswordText.Text;
            PasswordText.Clear();
            PasswordText.Visibility = Visibility.Collapsed;
            PasswordBox.Visibility = Visibility.Visible;
        }
    }

    private async void OnOpenClick(object sender, RoutedEventArgs e)
    {
        if (_busy) return;

        var password = Typed;

        if (password.Trim().Length == 0)
        {
            LiveRegion.Update(StatusText, "Scrivi prima la password");
            FocusPassword();
            return;
        }

        _busy = true;
        OpenButton.IsEnabled = false;
        LiveRegion.Update(StatusText, "Apertura in corso");

        ContactFileContent? aperto;

        try
        {
            // Ogni forma della password costa una derivazione lenta, circa mezzo
            // secondo: fuori dal filo dell'interfaccia lo screen reader non resta muto.
            aperto = await Task.Run(() => EncryptedContactFile.Open(_content, password)).ConfigureAwait(true);
        }
        catch (EncryptedContactFileException ex)
        {
            LiveRegion.Update(StatusText, ex.Message);
            _announcer.PlayEarcon(EarconKind.CommandRejected);
            return;
        }
        finally
        {
            _busy = false;
            OpenButton.IsEnabled = true;
        }

        if (aperto is null)
        {
            // La casella si svuota e riprende il fuoco: chi non vede lo schermo
            // altrimenti ricomincia a scrivere in coda a quello che aveva gia' scritto.
            PasswordBox.Clear();
            PasswordText.Clear();
            FocusPassword();

            const string errata =
                "La password non apre il file. Controlla di averla scritta giusta; "
                + "se e' giusta, il file e' stato modificato dopo l'esportazione";

            StatusText.Text = errata;
            _announcer.Announce(Announcement.High(errata, DateTimeOffset.Now, EarconKind.CommandRejected));
            return;
        }

        Csv = aperto.Csv;
        Colleagues = aperto.Colleagues;
        DialogResult = true;
    }

    private void FocusPassword()
    {
        if (ShowPasswordCheck.IsChecked == true) PasswordText.Focus();
        else PasswordBox.Focus();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
}
