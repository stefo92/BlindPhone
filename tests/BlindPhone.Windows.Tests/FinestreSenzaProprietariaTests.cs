using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using BlindPhone.App;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Le prove che mostrano finestre vere: una alla volta, mai in parallelo con altre.
/// </summary>
/// <remarks>
/// Il registro di <c>FinestreNonModali</c> è statico e vive su un thread solo: due prove
/// che lo usassero insieme da due thread si scambierebbero finestre che non possono
/// toccare. E una finestra modale che compare mentre un'altra prova misura posizioni
/// renderebbe le misure di quella prova difficili da leggere.
/// </remarks>
[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class FinestreVereSulloSchermo
{
    /// <summary>Nome della raccolta.</summary>
    public const string Nome = "Finestre vere sullo schermo";
}

/// <summary>
/// Verifica che le finestre di lavoro si aprano senza proprietaria, si chiudano con la
/// postazione e compaiano dentro lo schermo.
/// </summary>
/// <remarks>
/// <para>
/// <b>Il difetto che queste prove impediscono di far tornare.</b> Rubrica, guida, ultime
/// chiamate e messaggi avevano come proprietaria la finestra principale. Per Windows una
/// finestra e quelle di sua proprietà sono un gruppo, e scegliere la principale con
/// ALT+TAB riporta il fuoco alla finestra del gruppo usata per ultima: dalla rubrica,
/// ALT+TAB non tornava mai alla postazione. Misurato con finestre WPF costruite apposta e
/// NVDA attivo; senza proprietaria va e torna (docs/ANALISI-FINESTRE-E-FOCUS.md, §3).
/// </para>
/// <para>
/// <b>Che cosa la proprietaria faceva, e va fatto ora a mano.</b> Chiudeva le finestre
/// con la principale: senza, una rubrica rimasta aperta terrebbe vivo il processo con il
/// telefono già fermo. E le centrava sulla principale.
/// </para>
/// <para>
/// Le prove sul comportamento aprono finestre WPF semplici, senza attivarle, su un thread
/// STA: la regola da difendere è che cosa <c>FinestreNonModali</c> fa a una finestra
/// qualunque, non come è fatta la rubrica.
/// </para>
/// </remarks>
[Collection(FinestreVereSulloSchermo.Nome)]
public sealed class FinestreSenzaProprietariaTests
{
    /// <summary>Un tipo di finestra solo per queste prove: il registro tiene una finestra per tipo.</summary>
    private sealed class FinestraDiProva : Window
    {
    }

    /// <summary>Un secondo tipo, per avere due finestre di lavoro aperte insieme.</summary>
    private sealed class AltraFinestraDiProva : Window
    {
    }

    private const uint GwOwner = 4;

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hWnd, uint cmd);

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
            throw new TimeoutException("La prova con le finestre non e' terminata");
        }

        if (errore is not null) throw new InvalidOperationException("Errore nel thread STA", errore);
    }

    /// <summary>
    /// Una finestra come le finestre di lavoro vere: nella barra delle applicazioni, ma
    /// senza bordi e senza rubare il primo piano a chi sta lavorando mentre le prove girano.
    /// </summary>
    private static T Nuova<T>(string titolo, double sinistra = 0, double alto = 0, double larghezza = 300, double altezza = 200)
        where T : Window, new()
        => new()
        {
            Title = titolo,
            Left = sinistra,
            Top = alto,
            Width = larghezza,
            Height = altezza,
            WindowStartupLocation = WindowStartupLocation.Manual,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = true,
            ShowActivated = false,
        };

    private static nint Handle(Window finestra) => new WindowInteropHelper(finestra).Handle;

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

    /// <summary>Il corpo di un metodo, dalla firma alla firma del membro dopo.</summary>
    private static string Corpo(string codice, string firma)
    {
        var inizio = codice.IndexOf(firma, StringComparison.Ordinal);
        Assert.True(inizio >= 0, $"Non trovato: {firma}");

        var fine = codice.IndexOf("\n    private ", inizio + firma.Length, StringComparison.Ordinal);
        return fine < 0 ? codice[inizio..] : codice[inizio..fine];
    }

    // -----------------------------------------------------------------------
    // Nessuna proprietaria
    // -----------------------------------------------------------------------

    [Fact]
    public void LeFinestreDiLavoroSiApronoSenzaProprietaria()
    {
        InSta(() =>
        {
            var principale = Nuova<Window>("Principale di prova", 100, 100, 600, 400);
            principale.Show();

            try
            {
                var aperta = FinestreNonModali.MostraOAttiva(
                    () => Nuova<FinestraDiProva>("Rubrica di prova"), principale);

                // Tutte e due le strade: quella di WPF e quella di Windows. La seconda e'
                // quella che decide ALT+TAB, ed e' quella che WPF imposta di nascosto se
                // qualcuno dichiara la proprietaria per un'altra via.
                Assert.Null(aperta.Owner);
                Assert.Equal(nint.Zero, GetWindow(Handle(aperta), GwOwner));
            }
            finally
            {
                FinestreNonModali.ChiudiTutte();
                principale.Close();
            }
        });
    }

    [Fact]
    public void FinestreNonModaliNonImpostaLaProprietaria()
    {
        // Rinforzo della prova sul comportamento: una riga che tornasse a scrivere Owner
        // la si vede qui anche se un giorno la finestra di prova cambiasse.
        var codice = Sorgente("FinestreNonModali.cs");

        Assert.DoesNotContain(".Owner =", codice, StringComparison.Ordinal);
        Assert.Contains("PosizioneDellaFinestra.Centra(finestra, riferimento);", codice, StringComparison.Ordinal);
    }

    [Fact]
    public void LeConversazioniSiApronoSenzaProprietaria()
    {
        // Costruire una conversazione vera richiede il servizio dei messaggi e la rubrica:
        // qui basta il sorgente, perche' la regola e' l'assenza di una riga.
        var codice = Sorgente("FinestreDeiMessaggi.cs");

        Assert.DoesNotContain(".Owner =", codice, StringComparison.Ordinal);
        Assert.Contains("PosizioneDellaFinestra.Centra(finestra,", codice, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ContactsWindow.xaml.cs")]
    [InlineData("CallHistoryWindow.xaml.cs")]
    [InlineData("MessagesWindow.xaml.cs")]
    [InlineData("ChatWindow.xaml.cs")]
    [InlineData("SettingsWindow.xaml.cs")]
    public void LaGuidaApertaDaUnaFinestraDiLavoroSiCentraSuDiLei(string file)
    {
        // Prima si passava «Owner ?? this», cioe' la principale come proprietaria. Ora la
        // finestra che apre la guida serve solo a deciderne la posizione.
        var codice = Sorgente(file);

        Assert.DoesNotContain("Owner ?? this", codice, StringComparison.Ordinal);
    }

    // -----------------------------------------------------------------------
    // Chiusura con la postazione
    // -----------------------------------------------------------------------

    [Fact]
    public void ChiudiTutteChiudeLeFinestreDiLavoroELeDimentica()
    {
        InSta(() =>
        {
            var principale = Nuova<Window>("Principale di prova", 100, 100, 600, 400);
            principale.Show();

            try
            {
                var rubrica = FinestreNonModali.MostraOAttiva(
                    () => Nuova<FinestraDiProva>("Rubrica di prova"), principale);
                var guida = FinestreNonModali.MostraOAttiva(
                    () => Nuova<AltraFinestraDiProva>("Guida di prova"), principale);

                var chiuse = 0;
                rubrica.Closed += (_, _) => chiuse++;
                guida.Closed += (_, _) => chiuse++;

                FinestreNonModali.ChiudiTutte();

                Assert.Equal(2, chiuse);
                Assert.False(rubrica.IsVisible);
                Assert.False(guida.IsVisible);

                // La principale non e' fra quelle da chiudere: e' lei che chiama.
                Assert.True(principale.IsVisible);

                // Il registro e' vuoto: la pressione successiva costruisce una finestra
                // nuova invece di provare a riattivare quella chiusa, che solleverebbe
                // un'eccezione.
                var riaperta = FinestreNonModali.MostraOAttiva(
                    () => Nuova<FinestraDiProva>("Rubrica di prova"), principale);

                Assert.NotSame(rubrica, riaperta);
                Assert.True(riaperta.IsVisible);
            }
            finally
            {
                FinestreNonModali.ChiudiTutte();
                principale.Close();
            }
        });
    }

    [Fact]
    public void ChiudiTutteSenzaFinestreAperteNonFaNiente()
    {
        // La principale la chiama a ogni chiusura, anche quando l'operatore non ha aperto
        // niente: non deve sollevare eccezioni proprio mentre il programma si spegne.
        InSta(FinestreNonModali.ChiudiTutte);
    }

    [Fact]
    public void LaPostazioneChiudeLeFinestreDiLavoroQuandoSiChiudeDavvero()
    {
        var codice = Sorgente("MainWindow.xaml.cs");
        var chiusura = Corpo(codice, "private async void OnClosed(");

        Assert.Contains("FinestreNonModali.ChiudiTutte();", chiusura, StringComparison.Ordinal);
        Assert.Contains("_chats?.ChiudiTutte();", chiusura, StringComparison.Ordinal);

        // Prima di fermare il telefono: le finestre di lavoro non devono restare aperte su
        // un motore gia' spento, nemmeno per un attimo.
        Assert.True(
            chiusura.IndexOf("ChiudiTutte", StringComparison.Ordinal)
                < chiusura.IndexOf("_telephony.StopAsync", StringComparison.Ordinal),
            "Le finestre di lavoro vanno chiuse prima di fermare il motore telefonico");
    }

    [Theory]
    [InlineData("private void HideToTray()")]
    [InlineData("private void OnClosing(")]
    public void RiporreLaPostazioneLasciaAperteLeFinestreDiLavoro(string firma)
    {
        // Riposta nell'area di notifica la postazione resta in servizio: la rubrica o la
        // guida che l'operatore stava consultando devono restare dove sono, e in ALT+TAB.
        var codice = Sorgente("MainWindow.xaml.cs");

        Assert.DoesNotContain("ChiudiTutte", Corpo(codice, firma), StringComparison.Ordinal);
    }

    // -----------------------------------------------------------------------
    // Posizione
    // -----------------------------------------------------------------------

    [Fact]
    public void LaNuovaFinestraSiCentraSullaFinestraDaCuiSiApre()
    {
        InSta(() =>
        {
            var area = SystemParameters.WorkArea;
            var principale = Nuova<Window>("Principale di prova", area.Left + 100, area.Top + 100, 600, 400);
            principale.Show();

            try
            {
                var aperta = FinestreNonModali.MostraOAttiva(
                    () => Nuova<FinestraDiProva>("Rubrica di prova", larghezza: 300, altezza: 200), principale);

                // Centro della principale: (sinistra + 300, alto + 200). La nuova, larga 300
                // e alta 200, ci sta sopra con l'angolo a meta' di quelle misure.
                Assert.Equal(area.Left + 250, aperta.Left, 1.0);
                Assert.Equal(area.Top + 200, aperta.Top, 1.0);
                Assert.Equal(300, aperta.Width, 0.5);
                Assert.Equal(200, aperta.Height, 0.5);
            }
            finally
            {
                FinestreNonModali.ChiudiTutte();
                principale.Close();
            }
        });
    }

    [Fact]
    public void LaNuovaFinestraNonEsceDallAreaDiLavoro()
    {
        InSta(() =>
        {
            // La principale sporge oltre l'angolo in basso a destra dello schermo
            // principale, ma ci sta per la maggior parte: e' quello lo schermo che conta.
            var area = SystemParameters.WorkArea;
            var principale = Nuova<Window>(
                "Principale di prova", area.Right - 400, area.Bottom - 250, 600, 400);
            principale.Show();

            try
            {
                var aperta = FinestreNonModali.MostraOAttiva(
                    () => Nuova<FinestraDiProva>("Rubrica di prova", larghezza: 300, altezza: 200), principale);

                // Centrata sarebbe uscita di 50 a destra e 50 in basso: resta appoggiata ai
                // bordi dell'area di lavoro, senza finire sotto la barra delle applicazioni.
                Assert.Equal(area.Right - 300, aperta.Left, 1.0);
                Assert.Equal(area.Bottom - 200, aperta.Top, 1.0);
                Assert.True(aperta.Left >= area.Left - 1 && aperta.Top >= area.Top - 1);
            }
            finally
            {
                FinestreNonModali.ChiudiTutte();
                principale.Close();
            }
        });
    }

    [Fact]
    public void ConLaPrincipaleRipostaLaNuovaFinestraVaAlCentroDelloSchermo()
    {
        InSta(() =>
        {
            var area = SystemParameters.WorkArea;
            var principale = Nuova<Window>("Principale di prova", area.Left + 10, area.Top + 10, 600, 400);
            principale.Show();
            principale.Hide();

            try
            {
                var aperta = FinestreNonModali.MostraOAttiva(
                    () => Nuova<FinestraDiProva>("Rubrica di prova", larghezza: 300, altezza: 200), principale);

                Assert.Equal(area.Left + (area.Width - 300) / 2, aperta.Left, 1.0);
                Assert.Equal(area.Top + (area.Height - 200) / 2, aperta.Top, 1.0);
            }
            finally
            {
                FinestreNonModali.ChiudiTutte();
                principale.Close();
            }
        });
    }

    /// <summary>
    /// Casi della funzione che decide il posto: area di lavoro, finestra di riferimento,
    /// grandezza voluta e minima, e il posto atteso.
    /// </summary>
    public static TheoryData<string, Rect, Rect?, Size, Size, Rect> Posti => new()
    {
        {
            "centrata sul riferimento",
            new Rect(0, 0, 1920, 1040), new Rect(100, 100, 600, 400), new Size(300, 200), default,
            new Rect(250, 200, 300, 200)
        },
        {
            "senza riferimento, al centro dell'area",
            new Rect(0, 0, 1920, 1040), null, new Size(300, 200), default,
            new Rect(810, 420, 300, 200)
        },
        {
            "riferimento oltre il bordo destro e quello in basso",
            new Rect(0, 0, 1920, 1040), new Rect(1800, 950, 600, 400), new Size(300, 200), default,
            new Rect(1620, 840, 300, 200)
        },
        {
            "riferimento oltre il bordo sinistro e quello in alto",
            new Rect(0, 0, 1920, 1040), new Rect(-500, -300, 600, 400), new Size(300, 200), default,
            new Rect(0, 0, 300, 200)
        },
        {
            "secondo schermo a sinistra, con coordinate negative, riferimento oltre il suo bordo",
            new Rect(-1280, 0, 1280, 984), new Rect(-1400, 500, 400, 300), new Size(300, 200), default,
            new Rect(-1280, 550, 300, 200)
        },
        {
            "piu' grande dell'area: si rimpicciolisce",
            new Rect(0, 0, 1024, 728), new Rect(100, 100, 600, 400), new Size(1200, 900), default,
            new Rect(0, 0, 1024, 728)
        },
        {
            "minima piu' grande dell'area: vince l'angolo in alto a sinistra",
            new Rect(0, 0, 800, 560), new Rect(100, 100, 600, 400), new Size(980, 700), new Size(900, 600),
            new Rect(0, 0, 900, 600)
        },
    };

    [Theory]
    [MemberData(nameof(Posti))]
    public void IlPostoRestaDentroLAreaDiLavoro(string caso, Rect area, Rect? riferimento, Size voluta, Size minima, Rect atteso)
    {
        var posto = PosizioneDellaFinestra.Calcola(area, riferimento, voluta, minima);

        Assert.True(atteso == posto, $"{caso}: atteso {atteso}, ottenuto {posto}");

        // La regola, oltre al caso: se ci sta, ci sta tutta; se non ci sta, si vede almeno
        // l'angolo con il titolo e il pulsante di chiusura.
        Assert.True(posto.Left >= area.Left && posto.Top >= area.Top, $"{caso}: angolo fuori dall'area");

        if (posto.Width <= area.Width && posto.Height <= area.Height)
        {
            Assert.True(area.Contains(posto), $"{caso}: la finestra esce dall'area");
        }
    }
}
