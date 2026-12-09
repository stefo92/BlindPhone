using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;

namespace BlindPhone.App;

/// <summary>
/// Passa da una finestra di BlindPhone all'altra con i comandi «finestra successiva» e
/// «finestra precedente», da qualunque finestra di BlindPhone.
/// </summary>
/// <remarks>
/// <para>
/// <b>Perché un comando di BlindPhone, oltre ad ALT+TAB.</b> È la decisione D2 di
/// docs/ANALISI-FINESTRE-E-FOCUS.md. ALT+TAB mescola le finestre di BlindPhone con quelle
/// di tutti gli altri programmi aperti, e con la proprietaria dichiarata non riporta
/// nemmeno dalla rubrica alla principale. <c>Activate</c>, misurato, riesce sempre: un
/// comando che si appoggia solo a quello ha un ordine prevedibile e funziona anche in
/// desktop remoto. Quale finestra scegliere lo decide <see cref="GiroDelleFinestre{T}"/>;
/// qui c'è come arriva il tasto e che cosa si dice.
/// </para>
/// <para>
/// <b>Un gestore di classe, registrato una volta sola.</b> Il tasto deve funzionare in
/// tutte le finestre, comprese quelle che verranno scritte dopo, senza che ognuna debba
/// ricordarsene: per questo l'aggancio è sulla classe <see cref="Window"/>, come quello
/// di <see cref="TitleBarTheme"/>. I gestori di classe partono prima di quelli delle
/// singole finestre, e la finestra è il primo elemento che <c>PreviewKeyDown</c>
/// attraversa: il tasto arriva qui prima che il <c>PreviewKeyDown</c> di una finestra
/// possa consumarlo, e una volta gestito non arriva più alla finestra principale.
/// Così non scatta due volte: la principale, che pure trova il comando nel profilo,
/// non lo vede mai. Il ramo che ha nel suo elenco dei comandi serve alla combinazione
/// globale, se l'operatore gliene assegna una, e ai tasti che qui non si prendono.
/// </para>
/// <para>
/// <b>Che cosa non si prende.</b> Due casi, perché il tasto deve arrivare intatto:
/// </para>
/// <list type="bullet">
///   <item><description>
///   La finestra che cattura una combinazione nuova (<see cref="HotkeyCaptureWindow"/>):
///   il suo mestiere è leggere i tasti, e ALT+F6 è una combinazione da poter assegnare o
///   spostare.
///   </description></item>
///   <item><description>
///   I tasti da scrittura: una lettera, una cifra o Invio senza Control, Alt o Windows,
///   se l'operatore ci ha spostato il comando. Presi qui, smetterebbero di scrivere in
///   ogni campo di ogni finestra. Nella principale funzionano lo stesso, perché la
///   principale li instrada da sé e li lascia al campo di composizione quando serve.
///   </description></item>
/// </list>
/// <para>
/// <b>Segue il profilo attivo.</b> La combinazione si cerca a ogni pressione
/// nell'istanza condivisa del profilo, che cambia contenuto e non identità: vedi
/// <c>HotkeyProfileStore.Active</c>. Riassegnata dalle impostazioni, vale da subito.
/// </para>
/// <para>
/// <b>Con una finestra modale aperta</b> le altre sono disabilitate: portarne davanti
/// una farebbe sentire un titolo, e poi nessun tasto risponderebbe. Si porta davanti la
/// modale e si dice di chiuderla.
/// </para>
/// <para>
/// <b>Il giro finisce quando si lascia il modificatore</b>, come con ALT+TAB: vedi
/// <see cref="GiroDelleFinestre{T}"/>. Il rilascio si ascolta qui, in qualunque finestra
/// arrivi. Una nuova pressione del modificatore chiude comunque il giro precedente:
/// se il rilascio si fosse perso, la pressione successiva non deve continuare un giro
/// che per l'operatore è già finito. La ripetizione automatica del tasto tenuto giù non
/// fa avanzare il giro: un dito appoggiato troppo a lungo farebbe girare le finestre a
/// vuoto, una dopo l'altra, più in fretta di quanto lo screen reader le possa dire.
/// </para>
/// <para>
/// <b>Che cosa si dice</b> lo decide <see cref="AnnunciDelGiro"/>: con lo screen reader
/// solo il posto nel giro, perché il titolo lo legge lui quando la finestra viene
/// davanti. <b>[DA VERIFICARE con NVDA e JAWS]</b> che la frase arrivi dopo la lettura
/// del titolo e non la interrompa: parte al giro successivo della coda degli annunci,
/// fino a un decimo di secondo dopo, e senza interrompere.
/// </para>
/// <para>
/// <b>Uno per thread.</b> Le finestre fra cui passare sono quelle del thread
/// dell'interfaccia, l'unico che le può attivare; il passaggio vive lì, e ogni thread
/// ha il suo. Le prove, che girano ciascuna sul proprio thread STA, non si disturbano.
/// </para>
/// </remarks>
internal sealed class PassaggioFraLeFinestre
{
    /// <summary>Il passaggio del thread corrente, oppure <c>null</c> se non registrato.</summary>
    [ThreadStatic]
    private static PassaggioFraLeFinestre? _corrente;

    /// <summary>Protegge la registrazione dei gestori di classe, che vale per tutto il processo.</summary>
    private static readonly Lock RegistrazioneGate = new();

    private static bool _gestoriRegistrati;

    private readonly HotkeyProfile _profilo;
    private readonly IAnnouncer _annunci;
    private readonly Func<bool> _screenReaderInEsecuzione;
    private readonly Action<HotkeyCommand>? _annotaComando;
    private readonly Func<IReadOnlyList<Window>> _finestreAperte;
    private readonly Func<Window, bool> _portaAvanti;
    private readonly Func<bool> _modaleAperta;
    private readonly Func<Window?> _finestraModale;
    private readonly Func<ModifierKeys> _modificatoriPremuti;

    /// <summary>
    /// Modificatori da tenere giù perché il giro continui. Lasciarne uno lo chiude.
    /// </summary>
    private HotkeyModifiers _modificatoriDelGiro;

    /// <summary>Crea il passaggio fra le finestre.</summary>
    /// <param name="profilo">
    /// Profilo dei tasti attivo: l'istanza condivisa, che cambia contenuto quando
    /// l'operatore cambia profilo o riassegna una combinazione.
    /// </param>
    /// <param name="annunci">Pipeline degli annunci.</param>
    /// <param name="screenReaderInEsecuzione">
    /// Dice se uno screen reader è in esecuzione e quindi legge da sé il titolo della
    /// finestra che viene davanti.
    /// </param>
    /// <param name="annotaComando">
    /// Annota il comando nelle statistiche d'uso, come fa la finestra principale per gli
    /// altri. Il tasto non le passa: senza, il comando non verrebbe mai contato.
    /// </param>
    /// <param name="finestreAperte">
    /// Finestre fra cui passare, nell'ordine di apertura. Se manca, quelle visibili
    /// dell'applicazione: una finestra principale riposta nell'area di notifica non è
    /// visibile, e resta fuori.
    /// </param>
    /// <param name="portaAvanti">
    /// Porta davanti una finestra e dice se ora ha il primo piano. Se manca, la si
    /// ripristina se è ridotta a icona, la si attiva e le si dà il primo piano con
    /// <see cref="ForegroundActivator"/>.
    /// </param>
    /// <param name="modaleAperta">Se manca, <see cref="ComponentDispatcher.IsThreadModal"/>.</param>
    /// <param name="finestraModale">Se manca, <see cref="FinestraModaleAperta.Trova(Window?)"/>.</param>
    /// <param name="modificatoriPremuti">Se manca, <see cref="Keyboard.Modifiers"/>.</param>
    /// <remarks>
    /// Gli ultimi cinque parametri servono alle prove: permettono di verificare la regola
    /// senza aprire finestre sul desktop di chi le esegue e senza premere tasti veri.
    /// </remarks>
    public PassaggioFraLeFinestre(
        HotkeyProfile profilo,
        IAnnouncer annunci,
        Func<bool> screenReaderInEsecuzione,
        Action<HotkeyCommand>? annotaComando = null,
        Func<IReadOnlyList<Window>>? finestreAperte = null,
        Func<Window, bool>? portaAvanti = null,
        Func<bool>? modaleAperta = null,
        Func<Window?>? finestraModale = null,
        Func<ModifierKeys>? modificatoriPremuti = null)
    {
        _profilo = profilo;
        _annunci = annunci;
        _screenReaderInEsecuzione = screenReaderInEsecuzione;
        _annotaComando = annotaComando;
        _finestreAperte = finestreAperte ?? FinestreVisibili;
        _portaAvanti = portaAvanti ?? PortaAvanti;
        _modaleAperta = modaleAperta ?? (() => ComponentDispatcher.IsThreadModal);
        _finestraModale = finestraModale ?? (() => FinestraModaleAperta.Trova());
        _modificatoriPremuti = modificatoriPremuti ?? (() => Keyboard.Modifiers);
    }

    /// <summary>Il passaggio registrato sul thread corrente, oppure <c>null</c>.</summary>
    public static PassaggioFraLeFinestre? Corrente => _corrente;

    /// <summary>Ordine d'uso delle finestre e giro in corso.</summary>
    public GiroDelleFinestre<Window> Giro { get; } = new();

    /// <summary>
    /// Rende attivo il passaggio sul thread corrente e aggancia i tasti di tutte le
    /// finestre.
    /// </summary>
    /// <param name="passaggio">Passaggio da usare su questo thread.</param>
    /// <remarks>
    /// Va chiamata prima che la finestra principale prenda il fuoco: è da lì che
    /// comincia a contare quale finestra è stata usata per ultima. Gli agganci sulla
    /// classe non si tolgono, e registrarli due volte farebbe scattare il comando due
    /// volte: si registrano alla prima chiamata, e le successive cambiano solo il
    /// passaggio del thread.
    /// </remarks>
    public static void Registra(PassaggioFraLeFinestre passaggio)
    {
        lock (RegistrazioneGate)
        {
            if (!_gestoriRegistrati)
            {
                EventManager.RegisterClassHandler(
                    typeof(Window), Keyboard.PreviewKeyDownEvent, new KeyEventHandler(OnPreviewKeyDown));

                // Il rilascio si ascolta anche se qualcuno l'ha gia' gestito: e' quello che
                // chiude il giro, e un giro che non si chiude fa continuare la pressione
                // successiva da dove non ci si aspetta.
                EventManager.RegisterClassHandler(
                    typeof(Window), Keyboard.PreviewKeyUpEvent, new KeyEventHandler(OnPreviewKeyUp),
                    handledEventsToo: true);

                // Il fuoco che entra in una finestra e' il segno che la si sta usando. Anche
                // il primo, all'apertura: per questo non basta l'evento Activated, che a una
                // finestra appena aperta arriva prima che la si possa agganciare.
                EventManager.RegisterClassHandler(
                    typeof(Window), Keyboard.GotKeyboardFocusEvent,
                    new KeyboardFocusChangedEventHandler(OnGotKeyboardFocus),
                    handledEventsToo: true);

                _gestoriRegistrati = true;
            }
        }

        _corrente = passaggio;
    }

    /// <summary>Toglie il passaggio dal thread corrente. Serve alle prove.</summary>
    internal static void Togli() => _corrente = null;

    /// <summary>
    /// Indica se in una finestra di questo tipo i tasti devono arrivare intatti.
    /// </summary>
    /// <param name="tipo">Tipo della finestra.</param>
    /// <remarks>
    /// La finestra che cattura una combinazione deve poter ricevere anche ALT+F6, per
    /// assegnarla o spostarla: altrimenti la combinazione del passaggio sarebbe l'unica
    /// che non si può cambiare. Resta anche fuori dal giro: è modale, e chiudendola si
    /// torna da sé alle impostazioni.
    /// </remarks>
    internal static bool LasciaIlTastoIntatto(Type tipo) => typeof(HotkeyCaptureWindow).IsAssignableFrom(tipo);

    /// <summary>Il modificatore che un tasto rappresenta, se ne rappresenta uno.</summary>
    /// <param name="tasto">Nome del tasto, con il tasto vero al posto di System.</param>
    internal static HotkeyModifiers ModificatoreDelTasto(string tasto) => tasto switch
    {
        "LeftAlt" or "RightAlt" => HotkeyModifiers.Alt,
        "LeftCtrl" or "RightCtrl" => HotkeyModifiers.Control,
        "LeftShift" or "RightShift" => HotkeyModifiers.Shift,
        "LWin" or "RWin" => HotkeyModifiers.Windows,
        _ => HotkeyModifiers.None,
    };

    /// <summary>
    /// Il comando di passaggio legato a una combinazione locale, se la combinazione si
    /// prende in ogni finestra.
    /// </summary>
    /// <param name="tasto">Nome del tasto, normalizzato.</param>
    /// <param name="modificatori">Modificatori premuti.</param>
    /// <returns>
    /// <see cref="HotkeyCommand.NextWindow"/>, <see cref="HotkeyCommand.PreviousWindow"/>,
    /// oppure <c>null</c>.
    /// </returns>
    internal HotkeyCommand? Comando(string tasto, HotkeyModifiers modificatori)
    {
        var comando = _profilo.Resolve(tasto, modificatori, HotkeyScope.Local);
        if (comando is not (HotkeyCommand.NextWindow or HotkeyCommand.PreviousWindow)) return null;

        // I tasti da scrittura si lasciano alle finestre: vedi le note della classe.
        var conModificatore = (modificatori & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Windows))
                              != HotkeyModifiers.None;

        return conModificatore || HotkeyKeyNames.IsFunctionKey(tasto) ? comando : null;
    }

    /// <summary>Tratta la pressione di un tasto in una finestra.</summary>
    /// <param name="finestra">Finestra che ha ricevuto il tasto.</param>
    /// <param name="tasto">Nome del tasto, con il tasto vero al posto di System e Pausa normalizzata.</param>
    /// <param name="ripetuto">Se è la ripetizione automatica di un tasto tenuto giù.</param>
    /// <returns><c>true</c> se il tasto era del passaggio e non deve proseguire.</returns>
    internal bool TastoPremuto(Window finestra, string tasto, bool ripetuto)
    {
        if (LasciaIlTastoIntatto(finestra.GetType())) return false;

        var modificatore = ModificatoreDelTasto(tasto);
        if (modificatore != HotkeyModifiers.None)
        {
            // Una pressione nuova del modificatore comincia un giro nuovo: vedi le note
            // della classe. Il modificatore prosegue comunque verso la finestra.
            if (!ripetuto && (modificatore & _modificatoriDelGiro) != HotkeyModifiers.None) Giro.Chiudi();
            return false;
        }

        if (Comando(tasto, TastiModificatori.DaWpf(_modificatoriPremuti())) is not { } comando) return false;

        // Consumato anche quando non fa avanzare il giro: arrivato alla finestra, la
        // principale lo prenderebbe per il comando e lo eseguirebbe lei.
        if (ripetuto) return true;

        _annotaComando?.Invoke(comando);
        Passa(finestra, Verso(comando), ModificatoriDaTenere(comando));
        return true;
    }

    /// <summary>Tratta il rilascio di un tasto in una finestra.</summary>
    /// <param name="finestra">Finestra che ha ricevuto il rilascio.</param>
    /// <param name="tasto">Nome del tasto, con il tasto vero al posto di System.</param>
    /// <param name="diSistema">Se Windows l'ha consegnato come tasto di sistema.</param>
    /// <returns><c>true</c> se il rilascio non deve proseguire.</returns>
    /// <remarks>
    /// Il rilascio di F6 con Alt giù si consuma, come fa la finestra principale con i
    /// tasti di sistema assegnati a un comando: per le combinazioni con Alt è il rilascio
    /// che può far entrare Windows nella modalità menu e portare il cursore sul titolo
    /// della finestra.
    /// </remarks>
    internal bool TastoRilasciato(Window finestra, string tasto, bool diSistema)
    {
        if (LasciaIlTastoIntatto(finestra.GetType())) return false;

        var modificatore = ModificatoreDelTasto(tasto);
        if (modificatore != HotkeyModifiers.None)
        {
            if ((modificatore & _modificatoriDelGiro) != HotkeyModifiers.None) Giro.Chiudi();
            return false;
        }

        return diSistema && Comando(tasto, TastiModificatori.DaWpf(_modificatoriPremuti())) is not null;
    }

    /// <summary>Registra che il fuoco è entrato in una finestra.</summary>
    /// <param name="finestra">Finestra che ha ricevuto il fuoco.</param>
    /// <remarks>
    /// La finestra di cattura dei tasti resta fuori anche qui: non fa parte del giro, e
    /// contarla come usata chiuderebbe il giro ogni volta che si apre.
    /// </remarks>
    internal void FinestraUsata(Window finestra)
    {
        if (!LasciaIlTastoIntatto(finestra.GetType())) Giro.Usata(finestra);
    }

    /// <summary>
    /// Passa alla finestra successiva o precedente partendo da quella attiva, per i
    /// comandi che non arrivano dal tasto: la combinazione globale e i tasti che la
    /// finestra principale instrada da sé.
    /// </summary>
    /// <param name="comando">Comando da eseguire.</param>
    /// <remarks>
    /// Ogni pressione è un giro a sé: chi lo chiama non sa quali modificatori restano
    /// giù, e un giro che non si chiude farebbe continuare la pressione successiva da
    /// dove l'operatore non se lo aspetta.
    /// </remarks>
    public void PassaDallaFinestraAttiva(HotkeyCommand comando)
    {
        var attiva = _finestreAperte().FirstOrDefault(f => f.IsActive);
        Passa(attiva, Verso(comando), HotkeyModifiers.None);
    }

    /// <summary>Sceglie la finestra, la porta davanti e lo dice.</summary>
    /// <param name="corrente">Finestra in cui ci si trova, oppure <c>null</c>.</param>
    /// <param name="verso">Verso del giro.</param>
    /// <param name="modificatoriDaTenere">
    /// Modificatori che tengono aperto il giro. Con nessuno, il giro si chiude subito e
    /// la pressione successiva riparte dall'ordine d'uso.
    /// </param>
    internal void Passa(Window? corrente, VersoDelGiro verso, HotkeyModifiers modificatoriDaTenere)
    {
        var aperte = _finestreAperte();
        Giro.Conserva(aperte);

        if (corrente is not null && !aperte.Contains(corrente)) corrente = null;

        if (_modaleAperta())
        {
            Giro.Annulla();
            DiLaModale(corrente, aperte);
            return;
        }

        if (Giro.Scegli(aperte, corrente, verso) is not { } tappa)
        {
            Rifiuta(aperte.Count == 0 ? AnnunciDelGiro.NessunaAperta : AnnunciDelGiro.NessunAltra);
            return;
        }

        _modificatoriDelGiro = modificatoriDaTenere;

        if (!_portaAvanti(tappa.Finestra))
        {
            Giro.Annulla();
            Rifiuta(AnnunciDelGiro.NonRiuscito(tappa.Finestra.Title));
            return;
        }

        if (modificatoriDaTenere == HotkeyModifiers.None) Giro.Chiudi();

        _annunci.Announce(Announcement.CommandResponse(
            AnnunciDelGiro.Arrivo(tappa.Finestra.Title, tappa.Posizione, tappa.Totale, _screenReaderInEsecuzione()),
            DateTimeOffset.Now));
    }

    /// <summary>
    /// Con una finestra modale aperta: la porta davanti e dice di chiuderla.
    /// </summary>
    private void DiLaModale(Window? corrente, IReadOnlyList<Window> aperte)
    {
        var modale = _finestraModale() ?? corrente;

        if (modale is not null && !ReferenceEquals(modale, corrente)) _portaAvanti(modale);

        // Una modale da sola, per esempio la domanda sulle statistiche all'avvio: non ci
        // sono altre finestre da sbloccare, e dirle «chiudila per passare alle altre»
        // manderebbe a cercare finestre che non esistono.
        var altre = aperte.Count(f => !ReferenceEquals(f, modale));

        Rifiuta(altre == 0 ? AnnunciDelGiro.NessunAltra : AnnunciDelGiro.ModaleAperta(modale?.Title));
    }

    private void Rifiuta(string testo)
    {
        _annunci.Announce(Announcement.CommandResponse(testo, DateTimeOffset.Now));
        _annunci.PlayEarcon(EarconKind.CommandRejected);
    }

    /// <summary>
    /// I modificatori che il giro chiede di tenere giù: quelli che le due combinazioni
    /// hanno in comune.
    /// </summary>
    /// <remarks>
    /// Con Alt F6 e Alt Maiusc F6 è Alt: tenendolo giù si va avanti con F6 e indietro con
    /// Maiusc F6, e lasciare Maiusc non chiude il giro. Una combinazione senza
    /// modificatori non ha nulla da tenere giù, e ogni pressione è un giro a sé.
    /// </remarks>
    private HotkeyModifiers ModificatoriDaTenere(HotkeyCommand comando)
    {
        var premuta = _profilo.Get(comando, HotkeyScope.Local);
        if (premuta is null) return HotkeyModifiers.None;

        var altra = _profilo.Get(
            comando == HotkeyCommand.NextWindow ? HotkeyCommand.PreviousWindow : HotkeyCommand.NextWindow,
            HotkeyScope.Local);

        return premuta.Modifiers & (altra?.Modifiers ?? premuta.Modifiers);
    }

    private static VersoDelGiro Verso(HotkeyCommand comando)
        => comando == HotkeyCommand.PreviousWindow ? VersoDelGiro.Indietro : VersoDelGiro.Avanti;

    // -----------------------------------------------------------------------
    // Gestori di classe
    // -----------------------------------------------------------------------

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_corrente is not { } passaggio || sender is not Window finestra) return;

        if (passaggio.TastoPremuto(finestra, NomeDelTasto(e), e.IsRepeat)) e.Handled = true;
    }

    private static void OnPreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (_corrente is not { } passaggio || sender is not Window finestra) return;

        if (passaggio.TastoRilasciato(finestra, NomeDelTasto(e), e.Key == Key.System)) e.Handled = true;
    }

    private static void OnGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_corrente is { } passaggio && sender is Window finestra) passaggio.FinestraUsata(finestra);
    }

    /// <summary>Nome del tasto di un evento, letto come lo legge la finestra principale.</summary>
    /// <remarks>
    /// Con Alt giù il tasto vero sta in <c>SystemKey</c>, e Pausa con Control arriva come
    /// Cancel: vedi <see cref="HotkeyKeyNames.ResolveSystemKey"/> e
    /// <see cref="HotkeyKeyNames.Normalize"/>.
    /// </remarks>
    private static string NomeDelTasto(KeyEventArgs e)
        => HotkeyKeyNames.Normalize(HotkeyKeyNames.ResolveSystemKey(e.Key.ToString(), e.SystemKey.ToString()));

    // -----------------------------------------------------------------------
    // Le finestre vere
    // -----------------------------------------------------------------------

    private static IReadOnlyList<Window> FinestreVisibili()
        => Application.Current is { } applicazione
            ? [.. applicazione.Windows.OfType<Window>().Where(f => f.IsVisible && !LasciaIlTastoIntatto(f.GetType()))]
            : [];

    /// <summary>
    /// Porta davanti una finestra, ripristinandola se è ridotta a icona, e le dà il
    /// primo piano.
    /// </summary>
    /// <remarks>
    /// Non si sposta il fuoco dentro la finestra: all'attivazione WPF lo rimette
    /// sull'elemento che lo aveva, ed è lì che l'operatore si aspetta di ritrovarsi, per
    /// esempio nella casella di ricerca della rubrica con la ricerca già scritta.
    /// </remarks>
    private static bool PortaAvanti(Window finestra)
    {
        // Ridotta a icona non si attiva da sola: resterebbe una finestra che risponde ai
        // tasti e non si vede da nessuna parte.
        if (finestra.WindowState == WindowState.Minimized) finestra.WindowState = WindowState.Normal;

        finestra.Activate();
        return ForegroundActivator.TryTake(finestra);
    }
}
