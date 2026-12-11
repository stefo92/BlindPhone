# BlindPhone — I pulsanti della cuffia a confronto con un softphone di riferimento

**Documento tecnico complementare a [ANALISI-ACCOUNT-SIP.md](ANALISI-ACCOUNT-SIP.md), che usa lo stesso riferimento**

| | |
|---|---|
| **Versione** | 1.0, 28 novembre 2026 |
| **Ambito** | Come il softphone SIP open source preso a riferimento (in questo documento «il riferimento») legge i pulsanti delle cuffie e i tasti multimediali e comanda le spie, e che cosa ne vale la pena per BlindPhone |
| **Fonti del riferimento** | Il suo sorgente pubblico, versione 3.23.7: `lib/Hid.cpp`, `lib/Hid.h`, `mainDlg.cpp`, `Dialer.cpp`, `settings.cpp`, `SettingsDlg.cpp`, più la libreria hidapi che include. Guida in linea e registro delle modifiche della versione attuale, 3.23.8. Il sorgente del 2016 non ha il supporto alle cuffie, che è arrivato con la 3.20.1; quello dei tasti multimediali con la 3.16.7 |
| **Base di codice BlindPhone** | `Principale`, commit `1aeddfd` (versione 1.0.26): `HidHeadsetDevice`, `HeadsetMonitor`, `HeadsetSignalInterpreter`, `HeadsetButtons`, `HeadsetController`. Per questa analisi non è stata scritta né modificata alcuna riga di codice |
| **Stato delle decisioni** | Da prendere con il committente: elenco in §7 |
| **Stato dei dati** | Il comportamento del riferimento è letto nel codice, non provato con una cuffia. I punti marcati **[DA VERIFICARE]** vanno provati prima dello sviluppo (§8) |

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Come lo fa il riferimento](#2-come-lo-fa-il-riferimento)
3. [Come lo fa BlindPhone](#3-come-lo-fa-blindphone)
4. [Confronto, voce per voce](#4-confronto-voce-per-voce)
5. [Che cosa del riferimento non va copiato](#5-che-cosa-del-riferimento-non-va-copiato)
6. [Che cosa vale la pena valutare](#6-che-cosa-vale-la-pena-valutare)
7. [Decisioni da prendere](#7-decisioni-da-prendere)
8. [Verifiche prima dello sviluppo](#8-verifiche-prima-dello-sviluppo)

---

## 1. Sintesi

**BlindPhone fa già di più e meglio del riferimento** su quasi tutto. La cuffia è accesa di partenza invece che spenta. Si sceglie il dispositivo invece di prendere l'ultimo trovato. La lettura è asincrona invece che a intervalli di 200 ms. Flash mette in attesa e alterna, invece di essere ignorato. C'è la spia dell'attesa. E c'è un interprete dei segnali che distingue le pressioni vere dagli echi della cuffia.

Il riferimento fa in modo diverso sei cose. Quattro vanno contro scelte di BlindPhone già documentate, e quelle scelte sono più giuste per un posto operatore (§5):

- il pulsante a riposo compone il numero scritto;
- la seconda chiamata si rifiuta invece di prenderla;
- riagganciando si chiudono anche le chiamate in attesa;
- in conversazione Play/Pausa mette in attesa invece di chiudere.

Le altre due sono lacune vere di BlindPhone, entrambe nei tasti multimediali e piccole (§6):

| Proposta | Valore | Sforzo | Raccomandazione |
|---|---|---|---|
| **A.** Tasto **Stop** per chiudere o rifiutare, dentro il ripiego sui tasti multimediali | basso-medio | piccolo, mezza giornata | da fare, spento come il ripiego |
| **B.** Comandi **Play** e **Pausa** separati, che alcune cuffie Bluetooth e tastiere mandano al posto di Play/Pausa | dipende dalla prova V1 | medio, 1–2 giorni | solo se V1 mostra che servono |
| **C.** Una riga nella guida sul **software del produttore** della cuffia | medio | minimo | dopo la prova V3 |
| **D.** Il pulsante della cuffia a riposo **compone il numero scritto** | basso | piccolo | sconsigliata; al più opzione spenta, con doppia pressione |

Dalla lettura del codice emerge anche un dato utile per la decisione aperta sul kit Jabra (`tools/ProvaJabraSdk`), descritto in §5.5. Il riferimento si fida solo dello stato delle chiamate per scartare gli echi della cuffia, e con la Jabra Evolve 30 II **chiuderebbe la chiamata sei decimi di secondo dopo una risposta data da tastiera**: è lo stesso guasto che BlindPhone ha corretto con la 1.0.25.3. **[DA VERIFICARE]** con la cuffia: è una deduzione dal codice.

---

## 2. Come lo fa il riferimento

Due opzioni separate nelle impostazioni generali, **tutte e due spente di partenza**: il codice legge `0` quando la voce manca dal file. Sono «Headset Support» per le cuffie HID e «Handle Media Buttons» per i tasti multimediali.

### 2.1 Cuffie HID

- **Libreria.** hidapi di Signal 11, versione del 2009, inclusa direttamente nel file del riferimento (`#include "hid.c"`), che ne usa i campi interni: descrittore, capacità, memoria di lettura. Si appoggia alle funzioni HID di Windows, `HidP_GetUsages` e `HidP_SetUsages`. Non usa kit dei produttori.
- **Scelta del dispositivo.** Nessuna, per l'utente. All'apertura scorre tutti i dispositivi HID e prende il primo della pagina Telefonia (0x0B). Lo sostituisce con qualunque dispositivo successivo dichiarato come cornetta (usage 0x04) o cuffia (0x05), quindi vince l'ultimo trovato. Apre un dispositivo solo.
- **Lettura.** Un temporizzatore di 200 ms sul thread dell'interfaccia chiama `hid_read` non bloccante, e legge **un rapporto per volta**: se ne arrivano tre insieme, l'ultimo si legge quattrocento millisecondi dopo. All'apertura svuota la coda del driver (`HidD_FlushQueue`).
- **A stato o a impulsi.** Lo legge dal descrittore (`IsAbsolute`) per gancio, muto e richiamata. Un pulsante a impulsi si trasforma in stato invertendo l'ultimo valore a ogni pressione.
- **Che cosa fanno i pulsanti:**
  - **Gancio alzato:** se squilla risponde. Se non c'è nessuna chiamata compone il numero scritto nel campo (`ACTION_CALL`). Se si è già in linea e squilla una seconda chiamata, al **secondo** rapporto la rifiuta, perché il primo arma soltanto il rifiuto.
  - **Gancio abbassato:** se si è in linea **chiude tutte le chiamate tranne quelle in arrivo** (`hangup_all_noincoming`), comprese quelle in attesa. Se squilla, al secondo rapporto rifiuta.
  - **Muto:** silenzia o riattiva il microfono. **Richiamata:** richiama l'ultimo numero, in qualunque stato.
  - **Flash:** letto e scritto nel registro come «non implementato». **Linea occupata (0x97):** letto e mai usato.
- **Come scarta gli echi.** Una pressione conta solo se ha senso rispetto allo stato delle chiamate: un gancio alzato mentre si è già in linea non risponde. Non c'è nessun controllo sui tempi.
- **Spie** (pagina LED, 0x08): sgancio (0x17), squillo (0x18) e muto (0x09). La spia «in linea» (0x2A) è commentata e non esiste una spia dell'attesa. Gli identificativi dei rapporti si ricavano dal descrittore. Le spie si aggiornano a ogni cambio di stato delle chiamate (in linea, squillo), a ogni chiamata in arrivo e a ogni cambio del muto, e si spengono all'uscita.
- **Collegamento a caldo.** Al cambio dei dispositivi di Windows (`DBT_DEVNODES_CHANGED`) aspetta un secondo e mezzo, rilegge i dispositivi audio e riapre la cuffia, se non è già aperta. Su un errore di lettura la chiude.
- **Registro.** Ogni rapporto in entrata e in uscita, byte per byte, con le capacità del dispositivo all'apertura.
- **Avvertenza della guida.** Dice di **non installare il software del produttore** della cuffia, perché può interferire con l'interfaccia standard.

### 2.2 Tasti multimediali

- Si registra con `RegisterShellHookWindow` e riceve `HSHELL_APPCOMMAND`. Sono i comandi multimediali che il programma in primo piano non ha gestito, **senza prenderli in esclusiva**: anche un lettore multimediale può reagire.
- **Play** e **Play/Pausa:** se squilla risponde. Se il pulsante Chiama è disponibile compone il numero scritto. Altrimenti mette in attesa o riprende.
- **Stop:** rifiuta la chiamata che squilla, oppure chiude quella in corso.
- **Pausa:** mette in attesa o riprende.
- Sono attivi **sempre**, con o senza chiamate, finché l'opzione è accesa.

---

## 3. Come lo fa BlindPhone

- **Accesa di partenza** (`HeadsetSettings.Enabled`), perché è la funzione che fa rispondere un operatore non vedente senza cercare la tastiera.
- **Scelta della cuffia** per produttore e modello (`DeviceKey`), con il nome detto anche quando non è collegata. Vuoto vale qualunque cuffia con il gancio o il muto della pagina Telefonia.
- **Lettura asincrona** con `ReadFile` sovrapposto, su un thread per cuffia: nessun intervallo fisso e nessun rapporto in coda. Apertura in condivisione, quindi convive con gli altri programmi, e ripiego in sola lettura.
- **Interprete dei segnali** (`HeadsetSignalInterpreter`):
  - legge dal descrittore se il gancio è a stato, e riconosce comunque quello dichiarato male, che torna indietro entro `ReleaseWindow`;
  - scarta l'eco della spia appena impostata, e anche il rapporto in ritardo con il valore di prima della spia, entro `EchoWindow`, che è il guasto della Jabra Evolve 30 II.
- **Che cosa fanno i pulsanti** (`HeadsetButtons`), una cosa sola per ogni stato:
  - **gancio e Play/Pausa:** se squilla risponde, mettendo in attesa chi è in linea; in linea chiude; con la sola chiamata in attesa la riprende; **a riposo non fa niente** e si sente il segnale di comando rifiutato;
  - **Flash:** risponde se squilla, alterna se c'è qualcuno in attesa, altrimenti mette in attesa;
  - **muto:** solo in chiamata; **richiamata:** solo a riposo e fuori dalla pausa.
- **Gli stessi comandi della tastiera**, eseguiti da `ExecuteCommandAsync`: stesso effetto, stesso annuncio, stessa riga di registro di F2 e F3.
- **Spie** di squillo, sgancio, muto e **attesa**, calcolate dalla stessa barra dei comandi.
- **Collegamento a caldo** annunciato a voce, con il nome della cuffia. Una cuffia staccata durante una chiamata si annuncia con priorità alta.
- **Ripiego sul tasto Play e pausa,** **spento di partenza**. Il tasto si prende in esclusiva con `RegisterHotKey`, così il lettore musicale non riparte mentre si risponde, e **solo mentre una chiamata squilla o è in corso**. Fra una chiamata e l'altra torna ai lettori.

---

## 4. Confronto, voce per voce

| Aspetto | Riferimento | BlindPhone | Esito |
|---|---|---|---|
| Accesa di partenza | no | sì | BlindPhone |
| Scelta della cuffia | automatica, l'ultima trovata | per modello, con il nome | BlindPhone |
| Più cuffie collegate | una sola | quella scelta, o qualunque | BlindPhone |
| Lettura | ogni 200 ms, un rapporto per volta | asincrona | BlindPhone |
| Gancio a stato o a impulsi | dal descrittore | dal descrittore, più il riconoscimento dei descrittori sbagliati | BlindPhone |
| Echi della cuffia | solo confronto con lo stato delle chiamate | confronto con lo stato e con i tempi della spia | BlindPhone (§5.5) |
| Gancio a riposo | compone il numero scritto | nessuna azione, segnale di rifiuto | scelta diversa (§5.1) |
| Seconda chiamata in arrivo | il gancio la rifiuta | il gancio la prende, chi è in linea va in attesa | scelta diversa (§5.2) |
| Riaggancio con chiamate in attesa | chiude anche quelle | chiude la sola chiamata in linea | BlindPhone (§5.3) |
| Flash | ignorato | attesa e alternanza | BlindPhone |
| Spie | sgancio, squillo, muto | in più l'attesa | BlindPhone |
| Annunci del collegamento | nessuno | a voce, con il nome | BlindPhone |
| Play/Pausa in conversazione | mette in attesa | chiude | scelta diversa (§5.4) |
| Tasto **Stop** | rifiuta o chiude | non ascoltato | **lacuna** (§6 A) |
| Comandi **Play** e **Pausa** separati | ascoltati | non ascoltati: non hanno un tasto virtuale da prendere | **possibile lacuna** (§6 B) |
| Tasti multimediali fuori dalle chiamate | sempre ascoltati, senza esclusiva | lasciati ai lettori | BlindPhone |
| Software del produttore | la guida dice di non installarlo | nessuna indicazione | **lacuna della guida** (§6 C) |

---

## 5. Che cosa del riferimento non va copiato

### 5.1 Il gancio a riposo che compone

È la scelta più vicina al telefono da tavolo: si scrive il numero e si alza la cornetta. Ma il pulsante della cuffia si tocca anche per sbaglio: sistemandosi la cuffia, appoggiandola sul tavolo, e su alcuni modelli alzando l'asta del microfono. Con un numero rimasto nel campo, un tocco diventa una chiamata. `HeadsetButtons` dice già perché a riposo il pulsante non fa niente, e la ragione regge. Per un'opzione eventuale vedi §6 D.

### 5.2 La seconda chiamata rifiutata

Su un posto operatore la seconda chiamata si prende senza buttare giù la prima: è quello che fa F2, ed è quello che fa il pulsante. Rifiutarla dal pulsante della cuffia, come fa il riferimento, manderebbe un utente dell'ente alla segreteria, o lo farebbe richiamare, per un gesto che l'operatore fa per rispondere.

### 5.3 Il riaggancio che chiude anche le attese

Nel riferimento il gancio abbassato chiude tutte le chiamate tranne quelle in arrivo, compresi i chiamanti in attesa. BlindPhone ha scelto il contrario, e lo spiega: chi è in attesa sta aspettando proprio l'operatore, e chiudergli il telefono in faccia per un tocco è il danno peggiore che quel pulsante possa fare.

### 5.4 Play/Pausa in conversazione che mette in attesa

Le cuffie Bluetooth con un pulsante solo mandano Play/Pausa per tutto: rispondere, chiudere, riprendere la musica. Se in conversazione mettesse in attesa, l'operatore premerebbe per chiudere e lascerebbe l'utente in attesa. BlindPhone gli fa fare quello che fa il gancio, ed è quello che l'utente di una cuffia a un pulsante si aspetta.

### 5.5 Scartare gli echi guardando solo lo stato delle chiamate

Il riferimento scarta i valori che la cuffia rimanda dopo un cambio di spia solo perché, in quello stato, non avrebbero senso. Funziona con gli echi immediati, ma non con il rapporto in ritardo della Jabra Evolve 30 II, che arriva circa seicento millisecondi dopo il cambio della spia con il valore di **prima**. Seguendo il codice:

1. L'operatore risponde da tastiera. La spia di sgancio si accende e la cuffia la segue con «cornetta alzata». Siccome si è già in linea il riferimento non fa niente, e annota la cornetta alzata.
2. Seicento millisecondi dopo arriva il rapporto in ritardo con «cornetta abbassata». Per il riferimento è un riaggancio con una chiamata in corso, e **chiude la chiamata**.

È la sequenza del registro di assistenza del 26 novembre 2026 che BlindPhone ha corretto con `EchoWindow` nella 1.0.25.3. **[DA VERIFICARE]** con la cuffia (§8, V4): è una deduzione dalla lettura del codice, non una prova.

Il dato serve alla decisione aperta sul kit Jabra. Il riferimento dimostra che la lettura HID generica copre Jabra e Plantronics senza kit dei produttori, ma anche che le stranezze di un firmware vanno gestite caso per caso. BlindPhone oggi lo fa, e il kit le sposterebbe a Jabra.

---

## 6. Che cosa vale la pena valutare

**Il vincolo di sempre:** niente cambia su una postazione installata a un aggiornamento. Quello che riguarda i tasti multimediali sta dentro il ripiego già esistente, che è spento di partenza.

### A. Il tasto Stop

**A cosa serve.** Le tastiere multimediali hanno un tasto Stop. Per chi ha acceso il ripiego sui tasti multimediali è un tasto fisico, sempre nello stesso posto, per chiudere la chiamata o rifiutare quella che squilla. Qualche cuffia lo ha.

**Come.** Si prende `VK_MEDIA_STOP` (0xB2) con `RegisterHotKey`, insieme a Play/Pausa e alle stesse condizioni: in esclusiva, solo mentre una chiamata squilla o è in corso, rilasciato a riposo. In `HeadsetButtons` diventa un pulsante nuovo, `MediaStop`:
- se squilla, rifiuta la chiamata;
- in linea, chiude;
- con la sola chiamata in attesa non fa niente, per la regola di §5.3: chi è in attesa non si chiude con un tasto che si preme senza guardare.

**Rischi.** Un tasto Stop premuto per sbaglio chiude la chiamata. Ma è un tasto con un nome, e il ripiego lo accende chi lo vuole.

**Sforzo:** mezza giornata, comprese la tabella delle prove di `HeadsetButtons` e la riga della guida. **Priorità:** bassa-media.

### B. Play e Pausa separati

**Il punto.** Oltre a Play/Pausa, Windows conosce i comandi Play e Pausa distinti (`APPCOMMAND_MEDIA_PLAY` e `APPCOMMAND_MEDIA_PAUSE`, usage 0xB0 e 0xB1 della pagina Consumer). Alcune cuffie Bluetooth e alcune tastiere mandano quelli, o li alternano. **Non hanno un tasto virtuale**, quindi `RegisterHotKey` non li può prendere: su una cuffia così il ripiego di BlindPhone resta muto, e l'operatore conclude che la cuffia non funziona. Il riferimento li ascolta tutti e due.

**Come.** Con l'aggancio alla shell, come il riferimento (`RegisterShellHookWindow` e `HSHELL_APPCOMMAND`), più `WM_APPCOMMAND` quando BlindPhone è in primo piano, sempre solo mentre una chiamata squilla o è in corso. Play e Pausa valgono come Play/Pausa.

**Rischi.** Questa strada **non dà l'esclusiva**: il lettore multimediale riceve gli stessi comandi, e potrebbe ripartire mentre l'operatore risponde. È proprio la ragione per cui oggi si usa `RegisterHotKey`. Si può limitare il danno ascoltando questi comandi solo durante le chiamate, ma non annullarlo.

**Prima di decidere,** va provato che cosa manda davvero una cuffia Bluetooth senza pulsanti telefonici (§8, V1). Se manda Play/Pausa, cioè il caso coperto oggi, la proposta non serve.

**Sforzo:** 1–2 giorni. **Priorità:** dipende da V1.

### C. Il software del produttore, nella guida

**A cosa serve.** La guida del riferimento dice di non installare il software del produttore. BlindPhone apre la cuffia in condivisione e convive con gli altri programmi, ma Jabra Direct, Poly Lens o EPOS Connect possono comunque cambiare il comportamento della cuffia, per esempio rispondere da sé o tenere per sé il comando della chiamata. La prova del kit Jabra ha visto che il connettore Jabra «riserva la cuffia a un programma alla volta». Se l'operatore preme e non succede niente, sapere che il colpevole può essere un programma installato gli risparmia una chiamata all'assistenza.

**Come.** Una riga nell'argomento «Rispondere dal pulsante della cuffia» della guida, scritta solo dopo la prova V3, con quello che si è visto davvero.

**Sforzo:** minimo. **Priorità:** media, dopo V3.

### D. Il gancio a riposo che compone, come opzione

Se la decisione D1 fosse di offrirlo comunque, le condizioni minime sarebbero queste:
- opzione **spenta di partenza**, nella scheda Cuffia;
- vale solo con un numero componibile nel campo, e mai in pausa;
- **due pressioni**: la prima dice «Premi di nuovo per chiamare» seguito dal numero, la seconda entro due secondi compone; una pressione sola non fa partire niente;
- vale solo una pressione che l'interprete accetta, fuori dalla finestra degli echi.

**Sforzo:** 1 giorno. **Raccomandazione:** non farlo, per le ragioni di §5.1. Invio sul campo di composizione resta il gesto per chiamare.

---

## 7. Decisioni da prendere

| # | Decisione | Proposta |
|---|---|---|
| D1 | Il gancio a riposo che compone il numero scritto (§6 D) | Non farlo |
| D2 | Il tasto Stop nel ripiego sui tasti multimediali (§6 A) | Farlo, con la regola di non chiudere le attese |
| D3 | Play e Pausa separati con l'aggancio alla shell (§6 B) | Decidere dopo V1 |
| D4 | La riga sul software del produttore nella guida (§6 C) | Scriverla dopo V3 |
| D5 | Che peso dare al §5.5 nella decisione sul kit Jabra | Nessuno da solo: conferma che le stranezze dei firmware vanno gestite, ma la scelta resta quella della prova in `tools/ProvaJabraSdk` |

---

## 8. Verifiche prima dello sviluppo

| # | Che cosa verificare | Con | Perché |
|---|---|---|---|
| V1 | Che cosa arriva a Windows dal pulsante di una cuffia Bluetooth senza pulsanti telefonici: `VK_MEDIA_PLAY_PAUSE`, oppure Play e Pausa separati | Due o tre cuffie Bluetooth diverse e un piccolo programma che scrive nel registro i `WM_APPCOMMAND` ricevuti | Proposta B |
| V2 | Che il tasto Stop delle tastiere multimediali arrivi come `VK_MEDIA_STOP` e che `RegisterHotKey` lo prenda anche con un lettore aperto | Una tastiera multimediale | Proposta A |
| V3 | Che cosa cambia con il software del produttore installato e acceso: i pulsanti arrivano ancora a BlindPhone? Il programma risponde da sé? | Jabra Direct con una Jabra; Poly Lens con una Poly, se disponibile | Proposta C, e prova del kit Jabra |
| V4 | Che il riferimento chiuda davvero la chiamata 0,6 s dopo una risposta da tastiera con la Evolve 30 II | La stessa cuffia del 26 novembre | §5.5: conferma il valore di `EchoWindow` |
