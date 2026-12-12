# BlindPhone

Posto operatore di centralino telefonico progettato per essere usato senza vista.

Non è un softphone a cui è stata aggiunta l'accessibilità: l'interazione primaria è
la tastiera e l'interfaccia primaria è l'audio. PBX di riferimento **Yeastar
P-Series**, mercato di riferimento la **Pubblica Amministrazione italiana**.

## Documenti di progetto

L'elenco completo, con lo scopo e il pubblico di ogni documento, è in
[docs/README.md](docs/README.md).

| Documento | Contenuto |
|---|---|
| [ANALISI-BLINDPHONE.md](docs/ANALISI-BLINDPHONE.md) | Analisi tecnico-funzionale completa |
| [YEASTAR-INTEGRAZIONE.md](docs/YEASTAR-INTEGRAZIONE.md) | Connettore Yeastar: API, eventi, checklist pre-vendita |
| [CISCO-INTEGRAZIONE.md](docs/CISCO-INTEGRAZIONE.md) | Connettore Cisco: CUCM, UDS, AXL, Finesse, scheda dati cliente |
| [3CX-INTEGRAZIONE.md](docs/3CX-INTEGRAZIONE.md) | Connettore 3CX V20: Call Control API e XAPI |
| [ZOOM-INTEGRAZIONE.md](docs/ZOOM-INTEGRAZIONE.md) | Ingresso in riunione Zoom via Cloud Room Connector (funzione secondaria) |
| [PIATTAFORME-PA.md](docs/PIATTAFORME-PA.md) | Quali centralini sono diffusi nella PA italiana e quali connettori li coprono |
| [CONFORMITA-PA-ITALIANA.md](docs/CONFORMITA-PA-ITALIANA.md) | Normativa, requisiti cogenti, percorso di acquisto |
| [SCHEDA-TASTI-RAPIDI.md](docs/SCHEDA-TASTI-RAPIDI.md) | Scheda tasti per screen reader e stampa braille |
| [docs/ARCHITETTURA.md](docs/ARCHITETTURA.md) | Mappa dei progetti e punti di estensione |
| [docs/CONTRIBUIRE-ACCESSIBILITA.md](docs/CONTRIBUIRE-ACCESSIBILITA.md) | Regole vincolanti per chi tocca il codice |
| [docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md) | Pacchetto `.msi`: costruzione, distribuzione, aggiornamento |

## Requisiti di sviluppo

- Windows 10 22H2 o Windows 11
- .NET SDK 10.0 (la soluzione targetta `net10.0` e `net10.0-windows`)
  - **banda unica**: la via di ritorno alla .NET 9 è stata rimossa a settembre 2026,
    perché SIPSorcery dalla 10.0.16 pretende la 10. Il target resta governato da
    `BandaDotNet` in `Directory.Build.props`, che serve al prossimo salto di banda

## Compilare ed eseguire

```bash
dotnet build BlindPhone.sln
```

```bash
dotnet test tests/BlindPhone.Core.Tests/BlindPhone.Core.Tests.csproj
```

```bash
dotnet run --project src/BlindPhone.App/BlindPhone.App.csproj
```

Senza account SIP configurato l'applicazione si avvia in **modalità simulata**: le
scorciatoie e le sequenze di trasferimento funzionano tutte, nessuna telefonata
parte. È la modalità con cui addestrare un operatore appena assunto senza occupare
una linea di servizio.

## Pacchetto di installazione

```powershell
powershell -ExecutionPolicy Bypass -File tools\crea-installatore.ps1
```

Produce `dist\BlindPhone-<versione>-x64.msi`: circa 62 MB, senza prerequisiti
perché include il motore di esecuzione .NET. Installa in `C:\Program Files\BlindPhone`
per tutti gli utenti, crea i collegamenti nel menu Start e sul desktop, e si
aggiorna installando la versione nuova sopra la vecchia.

Con `-Architettura arm64` produce il pacchetto per Windows on ARM, che è un
pacchetto distinto e non intercambiabile con quello x64. I dettagli, comprese le
due cartelle di aggiornamento che servono per distribuirli entrambi, stanno in
[docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md).

La cartella dei dati dell'operatore (`%APPDATA%\BlindPhone`: configurazione,
rubrica, registri) non viene toccata né dall'aggiornamento né dalla
disinstallazione.

Serve WiX 5 una volta sola, e la distribuzione su più postazioni si fa senza
interazione: entrambe le cose sono in
[docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md).

## Struttura della soluzione

```
src/
  BlindPhone.Core            dominio, macchine a stati, pipeline di annuncio (net10.0)
  BlindPhone.Accessibility   bridge NVDA e JAWS, voce interna
  BlindPhone.Telephony       ITelephonyEngine su SIPSorcery, motore simulato
  BlindPhone.Audio           WASAPI a quattro vie, earcon a sintesi
  BlindPhone.Pbx.Yeastar     IQueueProvider e rubrica su Open API Yeastar
  BlindPhone.Contacts        archivio SQLite, importazione CSV
  BlindPhone.Infrastructure  impostazioni, segreti DPAPI, scorciatoie globali
  BlindPhone.App             shell WPF
tests/
  BlindPhone.Core.Tests      623 test sul core, incluso il gate di copertura annunci
  BlindPhone.Windows.Tests   110 test su impostazioni, archivi cifrati e instradamento voce
```

## Configurazione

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
[YEASTAR-INTEGRAZIONE.md §13](docs/YEASTAR-INTEGRAZIONE.md).

## Audio a quattro vie

*Impostazioni → Audio*

Quattro vie indipendenti, ciascuna con dispositivo e volume propri:

| Via | Cosa ci esce | Tipicamente |
|---|---|---|
| **Microfono** | La voce dell'operatore | Cuffia |
| **Conversazione** | La voce dell'interlocutore, e i riscontri di ciò che l'operatore ha appena fatto (risposta, attesa, trasferimento) | Cuffia |
| **Suoneria** | **Il segnale di chiamata in arrivo**, gli eventi di coda, gli allarmi di sistema | Altoparlanti |
| **Annunci** | La voce interna di BlindPhone | Altoparlanti, o cuffia se non si usa uno screen reader |

È la configurazione che fa più differenza nell'uso quotidiano: separare suoneria e
conversazione evita che uno squillo arrivi nell'orecchio impegnato mentre si parla.
Per lo stesso motivo il segnale di chiamata in arrivo esce dalla **suoneria** e non
dalla conversazione: su un posto operatore la chiamata successiva arriva mentre la
precedente è ancora in corso.

Dispositivi e volumi si applicano **all'avvio e a ogni salvataggio**, senza riavviare.
Fa eccezione il percorso audio di una chiamata già in corso, che prende i dispositivi
all'apertura e non si sposta a metà conversazione.

## Modalità semplificata: quattro tasti del tastierino

*Impostazioni → Accessibilità → Modalità di interazione*

Per chi sta al centralino senza il tempo di imparare quattordici scorciatoie, quattro
tasti del tastierino numerico governano l'intera chiamata:

| Tasto | Cosa fa |
|---|---|
| **`+`** | Risponde alla chiamata che squilla. Poi alterna: in linea mette in pausa, in pausa riprende |
| **`/`** | Riaggancia. Durante un trasferimento chiude la linea con l'interno e riporta al chiamante |
| **`Invio`** | Chiama l'interno composto. Fuori da una chiamata compone il numero scritto nel campo, come sempre |
| **`-`** | Svincola: passa il chiamante all'interno |

**Il trasferimento è uno solo, e sono tre gesti:**

1. `+` risponde e si parla con chi ha chiamato.
2. Si compone l'interno e si preme `Invio`. Il chiamante va in attesa e l'operatore
   **sente** cosa fa l'interno: se squilla, se è occupato, se non risponde nessuno.
3. `-` passa il chiamante all'interno — che il collega abbia risposto o stia ancora
   squillando.

**Se l'interno è occupato non si preme `-`, si preme `/`:** chiude la linea con il
collega e riporta il chiamante, che è ancora lì ad aspettare e a cui si può dire com'è
andata.

È il motivo per cui il trasferimento passa sempre da `Invio` prima che da `-`. Mandare
il chiamante direttamente all'interno costerebbe un tasto in meno, ma **su un interno
occupato non ci sarebbe modo di accorgersene**: il chiamante finirebbe su un telefono
che non può rispondergli, e chi non vede non ha nessun altro canale per scoprirlo — non
c'è una spia che si accende, e il silenzio dopo un trasferimento riuscito è identico a
quello dopo un chiamante perso.

Premendo `Invio` quando l'interno è già in linea, BlindPhone lo dice e ricorda che il
tasto per passargli la chiamata è `-`.

Mentre una chiamata squilla il campo di composizione non accetta testo, così il `+` con
cui si risponde non può finirci dentro; torna a scrivere appena si è risposto, che è
quando serve. `+`, `/` e `-` non arrivano mai al campo, in nessuno stato, nemmeno quando
in quel momento non hanno significato: in quel caso suona il segnale di comando
rifiutato.

**Il resto continua a funzionare**: la modalità semplificata aggiunge una via breve, non
ne toglie nessuna. Scorciatoie, barra dei pulsanti e annunci restano dov'erano. **La
riassegnazione dei tasti però si blocca**, ed è deliberato: la via breve ha senso se è
identica su tutte le postazioni, e un `+` che su una macchina risponde e su un'altra fa
altro è peggio di nessuna via breve, perché chi copre il turno di un collega si porta
dietro l'abitudine sbagliata.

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
e come si firma: [docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md) §10.

**Dove si scrive l'indirizzo del server:** la costante `UpdateSettings.DefaultServerUrl`
in [AppSettings.cs](src/BlindPhone.Infrastructure/AppSettings.cs), che vale per tutte le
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
[TelemetryCatalog.cs](src/BlindPhone.Core/Services/TelemetryCatalog.cs): ogni valore è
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
[docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md) §11. Che cosa deve fare l'ente, per
lasciare la scelta agli operatori, per toglierla o per accenderle, compreso il DPA di
PostHog con il cloud: [CONFORMITA-PA-ITALIANA.md](docs/CONFORMITA-PA-ITALIANA.md) §7.

## La finestra principale

Dall'alto in basso, nell'ordine in cui la percorre il tabulatore: la **scheda della
postazione** — registrazione, segreteria, riepilogo, la pausa con l'orologio del turno
e i comandi della postazione —, la **scheda della chiamata**, la **coda** e i
**colleghi** quando ci sono, il **campo di composizione** e in fondo l'**ultimo
annuncio**.

**Una o due colonne, secondo la larghezza.** Da 1000 pixel di contenuto in su la
chiamata sta a sinistra (tre quinti) e coda e colleghi a destra (due quinti); sotto, la
colonna di destra scende sotto la chiamata. A mille pixel la colonna laterale ne ha
394, quanto basta perché un collega — stato, nominativo, interno — stia su una riga, e
la chiamata 590, quanto basta ai comandi di una conversazione su due righe: sotto,
peggiorerebbero entrambe. La finestra nasce a 1280 per 800, ridotta all'area dello
schermo, e scende fino a 600 di larghezza, cioè uno schermo da 1920 con la scala al
300 per cento. **Il passaggio cambia solo riga e colonna di due elementi**: nessuno
cambia contenitore, quindi l'ordine di tabulazione e quello in cui lo screen reader
legge sono gli stessi in tutte e due le disposizioni. Se coda e colleghi non sono
configurati, la chiamata prende tutta la larghezza.

**Gli elenchi si accorciano e scorrono, la finestra cresce solo se deve.** Coda e
colleghi cedono spazio fino a un pavimento — il titolo e una voce — e scorrono al loro
interno; prima chiedevano 180 pixel ciascuno e la finestra si allungava per darglieli.
La finestra si allunga ancora, fino al bordo dello schermo e non oltre, solo quando
nemmeno così il contenuto ci sta: la scheda della chiamata non può scorrere, e con la
finestra stretta sta sopra le due liste.

**Le voci di coda e colleghi vanno a capo.** Non ci sono più colonne a larghezza fissa
né lo scorrimento orizzontale che producevano: in coda la posizione in un tondino, il
chiamante in grassetto con sotto coda, numero e segnalazioni, l'attesa a destra; fra i
colleghi prima lo stato — una parola e un segno di forma diversa per ogni stato, mai il
solo colore — poi nominativo, interno e da che ora. Lo screen reader le legge
esattamente come prima.

### La fascia di stato

In cima alla scheda della chiamata c'è una fascia che dice in una parola com'è la
linea, con un pittogramma e un cronometro:

| Stato | Colore | Cronometro |
|---|---|---|
| **LIBERO** | quello delle intestazioni del tema | nessuno |
| **SQUILLA** | blu `#0A47A9`, 8,4 a 1 | da quanto squilla |
| **IN LINEA** | verde `#0B5A2A`, 8,4 a 1 | da quanto si parla |
| **IN ATTESA** | ambra scuro `#7A4A00`, 7,5 a 1 | l'attesa più lunga |
| **FUORI SERVIZIO** | rosso `#B00020`, 7,3 a 1 | da quanto dura la pausa |

Uno stato alla volta, in quest'ordine di precedenza: squilla, in linea, in attesa,
fuori servizio, libero. Una chiamata uscente che squilla ancora dall'altra parte conta
come *in linea*, con la didascalia che dice che non ha ancora risposto e il cronometro
fermo finché non risponde. Nel tema di sistema, cioè in contrasto elevato, i quattro
stati di avviso invertono i colori di testo e finestra scelti in Windows, e a
distinguerli resta la parola.

**Sostituisce i tre avvisi a tutta larghezza** — fuori servizio, chiamata entrante,
conversazione in corso — che comparivano in cima alla finestra e la spingevano giù a
ogni chiamata. La fascia c'è sempre e ha sempre la stessa altezza, quindi niente di
quello che sta sotto si sposta. Lampeggia solo quando squilla e quando la postazione è
fuori servizio, a meno di un lampo al secondo; la conversazione non lampeggia più. Non
è una regione dinamica: lo screen reader riceve già l'annuncio di ogni cambiamento.

**Sotto la fascia, in grande, chi hai in linea**: è la casella di sola lettura
*«Chiamata in conversazione»*, con nome e numero, che si seleziona e si copia come
prima. Prima la stessa persona compariva tre volte — riquadro verde, riga grande e
casella *«Collegato a»* — e adesso una. Sopra c'è una didascalia — *in linea con*, *in
conferenza a tre con*, *chiamata in uscita* — e sotto l'ufficio, se la rubrica lo
conosce, e la coda da cui è arrivata la chiamata. In fondo alla scheda la casella
*«Chiamate in attesa»*.

## Barre dei comandi, per chi usa il mouse

I pulsanti stanno in due barre, e la regola di quali compaiono è una sola
(`CallActionCatalog`, collaudata stato per stato). La **barra della postazione**, in
alto accanto all'orologio del turno, contiene le finestre — *Rubrica*, *Elenco
chiamate*, *Impostazioni*, *Account SIP* e, quando c'è, *Aggiornamento disponibile* — e
non cambia mai. La **barra della chiamata**, nella scheda della chiamata, contiene tutto
il resto: *Rispondi*, *Trasferisci*, *Registra*, *Toni* e gli altri, con un filo
verticale fra i comandi sulla chiamata e gli interruttori della conversazione. Prima
stavano tutti in una fila sola, e quattro pulsanti che non cambiano mai si spostavano a
ogni squillo insieme a quelli che cambiano.

Esistono per chi guarda lo schermo: il collega che affianca l'operatore nelle prime
settimane, il responsabile che passa dalla postazione, l'operatore ipovedente che
lavora con l'ingrandimento. **Non tolgono niente alla tastiera**: ogni pulsante esegue
lo stesso comando della sua scorciatoia, e la scorciatoia compare nel fumetto insieme
alla frase che dice cosa succede premendo. Sul pulsante resta il solo nome della
funzione, con un pittogramma davanti: i nomi lunghi accanto al tasto — *«Interrompi
registrazione (Alt R)»* — raddoppiavano la larghezza di ogni pulsante.

**La pausa non sta in nessuna delle due barre, ed è deliberato.** Vive accanto
all'orologio del servizio: riguarda il turno e non la chiamata in corso, e mescolarla a
*rispondi* e *trasferisci* la faceva cercare nel posto sbagliato. L'**elenco delle
chiamate** e la **rubrica** invece ci sono sempre, anche durante una conversazione: il
numero da richiamare e l'interno a cui passare qualcuno si cercano proprio quando
qualcuno aspetta.

**La barra della chiamata tiene la sua forma per tutta la durata della chiamata.**
Mettendo in attesa non sparisce niente: *Metti in attesa* diventa *Riprendi*, e
*Riaggancia* e *Trasferisci* restano dov'erano — funzionano benissimo anche su una
chiamata in attesa. Registrazione, toni e microfono hanno invece bisogno di voce che
passa: restano visibili ma spenti, e il fumetto dice perché. È l'unico caso in cui la
barra mostra qualcosa che non si può premere, e vale solo mentre la chiamata è in
attesa: fuori da una chiamata quei pulsanti non ci sono affatto.

**Per il resto compaiono solo i pulsanti che funzionano.** La barra è l'elenco di ciò
che si può fare *adesso*: mentre una chiamata squilla ci sono *Rispondi* e *Rifiuta*,
in conferenza compare *Sciogli conferenza*, senza chiamate c'è *Componi*, che porta al
campo di composizione. Le coppie sono un pulsante solo — *Registra* e *Interrompi
registrazione* non compaiono mai insieme — perché il pulsante dice l'azione possibile e
non lo stato in cui ci si trova.

**Il trasferimento è il punto in cui i pulsanti dicono più della tastiera.** Da
tastiera la differenza fra trasferimento cieco e con annuncio sta nella doppia
pressione rapida — una destrezza che si impara. Con il mouse si scrive prima la
destinazione: *Trasferisci* resta spento finché il campo di composizione è vuoto. Con la
destinazione scritta le strade sono due pulsanti distinti: *Trasferisci* mette in attesa
il chiamante e chiama l'interno per annunciarlo, *Trasferisci subito* lo manda alla
cieca. Se il trasferimento è stato avviato da tastiera a campo vuoto, appena c'è una
destinazione compaiono *Trasferisci subito* e *Annuncia e trasferisci*.

**Per chi non vede, ogni barra è una tappa sola** del giro di tabulazione, e lo resta
qualunque cosa contenga: dentro ci si muove con le frecce, che girano in tondo. Senza
questa scelta il numero di `Tab` per raggiungere il campo di composizione sarebbe
cambiato sotto le dita a ogni chiamata che arriva, che si risponde e che si chiude.
È anche la ragione di *Componi*: una barra senza pulsanti non è una tappa, e senza
chiamate quella della chiamata sarebbe rimasta vuota. Rispetto a quando la barra era
una sola il giro ha **una tappa in più**, la barra della postazione, che c'è sempre: la
casella *«Chiamata in conversazione»* resta comunque la terza tappa, dopo la pausa e i
comandi.

### Quanto squilla una chiamata entrante

La suoneria suona **finché la chiamata è in squillo**, con la cadenza telefonica
italiana — un segnale, quattro secondi di silenzio — e si ferma da sé alla risposta,
al rifiuto, alla rinuncia del chiamante e a qualunque altro esito. Un segnale suonato
una volta sola non direbbe nulla di quello che succede dopo, e su un posto operatore
non vedente il silenzio è indistinguibile da una chiamata finita.

Per tutto quel tempo la **fascia della scheda della chiamata è blu, lampeggia e dice
SQUILLA** con il tempo dello squillo, e sotto compare chi sta chiamando —
`Chiamata da: Mario Rossi (4021)  -  coda Anagrafe`. Tutto si spegne insieme alla
suoneria. Riporta le stesse informazioni dell'annuncio vocale, scritte per gli occhi:
nome anagrafico e numero in cifre invece del nome fonetico e delle cifre lette una per
una. Il numero compare accanto a qualunque nome, venga dalla rubrica o dalla
segnalazione, perché il centralino annuncia molte chiamate esterne con un nome generico
come *«Chiamate esterne»*. Il lampeggio è a meno di un lampo al secondo, largamente
sotto il tetto di tre che le linee guida sulle crisi fotosensibili fissano.

**Per quanti secondi squilli non lo decide BlindPhone: lo decide il centralino.** È
lui a chiudere la chiamata con un `CANCEL` quando scade il tempo di squillo
configurato per l'interno o per la coda, e da quel momento la postazione tace. Se una
chiamata smette di squillare troppo presto, il parametro da cambiare è quello del
centralino — su Yeastar, il *ring timeout* dell'interno o della coda.

## Codec audio

Lo stack SIP implementa quattro codec: **G.722**, **G.711 A-law (PCMA)**,
**G.729** e **G.711 μ-law (PCMU)**. I primi tre sono quelli di uso corrente in
Europa e sono selezionabili e ordinabili da *Impostazioni → Account SIP → Avanzate
→ Codec audio della conversazione*: l'ordine è dell'account, non della postazione; PCMU resta disponibile solo per le interconnessioni
internazionali che lo richiedano.

L'ordine predefinito è **G.729, G.722, G.711 A-law**.

| Codec | Banda | Occupazione | Quando conviene |
|---|---|---|---|
| **G.729** | 8 kHz, stretta | 8 kbit/s | Predefinito. È quello che i centralini di riferimento negoziano nella pratica. Voce più metallica, richiede DTMF RFC 4733 |
| **G.722** | 16 kHz, larga | 64 kbit/s | Voce più naturale. **Unico a banda larga: va mantenuto in elenco** (vedi sotto) |
| **G.711 A-law** | 8 kHz, stretta | 64 kbit/s | Riserva universale: funziona con qualunque apparato |

> **Sulla conformità EN 301 549 §6.1.** La norma richiede che l'apparato *sia in
> grado* di codificare e decodificare la banda larga, non che la negozi per prima.
> Riordinare l'elenco è quindi legittimo e non compromette nulla; **rimuovere G.722
> fa perdere la conformità**. La conseguenza pratica dell'ordine attuale è solo che
> la conversazione avverrà in banda stretta quando il centralino non offre di
> meglio. Un test automatico protegge questa distinzione.

Il G.729 ha due particolarità gestite dal percorso audio: codifica blocchi da
**10 ms** anziché lavorare campione per campione, e con l'Annex B invia frame di
comfort noise da 2 byte durante i silenzi. La diagnostica li conta separatamente
come "pacchetti scartati": con G.729 un valore diverso da zero è normale.

L'ordine conta: il centralino sceglie il primo codec dell'elenco che sa gestire.
Nell'elenco si usa la **barra spaziatrice** per attivare o disattivare un codec e
**Alt+freccia su / Alt+freccia giù** per spostarlo — il trascinamento con il mouse,
unico metodo previsto dalla maggior parte dei softphone, è esattamente il gesto che
un operatore non vedente non può fare.

Disattivando ogni codec a banda larga il pannello avvisa che la conformità a
EN 301 549 §6.1 non è più dimostrabile. L'avviso non blocca — ci sono centralini
che non offrono G.722 — ma la conseguenza va conosciuta, perché nel mercato della PA
quel requisito è contrattuale.

## Stato dell'implementazione

**Completo e collaudato**

- Dominio, macchina a stati della chiamata, pipeline di annuncio con priorità,
  accorpamento, anti-ripetizione e soppressione contestuale
- Trasferimento a combinazione unica con recupero automatico in tutti gli esiti
- Conferenza a tre con missaggio locale, indipendente dal centralino
- Account SIP multipli con predefinito e cambio rapido senza riavviare
- Preconfigurazione esportabile e blocco delle impostazioni a due livelli
- Segnalazione all'assistenza in un gesto, con cattura automatica degli errori gravi
- Segnalazione SIP su TLS con richiesta di fiducia sui certificati non verificabili
- Lavoro agile dietro NAT: segnale di mantenimento verso il centralino (doppio a
  capo ogni 25 secondi, su UDP, TCP e TLS), server STUN facoltativo per account
  interrogato dal socket audio, indirizzo pubblico nell'SDP solo quando la postazione
  è davvero dietro NAT, indirizzo del collegamento verso il centralino nella prima
  offerta per la VPN parziale, NAT letto da `received` e `rport` (RFC 3581), avviso
  vocale dopo sei secondi di audio a senso unico
- ICE (RFC 8445) facoltativo per account, pensato per il centralino in VPN: la
  postazione annuncia gli indirizzi di tutte le schede di rete, tunnel compresi,
  verifica con il centralino quale coppia si raggiunge e ci sposta la voce; agente
  completo, controllante sulle chiamate uscenti e con i centralini ICE lite, RTCP sul
  socket dell'RTP (RFC 5761)
- Connettore Yeastar: token con rinnovo proattivo, WebSocket con heartbeat e
  riconnessione, interrogazione adattiva, correlazione SIP/API con degrado sicuro
- Segnalazione SIP: registrazione, chiamate, attesa, REFER cieco e con Replaces,
  DTMF, interpretazione dei NOTIFY di esito
- Segreteria telefonica con avviso dei messaggi in attesa (MWI, RFC 3842):
  sottoscrizione `message-summary` per l'account in uso, con rinnovo anticipato
  quando il centralino concede meno tempo, e lettura dei NOTIFY non sollecitati.
  L'avviso vocale («2 nuovi messaggi in segreteria») parte solo quando i messaggi
  nuovi aumentano, non a ogni rinnovo; lo stato compare nella finestra principale,
  nell'icona dell'area di notifica e nel riepilogo dello stato. Numero della
  segreteria per account in *Impostazioni → Account SIP*, con la proposta del
  centralino da confermare, e chiamata con `Ctrl+Alt+V`. Collaudata con un
  centralino simulato sul trasporto SIP vero; manca la prova su un centralino reale
- Scelta e ordinamento dei codec audio, con riordino da tastiera e avviso di
  conformità (vedi sotto)
- Audio a quattro vie con gestione del collegamento a caldo, earcon a sintesi con
  posizionamento stereo
- Bridge NVDA e JAWS, voce interna SAPI su dispositivo dedicato, disattivabile da
  *Impostazioni → Accessibilità* quando duplicherebbe lo screen reader
- Scorciatoie locali e globali, riassegnabili dalle impostazioni, con rilevamento dei
  conflitti (Windows, altri comandi anche fra ambiti, screen reader) e prova immediata
  delle globali presso Windows
- Controllo delle chiamate dai pulsanti della cuffia USB (pagina Telefonia HID:
  gancio, microfono, attesa, richiamata), con le spie di squillo, linea e muto
  tenute allineate, collegamento a caldo e ripiego facoltativo sul tasto Play e
  pausa. Accesso diretto con `hid.dll` e CfgMgr32, senza SDK di produttori: vedi
  sotto
- Rubrica SQLite con ricerca testuale e T9, importazione CSV e da backup SQL,
  sorgente Yeastar, collegamento a SQL Server
- Sorgenti rubrica LDAP / Active Directory e Outlook classico, con riallineamento
  periodico nella copia locale cifrata (vedi *Directory e Outlook* sotto)
- Elenco delle ultime chiamate su archivio separato, diviso in perse, ricevute ed
  effettuate, con conservazione configurabile e cancellazione manuale
- Link di chiamata `tel:` (RFC 3966), `sip:` e `sips:` (RFC 3261) e `callto:` da
  gestionali, pagine web e posta: il numero arriva nel campo di composizione della
  copia già aperta, la voce lo legge e la chiamata parte **solo con Invio**. Codici
  di servizio, intestazioni SIP e caratteri di controllo vengono rifiutati. BlindPhone
  si candida nelle App predefinite di Windows; come sceglierlo, anche per criterio
  di gruppo, è in [docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md)
- Archivi locali cifrati a riposo con SQLCipher, chiave sotto DPAPI, conversione
  automatica di quelli nati in chiaro
- Shell WPF accessibile con regioni dinamiche UI Automation

- **Percorso audio della conversazione**: `SipAudioEndPoint` implementa
  `IAudioSource` e `IAudioSink` su WASAPI, con ricampionamento alla frequenza del
  codec negoziato e framing a 20 ms. Scritto su misura invece di usare
  `SIPSorceryMedia.Windows`, che nella versione compatibile con SIPSorcery 10
  richiede .NET 10 e nella precedente porta una vulnerabilità nota
  ([GHSA-28gm-jrmw-xx93](https://github.com/advisories/GHSA-28gm-jrmw-xx93)) —
  inaccettabile per un prodotto destinato alla PA. Serviva comunque un endpoint
  proprio, perché quello standard non offre l'instradamento su dispositivi distinti.
- **Strumento diagnostico** a riga di comando (vedi sotto)

**Da completare**

- Collaudo dal vivo dei pulsanti della cuffia su più modelli. Su una Sennheiser USB
  headset (1395:0024) sono verificati il riconoscimento, l'apertura in ascolto e la
  chiusura; la pressione dei pulsanti e il comando delle spie sono verificati solo
  dai test, perché quella cuffia non ha spie e la prova è stata fatta senza
  nessuno a premere
- Storico annunci come finestra WPF: il comando è assegnato (`Ctrl+Shift+A`) ma
  risponde «funzione non ancora disponibile»
- Collaudo sul campo delle sorgenti LDAP e Outlook: abbinamento, numeri ed errori
  sono provati senza server, il collegamento vero (LDAPS, StartTLS, lettura a
  pagine oltre le mille voci, COM di Outlook) va verificato presso un ente
- Rubrica dalla casella di Microsoft 365 tramite Microsoft Graph, l'unica strada
  per i contatti del nuovo Outlook
- Parcheggio, risposta per assente
- Prova sul campo dei link di chiamata con i browser, i client di posta e i
  gestionali dell'ente: interpretazione, consegna alla copia aperta e registrazione
  nell'installatore sono verificate dai test e dal pacchetto costruito, non ancora
  da un'installazione su una postazione reale
- Collaudo delle statistiche d'uso con un PostHog vero: il formato dei lotti, i
  rifiuti e i tentativi sono provati contro un server HTTPS finto sulla postazione,
  non ancora contro PostHog Cloud UE né contro un'istanza propria
- Decisione su RTT (EN 301 549 §6.2): implementarlo o dichiarare lo scostamento
  nell'Accessibility Conformance Report
- Prova di ICE su un centralino reale in VPN: le verifiche, la nomina e lo spostamento
  della voce sono provati fra due sessioni vere sulla postazione, con un candidato che
  non risponde scritto anche nelle righe `c=` e `m=`, non ancora contro un centralino.
  Mancano, per scelta, il riavvio di ICE chiesto dal centralino, il secondo componente
  per l'RTCP separato e TURN: vedi [docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md), §7-bis

## Rubrica

**`F6`** apre il pannello rubrica; la configurazione e l'importazione stanno in
*Impostazioni → Rubrica* (`Ctrl+,`, poi `Ctrl+Tab` fino alla scheda, oppure `Alt+Z` e
il nome dell'impostazione).

### Consultazione (`F6`)

Il modello di interazione è: si apre, si digita, si scende con la freccia, si preme
Invio. Non c'è un pulsante «cerca» — sarebbe un passaggio in più su un'operazione
che si ripete centinaia di volte al giorno.

| Tasto | Azione |
|---|---|
| `Freccia giù` dal campo di ricerca | Scende nei risultati |
| `Freccia su` sulla prima riga | Torna al campo di ricerca |
| `Invio` | Chiama il numero predefinito |
| `Ctrl+Invio` | Legge tutti i recapiti del contatto |
| `F9` | Usa come destinazione del trasferimento in corso |
| `Ctrl+D` | Legge la scheda completa |
| `ESC` | Chiude |

Il testo già digitato nel campo di composizione viene portato dentro come ricerca
iniziale: chi inizia a scrivere un nome nel dialer e poi preme `F6` non deve
ribatterlo.

La ricerca parte **300 ms dopo l'ultima battitura**, non a ogni tasto: cercare a
ogni lettera produrrebbe un annuncio del conteggio per ciascuna, sovrapposto
all'eco delle lettere stesse. Il conteggio viene annunciato, e con un solo
risultato la voce lo nomina direttamente invece di dire «1 risultato».

Con un trasferimento in corso il comportamento cambia: `Invio` non chiama ma imposta
la destinazione, perché chiamare creerebbe una terza linea e confonderebbe lo stato.

### Importazione

L'importazione da CSV è in quattro passi visibili contemporaneamente, non a
procedura guidata: uno schermo solo si esplora in sequenza con le frecce, mentre
una successione di finestre costringe a ricostruire a memoria dove si è arrivati.

1. **File** — le colonne vengono riconosciute dai titoli; delimitatore e codifica
   sono rilevati e mostrati
2. **Abbinamento** — una casella per informazione, precompilata dal riconoscimento
3. **Anteprima** — le prime voci *come le leggerà lo screen reader*, per accorgersi
   di una colonna sbagliata prima di importare ottomila righe
4. **Importazione** — con conteggio finale annunciato

Oltre ai campi consueti, il modello contatto ha **Tipo**, **Relativo**,
**Padiglione** e **Piano**. Non sono note libere: sono ricercabili e vengono
pronunciati nella lettura del contatto, perché un centralino di struttura complessa
riceve tanto la domanda "qual è il numero" quanto "dove si trova". Digitando
`padiglione b` nella ricerca si ottengono tutte le voci di quell'edificio.

Una voce viene letta così:

```
Rossi Mario, Medico, padiglione B, piano 2, Ospedale San Giovanni,
riferimento Direzione Sanitaria
```

L'ordine è per utilità decrescente: chi ascolta a velocità alta interrompe appena ha
l'informazione che cercava.

Le righe **senza numero vengono ignorate**: su un'interfaccia sonora ogni voce
inutile nei risultati costa tempo di ascolto. Il conteggio delle righe scartate
compare nel log.

Per provare l'abbinamento su un file senza aprire l'applicazione:

```bash
dotnet run --project tools/BlindPhone.Diagnostics -- rubrica C:\rubrica.csv
```

### Directory e Outlook

Oltre ai file e a SQL Server, *Da dove arrivano i contatti* offre due provenienze
che si riallineano da sole, sempre nella copia locale cifrata: il nome di chi chiama
si cerca mentre il telefono squilla, e non può dipendere da un giro di rete.

**Directory LDAP o Active Directory.** Bastano il server — con Active Directory il
nome del dominio — e la base della ricerca. Filtro e attributi proposti sono quelli
di Active Directory:

| Campo | Attributo |
|---|---|
| Interno (recapito predefinito) | `ipPhone` |
| Telefono di ufficio | `telephoneNumber` |
| Cellulare | `mobile` |
| Nominativo, nome, cognome | `displayName`, `givenName`, `sn` |
| Reparto, qualifica, ente | `department`, `title`, `company` |
| Collocazione | `physicalDeliveryOfficeName` |
| Posta | `mail` |
| Identità stabile, ultima modifica | `objectGUID`, `whenChanged` |

Il filtro prende gli utenti attivi e i contatti con almeno un numero. Al server si
chiedono solo gli attributi abbinati (un attributo svuotato non viene letto: è il
modo per non portare sulla postazione, per esempio, i cellulari). La lettura è a
pagine, perché Active Directory non restituisce più di mille voci per richiesta, e
ogni pagina ha un tempo massimo. I rinvii ad altri server non si seguono.

Il collegamento è cifrato con LDAPS (predefinito, porta 636) o StartTLS; *in chiaro*
è l'ultima voce, dice «sconsigliato» e lo ripete a ogni prova. L'accesso è con
l'utenza di Windows della postazione (nessuna password), con un'utenza dedicata o
anonimo. La password dell'utenza dedicata sta in `secrets.dat`, **legata al server**
come le altre credenziali dalla 1.0.17: cambiare il server in `settings.json` non la
manda altrove. Gli errori si sentono in italiano, distinguendo le risposte di Active
Directory che si risolvono in modi diversi — password scaduta, utenza bloccata,
utenza disattivata, credenziali sbagliate.

**Contatti di Outlook.** Si leggono le cartelle Contatti di ogni archivio del
profilo di Outlook classico, sottocartelle comprese a scelta, con COM a collegamento
tardivo: nessuna dipendenza dagli assembly di interoperabilità di Office, e nessun
problema su una postazione senza Outlook. Il **nuovo Outlook** non espone COM: viene
riconosciuto e l'operatore sente l'alternativa (esportare un CSV da Outlook sul web).
Posta elettronica e note non si leggono perché il controllo di sicurezza di Outlook
potrebbe mostrare un avviso; il numero di casa non si legge per minimizzazione.
Outlook non viene mai chiuso da BlindPhone.

**I numeri** di entrambe le provenienze li scrive una persona — «+39 (0521)
703-111 int. 4021» — e vengono ridotti alla forma componibile: spazi, parentesi e
trattini tolti, `(0)` gestito secondo il prefisso, l'interno in coda riconosciuto e
reso recapito predefinito. Un campo con due numeri o con una nota non si compone e
finisce nelle note del contatto.

## Ultime chiamate

**`F11`** apre l'elenco. Risponde alla domanda che un centralinista si fa più volte
al giorno — «chi mi ha cercato mentre ero occupato?» — e che per chi non vede non ha
altra risposta: non c'è nessuna icona lampeggiante da notare di sfuggita, quindi
senza questo elenco una chiamata persa sparisce del tutto.

**Tre pannelli e non un elenco unico con una colonna «tipo».** Le tre domande sono
diverse fra loro, e quella sulle perse è l'unica urgente: estrarla da un elenco
misto, riga per riga con la sintesi, costerebbe il tempo che serve a richiamare. Le
perse sono la prima scheda e ricevono il fuoco all'apertura; `Ctrl+Tab` passa alle
altre.

| Tasto | Azione |
|---|---|
| `Invio` | Richiama il numero della riga |
| `F9` | Usa la riga come destinazione del trasferimento in corso |
| `Ctrl+Tab` | Passa da perse a ricevute a effettuate |
| `F1` | Guida sull'elenco |
| `ESC` | Chiude |

Ogni pannello è una tabella come la rubrica, letta **una cella alla volta**: quando,
chi, numero, e una quarta colonna che cambia — coda di provenienza fra le perse,
durata fra le ricevute, esito fra le effettuate. Il numero viene letto cifra per
cifra e il momento in forma discorsiva («oggi alle 9 e 40», «ieri alle 16»): `09:40`
viene pronunciato in modi diversi da voci diverse, e una data compatta come `05/08`
alcune sintesi la leggono come una frazione. Si mostrano le 50 chiamate più recenti
per pannello.

La **durata si misura dalla risposta**, non dallo squillo, e una chiamata mai
risposta ha durata zero con il motivo al posto suo: «occupato», «nessuna risposta»,
«rifiutata».

### Conservazione

L'elenco contiene numeri chiamati e chiamanti, cioè dati di traffico. Sta in
`history.db`, **file separato da quello della rubrica**: svuotare l'uno non tocca
l'altro, e chi verifica la conformità ne guarda uno solo.

*Impostazioni → Chiamate* sceglie dopo quanto le chiamate escono dall'elenco — 1
giorno, 1 settimana, 1 mese (predefinito) o **mai** — e la pulizia avviene a ogni
avvio. «Mai» è la scelta corretta quando la conservazione è regolata da una procedura
dell'ente: il periodo lo decide quella. Un valore fuori elenco viene arrotondato alla
scelta più vicina **non più corta**, perché arrotondare per difetto cancellerebbe
chiamate che l'operatore si aspettava di trovare ancora.

La cancellazione manuale è in due punti: nella finestra, dove si sceglie fra il solo
pannello aperto e tutto l'elenco, e in *Impostazioni → Chiamate*, che elimina tutto.
Entrambe sono definitive e lo dicono prima.

## Conferenza a tre

**`F7`** unisce nella stessa conversazione l'interlocutore in linea e quello in
attesa. Non compone numeri: si costruisce sulle due chiamate che l'operatore ha già,
che è la situazione in cui ci si trova a metà di un trasferimento con annuncio quando
l'interno chiede di parlare anche lui con il chiamante.

| Gesto | Effetto |
|---|---|
| `F4`, poi il numero, poi `F7` | Apre la conferenza fra chi era in linea e chi era in attesa |
| `F7` in conferenza | La scioglie: resta in linea chi c'era prima, l'altro torna in attesa |
| `F3` in conferenza | Chiude **entrambe** le linee |
| `F4` in conferenza | Mette in attesa tutti e due insieme; `F4` o `F7` li riportano in linea |
| `Ctrl+M` in conferenza | Silenzia il solo microfono dell'operatore: gli altri due continuano a sentirsi |

L'annuncio di apertura nomina entrambi i partecipanti prima di dire cosa fanno i
tasti: una conferenza aperta sulla coppia sbagliata va sciolta subito, e per
accorgersene serve sentire con chi è stata aperta. Se uno dei due riaggancia, la
conferenza si scioglie da sola e la voce dice chi ha chiuso **e con chi si resta** —
le due metà sono la stessa domanda, perché su una linea silenziosa non c'è altro modo
di sapere se si sta ancora parlando con qualcuno.

I toni non si inviano durante una conferenza: andrebbero a una sola delle due linee
senza che si possa dire quale, e su un menu automatico una cifra nel ramo sbagliato
non si annulla. Il comando lo dice, invece di rispondere «nessuna chiamata in corso»
mentre due persone parlano.

### Il missaggio è locale, non del centralino

Il posto operatore fa da ponte: a ciascuna linea manda la voce dell'operatore sommata
a quella dell'altro partecipante. Il vantaggio è che **funziona su qualunque
centralino**, senza sale conferenza da configurare, senza codici di servizio diversi
per ogni marca e senza dipendere dal piano di licenza. La contropartita è che serve
un percorso audio reale: senza dispositivi il comando lo dichiara invece di aprire
una conferenza muta, che a orecchio è indistinguibile da una riuscita in cui nessuno
parla.

La regola del missaggio è che ogni linea riceve tutto **tranne se stessa**.
Rimandarle il proprio audio produrrebbe un'eco ritardata del giro di rete, che è il
difetto classico delle conferenze fatte in casa e rende la conversazione
impraticabile in pochi secondi. Le due linee possono aver negoziato codec diversi —
esterno in G.729 a 8 kHz, interno in G.722 a 16 kHz — quindi il contributo viene
ricampionato con filtro anti-alias, come ogni altra conversione del percorso audio.

Con una conferenza aperta il riepilogo diagnostico riporta due contatori in più per
linea: i pacchetti partiti con il missaggio e quelli partiti senza, perché dall'altra
gamba non era arrivato nulla da metterci dentro. Se il secondo cresce con lo stesso
ritmo dei pacchetti inviati, quel partecipante non sta sentendo l'altro.

## Toni per i menu automatici

Chiamando un ente che risponde con un centralino automatico — «digita 1 per l'ufficio
tecnico» — le cifre servono **in linea**, non nel campo di composizione. Ma lo stesso
campo serve a scrivere il numero che un chiamante sta dettando, senza che gli arrivi
in linea: è la sequenza di trasferimento più usata del prodotto. Le cifre non possono
andare in tutti e due i posti.

La risposta è una **modalità esplicita**, mai un'interpretazione automatica: un tasto
che a volte scrive e a volte suona in linea non è usabile da nessuno, e meno che mai
da chi non vede lo schermo.

| Gesto | Effetto |
|---|---|
| `Ctrl+Maiusc+D` | Entra o esce dalla modalità toni. Dentro, ogni cifra parte in linea e viene detta |
| `ESC` in modalità toni | Esce: è la via d'uscita che si prova per istinto |
| `Ctrl+Maiusc+Invio` | Manda in linea, uno dopo l'altro, i toni di quanto è scritto nel campo di composizione |

Ogni tono inviato viene **pronunciato**: i toni RFC 4733 viaggiano fuori dall'audio
della conversazione, quindi chi li invia non li sente, e su un menu automatico una
cifra sbagliata porta in un ramo da cui spesso non si torna indietro. Asterisco e
cancelletto si dicono per nome.

La modalità **si spegne da sola quando la chiamata finisce**: restarci senza saperlo
significherebbe mandare in linea le cifre del numero successivo. In modalità toni gli
altri comandi continuano a funzionare — riagganciare, mettere in attesa, chiedere lo
stato — perché altrimenti l'operatore resterebbe chiuso dentro un menu senza uscite.

Il tastierino numerico è compreso, ed è quello che si usa davvero: le dita sono già lì.

## Copiare il numero del chiamante

**`Alt+C`** mette negli appunti il numero di chi è in linea, da incollare con `Ctrl+V`
nel gestionale, in un messaggio o nel campo di composizione, e lo rilegge cifra per
cifra: chi non vede deve sapere che cosa incollerà. Si copia la forma che si compone,
sole cifre con il più iniziale se c'era, senza spazi né trattini.

Chi non vede lo schermo non può controllare quale chiamata è «selezionata», quindi la
regola è fissa e la conferma dice sempre di chi è il numero:

| Situazione | Numero copiato |
|---|---|
| Conversazione in corso | Di chi è in linea; in conferenza, di chi ha chiamato |
| Il telefono squilla | Di chi sta chiamando, per cercarlo prima di rispondere |
| Chiamata uscente senza risposta | Di chi stai chiamando |
| Solo chiamate in attesa | Della chiamata messa in attesa per ultima, preferendo chi ha chiamato |
| Nessuna chiamata | Dell'ultima chiamata ricevuta, risposta o persa |

Un numero nascosto non si copia, e non si scende alla chiamata successiva: si sente
che il numero è nascosto e gli appunti restano come erano. `Alt+C` vale con BlindPhone
in primo piano; per copiare stando nel gestionale si assegna una combinazione globale
dal pannello dei tasti rapidi. Una globale predefinita non c'è: `Alt+C` registrata
presso Windows la toglierebbe a ogni altro programma, dove è spesso il tasto di
accesso di *Chiudi* o *Cerca*.

## Stato degli interni

L'operatore vede se un interno è **libero, occupato, squilla, in non disturbare,
assente o fuori servizio**, in tre punti: la colonna *Stato* della rubrica, la terza
colonna dei contatti proposti sopra il campo di composizione, e **`Ctrl+I`** che lo
chiede a voce sul numero digitato o sul contatto evidenziato. È testo, mai colore.

`Ctrl+I` è la domanda diretta prima di passare una chiamata: risponde «interno 4021,
occupato» e aggiunge «meglio non passargli una chiamata adesso» quando lo stato lo
sconsiglia. Se lo stato non è ancora noto — sulla via SIP si conosce solo dopo aver
sottoscritto quell'interno — sottoscrive e attende un secondo e mezzo la risposta del
centralino; se non arriva lo dice, invece di tacere.

Quando la ricerca per nome trova un solo contatto, la voce lo nomina con il suo
interno e **aggiunge lo stato solo se sconsiglia di passare la chiamata** — «Mario
Rossi, interno 4021, occupato». Sentirsi dire «libero» a ogni ricerca allungherebbe
l'annuncio più frequente del prodotto senza cambiare alcuna decisione.

«Fuori servizio» significa telefono spento o scollegato, ed è la destinazione peggiore
per un trasferimento: la chiamata squilla nel vuoto e il chiamante torna indietro dopo
il timeout, quando l'operatore lo ha già salutato. Lo stesso stato alimenta l'avviso
prima di un trasferimento verso una destinazione non disponibile.

### Due strade, secondo quello che il centralino offre

| Strada | Quando si usa | Come funziona |
|---|---|---|
| **API del centralino** | Piano di licenza con API abilitate | Eventi presenza (30009) e registrazione interno (30007): il PBX manda tutto da solo, per tutti gli interni |
| **Sottoscrizioni SIP** | Ripiego automatico quando l'API non c'è | `SUBSCRIBE` al pacchetto `dialog` (RFC 4235), la stessa strada dei tasti di occupato dei telefoni da tavolo |

La scelta è automatica all'avvio e non richiede configurazione. Il ripiego SIP non
è una versione ridotta: dà gli stessi stati, e funziona su qualunque centralino
perché non chiede nulla oltre al SIP.

L'unica differenza pratica è che ogni interno sorvegliato costa una sottoscrizione al
PBX, quindi **si sottoscrive solo ciò che l'operatore ha davanti** — i risultati della
ricerca in rubrica, i contatti proposti sopra il campo di composizione — fino a un
massimo di 24, e il resto si lascia andare. Sottoscrivere l'intera rubrica di un ente
significherebbe centinaia di sottoscrizioni per un posto operatore che alla volta ne
guarda cinque.

Lo stato **vive solo in memoria**: una presenza conservata fra un avvio e l'altro
sarebbe una presenza vecchia, e al primo avvio del mattino direbbe «libero» perché
così era ieri sera. La conseguenza è che dopo l'avvio si conosce lo stato solo degli
interni di cui è arrivata notizia; per gli altri la cella resta vuota, che è la verità.

Senza nessuna delle due strade — motore telefonico simulato, account SIP non
configurato — la funzione non esiste, e la rubrica lo dice all'apertura una volta sola
invece di lasciare una colonna vuota che sembra un guasto. Quale strada sia in uso lo
riporta il riepilogo diagnostico.

> **Verificato fin dove si poteva.** La traduzione dei dialoghi SIP in stato
> dell'interno è coperta da test, e il percorso completo — corpo `dialog-info` del
> centralino, parser RFC 4235, regola, parola pronunciata — è stato provato su cinque
> documenti realistici. Il comportamento del singolo firmware davanti a un `SUBSCRIBE`
> non è invece verificabile senza un PBX reale: ogni errore lì degrada verso «stato
> sconosciuto», mai verso un'informazione sbagliata, e non tocca la possibilità di
> telefonare.

## Account SIP multipli

*Impostazioni → Account SIP* per configurarli, **`Ctrl+Alt+A`** per passare da uno
all'altro.

Serve a chi copre due enti e a chi lavora su una postazione condivisa a turni con
colleghi che hanno interni diversi. Prima l'unico modo di cambiare era riscrivere
quattro campi e una password, con la postazione fuori servizio nel frattempo.

| Gesto | Effetto |
|---|---|
| `Ctrl+Alt+A` | Apre l'elenco: frecce per scorrerlo, `Invio` per attivare |
| *Usa all'avvio* | Decide con quale account BlindPhone parte domani mattina |
| *Impostazioni → Account SIP* | Aggiunge, modifica ed elimina |

**Attivare e rendere predefinito sono due gesti distinti**, e la distinzione non è
pedanteria: si può lavorare un pomeriggio sull'account di un secondo ente senza
volerlo ritrovare il giorno dopo. L'elenco ha due colonne separate, *In uso* e
*All'avvio*.

Il cambio **non funziona con una chiamata in corso**, e viene rifiutato invece che
chiesto in conferma: cambiare account chiude una registrazione e ne apre un'altra, e
con essa cadrebbe la conversazione. Un tasto premuto per abitudine non deve poter
far cadere una chiamata con un secondo tasto premuto altrettanto per abitudine.

Il motore telefonico si sostituisce **senza riavviare l'applicazione**: dietro
`ITelephonyEngine` c'è un involucro commutabile che tiene ferma la superficie su cui
mezzo prodotto è agganciato. Se il nuovo account non parte si torna sul precedente,
perché un cambio fallito che lasciasse la postazione senza motore la renderebbe muta
senza modo di rimediare.

Ogni account ha la propria password nel deposito protetto, sotto una chiave costruita
sul suo identificativo: rinominarlo non gliela fa perdere. **Una configurazione
scritta da una versione precedente viene migrata al primo avvio** conservando la
chiave storica del primo account — cambiarla avrebbe messo fuori servizio ogni
postazione già configurata.

## Segnalazione all'assistenza

**`Ctrl+Alt+I`** apre la segnalazione da qualunque punto del programma.

Il pacchetto serve quando le cose vanno male, e in quel momento la sequenza «apri le
impostazioni, trova la scheda, premi il pulsante, scegli una cartella, ritrova il file,
allegalo a una mail» non si porta a termine — meno che mai senza vedere lo schermo. Il
comando la riduce a un gesto: si descrive il problema con parole proprie e si preme
Invio.

| Cosa contiene | Perché |
|---|---|
| La descrizione scritta dall'operatore | È la parte più utile e l'unica che solo lui può scrivere |
| Riepilogo diagnostico | Versione, configurazione, stato di telefono e audio. **Senza credenziali** |
| Rapporti di errore registrati | Tipo, messaggio e traccia dello stack. **Senza numeri di telefono** |
| Ultimi sette file di registro | **Contengono numeri chiamati e chiamanti: dati di traffico** |

L'avviso sui dati personali compare **prima** del pulsante e non in una conferma
successiva: chi invia deve saperlo prima di premere, non dopo aver già deciso.

### Cattura automatica degli errori

Un guasto che si presenta una volta ogni tre giorni, su una postazione dove nessuno
guarda lo schermo, è irriproducibile per definizione: quando l'assistenza arriva la
finestra di errore è chiusa e l'unica descrizione disponibile è «a un certo punto non
funzionava più».

BlindPhone intercetta gli errori gravi da **tre sorgenti** — l'interfaccia, il
processo, e le attività di sfondo i cui errori nessuno ha atteso — e ne scrive un
rapporto nell'istante in cui accadono. Le attività di sfondo non sono una categoria
teorica: riconnessione al centralino, rinnovo dei token, flusso eventi e operazioni
audio girano tutte lì, e un errore in quei punti non si manifesta se non come una
funzione che smette di aggiornarsi.

Al riavvio successivo la voce dice **quanti** rapporti ci sono, **quando** è successo
e **con quale tasto** mandarli. Il rapporto resta sulla postazione finché l'operatore
non lo invia, e viene eliminato solo dopo un invio riuscito.

### Dove finisce il pacchetto

*Impostazioni → Diagnostica → Segnalazione all'assistenza*

| Configurazione | Comportamento |
|---|---|
| Indirizzo HTTPS | Caricamento diretto. Solo HTTPS: su HTTP il pacchetto viaggerebbe in chiaro con dentro i numeri chiamati |
| Indirizzo di posta | Messaggio preparato con l'allegato, che **parte solo quando lo manda l'operatore** |
| Nessuno dei due | File sul desktop e cartella aperta con il file già selezionato |

**Nessun recapito è fornito con il prodotto**, e non è una dimenticanza: un softphone
che spedisce da solo i registri di traffico a un indirizzo scelto dal fornitore è un
trasferimento di dati personali che nessuno ha autorizzato. Lo configura l'ente.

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
centralino: vedi [docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md), §7-bis.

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
[docs/INSTALLAZIONE.md §8](docs/INSTALLAZIONE.md).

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

## Diagnostica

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

## Guida in linea

**`F1`** apre la guida, e la apre **sull'argomento pertinente**: dal campo di
composizione sulla composizione, dall'elenco della coda sulla coda, dalla rubrica
sulla rubrica, dalle ultime chiamate sulle ultime chiamate, dalla scheda Tasti rapidi
su come riassegnarli.

Diciassette argomenti: la logica del posto operatore, la gestione della chiamata, la
sequenza del trasferimento, la conferenza a tre, composizione e ricerca per nome, coda
e stato agente, rubrica, ultime chiamate, comandi informativi, voce e segnali acustici,
area di notifica, tasti rapidi, impostazioni, cosa fare quando qualcosa non funziona,
gli account SIP multipli, cosa non c'è ancora, e l'elenco completo delle combinazioni.

Con una conferenza in corso `F1` apre l'argomento della conferenza a prescindere da
dove sia il cursore: chi chiede aiuto mentre due persone sono in linea ha una domanda
su quella situazione, non sul pannello che ha davanti.

Frecce per scegliere l'argomento, `Tab` per passare al testo, frecce per leggerlo riga
per riga, `Esc` per chiudere. Il pulsante *Esporta in un file di testo* produce
l'intera guida in righe corte, per la lettura continua o la stampa braille.

**Le combinazioni citate nel testo sono quelle configurate**, non quelle predefinite:
la guida si costruisce dal profilo attivo a ogni apertura. Una guida che dice «premi
F9» a chi ha rimappato il trasferimento manda a premere un tasto che non fa nulla,
proprio mentre un chiamante aspetta.

## Area di notifica e funzionamento in secondo piano

*Impostazioni → Accessibilità → Finestra e area di notifica*

Chiudere la finestra di un softphone significa smettere di ricevere chiamate, e i
chiamanti squillano a vuoto senza che nessuno lo sappia — a schermo non c'è nulla che
lo mostri, e il silenzio è indistinguibile da un momento senza traffico. Per questo la
X del titolo **mette via** BlindPhone invece di chiuderlo: il telefono resta
registrato al centralino e l'icona resta nell'area di notifica.

La deroga è `Alt+F4`, che chiude davvero. È il gesto con cui si chiude qualunque
finestra di Windows e, per chi non vede, l'unico: la X va cercata con il mouse.
Deviarlo nell'area di notifica produceva il peggiore dei due esiti — il programma
restava acceso e chi l'aveva premuto credeva di averlo chiuso. La protezione dalla
chiusura accidentale resta dov'è utile, cioè sul gesto che si compie per sbaglio.

| Azione | Effetto |
|---|---|
| `Alt+F4` | Esce davvero. Con una chiamata in corso chiede conferma |
| Chiudi la finestra con la X | BlindPhone resta in servizio nell'area di notifica, e lo annuncia |
| `Ctrl+Maiusc+B` (globale) | Riapre la finestra da qualunque programma |
| `Windows+B`, poi menu contestuale | Raggiunge l'icona da tastiera: *Apri BlindPhone*, *Ricerca aggiornamenti*, *Impostazioni*, *Esci* |
| `Ctrl+Maiusc+Q` (con la finestra aperta) | Esce davvero. Con una chiamata in corso chiede conferma |
| Chiamata entrante | La finestra torna in primo piano da sola |

**Una copia sola.** Riaprendo il collegamento mentre BlindPhone è già in esecuzione
non parte un secondo processo: quello attivo torna in primo piano e lo annuncia. Due
copie registrerebbero lo stesso interno presso il centralino — con le chiamate che
arrivano a una sola delle due, non sempre la stessa — si contenderebbero le
scorciatoie globali e scriverebbero nella stessa configurazione. Il caso è diventato
normale da quando la finestra si ripone nell'area di notifica: non vedendola,
l'operatore riapre il collegamento. Chiudendo e riavviando subito, invece, il nuovo
processo attende un secondo e mezzo che il precedente liberi il posto e poi parte
normalmente.

Il ritorno in primo piano all'arrivo di una chiamata è l'**unica deroga** alla regola
per cui il focus si sposta solo su azione dell'operatore, e vale solo per le chiamate
entranti che iniziano a squillare: con la finestra riposta non ci sarebbe nulla su cui
agire e i comandi locali non arriverebbero. Chi lavora stabilmente in un altro
programma può disattivarla e rispondere con le scorciatoie globali, che funzionano
senza cambiare finestra.

Tutte e tre le opzioni — icona, chiusura che mette via, ritorno in primo piano — si
disattivano singolarmente, e si applicano subito senza riavviare.

## Tasti rapidi

*Impostazioni → Tasti rapidi* (`Ctrl+,`, poi `Ctrl+Tab` fino alla scheda, oppure `Alt+Z` e
il nome dell'impostazione)

Ogni comando è riassegnabile, in due ambiti indipendenti: **locale** (BlindPhone in
primo piano) e **globale** (funziona anche in secondo piano, registrata presso
Windows). L'elenco è una tabella: le frecce verticali cambiano comando, quelle
orizzontali passano fra le due combinazioni, e la colonna su cui si trova il cursore
decide su quale si agisce.

| Tasto | Azione |
|---|---|
| `Invio` | Riassegna la combinazione della colonna corrente |
| `Canc` | Toglie la combinazione della colonna corrente |
| `Backspace` | Riporta al predefinito la sola combinazione della colonna corrente |

Gli stessi tre comandi sono anche pulsanti sotto la tabella (**Riassegna**,
**Rimuovi**, **Torna al predefinito**), accanto a **Ripristina tutti i predefiniti**, che
riporta ai valori di BlindPhone l'intero profilo.

La combinazione non si scrive, **si preme**: si apre un'area di cattura che
intercetta tutti i tasti — compresi `Invio` ed `ESC`, che sono assegnazioni
legittime — e li rilegge a voce a ogni pressione. L'unica via d'uscita è `Tab`, che
per questo è l'unico tasto non assegnabile. Finché l'area è aperta **le scorciatoie
globali di BlindPhone sono sospese**: una combinazione registrata presso Windows non
arriverebbe mai alla finestra, e premere `Control Maiusc F2` per spostarla su un altro
comando risponderebbe alla chiamata invece di farla rileggere. Le combinazioni tenute
da altri programmi restano fuori portata: se una pressione non viene riletta, la
combinazione è presa altrove, e l'area lo dice.

Prima di accettare, la combinazione passa dal rilevamento conflitti:

| Conflitto | Esito |
|---|---|
| Riservata da Windows (`Alt Tab`, `Alt F4`, `Windows L`…) | Rifiutata |
| Globale già registrata da un altro programma | Rifiutata subito: BlindPhone prova la registrazione presso Windows al momento dell'assegnazione |
| Già assegnata a un altro comando di BlindPhone, nello stesso ambito | Sostituzione su conferma, con la combinazione tolta al comando precedente |
| Stessi tasti della combinazione di un altro comando nell'altro ambito | Sostituzione su conferma: Windows consegna una globale anche con BlindPhone in primo piano, quindi la locale di un altro comando sugli stessi tasti non scatterebbe più |
| Usata da NVDA o JAWS | Avviso, scelta all'operatore |

Il ritorno al predefinito di una sola cella passa dagli stessi controlli: se nel
frattempo quel tasto è diventato di un altro comando o di un altro programma, lo si
sente dire. «Ripristina tutti i predefiniti» prova a sua volta le globali e annuncia
quelle tenute da altri programmi.

### Profili e salvataggio

Un profilo è una mappa completa dei tasti. `Standard` e `Solo primo piano` sono
forniti con il prodotto e non si sovrascrivono: modificandoli si salva una copia.

Il pulsante **Salva la configurazione dei tasti** offre quattro destinazioni:

| Scelta | Effetto |
|---|---|
| Aggiorna il profilo corrente | Le combinazioni diventano attive **subito**, senza riavviare |
| Salva come nuovo profilo | Crea un profilo con le modifiche e lo attiva, lasciando intatto quello di partenza |
| Esporta su file | Produce un `.json` da importare su un'altra postazione: solo la mappa dei tasti, nessuna credenziale |
| Esporta la scheda dei tasti | Produce un `.txt` in righe corte, per la lettura continua o la stampa braille |

L'applicazione a caldo è deliberata: una scorciatoia si verifica provandola, e
chiedere un riavvio a ogni tentativo renderebbe la configurazione impraticabile.

## Pulsanti della cuffia

*Impostazioni → Cuffia*

Con una cuffia USB da ufficio l'operatore risponde e chiude dal pulsante della
cuffia, senza cercare la tastiera, anche con BlindPhone in secondo piano. Ogni
pulsante diventa uno dei comandi del catalogo dei tasti e passa dalla stessa
strada di `F2` e `F3`: stesso effetto, stessi annunci, stessa riga di registro.

| Pulsante | Squilla | In linea | Solo in attesa | A riposo |
|---|---|---|---|---|
| Chiamata (Hook Switch) | Risponde, chi era in linea va in attesa | Chiude | Riprende | Rifiutato |
| Microfono (Phone Mute) | Rifiutato | Muto o attivo | Muto o attivo | Rifiutato |
| Attesa (Flash) | Risponde | Alterna o mette in attesa | Riprende | Rifiutato |
| Richiamata (Redial) | Rifiutato | Rifiutato | Rifiutato | Richiama l'ultimo numero |

Con la sola chiamata in attesa il pulsante **riprende e non chiude**, a
differenza di `F3`: il pulsante della cuffia si tocca anche per sbaglio, e
chiudere il telefono in faccia a chi aspetta è il danno peggiore che possa fare.
La tabella completa è in `PulsantiDellaCuffiaTests`.

### Le spie non sono solo luci

Squillo, linea e microfono muto si accendono secondo lo stato della postazione. Sulle
cuffie da ufficio la spia della linea è anche lo stato del pulsante: la cuffia si
considera «in linea» finché è accesa, e la pressione successiva manda
«riagganciato». Senza allinearla, una chiamata risposta da tastiera lascerebbe la
cuffia convinta di essere a riposo. Il valore che la cuffia rimanda dopo
l'allineamento è un'eco e non una pressione; un pulsante dichiarato come stato che
torna indietro entro 700 ms è un impulso dichiarato male, e da lì in poi si legge
come impulso. Le regole e i casi sono in `HeadsetSignalInterpreter` e
`SegnaliDellaCuffiaTests`.

A riposo BlindPhone non scrive niente sulla cuffia: può essere in uso da un altro
programma di telefonia.

### Come si parla alla cuffia

Il protocollo è la pagina Telefonia dello standard HID (0x0B), con le spie nella
pagina LED (0x08): è quello che parlano le cuffie da ufficio di qualunque marca e gli
adattatori USB di quelle senza filo. L'accesso è diretto, con `hid.dll` per i
rapporti e CfgMgr32 per l'elenco dei dispositivi e l'avviso di collegamento a caldo.

- **Non `Windows.Devices.HumanInterfaceDevice`.** Richiederebbe un target con la
  versione dell'SDK di Windows, diverso da quello di tutta la soluzione, e la
  proiezione WinRT nel pacchetto; in cambio darebbe un accesso pensato per le
  applicazioni impacchettate, che in un programma desktop funziona solo in parte.
- **Non gli SDK di Jabra o di Poly.** Valgono per una marca sola, chiedono una
  licenza e una libreria nativa da distribuire, e un ente compra le cuffie a gara.
- **Non in esclusiva.** Il canale telefonico lo leggono anche il programma del
  produttore e gli altri programmi di telefonia, e continuano a riceverlo.

Una cuffia si riconosce dal gancio o dal muto della pagina Telefonia, ovunque sia
dichiarato: sulla Sennheiser USB headset il gancio sta dentro la collezione dei
tasti multimediali, e una regola più stretta l'avrebbe scartata.

### Il ripiego sul tasto Play e pausa

Per le cuffie che non hanno i pulsanti telefonici. È **spento di partenza**: il
tasto si prende con `RegisterHotKey` solo mentre una chiamata squilla o è in corso,
e in quel tempo non arriva ai lettori multimediali, da qualunque tastiera venga
premuto. Torna a loro appena la postazione è a riposo.

## Guadagno del microfono

*Impostazioni → Audio → Guadagno del microfono*, subito sotto la scelta del microfono.

Un cursore in **decibel, da −12 a +18**, che parte da **0**: la voce passa com'è, e una
postazione che si aggiorna non cambia suono finché nessuno lo tocca. Freccia su o giù
sposta di 1 dB, Pagina su e giù di 6 — ogni 6 dB la voce raddoppia.

- **Vale mentre lo si sposta**, anche sulla chiamata in corso: si chiede
  all'interlocutore se sente meglio, si sposta, si richiede. Chiudendo senza salvare
  torna il valore salvato.
- **Agisce solo sulla voce che BlindPhone trasmette**, in testa all'elaborazione: non
  tocca il livello del microfono di Windows, né le altre applicazioni. Sopra 0 dB si
  accende il limitatore a −1 dBFS, così un'esclamazione non gracchia.
- **Non migliora il rapporto fra voce e rumore**: alza anche il fruscio e la stanza. Con il
  controllo automatico del livello acceso conta poco, perché il livello finale lo
  decide lui.
- **Il livello del microfono in Windows si legge, non si scrive.** Se è silenziato o sotto
  il 50 %, il commento sotto il cursore lo dice, perché è la causa più frequente di «mi
  sentono piano» e va corretta lì. Il rapporto diagnostico riporta guadagno e livello di
  Windows accanto al microfono.

Il campo `volume` della via del microfono nel file di configurazione è ignorato, e lo è
sempre stato: il guadagno è `microphoneProcessing.gainDb`. Analisi e decisioni in
[docs/ANALISI-GUADAGNO-MICROFONO.md](docs/ANALISI-GUADAGNO-MICROFONO.md).

## Elaborazione del microfono

*Impostazioni → Audio → Elaborazione del microfono*, sotto il guadagno del microfono.

Due correzioni automatiche della voce che si trasmette, **spente di partenza**:

| Controllo | Che cosa fa |
|---|---|
| **Controllo automatico del livello (AGC)** | Porta la voce verso un livello costante, −20 dBFS di valore efficace: alza chi parla piano, abbassa chi parla forte. Nelle pause il guadagno resta fermo, quindi non alza il rumore di fondo. Guadagno massimo 24 dB, e un limitatore a −1 dBFS in coda contro la saturazione |
| **Riduzione del rumore ambientale** | Quattro scelte: spenta, **leggera**, **media**, **forte**. Attenua il rumore costante — ventole, ronzii, aria condizionata |

Valgono **subito, anche sulla chiamata in corso**: chi sente il rumore se ne accorge
parlando, e deve poter verificare l'effetto senza aspettare la chiamata dopo. Il
valore fa parte della sezione Audio del pacchetto di configurazione, quindi un
reparto che ha trovato il livello giusto lo distribuisce con i dispositivi. Il
rapporto diagnostico riporta, per la chiamata, quale elaborazione era attiva e
quanto ritardo aggiungeva.

### Da dove viene, e che cosa si può promettere

Non c'è codice scritto da zero e non c'è una dipendenza nuova: gli effetti sono quelli
di `NAudio.Effects`, già nel pacchetto NAudio 3.1 che il prodotto usa per WASAPI.
SIPSorcery non offre niente del genere — la sola «AGC» che contiene appartiene al
decodificatore G.729 e non tocca il microfono. La catena è, nell'ordine, guadagno
manuale, riduzione del rumore, controllo del livello, limitatore, e lavora sulla voce già alla frequenza
del codec, a pacchetti da 20 ms.

Misurato su segnali di prova — voce sintetica con pause, rumore bianco, rosa e ronzio —
a 8 e 16 kHz:

| Livello | Rumore fra una parola e l'altra | Livello della voce |
|---|---|---|
| Leggera | da −6 a −14 dB | da −0,3 a −0,8 dB |
| Media | da −8 a −18 dB | da −0,4 a −1,0 dB |
| Forte | da −11 a −20 dB | da −0,6 a −1,3 dB; sul rumore bianco il rapporto segnale/rumore peggiora |

Sono misure su segnali sintetici: dicono da dove partire, non come suona una voce vera.

**La riduzione agisce soprattutto fra una parola e l'altra.** Mentre si parla il rumore
resta, e ai livelli alti la voce suona meno naturale: per questo «forte» non è presentato
come il migliore, ma come quello per ambienti molto rumorosi. La scelta si fa
ascoltando — è l'interlocutore a giudicarla — e le misure dicono solo da dove partire.

**Costo:** la riduzione del rumore aggiunge circa **16 ms** alla voce trasmessa (un frame
di analisi: 128 campioni a 8 kHz, 256 a 16 kHz; il valore predefinito della libreria,
512, ne darebbe 64 a 8 kHz), il controllo del livello circa 2 ms per il limitatore. La
catena completa costa circa 0,05 ms per pacchetto da 20 ms.

**Se qualcosa va storto la voce passa lo stesso.** Un'eccezione, o valori non validi
prodotti dall'elaborazione, la escludono per quella chiamata e la voce prosegue non
elaborata; il registro lo riporta una volta sola.

**Cosa non c'è:** la cancellazione dell'eco acustica (AEC), che serve in viva-voce e non
con la cuffia. NAudio 3.1 la espone solo come richiesta a Windows — modalità
«comunicazioni» e controllo dell'eco dell'endpoint in `NAudio.Wasapi` — che la fornisce
se il driver del dispositivo la prevede: non è un algoritmo che il prodotto possa
garantire, e per questo non è stata inserita fra i controlli.

## Regolazione del buffer audio

*Impostazioni → Audio → Regolazione del buffer audio*

Il valore giusto dipende dalla rete e **non è determinabile in anticipo**: la
configurazione che funziona su rete locale cablata produce interruzioni su Wi-Fi.

| Parametro | Predefinito | Effetto |
|---|---|---|
| **Cuscinetto (jitter)** | 100 ms | Audio accumulato prima di iniziare. Più alto assorbe le irregolarità della rete, ma aggiunge ritardo alla voce |
| **Latenza dispositivo** | 100 ms | Sotto i 50 ms alcune cuffie USB producono scatti a prescindere dalla rete |
| **Capienza massima** | 500 ms | Oltre questa soglia i pacchetti in eccesso vengono scartati, per evitare che il ritardo cresca progressivamente |
| **Durata pacchetti** | 20 ms | Standard della telefonia IP: da cambiare solo se il centralino lo richiede |

Tre preimpostazioni coprono la quasi totalità dei casi: **rete locale** (50 ms),
**prudente** (100 ms), **rete disturbata** (200 ms).

Il compromesso da capire: oltre **150 ms di ritardo complessivo** si comincia a
sovrapporsi all'interlocutore. Su un posto operatore che gestisce centinaia di
chiamate al giorno è un costo concreto, quindi conviene alzare il cuscinetto solo
quanto serve a far scendere a zero il contatore degli svuotamenti.

### Regolare sui numeri, non a orecchio

```bash
dotnet run --project tools/BlindPhone.Diagnostics -- chiamata 200
```

Riporta, secondo per secondo, quanto audio c'è in coda e quante volte il buffer si
è svuotato, e a fine chiamata suggerisce il valore successivo da provare:

| Svuotamenti in 40 s | Lettura |
|---|---|
| 0 | Nessuna interruzione. Si può provare a ridurre per guadagnare prontezza |
| 1-4 | Cuscinetto quasi sufficiente: +50 ms |
| 5-29 | Troppo basso per questa rete: raddoppiare |
| 30+ | Non è la dimensione del buffer: i pacchetti non arrivano con regolarità, verificare la rete |

## Diagnostica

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

## Licenza

**GPL-3.0-only.** Il testo integrale è in [LICENSE](LICENSE), ed è quello che fa fede.

Copyright © 2026 Stefano Curti. Il programma è distribuito **senza alcuna garanzia**,
nei limiti consentiti dalla legge: vedi le sezioni 15 e 16 della licenza.

### Autore e contatti

**Stefano Curti** — [curti92@live.it](mailto:curti92@live.it)

È l'indirizzo per segnalare un problema, proporre una modifica o chiedere informazioni,
anche da parte di un ente che valuta il prodotto. Chi scrive per un guasto non alleghi
il pacchetto per l'assistenza senza il permesso dell'ente: contiene i registri, con i
numeri chiamati e chiamanti.

Gli stessi dati stanno nelle proprietà dei binari ([Directory.Build.props](Directory.Build.props)),
nell'elenco delle app installate di Windows ([installer/BlindPhone.wxs](installer/BlindPhone.wxs)),
nel catalogo del riuso ([publiccode.yml](publiccode.yml)) e nella guida in linea,
argomento «Licenza e autore».

La scelta ha conseguenze concrete, ed è il motivo per cui è dichiarata qui e non
lasciata implicita: incide sullo stack SIP — [SIPSorcery](https://github.com/sipsorcery-org/sipsorcery)
è MIT, quindi compatibile e riusabile senza vincoli aggiuntivi — e sulla risposta alla
valutazione comparativa dell'art. 68 CAD, che nelle gare della PA arriva sempre. Vedi
[CONFORMITA-PA-ITALIANA.md §3.2](docs/CONFORMITA-PA-ITALIANA.md).

**Che cosa comporta per chi riusa il programma.** La GPL-3.0 consente di usarlo,
studiarlo, modificarlo e ridistribuirlo, a una condizione: chi distribuisce una
versione modificata deve rilasciarne il sorgente con la stessa licenza. È la clausola
che rende il software effettivamente riusabile da un'altra amministrazione ai sensi
dell'art. 69 CAD, invece che soltanto visibile.

**Il client controller di NVDA è LGPL-2.1**, e sta in [lib/nvda/](lib/nvda) con il
proprio testo di licenza accanto. Le due licenze convivono: la LGPL-2.1 permette
espressamente di usare la libreria dentro un programma licenziato GPL, e la libreria
resta sotto la propria licenza.

La dichiarazione per il catalogo del riuso è in [publiccode.yml](publiccode.yml), alla
voce `legal.license`.
