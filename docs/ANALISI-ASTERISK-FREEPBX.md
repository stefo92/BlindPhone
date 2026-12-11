# BlindPhone — Analisi dell'integrazione con i centralini Asterisk e FreePBX

**Documento tecnico complementare a [ANALISI-BLINDPHONE.md](../ANALISI-BLINDPHONE.md) §9.3, a [PIATTAFORME-PA.md](../PIATTAFORME-PA.md) §5.1 e a [YEASTAR-INTEGRAZIONE.md](../YEASTAR-INTEGRAZIONE.md)**

| | |
|---|---|
| **Versione** | 1.1 — 30 novembre 2026 (1.0 dello stesso giorno, prima delle decisioni) |
| **Ambito** | Connettore API verso i centralini basati su Asterisk (FreePBX, PBXact, installazioni su misura): coda, stato agente, presenza degli interni, prelievo dalla coda, inclusione, correlazione fra chiamata SIP e chiamata vista dal centralino. Parcheggio come seconda fase. NethVoice escluso per ora (§14, D16) |
| **Base di codice** | Ramo `Principale`, commit `65ec584`. Nessuna riga di codice è stata scritta o modificata per questa analisi |
| **Stato delle decisioni** | **Prese con il committente il 30 novembre 2026, una per una**: elenco in §14.1. Le proposte che ne derivano, da confermare in revisione, sono in §14.2 |
| **Stato dei dati** | Documentazione ufficiale Asterisk (docs.asterisk.org) e Sangoma/FreePBX, consultata il 30 novembre 2026, e lettura del codice. Nessuna prova su un centralino. I punti marcati **[DA VERIFICARE]** richiedono una prova in laboratorio o sull'impianto del cliente prima della stima definitiva (§13) |

> **Documenti collegati**
> - [YEASTAR-INTEGRAZIONE.md](../YEASTAR-INTEGRAZIONE.md) — il connettore già scritto: modello ibrido, regola del degrado sicuro, correlazione (§9)
> - [3CX-INTEGRAZIONE.md](../3CX-INTEGRAZIONE.md), [CISCO-INTEGRAZIONE.md](../CISCO-INTEGRAZIONE.md) — gli altri centralini; il selettore di centralino è proposto in CISCO §6.1
> - [PIATTAFORME-PA.md](../PIATTAFORME-PA.md) — perché Asterisk è il secondo connettore per rapporto copertura/costo (§5.1, §7)
> - [ANALISI-PARCHEGGIO-CHIAMATE.md](ANALISI-PARCHEGGIO-CHIAMATE.md) — il parcheggio progettato su Yeastar, che su Asterisk trova un appoggio migliore (§6.8)
> - [ARCHITETTURA.md](ARCHITETTURA.md) — i punti di estensione: «Sostituire il centralino»

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Il panorama: Asterisk, FreePBX e le distribuzioni](#2-il-panorama-asterisk-freepbx-e-le-distribuzioni)
3. [Le interfacce di programmazione](#3-le-interfacce-di-programmazione)
4. [Che cosa BlindPhone ottiene già oggi con il solo SIP](#4-che-cosa-blindphone-ottiene-già-oggi-con-il-solo-sip)
5. [Architettura proposta](#5-architettura-proposta)
6. [Il connettore, funzione per funzione](#6-il-connettore-funzione-per-funzione)
7. [FreePBX: le particolarità che cambiano il progetto](#7-freepbx-le-particolarità-che-cambiano-il-progetto)
8. [NethVoice e le altre distribuzioni](#8-nethvoice-e-le-altre-distribuzioni)
9. [Sicurezza e protezione dei dati](#9-sicurezza-e-protezione-dei-dati)
10. [Mappatura sulle astrazioni e modifiche previste](#10-mappatura-sulle-astrazioni-e-modifiche-previste)
11. [Rischi](#11-rischi)
12. [Laboratorio e piano di prove](#12-laboratorio-e-piano-di-prove)
13. [Verifiche prima dello sviluppo](#13-verifiche-prima-dello-sviluppo)
14. [Decisioni](#14-decisioni)
15. [Stima](#15-stima)
16. [Fonti](#16-fonti)

---

## 1. Sintesi

Asterisk offre tre interfacce, e per il posto operatore **una sola è quella giusta: AMI**, l'Asterisk Manager Interface. È l'interfaccia su cui lavorano da vent'anni tutti i pannelli operatore del mondo Asterisk. Le altre due non bastano:

- **ARI** serve a scrivere applicazioni che prendono in mano le chiamate, e **le code non le vede**: gli eventi del modulo delle code (`app_queue`) esistono solo su AMI.
- **L'API di FreePBX** (GraphQL) è un'interfaccia di configurazione: crea e legge interni e utenti, ma non vede le chiamate in corso.

Con AMI BlindPhone arriva al **livello A completo** della tabella di [ANALISI-BLINDPHONE.md](../ANALISI-BLINDPHONE.md) §9.1, e su alcuni punti va oltre ciò che dà Yeastar:

1. **La posizione in coda c'è, ed è quella vera.** L'evento `QueueEntry` riporta `Position`, `Wait` e `Priority` di ogni chiamante, tenuti dal centralino. Su Yeastar la posizione resta spenta perché la documentazione non garantisce l'ordine dell'elenco; su Asterisk si annuncia sempre (D7).
2. **La correlazione fra il mondo SIP e il centralino è esatta, non euristica.** Asterisk restituisce, su richiesta, il `Call-ID` SIP di ogni suo canale (`CHANNEL(pjsip,call-id)`). Il correlatore Yeastar lavora per finestre di tempo e numeri di interno; qui la corrispondenza è certa. Ne discendono il prelievo, il parcheggio e l'informazione «dalla coda Anagrafe, in attesa da due minuti» sulla chiamata che squilla.
3. **Il prelievo selettivo dalla coda si può fare**, con l'azione `QueueWithdrawCaller` (Asterisk 16.25, 18.11, 19.3 e successivi) o con `Redirect`. Su Yeastar è ancora un punto aperto.
4. **Lo stato agente** c'è per intero: pausa con motivo, ingresso e uscita dalle code per gli agenti dinamici. I motivi di pausa però non sono un elenco del centralino: BlindPhone ne porta un elenco già pronto, modificabile nelle impostazioni (D9).
5. **L'inclusione torna disponibile.** Asterisk non accetta l'intestazione `Join` su cui oggi si basa la funzione, ma offre ChanSpy: con il permesso AMI di avviare chiamate, l'operatore entra nella conversazione del collega e il segnale di avviso lo sentono entrambi i presenti (§6.9, D13).
6. **La presenza di tutti gli interni arriva con una sola richiesta**, invece che con una sottoscrizione SIP per interno. E su FreePBX funziona anche la strada SIP, perché FreePBX crea un *hint* per ogni interno: il contrario del centralino in esercizio, dove ogni sottoscrizione riceve `404`.
7. **Non serve nessuna licenza.** AMI fa parte di Asterisk. Il prerequisito bloccante non è commerciale ma organizzativo: qualcuno deve creare un utente AMI e aprire la porta verso la postazione (§13, V1).

> **Da comunicare subito al cliente.** AMI è un'interfaccia potente. Con i permessi sbagliati un utente AMI può far partire chiamate verso numeri a pagamento o leggere la configurazione con le password degli interni. L'ufficio sicurezza di una PA lo chiederà, e la risposta è nel §9: **un utente per postazione, solo l'indirizzo della postazione, TLS raccomandato, nessuna delle classi pericolose**. Due eccezioni vanno dette con chiarezza, perché le ha scelte il progetto: il collegamento **può essere in chiaro** se l'ente non predispone il TLS (D5), e **l'inclusione richiede il permesso di avviare chiamate** (D13), che l'ente concede solo se la vuole. C'è infine una cosa da dire prima e non dopo: la postazione riceve dal centralino gli eventi di **tutte** le chiamate, anche quelle degli altri uffici (§9.3). Va scritto nella valutazione d'impatto dell'ente.

**Il modello resta quello di Yeastar**: il SIP fa tutto ciò su cui l'operatore preme un tasto e si aspetta una risposta immediata (rispondere, riagganciare, attesa, trasferimento), AMI dà ciò che il SIP non può dare. Se AMI cade, la postazione torna esattamente a com'è oggi su FreePBX, che è già una postazione pienamente utilizzabile (§4).

**Stima:** circa **40 giornate** per il primo rilascio completo, inclusione compresa, **19** per il minimo utile, cioè coda in sola lettura e presenza (§15). [PIATTAFORME-PA.md](../PIATTAFORME-PA.md) §5.1 indicava 20 giornate: contava la coda e lo stato agente, non la correlazione, il prelievo, l'inclusione, il selettore di centralino nelle impostazioni né il laboratorio su due versioni di FreePBX.

---

## 2. Il panorama: Asterisk, FreePBX e le distribuzioni

### 2.1 Le versioni di Asterisk

Dalla tabella ufficiale, consultata il 30 novembre 2026. La colonna di stato della pagina non è aggiornata per i rami 20 e 23; valgono le date.

| Ramo | Tipo | Uscita | Solo correzioni di sicurezza dal | Fine del supporto | Per BlindPhone |
|---|---|---|---|---|---|
| 18 | LTS | 20/10/2020 | 20/10/2024 | 20/10/2025 | Fuori supporto, ma ancora in esercizio sotto molti FreePBX 16 |
| 20 | LTS | 19/10/2022 | 19/10/2026 | 19/10/2027 | Solo sicurezza da sei settimane. Ancora il più diffuso |
| 21 | Standard | 18/10/2023 | 18/10/2025 | 18/10/2026 | Predefinito al rilascio di FreePBX 17. Fuori supporto |
| 22 | LTS | 16/10/2024 | 16/10/2028 | 16/10/2029 | **Riferimento di FreePBX 17** |
| 23 | Standard | 15/10/2025 | 15/10/2026 | 15/10/2027 | |
| 24 | LTS | 05/11/2026 | 15/10/2030 | 15/10/2031 | **Riferimento di FreePBX 18**. Uscito da poco più di tre settimane |

### 2.2 Le versioni di FreePBX

| FreePBX | Sistema | Uscita | Fine del supporto | Asterisk ammessi | Per BlindPhone |
|---|---|---|---|---|---|
| 16 | SNG7, cioè CentOS 7, fuori supporto dal 30/06/2024 | 31/10/2021 | 01/01/2027 (solo sicurezza dal 01/09/2026) | 13–20 | In dismissione, ma è l'installato di oggi. Il connettore deve funzionarci |
| 17 | Debian 12 | 02/08/2024 | 30/06/2028 | 18–23 | **Riferimento** |
| 18 | Debian 13 | Prevista l'01/01/2027 | 01/07/2030 | 22–27 | Da provare appena esce |

Nel 2027 molte amministrazioni passeranno da FreePBX 16 a 17. È una ragione in più per avere il connettore pronto su entrambe: la migrazione è il momento in cui l'IT dell'ente rimette mano al centralino e può creare l'utente AMI senza un intervento dedicato.

### 2.3 I prodotti basati su Asterisk che si incontrano nella PA

| Prodotto | Base | AMI disponibile al cliente | Nota |
|---|---|---|---|
| **FreePBX** (open source) | FreePBX + Asterisk | Sì, dal modulo degli utenti AMI | **Caso di riferimento** di questa analisi |
| **Sangoma PBXact** | FreePBX commerciale su apparato dedicato | Probabile **[DA VERIFICARE V16]** | Stessa base di FreePBX 17 |
| **Nethesis NethVoice** | FreePBX + Asterisk su NethServer | **[DA VERIFICARE V16]** | Italiano, nel catalogo CT9. Ha un proprio server CTI: §8.1. **Escluso per ora** (D16) |
| **Issabel, VitalPBX** | Asterisk | Sì | Interfaccia propria; AMI standard |
| **Asterisk su misura** | Asterisk | Sì | Senza FreePBX il §7 non si applica |
| **Sangoma Switchvox** | Asterisk, sistema chiuso | No **[DA VERIFICARE]**: ha un'API propria | Fuori da questo connettore |
| **KalliopePBX** | **[DA VERIFICARE]** | **[DA VERIFICARE]** | [PIATTAFORME-PA.md](../PIATTAFORME-PA.md) §4 lo mette fra gli Asterisk: va confermato |

### 2.4 Versioni da sostenere

Decisione (**D15**): **Asterisk 20, 22 e 24; FreePBX 16 e 17**, e 18 appena esce. Sotto Asterisk 16.25 / 18.11 manca `QueueWithdrawCaller`: il connettore lo scopre da sé e dichiara il prelievo non disponibile (§6.5), senza altre conseguenze.

La versione si legge al collegamento con l'azione `CoreSettings`, che restituisce la versione di Asterisk e quella del protocollo AMI. Va nel riepilogo diagnostico, accanto al nome del centralino.

---

## 3. Le interfacce di programmazione

### 3.1 AMI — Asterisk Manager Interface

**Come funziona.** Una connessione TCP persistente, sulla porta 5038 in chiaro o sulla 5039 con TLS (`tlsenable` in `manager.conf`). I messaggi sono testo, righe `Chiave: valore` chiuse da una riga vuota. Il programma manda **azioni**, ciascuna con un proprio `ActionID`, e riceve **risposte** con lo stesso `ActionID`; in mezzo arrivano gli **eventi**, spontanei. Gli elenchi lunghi — lo stato di una coda, gli stati di tutti gli interni — arrivano come una serie di eventi chiusa da un evento `…Complete`.

**Chi può fare cosa.** Gli utenti AMI stanno in `manager.conf`, ognuno con:

- una password (`secret`);
- gli indirizzi ammessi e respinti (`permit`, `deny`);
- le classi in **lettura**, che decidono quali eventi riceve, e in **scrittura**, che decidono quali azioni può mandare;
- i filtri sugli eventi (`eventfilter`), con una sintassi nuova raccomandata e quella vecchia a espressione regolare dichiarata superata.

L'accesso avviene con `Login` e la password, oppure con lo scambio a sfida MD5 (`Challenge`), che evita di mandare la password in chiaro quando il TLS non c'è.

**Le azioni e gli eventi che servono a BlindPhone:**

| Bisogno | Azione | Eventi |
|---|---|---|
| Fotografia di una coda | `QueueStatus` | `QueueParams`, `QueueMember`, `QueueEntry`, `QueueStatusComplete` |
| Cambiamenti della coda | — | `QueueCallerJoin`, `QueueCallerLeave`, `QueueCallerAbandon` |
| Squillo verso un agente | — | `AgentCalled`, `AgentConnect`, `AgentComplete`, `AgentRingNoAnswer` |
| Stato agente | `QueuePause` (con `Reason`), `QueueAdd`, `QueueRemove` | `QueueMemberStatus`, `QueueMemberPause`, `QueueMemberAdded`, `QueueMemberRemoved` |
| Prelievo dalla coda | `QueueWithdrawCaller`, `Redirect` | `QueueCallerLeave` |
| Presenza degli interni | `ExtensionStateList` | `ExtensionStatus` |
| Correlazione | `Getvar` di `CHANNEL(pjsip,call-id)` | `Newchannel`, `BridgeEnter`, `Hangup` |
| Parcheggio (fase 2) | `Park` (con `ParkingSpace`), `ParkedCalls` | `ParkedCall`, `UnParkedCall`, `ParkedCallTimeOut`, `ParkedCallGiveUp` |
| Trasferimento di riserva | `BlindTransfer` | `BlindTransfer` |
| Versione e tenuta | `CoreSettings`, `Ping` | — |

I campi di `QueueEntry`, uno per chiamante in attesa, sono esattamente quelli che il pannello coda già mostra: `Queue`, `Position`, `Channel`, `Uniqueid`, `CallerIDNum`, `CallerIDName`, `ConnectedLineNum`, `ConnectedLineName`, `Wait`, `Priority`.

**Pro e contro.**

| A favore | Contro |
|---|---|
| Completa: coda, agenti, interni, parcheggio, comandi sulle chiamate | Testuale e **non versionata**: i campi cambiano fra versioni (la forma attuale di `QueueEntry` è documentata dalla 16.24 e 18.10) |
| Gratuita, presente in ogni Asterisk | **Potente**: va protetta (§9) |
| Stabile da Asterisk 13 nelle parti che servono | Una connessione riceve gli eventi di tutto il centralino (§9.3) |
| Usata da tutti i pannelli operatore: è collaudata dal mercato | Su FreePBX la configurazione è generata, e va toccata nel modo giusto (§7.4) |

### 3.2 ARI — Asterisk REST Interface

REST e WebSocket sul server HTTP di Asterisk (8088, o 8089 con TLS), utenti in `ari.conf`. Le versioni recenti accettano le richieste REST sullo stesso WebSocket degli eventi (20.14, 21.9, 22.4) e possono aprire loro il WebSocket verso l'applicazione (20.15, 21.10, 22.5).

ARI è fatta per scrivere **applicazioni Stasis**: una chiamata entra nell'applicazione, e da lì la si comanda — risposta, ponte, riproduzione di messaggi. Per BlindPhone non serve, per tre ragioni:

1. **Le code non ci sono.** Gli eventi di `app_queue` (`QueueCallerJoin` e gli altri) sono eventi AMI; su ARI non arrivano.
2. **Per comandare una chiamata la chiamata deve passare dall'applicazione.** Vorrebbe dire riscrivere il dialplan di FreePBX: le code di FreePBX sono l'applicazione `Queue()` nel dialplan, non applicazioni ARI.
3. **Non c'è lo stato agente.**

ARI resta interessante per un altro prodotto — una coda gestita da BlindPhone su un Asterisk su misura — che è fuori ambito.

### 3.3 L'API di FreePBX (GraphQL e REST)

Il modulo API di FreePBX espone una GraphQL e una REST, con OAuth 2.0 a credenziali di client: token di circa un'ora, indirizzi `/admin/api/api/token` e `/admin/api/api/gql`, permessi per ambito. Sangoma stessa la dichiara in sviluppo e soggetta a cambiamenti.

Copre la **configurazione**: interni, utenti, instradamenti. Non vede le chiamate in corso, né lo stato in tempo reale delle code e degli agenti. Il supporto alle code nella GraphQL non risulta dalla documentazione pubblica **[DA VERIFICARE V17]**.

Due usi possibili, entrambi secondari:

- **la rubrica degli interni**, con nome e numero di ciascuno, senza bisogno di LDAP;
- **i nomi descrittivi delle code.** FreePBX identifica le code con un numero: AMI dice «coda 400», e il nome «Anagrafe» vive solo nella banca dati di FreePBX.

Per il primo rilascio la decisione (**D12**) è una tabella di nomi nelle impostazioni di BlindPhone: «400 = Anagrafe». La GraphQL entra in fase 2, se serve.

### 3.4 Le interfacce delle distribuzioni

NethVoice ha un proprio server CTI con REST e WebSocket: §8.1.

### 3.5 Confronto

| | **AMI** | **ARI** | **GraphQL FreePBX** |
|---|---|---|---|
| Coda in tempo reale | **Sì** | No | No |
| Stato agente, pausa con motivo | **Sì** | No | No |
| Presenza degli interni | **Sì** | Parziale (stati dei dispositivi) | No |
| Comandi sulle chiamate altrui (prelievo, parcheggio) | **Sì** | Solo su chiamate dentro l'applicazione | No |
| Nomi degli interni e delle code | Scomodo | No | **Sì** |
| Disponibile | Ogni Asterisk | Ogni Asterisk dalla 12 | Solo FreePBX |
| Licenza | Nessuna | Nessuna | Nessuna |

---

## 4. Che cosa BlindPhone ottiene già oggi con il solo SIP

BlindPhone si registra su FreePBX come un qualunque interno PJSIP. Questo è ciò che funziona **senza connettore**, ed è anche il livello a cui la postazione torna se AMI cade:

| Funzione | Su FreePBX con il solo SIP | Nota |
|---|---|---|
| Registrazione, chiamate, attesa, toni | Sì | |
| Trasferimento cieco e con annuncio (`REFER`) | Sì, se il trasferimento è consentito sull'interno | **[DA VERIFICARE V18]** |
| Segreteria (MWI) | Sì | `VoicemailNumbers` gestisce già il caso `sip:asterisk@…` |
| **Presenza degli interni** (`SUBSCRIBE` al pacchetto `dialog`) | **Sì.** FreePBX crea un *hint* per ogni interno | È il contrario del centralino in esercizio, dove ogni sottoscrizione riceve `404` ([SipDialogPresence.cs](../src/BlindPhone.Core/Services/SipDialogPresence.cs)) |
| Quadro dei colleghi in turno | Sì, dalla presenza SIP | |
| **Inclusione** (`Join`, RFC 3911) | **No** | Asterisk non gestisce l'intestazione `Join`, e i documenti `dialog-info` di Asterisk non sembrano portare gli identificativi del dialogo **[DA VERIFICARE V10]**. `ActiveDialog` risponde `null` e la funzione si dichiara già oggi non disponibile: il comportamento attuale è corretto |
| Coda | Livello C | Il codice `*47` dice a voce quanti chiamanti ci sono: audio che si sente una volta, non si ripete e non va in braille |
| Ingresso e pausa nelle code | Con i codici `*45` e `*46` | La conferma è un messaggio vocale del centralino: nessun riscontro leggibile |
| Parcheggio | Trasferimento al 70 | Lo stallo viene detto a voce. Gli stalli hanno un *hint*: la sorveglianza SIP può confermarne l'occupazione **[DA VERIFICARE V11]** |

La conclusione è importante per il progetto: **su FreePBX la postazione è già utilizzabile oggi** per chiamare, rispondere, trasferire e sapere chi è libero. Il connettore aggiunge la coda e i comandi che il SIP non ha. Questo fissa anche il degrado: AMI giù vuol dire postazione come oggi, non postazione ferma.

---

## 5. Architettura proposta

### 5.1 Principi

1. **SIP per il percorso critico, AMI per ciò che il SIP non dà.** Nessun tasto che risponde, riaggancia, mette in attesa o trasferisce dipende da AMI. È la scelta già motivata in [YEASTAR-INTEGRAZIONE.md](../YEASTAR-INTEGRAZIONE.md) §3.1: per chi si orienta con l'udito, 300 ms di silenzio dopo un tasto si leggono come «non ha funzionato».
2. **AMI giù non ferma la postazione**: si torna al §4 e lo si annuncia una volta, con gli stati di `PbxLinkStatus` che esistono già.
3. **Capacità dichiarate con onestà.** Si accende solo ciò che è stato verificato su quell'impianto, attraverso `QueueProviderCapabilities`. Un comando che non fa nulla è peggio di un comando assente.
4. **Nessuna libreria esterna**, come il connettore Yeastar: meno superficie da giustificare nel collaudo di una PA.
5. **Il core cambia il meno possibile.** Il connettore implementa `IQueueProvider`, come Yeastar. L'unica aggiunta è un'interfaccia facoltativa per l'inclusione senza `Join` (§10.2), resa necessaria dalla decisione D13.

### 5.2 Disegno d'insieme

```mermaid
flowchart LR
    subgraph BP["BlindPhone (postazione operatore)"]
        SIP["Motore SIP<br/>SIPSorcery"]
        AMI["AmiConnection<br/>TCP + TLS"]
        QP["AsteriskQueueProvider"]
        COR["AsteriskCallCorrelator"]
        CORE["Core applicativo<br/>+ accessibilità"]
        AMI --> QP
        AMI --> COR
        SIP --> CORE
        QP --> CORE
        COR --> CORE
    end

    subgraph AST["Asterisk / FreePBX"]
        EP["Interno PJSIP<br/>registrazione, audio RTP"]
        MGR["AMI :5039 TLS"]
        QUE["app_queue<br/>code e agenti"]
        HINT["hint<br/>stato degli interni"]
        PARK["res_parking<br/>stalli"]
    end

    SIP <-->|"SIP + RTP"| EP
    AMI <-->|"azioni, risposte, eventi"| MGR
    MGR --- QUE
    MGR --- HINT
    MGR --- PARK
```

### 5.3 Componenti

Un progetto nuovo, `BlindPhone.Pbx.Asterisk`, con la stessa destinazione del progetto Yeastar (`$(BandaDotNet)`, nessuna dipendenza da Windows) e lo stesso unico riferimento al core.

| Componente | Responsabilità |
|---|---|
| `AmiConnection` | Collegamento TCP o TLS (con `CertificateTrustService`), accesso con password o con sfida MD5, abbinamento delle risposte per `ActionID`, raccolta degli elenchi fino all'evento `…Complete`, `Ping` periodico, riconnessione con attesa crescente, versione con `CoreSettings` |
| `AmiParser`, `AmiMessage` | Lettura tollerante: chiavi senza distinzione di maiuscole, campi sconosciuti ignorati, campi ripetuti conservati, valori come `<unknown>` trattati come assenti |
| `AsteriskQueueProvider` | `IQueueProvider`: coda, stato agente, presenza, prelievo |
| `AsteriskCallCorrelator` | Corrispondenza fra `Call-ID` SIP, canale Asterisk e chiamante in coda (§6.4) |
| `AsteriskOptions` | Parametri e validazione, con messaggi pronunciabili come `YeastarOptions.Validate` |
| `AsteriskProfile` | Le differenze fra FreePBX e Asterisk su misura: formato dei membri di coda, contesti, metodo di ingresso nelle code (§7, §8.3) |
| `AsteriskBargeIn` | Inclusione con ChanSpy: avvio, riconoscimento della chiamata di ritorno, permesso mancante (§6.9) |
| `AsteriskParking` (fase 2) | Parcheggio (§6.8) |

**Perché scrivere il protocollo in casa** (decisione **D2**). Esistono librerie .NET per AMI (AsterNET e i suoi derivati). Non convengono: il loro modello a una classe per evento è nato sulle versioni vecchie di Asterisk e va aggiornato a ogni versione, sono una dipendenza da giustificare nel collaudo, e la parte di protocollo che serve è piccola — un lettore di righe `Chiave: valore` e un abbinamento per `ActionID`. Quello che conta davvero è provarlo bene, e si prova meglio su trascrizioni registrate da centralini veri (§12.2) che fidandosi di una libreria.

### 5.4 Ciclo di vita

È quello di `YeastarQueueProvider`, che ha già dimostrato di reggere:

1. validazione dei parametri, con un messaggio pronunciabile se manca qualcosa;
2. collegamento, accesso, `CoreSettings` per la versione, da cui dipendono alcune capacità (il prelievo);
3. primo allineamento immediato: `ExtensionStateList` e un `QueueStatus` per ogni coda sorvegliata. Senza, nei primi secondi l'operatore sentirebbe «nessuna chiamata in coda» con la coda piena;
4. gli eventi chiedono un riallineamento, l'interrogazione periodica a intervallo adattivo resta la fonte di verità (§6.1);
5. alla caduta: stato `Failed`, annuncio una volta, riconnessione, e **riallineamento completo al ritorno**, perché gli eventi persi nel frattempo non vengono recapitati in differita.

---

## 6. Il connettore, funzione per funzione

### 6.1 La coda

**Fonte di verità.** `QueueStatus` per ciascuna coda sorvegliata: un `QueueEntry` per chiamante in attesa, un `QueueMember` per agente, un `QueueParams` con i totali della coda.

**Reattività.** `QueueCallerJoin`, `QueueCallerLeave` e `QueueCallerAbandon` chiedono un riallineamento della sola coda interessata, invece di dedurre il nuovo stato dall'evento. È la scelta già fatta su Yeastar (decisione **D6**): dedurre sarebbe più rapido, ma introdurrebbe una seconda fonte di verità, e due fonti che divergono producono annunci contraddittori. Su Asterisk la scelta costa pochissimo, perché `QueueStatus` di una coda è una risposta di poche righe e arriva in millisecondi.

**Intervallo adattivo**, come su Yeastar: rado a coda vuota, fitto a coda popolata, perché è con la coda popolata che il tempo di attesa cambia ed è il dato su cui l'operatore decide.

**Quali code.** Decisione (**D18**): per impostazione predefinita quelle di cui l'interno dell'operatore è membro, ricavate dal primo `QueueStatus`; nelle impostazioni si possono aggiungere code da sorvegliare senza esserne agenti — il caso del responsabile che guarda la coda dei colleghi. Su Yeastar le code vanno elencate a mano; qui non serve.

**Da `QueueEntry` a `QueuedCaller`:**

| `QueuedCaller` | Da | Nota |
|---|---|---|
| `Id` | `Uniqueid` | Stabile per tutta la permanenza in coda: è la chiave del prelievo |
| `QueueName` | `Queue`, tradotto con la tabella dei nomi (D12) | «Coda quattrocento» non dice nulla all'operatore |
| `CallerNumber` | `CallerIDNum` | `<unknown>` diventa assente |
| `CallerName` | `CallerIDName` | Idem. FreePBX può anteporre un prefisso al nome (impostazione della coda): va bene, finisce letto |
| `WaitingSince` | adesso meno `Wait`, **memorizzato alla prima osservazione** | Stessa ragione di Yeastar: ricalcolarlo a ogni lettura lo farebbe oscillare di un secondo, e letto a voce il tempo tornerebbe indietro |
| `Position` | `Position` | Tenuta dal centralino, rispetta la priorità. **Annunciata sempre** (D7); la verifica V4 si fa comunque in laboratorio (§14.2, P2) |
| `Priority` | `Priority` | |
| `IsVip`, `IsEmergency` | Soglia di priorità configurabile | Spenta per impostazione predefinita |

`RingingCount` e `ActiveCount` di `QueueSnapshot` si ricavano dai membri: quanti squillano, quanti sono in conversazione (`InCall`). **[DA VERIFICARE V3]** i nomi esatti dei campi di `QueueMember` sulle versioni da sostenere: la pagina della documentazione ufficiale di quell'evento non era raggiungibile durante questa analisi.

### 6.2 Lo stato agente

**Lettura.** Dai `QueueMember` del `QueueStatus` e dagli eventi `QueueMemberStatus`, `QueueMemberPause`, `QueueMemberAdded`, `QueueMemberRemoved`:

| Condizione | `AgentStatus` |
|---|---|
| L'interno non è membro di nessuna coda sorvegliata | `LoggedOut` |
| `Paused` vale 1 | `Paused`, con `PausedReason` come motivo |
| In conversazione o squilla | `Busy` |
| Altrimenti | `Available` |

`WrapUp` resta non usato: Asterisk ha un tempo di riposo dopo la chiamata (`wrapuptime`), ma non risulta che lo segnali come stato **[DA VERIFICARE V3]**.

**Pausa.** `QueuePause` con `Interface` del membro, `Paused` e `Reason`, senza `Queue`: la pausa vale per tutte le code, che è quello che l'operatore si aspetta da «vado in pausa». Il motivo finisce nel registro delle code di Asterisk e quindi nei rapporti **[DA VERIFICARE V8]**.

**I motivi di pausa** non sono un elenco del centralino: Asterisk accetta un testo qualunque. Decisione (**D9**): BlindPhone porta un **elenco già compilato**, che l'ente modifica nelle impostazioni. La proposta di partenza è in §14.2 (P3). Se l'ente svuota l'elenco, l'operatore va in pausa senza motivo, come già succede su Yeastar senza motivi configurati.

**Ingresso e uscita dalle code.** Solo per gli **agenti dinamici**. Su un Asterisk su misura con `QueueAdd` e `QueueRemove`; su FreePBX con il codice `*45` (§7.2, **D8**). Un **agente statico** è sempre membro: si può mettere in pausa ma non scollegare, e il comando lo dice invece di fallire in silenzio: *«Su questa coda il tuo interno è fisso: puoi andare in pausa, non scollegarti»*.

### 6.3 La presenza degli interni

`ExtensionStateList` al collegamento dà lo stato di ogni *hint*; poi arriva un `ExtensionStatus` a ogni cambiamento.

| `Status` | `StatusText` | `PresenceState` |
|---|---|---|
| 0 | Idle | `Available` |
| 1 | InUse | `Busy` |
| 2 | Busy | `Busy`, oppure `DoNotDisturb` (V9) |
| 4 | Unavailable | `Offline` |
| 8 | Ringing | `Ringing` |
| 9 | InUse&Ringing | `Busy` |
| 16 | Hold | `Busy` |
| 17 | InUse&Hold | `Busy` |
| −1, −2 | *hint* o interno rimossi | `Unknown`, e l'interno esce dal quadro |

**Filtrare per contesto.** FreePBX crea *hint* anche per altro: l'ingresso nelle code (`*45…`), gli stalli del parcheggio. Nel quadro dei colleghi vanno solo quelli degli interni (contesto `ext-local` su FreePBX), definito dal profilo.

**«Non disturbare».** Su FreePBX l'*hint* di un interno comprende anche lo stato di «non disturbare», che appare come `Busy` **[DA VERIFICARE V9]**. Per distinguerlo basta leggere il valore che FreePBX tiene nel suo archivio interno (`DBGet`) quando l'interno risulta occupato senza chiamate. Utile per il trasferimento: «Bianchi non vuole essere disturbato» è un'informazione diversa da «Bianchi è al telefono».

**Innesto.** Il provider solleva `PresenceChanged` e dichiara `CanReadPresence`. `PresenceMonitorService` sceglie già da solo la presenza del provider quando c'è, e quella SIP altrimenti ([PresenceMonitorService.cs](../src/BlindPhone.Core/Services/PresenceMonitorService.cs), riga 146). **Nessuna modifica al core.** Il vantaggio sul SIP è una richiesta sola per tutti gli interni, invece di una sottoscrizione ciascuno con i limiti di `PresenceSubscriptionPolicy`.

### 6.4 La correlazione fra la chiamata SIP e il centralino

È il pezzo che su Yeastar resta il rischio tecnico principale ([YEASTAR-INTEGRAZIONE.md](../YEASTAR-INTEGRAZIONE.md) §9). Il `CallCorrelator` Yeastar esiste, ma oggi nessun componente dell'applicazione lo usa: il connettore Asterisk sarebbe il primo a portare la correlazione fino all'operatore.

Su Asterisk la catena è esatta:

1. un `Newchannel` con canale `PJSIP/<interno dell'operatore>-<esadecimale>` segnala una chiamata che riguarda la postazione;
2. `Getvar` sul canale con la variabile `CHANNEL(pjsip,call-id)` restituisce **il `Call-ID` SIP** di quel canale: lo stesso valore dell'intestazione dell'`INVITE` che BlindPhone riceve **[DA VERIFICARE V5]**;
3. il `Linkedid` del canale è l'identificativo del canale più vecchio della chiamata, cioè quello del chiamante esterno: lo stesso `Uniqueid` che compare in `QueueCallerJoin` e in `QueueEntry`. Da lì si sa da quale coda arriva la chiamata e quanto ha aspettato;
4. il canale della controparte, che serve per parcheggiarla o spostarla, si trova dal ponte (`BridgeEnter` con lo stesso `BridgeUniqueid`).

Il livello di fiducia è `Certain` quasi sempre. L'ambiguità resta possibile con i canali `Local` di FreePBX che si ottimizzano durante la chiamata, e dopo un trasferimento (rischio R5). Per quei casi vale la regola già scritta: **in caso di dubbio si omette il riferimento specifico**, perché un'informazione sbagliata è peggio di un'informazione mancante.

**L'annuncio della coda di provenienza.** La risposta al `Getvar` può arrivare dopo che il telefono ha cominciato a squillare. Decisione (**D19**): **non ritardare mai l'annuncio dello squillo**. La coda di provenienza e il tempo di attesa compaiono nella riga della chiamata, sul display braille e nella ripetizione dell'ultimo annuncio, appena arrivano. Esiste anche una strada senza codice, che molte installazioni usano già: il prefisso della coda nel nome del chiamante, impostato su FreePBX. Il risultato è meno preciso (non dice l'attesa) ma è gratuito.

### 6.5 Il prelievo selettivo dalla coda

Tre strade:

| Strada | Come | A favore | Contro |
|---|---|---|---|
| **A. `Redirect`** verso l'interno dell'operatore | Il canale del chiamante esce dalla coda e va all'interno, nel contesto degli interni | Funziona su ogni versione, nessuna modifica al centralino | Il chiamante passa per le regole dell'interno: se BlindPhone non risponde finisce in segreteria o nel «seguimi». Effetto sui rapporti della coda **[DA VERIFICARE V6]** |
| **B. `QueueWithdrawCaller`** | Il chiamante esce da `Queue()` con `QUEUESTATUS=WITHDRAW`, e l'informazione passata in `WithdrawInfo` resta in `QUEUE_WITHDRAW_INFO` | Uscita pulita e riconoscibile | Da sola non basta: su FreePBX, dopo `Queue()`, il dialplan va alla destinazione di riserva della coda, cioè nel posto sbagliato |
| **C. B più un contesto fornito con BlindPhone** | Poche righe di dialplan, installate dall'amministratore come destinazione personalizzata della coda: se il chiamante è stato prelevato, chiama l'interno indicato con un tempo massimo; se nessuno risponde, **rientra nella stessa coda con priorità alta**; se non è stato prelevato, prosegue verso la destinazione di riserva originale | **Nessun chiamante perso**: nel caso peggiore torna in coda davanti agli altri | Richiede all'amministratore di installare il frammento e di agganciarlo a ogni coda **[DA VERIFICARE V6]**. Richiede Asterisk 16.25, 18.11, 19.3 o successivi |

In A e in C BlindPhone sa che la chiamata sta arrivando, perché l'ha chiesta lui, e la riconosce con certezza dal `Linkedid` (§6.4): può **rispondere da solo** e dire *«Presa dalla coda: Mario Rossi»*.

Decisione (**D10**): **strada C**, e senza il frammento installato **niente prelievo** (`CanPickSpecificCall` falso, comando non offerto). La strada A resta disponibile solo come opzione sperimentale da laboratorio, come `EnableExperimentalQueuePick` su Yeastar. Il prelievo si offre solo a linea libera e dopo aver riletto la coda: il chiamante scelto potrebbe essere stato appena servito da un collega.

### 6.6 Il trasferimento di riserva

Su Asterisk il `REFER` funziona normalmente, quindi il trasferimento resta SIP. Se la verifica V18 dovesse mostrare rifiuti, `BlindTransfer` via AMI sul canale della controparte è la rete di sicurezza, come `call/transfer` su Yeastar. Due giornate, da fare solo se la verifica lo richiede.

### 6.7 La rubrica

AMI non ha una rubrica. Restano le sorgenti che BlindPhone ha già (LDAP, CSV, SQL Server, Outlook). La rubrica degli interni con i nomi si può leggere in fase 2 dalla GraphQL di FreePBX (§3.3). Su NethVoice la rubrica centralizzata potrebbe essere esposta in LDAP, e allora funzionerebbe senza scrivere nulla **[DA VERIFICARE V16]**.

### 6.8 Il parcheggio (fase 2)

[ANALISI-PARCHEGGIO-CHIAMATE.md](ANALISI-PARCHEGGIO-CHIAMATE.md) è stata progettata su Yeastar, con le decisioni prese il 20 novembre. Su Asterisk quelle decisioni trovano un appoggio migliore:

| Decisione del progetto parcheggio | Su Asterisk |
|---|---|
| Lo stallo lo sceglie BlindPhone | `Park` accetta `ParkingSpace`, lo stallo, e `Parkinglot`, il gruppo di stalli |
| Niente parcheggio senza conferma | L'evento `ParkedCall` porta lo stallo e il canale parcheggiato: conferma certa |
| Il ritorno annunciato | `ParkedCallTimeOut` |
| La ripresa da parte di un collega | `UnParkedCall`, con il canale di chi l'ha ripresa: *«Rossi ripreso dall'interno 205»* |
| L'elenco delle chiamate parcheggiate | `ParkedCalls` |
| Riserva senza API | *Hint* degli stalli via SIP: conferma possibile solo se nessun altro parcheggia nello stesso istante, altrimenti il comando si rifiuta **[DA VERIFICARE V11]** |

Si parcheggia il canale della controparte, trovato con la correlazione (§6.4), indicando l'interno dell'operatore come destinazione al termine del tempo (`TimeoutChannel`). Su FreePBX il gruppo predefinito si chiama `default`, con il 70 per parcheggiare e gli stalli dal 71 **[DA VERIFICARE V11]**. Cosa succede se lo stallo scelto è già occupato va provato: la documentazione dice che l'esecuzione «prosegue», e la conferma con `ParkedCall` serve proprio a non fidarsi.

### 6.9 L'inclusione (primo rilascio, D13)

**Dove si usa oggi.** L'inclusione nasce dentro il trasferimento: l'operatore sta passando una chiamata, la destinazione è occupata, e con un tasto entra nella conversazione del collega per avvisarlo che c'è una chiamata urgente; poi esce e completa il trasferimento. Oggi `TransferOrchestrator.BargeInAsync` chiede alla presenza gli identificativi della conversazione del collega e manda un `INVITE` con l'intestazione `Join` (RFC 3911).

**Su Asterisk quella strada è chiusa.** Asterisk non gestisce `Join`, e i suoi documenti `dialog-info` non portano gli identificativi (V10). Lo strumento standard è **ChanSpy**:

1. BlindPhone chiede via AMI un `Originate` verso **il proprio interno**, con l'applicazione ChanSpy rivolta al canale del collega e le opzioni `B` (la voce dell'operatore arriva a entrambi i presenti), `q` (nessun messaggio iniziale) ed `E` (si esce quando il collega chiude) **[DA VERIFICARE V12]**;
2. il centralino fa squillare BlindPhone; BlindPhone riconosce la chiamata che ha chiesto — dal `Call-ID` con la correlazione del §6.4 — e **risponde da sola**;
3. sulla chiamata appena risposta parte `IntrusionMonitor`, esattamente come oggi.

**Il bersaglio va indicato con il trattino finale.** ChanSpy sceglie i canali per prefisso: `PJSIP/205` includerebbe anche il 2050. Si passa `PJSIP/205-`, e prima di avviare si controlla con la presenza che il 205 sia davvero occupato, come fa oggi `ResolveBargeInTarget`.

**Solo la modalità «barge».** È l'unica ammessa, per la regola di [IntrusionMonitor.cs](../src/BlindPhone.Core/Services/IntrusionMonitor.cs): il segnale di avviso parte subito e va nella linea. In modalità «barge» il segnale immesso da BlindPhone lo sentono il collega e il suo interlocutore fin dal primo istante; in modalità di solo ascolto non lo sentirebbe nessuno, e l'inclusione diventerebbe un ascolto silenzioso. Per la stessa ragione **non si usa il codice ChanSpy di FreePBX** (555), che parte in ascolto, e l'opzione di ascolto non esiste nemmeno come parametro interno del connettore.

**Il permesso.** `Originate` richiede la classe AMI `originate`, la più pericolosa (§9.1): chi la concede permette alla postazione di avviare chiamate verso qualunque numero. L'inclusione quindi c'è solo dove l'ente la concede, e la postazione lo scopre da sé: se il centralino risponde con un permesso negato, la funzione si dichiara non disponibile e lo dice — *«Inclusione non disponibile: il centralino non consente a questa postazione di avviare chiamate»* — invece di restare un comando muto. Le condizioni di attivazione proposte sono in §14.2 (P4).

### 6.10 Le capacità dichiarate

```csharp
new QueueProviderCapabilities(
    CanReadWaitingList:    true,
    CanReadCallerIdentity: true,
    CanReadWaitTime:       true,
    CanReadPosition:       true,   // annunciata sempre (D7)
    CanPickSpecificCall:   _options.PickMode == PickMode.Context
                           && _versione.SupportsWithdraw,  // strada C installata (D10)
    CanManageAgentState:   true,   // pausa sempre; ingresso e uscita solo per gli agenti dinamici
    CanReadPresence:       true)
```

---

## 7. FreePBX: le particolarità che cambiano il progetto

### 7.1 I membri delle code sono canali `Local`

FreePBX non mette in coda `PJSIP/201`: mette `Local/201@from-queue/n`, con lo stato letto da `hint:201@ext-local`, così che alle chiamate di coda si applichino le regole dell'interno (seguimi, avviso di chiamata). Due conseguenze:

- per mettere in pausa o togliere un membro serve **la stringa esatta** con cui il centralino lo conosce. Va letta dai `QueueMember`, abbinandola all'interno, **mai costruita** **[DA VERIFICARE V3]**;
- il canale che fa squillare BlindPhone è un `PJSIP/201-…` creato dal canale `Local`, non quello che compare in `AgentCalled`. Per questo la correlazione passa dal `Linkedid` (§6.4) e non da `AgentCalled`.

### 7.2 Agenti statici e dinamici; l'ingresso con `*45`

FreePBX distingue gli **agenti statici**, sempre membri, da quelli **dinamici**, che entrano ed escono con il codice `*45` (e vanno in pausa con `*46`). Il codice esegue la logica di FreePBX: conserva lo stato fra un riavvio e l'altro, tiene accesa la spia dell'ingresso sui telefoni da tavolo, rispetta le restrizioni sugli agenti ammessi. Un `QueueAdd` mandato direttamente via AMI potrebbe scavalcarla **[DA VERIFICARE V7]**.

Decisione (**D8**): **su FreePBX l'ingresso e l'uscita passano dal codice `*45`**, composto da BlindPhone come chiamata di servizio senza audio verso l'operatore. AMI serve solo a confermare: la chiamata si chiude quando arriva `QueueMemberAdded` o `QueueMemberRemoved`, oppure allo scadere di un tempo massimo con un annuncio di esito incerto. Su un Asterisk su misura si usano `QueueAdd` e `QueueRemove`. La pausa passa sempre da `QueuePause`, perché `*46` non porta il motivo.

Come si comporta `*45` con più code (le commuta tutte? chiede il numero?) va visto sulla versione del cliente **[DA VERIFICARE V7]**.

### 7.3 I nomi delle code

Numerici. Il nome descrittivo è nella banca dati di FreePBX e AMI non lo conosce: tabella nelle impostazioni (D12), GraphQL in fase 2.

### 7.4 La configurazione generata

FreePBX rigenera i propri file di configurazione: modifiche a mano in `manager.conf` o in `extensions.conf` vanno perse al primo «Applica». Le regole per la guida all'amministratore:

- gli utenti AMI si creano dal modulo degli utenti AMI dell'interfaccia di FreePBX **[DA VERIFICARE V14]** che permetta indirizzi, classi e filtri; quello che il modulo non espone va in `manager_custom.conf`;
- il frammento di dialplan del prelievo (§6.5) va in `extensions_custom.conf`, agganciato alle code come destinazione personalizzata.

### 7.5 Il firewall di FreePBX

Il firewall integrato deve lasciar passare la porta 5039 dalle postazioni operatore, assegnandole a una zona fidata **[DA VERIFICARE V15]**.

### 7.6 FreePBX 16 su CentOS 7

Sistema fuori supporto da quasi due anni e mezzo, FreePBX 16 in sola sicurezza da settembre e a fine supporto il 1° gennaio. Il connettore deve funzionarci perché è l'installato di oggi, e il laboratorio deve averlo (§12.1). Sotto FreePBX 16 può esserci un Asterisk vecchio quanto la 13: il connettore lo deve riconoscere e ridurre le capacità invece di fallire.

---

## 8. NethVoice e le altre distribuzioni

### 8.1 NethVoice

Prodotto italiano di Nethesis, nel catalogo CT9 ([PIATTAFORME-PA.md](../PIATTAFORME-PA.md) §4), costruito su FreePBX e Asterisk dentro NethServer 7 (CentOS 7, fuori supporto) o NethServer 8 (contenitori). Ha un proprio **server CTI**, che alimenta il client NethCTI con API REST a token ed eventi su WebSocket, e una recente «NethCTI Middleware» documentata pubblicamente per autenticazione e rubrica.

Tre domande da fare a Nethesis o a un integratore **[DA VERIFICARE V16]**:

1. su NethServer 8, con Asterisk in un contenitore, **AMI è raggiungibile dalla rete** dell'ente, e si può aggiungere un utente AMI senza perdere il supporto?
2. l'API del server CTI è documentata e stabile abbastanza da reggere un client di terze parti?
3. la rubrica centralizzata è esposta in LDAP, e su quale porta?

Se la risposta alla prima è sì, NethVoice è un **profilo** dello stesso connettore. Se è no, serve un connettore a parte sul server CTI, stimato a 15–20 giornate. In entrambi i casi c'è un'occasione commerciale da non perdere: NethCTI è un client web di cui non si conosce il livello di accessibilità.

> **Decisione D16: NethVoice è escluso per ora.** Il connettore non ha un profilo NethVoice e non se ne promette il funzionamento. Le domande qui sopra restano valide per quando il tema verrà ripreso.

### 8.2 Issabel, VitalPBX, Asterisk su misura

AMI standard. Il profilo «Asterisk generico» usa `QueueAdd` e `QueueRemove`, legge i membri come li trova e non presume i contesti di FreePBX: quelli necessari (contesto degli interni, gruppo di stalli) si impostano.

### 8.3 I profili

L'impostazione **Profilo** — FreePBX o Asterisk generico — raccoglie in un punto solo le differenze dei §7 e §8: formato dei membri, metodo di ingresso nelle code, contesti, nome del gruppo di stalli. La prova del collegamento propone il profilo da sé quando riconosce FreePBX (dai contesti `from-internal` ed `ext-local`). Un profilo NethVoice si aggiungerà se e quando D16 verrà riaperta.

---

## 9. Sicurezza e protezione dei dati

### 9.1 Perché AMI va trattata con cura

Un utente AMI può, secondo le classi che gli si danno:

| Classe | Che cosa permette | Per BlindPhone |
|---|---|---|
| `originate` | Far partire chiamate verso qualunque numero: il veicolo classico delle frodi telefoniche | **Solo se l'ente vuole l'inclusione** (D13), e sapendo che AMI non permette di limitarla alla sola inclusione |
| `command`, `system` | Comandi della console del centralino, applicazioni di sistema | **Mai** |
| `config` | Leggere e scrivere i file di configurazione, password degli interni comprese | **Mai** |
| `call`, `agent` | Eventi e comandi sulle chiamate e sulle code | **Sì**, il minimo necessario |

### 9.2 Le regole proposte

Decisioni **D4** e **D5**:

- **un utente AMI per postazione**, con un nome che la identifichi. Si revoca una postazione senza toccare le altre, e il registro del centralino dice chi ha fatto che cosa;
- **solo l'indirizzo della postazione** fra quelli ammessi, tutti gli altri respinti;
- **TLS sulla 5039 raccomandato**, con il certificato verificato da `CertificateTrustService`: impronta mostrata e approvata una volta, come per il SIP su TLS e per Yeastar. **Il TCP in chiaro è ammesso anche in produzione** (D5), per gli enti che non predispongono il TLS sul centralino. In quel caso l'accesso usa sempre la sfida MD5, così la password non passa in chiaro; i dati delle chiamate sì, ed è un fatto che la postazione dichiara (§14.2, P1);
- **classi minime**: lettura `call` e `agent`, scrittura solo le classi che le azioni usate richiedono, più `originate` dove l'ente vuole l'inclusione. Quali siano esattamente, azione per azione, va confermato sulla documentazione della versione del cliente **[DA VERIFICARE V13]**;
- **filtro sugli eventi**: solo quelli della tabella del §3.1. Meno traffico, e meno dati che arrivano alla postazione;
- **la password nel deposito protetto**, legata all'indirizzo del centralino come il Client Secret di Yeastar (`GetForHost`): non si legge per un centralino diverso da quello per cui è stata inserita. Nel pacchetto di configurazione esportato non c'è, come oggi.

### 9.3 Protezione dei dati

**Gli eventi AMI riguardano tutte le chiamate del centralino**: numeri dei cittadini che chiamano qualunque ufficio, compresi quelli che chiamano i servizi sociali o la polizia locale. Il filtro sugli eventi riduce i tipi di evento, ma non può limitarli alle sole chiamate della postazione: negli eventi di coda il canale è quello del chiamante, non quello dell'operatore **[DA VERIFICARE V14]**.

Misure proposte:

- in memoria resta solo ciò che serve alle funzioni attive, e solo finché serve;
- gli eventi grezzi non si scrivono mai nel registro al livello predefinito; al livello di dettaglio passano da `LogAnonymizer`, come il resto;
- nella guida per l'ente una frase da riportare nella valutazione d'impatto: *la postazione operatore riceve dal centralino i dati di instradamento delle chiamate dell'intero impianto, li usa solo in memoria e non li conserva*. Da aggiungere a [CONFORMITA-PA-ITALIANA.md](../CONFORMITA-PA-ITALIANA.md).

### 9.4 Il carico sul centralino

Una connessione TCP per postazione e un `QueueStatus` per coda ogni 3–10 secondi. Per una decina di postazioni è trascurabile; va comunque misurato in laboratorio con venti sessioni contemporanee **[DA VERIFICARE V19]**.

---

## 10. Mappatura sulle astrazioni e modifiche previste

### 10.1 Mappatura

| Astrazione | Implementazione Asterisk | Livello |
|---|---|---|
| `IQueueProvider` | `QueueStatus` + eventi AMI | **A**, posizione compresa (D7) |
| ↳ stato agente | `QueuePause` con motivo; ingresso con `*45` (FreePBX) o `QueueAdd`/`QueueRemove` | Completo per i dinamici, sola pausa per gli statici |
| ↳ prelievo selettivo | `QueueWithdrawCaller` + contesto (strada C) | Dopo V6 |
| `IPresenceSource` | `QueuePresenceSource` sopra `ExtensionStatus` | Completo, nessuna dichiarazione degli interni; SIP di riserva |
| `IContactSource` | Invariato. GraphQL in fase 2 | — |
| `ITelephonyEngine` | SIP nativo, invariato | — |
| ↳ trasferimento di riserva | `BlindTransfer` | Solo se V18 è negativa |
| ↳ inclusione | ChanSpy «barge» con `Originate`, attraverso una nuova interfaccia facoltativa | Primo rilascio, dove l'ente concede `originate` (D13) |

**Nessuna interfaccia esistente del core cambia.** È il ritorno dell'investimento fatto tenendo `IQueueProvider` invece di scrivere codice Yeastar nel core. L'unica aggiunta è quella dell'inclusione, descritta qui sotto.

### 10.2 Modifiche, progetto per progetto

**`BlindPhone.Pbx.Asterisk`** (nuovo): i componenti del §5.3.

**`BlindPhone.Core`**:

- **un'interfaccia facoltativa per l'inclusione senza `Join`** (nome di lavoro `IPbxBargeIn`): dice se l'inclusione è disponibile e la avvia dato l'interno del collega, restituendo la chiamata da sorvegliare. `TransferOrchestrator` la usa quando la presenza non conosce la conversazione del collega — il caso di Asterisk — e continua a usare `Join` dove c'è. `IntrusionMonitor` non cambia: parte sulla chiamata restituita come parte oggi;
- testi nuovi in `AnnouncementTexts`: agente statico che non si può scollegare, esito del prelievo, ingresso nelle code non confermato, inclusione non consentita dal centralino;
- per la coda di provenienza della chiamata che squilla (D19) serve un dato in più accanto alla chiamata entrante: la forma si decide in sviluppo, senza toccare l'annuncio dello squillo.

**`BlindPhone.Infrastructure`**:

- `PbxSettings` riceve il discriminante proposto in [CISCO-INTEGRAZIONE.md](../CISCO-INTEGRAZIONE.md) §6.1: `Kind`, **obbligatorio** (decisione **D17**). Le postazioni installate non lo hanno: una **migrazione** all'aggiornamento lo scrive una volta sola, con la regola in §14.2 (P5), e il comportamento resta identico a prima;
- un blocco `Asterisk` con indirizzo, porta (5039), TLS sì o no, utente, profilo, tabella dei nomi delle code, code aggiuntive, motivi di pausa (già compilati), modalità di prelievo, inclusione consentita;
- una chiave nuova nel deposito protetto per la password AMI, accanto a `pbx.clientSecret`;
- `ConfigurationBundle` avvisa quando cambia il tipo di centralino, come oggi avvisa quando cambia l'indirizzo, e quando un pacchetto spegne il TLS di AMI, come oggi avvisa quando accende `AcceptAnyCertificate`; `MachinePolicyStore` blocca la sezione intera come già fa per `Pbx`;
- il riepilogo diagnostico mostra tipo di centralino, versione di Asterisk, profilo e, se c'è, il collegamento in chiaro.

**`BlindPhone.App`**:

- `App.CreateQueueProvider` sceglie il connettore secondo `Kind`. La sostituzione a caldo c'è già (`SwitchableQueueProvider`, `LiveSettingsApplier`);
- nella scheda del centralino delle impostazioni: la scelta del tipo e i campi Asterisk, con la stessa cura di accessibilità delle altre schede, e un pulsante **Prova il collegamento** che risponde in linguaggio naturale: *«Collegato ad Asterisk 22 su FreePBX. Vedo due code; l'interno 201 è agente dinamico della 400»*.

**Documentazione**: in [INSTALLAZIONE.md](INSTALLAZIONE.md) una sezione per l'amministratore del centralino (utente AMI, firewall, frammento del prelievo); [ARCHITETTURA.md](ARCHITETTURA.md) con il progetto nuovo; [PIATTAFORME-PA.md](../PIATTAFORME-PA.md) §5.1 con la stima aggiornata; la guida in linea.

---

## 11. Rischi

| # | Rischio | Probabilità | Impatto | Mitigazione |
|---|---|---|---|---|
| R1 | L'IT dell'ente non concede l'utente AMI | Media | Alto: niente coda | Regole del §9 pronte da consegnare; la postazione resta utilizzabile al livello del §4 |
| R2 | Differenze fra versioni e distribuzioni nei campi degli eventi | Alta | Medio | Lettore tollerante, capacità decise dalla versione, prove su trascrizioni di ogni versione sostenuta |
| R3 | FreePBX sovrascrive configurazione scritta a mano | Media | Medio | Solo moduli dell'interfaccia e file `_custom` (§7.4) |
| R4 | Centralini grandi: molti eventi per postazione | Media | Basso | Filtro sugli eventi; elaborazione fuori dal thread dell'interfaccia |
| R5 | Correlazione ambigua con i canali `Local` e dopo i trasferimenti | Media | Medio | `Linkedid`; regola del degrado sicuro |
| R6 | Chiamante perso nel prelievo | Bassa con la strada C | **Alto** | Strada C con rientro in coda; nessun prelievo senza il frammento |
| R7 | Centralino gestito da un fornitore che non dà accesso | Media | Alto | Da scoprire in pre-vendita (V1); livello del §4 |
| R8 | NethVoice non espone AMI | Media | Medio | Escluso per ora (D16); domande pronte in §8.1 |
| R9 | Rilievi di protezione dei dati sugli eventi di tutto l'impianto | Media | Medio | §9.3, scritto prima e non dopo |
| R10 | La posizione annunciata non corrisponde all'ordine di servizio con qualche strategia di coda o con le priorità (D7) | Bassa | Medio: «è il primo» detto al terzo | Verifica V4 in laboratorio comunque; se negativa si torna su D7 (§14.2, P2) |
| R11 | Postazione con il permesso `originate` compromessa: chiamate a pagamento a carico dell'ente | Bassa | **Alto** | Permesso concesso solo dove si vuole l'inclusione; indirizzo vincolato; detto per iscritto nella guida all'amministratore |
| R12 | Collegamento AMI in chiaro (D5): numeri dei chiamanti leggibili sulla rete | Media dove si sceglie il TCP | Medio | Sfida MD5 per la password; il fatto è dichiarato nella diagnostica e nel registro (§14.2, P1); il TLS resta raccomandato nella guida |

---

## 12. Laboratorio e piano di prove

### 12.1 Il laboratorio

Costo di licenza nullo:

- una macchina virtuale con **FreePBX 17** (Debian 12, Asterisk 22), installata con lo script ufficiale;
- una con **FreePBX 16** (SNG7), perché è l'installato di oggi;
- un **Asterisk 24** senza FreePBX in contenitore, per il profilo generico;
- **SIPp** per generare chiamanti in coda, e un secondo telefono software come collega.

Le prove si fanno sul laboratorio. **Le prove sul centralino reale del cliente non si fanno da qui**: si preparano, e le esegue chi ne ha la responsabilità.

### 12.2 Prove automatiche

- **Lettore del protocollo** su trascrizioni registrate dal laboratorio, una serie per Asterisk 20, 22 e 24 e per FreePBX 16 e 17: sono la garanzia contro il rischio R2, e chi aggiunge una versione aggiunge una trascrizione;
- **provider** con una connessione finta che recita eventi: traduzione dei campi, stabilità del tempo di attesa, posizione spenta finché non è verificata, riallineamento dopo la caduta, annuncio della caduta una volta sola;
- **correlatore**: chiamata diretta, da coda attraverso canali `Local`, dopo un trasferimento; ogni caso ambiguo deve dare `Ambiguous` e non una risposta sbagliata;
- **compatibilità delle impostazioni**: un `settings.json` di oggi, senza `Kind`, deve produrre il connettore Yeastar di oggi.

### 12.3 Criteri di accettazione

- un chiamante che entra in coda cambia il conteggio sulla postazione **entro un secondo**;
- dopo una caduta di AMI l'operatore sente un solo avviso, e al ritorno la coda è riallineata senza intervento;
- il motivo di pausa scelto compare nel registro delle code del centralino;
- **50 prelievi in laboratorio, nessun chiamante perso**, compresi quelli in cui l'operatore non risponde;
- **inclusione**: il collega e il suo interlocutore sentono il segnale di avviso fin dal primo istante, in ogni prova; con un utente AMI senza `originate` la postazione dice che l'inclusione non è consentita, e non tenta nulla;
- una postazione Yeastar aggiornata, e una senza centralino configurato, si comportano esattamente come prima: la migrazione di `Kind` non si sente.

---

## 13. Verifiche prima dello sviluppo

| # | Verifica | Dove | Se negativa |
|---|---|---|---|
| V1 | Chi gestisce il centralino, e se concede un utente AMI con TLS e indirizzo vincolato | Cliente, pre-vendita | **Bloccante** per il livello A. Resta il livello del §4 |
| V2 | Versioni di Asterisk e FreePBX dell'impianto | Cliente | Sotto 16.25 / 18.11 niente prelievo |
| V3 | Campi reali di `QueueMember` (interfaccia, stato, pausa, motivo, in conversazione) e formato dei membri `Local` | Laboratorio, 16 e 17 | Adattare la traduzione dello stato agente |
| V4 | `Position` rispecchia l'ordine di servizio, priorità comprese | Laboratorio | Si torna su D7 prima del rilascio |
| V5 | `CHANNEL(pjsip,call-id)` coincide con il `Call-ID` dell'`INVITE` ricevuto, anche sulle chiamate da coda | Laboratorio | Correlazione per numero e tempo, come su Yeastar |
| V6 | Prelievo: effetto sui rapporti della coda; aggancio del frammento come destinazione personalizzata; rientro in coda | Laboratorio | Prelievo non offerto |
| V7 | Comportamento di `*45` con più code; effetto di un `QueueAdd` diretto sulle spie e sulla persistenza di FreePBX | Laboratorio | Ingresso solo con il metodo che regge |
| V8 | Il motivo di `QueuePause` arriva nel registro delle code e nei rapporti | Laboratorio | Pausa senza motivo, o motivo solo locale |
| V9 | «Non disturbare» nell'*hint* di FreePBX, e lettura con `DBGet` | Laboratorio | «Occupato» anche per «non disturbare» |
| V10 | I documenti `dialog-info` di Asterisk non portano gli identificativi del dialogo | Laboratorio | Se li portano, nulla cambia: Asterisk non accetta comunque `Join` |
| V11 | `Park` con `ParkingSpace` sul gruppo di FreePBX; stallo occupato; ritorno all'operatore; *hint* degli stalli | Laboratorio | Rivedere il §6.8 prima della fase 2 |
| V12 | ChanSpy in modalità «barge» con `Originate`: opzioni `B`, `q`, `E`; chi sente il segnale e da quale istante; risposta del centralino a un utente senza `originate` | Laboratorio, **prima del primo rilascio** | Inclusione non offerta su Asterisk |
| V13 | Classi di scrittura richieste da ogni azione usata | Documentazione della versione + laboratorio | Rivedere le regole del §9.2 |
| V14 | Il modulo degli utenti AMI di FreePBX espone indirizzi e filtri; sintassi del filtro accettata dalla versione | Laboratorio | `manager_custom.conf` |
| V15 | Firewall di FreePBX e porta 5039 dalla postazione | Cliente | Regola da aggiungere |
| V16 | PBXact: AMI raggiungibile e ammessa. NethVoice: AMI, API del server CTI, rubrica in LDAP | Sangoma, integratori; Nethesis solo se D16 viene riaperta | PBXact trattato come FreePBX solo dopo la verifica |
| V17 | La GraphQL di FreePBX elenca le code con i nomi | Laboratorio | Tabella dei nomi locale, che è comunque la proposta |
| V18 | `REFER` cieco e con annuncio accettato dall'interno FreePBX | Laboratorio | Trasferimento di riserva via AMI (§6.6) |
| V19 | Carico con venti sessioni AMI e interrogazione adattiva | Laboratorio | Intervalli più lunghi, più fiducia negli eventi |

V1 e V2 vanno chieste al cliente **prima di quotare**. Le altre si fanno in laboratorio nella prima settimana, prima di scrivere il connettore.

---

## 14. Decisioni

### 14.1 Prese con il committente il 30 novembre 2026

Le diciannove decisioni sono state prese una per una. Dove la scelta è diversa dalla proposta della versione 1.0 del documento, la colonna «Proposta» lo dice e la colonna «Conseguenze» riporta che cosa cambia.

| # | Decisione | Scelta | Proposta della 1.0 | Conseguenze |
|---|---|---|---|---|
| D1 | Interfaccia | **AMI; GraphQL di FreePBX solo in fase 2**, per i nomi | Uguale | ARI esclusa: non vede le code (§3.5) |
| D2 | Protocollo AMI | **Scritto in casa** | Uguale | Nessuna dipendenza esterna, prove su trascrizioni registrate (§12.2) |
| D3 | Modello di controllo | **Ibrido, come Yeastar** | Uguale | Rispondere, attesa e trasferimento restano SIP; AMI giù riporta al §4 |
| D4 | Utente AMI | **Uno per postazione** | Uguale | Revoca singola, registro leggibile |
| D5 | Trasporto | **TLS raccomandato, TCP in chiaro ammesso anche in produzione** | TLS obbligatorio | Sfida MD5 obbligatoria senza TLS; il collegamento in chiaro è dichiarato (P1); nuovo rischio R12 |
| D6 | Fonte di verità della coda | **Eventi + `QueueStatus`** | Uguale | Come Yeastar |
| D7 | Posizione in coda | **Annunciata sempre** | Dopo la verifica V4 | `CanReadPosition` sempre vero su Asterisk; V4 si fa comunque (P2); nuovo rischio R10 |
| D8 | Ingresso nelle code su FreePBX | **Codice `*45` con conferma AMI** | Uguale | Sull'Asterisk generico `QueueAdd`/`QueueRemove` |
| D9 | Motivi di pausa | **Elenco già compilato**, modificabile | Elenco vuoto | Elenco di partenza da confermare (P3) |
| D10 | Prelievo selettivo | **`QueueWithdrawCaller` con il frammento di dialplan; `Redirect` solo sperimentale** | Uguale | Senza il frammento il prelievo non è offerto |
| D11 | Presenza | **AMI, con il SIP di riserva** | Uguale | Nessuna modifica al core |
| D12 | Nomi delle code | **Tabella nelle impostazioni** | Uguale | Senza voce in tabella si legge il numero |
| D13 | Inclusione su Asterisk | **Nel primo rilascio**, con ChanSpy «barge» | Rinviata | Una nuova interfaccia facoltativa nel core (§10.2); permesso `originate` dove l'ente la vuole; V12 prima del rilascio; condizioni di attivazione (P4); nuovo rischio R11; +4 giornate |
| D14 | Parcheggio su Asterisk | **Fase 2**, con `Park` e `ParkingSpace` | Uguale | Dentro il progetto parcheggio |
| D15 | Versioni sostenute | **Asterisk 20, 22, 24; FreePBX 16 e 17**, 18 all'uscita | Uguale | Laboratorio su FreePBX 16 e 17 e su Asterisk 24 |
| D16 | NethVoice | **Escluso per ora** | Decidere dopo V16 | Nessun profilo NethVoice; §8.1 resta come riferimento (P6) |
| D17 | Scelta del centralino nelle impostazioni | **Campo `Kind` obbligatorio**, con migrazione all'aggiornamento | `Kind` letto come Yeastar quando manca | Regola di migrazione (P5); +1 giornata |
| D18 | Code da sorvegliare | **Quelle di cui l'operatore è agente, più le aggiunte** | Uguale | Nessuna configurazione nel caso comune |
| D19 | Coda di provenienza della chiamata che squilla | **Mai ritardare lo squillo**: riga, braille, ripetizione | Uguale | Lo squillo resta l'annuncio più rapido del prodotto |

### 14.2 Proposte derivate dalle decisioni, da confermare in revisione

| # | Da | Proposta |
|---|---|---|
| P1 | D5 | **Il collegamento in chiaro si dichiara.** Quando l'impianto usa il TCP, il fatto compare nel riepilogo diagnostico e nel registro a ogni collegamento, e il pacchetto di configurazione avvisa quando spegne il TLS: la stessa regola che vale oggi per `AcceptAnyCertificate`. Senza TLS l'accesso usa **sempre** la sfida MD5, mai la password in chiaro. La guida all'amministratore continua a raccomandare il TLS |
| P2 | D7 | **La verifica V4 si fa lo stesso**, in laboratorio, con le strategie di coda usate dagli enti e con chiamanti a priorità diverse. Se mostra che la posizione non rispecchia l'ordine di servizio, si torna su D7 prima del rilascio |
| P3 | D9 | **Elenco di partenza dei motivi di pausa:** «Pausa», «Pranzo», «Riunione», «Lavoro d'ufficio». Il testo scelto è quello che finisce nel registro delle code del centralino, quindi nei rapporti dell'ente |
| P4 | D13 | **Condizioni dell'inclusione.** La funzione si offre solo se: (a) V12 è superata in laboratorio; (b) l'impianto ha acceso l'opzione «Consenti l'inclusione», spenta per impostazione predefinita perché presuppone un permesso che l'ente deve concedere sapendo che cosa concede; (c) il centralino non ha risposto con un permesso negato. Ognuno dei tre casi negativi ha la sua frase, detta quando l'operatore preme il tasto |
| P5 | D17 | **Regola di migrazione di `Kind`.** Se nella configurazione c'è già un indirizzo del centralino, `Kind` diventa Yeastar; se non c'è, diventa «Nessuno». La stessa regola vale per un pacchetto di configurazione importato e per una politica di macchina che non portano il campo. La migrazione scrive il campo una volta sola e lo annota nel registro. Il comportamento della postazione non cambia |
| P6 | D16 | **Un NethVoice che esponga AMI** probabilmente funzionerebbe con il profilo FreePBX, ma senza impegno: la prova del collegamento, se riconosce NethVoice, lo dice — *«Centralino NethVoice: collegamento possibile, ma non è fra i centralini verificati»* — invece di tacerlo **[DA VERIFICARE]** come riconoscerlo |

---

## 15. Stima

Giornate indicative, da riconfermare dopo la prima settimana di laboratorio.

| # | Funzionalità | Stima |
|---|---|---|
| 1 | `AmiConnection` e lettore del protocollo: TLS, accesso, `ActionID`, elenchi, `Ping`, riconnessione, versione | 5 gg |
| 2 | `AsteriskQueueProvider`: coda, intervallo adattivo, tabella dei nomi, code automatiche | 5 gg |
| 3 | Stato agente: pausa con motivo, ingresso con `*45` o `QueueAdd`, agenti statici | 4 gg |
| 4 | Presenza con `ExtensionStatus`, «non disturbare» | 2 gg |
| 5 | Correlazione e coda di provenienza | 4 gg |
| 6 | Prelievo: strada C, frammento di dialplan, risposta automatica | 4 gg |
| 7 | Scelta del centralino con `Kind` obbligatorio e migrazione, impostazioni accessibili, prova del collegamento | 5 gg |
| 8 | Inclusione con ChanSpy: interfaccia facoltativa nel core, riconoscimento e risposta automatica, permesso negato (D13) | 4 gg |
| 9 | Guida per l'amministratore del centralino | 1 gg |
| 10 | Laboratorio (FreePBX 16 e 17, Asterisk 24) e collaudo | 6 gg |
| | **Totale** | **≈ 40 gg** |

**Minimo utile — ≈ 19 giornate:** voci 1, 2, 4 e 7, con due giornate di laboratorio. Dà la coda completa in sola lettura e la presenza di tutti gli interni, cioè il requisito centrale del capitolato, senza dipendere dalle verifiche sul prelievo, sull'ingresso nelle code e sull'inclusione.

**Fase 2**, ciascuna decidibile a sé:

| Funzionalità | Stima |
|---|---|
| Parcheggio, parte del connettore (la parte comune è in [ANALISI-PARCHEGGIO-CHIAMATE.md](ANALISI-PARCHEGGIO-CHIAMATE.md) §13) | 5 gg |
| Trasferimento di riserva via AMI, se V18 lo richiede | 2 gg |
| Rubrica degli interni dalla GraphQL | 4 gg |
| NethVoice, se D16 viene riaperta: profilo AMI, oppure connettore sul server CTI | 2 gg, oppure 15–20 gg |

**Confronto con gli altri connettori:**

| | **Yeastar P-Series** | **3CX V20** | **Asterisk / FreePBX** |
|---|---|---|---|
| Protocollo | REST + WebSocket | REST + WebSocket | **TCP testuale (AMI)** |
| Elenco chiamanti in coda | Sì | Probabile | **Sì** |
| Tempo di attesa | Sì | No | **Sì** |
| Posizione in coda | Non garantita | Non garantita | **Sì** |
| Prelievo selettivo | Punto aperto | Da verificare | **Sì**, con il contesto |
| Correlazione SIP ↔ API | Euristica | Per apparecchio | **Esatta** (`Call-ID`) |
| Stato agente | Con motivi del centralino | Senza motivi | Con motivi locali |
| Presenza | Sì | Sì | **Sì**, e anche via SIP |
| Licenza | Enterprise / Ultimate | Piano di vertice | **Nessuna** |
| Inclusione | Con `Join`, dove il centralino riporta la conversazione | **[DA VERIFICARE]** | **ChanSpy**, con il permesso `originate` |
| Ostacolo principale | Commerciale | Commerciale | **Organizzativo e di sicurezza** |
| Stima | ≈ 40 gg | ≈ 42 gg | **≈ 40 gg**, minimo 19 |

---

## 16. Fonti

Consultate il 30 novembre 2026. Nessuna verifica su centralino reale.

**Asterisk — documentazione ufficiale**
- [Asterisk Versions](https://docs.asterisk.org/About-the-Project/Asterisk-Versions/)
- [AMI Action: QueueWithdrawCaller](https://docs.asterisk.org/Latest_API/API_Documentation/AMI_Actions/QueueWithdrawCaller/)
- [AMI Action: QueuePause](https://docs.asterisk.org/Latest_API/API_Documentation/AMI_Actions/QueuePause/)
- [AMI Action: Park](https://docs.asterisk.org/Latest_API/API_Documentation/AMI_Actions/Park/)
- [AMI Action: ExtensionStateList](https://docs.asterisk.org/Latest_API/API_Documentation/AMI_Actions/ExtensionStateList/)
- [AMI Event: QueueEntry](https://docs.asterisk.org/Latest_API/API_Documentation/AMI_Events/QueueEntry/), [QueueCallerJoin](https://docs.asterisk.org/Latest_API/API_Documentation/AMI_Events/QueueCallerJoin/), [QueueCallerLeave](https://docs.asterisk.org/Latest_API/API_Documentation/AMI_Events/QueueCallerLeave/), [QueueCallerAbandon](https://docs.asterisk.org/Latest_API/API_Documentation/AMI_Events/QueueCallerAbandon/), [AgentCalled](https://docs.asterisk.org/Latest_API/API_Documentation/AMI_Events/AgentCalled/), [ExtensionStatus](https://docs.asterisk.org/Latest_API/API_Documentation/AMI_Events/ExtensionStatus/)
- [Dialplan Application: Queue](https://docs.asterisk.org/Latest_API/API_Documentation/Dialplan_Applications/Queue/) — valori di `QUEUESTATUS`, compreso `WITHDRAW`
- [Dialplan Function: CHANNEL](https://docs.asterisk.org/Latest_API/API_Documentation/Dialplan_Functions/CHANNEL/) — `CHANNEL(pjsip,call-id)`
- [AMI Event Filtering](https://docs.asterisk.org/Configuration/Interfaces/Asterisk-Manager-Interface-AMI/AMI-Event-Filtering/)
- [ARI REST over WebSocket](https://docs.asterisk.org/Configuration/Interfaces/Asterisk-REST-Interface-ARI/ARI-REST-over-WebSocket/), [ARI Outbound WebSockets](https://docs.asterisk.org/Configuration/Interfaces/Asterisk-REST-Interface-ARI/ARI-Outbound-Websockets/)
- [Call Parking](https://docs.asterisk.org/Configuration/Features/Call-Parking/)
- [ASTERISK-21469](https://issues-archive.asterisk.org/ASTERISK-21469) — eventi delle code costruiti su Stasis, rinomina `Join`/`Leave`
- [ASTERISK-29909](https://issues-archive.asterisk.org/ASTERISK-29909) — introduzione del prelievo dalla coda

**FreePBX — Sangoma**
- [FreePBX Versions](https://sangomakb.atlassian.net/wiki/spaces/FP/pages/653197359/FreePBX+Versions) (aggiornata il 25 agosto 2026)
- [Feature Code (Default Value)](https://sangomakb.atlassian.net/wiki/spaces/PG/pages/20351168/PBX+GUI+-+Feature+Code+Default+Value)
- [GraphQL PBX APIs Documentation](https://sangomakb.atlassian.net/wiki/spaces/PG/pages/25755702/GraphQL+PBX+APIs+Documentation), [FreePBX GraphQL Provisioning Tutorial](https://sangomakb.atlassian.net/wiki/spaces/FCD/pages/10354832/FreePBX+GraphQL+Provisioning+Tutorial), [Authentication (OAuth 2.0)](https://sangomakb.atlassian.net/wiki/spaces/FP/pages/10519110)

**NethVoice — Nethesis**
- [ns8-nethvoice](https://github.com/nethesis/ns8-nethvoice) — NethVoice su NethServer 8
- [NethCTI Middleware API](https://bump.sh/nethesis/doc/nethcti-middleware/)
- Pagina [NethVoice](https://ns8.nethserver.org/en/latest/nethvoice.html) della documentazione NethServer 8: non raggiungibile durante l'analisi

**Altro**
- [RFC 3911](https://www.rfc-editor.org/rfc/rfc3911.html) — intestazione `Join`
- `manager.conf.sample` di Asterisk — classi di lettura e scrittura, TLS sulla 5039
