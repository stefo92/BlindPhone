using System.Globalization;
using BlindPhone.Core.Domain;

namespace BlindPhone.Core.Services;

/// <summary>
/// Parametri dell'attesa su interno occupato.
/// </summary>
/// <remarks>
/// <para>
/// Vengono dalla sezione <c>colleagueWait</c> di <c>settings.json</c>, che il tecnico
/// compila nella scheda «Attesa su occupato». Come <see cref="TransferOptions"/>, le
/// proprietà si cambiano sulla stessa istanza che il servizio usa: una modifica salvata
/// vale dal cliente successivo, senza riavviare.
/// </para>
/// <para>
/// I valori di partenza sono quelli dell'analisi, e con <see cref="Mode"/> a
/// <see cref="WaitMode.No"/> nessuno di loro conta: la postazione si comporta come prima.
/// </para>
/// </remarks>
public sealed class ColleagueWaitOptions
{
    /// <summary>Limite superiore dei clienti in attesa: oltre, il centralino non regge le linee.</summary>
    public const int AbsoluteMaxWaiting = 14;

    /// <summary>Come si tiene il cliente.</summary>
    public WaitMode Mode { get; set; } = WaitMode.No;

    /// <summary>Come capire che il collega si è liberato.</summary>
    public FreeDetection FreeDetection { get; set; } = FreeDetection.Auto;

    /// <summary>Quando passare il cliente al collega.</summary>
    public HandOverMoment HandOver { get; set; } = HandOverMoment.Squillo;

    /// <summary>Ogni quanto richiamare il collega per sapere se si è liberato.</summary>
    public TimeSpan ProbeInterval { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>Con lo stato dal centralino, ogni quanto fare comunque una richiamata di controllo.</summary>
    public TimeSpan ControlProbeInterval { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Ogni quanto il cliente sente il messaggio.</summary>
    public TimeSpan MessageInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Dopo quanto l'attesa scade.</summary>
    public TimeSpan MaxWait { get; set; } = TimeSpan.FromSeconds(300);

    /// <summary>Che cosa succede quando l'attesa scade.</summary>
    public WaitExpiry Expiry { get; set; } = WaitExpiry.Ritorna;

    /// <summary>Quanti clienti possono aspettare insieme, da 1 a <see cref="AbsoluteMaxWaiting"/>.</summary>
    public int MaxWaiting { get; set; } = 5;

    /// <summary>Codici di risposta SIP che valgono come occupato, oltre al motivo riconosciuto dal motore.</summary>
    public IReadOnlyCollection<int> BusyCodes { get; set; } = [486, 600];

    /// <summary>Interni che non si sorvegliano con lo stato del centralino, ma solo richiamandoli.</summary>
    public IReadOnlyCollection<string> ToneOnlyExtensions { get; set; } = [];

    /// <summary>Codice da comporre davanti all'interno per lasciare un messaggio in segreteria.</summary>
    public string VoicemailPrefix { get; set; } = "";

    /// <summary>Codice da comporre davanti all'interno nella modalità centralino.</summary>
    public string PbxPrefix { get; set; } = "";

    /// <summary>Numero a cui passare i clienti ancora in attesa quando BlindPhone si chiude.</summary>
    public string FallbackNumber { get; set; } = "";

    /// <summary>Frase che il cliente sente a ogni intervallo.</summary>
    public string Message { get; set; } = DefaultMessage;

    /// <summary>Percorso di un file WAV con la musica; vuoto per la melodia di BlindPhone.</summary>
    public string MusicFile { get; set; } = "";

    /// <summary>Cadenza del tono di occupato: secondi acceso e spento.</summary>
    public ToneCadence BusyCadence { get; set; } = ToneCadence.DefaultBusy;

    /// <summary>Cadenza del tono di libero: secondi acceso e spento.</summary>
    public ToneCadence RingbackCadence { get; set; } = ToneCadence.DefaultRingback;

    /// <summary>
    /// Entro quanto, dopo che il cliente è andato in attesa da solo, ESC lo riprende.
    /// </summary>
    public TimeSpan TakeBackWindow { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Codici con cui il centralino rifiuta sia l'interno occupato sia quello spento:
    /// prima di uno squillo valgono come occupato solo se il BLF del collega lo conferma.
    /// </summary>
    /// <remarks>
    /// Non è un'impostazione: è quello che il centralino ha fatto nella prova del 10
    /// dicembre 2026 (480 con causa Q.850 19, 603 con causa 21). Un codice che il
    /// tecnico scrive fra quelli di occupato vince su questa regola: lo vuole occupato
    /// sempre, e così è.
    /// </remarks>
    public IReadOnlyCollection<int> AmbiguousRefusalCodes { get; set; } = [480, 603];

    /// <summary>
    /// Quanto aspetta il trasferimento verso un interno, con l'attesa accesa, il primo
    /// squillo del collega prima di partire comunque.
    /// </summary>
    public TimeSpan RingingGate { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Quanto aspettare lo stato BLF del collega quando il rifiuto arriva prima della
    /// prima notifica: la sottoscrizione parte con la chiamata, e il centralino può
    /// rifiutare in pochi centesimi di secondo.
    /// </summary>
    public TimeSpan PresenceGrace { get; set; } = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// Quante richiamate di fila, rifiutate senza squillo con il BLF che dice «libero»,
    /// fanno concludere che il collega non si raggiunge e chiudono l'attesa.
    /// </summary>
    public int UnreachableStrikes { get; set; } = 2;

    /// <summary>La frase che il cliente sente se il tecnico non ne scrive un'altra.</summary>
    public const string DefaultMessage =
        "Resti in linea, per favore: l'interno è occupato e la passeremo appena si libera.";

    /// <summary><c>true</c> se la funzione è accesa.</summary>
    public bool IsEnabled => Mode != WaitMode.No;

    /// <summary>Riconosce i codici scritti dal tecnico, separati da virgole o spazi; ignora il resto.</summary>
    /// <param name="text">Testo come compare nelle impostazioni.</param>
    public static IReadOnlyCollection<int> ParseCodes(string? text)
        => (text ?? "")
            .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
            .Where(n => n is >= 300 and <= 699)
            .Distinct()
            .ToArray();

    /// <summary>Riconosce gli interni scritti dal tecnico, separati da virgole o spazi.</summary>
    /// <param name="text">Testo come compare nelle impostazioni.</param>
    public static IReadOnlyCollection<string> ParseExtensions(string? text)
        => (text ?? "")
            .Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
}

/// <summary>
/// La cadenza di un tono: quanto resta acceso e quanto spento, in secondi.
/// </summary>
/// <param name="On">Durata del tono acceso.</param>
/// <param name="Off">Durata della pausa.</param>
public readonly record struct ToneCadence(double On, double Off)
{
    /// <summary>Occupato italiano ed europeo: mezzo secondo e mezzo secondo.</summary>
    public static ToneCadence DefaultBusy => new(0.5, 0.5);

    /// <summary>Libero italiano: un secondo acceso, quattro spento.</summary>
    public static ToneCadence DefaultRingback => new(1, 4);

    /// <summary>
    /// Legge una cadenza scritta come «0.5/0.5» o «1/4»; accetta anche la virgola
    /// decimale. Restituisce <paramref name="fallback"/> se il testo non è valido.
    /// </summary>
    /// <param name="text">Testo come compare nelle impostazioni.</param>
    /// <param name="fallback">Cadenza da usare se il testo non è valido.</param>
    public static ToneCadence Parse(string? text, ToneCadence fallback)
        => TryParse(text, out var cadence) ? cadence : fallback;

    /// <summary>Prova a leggere una cadenza scritta come «0.5/0.5».</summary>
    /// <param name="text">Testo come compare nelle impostazioni.</param>
    /// <param name="cadence">Cadenza letta.</param>
    public static bool TryParse(string? text, out ToneCadence cadence)
    {
        cadence = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var parts = text.Split('/', StringSplitOptions.TrimEntries);
        if (parts.Length != 2) return false;

        if (!TryNumber(parts[0], out var on) || !TryNumber(parts[1], out var off)) return false;
        if (on is < 0.1 or > 5 || off is < 0.1 or > 10) return false;

        cadence = new ToneCadence(on, off);
        return true;
    }

    private static bool TryNumber(string text, out double value)
        => double.TryParse(
            text.Replace(',', '.'),
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out value);

    /// <summary>La cadenza come la scrive il tecnico, per esempio «0.5/0.5».</summary>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{On:0.##}/{Off:0.##}");
}
