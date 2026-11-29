using System.Collections.Concurrent;
using BlindPhone.Audio;
using NAudio.CoreAudioApi;
using SIPSorcery.Media;
using SIPSorceryMedia.Abstractions;
using Xunit;

namespace BlindPhone.Windows.Tests;

/// <summary>
/// Microfono e cuffia si aprono e si riaprono una volta alla volta, anche quando il
/// primo pacchetto arriva mentre l'apertura è in corso.
/// </summary>
/// <remarks>
/// <para>
/// <b>Nasce dalla prova del 29 novembre 2026 sulla linea TIM portata dal FRITZ!Box
/// 7590.</b> Il centralino manda il tono di libero in G.722 a 16 kHz già con il
/// <c>183</c>, e il primo pacchetto è arrivato 3 ms dopo l'apertura del microfono,
/// mentre la cuffia si stava aprendo per 8 kHz. Dal thread della rete il cambio di
/// frequenza ha riaperto la cuffia in parallelo: una delle due aperture ha smontato il
/// dispositivo dell'altra, e il tono di libero non si è sentito.
/// </para>
/// <para>
/// Nessuna prova apre i dispositivi veri. L'aggancio <c>DeviceOpening</c> rallenta
/// l'apertura come fa WASAPI e poi solleva un'eccezione, che per il punto audio vale un
/// dispositivo che non si apre: si controlla chi entra nell'apertura e quando, non che
/// cosa suona.
/// </para>
/// </remarks>
public sealed class AperturaDeiDispositiviTests
{
    private static readonly TimeSpan Attesa = TimeSpan.FromSeconds(10);

    /// <summary>Quanto dura l'apertura finta della cuffia: più di quella vera, per allargare la finestra.</summary>
    private static readonly TimeSpan AperturaLenta = TimeSpan.FromMilliseconds(300);

    /// <summary>Un pacchetto del tono di libero come lo manda il FRITZ!Box: G.722, 20 ms.</summary>
    private static EncodedAudioFrame PacchettoG722()
        => new(0, new AudioFormat(SDPWellKnownMediaFormatsEnum.G722), 20, new byte[160]);

    [Fact]
    public async Task UnPacchettoCheArrivaMentreLaCuffiaSiApreNonLaRiapreInParallelo()
    {
        await using var motore = new NAudioEngine();
        using var puntoAudio = new SipAudioEndPoint(new AudioEncoder(), new AudioEncoder(), motore);

        var dentro = 0;
        var massimo = 0;
        var cuffia = new ConcurrentQueue<int>();
        using var cuffiaInApertura = new ManualResetEventSlim();

        puntoAudio.DeviceOpening = (flusso, frequenza) =>
        {
            var ora = Interlocked.Increment(ref dentro);
            AggiornaMassimo(ref massimo, ora);

            try
            {
                if (flusso != DataFlow.Render) return;

                cuffia.Enqueue(frequenza);

                if (!cuffiaInApertura.IsSet)
                {
                    cuffiaInApertura.Set();
                    Thread.Sleep(AperturaLenta);
                }
            }
            finally
            {
                Interlocked.Decrement(ref dentro);
            }

            throw new InvalidOperationException("dispositivo finto");
        };

        var avvio = Task.Run(() => puntoAudio.StartAudio());
        Assert.True(cuffiaInApertura.Wait(Attesa));

        // Il primo pacchetto del tono, dal thread della rete, a cuffia in apertura.
        var pacchetto = Task.Run(() => puntoAudio.GotEncodedMediaFrame(PacchettoG722()));

        await Task.WhenAll(avvio, pacchetto).WaitAsync(Attesa);

        Assert.Equal(1, massimo);

        // La cuffia si riapre una volta, dopo, alla frequenza del pacchetto.
        Assert.Equal([8000, 16000], cuffia.ToArray());
    }

    [Fact]
    public async Task UnPacchettoArrivatoPrimaDellAvvioFaAprireLaCuffiaGiaAllaSuaFrequenza()
    {
        // Se il pacchetto arriva prima che l'audio parta, il formato lo prende l'avvio
        // stesso: un'apertura sola, gia' a 16 kHz.
        await using var motore = new NAudioEngine();
        using var puntoAudio = new SipAudioEndPoint(new AudioEncoder(), new AudioEncoder(), motore);

        var cuffia = new ConcurrentQueue<int>();

        puntoAudio.DeviceOpening = (flusso, frequenza) =>
        {
            if (flusso == DataFlow.Render) cuffia.Enqueue(frequenza);
            throw new InvalidOperationException("dispositivo finto");
        };

        puntoAudio.GotEncodedMediaFrame(PacchettoG722());
        await puntoAudio.StartAudio();

        Assert.Equal([16000], cuffia.ToArray());
    }

    [Fact]
    public async Task LaChiusuraAspettaCheLAperturaInCorsoFinisca()
    {
        // La chiamata chiusa mentre l'audio si apre: senza blocco la chiusura smontava
        // una catena ancora in costruzione, e l'apertura finiva su campi azzerati.
        await using var motore = new NAudioEngine();
        using var puntoAudio = new SipAudioEndPoint(new AudioEncoder(), new AudioEncoder(), motore);

        var aperturaFinita = false;
        using var cuffiaInApertura = new ManualResetEventSlim();

        puntoAudio.DeviceOpening = (flusso, _) =>
        {
            if (flusso == DataFlow.Render)
            {
                cuffiaInApertura.Set();
                Thread.Sleep(AperturaLenta);
                Volatile.Write(ref aperturaFinita, true);
            }

            throw new InvalidOperationException("dispositivo finto");
        };

        var avvio = Task.Run(() => puntoAudio.StartAudio());
        Assert.True(cuffiaInApertura.Wait(Attesa));

        var chiusa = false;
        var chiusura = Task.Run(() =>
        {
            puntoAudio.CloseAudio();
            chiusa = Volatile.Read(ref aperturaFinita);
        });

        await Task.WhenAll(avvio, chiusura).WaitAsync(Attesa);

        Assert.True(chiusa);
    }

    private static void AggiornaMassimo(ref int massimo, int valore)
    {
        int attuale;

        do
        {
            attuale = Volatile.Read(ref massimo);
            if (valore <= attuale) return;
        }
        while (Interlocked.CompareExchange(ref massimo, valore, attuale) != attuale);
    }
}
