# BlindPhone — L'elenco dei colleghi scaricato da un server

**Documento tecnico: come BlindPhone potrebbe chiedere a un server, in base al centralino, quali colleghi sorvegliare. Modalità possibili, rischi e decisioni da prendere**

| | |
|---|---|
| **Versione** | 1.2, 17 dicembre 2026: la modalità E è sviluppata (§13.9). La 1.1 aveva aggiunto la modalità E, l'elenco dei colleghi nella rubrica cifrata (§13) |
| **Ambito** | Una funzione «cloud»: BlindPhone contatta un server, si presenta con l'indirizzo del centralino e riceve l'elenco dei colleghi della scheda *Colleghi*, invece di farlo scrivere a mano su ogni postazione. Che cosa serve al programma, che cosa serve al server, come si riconosce l'ente, che cosa comporta per la sicurezza e per la PA |
| **Base di codice BlindPhone** | Ramo `Principale`, commit `763652e` (versione 1.0.29.1): `ColleaguesSettings`, `ColleagueRoster`, `ShiftBoardService`, `PresenceMonitorService`, `MainWindow.ApplyColleaguesSettingsAsync`, `SettingsWindow` (scheda *Colleghi*), `ConfigurationBundle`, `ConfigurationPolicy`, `SecretStore`, `UpdateService`, `PostHogClient`, `ContactsSyncService`, `TelemetryFactsBuilder`; per la modalità E, commit `cedc26b`: `EncryptedContactFile`, `ContactExport`, `ExportContactsWindow`, l'importazione nella scheda *Rubrica* di `SettingsWindow`. Per questa analisi non è stata scritta né modificata alcuna riga di codice |
| **Documenti collegati** | [ANALISI-IMPOSTAZIONI-DA-REMOTO.md](ANALISI-IMPOSTAZIONI-DA-REMOTO.md) (la modalità C, «server di configurazione dell'ente», è la parente più vicina di questa funzione); [CONFORMITA-PA-ITALIANA.md](CONFORMITA-PA-ITALIANA.md) §3.4 e §7; per la modalità E, [ANALISI-ESPORTAZIONE-RUBRICA.md](ANALISI-ESPORTAZIONE-RUBRICA.md) |
| **Stato delle decisioni** | Tutte prese il 17 dicembre 2026, come raccomandato (§11): servizio dell'autore e server dell'ente con lo stesso protocollo, codice dell'ente più indirizzo del centralino, un elenco per centralino con eccezioni per interno, l'elenco del server sostituisce quello scritto a mano, solo interni e niente firma, indirizzo predefinito vuoto finché il servizio dell'autore non è verificato. Prima la fase 0, poi la fase 1; la fase 2 aspetta V1. Le decisioni della modalità E, E1–E4, sono prese il 17 dicembre 2026, come raccomandato (§13.8): casella dell'esportazione spuntata, l'elenco importato sostituisce quello della postazione, casella dell'importazione spuntata solo dove l'elenco manca, niente file con i soli colleghi |
| **Stato dei dati** | Il comportamento di BlindPhone è letto nel codice. Le conclusioni su privacy e qualificazione cloud sono un'analisi tecnica, non un parere legale. I punti marcati **[DA VERIFICARE]** vanno chiariti prima dello sviluppo (§12) |

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Che cosa c'è già](#2-che-cosa-cè-già)
3. [Come funzionerebbe](#3-come-funzionerebbe)
4. [Come il server riconosce l'ente](#4-come-il-server-riconosce-lente)
5. [Che cosa c'è nell'elenco, e chi lo scrive](#5-che-cosa-cè-nellelenco-e-chi-lo-scrive)
6. [Quando si scarica, e che cosa sente l'operatore](#6-quando-si-scarica-e-che-cosa-sente-loperatore)
7. [Sicurezza](#7-sicurezza)
8. [Privacy e Pubblica Amministrazione](#8-privacy-e-pubblica-amministrazione)
9. [Che cosa non fare](#9-che-cosa-non-fare)
10. [Proposta a fasi](#10-proposta-a-fasi)
11. [Decisioni](#11-decisioni)
12. [Verifiche prima dello sviluppo](#12-verifiche-prima-dello-sviluppo)
13. [Modalità E: l'elenco dei colleghi nella rubrica cifrata](#13-modalità-e-lelenco-dei-colleghi-nella-rubrica-cifrata)

---

## 1. Sintesi

**Oggi l'elenco dei colleghi si scrive a mano, postazione per postazione.** È un testo libero nella scheda *Impostazioni → Colleghi*: una riga per collega, l'interno e, se si vuole, il nome. Sta in `settings.json` dell'utente di Windows e **non viaggia nel pacchetto di configurazione**: anche l'amministratore che distribuisce tutto il resto con un `.bpcfg` deve sedersi davanti a ogni postazione per scriverlo. Quando cambia il personale, si ricomincia.

**La funzione richiesta** è che BlindPhone chieda a un server: «per questo centralino, quali colleghi?», e tenga l'elenco aggiornato da solo. Il programma ha già quasi tutto quello che serve dalla sua parte: l'elenco si riconfigura a caldo, senza riavvio, e la scheda *Colleghi* si rilegge a ogni salvataggio.

**Il punto difficile non è il programma, è la chiave.** Usata da sola, la chiave «indirizzo del centralino» ha tre problemi:

- **non identifica l'ente.** La maggior parte dei centralini sta a un indirizzo privato (`192.168.1.100`, `10.0.0.5`, `pbx.local`). Due comuni con lo stesso Yeastar allo stesso indirizzo di fabbrica riceverebbero l'uno l'elenco dell'altro;
- **non è un segreto.** Chi conosce l'indirizzo, o prova i 254 indirizzi di una rete domestica, scarica nomi e interni del personale di un ente. È un elenco di dati personali, ed è anche il materiale perfetto per farsi passare per un collega al telefono;
- **dice al server com'è fatta la rete dell'ente**: nomi e indirizzi interni del centralino, a ogni richiesta.

Serve quindi **un codice dell'ente**, consegnato all'installazione, e l'indirizzo del centralino resta come criterio per scegliere *quale* elenco dell'ente vale per quella postazione (§4).

**C'è poi una decisione di progetto da riaprire.** [CONFORMITA-PA-ITALIANA.md](CONFORMITA-PA-ITALIANA.md) §3.4 dice che BlindPhone resta interamente in sede, senza componenti SaaS, ed è anche un argomento di vendita. Un server dell'autore che conserva gli elenchi del personale degli enti e li serve per il lavoro quotidiano è un servizio cloud per la PA. Le statistiche d'uso, che già vanno a `telemetry.curti.cloud`, sono un caso diverso: non contengono dati del personale e non servono a lavorare (§8).

Le modalità possibili sono cinque, e non si escludono:

| Modalità | Che cosa fa | Che cosa serve | Sforzo (stima) | Raccomandazione |
|---|---|---|---|---|
| **A.** **Servizio dell'autore** (cloud vero) | BlindPhone scarica l'elenco da un servizio dell'autore, per esempio `blindphone.curti.cloud`, che conserva gli elenchi di tutti gli enti | Un servizio da scrivere, ospitare, proteggere e tenere aggiornato; un contratto con ogni ente (art. 28 del Regolamento) | Programma 5–7 giorni; servizio 3–5 giorni con elenchi caricati dall'autore, 2–4 settimane in più con una console per gli enti | **Sì, ma dopo la verifica legale V1** |
| **B.** **Server dell'ente**, stesso protocollo | Come A, ma l'indirizzo è un server web dell'ente: una cartella con un file JSON | Una cartella HTTPS sulla intranet, come per gli aggiornamenti | Lo stesso programma di A, nessun servizio da scrivere | **Sì, insieme ad A**: è lo stesso codice |
| **C.** **Pacchetto di configurazione** | La sezione *Colleghi* entra nel `.bpcfg` e nel criterio di blocco, e si distribuisce con criteri di gruppo o Intune | Gli strumenti che l'ente ha già | 1–2 giorni | **Sì, subito**: costa poco e non apre niente |
| **D.** **Dal centralino stesso** | BlindPhone legge l'elenco da un gruppo di interni definito sul centralino, con l'API Yeastar | L'API del centralino, con il suo piano di licenza | 3–5 giorni, solo Yeastar | Da valutare dopo V5 |
| **E.** **Nella rubrica cifrata** | Chi esporta la rubrica nel file `.bprubrica` ci mette anche l'elenco dei colleghi; chi importa quel file lo riceve (§13) | Niente: il file e la password che si usano già per portare la rubrica | 1,5–2 giorni | **Sì**, decisioni prese: nessun server, ma l'elenco si riporta a mano a ogni cambio |

La proposta (§10) è: **C subito**, poi il programma con il protocollo comune ad **A e B**, e il servizio dell'autore (A) solo dopo che un ufficio legale ha detto se ricade nella qualificazione dei servizi cloud per la PA. La modalità E, aggiunta dopo come alternativa senza cloud, non dipende da nessuna delle altre e si può sviluppare per prima.

---

## 2. Che cosa c'è già

### 2.1 L'elenco e il suo formato

`src/BlindPhone.Infrastructure/AppSettings.cs`, record `ColleaguesSettings`:

- `Monitored`: il testo della scheda, una riga per collega. Vuoto significa funzione spenta: la sezione non compare nella finestra principale e non parte nessuna verifica;
- `RefreshSeconds`: ogni quanto verificare chi c'è, 60 secondi, mai sotto 15.

`src/BlindPhone.Core/Domain/ColleagueRoster.cs` legge il testo:

- accetta `4021`, `4021 Mario Rossi`, `4021 - Mario Rossi`, `4021, Mario Rossi`, `4021: Mario Rossi`;
- salta le righe vuote e quelle che cominciano con `#`;
- toglie i doppioni e si ferma a **50 voci** (`MaxEntries`): ogni interno costa un sondaggio per giro, e oltre si sta interrogando l'organigramma;
- il nome è facoltativo: scritto vince, altrimenti si cerca in rubrica, altrimenti resta il numero;
- **l'ordine è quello scritto**, e non si riordina per stato: chi percorre l'elenco con le frecce conta le posizioni.

### 2.2 Dove si usa

- **La sezione *Colleghi* della finestra principale**, con lo stato di ciascuno (`ShiftBoardService`). Lo stato arriva dalla strada migliore disponibile: l'API del centralino, le sottoscrizioni SIP, oppure il sondaggio `OPTIONS`. **Lo stato non si conserva fra un avvio e l'altro, e non esce mai dalla postazione.**
- **Il comando che porta all'elenco** (`CTRL+ALT+C` di partenza, `HotkeyCommand.FocusColleagues`): la voce dice subito quanti sono in turno e nomina chi non c'è, poi le frecce scorrono le righe.
- **I gesti sulla riga del collega**: Invio lo chiama o, durante un trasferimento, lo sceglie come destinazione; `Alt+M` gli scrive un messaggio.
- **Le statistiche d'uso**: `TelemetryFactsBuilder` manda solo «colleghi sì o no», mai quanti né quali.

### 2.3 Si applica già a caldo

`MainWindow.ApplyColleaguesSettingsAsync` rilegge elenco e intervallo all'avvio e a ogni salvataggio delle impostazioni, chiama `ShiftBoardService.ConfigureAsync`, mostra o nasconde la sezione e la ridisegna. `ConfigureAsync` risolve i nomi in rubrica una volta, butta gli stati di chi non è più nell'elenco e aggiorna le sottoscrizioni SIP. **Un elenco arrivato dal server può passare dalla stessa strada**: non serve riscriverla.

### 2.4 Che cosa manca oggi

- **Il pacchetto non porta l'elenco.** `ConfigurationBundle.Merge` conosce account SIP, centralino, audio, accessibilità, chiamate, area di notifica, rete, rubrica e diagnostica. *Colleghi* e *Attesa su occupato* finiscono nel ramo `_ => risultato`, cioè non si applicano.
- **Il criterio di blocco non lo conosce.** `SettingsSection` non ha una voce *Colleghi*: la scheda resta sempre modificabile.
- **L'elenco è della postazione, non dell'account.** Un centralinista che copre due enti con due account SIP, su due centralini, ha un elenco solo.

### 2.5 Che cos'è «l'indirizzo del centralino» in BlindPhone

Non ce n'è uno solo. Per ogni account SIP (`SipSettings`) ci sono il **dominio** (`Domain`), il **registrar** (`Registrar`, e `EffectiveRegistrar` che ricade sul dominio), il **proxy in uscita** e il **registrar di riserva**. Poi c'è l'**host dell'API Yeastar** (`PbxSettings.Host`), che può essere lo stesso apparecchio con un altro nome. Lo stesso centralino può comparire come `pbx.comune.it`, `192.168.10.5` o `192.168.10.5:5060` su postazioni diverse dello stesso ente. Vedi D3.

### 2.6 Che cosa si può riusare

| Pezzo | Dove | Che cosa porta |
|---|---|---|
| Collegamento HTTPS | `UpdateService`, `PostHogClient` | Solo `https://`, rinvii non seguiti, tempi di connessione e di lettura, proxy di sistema |
| Server «cartella con dei file» | `UpdateSettings` | Indirizzo predefinito compilato nel programma (il portale), cambiabile dall'ente; vuoto vale come predefinito |
| Riallineamento periodico | `ContactsSyncService` | Mai durante una chiamata; se il server non risponde resta la copia dell'ultimo allineamento riuscito; il fallimento va nel registro e nella scheda, non in un allarme |
| Segreti | `SecretStore` | DPAPI con ambito utente, ogni segreto legato all'host per cui è stato inserito |
| Criterio di postazione | `MachinePolicyStore` | `HKLM\SOFTWARE\Policies\BlindPhone`, scrivibile solo da installatore e criteri di gruppo |
| Soglia degli interni | `CallSettings.MaxInternalNumberLength` | Un numero con non più di 5 cifre (di partenza) è un interno: la stessa regola della suoneria degli interni |
| Prove con un server finto | prove di `PostHogClient` | Server HTTPS sulla postazione per provare formato, rifiuti e tentativi |

---

## 3. Come funzionerebbe

### 3.1 Il giro, dalla parte della postazione

1. BlindPhone conosce tre cose: **l'indirizzo del servizio** (predefinito nel programma o scritto dall'ente), **il codice dell'ente** (§4) e **l'account SIP in uso**, da cui ricava l'indirizzo del centralino e il proprio interno.
2. Chiede, con una richiesta condizionale:

   ```http
   GET https://blindphone.curti.cloud/colleghi/v1/elenchi
   Authorization: Bearer <codice dell'ente>
   If-None-Match: "r12"
   ```

3. Il server risponde `304 Not Modified` (poche decine di byte) oppure `200` con **tutti gli elenchi dell'ente**. Il programma sceglie da solo quello che vale per sé: così il server non sa quale postazione, quale interno o quale centralino ha chiesto (§8.4).

   ```json
   {
     "formato": 1,
     "revisione": 12,
     "aggiornato": "2026-12-17T09:30:00+01:00",
     "elenchi": [
       {
         "centralini": ["pbx.comune.example.it", "192.168.10.5"],
         "interni": [],
         "colleghi": [
           { "interno": "4021", "nome": "Mario Rossi" },
           { "interno": "4022", "nome": "Ufficio tecnico, Anna Bianchi" },
           { "interno": "4100" }
         ]
       },
       {
         "centralini": ["pbx.comune.example.it", "192.168.10.5"],
         "interni": ["200", "201"],
         "colleghi": [ { "interno": "4300", "nome": "URP" } ]
       }
     ]
   }
   ```

   Un elenco con `interni` vuoto vale per tutte le postazioni di quel centralino; uno con degli interni vale solo per quelli e vince sul primo (D4).

4. Il programma **controlla tutto prima di usare qualcosa** (§7.2). Se una sola voce non va, rifiuta l'elenco intero e tiene il precedente: un elenco mezzo applicato è peggio di uno vecchio.
5. Salva una **copia locale** dell'elenco ricevuto, con revisione, data e origine. All'avvio si parte dalla copia, senza aspettare la rete.
6. Applica l'elenco con `ApplyColleaguesSettingsAsync`, con le regole di §6.2, e lo annuncia.

### 3.2 Dalla parte del server

**Il protocollo è pensato perché il server possa essere stupido.** Per B basta un file `elenchi.json` in una cartella HTTPS, protetto dall'autenticazione integrata di Windows o da nient'altro che la rete interna. Per A serve poco di più: una tabella che lega ogni codice a un ente, e il file di quell'ente. Niente base dati obbligatoria, niente sessioni, niente stato delle postazioni.

### 3.3 Nella scheda *Colleghi*

Con il servizio acceso la scheda dice da dove arriva l'elenco e lo mostra in sola lettura (con il modello R1 di §5.3):

> Elenco ricevuto da blindphone.curti.cloud, revisione 12, aggiornato il 17 dicembre alle 9 e 30. Ultimo controllo riuscito alle 11 e 02. 14 interni sorvegliati.

Sotto, un pulsante **Scarica adesso** e un campo per il **codice dell'ente** (per le installazioni singole, §4.3). L'intervallo delle verifiche resta modificabile: è una regolazione della postazione, non dell'elenco.

---

## 4. Come il server riconosce l'ente

### 4.1 Le possibilità

| | Come | Pro | Contro |
|---|---|---|---|
| **K1.** Solo l'indirizzo del centralino | Come nella richiesta | Niente da configurare | **Non accettabile da sola**: collisioni sugli indirizzi privati, nessuna protezione dell'elenco, la rete dell'ente raccontata al server (§1) |
| **K2.** **Codice dell'ente** + indirizzo | Ogni ente riceve un codice casuale lungo (128 bit, 26 caratteri in base 32). Il codice dice chi è l'ente; l'indirizzo del centralino sceglie l'elenco, sulla postazione | Nessuna collisione, revocabile, niente da fare per l'operatore | Il codice va distribuito (§4.3); chi lo copia da una postazione legge gli elenchi di quell'ente finché non si revoca |
| **K3.** Chiave per postazione | All'installazione la postazione si registra con un codice monouso e riceve una chiave sua | Si revoca il singolo PC rubato | Un passaggio di registrazione per ogni postazione, e un servizio che tiene l'elenco delle postazioni: è già la console di D in [ANALISI-IMPOSTAZIONI-DA-REMOTO.md](ANALISI-IMPOSTAZIONI-DA-REMOTO.md) |
| **K4.** Indirizzo IP pubblico di provenienza | Il server risponde solo alla rete dell'ente | Niente da distribuire | Non regge il lavoro agile né le reti regionali in cui più enti escono dallo stesso indirizzo. Solo come limite in più, mai da solo |
| **K5.** Autenticazione integrata di Windows | La postazione si presenta con l'utente di dominio | Niente da distribuire, revoca con l'account | Solo per B, sulla rete dell'ente; non attraversa Internet verso A |

**Raccomandazione: K2 per A, K5 o K2 per B.** Il programma supporta entrambi: con il codice manda l'intestazione `Authorization`, senza codice prova l'autenticazione integrata (`UseDefaultCredentials`), che verso un server dell'autore non porta niente.

### 4.2 Perché il codice e non l'indirizzo

Il codice non sostituisce l'indirizzo: lo **affianca**. Il codice risponde a «di chi sono gli elenchi»; l'indirizzo, confrontato sulla postazione con l'elenco `centralini` di ogni voce, risponde a «quale elenco vale qui». Così l'ente con due sedi e due centralini ha due elenchi con lo stesso codice, e il centralinista con due account li vede cambiare quando cambia account.

### 4.3 Come arriva il codice alla postazione

- **Con l'installatore o un criterio di gruppo**, in `HKLM\SOFTWARE\Policies\BlindPhone\Colleghi`: `Servizio` (indirizzo) e `CodiceEnte`. È la strada per chi ha cento postazioni. Lo leggono tutti gli utenti del PC, che è quello che serve.
- **Scritto nella scheda *Colleghi***, per l'installazione singola: finisce in `SecretStore`, legato all'host del servizio come le password SIP.
- **Mai in chiaro nel pacchetto `.bpcfg`**, che finisce in condivisioni, allegati e backup. Vedi D11.

---

## 5. Che cosa c'è nell'elenco, e chi lo scrive

### 5.1 I campi

| Campo | Obbligatorio | Note |
|---|---|---|
| `interno` | sì | Solo cifre, al più `MaxInternalNumberLength` (§7.2) |
| `nome` | no | Come oggi: se manca si cerca in rubrica. Al più 80 caratteri, senza caratteri di controllo |
| `pronuncia` | no, **da decidere** | Esiste già nei contatti della rubrica; servirebbe se la voce legge male un cognome. Vedi D8 |

**Non** si aggiungono stato, reparto per il raggruppamento, orari o note: la sezione oggi non li mostra, e ogni campo in più è un dato personale in più sul server.

### 5.2 Il limite di 50

`ColleagueRoster.MaxEntries` vale anche per l'elenco del server, per la stessa ragione: limita i sondaggi verso il centralino, che non cambiano se l'elenco arriva da fuori. Un elenco più lungo si **rifiuta** e lo si dice nella scheda e nel registro, invece di tagliarlo in silenzio alla cinquantesima riga. Vedi D7.

### 5.3 L'elenco del server e quello scritto a mano

| | Come | Pro | Contro |
|---|---|---|---|
| **R1.** **Sostituisce** | Con il servizio acceso vale l'elenco del server; la casella è in sola lettura. L'elenco scritto prima resta da parte e torna se il servizio si spegne | Tutte le postazioni uguali, nessuna sorpresa, niente da fondere | L'operatore non aggiunge il collega che serve solo a lui |
| **R2.** Unisce | Prima le righe del server, poi quelle dell'operatore, in un'area separata della scheda | L'operatore aggiunge | Due elenchi da spiegare; togliere una riga del server richiede una sintassi nuova; l'ordine, che conta per chi conta le posizioni, cambia quando cambia il server |
| **R3.** Predispone | Come il pacchetto: alla prima revisione e a ogni revisione nuova il testo della scheda viene riscritto, e in mezzo l'operatore lo modifica | È il modello che il pacchetto ha già | Ogni revisione cancella le modifiche dell'operatore |

Raccomandazione: **R1**. L'elenco del server è dell'ente per definizione; se un operatore ha bisogno di un collega in più, lo si aggiunge all'elenco del suo interno sul server (D4). Vedi D5.

### 5.4 Chi scrive gli elenchi sul server dell'autore

- **L'autore, su richiesta dell'ente**: l'ente manda un CSV con interni e nomi all'assistenza, l'autore lo carica. Nessuna console da scrivere; ogni modifica passa da una persona, che è anche un controllo.
- **Una console web per gli amministratori dell'ente**: autenticazione, registro delle operazioni, e dev'essere accessibile essa stessa, perché chi amministra può essere non vedente (EN 301 549, capitolo 9). Sono le 2–4 settimane in più di §1.
- **Un file mandato dall'ente con una richiesta autenticata**: una via di mezzo, ma è già un'API di scrittura da proteggere.

Con B la domanda non si pone: l'ente scrive il suo file. Vedi D12.

---

## 6. Quando si scarica, e che cosa sente l'operatore

### 6.1 Quando

- **All'avvio**, dopo che la finestra è pronta, senza farla aspettare: si parte dalla copia locale.
- **Ogni ora**, con la richiesta condizionale. Un `304` costa meno di un sondaggio `OPTIONS`. Vedi D6.
- **Al cambio di account SIP**, solo per riscegliere l'elenco dalla copia locale, senza rete.
- **Con il pulsante *Scarica adesso*** della scheda.

### 6.2 Quando si applica

- **Non mentre l'operatore percorre la sezione *Colleghi***. Righe che compaiono e spariscono sotto il cursore spostano il fuoco e cambiano il conteggio delle posizioni. Si applica quando il fuoco esce dalla sezione. **[DA VERIFICARE V6]** con NVDA e JAWS.
- **Non con le impostazioni aperte sulla scheda *Colleghi***: si rinvia alla chiusura, come propone D6 di [ANALISI-IMPOSTAZIONI-DA-REMOTO.md](ANALISI-IMPOSTAZIONI-DA-REMOTO.md).
- **Durante una chiamata si applica, ma l'annuncio aspetta la linea libera.** Ricostruire il quadro dei turni non tocca il motore telefonico. Un collega appena aggiunto può servire proprio per il trasferimento in corso.

### 6.3 Che cosa si dice

Una configurazione che cambia da sola, per chi non vede lo schermo, è indistinguibile da un guasto. Quindi, a linea libera:

> Elenco dei colleghi aggiornato dall'ente: aggiunti Mario Rossi e Anna Bianchi, tolto l'interno 4100.

Con più di tre cambiamenti si dicono i numeri, non i nomi («aggiunti 6 colleghi, tolti 2»). Il dettaglio sta nella scheda e nel registro diagnostico.

### 6.4 Quando il server non risponde o rifiuta

| Risposta | Che cosa fa la postazione |
|---|---|
| Server irraggiungibile, tempo scaduto, `5xx` | Tiene l'elenco che ha. Lo scrive nel registro e nella scheda («ultimo controllo riuscito ieri alle 17»). Nessun annuncio, come per la rubrica. Dopo 7 giorni senza un controllo riuscito, una riga nel riepilogo diagnostico |
| `404`, nessun elenco per questo ente | Il servizio è acceso ma vuoto: vale l'elenco scritto a mano, e la scheda lo dice |
| Nessun elenco per **questo** centralino | Come sopra: vale l'elenco scritto a mano |
| `401` o `403`, codice rifiutato | Il codice è stato revocato, per esempio per un PC rubato. Si cancella la copia locale e si dice una volta, a linea libera: «Il servizio dei colleghi ha rifiutato il codice dell'ente: l'elenco è stato tolto. Avvisa chi amministra le postazioni.» Vedi D10 |
| Elenco non valido (§7.2) | Si tiene il precedente, si scrive nel registro il motivo, la scheda lo dice |

### 6.5 Per l'assistenza

- **Nel riepilogo diagnostico e nel pacchetto per l'assistenza**: servizio, revisione, data dell'ultimo controllo riuscito, esito dell'ultimo tentativo, quante voci. Mai il codice dell'ente, mai i nomi.
- **Nelle statistiche d'uso**: al più «colleghi dal servizio sì o no», accanto al «colleghi sì o no» che c'è già. `TelemetryCatalog` va allargato in modo dichiarato, e la sua prova lo sorveglia.

---

## 7. Sicurezza

### 7.1 Il collegamento

- **Solo `https://`**, con la verifica del certificato sempre accesa: nessuna eccezione come `AcceptAnyCertificate`. Un server dell'ente con certificato interno è attendibile se la sua autorità è nell'archivio di Windows, come per gli aggiornamenti.
- **Nessun rinvio seguito**, tempi di connessione e di lettura come `UpdateService`, risposta di al più 256 KB.
- **Il codice dell'ente solo nell'intestazione**, mai nell'indirizzo: nell'indirizzo finirebbe nei registri dei proxy dell'ente, che spesso ispezionano anche il traffico HTTPS.

### 7.2 Che cosa si accetta nell'elenco

**L'elenco decide dove vanno le chiamate.** Invio sulla riga di un collega lo chiama, e durante un trasferimento gli passa il cliente. Un elenco falsificato potrebbe mostrare «Mario Rossi, ufficio tecnico» su un numero esterno, e il centralinista ci passerebbe le chiamate dell'ente. Per questo:

- **Si accettano solo interni**: cifre e nient'altro, al più `MaxInternalNumberLength` cifre (5 di partenza, la stessa soglia della suoneria degli interni). Niente `+`, niente prefissi, niente `sip:`, niente codici di servizio con `*` o `#`. Con questa regola il danno di un elenco falso si riduce a nomi sbagliati su interni veri, che l'operatore sente alla prima chiamata;
- nomi di al più 80 caratteri, senza caratteri di controllo e senza segni di formattazione invisibili (le stesse regole dei link di chiamata);
- al più 50 voci per elenco e 200 elenchi per ente;
- un campo `formato` più alto di quello conosciuto si rifiuta, invece di leggerne metà.

### 7.3 La firma degli elenchi

[ANALISI-IMPOSTAZIONI-DA-REMOTO.md](ANALISI-IMPOSTAZIONI-DA-REMOTO.md) §5.5 dice che HTTPS dice chi è il server, non chi ha scritto il file, e per la configurazione chiede una firma dell'ente. **Qui la conclusione è diversa**, perché l'elenco non porta né centralino, né password, né numeri esterni: con la regola di §7.2 un elenco falso non sposta chiamate fuori dall'ente. La firma proteggerebbe da un server compromesso, al prezzo di uno strumento per firmare e di una chiave da distribuire. Raccomandazione: **niente firma nella prima versione**, da rivedere se l'elenco si allarga oltre gli interni. Vedi D9.

### 7.4 Dalla parte del server dell'autore

- I codici conservati solo come impronta (SHA-256), come le password;
- limite di richieste per codice e per indirizzo, e blocco dopo i tentativi con codici sbagliati;
- registri brevi, senza intestazioni di autorizzazione;
- **un servizio separato** da `telemetry.curti.cloud` e dal portale dei download: finalità diverse, registri diversi, e una falla nell'uno non apre l'altro;
- copie di sicurezza cifrate degli elenchi, perché un elenco perso sul server è un elenco che sparisce da tutte le postazioni al primo `404`.

---

## 8. Privacy e Pubblica Amministrazione

Vale l'avvertenza di [CONFORMITA-PA-ITALIANA.md](CONFORMITA-PA-ITALIANA.md): è un'analisi tecnica, non un parere legale, da leggere con il responsabile della protezione dei dati (RPD) dell'ente e, per l'autore, con un legale.

### 8.1 Sono dati personali

Nome e interno di un dipendente, nel contesto del suo ufficio, sono dati personali. Non sono categorie particolari, ma un elenco del personale con i recapiti interni è proprio quello che serve per una truffa telefonica ben fatta.

### 8.2 Chi è il titolare

| Server | Ruoli | Che cosa serve |
|---|---|---|
| **Dell'ente** (B) | L'ente è titolare, e i dati restano sui suoi sistemi | Nient'altro che il suo registro dei trattamenti. È la situazione di oggi, con la scheda scritta a mano |
| **Dell'autore** (A) | L'ente è titolare; **l'autore è responsabile del trattamento** (art. 28 del Regolamento UE 2016/679), perché conserva gli elenchi per conto dell'ente e per lo scopo dell'ente | Un atto di nomina o una clausola nel contratto con ogni ente; il registro dei trattamenti del responsabile (art. 30, par. 2); le misure di sicurezza (art. 32); l'avviso all'ente in caso di violazione (art. 33, par. 2); l'elenco dei sub-responsabili, cioè chi ospita il server, che l'ente deve autorizzare |

**È diverso dalle statistiche d'uso.** Lì l'autore è titolare autonomo, l'ente non usa il servizio e non riceve niente ([CONFORMITA-PA-ITALIANA.md](CONFORMITA-PA-ITALIANA.md) §7.2). Qui l'ente usa il servizio per lavorare, e i dati sono del suo personale.

### 8.3 La qualificazione dei servizi cloud per la PA

[CONFORMITA-PA-ITALIANA.md](CONFORMITA-PA-ITALIANA.md) §3.4 tiene BlindPhone in sede proprio per evitare il regime di qualificazione dei servizi cloud per la PA, oggi gestito dall'Agenzia per la cybersicurezza nazionale (ACN). Sulle statistiche d'uso lo stesso documento conclude che probabilmente non vi ricadono, perché l'ente non le usa per lavorare. **Un servizio che conserva gli elenchi del personale e li serve alle postazioni per il lavoro quotidiano è, con ogni probabilità, un servizio SaaS acquistato dall'ente**, e allora potrebbe dover essere qualificato prima che un ente lo possa usare. **[DA VERIFICARE V1]**: è la verifica che decide se A si può offrire alla PA, e va fatta prima di scrivere il servizio.

Se la risposta è sì, restano tre strade: qualificare il servizio, che ha costi e tempi propri; offrirlo solo ai clienti privati; oppure offrire alla PA soltanto B e C, che non escono dall'ente.

### 8.4 Minimizzazione

- **Il server riceve il codice dell'ente e basta.** Non l'indirizzo del centralino, non l'interno, non il nome della postazione né l'utente di Windows: la scelta dell'elenco si fa sulla postazione (§3.1). L'indirizzo IP della postazione arriva comunque con la connessione, e i registri del server lo tengono il meno possibile.
- **Il server non riceve mai gli stati dei colleghi**, né chi è in linea, né quando l'operatore guarda la sezione. Se li ricevesse diventerebbe un registro di chi è alla scrivania e quando, cioè uno strumento di controllo a distanza nel senso dell'art. 4 della legge 300 del 1970, con l'accordo sindacale o l'autorizzazione che ne seguono ([CONFORMITA-PA-ITALIANA.md](CONFORMITA-PA-ITALIANA.md) §7.3). **Va scritto come regola di progetto, con una prova che lo sorvegli**, come per il catalogo delle statistiche.
- Solo i campi di §5.1.

### 8.5 L'informativa

Il personale i cui nomi sono negli elenchi va informato dall'ente (art. 13 o 14), che il servizio sia dell'autore o dell'ente: chi tiene l'elenco, perché, dove, per quanto tempo. Con A l'autore prepara un testo che l'ente può riprendere.

---

## 9. Che cosa non fare

- **Usare l'indirizzo del centralino come unica chiave.** Collisioni sugli indirizzi privati, nessuna protezione, la rete dell'ente raccontata a un server esterno.
- **Mettere il codice dell'ente nell'indirizzo della richiesta** o in chiaro nel pacchetto di configurazione.
- **Accettare numeri che non sono interni.** È l'unico modo in cui un elenco falso potrebbe portare le chiamate dell'ente fuori dall'ente.
- **Mandare al server qualcosa dello stato dei colleghi.**
- **Cambiare l'elenco in silenzio o sotto il cursore dell'operatore.**
- **Far aspettare il server all'avvio o alla scheda.** Il quadro dei turni è un di più: il telefono deve partire e squillare anche con il servizio spento.
- **Tagliare in silenzio un elenco troppo lungo**, o applicarne metà.
- **Mettere gli elenchi sullo stesso servizio delle statistiche** o del portale dei download.

---

## 10. Proposta a fasi

**Fase 0, 1–2 giorni: la sezione *Colleghi* nel pacchetto di configurazione.**

- `SettingsSection.Colleagues`, nel `.bpcfg`, nel pannello di esportazione e nel criterio di blocco.
- Chi ha criteri di gruppo o Intune distribuisce l'elenco da subito, senza server. Con l'applicazione a caldo della modalità A di [ANALISI-IMPOSTAZIONI-DA-REMOTO.md](ANALISI-IMPOSTAZIONI-DA-REMOTO.md), se decisa, arriva anche durante il turno.
- Nessuna infrastruttura e nessun rischio nuovi.

**Fase 1, 5–7 giorni: il programma.**

- Lettura del servizio e del codice da `HKLM` e dalla scheda; protocollo di §3; scelta dell'elenco per centralino e interno; copia locale; controlli di §7.2; applicazione e annunci di §6; scheda *Colleghi* con origine, stato e *Scarica adesso*; riepilogo diagnostico; statistiche.
- Prove automatiche contro un server HTTPS finto sulla postazione, come per PostHog: `200`, `304`, `401`, `404`, elenchi non validi, server che non risponde, cambio di account.
- **Funziona subito con B**: l'ente pubblica un file `elenchi.json` sulla sua intranet. Il protocollo e il formato vanno documentati in [INSTALLAZIONE.md](INSTALLAZIONE.md).
- Indirizzo predefinito del servizio: **vuoto**, finché A non c'è. Una postazione su cui nessuno scrive niente si comporta esattamente come oggi.

**Fase 2, 3–5 giorni, solo dopo V1: il servizio dell'autore.**

- Un servizio con codici, elenchi per ente, limiti di richiesta, registri brevi e copie di sicurezza (§7.4).
- Elenchi caricati dall'autore dai CSV mandati dagli enti (§5.4).
- Il contratto con gli enti (§8.2) e l'informativa (§8.5).

**Su richiesta: la console per gli enti** (2–4 settimane, accessibile), **la chiave per postazione** (K3), **la firma** (§7.3).

Le stime sono di sviluppo e prove automatiche. Non comprendono le prove con gli screen reader (V6), quelle sulla rete degli enti (V4) né il lavoro legale (V1).

---

## 11. Decisioni

Tutte prese il 17 dicembre 2026, come raccomandato: D1, D2, D4 e D5 una per una, le altre insieme.

| # | Decisione | Opzioni | Raccomandazione | Stato |
|---|---|---|---|---|
| **D1** | Chi ospita gli elenchi | (a) solo l'autore, servizio cloud; (b) solo l'ente; (c) entrambi, con lo stesso protocollo | (c): il programma è lo stesso, B si usa subito, A arriva dopo V1 | **Presa: (c)** |
| **D2** | Come il server riconosce l'ente (§4.1) | K1 solo l'indirizzo; K2 codice dell'ente + indirizzo; K3 chiave per postazione; K4 indirizzo IP di provenienza; K5 autenticazione integrata di Windows | K2 per A; K5 o K2 per B | **Presa: K2** (K5 resta possibile per B) |
| **D3** | Quale indirizzo identifica il centralino sulla postazione | (a) il registrar effettivo dell'account in uso; (b) il dominio SIP; (c) l'host dell'API Yeastar; (d) uno qualunque dei tre, confrontato con l'elenco `centralini` del server | (d), confrontando nome e indirizzo senza porta e senza maiuscole: l'ente scrive sul server tutti i nomi con cui le sue postazioni conoscono il centralino | **Presa: (d)** |
| **D4** | Granularità dell'elenco | (a) uno per centralino; (b) uno per centralino, con elenchi per singoli interni che vincono; (c) gruppi di postazioni con un nome | (b) | **Presa: (b)** |
| **D5** | Rapporto con l'elenco scritto a mano | R1 sostituisce, R2 unisce, R3 predispone (§5.3) | R1, con l'elenco scritto prima tenuto da parte | **Presa: R1** |
| **D6** | Ogni quanto si controlla | 15 minuti, 1 ora, 4 ore, una volta al giorno; più avvio e *Scarica adesso* | 1 ora, con la richiesta condizionale | **Presa: 1 ora** |
| **D7** | Elenco più lungo di 50 voci | (a) si rifiuta; (b) si taglia avvisando; (c) si alza il limite per tutti | (a) | **Presa: (a)** |
| **D8** | Campi dell'elenco | (a) interno e nome; (b) anche la pronuncia | (a), la pronuncia se un ente la chiede | **Presa: (a)** |
| **D9** | Firma degli elenchi | (a) no, grazie alla regola dei soli interni; (b) sì, chiave dell'ente; (c) sì, chiave dell'autore per A | (a) | **Presa: (a)** |
| **D10** | Codice rifiutato (`401`/`403`) | (a) si cancella la copia locale e lo si dice; (b) si tiene l'elenco fino al riavvio; (c) si tiene finché un elenco nuovo non arriva | (a): la revoca serve proprio per il PC rubato | **Presa: (a)** |
| **D11** | Dove sta il codice dell'ente | (a) `HKLM` con installatore e criteri di gruppo, più la scheda per le installazioni singole; (b) anche nel pacchetto `.bpcfg` | (a) | **Presa: (a)** |
| **D12** | Chi scrive gli elenchi sul servizio dell'autore | (a) l'autore dai CSV degli enti; (b) una console per gli enti; (c) un caricamento autenticato | (a), la console solo se gli enti la chiedono | **Presa: (a)** |
| **D13** | Indirizzo predefinito del servizio nel programma | (a) vuoto finché A non è pronto e verificato; (b) quello dell'autore da subito | (a) | **Presa: (a)** |
| **D14** | Modalità D, l'elenco da un gruppo di interni del centralino Yeastar | sì / no / dopo V5 | Dopo V5 | **Presa: dopo V5** |
| **D15** | Fase 0, la sezione *Colleghi* nel pacchetto di configurazione e nel criterio di blocco | sì / no | Sì | **Presa: sì** |

---

## 12. Verifiche prima dello sviluppo

| # | Verifica | Dove | Serve per |
|---|---|---|---|
| **V1** | **[DA VERIFICARE]** Un servizio dell'autore che conserva gli elenchi del personale e li serve alle postazioni ricade nella qualificazione dei servizi cloud per la PA dell'ACN? Con quale livello? E l'autore come responsabile del trattamento: che atto serve con ogni ente? | Un legale per l'autore; l'ufficio legale e l'RPD di un ente pilota | A, D1, fase 2 |
| **V2** | Dove è ospitato `curti.cloud` (fornitore, paese dei centri dati) e se può ospitare un servizio con autenticazione, separato da portale e statistiche | Autore | A, §8.2 sub-responsabili |
| **V3** | Quanti enti dei clienti hanno il centralino a un indirizzo privato o con un nome interno, e con quanti nomi diversi le postazioni lo conoscono | Intervista agli enti, configurazioni esistenti | D3, conferma di §1 |
| **V4** | **[DA VERIFICARE]** I proxy delle reti degli enti lasciano passare una richiesta HTTPS con intestazione `Authorization` verso `curti.cloud`? Gli aggiornamenti dal portale arrivano già, ed è un buon indizio, ma non porta intestazioni | Rete di un ente pilota | A |
| **V5** | **[DA VERIFICARE]** L'API Yeastar P-Series dà l'elenco degli interni di un gruppo, o di un reparto, con i nomi? Con quale piano di licenza? | Centralino Yeastar di prova, **non** quello di produzione | D, D14 |
| **V6** | **[DA VERIFICARE]** Che cosa sentono NVDA e JAWS quando l'elenco cambia mentre il fuoco è nella sezione *Colleghi*, e se rinviare all'uscita del fuoco basta | Postazione di sviluppo, da concordare: la prova sposta il fuoco | §6.2 |
| **V7** | Quanti centralinisti usano due account SIP su due centralini diversi, e se si aspettano l'elenco che cambia con l'account | Intervista agli enti | D3, D4 |

---

## 13. Modalità E: l'elenco dei colleghi nella rubrica cifrata

Richiesta del 17 dicembre 2026, come alternativa senza cloud: chi esporta la rubrica nel file cifrato `.bprubrica` può metterci anche l'elenco dei colleghi, e chi importa quel file lo riceve sulla sua postazione.

### 13.1 Che cosa risolve, e che cosa no

**Risolve** il caso più frequente dopo l'installazione: preparare una postazione nuova, o quella che sostituisce un PC guasto, con rubrica e colleghi in un gesto solo. Serve anche a passare l'elenco da un centralinista all'altro, e all'assistenza per preparare un file per un comune piccolo senza dominio. Non c'è nessun server, e nessun dato esce dall'ente oltre al file, che è già cifrato e già si usa per la rubrica: le questioni di §4 e §8.3 non si pongono.

**Non risolve** l'aggiornamento: quando cambia il personale si riesporta e si reimporta, a mano, postazione per postazione. Per tenere allineate molte postazioni restano C, con i criteri di gruppo, e A o B, con un server.

### 13.2 Che cosa c'è già

- `src/BlindPhone.Contacts/EncryptedContactFile.cs`. Il file comincia con una riga leggibile, poi un'intestazione con versione (oggi 1), funzione di derivazione, iterazioni, sale, nonce, lunghezza dell'etichetta e **tipo del contenuto** (oggi 1, «CSV di BlindPhone»). Segue il contenuto cifrato con AES-256-GCM, con l'intestazione autenticata insieme a lui. Il contenuto è il CSV di `ContactCsvExport`.
- **Lettura.** Una versione diversa da 1 si rifiuta con «viene da una versione di BlindPhone più recente: aggiorna BlindPhone e riprova». Un tipo di contenuto sconosciuto, invece, si rifiuta come «danneggiata».
- **Esportazione** (`ExportContactsWindow`): tutta la rubrica o i soli personali, file cifrato o CSV in chiaro, la password. I tasti di accesso usati sono T, S, C, H, P, G, O, E e L.
- **Importazione** (scheda *Rubrica* di `SettingsWindow`): il file si riconosce dalla firma, si chiede la password, si va all'anteprima. Ci sono le caselle *Sostituisci i contatti importati in precedenza dallo stesso file* e *Aggiungi alla rubrica personale* (`Alt+A`).
- [ANALISI-ESPORTAZIONE-RUBRICA.md](ANALISI-ESPORTAZIONE-RUBRICA.md), D4: preferiti, numeri rapidi, VIP e «non trasferire» non si esportano, perché farebbero credere di passare a un'altra postazione. **L'elenco dei colleghi è il caso opposto**: è fatto proprio per passare.

### 13.3 Il formato

- **La versione 2 si scrive solo quando l'elenco c'è.** Un file senza colleghi resta identico a quello di oggi (versione 1, contenuto di tipo 1) e si apre con ogni BlindPhone dalla 1.0.27. Un file con i colleghi ha versione 2 e contenuto di tipo 2. Le postazioni dalla 1.0.27 alla 1.0.29.1 lo rifiutano dicendo di aggiornare BlindPhone, che è vero, invece di dirlo danneggiato o di leggerne metà.
- **Il contenuto di tipo 2 è una sequenza di parti.** Ognuna ha un tipo (un byte) e una lunghezza (quattro byte). La parte 1 è il CSV, identico a quello di oggi; la parte 2 è l'elenco dei colleghi, testo UTF-8 nella forma di `ColleagueRoster.Format`: una riga per collega, «4021 Mario Rossi». Una parte di tipo sconosciuto si salta, così una parte aggiunta in futuro non richiede un'altra versione.
- **Tutto sta dentro la cifratura**: l'elenco è protetto come la rubrica, dalla stessa password, e un file alterato non si apre.
- **L'elenco si rilegge con `ColleagueRoster.Parse`**, con le stesse regole della scheda: righe con `#` saltate, doppioni tolti, al più 50 voci.
- **Viaggia solo l'elenco**, non l'intervallo delle verifiche: quello è una regolazione della postazione (§3.3).
- **Solo nel file cifrato.** Il CSV in chiaro non ha un posto per l'elenco senza diventare un file che Excel apre male, e un elenco del personale in chiaro è proprio quello che il file cifrato serve a evitare (§8.1).

### 13.4 Esportazione

- Nella finestra *Esporta la rubrica*, sotto la scelta della forma, c'è la casella **Includi l'elenco dei colleghi, 14 interni** (`Alt+I`, libero nella finestra). Compare solo se la postazione ha un elenco. Con il CSV in chiaro si spegne, e il testo accanto dice perché. Spuntata o no di partenza: E1.
- **Si esporta l'elenco in uso**, cioè quello salvato. Una modifica ancora da salvare nella scheda *Colleghi* non parte: il file deve dire quello che la postazione sta usando.
- Il riepilogo della finestra e l'esito lo dicono: «Rubrica esportata: 230 voci e 14 colleghi nel file cifrato *nome del file*. Comunica la password per un'altra via, mai insieme al file».
- Nel registro diagnostico finisce quanti colleghi, mai quali.
- Vale anche con *Solo i contatti personali*. Un file con i soli colleghi, senza contatti, è E4.

### 13.5 Importazione

- **L'anteprima lo dice**, dopo la password: «Il file contiene anche l'elenco dei colleghi: 14 interni».
- **Compare la casella *Importa anche l'elenco dei colleghi***, con l'effetto scritto accanto: «sostituisce i 9 interni di questa postazione», oppure «questa postazione non ha ancora un elenco». Spuntata o no di partenza: E3. Il tasto di accesso si sceglie fra quelli liberi della scheda *Rubrica*.
- **Con *Importa***, insieme ai contatti, l'elenco si scrive nelle impostazioni e si salva. La scheda *Colleghi* si aggiorna e la finestra principale riconfigura la sezione senza riavvio, con `ApplyColleaguesSettingsAsync`, che già parte a ogni salvataggio. L'esito lo dice: «Importati 230 contatti e l'elenco dei colleghi, 14 interni».
- **Se la postazione ha già un elenco**, che cosa succede è E2.
- **Il blocco.** L'importazione segue già il blocco della scheda *Rubrica*. La scheda *Colleghi* oggi non si blocca; con la fase 0 (D15) lo potrà fare, e allora la casella si spegne quando la sezione *Colleghi* è bloccata.
- **Con un servizio attivo** (A o B, D5 = R1) l'elenco della postazione è quello del servizio: la casella si spegne e dice che l'elenco arriva dal servizio dell'ente. Vale quando quelle modalità ci saranno.
- Importare due volte lo stesso file riscrive lo stesso elenco: non ci sono doppioni da temere.

### 13.6 Che cosa cambia per le postazioni installate

Niente, finché nessuno spunta la casella: un file senza colleghi ha la stessa forma di quello di oggi, e l'importazione di un file di versione 1 non mostra la casella nuova. L'unica differenza visibile è la casella nella finestra di esportazione, solo dove c'è un elenco dei colleghi.

### 13.7 Sforzo

1,5–2 giorni, prove comprese. Le prove riguardano il formato (scrittura e lettura delle due versioni, parti sconosciute saltate, file alterato, elenco oltre le 50 voci), l'esportazione e l'importazione dall'archivio al file e ritorno, e l'applicazione alla postazione. Più l'argomento *La rubrica* della guida in linea, la scheda dei tasti rapidi per `Alt+I`, il manuale e le note di versione. Un giorno in più se si sceglie E4 (b).

### 13.8 Decisioni della modalità E

Prese il 17 dicembre 2026, tutte come raccomandato. Che l'elenco viaggi solo nel file cifrato non è stato chiesto: lo dice la richiesta.

| # | Decisione | Opzioni | Raccomandazione | Stato |
|---|---|---|---|---|
| **E1** | La casella *Includi l'elenco dei colleghi* all'apertura della finestra di esportazione | (a) spuntata, quando c'è un elenco; (b) non spuntata | (a): il caso tipico è preparare un'altra postazione dello stesso ufficio, e chi importa decide comunque se applicarlo (E3) | **Presa: (a)** |
| **E2** | All'importazione, se la postazione ha già un elenco | (a) lo sostituisce, come dice il testo accanto alla casella; (b) aggiunge in coda i soli interni nuovi; (c) chiede ogni volta se sostituire o aggiungere | (a): è il modello di D5, e la casella dice prima quanti interni si perdono | **Presa: (a)** |
| **E3** | La casella *Importa anche l'elenco dei colleghi* all'apertura dell'anteprima | (a) sempre spuntata; (b) mai spuntata; (c) spuntata solo se la postazione non ha ancora un elenco | (c): su una postazione nuova arriva da solo, mentre sostituire un elenco che c'è già resta una scelta deliberata | **Presa: (c)** |
| **E4** | Un file con i soli colleghi, senza contatti | (a) no: l'elenco viaggia con la rubrica, come chiesto; (b) sì, con una terza scelta *Solo l'elenco dei colleghi* | (a) per ora; (b) se serve passare l'elenco senza toccare la rubrica di chi lo riceve | **Presa: (a)** |

### 13.9 Che cosa è stato sviluppato

Sviluppata il 17 dicembre 2026, con le decisioni E1–E4 come prese. Dove lo sviluppo si scosta da §13.3–§13.5 lo dice il punto.

**Il formato**, in `EncryptedContactFile`:

- `Encrypt(csv, colleagues, password)` scrive la versione 1 quando l'elenco è vuoto, nullo o di soli spazi, e la versione 2 altrimenti. `Encrypt(payload, password)` resta com'era.
- `Open(content, password)` restituisce un `ContactFileContent`: il CSV e l'elenco, oppure `null` come elenco quando il file non lo porta. `Decrypt` resta, e dà il solo CSV anche da un file di versione 2.
- `ReadHeader` accetta la versione 1 con il contenuto di tipo 1 e la versione 2 con il tipo 2. Un abbinamento diverso è «danneggiata»; dalla versione 3 in su, «aggiorna BlindPhone».
- Dopo la password, una parte di tipo sconosciuto si salta. Sono invece «danneggiata»: un CSV che manca, una parte ripetuta, una lunghezza negativa o che sfora, un'intestazione di parte a metà, un elenco che non è UTF-8 valido. Il contenuto decifrato si azzera appena separato nelle sue parti.

**L'esportazione:**

- `ContactExport.ExportAsync` ha il parametro facoltativo `colleagues`. L'elenco si rilegge con `ColleagueRoster.Parse`, quindi le regole sono quelle della scheda: righe con `#` saltate, doppioni tolti, al più 50 colleghi. Un elenco fatto solo di righe messe da parte lascia il file di versione 1. Nel CSV in chiaro l'elenco non va.
- `ContactExportResult` ha `Colleagues`, il numero di colleghi scritti.
- La finestra *Esporta la rubrica* ha la casella **_Includi l'elenco dei colleghi, 14 interni** (`Alt+I`). Compare solo se l'elenco salvato non è vuoto, ed è spuntata di partenza (E1).
  - Con il CSV in chiaro la casella si spegne e la spunta si toglie. Una casella spenta ma spuntata lo screen reader la legge «selezionata, non disponibile», e farebbe credere che l'elenco parta lo stesso. Tornando al file cifrato, la casella riprende la scelta dell'operatore. Il testo sotto la casella dice che cosa comporta.
  - L'annuncio all'apertura della finestra dice che con il file cifrato parte anche l'elenco, e quanti interni contiene.
- L'esito è «Rubrica esportata: 230 voci e l'elenco dei colleghi, 14 interni, nel file cifrato *nome*. Comunica la password per un'altra via, mai insieme al file». Nel registro diagnostico finisce il numero dei colleghi, mai i nomi.

**L'importazione:**

- `ContactsPasswordWindow` restituisce anche `Colleagues`.
- Nella scheda *Rubrica*, sotto *Aggiungi alla rubrica personale*, compare **Importa anche l'elenco dei colleghi, 14 interni**. Compare solo con una rubrica cifrata aperta che porta l'elenco, ed è spuntata di partenza solo se la scheda *Colleghi* è vuota (E3). L'operatore la può cambiare, e la spunta si ricalcola solo all'apertura di un altro file.
  - **Non ha un tasto di accesso.** Nella scheda restano libere solo J, Q e X, che le sue parole non contengono. La casella *Sostituisci* sta allo stesso modo. Si raggiunge con Tab, subito dopo *Aggiungi alla rubrica personale*.
  - Il testo sotto la casella dice l'effetto: «L'elenco del file, 14 interni, prende il posto di quello di questa postazione, che ha 9 interni.», oppure «Questa postazione non ha ancora un elenco dei colleghi: arriva insieme alla rubrica.». Cambiando la spunta lo si sente dire.
- All'apertura del file, l'annuncio aggiunge: «Contiene anche l'elenco dei colleghi, 14 interni: per sostituire quello di questa postazione, che ha 9 interni, spunta Importa anche l'elenco dei colleghi, sotto l'anteprima». Con la scheda *Colleghi* vuota dice invece che l'elenco arriverà insieme alla rubrica.
- **Con *Importa*, l'elenco si salva subito**, dopo che i contatti sono entrati, come i contatti entrano nell'archivio senza aspettare *Salva*. Senza questo, chiudere il pannello senza salvare toglierebbe l'elenco appena importato.
  - Il salvataggio parte dalle impostazioni correnti e cambia solo l'elenco. Le altre modifiche ancora da salvare nel pannello restano dove sono.
  - La scheda *Colleghi* si aggiorna, così un *Salva* successivo salva lo stesso elenco. La finestra principale riceve il salvataggio come ogni altro e riconfigura la sezione senza riavvio.
  - Vale anche importando nella rubrica personale.
- L'esito aggiunge «Importato anche l'elenco dei colleghi: 14 interni, al posto dei 9 di prima». Se il salvataggio non riesce lo dice, e i contatti restano importati.
- I testi stanno in `ColleaguesImportTexts`, in `BlindPhone.Core/Speech`.

**Guida e documenti.** L'argomento *La rubrica* della guida in linea spiega casella ed effetto, e l'argomento *I colleghi* rimanda a questo modo di passare l'elenco. Sono aggiornati anche [GUIDA-FUNZIONI.md](GUIDA-FUNZIONI.md) e il §11.2 di [ANALISI-ESPORTAZIONE-RUBRICA.md](ANALISI-ESPORTAZIONE-RUBRICA.md). Le note di versione si scrivono con la versione.

**Prove automatiche:**

- `ColleghiNellaRubricaCifrataTests`, 28 casi:
  - senza elenco il file resta di versione 1, della stessa lunghezza;
  - con l'elenco è di versione 2 e restituisce rubrica ed elenco;
  - `Decrypt` dà la sola rubrica;
  - nel file non si leggono i nomi;
  - con la password sbagliata o un byte cambiato il file non si apre;
  - una versione oltre la 2 dice di aggiornare;
  - versione e tipo del contenuto devono andare insieme;
  - le parti sconosciute si saltano, e l'ordine delle parti non conta;
  - sette guasti delle parti si dicono «danneggiata»;
  - l'esportazione dall'archivio applica le regole della scheda e il limite dei 50 colleghi;
  - un elenco di sole righe messe da parte lascia il file di versione 1;
  - il CSV in chiaro non porta l'elenco;
  - i testi della casella, dell'apertura e dell'esito.
- In `EsportazioneRubricaTests`, la prova della versione più recente usa ora la 3, perché la 2 esiste.

**Non verificato:** le finestre davanti allo screen reader, perché nessuna prova automatica apre una finestra WPF. La build di debug serve a questo. Le cose da provare sono:

- esportare con e senza la casella;
- passare dal file cifrato al CSV in chiaro e tornare;
- importare su una postazione senza elenco e su una con l'elenco;
- importare nella rubrica personale;
- aprire il file con la 1.0.29.1, che deve dire di aggiornare BlindPhone.
