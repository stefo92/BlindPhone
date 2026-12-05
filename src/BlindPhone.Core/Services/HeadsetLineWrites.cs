namespace BlindPhone.Core.Services;

/// <summary>
/// Le scritture della spia della linea su tutte le cuffie aperte: servono a
/// riconoscere il tasto Flash che una cuffia manda da sé quando la spia cambia.
/// </summary>
/// <remarks>
/// <para>
/// <b>Il Flash che nessuno ha premuto.</b> Il 5 dicembre 2026 una Jabra Evolve2 75,
/// collegata al PC sia con la chiavetta Link 380 sia per conto suo, rispondeva a ogni
/// accensione della spia della linea con il gancio alzato e, un millisecondo dopo, con
/// un Flash di quattro millisecondi. In conversazione il Flash vuol dire «metti in
/// attesa»: ogni chiamata a cui si rispondeva andava in attesa da sola, e tornava in
/// attesa a ogni ripresa. L'analisi è in docs/ANALISI-PAUSA-DALLA-CUFFIA.md.
/// </para>
/// <para>
/// <b>Comune a tutte le cuffie, e non una per cuffia.</b> La prima volta il Flash è
/// arrivato dalla chiavetta mentre BlindPhone scriveva la spia sulla cuffia appena
/// collegata: chi scrive e chi risponde possono essere due dispositivi diversi, perché
/// sono la stessa cuffia vista due volte. Una sola istanza per
/// <c>HeadsetMonitor</c>, condivisa dagli interpreti di tutte le cuffie che apre.
/// </para>
/// <para>
/// <b>La finestra si conta dalla fine della scrittura.</b> Una scrittura sulla Evolve2 75
/// durava fino a trecento millisecondi, e il Flash arrivava fra 11 e 212 millisecondi
/// dopo che era finita. Contando dall'inizio, nelle riprese il Flash cadeva a cavallo
/// di <see cref="HeadsetSignalInterpreter.EchoWindow"/>; contando dalla fine resta più
/// del doppio del margine. Durante la scrittura il Flash è sempre un'eco.
/// </para>
/// <para>
/// Si usa da più thread insieme: ogni cuffia scrive e legge sul proprio.
/// </para>
/// </remarks>
public sealed class HeadsetLineWrites
{
    private readonly Lock _gate = new();
    private readonly List<HeadsetLineWrite> _inProgress = [];
    private DateTimeOffset _lastEndedAt = DateTimeOffset.MinValue;
    private string? _lastDevice;

    /// <summary>
    /// Annota che sta per partire, verso una cuffia, una scrittura che cambia la spia
    /// della linea.
    /// </summary>
    /// <param name="device">Nome della cuffia su cui si scrive, per il registro.</param>
    /// <returns>La scrittura, da chiudere con <see cref="End"/> anche se non riesce.</returns>
    public HeadsetLineWrite Begin(string device)
    {
        var scrittura = new HeadsetLineWrite(device);
        lock (_gate) _inProgress.Add(scrittura);
        return scrittura;
    }

    /// <summary>Annota che una scrittura è finita, riuscita o no.</summary>
    /// <param name="write">Scrittura restituita da <see cref="Begin"/>.</param>
    /// <param name="at">Istante della fine, sullo stesso orologio delle letture.</param>
    public void End(HeadsetLineWrite write, DateTimeOffset at)
    {
        lock (_gate)
        {
            if (!_inProgress.Remove(write)) return;

            if (at >= _lastEndedAt)
            {
                _lastEndedAt = at;
                _lastDevice = write.Device;
            }
        }
    }

    /// <summary>
    /// Dice se un valore letto in questo istante può essere la risposta di una cuffia a
    /// un cambio della spia della linea.
    /// </summary>
    /// <param name="at">Istante della lettura.</param>
    /// <returns>
    /// Il cambio a cui la lettura può rispondere, o <c>null</c> se nessuna scrittura
    /// è in corso e l'ultima è finita da almeno
    /// <see cref="HeadsetSignalInterpreter.EchoWindow"/>.
    /// </returns>
    public HeadsetLineEcho? EchoAt(DateTimeOffset at)
    {
        lock (_gate)
        {
            if (_inProgress.Count > 0)
            {
                return new HeadsetLineEcho(_inProgress[^1].Device, SinceWriteEnded: null);
            }

            if (_lastDevice is { } cuffia && at - _lastEndedAt < HeadsetSignalInterpreter.EchoWindow)
            {
                // Un rapporto letto un istante prima che l'altro thread annotasse la fine
                // risulterebbe negativo: per il registro vale zero.
                var trascorso = at - _lastEndedAt;
                return new HeadsetLineEcho(cuffia, trascorso < TimeSpan.Zero ? TimeSpan.Zero : trascorso);
            }

            return null;
        }
    }
}

/// <summary>Una scrittura della spia della linea, in corso su una cuffia.</summary>
/// <remarks>Si confronta per riferimento: due scritture sulla stessa cuffia restano distinte.</remarks>
public sealed class HeadsetLineWrite
{
    internal HeadsetLineWrite(string device) => Device = device;

    /// <summary>Nome della cuffia su cui si scrive.</summary>
    public string Device { get; }
}

/// <summary>Il cambio della spia della linea a cui un valore letto può rispondere.</summary>
/// <param name="Device">Cuffia su cui è stata scritta la spia.</param>
/// <param name="SinceWriteEnded">
/// Da quanto è finita la scrittura, o <c>null</c> se era ancora in corso.
/// </param>
public readonly record struct HeadsetLineEcho(string Device, TimeSpan? SinceWriteEnded);
