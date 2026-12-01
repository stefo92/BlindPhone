# BlindPhone — Un cursore per il guadagno del microfono

**Documento tecnico complementare a [ARCHITETTURA.md](ARCHITETTURA.md)**

| | |
|---|---|
| **Versione** | 1.0, 1 dicembre 2026 |
| **Ambito** | Se e come aggiungere nella scheda Audio delle impostazioni un cursore che alzi o abbassi il livello della voce trasmessa |
| **Base di codice BlindPhone** | `Principale`, commit `65ec584` (dopo la 1.0.26): `SipAudioEndPoint`, `MicrophoneProcessor`, `NAudioEngine`, `AudioSettingsApplier`, `MicrophoneProcessing`, `AppSettings`, `SettingsWindow`. Per questa analisi non è stata scritta né modificata alcuna riga di codice |
| **Stato delle decisioni** | Approvate come proposte il 1 dicembre 2026 (§7). D1–D7 sviluppate nella build di debug `artifacts/debug-guadagno-microfono-win-x64`; D8 aspetta la verifica V3 |
| **Stato dei dati** | Il percorso della voce è letto nel codice. I valori consigliati vengono dalle misure già scritte nei commenti (picco a −23 dBFS sulla postazione misurata). I punti marcati **[DA VERIFICARE]** vanno provati prima o durante lo sviluppo (§8) |

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Come arriva oggi la voce all'interlocutore](#2-come-arriva-oggi-la-voce-allinterlocutore)
3. [Un volume del microfono che esiste già, ma non fa niente](#3-un-volume-del-microfono-che-esiste-già-ma-non-fa-niente)
4. [Dove far agire il guadagno: BlindPhone o Windows](#4-dove-far-agire-il-guadagno-blindphone-o-windows)
5. [La proposta nel dettaglio](#5-la-proposta-nel-dettaglio)
6. [Proposte accessorie](#6-proposte-accessorie)
7. [Decisioni da prendere](#7-decisioni-da-prendere)
8. [Verifiche](#8-verifiche)
9. [Che cosa cambia nel codice](#9-che-cosa-cambia-nel-codice)

---

## 1. Sintesi

**Sì, si può, e costa poco: circa una giornata, prove comprese.** Metà della strada è già fatta, e per una ragione curiosa. La configurazione ha già un «volume del microfono» (`AppSettings.Microphone.Volume`, uno di partenza). Viene salvato, viene passato al motore audio a ogni avvio e a ogni salvataggio. Ma **la cattura non lo legge mai**: è un'impostazione morta, e infatti il pannello non mostra nessun cursore per il microfono (§3).

Il guadagno si può far agire in due posti. La proposta è di farlo **dentro BlindPhone** e non sul livello del microfono di Windows (§4):

| Proposta | Valore | Sforzo | Raccomandazione |
|---|---|---|---|
| **A.** Cursore **Guadagno del microfono** in decibel, da −12 a +18, subito sotto la scelta del microfono, che vale anche sulla chiamata in corso | alto | 1 giornata | da fare |
| **B.** Lettura del **livello e del muto del microfono in Windows**, nel rapporto diagnostico e nel commento sotto il cursore | medio-alto | mezza giornata | da fare insieme ad A |
| **C.** Pulsante **Misura il livello del microfono**, che fa parlare per tre secondi e dice se la voce è debole, giusta o satura | medio | 1–2 giorni | dopo la prova V3 |
| **D.** Cursore che **cambia il livello del microfono di Windows** | basso | mezza giornata | sconsigliata |

**Partenza a 0 dB**: chi aggiorna non sente nessuna differenza finché non tocca il cursore, e i file di configurazione già installati non cambiano significato.

---

## 2. Come arriva oggi la voce all'interlocutore

Il percorso è tutto in `SipAudioEndPoint`, sul thread della scheda audio, un pacchetto da 20 ms alla volta:

1. **Cattura** WASAPI condivisa dal dispositivo scelto (`StartCapture`), nel formato di missaggio della scheda, di solito 48 kHz in virgola mobile.
2. **Riduzione a mono**: media dei canali (`AppendCapturedSamples`).
3. **Ricampionamento** alla frequenza del codec, 8 o 16 kHz, con filtro anti-alias lungo (`DrainCaptureFrames`).
4. **Elaborazione** (`ProcessCapturedFrame` → `MicrophoneProcessor`), in virgola mobile:
   riduzione del rumore → controllo automatico del livello (AGC) → limitatore.
   **Il limitatore esiste solo se l'AGC è acceso.** Entrambe le funzioni sono spente di partenza.
5. **Conversione a 16 bit** con arrotondamento e **taglio netto a ±1** (`ToPcm16`).
6. **Invio** (`SendFrame`): muto → missaggio della conferenza → avviso di registrazione → presa per la registrazione della chiamata → codifica RTP.

Il punto 4 è quello giusto per un guadagno manuale. Lì il segnale è già alla frequenza del codec, quindi si lavora sui campioni che l'interlocutore sentirà e non su quarantottomila al secondo. Ed è in virgola mobile, dove venti decibel in più non saturano finché non si arriva al punto 5.

L'elaborazione si rilegge **a ogni pacchetto** dal motore, confrontando il riferimento: un cambio vale entro 20 ms anche sulla chiamata in corso, senza blocchi condivisi con l'interfaccia. Il guadagno può viaggiare sulla stessa strada.

---

## 3. Un volume del microfono che esiste già, ma non fa niente

| Dove | Che cosa fa con il volume del microfono |
|---|---|
| `AppSettings.Microphone` (`AudioRouteSettings`, campo `Volume`, di partenza 1) | Lo conserva nel file |
| `SettingsWindow.xaml.cs`, salvataggio | Lo ricopia com'è: nessun controllo lo modifica |
| `AudioSettingsApplier.Apply` | Lo passa al motore con `SetVolume(AudioRoute.Microphone, …)` e scrive nel registro «volume 100 %» |
| `NAudioEngine` | Lo tiene in `_volumes`, limitato fra 0 e 1 |
| `SipAudioEndPoint` | **Non lo legge**: `GetVolume` è chiamato solo per la conversazione |
| `ConVolumeDelPannelloAsync` | Lo dice in chiaro: «Il microfono non ha un cursore» |

**Non conviene riusarlo per il nuovo cursore.** È definito da 0 a 1, cioè può solo abbassare, mentre il caso che serve è alzare (§5.2). Cambiarne il significato renderebbe ambiguo un valore che è già scritto nei file delle postazioni. Chi lo avesse modificato a mano, senza effetto finora, se lo troverebbe applicato di colpo dopo l'aggiornamento.

La proposta è un campo nuovo, `GainDb`, dentro `MicrophoneProcessing`, che ha già la strada «salvato → motore → ogni pacchetto» (§5.4). Il vecchio `Volume` del microfono resta ignorato: lo si documenta come tale, e il registro smette di scrivere un «100 %» che non vuol dire niente.

---

## 4. Dove far agire il guadagno: BlindPhone o Windows

### 4.1 Dentro BlindPhone (proposta A)

Si moltiplicano i campioni al punto 4 del §2.

- **Vale solo per BlindPhone.** Teams, Zoom e il registratore di Windows non se ne accorgono.
- **Vale subito**, anche sulla chiamata in corso, come i cursori della conversazione.
- **È nella configurazione di BlindPhone**: si esporta e si importa con il pacchetto di configurazione, si blocca con il criterio della scheda Audio, compare nel rapporto diagnostico.
- **Limite onesto: non migliora il rapporto fra voce e rumore.** Alza la voce, ma alza allo stesso modo il fruscio del microfono e la stanza. E non ripara un segnale già saturato a monte: se il livello di Windows è troppo alto e il convertitore taglia i picchi, abbassare qui abbassa il volume ma la distorsione resta. La guida e il commento sotto il cursore lo devono dire (§5.6).

### 4.2 Sul livello del microfono di Windows (proposta D, sconsigliata)

NAudio 3.1 la renderebbe facile: `MMDevice.AudioEndpointVolume.MasterVolumeLevelScalar` sul dispositivo di cattura. Su molte schede quel livello agisce **prima** della conversione, quindi è l'unico che migliora davvero un microfono debole e ripara la saturazione. Ma:

- è **un'impostazione di sistema condivisa**: cambiandola da BlindPhone si cambia il microfono anche per tutte le altre applicazioni, e resta cambiata dopo la chiusura;
- **si contende il valore** con le applicazioni che lo regolano da sole, come Teams con la regolazione automatica del microfono: i due si riscriverebbero a vicenda;
- sulle postazioni gestite può essere vincolata, e su molte cuffie USB il «livello di Windows» è comunque un guadagno digitale nel firmware, cioè la stessa cosa di A;
- va contro il principio già scritto in `MicrophoneProcessing`: correggere il livello «senza costringere l'operatore a regolare i volumi di Windows», e senza toccare il comportamento delle postazioni già installate.

**Leggerlo invece è utile, ed è la proposta B (§6.1).** Un microfono al 20 % o silenziato in Windows è la causa più probabile di «mi sentono piano», e un operatore che non vede non ha modo semplice di accorgersene.

---

## 5. La proposta nel dettaglio

### 5.1 Dove sta nel pannello

Subito **sotto la scelta del microfono**, prima della sezione «Elaborazione del microfono». È la regola già scritta nel commento della scheda: «i volumi stanno sotto il dispositivo a cui si riferiscono», e il Tab dal dispositivo porta al suo cursore. Non va dentro la sezione dell'elaborazione, perché quella si presenta come «due correzioni automatiche, spente di partenza», e il cursore non è né l'una né l'altra cosa.

- **Etichetta:** «Guadagno del microfono».
- **Nome accessibile:** «Guadagno del microfono, in decibel».
- **Nessun tasto di accesso**, come gli altri cursori: le lettere libere non compaiono in «guadagno» né in «microfono». Ci si arriva con Tab dalla scelta del microfono, o cercandolo con Alt Z.
- **Accanto**, non focalizzabile, il valore per chi guarda: «0 dB», «+6 dB», «−3 dB».
- **Testo di aiuto:** «Alza o abbassa la voce che trasmetti. Zero la lascia com'è. Freccia su o destra alza di 1 decibel, freccia giù o sinistra abbassa di 1, Pagina su e Pagina giù di 6, Inizio e Fine portano al minimo e al massimo. Ogni 6 decibel la voce raddoppia. Vale subito, anche sulla chiamata in corso: chiedi all'interlocutore se ti sente meglio.»

### 5.2 Unità e intervallo

**Decibel, da −12 a +18, a passi di 1** (6 con Pagina su e giù), partenza a 0.

- **Perché decibel e non percentuale.** Un guadagno deve poter superare il 100 %. E in percentuale i passi diventano disuguali: da 100 a 200 c'è lo stesso salto, 6 dB, che da 400 a 800. Con i decibel ogni pressione della freccia cambia la voce della stessa quantità, e lo zero ha un significato immediato: «com'è».
- **Perché +18.** Sulla postazione misurata il picco della voce arrivava a −23 dBFS. Con +18 arriva a −5 dBFS, cioè dove la telefonia vuole i picchi. Oltre si alza soprattutto il rumore proprio del microfono: per lo stesso motivo l'AGC è fermato a +24. Chi ha bisogno di più di +18 ha il microfono troppo basso in Windows, e lì va corretto (§6.1).
- **Perché −12.** Un quarto dell'ampiezza basta per un microfono troppo vicino o una cuffia con un guadagno alto. Sotto, il problema è quasi sempre la saturazione a monte, che da qui non si ripara.
- Uno stile nuovo, `GainSlider`, accanto a `VolumeSlider`, con questi valori.

**[DA VERIFICARE] V1:** come NVDA e JAWS leggono il valore negativo di un cursore WPF («meno tre», «trattino tre» o solo «tre»).

### 5.3 Dove agisce nella catena

**In testa all'elaborazione, prima della riduzione del rumore e dell'AGC**: è il classico «livello d'ingresso» di ogni catena audio. Poi, per tutto ciò che alza:

- **il limitatore si accende ogni volta che il guadagno è sopra 0 dB**, e non più solo con l'AGC. Senza, un'esclamazione con +12 dB arriverebbe al taglio netto di `ToPcm16` e l'interlocutore sentirebbe un gracchio;
- **il guadagno a 0 dB non tocca la catena**: con le altre due funzioni spente `MicrophoneProcessor` resta inattivo come oggi, e i campioni passano identici, bit per bit;
- **il passaggio da un valore all'altro si sfuma** lungo un pacchetto (20 ms), così una pressione della freccia mentre si parla non fa un clic.

**Con l'AGC acceso il cursore conta poco**, e il commento sotto il cursore lo dice. L'AGC porta comunque la voce verso −20 dBFS, quindi recupera quasi tutto quello che il cursore toglie o aggiunge. Il cursore torna utile solo se la voce resta debole anche con l'AGC, che non va oltre +24 dB.

L'alternativa sarebbe mettere il guadagno dopo l'AGC, come uno spostamento del livello finale. Lì avrebbe sempre effetto, ma con l'AGC già a −20 dBFS un +18 porterebbe la voce a ridosso del limitatore per tutto il tempo, con una voce schiacciata. Non conviene.

### 5.4 Dove si salva

Un campo nuovo in `MicrophoneProcessing`: `GainDb`, `float`, partenza `0`. Così:

- un file scritto dalle versioni precedenti non ha il campo e si legge 0: **nessun cambiamento per le postazioni installate**;
- `Sanitized()` lo riporta fra −12 e +18, e un valore non numerico in un file modificato a mano diventa 0, come già succede per il livello di riduzione del rumore;
- `IsActive` diventa vero anche con il solo guadagno diverso da zero;
- esportazione e importazione della configurazione lo portano con sé senza modifiche, perché `ConfigurationBundle` copia `MicrophoneProcessing` per intero;
- `MicrophoneProcessor.Apply` deve ricostruire solo il limitatore quando cambia «serve un limitatore», e **non** la riduzione del rumore o l'AGC quando cambia solo il guadagno. Altrimenti ogni pressione della freccia azzererebbe il livello raggiunto dall'AGC nel mezzo di una frase.

### 5.5 Quando vale: subito, mentre si sposta il cursore

Gli altri cursori valgono dal salvataggio, ma per il microfono la regolazione si fa ascoltando un'altra persona. L'operatore che non vede non ha un indicatore di livello da guardare: chiede all'interlocutore, sposta il cursore e richiede. Con il valore applicato solo al salvataggio, dato che Salva chiude la finestra, dovrebbe riaprire il pannello e ritrovare il cursore a ogni tentativo.

La proposta:

- **a ogni spostamento** il pannello manda al motore l'elaborazione salvata con il solo guadagno nuovo. Vale sulla chiamata in corso entro un pacchetto;
- **Salva** lo tiene, come oggi tutte le altre impostazioni;
- **Annulla, Esc o la chiusura della finestra rimettono il valore salvato**, sempre, anche se qualcosa va storto. È la stessa regola già scritta per la prova dei volumi in `ConVolumeDelPannelloAsync`: un guadagno provato a +18 e lasciato lì con Annulla resterebbe attivo mentre il pannello mostra il valore di prima.

### 5.6 Il commento sotto il cursore

Una riga in area live «cortese», come quella dell'elaborazione. **Non contiene il numero**: lo screen reader lo legge già sul cursore, e un'area live con il numero dentro cambierebbe a ogni pressione della freccia, facendo leggere ogni passo due volte. Così il commento parla solo quando cambia qualcosa che vale la pena sentire:

- a 0: «La voce che trasmetti passa com'è.»
- sopra 0: «La voce che trasmetti viene alzata, e con lei il rumore di fondo. I picchi vengono contenuti, così non gracchiano.»
- sotto 0: «La voce che trasmetti viene abbassata.»
- con l'AGC acceso e il cursore diverso da 0: si aggiunge «Il controllo automatico del livello è acceso: il livello finale lo decide lui, e il cursore conta poco.»
- con la proposta B, se serve: «In Windows questo microfono è al 25 per cento: se ti sentono piano, alzalo prima lì, dalle impostazioni audio di Windows», oppure l'avviso che in Windows il microfono è silenziato.

Il valore per chi guarda, «+6 dB», sta accanto al cursore e non è focalizzabile.

### 5.7 Che cosa non cambia

- **Il muto** azzera i campioni dopo, in `SendFrame`: con qualunque guadagno, in muto parte silenzio.
- **La registrazione della chiamata** prende la voce dopo il guadagno, cioè quella che l'interlocutore sente davvero. È quello che il commento in `SendFrame` promette.
- **In conferenza** il guadagno vale sulla propria voce verso entrambi; la voce dell'altro partecipante non viene toccata.
- **L'avviso di registrazione** è missato dopo e non viene toccato.
- **Il blocco della scheda Audio** con il criterio copre il nuovo cursore come gli altri controlli della scheda (verifica V4).

---

## 6. Proposte accessorie

### 6.1 B. Leggere il livello del microfono di Windows

Solo lettura, mai scrittura. `AudioEndpointVolume` del dispositivo di cattura, già disponibile in NAudio.Wasapi 3.1.0, dà il livello in percentuale e il muto.

- **Nel rapporto diagnostico**, accanto al nome del microfono: «livello in Windows 35 %, non silenziato». È la prima domanda da fare a chi segnala «mi sentono piano».
- **Nel commento sotto il cursore** (§5.6), solo quando c'è qualcosa da dire: microfono silenziato, oppure livello sotto il 50 %. **[DA VERIFICARE] V2:** la soglia va scelta guardando i livelli reali di qualche postazione.
- Se la lettura non riesce, perché il dispositivo non lo espone o non c'è, non si dice niente, e il rapporto scrive «non disponibile».

Mezza giornata. Va fatta insieme ad A, perché è quella che impedisce di usare il cursore per compensare un microfono silenziato al 10 % in Windows.

### 6.2 C. Misurare il livello a voce

Un pulsante «Misura il livello del microfono». Chiede di parlare per tre secondi, poi dice il risultato: «Livello buono», «Voce debole: alza il guadagno di circa 9 decibel», «Voce satura: abbassa il livello del microfono in Windows». Misura il microfono scelto, con il guadagno e l'elaborazione del pannello.

È il pezzo che renderebbe il cursore usabile **senza un interlocutore**. Costa però una cattura fuori dalla chiamata, che oggi non esiste: tutta la cattura vive dentro `SipAudioEndPoint`. Prima conviene vedere se bastano l'interlocutore o la prova dell'eco del centralino (V3).

### 6.3 Non proposto: tasti rapidi per il guadagno in chiamata

Non esistono tasti rapidi per i volumi, e il guadagno non è una regolazione da fare chiamata per chiamata. Con il cursore che vale subito (§5.5) non serve.

---

## 7. Decisioni da prendere

| # | Decisione | Proposta |
|---|---|---|
| D1 | Dove agisce il guadagno (§4) | Dentro BlindPhone. Il livello di Windows si legge (B) ma non si scrive (D) |
| D2 | Unità, intervallo e passi del cursore (§5.2) | Decibel, da −12 a +18, 1 dB per freccia e 6 per Pagina su e giù, partenza 0 |
| D3 | Posizione nella catena (§5.3) | In testa all'elaborazione, con il limitatore acceso ogni volta che il guadagno supera 0 dB |
| D4 | Quando vale (§5.5) | Subito, mentre si sposta il cursore; Annulla rimette sempre il valore salvato |
| D5 | Posizione nel pannello (§5.1) | Subito sotto la scelta del microfono, senza tasto di accesso |
| D6 | Dove si salva (§3, §5.4) | Campo nuovo `MicrophoneProcessing.GainDb`; il vecchio `Microphone.Volume` resta ignorato e documentato come tale |
| D7 | Lettura del livello di Windows (§6.1) | Farla insieme al cursore |
| D8 | Misura del livello a voce (§6.2) | Decidere dopo V3 |

---

## 8. Verifiche

Nessuna di queste richiede il centralino di produzione. V3 usa una chiamata di prova e va fatta da chi gestisce il centralino.

| # | Verifica | Quando | Esito che cambia qualcosa |
|---|---|---|---|
| V1 | Come NVDA e JAWS leggono un cursore WPF con valori negativi | Durante lo sviluppo, con lo stile nuovo | Se il segno si perde: valore in parole nel nome accessibile, o intervallo da 0 a 30 con lo zero a metà |
| V2 | Livello del microfono in Windows su tre o quattro postazioni reali | Prima di fissare la soglia del §6.1 | La soglia del commento |
| V3 | Con la prova dell'eco del centralino, se l'operatore riesce a trovare il guadagno giusto da solo **[DA VERIFICARE]** se e con quale codice il centralino la offre (su FreePBX di solito `*43`, su 3CX `*777`) | Dopo la build di debug | Se non ci riesce: fare C |
| V4 | Che il blocco della scheda Audio con il criterio renda il cursore non modificabile, e che Alt Z lo trovi per nome | Prova automatica e a mano sulla build di debug | Se non lo copre: aggiungerlo esplicitamente |
| V5 | Con +18 dB, la voce gridata non gracchia, e in muto parte silenzio | Prova automatica su segnale sintetico, poi a orecchio | Se il limitatore non basta: soffitto più basso |

---

## 9. Che cosa cambia nel codice

Per stimare lo sforzo, senza ancora scriverlo:

| File | Modifica |
|---|---|
| `Core/Domain/MicrophoneProcessing.cs` | Campo `GainDb`, limiti in `Sanitized()`, `IsActive` |
| `Audio/MicrophoneProcessor.cs` | Guadagno sfumato in testa a `Process`, limitatore legato a «AGC o guadagno sopra 0», ricostruzione solo della parte cambiata, `Describe()` con il guadagno |
| `Audio/NAudioEngine.cs` | Registro con il guadagno; con B, lettura di livello e muto del dispositivo di cattura |
| `Infrastructure/AudioSettingsApplier.cs` | Nessun volume nel registro per il microfono |
| `App/Temi/Stili.xaml` | Stile `GainSlider` |
| `App/SettingsWindow.xaml` e `.xaml.cs` | Cursore, valore accanto, commento in area live, applicazione mentre si sposta, ripristino all'Annulla, salvataggio |
| `App/DiagnosticSnapshotFactory.cs` | Guadagno e, con B, livello di Windows |
| `Core/Services/HelpBook.cs` | Le due voci sulla scheda Audio e su «mi sentono piano» |
| Prove | Estensione di `ElaborazioneMicrofonoTests`, `ElaborazioneMicrofonoDominioTests`, `ImpostazioniElaborazioneMicrofonoTests`, `PannelloElaborazioneMicrofonoTests`: 0 dB identico bit per bit, +6 dB raddoppia, nessun campione oltre il soffitto a +18, file vecchio letto a 0, Annulla che ripristina |

La telemetria non cambia: il dato «elaborazione del microfono attiva» esiste già e conterà anche il solo guadagno. Non si aggiunge nessun dato nuovo.
