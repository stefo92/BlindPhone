# BlindPhone — Configurazione delle postazioni

Che cosa c'è da sapere per configurare, aggiornare e diagnosticare una postazione: i file
della postazione, gli aggiornamenti, le statistiche d'uso, il lavoro agile, la segnalazione
cifrata, la preconfigurazione, il blocco delle impostazioni e gli strumenti di diagnostica.
Come si costruisce, si firma e si distribuisce il pacchetto è in
[INSTALLAZIONE.md](INSTALLAZIONE.md).

## Indice

- [File della postazione, archivi cifrati e credenziali](#file-della-postazione-archivi-cifrati-e-credenziali)
- [Aggiornamenti dal server dell'ente](#aggiornamenti-dal-server-dellente)
- [Statistiche d'uso anonime](#statistiche-duso-anonime)
- [Lavoro agile: postazioni dietro NAT](#lavoro-agile-postazioni-dietro-nat)
- [Segnalazione cifrata e certificati](#segnalazione-cifrata-e-certificati)
- [Preconfigurare le postazioni](#preconfigurare-le-postazioni)
- [Bloccare le impostazioni](#bloccare-le-impostazioni)
- [Il pannello Diagnostica](#il-pannello-diagnostica)
- [Lo strumento diagnostico a riga di comando](#lo-strumento-diagnostico-a-riga-di-comando)

## File della postazione, archivi cifrati e credenziali

Alla prima esecuzione viene creata la cartella `%APPDATA%\BlindPhone` con:

| File | Contenuto |
|---|---|
| `settings.json` | Configurazione, **senza segreti**, esportabile e condivisibile |
| `hotkeys.json` | Profili dei tasti rapidi e nome di quello attivo |
| `secrets.dat` | Password SIP, Client Secret dell'API e chiave degli archivi, cifrati con DPAPI ambito utente. Ogni credenziale è legata al server per cui è stata inserita |
| `contacts.db` | Archivio locale della rubrica, **cifrato** |
| `history.db` | Elenco delle ultime chiamate, **cifrato**, con la conservazione scelta dall'operatore |
| `certificati-fidati.json` | Certificati del centralino approvati dall'operatore. **Deliberatamente fuori da `settings.json`**, che è condivisibile |
| `errori/` | Rapporti degli errori gravi, in attesa di essere segnalati |

### Archivi cifrati a riposo

I due archivi locali contengono dati personali: la rubrica di un ente — nomi, ruoli,
collocazioni interne — e i dati di traffico telefonico, cioè chi ha chiamato chi e
quando. Stanno su una postazione che può essere rubata, prestata o dismessa, quindi
sono cifrati con **SQLCipher (AES-256)**, file intero e non singoli campi: senza la
chiave non si legge nemmeno il nome delle tabelle.

La chiave è casuale a 256 bit, generata alla prima esecuzione e custodita in
`secrets.dat`, che è protetto da **DPAPI con ambito utente**: leggerla richiede
l'account Windows dell'operatore su quella macchina. Un disco estratto e montato
altrove non la restituisce, ed è esattamente lo scenario per cui gli archivi vengono
cifrati.

Un archivio creato da una versione precedente **viene convertito al primo avvio**: si
scrive una copia cifrata a fianco, la si riapre con la chiave per verificarla, e solo
allora si sostituisce l'originale, che viene eliminato. Non resta una copia di
sicurezza in chiaro — sarebbe prudente per i dati e insensato per la riservatezza.

Il rovescio va detto: **se `secrets.dat` va perso o il profilo Windows viene
ricreato, la chiave sparisce e gli archivi non sono più leggibili da nessuno.** La
rubrica si reimporta dal centralino o da CSV; il registro delle chiamate no. È il
prezzo della cifratura locale senza un server che custodisca le chiavi, ed è il
compromesso giusto per una postazione di lavoro.

In quel caso BlindPhone **non si rifiuta di partire**: è il telefono di chi non
vede, e una finestra di errore al posto della schermata di lavoro lo lascerebbe senza
modo di rispondere. L'archivio illeggibile viene spostato in
`<nome>.db.non-leggibile-<data>` — spostato, non cancellato: se `secrets.dat` torna
da un backup, quei dati tornano con lui — e si riparte da un archivio vuoto. Il fatto
finisce nel registro e nel riepilogo diagnostico, perché «stamattina la rubrica era
vuota» altrimenti sembrerebbe un guasto inspiegabile.

Se la conversione non riesce l'archivio resta in chiaro e il programma continua a
funzionare — un centralinista senza rubrica non lavora — ma il caso **non passa
inosservato**: finisce nel registro e nella sezione *Archivi locali* del riepilogo
diagnostico, e la conversione viene ritentata al riavvio.

### Ogni credenziale è legata al server per cui è stata inserita

DPAPI risponde a «chi può leggere il segreto sul disco». C'è una seconda domanda, e
fino alla 1.0.16 non era coperta: **a chi il programma lo manda.** La password SIP
stava sotto una chiave che nominava l'account e il Client Secret dell'API sotto una
chiave fissa, quindi bastava cambiare l'indirizzo del centralino — in `settings.json`,
che l'operatore può aprire con un editor di testo, o con un pacchetto di
configurazione distribuito — perché la credenziale partisse verso l'indirizzo nuovo
senza che nessuno venisse avvisato. Nel caso Yeastar il Client Secret viaggia nel corpo
JSON di `get_token`: il nuovo host lo riceve per intero, e da quel momento ha le
credenziali dell'API del centralino vero.

Adesso ogni segreto è conservato insieme all'host per cui è stato inserito, e non viene
restituito a un host diverso. Vale per la password SIP (legata al registrar), per il
Client Secret dell'API (all'host del centralino), per la password del server degli
aggiornamenti e per quella del server della rubrica. Un cambio di host costa un
reinserimento dalle impostazioni, e **l'operatore sente perché**: «il server
configurato è cambiato, la password non viene inviata al server nuovo» invece di un
generico errore di autenticazione, che manderebbe a cercare il guasto nella password.

Il legame si rifà dal pannello delle impostazioni, dove chi salva ha davanti il campo
dell'indirizzo e quello della password: lì è una scelta di una persona, e il
salvataggio dice ad alta voce che la credenziale ora vale per un altro server. Quello
che non può rifarlo è una modifica silenziosa della configurazione.

Le credenziali già presenti su una postazione che si aggiorna vengono legate al primo
avvio all'host configurato in quel momento: **un aggiornamento dalla 1.0.16 non
richiede di reinserire niente** se l'host non cambia.

Per collegarsi a un PBX Yeastar servono: piano **Enterprise o Ultimate**, firmware
37.7.0.16 o superiore, funzione API abilitata con Client ID e Client Secret
generati. La checklist completa di verifica pre-vendita è in
[YEASTAR-INTEGRAZIONE.md §13](YEASTAR-INTEGRAZIONE.md).

## Aggiornamenti dal server dell'ente

BlindPhone può accorgersi da sé che è uscita una versione nuova, mostrarne le novità e
installarla. **Sul server serve una cartella con tre file per versione**, legati fra
loro dal nome:

```
BlindPhone-1.2.0-x64.msi       il pacchetto prodotto dall'installatore
BlindPhone-1.2.0-x64.txt       le novità che introduce, con l'impronta SHA-256
BlindPhone-1.2.0-x64.msi.sig   la firma del pacchetto, circa settanta byte
```

L'abbinamento è il nome e nient'altro: nessun indice da tenere aggiornato, e pubblicare
una versione è copiare tre file in una cartella. Li produce tutti e tre
`tools\crea-installatore.ps1`. La versione si legge dal nome del pacchetto, quindi il
nome va lasciato quello che l'installatore produce.

Il file di testo si scrive a mano, una novità per riga:

```
# Le righe che cominciano con cancelletto sono commenti e non compaiono a schermo.
- Suoneria che squilla fino alla risposta
- Barra dei comandi per chi usa il mouse
- Trasferimento cieco e assistito su due pulsanti distinti
SHA256: 9F86D081884C7D659A2FEAA0C55AD015A3BF4F1B2B0B822CD15D6C15B0F00A08
```

La riga `SHA256:` la scrive lo script di costruzione e **serve**: senza, il pacchetto
non viene installato. Verifica l'integrità del trasferimento — il file arrivato a metà
o sovrascritto durante il caricamento — e nient'altro: chi può sostituire il pacchetto
sul server può sostituire anche questa riga, quindi non dimostra la provenienza.

**La provenienza la dimostra il file `.sig`**, che è la firma ECDSA P-256 del pacchetto
calcolata sulla macchina di build. La chiave pubblica è incorporata nel binario, la
privata non entra nel repository: per far accettare un pacchetto contraffatto non basta
più controllare il server degli aggiornamenti. Un pacchetto senza `.sig`, o firmato con
un'altra chiave, viene rifiutato e l'operatore sente perché. Come si generano le chiavi
e come si firma: [docs/INSTALLAZIONE.md](INSTALLAZIONE.md) §10.

**Dove si scrive l'indirizzo del server:** la costante `UpdateSettings.DefaultServerUrl`
in [AppSettings.cs](../src/BlindPhone.Infrastructure/AppSettings.cs), che vale per tutte le
postazioni installate da quel momento. Dalla 1.0.21 è la cartella dei download del
portale, **`https://blindphone.curti.cloud/download/`**: un rilascio pubblicato lì lo
trovano sia le persone sia le postazioni. Su una postazione già installata si corregge in
`settings.json` sotto `Updates.ServerUrl`, che ha la precedenza. **Un indirizzo vuoto vale
come il portale**, e non spegne gli aggiornamenti: per non cercarli si mette
`Updates.CheckOnStartup` a `false`, la casella «Proponi gli aggiornamenti automatici
all'avvio» della scheda Diagnostica. Deve essere l'indirizzo di una **cartella** e finire
con la barra.

**All'avvio l'aggiornamento si propone con una finestra, appena la postazione è libera**
(nessuna chiamata, nessun'altra finestra modale aperta). I pulsanti sono tre:

- **Scarica e installa ora** (Alt O): scarica, verifica e avvia l'installazione, che
  chiude BlindPhone.
- **Scarica e installa successivamente** (Alt S, ed è il pulsante di Invio): scarica in
  sottofondo mentre si lavora. Al prossimo avvio la finestra chiede soltanto se
  installare il pacchetto già scaricato: «Sì, installa adesso» oppure «No, più tardi»,
  che lo richiede all'avvio dopo.
- **Annulla** (Esc): non scarica niente; l'aggiornamento torna al prossimo avvio.

I pacchetti scaricati stanno in `%LOCALAPPDATA%\BlindPhone\aggiornamenti`, con la firma
e le novità accanto, e non più fra i file temporanei di Windows, che il Sensore memoria
svuota da solo. La firma si riverifica sul file tenuto aperto un istante prima
dell'installazione. Se fra lo scaricamento e il riavvio sul server esce una versione più
recente, si propone quella e il pacchetto vecchio si elimina; i pacchetti di versioni già
installate si eliminano all'avvio.

**Su `https://` la cartella risponde a una domanda.** Un elenco dei file su HTTP non
esiste, e la cartella lo sostituisce con un rimando: `download/?per=x64` (o
`?per=arm64`) risponde `302` verso `BlindPhone-<versione>-x64.msi`, il pacchetto più
recente per quel processore. È lo stesso link che il portale offre a chi scarica. Firma e
novità si cercano accanto, con lo stesso nome; del rimando si tiene solo il nome del
file, quindi lo scaricamento resta comunque nella cartella configurata. Su `ftps://` si
legge invece l'elenco della cartella, come prima. In entrambi i casi si sceglie il
pacchetto **del processore installato**: x64 e arm64 possono stare nella stessa cartella.

**Serve `https://` o `ftps://`; `http://` e `ftp://` vengono rifiutati.** Su un canale in
chiaro la password e il pacchetto attraversano la rete leggibili: chi si trova sul
percorso vede la prima e può sostituire il secondo con un altro programma. Fino alla
1.0.16 BlindPhone accettava `ftp://` segnalandolo nel registro; ora non controlla
nemmeno, e lo dice. Un avviso che lo legge chi non può farci niente non è una difesa.

La password del server non sta in `settings.json`: vive nel deposito protetto insieme a
quelle SIP, **legata all'indirizzo per cui è stata inserita**. Cambiare
`Updates.ServerUrl` non la fa partire verso il nuovo indirizzo.

**Come si comporta.** All'avvio legge l'elenco della cartella — poche centinaia di byte
— e se trova una versione più recente lo annuncia e fa comparire un pulsante nella barra
dei comandi. **Non scarica niente finché l'operatore non lo chiede**, e non installa
niente da sé: l'installazione è la stessa procedura della prima volta, con la richiesta
di consenso di Windows. Se il server non risponde la cosa finisce nel registro e basta.

## Statistiche d'uso anonime

BlindPhone può dire a chi lo sviluppa quante postazioni lo usano e quali funzioni
servono: versione, Windows, screen reader, funzioni accese, quali comandi si usano e se
da tastiera o dal pulsante. Le manda a [PostHog](https://posthog.com): di partenza
attraverso il server dell'autore, `https://telemetry.curti.cloud/`, che le passa a
PostHog Cloud nella regione UE senza l'IP della postazione; oppure a un progetto PostHog
o a un'istanza scelti dall'ente. **Non parte niente finché non ci sono tre cose
insieme**: un indirizzo `https://`, una chiave di progetto `phc_` e il consenso, che è
spento di partenza. Indirizzo e chiave arrivano con il programma; il consenso no.

**Al primo avvio BlindPhone chiede all'operatore, una volta sola, se mandarle.** La
finestra legge che cosa parte e verso chi; nessuna delle due risposte è scelta in
anticipo, Alt S dice sì, Alt N e Esc dicono no. La domanda non compare se l'ente ha
bloccato la scheda Diagnostica con il pacchetto di configurazione: in quel caso decide
l'ente.

**L'elenco di che cosa può partire è chiuso** e sta in un file solo,
[TelemetryCatalog.cs](../src/BlindPhone.Core/Services/TelemetryCatalog.cs): ogni valore è
un sì o un no, una voce di un elenco o un numero di versione, e non esiste una forma in
cui possano entrare un numero di telefono, un nome, un interno o il testo di un errore.
Le prove lo verificano sui byte che arrivano a un server HTTPS finto. **Niente conteggi
e niente orari**: le statistiche dicono che cosa si usa del prodotto, non quanto lavora
chi lo usa.

Dopo la domanda, il consenso è la casella «Invia statistiche d'uso anonime» in
*Impostazioni → Diagnostica*, e viaggia con il pacchetto di configurazione insieme a
indirizzo e chiave. La guida in linea ha un argomento che legge all'operatore, dallo
stesso catalogo, che cosa parte, e che per il server dell'autore fa da informativa. Come
preparare PostHog, sul cloud UE o in proprio:
[docs/INSTALLAZIONE.md](INSTALLAZIONE.md) §11. Che cosa deve fare l'ente, per
lasciare la scelta agli operatori, per toglierla o per accenderle, compreso il DPA di
PostHog con il cloud: [CONFORMITA-PA-ITALIANA.md](CONFORMITA-PA-ITALIANA.md) §7.

## Lavoro agile: postazioni dietro NAT

*Impostazioni → Account SIP → Lavoro agile*

Da casa la postazione sta dietro il router e ha un indirizzo privato. Il sintomo tipico
è **l'audio a senso unico**: l'interlocutore sente l'operatore, l'operatore sente
silenzio, perché il centralino manda la voce all'indirizzo privato scritto nell'SDP. Il
secondo sintomo arriva qualche minuto dopo l'ultima chiamata: la postazione risulta
registrata e non squilla, perché il router ha chiuso il passaggio da cui il centralino
dovrebbe mandare l'INVITE.

| Che cosa | Come | Acceso di partenza |
|---|---|---|
| `rport` nelle richieste (RFC 3581) | Lo aggiunge la libreria SIP a ogni `Via`: il centralino risponde dove vede arrivare la richiesta | Sì, da sempre |
| RTP simmetrico | La voce parte e arriva sullo stesso socket: il centralino che «aggancia» la sorgente risponde lì | Sì, da sempre |
| Segnale di mantenimento | Doppio a capo verso il server della registrazione, ogni 25 secondi, su UDP, TCP e TLS | **Sì**: sono quattro byte verso il proprio centralino |
| Server STUN | Interrogato dal socket audio di ogni chiamata verso un centralino fuori dalla rete interna | **No**: nessun server predefinito |
| Indirizzo pubblico nell'SDP | Righe `c=` e `m=`, solo se il NAT c'è davvero e il server STUN vede la stessa uscita del centralino | Segue il server STUN |
| VPN parziale | La prima offerta usa l'indirizzo della scheda che porta al centralino, non quello verso Internet | Sì |
| Avviso di audio a senso unico | Dopo sei secondi di conversazione con cento pacchetti partiti e nessuno arrivato, una volta per chiamata | Sì |
| ICE (RFC 8445) | Candidati di tutte le schede, tunnel compresi, verificati con il centralino; la voce va sulla coppia che risponde | **No**: si accende per account |

**Nessun server STUN predefinito**, ed è una scelta: interrogarlo a ogni chiamata dice
al gestore del server l'indirizzo della postazione e l'ora della telefonata. Su un
prodotto per la PA mandare quel traffico a Google o a chiunque altro va deciso
dall'ente, non trovato già scritto.

L'indirizzo pubblico **non si annuncia sempre**, e la regola è nel core
(`MediaAddressPolicy`) perché si possa collaudare senza rete: resta quello della
postazione con il centralino in rete interna o in VPN, con un server STUN che non
risponde o che sta in rete privata, quando il centralino e il server STUN si
raggiungono da collegamenti diversi, e quando il server vede la postazione con il suo
stesso indirizzo. La ragione della scelta si legge nella scheda Diagnostica.

**ICE è spento di partenza**, e si accende per account con *Usa ICE per verificare la
strada dell'audio con il centralino*. Serve quando il centralino si raggiunge in VPN e
l'indirizzo scritto nella descrizione di sessione — dalla postazione o dal centralino —
non è quello da cui la voce passa davvero: invece di indovinarlo, le due parti provano
tutte le coppie di indirizzi e usano quella che risponde. Alle chiamate uscenti la
postazione offre ICE; alle entranti risponde con ICE solo se il centralino lo propone,
e con un centralino che non lo conosce la chiamata procede come senza. La scheda
Diagnostica dice, durante la chiamata, a che punto sono le verifiche e dove va la voce.

Porte da aprire, che cosa fa e non fa ICE, quando serve TURN e che cosa fare sul
centralino: vedi [docs/INSTALLAZIONE.md](INSTALLAZIONE.md), §7-bis.

## Segnalazione cifrata e certificati

*Impostazioni → Account SIP → Trasporto → TLS*

Con TLS la segnalazione SIP viaggia cifrata: credenziali, numeri chiamati e chiamanti
non sono più leggibili da chi sta sulla rete. Il canale è **client puro** — BlindPhone
apre connessioni verso il centralino e non ne accetta di entranti — quindi non serve
un certificato proprio.

> **Correzione di un difetto grave.** Fino a questa versione il ramo TLS registrava un
> avviso e apriva un canale **TCP in chiaro**: chi configurava «TLS» otteneva una
> segnalazione non cifrata, e l'unico modo di accorgersene era leggere il registro o
> mettere uno sniffer sulla rete. Adesso il canale è reale, e se non si apre la
> registrazione fallisce con un messaggio esplicito invece di ripiegare — ripiegare
> significherebbe trasmettere in chiaro le credenziali di chi ha chiesto il contrario.

Aprire il canale non basta: lo stack sceglie il trasporto in base a quello **dichiarato
nell'indirizzo**, e un indirizzo senza parametro vale UDP. Gli indirizzi del registrar e
delle destinazioni portano ora `transport=tls`, altrimenti il canale cifrato resterebbe
aperto e mai usato.

### Quando il certificato non è verificabile

Nella PA italiana il centralino espone quasi sempre un certificato autofirmato o emesso
da un'autorità interna all'ente. Le due risposte estreme sono entrambe sbagliate:
rifiutare senza appello rende TLS inutilizzabile, accettare qualunque cosa toglie a TLS
la parte che lo rende utile — senza verificare chi c'è dall'altra parte, la cifratura
protegge la conversazione con chiunque si sia messo in mezzo.

BlindPhone mostra il certificato e chiede. Tre scelte, nell'ordine in cui compaiono:

| Scelta | Quando |
|---|---|
| **Non fidarti** *(predefinita)* | Non ti aspettavi il messaggio. Il collegamento non viene stabilito |
| **Fidati solo adesso** | Stai provando una configurazione. La domanda torna al prossimo avvio |
| **Fidati sempre** | Hai confrontato l'impronta con chi amministra il centralino |

La descrizione dice **prima cosa non torna** e poi di chi si tratta, perché è
l'informazione che decide. L'impronta si legge **a gruppi di quattro caratteri**: è
l'unica verifica che un operatore può fare davvero — farsela dettare e confrontarla — e
quaranta caratteri esadecimali di fila non si confrontano con niente.

Ogni decisione vale per **quel certificato su quel server**: non esiste «fidati di
questo centralino qualunque cosa presenti», che sarebbe disattivare la verifica con un
nome più rassicurante. La stessa politica vale per SIP, per l'API REST e per il
WebSocket degli eventi — sono la stessa macchina, e chiedere tre volte insegnerebbe solo
a rispondere di sì senza ascoltare.

Le approvazioni vivono in `certificati-fidati.json`, **separato da `settings.json`**:
quel file è esportabile e condivisibile, e una decisione di fiducia che viaggiasse con
la configurazione verrebbe applicata su macchine il cui operatore non l'ha mai presa.

## Preconfigurare le postazioni

*Impostazioni → Configurazione*

Configurare una postazione a mano significa percorrere otto schede e una cinquantina
di campi. Su venti postazioni è una giornata, e almeno una avrà un parametro diverso
dalle altre — di solito quello che poi produce la segnalazione che nessuno riesce a
riprodurre altrove.

L'esportazione produce un file `.bpcfg` con le sezioni scelte, i profili dei tasti
rapidi e il criterio di blocco. Messo in `%ProgramData%\BlindPhone`, viene applicato
al primo avvio: si installa il programma, si lascia il file, la postazione è
configurata.

**Le sezioni si scelgono, ed è la parte che lo rende usabile davvero.** Lasciando
fuori *account SIP* si ottiene una configurazione applicabile anche a postazioni già
in servizio, che mantengono il proprio interno: l'ufficio IT distribuisce audio,
accessibilità e tasti rapidi senza cancellare l'interno di venti operatori.

Il **numero di revisione** permette di aggiornare una configurazione già distribuita:
un pacchetto viene applicato solo se ha revisione più alta di quella già applicata.
Senza, l'unica alternativa sarebbe riapplicarlo a ogni avvio, cancellando le
regolazioni fatte dall'operatore nelle sezioni deliberatamente lasciate libere.

**Nessuna password viaggia nel pacchetto.** I segreti vivono sotto DPAPI, legati
all'utente e alla macchina: metterli in un file li renderebbe leggibili altrove, che
è esattamente ciò da cui DPAPI protegge. Restano l'unico passaggio manuale su ogni
postazione.

Il dettaglio operativo — installazione senza interazione, criteri di gruppo — è in
[docs/INSTALLAZIONE.md §8](INSTALLAZIONE.md).

## Bloccare le impostazioni

Due livelli, e la differenza va conosciuta prima di sceglierne uno.

| Livello | Dove vive | Che cosa garantisce |
|---|---|---|
| **Dell'utente** | `settings.json` | Protegge dalla modifica **accidentale**: chi sa dov'è il file può cancellare tre righe |
| **Di postazione** | `HKLM\SOFTWARE\Policies\BlindPhone` | Un utente senza privilegi amministrativi non lo tocca. È l'unico vincolo vero |

Il secondo vince sempre sul primo, **anche quando è meno restrittivo**: un criterio di
postazione che dichiara il pannello aperto è una decisione di chi amministra la rete,
e un file nella cartella dell'utente non deve poterla contraddire in nessuna
direzione.

> Fingere che il primo livello sia una barriera di sicurezza sarebbe peggio che non
> averlo: chi amministra prenderebbe una decisione basandosi su una garanzia che non
> esiste.

| Modalità | Comportamento |
|---|---|
| **Aperto** | L'operatore modifica quello che vuole |
| **Consultabile** | Le schede si leggono, il salvataggio è rifiutato |
| **Chiuso** | Il pannello non si apre senza la password dell'amministratore |

**«Consultabile» è quella che serve quasi sempre.** Un pannello che non si apre
affatto toglie all'operatore anche la possibilità di *leggere* come è configurata la
sua postazione — e quando chiama l'assistenza, la prima domanda che gli viene fatta è
esattamente quella. Le schede bloccate restano raggiungibili e la loro etichetta lo
dice: «Account SIP (bloccata)».

Le sezioni si bloccano separatamente, perché il caso frequente non è «blocca tutto»
ma «account SIP e centralino li decide l'ufficio IT, il resto lo regola l'operatore».
Voce, dispositivi audio e tasti rapidi sono la parte più personale del prodotto.

Il **messaggio dell'amministratore** va compilato: è l'unica parte del blocco che
l'operatore sente pronunciare. «Impostazione bloccata» lo lascia senza sapere a chi
rivolgersi, «Configurazione gestita dall'ufficio IT, interno 4000» gli dice cosa fare.

Lo sblocco con password vale per la **sessione corrente** e non viene scritto: chi
sblocca per correggere un parametro non lascia la postazione sbloccata per sempre.
La password è conservata come sola impronta — PBKDF2 con SHA-256, duecentomila
iterazioni, sale casuale — e senza una password configurata il pannello chiuso non si
apre affatto, perché altrimenti basterebbe premere Invio su un campo vuoto.

## Il pannello Diagnostica

*Impostazioni → Diagnostica*, oppure **`Ctrl+Alt+D`** che ci porta direttamente.

> **In questa versione di prova il registro parte su «tutto».** Modalità debug attiva
> e dettaglio al massimo, messaggi SIP scambiati con il centralino compresi. È il
> rovesciamento della scelta precedente, e la ragione è il contesto: una beta viene
> installata per trovare difetti, e un difetto che si presenta una volta ogni tre
> giorni — su una postazione dove nessuno guarda lo schermo — si indaga soltanto se il
> registro c'era già quando è successo. Accenderlo dopo la segnalazione significa
> chiedere di riprodurre un guasto che non si riproduce a comando.
>
> **Il prezzo va conosciuto:** il file cresce di decine di megabyte per turno e riporta
> i numeri chiamati e chiamanti per intero — dati personali. Dove la policy dell'ente
> lo richiede, il dettaglio si abbassa dal pannello e **la scelta viene conservata**:
> la migrazione che porta a «tutto» avviene una volta sola, non a ogni avvio. Alla
> fine della beta il predefinito torna a *Normale*.

Il pannello ricorda a ogni apertura che la modalità debug è accesa, e dice che in
questa versione è così di proposito: senza quella precisazione, chi trova il dettaglio
al massimo lo scambia per una dimenticanza e lo abbassa, togliendo alla beta l'unica
cosa che le serve.

| Funzione | A cosa serve |
|---|---|
| Modalità debug | Alza il dettaglio e aggiunge i contatori del percorso audio. **Attiva in beta** |
| Dettaglio del registro | Cinque livelli, da «solo errori» a «tutto». **Vale da subito, senza riavviare** |
| Giorni di conservazione | Da allineare alla policy di conservazione dell'ente |
| Riepilogo diagnostico | Versione, configurazione, telefono, audio, contatori. Senza credenziali |
| Copia negli appunti / Salva su file | Il riepilogo pronto da incollare in una segnalazione |
| Apri la cartella dei registri | Esplora risorse sulla cartella dei log |
| Pacchetto per l'assistenza | Uno `.zip` con riepilogo e ultimi 7 registri, previa conferma |
| Segnala un problema adesso | La segnalazione completa, con descrizione e invio (`Ctrl+Alt+I`) |
| Recapiti dell'assistenza | Indirizzo di posta e indirizzo HTTPS di caricamento |
| Errori registrati | Quanti ce ne sono in attesa, e il comando per eliminarli senza inviarli |
| Certificati approvati | Quali sono e il comando per dimenticarli, quando il certificato del centralino cambia |

Il livello del registro si applica **mentre lo si cambia**, perché il momento in cui
serve alzarlo è quello in cui il guasto si sta manifestando — con qualcuno in linea, e
un riavvio farebbe cadere la chiamata. Chiudendo con *Annulla* il livello torna
com'era.

Con una chiamata in corso il riepilogo riporta i contatori del percorso audio:
pacchetti inviati e ricevuti, scartati, svuotamenti del buffer, millisecondi di
silenzio inserito e la quota di silenzio sul flusso riprodotto. Sono i numeri con cui
in questo progetto si sono diagnosticati i guasti audio: se il silenzio inserito è una
frazione consistente della durata, la voce che manca non è mai arrivata al
dispositivo, e il problema sta prima dell'orecchio dell'operatore.

## Lo strumento diagnostico a riga di comando

Quando una chiamata non funziona, la domanda è sempre la stessa: è il softphone o è
il centralino? Lo strumento risponde misurando il flusso RTP nelle due direzioni.

```bash
dotnet run --project tools/BlindPhone.Diagnostics -- audio
```

```bash
dotnet run --project tools/BlindPhone.Diagnostics -- sip
```

```bash
dotnet run --project tools/BlindPhone.Diagnostics -- pbx
```

```bash
dotnet run --project tools/BlindPhone.Diagnostics -- nat
```

```bash
dotnet run --project tools/BlindPhone.Diagnostics -- chiamata 200
```

Il comando `nat` si registra e dice se fra la postazione e il centralino c'è un NAT,
leggendo l'indirizzo che il centralino dichiara di vedere; se l'account ha un server
STUN lo interroga e dice che cosa la postazione annuncerebbe in una chiamata. È il
primo da eseguire su una postazione in lavoro agile con l'audio a senso unico.

Il comando `chiamata` compone il numero, osserva per 40 secondi e conta i pacchetti
inviati e ricevuti. I quattro esiti possibili puntano a cause diverse:

| Inviati | Ricevuti | Dove guardare |
|---|---|---|
| > 0 | > 0 | Il percorso RTP funziona. Se non si sente, è instradamento sul dispositivo sbagliato |
| > 0 | 0 | Il softphone trasmette: NAT, firewall sulle porte RTP, o configurazione del trunk sul PBX. Da casa, esegui `nat` |
| 0 | > 0 | Cattura locale: microfono occupato da un altro programma o permesso negato nelle impostazioni privacy di Windows |
| 0 | 0 | Nessun flusso. La chiamata cadrà per timeout di inattività |

Le credenziali non si digitano mai sulla riga di comando: lo strumento legge il
deposito protetto con DPAPI creato dall'applicazione, accessibile solo allo stesso
utente Windows sulla stessa macchina.
