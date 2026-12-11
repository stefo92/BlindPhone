namespace BlindPhone.Core.Services;

/// <summary>Verso in cui si scorrono le finestre di BlindPhone.</summary>
public enum VersoDelGiro
{
    /// <summary>Verso la finestra usata prima di quella in cui ci si trova.</summary>
    Avanti,

    /// <summary>Verso la finestra usata meno di recente.</summary>
    Indietro,
}

/// <summary>La finestra scelta, con il suo posto nel giro.</summary>
/// <typeparam name="T">Tipo della finestra.</typeparam>
/// <param name="Finestra">Finestra da portare davanti.</param>
/// <param name="Posizione">
/// Posto nel giro, contato da 1. La finestra da cui il giro è partito è la 1, quella
/// usata prima di lei la 2, e così via.
/// </param>
/// <param name="Totale">Quante finestre ci sono nel giro.</param>
public sealed record TappaDelGiro<T>(T Finestra, int Posizione, int Totale);

/// <summary>
/// Decide quale finestra di BlindPhone portare davanti con il comando «finestra
/// successiva» e con il suo rovescio.
/// </summary>
/// <typeparam name="T">
/// Tipo della finestra. Nell'applicazione è la finestra WPF; qui resta un tipo
/// qualunque perché la regola si possa provare senza aprire finestre.
/// </typeparam>
/// <remarks>
/// <para>
/// <b>L'ordine è quello d'uso</b>, dal più recente: chi passa da una finestra all'altra
/// cerca quasi sempre quella da cui è appena venuto, per esempio la principale dopo aver
/// guardato un numero in rubrica. Per questo la prima pressione porta alla finestra
/// usata <b>prima</b> di quella corrente, come ALT+TAB premuto e lasciato.
/// </para>
/// <para>
/// <b>Ripetendo, l'elenco resta fermo finché il modificatore resta giù.</b> È il modello
/// di ALT+TAB, che ogni utente di Windows conosce già: tenendo giù ALT si scorrono le
/// finestre una dopo l'altra; lasciandolo, il giro finisce lì. Le alternative scartate:
/// </para>
/// <list type="bullet">
///   <item><description>
///   <b>Riordinare a ogni pressione.</b> Con tre finestre si rimbalzerebbe per sempre fra
///   le due più recenti, e la terza si raggiungerebbe solo all'indietro: chi ascolta
///   sentirebbe due titoli alternarsi senza capire perché il terzo non arriva mai.
///   </description></item>
///   <item><description>
///   <b>Chiudere il giro dopo qualche secondo.</b> Il comportamento dipenderebbe da
///   quanto si aspetta fra una pressione e l'altra, e chi aspetta di sentire il titolo
///   letto dallo screen reader aspetta sempre un tempo diverso. Il dito sul tasto,
///   invece, si sente.
///   </description></item>
///   <item><description>
///   <b>Un ordine fisso</b>, per esempio quello di apertura. Sarebbe prevedibile, ma la
///   prima pressione non riporterebbe dove si era: il gesto più frequente costerebbe
///   ogni volta un giro intero.
///   </description></item>
/// </list>
/// <para>
/// Le finestre attraversate durante il giro <b>non contano come usate</b>: conta solo
/// quella su cui il giro si ferma. Così, lasciato il modificatore, la finestra
/// precedente è quella da cui si era partiti, come con ALT+TAB, e non una di passaggio.
/// </para>
/// <para>
/// <b>All'indietro</b> si percorre lo stesso elenco al contrario. Premuto e lasciato,
/// porta alla finestra usata meno di recente.
/// </para>
/// <para>
/// <b>Da fuori</b>, cioè senza una finestra di BlindPhone attiva — è il caso di una
/// combinazione globale assegnata dall'operatore — avanti porta alla finestra usata per
/// ultima, indietro a quella usata meno di recente.
/// </para>
/// <para>
/// Il giro si chiude quando chi lo usa lo dice (<see cref="Chiudi"/>) oppure quando le
/// cose cambiano sotto: un'altra finestra prende il fuoco, se ne apre o se ne chiude
/// una. Vive sul thread dell'interfaccia, che è l'unico da cui si passano le finestre:
/// per questo non ha sincronizzazione.
/// </para>
/// </remarks>
public sealed class GiroDelleFinestre<T>
    where T : class
{
    /// <summary>Finestre in ordine d'uso, dalla più recente.</summary>
    private readonly List<T> _usoRecente = [];

    /// <summary>L'elenco fermato all'inizio del giro in corso, oppure <c>null</c>.</summary>
    private List<T>? _giro;

    /// <summary>Indice, nel giro in corso, della finestra portata davanti per ultima.</summary>
    private int _tappa;

    /// <summary>Finestre in ordine d'uso, dalla più recente.</summary>
    public IReadOnlyList<T> UsoRecente => _usoRecente;

    /// <summary>Indica se c'è un giro in corso.</summary>
    public bool InCorso => _giro is not null;

    /// <summary>Registra che una finestra è stata usata: ha preso il fuoco.</summary>
    /// <param name="finestra">Finestra usata.</param>
    /// <remarks>
    /// Durante un giro, il fuoco che arriva alla finestra appena portata davanti è
    /// l'effetto del giro stesso e non conta: vedi le note della classe. Il fuoco che
    /// arriva a qualunque altra finestra vuol dire che l'operatore è andato altrove, e il
    /// giro finisce.
    /// </remarks>
    public void Usata(T finestra)
    {
        if (_giro is { } giro)
        {
            if (ReferenceEquals(giro[_tappa], finestra)) return;

            Chiudi();
        }

        PortaInCima(finestra);
    }

    /// <summary>Dimentica le finestre che non ci sono più.</summary>
    /// <param name="esistenti">Finestre ancora aperte.</param>
    /// <remarks>
    /// Una finestra chiusa non torna: tenerla in elenco la terrebbe viva in memoria per
    /// tutta la sessione.
    /// </remarks>
    public void Conserva(IEnumerable<T> esistenti)
    {
        var insieme = new HashSet<T>(esistenti, ReferenceEqualityComparer.Instance);
        _usoRecente.RemoveAll(finestra => !insieme.Contains(finestra));
    }

    /// <summary>
    /// Chiude il giro in corso: la finestra su cui si è fermato diventa la più recente.
    /// </summary>
    public void Chiudi()
    {
        if (_giro is not { } giro) return;

        var arrivo = giro[_tappa];
        _giro = null;

        PortaInCima(arrivo);
    }

    /// <summary>
    /// Lascia cadere il giro in corso senza contare come usata la finestra su cui si
    /// era fermato.
    /// </summary>
    /// <remarks>
    /// Serve quando la finestra scelta non è venuta davanti: contarla come usata la
    /// farebbe diventare la «precedente» di una finestra in cui l'operatore non è mai
    /// arrivato.
    /// </remarks>
    public void Annulla() => _giro = null;

    /// <summary>
    /// Le finestre aperte nell'ordine del giro: prima la corrente, poi le altre dalla più
    /// recente.
    /// </summary>
    /// <param name="aperte">Finestre fra cui scegliere, nell'ordine in cui sono state aperte.</param>
    /// <param name="corrente">Finestra in cui ci si trova, oppure <c>null</c>.</param>
    /// <remarks>
    /// Una finestra aperta che non ha mai preso il fuoco va in fondo, nell'ordine di
    /// apertura: non è stata usata, ma esiste e va raggiunta.
    /// </remarks>
    public IReadOnlyList<T> Ordina(IReadOnlyList<T> aperte, T? corrente)
    {
        var elenco = new List<T>(aperte.Count);

        if (corrente is not null && Contiene(aperte, corrente)) elenco.Add(corrente);

        foreach (var finestra in _usoRecente)
        {
            if (Contiene(aperte, finestra) && !Contiene(elenco, finestra)) elenco.Add(finestra);
        }

        foreach (var finestra in aperte)
        {
            if (!Contiene(elenco, finestra)) elenco.Add(finestra);
        }

        return elenco;
    }

    /// <summary>
    /// Sceglie la finestra da portare davanti.
    /// </summary>
    /// <param name="aperte">Finestre fra cui scegliere, nell'ordine in cui sono state aperte.</param>
    /// <param name="corrente">
    /// Finestra in cui ci si trova, oppure <c>null</c> se nessuna finestra di BlindPhone è
    /// attiva.
    /// </param>
    /// <param name="verso">Verso del giro.</param>
    /// <returns>
    /// La finestra scelta e il suo posto, oppure <c>null</c> se non c'è un'altra finestra
    /// in cui andare.
    /// </returns>
    /// <remarks>
    /// Il giro in corso prosegue solo se l'operatore è ancora nella finestra in cui il
    /// giro l'ha portato e le finestre aperte sono le stesse. Altrimenti ne comincia uno
    /// nuovo, dall'ordine d'uso di adesso.
    /// </remarks>
    public TappaDelGiro<T>? Scegli(IReadOnlyList<T> aperte, T? corrente, VersoDelGiro verso)
    {
        if (!Prosegue(aperte, corrente))
        {
            Chiudi();

            var elenco = Ordina(aperte, corrente);
            if (elenco.Count == 0) return null;

            var dentro = corrente is not null && ReferenceEquals(elenco[0], corrente);

            // Solo la finestra in cui ci si trova: non c'e' dove andare.
            if (dentro && elenco.Count == 1) return null;

            _giro = [.. elenco];

            // Da fuori si entra nel giro: avanti sulla prima, indietro sull'ultima. Da
            // dentro si parte dalla corrente, che e' la prima.
            _tappa = dentro ? 0 : verso == VersoDelGiro.Avanti ? -1 : 0;
        }

        var giro = _giro!;
        var totale = giro.Count;

        _tappa = verso == VersoDelGiro.Avanti
            ? (_tappa + 1) % totale
            : (_tappa - 1 + totale) % totale;

        return new TappaDelGiro<T>(giro[_tappa], _tappa + 1, totale);
    }

    private bool Prosegue(IReadOnlyList<T> aperte, T? corrente)
        => _giro is { } giro
           && corrente is not null
           && ReferenceEquals(giro[_tappa], corrente)
           && giro.Count == aperte.Count
           && aperte.All(finestra => Contiene(giro, finestra));

    private void PortaInCima(T finestra)
    {
        _usoRecente.RemoveAll(f => ReferenceEquals(f, finestra));
        _usoRecente.Insert(0, finestra);
    }

    private static bool Contiene(IReadOnlyList<T> elenco, T finestra)
    {
        foreach (var f in elenco)
        {
            if (ReferenceEquals(f, finestra)) return true;
        }

        return false;
    }
}

/// <summary>
/// Le frasi del passaggio fra le finestre di BlindPhone.
/// </summary>
/// <remarks>
/// <para>
/// <b>Il titolo lo legge già lo screen reader.</b> Quando una finestra viene davanti NVDA
/// e JAWS ne dicono il titolo e il controllo che ha il fuoco: ripeterlo farebbe sentire
/// due volte la stessa parola. Con lo screen reader BlindPhone dice solo il posto nel
/// giro; senza, quando a parlare è solo la voce di BlindPhone, il titolo lo dice lei.
/// </para>
/// <para>
/// <b>«Finestra 2 di 3», e non «2 di 3».</b> «2 di 3» è come gli screen reader dicono la
/// posizione in un elenco: detto subito dopo il controllo che ha il fuoco, per esempio
/// un elenco di contatti, sembrerebbe il numero della riga.
/// </para>
/// <para>
/// Le frasi scrivono l'apostrofo al posto delle lettere accentate, come tutte le altre
/// frasi pronunciate di BlindPhone.
/// </para>
/// </remarks>
public static class AnnunciDelGiro
{
    /// <summary>Detto quando non c'è un'altra finestra in cui andare.</summary>
    public const string NessunAltra = "Nessun'altra finestra di BlindPhone aperta";

    /// <summary>Detto quando nessuna finestra di BlindPhone è visibile.</summary>
    public const string NessunaAperta = "Nessuna finestra di BlindPhone aperta";

    /// <summary>Quello che si dice dopo aver portato davanti una finestra.</summary>
    /// <param name="titolo">Titolo della finestra.</param>
    /// <param name="posizione">Posto nel giro, contato da 1.</param>
    /// <param name="totale">Finestre nel giro.</param>
    /// <param name="titoloGiaLetto">
    /// <c>true</c> se uno screen reader è in esecuzione e il titolo lo dice già lui.
    /// </param>
    public static string Arrivo(string? titolo, int posizione, int totale, bool titoloGiaLetto)
        => titoloGiaLetto
            ? $"Finestra {posizione} di {totale}"
            : $"{Titolo(titolo)}, finestra {posizione} di {totale}";

    /// <summary>Detto quando una finestra modale blocca le altre.</summary>
    /// <param name="titolo">Titolo della finestra modale, oppure <c>null</c> se non si sa quale sia.</param>
    /// <remarks>
    /// Le altre finestre sono disabilitate finché quella resta aperta: portarne davanti
    /// una farebbe sentire un titolo e poi nessun tasto risponderebbe. Si dice invece
    /// che cosa le blocca e come sbloccarle.
    /// </remarks>
    public static string ModaleAperta(string? titolo)
        => string.IsNullOrWhiteSpace(titolo)
            ? "E' aperta una finestra che chiede una risposta: chiudila per passare alle altre"
            : $"E' aperta la finestra {titolo.Trim()}: chiudila per passare alle altre";

    /// <summary>Detto quando Windows non ha lasciato venire davanti la finestra scelta.</summary>
    /// <param name="titolo">Titolo della finestra scelta.</param>
    public static string NonRiuscito(string? titolo)
        => $"Non e' stato possibile portare davanti la finestra {Titolo(titolo)}";

    private static string Titolo(string? titolo)
        => string.IsNullOrWhiteSpace(titolo) ? "senza titolo" : titolo.Trim();
}
