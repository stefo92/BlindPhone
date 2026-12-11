using System.Diagnostics;

namespace BlindPhone.Audio;

/// <summary>Chi riceve un battito a ogni pacchetto da mandare.</summary>
internal interface IPacedSource
{
    /// <summary>Durata di un pacchetto, in millisecondi.</summary>
    int PacketMilliseconds { get; }

    /// <summary>Manda il pacchetto successivo.</summary>
    void SendPacedFrame();
}

/// <summary>
/// Il ritmo di invio per le chiamate che non hanno un microfono a dettarlo.
/// </summary>
/// <remarks>
/// <para>
/// Di solito è la scheda audio a dare il tempo: ogni venti millisecondi di microfono
/// parte un pacchetto. Un cliente in attesa, una richiamata del collega o una chiamata
/// sull'interno d'appoggio non hanno microfono, e i pacchetti devono partire lo stesso,
/// alla stessa cadenza: il centralino si aspetta un flusso regolare, e un flusso che si
/// ferma viene chiuso per inattività.
/// </para>
/// <para>
/// Un thread solo per tutte, che parte al primo iscritto e finisce con l'ultimo. Il
/// tempo lo misura un cronometro, non il numero di giri: Windows sveglia un thread ogni
/// quindici millisecondi circa, e contando i giri il flusso andrebbe più lento del
/// dovuto. Così i pacchetti dovuti partono tutti, al massimo due per volta.
/// </para>
/// </remarks>
internal static class FramePacer
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<IPacedSource, double> NextDue = [];
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static Thread? _thread;

    /// <summary>Iscrive una sorgente: da adesso riceve un battito a ogni pacchetto.</summary>
    /// <param name="source">Sorgente da iscrivere.</param>
    public static void Register(IPacedSource source)
    {
        lock (Gate)
        {
            if (NextDue.ContainsKey(source)) return;
            NextDue[source] = Clock.Elapsed.TotalMilliseconds;

            if (_thread is not null) return;

            _thread = new Thread(Run)
            {
                IsBackground = true,
                Name = "BlindPhone ritmo audio",
                Priority = ThreadPriority.AboveNormal,
            };

            _thread.Start();
        }
    }

    /// <summary>Toglie una sorgente.</summary>
    /// <param name="source">Sorgente da togliere.</param>
    public static void Unregister(IPacedSource source)
    {
        lock (Gate) NextDue.Remove(source);
    }

    private static void Run()
    {
        while (true)
        {
            List<IPacedSource> due = [];

            lock (Gate)
            {
                if (NextDue.Count == 0)
                {
                    _thread = null;
                    return;
                }

                var now = Clock.Elapsed.TotalMilliseconds;

                foreach (var source in NextDue.Keys.ToList())
                {
                    var interval = Math.Max(10, source.PacketMilliseconds);
                    var next = NextDue[source];

                    // Dopo un blocco lungo non si recupera tutto in una raffica: si
                    // riparte da adesso.
                    if (now - next > 10 * interval) next = now - interval;

                    var sent = 0;
                    while (next <= now && sent < 2)
                    {
                        due.Add(source);
                        next += interval;
                        sent++;
                    }

                    NextDue[source] = next;
                }
            }

            foreach (var source in due)
            {
                try
                {
                    source.SendPacedFrame();
                }
                catch
                {
                    // Una sorgente che fallisce non deve fermare le altre: il suo errore
                    // l'ha già scritto lei nel registro.
                }
            }

            Thread.Sleep(5);
        }
    }
}
