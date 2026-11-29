# BlindPhone — Le chiamate uscenti sulla linea VoIP TIM

**Perché sulla linea TIM la chiamata uscente resta senza tono di libero e l'interlocutore sente un suono metallico, mentre con Yeastar e sulle chiamate entranti tutto funziona**

| | |
|---|---|
| **Versione** | 1.2, 29 novembre 2026. La 1.0 era la sola lettura del codice; la 1.1 aggiunge l'esito della prova con il registro al livello più dettagliato (§2); questa registra lo sviluppo di D1 e D4 (§9) |
| **Ambito** | Come BlindPhone e la libreria SIP trattano una chiamata entrante e una uscente, che cosa cambia fra le due e perché la differenza si vede sulla linea TIM e non con Yeastar |
| **Sintomi segnalati** | Su un account collegato alla numerazione VoIP TIM: in uscita non si sente il tono di libero; quando l'interlocutore risponde non sente la voce dell'operatore ma un suono metallico. In entrata l'interlocutore sente l'operatore. Con Yeastar entrambe le direzioni funzionano |
| **Come è collegata la linea TIM** | La postazione **non parla con la rete TIM**: è registrata come telefono IP sul FRITZ!Box 7590 di casa (FRITZ!OS 8.25), ed è il FRITZ!Box che porta la linea TIM. La controparte SIP di BlindPhone è quindi il FRITZ!Box |
| **Base di codice BlindPhone** | `Principale`, commit `1aeddfd` (versione 1.0.26): `SipTelephonyEngine`, `AudioOnlyMediaSession`, `SipAudioEndPoint`, `CallSessionManager`. L'analisi è stata fatta senza toccare il codice; le correzioni approvate dopo sono descritte al §9 |
| **Libreria SIP** | SIPSorcery 10.0.17, letta decompilando il pacchetto installato: `SIPUserAgent`, `SIPClientUserAgent`, `RTPSession`, `MediaStream`, `AudioStream`, `VoIPMediaSession`, `RtpIceChannel` |
| **Dati** | Registro `blindphone-20261129.log`, chiamata uscente delle 20:09:17 verso un cellulare, 6,9 secondi, con i messaggi SIP interi. Più due errori dello stesso tipo alle 19:46 e alle 20:08, registrati quando il livello era «Solo errori» |
| **Stato delle decisioni** | D1 e D4 approvate, sviluppate e provate sul FRITZ!Box con esito positivo (§9); D2, D3 e D5 non fatte (§7) |

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Che cosa dice la traccia della prova](#2-che-cosa-dice-la-traccia-della-prova)
3. [La chiamata entrante e quella uscente, passo per passo](#3-la-chiamata-entrante-e-quella-uscente-passo-per-passo)
4. [I due difetti](#4-i-due-difetti)
5. [Perché con Yeastar e in entrata funziona](#5-perché-con-yeastar-e-in-entrata-funziona)
6. [Il rimedio immediato, senza toccare il codice](#6-il-rimedio-immediato-senza-toccare-il-codice)
7. [Decisioni da prendere](#7-decisioni-da-prendere)
8. [Verifiche rimaste](#8-verifiche-rimaste)
9. [Che cosa è stato sviluppato](#9-che-cosa-è-stato-sviluppato)

---

## 1. Sintesi

**Entrata e uscita non sono la stessa operazione vista da due lati.** In entrata BlindPhone risponde a un'offerta: negozia una volta sola e avvia l'audio una volta sola. In uscita fa l'offerta, e il FRITZ!Box risponde **due volte** con due descrizioni di sessione diverse:

| Risposta | Codec accettati | Perché |
|---|---|---|
| `183 Session Progress`, mentre squilla | G.722, G.729, G.711 A-law | Durante lo squillo il FRITZ!Box manda il tono di libero in G.722 |
| `200 OK`, alla risposta | G.729, G.711 A-law | La linea TIM verso il cellulare non porta il G.722 |

La libreria SIP tratta ciascuna delle due come una risposta completa: avvia l'audio al `183` in G.722 e lo rinegozia al `200` in G.729. Questo cambio di codec a metà chiamata fa scattare due difetti, entrambi confermati dalla traccia:

| Sintomo | Causa | Prova nella traccia |
|---|---|---|
| **Niente tono di libero** | Il tono del FRITZ!Box arriva in G.722 a 16 kHz mentre BlindPhone sta aprendo la cuffia, che parte predisposta per 8 kHz. Il primo pacchetto fa riaprire la cuffia da un secondo thread mentre il primo la sta ancora aprendo: le due aperture si pestano i piedi e la riproduzione dello squillo resta muta (§4.1) | Alle 20:09:17.370 arriva il primo pacchetto, payload 9 (G.722). Alle .378 «Riproduzione avviata», alle .382 «Avvio della riproduzione audio non riuscito», `ObjectDisposedException` dentro `WasapiOut.Init`. Lo stesso errore alle 19:46 e alle 20:08 |
| **Suono metallico al posto della voce** | Il tipo di payload dei pacchetti inviati viene fissato al primo pacchetto, durante il `183` (G.722, payload 9), e non cambia più. Al `200 OK` il codificatore passa al G.729. Da lì BlindPhone manda G.729 etichettato come G.722, e il FRITZ!Box lo decodifica come G.722: rumore metallico, nessuna voce (§4.2) | Le statistiche che il FRITZ!Box allega al `BYE` (`X-RTP-Stat`) dicono `EN=G729,G722;DE=G722`: ha **trasmesso** in G.722 e poi in G.729, ma ha **decodificato** tutto in G.722. Ha ricevuto 552 pacchetti, esattamente quelli inviati da BlindPhone |

Dopo la risposta l'operatore sente l'interlocutore: alla seconda rinegoziazione la cuffia viene riaperta da un thread solo, e i contatori dicono «Verso dell'audio in entrambe le direzioni», 2,4 % di silenzio inserito.

La 1.0 di questa analisi proponeva tre ipotesi per il tono mancante. La traccia ne esclude due:
- la rete che dichiara l'audio anticipato senza mandarlo: il FRITZ!Box lo manda;
- l'indirizzo privato che non si raggiunge: il FRITZ!Box sta nella stessa rete e i pacchetti arrivano.

La causa è la terza, l'avvio della cuffia in concorrenza. Anche ICE è escluso: il FRITZ!Box risponde senza, e l'agente si ferma senza conseguenze.

---

## 2. Che cosa dice la traccia della prova

Chiamata uscente delle 20:09:17, account «casa» registrato sul FRITZ!Box come `interno2`. ICE acceso, codec offerti nell'ordine G.722, G.729, G.711 A-law, G.711 µ-law.

| Ora | Evento | Che cosa significa |
|---|---|---|
| 17.265 | `INVITE` con `m=audio 63150 RTP/AVP 9 18 8 0 101`, `Supported: … 100rel` | Offerta nell'ordine dell'account |
| 17.345 | `183 Session Progress` con `m=audio 7080 RTP/AVP 9 18 8 101` | Il FRITZ!Box accetta tre codec. È un `183` normale, non affidabile: nessun `Require: 100rel` |
| 17.345 | «Codec di trasmissione negoziato: G722 a 16000 Hz» | La libreria sceglie il primo della preferenza di BlindPhone fra quelli accettati, e avvia l'audio subito |
| 17.367 | «Cattura avviata … convertiti a 16000 Hz» | Microfono aperto. `StartAudio` passa ad aprire la cuffia |
| 17.370 | «Formato di ricezione riallineato: la segnalazione diceva PCMU a 8000 Hz, i pacchetti sono G722 a 16000 Hz» | Il primo pacchetto del tono è arrivato, da un altro thread, e la frequenza cambia: `SetAudioSinkFormat` chiama `RestartRender` |
| 17.378 | «Riproduzione avviata … G722 a 16000 Hz» | Una delle due aperture arriva in fondo |
| 17.382 | «Avvio della riproduzione audio non riuscito», `ObjectDisposedException` in `WasapiOut.Init` | L'altra trova il proprio dispositivo già smontato dalla prima |
| 17.383 | «tono di libero fornito dalla rete, non se ne genera un altro» | Giusto, perché il tono arriva davvero. Ma la cuffia non lo riproduce |
| 21.681 | `200 OK` con `m=audio 7080 RTP/AVP 18 8 101` | Alla risposta il G.722 sparisce |
| 21.681 | «Codec di trasmissione negoziato: G729 a 8000 Hz» | Il codificatore passa al G.729. Il tipo di payload dei pacchetti resta 9 |
| 21.723–.735 | Ricezione riallineata a G.729, «Riproduzione avviata … G729», «Cattura avviata … 8000 Hz» | Riaperture una alla volta, nessun errore: l'operatore sente l'interlocutore |
| 28.554 | `BYE` dal FRITZ!Box, `Q.850 cause=16`, `X-RTP-Stat: … PR=552 … EN=G729,G722;DE=G722` | Chiusura normale dopo sei secondi. Il FRITZ!Box ha decodificato in G.722 tutti i 552 pacchetti ricevuti |

---

## 3. La chiamata entrante e quella uscente, passo per passo

**In entrata** il FRITZ!Box manda l'`INVITE` con la propria offerta. `SIPUserAgent.Answer` chiama `SetRemoteDescription(offer)` **una volta sola**, e la libreria ordina i codec in comune secondo l'ordine di chi offre. La risposta, il codificatore di BlindPhone e il tipo di payload dei pacchetti partono tutti dallo stesso codec. L'audio si avvia una volta sola, dopo l'`ACK`, e quando arrivano i primi pacchetti la cuffia è già aperta o si apre per la prima volta.

**In uscita**:

1. `CreateMediaSession` ([SipTelephonyEngine.cs:3885](../src/BlindPhone.Telephony/SipTelephonyEngine.cs:3885)) offre i codec dell'account nel loro ordine.
2. `SIPUserAgent.ClientCallRingingHandler` tratta ogni risposta provvisoria con un corpo come una risposta SDP completa:
   - chiama `SetRemoteDescription(answer)`, che ordina i codec in comune **secondo la preferenza di BlindPhone** e restringe a quelli l'elenco locale;
   - chiama `MediaSession.Start()`, che apre microfono e cuffia ([SipAudioEndPoint.cs:720](../src/BlindPhone.Audio/SipAudioEndPoint.cs:720)).
3. Il primo pacchetto inviato fissa il tipo di payload: `AudioStream.SendAudio` lo calcola la prima volta, lo memorizza in `sendingFormatFound` e non lo ricalcola più.
4. `SIPUserAgent.ClientCallAnsweredHandler`, al `200 OK` con corpo, chiama di nuovo `SetRemoteDescription(answer)`. `VoIPMediaSession.AudioFormatsNegotiated` comunica il nuovo codec al codificatore ([SipAudioEndPoint.cs:584](../src/BlindPhone.Audio/SipAudioEndPoint.cs:584)). Il tipo di payload resta quello del passo 3.

---

## 4. I due difetti

### 4.1 L'avvio della cuffia in concorrenza: il tono di libero

`SipAudioEndPoint.StartAudio` imposta `_started = true` **prima** di aprire microfono e cuffia ([SipAudioEndPoint.cs:724](../src/BlindPhone.Audio/SipAudioEndPoint.cs:724)). Aprirli richiede decine di millisecondi: nella traccia, 22 ms solo per il microfono.

Se in quel tempo arriva il primo pacchetto, lo gestisce il thread della rete: `GotEncodedMediaFrame` → `AdoptSinkFormat` → `SetAudioSinkFormat`. Se il pacchetto ha una frequenza diversa dal formato di partenza, `SetAudioSinkFormat` chiama `RestartRender` ([SipAudioEndPoint.cs:617](../src/BlindPhone.Audio/SipAudioEndPoint.cs:617)). Il formato di partenza è il primo codec della libreria rimasto dopo il filtro, qui il G.711 µ-law a 8 kHz.

A quel punto due thread eseguono `StartRender` insieme, senza alcun blocco. Entrambi scrivono gli stessi campi: `_render`, `_renderBuffer`, `_jitterBuffer`, `_renderGuard`, `_renderResampler`. `StopRender` di uno smonta il dispositivo che l'altro sta inizializzando. Secondo l'ordine in cui si incrociano, l'errore cambia:
- «The audio client is already initialized» alle 19:46 e alle 20:08;
- `ObjectDisposedException` alle 20:09.

Il risultato è lo stesso: la catena di riproduzione resta incoerente. I pacchetti possono finire in un buffer diverso da quello da cui legge il dispositivo, e la cuffia resta muta finché un nuovo cambio di frequenza non la riapre da capo.

**Perché si vede con il FRITZ!Box.** Servono due condizioni insieme: audio che arriva mentre la sessione si avvia, e un primo pacchetto a una frequenza diversa da 8 kHz. Con il tono del FRITZ!Box in G.722 ci sono tutte e due. In entrata il FRITZ!Box offre per primo un codec a 8 kHz (**[DA VERIFICARE V3]**), quindi la cuffia non si riapre. Il difetto però **non è del FRITZ!Box**: con qualunque centralino può capitare tutte le volte che i pacchetti arrivano in G.722 mentre l'audio si sta avviando.

### 4.2 Il tipo di payload fissato al primo pacchetto: il suono metallico

È il difetto della libreria. Due valori che dovrebbero essere uno solo si aggiornano in tempi diversi:

| Che cosa | Chi lo decide | Quando si aggiorna | Nella prova |
|---|---|---|---|
| Il codec con cui `SipAudioEndPoint` **codifica** la voce | `VoIPMediaSession.AudioFormatsNegotiated` → `SetAudioSourceFormat` | A ogni `SetRemoteDescription`: al `183` e di nuovo al `200 OK` | G.722, poi G.729 |
| Il **tipo di payload** scritto in ogni pacchetto RTP | `AudioStream.SendAudio` → `GetSendingFormat()` | **Una volta sola**, al primo pacchetto | 9 (G.722), per tutta la chiamata |

Dalla risposta in poi BlindPhone manda 20 byte di G.729 ogni 20 ms con l'etichetta del G.722. Il FRITZ!Box crede all'etichetta e li decodifica come G.722. Ne escono 2,5 ms di rumore ogni 20 ms, un ronzio a cinquanta colpi al secondo: è il «suono metallico», e la voce non c'è. Il FRITZ!Box stesso lo conferma: `DE=G722`.

Il nome del codec scelto al `183` dipende anche dalla preferenza di BlindPhone: la libreria ordina la risposta secondo la preferenza locale. Qui però il FRITZ!Box elencava già il G.722 per primo, quindi seguire l'ordine di chi risponde non avrebbe cambiato nulla.

---

## 5. Perché con Yeastar e in entrata funziona

- **In entrata** non può scattare nessuno dei due difetti. La negoziazione è una sola, quindi il tipo di payload è quello giusto per costruzione. L'audio si avvia una volta sola, e se il centralino offre per primo un codec a 8 kHz la cuffia non viene riaperta.
- **Con Yeastar** i difetti non si sono visti, e il comportamento osservato è coerente con due possibilità. Verso gli interni, `180 Ringing` senza descrizione di sessione: tono locale e negoziazione al solo `200 OK`. Verso l'esterno, la stessa descrizione nel `183` e nel `200`, quindi nessun cambio di codec. **[DA VERIFICARE V1]** con una traccia Yeastar. Il secondo difetto, comunque, scatta anche con Yeastar ogni volta che il primo pacchetto arriva in G.722 mentre l'audio si avvia. Se l'errore delle 19:46 viene da una chiamata Yeastar, lo dimostra (**V2**).
- **Il FRITZ!Box** fa quello che la RFC 3261 consente per un `183` non affidabile: una descrizione anticipata per il tono e una definitiva, diversa, alla risposta. La strada dell'uscita di BlindPhone gestisce male proprio questo caso.

---

## 6. Il rimedio immediato, senza toccare il codice

Sull'account «casa», cioè quello del FRITZ!Box: **togliere il G.722 dall'elenco dei codec**, per esempio lasciando G.729 e G.711 A-law.

Con un elenco a 8 kHz:
- il `183` e il `200` possono scegliere soltanto codec che il FRITZ!Box porta anche verso TIM;
- la cuffia non si riapre all'arrivo del tono;
- il tipo di payload fissato al `183` resta giusto anche dopo la risposta.

Il prezzo è la banda larga sulle chiamate fra interni del FRITZ!Box, che sono le sole a poterla usare. È un aggiramento, non la correzione: la correzione sono D1 e D4.

Il livello del registro è rimasto su «Tutto, anche il dettaglio interno». Va bene per la prova di conferma, poi va riportato su «Normale», perché a quel livello il registro contiene i messaggi SIP interi.

---

## 7. Decisioni da prendere

D1 e D4 sono state approvate il 29 novembre 2026 e sviluppate: vedi §9. Le altre restano come raccomandate qui.

| # | Decisione | Raccomandazione |
|---|---|---|
| D1 | **Allineare il tipo di payload al codificatore** (§4.2). Dopo ogni `SetRemoteDescription` riuscita, `AudioOnlyMediaSession` controlla se il primo formato negoziato è cambiato e, se sì, azzera la scelta memorizzata dalla libreria. Il campo `sendingFormatFound` di `AudioStream` è privato: si scrive con la riflessione, come già si fa per `IsController` in [SipIce.cs:49](../src/BlindPhone.Telephony/SipIce.cs:49), con un test che si accorge se un aggiornamento della libreria lo toglie | **Farlo.** Cambia qualcosa solo quando il codec cambia davvero fra `183` e `200`, cioè proprio nel caso oggi rotto |
| D2 | **In uscita, usare per primo il codec preferito da chi risponde**, come in entrata | **Non farlo ora.** Nella prova non avrebbe cambiato nulla, perché il FRITZ!Box elencava già il G.722 per primo, e cambierebbe il codec delle uscite sulle postazioni Yeastar |
| D3 | **Il tono di libero deciso dai pacchetti, non dalla descrizione di sessione**: tono locale a ogni `180`/`183`, fermato al primo pacchetto RTP ricevuto | **Rimandare.** Non è la causa di questo guasto, perché il FRITZ!Box il tono lo manda. Resta un irrobustimento utile per le reti che dichiarano l'audio anticipato senza mandarlo, da decidere quando se ne vedrà una |
| D4 | **Serializzare apertura e riapertura di cuffia e microfono** in `SipAudioEndPoint` (§4.1). Un blocco attorno a `StartRender`/`RestartRender` e a `StartCapture`/`RestartCapture`. E il cambio di formato in arrivo durante l'avvio va applicato dall'avvio stesso, non da un secondo avvio parallelo | **Farlo.** È la causa del tono mancante, e non dipende dal centralino |
| D5 | **Server STUN per gli account sull'operatore** | **Non serve qui**: il FRITZ!Box è nella stessa rete della postazione |

---

## 8. Verifiche rimaste

| # | Verifica | Serve a |
|---|---|---|
| V1 | Traccia di una chiamata uscente su Yeastar, verso un interno e verso l'esterno, per confermare il §5 | Completezza del §5 |
| V2 | Da quale chiamata vengono gli errori delle 19:46 e delle 20:08: se una è su Yeastar, il difetto del §4.1 è confermato anche lì | Priorità di D4 |
| V3 | Traccia di una chiamata entrante dalla linea TIM: ordine dei codec nell'offerta del FRITZ!Box | Conferma del §5 |
| V4 | Con la build che contiene D1 e D4, e **con il G.722 ancora sull'account**, una chiamata uscente verso un cellulare: tono di libero udibile e voce chiara per l'interlocutore. Nel registro: la riga «Tipo di payload in trasmissione riallineato: da G722 (payload 9) a G729 (payload 18)» alla risposta, nessun «Avvio della riproduzione audio non riuscito», e nel `BYE` del FRITZ!Box `DE=` con il G.729 | Collaudo sul campo di D1 e D4: le prove automatiche non usano né il FRITZ!Box né i dispositivi veri |

---

## 9. Che cosa è stato sviluppato

### D1 — Il tipo di payload segue il codificatore

[AudioOnlyMediaSession.cs](../src/BlindPhone.Telephony/AudioOnlyMediaSession.cs), metodo `RealignSendingFormat`, chiamato dopo ogni `SetRemoteDescription` riuscita: risposte anticipate, risposte definitive, offerte di attesa e ripresa.

- Se nessun pacchetto è ancora partito (`AudioStream.NegotiatedFormat` vuoto), non fa nulla: la libreria sceglierà al primo pacchetto, come sempre.
- Se il formato che la libreria sceglierebbe adesso (`GetSendingFormat()`) coincide con quello in uso, non fa nulla. È il caso del `183` e del `200` con la stessa descrizione, e di ogni chiamata entrante.
- Altrimenti abbassa il campo privato `sendingFormatFound` di `AudioStream`, con la riflessione: il pacchetto successivo ricalcola il formato e parte con l'etichetta giusta. Lo scrive nel registro a livello «Normale».
- Se un aggiornamento della libreria togliesse il campo, scrive un avviso che dice che cosa sentirà l'interlocutore. La prova `LaLibreriaPermetteAncoraDiRiallineareIlFormatoDiInvio` fallisce prima che succeda.

Fra il cambio di codec, che la libreria fa al suo interno, e l'azzeramento può partire al più un pacchetto da 20 ms con la vecchia etichetta.

### D4 — Microfono e cuffia si aprono uno alla volta

[SipAudioEndPoint.cs](../src/BlindPhone.Audio/SipAudioEndPoint.cs), nuovo blocco `_devicesGate`. Lo prendono:
- `StartAudio`, per tutta l'apertura;
- `SetAudioSourceFormat` e `SetAudioSinkFormat`, con le riaperture che comandano;
- `StopEverything`, cioè la chiusura;
- la consegna di ogni pacchetto ricevuto, `GotAudioRtp` e `GotEncodedMediaFrame`, insieme al riallineamento del formato.

Un pacchetto che arriva mentre la cuffia si apre aspetta che l'apertura finisca, poi la riapre alla sua frequenza, da solo. Se arriva prima dell'avvio, l'avvio apre la cuffia direttamente alla frequenza giusta. La chiusura di una chiamata che si sta ancora aprendo aspetta la fine dell'apertura invece di smontarla a metà.

Non lo prendono i thread di cattura e di riproduzione di WASAPI, e non devono prenderlo: la chiusura aspetta che quei thread finiscano, e un blocco chiesto da loro fermerebbe tutto. L'ordine con l'altro blocco del punto audio è sempre `_devicesGate` prima di `_gate`.

L'aggancio interno `DeviceOpening`, usato solo dalle prove, permette di simulare un'apertura lenta senza aprire i dispositivi veri.

### Prove

| Classe | Prove | Che cosa verifica |
|---|---|---|
| `TipoDiPayloadTests` | 4 | Con un socket sul ritorno al posto del FRITZ!Box: `183` con G.722, G.729 e G.711 A-law, poi `200` con G.729 e G.711 A-law, e **il pacchetto dopo la risposta parte con payload 18**. La stessa descrizione ripetuta non cambia nulla. Nessun riallineamento se il primo pacchetto parte dopo la risposta definitiva. Il campo della libreria c'è ancora |
| `AperturaDeiDispositiviTests` | 3 | Un pacchetto G.722 che arriva a cuffia in apertura non la riapre in parallelo, e la riapertura avviene dopo, a 16 kHz. Un pacchetto arrivato prima dell'avvio fa aprire la cuffia una volta sola, già a 16 kHz. La chiusura aspetta l'apertura in corso |

Prima delle correzioni la prima prova di `TipoDiPayloadTests` falliva con payload 9 al posto di 18, come nella traccia. Con il blocco disattivato, due prove di `AperturaDeiDispositiviTests` fallivano: due aperture contemporanee della cuffia, e la chiusura che non aspettava. Con le correzioni passano tutte le 2858 prove, 1835 in `BlindPhone.Core.Tests` e 1023 in `BlindPhone.Windows.Tests`. Le nuove sono state ripetute cinque volte, senza esiti instabili.

### Prova sul campo

V4 eseguita il 29 novembre 2026 dal committente, con la compilazione di debug `artifacts/debug-chiamate-uscenti-win-x64` sul FRITZ!Box di casa e il G.722 ancora in testa all'account. Esito: tutto funziona, cioè tono di libero udibile in uscita e voce chiara per l'interlocutore. Restano aperte V1, V2 e V3, che non riguardano più la correzione ma la completezza del §5.
