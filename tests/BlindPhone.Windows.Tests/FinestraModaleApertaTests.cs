using System.Windows;
using System.Windows.Threading;
using BlindPhone.App;
using Xunit;

using Candidata = BlindPhone.App.FinestraModaleAperta.Candidata<string>;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Verifica che, con una finestra modale aperta, la postazione non porti avanti la
/// finestra principale disabilitata ma la modale.
/// </summary>
/// <remarks>
/// <para>
/// <b>Il difetto.</b> CONTROL+MAIUSC+B e la chiamata entrante chiamavano <c>Activate</c>
/// sulla principale senza guardare se una finestra modale la teneva disabilitata. Misurato:
/// <c>Activate</c> riesce anche su una finestra disabilitata, e il primo piano va a una
/// finestra che non accetta tasti. Lo screen reader legge il nome della postazione,
/// l'operatore preme F2 e non succede niente (docs/ANALISI-FINESTRE-E-FOCUS.md, §6 C).
/// </para>
/// <para>
/// <b>La scelta della modale</b> era «l'ultima finestra visibile diversa dalla
/// principale»: con la rubrica aperta dal suo tasto globale mentre le impostazioni erano
/// aperte, era la rubrica. Ora è l'ultima visibile e abilitata, preferendo quelle con una
/// proprietaria, come sono tutti i dialoghi modali di BlindPhone.
/// </para>
/// <para>
/// Le prove sulla scelta usano una funzione pura. Quelle sul comportamento aprono un
/// dialogo vero con <c>ShowDialog</c>, perché la regola poggia su che cosa WPF disabilita e
/// che cosa no, e quello va misurato e non supposto.
/// </para>
/// </remarks>
[Collection(FinestreVereSulloSchermo.Nome)]
public sealed class FinestraModaleApertaTests
{
    private static Candidata Finestra(string nome, bool visibile = true, bool abilitata = true, bool proprietaria = false)
        => new(nome, visibile, abilitata, proprietaria);

    // -----------------------------------------------------------------------
    // La scelta
    // -----------------------------------------------------------------------

    [Fact]
    public void SenzaFinestreNonCeNessunaModale()
        => Assert.Null(FinestraModaleAperta.Scegli<string>([]));

    [Fact]
    public void LaModaleSolaVieneScelta()
        => Assert.Equal("Impostazioni", FinestraModaleAperta.Scegli([Finestra("Impostazioni", proprietaria: true)]));

    [Fact]
    public void UnaFinestraApertaPrimaDelDialogoEDisabilitataENonVieneScelta()
    {
        // La rubrica era aperta quando sono state aperte le impostazioni: ShowDialog l'ha
        // disabilitata insieme alla principale.
        var scelta = FinestraModaleAperta.Scegli(
        [
            Finestra("Rubrica", abilitata: false),
            Finestra("Impostazioni", proprietaria: true),
        ]);

        Assert.Equal("Impostazioni", scelta);
    }

    [Fact]
    public void UnaFinestraApertaDopoIlDialogoNonPrendeIlSuoPosto()
    {
        // Il caso che la vecchia regola sbagliava: la rubrica aperta con il tasto globale
        // mentre le impostazioni erano aperte e' l'ultima, e' visibile, ed e' abilitata,
        // perche' ShowDialog disabilita solo le finestre che ci sono gia'. Dire
        // all'operatore di chiudere la rubrica per tornare alla postazione sarebbe falso.
        var scelta = FinestraModaleAperta.Scegli(
        [
            Finestra("Impostazioni", proprietaria: true),
            Finestra("Rubrica"),
            Finestra("Guida"),
        ]);

        Assert.Equal("Impostazioni", scelta);
    }

    [Fact]
    public void ConDueDialoghiAnnidatiVieneSceltoQuelloInterno()
    {
        // La cattura di una combinazione aperta dalle impostazioni: il dialogo interno ha
        // disabilitato anche quello esterno.
        var scelta = FinestraModaleAperta.Scegli(
        [
            Finestra("Impostazioni", abilitata: false, proprietaria: true),
            Finestra("Assegna una combinazione", proprietaria: true),
        ]);

        Assert.Equal("Assegna una combinazione", scelta);
    }

    [Fact]
    public void LeFinestreNascosteNonContano()
    {
        var scelta = FinestraModaleAperta.Scegli(
        [
            Finestra("Impostazioni", proprietaria: true),
            Finestra("Aggiornamento", visibile: false, proprietaria: true),
        ]);

        Assert.Equal("Impostazioni", scelta);
    }

    [Fact]
    public void SenzaProprietarieVinceLUltimaAbilitata()
    {
        // Un dialogo senza proprietaria non dovrebbe esserci, ma se c'e' la scelta resta
        // ragionevole: l'ultima finestra che accetta tasti.
        var scelta = FinestraModaleAperta.Scegli(
        [
            Finestra("Rubrica", abilitata: false),
            Finestra("Certificato"),
        ]);

        Assert.Equal("Certificato", scelta);
    }

    [Fact]
    public void SeNessunaAccettaTastiNonCeNessunaModale()
    {
        var scelta = FinestraModaleAperta.Scegli(
        [
            Finestra("Rubrica", abilitata: false),
            Finestra("Impostazioni", abilitata: false, proprietaria: true),
        ]);

        Assert.Null(scelta);
    }

    // -----------------------------------------------------------------------
    // Con un dialogo vero
    // -----------------------------------------------------------------------

    /// <summary>
    /// Una finestra semplice, senza bordi e senza rubare il primo piano.
    /// </summary>
    /// <remarks>
    /// <c>ShowInTaskbar</c> è falso di proposito, ed è il caso più insidioso: WPF dà a
    /// queste finestre una proprietaria nascosta per toglierle dalla barra. La scelta della
    /// modale deve guardare la proprietaria dichiarata, non quella che vede Windows; con la
    /// seconda la rubrica aperta dopo il dialogo risultava di proprietà, e vinceva lei.
    /// </remarks>
    private static Window Nuova(string titolo)
        => new()
        {
            Title = titolo,
            Width = 240,
            Height = 160,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = 40,
            Top = 40,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
        };

    /// <summary>
    /// Apre <paramref name="dialogo"/> con <c>ShowDialog</c>, esegue la misura mentre è
    /// aperto e lo chiude.
    /// </summary>
    /// <remarks>
    /// La chiusura sta nel <c>finally</c>: se la misura fallisce il dialogo si chiude lo
    /// stesso, e la prova riporta l'errore invece di restare appesa.
    /// </remarks>
    private static void ConDialogoAperto(Window dialogo, Action misura)
    {
        dialogo.Loaded += (_, _) => dialogo.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            try { misura(); }
            finally { dialogo.Close(); }
        });

        dialogo.ShowDialog();
    }

    private static void InSta(Action azione)
    {
        Exception? errore = null;

        var thread = new Thread(() =>
        {
            try { azione(); }
            catch (Exception ex) { errore = ex; }
        });

        // In sottofondo: se la prova restasse appesa, non deve tenere vivo il processo
        // delle prove dopo lo scadere del tempo.
        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        if (!thread.Join(TimeSpan.FromSeconds(60)))
        {
            throw new TimeoutException("La prova con il dialogo non e' terminata");
        }

        if (errore is not null) throw new InvalidOperationException("Errore nel thread STA", errore);
    }

    [Fact]
    public void ConUnDialogoApertoLaPostazioneEBloccataEVieneAvantiIlDialogo()
    {
        // Si confrontano i titoli, letti sul thread delle finestre: le finestre non si
        // possono toccare da qui.
        const string NessunaMisura = "(non misurato)";

        string? bloccante = NessunaMisura;
        string? trovata = NessunaMisura;
        string? bloccanteDopo = NessunaMisura;

        InSta(() =>
        {
            var principale = Nuova("Principale di prova");
            var prima = Nuova("Rubrica aperta prima");
            Window? dopo = null;

            // La proprietaria si dichiara solo dopo averla mostrata: WPF lo pretende.
            principale.Show();
            prima.Show();

            var dialogo = Nuova("Dialogo di prova");
            dialogo.Owner = principale;

            try
            {
                ConDialogoAperto(dialogo, () =>
                {
                    // Aperta mentre il dialogo e' aperto, come la rubrica dal tasto globale.
                    dopo = Nuova("Rubrica aperta dopo");
                    dopo.Show();

                    Window[] tutte = [principale, prima, dialogo, dopo];

                    bloccante = Titolo(FinestraModaleAperta.CheBloccaLaPostazione(principale, tutte));
                    trovata = Titolo(FinestraModaleAperta.Trova(principale, tutte));
                });

                // Chiuso il dialogo la postazione torna libera, e non c'e' niente da portare
                // avanti al suo posto.
                Window[] restano = dopo is null ? [principale, prima] : [principale, prima, dopo];
                bloccanteDopo = Titolo(FinestraModaleAperta.CheBloccaLaPostazione(principale, restano));
            }
            finally
            {
                dopo?.Close();
                prima.Close();
                principale.Close();
            }
        });

        Assert.Equal("Dialogo di prova", bloccante);
        Assert.Equal("Dialogo di prova", trovata);
        Assert.Null(bloccanteDopo);
    }

    [Fact]
    public void ConLaPrincipaleRipostaIlDialogoNonLaBlocca()
    {
        // Le impostazioni aperte dall'area di notifica, con la postazione riposta:
        // ShowDialog disabilita solo le finestre visibili, e la principale resta abilitata.
        // Riaperta, accetta i tasti: portare avanti il dialogo al suo posto toglierebbe
        // all'operatore una postazione che funziona, per esempio mentre squilla.
        const string NessunaMisura = "(non misurato)";

        string? bloccante = NessunaMisura;
        string? trovata = NessunaMisura;

        InSta(() =>
        {
            var principale = Nuova("Principale di prova");

            principale.Show();

            var dialogo = Nuova("Dialogo di prova");
            dialogo.Owner = principale;

            principale.Hide();

            try
            {
                ConDialogoAperto(dialogo, () =>
                {
                    // Come fa RestoreWindow: prima si mostra la principale, poi si guarda.
                    principale.Show();

                    Window[] tutte = [principale, dialogo];

                    bloccante = Titolo(FinestraModaleAperta.CheBloccaLaPostazione(principale, tutte));
                    trovata = Titolo(FinestraModaleAperta.Trova(principale, tutte));
                });
            }
            finally
            {
                principale.Close();
            }
        });

        Assert.Null(bloccante);

        // Il dialogo pero' c'e', e chi deve evitare di aprirne un secondo lo trova.
        Assert.Equal("Dialogo di prova", trovata);
    }

    [Fact]
    public void SenzaDialogoNonCeNessunaModale()
    {
        string? trovata = "(non misurato)";

        InSta(() =>
        {
            var principale = Nuova("Principale di prova");
            var rubrica = Nuova("Rubrica di prova");

            principale.Show();
            rubrica.Show();

            try
            {
                trovata = Titolo(FinestraModaleAperta.Trova(principale, [principale, rubrica]));
            }
            finally
            {
                rubrica.Close();
                principale.Close();
            }
        });

        Assert.Null(trovata);
    }

    private static string? Titolo(Window? finestra) => finestra?.Title;

    // -----------------------------------------------------------------------
    // I chiamanti
    // -----------------------------------------------------------------------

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

    private static string Corpo(string codice, string firma)
    {
        var inizio = codice.IndexOf(firma, StringComparison.Ordinal);
        Assert.True(inizio >= 0, $"Non trovato: {firma}");

        var fine = codice.IndexOf("\n    private ", inizio + firma.Length, StringComparison.Ordinal);
        return fine < 0 ? codice[inizio..] : codice[inizio..fine];
    }

    [Fact]
    public void RestoreWindowGuardaLaModalePrimaDiAttivareLaPrincipale()
    {
        // Tutti i chiamanti passano da qui: CONTROL+MAIUSC+B, l'area di notifica, il
        // secondo avvio, la chiamata entrante, il link di chiamata. Il controllo deve
        // venire prima di Activate, che altrimenti darebbe il primo piano alla principale
        // disabilitata.
        var corpo = Corpo(Sorgente("MainWindow.xaml.cs"), "private bool RestoreWindow(string? reason, out Window? modale)");

        var controllo = corpo.IndexOf("FinestraModaleAperta.CheBloccaLaPostazione(this)", StringComparison.Ordinal);
        var attivazione = corpo.IndexOf("Activate();", StringComparison.Ordinal);

        Assert.True(controllo > 0, "RestoreWindow non controlla piu' la finestra modale");
        Assert.True(attivazione > controllo, "La modale va cercata prima di attivare la principale");
        Assert.Contains("AvvisoFinestraModale.PerLaPostazione", corpo, StringComparison.Ordinal);
    }

    [Fact]
    public void LaFormaSenzaModalePassaDallaFormaCheLaGuarda()
    {
        var codice = Sorgente("MainWindow.xaml.cs");

        Assert.Contains(
            "private bool RestoreWindow(string? reason) => RestoreWindow(reason, out _);",
            codice,
            StringComparison.Ordinal);
    }

    [Fact]
    public void LaChiamataEntranteDiceQualeFinestraEApertaEComeRispondere()
    {
        var codice = Sorgente("MainWindow.xaml.cs");

        Assert.Contains("if (!RestoreWindow(null, out var modale))", codice, StringComparison.Ordinal);
        Assert.Contains("if (modale is not null) AnnunciaFinestraModaleAllaChiamata(modale);", codice, StringComparison.Ordinal);
        Assert.Contains("AvvisoFinestraModale.AllaChiamataEntrante(modale.Title, _hotkeys)", codice, StringComparison.Ordinal);
    }

    [Fact]
    public void IlMenuDellAreaDiNotificaUsaLaStessaRicerca()
    {
        // Una ricerca sola: se la regola cambia, cambia per tutti.
        var corpo = Corpo(Sorgente("MainWindow.xaml.cs"), "private bool BringOpenDialogForward()");

        Assert.Contains("FinestraModaleAperta.Trova(this)", corpo, StringComparison.Ordinal);
        Assert.DoesNotContain("LastOrDefault", corpo, StringComparison.Ordinal);
    }
}
