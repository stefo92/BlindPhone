namespace BlindPhone.Core.Domain;

/// <summary>
/// Come l'account manda i toni dei tasti premuti durante una conversazione.
/// </summary>
/// <remarks>
/// <para>
/// <b>Esiste perché un tono perso non si sente.</b> L'operatore preme «1» davanti al
/// risponditore automatico di un altro ente, e se la controparte non riconosce il modo in
/// cui il tono è arrivato non succede niente: nessun errore, nessun segnale. Chi guarda lo
/// schermo ha almeno il menu del risponditore che non cambia; chi non lo guarda ripete il
/// tasto, poi riaggancia e richiama.
/// </para>
/// <para>
/// La prova V3 dell'analisi sulle impostazioni degli account (docs/ANALISI-ACCOUNT-SIP.md)
/// l'ha mostrato sulla libreria in uso: verso una controparte che <b>non</b> dichiara
/// <c>telephone-event</c> nella descrizione di sessione, i toni partivano comunque come
/// eventi RFC 4733 sul tipo 101, che nessuno aveva negoziato, e andavano persi.
/// </para>
/// </remarks>
public enum DtmfMethod
{
    /// <summary>
    /// Eventi RFC 4733 se la controparte dichiara <c>telephone-event</c>, altrimenti toni
    /// mescolati alla voce. È il predefinito: cambia qualcosa solo nel caso in cui, prima,
    /// i toni andavano persi.
    /// </summary>
    Auto,

    /// <summary>Sempre eventi RFC 4733 (ex 2833), come prima dell'introduzione della scelta.</summary>
    Rfc4733,

    /// <summary>Sempre toni mescolati alla voce: per le destinazioni che riconoscono solo quelli.</summary>
    InBand,

    /// <summary>
    /// Richiesta SIP INFO con <c>application/dtmf-relay</c>, per i centralini che vogliono
    /// i toni nella segnalazione.
    /// </summary>
    SipInfo,
}

/// <summary>Il modo in cui un singolo tono parte davvero.</summary>
public enum DtmfTransport
{
    /// <summary>Evento RFC 4733 nel flusso audio.</summary>
    Rfc4733,

    /// <summary>Coppia di frequenze mescolata alla voce.</summary>
    InBand,

    /// <summary>Richiesta SIP INFO nel dialogo.</summary>
    SipInfo,
}

/// <summary>Sceglie come mandare un tono, dato il metodo dell'account e la controparte.</summary>
public static class DtmfRouting
{
    /// <summary>Decide il trasporto di un tono.</summary>
    /// <param name="method">Metodo configurato nell'account.</param>
    /// <param name="remoteDeclaresEvents">
    /// Se la controparte ha dichiarato <c>telephone-event</c> nella sua descrizione di sessione.
    /// </param>
    public static DtmfTransport Choose(DtmfMethod method, bool remoteDeclaresEvents) => method switch
    {
        DtmfMethod.Rfc4733 => DtmfTransport.Rfc4733,
        DtmfMethod.InBand => DtmfTransport.InBand,
        DtmfMethod.SipInfo => DtmfTransport.SipInfo,
        _ => remoteDeclaresEvents ? DtmfTransport.Rfc4733 : DtmfTransport.InBand,
    };

    /// <summary>
    /// Legge il metodo come sta nella configurazione; un valore sconosciuto vale
    /// <see cref="DtmfMethod.Auto"/>.
    /// </summary>
    /// <param name="value">Valore scritto nel file.</param>
    public static DtmfMethod Parse(string? value)
        => Enum.TryParse<DtmfMethod>(value, ignoreCase: true, out var metodo) && Enum.IsDefined(metodo)
            ? metodo
            : DtmfMethod.Auto;

    /// <summary>Codice dell'evento RFC 4733, o -1 per un carattere che non è un tasto.</summary>
    /// <param name="digit">Tasto premuto.</param>
    public static int EventCode(char digit) => digit switch
    {
        >= '0' and <= '9' => digit - '0',
        '*' => 10,
        '#' => 11,
        _ => -1,
    };
}

/// <summary>
/// Genera i toni da mescolare alla voce, secondo la raccomandazione ITU-T Q.23.
/// </summary>
/// <remarks>
/// <para>
/// Ogni tasto è la somma di una frequenza di riga e una di colonna. Durate e livello
/// stanno dentro i margini che i ricevitori della Q.24 accettano: un tono di 100 ms
/// seguito da 60 ms di silenzio, con le due componenti a circa −9 dB sotto il fondo scala
/// ciascuna.
/// </para>
/// <para>
/// <b>Con G.729 il tono si deforma</b>, perché il codec è fatto per la voce e non per
/// due sinusoidi pure, e un risponditore può non riconoscerlo. Il motore lo scrive nel
/// registro quando succede, perché è la prima cosa che l'assistenza deve vedere davanti a
/// «i tasti non funzionano».
/// </para>
/// </remarks>
public static class DtmfTones
{
    /// <summary>Durata del tono, in millisecondi.</summary>
    public const int ToneMilliseconds = 100;

    /// <summary>Durata del silenzio che segue il tono, in millisecondi.</summary>
    public const int PauseMilliseconds = 60;

    /// <summary>Ampiezza di ciascuna delle due componenti, rispetto al fondo scala.</summary>
    private const double Amplitude = 0.35;

    /// <summary>Le due frequenze di un tasto, oppure <c>null</c> se non è un tasto.</summary>
    /// <param name="digit">Tasto premuto.</param>
    public static (int Low, int High)? Frequencies(char digit) => char.ToUpperInvariant(digit) switch
    {
        '1' => (697, 1209), '2' => (697, 1336), '3' => (697, 1477), 'A' => (697, 1633),
        '4' => (770, 1209), '5' => (770, 1336), '6' => (770, 1477), 'B' => (770, 1633),
        '7' => (852, 1209), '8' => (852, 1336), '9' => (852, 1477), 'C' => (852, 1633),
        '*' => (941, 1209), '0' => (941, 1336), '#' => (941, 1477), 'D' => (941, 1633),
        _ => null,
    };

    /// <summary>Campioni del tono seguito dalla pausa.</summary>
    /// <param name="digit">Tasto premuto.</param>
    /// <param name="sampleRate">Frequenza di campionamento richiesta.</param>
    /// <returns>Campioni a 16 bit; vuoto per un carattere che non è un tasto.</returns>
    public static short[] Generate(char digit, int sampleRate)
    {
        if (sampleRate <= 0 || Frequencies(digit) is not { } f) return [];

        var tono = sampleRate * ToneMilliseconds / 1000;
        var pausa = sampleRate * PauseMilliseconds / 1000;
        var campioni = new short[tono + pausa];

        // Una rampa di 5 ms in ingresso e in uscita: un tono che parte e si ferma di colpo
        // ha uno spettro largo, e un ricevitore severo lo scarta come disturbo.
        var rampa = Math.Max(1, sampleRate * 5 / 1000);

        for (var i = 0; i < tono; i++)
        {
            var t = (double)i / sampleRate;
            var inviluppo = Math.Min(1.0, Math.Min(i, tono - 1 - i) / (double)rampa);
            var valore = Amplitude * inviluppo
                         * (Math.Sin(2 * Math.PI * f.Low * t) + Math.Sin(2 * Math.PI * f.High * t));

            campioni[i] = (short)Math.Clamp(Math.Round(valore * short.MaxValue), short.MinValue, short.MaxValue);
        }

        return campioni;
    }
}
