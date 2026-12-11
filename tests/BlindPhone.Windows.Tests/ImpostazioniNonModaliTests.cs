using System.Text.RegularExpressions;
using BlindPhone.App;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Services;
using BlindPhone.Infrastructure;
using BlindPhone.Telephony;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Verifica il pannello delle impostazioni diventato non modale.
/// </summary>
/// <remarks>
/// <para>
/// <b>Da dove viene.</b> Decisione D4 di docs/ANALISI-FINESTRE-E-FOCUS.md. Da modale il
/// pannello teneva disabilitata la postazione: ALT+TAB portava alla finestra principale,
/// che non accettava tasti, e l'unico modo di tornarci era chiudere il pannello. Adesso
/// si apre come la rubrica e la guida, e la postazione resta usabile.
/// </para>
/// <para>
/// <b>Che cosa provano queste prove.</b> I casi che da modale non esistevano. Una
/// finestra aperta con <c>Show</c> non accetta <c>DialogResult</c>, e si chiude anche
/// con la X e con ALT+F4 senza passare da Annulla. Il pannello si può aprire da quattro
/// punti, e deve restare uno. E mentre è aperto altre finestre possono scrivere la
/// configurazione che lui salverà: l'account usato all'avvio è l'unico dato che tiene
/// in copia e che si può cambiare da fuori.
/// </para>
/// <para>
/// Il pannello non si costruisce: richiederebbe l'intera catena dei servizi e le
/// risorse dell'applicazione. Le prove sul pannello leggono il sorgente, come
/// <see cref="FinestreInAltTabTests"/>; quelle sull'account usano il servizio vero.
/// </para>
/// </remarks>
public sealed class ImpostazioniNonModaliTests
{
    private static string Sorgente(string file)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidato = Path.Combine(directory.FullName, "src", "BlindPhone.App", file);
            if (File.Exists(candidato)) return File.ReadAllText(candidato);

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Sorgente {file} non trovato");
    }

    /// <summary>
    /// Il corpo di un metodo, dalla firma alla graffa che lo chiude.
    /// </summary>
    /// <remarks>
    /// La graffa di chiusura di un membro è l'unica riga fatta di quattro spazi e una
    /// graffa: dentro al metodo il rientro è più profondo.
    /// </remarks>
    private static string Corpo(string file, string firma)
    {
        var codice = Sorgente(file);

        var inizio = codice.IndexOf(firma, StringComparison.Ordinal);
        Assert.True(inizio >= 0, $"{firma} non esiste piu' in {file}");

        var fine = Regex.Match(codice[inizio..], @"\r?\n    \}\r?\n");
        Assert.True(fine.Success, $"La fine di {firma} non e' piu' riconoscibile");

        return codice.Substring(inizio, fine.Index + fine.Length);
    }

    private static string AperturaDelleImpostazioni()
        => Corpo("MainWindow.xaml.cs", "private void OpenSettings(");

    // -----------------------------------------------------------------------
    // Una finestra sola, da qualunque parte la si apra
    // -----------------------------------------------------------------------

    [Fact]
    public void IlPannelloSiCostruisceSoltantoDaOpenSettings()
    {
        // Le impostazioni si aprono dal tasto e dal pulsante della postazione, dal menu
        // dell'area di notifica, dal comando della diagnostica e dalla finestra degli
        // account. Se una di queste strade costruisse il pannello per conto suo, non
        // passerebbe dal registro delle finestre: due pannelli aperti si salverebbero a
        // vicenda la configurazione addosso.
        var cartella = Path.GetDirectoryName(PercorsoApp())!;

        var costruzioni = Directory.EnumerateFiles(cartella, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Sum(f => Regex.Matches(File.ReadAllText(f), @"new SettingsWindow\(|GetRequiredService<SettingsWindow>").Count);

        Assert.Equal(1, costruzioni);
        Assert.Contains("GetRequiredService<SettingsWindow>", AperturaDelleImpostazioni(), StringComparison.Ordinal);
    }

    private static string PercorsoApp()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidato = Path.Combine(directory.FullName, "src", "BlindPhone.App", "MainWindow.xaml.cs");
            if (File.Exists(candidato)) return candidato;

            directory = directory.Parent;
        }

        throw new FileNotFoundException("MainWindow.xaml.cs non trovato");
    }

    [Fact]
    public void LeQuattroStradePassanoTutteDaOpenSettings()
    {
        var principale = Sorgente("MainWindow.xaml.cs");

        // Area di notifica, diagnostica, finestra degli account.
        Assert.Contains("OpenSettings();", Corpo("MainWindow.xaml.cs", "private void OpenSettingsFromTray("), StringComparison.Ordinal);
        Assert.Contains("OpenSettings(diagnostics: true);", principale, StringComparison.Ordinal);
        Assert.Contains("if (window.OpenSettingsRequested) OpenSettings();", principale, StringComparison.Ordinal);
    }

    [Fact]
    public void LaPasswordDelCriterioSiChiedeSoloAllaPrimaApertura()
    {
        // Riportare avanti un pannello gia' aperto non apre niente di nuovo: la password
        // l'ha gia' avuta, e la finestra e' raggiungibile anche con ALT+TAB.
        var apertura = AperturaDelleImpostazioni();

        var controllo = apertura.IndexOf("FinestreNonModali.Aperta<SettingsWindow>() is null", StringComparison.Ordinal);
        var sblocco = apertura.IndexOf("new UnlockSettingsWindow(", StringComparison.Ordinal);

        Assert.True(controllo >= 0, "Lo sblocco non guarda piu' se il pannello e' gia' aperto");
        Assert.True(sblocco > controllo, "Lo sblocco si chiede prima di guardare se il pannello e' gia' aperto");
    }

    [Fact]
    public void LaDiagnosticaArrivaAncheAlPannelloGiaAperto()
    {
        // ShowDiagnostics sta nella preparazione, il terzo argomento di MostraOAttiva,
        // che vale anche quando la finestra esiste gia'. Chiamata prima, come quando il
        // pannello era modale, varrebbe solo per un pannello nuovo: il comando della
        // diagnostica riporterebbe avanti il pannello sulla scheda dove l'operatore
        // l'aveva lasciato.
        var apertura = AperturaDelleImpostazioni();

        var mostra = apertura.IndexOf("MostraOAttiva(", StringComparison.Ordinal);
        var diagnostica = apertura.IndexOf("ShowDiagnostics()", StringComparison.Ordinal);

        Assert.True(mostra >= 0);
        Assert.True(diagnostica > mostra, "La diagnostica non si prepara piu' dentro MostraOAttiva");
    }

    [Fact]
    public void LeColonneDellaRubricaSiRileggonoAllaChiusuraDelPannello()
    {
        // Da modale si rileggevano al ritorno da ShowDialog. Show torna subito, prima
        // che l'operatore abbia importato niente: senza l'evento Closed un reparto
        // appena importato comparirebbe solo al riavvio. Tranne quando a chiudere il
        // pannello e' lo spegnimento della postazione: non c'e' piu' niente da rileggere.
        var apertura = AperturaDelleImpostazioni();

        Assert.Matches(@"Closed \+= \(_, _\) =>\s*\{\s*if \(!_chiusa\) _ = RefreshSuggestionColumnsAsync\(\);", apertura);
    }

    [Fact]
    public void LaGuidaDalPannelloEQuellaDiTuttoIlProgramma()
    {
        // F1 dalle impostazioni apriva una seconda guida, modale, che bloccava il
        // pannello di cui spiegava i campi. Adesso e' la stessa delle altre finestre.
        var tasti = Corpo("SettingsWindow.xaml.cs", "private void OnWindowPreviewKeyDown(");

        Assert.Contains("FinestreNonModali.MostraOAttiva", tasti, StringComparison.Ordinal);
        Assert.Contains("finestra.ShowTopic(topic)", tasti, StringComparison.Ordinal);
        Assert.DoesNotContain("ShowDialog", tasti, StringComparison.Ordinal);
    }

    // -----------------------------------------------------------------------
    // Chiusura
    // -----------------------------------------------------------------------

    [Fact]
    public void IlPannelloSiChiudeConCloseENonConDialogResult()
    {
        // Su una finestra aperta con Show, impostare DialogResult solleva
        // InvalidOperationException: Salva e Annulla avrebbero rotto il pannello
        // proprio nel momento di chiuderlo.
        var codice = Sorgente("SettingsWindow.xaml.cs");

        Assert.DoesNotMatch(@"(?<![\w.])DialogResult\s*=(?!=)", codice);
        Assert.Contains("Close();", Corpo("SettingsWindow.xaml.cs", "private void OnSaveClick("), StringComparison.Ordinal);
        Assert.Contains("Close();", Corpo("SettingsWindow.xaml.cs", "private void OnCancelClick("), StringComparison.Ordinal);
    }

    [Fact]
    public void LeProveDelPannelloSiTolgonoComunqueSiChiuda()
    {
        // Il guadagno del microfono e il livello del registro valgono mentre li si
        // cambia. Chiudendo senza salvare tornano com'erano, e non solo con Annulla:
        // la X, ALT+F4 e la chiusura della postazione non passano da li'.
        var codice = Sorgente("SettingsWindow.xaml.cs");

        Assert.Contains("Closed += (_, _) => RestoreMicGainPreview();", codice, StringComparison.Ordinal);
        Assert.Contains("Closed += (_, _) => RestoreLogLevelIfNotSaved();", codice, StringComparison.Ordinal);

        // Annulla non lo fa piu' per conto suo: lo farebbe due volte, e la X mai.
        Assert.DoesNotContain("_logSwitch.Minimum =", Corpo("SettingsWindow.xaml.cs", "private void OnCancelClick("), StringComparison.Ordinal);

        // Dopo Salva il livello scelto e' quello salvato, e non va riportato indietro.
        var salva = Corpo("SettingsWindow.xaml.cs", "private void OnSaveClick(");
        var salvato = salva.IndexOf("_salvato = true;", StringComparison.Ordinal);

        Assert.True(salvato >= 0, "Salva non segna piu' il salvataggio riuscito");
        Assert.True(salvato < salva.LastIndexOf("Close();", StringComparison.Ordinal), "Il salvataggio si segna dopo la chiusura");
        Assert.Contains("if (_salvato", Corpo("SettingsWindow.xaml.cs", "private void RestoreLogLevelIfNotSaved("), StringComparison.Ordinal);
    }

    // -----------------------------------------------------------------------
    // La configurazione scritta da altre finestre mentre il pannello e' aperto
    // -----------------------------------------------------------------------

    [Fact]
    public void IlSalvataggioParteDallaConfigurazioneDelMomento()
    {
        // La deviazione delle chiamate scrive ForwardedAccountIds dalla postazione,
        // anche con il pannello aperto. Il pannello non ha quel campo e compone il
        // salvataggio dalla configurazione letta quando si preme Salva, non da una
        // copia presa all'apertura: la deviazione resta com'e'.
        var salva = Corpo("SettingsWindow.xaml.cs", "private void OnSaveClick(");

        Assert.Contains("var current = _settingsService.Current;", salva, StringComparison.Ordinal);
        Assert.Contains("var updated = current with", salva, StringComparison.Ordinal);
        Assert.DoesNotContain("ForwardedAccountIds", Sorgente("SettingsWindow.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void ConLeImpostazioniAperteLAccountAllAvvioNonSiCambiaDaFuori()
    {
        // Il pannello tiene una copia degli account, con il predefinito, e al
        // salvataggio la riscrive: un predefinito cambiato dalla finestra degli account
        // tornerebbe quello di prima al primo Salva. Si rifiuta, e si dice dove farlo.
        using var banco = new Banco(impostazioniAperte: true);

        var esito = banco.Cambio.SetDefault("b");

        Assert.False(esito.Success);
        Assert.Contains("impostazioni sono aperte", esito.Message, StringComparison.Ordinal);
        Assert.Contains("scheda Account SIP", esito.Message, StringComparison.Ordinal);
        Assert.Equal("a", banco.Impostazioni.Current.DefaultSipAccountId);
        Assert.Equal("a", banco.Impostazioni.Load().DefaultSipAccountId);
    }

    [Fact]
    public void ConLeImpostazioniChiuseLAccountAllAvvioSiCambia()
    {
        using var banco = new Banco(impostazioniAperte: false);

        var esito = banco.Cambio.SetDefault("b");

        Assert.True(esito.Success);
        Assert.Equal("b", banco.Impostazioni.Current.DefaultSipAccountId);
    }

    [Fact]
    public async Task ConLeImpostazioniAperteSiPuoComunqueAttivareUnAltroAccount()
    {
        // Attivare cambia il motore e non scrive la configurazione: il salvataggio del
        // pannello ricostruisce il motore sull'account in uso, non su quello
        // predefinito. Rifiutarlo toglierebbe un gesto di lavoro senza proteggere
        // niente.
        using var banco = new Banco(impostazioniAperte: true);

        var esito = await banco.Cambio.SwitchToAsync("b");

        Assert.True(esito.Success, esito.Message);
        Assert.Equal("b", banco.Cambio.ActiveAccountId);
        Assert.Equal("a", banco.Impostazioni.Current.DefaultSipAccountId);
    }

    [Fact]
    public void IlServizioDegliAccountSaDelPannelloAperto()
    {
        // Il servizio non conosce le finestre: glielo dice chi lo costruisce, con il
        // registro da cui il pannello si apre.
        var applicazione = Sorgente("App.xaml.cs");
        var costruzione = applicazione.IndexOf("new SipAccountSwitcher(", StringComparison.Ordinal);

        Assert.True(costruzione >= 0);

        var argomenti = applicazione[costruzione..applicazione.IndexOf(");", costruzione, StringComparison.Ordinal)];

        Assert.Contains("FinestreNonModali.Aperta<SettingsWindow>() is not null", argomenti, StringComparison.Ordinal);
    }

    /// <summary>
    /// Il servizio vero degli account, su una configurazione temporanea con due
    /// account e un motore simulato.
    /// </summary>
    private sealed class Banco : IDisposable
    {
        public Banco(bool impostazioniAperte)
        {
            Impostazioni = SettingsService.CreateTemporary(nameof(ImpostazioniNonModaliTests));

            Impostazioni.Save(new AppSettings
            {
                SipAccounts =
                [
                    new SipSettings { Id = "a", Name = "Ente", Username = "200", Domain = "pbx.invalid" },
                    new SipSettings { Id = "b", Name = "Secondo ente", Username = "201", Domain = "pbx.invalid" },
                ],
                DefaultSipAccountId = "a",
            });

            var annunci = new Annunci();

            // Il motore simulato non apre nessuna connessione, e non e' avviato: il
            // cambio lo sostituisce senza registrarsi presso nessun centralino.
            Motore = new SwitchableTelephonyEngine(
                _ => new FakeTelephonyEngine(),
                App.App.BuildAccountOptions(Impostazioni.Current.SipAccounts[0], Impostazioni));

            Chiamate = new CallSessionManager(Motore, annunci, new CallAnnouncementMapper(), new AnnouncementContext());

            Cambio = new SipAccountSwitcher(
                Impostazioni,
                Motore,
                Chiamate,
                annunci,
                NullLogger<SipAccountSwitcher>.Instance,
                () => impostazioniAperte);
        }

        public SettingsService Impostazioni { get; }

        public SwitchableTelephonyEngine Motore { get; }

        public CallSessionManager Chiamate { get; }

        public SipAccountSwitcher Cambio { get; }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Impostazioni.DataDirectory)) Directory.Delete(Impostazioni.DataDirectory, recursive: true);
            }
            catch (IOException)
            {
                // Cartella temporanea trattenuta da un altro processo: non e' il
                // soggetto della prova.
            }
        }
    }

    /// <summary>Raccoglie gli annunci invece di pronunciarli.</summary>
    private sealed class Annunci : IAnnouncer
    {
        private readonly List<Announcement> _detti = [];

        public IReadOnlyList<Announcement> History => _detti;

        public void Announce(Announcement announcement) => _detti.Add(announcement);

        public void PlayEarcon(EarconKind earcon)
        {
        }

        public void Silence()
        {
        }

        public void RepeatLast()
        {
        }
    }
}
