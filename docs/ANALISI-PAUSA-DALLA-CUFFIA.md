# BlindPhone — Le chiamate messe in pausa dalla cuffia Jabra

**Perché il 5 dicembre 2026, sull'interno 50, ogni chiamata a cui si rispondeva andava in attesa da sola, e tornava in attesa a ogni ripresa, senza che l'operatore desse il comando**

| | |
|---|---|
| **Versione** | 1.1, 5 dicembre 2026. La 1.0 era la sola analisi; questa registra le decisioni e lo sviluppo nella 1.0.26.2 (§11) |
| **Ambito** | Da dove arriva il comando di attesa, perché BlindPhone lo esegue e perché il guasto comincia il 5 dicembre; le correzioni possibili |
| **Sintomo segnalato** | Le chiamate vengono messe in pausa senza che l'operatore digiti il comando |
| **Postazione** | Interno 50, BlindPhone 1.0.26.1 beta, Windows 10.0.22621. Centralino FreePBX 14.0.13.28 con Asterisk 13.38.3, `172.16.20.3:5062` su TCP. Cuffia Jabra Evolve2 75 con la chiavetta Jabra Link 380. Pulsanti della cuffia attivi, cuffia «qualunque» |
| **Dati** | Pacchetto di assistenza del 5 dicembre 2026 alle 08:20, con il riepilogo e i registri dal 29 novembre al 5 dicembre. Il registro del 5 dicembre è al livello «Tutto, anche il dettaglio interno», quindi contiene ogni rapporto HID della cuffia con l'elenco dei pulsanti attivi |
| **Base di codice BlindPhone** | Commit `7515449` (versione 1.0.26.1, la stessa della postazione; `Principale` e `codec-opus` coincidono per i file della cuffia): `HidHeadsetDevice`, `HeadsetMonitor`, `HeadsetSignalInterpreter`, `HeadsetButtons`, `HeadsetController`. L'analisi è stata fatta senza toccare il codice; le correzioni approvate dopo sono descritte al §11 |
| **Stato delle decisioni** | Prese con il committente il 5 dicembre 2026 (§8). D1 e D3 sviluppate nella 1.0.26.2 (§11); D2, D4 e D5 non fatte |
| **Stato dei dati** | I tempi e la sequenza degli eventi sono letti nel registro. Il modo in cui la cuffia è collegata e il motivo per cui il firmware Jabra manda l'impulso sono deduzioni, marcate **[DA VERIFICARE]** (§9) |

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Che cosa dice il registro](#2-che-cosa-dice-il-registro)
3. [Le chiamate colpite](#3-le-chiamate-colpite)
4. [Perché BlindPhone prende l'impulso per una pressione](#4-perché-blindphone-prende-limpulso-per-una-pressione)
5. [Perché proprio dal 5 dicembre](#5-perché-proprio-dal-5-dicembre)
6. [Il rimedio immediato, senza toccare il codice](#6-il-rimedio-immediato-senza-toccare-il-codice)
7. [Le correzioni possibili](#7-le-correzioni-possibili)
8. [Decisioni da prendere](#8-decisioni-da-prendere)
9. [Verifiche](#9-verifiche)
10. [Altro nel registro, non collegato](#10-altro-nel-registro-non-collegato)
11. [Che cosa è stato sviluppato](#11-che-cosa-è-stato-sviluppato)

---

## 1. Sintesi

**Il comando di attesa non viene né dall'operatore né dal centralino: viene dalla cuffia.** Ogni volta il registro lo dice con la stessa riga: `Pulsante della cuffia: Flash da Jabra Evolve2 75 -> ToggleHold`. Ma nessuno ha premuto niente. È un impulso che la cuffia genera da sé.

**La catena è questa:**

1. Alla risposta o alla ripresa, BlindPhone accende sulla cuffia la spia della linea, cioè la cornetta alzata.
2. La Evolve2 75 segue la spia e alza il gancio (usage `0x20`). È l'eco che BlindPhone già riconosce e scarta dalla versione 1.0.25.3.
3. **Entro 1–2 millisecondi** la cuffia manda anche il tasto Flash (usage `0x21`), e lo rilascia **3–6 millisecondi** dopo.
4. BlindPhone protegge dall'eco solo il gancio, non il Flash. L'impulso conta come pressione, e in conversazione il Flash vuol dire «metti in attesa».
5. Alla ripresa la spia si riaccende, la cuffia rimanda il Flash e la chiamata torna in attesa dopo circa mezzo secondo. Riprendere non serve a niente.

**Perché solo dal 5 dicembre.** Dal 29 novembre al 4 dicembre BlindPhone vede una cuffia sola, la chiavetta Jabra Link 380, e in sei giorni non arriva nessun Flash. Il 5 dicembre alle 07:42:15 compare un secondo dispositivo, la **Jabra Evolve2 75**. Quasi certamente è la stessa cuffia collegata al PC una seconda volta, col cavo USB o col Bluetooth del PC (**[DA VERIFICARE V1]**). Da quel momento BlindPhone accende 28 volte la spia della linea sulla Evolve2 75, e **28 volte su 28** arriva un Flash: 27 dalla cuffia, il primo dalla chiavetta.

**Gli effetti:** tutte e sei le chiamate in arrivo risposte dopo le 07:42 sono andate in attesa entro 0,4 secondi dalla risposta. Tre sono state chiuse dall'operatore in meno di un secondo, due sono rimaste in attesa per minuti, e su una le dieci riprese non sono servite (§3). Nelle chiamate in uscita il Flash arriva mentre il numero squilla e non trova comandi da eseguire, ma fa sentire il segnale di comando rifiutato.

**Il rimedio immediato** è togliere la seconda connessione della cuffia e lasciare la sola chiavetta (§6). **La correzione proposta** è applicare al Flash la finestra d'eco che oggi protegge solo il gancio, comune a tutte le cuffie aperte (§7 A, decisione D1).

---

## 2. Che cosa dice il registro

### 2.1 Il primo caso: la cuffia collegata a chiamata in corso

Chiamata `call-2`, in conversazione dalle 07:36:26.

| Ora | Evento | Che cosa significa |
|---|---|---|
| 07:42:15.261 | «Cuffia Jabra Evolve2 75 (0B0E:24DB) aperta» | Compare la seconda cuffia. A chiamata in corso BlindPhone le scrive subito lo stato, cioè la linea accesa ([HeadsetMonitor.cs:253](../src/BlindPhone.Infrastructure/HeadsetMonitor.cs:253)) |
| 07:42:15.304 | Link 380: `[0x2A, 0x97, 0x20, 0x21]`, «premuto Flash» | **Il Flash arriva dalla chiavetta**, 43 ms dopo, mentre BlindPhone sta ancora scrivendo sulla Evolve2 75 |
| 07:42:15.311 | `Flash da Jabra Link 380 -> ToggleHold` | La chiamata va in attesa: `SendRecv -> SendOnly`, re-INVITE con `a=sendonly` |
| 07:42:15.315 | Link 380: `[0x2A, 0x97, 0x20]` | Fine dell'impulso: 11 ms |
| 07:42:15.793 | «Cuffia Jabra Evolve2 75: spie … linea True» | La scrittura sulla Evolve2 75 finisce solo ora |

### 2.2 Una ripresa

Stessa chiamata, alle 07:51:04, dopo quasi nove minuti di attesa.

| Ora | Evento | Che cosa significa |
|---|---|---|
| .227 | «Comando dal pulsante Resume» | L'operatore riprende la chiamata |
| .273 | Link 380: spie linea True | Spia scritta sulla chiavetta |
| .562 | Evolve2 75: spie linea True | Spia scritta sulla cuffia: ci vogliono circa 300 ms |
| .578 | Evolve2 75: `[0x97, 0x20]` | La cuffia alza il gancio seguendo la spia. È l'eco, e BlindPhone la scarta correttamente |
| .579 | Evolve2 75: `[0x97, 0x20, 0x21]`, «premuto Flash» | **1 ms dopo, il Flash** |
| .579 | `Flash da Jabra Evolve2 75 -> ToggleHold` | La chiamata torna in attesa, 352 ms dopo la ripresa |
| .583 | Evolve2 75: `[0x97, 0x20]` | Fine dell'impulso: 4 ms |

### 2.3 Le misure di tutta la giornata

| Misura | Valore |
|---|---|
| Accensioni della spia della linea sulla Evolve2 75 | 28 |
| Seguite da un Flash | 28: 27 sulla Evolve2 75 e il primo, subito dopo l'apertura, sulla Link 380 (§2.1). Nessun Flash è arrivato senza un'accensione nei 600 ms prima |
| Distanza fra il gancio alzato e il Flash | 0–2 ms |
| Durata dell'impulso | 3–6 ms sulla Evolve2 75, 11 ms sulla Link 380. Fa eccezione un caso alle 08:19:59 che risulta di 269 ms, ma è un errore di misura: il thread che legge la cuffia era fermo a scrivere le spie (§7 B) |
| Distanza dalla fine della scrittura della spia sulla Evolve2 75 | 11–57 ms in 16 casi, fra cui tutte le risposte e le chiamate uscenti; 143 ms una volta; 209–212 ms in 10 casi, tutti riprese |
| Distanza dal comando dell'operatore | 115–395 ms dalla risposta; 294–506 ms dalla ripresa |
| Pressioni del gancio prese per vere nella giornata | 0: la protezione dall'eco del gancio funziona |
| Flash nei registri dal 29 novembre al 4 dicembre | 0 |

Nessuna persona preme un tasto per 4 millisecondi, sempre un millisecondo dopo che la cuffia ha alzato il gancio.

---

## 3. Le chiamate colpite

| Ora della risposta | Chiamata | Da | Che cosa è successo |
|---|---|---|---|
| 07:36:26 | `call-2` | ESTERNO-01 | In conversazione da sei minuti quando compare la Evolve2 75: in attesa alle 07:42:15. Quattro riprese fra le 07:51:04 e le 07:51:11, ciascuna di mezzo secondo. Chiusa in attesa alle 07:53:04, dopo 16 minuti e 38 secondi |
| 07:57:53 | `call-3` | ESTERNO-02 | In attesa 159 ms dopo la risposta. Ripresa alle 07:59:17, di nuovo in attesa dopo 0,5 s. Chiusa in attesa alle 08:01:42 |
| 08:08:24 | `call-9` | ESTERNO-05 | In attesa 115 ms dopo la risposta. L'operatore chiude 0,6 s dopo la risposta: «durata 0 secondi» |
| 08:09:06 | `call-11` | ESTERNO-02 | Risposta con la scorciatoia globale, in attesa 395 ms dopo. Resta in attesa 8 minuti e 52 secondi, mentre l'operatore apre le impostazioni e prepara un primo pacchetto di assistenza (08:10:23). Chiusa alle 08:17:59 |
| 08:18:34 | `call-12` | ESTERNO-282 | In attesa 142 ms dopo la risposta, chiusa 0,4 s dopo la risposta |
| 08:19:01 | `call-13` | ESTERNO-02 | In attesa 134 ms dopo la risposta, chiusa 0,3 s dopo la risposta |
| 08:19:43 | `call-14` | ESTERNO-02 | In attesa 137 ms dopo la risposta. Fino alle 08:20:08 l'operatore preme 10 volte «Riprendi» e 4 volte «Attesa», e la cuffia manda 11 Flash. Ancora in corso, in attesa, quando si crea il pacchetto alle 08:20:44 |

**Chiamate in uscita** alle 08:02:13, 08:03:03, 08:03:35, 08:04:00, 08:07:54 e 08:08:38. La spia si accende quando parte la chiamata, e il Flash arriva mentre il numero squilla: `-> nessun comando in questo stato`. La chiamata non va in attesa, ma l'operatore sente ogni volta il segnale di comando rifiutato ([HeadsetController.cs:226](../src/BlindPhone.App/HeadsetController.cs:226)) senza aver premuto niente.

**Effetto sul centralino.** Durante le riprese a raffica delle 07:51 i re-INVITE di attesa e di ripresa si sovrappongono. Il centralino risponde 35 volte `500 Server error` con `Retry-After: 7`, e BlindPhone ritrasmette lo stesso INVITE fino a nove volte. È una conseguenza, non una causa: senza i falsi Flash le riprese a raffica non ci sarebbero (§8, D5).

---

## 4. Perché BlindPhone prende l'impulso per una pressione

Il percorso del Flash è lo stesso di una pressione vera:

1. `HidHeadsetDevice.Process` legge il rapporto e passa all'interprete il valore di ogni pulsante ([HidHeadsetDevice.cs:351](../src/BlindPhone.Infrastructure/HidHeadsetDevice.cs:351)).
2. `HeadsetSignalInterpreter.Feed` decide se è una pressione.
3. `HeadsetController.HandleAsync` chiede a `HeadsetButtons.Resolve` il comando. Per il Flash in conversazione è `ToggleHold` ([HeadsetButtons.cs:121](../src/BlindPhone.Core/Services/HeadsetButtons.cs:121)), lo stesso comando della tastiera.

Il punto è il passo 2. In `Feed`, per ogni pulsante diverso dal gancio basta il passaggio da 0 a 1 ([HeadsetSignalInterpreter.cs:156](../src/BlindPhone.Core/Services/HeadsetSignalInterpreter.cs:156)):

```csharp
if (button != HeadsetButton.HookSwitch) return value;
```

Tutta la protezione dall'eco, cioè lo stato atteso della spia, `EchoWindow` e il rapporto in ritardo, vale **solo per il gancio**. È stata scritta per i guasti visti fino al 26 novembre, che erano tutti del gancio: la chiamata chiusa appena risposta, il chiamante che cadeva all'avvio del trasferimento. Nessuna cuffia, finora, aveva rimandato un altro pulsante in risposta alla spia.

Anche estendere al Flash la protezione così com'è non basterebbe, per due ragioni:

- **È per cuffia.** Ogni cuffia ha il suo interprete, e `Reflect` registra solo le spie scritte su quella cuffia. Nel primo caso (§2.1) la spia è stata scritta sulla Evolve2 75 e il Flash è arrivato dalla Link 380: per l'interprete della Link 380 non era cambiato niente.
- **Il tempo si conta dall'inizio della scrittura.** `Reflect` viene chiamato prima di scrivere ([HidHeadsetDevice.cs:369](../src/BlindPhone.Infrastructure/HidHeadsetDevice.cs:369)), e sulla Evolve2 75 la scrittura dura fino a 300 ms. Nelle riprese il Flash arriva 494–506 ms dopo il comando dell'operatore, quindi a cavallo dei 500 ms di `EchoWindow`. Circa metà dei casi resterebbe fuori.

---

## 5. Perché proprio dal 5 dicembre

| Giorno | Dispositivi Jabra aperti | Flash |
|---|---|---|
| 29 novembre – 4 dicembre | Link 380 (`0B0E:24C8`) | 0 |
| 5 dicembre, fino alle 07:42:15 | Link 380 | 0 |
| 5 dicembre, dalle 07:42:15 | Link 380 e Evolve2 75 (`0B0E:24DB`) | 28: 22 eseguiti come `ToggleHold`, 6 senza comando perché la chiamata uscente non era ancora in linea |

La Evolve2 75 di solito parla con il PC attraverso la chiavetta Link 380, che è quella vista tutti i giorni. Vederla anche come dispositivo a sé vuol dire che è collegata al PC **una seconda volta**: col cavo USB, per esempio per caricarla, oppure col Bluetooth del PC. Alle 08:02:53 la Evolve2 75 sparisce («errore di sistema 1167», dispositivo non collegato) e alle 08:02:58 ricompare: è coerente con un cavo staccato e riattaccato, o con il Bluetooth che si riconnette. **[DA VERIFICARE V1]** con l'operatore.

**L'ipotesi più probabile, indicata dal committente, è la ricarica dal PC.** Non conta la corrente ma il collegamento dati. Il cavo di ricarica attaccato a una porta USB del computer fa vedere a Windows la cuffia come dispositivo USB a sé, in più della chiavetta. La comparsa improvvisa a chiamata in corso alle 07:42 e il distacco con ritorno dopo cinque secondi alle 08:02 sono esattamente quello che fa un cavo. Una cuffia caricata da un alimentatore a muro non crea il secondo collegamento. Per la base di ricarica collegata al PC va verificato.

BlindPhone, con la cuffia «qualunque», apre tutti e due i dispositivi e scrive le spie su entrambi ([HeadsetMonitor.cs:199](../src/BlindPhone.Infrastructure/HeadsetMonitor.cs:199)). Per la cuffia sono **due telefoni che le comandano lo sgancio**. L'ipotesi più probabile è che il firmware tratti le due connessioni come due sorgenti di chiamata, e che quando una sgancia mentre l'altra è in linea segnali il Flash, cioè «la prima va in attesa». È il comportamento delle cuffie con più connessioni. **[DA VERIFICARE]**: è una deduzione, il registro mostra la sequenza, non il motivo.

Quello che il registro dimostra, invece, non dipende dal motivo:

- l'impulso parte sempre da uno sgancio comandato da BlindPhone;
- dura pochi millisecondi;
- non si è mai visto con la sola chiavetta.

---

## 6. Il rimedio immediato, senza toccare il codice

1. **Togliere la seconda connessione della Evolve2 75** e lasciare la sola chiavetta Link 380, come fino al 4 dicembre. Se il cavo serviva per caricarla, la si carica da un alimentatore o dalla base di ricarica, non da una porta USB del PC acceso con BlindPhone. Se è associata anche al Bluetooth del PC, la si dissocia.
2. **In alternativa**, in Impostazioni, scheda Cuffia, scegliere **Jabra Link 380** al posto di «qualunque». BlindPhone non apre più la Evolve2 75 e non le scrive le spie ([HeadsetMonitor.cs:219](../src/BlindPhone.Infrastructure/HeadsetMonitor.cs:219)). Resta da provare che la chiavetta, con la cuffia collegata due volte, non mandi comunque il Flash: nel primo caso l'ha mandato lei. **[DA VERIFICARE V3]**.
3. **Ultima risorsa**: spegnere i pulsanti della cuffia nella stessa scheda. Le pause spariscono, ma l'operatore perde la risposta dal pulsante e deve usare la tastiera.

Il livello del registro è su «Tutto, anche il dettaglio interno». È quello che ha permesso di vedere l'impulso, e va lasciato così fino alla prova di conferma. Poi va riportato su «Normale», perché a quel livello il registro contiene i messaggi SIP interi.

---

## 7. Le correzioni possibili

**Il vincolo di sempre:** niente cambia su una postazione installata a un aggiornamento. Una cuffia collegata una volta sola non manda questi impulsi, quindi la correzione deve lasciarla com'è.

### A. Una finestra d'eco per il Flash, comune a tutte le cuffie (raccomandata)

**La regola.** Un Flash non conta se arriva mentre BlindPhone sta cambiando la spia della linea su **una qualunque** delle cuffie aperte, o entro `EchoWindow` (500 ms) dalla fine di quella scrittura. Cambiare la spia comprende anche la prima scrittura su una cuffia appena aperta a chiamata in corso. Il Flash scartato si scrive nel registro a livello «Normale», con il nome della cuffia e i millisecondi dal cambio, perché la prossima volta lo si veda senza il livello più dettagliato.

**Perché copre tutti i casi del registro:**

| Caso | Dove cade il Flash | Coperto |
|---|---|---|
| Cuffia collegata a chiamata in corso (§2.1) | Sulla Link 380, durante la scrittura sulla Evolve2 75 | sì, perché la finestra è comune |
| Risposte e chiamate uscenti | 11–57 ms dopo la fine della scrittura | sì |
| Riprese | 209–212 ms dopo la fine della scrittura | sì |
| Il caso più lontano | 143 ms dopo la fine della scrittura | sì |

**Perché dalla fine della scrittura, e non da `Reflect`.** La scrittura sulla Evolve2 75 dura fino a 300 ms, e una scrittura può aspettare fino a un secondo ([HidHeadsetDevice.cs:410](../src/BlindPhone.Infrastructure/HidHeadsetDevice.cs:410)). Contare dall'inizio porterebbe i casi delle riprese a ridosso del limite (§4). Contare dalla fine misura quello che conta, cioè quanto dopo aver ricevuto la spia la cuffia risponde. Così si può riusare `EchoWindow`, con più del doppio del margine sul caso peggiore visto.

**Che cosa si perde.** Un Flash vero premuto entro mezzo secondo da una risposta o da una ripresa. È improbabile, e se succede basta premere di nuovo. Il gancio resta com'è.

**Come.** Un piccolo oggetto in `BlindPhone.Core`, creato da `HeadsetMonitor` e condiviso dagli interpreti di tutte le cuffie aperte. Ogni `HidHeadsetDevice` gli segnala l'inizio e la fine di ogni scrittura che cambia la linea, e `HeadsetSignalInterpreter.Feed` lo consulta per il Flash. Tenerlo in Core permette di provarlo in `SegnaliDellaCuffiaTests` con le sequenze del registro e i loro tempi:

- lo sgancio seguito dal Flash di 4 ms;
- il Flash sulla seconda cuffia durante la scrittura sulla prima;
- un Flash vero un secondo dopo, che deve contare;
- una cuffia sola, che non deve cambiare comportamento.

**Sforzo:** mezza giornata, una con le prove. **Priorità:** alta: oggi la postazione non può tenere una chiamata in arrivo.

### B. Una durata minima dell'impulso (sconsigliata)

Tutti gli impulsi falsi durano 3–11 ms, e un dito resta sul tasto almeno 50 ms. Sembrerebbe un criterio semplice, ma ha tre difetti:

- **I tempi del registro sono quelli di lettura, non di arrivo.** Lo stesso thread legge la cuffia e ne scrive le spie, e mentre scrive i rapporti restano in coda: alle 08:19:59 un impulso risulta di 269 ms per questo.
- **Il Flash di una Jabra lo genera il firmware**, a partire da un gesto sul pulsante della chiamata. Anche un'attesa voluta potrebbe arrivare come impulso di pochi millisecondi, e verrebbe scartata. **[DA VERIFICARE V2]**.
- Il comando partirebbe al rilascio invece che alla pressione.

### C. Una connessione sola per ogni cuffia fisica (rimandare)

Con la cuffia «qualunque», riconoscere che la Link 380 e la Evolve2 75 sono la stessa cuffia e aprirne una sola. Toglierebbe la causa invece del sintomo, ma oggi non si conosce un modo affidabile per riconoscerlo dall'HID: per esempio, il numero di serie potrebbe essere comune ai due dispositivi oppure no (**[DA VERIFICARE V4]**). E scegliere quale tenere sarebbe un'ipotesi. Con A il sintomo sparisce comunque.

### D. Scartare il comando che disfa quello dell'operatore (sconsigliata)

Ignorare un'attesa dalla cuffia che arriva entro un secondo da una risposta o da una ripresa dell'operatore. Agisce sul sintomo e un livello troppo in alto: non copre il primo caso, in cui l'operatore non aveva dato nessun comando da sei minuti, e scarterebbe anche le pressioni vere di qualunque cuffia. A lo fa alla fonte, e solo per gli impulsi che seguono una spia.

### E. Una riga nella guida

Nell'argomento «Rispondere dal pulsante della cuffia» ([HelpBook.cs:111](../src/BlindPhone.Core/Services/HelpBook.cs:111)): non collegare la stessa cuffia due volte, con la chiavetta e col cavo o il Bluetooth, e caricarla lontano dal PC. Si scrive dopo V1, con quello che si è visto davvero. **Sforzo:** minimo.

---

## 8. Decisioni da prendere

Prese il 5 dicembre 2026.

| # | Decisione | Raccomandazione | **Deciso** |
|---|---|---|---|
| D1 | **La finestra d'eco per il Flash, comune a tutte le cuffie aperte** (§7 A) | **Farlo.** È la causa diretta delle pause, e su una cuffia collegata una volta sola non cambia nulla | **Come proposto**: comune a tutte le cuffie. Sviluppata (§11) |
| D2 | Estendere la stessa finestra al muto e alla richiamata | **Non ora.** Nessun caso visto, e il vincolo è di non cambiare quello che funziona. Si riprende se un registro lo mostra | **Come proposto**: solo il Flash |
| D3 | La riga nella guida sulla doppia connessione (§7 E) | **Farlo dopo V1** | **Diverso: subito**, scritta in termini generali, con la ricarica dal PC come caso tipico (§11) |
| D4 | Una connessione sola per ogni cuffia fisica (§7 C) | **Rimandare**, decidere dopo V4 | **Come proposto**: non fatta |
| D5 | Non mandare un nuovo re-INVITE di attesa o ripresa finché il precedente non ha avuto risposta (§3, effetto sul centralino) | **Analisi a parte, non ora.** Con D1 la raffica non si ripete, ma un operatore che preme in fretta può ancora provocarla | **Come proposto**: non fatta |

B e D sono sconsigliate e non richiedono una decisione.

---

## 9. Verifiche

Le prove con le chiamate vere le esegue il committente sulla postazione. Non vanno fatte con i pacchetti di prova contro il centralino di produzione.

| # | Che cosa verificare | Con | Perché |
|---|---|---|---|
| V1 | Come era collegata la Evolve2 75 alle 07:42 e alle 08:02:58: cavo USB al PC, Bluetooth del PC o altro. Se sulla postazione è installato Jabra Direct | L'operatore della postazione | §5, rimedio §6, D3 |
| V2 | Con la sola chiavetta e il registro su «Tutto»: il gesto per l'attesa indicato dal manuale Jabra. Arriva come Flash? Quanto dura l'impulso? | La stessa cuffia | Conferma che §7 A non scarta le attese volute e che §7 B sarebbe sbagliata |
| V3 | Con la doppia connessione e la cuffia **Jabra Link 380** scelta nelle impostazioni: cinque risposte e cinque riprese. Arriva ancora un Flash? | La stessa postazione | Il rimedio 2 del §6 |
| V4 | Se la Link 380 e la Evolve2 75 riportano lo stesso numero di serie HID, o un altro identificativo comune | Un piccolo programma di lettura, oppure lo strumento in `tools/ProvaJabraSdk` | D4 |
| V5 | Collaudo di D1 con la build di debug, **con la doppia connessione ancora attiva**: risposta, cinque riprese, una chiamata uscente. Nessuna attesa, nessun segnale di comando rifiutato. Nel registro, per ogni sgancio, la riga del Flash scartato con i millisecondi | La postazione dell'interno 50 | Collaudo sul campo: le prove automatiche non usano cuffie vere |

---

## 10. Altro nel registro, non collegato

- **La connessione TCP con il centralino cade più volte**: alle 07:38:34, 07:43:23 e 08:04:51 per tempo scaduto, alle 07:45:07 chiusa. Nei contatori la postazione risulta «non registrato» dalle 07:38:56 alle 07:51:04. Non c'entra con le pause, perché il Flash arriva dalla cuffia a prescindere. Però in quei dodici minuti una chiamata in arrivo potrebbe non essere arrivata alla postazione: **[DA VERIFICARE]** nel registro del centralino. Se si ripete, merita un'analisi a parte. Alle 08:04:54 si fermano anche i tentativi di sottoscrizione alla segreteria.
- **«Quota di silenzio inventato: 93,6 per cento»** nel riepilogo non è un guasto audio. Al momento del pacchetto la chiamata `call-14` era in attesa, con la riproduzione chiusa verso l'operatore, e il silenzio inserito è quello dell'attesa.

---

## 11. Che cosa è stato sviluppato

Sviluppato il 5 dicembre 2026 nella cartella di lavoro del ramo `codec-opus`, per scelta del committente. La versione 1.0.26.2 contiene quindi anche Opus (docs/ANALISI-CODEC-AUDIO.md §9), che nasce spento. Niente è ancora salvato in un commit.

### D1 — Il Flash che accompagna la spia della linea

- **[HeadsetLineWrites.cs](../src/BlindPhone.Core/Services/HeadsetLineWrites.cs)**, nuovo, in Core: le scritture della spia della linea su tutte le cuffie aperte. `HeadsetMonitor` ne crea una sola e la passa a ogni cuffia che apre.
- **[HidHeadsetDevice.cs](../src/BlindPhone.Infrastructure/HidHeadsetDevice.cs)**, in `ApplyIndicators`: quando la spia della linea cambia e la cuffia ha spie comandabili, annota l'inizio prima di scrivere e la fine dopo, anche se la scrittura non riesce. Conta anche la prima scrittura su una cuffia aperta a chiamata in corso, che è il caso delle 07:42.
- **[HeadsetSignalInterpreter.cs](../src/BlindPhone.Core/Services/HeadsetSignalInterpreter.cs)**, in `Feed`: un Flash non conta se una scrittura della linea è in corso su una qualunque cuffia, o se l'ultima è finita da meno di `EchoWindow` (500 ms). Il rilascio dell'impulso viene annotato come sempre, quindi la pressione vera successiva conta. Gancio, muto e richiamata non cambiano (D2).
- **Registro**, a livello «Normale», per ogni Flash scartato. Per esempio: «Cuffia Jabra Evolve2 75: Flash scartato, eco della spia della linea scritta su Jabra Evolve2 75 17 ms prima», oppure «… in scrittura su Jabra Evolve2 75».

Su una cuffia collegata una volta sola cambia una cosa sola: un Flash premuto davvero nel mezzo secondo dopo una risposta o una ripresa non conta, e va ripremuto.

### D3 — La guida

Un paragrafo in fondo all'argomento «Rispondere dal pulsante della cuffia» ([HelpBook.cs](../src/BlindPhone.Core/Services/HelpBook.cs)). Dice di collegare la cuffia al computer una volta sola, di non collegare col cavo o col Bluetooth del computer una cuffia che usa la sua chiavetta, e di ricaricarla da un alimentatore o dalla sua base.

### Prove

| Classe | Prove | Che cosa verifica |
|---|---|---|
| `FlashDellaCuffiaTests` | 13 | Le sequenze del registro con i loro tempi: la ripresa delle 07:51:04, la risposta delle 08:18:34, il Flash più lontano (212 ms dopo la scrittura) e il Flash della chiavetta durante la scrittura sulla cuffia appena collegata. Poi le pressioni vere: dopo la finestra il Flash mette in attesa; dopo un Flash scartato la pressione successiva conta; senza scritture il Flash conta come prima; il muto e il riaggancio da un'altra cuffia non vengono scartati. Infine le scritture: due insieme tengono aperta la finestra fino all'ultima, una lettura annotata un istante prima della fine vale zero, una scrittura chiusa due volte non sposta la finestra |

Con il controllo disattivato in `Feed` falliscono 5 prove su 13: le quattro sequenze del registro e la pressione dopo un Flash scartato. Con la correzione passano tutte le prove: 1875 in `BlindPhone.Core.Tests` e 1083 in `BlindPhone.Windows.Tests`.

### Pacchetti

Costruiti e firmati il 5 dicembre 2026 con `tools\crea-installatore.ps1`, motore .NET incluso 10.0.15, con la chiave di rilascio. La sua parte pubblica coincide con `UpdateSignature.PublicKeySpki`.

| Pacchetto | Dimensione | SHA-256 | Firma |
|---|---|---|---|
| `BlindPhone-1.0.26.2-x64.msi` | 65,0 MB | `F442D6B7CEAA2ECDB59D1CF958CA291B8E4D9F148DD8A0AD6FB133FDE948EAFE` | 71 byte, verificata con la chiave pubblica |
| `BlindPhone-1.0.26.2-arm64.msi` | 59,1 MB | `E1B58F24B982639B6D53CB9629425CB788AFD475E9992A199043C1A271538721` | 71 byte, verificata con la chiave pubblica |

- Le impronte scritte nelle note coincidono con quelle dei file.
- La `ProductVersion` dei due MSI è 1.0.26.2. I due eseguibili sono alla 1.0.26.2, per AMD64 e per ARM64.
- Le note sono cumulative: dieci righe nuove per la 1.0.26.2, cinque per la cuffia e cinque per Opus, poi tutto lo storico da «Gia' presenti dalla 1.0.26.1».
- La versione leggibile dell'eseguibile porta il commit `7515449`, perché le modifiche non sono ancora in un commit: finché non lo sono, quel numero non identifica il sorgente esatto dei pacchetti.

### Che cosa resta

- **V5**, il collaudo sulla postazione dell'interno 50 con la cuffia ancora collegata due volte, per esempio in carica sul PC: le prove automatiche non usano cuffie vere.
- **V1**, la conferma della ricarica dal PC come causa, e **V2**, il gesto vero per l'attesa sulla Evolve2 75.
- **D5**, i re-INVITE sovrapposti, da analizzare a parte se si ripresentano.
