# BlindPhone — Guida alle funzioni

Che cosa fa ogni funzione, dove si regola e perché si comporta così. L'elenco di tutte le
combinazioni è nella [scheda tasti rapidi](SCHEDA-TASTI-RAPIDI.md); i file della postazione, gli
aggiornamenti, il lavoro agile, i certificati, la preconfigurazione e la diagnostica sono in
[CONFIGURAZIONE.md](CONFIGURAZIONE.md).

## Indice

- [La finestra principale](#la-finestra-principale)
- [Barre dei comandi, per chi usa il mouse](#barre-dei-comandi-per-chi-usa-il-mouse)
- [Modalità semplificata: quattro tasti del tastierino](#modalità-semplificata-quattro-tasti-del-tastierino)
- [Rubrica](#rubrica)
- [Ultime chiamate](#ultime-chiamate)
- [Conferenza a tre](#conferenza-a-tre)
- [Toni per i menu automatici](#toni-per-i-menu-automatici)
- [Copiare il numero del chiamante](#copiare-il-numero-del-chiamante)
- [Stato degli interni](#stato-degli-interni)
- [Account SIP multipli](#account-sip-multipli)
- [Guida in linea](#guida-in-linea)
- [Area di notifica e funzionamento in secondo piano](#area-di-notifica-e-funzionamento-in-secondo-piano)
- [Tasti rapidi](#tasti-rapidi)
- [Pulsanti della cuffia](#pulsanti-della-cuffia)
- [Audio a quattro vie](#audio-a-quattro-vie)
- [Codec audio](#codec-audio)
- [Guadagno del microfono](#guadagno-del-microfono)
- [Elaborazione del microfono](#elaborazione-del-microfono)
- [Regolazione del buffer audio](#regolazione-del-buffer-audio)
- [Segnalazione all'assistenza](#segnalazione-allassistenza)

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
al rifiuto, alla rinuncia del chiamante e a qualunque altro esito. Il primo squillo
parte all'arrivo della chiamata, prima ancora di cercare il chiamante in rubrica; se la
rubrica non risponde entro 300 millisecondi, l'annuncio dice il numero. Un segnale suonato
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
| `Ctrl+N` | Nuovo contatto della rubrica personale |
| `Ctrl+E` | Modifica il contatto, se è personale |
| `Canc` | Elimina il contatto personale, dopo una conferma |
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

### Rubrica personale

Accanto alla rubrica dell'ente l'operatore tiene i propri contatti, nello stesso
archivio cifrato con la provenienza «Rubrica personale». Si cercano insieme agli altri,
**vengono per primi** nei risultati e nel riconoscimento del chiamante, e solo loro si
modificano e si eliminano: quelli dell'ente li riscrive il prossimo riallineamento.
L'analisi e le decisioni sono in [ANALISI-RUBRICA-PERSONALE.md](ANALISI-RUBRICA-PERSONALE.md).

| Da dove | Tasto | Numero già scritto |
|---|---|---|
| Finestra principale | `Ctrl+N` (*Aggiungi alla rubrica*, riassegnabile) | Quello del campo di composizione; con il campo vuoto, quello che copierebbe `Alt+C` |
| Rubrica | `Ctrl+N` o *Nuovo contatto* | Il testo della ricerca, se è un numero |
| Ultime chiamate | `Ctrl+N` sulla riga | Il numero della chiamata |

La finestra *Nuovo contatto* (o *Modifica contatto: nome*) non è modale: una chiamata
che arriva a metà compilazione si prende con `F2`, e ci si torna dopo con quello che si
era scritto. Undici campi — nome, cognome, descrizione, interno, telefono, cellulare,
ente o azienda, reparto, email, pronuncia, note — con almeno un nome, un cognome o una
descrizione e almeno un numero. Il numero proposto va da solo nel campo che gli
corrisponde: interno entro la soglia degli interni, cellulare se in forma nazionale
comincia con 3, telefono negli altri casi. Un numero già presente in rubrica si salva lo
stesso, e la conferma dice con quale nome si annunceranno le chiamate da quel numero.

**Campi supplementari** (§4.9 dell'analisi). Dopo le note la finestra può avere campi
dichiarati dall'operatore, ognuno con il suo nome, di testo o numero. Quelli che hanno
tutti i contatti personali stanno in *Impostazioni → Rubrica*, *Campi della rubrica
personale* (`Alt+U` per aggiungerne uno; `Canc` e `Alt+frecce` sull'elenco), salvati in
`settings.json` alla voce `contacts.personalFields` e non portati dal pacchetto di
configurazione. Quelli di un solo contatto si aggiungono dalla finestra con *Aggiungi un
campo* (`Alt+U`), che propone i nomi già usati negli altri contatti; un campo svuotato
non si salva. Un campo di testo entra nella ricerca e nella scheda `Ctrl+D`, e il menu
contestuale lo copia negli appunti; un campo numero è un recapito con un nome: riconosce
chi chiama, `Ctrl+Invio` lo dice con il suo nome, il menu contestuale lo chiama. Togliere
un campo dall'elenco non cancella i valori, che restano nei contatti come campi propri.

Nella rubrica l'ultima colonna, *Rubrica*, dice «personale» o «ente». Sulle righe
personali il menu contestuale aggiunge *Aggiungi*, *Modifica* ed *Elimina* dopo *Chiama*
e *Invia messaggio*; i pulsanti *Modifica* ed *Elimina* si accendono solo lì. Con il
telefono che squilla, il tasto di *Rispondi* risponde anche dalla rubrica.

**Le voci personali non si perdono:** il riallineamento, la reimportazione e *Svuota la
rubrica* non le toccano. *Esporta la rubrica* offre *Solo i contatti personali*, che è il
salvataggio della rubrica personale; all'importazione, la casella *Aggiungi alla rubrica
personale* (`Alt+A`) le rimette al loro posto senza doppioni, e si spunta da sola per un
salvataggio personale. La colonna *Note* ora si rilegge, da qualunque file.

L'esportazione scrive i campi supplementari una colonna per campo, dopo *Provenienza*; il
titolo di un campo numero finisce con «(numero)». Importando nella rubrica personale, le
colonne del file che non sono abbinate a un campo di sempre diventano campi, e l'analisi
del file le elenca prima; nella rubrica dell'ente restano fuori, come sempre.

**L'elenco dei colleghi viaggia nella rubrica cifrata.** Se la scheda *Colleghi* ha un
elenco, *Esporta la rubrica* mostra la casella *Includi l'elenco dei colleghi* (`Alt+I`),
già spuntata, con il numero di interni. Si esporta l'elenco salvato, e solo nel file
cifrato: con il CSV in chiaro la casella si spegne. All'importazione di un file che lo
porta compare *Importa anche l'elenco dei colleghi*: l'elenco del file **sostituisce**
quello della postazione, e per questo la casella si spunta da sola solo dove l'elenco
manca. Il testo sotto la casella dice quanti interni ha la postazione adesso, e la
sezione dei colleghi si aggiorna senza riavviare. Un file senza elenco resta identico a
prima; uno con l'elenco, aperto da una versione di BlindPhone che non lo conosce, chiede
di aggiornare. Le ragioni sono nel §13 di
[ANALISI-ELENCO-COLLEGHI-CLOUD.md](ANALISI-ELENCO-COLLEGHI-CLOUD.md).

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

**I volumi valgono mentre si sposta il cursore**, anche sulla chiamata in corso e
senza salvare: la voce dell'interlocutore cambia subito. Fuori dalle chiamate, mezzo
secondo dopo l'ultima freccia, un segnale breve fa sentire il nuovo livello della
conversazione o della suoneria, sul dispositivo scelto nell'elenco. Salva per tenerli;
chiudendo senza salvare tornano quelli salvati. La voce degli annunci non parla a ogni
freccia, per non coprire lo screen reader: la si prova con il pulsante del suono di
prova.

**Ogni freccia cambia il volume della stessa quantità**, circa 1 dB, e a 50 si sente
circa la metà. Gli estremi sono quelli di sempre: 100 è il volume pieno, 10 un decimo
(-20 dB). Nel file di configurazione il campo `volume` resta la frazione da 0 a 1 che
il motore audio moltiplica; il pannello la mostra al passo più vicino, e salvando
senza toccare il cursore la frazione non cambia. Per questo una postazione aggiornata
suona come prima, ma può mostrare un numero diverso: 0,4, che era il 40 %, compare
come 65 %.

**Il dispositivo scelto non si perde.** Se non risponde — gli altoparlanti del monitor
in standby, una cuffia USB staccata, un altro programma che lo tiene in uso esclusivo —
quel suono si ripete subito sul dispositivo predefinito di Windows, e lo si annuncia
una volta sola. Lo squillo successivo riprova il dispositivo scelto, e appena Windows
lo dà di nuovo attivo la via torna su di lui, senza riavviare né salvare. I pulsanti di
prova del pannello usano il dispositivo scelto nella casella; chiudendo senza salvare
torna quello salvato.

**La suoneria si sceglie da un elenco**: tre suonerie installate con BlindPhone,
*Suoneria 1*, *2* e *3*, il *segnale breve di BlindPhone* e *Personalizzata*, che
abilita il campo del file e il pulsante *Scegli*. Le tre suonerie durano fra uno e due
secondi e suonano allo stesso volume: la seconda, registrata più forte, si abbassa alla
lettura. **Di partenza suona la Suoneria 3**, anche sulle postazioni aggiornate che
usavano il segnale breve; chi aveva scelto un proprio file lo tiene. *Ascolta la
suoneria* fa sentire la scelta sul dispositivo della suoneria, prima di salvare.

La suoneria si legge dal disco una volta, all'avvio e a ogni salvataggio, e gli squilli
la suonano dalla memoria: un disco di rete lento o un file sostituito a metà non
toccano la chiamata che arriva. Un file personalizzato che non si legge come audio lo
dice il pannello già alla scelta, e le chiamate squillano con la Suoneria 3; un file
più lungo di 30 secondi suona per i primi 30. In `settings.json` la scelta è la voce
`ringtone` (`Bundled1`, `Bundled2`, `Bundled3`, `Signal`, `Custom`) e il file è
`ringtonePath`; una configurazione senza `ringtone` usa il file se c'è, e la Suoneria 3
se manca.

**Le chiamate degli interni hanno una suoneria propria.** Sotto la prima, che ora si
chiama *Suoneria delle chiamate esterne* e tiene Alt N, c'è *Suoneria delle chiamate
degli interni*, Alt H, con le stesse cinque scelte, il suo campo del file, il suo
*Scegli* e *Ascolta la suoneria degli interni*, che si raggiungono con Tab dall'elenco.
**Di partenza gli interni suonano con la Suoneria 1**, e se il loro file non si legge
suona la Suoneria 1. Un interno è un numero con non più cifre della soglia della scheda
Chiamate, *Un numero è considerato interno fino a quante cifre*, e senza il più
davanti; la frase sotto l'elenco dice la soglia scritta in quel momento. La suoneria si
sceglie all'arrivo della chiamata, dal numero, senza aspettare la rubrica.

Sulle postazioni aggiornate dove la suoneria era stata cambiata — la Suoneria 1 o 2, il
segnale breve o un file — gli interni suonano come prima, cioè come le chiamate
esterne, finché non se ne sceglie un'altra; il pannello lo dice sotto l'elenco degli
interni. Dove suonava la Suoneria 3 gli interni passano alla Suoneria 1. In
`settings.json` la scelta degli interni è `internalRingtone`, con gli stessi valori, e
il loro file è `internalRingtonePath`; il percorso di rete si rifiuta come per l'altra.

La stessa soglia decide anche se l'annuncio di una chiamata in arrivo dice «interno» o
«numero»: prima l'annuncio usava cinque cifre fisse, qualunque fosse la soglia.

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
[docs/ANALISI-GUADAGNO-MICROFONO.md](ANALISI-GUADAGNO-MICROFONO.md).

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
