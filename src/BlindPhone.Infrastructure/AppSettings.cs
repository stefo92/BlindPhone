using System.Text.Json.Serialization;
using BlindPhone.Core.Accessibility;
using BlindPhone.Core.Domain;
using BlindPhone.Core.Services;
using BlindPhone.Core.Speech;
using Microsoft.Extensions.Logging;

namespace BlindPhone.Infrastructure;

/// <summary>Impostazioni di un dispositivo audio assegnato a una via.</summary>
/// <param name="DeviceId">Identificativo stabile del dispositivo.</param>
/// <param name="DeviceName">
/// Nome descrittivo memorizzato insieme all'identificativo.
/// </param>
/// <param name="Volume">Volume, da 0 a 1.</param>
/// <remarks>
/// <para>
/// Il nome viene conservato accanto all'identificativo perché serve a due cose che
/// l'identificativo da solo non consente: dire all'operatore quale dispositivo era
/// configurato quando non lo si trova più, e riconoscerlo se cambia identificativo
/// dopo un aggiornamento di driver.
/// </para>
/// <para>
/// Il volume resta nel file come frazione da 0 a 1, che è quello che il motore audio
/// moltiplica. Le conversioni stanno qui, una volta sola: verso la percentuale lineare
/// che la voce interna vuole da 0 a 100, e verso la posizione del cursore del pannello,
/// che va a passi uguali in decibel.
/// </para>
/// <para>
/// <b>Il cursore non è la frazione in percentuale, ed era il difetto.</b> Con la scala
/// lineare le prime frecce da 100 non si sentivano: a 80 la voce calava di 2 dB, a 55
/// di 5, e gli ultimi passi verso il 10 erano i più forti. Chi abbassava la
/// conversazione di qualche passo concludeva che il cursore non funzionasse. Adesso
/// ogni passo di 5 vale lo stesso, circa 1,1 dB, e gli estremi restano quelli di prima:
/// 100 è il volume pieno e 10 è un decimo, cioè -20 dB.
/// </para>
/// <para>
/// <b>Il file non cambia significato</b>: resta la frazione che il motore moltiplica.
/// Una postazione già installata suona come prima, e cambia solo il numero che il
/// pannello mostra: 0,4 era il 40 % e diventa il 65 %.
/// </para>
/// </remarks>
public sealed record AudioRouteSettings(string? DeviceId, string? DeviceName, float Volume = 1f)
{
    /// <summary>Posizione più bassa del cursore del volume, in percentuale.</summary>
    /// <remarks>Lo stesso minimo dello stile <c>VolumeSlider</c>: una suoneria muta fa perdere le chiamate.</remarks>
    public const int MinSliderPosition = 10;

    /// <summary>Passo del cursore del volume: quello delle frecce e delle tacche.</summary>
    public const int SliderStep = 5;

    /// <summary>Attenuazione alla posizione più bassa del cursore, in decibel.</summary>
    /// <remarks>
    /// -20 dB è un decimo: lo stesso livello che il 10 % dava con la scala lineare, così
    /// il minimo non diventa più basso di prima.
    /// </remarks>
    public const double MinSliderDecibels = -20;

    /// <summary>Il volume più basso che il cursore può dare, da 0 a 1.</summary>
    public static readonly float MinSliderVolume = FromSliderPosition(MinSliderPosition);

    /// <summary>
    /// La posizione del cursore del pannello per un volume, a passi di <see cref="SliderStep"/>.
    /// </summary>
    /// <param name="volume">Volume da 0 a 1, come nel file.</param>
    /// <returns>Da <see cref="MinSliderPosition"/> a 100.</returns>
    /// <remarks>
    /// Arrotondata al passo, come le tacche: lo screen reader legge «65», non «64», e la
    /// freccia successiva porta a 70. Lo scarto è al più di 0,3 dB, e non si salva
    /// finché il cursore non si muove: vedi <see cref="FromSliderPosition(double, float)"/>.
    /// Un volume illeggibile si mostra pieno e non muto.
    /// </remarks>
    public static int ToSliderPosition(float volume)
    {
        if (float.IsNaN(volume) || volume >= 1f) return 100;
        if (volume <= 0f) return MinSliderPosition;

        var decibel = 20 * Math.Log10(volume);
        var posizione = 100 + decibel / -MinSliderDecibels * (100 - MinSliderPosition);
        var alPasso = Math.Round(posizione / SliderStep, MidpointRounding.AwayFromZero) * SliderStep;

        return (int)Math.Clamp(alPasso, MinSliderPosition, 100);
    }

    /// <summary>Il volume da 0 a 1 per una posizione del cursore.</summary>
    /// <param name="position">Da <see cref="MinSliderPosition"/> a 100; i valori fuori intervallo vengono limitati.</param>
    public static float FromSliderPosition(double position)
    {
        if (double.IsNaN(position)) return 1f;

        var posizione = Math.Clamp(position, MinSliderPosition, 100);
        var decibel = (100 - posizione) / (100 - MinSliderPosition) * MinSliderDecibels;

        return (float)Math.Pow(10, decibel / 20);
    }

    /// <summary>
    /// Il volume per una posizione del cursore, che resta quello del file se il cursore
    /// è ancora dove il file lo aveva messo.
    /// </summary>
    /// <param name="position">Posizione del cursore.</param>
    /// <param name="loadedVolume">Volume letto dal file all'apertura del pannello.</param>
    /// <remarks>
    /// Aprire il pannello e salvare senza toccare il cursore non deve spostare il volume:
    /// 0,4 si mostra al 65 %, e il 65 % vale 0,408. Un volume fuori dall'intervallo del
    /// cursore si porta invece dentro, come faceva la scala lineare: una suoneria sotto
    /// il minimo, scritta a mano nel file, al primo salvataggio torna udibile.
    /// </remarks>
    public static float FromSliderPosition(double position, float loadedVolume)
        => loadedVolume >= MinSliderVolume && loadedVolume <= 1f && position == ToSliderPosition(loadedVolume)
            ? loadedVolume
            : FromSliderPosition(position);

    /// <summary>Il volume in decibel, per il registro: «-7,8 dB», o «0 dB» se pieno.</summary>
    /// <param name="volume">Volume da 0 a 1.</param>
    public static string DescribeDecibels(float volume)
        => float.IsNaN(volume) || volume >= 1f
            ? "0 dB"
            : volume <= 0f
                ? "muto"
                : $"{20 * Math.Log10(volume):0.0} dB";

    /// <summary>Il volume in percentuale lineare intera, da 0 a 100.</summary>
    /// <param name="volume">Volume da 0 a 1; i valori fuori intervallo vengono limitati.</param>
    /// <remarks>
    /// È la scala della voce interna, che moltiplica come il motore audio. Non è la
    /// posizione del cursore: per quella c'è <see cref="ToSliderPosition"/>.
    /// </remarks>
    public static int ToPercent(float volume)
        => float.IsNaN(volume)
            ? 100
            : (int)Math.Round(Math.Clamp(volume, 0f, 1f) * 100, MidpointRounding.AwayFromZero);

    /// <summary>Il volume da 0 a 1, a partire da una percentuale.</summary>
    /// <param name="percent">Percentuale da 0 a 100; i valori fuori intervallo vengono limitati.</param>
    public static float FromPercent(double percent)
        => double.IsNaN(percent) ? 1f : (float)(Math.Clamp(Math.Round(percent), 0, 100) / 100.0);
}

/// <summary>Impostazioni dell'account SIP, senza la password.</summary>
/// <remarks>
/// La password non compare in questo oggetto e non finisce mai nel file JSON:
/// viene conservata separatamente tramite DPAPI, con ambito utente. Vale lo stesso
/// per il Client Secret dell'API Yeastar.
/// </remarks>
public sealed record SipSettings
{
    /// <summary>
    /// Identificativo stabile dell'account, invariante ai cambi di nome.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Serve a due cose che il nome non può fare. La prima è legare la password nel
    /// deposito protetto: la chiave del segreto è costruita su questo, quindi
    /// rinominare «Principale» in «Centralino sede» non fa perdere la password. La
    /// seconda è indicare l'account predefinito senza che due account omonimi
    /// diventino ambigui.
    /// </para>
    /// <para>
    /// Vuoto significa «non ancora assegnato»: capita sulle configurazioni scritte
    /// prima che gli account fossero più di uno, e viene riempito dalla migrazione.
    /// </para>
    /// </remarks>
    public string Id { get; init; } = string.Empty;

    /// <summary>Nome dell'account.</summary>
    public string Name { get; init; } = "Principale";

    /// <summary>Nome visualizzato inviato alla controparte.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>
    /// Numero da presentare a chi si chiama, al posto dell'interno del centralinista.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Serve a non aprire una linea diretta verso la postazione. Chi riceve una
    /// chiamata dal centralino vede l'interno del centralinista e da quel momento
    /// richiama quello, scavalcando il numero pubblico dell'ente: nel giro di qualche
    /// mese la postazione si ritrova un recapito che nessuno ha deciso di pubblicare,
    /// non filtrato e scoperto quando il centralinista non c'è.
    /// </para>
    /// <para>
    /// Vuoto significa nessuna alterazione. Va indicato un numero di cui l'ente
    /// disponga davvero — tipicamente il centralino pubblico — perché è lì che le
    /// richiamate andranno a finire.
    /// </para>
    /// </remarks>
    public string OutboundCallerId { get; init; } = string.Empty;

    /// <summary>
    /// Numero da chiamare per ascoltare la segreteria di questo account, per esempio
    /// <c>*97</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Sta nell'account per la stessa ragione del numero presentato in uscita: due enti
    /// hanno due centralini con due codici diversi, e il codice giusto deve seguire il
    /// cambio di account senza che l'operatore se ne ricordi.
    /// </para>
    /// <para>
    /// Vuoto significa «non impostato», e il tasto della segreteria lo dice invece di
    /// comporre qualcosa a caso. Il centralino può suggerirlo nelle sue notifiche, ma il
    /// suggerimento resta una proposta nella scheda dell'account finché l'operatore non
    /// lo salva: vedi <see cref="Core.Services.VoicemailNumbers"/>.
    /// </para>
    /// </remarks>
    public string VoicemailNumber { get; init; } = string.Empty;

    /// <summary>
    /// Cifratura della voce: Disabled, Preferred, Required.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Riguarda il <b>contenuto</b> della conversazione, ed è una cosa diversa dal
    /// trasporto TLS: quello protegge la segnalazione — chi chiama chi, quando, verso
    /// quale interno — e si sceglie in <see cref="Transport"/>. Si può avere l'uno
    /// senza l'altra.
    /// </para>
    /// <para>
    /// Il predefinito è <c>Disabled</c> perché fino a oggi la cifratura della voce non
    /// veniva applicata: accenderla da sola a un aggiornamento cambierebbe il modo in
    /// cui le chiamate si instaurano su postazioni che funzionano, e verso un
    /// centralino che non la espone significherebbe chiamate che smettono di partire
    /// senza che nessuno abbia toccato nulla. Si accende qui, e si prova.
    /// </para>
    /// </remarks>
    public string Srtp { get; init; } = "Disabled";

    /// <summary>Interno o utenza SIP.</summary>
    public string Username { get; init; } = string.Empty;

    /// <summary>Identificativo di autenticazione, se diverso dall'utenza.</summary>
    public string? AuthId { get; init; }

    /// <summary>Dominio o realm SIP.</summary>
    public string Domain { get; init; } = string.Empty;

    /// <summary>Server di registrazione.</summary>
    public string? Registrar { get; init; }

    /// <summary>Proxy in uscita.</summary>
    public string? OutboundProxy { get; init; }

    /// <summary>Trasporto: Udp, Tcp o Tls.</summary>
    public string Transport { get; init; } = "Udp";

    /// <summary>Porta locale. Zero per la selezione automatica.</summary>
    public int LocalPort { get; init; }

    /// <summary>Durata della registrazione in secondi.</summary>
    public int RegistrationExpiry { get; init; } = 300;

    /// <summary>
    /// Server STUN per scoprire l'indirizzo pubblico dal lavoro agile. Vuoto: nessuno.
    /// </summary>
    /// <remarks>
    /// Vuoto di partenza, e resta vuoto finché l'ente non ne sceglie uno: mandare a un
    /// server di terzi l'indirizzo della postazione a ogni chiamata è una decisione da
    /// prendere, non un valore da trovare già scritto.
    /// </remarks>
    public string? StunServer { get; init; }

    /// <summary>
    /// Se trovare la strada dell'audio con ICE (RFC 8445). Spento di partenza.
    /// </summary>
    /// <remarks>
    /// Serve con il centralino raggiunto in VPN. Spento perché cambia la descrizione di
    /// sessione delle chiamate uscenti, e un centralino che funziona oggi non deve
    /// ricevere niente di diverso a un aggiornamento.
    /// </remarks>
    public bool Ice { get; init; }

    /// <summary>
    /// Ogni quanti secondi tenere aperto il passaggio nel router; zero lo spegne.
    /// </summary>
    /// <remarks>
    /// Acceso di partenza, a differenza del server STUN: sono quattro byte verso il
    /// centralino a cui la postazione è già registrata, non traffico verso terzi, e senza
    /// da casa le chiamate entranti smettono di arrivare.
    /// </remarks>
    public int KeepAliveSeconds { get; init; } = 25;

    /// <summary>
    /// Ordine di preferenza dei codec, dal più desiderato al meno.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Sono i tre di uso corrente in Europa: G.729 compresso, G.722 a banda larga,
    /// G.711 A-law come riserva universale.
    /// </para>
    /// <para>
    /// G.729 è primo perché è quello che i centralini di riferimento negoziano
    /// nella pratica. G.722 resta nell'elenco anche se raramente scelto: EN 301 549
    /// §6.1 richiede la <i>capacità</i> di banda larga, non che venga negoziata per
    /// prima, quindi la conformità dipende dalla sua presenza e non dalla sua
    /// posizione. Toglierlo la farebbe perdere.
    /// </para>
    /// <para>
    /// PCMU (G.711 mu-law) è deliberatamente assente: è la variante nordamericana,
    /// in Europa non serve. Resta selezionabile dalle impostazioni.
    /// </para>
    /// </remarks>
    public IReadOnlyList<string> CodecPreference { get; init; } = ["G729", "G722", "PCMA"];

    /// <summary>
    /// Server di registrazione di riserva, usato quando il principale non risponde. Vuoto:
    /// nessuna riserva.
    /// </summary>
    /// <remarks>
    /// La password va confermata per lui dal pannello: vedi <see cref="BackupPasswordKey"/>.
    /// Un indirizzo scritto a mano nel file non la riceve.
    /// </remarks>
    public string? BackupRegistrar { get; init; }

    /// <summary>
    /// Se accettare chiamate solo dagli indirizzi del centralino. Spento di partenza.
    /// </summary>
    /// <remarks>
    /// Contro le chiamate fantasma degli scanner SIP, che contano da casa. Spento perché un
    /// centralino in cluster può chiamare da un indirizzo diverso da quello della
    /// registrazione (decisione D5 di docs/ANALISI-ACCOUNT-SIP.md).
    /// </remarks>
    public bool AcceptCallsOnlyFromServer { get; init; }

    /// <summary>
    /// Come mandare i toni dei tasti: Auto, Rfc4733, InBand, SipInfo.
    /// </summary>
    /// <remarks>
    /// Auto di partenza: cambia qualcosa solo verso le destinazioni che non dichiarano gli
    /// eventi RFC 4733, dove prima i toni andavano persi. Vedi <see cref="Core.Domain.DtmfMethod"/>.
    /// </remarks>
    public string DtmfMethod { get; init; } = "Auto";

    /// <summary>Cifre per prendere la linea esterna, per esempio <c>0</c>. Vuoto: nessuna.</summary>
    public string OutsideLinePrefix { get; init; } = string.Empty;

    /// <summary>Come comporre i numeri con il più: Keep, National, DoubleZero.</summary>
    public string InternationalFormat { get; init; } = "Keep";

    /// <summary>Prefissi dei numeri esterni da non comporre, in forma nazionale.</summary>
    public IReadOnlyList<string> BlockedPrefixes { get; init; } = [];

    /// <summary>
    /// Codice del centralino che attiva la deviazione, seguito dal numero: per esempio
    /// <c>*71</c>.
    /// </summary>
    /// <remarks>
    /// Il codice dipende dal centralino e dalla sua configurazione, e non c'è un predefinito:
    /// comporre un codice sbagliato attiverebbe un'altra funzione. La deviazione vive sul
    /// centralino, quindi resta attiva anche a postazione spenta (decisione D6).
    /// </remarks>
    public string ForwardingOnCode { get; init; } = string.Empty;

    /// <summary>Codice del centralino che toglie la deviazione, per esempio <c>*071</c>.</summary>
    public string ForwardingOffCode { get; init; } = string.Empty;

    /// <summary>Numero verso cui deviare, tipicamente un collega o il centralino di riserva.</summary>
    public string ForwardingTarget { get; init; } = string.Empty;

    /// <summary>Se la deviazione si può attivare: codici e numero ci sono tutti.</summary>
    public bool HasForwarding =>
        ForwardingOnCode.Length > 0 && ForwardingOffCode.Length > 0 && ForwardingTarget.Length > 0;

    /// <summary>
    /// Chiave della password per il server di riserva nel deposito protetto.
    /// </summary>
    /// <remarks>
    /// È la stessa password dell'account, ma in una voce sua, legata all'indirizzo della
    /// riserva: il deposito consegna un segreto solo al server per cui è stato salvato, e la
    /// riserva è un altro server. Il pannello la scrive quando si salva l'account con la
    /// riserva indicata, che è il gesto con cui l'operatore autorizza il secondo destinatario.
    /// </remarks>
    public string BackupPasswordKey => PasswordKey + ".riserva";

    /// <summary>Chiave con cui la password di questo account vive nel deposito protetto.</summary>
    /// <remarks>
    /// Costruita sull'identificativo e non sul nome, per la ragione detta in
    /// <see cref="Id"/>. Il primo account conserva la chiave storica
    /// <c>sip.password</c>: cambiarla avrebbe fatto perdere la password a ogni
    /// postazione già configurata, che significa una postazione fuori servizio al
    /// primo aggiornamento.
    /// </remarks>
    public string PasswordKey => string.IsNullOrWhiteSpace(Id)
        ? SecretStore.SipPasswordKey
        : $"{SecretStore.SipPasswordKey}.{Id}";

    /// <summary>Server a cui viene inviata la registrazione.</summary>
    /// <remarks>
    /// Il registrar quando è indicato, altrimenti il dominio. È anche l'host a cui la
    /// password di questo account resta legata nel deposito protetto: cambiarlo
    /// significa cambiare a chi la password viene inviata, e per quello va
    /// reinserita. Vedi <see cref="SecretStore.GetForHost"/>.
    /// </remarks>
    public string EffectiveRegistrar => string.IsNullOrWhiteSpace(Registrar) ? Domain : Registrar;

    /// <summary>Se l'account ha i dati minimi per tentare una registrazione.</summary>
    public bool IsUsable =>
        !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Domain);

    /// <summary>Descrizione breve dell'account, pronunciabile.</summary>
    /// <remarks>
    /// Nome e interno insieme: due account sullo stesso centralino si distinguono per
    /// l'interno, due account con lo stesso interno su centralini diversi si
    /// distinguono per il dominio. Leggere il solo nome li renderebbe indistinguibili
    /// proprio nell'elenco che serve a sceglierli.
    /// </remarks>
    public string SpeechLabel => string.IsNullOrWhiteSpace(Username)
        ? Name
        : $"{Name}, interno {Username}"
          + (string.IsNullOrWhiteSpace(Domain) ? string.Empty : $" su {Domain}");
}

/// <summary>
/// Rete della postazione: porte e presentazione verso il centralino.
/// </summary>
/// <remarks>
/// <para>
/// <b>Sta nella postazione e non nell'account</b>, per la decisione D3 dell'analisi
/// docs/ANALISI-ACCOUNT-SIP.md: le regole del firewall e della qualità del servizio
/// riguardano la macchina, e le scrive chi governa la rete dell'ente, che non è per forza chi
/// assegna gli interni. Si blocca con la sezione «Network» del criterio, e segue il blocco
/// degli account quando un criterio non la nomina.
/// </para>
/// <para>
/// Tutti i valori nascono a zero o vuoti: nessuna postazione cambia porta a un aggiornamento.
/// </para>
/// </remarks>
public sealed record NetworkSettings
{
    /// <summary>
    /// Porta SIP locale della postazione. Zero: la sceglie il sistema.
    /// </summary>
    /// <remarks>
    /// Un account che ha una porta propria nel file (<see cref="SipSettings.LocalPort"/>, il
    /// campo di prima) la conserva: quella vince, perché era una scelta fatta per quel
    /// centralino.
    /// </remarks>
    public int SipLocalPort { get; init; }

    /// <summary>Prima porta per l'audio. Zero, insieme all'ultima: le sceglie la libreria.</summary>
    public int RtpPortMin { get; init; }

    /// <summary>Ultima porta per l'audio.</summary>
    public int RtpPortMax { get; init; }

    /// <summary>
    /// Intestazione <c>User-Agent</c> da presentare al centralino. Vuoto:
    /// <c>BlindPhone/</c> seguito dalla versione.
    /// </summary>
    /// <remarks>
    /// Non c'è nel pannello, di proposito (decisione D4): serve all'amministratore che deve
    /// superare un filtro del centralino, non all'operatore. Si scrive nel file o nel
    /// pacchetto di configurazione.
    /// </remarks>
    public string? UserAgent { get; init; }
}

/// <summary>
/// Come recapitare all'assistenza il pacchetto diagnostico.
/// </summary>
/// <remarks>
/// <para>
/// Nessun recapito è fornito con il prodotto, e non è una dimenticanza: un softphone
/// che spedisce da solo i registri di traffico a un indirizzo scelto dal fornitore
/// è un trasferimento di dati personali che nessuno ha autorizzato. L'ente configura
/// il proprio, oppure il pacchetto resta un file sul disco che l'operatore consegna
/// come preferisce.
/// </para>
/// </remarks>
public sealed record SupportSettings
{
    /// <summary>Indirizzo di posta dell'assistenza.</summary>
    /// <remarks>
    /// Quando c'è, il pacchetto si allega a un messaggio già compilato che parte solo
    /// quando l'operatore preme invia.
    /// </remarks>
    public string? Email { get; init; }

    /// <summary>
    /// Indirizzo HTTPS su cui caricare il pacchetto, se l'ente ne espone uno.
    /// </summary>
    /// <remarks>
    /// Solo HTTPS: su HTTP il pacchetto viaggerebbe in chiaro con dentro i numeri
    /// chiamati, e l'indirizzo viene rifiutato prima di provarci.
    /// </remarks>
    public string? UploadUrl { get; init; }

    /// <summary>
    /// Se raccogliere automaticamente un rapporto quando si verifica un errore grave.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Attivo per impostazione predefinita. Il rapporto contiene il tipo di errore e
    /// la traccia dello stack, <b>non</b> numeri di telefono né nomi di contatti:
    /// resta sulla postazione e non parte da nessuna parte finché l'operatore non lo
    /// invia.
    /// </para>
    /// <para>
    /// Il valore aggiunto sta tutto nell'automatismo. Un guasto che si presenta una
    /// volta ogni tre giorni è irriproducibile su richiesta, e senza raccolta
    /// automatica l'unica descrizione disponibile resta «a un certo punto non
    /// funzionava più».
    /// </para>
    /// </remarks>
    public bool CollectCrashReports { get; init; } = true;
}

/// <summary>
/// Da dove BlindPhone scarica i propri aggiornamenti.
/// </summary>
/// <remarks>
/// <para>
/// <b>QUI SI SCRIVE L'INDIRIZZO DEL SERVER.</b> Il valore predefinito è
/// <see cref="DefaultServerUrl"/>, poche righe più sotto: cambiando quella costante
/// tutte le postazioni installate da quel momento puntano al server giusto senza
/// toccare nient'altro. Su una postazione già installata l'indirizzo si può
/// correggere in <c>settings.json</c> sotto <c>Updates.ServerUrl</c>, che ha la
/// precedenza sulla costante.
/// </para>
/// <para>
/// <b>Sul server servono tre file per versione</b>, con lo stesso nome:
/// <c>BlindPhone-1.2.0-x64.msi</c>, <c>BlindPhone-1.2.0-x64.msi.sig</c> e
/// <c>BlindPhone-1.2.0-x64.txt</c>. Il primo è il pacchetto prodotto
/// dall'installatore. Il secondo è la sua firma (vedi <see cref="UpdateSignature"/>):
/// senza, l'aggiornamento viene rifiutato. Il terzo è il file di testo con le novità —
/// una per riga — che BlindPhone mostra prima di proporre l'aggiornamento, insieme
/// all'impronta <c>SHA256:</c>. Li produce tutti e tre
/// <c>tools\crea-installatore.ps1</c>. L'abbinamento è il nome e nient'altro: nessun
/// indice da tenere aggiornato.
/// </para>
/// </remarks>
public sealed record UpdateSettings
{
    /// <summary>
    /// Indirizzo predefinito della cartella che contiene i pacchetti.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>È questa la riga da cambiare prima di compilare.</b> Deve essere l'indirizzo
    /// di una <b>cartella</b> e non di un file, e finire con la barra. Dalla 1.0.21 è
    /// la cartella dei download del portale di BlindPhone, la stessa da cui le persone
    /// scaricano il programma: pubblicare un rilascio lì basta perché le postazioni
    /// lo trovino.
    /// </para>
    /// <para>
    /// Due schemi vanno bene. <c>https://</c> è una cartella web che a
    /// <c>?per=x64</c> o <c>?per=arm64</c> risponde con un rimando al pacchetto più
    /// recente per quel processore (vedi <see cref="UpdateService"/>). <c>ftps://</c> è
    /// FTP con la connessione cifrata (AUTH TLS), di cui si legge l'elenco dei file: non
    /// va confuso con SFTP, che è un altro protocollo — quello di SSH — e che questa
    /// applicazione non parla. <c>ftp://</c> e <c>http://</c> in chiaro vengono
    /// rifiutati, perché chi sta sul percorso di rete vedrebbe la password e potrebbe
    /// sostituire il pacchetto con un altro.
    /// </para>
    /// <para>
    /// <b>Vuoto vale come questa cartella</b>, e non come «nessun aggiornamento»: vedi
    /// <see cref="EffectiveServerUrl"/>. Per non cercare aggiornamenti c'è
    /// <see cref="CheckOnStartup"/>.
    /// </para>
    /// </remarks>
    public const string DefaultServerUrl = "https://blindphone.curti.cloud/download/";

    /// <summary>Cartella remota che contiene i pacchetti e le note.</summary>
    /// <remarks>
    /// Quello che è scritto in <c>settings.json</c>, anche vuoto. Chi si collega usa
    /// <see cref="EffectiveServerUrl"/>.
    /// </remarks>
    public string ServerUrl { get; init; } = DefaultServerUrl;

    /// <summary>
    /// Cartella a cui ci si collega davvero: quella scritta, oppure il portale se il
    /// campo è vuoto.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il difetto che chiude.</b> Fino alla 1.0.22 un indirizzo vuoto spegneva gli
    /// aggiornamenti senza dirlo: il controllo all'avvio taceva, e «Cerca aggiornamenti»
    /// rispondeva che non c'era nessun server. Il pannello però diceva soltanto che
    /// «di partenza» la cartella è quella del portale, e la 1.0.21.1 annunciava che il
    /// server dell'ente non serviva più: chi cancellava il vecchio indirizzo FTPS per
    /// passare al portale restava senza aggiornamenti, convinto di averli.
    /// </para>
    /// <para>
    /// Vuoto ora vuol dire «quello di partenza», come per ogni altro campo. Per non
    /// cercare aggiornamenti c'è la casella apposta, <see cref="CheckOnStartup"/>, che
    /// dice quello che fa.
    /// </para>
    /// </remarks>
    [JsonIgnore]
    public string EffectiveServerUrl
        => string.IsNullOrWhiteSpace(ServerUrl) ? DefaultServerUrl : ServerUrl.Trim();

    /// <summary>Utente con cui accedere al server. Vuoto per l'accesso anonimo.</summary>
    public string? Username { get; init; }

    /// <summary>
    /// Chiave del segreto che contiene la password del server.
    /// </summary>
    /// <remarks>
    /// La password non sta qui: <c>settings.json</c> è un file di testo che viaggia
    /// nel pacchetto di configurazione e nei backup. Vive nel deposito protetto,
    /// insieme a quelle SIP.
    /// </remarks>
    public string PasswordKey => "update.password";

    /// <summary>
    /// Se cercare e proporre gli aggiornamenti all'avvio: è la casella «Proponi gli
    /// aggiornamenti automatici all'avvio».
    /// </summary>
    /// <remarks>
    /// <para>
    /// Il controllo è una lettura dell'elenco della cartella remota: qualche
    /// centinaio di byte, e non scarica nulla finché l'operatore non lo chiede. Se il
    /// server non risponde la cosa finisce nel registro e basta — un posto operatore
    /// non deve rallentare l'avvio per un aggiornamento.
    /// </para>
    /// <para>
    /// <b>Dalla 1.0.25 la proposta è una finestra e non più un annuncio.</b> Appena la
    /// postazione è libera si apre la finestra dell'aggiornamento con «Scarica e
    /// installa ora», «Scarica e installa successivamente» e «Annulla»; un pacchetto già
    /// scaricato si propone con la sola domanda se installarlo. La chiave è rimasta la
    /// stessa, così chi aveva tolto la spunta continua a non vedere niente.
    /// </para>
    /// </remarks>
    public bool CheckOnStartup { get; init; } = true;

    /// <summary>
    /// Se accettare un pacchetto la cui impronta non è dichiarata nelle note.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Con la riga <c>SHA256:</c> nel file delle novità, il pacchetto scaricato viene
    /// confrontato con l'impronta dichiarata prima di proporne l'installazione. Senza
    /// quella riga non c'è nulla da confrontare: l'impostazione decide se procedere
    /// avvisando o rifiutare.
    /// </para>
    /// <para>
    /// <b>Il valore predefinito rifiuta, e prima procedeva.</b> Il cambio chiude un
    /// percorso che bastava da solo a installare un pacchetto qualunque: far fallire
    /// la lettura del <c>.txt</c> — un file di testo su un server FTP — faceva
    /// ricadere il programma su «impronta non dichiarata», e con il vecchio valore
    /// predefinito quello significava installare senza verificare niente. Una
    /// dimenticanza di chi pubblica costa ora un aggiornamento non proposto, che è un
    /// disturbo; l'alternativa costava l'esecuzione di codice arbitrario con i
    /// privilegi di amministratore.
    /// </para>
    /// <para>
    /// <b>Non è l'unico controllo, ed è il più debole dei due.</b> L'impronta nelle
    /// note sta sullo stesso server e sullo stesso canale del pacchetto, quindi
    /// verifica l'integrità del trasferimento e non la provenienza. Quella la
    /// verifica la firma applicativa di <see cref="UpdateSignature"/>, che è
    /// obbligatoria e <b>non</b> si disattiva da qui: mettere <c>true</c> in questo
    /// campo non fa accettare un pacchetto senza firma.
    /// </para>
    /// </remarks>
    public bool AllowUnverifiedPackages { get; init; } = false;
}

/// <summary>
/// Statistiche d'uso anonime, mandate a un server PostHog: di partenza quello
/// dell'autore, oppure uno scelto da chi distribuisce BlindPhone.
/// </summary>
/// <remarks>
/// <para>
/// <b>QUI SI SCRIVONO INDIRIZZO E CHIAVE DEL SERVER.</b> I valori predefiniti sono
/// <see cref="DefaultServerUrl"/> e <see cref="DefaultProjectKey"/>, poche righe più
/// sotto: il ponte dell'autore, <c>telemetry.curti.cloud</c>, che passa gli eventi a
/// PostHog Cloud nella regione UE, e la chiave di quel progetto. Su una postazione già
/// installata si cambiano in <c>settings.json</c> sotto <c>Telemetry</c>, oppure si
/// distribuiscono con il pacchetto di configurazione, sezione Diagnostica. Come
/// preparare un server proprio lo spiega <c>docs/INSTALLAZIONE.md</c>, capitolo 11.
/// </para>
/// <para>
/// <b>Partono solo con tre cose insieme</b>: un indirizzo <c>https://</c>, una chiave di
/// progetto PostHog e la casella accesa. Manca una sola delle tre e non succede
/// niente: nessun identificativo creato, nessun file scritto, nessuna connessione
/// aperta. Una copia appena compilata ha le prime due, e la terza la accende l'avvio,
/// una volta sola per postazione: vedi <see cref="AppSettings.ApplyTelemetryDefault"/>.
/// Dopo, le spegne l'operatore dalla scheda Diagnostica, o l'ente con il pacchetto di
/// configurazione.
/// </para>
/// <para>
/// Che cosa parte, proprietà per proprietà, sta in
/// <see cref="Core.Services.TelemetryCatalog"/>, e non c'è un altro posto da cui possa
/// partire qualcosa.
/// </para>
/// </remarks>
public sealed record TelemetrySettings
{
    /// <summary>Indirizzo predefinito del server PostHog.</summary>
    /// <remarks>
    /// <para>
    /// <b>È il ponte dell'autore, <c>telemetry.curti.cloud</c></b>: un piccolo server che
    /// riceve i lotti e li passa a PostHog Cloud nella regione UE
    /// (<c>eu.i.posthog.com</c>), senza i cookie e senza l'indirizzo IP della
    /// postazione. Risponde direttamente su <c>/batch/</c>, senza rinvii.
    /// </para>
    /// <para>
    /// <b>Chi compila una copia per un altro server cambia questa riga</b> e
    /// <see cref="DefaultProjectKey"/>. Va scritto l'indirizzo base, senza il percorso
    /// dell'API: <c>https://eu.i.posthog.com/</c> per un proprio progetto su PostHog
    /// Cloud nella regione UE, oppure quello di un'istanza propria,
    /// <c>https://statistiche.example.it/</c>. Il percorso <c>batch/</c> lo aggiunge il
    /// programma. La scheda Diagnostica dice il nome del server da sé, e la guida in
    /// linea fa da informativa solo se il server è quello dell'autore: vedi
    /// <see cref="Core.Services.TelemetryDefault.AuthorServerHost"/>.
    /// </para>
    /// <para>
    /// <b>Sul cloud, l'indirizzo con «.i.».</b> È quello dell'invio degli eventi;
    /// <c>eu.posthog.com</c> è l'applicazione web. Il client non segue i rinvii — vedi
    /// <see cref="PostHogClient"/> — quindi l'indirizzo va scritto quello giusto, non uno
    /// che ci arrivi rimandando.
    /// </para>
    /// <para>
    /// <b>Solo <c>https://</c>.</b> Qualunque altro schema viene rifiutato e le statistiche
    /// restano spente: su HTTP la chiave del progetto e l'identificativo dell'installazione
    /// viaggerebbero in chiaro, e chiunque sul percorso potrebbe leggere o falsare quello
    /// che arriva.
    /// </para>
    /// <para>
    /// <b>Compilare con un indirizzo qui accende le statistiche su ogni postazione</b>,
    /// una volta sola, al primo avvio: vedi <see cref="AppSettings.ApplyTelemetryDefault"/>.
    /// Chi distribuisce una copia senza statistiche svuota questa riga e
    /// <see cref="DefaultProjectKey"/>.
    /// </para>
    /// </remarks>
    public const string DefaultServerUrl = "https://telemetry.curti.cloud/";

    /// <summary>Chiave predefinita del progetto PostHog.</summary>
    /// <remarks>
    /// <para>
    /// <b>È la chiave del progetto, quella che comincia con <c>phc_</c></b>: PostHog la
    /// chiama «Project API key» e la mette lui stesso nelle pagine web, perché permette
    /// soltanto di scrivere eventi. Non è un segreto, e per questo sta in
    /// <c>settings.json</c> e viaggia nel pacchetto di configurazione.
    /// </para>
    /// <para>
    /// <b>Sta nel repository pubblico, e va bene così.</b> Chi la legge può scrivere
    /// eventi falsi nel progetto, ma potrebbe farlo comunque: da qualunque copia
    /// installata la chiave si legge in <c>settings.json</c> o nell'eseguibile. Contro
    /// gli eventi falsi non protegge il segreto, protegge il ponte, che si può fermare o
    /// limitare dal lato del server.
    /// </para>
    /// <para>
    /// <b>È scritta in due pezzi di proposito.</b> Tutta d'un pezzo ha la forma esatta di
    /// una chiave PostHog, e la protezione dei segreti di GitHub può rifiutare il push:
    /// con una chiave finta nelle prove è già successo. Il compilatore la ricompone, ed è
    /// una costante come prima.
    /// </para>
    /// <para>
    /// <b>Mai una chiave personale</b>, quelle che cominciano con <c>phx_</c>: leggono e
    /// cancellano i dati di tutto il progetto, e su una postazione le leggerebbe
    /// chiunque apra un file di testo. Una chiave che non comincia con <c>phc_</c> viene
    /// rifiutata e le statistiche restano spente.
    /// </para>
    /// </remarks>
    public const string DefaultProjectKey = "phc_" + "Dah3A3XYjZS2eH5cUSQAdpXPg73e9tEWhbyJZQzRtzQs";

    /// <summary>Indirizzo base dell'istanza PostHog.</summary>
    public string ServerUrl { get; init; } = DefaultServerUrl;

    /// <summary>Chiave del progetto PostHog, con il prefisso <c>phc_</c>.</summary>
    public string ProjectKey { get; init; } = DefaultProjectKey;

    /// <summary>Se mandare le statistiche: è la casella della scheda Diagnostica.</summary>
    /// <remarks>
    /// <para>
    /// <b>Qui il valore predefinito resta <c>false</c>, ma le statistiche sono accese di
    /// partenza</b>: le accende l'avvio, una volta sola, con
    /// <see cref="AppSettings.ApplyTelemetryDefault"/>. Così l'accensione avviene in un
    /// momento solo, prima del pacchetto di configurazione, e si annuncia. Le spegne
    /// l'operatore dalla scheda Diagnostica, oppure chi amministra con il pacchetto di
    /// configurazione, che può anche bloccare la scelta. Che cosa deve sapere l'ente lo
    /// dice <c>CONFORMITA-PA-ITALIANA.md</c>.
    /// </para>
    /// <para>
    /// Spegnendolo la postazione dimentica tutto: l'identificativo e gli eventi non
    /// ancora partiti.
    /// </para>
    /// </remarks>
    public bool Enabled { get; init; }

    /// <summary>Indirizzo a cui mandare i lotti, oppure <c>null</c> se l'indirizzo non è valido.</summary>
    [JsonIgnore]
    public Uri? BatchEndpoint => ToBatchEndpoint(ServerUrl);

    /// <summary>Se indirizzo e chiave sono utilizzabili, a prescindere dal consenso.</summary>
    [JsonIgnore]
    public bool IsConfigured => BatchEndpoint is not null && IsProjectKey(ProjectKey);

    /// <summary>Se le statistiche partono davvero.</summary>
    [JsonIgnore]
    public bool IsActive => Enabled && IsConfigured;

    /// <summary>Se il server è quello dell'autore di BlindPhone.</summary>
    /// <remarks>
    /// Si confronta il nome del server con quello dell'autore e non con
    /// <see cref="DefaultServerUrl"/>: una copia compilata con un altro server predefinito
    /// non è il server dell'autore, e l'informativa della guida non vale per lei.
    /// </remarks>
    [JsonIgnore]
    public bool IsAuthorServer => BatchEndpoint is { } indirizzo
        && string.Equals(indirizzo.Host, Core.Services.TelemetryDefault.AuthorServerHost, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Traduce l'indirizzo dell'istanza in quello dell'API dei lotti.
    /// </summary>
    /// <param name="serverUrl">Indirizzo scritto nella configurazione.</param>
    /// <returns>L'indirizzo dei lotti, oppure <c>null</c> se quello dato non è accettabile.</returns>
    /// <remarks>
    /// Si rifiutano anche un nome utente o una password nell'indirizzo, una richiesta e
    /// un frammento: non servono a PostHog, e un indirizzo che li porta è stato scritto
    /// per un altro scopo.
    /// </remarks>
    public static Uri? ToBatchEndpoint(string? serverUrl)
    {
        if (string.IsNullOrWhiteSpace(serverUrl)) return null;

        if (!Uri.TryCreate(serverUrl.Trim(), UriKind.Absolute, out var indirizzo)
            || !indirizzo.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(indirizzo.Host)
            || !string.IsNullOrEmpty(indirizzo.UserInfo)
            || !string.IsNullOrEmpty(indirizzo.Query)
            || !string.IsNullOrEmpty(indirizzo.Fragment))
        {
            return null;
        }

        // Un'istanza dietro un proxy puo' stare sotto un percorso, "/statistiche": la
        // barra finale fa si' che "batch/" gli venga aggiunto invece di sostituirlo.
        var cartella = indirizzo.AbsoluteUri.EndsWith('/') ? indirizzo : new Uri(indirizzo.AbsoluteUri + "/");

        return new Uri(cartella, "batch/");
    }

    /// <summary>Indica se un testo ha la forma di una chiave di progetto PostHog.</summary>
    /// <param name="key">Chiave da verificare.</param>
    public static bool IsProjectKey(string? key)
        => key is { Length: >= 24 and <= 68 }
           && key.StartsWith("phc_", StringComparison.Ordinal)
           && key.AsSpan(4).IndexOfAnyExcept(ProjectKeyCharacters) < 0;

    private static readonly System.Buffers.SearchValues<char> ProjectKeyCharacters =
        System.Buffers.SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789");
}

/// <summary>Impostazioni di collegamento al centralino Yeastar.</summary>
public sealed record PbxSettings
{
    /// <summary>Se tentare il collegamento all'API del centralino.</summary>
    /// <remarks>
    /// <para>
    /// Va disattivato quando il centralino non espone l'API, per piano di licenza o
    /// per scelta dell'amministratore. Senza questo interruttore l'applicazione
    /// tenta comunque il collegamento e ogni interrogazione della coda risponde
    /// "collegamento al centralino interrotto": una diagnosi corretta di una
    /// situazione che non è un guasto, e che quindi non si può risolvere.
    /// </para>
    /// <para>
    /// Il valore predefinito è <c>true</c> per non disattivare il collegamento sulle
    /// postazioni già configurate e funzionanti, dove il campo manca dal file di
    /// configurazione e verrebbe letto come predefinito.
    /// </para>
    /// </remarks>
    public bool Enabled { get; init; } = true;

    /// <summary>Nome host o indirizzo del PBX.</summary>
    public string Host { get; init; } = string.Empty;

    /// <summary>Porta dell'API.</summary>
    public int Port { get; init; } = 8088;

    /// <summary>Se usare HTTPS e WSS.</summary>
    public bool UseTls { get; init; } = true;

    /// <summary>Client ID generato nel portale del PBX.</summary>
    public string ClientId { get; init; } = string.Empty;

    /// <summary>Identificativi delle code da sorvegliare.</summary>
    public IReadOnlyList<int> QueueIds { get; init; } = [];

    /// <summary>
    /// Se l'ordine dell'elenco di attesa corrisponde all'ordine di servizio.
    /// </summary>
    /// <remarks>
    /// Da attivare solo dopo la verifica su PBX reale. Finché è disattivo la
    /// posizione in coda non viene annunciata, perché dire "lei è il primo" a chi è
    /// il terzo è peggio che non dire nulla.
    /// </remarks>
    public bool WaitingListIsOrdered { get; init; }

    /// <summary>Se abilitare il prelievo selettivo di una chiamata dalla coda.</summary>
    /// <remarks>
    /// Ipotesi implementativa non ancora verificata: vedi
    /// YEASTAR-INTEGRAZIONE.md §8.1.
    /// </remarks>
    public bool EnableExperimentalQueuePick { get; init; }

    /// <summary>
    /// Se accettare qualunque certificato senza verificarlo né chiederlo.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Da usare soltanto in laboratorio. Con la richiesta di fiducia interattiva
    /// questa opzione ha perso quasi ogni ragione d'essere: un certificato
    /// autofirmato viene mostrato all'operatore, che può approvarlo una volta per
    /// tutte dopo averne confrontato l'impronta. Resta per le installazioni
    /// automatizzate dove non c'è nessuno a rispondere.
    /// </para>
    /// <para>
    /// Quando è attiva il fatto <b>compare nel riepilogo diagnostico e a ogni
    /// collegamento nel registro</b>: una postazione che ha rinunciato a verificare
    /// con chi sta parlando deve poterlo dimostrare a chi la verifica, e soprattutto
    /// non deve poterlo nascondere.
    /// </para>
    /// </remarks>
    public bool AcceptAnyCertificate { get; init; }
}

/// <summary>Impostazioni di accessibilità.</summary>
public sealed record AccessibilitySettings
{
    /// <summary>
    /// Instradamento della voce: Automatic, UiaOnly, ScreenReaderOnly,
    /// InternalVoiceOnly, Both.
    /// </summary>
    public string SpeechChannel { get; init; } = "Automatic";

    /// <summary>
    /// Se BlindPhone può pronunciare gli annunci con la propria voce sintetica.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Vince su <see cref="SpeechChannel"/>: a <c>false</c> la voce interna tace in
    /// qualunque modalità, e gli annunci restano affidati allo screen reader tramite
    /// le notifiche UI Automation.
    /// </para>
    /// <para>
    /// Il valore predefinito è <c>true</c> perché su una postazione senza screen
    /// reader la voce interna è l'unico canale sonoro: partire spenti renderebbe il
    /// posto operatore muto per chi non ha ancora configurato nulla, che è la
    /// situazione del primo avvio.
    /// </para>
    /// </remarks>
    public bool InternalVoiceEnabled { get; init; } = true;

    /// <summary>Livello di dettaglio degli annunci.</summary>
    public VerbosityLevel Verbosity { get; init; } = VerbosityLevel.Standard;

    /// <summary>Modalità di annuncio automatico della coda.</summary>
    public QueueAnnouncementMode QueueMode { get; init; } = QueueAnnouncementMode.CountOnly;

    /// <summary>Come leggere i numeri telefonici.</summary>
    public DigitGrouping DigitGrouping { get; init; } = DigitGrouping.Single;

    /// <summary>Se sopprimere gli annunci non critici durante la conversazione.</summary>
    /// <remarks>
    /// Spento per impostazione predefinita: fra la risposta e la chiusura l'operatore
    /// non vedente restava senza nessuna notizia, e le cose che accadono mentre si
    /// parla sono proprio quelle che contano. La sovrapposizione resta governata dal
    /// dispositivo separato degli annunci e dall'attenuazione. Vedi
    /// <see cref="Core.Accessibility.AnnouncementOptions.SilenceDuringConversation"/>.
    /// </remarks>
    public bool SilenceDuringConversation { get; init; } = false;

    /// <summary>Soglia di attesa oltre la quale scatta l'allerta, in secondi.</summary>
    public int QueueWaitThresholdSeconds { get; init; } = 60;

    /// <summary>Intervallo del promemoria di chiamata in attesa, in secondi.</summary>
    public int HoldReminderSeconds { get; init; } = 30;

    /// <summary>Se riprodurre gli earcon.</summary>
    public bool EarconsEnabled { get; init; } = true;

    /// <summary>Volume degli earcon, da 0 a 1.</summary>
    public float EarconVolume { get; init; } = 0.6f;

    /// <summary>Se posizionare gli earcon nello spazio stereo per famiglia di evento.</summary>
    public bool EarconSpatialPanning { get; init; } = true;

    /// <summary>Se aggiornare la riga di stato del display braille.</summary>
    public bool BrailleEnabled { get; init; } = true;

    /// <summary>Nome della voce interna da usare.</summary>
    public string? InternalVoiceName { get; init; }

    /// <summary>Velocità della voce interna, da -10 a 10.</summary>
    public int InternalVoiceRate { get; init; } = 2;

    /// <summary>Finestra della doppia pressione, in millisecondi.</summary>
    public int DoubleTapWindowMs { get; init; } = 400;

    /// <summary>Tema dei colori dell'interfaccia.</summary>
    /// <remarks>
    /// Sta fra le impostazioni di accessibilità e non fra quelle di aspetto perché è
    /// lì che serve: il turno di notte si copre spesso in penombra, e per chi ha una
    /// ipovisione la scelta fra fondo chiaro e fondo scuro non è un gusto ma la
    /// differenza fra leggere lo schermo e non leggerlo.
    /// </remarks>
    public AppTheme Theme { get; init; } = AppTheme.FollowSystem;

    /// <summary>
    /// Se scrivere la scorciatoia da tastiera sui pulsanti della finestra principale.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Serve a chi guarda lo schermo, non a chi lo ascolta.</b> Lo screen reader la
    /// scorciatoia la dice già, nella descrizione di ogni pulsante. Chi invece guarda —
    /// un collega che affianca l'operatore nelle prime settimane, un operatore
    /// ipovedente con l'ingranditore — la trovava solo nel fumetto, cioè passando con
    /// il mouse su ogni pulsante: il modo più lento di imparare un tasto.
    /// </para>
    /// <para>
    /// <b>Spenta di partenza</b>, perché allarga i pulsanti e un aggiornamento non deve
    /// cambiare l'aspetto di una postazione che nessuno ha toccato. Con le due barre
    /// dei comandi separate il costo è più basso di quando i tasti erano stati tolti —
    /// la barra della chiamata ha al massimo otto voci — ma resta una scelta di chi usa
    /// la postazione.
    /// </para>
    /// </remarks>
    public bool ShowHotkeysOnButtons { get; init; }
}

/// <summary>
/// Tema dei colori dell'interfaccia.
/// </summary>
/// <remarks>
/// <b>Con il contrasto elevato attivo la scelta non viene applicata</b>, in nessuno
/// dei tre valori: comandano i colori di Windows. Chi usa il contrasto elevato lo ha
/// configurato su misura per la propria vista, e un tema scritto dal prodotto sarebbe
/// l'unica finestra della macchina a ignorarlo.
/// </remarks>
public enum AppTheme
{
    /// <summary>Segue il tema chiaro o scuro impostato in Windows.</summary>
    FollowSystem,

    /// <summary>Fondo chiaro, sempre.</summary>
    Light,

    /// <summary>Fondo scuro, sempre.</summary>
    Dark,
}

/// <summary>
/// Quale suono fa la suoneria: una delle tre installate con il programma, il segnale
/// sintetizzato o un file dell'operatore.
/// </summary>
/// <remarks>
/// Si salva per nome e non per numero, come gli altri elenchi delle impostazioni:
/// un valore aggiunto in mezzo non sposta quelli già scritti in <c>settings.json</c>.
/// </remarks>
public enum RingtoneChoice
{
    /// <summary>La prima delle suonerie installate con BlindPhone.</summary>
    Bundled1,

    /// <summary>La seconda delle suonerie installate con BlindPhone.</summary>
    Bundled2,

    /// <summary>La terza delle suonerie installate con BlindPhone, la predefinita.</summary>
    Bundled3,

    /// <summary>Il segnale sintetizzato di BlindPhone, di un quarto di secondo.</summary>
    Signal,

    /// <summary>Il file indicato in <see cref="AppSettings.RingtonePath"/>.</summary>
    Custom,
}

/// <summary>
/// Regolazione del percorso audio della conversazione.
/// </summary>
/// <remarks>
/// Valori esposti all'operatore perché quello giusto dipende dalla rete e non è
/// determinabile in anticipo: la configurazione che funziona su rete locale cablata
/// produce interruzioni su Wi-Fi o su collegamento geografico. La diagnostica
/// riporta il numero di svuotamenti del buffer, che è il dato su cui regolarsi
/// invece di procedere a orecchio.
/// </remarks>
public sealed record AudioTuning
{
    /// <summary>
    /// Cuscinetto accumulato prima di iniziare a riprodurre, in millisecondi.
    /// </summary>
    /// <remarks>
    /// Decide fra interruzioni e ritardo. Indicativamente: 40-60 su rete locale,
    /// 80-120 come compromesso prudente, 150-250 su reti disturbate. Oltre 150 il
    /// ritardo comincia a produrre sovrapposizioni con l'interlocutore.
    /// </remarks>
    public int JitterBufferMs { get; init; } = 100;

    /// <summary>Capienza massima del buffer di riproduzione, in millisecondi.</summary>
    public int MaxBufferMs { get; init; } = 500;

    /// <summary>Latenza richiesta al dispositivo audio, in millisecondi.</summary>
    /// <remarks>
    /// Sotto i 50 millisecondi alcune schede USB producono scatti a prescindere
    /// dallo stato della rete.
    /// </remarks>
    public int DeviceLatencyMs { get; init; } = 100;

    /// <summary>Durata di pacchettizzazione dell'audio trasmesso, in millisecondi.</summary>
    public int PacketMs { get; init; } = 20;
}

/// <summary>
/// Comportamento della finestra e dell'icona nell'area di notifica.
/// </summary>
/// <remarks>
/// Su un posto operatore chiudere la finestra di un softphone significa smettere di
/// ricevere chiamate, e i chiamanti squillano a vuoto senza che nessuno se ne
/// accorga. Con l'icona nell'area di notifica la chiusura diventa un "metti via" e la
/// registrazione al centralino resta attiva.
/// </remarks>
public sealed record TraySettings
{
    /// <summary>Se mostrare l'icona nell'area di notifica.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// Se chiudendo la finestra BlindPhone deve restare in esecuzione.
    /// </summary>
    /// <remarks>
    /// Vale solo con l'icona attiva: senza icona, nascondere la finestra lascerebbe
    /// il programma in esecuzione senza alcun modo visibile di riaprirlo.
    /// </remarks>
    public bool MinimizeToTrayOnClose { get; init; } = true;

    /// <summary>
    /// Se riportare in primo piano la finestra all'arrivo di una chiamata.
    /// </summary>
    /// <remarks>
    /// <para>
    /// È l'unica deroga alla regola per cui il focus si sposta solo su azione
    /// dell'operatore, e la deroga è necessaria: con la finestra riposta nell'area di
    /// notifica non c'è nulla su cui agire, e i comandi locali non arrivano.
    /// </para>
    /// <para>
    /// Si può disattivare perché su una postazione dove l'operatore prende appunti in
    /// un altro programma la finestra che salta davanti interrompe la digitazione. In
    /// quel caso restano le scorciatoie globali, che rispondono senza cambiare
    /// finestra.
    /// </para>
    /// </remarks>
    public bool RestoreOnIncomingCall { get; init; } = true;

    /// <summary>
    /// Se tenere sempre acceso il blocco numerico del tastierino finché BlindPhone è in esecuzione.
    /// </summary>
    public bool KeepNumLockOn { get; init; } = true;
}

/// <summary>Impostazioni relative alle chiamate e al trasferimento.</summary>
public sealed record CallSettings
{
    /// <summary>
    /// Modalità del tasto unico di trasferimento: ProgressiveDoubleTap oppure
    /// ProgressiveOnly. Un valore sconosciuto, compreso il vecchio ExplicitChoice,
    /// vale come ProgressiveDoubleTap.
    /// </summary>
    public string TransferMode { get; init; } = "ProgressiveDoubleTap";

    /// <summary>Timeout della consultazione, in secondi.</summary>
    public int ConsultationTimeoutSeconds { get; init; } = 20;

    /// <summary>Se chiedere conferma prima di trasferire verso un numero esterno.</summary>
    public bool ConfirmExternalTransfers { get; init; } = true;

    /// <summary>Se avvisare quando la destinazione risulta non disponibile.</summary>
    public bool WarnOnUnavailableDestination { get; init; } = true;

    /// <summary>Lunghezza massima di un numero perché sia considerato interno.</summary>
    public int MaxInternalNumberLength { get; init; } = 5;

    /// <summary>
    /// Se far sentire all'interlocutore l'avviso vocale di inizio e fine
    /// registrazione.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Attivo per impostazione predefinita, ed è il valore che va lasciato.</b>
    /// L'avviso non è una cortesia: informare chi è in linea prima che la raccolta
    /// cominci è ciò che rende lecita la registrazione di una conversazione, e su un
    /// centralino di ente pubblico è l'adempimento su cui i controlli si fermano per
    /// primi.
    /// </para>
    /// <para>
    /// Si può togliere perché esistono postazioni in cui l'informativa è già data
    /// altrove — un messaggio registrato all'ingresso della coda, un cartello, una
    /// clausola accettata in fase di contatto — e ripeterla a ogni registrazione
    /// sarebbe un doppione. Toglierlo <b>non</b> toglie l'obbligo di informare: sposta
    /// solo il momento in cui lo si fa, e BlindPhone lo dice all'operatore ogni volta
    /// che la registrazione parte senza avviso.
    /// </para>
    /// </remarks>
    public bool AnnounceRecording { get; init; } = true;
}

/// <summary>
/// Attesa su interno occupato: il cliente destinato a un collega occupato resta in
/// attesa con musica e messaggio, e passa al collega appena si libera.
/// </summary>
/// <remarks>
/// <para>
/// <b>La compila il tecnico</b>, nella scheda «Attesa su occupato» delle impostazioni.
/// Sta in <c>settings.json</c> come tutto il resto, nella sezione <c>colleagueWait</c>;
/// un file di configurazione che non la contiene la riceve con i valori di partenza al
/// primo salvataggio.
/// </para>
/// <para>
/// <b>Di partenza è spenta</b> (<see cref="WaitMode.No"/>): una postazione già
/// installata si comporta come prima finché qualcuno non sceglie una modalità.
/// </para>
/// <para>
/// I numeri e i codici sono testo, scritti come li scrive il tecnico — «486, 600»,
/// «0.5/0.5» — perché è così che li trova nell'analisi e nella documentazione del
/// centralino.
/// </para>
/// </remarks>
public sealed record ColleagueWaitSettings
{
    /// <summary>Come si tiene il cliente: No, Auto, Centralino, Appoggio, Linea.</summary>
    public WaitMode Mode { get; init; } = WaitMode.No;

    /// <summary>L'interno d'appoggio, per le modalità Appoggio e Auto.</summary>
    public RelayExtensionSettings Relay { get; init; } = new();

    /// <summary>Come capire che il collega si è liberato: Auto, Blf, Richiamata.</summary>
    public FreeDetection FreeDetection { get; init; } = FreeDetection.Auto;

    /// <summary>Ogni quanti secondi richiamare il collega.</summary>
    public int ProbeSeconds { get; init; } = 20;

    /// <summary>Con lo stato dal centralino, ogni quanti secondi la richiamata di controllo.</summary>
    public int ControlProbeSeconds { get; init; } = 60;

    /// <summary>Interni da sorvegliare solo richiamandoli, separati da virgole.</summary>
    public string ToneOnlyExtensions { get; init; } = string.Empty;

    /// <summary>Quando passare il cliente: Squillo, Risposta, Annuncio.</summary>
    public HandOverMoment HandOver { get; init; } = HandOverMoment.Squillo;

    /// <summary>La frase che il cliente sente durante l'attesa.</summary>
    public string Message { get; init; } = ColleagueWaitOptions.DefaultMessage;

    /// <summary>Ogni quanti secondi il cliente sente il messaggio.</summary>
    public int MessageSeconds { get; init; } = 30;

    /// <summary>File WAV con la musica; vuoto per la melodia di BlindPhone.</summary>
    public string MusicFile { get; init; } = string.Empty;

    /// <summary>Dopo quanti secondi l'attesa scade.</summary>
    public int MaxWaitSeconds { get; init; } = 300;

    /// <summary>Che cosa succede alla scadenza: Ritorna, Segreteria.</summary>
    public WaitExpiry Expiry { get; init; } = WaitExpiry.Ritorna;

    /// <summary>Codice da comporre davanti all'interno per la sua segreteria.</summary>
    public string VoicemailPrefix { get; init; } = string.Empty;

    /// <summary>Quanti clienti possono aspettare insieme, da 1 a 14.</summary>
    public int MaxWaiting { get; init; } = 5;

    /// <summary>Codici di risposta SIP che valgono come occupato, separati da virgole.</summary>
    public string BusyCodes { get; init; } = "486, 600";

    /// <summary>Codice davanti all'interno nella modalità Centralino.</summary>
    public string PbxPrefix { get; init; } = string.Empty;

    /// <summary>Numero a cui passare i clienti ancora in attesa quando BlindPhone si chiude.</summary>
    public string FallbackNumber { get; init; } = string.Empty;

    /// <summary>Cadenza del tono di occupato, secondi acceso e spento.</summary>
    public string BusyCadence { get; init; } = "0.5/0.5";

    /// <summary>Cadenza del tono di libero, secondi acceso e spento.</summary>
    public string RingbackCadence { get; init; } = "1/4";

    /// <summary>Riporta le impostazioni nelle opzioni che il servizio usa, correggendo i valori fuori misura.</summary>
    /// <param name="options">Opzioni da aggiornare; la stessa istanza che il servizio legge.</param>
    public void ApplyTo(ColleagueWaitOptions options)
    {
        options.Mode = Mode;
        options.FreeDetection = FreeDetection;
        options.HandOver = HandOver;
        options.ProbeInterval = TimeSpan.FromSeconds(Math.Clamp(ProbeSeconds, 5, 600));
        options.ControlProbeInterval = TimeSpan.FromSeconds(Math.Clamp(ControlProbeSeconds, 10, 3600));
        options.MessageInterval = TimeSpan.FromSeconds(Math.Clamp(MessageSeconds, 10, 600));
        options.MaxWait = TimeSpan.FromSeconds(Math.Clamp(MaxWaitSeconds, 30, 3600));
        options.Expiry = Expiry;
        options.MaxWaiting = Math.Clamp(MaxWaiting, 1, ColleagueWaitOptions.AbsoluteMaxWaiting);

        var codes = ColleagueWaitOptions.ParseCodes(BusyCodes);
        options.BusyCodes = codes.Count > 0 ? codes : [486, 600];

        options.ToneOnlyExtensions = ColleagueWaitOptions.ParseExtensions(ToneOnlyExtensions);
        options.VoicemailPrefix = VoicemailPrefix?.Trim() ?? string.Empty;
        options.PbxPrefix = PbxPrefix?.Trim() ?? string.Empty;
        options.FallbackNumber = FallbackNumber?.Trim() ?? string.Empty;
        options.Message = string.IsNullOrWhiteSpace(Message) ? ColleagueWaitOptions.DefaultMessage : Message.Trim();
        options.MusicFile = MusicFile?.Trim() ?? string.Empty;
        options.BusyCadence = ToneCadence.Parse(BusyCadence, ToneCadence.DefaultBusy);
        options.RingbackCadence = ToneCadence.Parse(RingbackCadence, ToneCadence.DefaultRingback);
    }
}

/// <summary>
/// L'interno d'appoggio: un secondo interno che BlindPhone registra sullo stesso
/// centralino dell'account in uso, su cui i clienti aspettano.
/// </summary>
/// <remarks>
/// La password non sta qui ma nell'archivio cifrato dei segreti, legata al centralino
/// come quelle degli account: vedi <see cref="PasswordKey"/>.
/// </remarks>
public sealed record RelayExtensionSettings
{
    /// <summary>Chiave della password nell'archivio dei segreti.</summary>
    public const string PasswordKey = "colleague-wait.relay.password";

    /// <summary>Numero dell'interno d'appoggio, che è anche il nome utente SIP.</summary>
    public string Extension { get; init; } = string.Empty;

    /// <summary>Nome per l'autenticazione, se diverso dall'interno.</summary>
    public string AuthId { get; init; } = string.Empty;

    /// <summary>Porta locale della segnalazione; 0 la sceglie il sistema.</summary>
    public int LocalPort { get; init; }

    /// <summary><c>true</c> se l'interno è compilato.</summary>
    [JsonIgnore]
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Extension);
}


/// <summary>
/// I colleghi di cui il centralinista vuole sapere se sono alla postazione.
/// </summary>
/// <remarks>
/// <para>
/// <b>L'elenco lo scrive l'operatore</b>, e non si ricava dalla rubrica. Una rubrica di
/// ente contiene centinaia di nomi fra cui uffici, code, risponditori e recapiti
/// esterni: sorvegliarli tutti sarebbe un sondaggio al secondo per riempire una tabella
/// che nessuno percorre. Chi sta al centralino sa quali sono i dieci o venti interni che
/// gli servono davvero, e sono quelli.
/// </para>
/// <para>
/// Il formato è una riga per collega: prima l'interno, poi il nominativo se si vuole
/// scriverlo a mano. Vedi <see cref="Core.Domain.ColleagueRoster"/>.
/// </para>
/// </remarks>
public sealed record ColleaguesSettings
{
    /// <summary>
    /// Elenco degli interni da sorvegliare, una riga per collega.
    /// </summary>
    /// <remarks>
    /// Vuoto significa funzione spenta: la sezione non compare nella finestra
    /// principale e nessun sondaggio parte. È il comportamento predefinito, perché è
    /// l'unico che non faccia partire traffico verso il centralino su una postazione
    /// appena installata.
    /// </remarks>
    public string Monitored { get; init; } = string.Empty;

    /// <summary>
    /// Ogni quanti secondi verificare, in secondi.
    /// </summary>
    /// <remarks>
    /// Un minuto. Un collega non si siede e non si alza ogni cinque secondi, e la
    /// risposta a questa domanda cambia poche volte in un turno: chiedere più spesso
    /// peserebbe sul centralino per un dato che resta lo stesso. Valori sotto i quindici
    /// secondi vengono riportati a quindici da
    /// <see cref="Core.Services.ShiftBoardService"/>.
    /// </remarks>
    public int RefreshSeconds { get; init; } = 60;
}

/// <summary>Configurazione completa dell'applicazione.</summary>
/// <remarks>
/// Serializzata in <c>%APPDATA%\BlindPhone\settings.json</c>. Non contiene alcun
/// segreto: password SIP e Client Secret dell'API vivono nel deposito protetto
/// gestito da <see cref="SecretStore"/>.
/// </remarks>
public sealed record AppSettings
{
    /// <summary>Versione dello schema, per le future migrazioni.</summary>
    /// <remarks>
    /// <list type="bullet">
    ///   <item><description>2 — gli account SIP sono diventati un elenco.</description></item>
    ///   <item><description>3 — il registro passa a «tutto» per la durata della beta.</description></item>
    ///   <item><description>
    ///   4 — durante la conversazione gli annunci non tacciono più.
    ///   </description></item>
    ///   <item><description>
    ///   5 — l'indirizzo vuoto degli aggiornamenti diventa quello del portale.
    ///   </description></item>
    ///   <item><description>
    ///   6 — le statistiche d'uso ricevono indirizzo e chiave predefiniti, dove nessuno li
    ///   aveva scelti. Dopo la 5 e non al suo posto: la 5 era gia' arrivata alle
    ///   postazioni con la 1.0.21.1, e le due sono nate in parallelo.
    ///   </description></item>
    /// </list>
    /// Vedi <see cref="Migrate"/>.
    /// </remarks>
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>Versione di schema prodotta da questa versione di BlindPhone.</summary>
    public const int CurrentSchemaVersion = 6;

    /// <summary>
    /// Account SIP configurato, il primo dell'elenco.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Resta per compatibilità e non è più la sorgente di verità.</b> Le
    /// configurazioni scritte prima degli account multipli hanno questo campo e non
    /// <see cref="SipAccounts"/>: la migrazione lo travasa nell'elenco al primo
    /// avvio. Da quel momento in poi vale l'elenco, e questo campo continua a
    /// riportare l'account predefinito perché una configurazione esportata resti
    /// leggibile da una versione precedente.
    /// </para>
    /// </remarks>
    public SipSettings Sip { get; init; } = new();

    /// <summary>
    /// Tutti gli account SIP configurati sulla postazione.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Servono a un caso concreto e frequente: un centralinista che copre due enti,
    /// o una postazione condivisa a turni fra persone con interni diversi. Prima
    /// l'unico modo era riscrivere l'account a mano a ogni cambio, cioè quattro campi
    /// e una password in un pannello, con la postazione fuori servizio nel frattempo.
    /// </para>
    /// <para>
    /// Le password non stanno qui: ciascuna vive nel deposito protetto sotto la
    /// chiave dell'account. Vedi <see cref="SipSettings.PasswordKey"/>.
    /// </para>
    /// </remarks>
    public IReadOnlyList<SipSettings> SipAccounts { get; init; } = [];

    /// <summary>
    /// Identificativo dell'account con cui BlindPhone si registra all'avvio.
    /// </summary>
    /// <remarks>
    /// Se vuoto o se punta a un account che non esiste più, vale il primo
    /// dell'elenco: una postazione senza account predefinito valido deve comunque
    /// partire registrata, perché la sola alternativa è un telefono che non squilla.
    /// </remarks>
    public string? DefaultSipAccountId { get; init; }

    /// <summary>Rete della postazione: porta SIP, porte audio, User-Agent.</summary>
    public NetworkSettings Network { get; init; } = new();

    /// <summary>
    /// Account per cui la deviazione risulta chiesta al centralino e non ancora tolta.
    /// </summary>
    /// <remarks>
    /// <para>
    /// È quello che BlindPhone ha chiesto, non quello che il centralino sa: la deviazione
    /// vive lì, e la si toglie anche da un altro telefono. Serve al promemoria dell'avvio e
    /// del ritorno dalla pausa, perché una deviazione dimenticata manda le chiamate dell'ente
    /// a una persona che non lo sa.
    /// </para>
    /// <para>
    /// <b>Fuori dagli account, di proposito</b>, come <see cref="TelemetryDefaultApplied"/>: il
    /// pacchetto di configurazione porta gli account interi, e porterebbe questo stato dalla
    /// postazione di chi lo prepara a tutte le altre.
    /// </para>
    /// </remarks>
    public IReadOnlyList<string> ForwardedAccountIds { get; init; } = [];

    /// <summary>Recapiti e comportamento della segnalazione all'assistenza.</summary>
    public SupportSettings Support { get; init; } = new();

    /// <summary>
    /// Criterio che limita ciò che l'operatore può modificare.
    /// </summary>
    /// <remarks>
    /// Vive qui, cioè in un file su cui l'utente ha pieno controllo: <b>protegge
    /// dalla modifica accidentale, non dalla volontà</b>. Il vincolo non aggirabile è
    /// quello di postazione, che sta nel registro di Windows sotto una chiave
    /// riservata agli amministratori e ha la precedenza su questo. Vedi
    /// <see cref="ConfigurationPolicy"/>.
    /// </remarks>
    public ConfigurationPolicy Policy { get; init; } = new();

    /// <summary>
    /// Revisione dell'ultimo pacchetto di configurazione applicato.
    /// </summary>
    /// <remarks>
    /// Permette all'amministratore di aggiornare una configurazione già distribuita:
    /// un pacchetto con revisione più alta viene applicato da solo al primo avvio,
    /// uno con revisione uguale o più bassa viene ignorato. Senza, l'unica
    /// alternativa sarebbe riapplicarlo a ogni avvio, cancellando le regolazioni che
    /// l'operatore ha fatto nelle sezioni deliberatamente lasciate libere.
    /// </remarks>
    public int AppliedConfigurationRevision { get; init; }

    /// <summary>Impostazioni del centralino.</summary>
    public PbxSettings Pbx { get; init; } = new();

    /// <summary>Impostazioni di accessibilità.</summary>
    public AccessibilitySettings Accessibility { get; init; } = new();

    /// <summary>Impostazioni delle chiamate.</summary>
    public CallSettings Calls { get; init; } = new();

    /// <summary>Attesa su interno occupato.</summary>
    public ColleagueWaitSettings ColleagueWait { get; init; } = new();

    /// <summary>Colleghi di cui sapere se sono in turno.</summary>
    public ColleaguesSettings Colleagues { get; init; } = new();

    /// <summary>Finestra e icona nell'area di notifica.</summary>
    public TraySettings Tray { get; init; } = new();

    /// <summary>Aggiornamenti scaricati dal server dell'ente.</summary>
    public UpdateSettings Updates { get; init; } = new();

    /// <summary>Statistiche d'uso anonime, accese di partenza.</summary>
    /// <remarks>
    /// Un file scritto da una versione che non le conosceva non ha la proprietà, e riceve
    /// il server e la chiave predefiniti: sono i valori di <see cref="TelemetrySettings"/>.
    /// Un file che le conosceva ma le aveva vuote riceve gli stessi valori una volta sola,
    /// dalla migrazione dello schema 6. L'accensione la fa l'avvio, una volta sola: vedi
    /// <see cref="ApplyTelemetryDefault"/>.
    /// </remarks>
    public TelemetrySettings Telemetry { get; init; } = new();

    /// <summary>
    /// Se su questa postazione, per questo utente di Windows, le statistiche d'uso sono già
    /// state accese di partenza, o l'operatore ha già deciso dalla scheda Diagnostica.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>L'accensione di partenza avviene una volta sola.</b> Diventa <c>true</c> al primo
    /// avvio, e quando l'operatore cambia la casella nella scheda Diagnostica. Da quel
    /// momento chi le spegne le ritrova spente, e un pacchetto di configurazione applicato
    /// dopo vale come una scelta dell'ente.
    /// </para>
    /// <para>
    /// <b>Sostituisce <c>telemetryConsentAsked</c></b>, che ricordava la domanda del primo
    /// avvio, tolta il 12 dicembre 2026. Il nome è nuovo di proposito: un file scritto
    /// prima non ha questa voce, e la postazione che si aggiorna ripassa dall'accensione,
    /// anche dove l'operatore aveva risposto no o l'ente aveva bloccato la scheda
    /// Diagnostica. La vecchia voce, nel file, si ignora e sparisce al primo salvataggio.
    /// </para>
    /// <para>
    /// <b>Sta qui e non dentro <see cref="Telemetry"/>, di proposito.</b> Il pacchetto di
    /// configurazione porta la sezione delle statistiche intera, e con lei porterebbe
    /// questo valore dalla postazione dell'amministratore a tutte le altre. Fuori da
    /// <see cref="Telemetry"/> il pacchetto non lo tocca, come
    /// <see cref="AppliedConfigurationRevision"/>.
    /// </para>
    /// </remarks>
    public bool TelemetryDefaultApplied { get; init; }

    /// <summary>
    /// Accende le statistiche d'uso, se è la prima volta e se c'è un server valido.
    /// </summary>
    /// <param name="turnedOn">Se le ha accese adesso: è quello che va annunciato.</param>
    /// <returns>
    /// La configurazione con l'accensione segnata come avvenuta; la stessa istanza se era
    /// già avvenuta.
    /// </returns>
    /// <remarks>
    /// <para>
    /// La regola sta in <see cref="Core.Services.TelemetryDefault.TurnsOn"/>. Non guarda
    /// la scheda Diagnostica né il criterio: per scelta del committente vale anche dove
    /// l'ente l'aveva bloccata.
    /// </para>
    /// <para>
    /// <b>L'avvio la chiama prima del pacchetto di configurazione</b>: un pacchetto che
    /// arriva con l'installazione, o con una revisione nuova, decide dopo, e quello che
    /// dice resta.
    /// </para>
    /// </remarks>
    public AppSettings ApplyTelemetryDefault(out bool turnedOn)
    {
        turnedOn = false;

        if (TelemetryDefaultApplied) return this;

        turnedOn = Core.Services.TelemetryDefault.TurnsOn(
            alreadyApplied: false,
            enabled: Telemetry.Enabled,
            configured: Telemetry.IsConfigured);

        return this with
        {
            TelemetryDefaultApplied = true,
            Telemetry = turnedOn ? Telemetry with { Enabled = true } : Telemetry,
        };
    }

    /// <summary>Da dove arriva la rubrica.</summary>
    public ContactsSettings Contacts { get; init; } = new();

    /// <summary>
    /// Come l'operatore comanda la postazione: scorciatoie complete o tastierino.
    /// </summary>
    /// <remarks>
    /// La modalità semplificata <b>aggiunge</b> i quattro tasti del tastierino e blocca
    /// la rimappatura delle scorciatoie; non toglie nulla di quello che c'era.
    /// </remarks>
    public InteractionMode Interaction { get; init; } = InteractionMode.Standard;

    /// <summary>Dispositivo del microfono.</summary>
    /// <remarks>
    /// <b>Il campo <c>Volume</c> qui è ignorato</b>, e lo è sempre stato: la cattura non
    /// l'ha mai letto. Il livello della voce trasmessa è il guadagno in decibel di
    /// <see cref="MicrophoneProcessing"/>, che può anche alzare. Il campo resta per non
    /// cambiare la forma dei file già scritti; non dargli un significato adesso evita
    /// che un valore modificato a mano anni fa, senza effetto, si trovi applicato di
    /// colpo dopo un aggiornamento.
    /// </remarks>
    public AudioRouteSettings Microphone { get; init; } = new(null, null);

    /// <summary>Dispositivo e volume della conversazione.</summary>
    public AudioRouteSettings Conversation { get; init; } = new(null, null);

    /// <summary>Dispositivo e volume della suoneria.</summary>
    public AudioRouteSettings Ringer { get; init; } = new(null, null, 0.8f);

    /// <summary>
    /// Quale suoneria suona, scelta nel pannello. Vuota, la decide
    /// <see cref="EffectiveRingtone"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Vuota e non con un valore di partenza</b>, e non è una svista. Prima di
    /// questa voce la suoneria era un file in <see cref="RingtonePath"/> o, senza file,
    /// il segnale sintetizzato. Un valore di partenza varrebbe anche per chi aveva
    /// scelto un file, e gli toglierebbe la sua suoneria all'aggiornamento; vuota,
    /// invece, si guarda il percorso: chi ha un file lo tiene, chi non l'ha passa alla
    /// suoneria predefinita. La voce si scrive al primo salvataggio dal pannello.
    /// </para>
    /// </remarks>
    public RingtoneChoice? Ringtone { get; init; }

    /// <summary>
    /// File audio da usare come suoneria quando la scelta è
    /// <see cref="RingtoneChoice.Custom"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Resta salvato anche quando si sceglie un'altra suoneria, così chi torna alla
    /// personalizzata ritrova il suo file.
    /// </para>
    /// <para>
    /// Se il file indicato non esiste più — spostato, rinominato, su una unità di
    /// rete non raggiungibile — suona la suoneria predefinita invece di restare
    /// muti. Una suoneria che non suona è il guasto peggiore possibile su un posto
    /// operatore, e va evitato anche a costo di ignorare la preferenza espressa.
    /// </para>
    /// </remarks>
    public string? RingtonePath { get; init; }

    /// <summary>La suoneria installata che suona quando nessuno ne ha scelta un'altra.</summary>
    public const RingtoneChoice DefaultRingtone = RingtoneChoice.Bundled3;

    /// <summary>
    /// La suoneria che suona davvero: quella scelta, oppure, se nessuno l'ha mai
    /// scelta dal pannello, il file indicato o la suoneria predefinita.
    /// </summary>
    /// <remarks>
    /// Un metodo e non una proprietà: una proprietà finirebbe in <c>settings.json</c>
    /// accanto alla scelta, e le due potrebbero dire cose diverse.
    /// </remarks>
    public RingtoneChoice EffectiveRingtone()
        => Ringtone ?? (string.IsNullOrWhiteSpace(RingtonePath) ? DefaultRingtone : RingtoneChoice.Custom);

    /// <summary>
    /// Quale suoneria suona per le chiamate degli interni, scelta nel pannello. Vuota, la
    /// decide <see cref="EffectiveInternalRingtone"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Da qui in poi <see cref="Ringtone"/> vale per le chiamate esterne, e questa per
    /// quelle degli interni: un numero con non più cifre della soglia della scheda
    /// Chiamate e senza il più davanti (docs/ANALISI-RUBRICA-PERSONALE.md, §5).
    /// </para>
    /// <para>
    /// <b>Vuota finché non si salva il pannello</b>, per la stessa ragione di
    /// <see cref="Ringtone"/>: un valore di partenza cambierebbe il suono anche a chi
    /// aveva scelto la propria suoneria.
    /// </para>
    /// </remarks>
    public RingtoneChoice? InternalRingtone { get; init; }

    /// <summary>
    /// File audio da usare per gli interni quando la scelta è
    /// <see cref="RingtoneChoice.Custom"/>.
    /// </summary>
    /// <remarks>
    /// Come <see cref="RingtonePath"/>: resta salvato anche quando si sceglie un'altra
    /// suoneria, e un percorso di rete non si apre mai. Se il file non suona, suona la
    /// suoneria predefinita degli interni.
    /// </remarks>
    public string? InternalRingtonePath { get; init; }

    /// <summary>La suoneria installata che suona per gli interni quando nessuno ne ha scelta un'altra.</summary>
    public const RingtoneChoice DefaultInternalRingtone = RingtoneChoice.Bundled1;

    /// <summary>
    /// Se gli interni suonano come le chiamate esterne perché nessuno ha ancora scelto
    /// la loro suoneria.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Le postazioni già installate (D18).</b> Dove la suoneria non era stata cambiata
    /// — la Suoneria 3, scelta o di partenza — gli interni hanno la Suoneria 1. Dove era
    /// stata cambiata — un'altra suoneria, il segnale breve o un file — gli interni
    /// suonano come prima, cioè come gli esterni, finché non se ne sceglie un'altra:
    /// nessuna postazione cambia suono all'aggiornamento se l'operatore aveva deciso
    /// qualcosa.
    /// </para>
    /// <para>
    /// Si guarda la suoneria che suona davvero e non la sola presenza di
    /// <see cref="Ringtone"/>, che dalla 1.0.28.1 si scrive a ogni salvataggio del
    /// pannello anche da chi non l'ha mai toccata.
    /// </para>
    /// </remarks>
    public bool InternalRingtoneFollowsExternal()
        => InternalRingtone is null && EffectiveRingtone() != DefaultRingtone;

    /// <summary>
    /// La suoneria che suona davvero per gli interni: quella scelta, oppure quella degli
    /// esterni se la postazione li segue, oppure la Suoneria 1.
    /// </summary>
    public RingtoneChoice EffectiveInternalRingtone()
        => InternalRingtone
           ?? (InternalRingtoneFollowsExternal() ? EffectiveRingtone() : DefaultInternalRingtone);

    /// <summary>
    /// Il file della suoneria degli interni: il loro, oppure quello degli esterni se la
    /// postazione li segue.
    /// </summary>
    public string? EffectiveInternalRingtonePath()
        => InternalRingtoneFollowsExternal() ? RingtonePath : InternalRingtonePath;

    /// <summary>Dispositivo e volume degli annunci vocali.</summary>
    public AudioRouteSettings Announcements { get; init; } = new(null, null);

    /// <summary>Regolazione del buffer audio della conversazione.</summary>
    public AudioTuning Audio { get; init; } = new();

    /// <summary>
    /// Elaborazione del microfono: guadagno manuale, controllo automatico del livello e
    /// riduzione del rumore ambientale.
    /// </summary>
    /// <remarks>
    /// Spenta per impostazione predefinita, anche in un file di configurazione scritto
    /// da una versione che non la conosceva: la proprietà manca, e il valore di
    /// partenza è «nessuna elaborazione». Lo stesso vale per il solo guadagno, che in un
    /// file scritto prima che esistesse si legge zero. Vedi <see cref="MicrophoneProcessing"/>.
    /// </remarks>
    public MicrophoneProcessing MicrophoneProcessing { get; init; } = new();

    /// <summary>Controllo delle chiamate dai pulsanti della cuffia.</summary>
    /// <remarks>
    /// Un file scritto da una versione che non lo conosceva non ha la proprietà, e la
    /// funzione parte accesa con il ripiego multimediale spento: sono i valori di
    /// <see cref="HeadsetSettings"/>.
    /// </remarks>
    public HeadsetSettings Headset { get; init; } = new();

    // Il profilo di scorciatoie attivo NON sta qui.
    //
    // C'era, e conviveva con la stessa informazione dentro hotkeys.json: i due file
    // finivano per contraddirsi — visto succedere, con settings.json fermo su
    // "Standard" e hotkeys.json su "Standard personalizzato" — e all'avvio vinceva
    // quello sbagliato, riportando l'operatore a un profilo che non aveva scelto.
    // L'unico proprietario e' HotkeyProfileStore.

    /// <summary>Lingua dell'interfaccia.</summary>
    public string Language { get; init; } = "it-IT";

    /// <summary>
    /// Giorni di conservazione dell'elenco delle ultime chiamate.
    /// </summary>
    /// <remarks>
    /// Valori previsti dall'interfaccia: 1 giorno, 7 una settimana, 30 un mese, 0
    /// «mai», cioè conserva tutto. Un valore diverso, scritto a mano nel file, viene
    /// ricondotto alla scelta più vicina non più corta — accorciare il periodo
    /// significherebbe cancellare chiamate che l'operatore si aspetta di trovare.
    /// <para>
    /// L'elenco contiene dati di traffico, quindi dati personali: il valore
    /// predefinito è un mese e va allineato alla policy di conservazione dell'ente.
    /// </para>
    /// </remarks>
    public int CallHistoryRetentionDays { get; init; } = 30;

    /// <summary>Giorni di conservazione dei file di registro diagnostico.</summary>
    /// <remarks>
    /// I registri contengono i numeri chiamati e chiamanti, quindi dati personali:
    /// il valore va allineato alla policy di conservazione dell'ente. Due settimane
    /// bastano a indagare una segnalazione arrivata dal campo, che è il solo motivo
    /// per cui quei file esistono.
    /// </remarks>
    public int DiagnosticLogRetentionDays { get; init; } = 14;

    /// <summary>
    /// Se la modalità diagnostica è attiva.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Attiva per impostazione predefinita finché il prodotto è in versione
    /// beta.</b> È il rovesciamento di una scelta precedente, e va motivato perché la
    /// motivazione di prima non era sbagliata: il registro dettagliato contiene i
    /// numeri chiamati e chiamanti riga per riga, quindi dati personali, e su una
    /// postazione in servizio significa accumulare dati di traffico che nessuno ha
    /// chiesto di conservare.
    /// </para>
    /// <para>
    /// Quello che è cambiato è il contesto. Una beta viene installata per trovare
    /// difetti, e un difetto che si presenta una volta ogni tre giorni su una
    /// postazione dove nessuno guarda lo schermo si indaga soltanto se il registro
    /// c'era già quando è successo. Accenderla dopo la segnalazione significa
    /// chiedere di riprodurre un guasto che non si riproduce a comando.
    /// </para>
    /// <para>
    /// <b>Va rimessa a <c>false</c> quando il prodotto esce dalla beta</b>, insieme a
    /// <see cref="DiagnosticLogLevel"/>. Il pannello di diagnostica continua a dire a
    /// ogni apertura che è accesa, e continua a permettere di spegnerla: chi installa
    /// la beta in un ente con una policy di conservazione stretta deve poterlo fare.
    /// </para>
    /// </remarks>
    public bool DebugModeEnabled { get; init; } = true;

    /// <summary>
    /// Dettaglio del registro diagnostico: Trace, Debug, Information, Warning, Error.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Predefinito a <c>Trace</c> finché il prodotto è in versione beta</b>, cioè
    /// «tutto, anche il dettaglio interno»: comprende le transizioni di stato
    /// rifiutate, i pacchetti audio scartati e i messaggi SIP scambiati con il
    /// centralino — le righe che spiegano perché un comando «non ha fatto niente»,
    /// e le uniche che permettono di distinguere un difetto di BlindPhone da un
    /// comportamento del centralino.
    /// </para>
    /// <para>
    /// <b>Il prezzo va conosciuto.</b> A questo livello il file cresce di decine di
    /// megabyte per turno, e i messaggi SIP contengono i numeri per intero. La
    /// conservazione predefinita di <see cref="DiagnosticLogRetentionDays"/> giorni
    /// va allineata alla policy dell'ente, e alla fine della beta questo valore torna
    /// a <c>Information</c>.
    /// </para>
    /// </remarks>
    public string DiagnosticLogLevel { get; init; } = "Trace";

    /// <summary>
    /// Account SIP con cui registrarsi, scelto fra quelli configurati.
    /// </summary>
    /// <remarks>
    /// Applica la regola di ripiego: predefinito se valido, altrimenti il primo
    /// utilizzabile dell'elenco, altrimenti quello storico. Restituisce sempre
    /// qualcosa, anche non configurato, perché chi chiama distingue «non configurato»
    /// da «assente» guardando <see cref="SipSettings.IsUsable"/>.
    /// </remarks>
    public SipSettings ActiveSipAccount
    {
        get
        {
            if (SipAccounts.Count == 0) return Sip;

            var predefinito = SipAccounts.FirstOrDefault(a => a.Id == DefaultSipAccountId);
            if (predefinito is not null && predefinito.IsUsable) return predefinito;

            return SipAccounts.FirstOrDefault(a => a.IsUsable) ?? SipAccounts[0];
        }
    }

    /// <summary>
    /// Porta la configurazione allo schema corrente.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Il caso che questa migrazione deve non rompere</b> è una postazione in
    /// servizio che si aggiorna: ha un account funzionante in <c>Sip</c> e la
    /// password nel deposito sotto la chiave storica. Travasarlo nell'elenco
    /// assegnandogli un identificativo nuovo cambierebbe la chiave del segreto, e la
    /// password risulterebbe persa — cioè una postazione muta al primo riavvio, con
    /// l'operatore che non ha modo di capire perché.
    /// </para>
    /// <para>
    /// Per questo il primo account migrato conserva l'identificativo vuoto, che
    /// <see cref="SipSettings.PasswordKey"/> traduce nella chiave storica. Gli account
    /// aggiunti dopo ne ricevono uno proprio.
    /// </para>
    /// <para>
    /// La migrazione è idempotente: rieseguirla su una configurazione già migrata non
    /// cambia nulla.
    /// </para>
    /// </remarks>
    public AppSettings Migrate()
    {
        var migrata = MigrateSipAccounts();
        migrata = migrata.MigrateBetaLogging();
        migrata = migrata.MigrateConversationSilence();
        migrata = migrata.MigrateUpdateServer();
        migrata = migrata.MigrateTelemetryDefaults();

        return migrata.SchemaVersion == CurrentSchemaVersion
            ? migrata
            : migrata with { SchemaVersion = CurrentSchemaVersion };
    }

    /// <summary>Schema 2: l'account SIP diventa il primo di un elenco.</summary>
    private AppSettings MigrateSipAccounts()
    {
        if (SipAccounts.Count > 0)
        {
            // Gia' migrata. Si assicura solo che il predefinito punti a qualcosa che
            // esiste: un identificativo orfano — account eliminato a mano dal file —
            // lascerebbe la postazione non registrata senza dire perche'.
            return SipAccounts.Any(a => a.Id == DefaultSipAccountId)
                ? this
                : this with { DefaultSipAccountId = SipAccounts[0].Id };
        }

        // Nessun account nell'elenco: si travasa quello storico, identificativo vuoto
        // compreso, perche' e' quello che tiene insieme la password gia' salvata.
        return this with
        {
            SipAccounts = [Sip],
            DefaultSipAccountId = Sip.Id,
        };
    }

    /// <summary>
    /// Schema 3: il registro passa a «tutto» sulle postazioni già configurate.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Cambiare il solo valore predefinito non sarebbe bastato: una postazione già
    /// in uso ha <c>settings.json</c> scritto, quindi il predefinito non la tocca e
    /// resterebbe con il registro al livello normale — cioè proprio la postazione su
    /// cui la beta sta girando e da cui devono arrivare le segnalazioni.
    /// </para>
    /// <para>
    /// <b>Avviene una volta sola.</b> Dopo il primo salvataggio la versione di schema
    /// è quella corrente, e l'operatore che abbassa il dettaglio se lo tiene abbassato:
    /// chi installa la beta in un ente con una policy di conservazione stretta deve
    /// poter decidere diversamente, e questa migrazione non deve trasformarsi in una
    /// preferenza che torna da sola a ogni avvio.
    /// </para>
    /// </remarks>
    private AppSettings MigrateBetaLogging()
    {
        if (SchemaVersion >= 3) return this;

        // nameof e non la stringa "Trace": un refuso produrrebbe un livello che
        // LogLevelSwitch.Parse non riconosce, e davanti a un nome irriconoscibile
        // quello ricade sul livello normale — cioe' esattamente il contrario di
        // quello che questa migrazione vuole ottenere, e in silenzio.
        return this with
        {
            DiagnosticLogLevel = nameof(LogLevel.Trace),
            DebugModeEnabled = true,
        };
    }

    /// <summary>
    /// Schema 4: durante la conversazione gli annunci non tacciono più.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Cambiare il solo valore predefinito non basterebbe, ed è la stessa ragione
    /// della migrazione precedente: una postazione già in uso ha <c>settings.json</c>
    /// scritto, con dentro <c>true</c>, e continuerebbe a tacere. Ma quel <c>true</c>
    /// non è quasi mai una scelta: è il valore che il prodotto ci ha messo da solo
    /// quando quella era l'impostazione predefinita.
    /// </para>
    /// <para>
    /// La segnalazione che l'ha resa necessaria: «gli annunci cessano da quando
    /// squilla la chiamata a quando termina». Fra la risposta e la chiusura
    /// l'operatore non vedente restava senza nessuna notizia — una seconda chiamata
    /// che entra, un trasferimento che fallisce, la registrazione che si interrompe —
    /// e sono proprio i minuti in cui quelle notizie contano di più.
    /// </para>
    /// <para>
    /// <b>Avviene una volta sola.</b> Chi il silenzio lo vuole davvero lo riattiva da
    /// Impostazioni e se lo tiene: dopo il primo salvataggio la versione di schema è
    /// quella corrente, e questa migrazione non torna a togliergli la scelta a ogni
    /// avvio.
    /// </para>
    /// </remarks>
    private AppSettings MigrateConversationSilence()
    {
        if (SchemaVersion >= 4) return this;

        return this with
        {
            Accessibility = Accessibility with { SilenceDuringConversation = false },
        };
    }

    /// <summary>
    /// Schema 5: gli aggiornamenti automatici puntano al portale di BlindPhone.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La ragione è quella delle due migrazioni precedenti: una postazione già in uso
    /// ha <c>settings.json</c> scritto, e dentro c'è l'indirizzo vuoto che fino alla
    /// 1.0.20 era il valore predefinito. Cambiare la costante non la toccherebbe, e
    /// la postazione continuerebbe a non cercare aggiornamenti proprio da quando ci
    /// sarebbe un posto dove trovarli.
    /// </para>
    /// <para>
    /// <b>Si riempie soltanto l'indirizzo vuoto.</b> Un ente che ha scritto il proprio
    /// server FTPS o la propria cartella lo tiene: quella è una scelta, il vuoto di
    /// prima non poteva esserlo, perché l'alternativa non esisteva.
    /// </para>
    /// <para>
    /// <b>Avviene una volta sola.</b> Dalla correzione successiva alla 1.0.22 conta
    /// meno: un indirizzo vuoto vale comunque come il portale (vedi
    /// <see cref="UpdateSettings.EffectiveServerUrl"/>), e chi aggiorna le postazioni
    /// con la distribuzione software dell'ente spegne il controllo con
    /// <see cref="UpdateSettings.CheckOnStartup"/>, non svuotando il campo.
    /// </para>
    /// </remarks>
    private AppSettings MigrateUpdateServer()
    {
        if (SchemaVersion >= 5) return this;
        if (!string.IsNullOrWhiteSpace(Updates.ServerUrl)) return this;

        return this with
        {
            Updates = Updates with { ServerUrl = UpdateSettings.DefaultServerUrl },
        };
    }

    /// <summary>
    /// Schema 6: le statistiche d'uso ricevono indirizzo e chiave predefiniti, dove
    /// nessuno li aveva scelti.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Cambiare il solo valore predefinito non basterebbe, per la stessa ragione delle
    /// due migrazioni precedenti: una postazione già in uso ha <c>settings.json</c>
    /// scritto, con dentro indirizzo e chiave vuoti, e resterebbe senza server. Quei due
    /// vuoti non sono una scelta: erano i valori predefiniti delle versioni precedenti.
    /// </para>
    /// <para>
    /// <b>Solo se sono vuoti tutti e due.</b> Un indirizzo o una chiave scritti da
    /// qualcuno, anche a metà, sono una scelta di chi amministra la postazione e non si
    /// toccano.
    /// </para>
    /// <para>
    /// <b>Il consenso riparte spento</b>, anche se era acceso. Una casella spuntata su
    /// una postazione senza server non mandava niente, e chi l'ha spuntata non sapeva
    /// verso chi. Fino al 12 dicembre 2026 al primo avvio arrivava la domanda; da allora
    /// le accende l'avvio, con un annuncio che dice come spegnerle: vedi
    /// <see cref="ApplyTelemetryDefault"/>.
    /// </para>
    /// <para>
    /// <b>Avviene una volta sola.</b> Dopo il primo salvataggio la versione di schema è
    /// quella corrente: chi svuota indirizzo e chiave dopo l'aggiornamento — a mano o con
    /// un pacchetto di configurazione — li ritrova vuoti, e la postazione resta muta.
    /// </para>
    /// </remarks>
    private AppSettings MigrateTelemetryDefaults()
    {
        if (SchemaVersion >= 6) return this;

        if (!string.IsNullOrWhiteSpace(Telemetry.ServerUrl) || !string.IsNullOrWhiteSpace(Telemetry.ProjectKey))
        {
            return this;
        }

        return this with
        {
            Telemetry = Telemetry with
            {
                ServerUrl = TelemetrySettings.DefaultServerUrl,
                ProjectKey = TelemetrySettings.DefaultProjectKey,
                Enabled = false,
            },
        };
    }
}
