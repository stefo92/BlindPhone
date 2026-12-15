// Prova del kit di sviluppo di Jabra (Jabra.NET.Sdk, Easy Call Control a piu' chiamate).
//
// Serve a rispondere, prima di toccare BlindPhone, a tre domande:
//   1. il kit parte senza chiave partner?
//   2. manda qualcosa in rete? (lo si osserva da fuori con osserva-rete.ps1)
//   3. come si comporta con una cuffia vera, e con Jabra Direct acceso?
//
// Uso:
//   prova-jabra-sdk --solo-avvio 20     avvia il kit, aspetta 20 secondi, elenca le cuffie ed esce
//   prova-jabra-sdk                      avvia il kit e apre il menu dei comandi di chiamata
//
// La chiave partner, se c'e', si passa nella variabile d'ambiente JABRA_PARTNER_KEY e
// non sulla riga di comando, dove resterebbe nella cronologia della shell. Non viene
// mai scritta nel registro.
//
// Il registro della prova finisce accanto all'eseguibile, in prova-jabra-AAAAMMGG-HHMMSS.txt.

using System.Diagnostics;
using Jabra.NET.Sdk.Core;
using Jabra.NET.Sdk.Core.Types;
using Jabra.NET.Sdk.Modules.EasyCallControl;
using Jabra.NET.Sdk.Modules.EasyCallControl.Types;

var registro = new Registro($"prova-jabra-{DateTime.Now:yyyyMMdd-HHmmss}.txt");

// UN ERRORE NON GESTITO DEVE FINIRE NEL REGISTRO, NON SOLO IN UN DUMP.
//
// Alla prima prova su una postazione il programma e' caduto lasciando soltanto la riga
// di createdump: l'eccezione e' passata sulla console e si e' persa. Questi due
// gestori la scrivono per intero prima che il processo si chiuda.
AppDomain.CurrentDomain.UnhandledException += (_, e) =>
    registro.Scrivi($"ERRORE NON GESTITO, il programma si chiude: {e.ExceptionObject}");
TaskScheduler.UnobservedTaskException += (_, e) =>
{
    registro.Scrivi($"ERRORE in un'operazione non attesa: {e.Exception}");
    e.SetObserved();
};

registro.Scrivi($"Registro della prova: {registro.Percorso}");

int? soloAvvio = null;
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--solo-avvio" && i + 1 < args.Length && int.TryParse(args[i + 1], out var secondi)) soloAvvio = secondi;
}

var chiave = Environment.GetEnvironmentVariable("JABRA_PARTNER_KEY");
registro.Scrivi($"Prova del kit Jabra, processo {Environment.ProcessId}, chiave partner {(string.IsNullOrWhiteSpace(chiave) ? "ASSENTE" : "presente (non registrata)")}");

// ---------------------------------------------------------------------------
// Avvio del kit
// ---------------------------------------------------------------------------

IManualApi sdk;
try
{
    var config = new Config(
        partnerKey: string.IsNullOrWhiteSpace(chiave) ? null : chiave,
        appId: "blindphone-prova",
        appName: "BlindPhone (prova)");

    sdk = Init.InitManualSdk(config);
}
catch (Exception ex)
{
    registro.Scrivi($"AVVIO NON RIUSCITO in InitManualSdk: {ex.GetType().Name}: {ex.Message}");
    return 2;
}

var api = (IApi)sdk;

Osserva(api.LogEvents, "registro del kit", e => registro.Scrivi($"[kit {e.Level}/{e.Layer}] {e.Message}"));
Osserva(api.ReadyEvents, "avvio del kit", e => registro.Scrivi($"Kit pronto: connettore {e.Version}, Jabra Direct installato: {e.JabraDirectInstalled}"));
api.FatalError += (_, e) => registro.Scrivi($"ERRORE FATALE segnalato dal kit: {e}");
Osserva(api.DeviceAdded, "cuffie collegate", d => registro.Scrivi($"Cuffia collegata: {Descrivi(d)}"));
Osserva(api.DeviceRemoved, "cuffie scollegate", d => registro.Scrivi($"Cuffia scollegata: {d.Name}"));

var scansione = new TaskCompletionSource();
Osserva(api.InitialScanComplete, "prima ricerca", _ => scansione.TrySetResult());

var cronometro = Stopwatch.StartNew();
try
{
    await sdk.Start();
}
catch (Exception ex)
{
    registro.Scrivi($"AVVIO NON RIUSCITO in Start: {ex.GetType().Name}: {ex.Message}");
    return 3;
}

registro.Scrivi($"Kit avviato in {cronometro.ElapsedMilliseconds} ms, versione {api.GetSdkVersion()}");

if (await Task.WhenAny(scansione.Task, Task.Delay(TimeSpan.FromSeconds(15))) != scansione.Task)
{
    registro.Scrivi("La prima ricerca delle cuffie non si e' conclusa entro 15 secondi");
}
else
{
    registro.Scrivi($"Prima ricerca delle cuffie conclusa dopo {cronometro.ElapsedMilliseconds} ms");
}

try
{
    registro.Scrivi($"Versione del connettore: {await api.GetDeviceConnectorVersion()}");
}
catch (Exception ex)
{
    registro.Scrivi($"Versione del connettore non disponibile: {ex.Message}");
}

foreach (var connettore in Process.GetProcessesByName("jabra-device-connector"))
{
    registro.Scrivi($"Processo del connettore: pid {connettore.Id}, {SafePath(connettore)}");
}

registro.Scrivi($"Cuffie trovate: {api.CurrentDevices.Count}");
foreach (var d in api.CurrentDevices) registro.Scrivi($"  {Descrivi(d)}");

if (soloAvvio is { } attesa)
{
    registro.Scrivi($"Modalita' solo avvio: resto acceso {attesa} secondi");
    await Task.Delay(TimeSpan.FromSeconds(attesa));
    registro.Scrivi($"Fine. Cuffie trovate: {api.CurrentDevices.Count}");
    return 0;
}

if (Console.IsInputRedirected)
{
    registro.Scrivi("Il menu dei comandi richiede una console vera: lancia il programma da una finestra del terminale, oppure usa --solo-avvio");
    return 5;
}

// ---------------------------------------------------------------------------
// Easy Call Control, a piu' chiamate
// ---------------------------------------------------------------------------

var fabbrica = new EasyCallControlFactory(api);
var cuffia = api.CurrentDevices.FirstOrDefault(fabbrica.SupportsEasyCallControl);

while (cuffia is null)
{
    registro.Scrivi("Nessuna cuffia con Easy Call Control: collegane una (Esc per uscire)");
    var collegata = new TaskCompletionSource<IDevice>();
    using var sub = Osserva(api.DeviceAdded, "attesa della cuffia", d => { if (fabbrica.SupportsEasyCallControl(d)) collegata.TrySetResult(d); });

    while (!collegata.Task.IsCompleted)
    {
        if (Console.KeyAvailable && Console.ReadKey(true).Key == ConsoleKey.Escape) return 0;
        await Task.Delay(200);
    }

    cuffia = collegata.Task.Result;
}

registro.Scrivi($"Uso la cuffia {Descrivi(cuffia)}");

IMultiCallControl chiamate;
try
{
    chiamate = await fabbrica.CreateMultiCallControl(cuffia);
}
catch (Exception ex)
{
    registro.Scrivi($"Easy Call Control non creato: {ex.GetType().Name}: {ex.Message}");
    return 4;
}

// Gli eventi qui sotto sono il cuore della prova: dicono che cosa il kit ha capito dai
// pulsanti della cuffia. Ognuno porta l'ora al millesimo, per confrontarli con il
// momento in cui si e' premuto.
Osserva(chiamate.OngoingCalls, "chiamate in corso", n => registro.Scrivi($"EVENTO chiamate in corso: {n}"));
Osserva(chiamate.MuteState, "microfono", s => registro.Scrivi($"EVENTO microfono: {s}"));
Osserva(chiamate.HoldState, "attesa", s => registro.Scrivi($"EVENTO attesa: {s}"));
Osserva(chiamate.RingState, "squillo", s => registro.Scrivi($"EVENTO squillo: {s}"));
Osserva(chiamate.SwapRequest, "alterna", _ => registro.Scrivi("EVENTO richiesta di alternare le chiamate"));
Osserva(chiamate.OnDisconnect, "disconnessione", _ => registro.Scrivi("EVENTO cuffia disconnessa dal controllo di chiamata"));

Console.WriteLine();
Console.WriteLine("Comandi (come li darebbe BlindPhone):");
Console.WriteLine("  1  squilla una chiamata in arrivo (15 s): rispondi o rifiuta dalla cuffia");
Console.WriteLine("  A  rispondi da tastiera alla chiamata che squilla (mette in attesa quella in corso)");
Console.WriteLine("  R  rifiuta da tastiera la chiamata che squilla");
Console.WriteLine("  2  avvia una chiamata in uscita");
Console.WriteLine("  3  chiudi la chiamata in corso");
Console.WriteLine("  4  metti in attesa     5  riprendi");
Console.WriteLine("  6  silenzia            7  riattiva il microfono");
Console.WriteLine("  8  risposta da tastiera e chiusura 0,6 s dopo (il caso del 26 novembre)");
Console.WriteLine("  Q  esci");
Console.WriteLine("Le pressioni dei pulsanti della cuffia compaiono come EVENTO.");
Console.WriteLine();

while (true)
{
    var tasto = char.ToUpperInvariant(Console.ReadKey(true).KeyChar);

    try
    {
        switch (tasto)
        {
            case '1':
                registro.Scrivi("COMANDO squillo in arrivo");
                Squilla();
                break;

            case 'A':
                registro.Scrivi("COMANDO rispondi da tastiera");
                await chiamate.AcceptIncomingCall(AcceptIncomingCallBehavior.HoldCurrent);
                break;

            case 'R':
                registro.Scrivi("COMANDO rifiuta da tastiera");
                await chiamate.RejectIncomingCall();
                break;

            case '2':
                registro.Scrivi("COMANDO chiamata in uscita");
                await chiamate.StartCall();
                break;

            case '3':
                registro.Scrivi("COMANDO chiudi");
                await chiamate.EndCall();
                break;

            case '4':
                registro.Scrivi("COMANDO attesa");
                await chiamate.Hold();
                break;

            case '5':
                registro.Scrivi("COMANDO riprendi");
                await chiamate.Resume();
                break;

            case '6':
                registro.Scrivi("COMANDO silenzia");
                await chiamate.Mute();
                break;

            case '7':
                registro.Scrivi("COMANDO riattiva");
                await chiamate.Unmute();
                break;

            case '8':
                // Lo scenario che ha rotto la lettura grezza: chiusura mentre la cuffia sta
                // ancora confermando la linea. Dopo, una nuova chiamata da tastiera non deve
                // produrre nessun EVENTO di chiusura.
                registro.Scrivi("COMANDO scenario 26 novembre: squillo, risposta da tastiera, chiusura dopo 600 ms");
                Squilla();
                await Task.Delay(1_000);
                await chiamate.AcceptIncomingCall(AcceptIncomingCallBehavior.HoldCurrent);
                await Task.Delay(600);
                await chiamate.EndCall();
                registro.Scrivi("Scenario: ora la chiamata successiva, da tastiera, fra 5 secondi");
                await Task.Delay(5_000);
                Squilla();
                await Task.Delay(1_000);
                await chiamate.AcceptIncomingCall(AcceptIncomingCallBehavior.HoldCurrent);
                registro.Scrivi("Scenario: chiamata successiva accettata. Se nei prossimi 3 secondi compare 'chiamate in corso: 0', il guasto c'e' anche qui");
                await Task.Delay(3_000);
                registro.Scrivi("Scenario concluso: chiudi con 3 o dalla cuffia");
                break;

            case 'Q':
                registro.Scrivi("COMANDO esci");
                await chiamate.Teardown();
                return 0;
        }
    }
    catch (Exception ex)
    {
        registro.Scrivi($"Comando {tasto} non riuscito: {ex.GetType().Name}: {ex.Message}");
    }
}

// Ogni flusso del kit si ascolta con un gestore degli errori. Senza, un errore segnalato
// dal kit su un flusso — la cuffia staccata, il controllo di chiamata preso da un altro
// programma — viene rilanciato dalla libreria Rx sul thread del kit, e il processo cade.
IDisposable Osserva<T>(IObservable<T> sorgente, string nome, Action<T> azione)
    => sorgente.Subscribe(
        valore =>
        {
            try { azione(valore); }
            catch (Exception ex) { registro.Scrivi($"ERRORE nel gestore di '{nome}': {ex}"); }
        },
        errore => registro.Scrivi($"ERRORE segnalato dal kit su '{nome}': {errore}"),
        () => registro.Scrivi($"Il kit ha chiuso il flusso '{nome}'"));

// Lo squillo dura finche' qualcuno risponde, rifiuta o scade: non lo si aspetta, ma il suo
// esito, e il suo eventuale errore, vanno nel registro.
void Squilla()
{
    registro.Scrivi("Squillo in arrivo segnalato alla cuffia (15 s)");
    _ = Task.Run(async () =>
    {
        try
        {
            var risposta = await chiamate!.SignalIncomingCall(15_000);
            registro.Scrivi($"ESITO squillo: {(risposta ? "accettata" : "rifiutata o scaduta")}");
        }
        catch (Exception ex)
        {
            registro.Scrivi($"ERRORE nello squillo: {ex}");
        }
    });
}

static string Descrivi(IDevice d)
    => $"{d.Name}, {d.VendorId:X4}:{d.ProductId:X4}, tipo {d.Type}, collegamenti [{string.Join(", ", d.CurrentConnections.Select(c => c.Type))}]";

static string SafePath(Process p)
{
    try { return p.MainModule?.FileName ?? "percorso sconosciuto"; }
    catch { return "percorso non leggibile"; }
}

/// <summary>Scrive sulla console e nel file della prova, con l'ora al millesimo.</summary>
/// <remarks>
/// Il file va accanto all'eseguibile; se quella cartella non e' scrivibile — una copia in
/// Programmi, o il programma lanciato da dentro lo zip — va nella cartella temporanea.
/// Scrivere il registro non deve mai essere la causa per cui la prova cade.
/// </remarks>
sealed class Registro
{
    private readonly Lock _gate = new();

    public Registro(string nome)
    {
        Percorso = Path.Combine(AppContext.BaseDirectory, nome);
        try
        {
            File.AppendAllText(Percorso, string.Empty);
        }
        catch (Exception)
        {
            Percorso = Path.Combine(Path.GetTempPath(), nome);
        }
    }

    /// <summary>Dove finisce il registro.</summary>
    public string Percorso { get; }

    public void Scrivi(string riga)
    {
        var testo = $"{DateTime.Now:HH:mm:ss.fff} {riga}";
        lock (_gate)
        {
            Console.WriteLine(testo);
            try { File.AppendAllText(Percorso, testo + Environment.NewLine); }
            catch (Exception) { /* resta la console */ }
        }
    }
}
