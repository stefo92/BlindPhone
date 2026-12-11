using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using BlindPhone.App;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using BlindPhone.Infrastructure;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Verifiche sul tasto che passa da una finestra di BlindPhone all'altra, provato come
/// arriva davvero: un evento di tastiera che attraversa una finestra WPF.
/// </summary>
/// <remarks>
/// <para>
/// Le finestre si costruiscono ma non si mostrano, e il passaggio riceve dall'esterno
/// l'elenco delle finestre aperte, il modo di portarle davanti, lo stato dei
/// modificatori e quello delle finestre modali: le prove non devono aprire niente sul
/// desktop di chi le esegue, né rubargli il primo piano, né dipendere dai tasti che
/// tiene premuti in quel momento.
/// </para>
/// <para>
/// Gli eventi passano invece per la strada vera: il gestore registrato sulla classe
/// <see cref="Window"/>, come in produzione. È lì che si decide se il tasto arriva
/// anche ai gestori delle singole finestre, ed è quello che va verificato. Il
/// passaggio vale per il thread su cui è registrato: ogni prova gira sul proprio
/// thread STA e non disturba le altre.
/// </para>
/// </remarks>
public sealed class PassaggioFraLeFinestreTests : IDisposable
{
    private readonly string _cartella;

    public PassaggioFraLeFinestreTests()
    {
        _cartella = Path.Combine(Path.GetTempPath(), "BlindPhone.Test", $"finestre-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_cartella);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_cartella)) Directory.Delete(_cartella, recursive: true);
        }
        catch (IOException)
        {
            // Una cartella temporanea rimasta non e' un errore della prova.
        }
    }

    // -----------------------------------------------------------------------
    // Banco di prova
    // -----------------------------------------------------------------------

    private sealed class AnnunciRaccolti : IAnnouncer
    {
        private readonly List<Announcement> _annunci = [];

        public List<string> Testi { get; } = [];

        public List<EarconKind> Segnali { get; } = [];

        public IReadOnlyList<Announcement> History => _annunci;

        public void Announce(Announcement announcement)
        {
            _annunci.Add(announcement);
            Testi.Add(announcement.Text);
        }

        public void PlayEarcon(EarconKind earcon) => Segnali.Add(earcon);

        public void Silence() { }

        public void RepeatLast() { }
    }

    /// <summary>Il passaggio, con tutto quello che vede del mondo sotto controllo della prova.</summary>
    private sealed class Banco : IDisposable
    {
        public Banco()
        {
            Passaggio = new PassaggioFraLeFinestre(
                Profilo,
                Annunci,
                () => ScreenReader,
                Annotati.Add,
                () => Aperte,
                finestra =>
                {
                    PortateAvanti.Add(finestra);
                    return Riesce;
                },
                () => Modale,
                () => FinestraModale,
                () => Modificatori);

            PassaggioFraLeFinestre.Registra(Passaggio);

            // Serve solo come sorgente degli eventi di tastiera: una finestra di
            // sistema senza stile, quindi invisibile.
            Sorgente = new HwndSource(0, 0, 0, 0, 0, "Prova del passaggio fra le finestre", nint.Zero);
        }

        public HotkeyProfile Profilo { get; } = HotkeyProfile.CreateDefault();

        public AnnunciRaccolti Annunci { get; } = new();

        public PassaggioFraLeFinestre Passaggio { get; }

        public HwndSource Sorgente { get; }

        public List<Window> Aperte { get; } = [];

        public List<Window> PortateAvanti { get; } = [];

        public List<HotkeyCommand> Annotati { get; } = [];

        public bool Riesce { get; set; } = true;

        public bool ScreenReader { get; set; } = true;

        public bool Modale { get; set; }

        public Window? FinestraModale { get; set; }

        public ModifierKeys Modificatori { get; set; }

        public Window Apri(string titolo)
        {
            var finestra = new Window { Title = titolo };
            Aperte.Add(finestra);
            return finestra;
        }

        /// <summary>Il fuoco entra in una finestra, come quando l'operatore ci lavora.</summary>
        public void Fuoco(Window finestra)
            => finestra.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, null, finestra)
            {
                RoutedEvent = Keyboard.GotKeyboardFocusEvent,
            });

        /// <summary>
        /// Preme un tasto in una finestra. Con Alt giù Windows lo consegna come tasto di
        /// sistema, e così fa anche la prova.
        /// </summary>
        /// <returns><c>true</c> se il tasto si è fermato prima di arrivare alla finestra.</returns>
        public bool Premi(UIElement dove, Key tasto, ModifierKeys modificatori, bool ripetuto = false)
        {
            Modificatori = modificatori;
            var evento = Evento(tasto, Keyboard.PreviewKeyDownEvent, modificatori, ripetuto);
            dove.RaiseEvent(evento);
            return evento.Handled;
        }

        /// <summary>Rilascia un tasto; i modificatori sono quelli ancora giù dopo il rilascio.</summary>
        public bool Rilascia(UIElement dove, Key tasto, ModifierKeys modificatoriRimasti, bool diSistema)
        {
            Modificatori = modificatoriRimasti;
            var evento = Evento(tasto, Keyboard.PreviewKeyUpEvent, diSistema ? ModifierKeys.Alt : ModifierKeys.None, false);
            dove.RaiseEvent(evento);
            return evento.Handled;
        }

        private KeyEventArgs Evento(Key tasto, RoutedEvent quale, ModifierKeys modificatori, bool ripetuto)
        {
            var evento = new KeyEventArgs(Keyboard.PrimaryDevice, Sorgente, 0, tasto) { RoutedEvent = quale };

            // Le due cose che Windows decide e che non si possono impostare da fuori:
            // il tasto di sistema con Alt giu', e la ripetizione automatica.
            if ((modificatori & ModifierKeys.Alt) == ModifierKeys.Alt) Interno(evento, "MarkSystem");
            if (ripetuto) Interno(evento, "SetRepeat", true);

            return evento;
        }

        public void Dispose()
        {
            PassaggioFraLeFinestre.Togli();
            Sorgente.Dispose();
        }
    }

    private static void Interno(KeyEventArgs evento, string metodo, params object[] argomenti)
    {
        var trovato = typeof(KeyEventArgs).GetMethod(metodo, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.True(trovato is not null, $"KeyEventArgs.{metodo} non c'e' piu': la prova va rivista");
        trovato.Invoke(evento, argomenti);
    }

    /// <summary>Esegue un'azione in un thread STA, come vogliono le finestre WPF.</summary>
    private static void InSta(Action azione)
    {
        Exception? errore = null;

        var thread = new Thread(() =>
        {
            try { azione(); }
            catch (Exception ex) { errore = ex; }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (errore is not null) throw new InvalidOperationException("Errore nel thread STA", errore);
    }

    // -----------------------------------------------------------------------
    // Il tasto
    // -----------------------------------------------------------------------

    [Fact]
    public void AltF6PortaAllaFinestraUsataPrimaENonArrivaAllaFinestra()
    {
        InSta(() =>
        {
            using var banco = new Banco();
            var principale = banco.Apri("BlindPhone");
            var rubrica = banco.Apri("Rubrica");
            banco.Fuoco(rubrica);
            banco.Fuoco(principale);

            // Il gestore della finestra principale: se il tasto gli arrivasse, il comando
            // scatterebbe una seconda volta.
            var arrivatiAllaFinestra = 0;
            principale.PreviewKeyDown += (_, _) => arrivatiAllaFinestra++;

            var fermato = banco.Premi(principale, Key.F6, ModifierKeys.Alt);

            Assert.True(fermato);
            Assert.Equal(0, arrivatiAllaFinestra);
            Assert.Equal([rubrica], banco.PortateAvanti);
            Assert.Equal(["Finestra 2 di 2"], banco.Annunci.Testi);
            Assert.Equal([HotkeyCommand.NextWindow], banco.Annotati);
        });
    }

    [Fact]
    public void SenzaScreenReaderSiDiceAncheIlTitolo()
    {
        InSta(() =>
        {
            using var banco = new Banco { ScreenReader = false };
            var principale = banco.Apri("BlindPhone");
            banco.Apri("Rubrica");
            banco.Fuoco(principale);

            banco.Premi(principale, Key.F6, ModifierKeys.Alt);

            Assert.Equal(["Rubrica, finestra 2 di 2"], banco.Annunci.Testi);
        });
    }

    [Fact]
    public void TenendoGiuAltSiScorronoLeFinestreELasciandoloIlGiroFinisce()
    {
        InSta(() =>
        {
            using var banco = new Banco();
            var principale = banco.Apri("BlindPhone");
            var rubrica = banco.Apri("Rubrica");
            var guida = banco.Apri("Guida");
            banco.Fuoco(guida);
            banco.Fuoco(rubrica);
            banco.Fuoco(principale);

            // Alt giu', F6 due volte: rubrica, poi guida. Ogni finestra portata davanti
            // riceve il fuoco, e la pressione successiva arriva a lei.
            banco.Premi(principale, Key.LeftAlt, ModifierKeys.Alt);
            banco.Premi(principale, Key.F6, ModifierKeys.Alt);
            banco.Fuoco(rubrica);
            banco.Rilascia(rubrica, Key.F6, ModifierKeys.Alt, diSistema: true);
            banco.Premi(rubrica, Key.F6, ModifierKeys.Alt);
            banco.Fuoco(guida);

            // Con Maiusc, sempre tenendo Alt, si torna indietro di una: lasciare Maiusc
            // non chiude il giro.
            banco.Premi(guida, Key.LeftShift, ModifierKeys.Alt | ModifierKeys.Shift);
            banco.Premi(guida, Key.F6, ModifierKeys.Alt | ModifierKeys.Shift);
            banco.Fuoco(rubrica);
            banco.Rilascia(rubrica, Key.LeftShift, ModifierKeys.Alt, diSistema: true);
            Assert.True(banco.Passaggio.Giro.InCorso);

            // Lasciato Alt, il giro si chiude sulla rubrica.
            banco.Rilascia(rubrica, Key.LeftAlt, ModifierKeys.None, diSistema: true);

            Assert.Equal([rubrica, guida, rubrica], banco.PortateAvanti);
            Assert.Equal(["Finestra 2 di 3", "Finestra 3 di 3", "Finestra 2 di 3"], banco.Annunci.Testi);
            Assert.False(banco.Passaggio.Giro.InCorso);

            // La finestra di prima e' la principale da cui si era partiti.
            Assert.Equal([rubrica, principale, guida], banco.Passaggio.Giro.UsoRecente);
        });
    }

    [Fact]
    public void UnaNuovaPressioneDiAltRicominciaIlGiroAncheSeIlRilascioSiEPerso()
    {
        InSta(() =>
        {
            using var banco = new Banco();
            var principale = banco.Apri("BlindPhone");
            var rubrica = banco.Apri("Rubrica");
            var guida = banco.Apri("Guida");
            banco.Fuoco(guida);
            banco.Fuoco(rubrica);
            banco.Fuoco(principale);

            banco.Premi(principale, Key.F6, ModifierKeys.Alt);
            banco.Fuoco(rubrica);

            // Il rilascio di Alt e' finito altrove. Alla pressione nuova, per
            // l'operatore e' un gesto nuovo: dalla rubrica si torna alla principale,
            // non si prosegue verso la guida.
            banco.Premi(rubrica, Key.LeftAlt, ModifierKeys.Alt);
            banco.Premi(rubrica, Key.F6, ModifierKeys.Alt);

            Assert.Equal([rubrica, principale], banco.PortateAvanti);
        });
    }

    [Fact]
    public void IlTastoTenutoGiuNonFaGirareLeFinestreAVuoto()
    {
        InSta(() =>
        {
            using var banco = new Banco();
            var principale = banco.Apri("BlindPhone");
            banco.Apri("Rubrica");
            banco.Apri("Guida");
            banco.Fuoco(principale);

            banco.Premi(principale, Key.F6, ModifierKeys.Alt);
            var fermato = banco.Premi(principale, Key.F6, ModifierKeys.Alt, ripetuto: true);

            // Consumato lo stesso: arrivato alla finestra principale, lei lo
            // eseguirebbe come comando.
            Assert.True(fermato);
            Assert.Single(banco.PortateAvanti);
            Assert.Single(banco.Annunci.Testi);
        });
    }

    [Fact]
    public void IlRilascioDiF6ConAltNonArrivaAWindows()
    {
        // E' il rilascio, per le combinazioni con Alt, che puo' mandare il cursore sul
        // titolo della finestra: la finestra principale lo sopprime per i suoi tasti,
        // e il passaggio fa lo stesso in tutte le finestre.
        InSta(() =>
        {
            using var banco = new Banco();
            var rubrica = banco.Apri("Rubrica");

            Assert.True(banco.Rilascia(rubrica, Key.F6, ModifierKeys.Alt, diSistema: true));
            Assert.False(banco.Rilascia(rubrica, Key.F7, ModifierKeys.Alt, diSistema: true));
        });
    }

    [Fact]
    public void AltF4ELeAltreCombinazioniProseguonoVersoLaFinestra()
    {
        InSta(() =>
        {
            using var banco = new Banco();
            var principale = banco.Apri("BlindPhone");
            banco.Apri("Rubrica");
            banco.Fuoco(principale);

            Assert.False(banco.Premi(principale, Key.F4, ModifierKeys.Alt));
            Assert.False(banco.Premi(principale, Key.F6, ModifierKeys.None));
            Assert.False(banco.Premi(principale, Key.F6, ModifierKeys.Control | ModifierKeys.Shift));
            Assert.Empty(banco.PortateAvanti);
        });
    }

    // -----------------------------------------------------------------------
    // Profilo
    // -----------------------------------------------------------------------

    [Fact]
    public void UnaCombinazioneRiassegnataValeSubitoInTutteLeFinestre()
    {
        InSta(() =>
        {
            using var banco = new Banco();
            var principale = banco.Apri("BlindPhone");
            var rubrica = banco.Apri("Rubrica");
            banco.Fuoco(rubrica);

            // Riassegnata dalle impostazioni: il profilo attivo e' la stessa istanza,
            // che cambia contenuto.
            banco.Profilo.Set(new HotkeyBinding(
                HotkeyCommand.NextWindow, "F7", HotkeyModifiers.Control, HotkeyScope.Local));

            Assert.False(banco.Premi(rubrica, Key.F6, ModifierKeys.Alt));
            Assert.True(banco.Premi(rubrica, Key.F7, ModifierKeys.Control));
            Assert.Equal([principale], banco.PortateAvanti);
        });
    }

    [Fact]
    public void UnTastoDaScritturaSiLasciaAiCampiDelleFinestre()
    {
        InSta(() =>
        {
            using var banco = new Banco();
            var principale = banco.Apri("BlindPhone");
            var rubrica = banco.Apri("Rubrica");
            banco.Fuoco(principale);
            banco.Fuoco(rubrica);

            // Una lettera senza Control, Alt o Windows: presa qui non si potrebbe piu'
            // scrivere nella ricerca della rubrica. Un tasto funzione da solo, invece,
            // non scrive niente.
            banco.Profilo.Set(new HotkeyBinding(
                HotkeyCommand.NextWindow, "N", HotkeyModifiers.Shift, HotkeyScope.Local));
            banco.Profilo.Set(new HotkeyBinding(
                HotkeyCommand.PreviousWindow, "F13", HotkeyModifiers.None, HotkeyScope.Local));

            Assert.False(banco.Premi(rubrica, Key.N, ModifierKeys.Shift));
            Assert.True(banco.Premi(rubrica, Key.F13, ModifierKeys.None));
            Assert.Equal([principale], banco.PortateAvanti);
        });
    }

    [Fact]
    public void LaFinestraDiCatturaRiceveAltF6Intatto()
    {
        // Ci si deve poter assegnare anche Alt F6, o spostarla: altrimenti sarebbe
        // l'unica combinazione che non si puo' cambiare.
        InSta(() =>
        {
            using var banco = new Banco();
            var principale = banco.Apri("BlindPhone");
            banco.Apri("Rubrica");
            banco.Fuoco(principale);

            var cattura = new HotkeyCaptureWindow(
                "Passa alla finestra successiva di BlindPhone", HotkeyScope.Local, null, banco.Annunci);
            banco.Fuoco(cattura);

            banco.Premi(cattura.CaptureBox, Key.F6, ModifierKeys.Alt);

            Assert.Equal("F6", cattura.CapturedKey);
            Assert.Empty(banco.PortateAvanti);
            Assert.DoesNotContain(cattura, banco.Passaggio.Giro.UsoRecente);
            Assert.False(banco.Rilascia(cattura, Key.F6, ModifierKeys.Alt, diSistema: true));
        });
    }

    // -----------------------------------------------------------------------
    // Quando non si puo'
    // -----------------------------------------------------------------------

    [Fact]
    public void ConUnaModaleApertaSiRiportaSuQuellaESiDiceDiChiuderla()
    {
        InSta(() =>
        {
            using var banco = new Banco();
            var principale = banco.Apri("BlindPhone");
            banco.Apri("Rubrica");
            var impostazioni = banco.Apri("Impostazioni");
            banco.Fuoco(principale);
            banco.Fuoco(impostazioni);
            banco.Modale = true;
            banco.FinestraModale = impostazioni;

            // Il tasto arriva alla modale, l'unica che Windows lascia abilitata.
            var fermato = banco.Premi(impostazioni, Key.F6, ModifierKeys.Alt);

            Assert.True(fermato);
            Assert.Empty(banco.PortateAvanti);
            Assert.Equal(
                ["E' aperta la finestra Impostazioni: chiudila per passare alle altre"],
                banco.Annunci.Testi);
            Assert.Equal([EarconKind.CommandRejected], banco.Annunci.Segnali);
        });
    }

    [Fact]
    public void ConUnaModaleApertaDaFuoriLaSiPortaDavanti()
    {
        // Una combinazione globale assegnata dall'operatore, premuta mentre le
        // impostazioni sono aperte dietro un altro programma.
        InSta(() =>
        {
            using var banco = new Banco();
            banco.Apri("BlindPhone");
            var impostazioni = banco.Apri("Impostazioni");
            banco.Modale = true;
            banco.FinestraModale = impostazioni;

            banco.Passaggio.PassaDallaFinestraAttiva(HotkeyCommand.NextWindow);

            Assert.Equal([impostazioni], banco.PortateAvanti);
            Assert.Contains("chiudila per passare alle altre", banco.Annunci.Testi.Single());
        });
    }

    [Fact]
    public void ConUnaSolaFinestraSiDiceCheNonCeNeSonoAltre()
    {
        InSta(() =>
        {
            using var banco = new Banco();
            var principale = banco.Apri("BlindPhone");
            banco.Fuoco(principale);

            Assert.True(banco.Premi(principale, Key.F6, ModifierKeys.Alt));
            Assert.Empty(banco.PortateAvanti);
            Assert.Equal(["Nessun'altra finestra di BlindPhone aperta"], banco.Annunci.Testi);
            Assert.Equal([EarconKind.CommandRejected], banco.Annunci.Segnali);
        });
    }

    [Fact]
    public void SeLaFinestraNonVieneDavantiLoSiDiceENonLaSiContaComeUsata()
    {
        InSta(() =>
        {
            using var banco = new Banco { Riesce = false };
            var principale = banco.Apri("BlindPhone");
            var rubrica = banco.Apri("Rubrica");
            banco.Fuoco(rubrica);
            banco.Fuoco(principale);

            banco.Premi(principale, Key.F6, ModifierKeys.Alt);

            Assert.Equal(["Non e' stato possibile portare davanti la finestra Rubrica"], banco.Annunci.Testi);
            Assert.False(banco.Passaggio.Giro.InCorso);
            Assert.Equal([principale, rubrica], banco.Passaggio.Giro.UsoRecente);
        });
    }

    [Fact]
    public void LeFinestreChiuseEsconoDalGiro()
    {
        InSta(() =>
        {
            using var banco = new Banco();
            var principale = banco.Apri("BlindPhone");
            var rubrica = banco.Apri("Rubrica");
            banco.Fuoco(rubrica);
            banco.Fuoco(principale);

            // La rubrica si chiude, o la principale si ripone nell'area di notifica: non
            // e' piu' fra le finestre visibili.
            banco.Aperte.Remove(rubrica);

            banco.Premi(principale, Key.F6, ModifierKeys.Alt);

            Assert.Empty(banco.PortateAvanti);
            Assert.DoesNotContain(rubrica, banco.Passaggio.Giro.UsoRecente);
        });
    }

    // -----------------------------------------------------------------------
    // Postazioni gia' in servizio
    // -----------------------------------------------------------------------

    [Fact]
    public void UnaPostazioneGiaInServizioRiceveAltF6AlPrimoAvvio()
    {
        // Il file come l'ha scritto la versione precedente: un profilo personale che
        // conosce tutti i comandi tranne i due nuovi, con una combinazione cambiata.
        var vecchio = HotkeyProfile.CreateDefault();
        vecchio.Name = "Personale";
        vecchio.Remove(HotkeyCommand.NextWindow, HotkeyScope.Local);
        vecchio.Remove(HotkeyCommand.PreviousWindow, HotkeyScope.Local);
        vecchio.KnownCommands.Remove(HotkeyCommand.NextWindow);
        vecchio.KnownCommands.Remove(HotkeyCommand.PreviousWindow);
        vecchio.Set(new HotkeyBinding(HotkeyCommand.Answer, "F2", HotkeyModifiers.None, HotkeyScope.Local));

        File.WriteAllText(
            Path.Combine(_cartella, "hotkeys.json"),
            HotkeyProfileSerializer.Serialize([vecchio], vecchio.Name));

        var deposito = new HotkeyProfileStore(_cartella);

        Assert.Equal("Personale", deposito.Active.Name);
        Assert.Equal(HotkeyCommand.NextWindow, deposito.Active.Resolve("F6", HotkeyModifiers.Alt, HotkeyScope.Local));
        Assert.Equal(
            HotkeyCommand.PreviousWindow,
            deposito.Active.Resolve("F6", HotkeyModifiers.Alt | HotkeyModifiers.Shift, HotkeyScope.Local));
        Assert.Equal("F2", deposito.Active.Get(HotkeyCommand.Answer, HotkeyScope.Local)?.Key);

        // E la migrazione e' scritta nel file, cosi' non si ripete a ogni avvio.
        var riaperto = new HotkeyProfileStore(_cartella);
        Assert.Equal(HotkeyCommand.NextWindow, riaperto.Active.Resolve("F6", HotkeyModifiers.Alt, HotkeyScope.Local));
    }

    [Fact]
    public void UnaPostazioneCheUsaGiaAltF6LaTiene()
    {
        var vecchio = HotkeyProfile.CreateDefault();
        vecchio.Name = "Personale";
        vecchio.Remove(HotkeyCommand.NextWindow, HotkeyScope.Local);
        vecchio.Remove(HotkeyCommand.PreviousWindow, HotkeyScope.Local);
        vecchio.KnownCommands.Remove(HotkeyCommand.NextWindow);
        vecchio.KnownCommands.Remove(HotkeyCommand.PreviousWindow);
        vecchio.Set(new HotkeyBinding(HotkeyCommand.AnnounceQueueCount, "F6", HotkeyModifiers.Alt, HotkeyScope.Local));

        File.WriteAllText(
            Path.Combine(_cartella, "hotkeys.json"),
            HotkeyProfileSerializer.Serialize([vecchio], vecchio.Name));

        var deposito = new HotkeyProfileStore(_cartella);

        Assert.Null(deposito.Active.Get(HotkeyCommand.NextWindow, HotkeyScope.Local));
        Assert.Equal(
            HotkeyCommand.AnnounceQueueCount,
            deposito.Active.Resolve("F6", HotkeyModifiers.Alt, HotkeyScope.Local));
    }
}
