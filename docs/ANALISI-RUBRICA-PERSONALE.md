# BlindPhone — Rubrica personale e suoneria degli interni

**Come aggiungere alla postazione una rubrica propria, consultata insieme a quella dell'ente, e come far suonare le chiamate degli interni diversamente da quelle esterne**

| | |
|---|---|
| **Versione** | 1.8 — 15 dicembre 2026: i campi supplementari della finestra *Nuovo contatto*, con le decisioni D19–D25 prese prima dello sviluppo e lo sviluppo (§4.9). Nella 1.7 che cosa delle funzioni nuove arriva alle statistiche d'uso, e le due proprietà dell'avvio aggiunte dopo il rilascio (§4.8). Nella 1.6 rilasciate con la 1.0.29; V4 chiusa, perché sul centralino dell'utente le chiamate arrivano una alla volta, e la riga sulle due chiamate tolta dalle note di versione (§5.2). Nella 1.5 sviluppate la suoneria degli interni (§5.6) e la rubrica personale (§4.8). Nella 1.1 F2 non modifica più un contatto, perché in tutto il programma vuol dire *Rispondi* (§4.4); la modifica passa a Control E e la nuova D14 propone che F2 risponda anche dalla rubrica. Le decisioni sulla suoneria passano da D14–D17 a D15–D18. Nella 1.2 il menu contestuale della rubrica con *Aggiungi*, *Modifica* ed *Elimina*, solo sulle righe della rubrica personale (§4.4.1). Nella 1.3 le decisioni prese (§8): riscritti §4.2 e §4.6 per D2, §5.3–§5.5 per D17 e D18, file, prove e stima. Nella 1.4 lo sviluppo della suoneria, con i tasti di accesso scelti e le differenze dall'analisi (§5.6). Nella 1.5 lo sviluppo della rubrica personale, con le differenze dall'analisi (§4.8) |
| **Ambito** | 1) la rubrica personale: finestra *Nuovo contatto*, aggiunta dal campo di composizione e dalla rubrica (F6), modifica ed eliminazione, convivenza con la rubrica condivisa, esportazione e importazione; 2) due suonerie, una per gli interni e una per gli esterni |
| **Richiesta** | Messaggio di un utente, la cui moglie usa BlindPhone da casa al posto del centralino da tavolo (§2), con le indicazioni del committente del 14 dicembre 2026 |
| **Base di codice** | Ramo `suoneria`, commit `acec70b` (versione 1.0.28.1) |
| **Stato delle decisioni** | Prese il 14 dicembre 2026 (§8): D1–D14 sulla rubrica, D15–D18 sulla suoneria. Le proposte, tranne D2, D17 e D18, dove è stata scelta l'alternativa. D19–D25 sui campi supplementari prese il 15 dicembre 2026 |
| **Stato delle prove** | Suoneria: prove automatiche superate (§5.6), prova a mano con lo screen reader ancora da fare. Rubrica: prove automatiche superate (§4.8), prova a mano con lo screen reader ancora da fare; ciò che dipende dal centralino dell'utente o da una prova con lo screen reader è marcato **[DA VERIFICARE]** (§9) |

---

## Indice

1. [Sintesi](#1-sintesi)
2. [La richiesta](#2-la-richiesta)
3. [Che cosa c'è già](#3-che-cosa-cè-già)
4. [La rubrica personale](#4-la-rubrica-personale)
5. [La suoneria degli interni](#5-la-suoneria-degli-interni)
6. [Cose trovate per strada](#6-cose-trovate-per-strada)
7. [Fuori da questa analisi](#7-fuori-da-questa-analisi)
8. [Decisioni](#8-decisioni)
9. [Verifiche](#9-verifiche)
10. [File da toccare e prove automatiche](#10-file-da-toccare-e-prove-automatiche)
11. [Stima](#11-stima)

---

## 1. Sintesi

Le due funzioni sono indipendenti: si possono sviluppare e rilasciare separatamente, e
la suoneria è la più piccola.

**Rubrica personale: quasi tutto c'è già.** Ogni voce dell'archivio cifrato porta la
propria provenienza (colonna `source`), e il riallineamento dal server e l'importazione
da file sostituiscono soltanto le voci della propria provenienza. Ricerca, riconoscimento
del chiamante, proposte nel campo di composizione, stato degli interni ed esportazione
lavorano su tutto l'archivio. Basta quindi scrivere i contatti personali **nello stesso
archivio, con una provenienza propria** («Rubrica personale»): si consultano insieme alla
rubrica dell'ente senza fare altro, che è esattamente la cosa che l'utente chiede.

Mancano:

- scrivere, correggere e cancellare **una** voce: oggi l'archivio scrive solo lotti
  interi da una sorgente e svuota per sorgente;
- la finestra *Nuovo contatto*, che serve anche per la modifica;
- i comandi per aprirla: dal campo di composizione, dalla rubrica e, se lo si vuole,
  dalle ultime chiamate;
- tre ritocchi perché le voci personali non si perdano: *Svuota la rubrica* oggi le
  cancella; l'importazione le farebbe tornare come voci di file, non più modificabili;
  l'esportazione non sa esportare solo quelle.

**Suoneria degli interni: un secondo elenco, un secondo suono, e la scelta al momento
dello squillo.** Il numero del chiamante si conosce dal primo squillo, prima ancora che la
rubrica risponda, quindi la regola sulla lunghezza decide subito, senza ritardare la
suoneria.

Una precisazione sulla premessa: **la soglia scritta nella scheda Chiamate vale oggi per
il trasferimento e per le regole di composizione, non per le chiamate in arrivo.** Il
motore SIP, quando segna un chiamante come interno, usa una soglia fissa di cinque cifre
(§5.1). La suoneria deve usare la soglia configurata, e conviene allineare anche il motore
(D15).

| Parte | Che cosa | Sforzo (stima) |
|---|---|---|
| Rubrica personale | Archivio, finestra, comandi, importazione ed esportazione, guida e prove | 4,5–6 giorni |
| Suoneria degli interni | Impostazione, pannello, scelta allo squillo, prove | 1,5–2 giorni |

**Per la postazione dell'utente:** gli interni sono di tre cifre, e la soglia predefinita
è cinque. Va scritto **3** nella scheda Chiamate, alla voce *Un numero è considerato
interno fino a quante cifre*: con cinque, un numero esterno di quattro o cinque cifre
suonerebbe come un interno.

---

## 2. La richiesta

**L'utente** (sintesi del messaggio): la moglie lavora da casa con BlindPhone al posto del
centralino da tavolo. Il centralino dell'ente non mette a disposizione una rubrica LDAP o
di dominio, e Outlook non lo usano. Chiede:

- una rubrica personale, un piccolo archivio collegato al programma, da poter esportare e
  importare;
- di aggiungervi numeri direttamente dal campo di immissione, oppure dalla rubrica con F6;
- di consultare insieme la rubrica condivisa e la propria;
- come passo successivo, suonerie diverse: per il singolo numero (il collega
  centralinista) oppure per distinguere interni (nel loro caso di tre cifre) ed esterni
  (più lunghi, o che cominciano con il più).

**Il committente**, il 14 dicembre 2026:

- gli interni sono già riconosciuti dalla lunghezza fissata dall'operatore nelle
  impostazioni;
- una finestra *Nuovo contatto* per aggiungere i contatti personali alla rubrica;
- l'esportazione è già fatta;
- per la suoneria basta un secondo elenco a discesa, uno per gli interni e uno per gli
  esterni; di partenza gli esterni suonano la **Suoneria 3** e gli interni la
  **Suoneria 1**.

| Richiesta | Dove |
|---|---|
| Rubrica personale sulla postazione | §4.1 |
| Aggiungere dal campo di composizione | §4.3 |
| Aggiungere dalla rubrica (F6) | §4.3 |
| Consultare insieme condivisa e personale | §4.5 |
| Esportare e importare | §4.6 |
| Suonerie diverse per interni ed esterni | §5 |
| Suoneria per il singolo numero | §7, non richiesta adesso dal committente |

---

## 3. Che cosa c'è già

| Componente | Che cosa fa oggi | Che cosa conta qui |
|---|---|---|
| Archivio cifrato, [SqliteContactRepository.cs](../src/BlindPhone.Contacts/SqliteContactRepository.cs) | Una tabella `contacts` con la provenienza di ogni voce; `UpsertAsync(voci, provenienza)`, `ClearAsync(provenienza)`, `GetAllAsync`, ricerca a parole e T9, `ResolveByNumberAsync` | Non sa cancellare una voce sola. `UpsertAsync` non sovrascrive la pronuncia già salvata (`COALESCE`, riga 367): giusto per un riallineamento, sbagliato per chi corregge un contatto a mano |
| Riallineamento, [ContactsSyncService.cs:260](../src/BlindPhone.App/ContactsSyncService.cs:260) | Con *sostituisci* svuota solo le provenienze della sorgente che sta scrivendo | Le voci personali sopravvivono già al riallineamento da SQL Server, LDAP e Outlook, e alla reimportazione di un file |
| *Svuota la rubrica*, [SettingsWindow.xaml.cs:7735](../src/BlindPhone.App/SettingsWindow.xaml.cs:7735) | `ClearAsync(null)`: cancella tutto | Cancellerebbe anche le voci personali, che nessun server ricarica |
| Rubrica (F6), [ContactsWindow.xaml.cs](../src/BlindPhone.App/ContactsWindow.xaml.cs) | Ricerca, Invio chiama, Control Invio legge i numeri, F9 trasferisce, Control D legge la scheda, Alt M scrive | Non crea, non modifica, non cancella. La scheda dei tasti promette F2 e Control F, che non esistono (§6) |
| Campo di composizione, [MainWindow.xaml.cs:4783](../src/BlindPhone.App/MainWindow.xaml.cs:4783) | Propone voci di rubrica mentre si scrive; F6 porta il testo scritto nella ricerca della rubrica | Le voci personali compaiono fra le proposte senza toccare niente |
| Esportazione, [ContactExport.cs](../src/BlindPhone.Contacts/ContactExport.cs) | Tutta la rubrica, in CSV o nel file cifrato di BlindPhone; colonna *Provenienza* compresa | Non sa esportare solo i personali. Rileggendo il file, *Note*, *Altri numeri* e *Provenienza* non tornano indietro ([ContactCsvExport.cs:83](../src/BlindPhone.Contacts/ContactCsvExport.cs:83)), e le voci entrano come «CSV: nome del file» o «Rubrica cifrata: nome del file» |
| Riconoscimento del chiamante, [CallSessionManager.cs:2101](../src/BlindPhone.Core/Services/CallSessionManager.cs:2101) | Cerca il numero in rubrica; con più voci sullo stesso numero annuncia la prima, nell'ordine preferiti, persone, servizi, fax e numeri brevi | Una voce personale sullo stesso numero di una dell'ente non ha oggi la precedenza (D7) |
| Suoneria, [Suonerie.cs](../src/BlindPhone.App/Suonerie.cs) e [App.xaml.cs:1500](../src/BlindPhone.App/App.xaml.cs:1500) | Una sola scelta (`Ringtone` e `RingtonePath`), caricata in memoria per il segnale `IncomingCall` | Un suono solo per tutte le chiamate |
| Squillo, [CallSessionManager.cs:1890](../src/BlindPhone.Core/Services/CallSessionManager.cs:1890) | `SyncRinger` fa partire tutti gli squilli, il primo compreso, dall'arrivo della chiamata, prima della rubrica | Il punto dove scegliere fra le due suonerie |
| Soglia degli interni, `Calls.MaxInternalNumberLength` (predefinita 5) | Usata dal trasferimento ([TransferOrchestrator.cs:2171](../src/BlindPhone.Core/Services/TransferOrchestrator.cs:2171)) e dalle regole di composizione ([DialingRules.cs:108](../src/BlindPhone.Core/Domain/DialingRules.cs:108)) | Non dal motore SIP, che usa cinque cifre fisse ([SipTelephonyEngine.cs:4244](../src/BlindPhone.Telephony/SipTelephonyEngine.cs:4244)) |

---

## 4. La rubrica personale

### 4.1 Dove stanno i contatti personali

| | Nello stesso archivio, provenienza «Rubrica personale» | In un archivio a parte |
|---|---|---|
| Ricerca in rubrica e nel campo di composizione | Già fatta | Due ricerche da fondere, con l'ordine da decidere |
| Riconoscimento del chiamante, stato degli interni | Già fatti | Da duplicare |
| Esportazione | Già fatta, con la colonna *Provenienza* | Da rifare |
| Cifratura | La stessa chiave e lo stesso file | Un secondo file cifrato da gestire |
| Riallineamento e importazione | Già separati per provenienza (§3) | Separati per costruzione |
| *Svuota la rubrica* e archivio azzerato | Da proteggere (§4.7) | Separati per costruzione |

**Proposta: lo stesso archivio (D1).** Il nome della provenienza è una costante e non si
confonde con le altre, che hanno tutte un prefisso: «CSV: …», «Rubrica cifrata: …»,
«Backup SQL: …», «SQL Server: …», «Directory LDAP: …», «Contatti di Outlook». Sono
modificabili e cancellabili **solo** le voci con questa provenienza: le altre le riscrive
il prossimo riallineamento, e una correzione a mano sparirebbe senza preavviso.

All'archivio servono tre operazioni nuove:

- **salva una voce**: inserisce o aggiorna tutti i campi, pronuncia compresa;
- **elimina una voce**, con la provenienza nella condizione (`WHERE id = $id AND source =
  'Rubrica personale'`), così un errore dell'interfaccia non può cancellare una voce
  dell'ente;
- **svuota tutto tranne i personali**, per *Svuota la rubrica* (D12).

Il tipo di voce si ricava come nelle importazioni: *persona* con nome o cognome,
*servizio* con la sola descrizione.

### 4.2 La finestra *Nuovo contatto*

La stessa finestra serve per creare e per modificare; il titolo dice quale: *Nuovo
contatto* oppure *Modifica contatto: Mario Rossi*.

| Campo | Dove va nell'archivio | Obbligatorio | Note |
|---|---|---|---|
| *Nome* | `FirstName` | Uno fra nome, cognome e descrizione | |
| *Cognome* | `LastName` | | |
| *Descrizione* | `Category` | | Per le voci che non sono una persona: «Farmacia comunale». È anche il nome della voce quando mancano nome e cognome |
| *Interno* | numero di tipo interno | Almeno un numero | |
| *Telefono* | numero di tipo ufficio | | |
| *Cellulare* | numero di tipo cellulare | | |
| *Ente o azienda* | `Organization` | No | |
| *Reparto* | `Department` | No | |
| *Email* | `Email` | No | Un controllo leggero: se c'è, deve contenere la chiocciola |
| *Pronuncia* | `PhoneticName` | No | Come la sintesi deve leggere il nome, se lo legge male. È la cosa che una rubrica personale dà in più: il cognome del collega pronunciato giusto all'arrivo della chiamata |
| *Note* | `Notes` | No | Su una riga sola: Invio salva il contatto anche da qui, come da ogni altro campo. Le note entrano nella ricerca, come già succede per le voci importate |

**Undici campi (D2, decisa il 14 dicembre 2026: anche reparto, email e note).** Reparto ed
email tornano già indietro con l'importazione di un file esportato. **Le note no** (§3):
la colonna *Note* si esporta ma non si rilegge. Va quindi aggiunta all'abbinamento delle
colonne (§4.6), altrimenti un salvataggio della rubrica personale reimportato perderebbe
le note.

**Comportamento:**

- *Salva* è il pulsante predefinito (Invio), *Annulla* risponde a Esc. Se qualcosa è stato
  scritto, Esc chiede conferma prima di buttarlo, con *No* come risposta predefinita;
- gli errori si dicono e il cursore va sul campo da correggere: «Scrivi almeno un numero»,
  «Scrivi un nome, un cognome o una descrizione», «Nel numero ci sono lettere: 06 12AB»;
- un numero accetta cifre, spazi, trattini, punti, barre, parentesi e il più in testa,
  come le regole di composizione ([DialingRules.cs](../src/BlindPhone.Core/Domain/DialingRules.cs),
  `TryCompact`), e si salva com'è scritto;
- se lo stesso numero è già in rubrica, il contatto si salva lo stesso e lo si dice:
  «Salvato. Lo stesso numero è anche in rubrica come Ufficio protocollo: le chiamate da
  questo numero si annunceranno come Mario Rossi» (D9, insieme a D7);
- a salvataggio riuscito: «Contatto salvato nella rubrica personale: Mario Rossi, 3 3 3 …»,
  la finestra si chiude e il fuoco torna da dove si era partiti. Se si era partiti dalla
  rubrica, la ricerca si ripete e il cursore va sul contatto salvato.

**Non modale, come la rubrica (D3).** Compilare un contatto non è una domanda a cui si
risponde in un attimo, come i dialoghi che restano modali (docs/ANALISI-FINESTRE-E-FOCUS.md,
§6 F). Con una finestra modale la postazione è disabilitata: se arriva una chiamata a metà
compilazione, F2 non risponde e serve la combinazione globale (§6 C dello stesso
documento). Non modale e senza proprietaria, aperta con `FinestreNonModali`, la finestra
lascia rispondere con F2, entra nel giro di ALT+F6 e ci si torna dopo la chiamata con
quello che si era scritto. Una alla volta: chi preme di nuovo il comando la ritrova
davanti, con quello che conteneva, e lo sente dire.

### 4.3 Da dove si apre

| Da dove | Come | Che cosa c'è già scritto |
|---|---|---|
| **Campo di composizione** | Comando nuovo *Aggiungi alla rubrica*, **Control N** nella finestra principale (D4) | Il numero scritto nel campo, se è un numero. Con il campo vuoto, il numero della chiamata in corso o dell'ultima ricevuta: lo stesso che copia Alt C (`CallerNumberCopy.Choose`) |
| **Rubrica (F6)** | Pulsante *Nuovo contatto* e Control N (D5) | Il testo della ricerca, se è un numero: si cerca un numero, non c'è, e lo si aggiunge |
| **Ultime chiamate (F11)** | Control N sulla riga (D6). Non chiesto, ma è dove stanno i numeri sconosciuti da salvare | Il numero della chiamata |

Il numero va nel campo che gli corrisponde: *Interno* se rientra nella soglia degli
interni (§5.1), *Cellulare* se in forma nazionale comincia con 3, *Telefono* negli altri
casi. Chi compila lo può spostare.

**Control N è libero** nel profilo predefinito ([HotkeyProfile.cs](../src/BlindPhone.Core/Services/HotkeyProfile.cs)),
e Alt N no: è il tasto di accesso del campo *Numero o nome*. Il comando è solo locale,
come Alt C: una combinazione globale toglierebbe Control N agli altri programmi, dove di
solito vuol dire «nuovo documento». Si riassegna dal pannello dei tasti rapidi come gli
altri, e il catalogo dei comandi lo descrive. Le statistiche d'uso contano i comandi per
nome: va controllato che il nuovo nome entri nel catalogo senza portarsi dietro un numero
o un nome (`TelemetryCatalog`).

Nella rubrica, l'annuncio di apertura con l'archivio vuoto diventa «Rubrica vuota.
Control N aggiunge un contatto, oppure importa un file dalle impostazioni».

### 4.4 Modificare ed eliminare

**F2 non modifica, perché in BlindPhone vuol dire *Rispondi*.** La scheda dei tasti
rapidi indica F2 per la modifica del contatto (§6), ma è una riga dell'analisi di
progetto scritta prima che F2 diventasse *Rispondi*. Oggi nella rubrica F2 non fa niente.
L'operatore però può trovarsi nella rubrica mentre il telefono squilla:

- l'opzione *All'arrivo di una chiamata riporta la finestra in primo piano* è spenta, e
  la rubrica resta davanti;
- la principale viene avanti, ma l'operatore torna alla rubrica con ALT+TAB o ALT+F6 per
  finire di leggere un contatto, e la chiamata squilla ancora;
- Windows nega il primo piano alla principale.

Se in quel momento F2 aprisse la modifica del contatto selezionato, la finestra
prenderebbe il fuoco e il telefono continuerebbe a squillare. Sarebbe peggio di oggi, dove
almeno F2 non fa niente.

Nella tabella dei risultati della rubrica, quindi:

- **Control E** apre la finestra sul contatto selezionato, se è personale. Su una voce
  dell'ente: «Questo contatto arriva dalla rubrica dell'ente e non si modifica qui.
  Control N ne crea uno personale». Control E è libera in tutto il profilo predefinito
  ([HotkeyProfile.cs](../src/BlindPhone.Core/Services/HotkeyProfile.cs)), anche nella
  principale, quindi non porta con sé un'abitudine diversa. L'alternativa è Alt Invio,
  che in Windows vuol dire «proprietà»;
- **Canc** elimina il contatto personale dopo una conferma («Eliminare Mario Rossi dalla
  rubrica personale?», con *No* predefinito). Sulle voci dell'ente lo stesso avviso di
  Control E. Dopo l'eliminazione la ricerca si ripete e il cursore resta sulla riga
  dov'era, o sull'ultima;
- **il menu contestuale della riga**, con le voci della rubrica personale (§4.4.1);
- i pulsanti *Modifica* ed *Elimina* accanto a *Chiama*, attivi solo sui contatti
  personali, per chi usa il mouse.

I due tasti sono fissi della finestra, come Invio, F9 e Control D, e non si riassegnano.
Una prova controlla che non coincidano con nessun tasto locale del profilo predefinito.
Se l'operatore sposta *Rispondi* proprio su Control E o su Canc, mentre squilla vince
*Rispondi* (D14): rispondere non deve mai dipendere dalla finestra in cui ci si trova.

**F2 risponde anche dalla rubrica (D14).** Con una chiamata che squilla, il tasto di
*Rispondi* del profilo, F2 o quello a cui l'operatore l'ha spostato, porta avanti la
principale ed esegue lì *Rispondi*, come se lo si fosse premuto lì: la principale prepara
il campo di composizione per la destinazione successiva, e da lì F3 chiude e F9
trasferisce. Senza una chiamata che squilla il tasto resta senza effetto, come oggi, e la
rubrica non perde il fuoco. È una decisione separata dalla modifica: si può tenere
Control E anche senza questa.

Una voce dell'ente non si copia nella rubrica personale (§7): si avrebbero due righe
uguali in ogni ricerca.

#### 4.4.1 Il menu contestuale

Chiesto espressamente dal committente: le voci per aggiungere, modificare ed eliminare
stanno anche nel menu contestuale, e **compaiono solo sulle righe della rubrica
personale**. È la strada che si trova senza ricordare nessun tasto: un menu si esplora a
voce, una combinazione va saputa.

Il menu c'è già. Si apre con il tasto Applicazioni, con Maiusc F10 o con il clic destro,
ed è lo stesso in tutti gli elenchi di interni: *Chiama* e *Invia messaggio*
([MenuDellInterno.cs](../src/BlindPhone.App/MenuDellInterno.cs)). Si costruisce ogni
volta che si apre, sulla riga selezionata, quindi può cambiare voci da una riga
all'altra senza altro lavoro.

| Riga selezionata | Voci del menu |
|---|---|
| Contatto della rubrica personale | *Chiama Mario Rossi, interno 201* (Invio) · *Invia messaggio a …* (Alt M) · separatore · ***Aggiungi un contatto alla rubrica personale*** (Control N) · ***Modifica Mario Rossi*** (Control E) · ***Elimina Mario Rossi dalla rubrica personale*** (Canc) |
| Contatto della rubrica dell'ente | *Chiama …* · *Invia messaggio a …*, come oggi |
| Nessuna riga, nessun risultato | Il menu non si apre, come oggi: si aggiunge con Control N o con il pulsante *Nuovo contatto* |

- **Le voci della rubrica personale vengono dopo le due di sempre**, separate. *Chiama* e
  *Invia messaggio* restano prime e con le stesse lettere in ogni elenco del programma,
  che è la ragione per cui il menu è uno solo; le voci nuove si aggiungono in fondo e
  solo nella rubrica.
- **Le voci nominano il contatto**, come *Chiama*: «Modifica Mario Rossi», «Elimina Mario
  Rossi dalla rubrica personale». Il menu agisce sulla riga selezionata, e sentire il
  nome è il modo, per chi non vede, di accorgersi che la selezione era rimasta su
  un'altra riga. *Aggiungi* non nomina nessuno, perché crea un contatto nuovo e vuoto.
- **Accanto a ogni voce il suo tasto**, come per *Chiama*: lo screen reader lo legge
  insieme alla voce, e il menu insegna la scorciatoia a chi lo usa.
- **Tasti di accesso:** *Chiama* ha la C e *Invia messaggio* la M; le voci nuove prendono
  la A di *Aggiungi*, la O di *Modifica* e la E di *Elimina*.
- **Le voci fanno esattamente quello che fanno i tasti**: la stessa finestra, la stessa
  conferma prima di eliminare, lo stesso ritorno del fuoco sulla riga.
- Sulle righe dell'ente le voci non ci sono, e non compaiono nemmeno disattivate: il menu
  resta quello che l'operatore conosce. Chi prova comunque Control E o Canc su una voce
  dell'ente sente perché non si può (sopra).

Il nome del menu per lo screen reader, oggi «Azioni sull'interno», nella rubrica diventa
«Azioni sul contatto»: non tutte le voci sono interni.

### 4.5 Rubrica condivisa e personale insieme

La ricerca restituisce già entrambe. Restano da decidere l'ordine e come riconoscerle.

- **Le personali per prime** nei risultati di ricerca e nel riconoscimento del chiamante
  (D7). Un contatto che l'operatore ha scritto di suo pugno è quello che si aspetta di
  trovare e di sentire annunciato. È anche l'ordine già scritto per il connettore Yeastar
  (docs/YEASTAR-INTEGRAZIONE.md, §7: rubrica personale, poi Yeastar, LDAP, CSV). I
  preferiti oggi non si possono assegnare (§6), quindi non entrano in conflitto.
- **Una colonna *Rubrica*** in fondo alla tabella, con «personale» o «ente» (D8). In fondo
  perché chi scorre i campi con le frecce destra e sinistra la incontra solo se ci va; la
  scheda completa (Control D) aggiunge «rubrica personale».
- L'annuncio di apertura dice quanti sono: «Rubrica, 1.240 contatti, di cui 12 personali».
- Il conteggio nella scheda Rubrica delle impostazioni fa lo stesso.

### 4.6 Esportazione e importazione

**Esportazione.** C'è già e porta anche le voci personali, con la colonna *Provenienza*.
Manca la possibilità di esportare **solo** quelle, che è il salvataggio della propria
rubrica: nella finestra di esportazione, una scelta *Tutta la rubrica* / *Solo i contatti
personali*, mostrata solo se ce ne sono (D10).

**Importazione.** Oggi un file importato entra come provenienza «CSV: nome del file» o
«Rubrica cifrata: nome del file». Per la rubrica personale questo ha due difetti: le voci
non si modificano più, e la prossima importazione dello stesso file con *Sostituisci* le
cancella. Proposta (D11):

- una casella *Aggiungi alla rubrica personale* nel passo dell'importazione, per i file
  CSV e per la rubrica cifrata di BlindPhone. Le voci entrano come personali e
  modificabili, e *Sostituisci i contatti importati in precedenza* si disattiva, perché i
  personali non si sostituiscono;
- **senza doppioni**: una voce con lo stesso nome e gli stessi numeri di una personale già
  presente non si aggiunge. Ripristinare due volte lo stesso salvataggio non raddoppia la
  rubrica, e l'esito dice quante voci erano già presenti;
- la casella si spunta da sola quando il file è un'esportazione di BlindPhone e tutte le
  righe hanno *Provenienza* «Rubrica personale». Serve rileggere quella colonna, che oggi
  si scarta.

La casella vale anche per un CSV preparato in Excel: è il modo più rapido per caricare
una rubrica personale già scritta altrove.

**Le note tornano indietro (per D2).** L'abbinamento delle colonne
([CsvContactSource.cs](../src/BlindPhone.Contacts/CsvContactSource.cs), `CsvColumnMapping`)
ha una voce per ogni campo tranne le note: oggi le note di una voce importata sono solo i
valori scartati dai campi dei numeri, quelli che la rubrica dell'ente scrive al posto di
un numero («breve 6583»). Servono:

- una voce *Note* nell'abbinamento, riconosciuta da sola dai titoli «Note», «Notes» e
  «Annotazioni», e una casella in più fra quelle dell'abbinamento nella scheda Rubrica;
- la rilettura nel formato di BlindPhone (`ContactCsvExport.ReadMapping`), che oggi la
  esclude di proposito;
- l'unione con i valori scartati, quando ci sono tutti e due: prima la nota del file, poi
  quello che non era un numero.

### 4.7 Perché le voci personali non si perdano

- **Svuota la rubrica** non tocca le personali (D12). La conferma lo dice: «Stai per
  eliminare 1.228 contatti dalla rubrica locale. I 12 contatti della rubrica personale
  restano». I personali si cancellano uno per uno dalla rubrica.
- **Riallineamento e reimportazione** le lasciano già stare (§3). Lo fissano le prove
  automatiche, perché è una garanzia che oggi nessuno ha scritto.
- **Archivio azzerato.** Se la chiave non apre più l'archivio, per esempio dopo il
  ripristino del profilo Windows, l'archivio riparte vuoto
  (`SqliteContactRepository.WasReset`). La rubrica dell'ente torna con il riallineamento,
  quella personale no. La guida consiglia di esportare la rubrica personale ogni tanto, e
  l'avviso dell'archivio azzerato lo ricorda.
- **Postazione condivisa.** Nella PA capita che più operatori usino lo stesso utente di
  Windows sulla stessa postazione: lì la rubrica personale è di tutti. Lo dice la guida.
  Una politica dell'ente che spenga la rubrica personale non serve adesso (D13).
- **Sezione Rubrica bloccata dall'ente.** Il blocco riguarda la configurazione
  (provenienza, importazione), non i dati dell'operatore: la rubrica personale resta
  modificabile (D13). L'importazione nella rubrica personale sta nella scheda bloccata, e
  segue il blocco come oggi.


### 4.8 Sviluppo

Sviluppata il 14 dicembre 2026 sul ramo `suoneria`, dopo la suoneria, con le decisioni
D1–D14.

| Parte | Dove |
|---|---|
| La provenienza e *è personale* | [Contact.cs](../src/BlindPhone.Core/Domain/Contact.cs), `Contact.PersonalSource` e `IsPersonal` |
| Le operazioni dell'archivio | Un'interfaccia a parte, [IPersonalContactBook.cs](../src/BlindPhone.Core/Abstractions/IPersonalContactBook.cs), e non metodi nuovi di `IContactRepository`: chi legge soltanto, rubriche finte delle prove comprese, non deve impararle. La implementa [SqliteContactRepository.cs](../src/BlindPhone.Contacts/SqliteContactRepository.cs): salva (con la pronuncia), elimina (con la provenienza nella condizione), conta, elenca, aggiunge senza doppioni, svuota tranne i personali; i personali per primi nella ricerca e nel riconoscimento del chiamante |
| Le regole senza finestre | [PersonalContacts.cs](../src/BlindPhone.Core/Domain/PersonalContacts.cs): il campo per il numero, il numero valido, il tipo di voce, la chiave dei doppioni, il controllo dei campi (`PersonalContactForm`), l'annuncio di apertura, l'esito dell'importazione |
| La finestra | [PersonalContactWindow.xaml](../src/BlindPhone.App/PersonalContactWindow.xaml) e `.xaml.cs`, aperta con `PersonalContactWindow.Apri` |
| Il comando *Aggiungi alla rubrica* | `HotkeyCommand.AddPersonalContact`, in fondo all'elenco; catalogo, profilo (Control N locale), `MainWindow.AddPersonalContact` |
| La rubrica | `ContactsWindow`: pulsanti, Control N, Control E, Canc, colonna *Rubrica*, annuncio di apertura, scheda completa; il menu con `MenuDellInterno.Collega` e le voci in più |
| Rispondi dalle altre finestre (D14) | [RispostaDaUnAltraFinestra.cs](../src/BlindPhone.App/RispostaDaUnAltraFinestra.cs) e `MainWindow.RispondiDaUnAltraFinestra` |
| Ultime chiamate | `CallHistoryWindow`, Control N sulla riga |
| Esportazione e importazione | `ExportContactsWindow` (la scelta), `ContactExport.ExportAsync` (`onlyPersonal`), `ContactCsvExport` (`IsExportLayout`, `CompleteMapping`, `IsPersonalBookExport`, la colonna *Note* rilette), `CsvColumnMapping.Notes`, la casella *Note* dell'abbinamento e la casella *Aggiungi alla rubrica personale* in `SettingsWindow` |
| *Svuota la rubrica* e conteggio | `SettingsWindow`: `ClearAllButPersonalAsync`, la conferma che dice quanti restano, «di cui N personali» |

**Differenze dall'analisi:**

- **Un CSV esportato da BlindPhone si importa con tutti i suoi campi.** L'abbinamento
  a schermo ha solo le caselle della rubrica dell'ente, e un file esportato importato
  come CSV perdeva cellulare, email, ente, pronuncia e nominativo, non solo le note. Per
  un file con le colonne dell'esportazione l'abbinamento si completa con quelle che lo
  schermo non mostra (`ContactCsvExport.CompleteMapping`); le scelte a schermo vincono.
- **La scelta *Solo i contatti personali* si mostra quando ci sono anche voci
  dell'ente.** Con soli personali le due scelte danno lo stesso file, e la scelta
  sarebbe una domanda senza differenza.
- **La casella *Aggiungi alla rubrica personale* si allinea a ogni file aperto**, in
  tutte e due le direzioni: un file dell'ente aperto dopo un salvataggio personale non
  deve entrare nella rubrica personale per una spunta rimasta. Si spunta da sola solo se
  tutte le righe hanno la provenienza personale, e lo dice.
- **Una voce importata con il solo nominativo** lo ritrova nel campo *Nome* della
  finestra, e al salvataggio il nominativo si lascia andare: da lì il nome lo decidono i
  campi che l'operatore vede.
- **Rispondi vale anche nella finestra del contatto**, non solo nella rubrica.
- **Control N nella rubrica e nelle ultime chiamate è un tasto fisso della finestra**,
  come Control E e Canc: riassegnare *Aggiungi alla rubrica* cambia il tasto della sola
  principale.
- **L'avviso dell'archivio azzerato** esiste solo nel riepilogo diagnostico: lì una riga
  dice di reimportare la rubrica personale dal suo ultimo salvataggio. A voce lo dice la
  guida, che consiglia di esportarla ogni tanto.
- **Il registro non porta nomi.** Salvare ed eliminare scrivono l'identificativo del
  contatto, non il nome: il registro finisce nei pacchetti di diagnosi.

**Statistiche d'uso.** Nella 1.0.29 arriva a PostHog solo il comando *Aggiungi alla
rubrica* dato dalla finestra principale (`comando_usato`): i tasti della rubrica, il
salvataggio, l'esportazione e l'importazione non sono comandi, e non partono. Dopo il
rilascio l'evento `avvio` ha due proprietà in più, `rubrica_personale` (almeno un
contatto personale, sì o no) e `suoneria_interni` (gli interni suonano diversi dalle
chiamate esterne, sì o no), da `TelemetryFactsBuilder` e da `App.HaContattiPersonali`.
Niente conteggi: quanti contatti, e quali, non partono. Di partenza `suoneria_interni` è
sì, perché gli interni hanno la Suoneria 1 e le esterne la Suoneria 3: il no dice che
qualcuno li ha resi uguali, o che la postazione segue ancora la suoneria scelta prima.

**Prove automatiche:** `RubricaPersonaleTests` (Core: regole, controllo dei campi,
annunci, tasti, statistiche) e `RubricaPersonaleArchivioTests` (Windows: l'archivio
cifrato vero, i file di salvataggio, le finestre lette dal sorgente).

**Ancora da fare:** la prova a mano con NVDA e JAWS — la finestra, l'ordine dei campi,
le conferme, il menu contestuale, il ritorno del fuoco sulla riga, F2 dalla rubrica con
una chiamata che squilla (fuori dal centralino di produzione); le prove che spostano il
fuoco (`FinestreSenzaProprietariaTests` e le altre), non lanciate. Rilasciata con la
1.0.29.

### 4.9 Campi supplementari

Richiesta del committente del 15 dicembre 2026: nella finestra *Nuovo contatto*, campi in
più dichiarati dall'utente. Le domande sono state fatte prima di toccare il codice, e le
risposte sono D19–D25 (§8).

**Due provenienze, un solo modo di comparire (D19).**

- I **campi di tutti**: un elenco in Impostazioni, scheda Rubrica, nome e tipo. Ogni
  contatto personale li ha tutti, sempre nello stesso ordine nella finestra, dopo
  *Note*.
- I **campi del contatto**: il pulsante *Aggiungi un campo* della finestra chiede nome,
  tipo e valore, e propone i nomi già usati negli altri contatti. Il campo nuovo compare
  sotto quelli di tutti, con il cursore dentro.

Si salvano nel contatto, con il loro nome. È questo che fa valere D23: togliere un campo
dall'elenco delle Impostazioni non tocca i contatti, che continuano a mostrarlo come
campo proprio; rimetterlo nell'elenco con lo stesso nome lo riporta fra quelli di tutti.
Un campo si toglie da un contatto svuotandolo: un campo vuoto non si salva.

**Testo o numero (D20).** Un campo di testo è un'informazione da leggere. Un campo
numero è un recapito come gli altri: si controlla con le stesse regole di interno,
telefono e cellulare; basta da solo come «almeno un numero»; Control Invio lo dice con il
suo nome fra gli altri recapiti, e il menu contestuale lo chiama; riconosce chi telefona.
Nell'archivio è un recapito con un nome, quindi ricerca per numero, riconoscimento e
doppioni funzionano senza una seconda strada.

**Dove si vedono (D21, D24).** La ricerca della rubrica trova i valori. La scheda
completa, Control D, li legge con il loro nome dopo i campi di sempre. Il menu
contestuale ha una voce per campo: *Copia* per un campo di testo, che lo mette negli
appunti e lo rilegge; *Chiama* per un campo numero.

**Nei file (D22).** Una colonna per campo, con il nome del campo per titolo, dopo
*Provenienza*: le colonne di sempre restano uguali e nello stesso ordine. Il titolo di un
campo numero finisce con «(numero)», per esempio «Telefono di casa (numero)»: senza, un
codice cliente fatto di cifre tornerebbe indietro come un recapito da chiamare.
Importando nella rubrica personale, ogni colonna che non è abbinata a un campo di sempre
diventa un campo del contatto: numero se il titolo finisce con «(numero)» o se è un
campo numero dell'elenco, testo negli altri casi. L'analisi del file elenca queste
colonne, così si sa prima che cosa entrerà. Le importazioni nella rubrica dell'ente non
cambiano.

**L'elenco è dell'operatore (D25).** Sta nel suo `settings.json`, sezione `contacts`,
voce `personalFields`, e il pacchetto di configurazione non lo porta.

**Scelte di sviluppo, senza domanda:**

- i nomi sono unici nel contatto, senza distinguere maiuscole, e non possono essere
  quelli dei campi di sempre, né finire con «(numero)»;
- al massimo 15 campi nell'elenco e 10 per contatto: la finestra deve restare un
  elenco che si percorre con Tab, non un modulo da scorrere;
- i campi non hanno tasti di accesso, perché i loro nomi li sceglie l'operatore e
  ruberebbero le lettere a quelli fissi: si raggiungono con Tab, e ognuno ha il suo nome
  e il suo tipo letti dallo screen reader;
- il registro non scrive né i nomi né i valori dei campi;
- con la scheda Rubrica bloccata dall'amministratore l'elenco si legge ma non si cambia,
  come il resto della scheda; i campi dei contatti restano modificabili, come i contatti
  (D13);
- una colonna il cui titolo finisce con «(numero)» non entra nel riconoscimento
  automatico delle colonne: altrimenti «Telefono di casa (numero)» passava per il
  telefono, o per l'interno in un file senza la colonna *Interno*.

**Sviluppo** (ramo `campi-supplementari`).

- *Archivio*: i campi di testo nella colonna nuova `extra_json`, aggiunta da sola agli
  archivi esistenti; i campi numero fra i recapiti, con il loro nome (`PhoneNumber.Label`),
  quindi nell'indice dei numeri del riconoscimento. Un recapito senza nome si scrive come
  prima. Il testo di ricerca comprende i valori.
- *Regole* in `PersonalFields` (Core): nomi, elenco ripulito, ordine dei campi nella
  finestra, colonne dei file. Il controllo prima del salvataggio
  (`PersonalContactForm.Check`) tratta i campi numero come interno, telefono e cellulare.
- *Finestre*: `PersonalFieldWindow`, la domanda del nome, del tipo e del valore, comune
  alle due strade; nella finestra del contatto i campi stanno in un riquadro che scorre
  quando non c'entrano, con i pulsanti sempre in vista; nelle Impostazioni l'elenco con
  *Aggiungi un campo* (Alt U), *Togli il campo*, *Sposta su* e *Sposta giù*, e Canc e Alt
  con le frecce sull'elenco.
- *Rubrica*: Control D legge i campi dopo i secondi numeri; Control Invio dice i campi
  numero con il loro nome; i campi numero non sono più fra i «secondi numeri», detti una
  volta sola.
- *File*: `ContactCsvExport.FieldColumns`, `PersonalFieldColumns` e `HeadersOf`; la rubrica
  cifrata passa dalla stessa strada.
- *Prove*: `CampiSupplementariTests` (Core) e `CampiSupplementariArchivioTests` (Windows:
  l'archivio cifrato vero, i file andata e ritorno, `settings.json`, il pacchetto
  dell'ente, le finestre lette dal sorgente).

**Ancora da fare:** la prova a mano con NVDA e JAWS — la finestra con i campi, la
finestra *Aggiungi un campo* con la casella del nome che si scrive o si sceglie, l'elenco
delle Impostazioni con Canc e Alt e le frecce, le voci del menu contestuale; le prove che
spostano il fuoco, non lanciate.

---

## 5. La suoneria degli interni

### 5.1 Come si riconosce un interno, oggi

| Dove | Regola | Soglia |
|---|---|---|
| Trasferimento: conferma prima di un numero esterno, attesa su occupato | Cifre fino alla soglia, e il numero non comincia con il più | Scheda Chiamate |
| Regole di composizione: prefisso della linea esterna, numeri vietati | Forma nazionale fino alla soglia | Scheda Chiamate |
| Motore SIP, chiamate in arrivo: `CallParty.IsInternal`, che decide se l'annuncio dice «interno» o «numero» | Solo cifre, fino a cinque | **Fissa, 5** |

**La regola della suoneria è quella del trasferimento**: un numero è interno se ha al
massimo tante cifre quante ne dice la scheda Chiamate e non comincia con il più. Copre i
due criteri dell'utente, la lunghezza e il più. Oggi la regola è scritta due volte con
due soglie diverse; conviene scriverla una volta sola nel core e usarla nei tre punti
(D15). Con la soglia a 3:

| Numero che arriva | Suoneria |
|---|---|
| `201` | Interni |
| `1234` | Esterni |
| `+39 06 1234567`, `0612345678`, `3331234567` | Esterni |
| Numero nascosto, chiamata anonima | Esterni |

Le chiamate che arrivano da una coda o da un gruppo di squillo portano il numero di chi
chiama, non quello della coda: lo conferma la verifica V1.

### 5.2 Quando si sceglie

La suoneria parte all'arrivo della chiamata, prima della ricerca in rubrica
(`OnIncomingCall`, poi `SyncRinger`). Il numero c'è già nell'invito, quindi la scelta è
immediata e il primo squillo non aspetta niente. Serve solo che la chiamata ancora «in
arrivo», per la quale la rubrica non ha risposto, porti con sé il numero: oggi
`IncomingInFlight` contiene solo un'eventuale chiusura anticipata.

**Un tipo di segnale nuovo, `IncomingInternalCall` (D16).** Il riproduttore tiene già un
suono per ogni tipo di segnale ([ToneEarconPlayer.cs:62](../src/BlindPhone.Audio/ToneEarconPlayer.cs:62)),
e con un tipo nuovo:

- ogni suono resta in memoria dall'avvio, come oggi: al momento dello squillo non si apre
  nessun file;
- il registro dice quale delle due suonerie è partita;
- le tabelle che decidono dove esce e se suona (`EarconRouting`, `EarconSwitch`,
  `EarconKind.Category`) lo trattano come la suoneria di oggi: sul dispositivo della
  suoneria, e anche con i segnali acustici spenti. Le prove che percorrono tutti i tipi di
  segnale obbligano a deciderlo per scritto;
- va in fondo all'enumerazione, per non spostare i valori esistenti.

**Due chiamate in squillo.** Sul centralino dell'utente le chiamate arrivano una alla
volta, e il caso non si presenta (V4). Il codice lo copre comunque, perché BlindPhone non
rifiuta una seconda chiamata che arrivi mentre la prima squilla: la suoneria segue una
chiamata alla volta, e se passa a una dell'altro tipo cambia anche suono, con la pausa di
sempre. È una tutela del codice, non una funzione che l'operatore senta: per questo non
sta nelle note di versione.

**La soglia si legge a ogni chiamata**, così un cambiamento salvato nella scheda Chiamate
vale dalla chiamata successiva senza riavviare, come già succede per il trasferimento
(`LiveSettingsApplier`).

### 5.3 L'impostazione

**Le scelte dell'elenco degli interni (D17, decisa il 14 dicembre 2026: anche un file
proprio).** Le stesse cinque dell'elenco degli esterni: *Suoneria 1, la predefinita*,
*Suoneria 2*, *Suoneria 3*, *Segnale breve di BlindPhone*, *Personalizzata, da un tuo
file*. Chi non vuole distinguere sceglie la stessa cosa nei due elenchi; per un file, lo
stesso file.

In `settings.json`, sezione Audio:

- `Ringtone` e `RingtonePath` restano com'erano, e valgono per le chiamate esterne;
- voci nuove `InternalRingtone` e `InternalRingtonePath`, **vuote finché non si salva dal
  pannello**, come è stato fatto per `Ringtone`. La scelta si salva per nome; il percorso
  resta salvato anche quando si sceglie un'altra suoneria, così chi torna alla
  personalizzata ritrova il suo file.

**Che cosa suona per gli interni**, in quest'ordine (D18, §5.5):

1. `InternalRingtone` scritta: quella, con `InternalRingtonePath` per la personalizzata;
2. altrimenti, se per gli esterni suona qualcosa di diverso dalla Suoneria 3 — un'altra
   suoneria installata, il segnale breve o un file — gli interni suonano come gli esterni,
   con lo stesso file;
3. altrimenti la Suoneria 1.

Il secondo passo guarda la suoneria che suona davvero e non la sola presenza di
`Ringtone`. `Ringtone` si scrive al primo salvataggio del pannello dalla 1.0.28.1, anche
da chi la suoneria non l'ha mai toccata: chiunque abbia salvato un'impostazione qualsiasi
risulterebbe «aver scelto», e non avrebbe mai la Suoneria 1 per gli interni.

**Ricadute, come per gli esterni.** Un file personalizzato per gli interni che manca, sta
su un percorso di rete o non si legge fa suonare la Suoneria 1, che è la predefinita
degli interni; una suoneria installata che non si trova, il segnale breve. Ogni ricaduta
ha la sua riga nel registro. Su una postazione che segue gli esterni con un file, se il
file si guasta gli esterni suonano la Suoneria 3 e gli interni la Suoneria 1.

Il percorso di rete si rifiuta anche per il file degli interni, sia dal pannello sia dal
pacchetto di configurazione (`AcceptLocalRingtone` in
[ConfigurationBundle.cs](../src/BlindPhone.Infrastructure/ConfigurationBundle.cs)): aprire
un file su `\\host\condivisione` fa partire un'autenticazione verso quell'host con
l'identità dell'operatore. Il pacchetto (sezione Audio) porta le due voci nuove; un
pacchetto di una versione precedente non le porta, e vale l'ordine qui sopra.

La ricerca nelle impostazioni trova il nuovo elenco con «suoneria interni».

### 5.4 Il pannello

Nella scheda Audio, sezione *Suono della suoneria*:

```
Suoneria delle chiamate esterne       [Suoneria 3, la predefinita   ▾]   Alt N, come oggi
File della suoneria personalizzata    [                          ] [Scegli...]
[Ascolta la suoneria]
Suoneria delle chiamate degli interni [Suoneria 1, la predefinita   ▾]
File della suoneria degli interni     [                          ] [Scegli...]
[Ascolta la suoneria degli interni]
Sono interni i numeri fino a 3 cifre. La soglia si cambia nella scheda Chiamate.
```

- L'elenco di oggi cambia etichetta e nome accessibile, da *Suoneria* e «Suoneria delle
  chiamate in arrivo» a *Suoneria delle chiamate esterne*, e tiene Alt N.
- Il gruppo degli interni ripete quello degli esterni: il campo del file e il suo
  *Scegli* si abilitano solo con *Personalizzata*, e scegliere un file seleziona
  *Personalizzata*. Tasti di accesso: nella scheda e nella finestra restano liberi solo
  B, H, K, Q, W, X e Y. L'elenco prende la H di «c**h**iamate», Alt H; campo del file,
  *Scegli* e *Ascolta* si raggiungono con Tab dall'elenco, come quelli degli esterni dal
  loro (§5.6).
- *Ascolta la suoneria degli interni* fa sentire la scelta dell'elenco, al volume e sul
  dispositivo con cui suonerà, come il pulsante che c'è già.
- **Sulle postazioni che seguono gli esterni** (§5.3, secondo passo) l'elenco degli
  interni si apre sulla scelta degli esterni, e il campo del file sul loro file. Una frase
  lo dice: «Gli interni suonano come le chiamate esterne. Scegli qui una suoneria diversa
  per distinguerli». Salvando il pannello la scelta si scrive negli interni così com'è,
  quindi non cambia niente finché l'operatore non cambia l'elenco.
- La frase sulla soglia legge la soglia scritta nella scheda Chiamate, anche se non è
  ancora salvata. L'aiuto del campo della soglia, oggi «Serve a distinguere gli interni
  dai numeri esterni per la richiesta di conferma», aggiunge le regole di composizione e
  la suoneria.

### 5.5 Postazioni già installate

**D18, decisa il 14 dicembre 2026: dove la suoneria era stata scelta, gli interni suonano
come gli esterni.** Nessuna postazione cambia suono all'aggiornamento se l'operatore aveva
deciso qualcosa:

| Postazione prima dell'aggiornamento | Interni dopo l'aggiornamento |
|---|---|
| Suoneria 3, scelta o di partenza, oppure nessuna scelta | Suoneria 1 |
| Suoneria 1 o 2, segnale breve | La stessa degli esterni |
| File personalizzato | Lo stesso file |

Il prezzo è che la funzione resta nascosta proprio a chi una suoneria l'aveva scelta.
Per questo la nota di rilascio lo dice: «Le chiamate degli interni possono avere una
suoneria propria, nella scheda Audio. Dove la suoneria non era stata cambiata suonano con
la Suoneria 1; altrimenti suonano come le chiamate esterne finché non se ne sceglie
un'altra».

### 5.6 Sviluppo

Sviluppata il 14 dicembre 2026 sul ramo `suoneria`, con le decisioni D15–D18.

| Parte | Dove |
|---|---|
| La regola unica degli interni | [InternalNumbers.cs](../src/BlindPhone.Core/Domain/InternalNumbers.cs), usata dal trasferimento, dal gestore delle chiamate e dal motore SIP |
| La suoneria scelta all'arrivo, il cambio di suono fra due chiamate, la parola «interno» con la soglia configurata | [CallSessionManager.cs](../src/BlindPhone.Core/Services/CallSessionManager.cs), proprietà `MaxInternalNumberLength`, aggiornata dal salvataggio del pannello |
| Il tipo di segnale `IncomingInternalCall` | `EarconKind`, `EarconRouting`, `EarconSwitch`, `ToneEarconPlayer` |
| `InternalRingtone`, `InternalRingtonePath` e la regola delle postazioni installate | [AppSettings.cs](../src/BlindPhone.Infrastructure/AppSettings.cs), `InternalRingtoneFollowsExternal`, `EffectiveInternalRingtone`, `EffectiveInternalRingtonePath`; il pacchetto in `ConfigurationBundle.cs` |
| Caricamento e ricadute | [Suonerie.cs](../src/BlindPhone.App/Suonerie.cs), `CaricaInterni`; `App.ApplyRingtone` carica le due |
| Il pannello | `SettingsWindow.xaml` e `.xaml.cs`: un solo codice per i due gruppi (`GruppoSuoneria`) |
| Guida | `HelpBook.cs` (Audio), [GUIDA-FUNZIONI.md](GUIDA-FUNZIONI.md) |

**Differenze dall'analisi:**

- **Le regole di composizione non passano dalla regola unica.** Usano già la stessa
  soglia, ma sulla forma nazionale del numero compattato, dopo aver tolto il prefisso
  internazionale: è un'altra domanda, e cambiarla toccherebbe i numeri vietati e il
  prefisso della linea esterna delle postazioni installate.
- **Il motore SIP usa la regola unica con la soglia di partenza**, cinque cifre, perché
  non conosce la scheda Chiamate. Il gestore delle chiamate la riapplica con la soglia
  configurata appena la chiamata arriva, ed è quella che decide suoneria e annuncio.
- **La regola conta le cifre**, come faceva il trasferimento: «*201» o «20 1» sono
  interni, mentre il motore prima voleva solo cifre.
- **Con la soglia di partenza, cinque, anche un numero di quattro o cinque cifre è un
  interno** e suona con la suoneria degli interni. Sulla postazione dell'utente la soglia
  va portata a 3 (V2).
- La frase delle postazioni che seguono gli esterni dice «Finora gli interni hanno
  suonato come le chiamate esterne, e l'elenco parte da quella scelta. Scegline
  un'altra per distinguerli»: resta vera anche se nella stessa sessione si cambia la
  suoneria delle esterne.

**Prove automatiche:** `SuoneriaDegliInterniTests` e `RegolaDegliInterniTests` (Core),
`SceltaDellaSuoneriaTests` e `SuoneriaEDispositiviTests` ampliate (Windows), il nuovo
tipo nelle prove dei segnali. Le prove della cadenza della suoneria
(`SuoneriaEntranteTests`, `SuoneriaSuUnaSolaStradaTests`) chiamavano da numeri di quattro
cifre, ora interni: chiamano da numeri esterni, perché provano quanto dura la suoneria e
non quale suona.

**Ancora da fare:** la prova a mano del pannello con NVDA e JAWS (etichette, Alt H, frasi
sotto l'elenco). Rilasciata con la 1.0.29.

---

## 6. Cose trovate per strada

- **F2 e Control F nella rubrica.** La scheda dei tasti rapidi (docs/SCHEDA-TASTI-RAPIDI.md,
  §7) e l'analisi di progetto (docs/ANALISI-BLINDPHONE.md, §12) indicano «Modifica
  contatto locale — F2» e «Aggiungi o togli dai preferiti — Control F». Nessuno dei due è
  sviluppato in `ContactsWindow`. F2 per la modifica non va sviluppato: F2 è *Rispondi*
  in tutto il programma, e nella rubrica deve rispondere o non fare niente (§4.4). La riga
  va corretta in «Modifica contatto personale — Control E», anche nella tabella
  dell'analisi di progetto. Per Control F nessun percorso del programma imposta un
  preferito: o lo si sviluppa più avanti o la riga va tolta dalla scheda.
- **La parola «interno» negli annunci** dipende dalla soglia fissa del motore SIP, non da
  quella della scheda Chiamate (§5.1). Con la soglia a 3, un chiamante con un numero di
  quattro cifre viene annunciato come «interno». La correzione è la stessa regola unica
  (D15).
- **Il valore di partenza della provenienza** in `Contact.Source` è «Locale», ma nessuna
  sorgente lo usa: ognuna scrive il proprio nome. Non serve cambiarlo; la rubrica
  personale userà una costante sua.

---

## 7. Fuori da questa analisi

- **La suoneria per il singolo contatto**, il caso del collega centralinista. Il
  committente non la chiede adesso. Quando servirà, sarà un campo *Suoneria* nel contatto
  personale, con un vincolo: la suoneria parte **prima** che la rubrica risponda (§5.2), e
  la ricerca può durare fino a 300 millisecondi (`IncomingLookupLimit`). Si dovrà
  scegliere fra ritardare il primo squillo, cosa già scartata con l'analisi della
  suoneria, e cambiare suono dal secondo. Il campo `IsVip` dell'archivio, descritto come
  «fa scattare suoneria e priorità dedicate», non è usato da nessuna parte.
- Copiare una voce dell'ente nella rubrica personale (§4.4).
- Gruppi, preferiti e numeri rapidi nella rubrica personale.
- Allineare la rubrica personale fra più postazioni dello stesso operatore: oggi si fa
  esportando e importando (§4.6).

---

## 8. Decisioni

Prese dal committente il 14 dicembre 2026, una per una. Dove ha scelto l'alternativa a
quella proposta (D2, D17, D18) la colonna *Scelta* lo dice, e i paragrafi citati sono già
riscritti di conseguenza.

### Rubrica personale

| # | Decisione | Scelta | Scartata | Costo |
|---|---|---|---|---|
| **D1** | Dove stanno i contatti personali (§4.1) | **Nello stesso archivio cifrato**, provenienza «Rubrica personale»; modificabili e cancellabili solo quelli | Un archivio a parte | Piccolo |
| **D2** | Campi della finestra (§4.2) | **Alternativa: anche reparto, email e note.** Undici campi; la colonna *Note* si rilegge dal file (§4.6) | Solo nome, cognome, descrizione, interno, telefono, cellulare, ente, pronuncia | Piccolo |
| **D3** | Finestra modale o no (§4.2) | **Non modale**, una alla volta, nel giro di ALT+F6, con conferma su Esc se c'è qualcosa di scritto | Modale, come i dialoghi momentanei | Piccolo |
| **D4** | Comando dal campo di composizione (§4.3) | **Control N, solo locale**; con il campo vuoto prende il numero di Alt C | Solo il contenuto del campo | Piccolo |
| **D5** | Nella rubrica F6 (§4.3, §4.4) | **Pulsante *Nuovo contatto* e Control N; Control E modifica e Canc elimina, solo i personali**; nel menu contestuale della riga *Aggiungi*, *Modifica* ed *Elimina*, **solo sulle righe della rubrica personale** (§4.4.1); *Modifica* ed *Elimina* anche come pulsanti. F2 non modifica | Alt Invio al posto di Control E | Medio |
| **D6** | Dalle ultime chiamate (§4.3) | **Sì, Control N sulla riga** | No | Piccolo |
| **D7** | Ordine (§4.5) | **Personali per primi**, nella ricerca e nel riconoscimento del chiamante | L'ordine di oggi | Piccolo |
| **D8** | Riconoscerle nella tabella (§4.5) | **Colonna *Rubrica* in fondo**, «personale» o «ente», e la scheda completa lo dice | Niente colonna, solo la scheda completa | Piccolo |
| **D9** | Numero già in rubrica (§4.2) | **Si salva e lo si dice** | Si chiede conferma prima di salvare | Minimo |
| **D10** | Esportazione (§4.6) | **Scelta *Solo i contatti personali***, se ce ne sono | Solo l'esportazione di tutto, come oggi | Piccolo |
| **D11** | Importazione (§4.6) | **Casella *Aggiungi alla rubrica personale***, senza doppioni, spuntata da sola per un file di soli personali | Le voci importate restano voci di file | Medio |
| **D12** | *Svuota la rubrica* (§4.7) | **Non tocca i personali**, e la conferma lo dice | Cancella tutto, come oggi | Minimo |
| **D13** | Sezione Rubrica bloccata, postazioni condivise (§4.7) | **Personali sempre modificabili**; nessuna politica per spegnerli adesso | Il blocco della sezione blocca anche i personali | Minimo |
| **D14** | Il tasto di *Rispondi* nella rubrica (§4.4) | **Con una chiamata che squilla, porta avanti la principale e risponde**; senza, non fa niente come oggi | Nella rubrica non fa niente, come oggi | Piccolo |

### Campi supplementari

Prese il 15 dicembre 2026, con due giri di domande prima dello sviluppo (§4.9).

| # | Decisione | Scelta |
|---|---|---|
| **D19** | Chi dichiara i campi | **Tutte e due le strade**: l'elenco in Impostazioni, scheda Rubrica, dà i campi a tutti i contatti personali; dalla finestra se ne aggiungono al singolo contatto |
| **D20** | Che cosa contiene un campo | **Testo o numero**, scelto da chi lo dichiara; un campo numero si chiama e riconosce chi telefona |
| **D21** | Dove si vedono | **Ricerca della rubrica, scheda Control D e menu contestuale** |
| **D22** | Esportazione e importazione | **Una colonna per campo**; le colonne sconosciute di un file importato nella rubrica personale diventano campi |
| **D23** | Campo tolto dall'elenco | **I valori restano nel contatto**, come campi del contatto |
| **D24** | Voce del menu contestuale | **Testo copia, numero chiama** |
| **D25** | Pacchetto di configurazione | **No**: l'elenco è dell'operatore, e un pacchetto dell'ente non lo tocca |

### Suoneria degli interni

| # | Decisione | Scelta | Scartata | Costo |
|---|---|---|---|---|
| **D15** | Una regola sola per gli interni (§5.1, §6) | **Sì**: la soglia della scheda Chiamate vale anche per il motore SIP, quindi per la parola «interno» negli annunci | La soglia solo per la suoneria; il motore resta a cinque cifre | Piccolo |
| **D16** | Come il riproduttore distingue le due suonerie (§5.2) | **Un tipo di segnale nuovo**, trattato come la suoneria di oggi | Un solo tipo con due suoni, scelti da un parametro | Piccolo |
| **D17** | Scelte dell'elenco degli interni (§5.3) | **Alternativa: anche un file proprio.** Le stesse cinque scelte degli esterni, con un secondo campo del file e un secondo *Scegli* | Quattro scelte più *Come le chiamate esterne*, senza file proprio | Piccolo |
| **D18** | Postazioni già installate (§5.5) | **Alternativa: dove la suoneria era stata cambiata, gli interni suonano come gli esterni** finché non se ne sceglie un'altra; altrove Suoneria 1 | Suoneria 1 dappertutto | Minimo |

---

## 9. Verifiche

| # | Verifica | Chi | Stato |
|---|---|---|---|
| V1 | Sul centralino dell'utente: con che numero arriva una chiamata da un interno (tre cifre nella parte utente dell'indirizzo?), una chiamata esterna (con lo 0 davanti, con +39, con il nome del fascio?) e una chiamata che passa da una coda o da un gruppo di squillo. Il registro della postazione scrive il numero di ogni chiamante («Chiamante … non presente in rubrica», «… riconosciuto in rubrica») | Utente, dal registro di una giornata | **[DA VERIFICARE]** |
| V2 | La soglia nella scheda Chiamate della postazione è a 3 | Utente | **[DA VERIFICARE]** |
| V3 | La finestra *Nuovo contatto* con NVDA e JAWS: etichette, errori detti e cursore sul campo, conferma su Esc, ritorno del fuoco, chiamata in arrivo a metà compilazione. Nella rubrica: il menu contestuale su una riga personale e su una dell'ente (voci, nomi, tasti letti accanto, tasti di accesso), F2 mentre squilla | Committente, a mano | **[DA VERIFICARE]** |
| V4 | Due chiamate insieme, un interno e un esterno: la suoneria cambia suono quando passa dall'una all'altra | Committente | **Non si presenta**: sul centralino dell'utente le chiamate arrivano una alla volta (14 dicembre 2026). Resta la prova automatica sul motore finto, per il caso di un centralino che ne mandi due (§5.2) |
| V5 | Esportare i soli personali, importarli su un'altra postazione: tornano personali e modificabili, e importandoli due volte non si raddoppiano | Prova automatica, poi a mano | **[DA VERIFICARE]** |

Le prove che aprono la finestra e spostano il fuoco le lancia l'utente, come le altre
della stessa famiglia: sul PC di sviluppo è attivo NVDA.

---

## 10. File da toccare e prove automatiche

| Progetto | File | Che cosa |
|---|---|---|
| Core | `Abstractions/IContactRepository.cs` | Salva una voce, elimina una voce personale, svuota tranne i personali, conta i personali |
| Core | `Domain/Contact.cs` o un file nuovo | La costante della provenienza «Rubrica personale» e la proprietà *è personale* |
| Core | File nuovo, regola degli interni | La regola unica (D15), usata da `TransferOrchestrator`, `CallSessionManager` e motore SIP; `DialingRules` tiene la sua sulla forma nazionale, con la stessa soglia (§5.6) |
| Core | `Services/CallSessionManager.cs` | Numero nella chiamata in arrivo, tipo di suoneria in `SyncRinger`, soglia letta a ogni chiamata |
| Core | `Accessibility/EarconKind.cs`, `EarconSwitch.cs`, `EarconRouting.cs` | Il nuovo tipo di segnale (D16) |
| Core | `Domain/HotkeyCommand.cs`, `Services/HotkeyCommandCatalog.cs`, `Services/HotkeyProfile.cs` | *Aggiungi alla rubrica*, Control N locale |
| Core | `Services/HelpBook.cs` | Argomento della rubrica: nuovo contatto, Control E, Canc, menu contestuale, F2 che risponde, importazione nella rubrica personale |
| Contacts | `SqliteContactRepository.cs` | Le operazioni nuove, l'ordine dei personali (D7) |
| Contacts | `ContactExport.cs`, `ContactCsvExport.cs`, `CsvContactSource.cs` | Esportazione dei soli personali, rilettura della *Provenienza* e delle *Note*, la voce *Note* nell'abbinamento delle colonne (D2), importazione senza doppioni |
| Infrastructure | `AppSettings.cs`, `ConfigurationBundle.cs` | `InternalRingtone` e `InternalRingtonePath`; che cosa suona per gli interni quando sono vuote (D18, §5.3); il pacchetto Audio, con il rifiuto dei percorsi di rete anche per il file degli interni |
| Telephony | `SipTelephonyEngine.cs` | La regola unica al posto delle cinque cifre fisse (D15) |
| Audio | `ToneEarconPlayer.cs` | Il nuovo tipo nel segnale sintetizzato e nella riga di registro dello squillo mancato |
| App | File nuovo, `PersonalContactWindow.xaml` e `.xaml.cs` | La finestra, con gli undici campi (D2) |
| App | `ContactsWindow.xaml` e `.xaml.cs` | Pulsanti, tasti, colonna *Rubrica*, annuncio di apertura; il tasto di *Rispondi* girato alla principale (D14) |
| App | `MenuDellInterno.cs` | Le voci *Aggiungi*, *Modifica* ed *Elimina* in fondo al menu, solo nella rubrica e solo sulle righe personali; il nome del menu nella rubrica (§4.4.1) |
| App | `MainWindow.xaml.cs`, `CallHistoryWindow.xaml.cs` | Il comando nella principale e nelle ultime chiamate |
| App | `SettingsWindow.xaml` e `.xaml.cs` | Il gruppo degli interni: elenco, file, *Scegli*, *Ascolta* e la frase sulle postazioni che seguono gli esterni (§5.4); *Svuota la rubrica*; casella dell'importazione e casella *Note* dell'abbinamento; conteggio dei personali |
| App | `ExportContactsWindow.xaml` e `.xaml.cs` | La scelta *Solo i contatti personali* |
| App | `Suonerie.cs`, `App.xaml.cs`, `LiveSettingsApplier.cs` | Caricamento della suoneria degli interni, file proprio compreso, con la ricaduta sulla Suoneria 1; registrazione della finestra |
| Documenti | `SCHEDA-TASTI-RAPIDI.md`, `ANALISI-BLINDPHONE.md` §12, `GUIDA-FUNZIONI.md`, `README.md` di docs | Tasti nuovi, la riga di F2 che diventa Control E e quella di Control F (§6), indice dei documenti; al rilascio `CHANGELOG.md` e le note in `dist/` |

**Prove automatiche, senza finestre:**

- `RubricaPersonaleTests` (Windows.Tests, sull'archivio vero): salvare una voce nuova;
  modificarla cambia anche la pronuncia; eliminare tocca solo i personali e rifiuta una
  voce dell'ente; i personali sopravvivono al riallineamento con *sostituisci*, alla
  reimportazione dello stesso file e a *Svuota la rubrica*; vengono per primi nella
  ricerca e nel riconoscimento del chiamante; si esportano da soli; reimportati tornano
  personali, senza doppioni, con reparto, email e note.
- `SuoneriaDegliInterniTests` (Core.Tests, con il motore finto): un numero di tre cifre
  fa partire la suoneria degli interni; un numero lungo, con il più o nascosto quella
  degli esterni; la soglia cambiata vale dalla chiamata successiva; con due chiamate di
  tipo diverso la suoneria cambia suono passando dall'una all'altra; la chiusura ferma
  entrambe.
- `RegolaDegliInterniTests` (Core.Tests): gli esempi di §5.1, e lo stesso esito per
  trasferimento, composizione, suoneria e annuncio.
- `SceltaDellaSuoneriaTests`, ampliata: con `InternalRingtone` vuota gli interni hanno
  la Suoneria 1 se gli esterni hanno la Suoneria 3 o nessuna scelta, e la stessa cosa
  degli esterni (file compreso) se hanno altro; la scelta e il file sopravvivono al
  riavvio e viaggiano con il pacchetto Audio; un percorso di rete per il file degli
  interni si rifiuta; un file degli interni che manca fa suonare la Suoneria 1; il nuovo
  elenco ha le cinque scelte, un'etichetta e un tasto di accesso.
- L'abbinamento delle colonne riconosce *Note* da solo, e le note del file si uniscono ai
  valori scartati dai numeri.
- Le prove che percorrono tutti i tipi di segnale (`EarconRoutingTests`,
  `InterruttoreDeiSegnaliTests`) includono il tipo nuovo.
- Le voci del menu contestuale, composte da una funzione che non apre finestre: su una
  riga personale le due di sempre più *Aggiungi*, *Modifica* ed *Elimina*, con il nome del
  contatto e il tasto; su una riga dell'ente solo le due di sempre.
- Control E e Canc della rubrica non coincidono con nessun tasto locale del profilo
  predefinito; Control N coincide di proposito con *Aggiungi alla rubrica* della
  principale, che fa la stessa cosa.

**Prove che spostano il fuoco**, da lanciare a mano: apertura della finestra dalla
principale, dalla rubrica e dalle ultime chiamate, e ritorno del fuoco dopo il salvataggio;
F2 nella rubrica con una chiamata che squilla porta avanti la principale e risponde, e
senza chiamata lascia il fuoco nella rubrica.

---

## 11. Stima

| Lavoro | Giorni |
|---|---|
| Archivio: operazioni nuove, ordine, *Svuota la rubrica* | 0,5 |
| Finestra *Nuovo contatto* / *Modifica contatto*, undici campi | 1–1,5 |
| Comandi: principale, rubrica (nuovo, Control E, Canc, menu contestuale, colonna, F2 che risponde), ultime chiamate | 1–1,5 |
| Esportazione dei soli personali, importazione nella rubrica personale, rilettura delle note | 1–1,5 |
| Guida, scheda dei tasti, prove automatiche della rubrica | 1 |
| **Rubrica personale** | **4,5–6** |
| Regola unica degli interni, tipo di segnale nuovo, scelta allo squillo | 0,5 |
| Impostazione, pannello con il file proprio degli interni, postazioni già installate, pacchetto di configurazione, prove | 1–1,5 |
| **Suoneria degli interni** | **1,5–2** |
