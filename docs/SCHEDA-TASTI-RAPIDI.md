# BlindPhone — Scheda tasti rapidi predefiniti

Formato pensato per lettura continua con screen reader e per stampa braille.
Tutte le combinazioni sono modificabili da *Impostazioni → Tasti rapidi*.

**Legenda:** «Locale» = funziona con BlindPhone in primo piano. «Globale» = funziona anche con BlindPhone in secondo piano.

---

## 1. Gestione della chiamata

- Rispondi o accetta — Locale: F2 — Globale: Control Maiusc F2
- Riaggancia o rifiuta — Locale: F3 — Globale: Control Maiusc F3
- Metti in attesa o riprendi — Locale: F4 — Globale: Control Maiusc F4
- Alterna tra interno ed esterno — Locale: F5 — Globale: Control Maiusc F5
- Conferenza a tre — Locale: F7 — Globale: Control Maiusc F7
- Trasferimento (cieco e con annuncio) — Locale: F9 — Globale: Control Maiusc F9
- Microfono muto o attivo — Locale: Control M — Globale: Control Maiusc M
- Richiama ultimo numero — Locale: Control R
- Chiama la segreteria per ascoltare i messaggi — Locale: Control Alt V
- Deviazione dell'interno verso un collega, sul centralino — non assegnato: si assegna da
  *Impostazioni → Tasti rapidi*. Codici e numero si scrivono nell'account SIP, sezione Avanzate
- Modalità toni per i menu automatici — Locale: Control Maiusc D
- Invia come toni quanto scritto nel campo di composizione — Locale: Control Maiusc Invio

### Quando squilla e tu stai già chiamando

- **F3 chiude prima la chiamata che hai fatto partire tu.** Un secondo F3 rifiuta
  quella che squilla
- F2 risponde a chi squilla. Se poi risponde anche la tua chiamata, ha la
  precedenza: passi a lei e chi era in linea con te va in attesa. La voce te lo
  dice, e F5 ti riporta dal chiamante

### Dai pulsanti della cuffia

Con una cuffia USB da ufficio, anche con BlindPhone in secondo piano.
Ogni pulsante fa quello che fa il tasto corrispondente, con gli stessi annunci.

- Pulsante della chiamata mentre squilla: risponde, come F2. Chi era in linea
  va in attesa
- Pulsante della chiamata in linea: chiude, come F3. In consultazione chiude
  con l'interno e riporta al chiamante
- Pulsante della chiamata con la sola chiamata in attesa: la riprende, non la
  chiude
- Pulsante della chiamata a riposo: segnale di comando rifiutato
- Tasto del microfono durante una chiamata: muto o attivo, come Control M
- Tasto dell'attesa, se c'è: alterna fra due chiamate, o mette in attesa
- Tasto di richiamata, se c'è, a riposo: richiama l'ultimo numero

Si regola da *Impostazioni → Cuffia*: accesa di partenza, per qualunque cuffia
collegata. Con la scheda aperta, un pulsante premuto viene detto nella riga di
stato. Il tasto Play e pausa si usa solo se lo accendi lì, per le cuffie che non
mandano altro: durante le chiamate non arriva più ai lettori multimediali.

## 2. Trasferimento — sequenza a tasto unico

- F9 con chiamata attiva: mette in attesa l'esterno e chiede la destinazione
- Digita il numero, oppure alcune lettere del nome per cercarlo in rubrica
- **INVIO: trasferisce subito, alla cieca, senza altre conferme.** È la via rapida
  per smaltire la coda: digita, Invio, avanti il prossimo
- F9 una volta: chiama l'interno per parlargli prima (trasferimento con annuncio)
- F9 durante la consultazione: completa il trasferimento

La doppia pressione rapida di F9 continua a funzionare come trasferimento cieco,
ma INVIO fa la stessa cosa senza dipendere dalla velocità con cui si preme.
- **F3 durante la consultazione: l'interno non vuole la chiamata.** Chiude la linea
  con lui e ti riporta in conversazione con il chiamante, senza altri tasti
- ESC in qualsiasi momento: annulla e riprende la chiamata con l'esterno

Se l'interno è occupato o non risponde, il chiamante esterno viene ripreso automaticamente.

### Quando il collega è occupato: l'attesa

Se il tecnico ha attivato l'attesa su occupato (Impostazioni, scheda «Attesa su
occupato»), con il collega occupato il cliente non torna da te: va in attesa con
musica e messaggio, e passa al collega appena si libera. La voce te lo dice.

- **ESC nei primi dieci secondi: riprende il cliente appena andato in attesa**
- Clienti in attesa — Locale: Maiusc F7. Porta il cursore sull'elenco e dice quanti
  sono. L'elenco compare nella finestra solo quando qualcuno aspetta
- Nell'elenco: **Più** o Invio riprende il cliente, **diviso** o Canc chiude la sua
  chiamata, **meno** lo passa a un altro interno (scrivi l'interno nel campo di
  composizione e premi Invio; ESC annulla)
- Control F5, il riepilogo dello stato, dice quanti clienti aspettano

Dopo un trasferimento alla cieca il centralino può restituirti la chiamata che
l'interno non ha preso: squilla di nuovo e la voce dice «Torna dal trasferimento
non risposto» con il nome del chiamante. Si risponde con F2.

- **F7 durante la consultazione: apre invece una conferenza a tre.** Serve quando
  l'interno chiede di parlare anche lui con il chiamante e tu devi restare

### Quando è il chiamante a dettare il numero

Non serve annotarlo da nessuna parte. **Mentre lo stai ascoltando**, premi F8 per
andare sul campo di composizione e scrivi il numero: il chiamante non ti sente
digitare e nessuna cifra gli arriva in linea.

Poi premi F9. Il numero che hai già scritto diventa la destinazione e ti viene
riletto cifra per cifra prima che parta qualunque cosa — è il momento in cui
correggere un errore, perché da lì in avanti il chiamante è in attesa e non può
più ripetertelo. Da quel punto la sequenza è quella di sempre: F9 per chiamare
l'interno, doppio F9 per trasferire subito, ESC per annullare.

### La segreteria

Quando arrivano messaggi nuovi la voce lo dice una volta: «2 nuovi messaggi in
segreteria». Non lo ripete a ogni rinnovo: torna a parlare solo se ne arrivano altri.

- Control Alt V: chiama la segreteria del tuo account. Nel menu della casella ci si
  muove con la modalità toni, Control Maiusc D
- Il numero si scrive in *Impostazioni → Account SIP*, campo «Segreteria: numero da
  chiamare» (Alt H). Se il centralino ne indica uno, compare lì sotto come proposta
  da confermare
- Control F5, il riepilogo dello stato, nomina i messaggi nuovi quando ce ne sono

## 3. Conferenza a tre — sequenza

La conferenza usa le due chiamate che hai già, non ne compone di nuove.

- F4 con il chiamante in linea: lo mette in attesa
- F8, il numero, Invio: chiama il secondo interlocutore
- **F7 quando risponde: apre la conferenza.** La voce ti nomina tutti e due, perché
  una conferenza aperta sulla coppia sbagliata va sciolta subito
- F7 in conferenza: la scioglie. Resti in linea con chi c'era prima, l'altro torna
  in attesa. Nessuno viene chiuso
- **F3 in conferenza: chiude entrambe le linee.** Fai da ponte fra i due: uscendo
  tu, smetterebbero comunque di sentirsi. Per congedarne uno solo, sciogli prima
  con F7 e poi chiudi la linea che vuoi chiudere
- F4 in conferenza: mette in attesa tutti e due insieme. F4 o F7 li riportano in linea
- Control M in conferenza: silenzia il tuo microfono e basta, gli altri due
  continuano a sentirsi fra loro

Se uno dei due riaggancia, la conferenza si scioglie da sola e la voce dice chi ha
chiuso e con chi sei rimasto. I toni non si inviano in conferenza: andrebbero a una
sola delle due linee senza che si possa dire quale.

## 4. Navigazione e pannelli

- Focus sul campo di composizione (dialer) — Locale: F8 — Globale: Control Maiusc F8
- Focus sull'elenco chiamate in coda — Locale: Control F10 — Globale: Control Maiusc F10
- Focus sull'elenco dei clienti in attesa del collega — Locale: Maiusc F7
- Apri rubrica — Locale: F6 — Globale: Control Maiusc F6
- Apri ultime chiamate — Locale: F11 — Globale: Control Maiusc F11
- Messaggi ai colleghi — Locale: Alt M. Sul collega evidenziato, o con un interno
  scritto nel campo di composizione, apre la conversazione con lui; altrimenti
  l'elenco delle conversazioni. Negli elenchi di interni il tasto Applicazioni apre
  il menu «Chiama, Invia messaggio»
- Torna alla chiamata attiva — Locale: Control Home
- Passa al pannello successivo o precedente — Locale: Control Tab, Control Maiusc Tab
- Passa alla finestra successiva o precedente di BlindPhone — Locale: Alt F6,
  Alt Maiusc F6. Come Alt Tab, ma solo fra principale, rubrica, guida, ultime
  chiamate e messaggi: premuto e lasciato torna alla finestra di prima; tenendo giù
  Alt e ripremendo F6 le scorre tutte, e la voce dice «finestra 2 di 3»
- Impostazioni — Locale: Control virgola
- Diagnostica — Locale: Control Alt D
- Segnala un problema all'assistenza — Locale: Control Alt I
- Cambia account SIP — Locale: Control Alt A
- Riapri la finestra riposta nell'area di notifica — Globale: Control Maiusc B
- Esci davvero da BlindPhone — Locale: Control Maiusc Q, oppure Alt F4

## 5. Informazioni sullo stato

- Numero di chiamate in coda — Locale: F12 — Globale: Control Maiusc F12
- Elenco completo dei chiamanti in coda — F12 premuto due volte rapidamente
- Riepilogo completo dello stato — Locale: Control F5 — Globale: Control Alt F5. Di chi è in linea dice nome e numero
- Durata della chiamata corrente — Locale: Control T
- Qualità della linea — Locale: Control Q
- Aggiungi alla rubrica — Locale: Control N. Apre la finestra *Nuovo contatto* della
  rubrica personale con il numero già scritto: quello del campo di composizione, o con
  il campo vuoto quello che copierebbe Alt C
- Copia il numero del chiamante negli appunti — Locale: Alt C. Copia il numero di chi è
  in linea e lo rilegge cifra per cifra; se non c'è nessuno in linea, quello di chi sta
  chiamando, di chi stai chiamando, della chiamata in attesa più recente o, dopo aver
  riagganciato, dell'ultima chiamata ricevuta, anche persa. Un numero nascosto non si
  copia. Per usarlo da un altro programma assegnagli una combinazione globale
- Ripeti ultimo annuncio — Locale: Control F12
- Storico degli annunci — Locale: Control Maiusc A (assegnato, ma la finestra non
  c'è ancora: il tasto risponde «funzione non ancora disponibile»)
- Leggi tutte le scorciatoie — Locale: Control K
- Guida in linea — Locale: F1. Si apre sull'argomento che riguarda il punto in cui ti
  trovi, e cita le combinazioni assegnate adesso, non quelle predefinite

## 6. Coda e stato agente

- Login o logout dalla coda — Locale: Control Alt L
- Pausa o ripresa — Locale: Control Alt P
- Stato agente corrente — Locale: Control Alt S
- Preleva la chiamata selezionata in coda — Invio sull'elenco coda
- Stato dell'interno digitato o evidenziato (libero, occupato, fuori servizio) — Locale: Control I

## 7. Rubrica

I risultati sono una tabella: si leggono **una cella alla volta**.

- Freccia giù dal campo di ricerca: scende nei risultati
- Frecce su e giù: cambiano contatto
- **Frecce destra e sinistra: percorrono i campi** — nominativo, numero, tipo,
  collocazione, struttura, stato. Lo screen reader legge solo la cella su cui ti
  trovi, così ti fermi appena hai sentito quello che ti serve
- Freccia su dal primo contatto: torna al campo di ricerca
- Chiama il numero predefinito del contatto — Invio
- Scegli un altro numero del contatto — Control Invio
- Usa come destinazione del trasferimento in corso — F9
- Dettagli completi del contatto — Control D
- Aggiungi o togli dai preferiti — Control F
- Nuovo contatto della rubrica personale — Control N, da qualunque punto della rubrica;
  se stavi cercando un numero, il numero è già scritto
- Modifica contatto personale — Control E
- Elimina contatto personale — Canc, dopo una conferma con *No* già scelto
- Le stesse tre azioni stanno nel menu contestuale (tasto Applicazioni o Maiusc F10),
  solo sulle righe della rubrica personale. L'ultima colonna, «rubrica», dice
  «personale» o «ente»: quelli dell'ente non si modificano
- Sui contatti con campi in più il menu contestuale ha una voce per campo: *Copia*
  per un campo di testo, che lo mette negli appunti e lo rilegge; *Chiama* per un
  campo numero. Control D legge i campi con il loro nome, Control Invio dice i campi
  numero con il loro nome
- Nella finestra del contatto: *Aggiungi un campo* — Alt U. I campi in più vengono
  dopo le note e si raggiungono con Tab, senza tasti di accesso
- Campi che hanno tutti i contatti personali: *Impostazioni → Rubrica*, *Campi della
  rubrica personale*. *Aggiungi un campo* — Alt U; sull'elenco, Canc toglie il campo
  scelto, Alt freccia su e Alt freccia giù lo spostano
- Mentre squilla, il tasto di *Rispondi* (F2) risponde anche dalla rubrica: porta
  avanti la finestra principale e risponde lì

Control E e Canc sono tasti fissi della finestra, come Invio, F9 e Control D. Non F2,
che in BlindPhone vuol dire *Rispondi* (docs/ANALISI-RUBRICA-PERSONALE.md, §4.4).

## 8. Ultime chiamate

**F11** apre l'elenco. Tre pannelli — **perse, ricevute, effettuate** — e si passa
dall'uno all'altro con **Control Tab**. Come in rubrica ogni pannello è una tabella
che si legge **una cella alla volta** con le frecce destra e sinistra: quando, chi,
numero, e come quarta colonna la coda di provenienza fra le perse, la durata fra le
ricevute, l'esito fra le effettuate («occupato», «nessuna risposta», «rifiutata»).

Le **perse vengono per prime** e il cursore ci arriva già sopra. Sono la ragione per
cui questo elenco esiste: una chiamata persa mentre eri impegnato su un'altra linea
non lascia nessun'altra traccia che tu possa sentire.

- Richiama il numero della riga — Invio
- Usa quella riga come destinazione del trasferimento in corso — F9
- Aggiungi il numero della riga alla rubrica personale — Control N
- Passa da un pannello all'altro — Control Tab, Control Maiusc Tab
- Guida sull'elenco — F1
- Chiudi l'elenco — ESC

Il momento viene detto in forma discorsiva — «oggi alle 9 e 40», «ieri alle 16», «5
agosto alle 11 e 20» — e il numero viene letto cifra per cifra, come in rubrica.
Ogni pannello mostra le 50 chiamate più recenti.

### Svuotare l'elenco

Nella finestra, il pulsante **Svuota l'elenco** chiede cosa eliminare: *Sì* toglie
solo il pannello aperto, *No* toglie tutto quanto, *Annulla* non tocca nulla. La
domanda dice quante voci sta per eliminare in un caso e nell'altro.

In *Impostazioni → Chiamate* c'è **Cancella l'elenco delle chiamate adesso**, che
elimina tutto senza distinzione di pannello.

**In entrambi i casi la cancellazione è definitiva.** Il registro è però un file
separato da quello della rubrica: svuotarlo non tocca i contatti.

## 9. Account SIP multipli

**Control Alt A** apre l'elenco degli account configurati.

- Frecce su e giù: cambiano account
- Frecce destra e sinistra: percorrono i campi — nome, interno, centralino,
  trasporto, se è in uso adesso, se è quello usato all'avvio
- Invio: attiva l'account su cui ti trovi
- «Usa all'avvio»: lo rende predefinito senza attivarlo adesso

**In uso** e **all'avvio** sono due colonne diverse: puoi lavorare un pomeriggio
sull'account di un secondo ente senza volerlo ritrovare il giorno dopo.

Il cambio **non funziona con una chiamata in corso** e viene rifiutato, non chiesto
in conferma: cambiare account chiude una registrazione e ne apre un'altra, e con essa
cadrebbe la conversazione.

Per aggiungere, modificare o eliminare: Impostazioni, scheda Account SIP. In cima c'è
l'elenco a discesa che sceglie quale account stai modificando.

## 10. Segnalare un problema

**Control Alt I** apre la segnalazione da qualunque punto del programma.

1. Scrivi con parole tue che cosa è successo. Anche una riga basta, ed è la parte
   più utile: «succede quando trasferisco mentre ho una seconda chiamata in attesa»
2. Invio prepara il pacchetto e lo manda al recapito configurato
3. Senza recapito configurato il file finisce sul desktop e la cartella si apre

Il pacchetto contiene la tua descrizione, il riepilogo dello stato, gli errori
registrati e gli ultimi sette registri. **I registri riportano i numeri chiamati e
chiamanti**: sono dati personali e vanno mandati solo a chi è autorizzato a trattarli.

Se BlindPhone si chiude da solo o segnala un errore, il rapporto viene registrato
automaticamente. Al riavvio successivo la voce te lo dice e ricorda con quale tasto
mandarlo.

Sono dati di traffico telefonico, quindi il file è **cifrato**: copiato su un'altra
postazione non si apre, perché la chiave resta legata all'account Windows di chi lo
ha creato. Vale anche per la rubrica.

### Per quanto tempo restano

*Impostazioni → Chiamate → Dopo quanto tempo le chiamate escono dall'elenco*: 1
giorno, 1 settimana, 1 mese (predefinito) oppure **mai**, che conserva tutto. Le
chiamate più vecchie della scelta vengono eliminate a ogni avvio del programma.

«Mai» è la scelta giusta quando la conservazione dei dati di traffico è regolata da
una procedura dell'ente: il periodo lo decide quella, non la comodità.

## 11. Chiamata rapida

- Numeri rapidi da 1 a 9 — Alt 1 fino ad Alt 9
- Numeri rapidi da 10 a 20 — Control Alt 1 fino a Control Alt 0

## 12. Composizione del numero

- Ogni cifra digitata viene pronunciata
- Control Freccia su: rilegge per intero il numero composto
- Invio: compone
- ESC: cancella e annulla la composizione

### Chiamare per nome, senza aprire la rubrica

Nel campo di composizione **le cifre sono un numero, le lettere sono un nome**. Se
scrivi delle lettere, la rubrica cerca da sola e propone i contatti che
corrispondono, con nominativo e interno.

- Quanti sono te lo dice la voce quando smetti di digitare. Se è uno solo te lo
  nomina subito, con il suo interno
- **Freccia giù: scendi fra i contatti proposti.** Frecce su e giù per cambiare
  contatto, destra e sinistra per leggere nominativo e interno
- Invio: chiama il contatto su cui ti trovi. Vale anche se resti nel campo: chiama
  il primo dell'elenco
- F9: usa quel contatto come destinazione del trasferimento, con annuncio o cieco
  a seconda del momento, esattamente come con un numero digitato
- Freccia su dal primo contatto, oppure ESC: torna al campo senza cancellare nulla

Se cerchi un nome e non c'è nessuno, te lo dice invece di lasciarti comporre delle
lettere.

### Digitare un interno

Anche un interno viene cercato, **ma per uguaglianza e non per pezzi**: le cifre
devono essere quelle di un interno in rubrica, tutte e nell'ordine giusto. Scrivendo
40 non compare nessuno dei 4021 o dei 1402, ma solo chi ha proprio l'interno 40.

- Una voce sola: la voce ti dice di chi è, senza ripetere l'interno che hai appena
  scritto, e ti avverte se è occupato o fuori servizio
- Più voci sullo stesso interno (stanze, ambulatori): ti dice quante sono, e con
  freccia giù le scorri come i contatti trovati per nome
- Nessuna voce: silenzio, perché stai componendo un numero
- Invio compone sempre le cifre che hai scritto

---

## Chiudere la finestra con la X non spegne il telefono

Chiudendo la finestra con la X BlindPhone **resta in servizio** nell'area di notifica:
le chiamate continuano ad arrivare e il telefono resta registrato al centralino. Viene
detto a voce ogni volta, insieme al modo per tornare indietro.

**Alt F4 invece chiude davvero**, come in qualunque altro programma: è il gesto che si
compie per spegnere, e fa quello che ci si aspetta.

- **Alt F4** chiude BlindPhone
- **Control Maiusc B** riapre la finestra da qualunque programma
- **Alt F6** passa da una finestra di BlindPhone all'altra, senza uscire dal programma
- **Windows B** raggiunge l'icona nell'area di notifica; da lì il tasto applicazione
  o Maiusc F10 aprono il menu, con *Apri BlindPhone*, *Ricerca aggiornamenti*, *Impostazioni* ed *Esci*
- **Control Maiusc Q**, con la finestra aperta, esce davvero

Se c'è una chiamata in corso viene chiesta conferma, perché uscendo cadrebbe. Vale per
tutti e tre i modi di uscire.

Quando arriva una chiamata la finestra torna davanti da sola. È l'unico caso in cui
si sposta senza che tu glielo abbia chiesto, e serve perché su una finestra riposta i
tasti locali non arrivano. Si disattiva da *Impostazioni → Accessibilità → Finestra e
area di notifica*, dove si può anche spegnere l'icona e tornare alla chiusura normale.

---

## Note sulle scorciatoie globali

Le combinazioni globali usano Control più Maiusc più un tasto funzione, per non entrare in conflitto con i tasti riservati di NVDA (Insert e Blocco maiuscole) e di JAWS (Insert).

Una combinazione globale funziona anche con BlindPhone in primo piano, e lì vince sulle locali: per questo una globale sugli stessi tasti della locale di un altro comando viene segnalata come conflitto, e se confermi la locale viene tolta.

Quando assegni una combinazione globale, BlindPhone prova subito a registrarla presso Windows: se un altro programma la tiene già, la rifiuta e te lo dice, prima ancora che tu salvi. Se un programma la prende più tardi, quando BlindPhone si avvia o quando salvi i tasti, lo senti annunciare insieme all'elenco delle combinazioni che non funzioneranno fuori da BlindPhone.

Se le combinazioni globali danno fastidio, o se su questa postazione sono quasi tutte occupate, esiste il profilo predefinito **Solo primo piano**: stesse combinazioni locali, nessuna registrata nel sistema. Si sceglie da *Impostazioni → Tasti rapidi → Profilo*.

---

## Come cambiare una combinazione

*Impostazioni → Tasti rapidi.* Nell'elenco dei comandi le frecce su e giù cambiano comando, destra e sinistra passano dalla combinazione locale a quella globale. **Invio** riassegna quella della colonna su cui ti trovi, **Canc** la toglie, **Backspace** la riporta al valore predefinito. Gli stessi comandi sono pulsanti sotto l'elenco: Riassegna (Alt A), Rimuovi (Alt M), Torna al predefinito (Alt N). Ripristina tutti i predefiniti (Alt D) riporta invece ai valori di BlindPhone l'intero profilo.

La combinazione non si scrive: si preme. Si apre un'area che cattura tutti i tasti e li rilegge a ogni pressione, così senti subito cosa hai registrato. Per uscire dall'area e confermare si preme **Tab**, che per questo motivo è l'unico tasto non assegnabile.

Finché l'area è aperta le scorciatoie globali di BlindPhone sono sospese, così puoi premere anche quelle e spostarle da un comando all'altro. In quei momenti le globali non rispondono: se squilla, esci dall'area con Tab e chiudi la finestra con Esc, che fuori dall'area annulla. Le combinazioni tenute da altri programmi invece non arrivano a BlindPhone: se ne premi una, l'area ti dice che non le è arrivata e che devi sceglierne un'altra.

Le modifiche non sono attive finché non premi **Salva la configurazione dei tasti**. Da lì si sceglie anche se creare un profilo nuovo, esportare la configurazione per un'altra postazione o generare questa scheda aggiornata. Una volta salvate, le combinazioni funzionano da subito: non serve riavviare.

---

*Scheda relativa al profilo predefinito «Standard». Per la scheda aggiornata al proprio profilo: Impostazioni → Tasti rapidi → Salva la configurazione dei tasti → «Esporta la scheda dei tasti in testo». Il file prodotto è testo semplice in righe corte, adatto alla lettura continua con lo screen reader e alla stampa braille, ed elenca anche i comandi rimasti senza combinazione.*
