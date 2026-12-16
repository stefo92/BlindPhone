# Dichiarazione di accessibilità di BlindPhone

| | |
|---|---|
| **Prodotto** | BlindPhone, posto operatore di centralino per Windows 10 22H2 e Windows 11, su x64 e arm64 |
| **Versione valutata** | 1.0.29 del 14 dicembre 2026 |
| **Data della dichiarazione** | 16 dicembre 2026 |
| **Stato di conformità** | **Parzialmente conforme** alla norma EN 301 549 V4.1.1 (2026-09) |
| **Metodo** | Autovalutazione del manutentore |
| **Valutazione di terza parte** | Non effettuata |
| **Prossimo riesame** | Entro il 16 dicembre 2027, e a ogni versione che cambia finestre, annunci o tasti |

La struttura segue il modello di dichiarazione della **Decisione di esecuzione (UE)
2018/1523** della Commissione: le sezioni da 1 a 6 sono quelle obbligatorie del modello,
la 7 è quella facoltativa. In fondo ci sono tre allegati:

- l'**allegato A** valuta i requisiti uno per uno;
- l'**allegato B** fa corrispondere i numeri della versione V3.2.1 della norma;
- l'**allegato C** elenca le verifiche ancora da fare.

**Come leggere gli esiti nell'allegato A.**

| Esito | Significato |
|---|---|
| **Soddisfatto** | Rispettato in tutto il programma. La nota dice come è stato verificato |
| **Parzialmente soddisfatto** | Rispettato con le eccezioni scritte nella nota |
| **Non soddisfatto** | Non rispettato. È descritto nella sezione 3.1 |
| **Non applicabile** | BlindPhone non ha la funzione a cui il requisito si riferisce, o la norma lo esclude per il software |
| **Da verificare** | Non ci sono ancora prove sufficienti per dirlo soddisfatto. Ai fini di questa dichiarazione **non è dichiarato**. L'allegato C dice come verificarlo |

---

## 1. Impegno e ambito

Il manutentore di BlindPhone si impegna a rendere il programma accessibile, secondo la
norma europea EN 301 549 e, in Italia, secondo la legge 9 gennaio 2004, n. 4.

### 1.1 Perché una dichiarazione, se la legge non la chiede a un programma per Windows

Il diritto europeo chiede una dichiarazione di accessibilità in due casi, e BlindPhone
non rientra in nessuno dei due.

- **Direttiva (UE) 2016/2102**, sui siti web e sulle applicazioni mobili degli enti
  pubblici. In Italia è recepita nella legge 4/2004 (art. 3-quater). L'ente pubblica la
  dichiarazione sulla piattaforma di AgID e la aggiorna ogni anno entro il 23 settembre.
  La direttiva però riguarda solo i siti web e le applicazioni per smartphone e tablet
  (art. 3, punto 2). Un programma installato su un computer non è né l'uno né l'altro,
  quindi questa dichiarazione **non va caricata sulla piattaforma di AgID**.
- **Direttiva (UE) 2019/882**, l'Atto europeo sull'accessibilità. È recepita con il
  decreto legislativo 27 maggio 2022, n. 82, e si applica dal 28 giugno 2025. Riguarda
  i prodotti e i servizi offerti ai **consumatori**, elencati all'art. 2: computer e
  sistemi operativi, terminali, servizi di comunicazione elettronica, servizi bancari,
  commercio elettronico e altri.
  - BlindPhone è uno strumento di lavoro che un ente dà ai propri dipendenti. Non è un
    prodotto né un servizio per i consumatori. Per quanto risulta al manutentore è fuori
    ambito: è una valutazione tecnica, non un parere legale.
  - La direttiva ha una regola a parte per le centrali che rispondono al numero unico di
    emergenza 112 (art. 4, paragrafo 8). BlindPhone non è pensato per quel lavoro e non
    ha il testo in tempo reale (sezione 3.1).

**L'obbligo che riguarda davvero BlindPhone è un altro: l'art. 4, comma 4, della legge
4/2004.**

- I datori di lavoro, pubblici e privati, devono dare al dipendente con disabilità
  hardware, software e tecnologie assistive adatti alla sua disabilità e alle mansioni
  che svolge, anche in telelavoro.
- Per le amministrazioni la spesa ricade sul bilancio dell'informatica (comma 5).
- Le linee guida di AgID trattano le postazioni di lavoro del dipendente con disabilità
  al §2.7. Per i requisiti tecnici rinviano alla EN 301 549.
- Negli acquisti delle amministrazioni, il rispetto dei requisiti di accessibilità è
  motivo di preferenza a parità di ogni altra condizione (art. 4, comma 1).

Per questo la dichiarazione è **volontaria** e segue il modello europeo della Decisione
2018/1523. È il formato che gli enti conoscono, ed è quello che serve a due persone:

- chi deve dimostrare di aver dato al proprio operatore una postazione accessibile;
- chi deve valutare BlindPhone in un acquisto.

### 1.2 Che cosa copre

- Il programma BlindPhone 1.0.29 come lo installa il pacchetto MSI: finestre, comandi da
  tastiera, annunci a voce e in braille.
- La guida in linea (`F1`), e la guida e la scheda dei tasti esportate in testo semplice.
- La documentazione del repository, cioè `README.md` e la cartella `docs/`, solo per il
  contenuto. Le pagine sono mostrate dal sito GitHub, che non è stato valutato.

Non copre:

- il centralino e la sua segreteria;
- lo screen reader, la sintesi vocale e la riga braille;
- le cuffie;
- Outlook, le rubriche LDAP e gli altri sistemi a cui BlindPhone si collega;
- il sito GitHub.

---

## 2. Stato di conformità

BlindPhone 1.0.29 è **parzialmente conforme** alla EN 301 549 V4.1.1, per le non
conformità elencate nella sezione 3.1.

**Perché proprio la V4.1.1.** Le versioni della norma in uso sono tre, e non coincidono.

| Versione | Che cosa è | Su quali WCAG |
|---|---|---|
| **V4.1.1** (settembre 2026) | La più recente. Ha due allegati di corrispondenza: ZA per la direttiva 2016/2102 e ZB per la 2019/882. Dà presunzione di conformità alle direttive solo **dopo la citazione nella Gazzetta ufficiale dell'Unione europea**, che alla data di questa dichiarazione non è stata verificata. Le norme nazionali in contrasto vanno ritirate entro il 31 maggio 2028 | WCAG 2.2 |
| **V3.2.1** (marzo 2021) | La versione citata in Gazzetta per la direttiva 2016/2102, con la Decisione di esecuzione (UE) 2021/1339 | WCAG 2.1 |
| **V2.1.2** (agosto 2018) | La versione che citano le linee guida di AgID, che precisano che il rinvio si aggiorna con la norma | WCAG 2.1 |

La valutazione usa la V4.1.1 per due ragioni:

- contiene i requisiti delle versioni precedenti che riguardano BlindPhone;
- aggiunge i criteri nuovi delle WCAG 2.2.

Dove la V3.2.1 ha un requisito che la V4.1.1 non ha più, l'allegato B lo valuta a parte.

---

## 3. Contenuti non accessibili

### 3.1 Non conformità

**Testo in tempo reale (requisiti 6.2): non soddisfatto.**

- **Che cosa manca.** BlindPhone non ha il testo in tempo reale (RTT, secondo RFC 4103 e
  ITU-T T.140).
- **Perché il requisito si applica.** La norma chiede il testo in tempo reale a ogni
  client di comunicazione vocale che gira su un apparato capace di gestire testo
  (requisito 6.0.2), e un computer lo è.
- **Che cosa comporta.** Una persona sorda, o che non può parlare, non può conversare per
  iscritto con l'operatore, lettera per lettera, durante la chiamata.
- **Perché non c'è e non sarà realizzato.** Il manutentore ha deciso di non realizzarlo:
  BlindPhone è fatto per centralinisti ipovedenti e non vedenti, e per loro il testo in
  tempo reale non serve. Servirebbe inoltre il supporto del centralino e dell'apparato
  della controparte. È uno scostamento dichiarato e motivato, non una funzione in attesa.
- **Alternativa.** Fra colleghi c'è la chat di BlindPhone, che però manda messaggi
  completi (SIP MESSAGE) e non lettera per lettera. Verso l'esterno restano i canali
  scritti dell'ente, come la posta elettronica.

**Lampeggio della fascia di stato (requisito 11.2.2.2, Pausa, interruzione,
occultamento): non soddisfatto.**

- **Che cosa succede.** La fascia di stato in cima alla finestra principale lampeggia
  finché dura uno di due stati: una chiamata che squilla, o la linea fuori servizio.
  Il lampeggio alterna l'opacità fra il 100% e il 45%, con un periodo di un secondo e
  mezzo. Lo stato «fuori servizio» può durare ore.
- **Che cosa manca.** Non c'è un modo per fermarlo, e il programma non segue
  l'impostazione di Windows che spegne le animazioni («Effetti di animazione», in
  Accessibilità, Effetti visivi).
- **Che cosa comporta.** Il requisito chiede di poter fermare un contenuto che lampeggia
  per più di cinque secondi accanto ad altro contenuto. Chi lavora con l'ingrandimento
  ha un riquadro che pulsa vicino al punto in cui legge. Nel momento più tenue anche il
  contrasto della fascia scende sotto quello dichiarato per i temi.
- **Che cosa è comunque rispettato.** La frequenza resta molto sotto la soglia delle
  crisi fotosensibili: il requisito 11.2.3.1 è soddisfatto.
- **Alternativa.** Lo stesso stato è scritto a parole nella fascia e annunciato a voce.
  Il lampeggio non porta informazioni proprie.
- **Rimedio possibile.** Seguire l'impostazione di Windows sulle animazioni, oppure
  aggiungere un'opzione nelle impostazioni.
- **Dove sta nel codice.** Lo storyboard `BannerFlash` in `src/BlindPhone.App/MainWindow.xaml`,
  avviato da `StartBandFlash` in `MainWindow.xaml.cs`.

**Dimensione del testo di Windows (requisito 11.7, Preferenze dell'utente):
parzialmente soddisfatto.**

- **Che cosa è rispettato.** BlindPhone segue il contrasto elevato di Windows: passa al
  tema Sistema e usa i colori scelti dall'utente. Segue anche la scala dello schermo.
- **Che cosa manca.** Non segue l'impostazione «Dimensione del testo» (Accessibilità,
  Dimensione del testo), che ingrandisce solo i caratteri. Le dimensioni dei caratteri
  sono fissate nelle finestre: 132 valori nei file XAML, e nessuna lettura di quella
  impostazione nel codice.
- **Come è stato verificato.** Sul codice. Va confermato a schermo (allegato C).
- **Alternativa.** La scala dello schermo (Schermo, Scala) e la Lente di ingrandimento
  ingrandiscono anche il testo di BlindPhone.

### 3.2 Onere sproporzionato

Nessun requisito è escluso per onere sproporzionato.

### 3.3 Contenuti fuori dall'ambito

- **La segreteria del centralino (requisito 6.4).** BlindPhone non ha una segreteria
  propria né un risponditore automatico. Avvisa a voce e per iscritto quando la casella
  del centralino riceve messaggi nuovi. Ascoltarli resta una funzione del centralino, e
  per ascoltarli serve l'udito.
- **Il video (requisiti da 6.5 a 6.7).** BlindPhone gestisce solo la voce e non accetta
  flussi video.
- **Le pagine web della documentazione (capitolo 9)**, che mostra il sito GitHub.
- **Screen reader, cuffie e centralino**, che sono prodotti di altri.

### 3.4 Limiti noti che la norma non misura

Non sono non conformità, ma chi valuta la postazione deve saperli.

- **Lo storico degli annunci non c'è ancora.** `Ctrl+Maiusc+A` risponde «funzione non
  ancora disponibile». Si può rileggere solo l'ultimo annuncio, in fondo alla finestra
  principale.
- **Manca la cancellazione dell'eco acustica.** Serve in viva voce, non con la cuffia.
- **Restano da collaudare sul campo** i pulsanti di più modelli di cuffia, le rubriche
  LDAP e Outlook, i link di chiamata, ICE con un centralino in VPN e la segreteria con un
  centralino reale (`README.md`, Limiti noti).

---

## 4. Redazione della dichiarazione

- **Data:** 16 dicembre 2026, sulla versione 1.0.29.
- **Metodo:** autovalutazione del manutentore, come previsto dall'art. 3 della Decisione
  2018/1523. È fatta di tre parti:
  1. **lettura del codice sorgente** per ogni requisito applicabile. L'allegato A indica
     i file;
  2. **prove automatiche del repository**, eseguite a ogni rilascio, che impediscono il
     ritorno dei difetti di accessibilità già trovati. L'allegato A le cita per nome;
  3. **uso del programma con NVDA** sul computer di sviluppo.
- **Che cosa non è stato fatto:**
  - una valutazione di terza parte;
  - prove con operatori non vedenti su compiti reali;
  - prove sistematiche con JAWS, con l'Assistente vocale di Windows e con una riga braille;
  - le verifiche a schermo elencate nell'allegato C.
- **Riesame:** entro un anno, e a ogni versione che cambia finestre, annunci o tasti.
  Ultimo riesame: 16 dicembre 2026.

---

## 5. Segnalazioni e contatti

Chiunque può segnalare un problema di accessibilità, o chiedere in formato accessibile
un'informazione che non lo è: l'operatore, l'ente, il suo Responsabile per la transizione
al digitale.

- **Segnalazioni pubbliche:** <https://github.com/stefo92/BlindPhone/issues>
- **Posta elettronica:** curti92@live.it, il contatto di manutenzione indicato in
  `publiccode.yml`.
- **Dal programma:** `Ctrl+Alt+I` prepara il pacchetto per l'assistenza. Contiene i
  registri, quindi va inviato solo con il permesso dell'ente.

Il manutentore risponde **entro 30 giorni**.

**Per l'ente che adotta BlindPhone.** L'obbligo della legge 4/2004, art. 4, comma 4, è
del datore di lavoro. Per questo l'ente aggiunge qui il proprio referente, a cui
l'operatore si rivolge per primo:

> Referente dell'ente per l'accessibilità della postazione: *[nome, ufficio, recapito]*

---

## 6. Procedura di attuazione

> Questa sezione non è un parere legale. L'ente la verifichi con i propri uffici.

- **Per i siti web e le app** la legge 4/2004 ha una procedura precisa (art. 3-quinquies;
  linee guida di AgID, §7.4). Se l'ente non risponde entro 30 giorni, o risponde in modo
  insoddisfacente, si scrive al **Difensore civico per il digitale**, presso AgID.
- **Per la postazione di lavoro** l'obbligo è del datore di lavoro (art. 4, comma 4).
  - Il dipendente si rivolge prima all'ente: al referente indicato nella sezione 5, o al
    Responsabile per la transizione al digitale (art. 17 del Codice dell'amministrazione
    digitale, decreto legislativo 7 marzo 2005, n. 82).
  - Il Difensore civico per il digitale, istituito presso AgID dallo stesso art. 17,
    raccoglie le segnalazioni sulle violazioni delle norme sulla digitalizzazione delle
    amministrazioni. Se la sua competenza copra anche le postazioni di lavoro, va
    verificato.
- **Contatti del Difensore civico per il digitale:** sul sito di AgID, www.agid.gov.it.

---

## 7. Informazioni facoltative

- **Pubblicazione:** 16 dicembre 2026, in questo repository. Ultimo aggiornamento
  sostanziale: la stessa data.
- **Approvazione formale:** nessuna. La dichiarazione non è stata approvata da un ente.
- **Rapporto di valutazione:** sono gli allegati di questa dichiarazione.

### 7.1 Specifiche della voce (requisito 6.1.1)

Il requisito 6.1.1 chiede che la documentazione dica come è realizzata la voce, perché
chi installa possa farla dialogare con gli altri apparati. Eccole.

| Che cosa | Come |
|---|---|
| **Segnalazione** | SIP (RFC 3261), su UDP (predefinito), TCP o TLS |
| **Trasporto della voce** | RTP. SRTP è disponibile ed è spento per impostazione predefinita |
| **Codec, nell'ordine predefinito** | G.729 (banda stretta), poi **G.722** (ITU-T G.722, banda larga fino a 7 000 Hz), poi G.711 legge A (banda stretta) |
| **Codec facoltativo** | Opus, spento per impostazione predefinita, da attivare solo se il centralino lo accetta |
| **Toni da tastiera** | Eventi RFC 4733 per impostazione predefinita; in alternativa SIP INFO o toni nella voce |

**L'ordine dei codec conta.**

- Con l'ordine predefinito, un centralino che accetta G.729 lo sceglie, e la
  conversazione è in banda stretta.
- G.722 copre la banda chiesta dalla norma, da 100 a 7 000 Hz: è l'opzione b) del
  requisito 6.1.1.
- Per avere la banda larga si sposta G.722 in cima all'elenco dei codec (Impostazioni,
  scheda Avanzate). Anche il centralino deve accettarlo.
- `Ctrl+Q` annuncia la qualità della linea, compresa la banda. In conferenza la annuncia
  per ciascuna delle due linee.

### 7.2 Che cosa è cambiato rispetto alla bozza precedente

Questa dichiarazione sostituisce la bozza del 13 ottobre 2026, ferma alla 1.0.16 beta.
Le differenze, perché chi aveva letto la bozza sappia che cosa non vale più:

- la norma di riferimento passa alla V4.1.1, con i criteri nuovi delle WCAG 2.2;
- il requisito 6.4 si intitolava per errore «Interruzione di chiamata». È
  «Alternative ai servizi basati sulla voce», e per BlindPhone non è applicabile;
- i requisiti 5.4, 5.7 e 5.8 erano stati letti come regole sul programma. Riguardano la
  conversione di documenti e le tastiere fisiche, e per BlindPhone non sono applicabili;
- la prova automatica del contrasto copre solo i suggerimenti, non tutti i colori dei
  temi, come diceva la bozza. Gli altri rapporti sono misurati a mano;
- il lampeggio della fascia di stato (11.2.2.2) e la dimensione del testo di Windows
  (11.7) erano dati per soddisfatti e non lo sono: vedi la sezione 3.1;
- la documentazione esterna c'è: `README.md`, `docs/INSTALLAZIONE.md`,
  `docs/GUIDA-FUNZIONI.md` e `docs/SCHEDA-TASTI-RAPIDI.md`;
- i requisiti 12.2.2 e 12.2.3 della V3.2.1, sul servizio di assistenza, sono valutati
  nell'allegato B.

---

## Allegato A — Valutazione requisito per requisito (EN 301 549 V4.1.1)

I nomi delle prove sono quelli delle classi in `tests/BlindPhone.Core.Tests` e
`tests/BlindPhone.Windows.Tests`.

### Capitolo 5 — Requisiti generici

| Requisito | Esito | Note e prove |
|---|---|---|
| 5.1 Funzionalità chiusa | Non applicabile | BlindPhone gira su Windows e lascia lavorare lo screen reader: non è un sistema chiuso |
| 5.2 Attivazione delle funzioni di accessibilità | Soddisfatto | Non c'è niente da attivare: gli annunci e i comandi da tastiera funzionano dal primo avvio |
| 5.3 Biometria | Non applicabile | Nessuna funzione biometrica |
| 5.4 Conservazione delle informazioni di accessibilità nella conversione | Non applicabile | BlindPhone non converte documenti che portano informazioni di accessibilità. La guida esportata in testo nasce dal testo del programma stesso |
| 5.5 Parti azionabili | Non applicabile | Solo software, nessuna parte fisica |
| 5.6 Comandi di blocco o commutazione | Soddisfatto | Spunte e pulsanti a due stati sono controlli WPF che espongono lo stato a UI Automation: lo screen reader lo legge senza azionarli |
| 5.7 Ripetizione dei tasti | Non applicabile | Riguarda le tastiere con ripetizione non disattivabile. Le combinazioni globali sono comunque registrate senza ripetizione (`MOD_NOREPEAT`, `GlobalHotkeyRegistrar.cs`) |
| 5.8 Accettazione della doppia battuta | Non applicabile | Riguarda chi offre la regolazione del tempo prima che lo stesso tasto sia accettato di nuovo. È una funzione di Windows (Tasti filtro) |
| 5.9 Azioni simultanee | Da verificare | Le combinazioni con Control, Alt e Maiusc sono azioni simultanee. Windows offre i Tasti permanenti: resta da provare che le combinazioni globali funzionino con i Tasti permanenti attivi |
| 5.10 Strumenti di authoring (11.8 nella V3.2.1) | Non applicabile | La chat produce solo testo semplice, che non porta informazioni di accessibilità da conservare |

### Capitolo 6 — Comunicazione vocale bidirezionale

| Requisito | Esito | Note e prove |
|---|---|---|
| 6.0.2 Client di comunicazione | — | BlindPhone è un client di comunicazione vocale. Si applicano 6.1 e da 6.3 a 6.6, e anche 6.2 perché gira su un computer |
| 6.1.1 Interoperabilità della voce | Soddisfatto | Specifiche nella sezione 7.1. G.722 è l'opzione b) del requisito |
| 6.1.2 Banda audio per acquisizione e presentazione | Soddisfatto | G.722 e Opus coprono la banda da 250 a 7 000 Hz. La voce si acquisisce alla frequenza del dispositivo, di solito 44,1 o 48 kHz, e si converte a 16 kHz per G.722 (`SipAudioEndPoint.cs`). La prova `CodecPredefinitiTests` impedisce di togliere G.722 dall'elenco predefinito, e le impostazioni avvisano se nessun codec a banda larga è attivo. Con l'ordine predefinito la chiamata reale può essere in banda stretta: vedi 7.1 |
| 6.1.3 Presentazione nelle cuffie collegate (raccomandazione) | Non valutato | Dipende dalla cuffia |
| 6.1.4 Sincronizzazione dei sottotitoli (raccomandazione) | Non applicabile | Niente sottotitoli |
| 6.2.1.1 – 6.2.10 Testo in tempo reale | **Non soddisfatto** | Sezione 3.1: scostamento motivato, non sarà realizzato |
| 6.3 Identificazione del chiamante | Soddisfatto | Numero e nome compaiono come testo nella finestra, e sono annunciati a voce e sulla riga braille (`CallAnnouncementMapper.cs`). Prove: `CallerIdentityTests`, `CallerIdentityNormalizationTests` |
| 6.4 Alternative ai servizi basati sulla voce | Non applicabile | Nessuna segreteria né risponditore automatico propri: sezione 3.3 |
| 6.5 Comunicazione video | Non applicabile | Solo voce (`AudioOnlyMediaSession.cs`) |
| 6.6 Alternative ai servizi video (raccomandazione) | Non applicabile | Solo voce |
| 6.7 Conversazione totale | Non applicabile | Si applica solo a chi offre anche il video |

### Capitolo 11 — Software

I requisiti da 11.1 a 11.4 riprendono i criteri delle WCAG 2.2, livelli A e AA, adattati
al software che non è web. Tra parentesi c'è il numero del criterio WCAG.

**Percepibile**

| Requisito | Esito | Note e prove |
|---|---|---|
| 11.1.1.1 Contenuto non testuale (1.1.1) | Soddisfatto | Ogni controllo ha un nome accessibile. L'interfaccia non usa immagini. Le poche icone sono simboli dei caratteri di Windows (Segoe Fluent Icons), nascosti allo screen reader e sempre accanto a un testo che dice la stessa cosa (`MainWindow.xaml`). Prove: `NomiDelleVociTests`, `AccessibilitaTastieraTests` |
| 11.1.2.1 – 11.1.2.5 Media temporizzati (1.2.1 – 1.2.5) | Non applicabile | Nessun audio o video registrato. Segnali e suonerie si accompagnano agli annunci |
| 11.1.3.1 Informazioni e correlazioni (1.3.1) | Soddisfatto | Tabelle con intestazioni, celle in sola lettura; campi con etichetta e spiegazione. Prove: `TabelleAccessibiliTests`, `CelleLeggibiliTests`, `AccessibilitaTastieraTests` |
| 11.1.3.2 Sequenza significativa (1.3.2) | Soddisfatto | Le due disposizioni della finestra principale spostano solo riga e colonna di due elementi: l'ordine di tabulazione e di lettura resta lo stesso (`docs/GUIDA-FUNZIONI.md`). Verificato sul codice |
| 11.1.3.3 Caratteristiche sensoriali (1.3.3) | Da verificare | La guida è scritta per chi non vede, ma non è stata riletta con questo criterio |
| 11.1.3.4 Orientamento (1.3.4) | Soddisfatto | Il programma non blocca l'orientamento dello schermo |
| 11.1.3.5 Identificare lo scopo degli input (1.3.5) | Non applicabile | Il requisito vale solo dove la tecnologia ha attributi per lo scopo dei campi. WPF e UI Automation non li hanno |
| 11.1.4.1 Uso del colore (1.4.1) | Soddisfatto | La fascia di stato dice lo stato a parole: il colore non è mai l'unico segnale. Prova: `FasciaDiStatoTests` |
| 11.1.4.2 Controllo del sonoro (1.4.2) | Soddisfatto | La suoneria si ferma rispondendo o rifiutando. Ha un volume proprio, regolabile da tastiera, e può suonare su un dispositivo separato |
| 11.1.4.3 Contrasto minimo (1.4.3) | Soddisfatto | I temi Chiaro e Scuro sono costruiti per un rapporto di almeno 7 a 1, livello AAA. I rapporti, misurati a mano, sono annotati nei file dei temi (`src/BlindPhone.App/Temi/`). La prova automatica copre solo i suggerimenti (`SuggerimentiTests`, almeno 7 a 1 in entrambi i temi). Il tema Sistema usa i colori di Windows. Eccezione temporanea: il lampeggio della fascia (sezione 3.1) |
| 11.1.4.4 Ridimensionamento del testo (1.4.4) | Da verificare | La finestra è progettata per la scala al 300%: scende fino a 600 pixel di larghezza. Manca una prova a schermo documentata |
| 11.1.4.5 Immagini di testo (1.4.5) | Soddisfatto | Nessuna immagine nell'interfaccia: tutto il testo è testo vero |
| 11.1.4.10 Ripresentazione (1.4.10) | Da verificare | Il requisito chiede di non scorrere in due direzioni a una larghezza equivalente a 320 pixel CSS. La larghezza minima della finestra è 600 pixel: possibile scostamento |
| 11.1.4.11 Contrasto non testuale (1.4.11) | Da verificare | Il contorno del focus è di 3 pixel nei colori del tema. I bordi dei controlli non sono stati misurati |
| 11.1.4.12 Spaziatura del testo (1.4.12) | Non applicabile | Il requisito vale per il software scritto in un linguaggio a marcatori che permette all'utente di cambiare la spaziatura. Lo XAML di WPF non lo permette |
| 11.1.4.13 Contenuto al passaggio del puntatore o al focus (1.4.13) | Da verificare | Resta da provare che i suggerimenti si chiudano con Esc e restino visibili finché servono |

**Utilizzabile**

| Requisito | Esito | Note e prove |
|---|---|---|
| 11.2.1.1 Tastiera (2.1.1) | Soddisfatto | Ogni funzione si usa da tastiera: è il principio su cui il programma è costruito. Prove: `AccessibilitaTastieraTests` (anche «ogni doppio clic ha l'equivalente da tastiera»). I cursori dei volumi si muovono da tastiera |
| 11.2.1.2 Nessuna trappola per la tastiera (2.1.2) | Soddisfatto | Ogni finestra secondaria si chiude con Esc (`AccessibilitaTastieraTests`). `Alt+Tab` e `Alt+F6` passano fra le finestre |
| 11.2.1.4 Scorciatoie con un solo carattere (2.1.4) | Soddisfatto | Nessuna scorciatoia predefinita è una lettera o una cifra da sola (`docs/SCHEDA-TASTI-RAPIDI.md`), e tutte si possono cambiare |
| 11.2.2.1 Regolazione dei tempi (2.2.1) | Da verificare | Manca un inventario dei limiti di tempo del programma. Quelli del centralino, come la durata dello squillo, non dipendono da BlindPhone |
| 11.2.2.2 Pausa, interruzione, occultamento (2.2.2) | **Non soddisfatto** | Lampeggio della fascia di stato: sezione 3.1 |
| 11.2.3.1 Tre lampeggi o sotto la soglia (2.3.1) | Soddisfatto | Un lampeggio ogni secondo e mezzo (`BannerFlash`, `MainWindow.xaml`) |
| 11.2.4.1 Salto di blocchi | Non applicabile | La norma lo esclude per il software che non è web |
| 11.2.4.2 Titolo del software (2.4.2) | Soddisfatto | Ogni finestra ha un titolo (`AccessibilitaTastieraTests`) |
| 11.2.4.3 Ordine del focus (2.4.3) | Da verificare | Non c'è una prova sull'ordine di tabulazione di ogni finestra |
| 11.2.4.4 Scopo del collegamento (2.4.4) | Da verificare | Collegamenti nella guida e nelle finestre da censire |
| 11.2.4.5 Più modalità | Non applicabile | La norma lo esclude per il software che non è web |
| 11.2.4.6 Intestazioni ed etichette (2.4.6) | Da verificare | Le caselle combinate e gli elenchi delle impostazioni hanno una spiegazione (`AccessibilitaTastieraTests`). Il resto non è stato riletto |
| 11.2.4.7 Focus visibile (2.4.7) | Soddisfatto | Contorno di 3 pixel in tutte le finestre (`FocusVisual`, `Temi/Stili.xaml`). In contrasto elevato i colori sono quelli di Windows. Prova: `FinestraPrincipaleTests` |
| 11.2.4.11 Focus non oscurato, minimo (2.4.11, WCAG 2.2) | Da verificare | Nessun pannello fisso copre i controlli, ma non è stato provato in ogni finestra |
| 11.2.5.1 Gesti con il puntatore (2.5.1) | Soddisfatto | Nessun gesto con più dita o lungo un percorso |
| 11.2.5.2 Annullamento del puntatore (2.5.2) | Soddisfatto | I pulsanti agiscono al rilascio. Unica eccezione: l'elenco delle caselle combinate si apre alla pressione, come nei controlli di Windows. Non esegue comandi e si chiude con Esc |
| 11.2.5.3 Etichetta nel nome (2.5.3) | Da verificare | Va controllato che il nome accessibile contenga il testo visibile |
| 11.2.5.4 Azionamento da movimento (2.5.4) | Non applicabile | Nessuna funzione si comanda muovendo l'apparecchio |
| 11.2.5.7 Movimenti di trascinamento (2.5.7, WCAG 2.2) | Soddisfatto | Nessun trascinamento è necessario. I cursori dei volumi si spostano anche con un clic sulla barra (`IsMoveToPointEnabled`, `Temi/Stili.xaml`) |
| 11.2.5.8 Dimensione minima dell'obiettivo (2.5.8, WCAG 2.2) | Da verificare | I pulsanti sono alti almeno 40 pixel e larghi almeno 120 (`Temi/Stili.xaml`). Gli altri controlli non sono stati misurati |

**Comprensibile**

| Requisito | Esito | Note e prove |
|---|---|---|
| 11.3.1.1 Lingua del software (3.1.1) | Da verificare | I testi sono in italiano, ma la lingua delle finestre WPF (`Language`) non è impostata, e il suo valore predefinito è l'inglese americano. Va controllato che cosa ricevono gli screen reader |
| 11.3.2.1 Al focus (3.2.1) | Da verificare | Il codice sposta il focus solo su un'azione esplicita dell'operatore. Manca una prova |
| 11.3.2.2 All'input (3.2.2) | Da verificare | Come sopra |
| 11.3.2.3 Navigazione coerente | Non applicabile | La norma lo esclude per il software che non è web |
| 11.3.2.4 Identificazione coerente (3.2.4) | Da verificare | |
| 11.3.2.6 Aiuto coerente (WCAG 2.2) | Non applicabile | La norma lo esclude per il software che non è web. La guida si apre comunque con `F1` |
| 11.3.3.1 Identificazione degli errori (3.3.1) | Da verificare | Da provare sui moduli delle impostazioni |
| 11.3.3.2 Etichette o istruzioni (3.3.2) | Soddisfatto | Ogni casella combinata e ogni elenco delle impostazioni ha una spiegazione (`AccessibilitaTastieraTests`) |
| 11.3.3.3 Suggerimenti per gli errori (3.3.3) | Da verificare | Da provare sui moduli delle impostazioni |
| 11.3.3.4 Prevenzione degli errori (3.3.4) | Da verificare | Riguarda anche la cancellazione di dati dell'utente, come i contatti personali |
| 11.3.3.7 Inserimento ridondante (3.3.7, WCAG 2.2) | Da verificare | |
| 11.3.3.8 Autenticazione accessibile, minimo (3.3.8, WCAG 2.2) | Soddisfatto | Le password (account SIP, archivio dei contatti) si possono incollare da un gestore di password: nessun campo blocca l'incolla. «Mostra la password» la fa leggere allo screen reader |

**Robusto**

| Requisito | Esito | Note e prove |
|---|---|---|
| 11.4.1.1 (Analisi sintattica) | Non applicabile | Tolto nelle WCAG 2.2 e nella V4.1.1 |
| 11.4.1.2 Nome, ruolo, valore (4.1.2) | Soddisfatto | Controlli WPF standard, con nomi e valori dichiarati. Prove: `AccessibilitaTastieraTests` (nessun controllo interattivo è escluso; le voci delle caselle combinate dichiarano un valore in italiano), `NomiDelleVociTests`, `TabelleAccessibiliTests` |
| 11.4.1.3 Messaggi di stato (4.1.3) | Soddisfatto | Ogni annuncio arriva allo screen reader come notifica UI Automation, senza spostare il focus (`OnAnnouncementSpoken`, `MainWindow.xaml.cs`). Resta leggibile nella riga dell'ultimo annuncio. Con NVDA e JAWS passa anche dalle loro interfacce (`ScreenReaderBridges.cs`). Le regioni dinamiche sono aggiornate da `LiveRegion.cs` |

**Interoperabilità con la tecnologia assistiva, documentazione, preferenze**

| Requisito | Esito | Note e prove |
|---|---|---|
| 11.5.1 Funzionalità chiusa | Non applicabile | |
| 11.5.2.1 – 11.5.2.2 Servizi di accessibilità della piattaforma | Non applicabile | BlindPhone non è una piattaforma |
| 11.5.2.3 Uso dei servizi di accessibilità | Soddisfatto | UI Automation, tramite WPF |
| 11.5.2.4 Tecnologia assistiva | Non applicabile | BlindPhone non è una tecnologia assistiva |
| 11.5.2.5 – 11.5.2.17 Informazioni sugli oggetti, righe e intestazioni, valori, etichette, relazioni, testo, azioni, focus, selezione, notifiche di modifica | Soddisfatto | Controlli WPF standard, che espongono queste informazioni a UI Automation. Le prove impediscono il ritorno dei difetti trovati: voci che pronunciavano il nome interno della classe, celle esposte come campi da compilare, colonne generate automaticamente (`NomiDelleVociTests`, `TabelleAccessibiliTests`) |
| 11.6.1 Controllo dell'utente sulle funzioni di accessibilità | Non applicabile | Vale per il software di piattaforma |
| 11.6.2 Nessuna interferenza con le funzioni di accessibilità | Soddisfatto | BlindPhone non cambia le impostazioni di accessibilità di Windows. Una combinazione globale già occupata da un altro programma viene annunciata, e le combinazioni si sospendono e si riprendono senza perderle (`TastiGlobaliSospesiTests`) |
| 11.7 Preferenze dell'utente | **Parzialmente soddisfatto** | Segue contrasto elevato e scala dello schermo, non la dimensione del testo di Windows: sezione 3.1 |

### Capitolo 12 — Documentazione e servizi di supporto

| Requisito | Esito | Note e prove |
|---|---|---|
| 12.1 Informazioni accessibili sul prodotto: guida nel programma e testi esportati | Soddisfatto | La guida in linea fa parte del programma, quindi le si applica il capitolo 11. Si esporta in testo semplice, in righe corte adatte alla riga braille. Prove: `HelpBookTests`, `HelpTextLayoutTests` |
| 12.1 Informazioni accessibili sul prodotto: documentazione sul sito GitHub | Da verificare | Il contenuto è Markdown strutturato con titoli. La presentazione è del sito GitHub e non è stata valutata con il capitolo 9 |
| 12.2 Informazioni accessibili sui servizi, anche di supporto | Soddisfatto | Il supporto del manutentore è descritto qui (sezione 5) e nel `README.md`, in testo. Il sito GitHub non è stato valutato |
| 12.3 Funzioni di accessibilità e di compatibilità | Soddisfatto | Il `README.md` descrive le funzioni di accessibilità (sezione Accessibilità) e rimanda a questa dichiarazione, che spiega come ottenere supporto (sezione 5). La guida `F1` spiega come si usano |

### Capitolo 13 — Accesso a servizi di relay e di emergenza

| Requisito | Esito | Note e prove |
|---|---|---|
| 13.1 Servizi di relay | Non applicabile | BlindPhone non è un servizio di relay |
| 13.3 Accesso ai servizi di emergenza (informativo) | — | Le chiamate al 112 passano dal centralino dell'ente. BlindPhone non è una centrale di risposta |

### Capitoli 7, 8, 9 e 10

- **7, Video:** non applicabile.
- **8, Hardware:** non applicabile. BlindPhone è solo software; cuffie e telefoni sono
  prodotti di altri.
- **9, Web:** non applicabile al programma. Le pagine della documentazione sono del sito
  GitHub (sezione 1.2).
- **10, Documenti non web:** la guida e la scheda dei tasti esportate sono testo semplice,
  senza immagini, in righe corte. Non sono state valutate criterio per criterio.

---

## Allegato B — Corrispondenza con la V3.2.1

Solo i numeri che cambiano fra le due versioni. Gli altri sono uguali.

| V4.1.1 | V3.2.1 | Nota |
|---|---|---|
| 5.10 Strumenti di authoring | 11.8 | Stesso contenuto, spostato |
| 6.1.1 Interoperabilità della voce, 6.1.2 Banda audio | 6.1 Larghezza di banda audio per il parlato | La V3.2.1 chiede un limite superiore di almeno 7 000 Hz; esito uguale, soddisfatto |
| 11.2.4.11, 11.2.5.7, 11.2.5.8, 11.3.3.7, 11.3.3.8 | — | Criteri nuovi delle WCAG 2.2: la V3.2.1 non li ha |
| 11.4.1.1 (tolto) | 11.4.1.1 Analisi sintattica | Nella V3.2.1 è richiesto. Per un programma WPF, che non produce marcatori interpretati da un browser, si considera soddisfatto |
| 12.1, 12.3 | 12.1.1 Funzioni di accessibilità e compatibilità, 12.1.2 Documentazione accessibile | Esito uguale: soddisfatto per la guida e i testi esportati |
| 12.2 | 12.2.2 Informazioni sulle funzioni di accessibilità, 12.2.4 Documentazione accessibile | Esito uguale: soddisfatto per il supporto del manutentore |
| — | **12.2.3 Comunicazione efficace** | **Non soddisfatto.** Chiede un servizio di assistenza capace di comunicare con chi ha una disabilità, per esempio di guidare un operatore che non vede senza dire «clicchi sull'icona in alto a destra». Non c'è un servizio di assistenza organizzato con personale formato. Nella V4.1.1 non è stato trovato un requisito corrispondente |

---

## Allegato C — Verifiche da fare prima di allegare la dichiarazione a un'offerta

1. **A schermo, con la scala di Windows al 300%** e con la finestra alla larghezza
   minima: ridimensionamento e ripresentazione (11.1.4.4, 11.1.4.10).
2. **Con la «Dimensione del testo» di Windows al massimo:** confermare l'esito di 11.7.
3. **Con uno strumento di ispezione UI Automation**, come Accessibility Insights for
   Windows:
   - la lingua esposta dai controlli (11.3.1.1);
   - l'etichetta nel nome (11.2.5.3);
   - il contrasto dei bordi (11.1.4.11);
   - la dimensione degli obiettivi (11.2.5.8).
4. **Da tastiera, finestra per finestra:**
   - l'ordine del focus (11.2.4.3);
   - il focus mai coperto (11.2.4.11);
   - i suggerimenti (11.1.4.13);
   - focus e input che non cambiano contesto (11.3.2.1, 11.3.2.2);
   - gli errori nei moduli (11.3.3.1, 11.3.3.3, 11.3.3.4);
   - i limiti di tempo (11.2.2.1).
5. **Con i Tasti permanenti di Windows attivi:** le combinazioni globali (5.9).
6. **Con JAWS, con l'Assistente vocale e con una riga braille**, oltre che con NVDA.
7. **Prove con operatori non vedenti** su compiti reali e cronometrati: sono le uniche
   che dicono se il programma è usabile, e non solo conforme.
8. **Con l'ufficio legale dell'ente:** la sezione 6.
9. **Prima di un'offerta:** controllare se la V4.1.1 è stata citata nella Gazzetta
   ufficiale dell'Unione europea, e quale versione chiede il capitolato. Se chiede la
   V3.2.1, usare l'allegato B.

---

## Fonti

- Decisione di esecuzione (UE) 2018/1523 della Commissione, dell'11 ottobre 2018, che
  istituisce un modello di dichiarazione di accessibilità (GU L 256 del 12.10.2018).
- Direttiva (UE) 2016/2102, sull'accessibilità dei siti web e delle applicazioni mobili
  degli enti pubblici.
- Direttiva (UE) 2019/882, sui requisiti di accessibilità dei prodotti e dei servizi,
  e decreto legislativo 27 maggio 2022, n. 82, che la recepisce.
- Legge 9 gennaio 2004, n. 4: art. 3-quater, art. 3-quinquies e art. 4.
- Decreto legislativo 7 marzo 2005, n. 82, Codice dell'amministrazione digitale: art. 17.
- Linee guida di AgID sull'accessibilità degli strumenti informatici: §2.7, §4.1, §7.3 e
  §7.4.
- ETSI, CEN e CENELEC, EN 301 549 V4.1.1 (2026-09) e V3.2.1 (2021-03). Decisione di
  esecuzione (UE) 2021/1339.
- W3C, Web Content Accessibility Guidelines (WCAG) 2.2, Raccomandazione del 12 dicembre
  2024, e WCAG2ICT, Nota del gruppo di lavoro dell'11 dicembre 2025.
- Il quadro normativo italiano più ampio è in
  [CONFORMITA-PA-ITALIANA.md](CONFORMITA-PA-ITALIANA.md).
