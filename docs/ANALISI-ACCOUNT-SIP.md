# BlindPhone — Le impostazioni account SIP a confronto con un softphone di riferimento

**Documento tecnico complementare a [ANALISI-BLINDPHONE.md](../ANALISI-BLINDPHONE.md) e a [ARCHITETTURA.md](ARCHITETTURA.md)**

| | |
|---|---|
| **Versione** | 1.0, 28 novembre 2026 |
| **Ambito** | Tutte le impostazioni dell'account SIP di un softphone SIP open source per Windows, preso come riferimento (in questo documento «il riferimento»), e le impostazioni SIP che il riferimento tiene fuori dall'account. Per ognuna: se BlindPhone ce l'ha, cosa servirebbe al posto operatore, se la libreria lo permette, quanto costa |
| **Fonti del riferimento** | Il suo sorgente pubblico, fermo al 10 ottobre 2016 (dialogo dell'account, lettura e scrittura delle impostazioni, configurazione del motore pjsip). La guida in linea e il registro delle modifiche della pagina dei download, versione attuale **3.23.8 del 27 novembre 2026** |
| **Base di codice BlindPhone** | Ramo `prova-jabra-sdk`, commit `454e870` (versione 1.0.25.3), SIPSorcery 10.0.17. Per questa analisi non è stata scritta né modificata alcuna riga di codice |
| **Stato delle decisioni** | Prese con il committente il 28 novembre 2026, una per una: elenco in §9. Su D7 e D8 la scelta è diversa dalla proposta iniziale |
| **Stato dei dati** | I punti marcati **[DA VERIFICARE]** vanno provati su un centralino reale prima della stima definitiva (§10) |
| **Stato dello sviluppo** | 28 novembre 2026: prove V1 e V3 eseguite in laboratorio, quattro lotti realizzati, prove automatiche verdi, compilazione di debug pronta. Nessun commit. Esito in §11 |

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Fonti e limiti](#2-fonti-e-limiti)
3. [Le impostazioni dell'account del riferimento, voce per voce](#3-le-impostazioni-dellaccount-del-riferimento-voce-per-voce)
4. [Le impostazioni SIP che il riferimento tiene fuori dall'account](#4-le-impostazioni-sip-che-il-riferimento-tiene-fuori-dallaccount)
5. [Cosa BlindPhone fa già meglio](#5-cosa-blindphone-fa-già-meglio)
6. [Valutazione delle funzioni mancanti](#6-valutazione-delle-funzioni-mancanti)
7. [Scoperte collaterali nel codice di BlindPhone](#7-scoperte-collaterali-nel-codice-di-blindphone)
8. [Piano proposto](#8-piano-proposto)
9. [Decisioni da prendere](#9-decisioni-da-prendere)
10. [Verifiche sul centralino prima dello sviluppo](#10-verifiche-sul-centralino-prima-dello-sviluppo)
11. [Esito delle prove V1 e V3 e stato dello sviluppo](#11-esito-delle-prove-v1-e-v3-e-stato-dello-sviluppo)

---

## 1. Sintesi

Sommando le due versioni, l'account del riferimento ha **24 impostazioni** (tabella in §3). La guida attuale ne elenca 19. Il registro delle modifiche ne aggiunge 3: nome, rinnovo della registrazione e segnale di mantenimento. Altre 2 c'erano solo nel 2016: il server STUN, poi spostato fra le impostazioni generali, e il trasferimento automatico.

BlindPhone ne copre per intero **11** e in parte **6**. Una non si applica, perché la libreria non ha i timer di sessione. Ne mancano **6**: prefisso di composizione, piano di numerazione, numero nascosto, indirizzo pubblico manuale, pubblicazione della presenza e trasferimento automatico.

Le voci mancanti non valgono tutte la stessa cosa per un posto operatore di ente pubblico. Divise per valore:

| Raccomandazione | Funzioni | Sforzo complessivo |
|---|---|---|
| **Da fare** | Regole di composizione per account (prefisso e piano di numerazione, con blocco dei numeri non ammessi); intervallo delle porte audio; User-Agent con nome e versione di BlindPhone; porta locale e durata della registrazione nel pannello; filtro delle chiamate entranti che non vengono dal centralino; **metodo DTMF automatico con ripiego in banda** (D8); **registrar di riserva** (D7) | circa 13–15 giorni |
| **Da decidere dopo una prova sul centralino** | Invio dei toni con SIP INFO; deviazione della postazione con il codice del centralino; passaggio automatico a TCP per i messaggi grandi | circa 6–8 giorni, se tutte |
| **Sconsigliate** | Numero nascosto; DTLS-SRTP; pubblicazione della presenza; catena di proxy; account locale senza centralino; risposta automatica; trasferimento con codici di servizio | — |

Fuori dal confronto sono emerse tre cose del codice di BlindPhone (§7). Il **registrar di riserva** è dichiarato e non funziona. Il centralino vede la postazione come **`sipsorcery_v10.0.17.0`**, il nome della libreria, invece che come BlindPhone. **Porta locale e durata della registrazione** si cambiano solo scrivendo a mano nel file di configurazione.

---

## 2. Fonti e limiti

- **Il repository indicato è fermo al 2016.** L'ultimo commit è del 10 ottobre 2016, quando la versione del riferimento era intorno alla 3.14. Da allora il dialogo dell'account è cresciuto: prefisso di composizione (3.19.18), piano di numerazione (3.19.26), numero nascosto (3.19.27, con modalità «soft» e «hard» dalla 3.22.5), timer di sessione e segreteria (3.15.6), intervallo di rinnovo della registrazione e del segnale di mantenimento (3.19.21). Per questo il confronto usa **tutte e due le fonti**: il codice del 2016 per capire come ogni campo arriva al motore pjsip, la guida attuale per l'elenco completo.
- **I sorgenti attuali del riferimento non sono pubblici.** Per le voci aggiunte dopo il 2016 il comportamento è quello descritto dalla guida e dal registro delle modifiche, non quello letto nel codice.
- **L'ordine dei campi in §3 è quello della guida**, che può non coincidere con quello a schermo.
- Il registro delle modifiche della pagina dei download si ferma alla 3.4.1. La pagina del registro completo delle modifiche risponde 404.
- Le etichette del riferimento sono riportate in inglese, come compaiono nel programma.

---

## 3. Le impostazioni dell'account del riferimento, voce per voce

Legenda della colonna **BlindPhone**: ✅ presente · ◐ in parte · ❌ assente · — non applicabile.

| # | Campo del riferimento | Valori | Cosa fa nel riferimento | Nel 2016 | BlindPhone | Dove, o cosa manca |
|---|---|---|---|---|---|---|
| 1 | **Account name** | testo | Nome con cui riconoscere l'account | no (3.14.3) | ✅ | «Nome dell'account» |
| 2 | **SIP server** | testo | Server di registrazione; vuoto = nessuna registrazione | sì | ✅ | «Server di registrazione», nelle Avanzate. Vuoto vale il dominio, e BlindPhone si registra comunque |
| 3 | **SIP proxy** | testo; più proxy separati da spazio; `;hide` | Proxy in uscita, o catena di proxy | sì (uno solo) | ◐ | Un proxy solo, con risoluzione DNS SRV e passaggio al candidato successivo se il primo non risponde. Manca la catena di proxy |
| 4 | **Username** | testo, obbligatorio | Utenza SIP | sì | ✅ | «Interno o utenza SIP» |
| 5 | **Domain** | testo, obbligatorio | Dominio | sì | ✅ | «Dominio o indirizzo del centralino» |
| 6 | **Login** | testo | Identificativo di autenticazione, se diverso dall'utenza | sì | ✅ | «ID di autenticazione (se diverso)» |
| 7 | **Password** | testo nascosto | Password | sì | ✅ | Cifrata con DPAPI e legata al server a cui è destinata. Nel codice del 2016 il riferimento la cifra con una chiave fissa compilata nel programma, e la scrive nel file `.ini` |
| 8 | **Display name** | testo | Nome mostrato alla controparte | sì | ✅ | «Nome visualizzato» |
| 9 | **Dialing Prefix** | testo | Prefisso aggiunto a ogni numero composto, oppure prefisso internazionale per i numeri in formato locale. Dalla 3.19.24 sostituisce il `+` | no | ❌ | §6.1 |
| 10 | **Dial Plan** | regole separate da `\|`, con `x`, `[…]`, `<composto:sostituito>`, `.` | Riscrive i numeri composti secondo uno schema; **i numeri che non corrispondono a nessuna regola vengono bloccati** | no | ❌ | §6.1 |
| 11 | **Hide Caller ID** | spento / soft / hard | Chiede al centralino di nascondere il chiamante; se il centralino non lo consente le chiamate possono fallire | no | ❌ | §6.3. BlindPhone ha la cosa opposta: «Numero presentato in uscita» |
| 12 | **Voicemail Number** | testo | Numero della segreteria; vuoto = ricavato in automatico | no (3.15.6) | ✅ | «Segreteria: numero da chiamare». La proposta del centralino compare sotto il campo, e il campo si riempie solo se l'operatore la accetta |
| 13 | **Media encryption** | Disabled, Optional SRTP, Mandatory SRTP, DTLS-SRTP/SRTP, DTLS-SRTP | Cifratura della voce | sì (solo SRTP) | ◐ | SRTP a tre livelli, con ritentativo in chiaro e avviso parlato quando la controparte rifiuta la cifratura «preferita». Manca DTLS-SRTP: §6.3 |
| 14 | **Transport** | UDP, TCP, TLS, UDP+TCP (nel 2016: Auto, UDP, TCP, TLS) | Trasporto della segnalazione | sì | ◐ | UDP, TCP, TLS. Manca UDP+TCP, cioè UDP che passa a TCP per i messaggi grandi: §6.2 |
| 15 | **Public address** | indirizzo IP o nome; dalla 3.21.6 una scheda di rete sorvegliata | Indirizzo da scrivere in Via, Contact e SDP | sì | ❌ | BlindPhone ci arriva con STUN e ICE, non con un indirizzo scritto a mano: §6.2 |
| 16 | **Local port** | numero, predefinito 5060 | Porta SIP locale; se è occupata se ne usa una a caso | no (globale) | ◐ | Esiste (`LocalPort`, zero = automatica) ma si imposta **solo dal file** o da un pacchetto di configurazione: §6.1 |
| 17 | **Publish presence** | casella | Pubblica lo stato con PUBLISH, per chi sorveglia l'interno | sì | ❌ | §6.3 |
| 18 | **ICE** | casella | Cerca la strada più breve per l'audio | sì | ✅ | «Usa ICE per verificare la strada dell'audio» |
| 19 | **Allow IP rewrite** | casella | Prende l'indirizzo pubblico dalla risposta al REGISTER (`received`, `rport`) e lo scrive in Via, Contact e SDP | sì | ◐ | BlindPhone legge quell'indirizzo ma lo usa solo per la diagnostica, per scelta: §6.2 |
| 20 | **Disable Session Timers** | casella | Spegne i timer di sessione RFC 4028 | no (3.15.6) | — | SIPSorcery non implementa i timer di sessione, quindi non c'è niente da spegnere. Resta una verifica da fare: §6.2 |
| 21 | **Register refresh** | secondi | Durata della registrazione | no (3.19.21) | ◐ | Esiste (`RegistrationExpiry`, 300 secondi) ma **solo nel file**: §6.1 |
| 22 | **Keep-alive** | secondi | Segnale che tiene aperto il passaggio nel router | no (3.19.21) | ✅ | «Segnale di mantenimento», da 10 a 300 secondi, zero lo spegne |
| 23 | **STUN server** | testo | Scoperta dell'indirizzo pubblico | sì (nell'account) | ✅ | Nell'account. Il riferimento l'ha spostato fra le impostazioni generali dalla 3.15.5 |
| 24 | *Auto transfer* (`enableAutoTransfer`, `autoTransferExtension`) | casella + interno | Trasferisce in automatico ogni chiamata, appena risposta, a un interno fisso; si accende e spegne dal menu | sì | ❌ | Nella versione attuale è diventato «Call Forwarding»: §6.2 |

---

## 4. Le impostazioni SIP che il riferimento tiene fuori dall'account

Non stanno nel dialogo dell'account, ma decidono come la postazione parla con il centralino. Si indicano qui per completezza. Quelle che contano per il posto operatore hanno una scheda in §6.

| Impostazione del riferimento | Cosa fa | BlindPhone | Esito |
|---|---|---|---|
| **DTMF Method**: Auto, In-band, RFC2833, SIP-INFO | Come si mandano i toni dei tasti | Solo RFC 4733 (ex 2833), tramite SIPSorcery | ❌ §6.2 |
| **RTP port range** | Intervallo delle porte dell'audio | Non configurabile: SIPSorcery sceglie una porta qualsiasi | ❌ §6.1 |
| **SIP source port** | Porta locale | È il campo 16 | ◐ §6.1 |
| **userAgent** (solo nel file `.ini`) | Intestazione User-Agent personalizzata | Si presenta come `sipsorcery_v10.0.17.0` | ❌ §6.1 |
| **Deny incoming**: user, domain, remote domain, address, all | Rifiuta le chiamate non destinate all'account o che vengono da altri domini | Non c'è: si accetta qualsiasi INVITE che arriva sulla porta | ❌ §6.1 |
| **Call Forwarding** | Inoltra in automatico le chiamate entranti | La «pausa» le rifiuta; non le inoltra | ❌ §6.2 |
| **Auto Answer**: dalle intestazioni `Call-Info`/`X-AUTOANSWER`, con ritardo e numeri ammessi | Risposta automatica, per l'interfono | Non c'è | ❌ §6.3 |
| **Feature Codes** | Trasferisce con i codici del centralino invece che con REFER | REFER cieco e con consultazione (Replaces) | — §6.3 |
| **DNS SRV** (casella) | Attiva la risoluzione SRV | SRV sempre attiva per il proxy in uscita; per il registrar decide la libreria **[DA VERIFICARE]** | ◐ |
| **Enable local account** | Chiamate dirette fra indirizzi IP, senza centralino | Non c'è | — §6.3 |
| **Single call mode** | Interfaccia a una sola chiamata | BlindPhone gestisce più chiamate per costruzione | — |
| **VAD, EC, Force codec for incoming, codec audio** | Rilevamento del parlato, cancellazione dell'eco, codec | Fuori dall'account; trattati in [MIGRAZIONE-NAUDIO-3.md](MIGRAZIONE-NAUDIO-3.md) e nella scheda Audio | fuori ambito |
| **Handle Media Buttons, Headset Support** | Pulsanti della cuffia | Presenti (cuffie HID e Jabra) | ✅ |
| **Directory of users** (URL JSON o XML) | Rubrica remota | CSV, LDAP, Outlook, SQL Server, copie di sicurezza, rubrica Yeastar | ✅ (con altre sorgenti) |
| **cmdCallStart, cmdIncomingCall, …** (solo nel file `.ini`) | Lancia un programma a ogni evento di chiamata | Non c'è | fuori ambito (è un'integrazione, non un'impostazione SIP) |
| **autoHangUpTime, maxConcurrentCalls, port knocker** | Riaggancio a tempo, limite di chiamate, apertura di porte a colpi | Non ci sono | sconsigliate, nessun caso d'uso al posto operatore |

---

## 5. Cosa BlindPhone fa già meglio

Il confronto ha due direzioni. Queste funzioni BlindPhone le ha e il riferimento no, e nessuna delle proposte deve indebolirle:

- **La password non lascia la postazione e non va al server sbagliato.** È cifrata con DPAPI, legata all'utente, e la riceve solo il server per cui è stata inserita (`SecretStore.GetForHost`).
- **Il numero presentato in uscita** viene dichiarato con From, P-Asserted-Identity e Remote-Party-ID. Il pannello avverte che l'ultima parola spetta al centralino.
- **La cifratura «preferita» ritenta in chiaro con un avviso** se la controparte la rifiuta, invece di far fallire la chiamata.
- **Il segnale di mantenimento ha dei limiti.** Un file scritto a mano non può far partire un pacchetto al secondo da ogni postazione dell'ente.
- **Il NAT si riconosce dalla risposta alla registrazione**, senza server esterni. L'assistenza lo legge nella diagnostica.
- **Il proxy risolto con SRV ha dei candidati di riserva**, e il motore passa al successivo se il primo non risponde.
- **Le sezioni del pannello si possono bloccare** con un criterio dell'ente o di postazione (`ConfigurationPolicy`), e c'è un **pacchetto di configurazione** con revisione. Nel riferimento l'unico strumento è il file `.ini`.
---

## 6. Valutazione delle funzioni mancanti

Ogni scheda riporta il valore per il posto operatore, la fattibilità con SIPSorcery 10.0.17, i rischi, lo sforzo e la raccomandazione.

**Le stime sono indicative.** Comprendono codice, prove automatiche, testi del pannello accessibili, voce nella ricerca delle impostazioni (`RicercaImpostazioni`), guida (`HelpBook`) e collocazione nel criterio di blocco. Piccolo vuol dire fino a un giorno, medio da due a quattro giorni.

**Un vincolo vale per tutte:** nessuna funzione nuova cambia il comportamento di una postazione già installata a un aggiornamento. È lo stesso principio che il codice applica a SRTP, ICE e STUN. Ogni campo nuovo nasce spento o vuoto, e un record nuovo con valore predefinito non richiede di cambiare `SchemaVersion`.

**Tasti di accesso.** Nella scheda Account SIP sono rimaste libere solo J, K, W e Y (commento in `SettingsWindow.xaml` vicino alla casella ICE). I campi nuovi vanno quindi nella sezione Avanzate, senza tasto di accesso, e si raggiungono con la ricerca Alt+Z. Per lo stesso motivo nessun campo nuovo deve stare prima del selettore dell'account.

### 6.1 Da fare

#### A. Regole di composizione per account: prefisso e piano di numerazione

*Campi del riferimento 9 e 10.*

**A cosa serve.** La rubrica di un ente contiene numeri in tutte le forme: `+39 06 1234567`, `0039…`, `06…`, `349…`. Molti centralini vogliono lo `0` davanti per prendere la linea esterna, e alcuni non accettano il `+`. Oggi il centralinista deve ricordarsi di aggiungerlo, e da un contatto della rubrica non può farlo. La regola cambia da ente a ente, quindi sta nell'account, come il numero della segreteria.

**Il punto che conta di più per un ente pubblico** è la seconda metà del piano di numerazione del riferimento: **i numeri che non corrispondono a nessuna regola si bloccano**. Con il criterio di blocco di BlindPhone, l'ente può impedire dalla postazione le numerazioni a sovrapprezzo (`89x`, `199`, `144`, `166`) e le internazionali. All'operatore si dice subito, a voce, perché la chiamata non parte, invece di fargli sentire un rifiuto generico del centralino. Va detto all'ente che questa protezione si aggiunge a quella del centralino e non la sostituisce, perché il centralino resta l'unico punto da cui non si passa.

**Proposta.** Non copiare la sintassi del riferimento (`<0:+39>`, `[2-9]xx.`): una persona che lavora con lo screen reader non la detta e non la rilegge. Meglio tre campi semplici:
- **Prefisso per la linea esterna**, per esempio `0`. Si aggiunge solo ai numeri che `CallSettings.MaxInternalNumberLength` già classifica come esterni.
- **Come comporre il `+39`**: lasciarlo, toglierlo, oppure sostituirlo con il prefisso.
- **Numeri vietati**, uno per riga, come prefissi: `899`, `199`, `00`.

Per chi ha bisogno di più regole si può aggiungere in seguito un elenco di regole semplici, del tipo «comincia con… / sostituisci con…».

**Dove non si applica.** È la lezione della 3.20.5 del riferimento, che ha dovuto correggerlo dopo. La regola non tocca le sottoscrizioni dello stato degli interni (`SipPresenceSource`), i codici di servizio con `*` o `#` e i numeri interni. Il numero della segreteria resta escluso quando è un codice come `*97`, che è il caso normale; uno lungo e senza asterisco si compone come un numero esterno, con la linea esterna davanti. Per la stessa ragione la deviazione compone codice e numero attaccati (`*71` seguito dal numero) senza regole: il numero va scritto come lo vuole il centralino. Per i trasferimenti verso numeri esterni sì, perché anche lì serve la linea esterna. Va controllato con `TransferOrchestrator` e con la conferma dei trasferimenti esterni.

**Cosa si sente.** L'operatore deve sentire il numero come compare in rubrica, non quello riscritto. Il numero effettivamente composto va nel registro e nella diagnostica, e su richiesta nella scheda della chiamata. In conferenza si registra quello riscritto.

**Fattibilità.** Tutta in BlindPhone. È una funzione pura in `BlindPhone.Core`, nello stile di `CallLinkParser`, che ha già la normalizzazione `+39` per i link di chiamata, quindi si collauda senza rete. Va applicata in un punto solo, prima che il motore componga l'URI.

**Rischi.** Un prefisso aggiunto a un numero che lo ha già (`00` + `0039…`). Le prove devono coprire queste combinazioni.

**Sforzo:** medio (3–4 giorni). **Priorità:** alta.

#### B. Intervallo delle porte audio

*Impostazione generale del riferimento «RTP port range».*

**A cosa serve.** Nelle reti degli enti la qualità del servizio si dà spesso con i **criteri QoS di Windows distribuiti via GPO**: marcano DSCP EF il traffico di un programma su un **intervallo di porte**. Anche le regole del firewall di postazione e di quello perimetrale si scrivono per intervallo. Oggi le porte audio di BlindPhone sono casuali, quindi l'amministratore di rete non ha niente su cui scrivere la regola.

**Fattibilità.** SIPSorcery prevede l'intervallo (`RtpSessionConfig.RtpPortRange`, tipo `PortRange`). BlindPhone lo inoltra già al canale ICE (`IceRtpChannel` in `SipIce.cs`), ma non lo imposta mai. Va passato dove si crea la sessione audio, in `AudioOnlyMediaSession` e nella costruzione della `VoIPMediaSession`.

**Dove.** È un'impostazione della **postazione**, non dell'account: le regole di rete riguardano la macchina. Va nella sezione con la porta locale, sotto il blocco «account SIP» oppure in una nuova sezione «rete» (decisione D3).

**Rischi.** Un intervallo troppo stretto finisce le porte con più chiamate e conferenze. Il pannello deve chiedere un minimo, da calcolare sulle chiamate contemporanee che BlindPhone gestisce, e dirlo a voce.

**Sforzo:** piccolo (1 giorno). **Priorità:** alta.

#### C. User-Agent con nome e versione di BlindPhone

*Impostazione `userAgent` del riferimento, solo nel file.*

**Oggi.** Il centralino vede ogni postazione come `sipsorcery_v10.0.17.0`, il valore predefinito della libreria: BlindPhone non lo cambia mai. È stato verificato leggendo `SIPConstants.SipUserAgentVersionString` nella libreria in uso. Nei registri del centralino e nell'elenco degli interni registrati (Yeastar, 3CX e Asterisk lo mostrano) l'assistenza non distingue BlindPhone da qualsiasi altro programma costruito sulla stessa libreria, e non vede quale versione gira sulla postazione.

**Proposta.** `BlindPhone/1.0.25.3` per impostazione predefinita, con un campo nel file per sostituirlo, come fa il riferimento. Il campo non va nel pannello: serve all'amministratore che deve superare un filtro del centralino, non all'operatore.

**Fattibilità.** `SIPConstants.SipUserAgentVersionString` è una proprietà statica scrivibile: basta una riga all'avvio, prima di creare il trasporto.

**Rischi.** Questo cambia una cosa che il centralino vede, ed è l'unica eccezione al vincolo detto all'inizio di §6. Prima del rilascio va controllato che nessun centralino di riferimento abbia regole sul valore attuale (§10, voce V1).

**Sforzo:** piccolo (mezza giornata). **Priorità:** alta.

#### D. Porta locale e durata della registrazione nel pannello

*Campi del riferimento 16 e 21.*

**Oggi.** Il motore usa già tutti e due i valori (`SipSettings.LocalPort`, `SipSettings.RegistrationExpiry`, passati in `App.BuildAccountOptions`). Però si cambiano solo scrivendo in `settings.json` o con un pacchetto di configurazione.

**A cosa serve.** Una porta fissa serve quando il centralino o il firewall accettano gli interni solo da una porta, e quando sulla stessa macchina gira un altro telefono software sulla 5060. La durata della registrazione serve con i centralini e gli operatori che impongono un minimo o un massimo: oggi quel caso si risolve solo con l'intervento dell'assistenza sul file.

**Proposta.** Due campi numerici nelle Avanzate, con limiti come per il segnale di mantenimento. Per la registrazione, da 60 a 3600 secondi.

**Rischi.** Due account sulla stessa porta fissa. Il pannello deve segnalarlo.

**Sforzo:** piccolo (1 giorno). **Priorità:** media.

#### E. Filtro delle chiamate entranti

*Impostazione «Deny incoming» del riferimento.*

**Oggi.** Il motore ascolta su tutte le schede di rete (`IPAddress.Any`) e tratta come chiamata ogni INVITE iniziale che arriva sulla porta, qualunque sia il mittente. Gli INVITE che non vengono dal centralino sono tipicamente gli scanner SIP che percorrono Internet. Danno le **chiamate fantasma**: squilli di notte da «100» o da numeri senza senso. Su una postazione in sede dietro il firewall dell'ente il rischio è basso. Da casa, con un router che apre le porte da solo (UPnP) o con un inoltro di porta lasciato da qualcuno, il rischio è concreto. Al centralinista una chiamata fantasma costa una risposta a vuoto e un annuncio che lo interrompe.

**Proposta.** Una casella «Accetta chiamate solo dal centralino». Accesa, un INVITE che non viene dall'indirizzo del registrar o da uno dei candidati del proxy si rifiuta con `403` prima che la chiamata esista. Non squilla nulla, non si annuncia nulla, e resta una riga nel registro. È lo stesso schema che il motore usa per la pausa (`RejectWhilePausedAsync`). In aggiunta, come l'opzione «user» del riferimento, si può verificare che la Request-URI sia rivolta all'interno dell'account.

**Rischi.** Un centralino in alta affidabilità o in cluster manda le chiamate da un indirizzo diverso da quello che riceve la registrazione. Per questo il filtro deve accettare tutti gli indirizzi risolti per dominio, registrar e proxy, e nasce **spento** (decisione D5).

**Sforzo:** piccolo-medio (2 giorni). **Priorità:** media.

### 6.2 Da decidere dopo una prova sul centralino

#### F. Metodo di invio dei toni (DTMF)

**Oggi.** Si manda solo RFC 4733, cioè gli eventi `telephone-event` che SIPSorcery genera con `SendDtmf`. Non c'è l'invio in banda, cioè i toni mescolati alla voce, e non c'è SIP INFO.

**A cosa serve.** Il centralinista naviga i risponditori automatici degli altri enti, inserisce codici di prenotazione, interagisce con i servizi del gestore. Se una destinazione non riconosce RFC 4733, l'operatore preme i tasti e non succede niente, senza alcun segnale. È una delle situazioni più frustranti per chi non vede lo schermo.

**Fattibilità.**
- **In banda:** fattibile con il motore audio che BlindPhone ha già. Va generata la coppia di frequenze per 100 ms nel flusso in uscita. Con G.729 i toni in banda si deformano, quindi l'opzione vale solo con G.711 o G.722.
- **SIP INFO** (`application/dtmf-relay`): richiede una richiesta dentro il dialogo. Che `SIPUserAgent` lo consenta senza passare dalle sue parti interne è **[DA VERIFICARE]**.
- **Automatico**, come nel riferimento: RFC 4733 se la controparte dichiara `telephone-event` nella descrizione di sessione, altrimenti in banda. Cosa faccia oggi BlindPhone quando la controparte non lo dichiara è **[DA VERIFICARE]** (§10, V3).

**Priorità:** media, **se** ci sono segnalazioni di tasti non riconosciuti; altrimenti bassa. **Sforzo:** medio (3 giorni per automatico più in banda; SIP INFO dopo la verifica).

**Decisione D8:** automatico con ripiego in banda subito, nel lotto 1; SIP INFO nel lotto 4.

#### G. Deviazione della postazione

*Il trasferimento automatico dell'account del riferimento nel 2016, oggi «Call Forwarding».*

**A cosa serve.** Quando il centralinista si allontana, le chiamate vanno a un collega invece di essere rifiutate. Oggi la pausa le rifiuta, e il centralino le manda dove il suo instradamento prevede.

**Tre strade, in ordine di preferenza:**
1. **Sul centralino.** È la strada giusta, perché la deviazione resta attiva anche a postazione spenta. BlindPhone la attiverebbe componendo il codice di servizio del centralino, configurato nell'account come il numero della segreteria. I codici di Yeastar per inoltro immediato, su occupato e su mancata risposta sono **[DA VERIFICARE]** (§10, V4).
2. **Con l'API Yeastar**, dove il collegamento è attivo. Se l'API consenta di cambiare l'inoltro di un interno è **[DA VERIFICARE]**.
3. **Dalla postazione**, rispondendo `302 Moved Temporarily` con il collega come destinazione. È il modo standard e non apre il microfono. Però funziona solo se il centralino segue il rinvio, e molti lo ignorano o lo vietano. Il riferimento nel 2016 faceva peggio: rispondeva e poi trasferiva, quindi la chiamata risultava presa dalla postazione.

**Rischi.** Una deviazione dimenticata manda le chiamate dell'ente a una persona che non lo sa. Serve un annuncio a ogni avvio e a ogni ritorno dalla pausa finché resta attiva, e uno stato leggibile nella barra.

**Priorità:** media. **Sforzo:** medio (2–3 giorni per la strada 1, compreso un tasto rapido da aggiungere alla scheda dei tasti).

#### H. Passaggio automatico a TCP per i messaggi grandi

*Trasporto «UDP+TCP» del riferimento.*

**Perché c'entra con BlindPhone.** Con ICE acceso la postazione annuncia gli indirizzi di **tutte** le sue schede: rete cablata, Wi-Fi, VPN, adattatori virtuali. L'INVITE può superare i circa 1300 byte oltre i quali la RFC 3261 (§18.1.1) chiede di passare a TCP. Su UDP un messaggio più grande si spezza in frammenti IP, e diversi concentratori VPN e router domestici scartano i frammenti. Il risultato è una chiamata uscente che non parte, e solo da casa. La guida del riferimento lo segnala proprio nella nota su ICE.

**Fattibilità.** Va aperto un canale TCP accanto a quello UDP, e il messaggio va mandato sull'uno o sull'altro secondo la dimensione. SIPSorcery sceglie il canale dal trasporto dell'URI, quindi la regola va scritta in BlindPhone.

**Prima di decidere,** va misurata la dimensione degli INVITE con ICE acceso su una postazione con VPN (§10, V5). Se resta sotto la soglia, la funzione non serve.

**Priorità:** bassa-media. **Sforzo:** medio (3 giorni).

#### Altre voci di questo gruppo, con una riga ciascuna

- **Indirizzo pubblico manuale o scheda di rete da usare** (campo 15). Copre il caso in cui l'ente vieta STUN e ICE non basta. Va prima sentito l'ente su un caso reale. Bassa priorità, sforzo piccolo.
- **Riscrittura dell'indirizzo** (campo 19). Va contro una scelta documentata del codice (`SignallingNat`): l'indirizzo della segnalazione non dice niente di quello dell'audio, quindi non si riscrive la descrizione di sessione su quella base. Si potrebbe limitare al solo Contact, opzionale. Bassa priorità.
- **Timer di sessione** (campo 20). Non serve un'impostazione, perché SIPSorcery non li implementa. Serve una **prova**: una chiamata di oltre 35 minuti su ciascun centralino di riferimento. Un centralino che rinnova la sessione con re-INVITE o UPDATE deve ricevere una risposta, altrimenti abbatte la chiamata allo scadere (§10, V2).

### 6.3 Sconsigliate

| Funzione | Perché no, oggi |
|---|---|
| **Numero nascosto** (campo 11) | Va nella direzione opposta al «numero presentato in uscita», che esiste perché chi riceve la chiamata dell'ente sappia chi chiama e richiami il numero giusto. Se un ente deve chiamare in anonimo, lo fa meglio con un prefisso del centralino, e il prefisso lo copre la proposta A. Con un centralino che non lo consente, le chiamate fallirebbero |
| **DTLS-SRTP** (campo 13) | I centralini di riferimento (Yeastar, 3CX, Cisco) cifrano la voce con SRTP e chiavi nella descrizione di sessione. DTLS-SRTP serve a WebRTC. Il commento in `SipTelephonyEngine` arriva alla stessa conclusione |
| **Pubblicazione della presenza** (campo 17) | I centralini di riferimento ricavano lo stato degli interni dalle chiamate in corso, e lo fanno da soli, senza PUBLISH dagli apparecchi. La pausa di BlindPhone già rifiuta le chiamate, e lo stato dell'agente passa dall'API Yeastar |
| **Catena di proxy, `;hide`** (campo 3) | Non c'è un caso d'uso in nessuna delle installazioni descritte nei documenti di integrazione |
| **Account locale senza centralino** | Il posto operatore lavora sempre attraverso un centralino. Una postazione che accetta chiamate dirette per indirizzo IP è un ingresso in più, non un servizio |
| **Risposta automatica** | Apre il microfono senza un gesto dell'operatore. Per chi non vede lo schermo una chiamata già in corso senza averla presa è disorientante, e per l'ente è un rischio per la riservatezza. Se servisse l'interfono: solo su intestazione del centralino, spenta di partenza, con annuncio e microfono muto, come progetto a parte |
| **Trasferimento con codici di servizio** | Il trasferimento con REFER, cieco e con consultazione, funziona sui centralini di riferimento ed è collaudato. I codici del centralino ne farebbero una seconda strada da mantenere |

---

## 7. Scoperte collaterali nel codice di BlindPhone

Sono emerse leggendo il codice per il confronto. Non sono funzioni del riferimento, ma vanno decise.

1. **Il registrar di riserva non esiste, anche se è dichiarato.** `SipAccountOptions.BackupRegistrar` (`src/BlindPhone.Telephony/SipAccountOptions.cs`, riga 112) dice «usato in caso di fallimento del primario». Però non c'è in `SipSettings`, non viene passato da `App.BuildAccountOptions` e il motore non lo legge mai. Chi legge il codice o la documentazione generata pensa che il ripiego ci sia. Il riferimento non ha un registrar di riserva, quindi non è una funzione mancante rispetto al riferimento. **Decisione D7: si realizza.** I punti di progetto sono in §7.1.

### 7.1 Il registrar di riserva: punti di progetto

- **La password non lo raggiunge da sola, ed è giusto così.** Il deposito protetto consegna la password solo al server per cui è stata inserita (`SecretStore.GetForHost`, legato a `EffectiveRegistrar`). Il registrar di riserva è un altro server, quindi un altro destinatario. Quando lo si scrive nel pannello, la password va confermata anche per lui: va legata a tutti e due gli indirizzi, con il gesto esplicito dell'operatore o il pacchetto dell'amministratore. Allargare la regola in silenzio riaprirebbe proprio il caso che `GetForHost` chiude, cioè un indirizzo cambiato in un file che riceve la password.
- **Quando passare alla riserva.** Dopo un numero fissato di tentativi falliti per mancata risposta o per errore del server (5xx). Non dopo un `401` o un `403`: con credenziali sbagliate il secondo server rifiuterebbe allo stesso modo, e il passaggio nasconderebbe il vero guasto.
- **Quando tornare al primario.** Il primario va riprovato a intervalli mentre si è sulla riserva, e si torna appena risponde. Altrimenti, dopo un guasto di pochi minuti, la postazione resta per giorni sul server che l'ente considera di emergenza.
- **Cosa si sente.** Un annuncio al passaggio, «registrato sul server di riserva», e uno al ritorno. Lo stato va scritto nella barra e nella diagnostica, che oggi riporta già il proxy in uso con i suoi candidati.
- **Cosa segue la registrazione.** Le sottoscrizioni della segreteria e dello stato degli interni, e il sondaggio di raggiungibilità, devono andare verso il server attivo. Il filtro delle chiamate entranti (§6.1 E) deve accettare anche gli indirizzi della riserva, ed è per questo che i due stanno nello stesso lotto.
- **Rapporto con il proxy in uscita.** Se c'è un proxy in uscita, la registrazione passa da lì e il ripiego sui suoi candidati SRV esiste già. Il registrar di riserva serve quando non c'è proxy, o quando il guasto è del registrar e non del proxy.
- **Sforzo:** medio (2–3 giorni), più la prova V8 (§10).
2. **User-Agent `sipsorcery_v10.0.17.0`**: vedi §6.1 C.
3. **Porta locale e durata della registrazione solo da file**: vedi §6.1 D.
4. **La password si può rileggere in chiaro** («Mostra la password per verificarla»). Il riferimento ha tolto questa possibilità per gli account già salvati nella 3.20.6. Per chi lavora con lo screen reader la verifica carattere per carattere ha un valore reale, e la casella va tenuta. Va però controllato che sia disattivata quando la sezione «account SIP» è bloccata dal criterio **[DA VERIFICARE]**, altrimenti un operatore può leggere una password che l'ente gli ha distribuito senza fargliela conoscere.

---

## 8. Piano proposto

I lotti sono indipendenti e si possono rilasciare uno alla volta.

| Lotto | Contenuto | Sforzo | Prerequisiti |
|---|---|---|---|
| **1. Piccoli e sicuri, più i toni** | C (User-Agent `BlindPhone/versione`, sostituibile solo dal file); D (porta locale e durata della registrazione nel pannello); B (intervallo delle porte audio); porta locale e porte audio nella nuova sezione «rete» del pannello e del criterio; F (DTMF automatico: RFC 4733 se la controparte dichiara `telephone-event`, altrimenti in banda) | 6 giorni circa | V1 per lo User-Agent; V3 per controllare il caso in banda |
| **2. Composizione** | A (prefisso della linea esterna, `+39`, numeri vietati: tre campi semplici) | 3–4 giorni | — |
| **3. Registrazione e ingresso** | Registrar di riserva (§7.1); E (filtro delle chiamate entranti, spento di partenza, che accetta anche gli indirizzi della riserva) | 4–5 giorni | V6, V8 |
| **4. Dopo la prova** | Invio dei toni con SIP INFO; G (deviazione con il codice del centralino); H (UDP+TCP). Ciascuna solo se la verifica la giustifica | 1–3 giorni ciascuna | V3, V4, V5 |

Ogni lotto porta con sé:
- prove automatiche in `tests/BlindPhone.Core.Tests` per le regole pure, in `tests/BlindPhone.Windows.Tests` per pannello e persistenza;
- la voce in `RicercaImpostazioni`;
- la pagina della guida;
- la collocazione nel criterio di blocco;
- la verifica con NVDA che ogni campo nuovo abbia nome e testo di aiuto pronunciati una volta sola.

---

## 9. Decisioni da prendere

Prese il 28 novembre 2026.

| # | Decisione | Proposta | **Deciso** |
|---|---|---|---|
| D1 | Quali lotti fare, e in che ordine | 1, 2, 3; il 4 dopo le verifiche | **Come proposto** |
| D2 | Regole di composizione: i tre campi semplici di §6.1 A, oppure la sintassi completa del riferimento | Tre campi semplici; le regole libere in seguito, se servono | **Come proposto** |
| D3 | Intervallo delle porte audio e porta locale: sotto il blocco «account SIP» o in una nuova sezione «rete» | Nuova sezione «rete», bloccabile a parte: chi governa la rete non è chi assegna gli interni | **Come proposto** |
| D4 | User-Agent: solo `BlindPhone/versione`, o anche il campo nel file per sostituirlo | Tutti e due, il campo solo nel file | **Come proposto** |
| D5 | Filtro delle chiamate entranti: spento di partenza (nessun cambiamento all'aggiornamento) o acceso (più sicuro, rischio con i centralini in cluster) | Spento, con raccomandazione nella guida di accenderlo da casa | **Come proposto** |
| D6 | Deviazione: solo con il codice del centralino, o anche con il `302` dalla postazione | Solo codice del centralino, finché V4 non dice altro | **Come proposto** |
| D7 | Registrar di riserva: realizzarlo o togliere la proprietà | Toglierla ora; realizzarlo solo se un ente ha due registrar | **Diverso: si realizza.** Lotto 3, insieme al filtro delle chiamate entranti; progetto in §7.1 |
| D8 | Metodo DTMF: farlo subito o solo se arrivano segnalazioni | Solo con una segnalazione o con l'esito di V3 | **Diverso: subito, nel lotto 1.** Automatico con ripiego in banda; SIP INFO resta nel lotto 4, dopo la verifica sulla libreria |

**Conseguenze delle due scelte diverse dalla proposta:**
- **D8, toni in banda.** Con G.729, che è il primo codec dell'ordine predefinito, i toni mescolati alla voce si deformano e un risponditore può non riconoscerli. Quando la controparte non dichiara `telephone-event` e il codec negoziato è G.729, il ripiego in banda va comunque tentato, ma lo si scrive nel registro, perché è la prima cosa che l'assistenza deve vedere davanti a «i tasti non funzionano».
- **D7, registrar di riserva.** Va deciso come legare la password al secondo server (§7.1, primo punto). È l'unica parte del lotto 3 che tocca il deposito protetto.

---

## 10. Verifiche sul centralino prima dello sviluppo

| # | Cosa verificare | Su | Perché |
|---|---|---|---|
| V1 | Che nessuna regola del centralino (elenchi di apparati ammessi, autoprovisioning, filtri) si basi sullo User-Agent attuale `sipsorcery_v…` | Yeastar, 3CX, Cisco | Lo User-Agent nuovo non deve far perdere la registrazione |
| V2 | Una chiamata di oltre 35 minuti, entrante e uscente, con i timer di sessione del centralino al valore predefinito | Ciascun centralino di riferimento | SIPSorcery non implementa la RFC 4028 |
| V3 | Cosa succede ai tasti verso una destinazione che **non** dichiara `telephone-event`, e se `SIPUserAgent` consente un INFO nel dialogo | Una linea esterna verso un risponditore automatico | Metodo DTMF |
| V4 | I codici di servizio per inoltro immediato, su occupato e su mancata risposta, e la loro cancellazione; se l'API consente di cambiare l'inoltro; se il centralino segue un `302` | Yeastar P-Series | Deviazione della postazione |
| V5 | La dimensione in byte dell'INVITE con ICE acceso, su una postazione con VPN e Wi-Fi | Postazione di lavoro agile | UDP+TCP |
| V6 | Da quali indirizzi arrivano gli INVITE entranti rispetto a quello del registrar, anche in alta affidabilità | Yeastar, 3CX | Filtro delle chiamate entranti |
| V7 | Se la risoluzione SRV si applica anche al registrar e non solo al proxy in uscita | Registro di una postazione con dominio senza porta | Completezza rispetto all'opzione DNS SRV del riferimento |
| V8 | Se l'ente ha davvero un secondo registrar, con quale indirizzo, e se accetta la stessa utenza e la stessa password; come si comporta il primario quando torna in servizio con la postazione ancora registrata sulla riserva | Installazione con due server, o con un centralino in alta affidabilità | Registrar di riserva (D7) |

---

## 11. Esito delle prove V1 e V3 e stato dello sviluppo

### 11.1 Prova V1: User-Agent

**In laboratorio: superata.** Il valore della libreria, letto da `SIPConstants.SipUserAgentVersionString`, è `sipsorcery_v10.0.17.0`. Assegnato un valore nuovo prima di creare il trasporto, l'INVITE che arriva davvero alla controparte lo porta. La stessa verifica sta nelle prove automatiche: `MotoreSulCentralinoFintoTests.IlCentralinoVedeLoUserAgentDiBlindPhone` la ripete sul REGISTER, con il motore vero contro un finto centralino.

**Sul centralino reale: da fare.** Non l'ho eseguita di proposito. Un User-Agent nuovo potrebbe far scattare un blocco automatico dell'indirizzo, se il centralino ha un elenco di apparati ammessi o una difesa contro gli scanner: è proprio il rischio che V1 deve escludere, e va provato da chi può sbloccare l'indirizzo. Nei registri della postazione e nei documenti di integrazione non risulta nessuna regola basata sullo User-Agent. Se la registrazione non riesce, il valore di prima si rimette senza ricompilare, nel file di configurazione: `"network": { "userAgent": "sipsorcery_v10.0.17.0" }`.

Il valore predefinito è `BlindPhone/1.0.25.3-beta`. La versione informativa contiene uno spazio, «1.0.25.3 beta», e per la RFC 3261 uno spazio nell'intestazione separa due prodotti: diventa un trattino.

### 11.2 Prova V3: toni dei tasti

**Superata in laboratorio**, con due agenti SIP su loopback, la sessione audio vera di BlindPhone e una controparte che risponde a mano con la descrizione di sessione voluta:

| Controparte | Tipo usato da BlindPhone | Pacchetti arrivati | Esito |
|---|---|---|---|
| Senza `telephone-event` | 101, non negoziato | 7 eventi sul tipo 101 | **tono perso**: chi non dichiara gli eventi non li legge |
| `telephone-event` sul tipo 96 | 96 | 7 eventi sul tipo 96 | corretto |
| `telephone-event` sul tipo 101 | 101 | 7 eventi sul tipo 101 | corretto |

Il ripiego in banda quindi serve davvero. Il metodo automatico cambia comportamento solo nella prima riga.

**SIP INFO è fattibile.** `SIPDialogue.GetInDialogRequest` costruisce la richiesta nel dialogo con il numero di sequenza giusto, e la si manda con `SIPNonInviteTransaction`, come già fanno i messaggi istantanei.

**Limiti dei toni in banda.** Con il microfono silenziato non partono, perché il silenziamento ferma la cattura che li porta: in quel caso parte l'evento RFC 4733. Con G.729 si deformano. Il registro lo segnala una volta per chiamata.

### 11.3 Che cosa è stato realizzato

| Lotto | Contenuto | Dove |
|---|---|---|
| 1 | User-Agent `BlindPhone/versione`, sostituibile solo dal file; scheda **Rete** con porta SIP e intervallo delle porte audio, sezione `Network` del criterio, che segue il blocco degli account; durata della registrazione nel pannello; toni automatici con ripiego in banda | `NetworkSettings`, `SipAccountOptions`, `SipTelephonyEngine`, `DtmfMethod.cs`, scheda Rete |
| 2 | Prefisso della linea esterna, numeri con il più, numeri vietati; il divieto si dice a voce prima di comporre o trasferire, e il numero resta nel campo | `DialingRules.cs`, `CallSessionManager`, `TransferOrchestrator`, `MainWindow` |
| 3 | Server di riserva, con la password autorizzata dal pannello per il suo indirizzo, passaggio dopo 2 tentativi falliti e ritorno quando un OPTIONS al principale riceve risposta; filtro delle chiamate entranti, spento di partenza | `SipTelephonyEngine`, `SipSettings.BackupPasswordKey`, `SettingsWindow` |
| 4 | Toni con SIP INFO e ripiego sugli eventi; deviazione con i codici del centralino, tasto senza combinazione predefinita e promemoria all'avvio e a fine pausa; trasporto UDP+TCP, con le chiamate che passano a TCP quando l'invito stimato supera 1300 byte | `SipTelephonyEngine`, `HotkeyCommand.ToggleCallForwarding`, `MainWindow` |

La guida in linea (`HelpBook`, capitolo delle impostazioni) e la scheda dei tasti rapidi sono aggiornate.

**Che cosa resta a carico delle prove sul centralino:**
- V2: le chiamate lunghe, perché i timer di sessione non sono stati toccati.
- V4: i codici di servizio della deviazione, che BlindPhone non conosce e non indovina.
- V5: la dimensione reale degli inviti con ICE e VPN.
- V6 e V8: indirizzi del centralino e comportamento del server di riserva.
- V7: la risoluzione SRV del registrar.

Il passaggio alla riserva in particolare è provato solo nei pezzi: legame della password, condizioni, stato annunciato. Non c'è una prova automatica del passaggio intero, perché la libreria dichiara il guasto temporaneo solo dopo tre tentativi con i suoi tempi, e una prova così durerebbe minuti.

### 11.4 Prove automatiche

- `BlindPhone.Core.Tests`: **1835 su 1835**. Le nuove sono in `ToniDeiTastiTests`, dove i toni in banda si riconoscono con l'algoritmo di Goertzel, in `RegoleDiComposizioneTests` e in `SezioneReteERiservaTests`.
- `BlindPhone.Windows.Tests`: **1016 su 1016**, cinque giri completi di fila. Le nuove sono `ImpostazioniAnalisiAccountSipTests` e `MotoreSulCentralinoFintoTests`. Le seconde avviano il motore vero contro un finto centralino su loopback: User-Agent, prefisso nell'INVITE, numero vietato, filtro con lo «scanner» su `127.0.0.2`.
- **Le prove sul motore vero girano da sole** (raccolta `MotoreVeroCollection`, senza parallelismo). In parallelo facevano sforare due prove a tempo già esistenti, il server STUN muto di `LavoroAgileTests` e la connessione di `CanaleIceTests`: una volta su tre giri, mai senza di loro.
- È stata aggiornata una prova esistente, `ImpostazioniRaggruppateTests.LeSchedeSonoNellOrdineDeiGruppi`, perché la scheda Rete sta dopo Account SIP.

### 11.5 Compilazione di debug

`artifacts/debug-account-sip-win-x64/`, con lo zip accanto: Debug, autonoma, win-x64, versione 1.0.25.3. Dentro c'è un `LEGGIMI.md` con le prove da fare sul centralino. Non è firmata, e non va distribuita come aggiornamento.
