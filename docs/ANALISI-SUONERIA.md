# BlindPhone — Il percorso della suoneria

**Perché la suoneria di una chiamata entrante non suona sempre allo stesso modo**

| | |
|---|---|
| **Versione** | 1.2 — 13 dicembre 2026: decisioni approvate e sviluppate, con la scelta fra tre suonerie installate (§10) |
| **Ambito** | Tutto ciò che succede fra l'INVITE che arriva dal centralino e il suono che esce dal dispositivo della suoneria, fino a quando smette |
| **Segnalazione** | «La suoneria non viene riprodotta sempre allo stesso modo», senza altri dettagli |
| **Base di codice** | Ramo `attesa-su-occupato`, dopo la versione 1.0.28 |
| **Stato delle decisioni** | D1–D7 e T1–T3 approvate come proposte il 13 dicembre 2026 e sviluppate (§9); D8–D11, sulle suonerie installate, prese lo stesso giorno (§10) |
| **Stato delle prove** | Prove automatiche sul gestore delle chiamate, sul motore audio e sulla suoneria in memoria (§9.3). Nessuna prova con una chiamata vera: le verifiche sulla postazione restano marcate **[DA VERIFICARE]** in §7 |

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Il percorso, passo per passo](#2-il-percorso-passo-per-passo)
3. [Le cause certe, nel codice](#3-le-cause-certe-nel-codice)
4. [Le cause possibili, da verificare](#4-le-cause-possibili-da-verificare)
5. [Dal sintomo alla causa](#5-dal-sintomo-alla-causa)
6. [Decisioni](#6-decisioni)
7. [Verifiche sulla postazione](#7-verifiche-sulla-postazione)
8. [File da toccare e prove automatiche](#8-file-da-toccare-e-prove-automatiche)
9. [Come è fatto](#9-come-è-fatto)
10. [Le suonerie installate](#10-le-suonerie-installate)

---

## 1. Sintesi

La suoneria non ha una sola strada, ne ha **due**:

- il **primo squillo** lo suona l'annuncio «Chiamata da…», che porta con sé il segnale
  della chiamata in arrivo;
- **dal secondo in poi** li suona la ripetizione avviata dal gestore delle chiamate,
  quattro secondi dopo.

Con la suoneria sintetizzata, che dura un quarto di secondo, la differenza non si sente.
Con una **suoneria personalizzata** lunga si sente, in tre modi:

1. **Se il file dura più di quattro secondi, i primi due squilli si sovrappongono.** Per
   qualche secondo suonano due copie dello stesso file, sfasate di quattro secondi.
2. **La pausa fra il primo e il secondo squillo è più corta delle altre.** Con un file di
   tre secondi è di un secondo, poi diventa di quattro.
3. **Alla risposta il primo squillo non si ferma.** Le ripetizioni si fermano subito, il
   primo squillo no: continua fino alla fine del file. Se l'operatore risponde subito,
   sente la suoneria sopra il chiamante. Se risponde più tardi, la suoneria si ferma
   all'istante.

Una quarta causa vale per tutte le suonerie: **se il dispositivo della suoneria sparisce
anche per un attimo**, la via passa al dispositivo di comunicazione predefinito di
Windows **e non torna più indietro** finché non si salvano le impostazioni o si riavvia.
Basta un monitor HDMI che va in standby, un altoparlante USB spento o una cuffia
Bluetooth che si sospende: da quel momento la suoneria esce da un'altra parte. Lo squillo
in cui è successo va perso.

Le altre cause sono minori, o vanno verificate sulla postazione: un file che a volte non si
apre e lascia muto lo squillo, la prova nel pannello che sposta la suoneria su un altro
dispositivo anche se non si salva, l'attenuazione delle comunicazioni di Windows, una
cuffia che suona da sola, la ricerca in rubrica che ritarda il primo squillo.

La correzione proposta è dare alla suoneria **una sola strada** (D1). Questo risolve da
solo le prime tre cause. Il resto sono correzioni piccole, da approvare una per una (§6).

---

## 2. Il percorso, passo per passo

| # | Dove | Che cosa succede |
|---|---|---|
| 1 | [SipTelephonyEngine.cs:2188](../src/BlindPhone.Telephony/SipTelephonyEngine.cs:2188) | Arriva l'INVITE iniziale. In pausa (non disturbare) si rifiuta e non squilla niente (riga 2202). Con la cifratura imposta e non offerta, si rifiuta (riga 2220) |
| 2 | [SipTelephonyEngine.cs:2242](../src/BlindPhone.Telephony/SipTelephonyEngine.cs:2242) | Si accetta la chiamata, si scrive la riga «Chiamata entrante … da … a …» e si avvia il rinfresco del 180 verso il proxy |
| 3 | [SipTelephonyEngine.cs:2306](../src/BlindPhone.Telephony/SipTelephonyEngine.cs:2306) | Evento `IncomingCall`, inoltrato tale e quale da `SwitchableTelephonyEngine` |
| 4 | [CallSessionManager.cs:1469](../src/BlindPhone.Core/Services/CallSessionManager.cs:1469) | `OnIncomingCall` (async void). **Prima cerca il chiamante in rubrica** (riga 1487), poi crea la chiamata e applica `IncomingCall` (riga 1497) |
| 5 | [CallSessionManager.cs:1377](../src/BlindPhone.Core/Services/CallSessionManager.cs:1377) | `ApplyTrigger` porta la chiamata in squillo (`Alerting`) e chiama `SyncRinger` |
| 6 | [CallSessionManager.cs:1786](../src/BlindPhone.Core/Services/CallSessionManager.cs:1786) | `SyncRinger` scrive «Suoneria avviata» e chiama `StartRepeating(IncomingCall, intervallo 4 s, primo ritardo 4 s)`. **Non suona niente adesso** |
| 7 | [CallSessionManager.cs:1386](../src/BlindPhone.Core/Services/CallSessionManager.cs:1386) | Subito dopo, l'annuncio: [CallAnnouncementMapper.cs:212](../src/BlindPhone.Core/Services/CallAnnouncementMapper.cs:212) produce un annuncio critico con il segnale `IncomingCall` |
| 8 | [AnnouncementService.cs:166](../src/BlindPhone.Core/Accessibility/AnnouncementService.cs:166) | Il segnale dell'annuncio parte prima della voce, senza filtri: **è il primo squillo** |
| 9 | [ToneEarconPlayer.cs:82](../src/BlindPhone.Audio/ToneEarconPlayer.cs:82) | `Play` lo lancia con `CancellationToken.None`: **niente lo potrà interrompere** |
| 10 | [ToneEarconPlayer.cs:123](../src/BlindPhone.Audio/ToneEarconPlayer.cs:123) | Se c'è una suoneria personalizzata e il file esiste in quel momento, si suona il file. Altrimenti il segnale sintetizzato: 784 Hz per 100 ms e 1046 Hz per 140 ms (riga 163) |
| 11 | [EarconRouting.cs:38](../src/BlindPhone.Core/Accessibility/EarconRouting.cs:38) | La via è sempre `Ringer` |
| 12 | [NAudioEngine.cs:254](../src/BlindPhone.Audio/NAudioEngine.cs:254) / [298](../src/BlindPhone.Audio/NAudioEngine.cs:298) | File: si apre con `AudioFileReader`, si porta a mono, si posiziona e si applica volume e attenuazione. Sintesi: solo il volume della via |
| 13 | [NAudioEngine.cs:336](../src/BlindPhone.Audio/NAudioEngine.cs:336) | Per **ogni** squillo si apre un nuovo `WasapiOut` condiviso (latenza 100 ms) sul dispositivo scelto, oppure sul predefinito **di comunicazione** se la via non ne ha uno |
| 14 | [ToneEarconPlayer.cs:302](../src/BlindPhone.Audio/ToneEarconPlayer.cs:302) | Quattro secondi dopo il passo 6 parte il ciclo delle ripetizioni: suona, **aspetta la fine**, attende quattro secondi, ricomincia |
| 15 | [CallSessionManager.cs:1794](../src/BlindPhone.Core/Services/CallSessionManager.cs:1794) | A qualunque transizione che toglie lo squillo (risposta, rifiuto, CANCEL, errore) `StopRepeating` annulla il ciclo, e lo squillo in corso si ferma con `output.Stop()`. **Solo quello del ciclo** |

Quanto alto suona:

| Suoneria | Volume effettivo | Attenuazione degli annunci critici |
|---|---|---|
| Sintetizzata | volume dei segnali (Accessibilità, 60 % di partenza) × volume della via suoneria (80 % di partenza) | No |
| Da file | volume della via suoneria soltanto | Sì, se lo squillo parte entro 3 s da un annuncio critico durante una conversazione |

---

## 3. Le cause certe, nel codice

### 3.1 Due strade per lo stesso suono (A1)

Il primo squillo e i successivi partono da punti diversi, con regole diverse
(passi 6–9 e 14). Il commento in [CallSessionManager.cs:1775](../src/BlindPhone.Core/Services/CallSessionManager.cs:1775)
lo dice: la ripetizione parte dopo la pausa perché il primo squillo l'ha già suonato
l'annuncio. Ma la pausa si conta **dall'inizio** del primo squillo, non dalla fine. Il
ciclo invece aspetta la fine di ogni squillo prima della pausa.

Con un file di durata *L* secondi, gli squilli partono a:

| | 1° | 2° | 3° | 4° |
|---|---|---|---|---|
| Inizio | 0 | 4 | 8 + *L* | 12 + 2*L* |
| *L* = 0,24 (sintetizzata) | 0 | 4 | 8,2 | 12,5 |
| *L* = 3 | 0 | 4 | 11 | 18 |
| *L* = 9 | 0 | 4 (**sopra il primo**) | 17 | 30 |

- Con *L* fino a 4 secondi, la prima pausa è di 4 − *L* secondi, le altre di 4. La cadenza
  parte irregolare.
- Con *L* oltre i 4 secondi, il secondo squillo parte mentre il primo suona ancora. Sono
  due flussi WASAPI distinti sullo stesso dispositivo, che Windows somma: per *L* − 4
  secondi si sentono due suonerie sfasate, più forti e confuse. Il commento in
  [NAudioEngine.cs:413](../src/BlindPhone.Audio/NAudioEngine.cs:413) cita una suoneria
  in uso di quasi nove secondi: lì la sovrapposizione dura cinque secondi a ogni chiamata.

### 3.2 Il primo squillo non si ferma alla risposta (A2)

Il primo squillo parte con `CancellationToken.None` ([ToneEarconPlayer.cs:82](../src/BlindPhone.Audio/ToneEarconPlayer.cs:82)).
`StopRepeating` annulla solo il ciclo. Con un file di nove secondi:

| L'operatore risponde a | Che cosa sente |
|---|---|
| 2 s | Il primo squillo continua per altri 7 s, sopra il chiamante |
| 6 s | Il secondo squillo si ferma subito; il primo continua per altri 3 s |
| 20 s | Il terzo squillo si ferma subito |

Lo stesso vale per la chiamata che il centralino chiude con un CANCEL e per il cliente che
torna dall'appoggio con l'attesa su occupato: lì la postazione risponde da sola
([ColleagueWaitService.cs:1546](../src/BlindPhone.Core/Services/ColleagueWaitService.cs:1546)),
ma il primo squillo suona fino in fondo.

La suoneria esce dalla via suoneria, quindi spesso dagli altoparlanti e non in cuffia: per
questo «si ferma o non si ferma» è facile da notare e difficile da attribuire.

### 3.3 Un dispositivo che sparisce sposta la suoneria per sempre (A3)

Ogni errore nell'aprire il dispositivo ([NAudioEngine.cs:384](../src/BlindPhone.Audio/NAudioEngine.cs:384))
e ogni avviso di Windows che lo dà non più attivo ([NAudioEngine.cs:492](../src/BlindPhone.Audio/NAudioEngine.cs:492))
chiamano `HandleDeviceFailure`. Questo **cancella l'assegnazione della via**
([NAudioEngine.cs:452](../src/BlindPhone.Audio/NAudioEngine.cs:452)): da lì la via usa il
predefinito di comunicazione di Windows. Quando il dispositivo torna, nessuno lo
riassegna. Lo fanno solo il salvataggio delle impostazioni
([LiveSettingsApplier.cs:190](../src/BlindPhone.App/LiveSettingsApplier.cs:190)) e il
riavvio.

Inoltre:

- **lo squillo in cui succede va perso**. Il commento alla riga 386 dice «si riprova sul
  predefinito», ma il codice non riprova;
- un errore passeggero vale quanto un dispositivo staccato. Un esempio è il dispositivo
  occupato in modo esclusivo da un altro programma per un attimo.

I casi tipici in un ufficio sono questi. Ognuno produce «stamattina suonava dagli
altoparlanti, adesso in cuffia»:

- altoparlanti del monitor in HDMI o DisplayPort: il monitor va in standby e il
  dispositivo risulta scollegato;
- altoparlante USB spento con l'interruttore;
- cuffia Bluetooth che si sospende o perde il collegamento.

Il registro lo dice con un avviso di `AudioDeviceMonitor`: *«Via audio Ringer: … non
disponibile, si passa a …»*. L'operatore lo sente come annuncio critico («… scollegato,
audio su …»), di solito senza collegarlo alla suoneria.

### 3.4 Il file che non si apre lascia muto lo squillo (A4)

Il controllo sul file avviene in due momenti:

- all'avvio e al salvataggio ([App.xaml.cs:1501](../src/BlindPhone.App/App.xaml.cs:1501)):
  se il file non c'è, si usa la sintesi. Il commento promette che un percorso non valido
  non lascia muta la suoneria;
- **a ogni squillo** ([ToneEarconPlayer.cs:123](../src/BlindPhone.Audio/ToneEarconPlayer.cs:123)):
  - se il file non c'è in quel momento, si suona la sintesi, con un suono diverso e un
    volume diverso (§2);
  - se il file c'è ma **non si apre o non si decodifica**, `PlayAsync` scrive un errore e
    torna ([NAudioEngine.cs:272](../src/BlindPhone.Audio/NAudioEngine.cs:272)). **Non si
    ricade sulla sintesi: quello squillo è muto.**

Il file si riapre dal disco a ogni squillo. Un antivirus che lo sta esaminando, una
cartella sincronizzata con OneDrive con il file solo nel cloud, o un disco USB rimosso
bastano a cambiare lo squillo da un giorno all'altro. Il pannello accetta WAV, MP3, WMA e
AIFF: il WMA passa da Media Foundation, che manca nelle edizioni N di Windows senza il
Media Feature Pack.

### 3.5 La prova del pannello sposta la suoneria anche senza salvare (A5)

Il pulsante di prova della suoneria ([SettingsWindow.xaml.cs:2687](../src/BlindPhone.App/SettingsWindow.xaml.cs:2687))
e quello della prova delle vie ([SettingsWindow.xaml.cs:4389](../src/BlindPhone.App/SettingsWindow.xaml.cs:4389))
assegnano al motore il dispositivo scelto nella casella, per suonare «dove suonerà
davvero». Il volume provato viene poi rimesso com'era
([SettingsWindow.xaml.cs:4490](../src/BlindPhone.App/SettingsWindow.xaml.cs:4490)), il
dispositivo no. Chi prova un altro dispositivo e chiude con Annulla, Esc o la crocetta
resta con la suoneria sul dispositivo provato, fino al riavvio. Per il guadagno del
microfono e per il livello del registro il ripristino alla chiusura c'è già
(righe 183–186).

### 3.6 Due chiamate quasi insieme possono zittire la suoneria (A6)

`SyncRinger` legge quale chiamata squilla **prima** di prendere il lucchetto
([CallSessionManager.cs:1751](../src/BlindPhone.Core/Services/CallSessionManager.cs:1751)),
decide sotto il lucchetto e agisce fuori (riga 1783). Prendiamo due transizioni quasi
simultanee su due thread: il CANCEL della chiamata A e l'arrivo della chiamata B, come
quando un gruppo di squillo richiama subito.

1. Il thread di A legge «nessuna chiamata in squillo»: A è chiusa, B non è ancora
   registrata.
2. Il thread di B registra B, vede che squilla e avvia la suoneria per B.
3. Il thread di A prende il lucchetto con la lettura vecchia, trova la suoneria accesa e
   la ferma: **ferma quella di B**.

B squilla una volta, con il primo squillo dell'annuncio, e poi tace. Lo stesso accade se
le due chiamate al riproduttore, fuori dal lucchetto, arrivano in ordine inverso. La
finestra è stretta, ma il sintomo è il peggiore possibile. Il registro lo mostra bene:
*«Suoneria fermata: la chiamata … non e' piu' in squillo (Alerting)»*, cioè fermata
mentre la chiamata squilla ancora.

### 3.7 La ricerca in rubrica viene prima dello squillo (A7)

`OnIncomingCall` cerca il chiamante in rubrica **prima** di registrare la chiamata
(passo 4). Di solito la ricerca dura pochi millisecondi. Ma la rubrica ha un solo
lucchetto ([SqliteContactRepository.cs:257](../src/BlindPhone.Contacts/SqliteContactRepository.cs:257)),
e la sincronizzazione periodica da LDAP, Outlook o SQL Server lo tiene durante la
cancellazione e durante il reinserimento di una fonte
([ContactsSyncService.cs:262](../src/BlindPhone.App/ContactsSyncService.cs:262)). In
quei momenti:

- il primo squillo arriva in ritardo, di quanto dura la sincronizzazione;
- se intanto il centralino manda il CANCEL, l'evento trova una chiamata sconosciuta e
  viene scartato ([CallSessionManager.cs:1350](../src/BlindPhone.Core/Services/CallSessionManager.cs:1350)).
  Poi la chiamata viene registrata in squillo e **la suoneria non si ferma più**: nessun
  altro evento arriverà per lei.

### 3.8 L'attenuazione vale per una suoneria sì e per l'altra no (A8, minore)

L'attenuazione per gli annunci critici si applica solo ai file
([NAudioEngine.cs:419](../src/BlindPhone.Audio/NAudioEngine.cs:419)). Si decide una
volta, all'inizio dello squillo, e vale per tutta la sua durata. Durante una
conversazione, uno squillo di una seconda chiamata che parte entro tre secondi da un
annuncio critico suona attenuato per intero; quello dopo suona pieno. È una scelta
voluta, per non coprire la voce con una suoneria lunga. La segnalo perché produce una
variazione di volume. Nelle righe 405–407 e 408–418 ci sono due commenti che si
contraddicono: il primo è rimasto dalla versione precedente.

---

## 4. Le cause possibili, da verificare

| | Causa | Perché potrebbe | Come verificarla |
|---|---|---|---|
| P1 | **Attenuazione delle comunicazioni di Windows** | Pannello audio → scheda *Comunicazioni*, di partenza «Riduci del 80 %». Durante una conversazione Windows abbassa gli altri suoni. La suoneria di una seconda chiamata, se esce da un dispositivo diverso da quello di comunicazione, potrebbe suonare al 20 % | **[DA VERIFICARE]** sulla postazione: impostazione della scheda e volume della seconda chiamata durante una conversazione |
| P2 | **La cuffia suona da sola** | Con il controllo della cuffia attivo, BlindPhone accende la spia HID «squillo» ([HeadsetButtons.cs:82](../src/BlindPhone.Core/Services/HeadsetButtons.cs:82), [HidHeadsetDevice.cs:380](../src/BlindPhone.Infrastructure/HidHeadsetDevice.cs:380)). Diversi modelli Jabra e Poly, con quella spia, suonano un proprio squillo nell'auricolare. La suoneria cambia secondo che la cuffia sia collegata o no | **[DA VERIFICARE]** con il modello in uso: chiamata con la cuffia collegata e la suoneria su un altro dispositivo |
| P3 | **Inizio dello squillo tagliato** | Ogni squillo apre un nuovo flusso. Dispositivi USB o Bluetooth che si risvegliano dal risparmio energetico possono perdere i primi decimi di secondo. La suoneria sintetizzata dura 0,24 s e può sparire quasi tutta | **[DA VERIFICARE]** con il dispositivo segnalato, dopo qualche minuto di silenzio |
| P4 | **Predefinito di comunicazione e non predefinito** | Senza dispositivo scelto, la suoneria usa il predefinito **di comunicazione** ([NAudioEngine.cs:346](../src/BlindPhone.Audio/NAudioEngine.cs:346)). Windows lo può cambiare da solo quando si collega una cuffia. Il pannello lo chiama «predefinito di sistema» | Leggere quale dispositivo è scelto per la suoneria nelle impostazioni |

---

## 5. Dal sintomo alla causa

«Non sempre allo stesso modo» può voler dire cose diverse. La prima cosa da chiedere a chi
ha segnalato è **quale delle seguenti**:

| Sintomo riferito | Cause probabili | Riga del registro che lo conferma |
|---|---|---|
| All'inizio due suonerie sovrapposte, poi regolare | A1 (file oltre 4 s) | «Suoneria personalizzata attiva» all'avvio; la durata del file |
| Il primo intervallo è più corto degli altri | A1 | come sopra |
| A volte si ferma quando rispondo, a volte continua per qualche secondo | A2 | «Riproduzione sulla via Ringer interrotta su richiesta» (livello Debug) solo per gli squilli del ciclo |
| A volte dagli altoparlanti, a volte in cuffia | A3, A5, P4 | «Via audio Ringer: … non disponibile, si passa a …»; «Via audio Ringer assegnata al dispositivo …» |
| A volte il mio suono, a volte un «bip» | A4 (file assente in quel momento) | «File audio non trovato» non compare: il riproduttore passa alla sintesi senza scriverlo |
| A volte non suona affatto | A3 (squillo perso), A4 (file che non si apre), A6, P3 | «Riproduzione sulla via Ringer non riuscita»; «Riproduzione del file … non riuscita» |
| Suona una volta sola e poi tace | A6 | «Suoneria fermata: la chiamata … non e' piu' in squillo (Alerting)» |
| Arriva in ritardo | A7 | Distanza fra «Chiamata entrante …» e «Suoneria avviata per la chiamata …» |
| Continua dopo che il chiamante ha riattaccato | A7 | «Evento … per chiamata sconosciuta» seguito da «Suoneria avviata» per la stessa chiamata |
| Più piano durante una conversazione | A8, P1 | — |
| Diversa con la cuffia collegata | P2 | «Cuffia …: spie squillo True …» (Debug) |

---

## 6. Decisioni

Approvate tutte come proposte il 13 dicembre 2026 («Sì, sviluppa tutto»). Le
alternative restano scritte per memoria. Come sono state sviluppate, e dove lo
sviluppo si discosta dalla lettera della proposta, è in §9.

| | Decisione | Proposta | Alternativa |
|---|---|---|---|
| D1 | **Una sola strada per la suoneria** | Tutti gli squilli li suona il gestore della suoneria, il primo compreso, subito e non dopo quattro secondi. L'annuncio di arrivo resta critico, con la stessa voce e lo stesso braille, ma senza il segnale. Ogni squillo comincia quattro secondi dopo la **fine** del precedente. Risolve A1 e A2 | Lasciare il segnale nell'annuncio e rendere il primo squillo interrompibile e misurato. Sono due strade da tenere allineate: è il motivo per cui si sono separate |
| D2 | **Alla risposta la suoneria si ferma subito**, qualunque squillo stia suonando | Sì: discende da D1 | Lasciar finire lo squillo in corso, ma solo fino a un massimo di 1 secondo |
| D3 | **Il dispositivo scelto non si perde** | La via ricorda la scelta dell'operatore. Se il dispositivo non risponde, **quello squillo** si ripete subito sul predefinito. Dallo squillo successivo si riprova quello scelto. Quando Windows lo dà di nuovo attivo, la suoneria ci torna da sola. L'annuncio «… scollegato, audio su …» resta, ma una volta sola finché il dispositivo non torna | Riportare la via sul dispositivo scelto solo quando Windows lo dà di nuovo attivo, senza riprovarlo a ogni squillo |
| D4 | **Il file della suoneria si legge una volta** | Si decodifica in memoria all'avvio e a ogni salvataggio, con un massimo di 30 secondi. Gli squilli suonano dalla memoria: niente disco, antivirus o OneDrive al momento della chiamata, e la durata è nota. Se il file non si decodifica, lo si dice nel pannello e si usa la sintesi, sempre | Lasciare la lettura a ogni squillo, ma ricadere sulla sintesi quando il file non si apre |
| D5 | **La prova del pannello non sposta la suoneria** | Alla chiusura della finestra senza salvare, i dispositivi delle vie tornano quelli salvati, come già il guadagno del microfono | — |
| D6 | **Squillo e rubrica** | La chiamata si registra subito e squilla subito. La ricerca in rubrica ha un limite di 300 ms: oltre, l'annuncio dice il numero, come oggi quando la rubrica non risponde. Un CANCEL arrivato prima della registrazione non fa più squillare una chiamata già chiusa | Solo il limite di 300 ms, senza cambiare l'ordine |
| D7 | **Attenuazione dei file durante la conversazione** (A8) | Lasciarla com'è, e togliere il commento superato | Toglierla: con D1 il primo squillo non coincide più con l'annuncio critico |

Correzioni tecniche senza effetti da scegliere, approvate insieme:

| | Correzione |
|---|---|
| T1 | `SyncRinger` legge la chiamata in squillo dentro il lucchetto, e avvia e ferma la ripetizione nello stesso ordine in cui decide (A6) |
| T2 | `CustomSounds` del riproduttore diventa sicuro fra thread: oggi lo scrive il thread dell'interfaccia e lo leggono i thread degli squilli |
| T3 | Una riga Information per ogni squillo che non è potuto partire, con il motivo. Oggi alcune sono a livello Debug e altre mancano (passaggio alla sintesi) |

**Che cosa non cambia per le postazioni installate**:

- la suoneria sintetizzata, il suo volume, la via e la cadenza di quattro secondi;
- le impostazioni in `settings.json`: nessuna voce nuova;
- l'annuncio di arrivo, a voce e in braille.

L'unica differenza che si sente con la suoneria sintetizzata è il secondo squillo, che
arriva un quarto di secondo più tardi.

---

## 7. Verifiche sulla postazione

Da chiedere a chi ha segnalato, o da fare sulla sua postazione. Nessuna richiede il
centralino di produzione: basta una chiamata da un altro interno.

| | Verifica | |
|---|---|---|
| V1 | Quale sintomo, fra quelli di §5 | **[DA VERIFICARE]** |
| V2 | Suoneria personalizzata o sintetizzata. Se personalizzata: formato, durata, cartella (locale, OneDrive, disco USB) | **[DA VERIFICARE]** |
| V3 | Quale dispositivo è scelto per la suoneria, e se è HDMI, USB o Bluetooth | **[DA VERIFICARE]** |
| V4 | Nel registro: «non disponibile, si passa a», «Riproduzione sulla via Ringer non riuscita», «Riproduzione del file», «per chiamata sconosciuta» | **[DA VERIFICARE]** |
| V5 | Scheda *Comunicazioni* del pannello audio di Windows (P1) | **[DA VERIFICARE]** |
| V6 | Modello di cuffia e controllo della cuffia acceso o spento (P2) | **[DA VERIFICARE]** |
| V7 | Se il registro non basta: livello Debug per una giornata, che aggiunge una riga per ogni squillo suonato e per ogni squillo interrotto | **[DA VERIFICARE]** |

---

## 8. File da toccare e prove automatiche

| Decisione | File |
|---|---|
| D1, D2, T1 | `Core/Services/CallSessionManager.cs` (`SyncRinger`), `Core/Services/CallAnnouncementMapper.cs` (annuncio senza segnale), `Audio/ToneEarconPlayer.cs` (cadenza dalla fine dello squillo) |
| D3 | `Audio/NAudioEngine.cs` (`HandleDeviceFailure`, nuovo tentativo, ritorno del dispositivo), `Core/Services/AudioDeviceMonitor.cs` |
| D4, T2, T3 | `Audio/ToneEarconPlayer.cs`, `App/App.xaml.cs` (`ApplyRingtone`), `App/LiveSettingsApplier.cs`, `App/SettingsWindow.xaml.cs` (messaggio sul file) |
| D5 | `App/SettingsWindow.xaml.cs` |
| D6 | `Core/Services/CallSessionManager.cs` (`OnIncomingCall`, `ResolveIncomingPartyAsync`) |
| D7 | `Audio/NAudioEngine.cs` (commento) |

Prove automatiche da aggiungere, tutte senza audio reale e senza spostare il fuoco:

- con un riproduttore finto: il primo squillo parte all'arrivo, il secondo quattro
  secondi dopo la fine del primo, nessuno si sovrappone, anche con un suono di nove
  secondi;
- la risposta, il rifiuto e il CANCEL fermano lo squillo in corso, anche il primo;
- arrivo e CANCEL quasi simultanei di due chiamate: la seconda continua a squillare (T1);
- un CANCEL arrivato durante la ricerca in rubrica: la chiamata non squilla (D6);
- un errore del dispositivo: lo squillo si ripete sul predefinito, quello dopo torna sul
  dispositivo scelto (D3);
- un file che non si decodifica: si suona la sintesi (D4);
- l'annuncio di arrivo non porta più il segnale, e voce e braille restano uguali (D1).

---

## 9. Come è fatto

### 9.1 Che cosa fa adesso la suoneria

1. **All'INVITE la chiamata squilla subito.** `OnIncomingCall` segna la chiamata come
   *in arrivo* prima di cercare il chiamante in rubrica, e la suoneria parte da lì. La
   ricerca ha 300 ms; oltre, l'annuncio dice il numero e il registro lo scrive.
2. **Tutti gli squilli li suona la suoneria**, il primo compreso, senza ritardo.
   L'annuncio «Chiamata da…» è ancora critico, con la stessa voce e lo stesso braille,
   ma senza segnale (`CallAnnouncementMapper`). Fra uno squillo e l'altro ci sono
   quattro secondi dalla **fine** del precedente: la ripetizione suona, aspetta che lo
   squillo finisca, poi aspetta la pausa, e un suono di nove secondi non si
   sovrappone più a se stesso.
3. **Un CANCEL durante la ricerca in rubrica** non va più perso: si annota, la suoneria
   si ferma subito, e quando la chiamata si registra la si chiude con quell'evento,
   che la annuncia come persa.
4. **La decisione su chi squilla** si prende dentro il lucchetto, e avvio e arresto
   seguono nell'ordine in cui si decide (`_ringerGate`). Se la chiamata che squillava
   smette e ne squilla un'altra, la suoneria riparte dopo la pausa di sempre.
5. **Il file della suoneria** si decodifica in memoria all'avvio e a ogni salvataggio,
   anche con lo stesso percorso, con un massimo di 30 secondi (`SuonoInMemoria`). Gli
   squilli suonano dalla memoria, ciascuno con il suo lettore. Un file che non si
   decodifica lascia la sintesi, e il pannello lo dice già alla scelta e alla prova.
6. **Il dispositivo scelto non si perde.** Se non si apre, o si interrompe a metà,
   quel suono si ripete subito sul predefinito e la via viene segnata *non
   disponibile*, con un solo annuncio. Al suono successivo si riprova il dispositivo
   scelto se Windows lo dà attivo; altrimenti si va dritti al predefinito. Quando
   Windows lo segnala di nuovo attivo (stato, o dispositivo aggiunto) la segnatura
   cade e la via torna su di lui.
7. **Il pannello** assegna i dispositivi provati con `ProvaDispositivo`, che se li
   ricorda; alla chiusura, comunque avvenga, `RestoreTestedDevices` rimette quelli
   salvati.
8. **Il registro** ha una riga Information per ogni squillo che nessun dispositivo ha
   suonato, una per ogni guasto di dispositivo e una per ogni ritorno.

### 9.2 Dove lo sviluppo si discosta dalla proposta

| | Proposta | Sviluppo | Perché |
|---|---|---|---|
| D3 | L'annuncio «… scollegato, audio su …» resta | Resta, una volta sola, e **solo se c'era un dispositivo scelto**. Il guasto del predefinito non si annuncia, e il ritorno del dispositivo si scrive nel registro senza annunciarlo | Il vecchio annuncio sul predefinito diceva «scollegato, audio su» il dispositivo stesso che non rispondeva. Annunciare il ritorno avrebbe aggiunto una frase a ogni standby del monitor |
| D3 | Il suono si ripete sul predefinito | Vale per suoneria, segnali e file. **La voce degli annunci no**: il motore restituisce falso come prima, e la voce ripete la frase sulla sua uscita di riserva | È il contratto che la voce aveva già, e ripetere la frase anche nel motore l'avrebbe fatta sentire due volte. In più rispetto a prima: quando il dispositivo degli annunci torna, gli annunci tornano su di lui |
| D3 | Un nuovo tentativo a ogni squillo | Solo se Windows dà il dispositivo attivo | Un dispositivo staccato farebbe aspettare l'apertura fallita a ogni squillo; uno attivo ma occupato, invece, si riprova |
| D4 | Si decodifica a ogni salvataggio | Sì, anche quando il percorso non cambia | Un file sostituito sul disco con lo stesso nome valeva prima dallo squillo successivo; adesso vale dal salvataggio successivo |
| D6 | «La chiamata si registra subito» | La chiamata si registra dopo la ricerca, come prima; è la **suoneria** a partire subito, da una chiamata *in arrivo* che il gestore conosce già | Registrare la chiamata senza nome avrebbe cambiato l'annuncio, la cronologia e la fascia per ogni chiamata, per un caso che il limite di 300 ms già copre |

### 9.3 Prove automatiche

Tutte senza audio reale e senza spostare il fuoco.

- `Core.Tests/SuoneriaSuUnaSolaStradaTests.cs`: il primo squillo parte subito e dalla
  suoneria; l'annuncio di arrivo non ha segnale e tiene voce e braille; alla risposta
  la seconda chiamata riprende dopo la pausa; duecento giri di chiusura e arrivo
  simultanei su due thread lasciano squillare la nuova (T1); con la rubrica bloccata
  squilla subito e annuncia il numero dopo il limite; un CANCEL durante la ricerca
  ferma la suoneria, non la riaccende e annuncia la chiamata persa; un evento che non
  chiude, durante la ricerca, non la ferma (D6).
- `Windows.Tests/SuoneriaEDispositiviTests.cs`, con l'apertura dei dispositivi
  intercettata: lo squillo si ripete sul predefinito; un dispositivo assente si salta
  e si annuncia una volta sola; uno attivo si riprova; al ritorno la via torna su di
  lui, anche per la voce degli annunci; riassegnare lo stesso dispositivo non
  riannuncia il guasto; uno squillo fermato non si ripete altrove (D3). La suoneria in
  memoria: stereo mediato in mono, taglio a 30 secondi, file non audio e file vuoto
  rifiutati, ultimo pacchetto riempito di silenzio, un lettore per squillo;
  `ApplyRingtone` carica il file, torna alla sintesi con un file rotto e rilegge un
  file sostituito; il salvataggio rilegge sempre la suoneria (D4). Il pannello rimette
  i dispositivi provati alla chiusura (D5).

Esito il 13 dicembre 2026, sul ramo `suoneria` con anche la scelta delle suonerie (§10): `BlindPhone.Core.Tests` 1970 prove superate su 1970;
`BlindPhone.Windows.Tests` 1152 su 1152, escluse le sette classi che spostano il fuoco.

### 9.4 Che cosa resta da provare sulla postazione

- una chiamata vera con la suoneria sintetizzata e con un file lungo: i primi due
  squilli non si sovrappongono, e alla risposta il suono si ferma subito;
- gli altoparlanti del monitor in standby durante uno squillo: un annuncio, gli
  squilli sul predefinito, e il ritorno al monitor quando si risveglia;
- le verifiche V1–V7 di §7, che restano **[DA VERIFICARE]**.

---

## 10. Le suonerie installate

Chiesta dal committente il 13 dicembre 2026, prima del rilascio 1.0.28.1: tre file WAV
in `assets/ringtone`, da proporre nelle impostazioni accanto alla suoneria
personalizzata.

### 10.1 I file

| | File | Durata | Livello medio delle parti sonore | Silenzio iniziale |
|---|---|---|---|---|
| Suoneria 1 | `ringtone1.wav` | 1,78 s | −15,8 dB | 106 ms |
| Suoneria 2 | `ringtone2.wav` | 2,09 s | −4,5 dB | 155 ms |
| Suoneria 3 | `ringtone3.wav` | 1,17 s | −14,6 dB | 32 ms |

Tutti WAV PCM a 16 bit, stereo, 44.100 Hz. Le durate stanno nell'intervallo di uno-due
secondi che regge la cadenza di quattro secondi di pausa (§9.1). Il silenzio iniziale
aiuta con i dispositivi che si risvegliano e perdono i primi decimi di secondo (P3).

### 10.2 Decisioni

| | Decisione | Scelta |
|---|---|---|
| D8 | Suoneria di partenza, per le installazioni nuove e per le postazioni aggiornate che non avevano un proprio file | **Suoneria 3**. Chi aveva un file personalizzato lo tiene; il segnale breve resta fra le scelte |
| D9 | Nomi nell'elenco | *Suoneria 1*, *Suoneria 2*, *Suoneria 3, la predefinita*, *Segnale breve di BlindPhone*, *Personalizzata, da un tuo file* |
| D10 | Volume | Lo stesso per tutte e tre: la Suoneria 2 si abbassa di 10 dB **alla lettura**, e i file restano quelli consegnati |
| D11 | Provenienza | Dell'autore o libere da diritti: nessuna nota di licenza |

### 10.3 Come è fatto

- **Impostazione**: `ringtone` in `settings.json`, con i valori `Bundled1`, `Bundled2`,
  `Bundled3`, `Signal` e `Custom`. È **vuota finché non si salva dal pannello**: vuota,
  decide `ringtonePath` come prima, cioè il file se c'è e altrimenti la suoneria di
  partenza. Un valore di partenza nel codice avrebbe tolto il file a chi l'aveva
  scelto. La sezione Audio dei pacchetti di configurazione porta anche la scelta; un
  pacchetto di una versione precedente non la porta, e vale il suo percorso.
- **File**: da `assets/ringtone` alla cartella `Suonerie` accanto al programma
  (`BlindPhone.App.csproj`); l'installatore li prende con il resto della cartella di
  pubblicazione. `Suonerie.cs` ha l'elenco, i nomi e il guadagno di ciascuna.
- **Ricadute**: un file personalizzato che manca, sta su un percorso di rete o non si
  legge fa suonare la Suoneria 3, non più il segnale breve; una suoneria installata che
  non si trova fa suonare il segnale breve, che non ha file. Ogni ricaduta ha la sua
  riga nel registro.
- **Pannello**: l'elenco *Suoneria* (Alt N) sostituisce il pulsante *Torna al segnale
  predefinito*. Il campo del file e *Scegli* si abilitano solo con *Personalizzata*, e
  scegliere un file seleziona *Personalizzata*. *Ascolta la suoneria* fa sentire la
  scelta dell'elenco, al livello e sul dispositivo con cui suonerà.

### 10.4 Prove automatiche

`Windows.Tests/SceltaDellaSuoneriaTests.cs`: senza scelta e senza file suona la
Suoneria 3; chi aveva un file lo tiene; ogni suoneria installata si legge dalla cartella
del programma; il segnale breve non ha file; una personalizzata vuota, di rete o
inesistente fa suonare la Suoneria 3; i tre livelli misurati sui file veri stanno entro
1,5 dB e le durate fra mezzo secondo e quattro; il guadagno abbassa di quanto detto; un
`settings.json` scritto prima della scelta lascia decidere il percorso; la scelta
sopravvive al riavvio e viaggia con il pacchetto Audio; l'elenco del pannello ha tutte
le scelte e un'etichetta con tasto di accesso, e il pannello la carica e la salva.
