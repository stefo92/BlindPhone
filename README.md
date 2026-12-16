# BlindPhone

Posto operatore di centralino telefonico progettato per essere usato senza vista.

Non è un softphone a cui è stata aggiunta l'accessibilità: l'interazione primaria è
la tastiera e l'interfaccia primaria è l'audio. PBX di riferimento **Yeastar
P-Series**, mercato di riferimento la **Pubblica Amministrazione italiana**.

È software libero, con licenza GPL-3.0-only, ed è in versione di prova (beta).

## Funzioni principali

- **La chiamata si governa da tastiera**, con annunci vocali in ordine di priorità e
  segnali acustici. Ogni comando ha una combinazione locale e una globale, e tutte si
  riassegnano ([tasti rapidi](docs/GUIDA-FUNZIONI.md#tasti-rapidi))
- **Trasferimento a combinazione unica** con `F9`, alla cieca o con annuncio, con il
  chiamante ripreso da solo se l'interno è occupato o non risponde
  ([scheda tasti](docs/SCHEDA-TASTI-RAPIDI.md))
- **Modalità semplificata**: quattro tasti del tastierino numerico governano l'intera
  chiamata ([dettagli](docs/GUIDA-FUNZIONI.md#modalità-semplificata-quattro-tasti-del-tastierino))
- **Conferenza a tre** con missaggio locale, che funziona su qualunque centralino
  ([dettagli](docs/GUIDA-FUNZIONI.md#conferenza-a-tre))
- **Attesa su occupato**: il cliente passato a un collega occupato aspetta con la
  musica e gli passa appena si libera; spenta di partenza
  ([analisi](docs/ANALISI-ATTESA-SU-OCCUPATO.md))
- **Coda, stato agente e stato degli interni**, dall'API del centralino o con le
  sottoscrizioni SIP ([stato degli interni](docs/GUIDA-FUNZIONI.md#stato-degli-interni))
- **Rubrica** con ricerca per nome e T9, importazione CSV, sorgenti Yeastar, SQL Server,
  LDAP o Active Directory e Outlook ([rubrica](docs/GUIDA-FUNZIONI.md#rubrica))
- **Ultime chiamate**, divise in perse, ricevute ed effettuate
  ([dettagli](docs/GUIDA-FUNZIONI.md#ultime-chiamate))
- **Segreteria** con l'avviso dei messaggi in attesa, **messaggi ai colleghi** e **link
  di chiamata** `tel:`, `sip:` e `callto:` da gestionali, pagine web e posta
- **Account SIP multipli**, con il cambio senza riavviare
  ([dettagli](docs/GUIDA-FUNZIONI.md#account-sip-multipli))
- **Pulsanti della cuffia USB** per rispondere e chiudere anche con BlindPhone in secondo
  piano ([dettagli](docs/GUIDA-FUNZIONI.md#pulsanti-della-cuffia))
- **Audio a quattro vie**: microfono, conversazione, suoneria e annunci su dispositivi
  distinti ([audio](docs/GUIDA-FUNZIONI.md#audio-a-quattro-vie))
- **Rubrica e ultime chiamate cifrate** sulla postazione, **segnalazione SIP cifrata**
  con TLS, **lavoro agile** dietro NAT e in VPN, **aggiornamenti firmati**,
  **preconfigurazione** e **blocco delle impostazioni** per l'ufficio IT
  ([configurazione](docs/CONFIGURAZIONE.md))
- **Segnalazione all'assistenza** in un gesto, con `Ctrl+Alt+I`, e strumenti di
  diagnostica ([diagnostica](docs/CONFIGURAZIONE.md#il-pannello-diagnostica))

## Requisiti

- **Windows 10 o Windows 11**, su processore x64 oppure ARM (arm64): sono due pacchetti
  distinti. Il pacchetto contiene il motore di esecuzione .NET e non chiede altri
  prerequisiti.
- **Un centralino SIP.** Telefonare, trasferire, mettere in conferenza e vedere lo stato
  degli interni funziona con qualunque centralino SIP. La coda e lo stato agente passano
  dall'API del centralino, e oggi il connettore è quello di Yeastar P-Series: piano
  **Enterprise o Ultimate**, firmware 37.7.0.16 o superiore, API abilitata con Client ID
  e Client Secret ([checklist](docs/YEASTAR-INTEGRAZIONE.md)). Senza account SIP BlindPhone parte in
  **modalità simulata**, che serve ad addestrare un operatore senza occupare una linea.
- **NVDA o JAWS**, se l'operatore li usa. Con NVDA BlindPhone parla e scrive in braille
  attraverso il client controller di NV Access; senza screen reader parla con la propria
  voce interna.
- **Una cuffia**, fortemente consigliata, e se possibile altoparlanti separati: la
  suoneria può uscire da un dispositivo diverso da quello della conversazione.

## Installazione

Il pacchetto si scarica dal portale di BlindPhone,
`https://blindphone.curti.cloud/download/`: l'indirizzo con `?per=x64` o `?per=arm64`
porta all'ultima versione per quel processore.

- Si installa come qualunque pacchetto `.msi`, con la richiesta di consenso di Windows:
  circa 62 MB, in `C:\Program Files\BlindPhone` per tutti gli utenti, con i collegamenti
  nel menu Start e sul desktop. NVDA e JAWS leggono le finestre della procedura, ma il
  testo di ogni pagina va letto con il cursore di lettura dello screen reader:
  [dettagli e alternative](docs/INSTALLAZIONE.md#5-accessibilità-della-procedura).
- Una versione nuova si installa sopra la vecchia, e BlindPhone la propone da sé
  all'avvio, appena la postazione è libera.
- La cartella dei dati dell'operatore, `%APPDATA%\BlindPhone` (configurazione, rubrica,
  registri), non viene toccata né dall'aggiornamento né dalla disinstallazione.
- L'account SIP si configura da *Impostazioni → Account SIP* (`Ctrl+,`).

Installare su più postazioni senza interazione, preconfigurarle e bloccarne le
impostazioni: [docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md) e
[docs/CONFIGURAZIONE.md](docs/CONFIGURAZIONE.md).

## Uso essenziale

Le combinazioni predefinite più usate. Le **locali** valgono con BlindPhone in primo
piano; le **globali** anche mentre si lavora in un altro programma, e usano `Ctrl+Maiusc`
per non scontrarsi con i tasti di NVDA e di JAWS. Tutte si cambiano da *Impostazioni →
Tasti rapidi*. L'elenco completo è nella
[scheda tasti rapidi](docs/SCHEDA-TASTI-RAPIDI.md), da leggere con lo screen reader o da
stampare in braille.

| Comando | Locale | Globale |
|---|---|---|
| Rispondi | `F2` | `Ctrl+Maiusc+F2` |
| Riaggancia o rifiuta | `F3` | `Ctrl+Maiusc+F3` |
| Metti in attesa o riprendi | `F4` | `Ctrl+Maiusc+F4` |
| Alterna fra interno ed esterno | `F5` | `Ctrl+Maiusc+F5` |
| Trasferisci: `F9`, il numero, poi `Invio` alla cieca o `F9` con annuncio | `F9` | `Ctrl+Maiusc+F9` |
| Conferenza a tre | `F7` | `Ctrl+Maiusc+F7` |
| Microfono muto o attivo | `Ctrl+M` | `Ctrl+Maiusc+M` |
| Campo di composizione | `F8` | `Ctrl+Maiusc+F8` |
| Rubrica | `F6` | `Ctrl+Maiusc+F6` |
| Ultime chiamate | `F11` | `Ctrl+Maiusc+F11` |
| Quante chiamate ci sono in coda | `F12` | `Ctrl+Maiusc+F12` |
| Riepilogo dello stato | `Ctrl+F5` | `Ctrl+Alt+F5` |
| Ripeti l'ultimo annuncio | `Ctrl+F12` | — |
| Leggi tutte le scorciatoie | `Ctrl+K` | — |
| Guida sull'argomento in cui ti trovi | `F1` | — |
| Segnala un problema all'assistenza | `Ctrl+Alt+I` | — |
| Riapri la finestra riposta nell'area di notifica | — | `Ctrl+Maiusc+B` |

**Chiudere la finestra con la X non spegne il telefono:** BlindPhone resta nell'area di
notifica, registrato al centralino, e lo dice. `Alt+F4` esce davvero, e con una
chiamata in corso chiede conferma
([dettagli](docs/GUIDA-FUNZIONI.md#area-di-notifica-e-funzionamento-in-secondo-piano)).

**Per chi non ha il tempo di imparare le combinazioni** c'è la modalità semplificata, da
*Impostazioni → Accessibilità → Modalità di interazione*: sul tastierino numerico `+`
risponde e mette in pausa, `/` riaggancia, `Invio` chiama l'interno composto e `-` gli
passa il chiamante.

## Accessibilità

- **Tastiera e voce sono l'interfaccia primaria.** Ogni comando ha una scorciatoia e un
  annuncio. Il fuoco si sposta solo quando lo chiede l'operatore, con un'eccezione
  disattivabile: all'arrivo di una chiamata la finestra torna in primo piano.
- **Screen reader:** NVDA, anche in braille, e JAWS. La voce interna usa un dispositivo
  audio dedicato e si spegne quando duplicherebbe lo screen reader. Il pannello dei tasti
  avvisa se una combinazione è usata da NVDA o da JAWS.
- **Audio separato:** la suoneria esce da un dispositivo diverso da quello della
  conversazione, così lo squillo della chiamata successiva non arriva nell'orecchio
  impegnato.
- **Per chi guarda lo schermo:** lo stato della linea è scritto in una parola e mai
  affidato al solo colore; i colori della fascia di stato hanno un contrasto di almeno
  7 a 1, il tema di sistema ad alto contrasto è rispettato e niente lampeggia più di una
  volta al secondo. Le barre dei comandi servono a chi usa il mouse: ogni pulsante esegue
  il comando della sua scorciatoia.
- **Guida in linea** con `F1`, sull'argomento in cui ci si trova e con le combinazioni
  configurate, esportabile in testo per la lettura continua o la stampa braille.
- Le regole che chi tocca il codice deve rispettare sono in
  [docs/CONTRIBUIRE-ACCESSIBILITA.md](docs/CONTRIBUIRE-ACCESSIBILITA.md). La dichiarazione
  di accessibilità, con gli scostamenti dalla norma EN 301 549 e il modo per segnalare un
  problema, è in [docs/CONFORMITA-EN-301-549.md](docs/CONFORMITA-EN-301-549.md).

### Limiti noti

- Lo storico degli annunci non c'è ancora: `Ctrl+Maiusc+A` risponde «funzione non ancora
  disponibile».
- Non ci sono il parcheggio delle chiamate né la risposta per un collega assente.
- I contatti del nuovo Outlook (Microsoft 365) non si leggono: si esportano in CSV da
  Outlook sul web.
- Manca la cancellazione dell'eco acustica, che serve in viva voce e non con la cuffia.
- Il testo in tempo reale (RTT, EN 301 549 §6.2) non c'è e non sarà realizzato: non serve ai
  centralinisti ipovedenti e non vedenti a cui BlindPhone è destinato. Resta dichiarato come
  scostamento motivato.
- Restano da collaudare sul campo: i pulsanti di più modelli di cuffia, le rubriche LDAP
  e Outlook, i link di chiamata, le statistiche d'uso con un PostHog vero, ICE con un
  centralino in VPN e la segreteria con un centralino reale.

Il dettaglio è in [docs/STATO-IMPLEMENTAZIONE.md](docs/STATO-IMPLEMENTAZIONE.md).

## Struttura del repository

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
  BlindPhone.Core.Tests      prove sul core, incluso il gate di copertura annunci
  BlindPhone.Windows.Tests   prove che richiedono Windows: impostazioni, archivi
                             cifrati, instradamento della voce, finestre
tools/
  BlindPhone.Diagnostics     strumento diagnostico a riga di comando
  ProvaAltTab                prova del passaggio fra le finestre con ALT+TAB
  crea-installatore.ps1      costruisce e firma il pacchetto .msi
  genera-icona.ps1           icona e immagini dell'installatore dal logo vettoriale
  anonimizza-registro.ps1    toglie i dati personali da un registro prima di condividerlo
installer/                   sorgente WiX del pacchetto e sue immagini
assets/                      logo in SVG, da cui si generano icona e immagini, e in PNG
lib/nvda/                    client controller di NVDA, x64 e arm64, con la licenza
docs/                        documentazione, con l'indice in docs/README.md
dist/                        pacchetti, note e firme prodotti dallo script, fuori dal repository
```

## Sviluppo e prove

### Requisiti di sviluppo

- Windows 10 22H2 o Windows 11
- .NET SDK 10.0 (la soluzione targetta `net10.0` e `net10.0-windows`)
  - **banda unica**: la via di ritorno alla .NET 9 è stata rimossa a settembre 2026,
    perché SIPSorcery dalla 10.0.16 pretende la 10. Il target resta governato da
    `BandaDotNet` in `Directory.Build.props`, che serve al prossimo salto di banda

### Compilare ed eseguire

```bash
dotnet build BlindPhone.sln
```

```bash
dotnet test tests/BlindPhone.Core.Tests/BlindPhone.Core.Tests.csproj
```

```bash
dotnet test tests/BlindPhone.Windows.Tests/BlindPhone.Windows.Tests.csproj
```

```bash
dotnet run --project src/BlindPhone.App/BlindPhone.App.csproj
```

Alcune prove di `BlindPhone.Windows.Tests` aprono finestre e spostano il fuoco dello
screen reader mentre girano.

Senza account SIP configurato l'applicazione si avvia in **modalità simulata**: le
scorciatoie e le sequenze di trasferimento funzionano tutte, nessuna telefonata
parte. È la modalità con cui addestrare un operatore appena assunto senza occupare
una linea di servizio.

### Il pacchetto di installazione

```powershell
powershell -ExecutionPolicy Bypass -File tools\crea-installatore.ps1
```

Produce `dist\BlindPhone-<versione>-x64.msi`; con `-Architettura arm64` il pacchetto per
Windows on ARM, che è distinto e non intercambiabile con quello x64. Serve WiX 7, una
volta sola, e lo script ne accetta i termini della quota di manutenzione: chi lo esegue
li accetta. Un pacchetto da distribuire come aggiornamento va firmato con
`-ChiaveFirma`, e la chiave non sta nel repository. `dist\` è fuori dal controllo di
versione: note e firme di ogni versione pubblicata sono allegate alla sua
[GitHub Release](https://github.com/stefo92/BlindPhone/releases). Installazione di WiX,
termini, costruzione, firma, le due cartelle di aggiornamento per x64 e arm64 e la
distribuzione su più postazioni sono in [docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md).

Per orientarsi nel codice: [docs/ARCHITETTURA.md](docs/ARCHITETTURA.md).

## Documentazione

L'elenco completo, con lo scopo e il pubblico di ogni documento, è in
[docs/README.md](docs/README.md). I più usati:

| Documento | Contenuto |
|---|---|
| [Guida alle funzioni](docs/GUIDA-FUNZIONI.md) | Che cosa fa ogni funzione, dove si regola e perché si comporta così |
| [Scheda tasti rapidi](docs/SCHEDA-TASTI-RAPIDI.md) | Tutte le combinazioni predefinite, per screen reader e stampa braille |
| [Configurazione delle postazioni](docs/CONFIGURAZIONE.md) | File della postazione, aggiornamenti, statistiche d'uso, lavoro agile, certificati, preconfigurazione, blocco delle impostazioni, diagnostica |
| [Pacchetto di installazione](docs/INSTALLAZIONE.md) | Pacchetto `.msi`: costruzione, firma, distribuzione, aggiornamento |
| [Stato dell'implementazione](docs/STATO-IMPLEMENTAZIONE.md) | Che cosa è completo e che cosa resta da completare |
| [Novità delle versioni](CHANGELOG.md) | Le novità di ogni versione, dalla più recente alla prima |
| [Analisi tecnico-funzionale](docs/ANALISI-BLINDPHONE.md) | Il documento di progetto |
| [Architettura](docs/ARCHITETTURA.md) | Mappa dei progetti e punti di estensione |
| [Connettore Yeastar](docs/YEASTAR-INTEGRAZIONE.md) | API, eventi, checklist pre-vendita. Gli altri centralini sono nell'indice |
| [Conformità PA](docs/CONFORMITA-PA-ITALIANA.md) | Normativa, requisiti cogenti, percorso di acquisto |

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
è BSD-3-Clause, quindi compatibile e riusabile senza vincoli aggiuntivi — e sulla risposta alla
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
