using BlindPhone.Core.Domain;

namespace BlindPhone.Telephony;

/// <summary>Trasporto usato per la segnalazione SIP.</summary>
public enum SipTransportKind
{
    /// <summary>UDP. Il piu' diffuso, nessuna protezione.</summary>
    Udp,

    /// <summary>TCP. Utile con messaggi grandi o NAT che maltrattano UDP.</summary>
    Tcp,

    /// <summary>TLS. Segnalazione cifrata, raccomandato in produzione.</summary>
    Tls,

    /// <summary>
    /// UDP, con le chiamate che passano a TCP quando l'invito è troppo grande per UDP.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Applica la RFC 3261 §18.1.1: un messaggio
    /// che supera di poco i 1300 byte va mandato su un trasporto con controllo di
    /// congestione, perché su UDP si spezza in frammenti IP e diversi concentratori VPN e
    /// router domestici i frammenti li scartano.
    /// </para>
    /// <para>
    /// <b>C'entra con ICE.</b> Con ICE acceso la postazione annuncia gli indirizzi di tutte
    /// le sue schede di rete, e un invito con VPN, Wi-Fi e adattatori virtuali supera la
    /// soglia: la chiamata uscente non parte, e solo da casa. La registrazione e i messaggi
    /// piccoli restano su UDP; passa a TCP la sola chiamata il cui invito è grande, per
    /// tutto il suo dialogo. Vedi <see cref="SipTelephonyEngine"/>.
    /// </para>
    /// </remarks>
    UdpTcp,
}

// La politica di cifratura vive nel dominio, in BlindPhone.Core.Domain.SrtpPolicy:
// e' una decisione dell'ente su cosa puo' viaggiare in chiaro, non un dettaglio di
// protocollo, e la regola che la applica si collauda senza toccare la rete.

/// <summary>
/// Parametri di un account SIP.
/// </summary>
/// <remarks>
/// L'ordine dei codec merita una nota. G.722 è in cima non per preferenza di
/// qualità ma per conformità: EN 301 549 §6.1 richiede, per l'ICT con comunicazione
/// vocale bidirezionale, il supporto di una banda audio con limite superiore di
/// almeno 7000 Hz. Metterlo in coda alla lista significherebbe negoziare quasi
/// sempre G.711 e non poter dimostrare il requisito sulla chiamata reale in sede di
/// collaudo.
/// </remarks>
public sealed record SipAccountOptions
{
    /// <summary>Nome dell'account, mostrato nella diagnostica.</summary>
    public string Name { get; init; } = "Principale";

    /// <summary>Nome visualizzato inviato alla controparte.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>
    /// Numero da presentare a chi si chiama, al posto dell'interno del centralinista.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Risponde a un problema concreto del posto operatore: chi riceve una chiamata
    /// dal centralino vede l'interno del centralinista e da quel momento richiama
    /// <b>quello</b>, scavalcando il numero pubblico dell'ente. Nel giro di qualche
    /// mese la postazione si ritrova una linea diretta che nessuno ha mai deciso di
    /// aprire, non filtrata e non coperta quando il centralinista non c'è.
    /// </para>
    /// <para>
    /// Vuoto significa nessuna alterazione: parte l'identità dell'account, che è il
    /// comportamento di sempre.
    /// </para>
    /// </remarks>
    public string OutboundCallerId { get; init; } = string.Empty;

    /// <summary>Interno o utenza SIP.</summary>
    public string Username { get; init; } = string.Empty;

    /// <summary>Identificativo di autenticazione, se diverso dall'utenza.</summary>
    public string? AuthId { get; init; }

    /// <summary>Password. Conservata tramite DPAPI, mai in chiaro su disco.</summary>
    public string Password { get; init; } = string.Empty;

    /// <summary>Dominio o realm SIP.</summary>
    public string Domain { get; init; } = string.Empty;

    /// <summary>Server di registrazione. Se assente si usa il dominio.</summary>
    public string? Registrar { get; init; }

    /// <summary>Proxy in uscita, se previsto dall'installazione.</summary>
    public string? OutboundProxy { get; init; }

    /// <summary>Trasporto della segnalazione.</summary>
    public SipTransportKind Transport { get; init; } = SipTransportKind.Udp;

    /// <summary>Porta locale di ascolto. Zero per la selezione automatica.</summary>
    public int LocalPort { get; init; }

    /// <summary>Durata della registrazione in secondi.</summary>
    public int RegistrationExpiry { get; init; } = 300;

    /// <summary>
    /// Ordine di preferenza dei codec audio.
    /// </summary>
    /// <remarks>
    /// G.729 per primo perché è quello che i centralini di riferimento negoziano
    /// nella pratica. G.722 resta nell'elenco: la conformità a EN 301 549 §6.1
    /// richiede la <i>capacità</i> di banda larga, non che venga negoziata per
    /// prima, quindi va mantenuto anche se raramente scelto. PCMU non è presente:
    /// è la variante mu-law del G.711, quella nordamericana, e in Europa lo
    /// standard è A-law.
    /// </remarks>
    public IReadOnlyList<string> CodecPreference { get; init; } = ["G729", "G722", "PCMA"];

    /// <summary>Politica di cifratura del flusso audio.</summary>
    /// <remarks>
    /// Il predefinito è <see cref="SrtpPolicy.Disabled"/> e non è timidezza: fino a
    /// oggi questa proprietà era dichiarata e non applicata, quindi ogni postazione
    /// installata sta lavorando in chiaro. Accendere la cifratura da sola, a un
    /// aggiornamento, cambierebbe il modo in cui le chiamate si instaurano su
    /// installazioni funzionanti — e verso un centralino che SRTP non lo espone
    /// significherebbe chiamate che smettono di partire senza che nessuno abbia
    /// toccato nulla. Si accende dal pannello, e la si prova.
    /// </remarks>
    public SrtpPolicy Srtp { get; init; } = SrtpPolicy.Disabled;

    /// <summary>Registrar di riserva, usato quando il primario non risponde.</summary>
    /// <remarks>
    /// <para>
    /// Fino alla 1.0.25.3 questa proprietà era dichiarata e non letta da nessuno: il
    /// ripiego che prometteva non esisteva. Lo ha trovato l'analisi
    /// docs/ANALISI-ACCOUNT-SIP.md (§7), e la decisione D7 è stata di realizzarlo.
    /// </para>
    /// <para>
    /// Il motore ci passa dopo <see cref="BackupFailoverAttempts"/> tentativi falliti per
    /// mancata risposta o errore del server, mai per credenziali rifiutate; e mentre ci sta
    /// riprova il primario ogni <see cref="PrimaryRetryInterval"/>, per tornarci appena
    /// risponde.
    /// </para>
    /// </remarks>
    public string? BackupRegistrar { get; init; }

    /// <summary>
    /// Password da mandare al registrar di riserva.
    /// </summary>
    /// <remarks>
    /// È la stessa dell'account, ma letta dal deposito protetto <b>per l'indirizzo della
    /// riserva</b>: un secondo server è un secondo destinatario, e la password lo raggiunge
    /// solo se qualcuno, dal pannello, l'ha salvata con quell'indirizzo scritto davanti.
    /// Vuota significa che la riserva non si usa, e il motore lo scrive nel registro.
    /// </remarks>
    public string BackupPassword { get; init; } = string.Empty;

    /// <summary>Tentativi falliti consecutivi dopo i quali si passa alla riserva.</summary>
    public const int BackupFailoverAttempts = 2;

    /// <summary>Ogni quanto riprovare il registrar principale mentre si è sulla riserva.</summary>
    public static TimeSpan PrimaryRetryInterval { get; } = TimeSpan.FromMinutes(5);

    /// <summary>Se l'account ha una riserva utilizzabile: indirizzo e password per lei.</summary>
    public bool HasUsableBackup =>
        !string.IsNullOrWhiteSpace(BackupRegistrar)
        && !string.Equals(BackupRegistrar.Trim(), EffectiveRegistrar.Trim(), StringComparison.OrdinalIgnoreCase)
        && BackupPassword.Length > 0;

    /// <summary>
    /// Se accettare chiamate e sondaggi solo dagli indirizzi del centralino.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Contro le <b>chiamate fantasma</b>: gli scanner SIP che percorrono Internet mandano
    /// inviti a qualunque porta risponda, e una postazione raggiungibile da fuori — da casa,
    /// con un router che apre le porte da solo — squilla di notte per «100» o per numeri
    /// senza senso. Acceso, un invito che non viene da dominio, registrar, riserva o proxy
    /// si rifiuta con <c>403</c> prima che la chiamata esista: non squilla e non si annuncia.
    /// </para>
    /// <para>
    /// <b>Spento di partenza</b> (decisione D5): un centralino in cluster può mandare le
    /// chiamate da un indirizzo diverso da quello che riceve la registrazione, e su una
    /// postazione che funziona oggi nessuna chiamata deve sparire a un aggiornamento.
    /// </para>
    /// </remarks>
    public bool AcceptCallsOnlyFromServer { get; init; }

    /// <summary>Come mandare i toni dei tasti. Vedi <see cref="Core.Domain.DtmfMethod"/>.</summary>
    public DtmfMethod DtmfMethod { get; init; } = DtmfMethod.Auto;

    /// <summary>Regole di composizione dell'account. Vedi <see cref="Core.Domain.DialingRules"/>.</summary>
    public DialingRules Dialing { get; init; } = DialingRules.None;

    /// <summary>
    /// Prima porta dell'intervallo per l'audio; zero lascia la scelta alla libreria.
    /// </summary>
    /// <remarks>
    /// Viene dalla sezione «rete» della postazione e non dall'account: le regole del firewall
    /// e della qualità del servizio riguardano la macchina. Serve ai criteri QoS di Windows
    /// distribuiti via GPO, che marcano il traffico di un programma su un intervallo di porte:
    /// con porte casuali l'amministratore di rete non ha niente su cui scrivere la regola.
    /// </remarks>
    public int RtpPortMin { get; init; }

    /// <summary>Ultima porta dell'intervallo per l'audio; zero lascia la scelta alla libreria.</summary>
    public int RtpPortMax { get; init; }

    /// <summary>Porte più basse accettate per l'intervallo audio: sotto stanno i servizi di sistema.</summary>
    public const int MinRtpPort = 1024;

    /// <summary>
    /// Ampiezza minima dell'intervallo audio, in porte.
    /// </summary>
    /// <remarks>
    /// Ogni flusso audio prende una porta pari, e la successiva resta per il controllo:
    /// venti porte bastano a dieci flussi, cioè alle chiamate contemporanee di un posto
    /// operatore con una conferenza e una consultazione aperte, con margine per le porte
    /// che il sistema tiene occupate.
    /// </remarks>
    public const int MinRtpPortSpan = 20;

    /// <summary>Se l'intervallo audio è configurato e utilizzabile.</summary>
    public bool HasRtpPortRange =>
        RtpPortMin >= MinRtpPort && RtpPortMax <= 65535 && RtpPortMax - RtpPortMin + 1 >= MinRtpPortSpan;

    /// <summary>
    /// Come presentarsi al centralino nell'intestazione <c>User-Agent</c>. Vuoto lascia il
    /// valore della libreria.
    /// </summary>
    /// <remarks>
    /// Fino alla 1.0.25.3 il centralino vedeva ogni postazione come
    /// <c>sipsorcery_v10.0.17.0</c>, e nei suoi registri l'assistenza non distingueva
    /// BlindPhone da qualunque altro programma costruito sulla stessa libreria. Il valore
    /// predefinito lo compone l'applicazione, <c>BlindPhone/</c> seguito dalla versione
    /// (decisione D4); lo si sostituisce solo dal file di configurazione.
    /// </remarks>
    public string UserAgent { get; init; } = string.Empty;

    /// <summary>Durata predefinita della registrazione, in secondi.</summary>
    public const int DefaultRegistrationExpiry = 300;

    /// <summary>Durata più breve accettata dal pannello, in secondi.</summary>
    public const int MinRegistrationExpiry = 60;

    /// <summary>Durata più lunga accettata dal pannello, in secondi.</summary>
    public const int MaxRegistrationExpiry = 3600;

    /// <summary>
    /// La durata della registrazione che il motore chiede davvero, riportata nei limiti.
    /// </summary>
    /// <remarks>
    /// Come per il segnale di mantenimento: il pannello rifiuta i valori fuori dai limiti, ma
    /// la configurazione può arrivare da un file scritto a mano. Una registrazione di un
    /// secondo sarebbe un REGISTER al secondo da ogni postazione dell'ente.
    /// </remarks>
    public int EffectiveRegistrationExpiry => RegistrationExpiry <= 0
        ? DefaultRegistrationExpiry
        : Math.Clamp(RegistrationExpiry, MinRegistrationExpiry, MaxRegistrationExpiry);

    /// <summary>
    /// Server STUN con cui scoprire l'indirizzo pubblico del flusso audio, come lo
    /// scrive chi configura: <c>stun.ente.it</c>, <c>stun.ente.it:3478</c>,
    /// <c>stun:stun.ente.it</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Vuoto, che è il predefinito, significa nessuna interrogazione e nessun pacchetto
    /// verso server esterni: è una decisione dell'ente, non del programma. Vedi
    /// <see cref="StunServerAddress"/>.
    /// </para>
    /// <para>
    /// Anche configurato, l'indirizzo pubblico finisce nella descrizione di sessione
    /// solo quando la postazione è davvero dietro NAT rispetto al centralino. Vedi
    /// <see cref="BlindPhone.Core.Services.MediaAddressPolicy"/>.
    /// </para>
    /// </remarks>
    public string? StunServer { get; init; }

    /// <summary>
    /// Se trovare la strada dell'audio con ICE, RFC 8445.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Serve con il centralino raggiunto in VPN, o dietro un apparato che traduce gli
    /// indirizzi,</b> quando l'indirizzo scritto nella descrizione di sessione — da una
    /// parte o dall'altra — non è quello da cui la voce passa davvero. Acceso, la
    /// postazione annuncia gli indirizzi di tutte le sue schede di rete, tunnel compresi,
    /// verifica con il centralino quali coppie si raggiungono, e manda la voce sulla
    /// coppia scelta. Vedi <see cref="AudioOnlyMediaSession"/>.
    /// </para>
    /// <para>
    /// <b>Spento di partenza</b>, come la cifratura e per la stessa ragione: alle
    /// chiamate uscenti cambia la descrizione di sessione che arriva al centralino, e
    /// diversi centralini reagiscono male a righe che non si aspettano. Su una
    /// installazione che funziona non deve cambiare niente a un aggiornamento. Alle
    /// chiamate entranti si risponde con ICE solo se il centralino lo offre; con un
    /// centralino che non lo conosce la chiamata procede come senza.
    /// </para>
    /// </remarks>
    public bool Ice { get; init; }

    /// <summary>
    /// Ogni quanti secondi mandare il segnale che tiene aperto il passaggio nel router;
    /// zero lo spegne.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Senza, da casa le chiamate entranti smettono di arrivare</b> qualche minuto
    /// dopo l'ultima telefonata. Il router domestico ricorda il passaggio aperto dalla
    /// registrazione per un tempo che su UDP va da mezzo minuto a pochi minuti, mentre la
    /// registrazione si rinnova ogni cinque: nel mezzo il centralino manda l'INVITE a una
    /// porta che il router ha già dimenticato. La postazione risulta registrata, e non
    /// squilla.
    /// </para>
    /// <para>
    /// Venticinque secondi stanno sotto il tempo più breve che i router domestici usano.
    /// Il segnale è un doppio a capo: quello che la RFC 5626 prevede su TCP e TLS, e che
    /// i softphone usano da sempre anche su UDP perché ogni centralino lo ignora. Sono
    /// quattro byte ogni venticinque secondi. Vale per tutti e tre i trasporti, perché
    /// anche una connessione TCP o TLS ferma viene chiusa dai router e dai concentratori
    /// VPN, solo più tardi.
    /// </para>
    /// </remarks>
    public int KeepAliveSeconds { get; init; } = DefaultKeepAliveSeconds;

    /// <summary>Intervallo predefinito del segnale di mantenimento, in secondi.</summary>
    public const int DefaultKeepAliveSeconds = 25;

    /// <summary>Intervallo più breve accettato: sotto, il segnale non serve a niente di più.</summary>
    public const int MinKeepAliveSeconds = 10;

    /// <summary>Intervallo più lungo accettato: sopra, quasi ogni router ha già chiuso il passaggio.</summary>
    public const int MaxKeepAliveSeconds = 300;

    /// <summary>
    /// L'intervallo che il motore usa davvero, riportato nei limiti.
    /// </summary>
    /// <remarks>
    /// Il pannello rifiuta i valori fuori dai limiti, ma la configurazione può arrivare
    /// anche da un file scritto a mano o da un pacchetto distribuito: un intervallo di un
    /// secondo non deve diventare un pacchetto al secondo verso il centralino da ogni
    /// postazione dell'ente.
    /// </remarks>
    public TimeSpan KeepAliveInterval => KeepAliveSeconds <= 0
        ? TimeSpan.Zero
        : TimeSpan.FromSeconds(Math.Clamp(KeepAliveSeconds, MinKeepAliveSeconds, MaxKeepAliveSeconds));

    /// <summary>Verifica che i parametri obbligatori siano valorizzati.</summary>
    /// <param name="error">Messaggio in linguaggio naturale, pronunciabile.</param>
    /// <returns><c>true</c> se la configurazione è utilizzabile.</returns>
    public bool Validate(out string error)
    {
        if (string.IsNullOrWhiteSpace(Username))
        {
            error = "Interno SIP non configurato";
            return false;
        }

        if (string.IsNullOrWhiteSpace(Domain))
        {
            error = "Dominio SIP non configurato";
            return false;
        }

        error = string.Empty;
        return true;
    }

    /// <summary>Server a cui inviare la registrazione.</summary>
    public string EffectiveRegistrar => string.IsNullOrWhiteSpace(Registrar) ? Domain : Registrar;

    /// <summary>
    /// Parametro di trasporto da appendere agli indirizzi SIP di questo account.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Vale per ogni richiesta, non solo per le chiamate.</b> Sta qui e non nel
    /// motore telefonico perché il motore non è l'unico a comporre indirizzi: anche la
    /// sorveglianza dello stato degli interni ne costruisce uno per ciascun interno
    /// sorvegliato, e quando la regola viveva in un posto solo l'altro se n'è
    /// dimenticato.
    /// </para>
    /// <para>
    /// La conseguenza si è vista in esercizio, e non era piccola: le sottoscrizioni
    /// partivano in chiaro su UDP mentre l'account era registrato in TLS, quindi da un
    /// canale che il centralino non riconosceva come autenticato. Fra il 10 e l'11
    /// agosto 2026 il registro conta <b>1.589 sottoscrizioni rifiutate</b> —
    /// 803 con <c>404 Not Found</c> e 786 con <c>400 Bad Request</c> — a fronte di 57
    /// accettate. Lo stato degli interni non compariva quasi mai, e il centralino
    /// riceveva un tentativo ogni pochi secondi.
    /// </para>
    /// <para>
    /// Si usa <c>sip:</c> con <c>transport=tls</c> e non lo schema <c>sips:</c>: il
    /// secondo imporrebbe TLS su tutto il percorso, compresi i tratti oltre il
    /// centralino, e diversi apparati lo rifiutano per questo.
    /// </para>
    /// </remarks>
    public string TransportParameter => Transport switch
    {
        SipTransportKind.Tls => ";transport=tls",
        SipTransportKind.Tcp => ";transport=tcp",
        _ => string.Empty,
    };
}
