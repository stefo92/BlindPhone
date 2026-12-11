using System.Windows;

namespace BlindPhone.App;

/// <summary>
/// Apre le finestre di lavoro senza bloccare la finestra principale, e ne tiene una
/// sola per tipo.
/// </summary>
/// <remarks>
/// <para>
/// <b>Perché non modali.</b> Guida, rubrica ed elenco delle ultime chiamate sono
/// finestre in cui l'operatore si ferma a consultare qualcosa <i>mentre</i> lavora: una
/// guida che impedisce di usare il programma di cui spiega l'uso serve a poco, e
/// l'elenco delle chiamate ha comandi — richiama, usa per il trasferimento — che hanno
/// senso proprio con una chiamata in corso. Da modali quei comandi non erano nemmeno
/// raggiungibili: il trasferimento non si può avviare mentre un dialogo modale tiene
/// disabilitata la finestra principale.
/// </para>
/// <para>
/// <b>Perché una sola per tipo.</b> Premere due volte il tasto della rubrica apriva due
/// rubriche identiche. Chi guarda se ne accorge e chiude quella di troppo; chi non
/// guarda si ritrova due finestre con lo stesso nome nell'elenco di ALT+TAB, e nessun
/// modo di sapere quale contenga la ricerca appena fatta. Alla seconda pressione si
/// riporta avanti quella che c'è già.
/// </para>
/// <para>
/// <b>Perché senza proprietaria.</b> Queste finestre dichiaravano come proprietaria la
/// principale, e ALT+TAB le raggiungeva ma non ne usciva più. Misurato con finestre WPF
/// costruite apposta, con NVDA attivo: da una finestra di proprietà della principale,
/// ALT+TAB porta a un altro programma oppure resta dov'è, e non torna mai alla
/// principale; senza proprietaria va e torna, ogni volta. La ragione è che per
/// Windows una finestra e quelle di sua proprietà sono un gruppo: scegliere la principale
/// con ALT+TAB riporta il fuoco alla finestra del gruppo usata per ultima, cioè proprio a
/// quella da cui si voleva uscire. Per un dialogo modale è giusto, per una finestra di
/// consultazione è il difetto che gli operatori hanno segnalato. Le misure e il
/// ragionamento sono in docs/ANALISI-FINESTRE-E-FOCUS.md, §3 e §4.
/// </para>
/// <para>
/// <b>Che cosa faceva la proprietaria, e chi lo fa adesso.</b> Chiudeva queste finestre
/// insieme alla principale: ora lo fa <see cref="ChiudiTutte"/>, chiamata dalla
/// principale quando si chiude davvero, altrimenti una rubrica rimasta aperta terrebbe
/// vivo il processo con il telefono già spento. Le centrava sulla principale: ora lo fa
/// <see cref="PosizioneDellaFinestra"/>. Le teneva davanti alla principale e le riduceva
/// a icona con lei: non più, ed è il comportamento di ogni finestra indipendente. Riporre
/// la principale nell'area di notifica le lascia aperte e in ALT+TAB.
/// </para>
/// <para>
/// <c>ShowInTaskbar</c> resta dichiarato vero in ogni XAML, e FinestreInAltTabTests lo
/// difende: è quello che mette la finestra nella barra delle applicazioni e nell'elenco
/// di ALT+TAB. Togliere la proprietaria serve a uscirne, non a entrarci. E con il valore
/// falso la proprietaria tornerebbe da sola: a una finestra senza proprietaria e fuori
/// dalla barra WPF ne dà una sua, nascosta (misurato: vedi <see cref="FinestraModaleAperta"/>).
/// </para>
/// <para>
/// Vive tutto sul thread dell'interfaccia, che è l'unico da cui si aprono finestre: per
/// questo il registro non ha bisogno di sincronizzazione.
/// </para>
/// </remarks>
internal static class FinestreNonModali
{
    private static readonly Dictionary<Type, Window> Aperte = [];

    /// <summary>
    /// La finestra del tipo richiesto, se è aperta.
    /// </summary>
    /// <typeparam name="T">Tipo della finestra.</typeparam>
    /// <returns>La finestra aperta, oppure <c>null</c>.</returns>
    /// <remarks>
    /// <para>
    /// Serve a chi deve comportarsi in un altro modo quando una finestra c'è già, e non
    /// può chiederlo a <c>IsThreadModal</c> perché la finestra non è modale. Le
    /// impostazioni sono il caso che conta: la password del criterio si chiede solo a
    /// chi le apre, non a chi le riporta avanti; l'aggiornamento non si propone da solo
    /// sopra chi le sta compilando; e l'account usato all'avvio non si cambia da
    /// un'altra finestra mentre il pannello ne tiene una copia da salvare.
    /// </para>
    /// <para>
    /// Non la mostra e non la porta avanti: per quello c'è <see cref="MostraOAttiva{T}"/>.
    /// </para>
    /// </remarks>
    public static T? Aperta<T>() where T : Window
        => Aperte.TryGetValue(typeof(T), out var nota) ? nota as T : null;

    /// <summary>
    /// Mostra la finestra del tipo richiesto, oppure riporta avanti quella già aperta.
    /// </summary>
    /// <typeparam name="T">Tipo della finestra.</typeparam>
    /// <param name="crea">Come costruirla, se non c'è.</param>
    /// <param name="riferimento">
    /// La finestra da cui la si apre. Non diventa la proprietaria: serve solo a decidere
    /// dove far comparire quella nuova (vedi <see cref="PosizioneDellaFinestra.Centra"/>).
    /// </param>
    /// <param name="prepara">
    /// Cosa fare sulla finestra prima di mostrarla, e anche quando esisteva già: è il
    /// punto in cui una ricerca digitata nel campo di composizione arriva alla rubrica,
    /// o un argomento della guida diventa quello mostrato.
    /// </param>
    /// <returns>La finestra mostrata.</returns>
    public static T MostraOAttiva<T>(Func<T> crea, Window? riferimento, Action<T>? prepara = null)
        where T : Window
    {
        if (Aperte.TryGetValue(typeof(T), out var nota) && nota is T esistente)
        {
            prepara?.Invoke(esistente);

            // Ridotta a icona non si attiva da sola: resterebbe una finestra che
            // risponde ai comandi e non si vede da nessuna parte.
            if (esistente.WindowState == WindowState.Minimized)
            {
                esistente.WindowState = WindowState.Normal;
            }

            esistente.Activate();
            return esistente;
        }

        var finestra = crea();

        // NESSUNA PROPRIETARIA, DI PROPOSITO: vedi le note della classe. Con la
        // proprieta' Owner impostata ALT+TAB non riporta piu' alla finestra principale.

        // Si dimentica alla chiusura, altrimenti la pressione successiva proverebbe a
        // riattivare una finestra chiusa: mostrarla di nuovo solleverebbe un'eccezione.
        finestra.Closed += (_, _) => Aperte.Remove(typeof(T));

        Aperte[typeof(T)] = finestra;
        prepara?.Invoke(finestra);

        PosizioneDellaFinestra.Centra(finestra, riferimento);
        finestra.Show();

        return finestra;
    }

    /// <summary>
    /// Chiude tutte le finestre aperte da qui.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La chiama la finestra principale quando si chiude davvero, non quando si ripone
    /// nell'area di notifica. Senza proprietaria nessuno chiuderebbe queste finestre al
    /// suo posto, e l'applicazione si spegne quando si chiude l'ultima finestra: una
    /// rubrica dimenticata aperta terrebbe vivo il processo, con il motore telefonico già
    /// fermato e l'icona già tolta. Un BlindPhone che sembra acceso e non riceve chiamate
    /// è il guasto peggiore per un posto operatore.
    /// </para>
    /// <para>
    /// Si scorre una copia del registro, perché ogni chiusura toglie la sua finestra dal
    /// registro mentre lo si percorre.
    /// </para>
    /// </remarks>
    public static void ChiudiTutte()
    {
        foreach (var finestra in Aperte.Values.ToList())
        {
            try
            {
                finestra.Close();
            }
            catch (InvalidOperationException)
            {
                // Era gia' in chiusura per conto suo, per esempio perche' l'applicazione
                // si sta spegnendo e WPF le sta chiudendo tutte: finira' da sola.
            }
        }
    }
}
