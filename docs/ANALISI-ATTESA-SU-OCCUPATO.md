# BlindPhone — Attesa su interno occupato

**Adattamento a BlindPhone dell'analisi «Attesa su occupato» scritta per Blind3TPhone 1.8.21**

| | |
|---|---|
| **Versione** | 1.1 — 11 dicembre 2026: correzioni D12–D16 dopo la prima prova sul campo |
| **Ambito** | Trasferire un cliente a un collega occupato anche se il centralino non offre la coda su occupato: il cliente aspetta con musica e messaggio e passa al collega appena si libera |
| **Analisi di partenza** | Documento condiviso dal committente (Claude Docs), scritto per Blind3TPhone 1.8.21 con PJSUA2 e configurazione in `.ini`/`.yml` |
| **Base di codice** | Ramo `esportazione-rubrica`, dopo la versione 1.0.27 |
| **Stato delle decisioni** | D1–D11 prese con il committente il 10 dicembre 2026 (§8); D12–D16 approvate l'11 dicembre 2026 e sviluppate (§9-bis.4) |
| **Stato delle prove** | Prove automatiche sul servizio, sui toni e sulle impostazioni. Prima prova sul centralino reale il 10 dicembre 2026: l'attesa non è mai scattata. Cause e correzioni sono in §9-bis, e le correzioni vanno riprovate sul campo. Le altre verifiche restano marcate **[DA VERIFICARE]** in §9 |

> **Documenti collegati**
> - [INSTALLAZIONE.md](INSTALLAZIONE.md) §7-ter — che cosa preparare sul centralino e come provarlo
> - [SCHEDA-TASTI-RAPIDI.md](../SCHEDA-TASTI-RAPIDI.md) — Maiusc F7 e i tasti dell'elenco
> - [ANALISI-FINESTRE-E-FOCUS.md](ANALISI-FINESTRE-E-FOCUS.md) — perché l'elenco compare solo quando serve

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Che cosa cambia rispetto all'analisi di partenza](#2-che-cosa-cambia-rispetto-allanalisi-di-partenza)
3. [Come funziona](#3-come-funziona)
4. [Le impostazioni](#4-le-impostazioni)
5. [Interfaccia accessibile](#5-interfaccia-accessibile)
6. [Architettura e file toccati](#6-architettura-e-file-toccati)
7. [Regole mantenute](#7-regole-mantenute)
8. [Decisioni](#8-decisioni)
9. [Verifiche sul centralino](#9-verifiche-sul-centralino)
9-bis. [Prima prova sul campo](#9-bis-prima-prova-sul-campo)
10. [Prove automatiche](#10-prove-automatiche)

---

## 1. Sintesi

L'operatore trasferisce come sempre con **F9**. Se il collega è occupato e la funzione
è attiva, il cliente non torna in linea: va **in attesa da solo**, sente una musica e,
ogni trenta secondi, una frase che lo invita a restare. La voce dice all'operatore
*«2229 occupato: Mario Rossi in attesa, passa appena si libera. Esc per riprenderlo»*.
L'operatore è libero di rispondere ad altri.

BlindPhone sorveglia il collega — con lo stato dal centralino dove c'è, altrimenti
richiamandolo in silenzio — e gli passa il cliente appena il telefono squilla, appena
risponde o dopo un annuncio, come sceglie il tecnico. Dopo cinque minuti l'attesa
scade: il cliente torna all'operatore o va alla segreteria del collega.

I clienti in attesa stanno in un elenco che compare solo quando qualcuno aspetta, e
che si raggiunge con **Maiusc F7**: più riprende, diviso chiude, meno passa a un
altro interno.

**Di partenza la funzione è spenta**: chi aggiorna non vede cambiare niente.

---

## 2. Che cosa cambia rispetto all'analisi di partenza

| Analisi per Blind3TPhone | BlindPhone | Perché |
|---|---|---|
| Configurazione in un file `.yml`/`.ini` dedicato | Sezione `colleagueWait` di `settings.json`, scheda «Attesa su occupato» | BlindPhone non ha un `.yml` di configurazione (l'unico è `publiccode.yml`, la scheda del progetto). Il committente ha scelto `settings.json` (D1) |
| Gesto esplicito per mettere in attesa | In attesa da sola appena il collega risulta occupato; ESC la annulla nei primi dieci secondi | D2 |
| Elenco su F7 | Elenco su Maiusc F7 | F7 è la conferenza a tre (D3) |
| Modalità `no`, `auto`, `appoggio`, `linea`, `centralino`, `diretto` | Tutte tranne `diretto` | D4, D5 |
| Musica d'attesa da file | Melodia generata dal programma, o un WAV scelto dal tecnico | Una musica scritta dal codice non ha diritti d'autore da gestire (D7) |
| Riepilogo serale per posta | Non incluso | BlindPhone non manda posta; il registro diagnostico tiene la traccia, senza numeri né nomi (D8) |
| PJSUA2, conferenza audio per la musica | SIPSorcery: il flusso RTP del cliente viene alimentato da un temporizzatore condiviso, senza aprire microfono né cuffia | Architettura audio diversa |

---

## 3. Come funziona

### 3.1 Il collega risulta occupato

Il trasferimento (`TransferOrchestrator`) chiede al servizio d'attesa se la risposta
del collega vale come occupato:

- **codici SIP** 486 e 600, più quelli che il tecnico aggiunge;
- **tono di occupato in banda**: alcuni centralini rispondono alla chiamata e fanno
  sentire il tono invece di rifiutarla. Un rilevatore Goertzel a 425 Hz su blocchi
  di 20 ms riconosce la cadenza di occupato (0,5/0,5 s) e quella di libero (1/4 s),
  con il 40% di tolleranza. Gli interni elencati in «solo richiamandoli» si
  sorvegliano solo così.

Riconosciuto l'occupato, l'orchestratore chiude la consultazione e affida il cliente
al servizio. Se il servizio rifiuta — elenco pieno, appoggio non registrato, numero
esterno — il cliente torna in linea come prima e la voce dice perché.

### 3.2 Dove aspetta

| Modalità | Che cosa succede |
|---|---|
| **Linea** | La chiamata resta sulla postazione nello stato nuovo *in attesa del collega*. Microfono e cuffia si staccano da quella chiamata, e un temporizzatore condiviso manda al cliente musica e messaggio a ritmo di pacchetto |
| **Appoggio** | Il cliente viene trasferito all'interno d'appoggio, un secondo motore SIP registrato sullo stesso centralino, che non apre dispositivi audio e risponde da sé |
| **Centralino** | Trasferimento cieco verso il codice di coda su occupato seguito dall'interno. Da lì BlindPhone non vede più il cliente |
| **Auto** | Appoggio se è registrato, altrimenti linea |

### 3.3 Quando il collega si libera

- **Stato dal centralino**: il servizio si iscrive alla presenza del collega e, appena
  risulta libero, lo richiama; ogni 60 secondi una richiamata di controllo, perché uno
  stato che smette di arrivare non lasci il cliente in attesa per sempre.
- **Richiamata**: ogni 20 secondi una chiamata silenziosa al collega. Occupato o tono
  di occupato: si riprova. Squillo: il collega è libero.

Al momento scelto il cliente passa:

- **allo squillo**: trasferimento sulla chiamata che sta squillando, il cliente sente
  il collega rispondere;
- **alla risposta**: quando il collega risponde;
- **con annuncio**: il collega sente *«Chiamata in attesa da Mario Rossi, gliela
  passo»*, poi il cliente passa.

Un centralino che rifiuta il trasferimento sullo squillo fa ripiegare quel cliente sul
passaggio alla risposta.

### 3.4 Quando non si libera

Alla scadenza (300 secondi di partenza) il cliente torna all'operatore, oppure va
alla segreteria del collega componendo il codice indicato davanti all'interno.

### 3.5 La chiusura del programma

Con clienti in attesa, l'uscita chiede conferma. Confermando, i clienti passano al
numero di riserva; senza numero di riserva le loro chiamate si chiudono (D10). Gli
aggiornamenti non si propongono finché qualcuno aspetta (R11).

---

## 4. Le impostazioni

Sezione `colleagueWait` di `settings.json`, scheda «Attesa su occupato» del gruppo
Lavoro, subito dopo Chiamate.

| Campo | Chiave | Partenza | Limiti |
|---|---|---|---|
| Modalità | `mode` | `No` | `No`, `Linea`, `Appoggio`, `Centralino`, `Auto` |
| Codice del centralino | `pbxPrefix` | vuoto | obbligatorio con `Centralino` |
| Interno d'appoggio | `relay.extension` | vuoto | obbligatorio con `Appoggio`, diverso da quello dell'operatore |
| Autenticazione | `relay.authId` | vuoto | vuoto = l'interno |
| Password | archivio dei segreti, `colleague-wait.relay.password` | — | legata al server dell'account |
| Porta locale | `relay.localPort` | 0 | 0–65535, diversa da quella dell'account |
| Rilevazione | `freeDetection` | `Auto` | `Auto`, `Blf`, `Richiamata` |
| Richiamata | `probeSeconds` | 20 | 5–600 |
| Controllo | `controlProbeSeconds` | 60 | 10–3600 |
| Solo richiamandoli | `toneOnlyExtensions` | vuoto | interni separati da virgole |
| Passaggio | `handOver` | `Squillo` | `Squillo`, `Risposta`, `Annuncio` |
| Frase | `message` | «Resti in linea, per favore: …» | |
| Ripetizione della frase | `messageSeconds` | 30 | 10–600 |
| Musica | `musicFile` | vuoto | WAV; vuoto = melodia di BlindPhone |
| Scadenza | `maxWaitSeconds` | 300 | 30–3600 |
| Alla scadenza | `expiry` | `Ritorna` | `Ritorna`, `Segreteria` |
| Codice della segreteria | `voicemailPrefix` | vuoto | obbligatorio con `Segreteria` |
| Clienti insieme | `maxWaiting` | 5 | 1–14 |
| Codici di occupato | `busyCodes` | «486, 600» | 300–699 |
| Numero di riserva | `fallbackNumber` | vuoto | |
| Cadenza di occupato | `busyCadence` | «0.5/0.5» | |
| Cadenza di libero | `ringbackCadence` | «1/4» | |

Con la modalità spenta il pannello non controlla nessuno di questi campi: un operatore
che salva il tema non deve essere fermato da una scheda che non ha mai aperto. Le
modifiche valgono dal cliente successivo; l'interno d'appoggio si riavvia solo quando
non ha clienti a bordo.

---

## 5. Interfaccia accessibile

- **L'annuncio dice che cosa è successo e come tornare indietro**, con il nome del
  tasto configurato e non con quello predefinito.
- **ESC** nei primi dieci secondi riprende il cliente, prima di ogni altro uso del
  tasto (dopo un trasferimento il campo di composizione contiene ancora l'interno).
- **Maiusc F7** porta all'elenco e dice quanti clienti aspettano; senza clienti, o con
  la funzione spenta, parla lo stesso.
- **L'elenco compare solo quando qualcuno aspetta**, come quelli della coda e dei
  colleghi. Ogni riga si legge come una cosa sola: *«Mario Rossi per Anna Bianchi, in
  attesa da 2 minuti»*. Il tempo si aggiorna ogni quindici secondi, ma non sotto il
  cursore, per non far ripartire il lettore di schermo.
- **Tasti dell'elenco**: più o Invio riprende, diviso o Canc chiude, meno passa a un
  altro interno scrivendolo nel campo di composizione. Invio e Canc ci sono per le
  tastiere senza tastierino.
- **Control F5** aggiunge al riepilogo quanti clienti aspettano, solo se ce ne sono.
- **La guida (F1)** ha una voce apposta, «Il collega è occupato: l'attesa».

---

## 6. Architettura e file toccati

| Area | File | Che cosa |
|---|---|---|
| Dominio | `Core/Domain/ColleagueWait.cs` | Modalità, momenti del passaggio, scadenza, audio d'attesa, linea d'appoggio |
| | `Core/Domain/CallState.cs`, `CallTrigger.cs`, `CallStateMachine.cs`, `Call.cs` | Stato *in attesa del collega*; codice SIP, causa Q.850 e primo squillo della chiamata |
| | `Core/Domain/TransferRequest.cs` | Il trasferimento che aspetta il primo squillo (D13, D14) |
| Servizi | `Core/Services/ColleagueWaitService.cs` | Il servizio: presa in carico, sorveglianza, passaggio, scadenza, elenco, chiusura |
| | `Core/Services/ColleagueWaitOptions.cs` | Opzioni condivise e lettura di codici e cadenze |
| | `Core/Services/ToneCadenceDetector.cs` | Rilevatore del tono a 425 Hz |
| | `Core/Services/TransferOrchestrator.cs` | Affida il cliente al servizio quando il collega è occupato; aspetta lo squillo prima di trasferire (D13, D14); riga di registro (D15) |
| | `Core/Services/CallSessionManager.cs` | Filtro delle chiamate di sorveglianza, risposta automatica ai ritorni |
| | `Core/Speech/ColleagueWaitTexts.cs` | Le frasi |
| Telefonia | `Telephony/SipTelephonyEngine.cs` | Chiamata silenziosa, attesa locale, ascolto del tono, linea di servizio, causa Q.850 dei rifiuti |
| Audio | `Audio/SipAudioEndPoint.cs`, `FramePacer.cs`, `HoldAudioPlayer.cs`, `HoldMusicSynth.cs` | Musica e messaggio verso il cliente senza dispositivi |
| Impostazioni | `Infrastructure/AppSettings.cs` | Sezione `colleagueWait` |
| Applicazione | `App/RelayLineHost.cs`, `HoldAudioSource.cs`, `App.xaml.cs`, `LiveSettingsApplier.cs` | Interno d'appoggio, musica e messaggio, registrazione dei servizi |
| | `App/SettingsWindow.xaml(.cs)` | Scheda «Attesa su occupato» |
| | `App/MainWindow.xaml(.cs)` | Elenco, Maiusc F7, ESC, riepilogo, chiusura, aggiornamenti |

---

## 7. Regole mantenute

- **R1 — Nessun cambiamento senza scelta.** Modalità `No` di partenza; la prova
  `ConLaFunzioneSpenta_InternoOccupato_RiprendeIlChiamanteComePrima` lo tiene fermo.
- **R2 — Il cliente non resta mai senza esito**: passa, torna, va in segreteria, o
  viene passato alla riserva alla chiusura.
- **R11 — Nessun aggiornamento con clienti in attesa.**
- **R12 — Nessun numero né nome nel registro**: il registro dice che cosa è successo a
  un'attesa, non a chi. La frase che il collega sente nella modalità con annuncio si
  sintetizza senza scriverla nel registro.
- I segreti restano nell'archivio cifrato, legati al server.
- Chi blocca la sezione Chiamate con il criterio di postazione blocca anche questa.

---

## 8. Decisioni

| | Decisione | Scelta |
|---|---|---|
| D1 | Dove salvare la configurazione | In `settings.json`, sezione `colleagueWait`; nessun file `.ini` o `.yml` nuovo |
| D2 | Come si entra in attesa | Da soli, appena il collega risulta occupato durante F9; ESC riprende nei primi dieci secondi |
| D3 | Tasto dell'elenco | Maiusc F7; nell'elenco più riprende, diviso chiude, meno passa a un altro interno |
| D4 | Modalità in questa versione | Tutte quelle dell'analisi: no, auto, appoggio, linea, centralino |
| D5 | Modalità `diretto` | Non inclusa: si sovrappone al trasferimento cieco che BlindPhone già fa con Invio |
| D6 | Passaggio automatico senza collega libero | Non incluso: il cliente passa solo a un collega che squilla o risponde |
| D7 | Musica | Melodia generata dal programma, sostituibile con un WAV |
| D8 | Riepilogo serale per posta | Non incluso |
| D9 | Numeri esterni | L'attesa vale solo per gli interni (numeri fino alla lunghezza massima della scheda Chiamate) |
| D10 | Chiusura con clienti in attesa | Conferma; poi riserva, o chiusura delle chiamate se la riserva manca |
| D11 | Massimo di clienti insieme | 5 di partenza, 14 al massimo |

---

## 9. Verifiche sul centralino

Le prove automatiche simulano il motore telefonico. Sul centralino reale, con due
interni di prova e mai su una postazione in servizio:

1. **[VERIFICATO, §9-bis]** Codice SIP con cui il centralino rifiuta un interno occupato:
   non 486, ma 480 (Q.850 19) o 603 (Q.850 21), senza squillare.
2. **[DA VERIFICARE]** Se il centralino risponde comunque e fa sentire il tono, che il
   rilevatore lo riconosca con la cadenza di partenza.
3. **[DA VERIFICARE]** Che il centralino accetti il trasferimento su una chiamata che
   sta ancora squillando (passaggio «allo squillo»); se lo rifiuta, il servizio
   ripiega da solo sul passaggio alla risposta, ma conviene impostarlo direttamente.
4. **[DA VERIFICARE]** Che l'interno d'appoggio si registri con la porta scelta accanto
   a quello dell'operatore, e che il centralino ammetta abbastanza chiamate
   contemporanee sull'appoggio.
5. **[DA VERIFICARE]** Che il ritorno dall'appoggio arrivi all'interno dell'operatore
   anche con una chiamata in corso (avviso di chiamata attivo) e anche con la
   postazione in pausa di servizio, che oggi rifiuta ogni chiamata entrante.
6. **[DA VERIFICARE]** Che lo stato BLF degli interni arrivi e cambi in tempo utile.
7. **[DA VERIFICARE]** Musica e messaggio udibili e senza scatti sul telefono del
   cliente, con i codec in uso (G.711 a 8 kHz, G.722 e Opus).
8. **[DA VERIFICARE]** Codice della coda su occupato per la modalità Centralino e
   codice della segreteria, se il centralino li offre.

---

## 9-bis. Prima prova sul campo

Prova del 10 dicembre 2026, dalle 23:45 alle 24:00, con la build di debug: modalità
**Appoggio**, codici di occupato «486, 600», passaggio allo squillo,
riconoscimento del collega libero automatico. Registro della postazione del 10 dicembre.
Nell'analisi gli interni del committente sono indicati con una lettera: il repository
è pubblico.

**Il servizio dell'attesa non ha mai preso il cliente**: nel registro non c'è una sola
riga sua. I due esiti visti dal committente hanno due cause diverse.

### 9-bis.1 Che cosa è successo

| Ora | Interno | Gesto | Risposta del centralino | Esito |
|---|---|---|---|---|
| 23:51:14 | B | F9, consultazione | 603 Decline, Q.850 21, dopo 0,7 s, senza squillo | «ha rifiutato», cliente ripreso: **torna all'operatore** |
| 23:51:22 | B | seconda F9 dopo 0,8 s, semi-cieco | il REFER parte quando la consultazione ha avuto solo «100 Trying»; il centralino conferma subito | cliente consegnato all'interno che rifiuta: **cade** |
| 23:54:20 | B | doppio F9, cieco | REFER confermato subito con NOTIFY «200 OK» | **cade** |
| 23:55:42 | B | F9 | 603, Q.850 21 | **torna** |
| 23:55:46 | B | doppio F9 | conferma subito | **cade** |
| 23:57:24 | B | F9 | 603, Q.850 21 | **torna** |
| 23:57:27 | B | doppio F9 | conferma subito | **cade** |
| 23:57:53 | A, BLF «occupato» | F9 | 480 Temporarily Unavailable, Q.850 19, dopo 28 ms | **torna** |
| 23:57:57 | A | doppio F9 | conferma subito; dopo 50 ms il centralino richiama l'operatore con «trasferimento restituito» | **torna**, come chiamata entrante |
| 23:59:33 | A | doppio F9 | come sopra | **torna**, come chiamata entrante |

Prima delle 23:53:26 l'interno d'appoggio non era registrato: con il primo interno
provato il centralino rispondeva 401. Con il secondo si è registrato al primo colpo. Nella prova delle 23:51,
quindi, anche un occupato riconosciuto avrebbe riportato il cliente all'operatore
(appoggio non pronto).

### 9-bis.2 Le cause

1. **Il centralino non dice «occupato» con 486.** Per l'interno A, occupato secondo il
   BLF, risponde 480 con causa Q.850 19. Per l'interno B risponde 603 con causa Q.850 21. In
   entrambi i casi rifiuta prima di far squillare. BlindPhone traduce 480 in «nessuna
   risposta» e 603 in «rifiutato», e nessuno dei due è fra i codici di occupato. Così
   l'attesa non scatta e la consultazione si chiude come oggi: il cliente torna
   all'operatore.
2. **Il centralino conferma il trasferimento cieco prima di sapere com'è andato.**
   Al REFER risponde subito con un NOTIFY «200 OK» che chiude la sottoscrizione.
   BlindPhone non può sapere che il collega era occupato: la via dell'attesa per il
   trasferimento cieco (`DestinationBusy`) con questo centralino non scatta mai. Poi
   il centralino si comporta in due modi:
   - con l'interno A richiama l'operatore («trasferimento restituito»): **torna**;
   - con l'interno B tiene la chiamata e il cliente si perde: **cade**.
3. **Il semi-cieco parte anche prima dello squillo.** Alla seconda F9, BlindPhone
   tratta come «squilla ancora» qualunque consultazione non ancora risposta, anche
   quella che ha avuto solo «100 Trying». Alle 23:51:22 il REFER è partito circa mezzo
   secondo prima del 603.

Altre osservazioni:

- Il BLF dell'interno B non è disponibile: il centralino risponde 404 alla
  sottoscrizione. Per B il servizio userebbe le chiamate di prova ogni 20 secondi. Va
  anche chiarito se B era occupato o in «non disturbare»: il 603 senza squillo
  potrebbe voler dire anche questo.
- **Dal solo codice non si distingue l'occupato dallo spento.** Il 9 e il 10 dicembre
  hanno risposto 480 con la stessa causa Q.850 19 anche altri tre interni, in meno di
  un secondo. Dal registro non si capisce se fossero occupati o spenti, perché il loro
  BLF non era sorvegliato. La causa 19 compare anche quando il centralino chiude
  una chiamata rimasta senza risposta. Il 404 arriva solo per i numeri che non
  esistono.
- Non c'entrano con il problema due cose. La chiusura della linea dell'operatore 30–60
  secondi dopo un trasferimento riuscito c'è anche nei trasferimenti normali della
  mattina. Il 480 di `*` seguito dall'interno A, alle 23:59:55, vuol dire che il
  centralino non conosce quel codice.

### 9-bis.3 Rimedio provvisorio, senza cambiare il programma

Si aggiungono **480 e 603** ai codici di occupato: Impostazioni, «Attesa su occupato»,
gruppo «Avanzate», campo «Codici di occupato»: `486, 600, 480, 603`. Con la build
attuale basta perché la **F9 singola** (consultazione) metta il cliente in attesa.
I limiti:

- non serve al cieco e al semi-cieco, cioè alle cause 2 e 3;
- metterebbe in attesa anche il cliente diretto a un interno spento, o a un collega
  che ha lasciato squillare fino al 480 del centralino. Il cliente aspetterebbe per
  niente fino a `maxWaitSeconds` (5 minuti) prima di tornare all'operatore. E
  l'operatore sentirebbe «occupato» anche per un interno spento.

Va usato quindi **solo per la prova**, con due interni di cui si conosce lo stato. Non
va lasciato sulle postazioni in servizio.

### 9-bis.4 Correzioni (approvate l'11 dicembre 2026)

Tutte valgono **solo con l'attesa accesa e verso un interno**: con la modalità «No» il
comportamento resta quello di oggi.

| # | Decisione | Scelta |
|---|---|---|
| D12 | Quando un rifiuto vale come occupato | Valgono come occupato i codici di occupato, come oggi. 480 e 603 arrivati **prima di qualunque squillo** (nessun 180 o 183) contano come occupato **solo se il BLF del collega dice «occupato»** (o «squilla», per un'altra chiamata): è l'unico segnale che separa l'occupato dallo spento. Con il BLF «libero» o «assente» l'operatore sente «non raggiungibile» e riprende il cliente come oggi; con «fuori servizio» sente «fuori servizio»; con «non disturbare» sente «in non disturbare». Senza BLF per quell'interno (come B, per cui il centralino risponde 404) l'attesa non scatta e la frase dice «occupato o non raggiungibile»; per averla, il tecnico abilita il BLF di quell'interno sul centralino. Il 480 dopo lo squillo resta «nessuna risposta» |
| D13 | Trasferimento cieco (doppio F9, Invio, «Trasferisci subito») | BlindPhone chiama prima il collega e manda il REFER al primo squillo, come il semi-cieco di oggi. Se il collega risponde senza squillare, il REFER parte alla risposta; se in 5 secondi non arriva né squillo né rifiuto, parte comunque come prima. Se il collega rifiuta prima di squillare, il cliente va in attesa. Costa circa mezzo secondo, e il telefono del collega squilla un attimo prima della chiamata trasferita |
| D14 | Semi-cieco prima dello squillo | La seconda F9 su una consultazione che non squilla ancora aspetta il primo squillo, per al massimo 5 secondi, oppure il rifiuto. Arriva lo squillo: REFER come oggi. Arriva l'occupato: attesa |
| D15 | Registro | Una riga informativa ogni volta che la consultazione verso un interno si chiude senza risposta con l'attesa accesa, che il cliente vada in attesa o no: codice, causa Q.850, squillo sì o no, stato BLF e decisione. La riga comincia con «Consultazione». Le prossime prove si leggeranno senza ricostruire i messaggi SIP |
| D16 | Interno che si spegne durante l'attesa | Se il BLF dice «libero» o «fuori servizio» ma la chiamata di prova viene rifiutata con 480 o 603 senza squillare **due volte di fila**, l'interno non è raggiungibile. Una volta sola non basta: può essere il collega che ha appena preso un'altra chiamata, con il BLF in ritardo. L'attesa finisce subito, senza segreteria: il cliente torna all'operatore, che sente «non raggiungibile», invece di aspettare la scadenza. Il passaggio non c'entra: parte solo dopo uno squillo o una risposta |

Con D12–D14 e D16 il caso «trasferimento restituito» dell'interno A non si presenta più, perché il
REFER non parte verso un interno occupato. Per ora non si propone di riprendere in
automatico la chiamata restituita.

### 9-bis.5 Come è fatto

- **Lo squillo e la causa arrivano alla chiamata.** `Call.RemoteRingingAt` segna il
  primo 180 o 183, `Call.EndQ850Cause` la causa dell'intestazione `Reason`, letta dal
  motore SIP perché la libreria non la conosce.
- **Chi decide è il servizio dell'attesa** (`ColleagueWaitService.ClassifyRefusal`),
  con un esito per ogni caso (`RefusalVerdict`): occupato, non raggiungibile, fuori
  servizio, non disturbare, occupato o non raggiungibile, nessuno dei due. I codici
  ambigui, 480 e 603, sono un'opzione interna (`AmbiguousRefusalCodes`), non una voce
  della scheda.
- **Il BLF dell'interno di destinazione si sottoscrive durante il trasferimento**
  (`WatchCandidate`), anche se l'interno non è fra i colleghi né in rubrica. Se il
  rifiuto arriva prima della prima notifica, il servizio la aspetta per un secondo e
  mezzo (`PresenceGrace`), con il cliente ancora in attesa sulla linea dell'operatore.
- **Il trasferimento che aspetta lo squillo** è uno stato della procedura
  (`TransferSession.RingingGateUntil`). Lo chiude il primo squillo, la risposta, il
  rifiuto, ESC, oppure la scadenza di 5 secondi (`RingingGate`). Mentre aspetta,
  altre pressioni del tasto di trasferimento non fanno partire il REFER.
- **Con la modalità «No» niente di tutto questo è attivo**: le prove
  `D12_ConLaFunzioneSpenta…`, `D13_ConLaFunzioneSpenta…` e `D14_ConLaFunzioneSpenta…` lo
  tengono fermo.

---

## 10. Prove automatiche

- Correzioni D12–D16 (`AttesaSuOccupatoTests`, prove che cominciano con il numero
  della decisione):
  - **D12:** 603 e 480 senza squillo con il BLF occupato; con il BLF libero, fuori
    servizio, in non disturbare; senza BLF; notifica del BLF in ritardo; 480 dopo lo
    squillo; codice scritto dal tecnico; funzione spenta.
  - **D13:** doppio F9 al primo squillo, verso un occupato, con risposta senza
    squillo, funzione spenta, numero esterno.
  - **D14:** seconda F9 prima dello squillo, poi occupato, scadenza dei 5 secondi,
    squillo già arrivato, funzione spenta.
  - **D16:** due rifiuti con il BLF libero, squillo che azzera il conto, BLF occupato.
  - **D15:** causa Q.850 e squillo registrati sulla chiamata.
  - `CausaQ850Tests` (Windows): lettura della causa dall'intestazione `Reason`.

- `AttesaSuOccupatoTests` (Core): modalità spenta invariata, attesa sulla linea,
  richiamata e passaggio, codici aggiuntivi, tono di occupato, numeri esterni, ESC nei
  dieci secondi, elenco pieno, scadenza con ritorno e con segreteria, annuncio,
  ripiego dallo squillo alla risposta, cliente che riaggancia, passaggio ad altro
  interno, chiusura, ordine di arrivo, chiusura del programma, modalità Centralino
  riuscita e fallita, appoggio con arrivo, rifiuto e appoggio non pronto, modalità
  automatica, ripresa. Rilevatore del tono a 8, 16 e 48 kHz; lettura di cadenze e
  codici.
- `AnnouncementCoverageTests`: ogni transizione del nuovo stato ha il suo annuncio.
- `ImpostazioniRaggruppateTests`, `AccessibilitaTastieraTests`: ordine delle schede,
  tasti di accesso senza doppioni, testo di aiuto su ogni casella combinata.
