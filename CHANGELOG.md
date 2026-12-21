# Novità delle versioni di BlindPhone

Le novità di ogni versione, dalla più recente alla prima, una per riga. Sono le righe
che BlindPhone mostra nella finestra Aggiornamenti prima di installare una versione, prese
dalle note di versione: per ogni versione vale l'ultima stesura, cioè la nota
1.0.29.2 dalla 1.0.7 in poi e la nota 1.0.7 per le versioni precedenti. Le note x64 e
arm64 della stessa versione hanno lo stesso testo, e qui compaiono una volta sola.

Note e firme di ogni versione sono allegate alla sua
[GitHub Release](https://github.com/stefo92/BlindPhone/releases), con il tag uguale alla
versione. Quelle delle versioni senza un commit di origine, dalla 1.0.1 alla 1.0.9, la
1.0.21 e la 1.0.21.1, sono nella Release
[archivio-note](https://github.com/stefo92/BlindPhone/releases/tag/archivio-note).

Le righe segnate *(riga che le note successive non riportano più)* sono uscite con quella
versione e poi sono state tolte dalle note cumulative: descrivono la versione di allora,
e la versione attuale può comportarsi in modo diverso.

Come si aggiunge una versione nuova è in
[docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md#10-firma-digitale).

## 1.0.29.2 — 21 dicembre 2026

- Esporta la rubrica puo' portare anche l'elenco dei colleghi della scheda Colleghi, per dare lo stesso elenco a un'altra postazione senza ricopiarlo. La casella Includi l'elenco dei colleghi, Alt I, compare quando l'elenco c'e', e' gia' spuntata e dice quanti interni contiene
- L'elenco viaggia solo nel file cifrato: scegliendo il CSV in chiaro la casella si spegne, e torna com'era se torni al file cifrato
- Importando un file che porta l'elenco compare la casella Importa anche l'elenco dei colleghi. L'elenco del file prende il posto di quello della postazione, non si aggiunge: per questo la casella si spunta da sola solo dove l'elenco manca, e il testo sotto dice quanti interni hai adesso. La sezione dei colleghi si aggiorna senza riavviare
- Un file con l'elenco dei colleghi si apre dalla 1.0.29.2 in poi: le versioni precedenti dicono di aggiornare BlindPhone. Senza elenco il file e' quello di sempre, e lo apre anche una postazione non aggiornata
- In Impostazioni, scheda Audio, i volumi della conversazione, della suoneria e della voce degli annunci cambiano mentre sposti il cursore, anche sulla chiamata in corso e senza salvare. Salva per tenerli: se chiudi senza salvare tornano quelli di prima
- Fuori dalle chiamate, mezzo secondo dopo l'ultima freccia, un segnale breve fa sentire il nuovo volume della conversazione o della suoneria, sul dispositivo scelto
- Ogni freccia cambia il volume della stessa quantita', e a 50 si sente circa la meta': prima, scendendo da 100, le prime frecce quasi non si sentivano. 100 resta il volume pieno e 10 il minimo. La postazione suona come prima, ma il numero accanto al cursore puo' cambiare: il 40 per cento di prima ora si legge 65
- Il riepilogo di CONTROL+F5 dice anche il numero di chi e' in linea, dopo il nome, letto come hai scelto in Impostazioni, scheda Accessibilita', Come leggere i numeri. Se la persona non ha un nome il numero si dice una volta sola
- Nella guida, F1, gli argomenti La rubrica e Sapere chi e' in turno spiegano come portare l'elenco dei colleghi su un'altra postazione, e l'argomento Quando qualcosa non funziona i nuovi cursori del volume

## 1.0.29.1 — 16 dicembre 2026

- Se scrivi un numero con spazi o parentesi, per esempio (06) 1234 5678, la chiamata ora parte: BlindPhone li toglie prima di comporre
- Il blocco numerico del tastierino resta sempre acceso finche' BlindPhone e' in esecuzione, anche se lo spegni. In Impostazioni, scheda Accessibilita', la casella Tieni sempre acceso il blocco numerico, Alt U, lo disattiva se ti serve il tastierino come frecce

## 1.0.29 — 14 dicembre 2026

- Nuova rubrica personale: oltre alla rubrica dell'ente puoi tenere i tuoi contatti. Stanno nello stesso archivio cifrato della postazione, si cercano insieme agli altri con F6 e riconoscono chi ti chiama allo stesso modo
- CONTROL+N dalla finestra principale apre la finestra Nuovo contatto con il numero gia' scritto: quello del campo di composizione o, con il campo vuoto, quello che copierebbe ALT+C. Nella rubrica CONTROL+N, o il pulsante Nuovo contatto, propone il numero che stavi cercando; nelle ultime chiamate salva il numero della riga
- La finestra ha undici campi: nome, cognome, descrizione, interno, telefono, cellulare, ente o azienda, reparto, email, pronuncia e note. Il numero va da solo nel campo giusto, Invio salva da qualunque campo ed ESC chiude chiedendo conferma se hai scritto qualcosa
- La finestra non blocca il telefono: se squilla mentre compili rispondi con F2 e ci torni dopo, con quello che avevi scritto. Mentre squilla, F2 risponde anche dalla rubrica
- Nella rubrica CONTROL+E modifica e CANC elimina, dopo una conferma, i contatti della rubrica personale; le stesse voci sono nel menu contestuale, solo sulle righe personali. L'ultima colonna, Rubrica, dice personale o ente. I contatti dell'ente non si modificano: li riscrive il riallineamento
- I contatti personali vengono per primi nei risultati e nel riconoscimento del chiamante. Se salvi come personale un numero che e' gia' in rubrica, la voce ti dice con quale nome si annunceranno le sue chiamate
- Riallineamento, reimportazione e Svuota la rubrica non toccano i contatti personali. Esporta la rubrica offre Solo i contatti personali: e' il salvataggio della tua rubrica, da fare ogni tanto, perche' se l'archivio della postazione riparte vuoto i contatti personali tornano solo da quel file
- All'importazione la nuova casella Aggiungi alla rubrica personale, ALT+A, rimette i contatti nella rubrica personale senza doppioni, e si spunta da sola per un salvataggio della rubrica personale. Vale anche per un CSV preparato in Excel
- La colonna Note di un CSV ora si rilegge, con la nuova casella Note nell'abbinamento delle colonne. Un CSV esportato da BlindPhone si reimporta con tutti i suoi campi: prima perdeva cellulare, email, ente e pronuncia
- Gli interni possono suonare in modo diverso dalle chiamate esterne. In Impostazioni, scheda Audio, l'elenco Suoneria si chiama ora Suoneria delle chiamate esterne, sempre Alt N, e sotto c'e' Suoneria delle chiamate degli interni, Alt H, con le stesse cinque scelte, un tuo file compreso, e il suo pulsante Ascolta
- Di partenza le chiamate esterne suonano con la Suoneria 3 e gli interni con la Suoneria 1. Se per le esterne avevi scelto un'altra suoneria, il segnale breve o un tuo file, gli interni continuano a suonare cosi' finche' non cambi il nuovo elenco
- E' interno un numero che non supera la lunghezza scritta in Impostazioni, scheda Chiamate, che di partenza e' di 5 cifre: con interni di tre cifre portala a 3. La stessa soglia decide anche quando la voce dice interno all'arrivo di una chiamata, che prima contava sempre fino a 5 cifre
- Nella guida, F1, l'argomento La rubrica spiega la rubrica personale, e l'argomento Impostazioni e prima configurazione la suoneria degli interni
- Per l'assistenza: il registro diagnostico non scrive i nomi dei contatti personali salvati o eliminati, solo il loro identificativo, e il riepilogo diagnostico ricorda di reimportare la rubrica personale quando l'archivio e' ripartito vuoto

## 1.0.28.1 — 13 dicembre 2026

- In Impostazioni, scheda Audio, il nuovo elenco Suoneria, Alt N, propone tre suonerie di BlindPhone, Suoneria 1, 2 e 3, di uno o due secondi e tutte allo stesso volume; poi il segnale breve di BlindPhone e Personalizzata, per usare un tuo file audio
- Di partenza suona la Suoneria 3, anche dopo l'aggiornamento se usavi il segnale breve: se preferisci il suono di prima scegli Segnale breve di BlindPhone. Chi aveva scelto un proprio file lo ritrova
- Il campo del file e il pulsante Scegli si usano con Personalizzata, e scegliere un file la seleziona da solo. Il pulsante Torna al segnale predefinito non c'e' piu': basta scegliere dall'elenco. Ascolta la suoneria, Alt T, fa sentire la scelta sul dispositivo della suoneria, anche prima di salvare
- La suoneria suona sempre allo stesso modo: il primo squillo parte appena arriva la chiamata, gli squilli non si sovrappongono piu' anche con un file lungo, e alla risposta il suono si ferma subito
- Se la rubrica e' lenta il primo squillo non la aspetta, e dopo tre decimi di secondo la voce dice il numero. Se il centralino ritira la chiamata mentre si cerca il nome, la suoneria si ferma e la chiamata risulta persa, invece di continuare a squillare
- Due chiamate che arrivano quasi insieme non lasciano piu' muta la seconda
- Se il dispositivo scelto per la suoneria non risponde, per esempio gli altoparlanti del monitor in standby, lo squillo si ripete subito sul dispositivo predefinito di Windows e la voce lo dice una volta sola. Quando il dispositivo torna, la suoneria torna su di lui da sola, senza riavviare: prima restava sul predefinito fino al riavvio. Vale anche per la voce degli annunci
- La suoneria personalizzata si legge quando salvi e si suona dalla memoria, fino a 30 secondi: un file che non si legge come audio il pannello lo dice subito, e le chiamate squillano con la Suoneria 3
- Se nella scheda Audio provi un altro dispositivo e chiudi senza salvare, torna quello salvato: prima la suoneria restava sul dispositivo provato fino al riavvio
- Le statistiche d'uso anonime partono accese, per la fase beta: al primo avvio dopo l'aggiornamento BlindPhone spunta la casella da se', una volta sola, e lo dice. Vale anche se avevi risposto no alla domanda del primo avvio, che non c'e' piu'
- Si spengono quando vuoi da Impostazioni, scheda Diagnostica, Alt T, e restano spente; se l'ente ha bloccato quella scheda, per spegnerle serve chi amministra la postazione. Un ente le spegne per tutti con un pacchetto di configurazione con una revisione nuova
- Per l'assistenza: il registro diagnostico ha una riga per ogni squillo che nessun dispositivo ha suonato, e una per ogni dispositivo audio che smette di rispondere o che torna

## 1.0.28 — 11 dicembre 2026

- Nuova funzione Attesa su occupato: quando trasferisci un cliente a un collega occupato, BlindPhone puo' tenerlo in attesa con una musica e un messaggio e passarglielo appena si libera, anche se il centralino non mette in coda le chiamate verso un interno occupato
- La funzione e' spenta di partenza: finche' il tecnico non sceglie una modalita' nella nuova scheda Attesa su occupato delle Impostazioni, nel gruppo Lavoro, BlindPhone si comporta come la 1.0.27. Tutto si salva nel file delle impostazioni, la password dell'interno d'appoggio nell'archivio cifrato
- Le modalita' sono quattro: sulla tua linea, con la musica di BlindPhone; su un interno d'appoggio che BlindPhone registra accanto al tuo, cosi' la tua linea resta libera; al centralino, se offre la coda su occupato; automatica, che usa l'interno d'appoggio quando e' registrato
- Con la funzione accesa trasferisci come sempre con F9: se il collega e' occupato il cliente va in attesa da solo e la voce ti dice per chi aspetta. ESC nei primi dieci secondi lo riprende e torni in linea con lui
- BlindPhone guarda lo stato del collega sul centralino, dove c'e', o lo richiama in silenzio a intervalli, e gli passa il cliente quando il telefono squilla, quando risponde o con un annuncio, secondo la scelta del tecnico. La voce ti dice quando e' passato, e anche se il cliente ha riagganciato prima
- L'attesa non dura per sempre: dopo cinque minuti, o il tempo scelto dal tecnico, il cliente torna da te oppure va alla segreteria del collega
- MAIUSC+F7 porta all'elenco dei clienti in attesa, che compare solo quando qualcuno aspetta: ogni riga dice chi e', per chi aspetta e da quanto. Piu' o Invio lo riprende, diviso o Canc chiude la sua chiamata, meno lo passa a un altro interno
- Il riepilogo di CONTROL+F5 dice anche quanti clienti aspettano
- Se chiudi BlindPhone mentre qualcuno aspetta, ti chiede conferma; poi i clienti passano al numero di riserva scelto dal tecnico, o le loro chiamate si chiudono se il numero manca. Finche' qualcuno aspetta, gli aggiornamenti non si propongono
- Alcuni centralini rifiutano allo stesso modo il collega occupato e quello con il telefono spento. Per non far aspettare un cliente per niente, va in attesa solo se lo stato del collega sul centralino dice occupato
- Negli altri casi il cliente torna da te come prima, e la voce dice perche': non raggiungibile, fuori servizio, in non disturbare, oppure occupato o non raggiungibile quando lo stato del collega non si conosce
- Con la funzione accesa anche il trasferimento cieco verso un interno, con doppio F9, Invio o Trasferisci subito, chiama prima il collega e gli passa il cliente appena squilla: un collega occupato non fa piu' perdere il cliente. Il collega sente un attimo di squillo in piu'
- Se premi F9 la seconda volta prima che il collega squilli, il trasferimento aspetta lo squillo per al massimo cinque secondi. Se nel frattempo il collega rifiuta, il cliente va in attesa
- Se durante l'attesa il collega spegne il telefono, il cliente torna subito da te e la voce dice non raggiungibile, invece di aspettare fino alla scadenza
- Nella guida, F1, c'e' il nuovo argomento Il collega e' occupato: l'attesa
- Per il tecnico: nel gruppo Avanzate della scheda si cambiano codici di occupato e tono se il centralino ne usa di diversi. Non serve aggiungere 480 e 603: quando arrivano senza squillo valgono gia' come occupato se lo stato del collega lo conferma
- Per l'assistenza: il registro diagnostico dice come si e' chiusa ogni consultazione verso un interno rimasta senza risposta, con codice, causa, squillo e stato del collega, e che cosa e' successo a ogni attesa

## 1.0.27 — 10 dicembre 2026

- In Impostazioni, scheda Rubrica, in fondo alla scheda c'e' il nuovo pulsante Esporta la rubrica, Alt P: salva tutta la rubrica in un file, cifrato per portarla su un'altra postazione con BlindPhone, oppure CSV in chiaro per aprirla con Excel
- Il file cifrato di BlindPhone, con estensione bprubrica, si apre soltanto importandolo in BlindPhone con la password: chi lo trova su una chiavetta o in un allegato non legge niente. E' la forma proposta
- La password la propone BlindPhone: sedici lettere minuscole e cifre in quattro gruppi, senza i caratteri che si confondono a voce come zero e o, uno ed elle. Puoi generarne un'altra o scriverne una tua di almeno 12 caratteri
- BlindPhone non conserva la password da nessuna parte: annotala prima di esportare, perche' senza password il file non si apre piu', nemmeno per l'assistenza. Comunicala per un'altra via, per esempio a voce al telefono, e mai insieme al file
- Il pulsante Copia la password la mette negli appunti chiedendo a Windows di non tenerla nella cronologia degli appunti e di non mandarla agli altri dispositivi
- Per importare il file cifrato sceglilo al passo File da importare, come un CSV: BlindPhone lo riconosce dal contenuto e chiede la password, poi passa direttamente all'anteprima, senza abbinare le colonne
- Una password generata si puo' scrivere anche senza trattini e con le maiuscole. La casella Mostra la password mentre la scrivi fa leggere allo screen reader i caratteri invece di asterisco, per controllare una password dettata
- Se la password non apre il file la voce lo dice e la casella si svuota per riprovare: o la password e' sbagliata, o il file e' stato modificato dopo l'esportazione. Un file incompleto o di una versione piu' recente si riconosce prima di chiedere la password
- Il CSV in chiaro usa il punto e virgola e la codifica che Excel riconosce: si apre con un doppio clic gia' diviso in colonne e con le lettere accentate giuste. Si reimporta su un'altra postazione con le colonne abbinate da sole
- Prima di salvare il CSV in chiaro BlindPhone chiede conferma, perche' chi lo apre legge nomi, numeri e note; e chiede di nuovo se la cartella scelta e' in rete o sincronizzata con OneDrive
- Nel file vanno nominativo, nome, cognome, recapiti, descrizione, reparto, ente, qualifica, padiglione, piano, posta elettronica, pronuncia, note e provenienza. Preferiti, numeri rapidi, VIP e non trasferire restano sulla postazione
- Reimportando tornano un interno, un telefono e un cellulare per voce; gli altri numeri finiscono nella colonna Altri numeri, che si legge ma non si reimporta, come le note
- Un valore che Excel eseguirebbe come formula, perche' comincia con uguale o chiocciola, riceve un apostrofo davanti; i numeri di telefono con il piu' davanti restano come sono
- Importando un CSV, BlindPhone toglie l'apostrofo davanti a uguale, piu', meno e chiocciola: esportare e reimportare non cambia i dati. E' l'unica differenza nell'importazione dei CSV di sempre
- L'argomento Rubrica della guida spiega l'esportazione, il file cifrato e la sua importazione
- Da Rubrica, Guida, Ultime chiamate e Messaggi ALT+TAB torna alla postazione: prima, con lo screen reader, andava a un altro programma o restava dov'era
- Le stesse finestre si aprono centrate sulla finestra da cui le apri, si chiudono quando chiudi BlindPhone e restano aperte quando lo riponi nell'area di notifica
- ALT+F6 e ALT+MAIUSC+F6 passano alla finestra di BlindPhone successiva e precedente, da qualunque finestra del programma: premuto e lasciato torna alla finestra usata prima, tenendo giu' ALT si scorrono tutte. Con lo screen reader acceso dice solo Finestra 2 di 3
- I due comandi si cambiano dalla scheda Tasti rapidi, e un profilo gia' salvato li riceve senza perdere le sue combinazioni: se ALT+F6 e' gia' usata, il comando resta senza tasto
- Le Impostazioni non sono piu' modali: mentre sono aperte puoi tornare alla postazione con ALT+TAB, e riaprendole ritrovi quelle gia' aperte. La password dell'amministratore si chiede solo alla prima apertura, e chiudendo senza salvare i valori provati tornano com'erano
- La finestra degli Aggiornamenti non e' piu' modale ed e' sempre in ALT+TAB. Chiusa durante lo scaricamento non installa niente, e con una chiamata in corso Installa adesso non chiude BlindPhone
- Con una finestra di conferma aperta, il tasto globale che porta avanti BlindPhone, l'icona nell'area di notifica e una chiamata in arrivo portano avanti la conferma, invece della postazione che non accettava tasti. Alla chiamata la voce dice con quale tasto globale rispondere
- Il motore .NET e' aggiornato alla 10.0.16, l'aggiornamento di sicurezza di dicembre, e sono aggiornate la libreria SIP, quella audio e quella che legge la rubrica da SQL Server. Dalla rubrica collegata a SQL Server non si raggiunge piu' SQL Server 2005

## 1.0.26.2 — 5 dicembre 2026

- Con una cuffia Jabra collegata al computer due volte, con la chiavetta e anche con il cavo o con il Bluetooth del computer, le chiamate non vanno piu' in attesa da sole appena rispondi, e non ci tornano ogni volta che le riprendi: il tasto dell'attesa che la cuffia manda da se' quando si accende la spia della linea viene riconosciuto e ignorato
- Nelle stesse condizioni, a ogni chiamata in uscita non senti piu' il segnale di comando rifiutato senza aver premuto niente
- Il tasto dell'attesa della cuffia, premuto da te, funziona come prima. L'unica differenza: non conta se lo premi nel mezzo secondo che segue una risposta o una ripresa, e in quel caso basta premerlo di nuovo
- Quando BlindPhone ignora il tasto dell'attesa per questo motivo lo scrive nel registro diagnostico anche al livello normale, con il nome della cuffia: all'assistenza basta il pacchetto, senza dover riprodurre il guasto
- Nella guida, argomento Rispondere dal pulsante della cuffia, un nuovo paragrafo spiega di collegare la cuffia al computer una volta sola e di ricaricarla da un alimentatore o dalla sua base
- In Impostazioni, scheda Account SIP, in fondo alla sezione Avanzate, l'elenco dei codec contiene anche Opus, spento di partenza: voce piena e la migliore tenuta sulle reti che perdono pacchetti, da casa e in VPN, perche' un pacchetto perso si ricostruisce invece di diventare silenzio
- Attiva Opus solo se il centralino lo accetta, e provalo con una chiamata interna e una esterna: quando lo accendi un avviso nel pannello te lo ricorda. Se il centralino lo converte verso le linee esterne non migliora niente, e conviene lasciarlo dopo G.722
- Con Opus attivo la durata dei pacchetti, nella scheda Audio, deve essere un multiplo di 5 millisecondi: il salvataggio rifiuta gli altri valori e dice perche'
- Nella scheda Diagnostica, durante una chiamata in Opus, la nuova riga Pacchetti persi e ricostruiti dice quanti pacchetti ha perso la rete e quanti sono stati salvati
- Se non attivi Opus non cambia niente: G.711, G.722 e G.729 funzionano esattamente come prima

## 1.0.26.1 — 1 dicembre 2026

- Nelle chiamate in uscita sulla linea TIM collegata al FRITZ!Box l'interlocutore sente la tua voce: prima, quando il FRITZ!Box cambiava codec al momento della risposta, sentiva un ronzio metallico per tutta la chiamata. Vale per ogni linea che cambia codec fra lo squillo e la risposta
- Durante lo squillo di una chiamata in uscita si sente di nuovo il tono di libero: la cuffia non resta piu' muta fino alla risposta quando il tono arriva in un formato diverso da quello con cui si era aperta
- In Impostazioni, scheda Audio, subito sotto la scelta del microfono c'e' il nuovo cursore Guadagno del microfono, in decibel da meno 12 a piu' 18: alza o abbassa la voce che trasmetti. Parte da zero, che lascia la voce com'e'
- Freccia su o giu' sposta di 1 decibel, Pagina su e Pagina giu' di 6, e ogni 6 decibel la voce raddoppia. Ci arrivi con Tab dalla scelta del microfono, o cercandolo per nome con Alt Z
- E' l'unico cursore che vale mentre lo sposti, anche sulla chiamata in corso: chiedi all'interlocutore se ti sente meglio e regolalo. Se chiudi le impostazioni senza salvare torna com'era
- Quando il guadagno alza, un limitatore impedisce che una voce forte o un'esclamazione gracchino. Alza pero' anche il rumore di fondo, e con il controllo automatico del livello acceso conta poco: il commento sotto il cursore lo dice
- Il commento sotto il cursore avverte anche se in Windows il microfono e' silenziato o sotto il 50 per cento: e' la causa piu' frequente di mi sentono piano, e va corretta dalle impostazioni audio di Windows. BlindPhone il livello di Windows lo legge e non lo cambia mai
- Nella scheda Diagnostica, sotto il microfono, nuove righe dicono il guadagno del microfono e il livello e il muto del microfono in Windows
- Il guadagno fa parte della sezione Audio del pacchetto di configurazione e del suo blocco: un reparto che ha trovato il valore giusto per le sue cuffie lo distribuisce insieme ai dispositivi

## 1.0.26 — 28 novembre 2026

- In Impostazioni c'e' la nuova scheda Rete, subito dopo Account SIP, con la porta SIP della postazione e l'intervallo delle porte per l'audio: servono quando la rete dell'ente filtra il traffico per porta o gli da' la precedenza. Lasciati a zero, come sono di partenza, le porte le sceglie il sistema come prima
- La scheda Rete si blocca con la sua sezione del criterio di configurazione, e un criterio che blocca gli account SIP blocca anche lei
- BlindPhone si presenta al centralino con il proprio nome e la propria versione, BlindPhone/1.0.26-beta: nei registri del centralino e nell'elenco degli interni registrati si riconoscono la postazione e la versione installata. Chi amministra la postazione puo' cambiare il nome nel file di configurazione
- I tasti premuti durante una conversazione arrivano anche alle destinazioni che non riconoscono i toni inviati come eventi: in quel caso BlindPhone li mescola alla voce, e i risponditori automatici che prima non reagivano ai tasti ora rispondono
- In Impostazioni, scheda Account SIP, sezione Avanzate, la voce Come mandare i toni dei tasti: Automatico, che e' quello di partenza e va bene quasi sempre, oppure sempre come eventi, sempre mescolati alla voce, o con messaggi SIP INFO per i centralini che li chiedono
- Nella stessa sezione ci sono le regole di composizione: il prefisso per la linea esterna, di solito lo zero, che BlindPhone aggiunge da solo a ogni numero esterno, anche a quelli della rubrica
- Per i numeri scritti con il piu' puoi lasciarli come sono, togliere il 39 a quelli italiani oppure mettere 00 al posto del piu'. Senti sempre il numero come l'hai scritto, e cosi' resta nell'elenco delle chiamate
- Nei numeri vietati scrivi un prefisso per riga, per esempio 899 per i numeri a sovrapprezzo o 00 per l'estero: le chiamate e i trasferimenti verso quei numeri non partono, la voce dice perche' e il numero resta nel campo di composizione, da correggere. Gli interni non vengono mai bloccati
- Le regole di composizione valgono per i numeri piu' lunghi di quanto indicato nella scheda Chiamate, e non toccano gli interni, i codici con asterisco o cancelletto e gli indirizzi completi
- Nella sezione Avanzate puoi indicare un server di registrazione di riserva: se il server principale non risponde per due volte di seguito, BlindPhone si registra su quello di riserva e lo dice; ogni cinque minuti controlla se il principale e' tornato, e appena risponde ci ritorna
- Mentre la postazione e' sul server di riserva la voce dice Telefono registrato sul server di riserva, e la riga dello stato lo scrive. La password e' quella dell'account: salvando con il server di riserva indicato la autorizzi anche per lui
- La durata della registrazione si cambia dalla sezione Avanzate, fra 60 e 3600 secondi: serve solo se il centralino o l'operatore telefonico impongono un valore diverso da 300
- Nella sezione Lavoro agile la nuova casella Accetta chiamate solo dal centralino ferma le chiamate fantasma, gli squilli di notte da numeri senza senso che arrivano da Internet: una chiamata che non viene dal centralino viene rifiutata prima di squillare. E' spenta di partenza ed e' consigliata da casa
- Il nuovo tasto rapido Deviazione dell'interno chiede al centralino di deviare le tue chiamate verso un collega, e la seconda pressione toglie la deviazione. I codici del centralino e il numero si scrivono nella sezione Avanzate; il tasto non ha una combinazione predefinita e si assegna dalla scheda Tasti rapidi
- Finche' la deviazione risulta attiva la voce la ricorda all'avvio e alla fine di ogni pausa, perche' sul centralino resta attiva anche a programma chiuso
- Fra i trasporti c'e' la nuova scelta UDP, e TCP per le chiamate con l'invito troppo grande: serve con ICE acceso e piu' schede di rete, quando da casa alcune chiamate in uscita non partono. Il centralino deve accettare anche TCP
- Nella scheda Diagnostica nuove righe dicono su quale server e' registrata la postazione, con che nome si presenta al centralino, come manda i toni dei tasti, da chi accetta le chiamate e quali porte usa per l'audio

## 1.0.25.3 — 26 novembre 2026

- Con la cuffia Jabra Evolve 30 II le chiamate non si chiudono piu' da sole un istante dopo la risposta: se una chiamata veniva chiusa proprio mentre la cuffia confermava la linea, da quel momento ogni chiamata, in arrivo o in uscita, cadeva un decimo di secondo dopo la risposta, fino al riavvio di BlindPhone
- Vale per tutte le cuffie che seguono la spia della linea, anche quelle senza fili: un segnale della cuffia partito un istante prima del cambio della spia non viene piu' scambiato per la pressione del pulsante di risposta e chiusura
- Nella barra della chiamata il primo clic su Riaggancia nei due secondi e mezzo dopo la risposta non chiude la chiamata: Riaggancia compare esattamente dove c'era Rispondi, e un secondo clic dato per abitudine, o il clic dato dopo aver gia' risposto con il tasto, chiudeva la chiamata appena presa
- Il clic trattenuto si annuncia con il segnale di comando rifiutato e con la frase Riaggancia non eseguito: era appena comparso al posto di Rispondi. Premi di nuovo per confermare. Il secondo clic chiude subito
- Lo stesso vale per Rifiuta quando compare al posto di Metti in attesa perche' squilla una seconda chiamata proprio mentre fai clic; i tasti rapidi e il pulsante della cuffia chiudono subito come sempre
- Grazie a Lorenzo Amadei, che ha segnalato le chiamate chiuse all'improvviso e con il pacchetto per l'assistenza ha permesso di trovare il guasto della cuffia

## 1.0.25.2 — 25 novembre 2026

- Nella rubrica la nuova colonna Secondo numero, subito dopo Numero, mostra il secondo recapito abbinato all'importazione: per un numero breve e' il numero per esteso a cui il codice rimanda. Prima il numero c'era ma non si vedeva, e si sentiva solo con Control Invio
- Control D, la scheda completa del contatto, dice anche il secondo numero
- Nella colonna Relativo lo screen reader legge l'interno di riferimento della voce: prima leggeva per errore il numero del contatto
- Nell'importazione della rubrica l'anteprima mostra anche il secondo numero di ogni voce, e si aggiorna da sola quando cambi un abbinamento delle colonne: prima restava quella dell'analisi anche dopo una correzione
- Con la rubrica collegata a Microsoft SQL Server, dopo il collegamento la casella Banca dati propone le banche dati del server che la tua utenza puo' aprire: prima andava scritta a memoria, e si vedevano soltanto le tabelle di quella scritta
- Puoi lasciare vuota la casella Banca dati e premere Collegati e leggi le tabelle: con una sola banca dati la sceglie da se', con piu' d'una le elenca a voce; scegliendone una dall'elenco se ne leggono subito le tabelle
- Se cambi banca dati senza ricollegarti, Importa la rubrica ti chiede di collegarti di nuovo e il salvataggio non conserva la tabella della banca dati precedente, che nella nuova non c'e'
- L'abbinamento automatico delle colonne riconosce i titoli con un prefisso o con le parole attaccate, come _NumeroInterno o _Destinazione_uso: il nome non viene piu' preso dalla colonna del cognome
- Vengono riconosciuti anche alternativo ed esterno come secondo numero, destinazione d'uso come descrizione e struttura come reparto, e una stessa colonna non viene piu' abbinata a due campi
- La guida in linea elenca le colonne vere della rubrica e spiega come abbinare il numero per esteso dei numeri brevi e come scegliere la banca dati

## 1.0.25.1 — 25 novembre 2026

- All'avvio, e soprattutto dopo un aggiornamento, le notizie che BlindPhone da' da solo si dicono una alla volta e ognuna per intero: prima arrivavano nello stesso secondo, ognuna interrompeva quella di prima e non si capiva che cosa stesse succedendo
- Vale per la registrazione del telefono, la cuffia, gli aggiornamenti, la configurazione distribuita dall'amministratore, gli errori della sessione precedente, le credenziali da reinserire, l'accensione delle statistiche d'uso e le combinazioni globali gia' usate da altri programmi; il segnale acustico di ogni notizia si sente insieme alla sua frase
- Se all'avvio la registrazione passa in un attimo da in corso a riuscita senti soltanto Telefono registrato, con il suo segnale: prima si sentivano anche Registrazione in corso e il segnale della registrazione persa
- La finestra dell'aggiornamento proposta all'avvio si apre quando la voce ha finito queste notizie, perche' aprendosi fa tacere lo screen reader a meta' frase
- La chiamata in arrivo e le risposte ai tasti che premi si sentono subito come prima, anche se interrompono una di queste notizie
- Nell'importazione della rubrica da file CSV una colonna intitolata Numero breve, che vale Si' oppure No, indica i numeri brevi del centralino: BlindPhone la riconosce da sola e lo dice quando analizza il file
- Quelle voci si annunciano come numero breve e l'esito dell'importazione le conta a parte dai contatti; con la casella Sostituisci i contatti importati in precedenza dallo stesso file, un numero breve tolto dal file sparisce anche dalla postazione
- Anche dai file CSV una voce la cui descrizione comincia con fax o contiene emergenza si annuncia come fax o come numero di emergenza, come gia' succedeva con le tabelle e i backup

## 1.0.25 — 24 novembre 2026

- All'avvio, quando c'e' una versione nuova, si apre da sola la finestra dell'aggiornamento con tre pulsanti: Scarica e installa ora, Scarica e installa successivamente e Annulla; prima c'erano soltanto un annuncio e il pulsante nella barra dei comandi
- La finestra si apre quando la postazione e' libera: se una chiamata squilla, e' in corso o in attesa, oppure e' aperta un'altra finestra, compare qualche secondo dopo; nel frattempo il pulsante Aggiornamento disponibile e' gia' nella barra dei comandi
- Scarica e installa ora, Alt O, scarica il pacchetto, lo verifica e avvia l'installazione, che chiude BlindPhone
- Scarica e installa successivamente, Alt S oppure Invio, scarica il pacchetto in sottofondo mentre continui a lavorare e dice a voce quando ha finito; al prossimo avvio la finestra chiede soltanto se installarlo
- Alla domanda del riavvio Si', installa adesso, Alt S, avvia l'installazione; No, piu' tardi, Invio o Esc, lascia il pacchetto scaricato e te lo richiede all'avvio dopo
- Annulla, Esc, non scarica niente, e l'aggiornamento ti viene riproposto al prossimo avvio
- Se fra lo scaricamento e il riavvio esce una versione ancora piu' nuova si propone quella; senza rete il pacchetto gia' scaricato si propone lo stesso
- In Impostazioni, scheda Diagnostica, la casella Proponi gli aggiornamenti automatici all'avvio, Alt O, prende il posto di Controlla la presenza di aggiornamenti all'avvio: e' attiva di partenza, chi l'aveva tolta la ritrova tolta, e senza spunta all'avvio non si cerca niente
- I pacchetti scaricati restano in una cartella di BlindPhone e non piu' fra i file temporanei di Windows, che potevano cancellarli prima del riavvio; Libera spazio su disco non tocca l'aggiornamento in attesa, e all'avvio si tolgono da soli i pacchetti delle versioni gia' installate
- Durante la conversazione il pulsante Trasferisci resta spento finche' il campo di composizione e' vuoto, e si accende appena scrivi il numero o il nome di chi deve ricevere la chiamata; il tasto di trasferimento a campo vuoto chiede ancora la destinazione
- Con la destinazione scritta, accanto a Trasferisci compare Trasferisci subito, che passa la chiamata senza annunciarla come Invio da tastiera: e' il trasferimento cieco per chi usa il mouse
- Se il collega non prende una chiamata che gli hai trasferito e il centralino te la restituisce, la voce dice Torna dal trasferimento non risposto seguito da chi sta chiamando: prima si sentiva in inglese, Rebound Transfer Call, con il nome per ultimo
- La stessa chiamata restituita a schermo si legge Torna dal trasferimento non risposto al posto di Chiamata da, e in braille RIT seguito dal nome; dopo la risposta il nome compare senza prefisso
- In Impostazioni, scheda Account SIP, sezione Lavoro agile, la nuova casella Usa ICE per verificare la strada dell'audio con il centralino: con il centralino raggiunto in VPN la postazione e il centralino provano le strade possibili e la voce passa da quella che risponde, invece di affidarsi a un indirizzo indovinato
- La casella e' spenta di partenza e vale per il singolo account; non ha un tasto di accesso: si raggiunge con Tab, oppure con Alt Z scrivendo ICE. Se il centralino non usa ICE la chiamata procede come prima
- Nella scheda Diagnostica le righe ICE e Candidati ICE annunciati dicono se ICE e' acceso e quali indirizzi la postazione propone al centralino
- In Impostazioni, scheda Tasti rapidi, le combinazioni globali si cambiano davvero: finche' la finestra di cattura e' aperta le scorciatoie globali di BlindPhone sono sospese, cosi' puoi premere anche Control Maiusc F2 e spostarla su un altro comando invece di rispondere alla chiamata
- Quando assegni una combinazione globale BlindPhone la prova subito presso Windows: se la tiene un altro programma la rifiuta e lo dice, prima del salvataggio. Se premi una combinazione che non arriva alla finestra di cattura, la finestra dice che la tiene Windows, lo screen reader o un altro programma
- Una combinazione globale sugli stessi tasti della combinazione locale di un altro comando viene segnalata come conflitto, perche' Windows la consegnerebbe anche con BlindPhone in primo piano: se confermi, la combinazione viene tolta all'altro comando
- Nella tabella dei tasti Backspace, oppure il nuovo pulsante Torna al predefinito, Alt N, riporta al valore di BlindPhone solo la combinazione su cui ti trovi; Ripristina tutti i predefiniti, Alt D, riporta l'intero profilo e dice quali combinazioni globali predefinite sono tenute da altri programmi
- All'avvio la voce dice quali combinazioni globali sono gia' usate da altri programmi e non funzioneranno fuori da BlindPhone: prima finivano soltanto nel registro
- La combinazione globale della postazione fuori servizio, Control Alt Maiusc Pausa, viene registrata presso Windows con il tasto che la tastiera manda davvero quando Control e' premuto, e Control Alt Pausa assegnata dal pannello dei tasti non viene piu' salvata con un nome che BlindPhone non riconosceva
- Alt C copia negli appunti il numero di chi e' in linea, senza spazi, e te lo rilegge cifra per cifra: poi lo incolli dove serve con Control V
- Senza nessuno in linea Alt C copia il numero di chi sta chiamando, poi di chi stai chiamando, poi della chiamata in attesa piu' recente, e dopo che hai riagganciato quello dell'ultima chiamata ricevuta, anche persa; la voce dice sempre di chi e' il numero
- Un numero nascosto non si copia, e gli appunti restano com'erano. Per copiare il numero stando in un altro programma assegna al comando Copia il numero del chiamante una combinazione globale, dalla scheda Tasti rapidi

## 1.0.24 — 24 novembre 2026

- Se il telefono squilla mentre stai chiamando qualcuno, F3 chiude prima la chiamata che hai fatto partire tu e un secondo F3 rifiuta quella che squilla: prima il primo F3 rifiutava chi squillava e lasciava in piedi la chiamata che volevi annullare
- Se rispondi con F2 a chi squilla mentre la tua chiamata squilla ancora dall'altra parte, quando la persona chiamata risponde passi a lei e chi era in linea con te va in attesa; la voce lo dice, per esempio Mario Rossi ha risposto, sei in linea. Chiamante in attesa, e F5 ti riporta dal chiamante
- Prima, in quel caso, le due linee restavano aperte insieme e ti sentivano entrambe, e dopo averne chiusa una F3 rispondeva che non c'era nessuna chiamata attiva mentre l'altra era ancora in linea
- La scelta Quanto dettaglio negli annunci, in Impostazioni, scheda Accessibilita', adesso ha effetto: prima si salvava ma gli annunci restavano quelli del livello Standard
- Con Principiante gli annunci della chiamata dicono in coda i tasti da premere: quando squilla, per esempio F2 risponde, F3 rifiuta, appena in linea e con la chiamata in pausa
- Con Esperto pausa, ripresa, risposta, rifiuto, annullamento e la risposta di chi hai chiamato si sentono solo con il segnale acustico; con i segnali acustici spenti restano a voce, e Ripeti l'ultimo annuncio li dice comunque a voce
- Se stacchi la cuffia mentre BlindPhone e' aperto la voce lo dice, con il nome della cuffia e il dispositivo su cui e' passato l'audio: prima l'audio finiva sugli altoparlanti senza nessun avviso
- In Impostazioni, scheda Chiamate, Come funziona il tasto di trasferimento non propone piu' Con scelta esplicita, che non funzionava: scorrendo l'elenco con le frecce partiva un trasferimento cieco; chi l'aveva scelta torna alla progressiva con doppia pressione

## 1.0.23 — 23 novembre 2026

- A trasferimento concluso l'annuncio dice l'interno o il numero cifra per cifra anche quando la rubrica non ha un nome: prima, per gli interni che la rubrica del centralino riporta con dei trattini al posto del nome, l'annuncio si fermava a trasferito a
- Anche gli altri annunci del trasferimento leggono il numero cifra per cifra invece che come un numero intero: Chiamata a, in corso, ha risposto, occupato, non risponde, l'alternanza e l'inclusione
- Nella rubrica e nei suggerimenti del campo di composizione le voci con solo trattini o punti al posto di nome e cognome mostrano la descrizione o il numero, invece di una riga che lo screen reader legge vuota
- All'avvio BlindPhone dice quale cuffia con i tasti telefonici ha trovato e se il suo pulsante risponde e chiude le chiamate; se la cuffia scelta nelle impostazioni non e' collegata lo dice, e ricorda di rispondere dalla tastiera
- Il registro diagnostico scrive il testo di ogni annuncio pronunciato, e di ogni annuncio scartato o sostituito da uno piu' recente, con il motivo
- Nel pacchetto per l'assistenza i numeri detti a parole negli annunci vengono resi anonimi come quelli scritti in cifre
- Dopo un trasferimento riuscito il registro non riporta piu' un avviso di chiamata sconosciuta, e la conferma che il centralino ripete per mezzo minuto si segnala una volta sola

## 1.0.22.1 — 20 novembre 2026

Pacchetti x64 e arm64 anche nella [GitHub Release 1.0.22.1](https://github.com/stefo92/BlindPhone/releases/tag/1.0.22.1).

- Un indirizzo degli aggiornamenti vuoto vale come la cartella dei download del portale: prima spegneva gli aggiornamenti senza dirlo, e Cerca aggiornamenti rispondeva che non c'era nessun server
- Nella scheda Diagnostica il campo dell'indirizzo degli aggiornamenti mostra la cartella che si usa davvero; per non cercare aggiornamenti si toglie la spunta a Controlla la presenza di aggiornamenti all'avvio
- Il menu dell'icona nell'area di notifica ha due voci nuove, Ricerca aggiornamenti e Impostazioni; si apre come prima con Windows B e poi il tasto applicazione o Maiusc F10
- Ricerca aggiornamenti cerca subito e dice sempre com'e' andata; se trova una versione nuova apre la finestra delle novita', raggiungibile con Alt Tab anche con la finestra principale riposta
- Impostazioni apre il pannello senza riaprire la finestra principale; se una finestra di BlindPhone e' gia' aperta, la voce la riporta in primo piano invece di aprirne un'altra
- La finestra delle novita' di un aggiornamento si apre con il cursore sulle novita', che lo screen reader legge subito; le frecce le leggono riga per riga, Invio o Esc chiudono con Piu' tardi, Alt S scarica e installa
- Nella stessa finestra lo screen reader legge la versione installata, quella disponibile e la provenienza del pacchetto, invece di un'etichetta generica
- Nelle tabelle lo screen reader legge solo il testo a schermo: le celle vuote si leggono vuoto, le caselle di spunta selezionato o non selezionato, e non compare piu' la parola Elemento seguita dal nome interno del programma
- Le righe dell'elenco degli account SIP si leggono con nome, interno, centralino, trasporto e stato, invece del nome interno BlindPhone.App

## 1.0.22 — 20 novembre 2026

- Nelle impostazioni, scheda Audio, sotto ogni dispositivo d'uscita c'e' il suo volume: Volume della conversazione, Volume di suoneria e segnali di coda, Volume della voce degli annunci
- I volumi sono cursori da 10 a 100 per cento e si regolano da tastiera: freccia su o destra alza di 5, freccia giu' o sinistra abbassa di 5, Pagina su e Pagina giu' spostano di 20, Inizio e Fine portano al minimo e al massimo; lo screen reader legge il valore
- Ai cursori si arriva con Tab dal dispositivo a cui si riferiscono, oppure cercandoli per nome con Alt Z; non scendono sotto il 10 per cento, perche' una suoneria muta fa perdere le chiamate
- Il volume della conversazione vale da quando si salva, anche sulla chiamata in corso; prima il volume salvato non veniva applicato alla voce dell'interlocutore
- Il volume della suoneria vale anche per la suoneria sintetizzata e per i segnali di coda, e non piu' solo per la suoneria caricata da file; con il valore predefinito, l'80 per cento, la suoneria sintetizzata suona un po' piu' piano di prima
- Il volume della voce degli annunci regola la voce di BlindPhone, non quella dello screen reader, che si regola dallo screen reader
- La voce di BlindPhone esce dal dispositivo scelto in Voce degli annunci: prima usciva sempre dal dispositivo predefinito di Windows, anche quando ne era scelto un altro, e poteva finire nello stesso orecchio dell'interlocutore
- Senza un dispositivo scelto per gli annunci la voce resta sul predefinito di Windows, come prima; se il dispositivo scelto non suona, per esempio perche' e' stato staccato, la frase si ripete dal predefinito invece di perdersi
- Il pulsante Riproduci un suono di prova sui dispositivi scelti fa sentire conversazione, suoneria e ora anche la voce degli annunci, ciascuna sul suo dispositivo e al livello del suo cursore, anche prima di salvare
- Al primo avvio BlindPhone chiede, una volta sola, se inviare le statistiche d'uso anonime all'autore: la finestra dice che cosa viene inviato e verso quale server; Alt S risponde si', Alt N o Esc rispondono no, e nessuna risposta e' scelta in anticipo *(riga che le note successive non riportano più)*
- Le statistiche restano spente finche' l'operatore non risponde si', e si cambiano in ogni momento dalla scheda Diagnostica delle impostazioni, Alt T; la domanda non compare se l'ente ha bloccato quella scheda *(riga che le note successive non riportano più)*
- Sulle postazioni gia' installate che non avevano un server delle statistiche il server diventa quello dell'autore e la casella riparte spenta, cosi' arriva la domanda; un server o una chiave scritti dall'ente restano come sono *(riga che le note successive non riportano più)*
- Rubrica e registro delle chiamate usano un motore di cifratura aggiornato, SQLite 3.54.1 con SQLite3 Multiple Ciphers 2.7.1, che corregge le vulnerabilita' di SQLite scoperte dal 2022; gli archivi gia' presenti si aprono come prima, nello stesso formato, senza conversioni

## 1.0.21.1 — 19 novembre 2026

- BlindPhone cerca gli aggiornamenti nella cartella dei download del portale, https://blindphone.curti.cloud/download/, la stessa da cui si scarica il programma: non serve piu' un server FTPS dell'ente
- Ogni postazione riceve il pacchetto del proprio processore, x64 o arm64, anche quando i due stanno nella stessa cartella; prima a una postazione x64 poteva essere proposto il pacchetto arm64, che Windows rifiuta
- Le postazioni che non avevano un server degli aggiornamenti passano al portale da sole, una volta sola; chi ha scritto il server del proprio ente lo tiene
- L'indirizzo del server degli aggiornamenti puo' cominciare con https; http in chiaro viene rifiutato come ftp, perche' password e pacchetto viaggerebbero leggibili
- Se lo scaricamento di un aggiornamento non riesce, BlindPhone dice il motivo in italiano: per esempio che il server non risponde o che il pacchetto non e' pubblicato

## 1.0.21 — 19 novembre 2026

- I pulsanti hanno un aspetto nuovo, lo stesso delle illustrazioni del sito: fondo bianco, bordo grigio e angoli arrotondati; nel tema scuro il fondo e' grigio scuro
- Nelle finestre di dialogo il pulsante che risponde a Invio e' blu pieno, per esempio Salva nelle impostazioni; Riaggancia e' rosso pieno, per trovarlo a colpo d'occhio fra i pulsanti della chiamata
- Sotto il mouse un pulsante si schiarisce appena e il bordo diventa blu, invece di diventare tutto blu
- Con i tasti scritti sui pulsanti, nella barra della chiamata il tasto sta sotto il nome, in piccolo; nella barra della postazione sta accanto al nome, senza riquadro
- Il pulsante Messaggi mostra in un pallino blu quanti messaggi ci sono da leggere; lo screen reader dice sempre Messaggi e il numero
- La conversazione con un collega ha i messaggi a fumetti: i tuoi a destra in blu, quelli del collega a sinistra in grigio, e sotto ciascuno chi l'ha scritto, l'ora e, se c'e', lo stato della consegna
- Nello storico della conversazione il messaggio scelto ha un contorno blu attorno al fumetto; con le frecce ci si muove e si legge come prima
- La casella per scrivere sta in fondo, con Invia, Chiama e Chiudi accanto; a finestra stretta i pulsanti scendono sotto la casella
- Quando la casella e' vuota ci si legge Scrivi un messaggio; Alt S ci porta come prima, e l'ordine del tasto TAB non cambia
- Nell'elenco delle conversazioni i messaggi da leggere stanno in un pallino blu accanto al nome del collega
- Nelle impostazioni le schede stanno su una colonna grigia: la scheda scelta e' bianca, con una barretta blu a sinistra, e i titoli dei gruppi sono in maiuscolo
- Le proposte della ricerca nelle impostazioni stanno in un riquadro, con il nome dell'impostazione a sinistra e la scheda a destra; la proposta scelta ha un fondo azzurro e la barretta blu
- Nel tema Sistema e con il contrasto elevato pulsanti, fumetti e schede usano i colori scelti in Windows

## 1.0.20.2 — 19 novembre 2026

- Il motore .NET incluso nel pacchetto passa alla 10.0.15, con le correzioni di sicurezza di ottobre e novembre 2026: fra queste il decompressore Brotli, i socket su cui viaggia il collegamento al centralino e quattro difetti del motore
- La rubrica letta da SQL Server usa il client 7.1.2, una versione di sicurezza: controlla il certificato del server indicato nel collegamento e scarta le risposte malformate
- Se l'indirizzo del server degli aggiornamenti comincia con sftp, BlindPhone dice che SFTP non e' supportato e che serve ftps, invece di parlare di canale non cifrato
- Un indirizzo del server degli aggiornamenti che non puo' funzionare si annuncia gia' quando si salvano le impostazioni, senza impedire di salvare il resto

## 1.0.20.1 — 5 novembre 2026

- Nella scheda Diagnostica delle impostazioni, in cima, ci sono la versione installata, con il processore per cui e' fatto il pacchetto, e l'autore con il suo indirizzo di posta: si raggiungono con Tab e si leggono con le frecce
- Il pulsante Cerca aggiornamenti, nella stessa scheda, chiede subito al server se c'e' una versione piu' recente e dice sempre com'e' andata, anche quando non ce n'e'; se la trova apre la finestra con le novita'
- Cerca aggiornamenti usa l'indirizzo, l'utente e la password scritti nella parte Aggiornamenti anche prima di salvarli: e' il modo di provare se il server risponde
- Gli aggiornamenti sono firmati: BlindPhone installa solo un pacchetto accompagnato dalla firma dell'autore, il file con estensione sig, e rifiuta tutti gli altri
- Questa versione va installata a mano una volta, perche' le precedenti non sanno verificare la firma; dalla prossima l'aggiornamento parte dalla finestra delle novita'
- La finestra dell'aggiornamento dice la versione per intero, anche il quarto numero: installata 1.0.20, disponibile 1.0.20.1
- L'indirizzo del server degli aggiornamenti deve cominciare con ftps: su ftp semplice il controllo viene rifiutato, e ora lo dice anche il testo di aiuto del campo

## 1.0.20 — 4 novembre 2026

- Si scrivono messaggi ai colleghi senza farli squillare: il pulsante Messaggi della postazione, o Alt M, apre la conversazione con il collega evidenziato o con l'interno scritto nel campo di composizione
- Senza nessuno davanti Alt M apre l'elenco delle conversazioni, con quelle da leggere in cima, e un campo per scrivere a un interno o a un nome della rubrica
- Ogni conversazione ha la sua finestra, con il nome del collega nel titolo per ritrovarla con ALT+TAB: Invio manda, Maiusc Invio va a capo, il pulsante Chiama telefona al collega
- Negli elenchi di interni - colleghi in turno, contatti proposti, rubrica, conversazioni - il tasto Applicazioni apre il menu con Chiama e Invia messaggio; in rubrica c'e' anche il pulsante Invia messaggio, Alt M
- Dopo ogni invio la voce dice messaggio consegnato, oppure perche' non lo e': l'interno non esiste, il collega non e' raggiungibile, il centralino non inoltra i messaggi
- Se il centralino non risponde affatto la voce dice consegna non confermata, con la causa piu' probabile: un centralino che non inoltra i messaggi fra gli interni
- Un messaggio in arrivo non sposta il cursore: la voce dice chi ha scritto e che cosa, con un segnale nuovo di due note acute; durante una telefonata resta il solo segnale
- Il pulsante Messaggi conta quelli da leggere e Control F5 li nomina; le conversazioni durano finche' BlindPhone resta aperto e non vengono scritte sul disco
- I messaggi passano dal centralino con il metodo SIP MESSAGE: se tornano indietro o restano senza conferma con due colleghi diversi, la voce suggerisce di chiedere a chi amministra il centralino di abilitarli fra gli interni
- Le impostazioni salvate valgono subito, senza riavviare BlindPhone: voce, dispositivi audio, segnali, suoneria, annunci, trasferimento, rubrica e collegamento al centralino
- Un cambio dell'account SIP si applica subito se non c'e' nessuna chiamata in corso; altrimenti la voce lo dice e lo applica quando la chiamata si chiude
- Le spunte Segnali acustici e Braille della scheda Accessibilita' fanno quello che dicono: spente, tacciono i segnali che accompagnano un annuncio e BlindPhone non scrive piu' sul display braille
- Con i segnali spenti restano la suoneria, i toni di libero, occupato e numero inesistente, la registrazione perduta, il promemoria dell'attesa e il comando rifiutato: sono l'unica notizia di quello che succede
- Le colonne abbinate all'importazione della rubrica decidono anche i campi mostrati accanto ai contatti proposti: l'elenco a parte nella scheda Rubrica non c'e' piu'
- L'importazione della rubrica ha meno passi: l'analisi del file parte da sola dopo Sfoglia, e le caselle compaiono solo quando servono

## 1.0.19 — 3 novembre 2026

- Durante il trasferimento la linea non cade piu' con i pulsanti della cuffia USB attivi: all'avvio del trasferimento la spia della linea si spegneva per un istante, e la conferma della cuffia arrivata in ritardo veniva presa per la pressione che chiude
- Dopo un trasferimento le chiamate entranti continuano ad arrivare e quelle uscenti a partire: con il collegamento cifrato TLS il segnale di mantenimento poteva far perdere la chiusura di una chiamata, e il centralino considerava l'interno ancora occupato
- Il segnale di mantenimento verso il centralino parte solo dopo un tratto senza messaggi: ogni messaggio tiene gia' aperto il passaggio nel router, e il router non resta comunque mai piu' dell'intervallo impostato senza un pacchetto
- L'elenco dei colleghi resta aggiornato dopo l'avvio: scrivere nel campo di composizione o cercare nella rubrica toglieva la sorveglianza dei colleghi, che restavano nello stato letto all'avvio
- L'elenco dei colleghi cambia appena un collega cambia stato, e l'ora "verificato alle" avanza a ogni verifica anche quando nessuno si e' mosso
- Quando l'elenco dei colleghi si aggiorna cambiano solo le righe toccate: il cursore resta sulla riga che si stava leggendo
- BlindPhone puo' mandare statistiche d'uso anonime a un server PostHog, dell'ente oppure PostHog Cloud nell'Unione europea: si accendono e si spengono dalla scheda Diagnostica con la casella Invia statistiche d'uso anonime, Alt T
- Senza un server configurato dall'ente non parte nessuna connessione e non si scrive nessun file: e' la situazione di ogni postazione che aggiorna
- Le statistiche non contano le chiamate e non registrano orari, solo il giorno: dicono quali funzioni sono accese e quali comandi si usano, e la guida elenca una per una le informazioni inviate
- La guida ha un argomento nuovo, Licenza e autore: la licenza GPL-3.0, l'assenza di garanzie e come scrivere all'autore, Stefano Curti
- Nell'elenco delle app installate di Windows compaiono l'editore, il contatto e il collegamento al progetto

## 1.0.18 — 31 ottobre 2026

- La finestra principale non salta piu' a ogni chiamata: gli avvisi che comparivano in cima diventano una fascia fissa in testa alla scheda della chiamata, sempre alta uguale
- La fascia dice lo stato a parole, con un pittogramma e un cronometro: LIBERO, SQUILLA, IN LINEA, IN ATTESA e FUORI SERVIZIO, ciascuno con il suo colore; lampeggiano solo squilla e fuori servizio
- Il nome di chi e' in linea sta nella casella "Chiamata in conversazione": per lo screen reader ha lo stesso nome di prima, si seleziona e si copia, e prende il posto del riquadro verde e della riga "Collegato a"
- I comandi sono divisi in due barre: quelli della postazione in alto - rubrica, elenco chiamate, impostazioni, account, aggiornamento - e quelli della chiamata nella sua scheda
- Ogni barra e' una tappa sola del tasto TAB, con le frecce per muoversi dentro: rispetto a prima c'e' una tappa in piu', sempre la stessa, quella della postazione
- A riposo la barra della chiamata ha il pulsante Componi, che porta al campo di composizione come F8: cosi' il numero di TAB per arrivare al campo non cambia da una chiamata all'altra
- Con la finestra larga la chiamata sta a sinistra, coda e colleghi a destra; con la finestra stretta o lo schermo ingrandito la colonna di destra scende sotto la chiamata
- L'ordine del tasto TAB e quello di lettura dello screen reader restano gli stessi nelle due disposizioni
- La finestra si apre piu' grande, 1280 per 800, e si puo' stringere fino a 600 pixel: e' la larghezza di uno schermo da 1920 ingrandito al 300 per cento
- Coda e colleghi non hanno piu' colonne a larghezza fissa: le voci vanno a capo e non compare lo scorrimento orizzontale, e lo screen reader le legge come prima
- Le impostazioni hanno le schede in un elenco a sinistra, in cinque gruppi: Collegamento, Dispositivi, Lavoro, Voce e tastiera, Assistenza; Control TAB le percorre in quest'ordine
- L'account SIP e' diviso in gruppi - Identita', Centralino, Lavoro agile, Segreteria - e le voci che si toccano di rado stanno nella sezione Avanzate, chiusa all'apertura
- I tasti Alt dei campi avanzati aprono la sezione da soli e portano al campo: Alt R, Alt X, Alt U, Alt G
- Nuovo campo "Cerca un'impostazione", Alt Z o Control F: si scrive una parola, si sente quante impostazioni corrispondono, e Invio apre la scheda giusta e porta al campo
- Nuova scelta in Impostazioni, scheda Accessibilita': "Mostra i tasti rapidi sui pulsanti", Alt R. Scrive accanto a ogni comando il tasto che lo esegue, per esempio F3 accanto a Riaggancia
- Serve a chi guarda lo schermo, come un collega che affianca l'operatore: e' spenta di partenza, e lo screen reader la scorciatoia la dice comunque
- Nel tema scuro la selezione negli elenchi e' un blu piu' scuro, che porta il testo bianco sopra il 7 a 1
- La rubrica si alimenta anche dalla directory LDAP o Active Directory dell'ente e dai contatti di Outlook classico
- Un clic su un numero in un gestionale o in una pagina - link tel, sip e callto - porta il numero nel campo di composizione di BlindPhone, senza comporlo
- La voce avvisa dei messaggi nuovi in segreteria, e Control Alt V li fa ascoltare; il numero della segreteria si imposta in Impostazioni, scheda Account SIP
- Si risponde, si chiude e si silenzia il microfono dai pulsanti della cuffia USB, e le spie della cuffia seguono la chiamata: si regola in Impostazioni, scheda Cuffia
- Da casa, dietro il router, la voce dell'interlocutore arriva e le chiamate entranti non si perdono: server STUN e segnale di mantenimento in Impostazioni, scheda Account SIP, gruppo Lavoro agile
- Nelle impostazioni dell'account SIP Alt X porta al proxy in uscita: prima Alt P portava sia li' sia alla password
- Senza collegamento all'API del centralino la riga di stato non scrive piu' "Agente: disconnesso": lo stato di agente non si conosce, e la parola faceva pensare al telefono scollegato. Control F5 e Control Alt S dicono che il collegamento non e' attivo

## 1.0.17 — 29 ottobre 2026

La nota della 1.0.17 non ha né data né righe: la data è quella del commit che porta la versione, il testo quello della nota 1.0.28.

- Gli aggiornamenti sono firmati: BlindPhone installa un pacchetto solo se la firma corrisponde alla chiave di chi pubblica, e nessuna impostazione lo disattiva
- Un pacchetto senza impronta dichiarata non viene piu' installato, e i server di aggiornamento in ftp o http in chiaro vengono rifiutati
- La cartella con la configurazione distribuita dall'amministratore deve essere protetta: se un utente qualsiasi puo' scriverci, BlindPhone la ignora e dice come sistemarla
- Le password restano legate al server per cui sono state inserite: cambiando l'indirizzo nel file di configurazione non partono piu' verso il nuovo server
- Un aggiornamento dalla 1.0.16 non chiede di reinserire niente; se una password va reinserita, all'avvio si sente quale e perche'
- Il progetto dichiara la propria licenza: GPL-3.0-only

## 1.0.16 — 22 ottobre 2026

Della 1.0.16 non c'è una nota: la data è quella del tag `1.0.16`, il testo quello della nota 1.0.28. Pacchetti x64 e arm64 nella [GitHub Release 1.0.16](https://github.com/stefo92/BlindPhone/releases/tag/1.0.16), segnata come pre-release. Per la 1.0.14 e la 1.0.15 non ci sono note né commit di versione: dopo la 1.0.13 viene la 1.0.16.

- L'operatore sa quali colleghi sono in turno: gli interni si dichiarano in Impostazioni, scheda Colleghi, e Control Alt C dice quanti ci sono e chi manca
- Ingresso in riunione Zoom dal posto operatore, attraverso il Cloud Room Connector
- Riduzione del rumore ambientale sul microfono, in Impostazioni, scheda Audio
- Il server SIP si trova anche dai record SRV del dominio, e il proxy in uscita si puo' indicare a mano
- In rubrica si cerca anche per interno, senza badare agli spazi e ai trattini con cui i numeri sono stati importati
- Il numero di chi chiama non compare piu' due volte quando il centralino lo scrive anche al posto del nome
- A trasferimento concluso l'interno fuori rubrica viene letto cifra per cifra
- La barra del titolo segue il tema scuro
- Il pulsante Rubrica entra nella barra dei comandi
- Il pacchetto di installazione esiste anche per i computer arm64

## 1.0.13 — 18 agosto 2026

- Guida, rubrica ed elenco delle ultime chiamate non bloccano piu' il resto del programma: restano aperte accanto alla postazione mentre si lavora
- Da prima erano finestre modali, e i comandi dell'elenco chiamate - richiama, usa per il trasferimento - non erano nemmeno raggiungibili, perche' il trasferimento non si puo' avviare con la finestra principale bloccata
- Impostazioni, guida, rubrica e ultime chiamate ricompaiono in ALT+TAB e nella barra delle applicazioni: prima ne erano escluse, e chi le lasciava non aveva piu' modo di tornarci se non chiudendo e riaprendo
- Ci si finiva senza fare niente di sbagliato: bastava una chiamata entrante, che porta avanti la finestra principale da sola
- Il tasto della rubrica premuto due volte non apre piu' due rubriche: riporta avanti quella che c'e' gia', e ci porta la ricerca appena digitata nel campo di composizione
- Il tasto di aiuto premuto dalla rubrica o dall'elenco chiamate porta la guida gia' aperta sull'argomento di quel punto, invece di limitarsi a mostrarla com'era
- Le impostazioni restano una finestra modale, ed e' voluto: cambiare la configurazione mentre il programma la sta usando aprirebbe casi che oggi non esistono
- In modalita' standard Invio non compone piu' un numero mentre c'e' qualcuno in linea: il tasto non fa niente
- Prima partiva una seconda chiamata in parallelo e il chiamante restava in linea, perche' comporre non mette in attesa nessuno; l'unico riscontro era "Chiamata a 4021", che a chi si aspettava un trasferimento suona come una conferma
- Vale anche per Invio sull'elenco della rubrica e su quello delle ultime chiamate, dove il tasto per passare il chiamante c'e' gia' ed e' F9
- Con la chiamata in attesa si compone come sempre: e' cosi' che ci si procura la seconda chiamata di una conferenza a tre

## 1.0.12 — 17 agosto 2026

- Gli annunci tornano a essere pronunciati anche quando resta un numero scritto nel campo di composizione: prima quel numero zittiva la postazione finche' qualcuno non svuotava la casella
- Il caso piu' grave era rispondere e non sentirsi dire con chi si e' in linea, perche' l'annuncio veniva soppresso senza lasciare traccia udibile
- Adesso il silenzio dura tre secondi dall'ultimo tasto premuto e si spegne da solo: chi digita lentamente continua a non essere disturbato in mezzo a un numero
- Il trasferimento non viene piu' impedito verso interni che funzionano: il centralino di questo ente rifiuta ogni richiesta sullo stato degli interni, e ogni rifiuto veniva preso per "telefono spento"
- In una sola mattina erano ottantuno interni dichiarati fuori servizio pur rispondendo al primo squillo, e verso quelli il trasferimento si fermava con un avviso
- Lo stato di un interno adesso si considera noto solo quando il centralino lo comunica davvero; quando non lo comunica mai, la funzione si dichiara non disponibile invece di continuare a chiedere per tutto il turno
- L'avviso che sconsiglia una destinazione si conferma con lo stesso tasto con cui si trasferisce: prima Invio ripeteva l'avviso all'infinito e il trasferimento partiva solo con F9
- Nel registro di una postazione si vedono sei pressioni di Invio in un secondo e mezzo senza alcun effetto, seguite dal trasferimento riuscito al primo F9
- L'avviso adesso nomina il tasto della modalita' in uso: con il tastierino semplificato dice Invio, che e' il tasto che quella modalita' insegna
- Se dopo l'avviso si corregge una cifra, il controllo viene rifatto sul numero nuovo: la conferma vale per la destinazione su cui era stata chiesta, non per un'altra
- Un interno non disponibile viene detto "fuori servizio" e non piu' "non registrato", che e' la frase con cui la postazione annuncia di aver perso lei il collegamento al centralino
- A trasferimento riuscito non viene piu' detto che la destinazione ha chiuso la chiamata: succedeva quasi sempre trasferendo a un risponditore automatico, subito dopo l'annuncio di riuscita
- La chiamata compare nell'elenco come "trasferita" invece che come chiusa dall'altra parte
- Gli annunci possono passare a NVDA per via diretta: BlindPhone include la libreria di NV Access che lo consente
- Serve a una cosa che le notifiche di sistema non permettono: interrompere. Una chiamata in arrivo mentre lo screen reader sta leggendo altro viene annunciata subito, invece di mettersi in coda
- Funziona anche avviando la postazione prima di NVDA: prima, in quel caso, il collegamento diretto restava spento fino al riavvio successivo
- L'elenco delle chiamate non si ferma piu' a cinquanta: continua a registrare, e si svuota secondo le impostazioni o quando lo decide l'operatore
- Il messaggio che ripristina i codec audio elenca l'ordine reale che verra' applicato, invece di un ordine che non corrispondeva

## 1.0.11 — 15 agosto 2026

- La libreria audio passa alla versione 3: e' il motore che porta la voce dalla rete alla cuffia e viceversa
- Non cambia niente in quello che si sente o si fa: e' manutenzione, perche' la serie precedente non ricevera' piu' correzioni
- La catena di riproduzione ha adesso dodici prove automatiche che prima non aveva: buffer di rete, riempimento del silenzio e generazione dei segnali acustici
- Servono a far scoprire alla compilazione, e non all'orecchio del centralinista, un difetto in quella parte

## 1.0.10 — 15 agosto 2026

- BlindPhone gira su .NET 10, che e' una versione con supporto a lungo termine: la 9 era a supporto breve ed e' uscita di supporto a maggio 2026
- Il motore di esecuzione viaggia dentro il pacchetto, quindi non c'e' niente da installare a parte e le postazioni gia' aggiornate non cambiano procedura

## 1.0.9 — 15 agosto 2026

- Il motore SIP passa alla versione 10.0.15: quella precedente aveva due vulnerabilita' note di gravita' alta, ed era dentro il pacchetto installato
- Aggiornate anche le altre librerie di terze parti, compreso il collegamento a Microsoft SQL Server della rubrica
- Torna visibile il testo dei suggerimenti che compaiono tenendo il puntatore sui comandi: nel tema scuro era bianco su bianco, e il riquadro sembrava vuoto
- Il fondo del suggerimento non era mai stato dichiarato e restava quello di Windows, uguale in tutti i temi, mentre il testo dentro seguiva il colore del tema
- Adesso il suggerimento segue il tema come il resto della finestra: contrasto 17 a 1 nel tema chiaro, 13 a 1 nello scuro, e il testo va a capo invece di allungare il riquadro
- Una sezione delle impostazioni bloccata dall'amministratore adesso lo dice appena la apri, con il messaggio dell'amministratore e il nome del pulsante che la sblocca
- Prima non lo diceva nessuno nel momento in cui serviva: i campi di una sezione bloccata non rispondono ne' al TAB ne' al mouse, e il blocco era indistinguibile da un guasto del programma
- La parola "bloccata" c'era solo nell'etichetta della scheda, che si sente scorrendo le schede con Control TAB e non arrivandoci da un'altra strada
- Gli elenchi e le tabelle non fanno piu' pronunciare il nome interno della classe prima di ogni voce: nelle impostazioni della rubrica si sentiva "blindphone punto app punto dialer field entry" davanti a ogni campo
- Vale per tutti gli elenchi del programma: campi della ricerca rapida, codec, tasti rapidi, contatti, ultime chiamate
- La tabella dei tasti rapidi torna utilizzabile con lo screen reader: le celle erano esposte come campi da compilare, e il lettore entrava in modalita' modulo invece di lasciar passare Invio alla finestra che riassegna la combinazione
- Nella stessa tabella sono sparite nove colonne che WPF aggiungeva da solo, una per ogni proprieta' interna della riga, con nomi come LocalSpeech e GlobalDisplay come intestazione: chi si muoveva con le frecce le attraversava tutte
- Le colonne restano le quattro dichiarate - comando, locale, globale, gruppo - e sono anche le uniche su cui il tasto Invio sa se riassegnare la combinazione locale o quella globale
- Stessa pulizia su tutte le altre tabelle del programma, e via la riga vuota che compariva in fondo a ognuna
- La casella di spunta dentro le voci non ripete piu' il nome gia' detto dalla voce
- Con il numero gia' scritto nel campo, il trasferimento costa due pressioni invece di tre: la prima chiama l'interno, la seconda gli passa il chiamante
- Spariva cosi' la pressione che serviva solo a confermare un numero appena digitato dall'operatore stesso: non aggiungeva nessuna verifica e si pagava su ogni chiamata del turno
- Il numero continua a essere riletto cifra per cifra, adesso mentre l'interno squilla: se una cifra e' sbagliata ESC chiude la chiamata all'interno e riporta il chiamante, che fino all'ultima pressione resta dell'operatore
- Il trasferimento cieco resta la doppia pressione rapida, e con il campo vuoto la procedura e' quella di prima: il tasto chiede la destinazione, si digita, si preme
- Quando una chiamata entrante riporta avanti la finestra, adesso arrivano anche i tasti: prima la finestra si vedeva ma F2 e "piu'" continuavano ad andare al programma che si stava usando
- Era il caso peggiore, perche' non si vedeva: F2 premuto dentro Esplora file rinomina il file selezionato, e chi non guarda lo schermo non ha modo di accorgersene
- Se Windows nega comunque il primo piano - succede se il programma davanti e' bloccato - la voce lo dice e ricorda la scorciatoia globale, che funziona da qualunque finestra
- Dal campo di composizione la freccia giu' scende davvero fra i contatti proposti: prima non faceva niente e bisognava premere due volte TAB
- Se la ricerca e' ancora in corso viene completata subito, cosi' chi digita in fretta e preme la freccia trova l'elenco gia' pronto
- Si puo' scegliere quali campi della rubrica vedere accanto ai contatti proposti - descrizione, reparto, collocazione, relativo, stato - in Impostazioni, scheda Rubrica
- Nominativo e interno ci sono sempre: senza il primo il contatto non si riconosce, senza il secondo non si chiama
- Si sceglie anche l'ordine in cui i campi vengono letti: barra spaziatrice per mostrare o nascondere, Alt piu' freccia su e giu' per spostare, come nell'elenco dei codec
- Serve a mettere per primo il campo che fa decidere - lo stato, o il reparto dove i nominativi si assomigliano - cosi' si trova subito dopo l'interno e sugli altri non bisogna arrivare
- Accanto a ogni campo mostrato compare la sua posizione, e la voce la ripete dopo ogni spostamento
- Il pulsante "Ripristina i campi consigliati" rimette la scelta iniziale: accanto a nominativo e interno solo lo stato dell'interno
- Le sottoscrizioni allo stato degli interni dichiarano il trasporto dell'account: partivano in chiaro mentre l'account era in TLS, e il centralino le rifiutava quasi tutte
- Un rifiuto definitivo del centralino non viene piu' ritentato all'infinito: erano 1.589 richieste respinte in due giorni, che un SBC puo' scambiare per un attacco
- L'ordine dei codec audio torna modificabile: era finito sotto il lucchetto sbagliato, e su una postazione con la sezione Audio bloccata dall'amministratore l'operatore non poteva piu' toccarlo
- La scelta si e' spostata nella scheda Account SIP, che e' dove l'impostazione viene salvata: chi blocca i dispositivi audio vuole impedire che si cambi cuffia, non che si scelga come viaggia la voce
- Restano invariati i comandi: barra spaziatrice per attivare un codec, Alt piu' freccia su e giu' per spostarlo nell'ordine, e il primo dell'elenco e' quello che il centralino usera' quasi sempre
- Le chiamate che partono dalla postazione tornano ad avere audio: erano mute in entrambi i versi da quando il centralino ha cominciato a rispondere aggiungendo un flusso video che non era stato offerto
- Il flusso non offerto viene ignorato e la cosa resta scritta nel registro: una risposta non puo' aggiungere flussi, e accettarli interrompeva la ricezione dell'audio
- Le chiamate in arrivo non erano interessate, perche' li' e' la postazione a comporre la risposta
- I contatori del percorso audio non vengono piu' alterati dall'anonimizzazione dei registri: un conteggio di pacchetti che coincideva con un interno veniva scambiato per un recapito, e sono la riga con cui si distingue una chiamata muta da una che funziona
- Nuova funzione: inclusione su interno occupato, con Alt+B. Quando l'interno a cui stai passando la chiamata e' occupato, entri nella sua conversazione per dirgli che ce n'e' una urgente
- Tutti i presenti sentono un segnale breve ogni cinque secondi che dichiara il tuo ascolto: non si puo' spegnere da nessuna impostazione, ed e' cio' che distingue questa funzione da un ascolto di nascosto
- Il chiamante resta in attesa dov'era: chiudendo l'inclusione lo ritrovi in linea, con la destinazione ancora in memoria per completare il trasferimento
- Il comando compare solo quando e' eseguibile davvero: serve un interno occupato e un centralino che comunichi i dati della conversazione in corso
- Se il centralino non sostiene la funzione, la voce lo dice invece di lasciare l'operatore davanti a un comando muto
- Dopo un trasferimento a interno che squilla ancora, il tono di libero si spegne: prima continuava a suonare a trasferimento gia' riuscito, e non c'era modo di fermarlo
- Sparisce anche la chiamata fantasma che restava a schermo in attesa di risposta dopo quel trasferimento: la linea con l'interno era gia' chiusa, ma il programma non lo sapeva e bisognava riagganciarla a mano
- Rispondendo, chiudendo e a trasferimento finito il cursore torna da solo nel campo di composizione, con quello che c'era gia' scritto selezionato: la prima cifra del nuovo interno prende il posto di quello vecchio, senza cancellare cifra per cifra
- Il numero non viene perso: se serve ancora - l'interno era occupato e si vuole riprovare - basta non toccarlo e premere il tasto di trasferimento
- Il pulsante "Crea un pacchetto per l'assistenza" del pannello di diagnostica anonimizza i registri: fino alla 1.0.8 li allegava in chiaro, con i numeri chiamati e chiamanti, mentre le note di versione dichiaravano il contrario
- Chi ha creato un pacchetto da quel pulsante con la 1.0.8 o con una versione precedente lo consideri materiale con dati personali, e verifichi dove e' finito
- Nuova sezione Spazio su disco in Impostazioni, scheda Diagnostica: dice quanto occupano i file che BlindPhone puo' buttare e li elimina su richiesta
- Prima di eliminare li elenca uno per uno con quanto pesano, perche' i registri dei giorni scorsi sono la sola traccia di quello che e' successo e chi cancella deve saperlo prima
- Non vengono toccati la configurazione, la rubrica, l'elenco delle chiamate, le registrazioni e il registro di oggi
- Guida in linea aggiornata sul campo di composizione e sulla pulizia del disco
- La finestra principale ha un aspetto piu' curato: aree su schede con angoli arrotondati invece di riquadri col contorno, spaziature e corpi del testo regolari, fondo leggermente grigio dietro le schede bianche
- Chi e' in linea adesso e' il dato piu' grande della finestra e si legge da due metri: prima otto aree si susseguivano con lo stesso peso e non si capiva dove guardare
- Nuovo tema scuro, in Impostazioni, scheda Accessibilita', alla voce "Colori dell'interfaccia": chiaro, scuro, oppure come Windows
- Serve al turno di notte e a chi lavora in penombra, e cambia subito senza riavviare: si puo' scegliere anche con una chiamata in corso
- Con il contrasto elevato di Windows attivo la scelta resta in attesa e comandano i colori di sistema, come e' giusto che sia per chi li ha configurati per la propria vista
- Pulsanti, caselle, elenchi a discesa, caselle di spunta, tabelle ed elenchi sono stati ridisegnati: angoli arrotondati, stato disattivato leggibile, e il bordo che si accende quando il cursore e' nel campo
- Il contorno del focus da tre pixel adesso c'e' in tutte le finestre: prima era solo in quella principale, e negli altri pannelli chi si muove a tastiera aveva il tratteggio sottile di sistema
- I pittogrammi dei pulsanti non sono piu' emoji colorate ma icone di Windows: seguono il colore e il corpo del testo accanto, quindi si vedono bene in tutti e tre i temi
- Niente e' rimpicciolito: i corpi del testo sono quelli di prima, perche' la postazione deve reggere l'ingrandimento di sistema fino al 300 per cento

## 1.0.8 — 11 agosto 2026

- Mettendo una chiamata in attesa l'operatore smette davvero di sentire chi ha messo in attesa: prima continuava a sentirlo mentre il chiamante ascoltava la musica di attesa
- Il promemoria della chiamata in attesa torna udibile, perche' non e' piu' coperto dalla voce del chiamante: e' un doppio bip ogni trenta secondi, e l'intervallo si regola in Impostazioni, scheda Accessibilita'
- Il promemoria conta dall'inizio dell'attesa: prima poteva arrivare dopo pochi secondi oppure farsi aspettare mezzo minuto, a seconda di quanto si era parlato prima
- Un trasferimento non chiude piu' la linea con il chiamante sulla base di una notifica del centralino: la chiude il BYE quando il trasferimento e' davvero compiuto, oppure l'operatore
- I registri allegati alla segnalazione all'assistenza escono anonimizzati: numeri e nominativi sostituiti da etichette stabili, il resto del registro intatto (dalla 1.0.9 vale anche per il pulsante del pannello di diagnostica)
- Vale anche per i rapporti di errore, che portano il testo completo delle eccezioni e quindi anche numeri e indirizzi SIP
- Un file che non si riesce ad anonimizzare non viene allegato: meglio un pacchetto incompleto che uno che esce dall'ente con dentro i dati di chi ha telefonato
- Nuovo strumento tools\anonimizza-registro.ps1 per anonimizzare i registri a mano, con la mappa delle etichette che resta sulla postazione

## 1.0.7 — 10 agosto 2026

- Annullando la linea di consultazione per completare un trasferimento non si sente piu' il tono di fuori servizio: la chiamata la chiudeva la postazione, e veniva riportata come se la destinazione avesse rifiutato
- Un trasferimento rifiutato dal centralino non viene piu' annunciato come riuscito: prima l'operatore sentiva "trasferimento riuscito" e il chiamante spariva in silenzio, mentre il centralino non aveva eseguito nulla
- Quando il trasferimento non va a buon fine il chiamante torna all'operatore invece di cadere, e nel registro resta scritto il motivo
- Il segnale con cui il centralino chiude la richiesta di trasferimento viene ora letto per intero: senza, un rifiuto era indistinguibile da una riuscita *(riga che le note successive non riportano più)*
- Il numero di chi chiama compare sempre, a schermo e a voce: prima, quando il centralino accompagnava la chiamata con un'etichetta come "Chiamate esterne", restava solo quella e il numero non arrivava da nessuna parte
- Vale anche per il riquadro verde della conversazione in corso, che usa la stessa forma
- La rubrica si puo' collegare a Microsoft SQL Server, locale o remoto: si sceglie in Impostazioni fra rubrica da file e rubrica collegata al gestionale dell'ente
- Il collegamento legge una tabella o una vista e ne copia il contenuto nell'archivio cifrato della postazione, riallineandolo a intervalli configurabili
- Il server non viene mai modificato: si legge soltanto, e il collegamento si dichiara di sola lettura
- A rete caduta la rubrica resta quella dell'ultimo riallineamento riuscito, e il nome di chi chiama continua a comparire senza attese: e' il motivo per cui la copia locale esiste
- Un riallineamento che non riesce non svuota la rubrica, e non parte mai durante una chiamata
- La procedura per collegare il server e' la stessa dei file: ci si collega, si sceglie la tabella dall'elenco, si abbinano le stesse colonne, si controlla l'anteprima
- Gli errori del server vengono detti in italiano: utenza rifiutata, permesso mancante, server irraggiungibile, certificato non verificabile
- La password del server sta nel deposito protetto di Windows, mai nel file delle impostazioni, e il traffico verso il server e' cifrato
- I backup con estensioni non previste - punto bkp, punto dmp, punto backup o nessuna estensione - vengono riconosciuti dal contenuto invece che dal nome
- Guida in linea aggiornata con la rubrica collegata al server *(riga che le note successive non riportano più)*

## 1.0.6 — 10 agosto 2026

- Le colonne della rubrica seguono ora la rubrica dell'ente: nominativo, numero, descrizione, reparto, collocazione, interno di riferimento e stato. Sparita «struttura», che l'importazione da file non riempie piu'
- La ricerca guarda tutte le colonne e non il solo nominativo: gli ambulatori, le sale e le guardiole si trovano per descrizione, che e' l'unico modo per cercare una voce che non ha un nome
- Le parole della ricerca possono stare in qualunque ordine e in campi diversi: «ambulatorio cardiologia» trova «Ambulatorio di Cardiologia» e anche un ambulatorio che sta nel reparto di Cardiologia. Prima le parole dovevano essere contigue e nell'ordine esatto
- Le esportazioni senza la riga dei titoli vengono riconosciute da sole: prima la prima riga veniva presa per un'intestazione e quel contatto spariva dalla rubrica a ogni importazione
- Con un file senza titoli le colonne si abbinano per posizione e ognuna porta un esempio preso dal file, per esempio «Colonna 6, esempio: ALESSIA»: si riconosce quale sia senza vedere il file
- La casella «il file non ha la riga dei titoli» resta correggibile a mano, perche' il riconoscimento e' una proposta e non una decisione presa da sola
- Un file che non si lascia leggere dice il vero motivo: aperto in Excel, inesistente, permessi negati, su una risorsa di rete. Prima diceva sempre che mancava la riga dei titoli, e mandava a cercare un problema di formato inesistente
- Importazione della rubrica da backup di banca dati, oltre che da file CSV: file SQLite ed esportazioni SQL in formato testo prodotte da MySQL, MariaDB, PostgreSQL e SQL Server
- Un backup contiene tutte le tabelle del gestionale: compare un passo in piu' per scegliere quella della rubrica, con il numero di colonne e di righe accanto a ogni nome per riconoscerla ascoltando
- La tabella che ha piu' l'aria di essere la rubrica viene proposta, ma va sempre confermata: una tabella sbagliata produce una rubrica in cui i numeri appartengono alle persone sbagliate
- Il formato del backup si riconosce dal contenuto e non dall'estensione, cosi' un'esportazione rinominata viene letta lo stesso
- Il file di backup viene solo letto, mai eseguito, e non viene modificato: la copia resta identica all'originale
- Un backup nativo di SQL Server non si puo' leggere ed e' l'unico caso rifiutato, spiegando cosa chiedere a chi l'ha prodotto invece di dire soltanto che il formato non va bene
- Corretta l'importazione dei file con colonne ripetute o senza titolo: si interrompeva con un errore tecnico prima ancora di mostrare l'abbinamento delle colonne
- Le colonne senza titolo non vengono piu' abbinate per somiglianza a un campo qualsiasi
- Le voci dell'abbinamento sono ora quelle dichiarate dalla rubrica dell'ente, nell'ordine in cui il file le elenca: numero, relativo, descrizione, nome, cognome, reparto, padiglione, piano
- Nome e cognome si possono correggere a mano nell'abbinamento: prima venivano riconosciuti ma non erano modificabili
- La colonna «descrizione» viene riconosciuta da sola e si sente subito dopo il nome, prima del reparto
- Padiglione e piano non ripetono piu' la parola quando il dato la porta gia': «Padiglione Barbieri, Piano Secondo» invece di «padiglione Padiglione Barbieri, piano Piano Secondo»
- Guida in linea aggiornata con l'importazione da backup e la scelta della tabella

## 1.0.5 — 10 agosto 2026

- Corretto il guasto per cui durante un trasferimento il chiamante restava appeso e nessun tasto lo raggiungeva piu': per liberare la linea bisognava chiudere il programma con il chiamante ancora collegato
- Il trasferimento si completa davvero anche con l'interno che sta ancora squillando, come la modalita' semplificata prometteva: prima, in quel caso, non veniva inviato niente al centralino
- La linea di consultazione si chiude da sola quando il trasferimento parte con l'interno che squilla, cosi' il telefono del collega non squilla due volte per la stessa chiamata
- Un trasferimento che non riesce a partire lo dichiara, e il chiamante torna sotto il controllo dell'operatore invece di restare dentro una procedura che non finisce
- Mentre il trasferimento e' in corso i comandi restano disponibili: il tasto di chiusura funziona sempre, in qualunque fase
- Con il trasferimento gia' inviato il tasto Invio non apre piu' una terza linea usando il numero rimasto nel campo di composizione

## 1.0.4 — 10 agosto 2026

- Corretto il guasto per cui il centralino smetteva di inoltrare le chiamate dopo la prima: il posto operatore non rispondeva al controllo di raggiungibilita' che il centralino manda ogni due minuti, e veniva classificato irraggiungibile pur restando registrato
- Il controllo di raggiungibilita' riceve risposta anche durante la pausa: la postazione in pausa risulta occupata, non sparita
- Control T legge il tempo giusto per la situazione: quanto sta squillando una chiamata entrante, da quanto sei in linea se stai parlando, da quanto sei in servizio se non c'e' nessuna chiamata
- Durante la pausa il tempo si sente premendo un tasto qualsiasi, senza combinazione
- Gli annunci restano udibili anche durante la conversazione: prima tacevano dal primo squillo fino alla chiusura della chiamata, proprio nei minuti in cui una seconda chiamata o un trasferimento fallito vanno saputi
- Chi aveva gia' usato BlindPhone si ritrova gli annunci riattivati: il silenzio in conversazione era il valore che il programma metteva da solo, non una scelta
- La suoneria si abbassa quando parte un annuncio, come gia' faceva la conversazione: condividendo lo stesso auricolare, lo copriva
- Il pulsante della pausa cambia icona quando cambia stato: la tazza mentre sei in pausa, la campanella per rientrare in servizio
- Il pulsante «Chiama» e' verde con la cornetta sollevata, e il testo e' nero perche' resti leggibile sul fondo chiaro
- Corretto il trattino basso che compariva dentro le etichette dei pulsanti: era un difetto del modello grafico, e toglieva anche le scorciatoie con il tasto Alt

## 1.0.3 — 10 agosto 2026

- Cronometro dello squillo nel riquadro della chiamata entrante: dice da quanto sta squillando, e Control T lo legge a voce
- Control T da' la precedenza alla chiamata che squilla, perche' e' l'unico tempo che scade; se stai gia' parlando senti tutti e due i tempi *(riga che le note successive non riportano più)*
- Tono di occupato e tono di fuori servizio generati in locale, con le cadenze italiane: prima, quando il centralino rifiutava una chiamata senza mandare audio, in cuffia restava il silenzio
- Riquadro verde lampeggiante mentre parli, con nome e numero di chi hai in linea
- Il pulsante della pausa si e' spostato in alto, accanto all'orologio del servizio: riguarda il turno e non la chiamata in corso
- Nuovo pulsante «Elenco chiamate», disponibile anche durante una conversazione
- Mettendo in pausa si sente «chiamata in pausa» e riprendendo «chiamata ripresa», invece dei nomi delle righe di riepilogo che lo screen reader leggeva al posto loro
- La registrazione SIP non si annuncia piu' a ogni rinnovo: il segnale acustico arrivava ogni dieci minuti senza che fosse cambiato niente
- La riga della chiamata dice «chiamata in pausa» con chi e' in attesa, invece di «nessuna chiamata attiva»
- Guida in linea aggiornata: modalita' semplificata, barra dei comandi, aggiornamenti, suoneria e trasferimento con il mouse
- Registro diagnostico piu' preciso: ogni segnale acustico riprodotto e ogni riproduzione interrotta lasciano traccia

## 1.0.2 — 9 agosto 2026

- Modalita' semplificata: tre tasti del tastierino numerico governano l'intera chiamata, per chi non ha tempo di imparare le scorciatoie
- Il tasto PIU' risponde alla chiamata che squilla, e da li' in poi alterna fra linea e pausa
- Il tasto DIVISO riaggancia, e durante un trasferimento chiude la linea con l'interno riportando al chiamante
- Il tasto INVIO trasferisce: con il chiamante in linea lo manda subito all'interno composto, con il chiamante in pausa chiama prima l'interno per annunciare la chiamata e un secondo INVIO gliela passa
- Il trasferimento si completa anche se l'interno sta ancora squillando, senza aspettare che risponda
- Mentre una chiamata squilla il campo di composizione non accetta testo, cosi' il tasto con cui si risponde non ci finisce dentro
- La modalita' si sceglie in Impostazioni, scheda Accessibilita', e in modalita' semplificata la riassegnazione dei tasti si blocca perche' la disposizione resti identica su tutte le postazioni
- Tutto il resto continua a funzionare: la modalita' semplificata aggiunge una via breve e non ne toglie nessuna *(riga che le note successive non riportano più)*

## 1.0.1 — 9 agosto 2026

- Le chiamate entranti squillano finche' non si risponde: prima la suoneria suonava una volta sola e poi restava il silenzio
- Riquadro blu lampeggiante con il nome e il numero di chi chiama, per chi guarda lo schermo
- Barra dei comandi con il mouse: rispondi, attesa, trasferimento, conferenza, registrazione, toni, microfono, impostazioni e account SIP
- I pulsanti compaiono solo quando la funzione e' disponibile, e restano al loro posto per tutta la durata della chiamata
- Trasferimento cieco e trasferimento con annuncio su due pulsanti distinti, senza dover ricordare la doppia pressione
- Corretti i rapporti di errore grave che la suoneria generava a ogni chiamata entrante
- Registro diagnostico completo della segnalazione SIP: ogni messaggio scambiato con il centralino, con il motivo dichiarato da chi chiude la chiamata
- Il posto operatore non abbandona piu' da solo una chiamata che squilla da oltre tre minuti: quanto squillare lo decide il centralino
- Aggiornamenti scaricabili dal server dell'ente, con le novita' della versione mostrate prima di installarla
