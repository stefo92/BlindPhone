# Pacchetto di installazione

Come si costruisce il pacchetto `.msi` di BlindPhone, che cosa fa quando viene
eseguito, e come distribuirlo su più postazioni.

---

## 1. Costruirlo

```powershell
powershell -ExecutionPolicy Bypass -File tools\crea-installatore.ps1
```

Servono l'SDK .NET 10 e WiX 7.0.1, che si installa una volta sola:

```powershell
dotnet tool install --global wix --version 7.0.1
```

Chi ha ancora la 5 usa invece:

```powershell
dotnet tool update --global wix --version 7.0.1
```

```powershell
wix extension add -g -acceptEula wix7 WixToolset.UI.wixext/7.0.1
```

```powershell
wix extension add -g -acceptEula wix7 WixToolset.Util.wixext/7.0.1
```

**WiX 7 ha una quota di manutenzione, e `-acceptEula wix7` ne accetta i termini.**
Dalla serie 6 i pacchetti binari di WiX hanno una quota (Open Source Maintenance
Fee) per chi li usa e genera ricavi, e la 7 non esegue nessun comando, nemmeno
l'elenco delle estensioni, finché i termini non sono accettati: senza, si ferma con
l'errore `WIX7015`. Lo script li accetta da solo, passando `-acceptEula wix7` a
ogni comando di WiX che lancia, e lo scrive a video: **chi lo esegue accetta i
termini**, per sé o per il proprio ente. Che cosa dicono, a chi si applicano e che
cosa si fa se non si vogliono accettare sta in [ANALISI-WIX.md](ANALISI-WIX.md).

Le estensioni 5.0.2, se ci sono, possono restare dove sono: le due versioni
convivono nella cache. Lo script nomina sempre la versione di ciascuna estensione
(`WixToolset.UI.wixext/7.0.1`) perché, senza, WiX sceglie la più alta fra quelle
installate e un tool 5 non troverebbe più le sue.

Lo script pubblica l'applicazione in `artifacts\pubblicazione-<architettura>` e
scrive il pacchetto in `dist\BlindPhone-<versione>-<architettura>.msi`. Circa
**62 MB**, per **170 MB** installati.

Prima di costruire il pacchetto lo script verifica che nella cartella di
pubblicazione non sia finito nulla di personale, e **si ferma** se ne trova. Il
controllo guarda tre cose: nomi di file noti (`settings.json`, `secrets.dat`,
`contacts.db`, `history.db`, `certificati-fidati.json`), estensioni a rischio
(`.log`, `.wav`, `.csv`, `.bak`, `.zip`) e **cartelle intere** — `log\` ed
`errori\`, i cui file hanno nomi generati che nessun elenco potrebbe prevedere.

È bloccante di proposito: un pacchetto distribuito non si richiama indietro, e i
dati di traffico telefonico sono dati personali.

La versione si legge da `Directory.Build.props`, così binari e pacchetto non
possono divergere. Per costruire una versione diversa senza toccare il file:

```powershell
powershell -ExecutionPolicy Bypass -File tools\crea-installatore.ps1 -Versione 1.0.0
```

Con `-SaltaPubblicazione` si riusa la pubblicazione esistente: serve per provare
modifiche al solo `installer\BlindPhone.wxs` senza ricompilare tutto. La
pubblicazione riusata è quella dell'architettura richiesta, che sta in una cartella
propria: così non può capitare di impacchettare binari x64 dentro un pacchetto
dichiarato arm64.

### Due architetture, due pacchetti

Senza `-Architettura` si costruisce per **x64**, che è la postazione normale. Per
Windows on ARM — i portatili con processore Snapdragon, e le macchine virtuali ARM
su Mac Apple Silicon:

```powershell
powershell -ExecutionPolicy Bypass -File tools\crea-installatore.ps1 -Architettura arm64
```

I due pacchetti si distinguono dal nome e **non sono intercambiabili**. Il
pacchetto x64 si installa anche su Windows on ARM, dove l'emulazione lo fa
funzionare: è la via di ripiego, e costa emulazione su un programma che deve stare
dietro all'audio in tempo reale. Il contrario non vale — un pacchetto arm64 su una
postazione x64 viene rifiutato da Windows Installer.

**I due pacchetti possono stare nella stessa cartella degli aggiornamenti**, dalla
1.0.21. Fino alla 1.0.20 chi cercava un aggiornamento guardava il numero di versione e
non l'architettura, e due pacchetti della stessa versione nella stessa cartella si
escludevano a vicenda: serviva una cartella per architettura. Ora ogni postazione
sceglie il pacchetto del processore installato — su `https://` lo chiede alla cartella
con `?per=x64` o `?per=arm64`, su `ftps://` lo riconosce dal nome — e un pacchetto x64
su Windows on ARM continua a ricevere pacchetti x64. Le postazioni ancora alla 1.0.20 o
prima non sanno farlo: se la loro cartella contiene entrambe le architetture, vanno
portate alla 1.0.21 a mano una volta.

Il collegamento diretto a NVDA c'è su entrambe le architetture, e non per caso: il
client controller di NV Access è codice nativo, e un processo arm64 non carica la
copia x64. Le due copie stanno in `lib\nvda\x64\` e `lib\nvda\arm64\`, e la
compilazione ne porta accanto all'eseguibile **una sola**, quella
dell'architettura in costruzione. Chi aggiorna la libreria le aggiorni entrambe:
`lib\nvda\LEGGIMI.md` riporta impronte e versioni, e spiega perché la variante
`arm64ec` del pacchetto di NV Access non è quella che serve.

### Il pacchetto include il motore di esecuzione .NET

È la ragione dei 62 MB, ed è una scelta. Un pacchetto che pretende .NET Desktop
Runtime 10 già installato pesa una decina di megabyte, ma può fermarsi con un
errore di prerequisito — e per chi installa da solo senza vedere lo schermo quel
messaggio è un muro.

Dove il motore di esecuzione è gestito centralmente (SCCM, Intune, criteri di
gruppo) conviene il pacchetto leggero:

```powershell
powershell -ExecutionPolicy Bypass -File tools\crea-installatore.ps1 -Autonomo $false
```

Il file prodotto si chiama `BlindPhone-<versione>-<architettura>-richiede-dotnet.msi`,
e il nome è esplicito apposta: i due pacchetti non vanno confusi in distribuzione.

---

## 2. Che cosa fa

La procedura guidata ha quattro pagine: benvenuto, scelta della cartella,
conferma, esito. Non c'è la pagina del contratto di licenza, ed è una scelta: il
prodotto è GPL-3.0-only e il testo sta in [LICENSE](../LICENSE), ma la GPL non è un
contratto da accettare per installare — non pone condizioni sull'uso, solo sulla
ridistribuzione — e una pagina in meno è una pagina in meno da ascoltare per chi
installa senza vedere lo schermo (vedi §6 per rimetterla comunque).

L'installazione è **per tutti gli utenti della postazione** e richiede quindi
l'elevazione dei privilegi: Windows chiede conferma all'avvio.

| Cosa | Dove |
|---|---|
| Programma | `C:\Program Files\BlindPhone` |
| Collegamento nel menu Start | direttamente fra i programmi, senza cartella |
| Collegamento sul desktop | creato salvo `DESKTOP=0` |
| Candidatura per i link `tel:`, `sip:`, `sips:`, `callto:` | Registro di sistema, vedi §7 |
| Editore, contatto e licenza | Nell'elenco delle app installate: Stefano Curti, curti92@live.it, GPL-3.0-only |
| Dati dell'operatore | `%APPDATA%\BlindPhone` (per utente) |

Nella cartella dei dati l'applicazione crea, alla prima esecuzione e poi via via che
servono:

| File o cartella | Contenuto |
|---|---|
| `settings.json` | Configurazione, **senza segreti**: esportabile e condivisibile |
| `secrets.dat` | Password SIP di ogni account e Client Secret, cifrati con DPAPI |
| `hotkeys.json` | Profili dei tasti rapidi |
| `contacts.db` | Rubrica, **cifrata** (SQLCipher) |
| `history.db` | Ultime chiamate, **cifrate** |
| `certificati-fidati.json` | Certificati del centralino approvati dall'operatore |
| `log\` | Registri diagnostici, conservati per i giorni impostati |
| `errori\` | Rapporti degli errori gravi, in attesa di essere segnalati |
| `telemetria.json` | Solo con le statistiche d'uso accese: l'identificativo anonimo e gli eventi non ancora partiti (§11) |

`certificati-fidati.json` sta **fuori** da `settings.json` di proposito: quel file è
documentato come esportabile fra postazioni, e una decisione di fiducia su un
certificato che viaggiasse con la configurazione verrebbe applicata su macchine il cui
operatore non l'ha mai presa.

Sull'ultima pagina una casella già spuntata avvia BlindPhone alla chiusura della
procedura. Il programma parte con l'utenza dell'operatore e non con quella
amministrativa usata per installare: senza questo accorgimento leggerebbe e
scriverebbe la configurazione nel profilo sbagliato.

### I dati dell'operatore non vengono mai toccati

`%APPDATA%\BlindPhone` non è dichiarato da nessuna parte in `BlindPhone.wxs`, e la
cosa è voluta. L'installatore di Windows rimuove ciò che ha scritto: non
dichiarare quella cartella significa che **né un aggiornamento né una
disinstallazione possono cancellare la rubrica dell'operatore**, le sue
impostazioni o i registri diagnostici.

Vale per l'intera cartella e non per l'elenco di file del paragrafo precedente: ogni
file che l'applicazione crea lì dentro in futuro è protetto dalla stessa regola,
senza che serva ricordarsi di aggiungerlo da qualche parte.

Per rimuoverli davvero va cancellata a mano.

---

## 2-bis. Che cosa cambia aggiornando da una versione precedente

La configurazione viene **migrata alla lettura**, al primo avvio dopo
l'aggiornamento, senza che nessuno debba aprire le impostazioni.

| Da | A | Effetto |
|---|---|---|
| Schema 1 | Schema 2 | L'account SIP diventa il primo di un elenco. **La password non si perde**: il primo account conserva la chiave storica nel deposito protetto |
| Schema 2 | Schema 3 | Il registro passa a «tutto» e la modalità debug si accende, per la durata della beta |

Il secondo passaggio avviene **una volta sola**. Chi abbassa poi il dettaglio dal
pannello se lo tiene abbassato: la migrazione non è una preferenza che torna da sola
a ogni avvio, ed è quello che permette di installare la beta anche dove la policy di
conservazione dei dati è stretta.

> **Da sapere prima di distribuire la beta a più postazioni.** Con il registro su
> «tutto» il file cresce di decine di megabyte per turno e riporta i numeri chiamati e
> chiamanti per intero. Su una distribuzione ampia conviene decidere in anticipo i
> giorni di conservazione — *Impostazioni → Diagnostica* — e allinearli alla policy
> dell'ente invece di lasciare il predefinito di 14 giorni.

### Aggiornando alla 1.0.17

Tre comportamenti cambiano, e sono tre protezioni che prima non c'erano. Chi
amministra deve conoscerli **prima** di distribuire, perché una postazione può
smettere di fare qualcosa che prima faceva.

| Cosa cambia | Effetto su una postazione in servizio | Che fare |
|---|---|---|
| **Gli aggiornamenti devono essere firmati** | Se nella cartella del server non c'è il file `.msi.sig`, l'aggiornamento automatico viene rifiutato e annunciato | Pubblicare i tre file prodotti da `tools\crea-installatore.ps1` (§10) |
| **`ftp://` e `http://` in chiaro vengono rifiutati** | Prima era un avviso nel registro; ora il controllo degli aggiornamenti non parte | Passare il server a `ftps://` o `https://` |
| **La cartella del provisioning deve essere protetta** | Un `.bpcfg` in `%ProgramData%\BlindPhone` con i permessi ereditati viene ignorato | L'installatore protegge la cartella da sé; per il file copiato a mano vedi §8 |

Le credenziali già inserite **non vanno reinserite**: al primo avvio vengono legate
al server configurato in quel momento, e da lì in poi un cambio di server le richiede
di nuovo. Vale per la password SIP, il Client Secret dell'API, la password del server
degli aggiornamenti e quella del server della rubrica.

> `secrets.dat` viene riscritto in un formato nuovo. Una versione precedente alla
> 1.0.17 non lo sa leggere: tornando indietro, le credenziali vanno reinserite una
> volta. Gli archivi cifrati non sono interessati.

---

## 3. Aggiornare

Si installa la versione nuova sopra la vecchia: la sostituisce da sola, senza
disinstallare prima e senza lasciare due voci nell'elenco delle app installate.
Reinstallare la stessa versione — cosa che capita durante le prove sul campo —
funziona allo stesso modo.

Installare una versione **più vecchia** di quella presente viene invece rifiutato
con un messaggio esplicito. Per farlo va disinstallata prima quella corrente.

### Aggiornamento automatico dalla cartella del server

BlindPhone sa cercare da sé una versione nuova in una cartella remota, e tre cose
vanno sapute prima di contare su quella via:

- **La cartella predefinita è quella dei download del portale**,
  `https://blindphone.curti.cloud/download/`. Su `https://` la cartella deve
  rispondere a `?per=x64` e `?per=arm64` con un rimando (`302`) al pacchetto più
  recente per quel processore, come fa il portale; su `ftps://` basta la cartella,
  di cui si legge l'elenco.
- **Il server deve essere su `ftps://` o `https://`.** Su `ftp://` e `http://` in
  chiaro il controllo viene rifiutato, non segnalato: chi sta sul percorso di rete
  vedrebbe la password e potrebbe sostituire il pacchetto con un altro programma.
- **Nella cartella vanno tre file per versione**, non due: il `.msi`, il `.txt` delle
  novità e il `.msi.sig` con la firma. Li produce
  `tools\crea-installatore.ps1`; senza il `.sig` l'aggiornamento viene rifiutato.
- **La copia installata deve portare la chiave pubblica di firma.** Se non la porta
  lo dice all'operatore e non installa niente da sé.

Il §10 spiega come si generano le chiavi e come si firma.

---

## 4. Distribuire su più postazioni

Installazione senza alcuna interazione:

```powershell
msiexec /i BlindPhone-0.1.0-x64.msi /qn
```

Senza collegamento sul desktop:

```powershell
msiexec /i BlindPhone-0.1.0-x64.msi /qn DESKTOP=0
```

In una cartella diversa:

```powershell
msiexec /i BlindPhone-0.1.0-x64.msi /qn INSTALLFOLDER="D:\Applicazioni\BlindPhone"
```

Con registro dell'installazione, da allegare a una segnalazione:

```powershell
msiexec /i BlindPhone-0.1.0-x64.msi /qn /l*v %TEMP%\blindphone-install.log
```

Disinstallazione senza interazione:

```powershell
msiexec /x BlindPhone-0.1.0-x64.msi /qn
```

Il pacchetto è distribuibile per criteri di gruppo (assegnazione al computer) e
tramite Intune o SCCM senza confezionamento aggiuntivo.

### Verificare un pacchetto senza installarlo

L'installazione amministrativa estrae tutti i file in una cartella senza toccare
il sistema, il registro o l'elenco delle app installate:

```powershell
msiexec /a BlindPhone-0.1.0-x64.msi /qn TARGETDIR=%TEMP%\verifica
```

È il modo per controllare il contenuto di un pacchetto, o per far provare
l'applicazione a qualcuno che non ha i privilegi di amministratore.

### Rubrica dalla directory o da Outlook

Il pacchetto non installa niente in più per queste due provenienze, ma la postazione
deve offrire alcune cose che il pacchetto non può portare con sé.

| Provenienza | Che cosa serve sulla postazione |
|---|---|
| **Directory con LDAPS** | Il certificato del server (o dell'autorità di certificazione dell'ente) fra quelli attendibili di Windows. Sulle postazioni nel dominio con Servizi certificati di Active Directory c'è già; altrimenti va distribuito per criteri di gruppo. Senza, il collegamento fallisce con «il server non risponde in modo protetto» |
| **Directory con StartTLS** | Lo stesso certificato, e la porta 389 aperta verso il server |
| **Utenza di Windows** | Postazione nel dominio e operatore che accede con un'utenza di dominio: è Kerberos a presentarlo alla directory, senza password da conservare |
| **Utenza dedicata** | Un'utenza di sola lettura sulla directory. La password si inserisce dalle impostazioni e resta nel deposito protetto di quel profilo, legata al server |
| **Contatti di Outlook** | Outlook classico (Microsoft 365 Apps o Office 2016 e successivi) con un profilo configurato per l'operatore. L'architettura non conta: BlindPhone a 64 bit legge anche un Outlook a 32 bit. Il nuovo Outlook non basta, perché non si lascia leggere da altri programmi |

Porte in uscita verso il server della directory: **636** per LDAPS, **389** per
StartTLS. La scelta «in chiaro» esiste per le directory che non offrono altro, ma
manda sulla rete nomi, numeri e — con un'utenza dedicata — la sua password: in
un ente che deve dimostrare la cifratura dei dati personali in transito non va
usata.

BlindPhone e Outlook devono girare **con gli stessi privilegi**: se Outlook è
aperto come amministratore e BlindPhone no, Windows non li lascia parlare e la
lettura fallisce con un invito a riaprire Outlook normalmente.

---

## 5. Accessibilità della procedura

Le finestre della procedura sono quelle standard dell'installatore di Windows:
NVDA e JAWS le leggono, il percorso con Tab e Invio funziona, e le pagine sono
quattro invece delle sei abituali.

Resta un limite che non dipende da noi: **l'installatore di Windows non annuncia
da solo il testo di una pagina al cambio di pagina.** Chi installa sente il
pulsante su cui arriva il focus, non il paragrafo che lo precede, e per leggerlo
deve usare il cursore di lettura dello screen reader. È una differenza rispetto a
BlindPhone stesso, dove ogni passaggio parla da solo.

Dove questo è un problema, le due vie che lo evitano del tutto sono
l'installazione senza interazione del §4 e l'estrazione amministrativa qui sopra.

---

## 6. Modifiche ricorrenti

### Rimettere la pagina del contratto di licenza

Servono un file RTF con il testo e due modifiche a `installer\BlindPhone.wxs`:
togliere le due righe `Publish` che saltano `LicenseAgreementDlg`, e aggiungere

```xml
<WixVariable Id="WixUILicenseRtf" Value="percorso\licenza.rtf" />
```

Il testo c'è già ed è quello di [LICENSE](../LICENSE), la GPL-3.0: va convertito in
RTF, perché WiX non accetta il testo semplice. Vale la pena ricordare che la pagina
non è obbligatoria — la GPL non chiede che l'utente accetti nulla per installare — e
che aggiungerla significa una pagina in più da ascoltare.

### Cambiare la grafica

Striscia superiore e riquadro laterale si rigenerano dall'immagine sorgente
vettoriale [`assets/BlindPhoneLogo.svg`](../assets/BlindPhoneLogo.svg) insieme
all'icona dell'applicazione:

```powershell
powershell -ExecutionPolicy Bypass -File tools\genera-icona.ps1
```

Produce `src\BlindPhone.App\blindphone.ico` a sette risoluzioni e le due immagini
in `installer\`. Va rieseguito solo se cambia l'immagine di partenza. Lo SVG viene
convertito con Microsoft Edge senza finestra, quindi sulla macchina serve Edge; con
`-Sorgente` si può indicare in alternativa un PNG quadrato.

### Aggiungere una regola del firewall

Non c'è, di proposito: alla prima chiamata è Windows a chiedere l'autorizzazione,
e una regola creata in silenzio dall'installatore è una decisione di sicurezza
presa al posto di chi amministra la rete. Dove serve prepararla in anticipo si usa
l'estensione `WixToolset.Firewall.wixext`.

Le porte da aprire dipendono dal trasporto configurato: UDP o TCP 5060 per la
segnalazione in chiaro, **TCP 5061 per quella su TLS**, più l'intervallo RTP che il
centralino richiede. BlindPhone apre le connessioni verso il centralino e non ne
accetta di entranti sul canale TLS, quindi in uscita basta permettere l'eseguibile.
Per le postazioni in lavoro agile vedi il §7-bis.

### Preparare una postazione senza toccarla

Vedi il §8, che è la via completa.

---

## 7. Link di chiamata: `tel:`, `sip:` e `callto:`

Nei gestionali, nelle pagine web e nei messaggi di posta i numeri possono essere
link. BlindPhone li gestisce, con una regola che non ha eccezioni: **il link non
compone mai da solo**. Il numero va nel campo di composizione, la finestra viene
portata davanti e la voce lo legge — «Numero da link: zero sei, uno due, …
Premi Invio per chiamare» — e la chiamata parte quando l'operatore preme Invio.

È una regola di sicurezza. Chiunque può scrivere una pagina con un link di
chiamata, e una pagina può far aprire un link senza che nessuno lo clicchi: se il
link componesse, una pagina web potrebbe far partire telefonate dal centralino
dell'ente.

### Che cosa registra l'installatore

| Cosa | Dove |
|---|---|
| ProgID `BlindPhone.LinkChiamata`, con il comando `BlindPhone.App.exe "%1"` | `HKLM\SOFTWARE\Classes\BlindPhone.LinkChiamata` |
| Capacità: `tel`, `sip`, `sips`, `callto` | `HKLM\SOFTWARE\BlindPhone\Capabilities\URLAssociations` |
| Voce nelle App predefinite | `HKLM\SOFTWARE\RegisteredApplications`, valore `BlindPhone` |
| Chiave dello schema, **solo se manca** | `HKLM\SOFTWARE\Classes\tel`, `sip`, `sips`, `callto` |

BlindPhone si **candida**, non si impone: Windows 10 e 11 non permettono a un
programma di diventare da solo il gestore predefinito di un tipo di link, e la
scelta resta all'operatore o a chi amministra la postazione (paragrafi seguenti).

La chiave dello schema (`HKLM\SOFTWARE\Classes\tel` e le altre) serve a Windows per
riconoscere `tel:` come un tipo di link. Su quasi tutte le postazioni esiste già,
creata da Teams, da Collegamento al telefono o dal softphone usato prima, e in quel
caso **non viene toccata**. Dove manca, l'installatore la crea senza alcun comando
dentro — nessuno diventa predefinito per il solo fatto di essere stato installato —
e la marca con un valore `BlindPhone` per riconoscerla agli aggiornamenti.

### Che cosa succede quando l'operatore clicca un link

1. Windows avvia `BlindPhone.App.exe` con il link sulla riga di comando.
2. Se BlindPhone è già acceso, ed è il caso normale, il nuovo avvio consegna il link
   alla copia aperta ed esce: non si apre una seconda finestra. Il passaggio avviene
   su una pipe con nome **propria della sessione di Windows e dell'utente**, quindi su
   un terminal server il link cliccato da un operatore non arriva mai a un altro.
3. La copia aperta interpreta il link, porta la finestra davanti, mette il numero
   nel campo di composizione e lo annuncia, dicendo che cosa farà Invio in quel
   momento.

Con una chiamata in corso **nessuno viene messo in attesa**: il numero resta nel
campo e l'annuncio dice come procedere. Durante un trasferimento il numero diventa
la destinazione, come se fosse stato digitato. In pausa, e in modalità semplificata
mentre squilla una chiamata, il link non entra nel campo e la voce lo spiega.

Vengono **rifiutati**, con l'annuncio del motivo: i codici di servizio del centralino
(asterisco e cancelletto, con cui si attivano per esempio le deviazioni), i caratteri
di controllo e le codifiche malformate, i numeri con lettere, i numeri locali
dichiarati di un altro paese. Dei link `sip:` si tengono utente e dominio: le
intestazioni dopo il `?` e i parametri come `maddr` o `transport` si ignorano,
perché deciderebbero al posto della configurazione dell'account dove e come far
passare la chiamata. Un indirizzo verso il proprio centralino si riduce al solo
numero, e un numero italiano in forma internazionale torna nazionale: `+39 06 1234`
diventa `06 1234`.

### Come lo sceglie l'operatore

Su Windows 11: **Impostazioni** (Windows+I), **App**, **App predefinite**. Nella
casella di ricerca delle applicazioni si scrive *BlindPhone* e si apre la sua
pagina: compaiono le voci `TEL`, `SIP`, `SIPS` e `CALLTO`, e su ciascuna si sceglie
BlindPhone. In fondo alla pagina App predefinite c'è anche la scelta **per tipo di
collegamento**, che elenca i tipi uno per uno: lì si cercano `TEL`, `SIP`, `SIPS` e
`CALLTO`.

Su Windows 10 il percorso è **Impostazioni**, **App**, **App predefinite**,
**Scegli le app predefinite per protocollo**.

C'è anche la strada più breve: al primo clic su un link `tel:` Windows chiede con
quale programma aprirlo, se nessuno è stato scelto, e BlindPhone è fra quelli
proposti. Si sceglie BlindPhone e si conferma che la scelta valga sempre, non una
volta sola.

I browser chiedono conferma prima di aprire un programma esterno, una volta per
sito. Edge e Chrome offrono la casella *Consenti sempre*; chi amministra può
evitare la domanda per i soli indirizzi del gestionale con il criterio
`AutoLaunchProtocolsFromOrigins`, che esiste con lo stesso nome in entrambi:

```json
[{ "protocol": "tel", "allowed_origins": ["https://gestionale.ente.example.it"] }]
```

È un permesso che si può concedere a cuor leggero proprio perché il link non
compone: il peggio che una pagina può ottenere è un numero letto ad alta voce.

### Come lo imposta un amministratore

Per tutte le postazioni insieme si usa un **file di associazioni predefinite**. Basta
che contenga le quattro righe che riguardano BlindPhone:

```xml
<?xml version="1.0" encoding="UTF-8"?>
<DefaultAssociations>
  <Association Identifier="tel"    ProgId="BlindPhone.LinkChiamata" ApplicationName="BlindPhone" />
  <Association Identifier="sip"    ProgId="BlindPhone.LinkChiamata" ApplicationName="BlindPhone" />
  <Association Identifier="sips"   ProgId="BlindPhone.LinkChiamata" ApplicationName="BlindPhone" />
  <Association Identifier="callto" ProgId="BlindPhone.LinkChiamata" ApplicationName="BlindPhone" />
</DefaultAssociations>
```

Le strade per distribuirlo sono tre.

- **Criterio di gruppo.** Configurazione computer, Modelli amministrativi,
  Componenti di Windows, Esplora file, **Imposta un file di configurazione delle
  associazioni predefinite**: si attiva e si indica il percorso del file, locale o di
  rete (`\\server\deploy\associazioni-blindphone.xml`). Windows lo applica
  all'accesso dell'utente, **a ogni accesso**: una scelta diversa fatta
  dall'operatore torna com'era al successivo. È il comportamento giusto su una
  postazione gestita, e va saputo prima di ricevere la segnalazione «l'ho cambiato e
  si è rimesso da solo».
- **Intune.** Il catalogo delle impostazioni ha la voce *Default Associations
  Configuration*, che vuole lo stesso file codificato in Base64.
- **Immagine di sistema.** `Dism /Online /Import-DefaultAppAssociations:C:\percorso\associazioni-blindphone.xml`
  vale per i profili utente creati **dopo**: chi ha già un profilo sulla postazione
  non ne è toccato.

Il file funziona solo dove BlindPhone è installato: un ProgID che non esiste viene
ignorato, e Windows lascia l'associazione com'era.

### Verificarlo

Dopo l'installazione, da PowerShell:

```powershell
reg query HKLM\SOFTWARE\RegisteredApplications /v BlindPhone
reg query HKLM\SOFTWARE\BlindPhone\Capabilities\URLAssociations
Start-Process "tel:0612345678"
```

L'ultima riga fa esattamente quello che fa il clic su un link: con BlindPhone scelto
come predefinito, il numero arriva nel campo di composizione e la voce lo legge, e
non parte nessuna chiamata. Il registro diagnostico riporta da che schema arrivava
il link e che cosa ne è stato; il numero non c'è, perché un numero preso da una
pratica è un dato personale che il registro non ha bisogno di conservare.

### Che cosa toglie la disinstallazione

Tutto quello che l'installatore ha scritto: il ProgID, le capacità, la voce in
RegisteredApplications e le chiavi degli schemi che aveva creato lui, riconosciute
dalla marca `BlindPhone`. Le chiavi degli schemi che appartenevano già a un altro
programma non sono mai state toccate e restano.

Restano anche, perché non sono dell'installatore, la scelta fatta dall'operatore —
sta nel suo profilo e punta a un ProgID che non esiste più: Windows la tratta come
assente, e al clic successivo chiede di nuovo con che cosa aprire il link — e il
file di associazioni del criterio di gruppo, che va tolto dal criterio.

C'è un solo caso limite, e riguarda la ricerca delle chiavi esistenti: l'installatore
di Windows sa leggere il valore predefinito di una chiave ma non sa chiedere se la
chiave esiste. Un programma che avesse creato `HKLM\SOFTWARE\Classes\tel` senza il
valore predefinito — la convenzione è `URL:tel`, e la seguono tutti quelli
conosciuti — si vedrebbe aggiungere la marca di BlindPhone e, alla disinstallazione,
togliere il valore `URL Protocol`.

## 7-bis. Lavoro agile: postazioni dietro NAT

Da casa la postazione è dietro un router domestico, a volte con una VPN che porta in
ufficio solo il traffico per la rete dell'ente. I due guasti tipici:

- **audio a senso unico**: l'interlocutore sente l'operatore, l'operatore sente
  silenzio. Il centralino manda la voce all'indirizzo privato della postazione;
- **chiamate entranti che smettono di arrivare** qualche minuto dopo l'ultima
  telefonata, con la postazione che risulta registrata. Il router ha chiuso il
  passaggio aperto dalla registrazione.

### Che cosa fa la postazione

| Meccanismo | Comportamento | Va configurato? |
|---|---|---|
| `rport` (RFC 3581) | Ogni richiesta lo porta; il centralino risponde all'indirizzo e alla porta da cui la vede arrivare | No |
| RTP simmetrico | La voce parte e arriva dallo stesso socket | No |
| Segnale di mantenimento | Doppio a capo (RFC 5626) ogni 25 secondi verso il server che ha accettato la registrazione, dentro la connessione su TCP e TLS | Già acceso; si regola per account da 10 a 300 secondi, zero lo spegne |
| VPN parziale | La prima offerta SDP porta l'indirizzo della scheda che raggiunge il centralino, non quello della strada verso Internet | No |
| Server STUN | Interrogato dal socket audio di ogni chiamata, solo se il centralino non è in rete interna | **Sì**, per account. Nessun valore predefinito |
| Indirizzo pubblico nell'SDP | Righe `c=` e `m=` riscritte con quello che vede il server STUN, solo se il NAT c'è davvero | Segue il server STUN |
| ICE (RFC 8445) | Candidati di tutte le schede di rete, tunnel compresi, verificati con il centralino; la voce va sulla coppia che risponde | **Sì**, per account. Spento di partenza |

Il server STUN si indica in *Impostazioni → Account SIP → Server STUN per l'indirizzo
pubblico*, come `stun.ente.it`, `stun.ente.it:3478` o `stun:stun.ente.it`. Le forme
`stuns:` e `turn:` vengono rifiutate: la postazione interroga solo su UDP e non è un
client TURN. Nel pacchetto di configurazione (§8) i campi sono `stunServer`,
`keepAliveSeconds` e `ice` di ciascun account.

**Perché nessun server predefinito.** A ogni chiamata il server STUN riceve
l'indirizzo pubblico della postazione e l'ora: è un dato di traffico. Un server
dell'ente — coturn in modalità solo STUN basta, senza credenziali — lo tiene in casa;
un server pubblico di terzi è una scelta da documentare nel registro dei trattamenti.

**Quando l'indirizzo pubblico non viene usato** anche con il server configurato, e
la scheda Diagnostica dice perché:

- il centralino ha un indirizzo privato, cioè si raggiunge in sede o in VPN;
- il server STUN non risponde entro un secondo e mezzo, o sta in rete privata;
- il centralino e il server STUN si raggiungono da collegamenti diversi (VPN parziale
  con il centralino pubblico raggiunto dal tunnel);
- il server STUN vede la postazione con il suo stesso indirizzo: non c'è NAT.

Il ritardo che lo STUN aggiunge è un viaggio di andata e ritorno verso il server per
le chiamate uscenti; sulle entranti l'interrogazione parte mentre squilla e di solito
è finita quando l'operatore risponde. Con il server muto la chiamata parte con un
secondo e mezzo di ritardo e con l'indirizzo della postazione.

### Porte da aprire

| Dove | Che cosa | Perché |
|---|---|---|
| Firewall dell'ente, verso il centralino | Porta SIP dell'account: UDP o TCP 5060, **TCP 5061 per TLS** | Registrazione e chiamate dall'esterno, se non si usa una VPN |
| Firewall dell'ente, verso il centralino | L'intervallo RTP configurato sul centralino, UDP | La voce. Senza, l'audio non passa in nessuna direzione |
| Server STUN dell'ente | UDP 3478 in ingresso | Le interrogazioni delle postazioni |
| Router di casa | **Niente in ingresso** | Il passaggio lo apre la postazione uscendo, e il segnale di mantenimento lo tiene aperto |
| Postazione | In uscita: porta SIP, intervallo RTP del centralino, UDP 3478 verso il server STUN | Windows chiede l'autorizzazione alla prima chiamata |

**Il SIP ALG del router di casa va spento**, oppure si usa TLS. È la funzione con
cui molti router «correggono» i messaggi SIP su UDP 5060 riscrivendo indirizzi e
porte: lo fanno spesso male, e il risultato è proprio l'audio a senso unico o la
registrazione che cade. Su TLS il router non può leggere i messaggi e non li tocca.

### Che cosa impostare sul centralino

La soluzione più robusta sta dalla parte del centralino, e non chiede nulla alla
postazione: sull'interno usato da casa va attivata la gestione del NAT — rispondere
all'indirizzo e alla porta da cui arrivano le richieste, e mandare la voce da dove
arriva quella della postazione. I nomi cambiano da prodotto a prodotto («NAT», «force
rport», «comedia», «symmetric RTP»). Con quella attiva il server STUN non è nemmeno
necessario; senza, il server STUN risolve i casi dei router domestici comuni.

### ICE (RFC 8445): il centralino raggiunto in VPN

Le regole qui sopra scelgono **un** indirizzo da scrivere nella descrizione di
sessione, e lo deducono da fuori: la scheda che porta al centralino, l'indirizzo
pubblico visto dal server STUN. Ci sono reti in cui la deduzione non basta, e sono
quasi tutte reti con una VPN:

- il concentratore VPN traduce gli indirizzi, e il centralino vede la postazione con
  un indirizzo che la postazione non conosce;
- il centralino scrive nella sua descrizione l'indirizzo pubblico, mentre dal tunnel si
  raggiunge solo quello interno, o il contrario;
- sono accese due VPN, o una VPN e una scheda virtuale, e la scheda «giusta» non è
  quella che il sistema sceglie per arrivare al centralino.

Con ICE la postazione non indovina: annuncia gli indirizzi di **tutte** le schede di
rete accese, tunnel compresi (e l'indirizzo pubblico, se c'è un server STUN), il
centralino fa lo stesso, e le due parti si mandano verifiche STUN autenticate su ogni
coppia. La voce va sulla coppia che risponde.

**Si accende per account**: *Impostazioni → Account SIP → Lavoro agile → Usa ICE per
verificare la strada dell'audio con il centralino*, oppure `"ice": true` nel pacchetto
di configurazione. Va acceso anche sul centralino — i nomi cambiano: «ICE support»,
`ice_support=yes` sugli Asterisk con PJSIP, «ICE» sui profili SIP degli SBC.

| Situazione | Che cosa fa la postazione |
|---|---|
| Chiamata uscente | Offre credenziali e candidati ICE, con `a=ice-options:ice2` e `a=rtcp-mux`. **Controlla** la scelta della coppia (RFC 8445 §6.1.1) |
| Chiamata entrante con ICE nell'offerta | Risponde con ICE. Controlla il centralino, se è un agente completo |
| Centralino `a=ice-lite` | La postazione controlla sempre: un agente lite risponde alle verifiche ma non sceglie |
| Centralino che risponde senza ICE | Ferma le verifiche e usa l'indirizzo della risposta, come senza ICE. Nelle offerte successive della stessa chiamata ICE non si ripropone |
| Chiamata entrante senza ICE nell'offerta | Risponde senza, esattamente come con ICE spento |
| Attesa e ripresa | La voce resta sulla coppia verificata anche se la nuova descrizione del centralino riporta un altro indirizzo |
| Nessuna coppia risponde | Dopo 16 secondi le verifiche si danno per fallite; la voce resta sull'indirizzo della descrizione del centralino e il registro lo dice |

**Perché è spento di partenza.** Accendendolo, le offerte delle chiamate uscenti
portano righe che prima non c'erano, e un centralino che oggi funziona non deve
ricevere nulla di diverso a un aggiornamento: diversi apparati reagiscono male a
`a=candidate` che non si aspettano. Si accende sulle postazioni che ne hanno bisogno,
dopo averlo provato con il centralino.

**Che cosa non fa, per scelta.**

- **Un solo componente.** L'RTCP viaggia sul socket dell'RTP (`a=rtcp-mux`,
  RFC 5761). Con un centralino che non accetta `rtcp-mux` la voce funziona
  ugualmente; i rapporti RTCP partono dal socket dell'RTP verso la porta successiva a
  quella della voce, e qualche centralino li ignora.
- **Niente riavvio di ICE chiesto dal centralino** (credenziali nuove a chiamata in
  corso, RFC 8445 §9): la voce resta sulla coppia già verificata, e il registro lo
  segnala. Serve solo se la rete cambia durante la chiamata.
- **Niente TURN**, vedi sotto. Senza relè, ICE trova la strada se una strada diretta
  esiste: è il caso della VPN, non quello del NAT simmetrico.
- **Niente candidati annunciati a pezzi** (trickle ICE, RFC 8838): tutti i candidati
  sono già nell'offerta o nella risposta.

L'agente ICE è quello di SIPSorcery 10.0.17, lo stesso delle sue sessioni WebRTC,
collegato alla sessione SIP del posto operatore. Il ruolo nelle verifiche si imposta
con un accesso a una proprietà che la libreria riserva a sé: la versione della
libreria è fissata, e una prova automatica fallisce se un aggiornamento la toglie.

### Quando serve TURN, e perché non c'è

Il server STUN funziona con i router che assegnano a un socket la **stessa porta
pubblica qualunque sia la destinazione**, che sono la grande maggioranza dei router
domestici. Non basta con:

- il **NAT simmetrico**, che cambia porta per ogni destinazione: lo usano alcuni
  operatori mobili e alcune reti di alberghi e di ospiti. La porta che vede il server
  STUN non è quella che vedrà il centralino;
- le reti che **bloccano UDP** in uscita e lasciano passare solo HTTPS.

In questi casi serve un relè: TURN (RFC 8656), oppure — meglio, per un ente — un SBC
in DMZ o la gestione del NAT sul centralino, che fanno da relè senza chiedere nulla
alle postazioni. BlindPhone **non include un client TURN**, per due ragioni:

1. il client TURN della libreria parla con il relè solo su UDP: copre il NAT simmetrico
   ma non le reti che bloccano UDP, cioè il caso in cui TURN serve di più. Gestisce un
   solo permesso per volta;
2. richiederebbe un server TURN dell'ente con credenziali da distribuire, per un caso
   che un SBC o la gestione del NAT sul centralino risolvono per tutte le postazioni
   insieme.

ICE invece c'è (vedi sopra): con un relè diventerebbe il modo di usarlo, perché il
candidato del relè è uno dei candidati da verificare.

Servirebbe, per farlo bene: un client TURN su TCP e TLS (porta 443), i permessi
rinnovati per l'indirizzo della voce che il centralino comunica nella risposta, e una
prova su un centralino reale. Se una rete dell'ente lo richiede, è un lavoro a sé.

### Come si verifica

- *Impostazioni → Diagnostica*: righe «NAT fra postazione e centralino», «Indirizzo
  pubblico scoperto», «Server STUN», «Segnale di mantenimento», «ICE» e, durante una
  chiamata, «Candidati ICE annunciati», «Indirizzo annunciato per l'audio» e «Verso
  dell'audio». Con ICE acceso la riga «ICE» dice a che punto sono le verifiche, chi
  sceglie la coppia e, a coppia scelta, a quale indirizzo del centralino va la voce.
- Nel registro, a ogni passaggio delle verifiche, una riga «Chiamata …: ICE, …» con lo
  stesso testo. Con il dettaglio del registro su «tutto» compaiono anche le singole
  verifiche STUN della libreria.
- `blindphone-diag nat` dalla postazione: si registra, dice se il NAT c'è, interroga il
  server STUN e dice che cosa la postazione annuncerebbe in una chiamata.
- Durante una chiamata con l'audio a senso unico, dopo sei secondi BlindPhone lo dice a
  voce all'operatore. Il registro riporta pacchetti partiti, tempo e indirizzo
  annunciato.

### Che cosa cambia aggiornando

Il segnale di mantenimento si accende da solo, anche sulle postazioni in sede: quattro
byte ogni 25 secondi verso il centralino a cui la postazione è già registrata, che i
centralini ignorano. La prima offerta SDP delle chiamate uscenti usa l'indirizzo della
scheda che raggiunge il centralino: con una sola scheda di rete è lo stesso di prima.
Il server STUN resta vuoto finché qualcuno non lo indica, e ICE resta spento finché
qualcuno non lo accende: nessuna descrizione di sessione cambia per chi aggiorna.

---

## 7-ter. Attesa su occupato: che cosa preparare

Il centralino in uso non mette in coda le chiamate verso un interno occupato: senza
questa funzione, a un collega occupato l'operatore non riesce a passare nessuno. Con
la funzione attiva il cliente resta in attesa con musica e messaggio e passa al
collega appena si libera. L'analisi completa, con le decisioni prese, è in
[ANALISI-ATTESA-SU-OCCUPATO.md](ANALISI-ATTESA-SU-OCCUPATO.md).

**Di partenza è spenta.** Una postazione aggiornata si comporta come prima finché il
tecnico non sceglie una modalità in Impostazioni, scheda «Attesa su occupato». Tutto
si salva in `settings.json`, nella sezione `colleagueWait`; la password dell'interno
d'appoggio va nell'archivio cifrato dei segreti, legata al server dell'account come
quelle degli account. Chi blocca la sezione `Calls` con il criterio di postazione
blocca anche questa scheda.

### Le modalità

| Modalità | Dove aspetta il cliente | Che cosa serve |
|---|---|---|
| **Sulla linea dell'operatore** | Sulla postazione, con la musica di BlindPhone | Niente sul centralino. Le linee della postazione restano occupate mentre i clienti aspettano |
| **Su un interno d'appoggio** | Su un secondo interno che BlindPhone registra accanto a quello dell'operatore | Un interno in più sul centralino, solo per l'attesa (vedi sotto) |
| **Al centralino** | Nella coda su occupato del centralino | Un centralino che la offra, e il suo codice da comporre davanti all'interno |
| **Automatica** | Sull'interno d'appoggio quando è registrato, altrimenti sulla linea dell'operatore | Come «Su un interno d'appoggio»; senza interno, come «Sulla linea» |

### L'interno d'appoggio

- Va creato sul centralino come un interno qualunque, **uno per postazione**, con
  almeno 14 chiamate contemporanee ammesse se si vuole arrivare al massimo di clienti
  in attesa.
- BlindPhone lo registra sullo stesso server dell'account in uso, con lo stesso
  trasporto e lo stesso proxy: nella scheda si scrivono soltanto interno, nome per
  l'autenticazione se diverso, password e porta locale.
- **La porta locale deve essere diversa** da quella dell'account dell'operatore; zero
  la lascia scegliere al sistema. Se la rete della postazione filtra le porte, va
  aperta anche questa.
- L'interno d'appoggio non apre né microfono né cuffia, non riceve la segreteria e
  non compare all'operatore: chiamate inattese verso di lui vengono chiuse.
- I clienti tornano all'operatore con un trasferimento verso il suo interno, a cui la
  postazione risponde da sola: **l'interno dell'operatore deve poter ricevere un
  trasferimento dall'interno d'appoggio** anche quando ha già una chiamata in corso.

### Come si accorge che il collega si è liberato

Con lo stato degli interni dal centralino (BLF), dove c'è; altrimenti richiamando il
collega in silenzio a intervalli e ascoltando l'esito: risposta SIP 486 o 600, oppure
il tono di occupato a 425 Hz quando il centralino risponde comunque e fa sentire il
tono. Codici e cadenze si cambiano nel gruppo «Avanzate» della scheda, se il
centralino ne usa di diversi.

### Il centralino che rifiuta con 480 o 603

Alcuni centralini, fra cui quello provato il 10 dicembre 2026, non rispondono 486 al
collega occupato. Rifiutano con 480 o 603, senza far squillare, e allo stesso modo
l'interno spento. In questo caso BlindPhone mette il cliente in attesa solo se il
**BLF del collega dice occupato**. Se il BLF dice altro, o per quell'interno non
arriva, il cliente torna all'operatore e la voce dice perché.

- **Il BLF serve per ogni interno a cui si trasferisce.** Durante il trasferimento
  BlindPhone sottoscrive da solo lo stato dell'interno: il centralino deve permettere
  la sottoscrizione all'interno dell'operatore. Un 404 alla sottoscrizione `dialog`
  nel registro vuol dire che per quell'interno il BLF non è abilitato.
- **Non scrivere 480 o 603 fra i «Codici di occupato».** Un codice scritto lì vale
  sempre come occupato, senza guardare il BLF: un cliente diretto a un interno spento
  aspetterebbe fino alla scadenza.
- **Il trasferimento cieco verso un interno chiama prima il collega**, con l'attesa
  accesa, e gli passa il cliente al primo squillo. Il centralino infatti conferma il
  trasferimento cieco prima di sapere se il collega è libero. Il collega sente un
  attimo di squillo in più.
- **Nel registro**, ogni consultazione verso un interno chiusa senza risposta ha una
  riga che comincia con «Consultazione», con codice SIP, causa Q.850, squillo sì o
  no, stato BLF e decisione.

### Che cosa va provato sul centralino reale

Prima di attivare la funzione su una postazione in servizio, con due interni di
prova:

1. Collega occupato, trasferimento con F9 e Invio: il cliente deve andare in attesa
   e sentire musica e messaggio. Si ripete con il doppio F9, e con un collega dal
   telefono spento: quel cliente deve tornare all'operatore con «non raggiungibile».
2. Il collega chiude la sua chiamata: il cliente deve passargli entro l'intervallo
   della richiamata.
3. ESC nei primi dieci secondi: il cliente deve tornare all'operatore.
4. Con l'interno d'appoggio: il cliente deve arrivare sull'appoggio, e con Maiusc F7
   e il tasto più deve tornare all'operatore.
5. Chiusura di BlindPhone con un cliente in attesa: dopo la conferma il cliente deve
   arrivare al numero di riserva, se è stato indicato.

---

## 8. Preconfigurare le postazioni

Configurare una postazione a mano significa percorrere otto schede, una cinquantina
di campi e un profilo di tasti rapidi. Su venti postazioni è una giornata, e almeno
una avrà un parametro diverso dalle altre — di solito quello che poi produce la
segnalazione che nessuno riesce a riprodurre altrove.

### Il pacchetto di configurazione

*Impostazioni → Configurazione → Esporta la configurazione*

Produce un file `.bpcfg` che contiene le sezioni scelte, i profili dei tasti rapidi e
il criterio di blocco. **Non contiene password**, e non è una limitazione: i segreti
vivono sotto DPAPI, legati all'utente e alla macchina, e metterli in un file li
renderebbe leggibili altrove — che è esattamente ciò da cui DPAPI protegge.

**Le sezioni si scelgono**, ed è la parte che rende il pacchetto usabile davvero.
Lasciando fuori *account SIP* si ottiene una configurazione applicabile anche a
postazioni già in servizio, che manterranno il proprio interno. L'esportazione
propone già quella scelta.

| Cosa | Effetto |
|---|---|
| Sezioni spuntate | Le uniche che verranno sovrascritte sulla postazione di destinazione |
| Profili dei tasti | Sostituiscono gli omonimi; i profili con altri nomi restano |
| Criterio di blocco | Vale come criterio dell'utente, non di postazione (vedi sotto) |
| Revisione | Un pacchetto viene applicato solo se ha revisione **più alta** di quella già applicata |

La revisione è il numero che permette di aggiornare una configurazione già
distribuita: si esporta con revisione 2, le postazioni la applicano al primo avvio, e
quelle che l'hanno già la ignorano. Senza, l'unica alternativa sarebbe riapplicare a
ogni avvio, cancellando le regolazioni fatte dall'operatore nelle sezioni lasciate
libere.

### Applicarlo

Tre vie, in ordine di quanto poco lavoro richiedono.

**Con l'installatore**, che lo copia al posto giusto:

```powershell
msiexec /i BlindPhone-1.0.0-x64.msi /qn CONFIGURAZIONE="\\server\deploy\configurazione-predefinita.bpcfg"
```

**A mano**, copiando il file in `%ProgramData%\BlindPhone\configurazione-predefinita.bpcfg`:
BlindPhone lo cerca lì a ogni avvio e lo applica se la revisione è più alta di quella
già applicata. Funziona anche su postazioni già installate, e un criterio di gruppo
che aggiorna quel file aggiorna tutte le postazioni. Richiede un passaggio in più —
vedi *La cartella deve essere protetta*, qui sotto.

**Dal pannello**, con *Impostazioni → Configurazione → Importa una configurazione*.
Prima di applicare mostra che cosa contiene e quali sezioni sovrascriverà. È una
scelta esplicita dell'operatore su un file che ha indicato lui, quindi non è
soggetta alla verifica dei permessi.

> Resta un solo passaggio manuale su ogni postazione, e non è aggirabile: **le
> password** — SIP e Client Secret dell'API. Vivono sotto DPAPI e sono leggibili solo
> dall'account Windows che le ha scritte su quella macchina.

### La cartella deve essere protetta

**BlindPhone applica un pacchetto distribuito solo se la cartella che lo contiene è
modificabile unicamente dagli amministratori, e appartiene a loro.** Altrimenti lo
ignora, lo scrive nel registro e lo annuncia all'operatore.

Il motivo è che un pacchetto distribuito vale per tutti i profili della postazione:
sposta l'indirizzo del centralino, cambia il registrar SIP, dirotta l'indirizzo a cui
vanno i pacchetti di assistenza e può installare un criterio con password che
impedisce all'operatore di rimettere le cose a posto. Con i permessi che
`%ProgramData%` ha di suo, un utente standard può creare quella sottocartella — e
diventarne proprietario — oppure scriverci dentro se l'ha creata chi non ha
interrotto l'ereditarietà. Su una postazione condivisa fra turni, tanto basta a un
operatore qualsiasi per riconfigurare quella di tutti gli altri.

**Con l'installatore non serve fare niente**: la cartella viene creata e protetta a
ogni installazione, e il pacchetto passato con `CONFIGURAZIONE` risulta scritto da
`SYSTEM`. Verifica così:

```powershell
icacls "%ProgramData%\BlindPhone"
```

Devono comparire soltanto `SYSTEM` e `BUILTIN\Administrators` con `(F)`, e
`BUILTIN\Users` con `(RX)`, senza voci ereditate.

**Copiando il file a mano** il proprietario diventa l'amministratore che ha fatto la
copia, e BlindPhone non ha modo di distinguere un account amministrativo da uno
qualsiasi guardando solo il suo identificativo. Da un prompt amministrativo, dopo la
copia:

```powershell
icacls "%ProgramData%\BlindPhone\configurazione-predefinita.bpcfg" /setowner "*S-1-5-32-544"
```

**Su una postazione installata con una versione precedente alla 1.0.17** la cartella
può avere i permessi ereditati. Si sistema una volta, da un prompt amministrativo:

```powershell
icacls "%ProgramData%\BlindPhone" /inheritance:r /grant "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" "*S-1-5-32-545:(OI)(CI)RX"
```

```powershell
icacls "%ProgramData%\BlindPhone" /setowner "*S-1-5-32-544" /t
```

Si usano gli identificativi numerici e non i nomi perché i nomi dei gruppi integrati
cambiano con la lingua di Windows: `*S-1-5-18` è `SYSTEM`, `*S-1-5-32-544` è il
gruppo degli amministratori, `*S-1-5-32-545` quello degli utenti.

> **La cartella dei dati dell'operatore non è questa.** `%APPDATA%\BlindPhone`
> contiene configurazione, rubrica e registri di un singolo profilo e resta
> scrivibile da quel profilo: è la cartella di chi ci lavora. Quella protetta è
> `%ProgramData%\BlindPhone`, che vale per tutti.

### Percorsi di rete nei pacchetti

Un pacchetto non può più far puntare la suoneria a un percorso di rete
(`\\host\share\suoneria.wav`, o una lettera di unità mappata). Il valore viene
scartato e registrato, e resta quello che c'era.

Non è una limitazione formale: aprire quel file fa partire un'autenticazione verso
`host`, che riceve così un tentativo di accesso con l'identità dell'operatore. A chi
ha scritto il pacchetto è bastata una riga. La suoneria va copiata sul disco della
postazione — il pacchetto di configurazione non la trasporta, e non lo faceva
nemmeno prima.

---

## 9. Bloccare le impostazioni

Due livelli, e la differenza va conosciuta prima di sceglierne uno.

| Livello | Dove vive | Che cosa garantisce |
|---|---|---|
| **Dell'utente** | `settings.json` in `%APPDATA%` | Protegge dalla modifica **accidentale**. Chi sa dov'è il file può cancellare tre righe |
| **Di postazione** | `HKLM\SOFTWARE\Policies\BlindPhone` | Un utente senza privilegi amministrativi non lo tocca. È l'unico vincolo vero |

Il secondo ha sempre la precedenza sul primo, **anche quando è meno restrittivo**: un
criterio di postazione che dichiara il pannello aperto è una decisione di chi
amministra la rete, e un file nella cartella dell'utente non deve poterla
contraddire in nessuna direzione.

Fingere che il primo livello sia una barriera di sicurezza sarebbe peggio che non
averlo: chi amministra prenderebbe una decisione basandosi su una garanzia che non
esiste.

### Le tre modalità

| Modalità | Comportamento |
|---|---|
| **Aperto** | L'operatore modifica quello che vuole |
| **Consultabile** | Le schede si aprono e si leggono, il salvataggio è rifiutato |
| **Chiuso** | Il pannello non si apre senza la password dell'amministratore |

**«Consultabile» è quella che serve nella maggior parte delle installazioni.** Un
pannello che non si apre affatto toglie all'operatore anche la possibilità di
*leggere* come è configurata la sua postazione — e quando chiama l'assistenza, la
prima domanda che gli viene fatta è esattamente quella.

Le sezioni si bloccano separatamente: il caso frequente non è «blocca tutto» ma
«account SIP e centralino li decide l'ufficio IT, il resto lo regola l'operatore».
Voce, dispositivi audio e tasti rapidi sono la parte più personale del prodotto, e
bloccarli insieme ai parametri di rete costringe a chiamare l'assistenza per alzare
il volume di un earcon.

### Distribuire il criterio di postazione

Con l'installatore:

```powershell
msiexec /i BlindPhone-1.0.0-x64.msi /qn PANNELLO=SoloLettura SEZIONIBLOCCATE=SipAccounts,Pbx,Diagnostics MESSAGGIO="Configurazione gestita dall'ufficio IT, interno 4000"
```

Con un criterio di gruppo, scrivendo sotto `HKLM\SOFTWARE\Policies\BlindPhone`:

| Valore | Tipo | Contenuto |
|---|---|---|
| `Pannello` | `REG_SZ` | `Aperto`, `SoloLettura` o `Bloccato` |
| `SezioniBloccate` | `REG_SZ` | `SipAccounts,Pbx,Audio,Accessibility,Calls,Hotkeys,Contacts,Diagnostics,Tray` |
| `Messaggio` | `REG_SZ` | Testo mostrato all'operatore |
| `PasswordHash` | `REG_SZ` | Impronta della password di sblocco |
| `PasswordSalt` | `REG_SZ` | Sale corrispondente |

**Compila `Messaggio`.** «Impostazione bloccata» lascia l'operatore senza sapere a
chi rivolgersi; «Configurazione gestita dall'ufficio IT, interno 4000» gli dice cosa
fare. È l'unica parte del criterio che sente pronunciare, e per un operatore non
vedente è tutto quello che c'è.

### La password di sblocco

Si genera dal pannello — *Impostazioni → Configurazione → Password di sblocco* — che
ne scrive la sola impronta: PBKDF2 con SHA-256, duecentomila iterazioni e sale
casuale. La password non viene conservata da nessuna parte, nemmeno cifrata.

**Non passarla sulla riga di comando dell'installatore**: finirebbe nei registri di
distribuzione e nella cronologia della shell. Si distribuiscono `PASSWORDHASH` e
`PASSWORDSALT`, che sono già l'impronta.

Lo sblocco vale per la **sessione corrente** e non viene scritto: chi sblocca per
correggere un parametro non lascia la postazione sbloccata per sempre, e non deve
doverla ribloccare ricordandosene. Il pulsante *Sblocca o riblocca* la riblocca
subito.

> **Senza password configurata il pannello chiuso non si apre.** È deliberato:
> altrimenti bloccare dimenticando la password lo renderebbe apribile da chiunque
> premesse Invio su un campo vuoto. Chi si trova in quella condizione passa dal
> criterio di postazione o dal file di configurazione — è scomodo, ed è giusto che lo
> sia.

---

## 10. Firma digitale

Sono **due firme diverse** e servono a due cose diverse. Vanno distinte, perché
confonderle è il modo di credersi protetti senza esserlo.

| | Firma applicativa (`.msi.sig`) | Firma Authenticode |
|---|---|---|
| Chi la verifica | BlindPhone, prima di installare un aggiornamento | Windows: UAC, SmartScreen |
| Che cosa serve | Una coppia di chiavi generata in casa | Un certificato di firma del codice acquistato |
| Senza di essa | L'aggiornamento automatico **viene rifiutato** | L'operatore vede «Editore sconosciuto» |
| Stato oggi | Obbligatoria | Da attivare quando il certificato c'è |

### La firma applicativa, ed è quella obbligatoria

Senza di lei nessun aggiornamento automatico viene installato. Il motivo è che
l'impronta `SHA256:` nel file delle novità **non dimostra la provenienza**: sta sullo
stesso server e sullo stesso canale del pacchetto, quindi chi può sostituire il
pacchetto può sostituire anche l'impronta, e il confronto torna. La firma no: per
produrla serve una chiave privata che sul server non c'è.

**Una volta sola**, sulla macchina di build, si genera la coppia di chiavi:

```powershell
openssl ecparam -name prime256v1 -genkey -noout -out blindphone-update.key
```

```powershell
openssl ec -in blindphone-update.key -pubout -outform DER | openssl base64 -A
```

Il secondo comando stampa la chiave **pubblica**: va incollata in
`UpdateSignature.PublicKeySpki`, dentro
`src/BlindPhone.Infrastructure/UpdateSignature.cs`. Finché quella costante è vuota,
BlindPhone **non installa aggiornamenti da sé** e lo dice all'operatore: non è un
ripiego prudente, è il comportamento corretto, perché l'alternativa — accettare un
pacchetto che non si riesce a verificare — è la falla che la firma chiude.

> **La chiave privata non entra nel repository, nel pacchetto o in un backup
> condiviso.** È l'unica cosa che un attaccante non si procura controllando il
> server degli aggiornamenti, e perderne il controllo annulla tutto il resto.
> `tools\crea-installatore.ps1` si rifiuta di usare una chiave che si trovi dentro
> la cartella del repository.

**A ogni rilascio** la firma la produce lo script di costruzione:

```powershell
powershell -ExecutionPolicy Bypass -File tools\crea-installatore.ps1 -ChiaveFirma C:\chiavi\blindphone-update.key
```

In alternativa si imposta una volta la variabile d'ambiente
`BLINDPHONE_CHIAVE_FIRMA` e il parametro si omette. Lo script produce tre file in
`dist\`, e **vanno pubblicati tutti e tre** nella cartella degli aggiornamenti:

| File | Contenuto |
|---|---|
| `BlindPhone-1.0.17-x64.msi` | il pacchetto |
| `BlindPhone-1.0.17-x64.msi.sig` | la firma, circa settanta byte |
| `BlindPhone-1.0.17-x64.txt` | le novità, con la riga `SHA256:` scritta dallo script |

Se manca il `.sig`, le postazioni rifiutano l'aggiornamento e lo annunciano. Per
una prova locale `-SaltaFirma` costruisce un pacchetto non firmato, che si installa
a mano ma non si distribuisce.

`dist\` è fuori dal controllo di versione: Git la ignora per intero, e una copia
appena clonata non ce l'ha. Note e firme di ogni versione pubblicata sono allegate alla
sua [GitHub Release](https://github.com/stefo92/BlindPhone/releases), con il tag uguale
alla versione; quelle delle versioni senza un commit di origine, dalla 1.0.1 alla 1.0.9,
la 1.0.21 e la 1.0.21.1, stanno nella Release `archivio-note`. La nota di una versione
nuova si scrive partendo da quella precedente, che si scarica da lì:

```powershell
gh release download 1.0.28.1 --pattern *.txt --dir dist
```

Pubblicato su GitHub il commit «Versione …», le note e le firme di entrambe le
architetture vanno nella Release della versione, con il tag su quel commit:

```powershell
gh release create 1.0.29 --target (git rev-parse HEAD) --title "BlindPhone 1.0.29 beta" --notes-file novita.md dist\BlindPhone-1.0.29-x64.txt dist\BlindPhone-1.0.29-x64.msi.sig dist\BlindPhone-1.0.29-arm64.txt dist\BlindPhone-1.0.29-arm64.msi.sig
```

`novita.md` è il testo della Release: le righe della versione, le stesse che vanno nel
CHANGELOG. Il pacchetto `.msi` non si allega: sta sul portale e, come via di ritorno,
nella `dist\` della macchina di build.

Le righe della sezione «Novita' introdotte da questa versione» della nota vanno
anche in cima a [CHANGELOG.md](../CHANGELOG.md), sotto un titolo con la versione e
la data: è la cronologia di tutte le versioni in un solo file.

**Sostituire la chiave è un cambio di fiducia, non una correzione.** Dal momento in
cui la costante cambia, i pacchetti firmati con la chiave precedente non vengono più
accettati: le postazioni ancora alla versione vecchia vanno aggiornate a mano una
volta.

### La firma Authenticode

Il pacchetto **non è ancora firmato** con un certificato di firma del codice.
Windows SmartScreen mostra quindi un avviso alla prima esecuzione, e alcune
configurazioni della PA rifiutano i pacchetti non firmati. Conta anche per
l'aggiornamento: la richiesta di consenso di Windows mostra «Editore sconosciuto»
sia per il pacchetto vero sia per uno contraffatto, e l'operatore — che in quel
momento sta concedendo i privilegi di amministratore — non ha modo di distinguerli.

Per firmarlo servono un certificato di firma del codice e, dopo la costruzione:

```powershell
signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 dist\BlindPhone-1.0.17-x64.msi
```

La marca temporale (`/tr`) non è facoltativa in pratica: senza, il pacchetto
smette di risultare firmato alla scadenza del certificato.

Appena il certificato esiste, va dichiarata anche a BlindPhone l'impronta del
certificato atteso, in `AuthenticodeVerifier.ExpectedPublisherThumbprints`:

```powershell
certutil -hashfile certificato.cer SHA256
```

Da quel momento i due controlli sono **entrambi** obbligatori, e «firmato da
qualcuno» non basta più: il certificato deve essere quello. L'elenco accetta più
impronte perché un rinnovo le cambia — durante il passaggio ci stanno dentro sia il
certificato uscente sia quello entrante, e il vecchio si toglie quando non
circolano più pacchetti firmati con quello.

---

## 11. Statistiche d'uso: il server dell'autore, PostHog Cloud UE o un server proprio

BlindPhone sa mandare a un server [PostHog](https://posthog.com) delle statistiche
d'uso anonime: quante postazioni ci sono, con quale versione, con quale screen reader,
quali funzioni sono accese e quali comandi si usano. Servono a chi sviluppa il
prodotto per decidere che cosa migliorare, e **partono solo con tre cose insieme**:

- un indirizzo `https://` del server;
- la chiave del progetto PostHog, quella che comincia con `phc_`;
- la casella «Invia statistiche d'uso anonime» accesa, che è **accesa di partenza**.

Ne manca una e non succede niente: niente identificativo, niente file, niente
connessioni.

**Indirizzo e chiave arrivano con il programma.** Di partenza BlindPhone conosce il
server dell'autore, `https://telemetry.curti.cloud/`: un ponte che riceve i lotti e li
passa a PostHog Cloud nella regione UE, senza i cookie e senza l'indirizzo IP della
postazione. **Anche la casella arriva accesa**: BlindPhone la accende da sé, una volta
sola (paragrafo «L'accensione di partenza»). Un ente che vuole un altro server, o
nessuno, o le statistiche spente, lo scrive con il pacchetto di configurazione
(paragrafo «Dove si scrivono indirizzo e chiave»).

Le postazioni installate con la 1.0.20 o prima avevano indirizzo e chiave vuoti.
All'aggiornamento ricevono quelli dell'autore, **una volta sola e solo se erano vuoti
tutti e due**: un indirizzo o una chiave scritti da qualcuno non si toccano.

### L'accensione di partenza

Fino al 12 dicembre 2026 BlindPhone chiedeva all'operatore, al primo avvio, se inviare
le statistiche, e le teneva spente finché qualcuno non diceva sì. **Per la fase beta la
domanda non c'è più, e le statistiche partono accese.**

All'avvio, **una volta sola per ogni utente di Windows su ogni postazione**, BlindPhone
spunta la casella se c'è un server `https://` con una chiave `phc_` valida. Vale:

| Postazione | Che cosa succede alla prima apertura della versione nuova |
|---|---|
| Installazione nuova | Si accendono |
| Aggiornata, statistiche già accese | Niente: restano accese |
| Aggiornata, l'operatore aveva risposto no alla domanda, o chiuso con Esc, o tolto la spunta | **Si accendono** |
| Aggiornata, l'ente aveva bloccato la scheda Diagnostica con le statistiche spente | **Si accendono**, e l'operatore non le può spegnere da sé |
| Senza un server valido, per esempio con indirizzo e chiave svuotati dall'ente | Niente: non c'è dove mandarle |

L'operatore lo sente subito dopo l'apertura della finestra principale: «Statistiche d'uso
anonime accese. Puoi spegnerle quando vuoi da Impostazioni, scheda Diagnostica, Alt T».
Con la scheda Diagnostica bloccata sente invece che per spegnerle serve chi amministra
la postazione.

**L'accensione non torna.** Il ricordo sta in `settings.json`, alla voce
`telemetryDefaultApplied`, ed è dell'utente di Windows. Chi toglie la spunta dopo
l'accensione le ritrova spente a ogni avvio. La voce `telemetryConsentAsked` delle
versioni precedenti si ignora e sparisce al primo salvataggio: è per questo che le
postazioni aggiornate ripassano dall'accensione.

**Il pacchetto di configurazione viene dopo, e decide lui.** L'accensione avviene prima
dell'applicazione del pacchetto. Un pacchetto che arriva con l'installazione, o con una
revisione nuova, porta la propria casella, e quella resta. Un pacchetto già applicato
non si riapplica da sé, e per questo l'accensione vale anche dove l'ente aveva bloccato
la scheda. **Un ente che le vuole spente** distribuisce, dopo l'aggiornamento, un
pacchetto con una revisione nuova, la sezione *Diagnostica* con la casella spenta e la
sezione bloccata (§8, §9). Il pacchetto non porta `telemetryDefaultApplied`, di
proposito: l'accensione fatta sulla postazione di chi lo prepara non vale per le altre.

### Che cosa arriva al server

L'elenco è chiuso e sta in un posto solo, `TelemetryCatalog` nel core: lì è scritto
evento per evento quali proprietà possono partire, e una prova fallisce se ne compare
una nuova senza che qualcuno l'abbia dichiarata. La guida in linea legge le
descrizioni dallo stesso elenco, quindi quello che l'operatore legge è quello che
parte.

| Evento | Quando |
|---|---|
| `installazione` | La prima volta che le statistiche partono dalla postazione |
| `avvio` | A ogni avvio, e quando si accendono: versione, Windows, screen reader, tema, modalità, funzioni accese. Dalla versione dopo la 1.0.29 anche se la rubrica personale ha almeno un contatto e se gli interni suonano diversi dalle chiamate esterne: due sì o no |
| `attivita_giornaliera` | Una volta per giorno in cui BlindPhone è acceso |
| `comando_usato` | Il giorno dopo, una volta per ogni coppia comando e origine (tasto, pulsante, tastierino, cuffia) |
| `aggiornamento_trovato` | Una volta per ogni versione nuova trovata sul server degli aggiornamenti |
| `aggiornamento_installato` | Al primo avvio dopo un aggiornamento, con la versione di prima |
| `errore` | Al massimo una volta al giorno per tipo: il nome del tipo di eccezione, mai il testo |

Ogni evento porta il **giorno e non l'ora**, e nessun evento conta le chiamate o i
comandi. È una scelta di legge e non di stile: il perché sta in
[CONFORMITA-PA-ITALIANA.md](CONFORMITA-PA-ITALIANA.md), §7.

Sul piano tecnico: una POST in JSON su `<server>/batch/`, a gruppi di al massimo
cinquanta eventi, tre minuti dopo l'avvio e poi ogni quindici minuti, mai durante una
chiamata. Ogni evento porta `$process_person_profile: false`, perché PostHog non
costruisca un profilo di persona, e `$geoip_disable: true`, perché non ricavi dall'IP
la città. I rinvii HTTP non si seguono. Se il server non risponde si riprova più
tardi, con un'attesa che raddoppia fino a sei ore; gli eventi in attesa sono al
massimo cinquecento e stanno in `telemetria.json`.

### Tre strade: il server dell'autore, PostHog Cloud UE o un'istanza propria

BlindPhone parla allo stesso modo con tutte e tre: cambia solo l'indirizzo. Cambia
invece chi ha in mano i dati, e quindi che cosa deve fare l'ente.

| | Server dell'autore (predefinito) | PostHog Cloud UE dell'ente | Istanza propria |
|---|---|---|---|
| Indirizzo | `https://telemetry.curti.cloud/` | `https://eu.i.posthog.com/` | Quello dell'istanza |
| Chi riceve le statistiche | L'autore di BlindPhone, titolare | L'ente, o il fornitore secondo il contratto | Chi ospita l'istanza |
| Dove stanno gli eventi | Nei centri dati di PostHog in Germania, attraverso il ponte dell'autore | Nei centri dati di PostHog in Germania | Sulla macchina scelta da chi la ospita |
| Chi li tratta | PostHog Inc., come responsabile dell'autore, con il DPA firmato dall'autore | PostHog Inc., come responsabile del trattamento, con un DPA | Solo chi ospita l'istanza |
| L'IP della postazione | Lo vede il ponte, che non lo passa a PostHog | Lo riceve PostHog, che va impostato per scartarlo | Lo vede il proxy dell'istanza |
| Trasferimenti fuori dallo Spazio economico europeo | Previsti dal DPA di PostHog, con le garanzie che elenca | Previsti dal DPA, con le garanzie che il DPA elenca | Nessuno, se la macchina e il fornitore sono nell'UE |
| Conservazione | La decide il piano dell'autore e non si accorcia | La decide il piano e non si accorcia | La decide e la applica chi ospita l'istanza |
| Che cosa deve preparare l'ente | Niente per farla funzionare; decidere se spegnerle con un pacchetto (paragrafo «L'accensione di partenza») | Tutto quello che segue | Tutto quello che segue |

Il resto del capitolo, fino a «Dove si scrivono indirizzo e chiave», serve solo a chi
sceglie una delle ultime due strade.

### PostHog Cloud UE

È il servizio ufficiale di PostHog, con i dati nella regione europea. I passi:

1. **Creare l'organizzazione nella regione UE**, da `https://eu.posthog.com/signup`. La
   regione si sceglie quando si crea l'account e poi resta quella: la documentazione di
   PostHog dice che UE e USA sono separate e che i dati non si spostano dall'una
   all'altra, salvo una migrazione fatta dai suoi tecnici, riservata ai piani Scale ed
   Enterprise.
2. **Generare e firmare il DPA**, l'accordo sul trattamento dei dati, dalla pagina legale
   dell'organizzazione, `https://app.posthog.com/legal` (porta da sé alla regione
   giusta): «+ New», «Data Processing Agreement (DPA)», i dati dell'ente o del fornitore,
   poi la firma su PandaDoc. È disponibile con qualunque piano, anche quello gratuito, e
   vale solo la copia generata da lì: il testo su `posthog.com/dpa` è un'anteprima.
3. **Impostare il progetto** come dice il paragrafo «Le impostazioni del progetto» più
   sotto.
4. **Scrivere in BlindPhone l'indirizzo dell'invio, quello con «.i.»**:
   `https://eu.i.posthog.com/`, oppure `https://us.i.posthog.com/` per la regione USA.
   È l'indirizzo che la documentazione dell'API di PostHog indica per l'invio degli
   eventi; `https://eu.posthog.com` è quello dell'applicazione web, che si apre nel
   browser. BlindPhone **non segue i rinvii**, di proposito (§11, «Che cosa arriva al
   server»): se l'indirizzo scritto risponde con un rinvio, i lotti si scartano e il
   registro lo dice. Va quindi scritto quello dell'invio, direttamente.

Che cosa dice il DPA, e va letto dall'RPD dell'ente prima di firmarlo:

- PostHog Inc., con sede negli Stati Uniti, è il **responsabile del trattamento**; chi
  firma è il titolare.
- I dati stanno nei centri dati della regione scelta: per il cloud UE, secondo l'elenco
  dei sub-responsabili, Amazon Web Services in Germania.
- **Il trattamento fuori dallo Spazio economico europeo è previsto**: il DPA dice che
  PostHog tratta i dati anche negli Stati Uniti e negli altri paesi indicati
  nell'elenco dei sub-responsabili, e chi firma autorizza quei trasferimenti. Le
  garanzie dichiarate sono l'adesione di PostHog all'EU-US Data Privacy Framework e le
  clausole contrattuali tipo della Commissione (modulo 2).
- I **sub-responsabili** sono autorizzati in via generale; un cambio dell'elenco va
  comunicato con quattordici giorni di anticipo, e ci si può opporre entro sette.
  L'elenco è su `https://posthog.com/subprocessors`: per i servizi di base Amazon Web
  Services e Modal in Germania per il cloud UE, Wiz in Germania e Francia, e
  Cloudflare sulla sua rete mondiale per i dati in transito; fra le società del gruppo,
  PostHog GmbH in Germania e Hiberly Ltd. nel Regno Unito.
- **Le funzioni di intelligenza artificiale portano altri sub-responsabili negli Stati
  Uniti**, e solo se sono accese. BlindPhone non ne ha bisogno: vanno lasciate spente.

### Un'istanza propria: il server

*Questo paragrafo vale solo per chi ospita PostHog da sé. Con PostHog Cloud UE non serve.*

La strada documentata da PostHog per ospitarlo da sé è l'installazione «hobby», con
Docker Compose, gratuita e con licenza MIT. Secondo la documentazione di PostHog
serve una macchina Ubuntu paragonabile a **4 vCPU, 16 GB di RAM e più di 30 GB di
disco**, con un nome di dominio il cui record `A` punti alla macchina: il certificato
TLS lo chiede da sé a Let's Encrypt, attraverso il Caddy che sta nel pacchetto.

```bash
/bin/bash -c "$(curl -fsSL https://raw.githubusercontent.com/posthog/posthog/HEAD/bin/deploy-hobby)"
```

Lo script chiede la versione da installare e il nome di dominio. Per aggiornare
l'istanza c'è `upgrade-hobby` nella stessa cartella, **dopo aver fatto una copia dei
dati**. Va saputo che PostHog non dà assistenza alle istanze ospitate da sé e che le
nuove installazioni su Kubernetes non sono più supportate: una macchina sola con
Docker Compose è oggi l'unica via documentata.

Tre condizioni per un'istanza propria, prima di accendere qualunque postazione:

- **Nell'Unione europea.** La macchina sta in un centro dati nell'UE, o presso l'ente
  stesso, con un fornitore che non trasferisce i dati fuori dallo Spazio economico
  europeo. È la differenza principale rispetto al cloud, ed è quella su cui regge la
  nota per l'ente.
- **Solo HTTPS, con un certificato vero.** BlindPhone rifiuta qualunque altro schema,
  e verifica il certificato del server con le autorità di Windows: un certificato
  autofirmato non basta. Il cloud ha già il suo.
- **Registri del proxy brevi.** L'unico posto in cui compaiono l'IP e l'ora di una
  postazione è il registro degli accessi del proxy davanti a PostHog: va tenuto il
  minimo che serve a far funzionare il server, o spento. Sul cloud quei registri sono
  di PostHog, e li regola il DPA.

### Le impostazioni del progetto

Nel progetto PostHog che riceverà le statistiche, su PostHog Cloud UE e sull'istanza
propria salvo dove è detto. Valgono anche per il progetto dell'autore, dietro il ponte
`telemetry.curti.cloud`, e le cura l'autore:

1. **Scartare l'IP del client.** Nella guida di PostHog sulla conservazione dei dati
   la voce è Settings → Project → IP data capture configuration, «Discard client IP
   data»: PostHog smette di conservare l'IP insieme agli eventi. La pagina di PostHog
   sul GDPR mette la stessa scelta in Settings → Project → General, con il valore
   predefinito dell'organizzazione in Settings → Organization → General, e dice che
   sui progetti nuovi del cloud UE la raccolta dell'IP è già spenta: va controllato che
   lo sia davvero, dove l'interfaccia di oggi la mette. BlindPhone manda già `$geoip_disable`, ma se fra
   le trasformazioni del progetto c'è il GeoIP conviene spegnerlo comunque: lavora
   sull'IP prima che venga scartato.
2. **La conservazione.**
   - *PostHog Cloud*: la decide il piano — un anno con quello gratuito, sette con
     quelli a pagamento, secondo la documentazione di PostHog — e **non si può
     accorciare**. Per togliere gli eventi prima si cancella il progetto o
     l'organizzazione. Il periodo va scritto così com'è nel registro dei trattamenti e
     nell'informativa.
   - *Istanza propria*: **tiene gli eventi finché qualcuno non li cancella**. Il
     periodo va deciso — tredici mesi bastano a confrontare un anno con il precedente —
     scritto nel registro dei trattamenti, e applicato con una cancellazione periodica
     degli eventi più vecchi nel database dell'istanza, provata prima su una copia.
3. **Spegnere quello che non serve.** Registrazione delle sessioni, autocapture,
   mappe di calore e sondaggi sono funzioni per i siti web: BlindPhone non le usa, e
   lasciate spente non raccolgono niente per errore. Sul cloud vale anche per le
   funzioni di intelligenza artificiale, che portano sub-responsabili negli Stati Uniti.
4. **Accessi.** Chi può leggere il progetto lo decide l'ente, con utenze personali e
   la verifica in due passaggi.

La chiave da dare a BlindPhone è la **chiave del progetto**: nelle impostazioni del
progetto si chiama «Project API key» o «Project token», e comincia con `phc_`. Non è un
segreto: permette solo di scrivere eventi, ed è la stessa che PostHog mette nelle
pagine web. **Non va mai usata una chiave personale**, quelle che cominciano con
`phx_`: leggono e cancellano tutto il progetto. BlindPhone le rifiuta.

### Dove si scrivono indirizzo e chiave

Tre posti, dal più generale al più particolare. L'indirizzo è quello base, senza il
percorso dell'API: `https://telemetry.curti.cloud/` per il server dell'autore,
`https://eu.i.posthog.com/` per un proprio progetto su PostHog Cloud UE, oppure quello
dell'istanza propria, per esempio `https://statistiche.example.it/`. Il percorso
`batch/` lo aggiunge il programma, anche dietro un proxy che pubblica PostHog sotto un
percorso.

**Nel codice, prima di compilare**: le costanti `TelemetrySettings.DefaultServerUrl` e
`TelemetrySettings.DefaultProjectKey` in `src\BlindPhone.Infrastructure\AppSettings.cs`.
Oggi sono quelle del server dell'autore. Ogni postazione installata da una copia conosce
il server, e l'avvio accende la casella una volta sola. La chiave del server dell'autore **sta nel
repository pubblico, e va bene così**: chi la legge potrebbe mandare eventi falsi, ma
potrebbe farlo comunque, perché da qualunque copia installata la chiave si legge in
`settings.json`. Contro gli eventi falsi non protegge il segreto, protegge il ponte, che
si può fermare o limitare dal lato del server. Nel codice è scritta in due pezzi,
`"phc_" + "..."`, perché tutta d'un pezzo la protezione dei segreti di GitHub potrebbe
rifiutare il push. Chi compila una copia per un altro server cambia le due costanti: la
guida in linea fa da informativa solo se il server è `telemetry.curti.cloud`. Chi
compila una copia senza statistiche le svuota tutte e due: con un server nelle costanti
l'accensione di partenza vale su ogni postazione.

**Su una postazione**, in `%APPDATA%\BlindPhone\settings.json`. Con PostHog Cloud UE:

```json
"telemetry": {
  "serverUrl": "https://eu.i.posthog.com/",
  "projectKey": "phc_...",
  "enabled": false
}
```

Con un'istanza propria cambia solo `serverUrl`, per esempio
`"https://statistiche.example.it/"`. Per una postazione che non deve conoscere nessun
server si lasciano vuoti tutti e due, `""`: un indirizzo vuoto resta vuoto, la
postazione è muta e l'accensione di partenza non accende niente.

**Su tutte le postazioni**, con il pacchetto di configurazione (§8): la sezione
*Diagnostica* porta indirizzo, chiave **e casella**. È la strada quando a decidere è
l'ente: chi prepara il pacchetto spegne o accende le statistiche per tutte le
postazioni, o sposta il server, e bloccando la sezione Diagnostica (§9) la decisione
resta quella. Il pacchetto si applica dopo l'accensione di partenza: vedi il paragrafo
«L'accensione di partenza». All'applicazione di un pacchetto che le accende l'operatore
sente «ATTENZIONE: sono state accese le statistiche d'uso anonime», e lo stesso se il
pacchetto sposta il server. Che cosa deve sapere l'ente sta in
[CONFORMITA-PA-ITALIANA.md](CONFORMITA-PA-ITALIANA.md), §7. Attenzione a un
pacchetto preparato con la 1.0.20 o prima: porta indirizzo e chiave vuoti, e applicato
oggi toglie il server dell'autore.

Nella scheda Diagnostica l'operatore vede solo la casella «Invia statistiche d'uso
anonime», Alt T, e una riga che dice se il server c'è e qual è. Indirizzo e chiave non
si cambiano da lì. Una casella cambiata dall'operatore è una sua scelta, e l'avvio non
la tocca più.

### Verificarlo

- **Sulla postazione**: la riga sotto la casella dice, per esempio, «Accese: partono verso
  telemetry.curti.cloud». Nel registro diagnostico, tre minuti dopo l'avvio, compare
  «Statistiche d'uso attive verso telemetry.curti.cloud»; i problemi di rete
  compaiono come righe «Statistiche d'uso: ...» e restano lì, senza annunci.
- **L'accensione di partenza**: il registro dice «Statistiche d'uso accese di partenza,
  verso telemetry.curti.cloud», oppure che non sono state accese perché manca un server
  valido. Per rifarla su una postazione di prova si mette
  `"telemetryDefaultApplied": false` e `"enabled": false` in `settings.json`.
- **Sul server**: nella vista degli eventi arrivano `installazione`, `avvio` e
  `attivita_giornaliera`, tutti con l'ora delle 12:00 UTC del giorno. Non è un errore:
  è il modo di dire il giorno senza dire l'ora.

### Spegnerle

Si toglie la spunta e si salva, oppure si distribuisce un pacchetto con la casella
spenta e una revisione nuova. Restano spente: l'accensione di partenza non torna. In
entrambi i casi la postazione cancella `telemetria.json` nel momento del
salvataggio: identificativo ed eventi non partiti spariscono, un invio in corso si
interrompe, e riaccendendo la postazione risulta un'installazione nuova.
