# BlindPhone — Analisi per la pulizia del codice

**Documento tecnico complementare a [ARCHITETTURA.md](ARCHITETTURA.md) e a [ANALISI-BLINDPHONE.md](../ANALISI-BLINDPHONE.md)**

| | |
|---|---|
| **Versione** | 1.0 — 23 novembre 2026 |
| **Ambito** | Coerenza delle funzioni, codice mai eseguito, duplicazioni, file superflui nel repository |
| **Base di codice** | Ramo `versione-1.0.22`, commit `5887f57` (Versione 1.0.23). 11 progetti, circa 124.000 righe C# e XAML. Nessuna riga di codice è stata modificata per scrivere l'analisi (§1–§11); gli interventi decisi sono descritti in §12 |
| **Stato di partenza** | Compilazione senza errori, con i soli 10 avvisi `xUnit1031` dei test (§9.3). 2.529 test superati: 1.602 in `BlindPhone.Core.Tests`, 927 in `BlindPhone.Windows.Tests` |
| **Metodo** | Analizzatori del compilatore, analisi semantica di tutti i riferimenti fra progetti, ricerca dei corpi duplicati, verifica a mano di ogni voce (§2) |
| **Stato delle decisioni** | Prese con il committente il 23 novembre 2026, una per una: elenco in §10. Nessun intervento parte senza la decisione corrispondente |

> **Documenti collegati**
> - [ARCHITETTURA.md](ARCHITETTURA.md) — livelli e dipendenze fra progetti, a cui si attengono gli spostamenti proposti in §7
> - [CONTRIBUIRE-ACCESSIBILITA.md](CONTRIBUIRE-ACCESSIBILITA.md) — cita `LiveRegion.Update` (§5.2) e `CallCorrelator` (§5.4)
> - [ANALISI-PARCHEGGIO-CHIAMATE.md](ANALISI-PARCHEGGIO-CHIAMATE.md) — la ragione per cui `CallCorrelator` **non** si tocca (§5.4)

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Metodo](#2-metodo)
3. [Incoerenze funzionali](#3-incoerenze-funzionali)
4. [Interventi meccanici](#4-interventi-meccanici)
5. [Funzioni mai chiamate](#5-funzioni-mai-chiamate)
6. [Proprietà mai lette o solo scritte](#6-proprietà-mai-lette-o-solo-scritte)
7. [Duplicazioni](#7-duplicazioni)
8. [File del repository](#8-file-del-repository)
9. [Questioni strutturali fuori perimetro](#9-questioni-strutturali-fuori-perimetro)
10. [Decisioni](#10-decisioni)
11. [Piano di esecuzione e verifiche](#11-piano-di-esecuzione-e-verifiche)
12. [Esito degli interventi](#12-esito-degli-interventi)
- [Appendice A — Falsi positivi esclusi](#appendice-a--falsi-positivi-esclusi)
- [Appendice B — Membri usati solo dai test o dallo strumento di diagnostica](#appendice-b--membri-usati-solo-dai-test-o-dallo-strumento-di-diagnostica)

---

## 1. Sintesi

Il codice è in buono stato: tutti i membri pubblici hanno il commento XML (nessun avviso `CS1591`), le duplicazioni vere sono sei in tutto il prodotto, e il codice morto è poco e localizzato. La pulizia è quindi un lavoro piccolo. Quello che conta di più non è il codice superfluo, ma **tre funzioni che l'interfaccia promette e il codice non mantiene**:

| | Cosa vede l'operatore | Cosa succede davvero |
|---|---|---|
| **C1** | Nelle impostazioni sceglie *«Quanto dettaglio negli annunci»*: Principiante, Standard, Esperto | La scelta si salva, si esporta nei pacchetti di configurazione, e **non cambia nessun annuncio** |
| **C2** | Sceglie il trasferimento *«Con scelta esplicita: il tasto apre un elenco da scorrere con le frecce»* | Il trasferimento si comporta come la modalità predefinita a doppia pressione. **L'elenco non esiste** |
| **C3** | Stacca la cuffia durante una chiamata | Il motore audio passa agli altoparlanti e solleva l'evento, ma **nessuno lo ascolta**: la voce tace. L'interfaccia stessa dice che *va annunciato con priorità critica*, perché l'operatore potrebbe dire qualcosa di riservato a voce alta |

Per un operatore che non vede lo schermo, un'opzione che non fa niente è peggio di un'opzione che non c'è: la sceglie, non ha modo di accorgersi che è inerte, e attribuisce il comportamento a sé stesso. Queste tre voci vanno decise per prime (§3, decisioni D1–D3).

Il resto, in ordine di rischio:

| Categoria | Voci | Rischio | Sezione |
|---|---|---|---|
| Interventi meccanici: `using` superflui, campi mai letti, parametri inutilizzati | 18 | Nullo: li verifica il compilatore | §4 |
| Funzioni mai chiamate da nessun progetto | 20 | Basso: nessun chiamante, test inclusi | §5 |
| Proprietà mai lette, o scritte e mai lette | circa 50, di cui 18 da togliere | Basso, ma valore modesto | §6 |
| Duplicazioni | 6 gruppi | Basso: stesso comportamento, un posto solo | §7 |
| File alla radice senza riferimenti | 3 | Nullo | §8 |
| File troppo grandi, nomi misti italiano/inglese | 2 | Alto: **fuori perimetro**, solo segnalati | §9 |

**Stima complessiva** della pulizia, escluse C1–C3: circa una giornata, verifiche comprese. C1–C3 dipendono dalla decisione: rimuovere l'opzione costa un'ora ciascuna, realizzarla davvero da mezza giornata (C3) a due giornate (C1).

---

## 2. Metodo

### 2.1 Gli strumenti

1. **Analizzatori del compilatore.** Una copia del repository, estratta da `HEAD` in una cartella temporanea, è stata compilata con le regole di stile attive come avvisi: `IDE0005` (`using` superfluo), `IDE0051` e `IDE0052` (membro privato inutilizzato o mai letto), `IDE0059` (assegnazione inutile), `IDE0060` (parametro inutilizzato), `IDE0035` (codice irraggiungibile), `CA1823` (campo inutilizzato). Il repository non è stato toccato: nessun `.editorconfig` è stato aggiunto.

2. **Analisi semantica dei riferimenti.** Gli analizzatori vedono solo i membri privati. Per i membri pubblici e interni serve sapere se **qualche altro progetto** li usa. Un piccolo programma, costruito sulle librerie Roslyn già presenti nell'SDK, ha caricato tutti gli 11 progetti con i loro riferimenti reali — compresi i file `.g.cs` generati dal XAML, che contengono i gestori degli eventi dichiarati nelle finestre — e ha risolto ogni nome del codice al simbolo a cui punta. Per ogni tipo, metodo, proprietà, campo, evento e valore di enumerazione dichiarato in `src/` ha poi contato chi lo usa: il prodotto, i test, lo strumento di diagnostica, oppure nessuno. Ha tenuto conto di sostituzioni (`override`), implementazioni di interfaccia e metodi di estensione. Per proprietà e campi ha distinto le **letture** dalle **scritture**: una proprietà scritta e mai letta è un'informazione calcolata per nessuno.

3. **Corpi duplicati.** Lo stesso programma ha confrontato il corpo di ogni metodo, con i nomi dei parametri resi anonimi, per trovare la stessa funzione scritta due volte con nomi diversi.

4. **Verifica a mano.** Ogni voce di questo documento è stata riletta nel codice. Le voci che lo strumento segnalava ma che sono usate per vie che l'analisi statica non vede sono elencate nell'[Appendice A](#appendice-a--falsi-positivi-esclusi), con il motivo.

### 2.2 Cosa l'analisi non vede

- **Riflessione e serializzazione.** Le proprietà lette da `System.Text.Json`, dai binding XAML per nome o da `Enum.TryParse` sulle etichette dei `ComboBoxItem` risultano mai lette. Sono state escluse a mano (Appendice A). Per questo §6 va letta con più cautela di §5.
- **Uso futuro dichiarato.** Codice scritto per una funzione pianificata e non ancora agganciata (il caso di `CallCorrelator`) risulta morto. Lo è, oggi; se toglierlo sia giusto lo dice la pianificazione, non lo strumento.
- **Comportamento.** L'analisi dice che una funzione non è chiamata, non che il prodotto funzioni come dovrebbe. Le incoerenze di §3 sono emerse dall'incrocio fra le due cose: un'opzione dell'interfaccia (vista nel XAML) e il valore corrispondente mai letto (visto dallo strumento).

---

## 3. Incoerenze funzionali

### 3.1 C1 — Il livello di dettaglio degli annunci non ha effetto

**Dove si sceglie.** [SettingsWindow.xaml](../src/BlindPhone.App/SettingsWindow.xaml) riga 2371, *«Quanto dettaglio negli annunci»*, tre voci con `Tag` `Beginner`, `Standard`, `Expert`.

**Il percorso del valore.**

| Passaggio | Dove | Esito |
|---|---|---|
| L'impostazione si salva | `AppSettings.Accessibility.Verbosity` ([AppSettings.cs:714](../src/BlindPhone.Infrastructure/AppSettings.cs)) | Salvata, ed esportata nei pacchetti `.bpcfg` |
| Si copia nelle opzioni degli annunci | `AnnouncementOptions.Verbosity` ([App.xaml.cs:1360](../src/BlindPhone.App/App.xaml.cs), [LiveSettingsApplier.cs:205](../src/BlindPhone.App/LiveSettingsApplier.cs)) | **Mai letta** da `AnnouncementService` |
| Si passa al mappatore degli annunci di chiamata | `CallAnnouncementMapper._verbosity` ([CallAnnouncementMapper.cs:30](../src/BlindPhone.Core/Services/CallAnnouncementMapper.cs)) | **Mai letto**: `Map` non lo consulta (avviso `IDE0052`) |

I valori `VerbosityLevel.Beginner` e `VerbosityLevel.Expert` non compaiono in nessuna espressione del prodotto. [ANALISI-BLINDPHONE.md](../ANALISI-BLINDPHONE.md) riga 895 prevede anche una quarta voce, *Personalizzata*, che non esiste.

**Opzioni** (decisione D1):
- **a. Realizzare la funzione.** Il principiante sente in coda all'annuncio i tasti disponibili (*«Chiamata da Mario Rossi. Invio per rispondere, Esc per rifiutare»*); l'esperto sente solo il segnale acustico per gli eventi di routine. Tocca `CallAnnouncementMapper`, `AnnouncementTexts` e la copertura in `AnnouncementCoverageTests`. **Circa 2 giornate**, da progettare con chi usa il prodotto.
- **b. Togliere l'opzione.** Si toglie la casella dalle impostazioni, `VerbosityLevel`, il campo e i parametri. La voce `Verbosity` nei file di configurazione già salvati viene ignorata alla lettura. **Circa un'ora.**
- **c. Lasciare tutto e dichiararla** nella guida come *«in preparazione»*. Sconsigliata: resta un'opzione che non fa niente.

**Raccomandazione:** b ora, a come funzione a sé quando la si progetta. Togliere l'opzione non costa niente a nessuno, perché oggi non fa niente.

### 3.2 C2 — Il trasferimento «con scelta esplicita» non esiste

**Dove si sceglie.** [SettingsWindow.xaml](../src/BlindPhone.App/SettingsWindow.xaml) riga 1442, `Tag="ExplicitChoice"`: *«il tasto apre un elenco da scorrere con le frecce»*.

**Cosa succede.** [App.xaml.cs:1369](../src/BlindPhone.App/App.xaml.cs) converte il testo in `TransferInteractionMode.ExplicitChoice`. Ma [TransferOrchestrator.cs:904](../src/BlindPhone.Core/Services/TransferOrchestrator.cs) distingue soltanto `ProgressiveOnly`: ogni altro valore, quindi anche `ExplicitChoice`, segue la strada della doppia pressione. L'operatore che ha scelto l'elenco riceve il comportamento predefinito, e un secondo `F9` premuto per scorrere quello che crede un elenco **esegue un trasferimento cieco**.

È il caso più delicato dei tre: la differenza non è un annuncio in più o in meno, ma una chiamata trasferita senza consultazione.

**Opzioni** (decisione D2):
- **a. Realizzare l'elenco.** Una finestra o un elenco accessibile con due voci (*consulta prima*, *trasferisci subito*), come descritto nel commento di `TransferInteractionMode`. **Circa una giornata e mezza**, con le prove in `TransferOrchestratorTests`.
- **b. Togliere la voce** dalla casella e il valore dall'enumerazione. Un file di configurazione che contiene `"ExplicitChoice"` ricade già oggi sulla modalità predefinita (`Enum.TryParse` riesce, ma il valore non viene distinto; dopo la rimozione `TryParse` fallisce e si usa lo stesso predefinito). **Mezz'ora.**

**Raccomandazione:** b subito.

### 3.3 C3 — Il cambio di dispositivo audio non viene annunciato

**Cosa succede.** Quando un dispositivo audio sparisce durante l'uso, [NAudioEngine.cs:403](../src/BlindPhone.Audio/NAudioEngine.cs) (`HandleDeviceFailure`) sposta l'audio sul dispositivo predefinito e solleva `IAudioEngine.DeviceChanged`. Il testo da pronunciare esiste già: `AnnouncementTexts.AudioDeviceChanged` ([AnnouncementTexts.cs:911](../src/BlindPhone.Core/Speech/AnnouncementTexts.cs)), *«Cuffia scollegata, audio su Altoparlanti»*. Ma nessuna parte del prodotto si iscrive all'evento, e il testo non è mai usato. Solo un test ([VoceSulDispositivoDegliAnnunciTests.cs:325](../tests/BlindPhone.Windows.Tests/VoceSulDispositivoDegliAnnunciTests.cs)) lo ascolta.

Il commento dell'evento in [IAudioEngine.cs:92](../src/BlindPhone.Core/Abstractions/IAudioEngine.cs) dice già perché conta: *se la cuffia si scollega e l'audio passa agli altoparlanti, l'operatore deve saperlo prima di dire qualcosa di riservato a voce alta in un ufficio aperto.*

La cuffia HID con i pulsanti ha un suo annuncio di collegamento e scollegamento (`HeadsetMonitor`), ma riguarda i pulsanti, non la via dell'audio: una cuffia USB senza pulsanti, o un jack, non lo produce.

**Opzioni** (decisione D3):
- **a. Collegare l'annuncio.** In `App.xaml.cs`, all'avvio: iscriversi a `DeviceChanged` e annunciare `AnnouncementTexts.AudioDeviceChanged(e)` con priorità critica. Una prova in `VoceSulDispositivoDegliAnnunciTests`. **Circa mezza giornata.**
- **b. Togliere** evento e testo. Sconsigliata: è una protezione della riservatezza già progettata e quasi finita.

**Raccomandazione:** a. È l'unica voce di questo documento che **aggiunge** comportamento; la si propone perché il codice è già scritto per nove decimi e manca solo il collegamento.

### 3.4 Dipendenze fantasma nella finestra delle impostazioni

[SettingsWindow.xaml.cs:72–74](../src/BlindPhone.App/SettingsWindow.xaml.cs) riceve nel costruttore `ITelephonyEngine`, `IQueueProvider` e `PresenceMonitorService`, li conserva in tre campi e non li usa mai. Non è un difetto visibile, ma è un'incoerenza di progetto: chi legge il costruttore crede che le impostazioni parlino con il motore telefonico e con la coda, e non è vero. La finestra si costruisce dal contenitore dei servizi, quindi togliere i tre parametri non richiede di cambiare chiamanti. Decisione D4, insieme agli interventi meccanici di §4.

### 3.5 Parametri ignorati per scelta: si lasciano

`AnnouncementTexts.CallHeld(CallParty party)` e `CallResumed(CallParty party)` ([AnnouncementTexts.cs:206](../src/BlindPhone.Core/Speech/AnnouncementTexts.cs)) non usano `party`, e l'analizzatore lo segnala. Il commento spiega che il nome è stato tolto dalla frase deliberatamente, e la firma resta uguale a quella degli altri testi di chiamata. **Nessun intervento.**

---

## 4. Interventi meccanici

Comportamento invariato, verificato dal compilatore e dai test. Decisione D4: si fanno tutti insieme, oppure no.

### 4.1 Direttive `using` superflue (`IDE0005`)

| File | Riga |
|---|---|
| [App.xaml.cs](../src/BlindPhone.App/App.xaml.cs) | 11 |
| [LiveRegion.cs](../src/BlindPhone.App/LiveRegion.cs) | 1 |
| [MenuDellInterno.cs](../src/BlindPhone.App/MenuDellInterno.cs) | 1 |
| [TrayIcon.cs](../src/BlindPhone.App/TrayIcon.cs) | 1 |
| [NAudioEngine.cs](../src/BlindPhone.Audio/NAudioEngine.cs) | 7 |
| [UpdateService.cs](../src/BlindPhone.Infrastructure/UpdateService.cs) | 2 |
| [SipServerResolver.cs](../src/BlindPhone.Telephony/SipServerResolver.cs) | 3 |

### 4.2 Campi privati assegnati e mai letti (`IDE0052`)

| Campo | Dove | Nota |
|---|---|---|
| `MainWindow._speech` | [MainWindow.xaml.cs:250](../src/BlindPhone.App/MainWindow.xaml.cs) | Il parametro `speech` del costruttore serve solo a riempirlo: si tolgono entrambi. La finestra si costruisce dal contenitore dei servizi, quindi nessun chiamante cambia |
| `SettingsWindow._telephony`, `_queueProvider`, `_presence` | [SettingsWindow.xaml.cs:72](../src/BlindPhone.App/SettingsWindow.xaml.cs) | §3.4: si tolgono con i parametri |
| `SettingsWindow._csvHeaders` | [SettingsWindow.xaml.cs:4611](../src/BlindPhone.App/SettingsWindow.xaml.cs) | Scritto a riga 4845, mai letto |
| `ToneEarconPlayer._clock` | [ToneEarconPlayer.cs:41](../src/BlindPhone.Audio/ToneEarconPlayer.cs) | Il parametro `clock` del costruttore è facoltativo: si toglie con il campo, i chiamanti non lo passano |
| `CallCorrelator._clock` | [CallCorrelator.cs:83](../src/BlindPhone.Pbx.Yeastar/CallCorrelator.cs) | **Si lascia**: vedi §5.4 |
| `HidHeadsetDevice._canWrite` | [HidHeadsetDevice.cs:43](../src/BlindPhone.Infrastructure/HidHeadsetDevice.cs) | Il valore serve solo nel costruttore, per decidere se i LED sono comandabili (riga 99); il campo che lo conserva non è mai letto. Il parametro resta |
| `IntrusionMonitor._extension` | [IntrusionMonitor.cs:56](../src/BlindPhone.Core/Services/IntrusionMonitor.cs) | L'interno compare già nel registro al momento dell'avvio |
| `CallAnnouncementMapper._verbosity` | [CallAnnouncementMapper.cs:30](../src/BlindPhone.Core/Services/CallAnnouncementMapper.cs) | **Dipende da D1** |

### 4.3 Parametri inutilizzati di metodi privati (`IDE0060`)

| Parametro | Dove |
|---|---|
| `settings` di `BuildEngine` | [App.xaml.cs:1167](../src/BlindPhone.App/App.xaml.cs) |
| `now` di `BuildDetailedChangeText` | [QueueMonitorService.cs:248](../src/BlindPhone.Core/Services/QueueMonitorService.cs) |

### 4.4 Nei test

Il campo `SrtpFallbackTests.Now` ([SrtpFallbackTests.cs:29](../tests/BlindPhone.Core.Tests/SrtpFallbackTests.cs)) non è usato da nessun test.

---

## 5. Funzioni mai chiamate

Nessun riferimento nel prodotto, nei test o nello strumento di diagnostica. Ogni gruppo è una decisione a sé (D5–D9), perché alcune voci sono funzioni pianificate e non avanzi.

### 5.1 Superate da un'altra soluzione (D5)

| Membro | Dove | Perché è superato |
|---|---|---|
| `SettingsService.Export(string)` e `Import(string)` | [SettingsService.cs:654](../src/BlindPhone.Infrastructure/SettingsService.cs) | L'esportazione e l'importazione passano dai pacchetti `.bpcfg` di [ConfigurationBundle.cs](../src/BlindPhone.Infrastructure/ConfigurationBundle.cs), che hanno sezioni, blocchi e cifratura. Questi due metodi salvano l'intera configurazione in chiaro, senza le protezioni del pacchetto: lasciarli è anche un rischio, perché chi li trova li può riusare |
| Enumerazione `SupportDeliveryMode` (`SaveOnly`, `Email`, `Upload`) | [SupportPackage.cs:20](../src/BlindPhone.Infrastructure/SupportPackage.cs) | `SupportPackageService` ha un metodo per ciascuna via; l'enumerazione non è usata da nessuno |
| `LiveRegion.Update(TextBox, string)` | [LiveRegion.cs:59](../src/BlindPhone.App/LiveRegion.cs) | Tutte le 51 chiamate passano un `TextBlock`. La versione per `TextBox` è identica salvo il tipo |
| `HotkeyCommandCatalog.Label(HotkeyCommand)` | [HotkeyCommandCatalog.cs:240](../src/BlindPhone.Core/Services/HotkeyCommandCatalog.cs) | Si usano `Describe(...).Label` e il dizionario `Labels` |
| `HotkeyProfile.Clear()` | [HotkeyProfile.cs:65](../src/BlindPhone.Core/Services/HotkeyProfile.cs) | `ReplaceAll` svuota e riempie in un passo |
| `IntrusionMonitor.End()` | [IntrusionMonitor.cs:129](../src/BlindPhone.Core/Services/IntrusionMonitor.cs) | L'inclusione si chiude da sola alla fine della chiamata (`OnCallStateChanged`), che è la strada che copre tutti e tre i modi di chiuderla. `End` duplica quella logica senza chiamanti |
| `Call.UpdateRemoteParty(CallParty)` | [Call.cs:176](../src/BlindPhone.Core/Domain/Call.cs) | La controparte si risolve in rubrica **prima** di creare la chiamata (`party with { … }` in [CallSessionManager.cs:1705](../src/BlindPhone.Core/Services/CallSessionManager.cs)) e da allora non cambia: il metodo è rimasto senza chiamanti |

**Raccomandazione:** rimuovere tutto il gruppo. Per `Export`/`Import` la ragione è anche di sicurezza.

### 5.2 Comandi del motore simulato (D6)

[FakeTelephonyEngine.cs:260–301](../src/BlindPhone.Telephony/FakeTelephonyEngine.cs) ha quattro *comandi di simulazione* — `SimulateIncomingCall`, `SimulateProgress`, `SimulateTransferOutcome`, `SimulateRegistration` — più la proprietà `OutboundOutcome` (riga 95, mai letta né scritta) e `ConferencedCallIds` (riga 214, scritta e mai letta). Il motore simulato è quello che parte quando manca l'account SIP ([App.xaml.cs:1175](../src/BlindPhone.App/App.xaml.cs)), ma nessuno lo pilota: i test del core usano un proprio `FakeEngine`, per ragioni spiegate in [FakeEngine.cs](../tests/BlindPhone.Core.Tests/FakeEngine.cs), e i test Windows usano solo `SimulatedReplyDelay`.

**Opzioni:** a. rimuovere i comandi e le due proprietà; b. lasciarli per una futura modalità dimostrativa. **Raccomandazione:** a. Se la modalità dimostrativa arriverà, avrà bisogno di un suo pilota, e i comandi si riscrivono in un'ora.

### 5.3 Funzioni pianificate mai completate (D7)

| Membro | Dove | Funzione a cui apparteneva |
|---|---|---|
| `IContactRepository.GetBySpeedDialAsync` e la sua implementazione | [IContactRepository.cs:43](../src/BlindPhone.Core/Abstractions/IContactRepository.cs), [SqliteContactRepository.cs:300](../src/BlindPhone.Contacts/SqliteContactRepository.cs) | *Chiamata rapida* ([ANALISI-BLINDPHONE.md](../ANALISI-BLINDPHONE.md) §10.2). Il campo `SpeedDialSlot` si salva nell'archivio, ma nessun comando lo usa |
| `IContactRepository.UpdatePresenceAsync` e la sua implementazione | [IContactRepository.cs:56](../src/BlindPhone.Core/Abstractions/IContactRepository.cs), [SqliteContactRepository.cs:440](../src/BlindPhone.Contacts/SqliteContactRepository.cs) | Presenza salvata in rubrica. La presenza oggi vive in memoria in `PresenceMonitorService`, che è la scelta giusta: uno stato che cambia ogni secondo non va scritto su un archivio cifrato |
| `SipAccountOptions.BackupRegistrar` | [SipAccountOptions.cs:112](../src/BlindPhone.Telephony/SipAccountOptions.cs) | Registrar di riserva. Mai impostato né letto: la ridondanza oggi passa dai record SRV ([SipServerResolver.cs](../src/BlindPhone.Telephony/SipServerResolver.cs)) |

**Raccomandazione:** rimuovere `UpdatePresenceAsync` (la scelta architetturale è già un'altra) e `BackupRegistrar` (superato dai record SRV). Per `GetBySpeedDialAsync` decide il committente: se la chiamata rapida è ancora in programma, si lascia.

### 5.4 Codice dormiente per scelta: si lascia

`CallCorrelator` ([CallCorrelator.cs](../src/BlindPhone.Pbx.Yeastar/CallCorrelator.cs)) non è usato da nessuno: `RegisterLocalCall`, `ForgetLocalCall` e `Correlate` risultano mai chiamati, e il campo `_clock` mai letto. Ma [ANALISI-PARCHEGGIO-CHIAMATE.md](ANALISI-PARCHEGGIO-CHIAMATE.md) §4 e §6 lo prevedono come pezzo del parcheggio, e la stima di quel documento conta il fatto che esista. **Nessun intervento**, compreso `_clock`, che servirà a scartare i candidati scaduti.

### 5.5 Testi e costanti isolati (D8)

| Membro | Dove | Nota |
|---|---|---|
| `AnnouncementTexts.AudioDeviceChanged` | [AnnouncementTexts.cs:911](../src/BlindPhone.Core/Speech/AnnouncementTexts.cs) | **Dipende da D3**: se si collega l'annuncio, diventa usato |
| `MainWindowLayout.DialerRow` | [MainWindowLayout.cs:71](../src/BlindPhone.App/MainWindowLayout.cs) | Le altre righe della griglia sono costanti usate; questa no, perché la riga della composizione non si sposta. **Si lascia**: descrive la griglia insieme alle altre, e toglierla renderebbe la tabella incompleta |
| `HidNative.ErrorOperationAborted` | [HidNative.cs:54](../src/BlindPhone.Infrastructure/HidNative.cs) | Costante Win32 accanto a quelle usate. **Si lascia** per la stessa ragione |

---

## 6. Proprietà mai lette o solo scritte

Qui il valore della pulizia è più basso e il rischio di sbagliare più alto (§2.2). Le proprietà dei *record* di dominio e degli argomenti degli eventi descrivono un fatto per intero, e una proprietà che oggi nessuno legge non è un costo: toglierla cambia il costruttore di ogni chiamante. Si propone di intervenire **solo** sul gruppo 6.1.

### 6.1 Da togliere (D9)

| Proprietà | Dove | Stato |
|---|---|---|
| `LdapOptions.SyncIntervalMinutes`, `LdapOptions.PasswordSecretKey` | [LdapOptions.cs:218, 247](../src/BlindPhone.Contacts/Ldap/LdapOptions.cs) | Scritte e mai lette: l'intervallo e la chiave del segreto si leggono da `ContactsSettings`, che è la fonte vera. Copiarle nelle opzioni del lettore duplica la configurazione |
| `SqlServerOptions.SyncIntervalMinutes`, `SqlServerOptions.PasswordSecretKey` | [SqlServerOptions.cs:41, 63](../src/BlindPhone.Contacts/SqlServer/SqlServerOptions.cs) | Stessa situazione |
| `CertificateTrustStore.Path_`, `CrashReporter.Directory_` | [CertificateTrustStore.cs:56](../src/BlindPhone.Infrastructure/CertificateTrustStore.cs), [CrashReporter.cs:69](../src/BlindPhone.Infrastructure/CrashReporter.cs) | Mai lette; il nome con il trattino basso finale è a sua volta fuori convenzione |
| `ThemeService.Current` | [ThemeService.cs:66](../src/BlindPhone.App/ThemeService.cs) | Mai letta |
| `SipAudioEndPoint.IsRecordingCall`, `CallRecordingDuration` | [SipAudioEndPoint.cs:1589, 1595](../src/BlindPhone.Audio/SipAudioEndPoint.cs) | Mai lette: lo stato della registrazione lo tiene `CallRecordingController` |
| `CallSessionManager.HandledCallCount`, `DutyStatusService.ServiceStartedAt` | [CallSessionManager.cs:1783](../src/BlindPhone.Core/Services/CallSessionManager.cs), [DutyStatusService.cs:57](../src/BlindPhone.Core/Services/DutyStatusService.cs) | Mai lette |
| `YeastarApiClient.IsAuthenticated`, `YeastarEventStream.IsConnected` | [YeastarApiClient.cs:145](../src/BlindPhone.Pbx.Yeastar/YeastarApiClient.cs), [YeastarEventStream.cs:166](../src/BlindPhone.Pbx.Yeastar/YeastarEventStream.cs) | Mai lette. **Da valutare** con [ANALISI-PARCHEGGIO-CHIAMATE.md](ANALISI-PARCHEGGIO-CHIAMATE.md): il parcheggio deve sapere se l'API è disponibile prima di offrire il comando, e potrebbe usarle |
| `ChatWindow.Peer`, `CallHistoryRow.Entry`, `ContactsSyncResult.Written`, `AccountSwitchResult.Success` | finestre in `BlindPhone.App` | Mai lette |
| `CallParty.IsKnownContact` | [CallParty.cs:46](../src/BlindPhone.Core/Domain/CallParty.cs) | Scritta dal gestore delle chiamate, letta solo dai test. **Da verificare** prima di toglierla: è il genere di informazione che un annuncio futuro vorrebbe |

### 6.2 Da lasciare

Proprietà di *record* di dominio o di argomenti di eventi, mai lette oggi ma parte della descrizione del fatto: `QueueSnapshot.RingingCount`, `ActiveCount`, `CapturedAt`, `IsAuthoritative`; `QueuedCaller.Priority`; `AgentState.ReasonCode`, `CanReceiveQueueCalls`; `PauseReason.Code`; `SipRegistrationState.ChangedAt`; `DialogReference.ObservedAt`; `CertificateVerdict.AskedOperator`; `AudioDeviceInfo.IsCapture`; `PresenceChangedEventArgs.At`; `TransferProgressEventArgs.Detail`; `AnnouncementDroppedEventArgs.Announcement`; `QueueProviderCapabilities.CanManageAgentState`; `IReachabilityProbe.Domain`; `Call.History`, `Call.SipCallId`, `Call.PbxCallId` (questi ultimi due serviranno alla correlazione, §5.4); `TransferSession.Outcome`, `StartedAt`; `YeastarApiException.ErrorCode`; `ConferenceOptions.Default`; `PresenceSubscriptionPolicy.Accepted`; `InstantMessagingService.IsAvailable`; `QueueMonitorService.Current`; `UpdateService.Architecture`; `SupportPackageService.DataDirectory`; `CorrelationResult.IsUsable`.

`AppSettings.Language` merita una riga a parte: è un'impostazione salvata che nessuno legge, perché il prodotto ha una lingua sola. Si lascia: la serializzazione la conserva, e toglierla non porta niente.

---

## 7. Duplicazioni

La ricerca dei corpi identici ha trovato sei gruppi. Decisione D10.

### 7.1 «Solo le cifre di un interno», cinque copie (sei, §12.2)

```csharp
x is null ? string.Empty : new string([.. x.Where(char.IsAsciiDigit)])
```

| Copia | Dove | Visibilità |
|---|---|---|
| `ColleagueRoster.Normalize` | [ColleagueRoster.cs:101](../src/BlindPhone.Core/Domain/ColleagueRoster.cs) | pubblica |
| `PresenceMonitorService.Normalize` | [PresenceMonitorService.cs:426](../src/BlindPhone.Core/Services/PresenceMonitorService.cs) | privata |
| `SipPresenceSource.Normalize` | [SipPresenceSource.cs:491](../src/BlindPhone.Telephony/SipPresenceSource.cs) | privata |
| `ContactsWindow.SameExtension` → `Cifre` | [ContactsWindow.xaml.cs:396](../src/BlindPhone.App/ContactsWindow.xaml.cs) | locale |
| `ExtensionSearch.DigitsOf` | [ExtensionSearch.cs:113](../src/BlindPhone.Core/Services/ExtensionSearch.cs) | privata, senza il controllo del `null` |

Il commento è lo stesso in tre file: *il centralino può riportare l'interno con spazi o punteggiatura*. È esattamente la regola che deve stare in un posto solo, perché se una copia cambia (per esempio per accettare l'asterisco dei codici di servizio) le altre continuano a confrontare in un altro modo, e lo stato di un collega arriva e non viene attribuito.

**Proposta:** una funzione sola in `BlindPhone.Core` — si propone `ColleagueRoster.Normalize`, già pubblica, oppure una nuova classe statica `ExtensionDigits` in `Core/Domain` se si preferisce un nome che non leghi la regola ai colleghi — e le altre quattro la chiamano. `Telephony` e `App` dipendono già da `Core` ([ARCHITETTURA.md](ARCHITETTURA.md)).

### 7.2 «Chiave di confronto di un numero: le ultime nove cifre», due copie

[SqliteContactRepository.cs:679](../src/BlindPhone.Contacts/SqliteContactRepository.cs) (`NormalizeNumber`) e [CallCorrelator.cs:223](../src/BlindPhone.Pbx.Yeastar/CallCorrelator.cs) (`Normalize`) sono identiche, commento compreso. **Proposta:** una funzione in `Core` accanto a `CallerIdentity.Normalize` ([CallerIdentity.cs:43](../src/BlindPhone.Core/Domain/CallerIdentity.cs)), che è la forma per *comporre* un numero mentre questa è la forma per *confrontarlo*.

### 7.3 `char.IsDigit` e `char.IsAsciiDigit`

Il prodotto usa `char.IsAsciiDigit` in 37 punti e `char.IsDigit` in 10. La differenza: `IsDigit` accetta anche le cifre di altri alfabeti (arabe, devanagari…), che in un numero di telefono non hanno senso e che `SpeechFormatter.Digits` poi pronuncerebbe in modo imprevedibile. Le 10 occorrenze sono in [SqliteContactRepository.cs](../src/BlindPhone.Contacts/SqliteContactRepository.cs) (211, 683), [InstantMessagingService.cs:268](../src/BlindPhone.Core/Services/InstantMessagingService.cs), [TransferOrchestrator.cs:1642](../src/BlindPhone.Core/Services/TransferOrchestrator.cs), [AnnouncementTexts.cs](../src/BlindPhone.Core/Speech/AnnouncementTexts.cs) (143, 144), [SpeechFormatter.cs](../src/BlindPhone.Core/Speech/SpeechFormatter.cs) (63, 126), [CallCorrelator.cs:227](../src/BlindPhone.Pbx.Yeastar/CallCorrelator.cs), [SipTelephonyEngine.cs:3284](../src/BlindPhone.Telephony/SipTelephonyEngine.cs). **Proposta:** tutte a `IsAsciiDigit`. Effetto pratico nullo sui numeri reali.

**Attenzione per `SqliteContactRepository.cs:683`:** la chiave calcolata lì è salvata nell'archivio. Con cifre ASCII, l'unico caso reale, il risultato è identico; non serve ricalcolare niente.

### 7.4 Conversione dei modificatori di tastiera, due copie

`ToHotkeyModifiers(ModifierKeys)` è identica in [HotkeyCaptureWindow.xaml.cs:139](../src/BlindPhone.App/HotkeyCaptureWindow.xaml.cs) e [MainWindow.xaml.cs:6150](../src/BlindPhone.App/MainWindow.xaml.cs). **Proposta:** una sola funzione `internal static` in `BlindPhone.App` (il tipo `ModifierKeys` è di WPF, quindi non può scendere in `Core`).

### 7.5 Duplicazioni troppo piccole per intervenire

- `Report(string)` in [SipAccountsWindow.xaml.cs:235](../src/BlindPhone.App/SipAccountsWindow.xaml.cs) e [SupportReportWindow.xaml.cs:222](../src/BlindPhone.App/SupportReportWindow.xaml.cs): due righe, ognuna sulla propria casella di stato.
- `DisposeAsync` di [SwitchableQueueProvider.cs:209](../src/BlindPhone.Core/Services/SwitchableQueueProvider.cs) e [SwitchableTelephonyEngine.cs:389](../src/BlindPhone.Telephony/SwitchableTelephonyEngine.cs): stessa forma, tipi diversi.
- `Start` e `OnRetryDue` di [SipMessageWaitingSource.cs](../src/BlindPhone.Telephony/SipMessageWaitingSource.cs) (righe 139 e 435): stessa condizione di sottoscrizione, ma due momenti diversi con due commenti diversi.

**Nessun intervento.**

---

## 8. File del repository

Decisione D11.

| File | Contenuto | Riferimenti | Proposta |
|---|---|---|---|
| [implementa_blf.md](../implementa_blf.md) | Istruzioni per realizzare il BLF **lato server**: un server SIP proprietario in .NET 9 che riceve `SUBSCRIBE` e invia `NOTIFY`. BlindPhone è un client: il suo BLF è in [SipPresenceSource.cs](../src/BlindPhone.Telephony/SipPresenceSource.cs) e [SipDialogPresence.cs](../src/BlindPhone.Core/Services/SipDialogPresence.cs), e funziona al contrario | Nessuno | Rimuovere. Descrive un altro prodotto, con una versione di .NET non più in uso |
| `bct2.wav` | Audio di 96 KB alla radice | Nessuno: né il codice né l'installatore lo nominano | Rimuovere, salvo che sia un campione di prova da conservare (in quel caso: `tests/`) |
| `glifi.json` | Contiene solo `{}` | Nessuno | Rimuovere |

Tutti e tre sono entrati con il primo commit (`4bd8eeb`) e da allora non sono stati toccati.

**Fuori dal repository, solo sulla postazione di sviluppo:** le cartelle `obj/*/net9.0-windows` sono residui della banda .NET 9, tolta a settembre 2026 ([Directory.Build.props](../Directory.Build.props)). Non sono versionate (`.gitignore`), occupano spazio e confondono una ricerca nel codice. Si cancellano con `obj/` intere, senza effetto sul repository.

---

## 9. Questioni strutturali fuori perimetro

Segnalate perché l'analisi le ha incontrate, ma **non** sono pulizia: ognuna è un lavoro a sé, da decidere e pianificare separatamente.

### 9.1 Due file molto grandi

| File | Righe |
|---|---|
| [SettingsWindow.xaml.cs](../src/BlindPhone.App/SettingsWindow.xaml.cs) | 6.457 |
| [MainWindow.xaml.cs](../src/BlindPhone.App/MainWindow.xaml.cs) | 6.202 |

Il resto del prodotto sta sotto le 3.500 righe per file. Una divisione in classi `partial`, una per sezione delle impostazioni e una per pannello della finestra principale, renderebbe il codice più leggibile senza cambiare il comportamento. È un intervento ampio, con molte righe spostate e quindi una revisione faticosa: **non lo si propone in questa pulizia**.

### 9.2 Nomi misti italiano e inglese

Il codice più recente ha nomi italiani (`GruppoDiSchede`, `RicercaImpostazioni`, `MenuDellInterno`, `FinestreNonModali`), quello più vecchio inglesi. Rinominare tutto in una lingua toccherebbe centinaia di file e la cronologia di ciascuno. **Si sconsiglia.** Se si vuole una regola, la si scriva in [CONTRIBUIRE-ACCESSIBILITA.md](CONTRIBUIRE-ACCESSIBILITA.md) per il codice nuovo.

### 9.3 Avvisi `xUnit1031` nei test

Dieci test di [AudioASensoUnicoTests.cs](../tests/BlindPhone.Core.Tests/AudioASensoUnicoTests.cs) aspettano un `Task` in modo bloccante (`.Result`, `.Wait()`). Sono gli unici avvisi della compilazione. Trasformarli in test `async` è meccanico; lo si può fare con D4 se si vuole una compilazione senza avvisi.

---

## 10. Decisioni

| ID | Domanda | Raccomandazione | Decisione |
|---|---|---|---|
| **D1** | Livello di dettaglio degli annunci (§3.1): realizzare, togliere, lasciare? | Togliere l'opzione ora | **Realizzare** la funzione. Il comportamento di ciascun livello si concorda prima di scrivere il codice |
| **D2** | Trasferimento con scelta esplicita (§3.2): realizzare o togliere? | Togliere la voce subito | **Togliere** la voce e il valore |
| **D3** | Annuncio del cambio di dispositivo audio (§3.3): collegare o togliere? | Collegare | **Collegare** l'annuncio |
| **D4** | Interventi meccanici (§4), compresi i tre parametri fantasma di §3.4 e, facoltativo, gli avvisi di §9.3 | Sì, tutti | **Sì, tutti**, esclusi gli avvisi `xUnit1031` di §9.3 |
| **D5** | Funzioni superate (§5.1) | Rimuovere | **Rimuovere** tutte |
| **D6** | Comandi del motore simulato (§5.2) | Rimuovere | **Rimuovere** |
| **D7** | Funzioni pianificate (§5.3): chiamata rapida, presenza in rubrica, registrar di riserva | Rimuovere presenza e registrar; chiamata rapida a giudizio del committente | **Rimuovere solo** `UpdatePresenceAsync`. `GetBySpeedDialAsync` e `BackupRegistrar` restano |
| **D8** | Testi e costanti isolati (§5.5) | Si lasciano, salvo il testo che dipende da D3 | **Si lasciano**; il testo diventa usato con D3 |
| **D9** | Proprietà mai lette (§6.1) | Rimuovere il gruppo 6.1, lasciare 6.2 | **Si lascia tutto** |
| **D10** | Duplicazioni (§7.1–7.4) | Unificare | **Unificare** in una nuova classe `PhoneDigits` in `Core/Domain`; `ToHotkeyModifiers` in una funzione interna di `App`; `IsDigit` → `IsAsciiDigit` |
| **D11** | File alla radice (§8) | Rimuovere tutti e tre | **Rimuovere** tutti e tre |

Decisioni prese con il committente il 23 novembre 2026.

---

## 11. Piano di esecuzione e verifiche

### 11.1 Ordine

Gli interventi si fanno in fasi, dalla meno rischiosa alla più rischiosa, e ciascuna si chiude con compilazione e test verdi prima di passare alla successiva. Una fase la cui decisione è *no* si salta.

| Fase | Contenuto | Decisioni |
|---|---|---|
| 1 | Interventi meccanici | D4 |
| 2 | Funzioni mai chiamate e proprietà mai lette | D5, D6, D7, D8, D9 |
| 3 | Duplicazioni | D10 |
| 4 | File alla radice | D11 |
| 5 | Incoerenze funzionali | D1, D2, D3 |

Le incoerenze funzionali stanno per ultime non perché contino meno, ma perché sono le uniche che cambiano quello che l'operatore sente: è meglio che arrivino su un codice già pulito, in una modifica che si legge da sola.

### 11.2 Verifiche a ogni fase

1. `dotnet build BlindPhone.sln` senza errori e senza avvisi nuovi.
2. `dotnet test BlindPhone.sln`: i 2.529 test di partenza tutti superati. Un test che diventa inutile perché verificava una funzione rimossa si toglie insieme alla funzione, e il conteggio lo dichiara.
3. Di nuovo gli analizzatori di §2.1: le voci della fase non compaiono più.
4. Per le fasi 1, 2 e 3 il comportamento non cambia. Per la fase 5, una prova a mano con lo screen reader della voce interessata.

### 11.3 Cosa resta fuori

Nessuna modifica a: installatore, script in `tools/`, documenti di integrazione dei centralini, note di versione in `dist/`. Le voci di [ANALISI-BLINDPHONE.md](../ANALISI-BLINDPHONE.md) che descrivono funzioni tolte (per esempio la verbosità a riga 895) si aggiornano nella stessa fase che le toglie.

---

## 12. Esito degli interventi

Eseguiti il 23 novembre 2026, nell'ordine di §11.1, con compilazione e test a ogni fase. Nessun commit: le modifiche sono nella copia di lavoro del ramo `versione-1.0.22`.

### 12.1 Risultato

| | Prima | Dopo |
|---|---|---|
| Test superati | 2.529 | **2.557** (28 nuovi, nessuno tolto) |
| Avvisi di compilazione | 10 (`xUnit1031`) | 10, gli stessi (§9.3, escluso da D4) |
| Avvisi degli analizzatori di §2.1 | 23 | 3, tutti lasciati per scelta: i parametri `party` di §3.5 e `CallCorrelator._clock` di §5.4 |

### 12.2 Cosa è stato fatto, fase per fase

| Fase | Decisioni | Interventi |
|---|---|---|
| 1 | D4 | Tolti 7 `using`, i campi mai letti di §4.2 (con i parametri del costruttore che servivano solo a riempirli), i parametri di §4.3, il campo di test di §4.4. Un ottavo `using`, in `MainWindow.xaml.cs`, è diventato superfluo togliendo `_speech` ed è stato tolto anche lui |
| 2 | D5, D6, D7 | Tolte le funzioni di §5.1 e i comandi di simulazione di §5.2. Nel motore simulato tre eventi non vengono più sollevati da nessuno: sono dichiarati con lo stesso `#pragma` già usato nel file, con il motivo. `RemoteParty` di `Call` è diventata di sola lettura, perché nessuno la cambia più dopo la creazione. Tolta `UpdatePresenceAsync` dall'interfaccia, dall'archivio e dai tre archivi finti dei test |
| 3 | D10 | Nuova classe [PhoneDigits.cs](../src/BlindPhone.Core/Domain/PhoneDigits.cs) con `Only` (sole cifre) e `MatchKey` (chiave di confronto a nove cifre). Le copie erano **sei**, non cinque: la sesta era `AnnouncementTexts.SameNumber`, che per di più usava `IsDigit`. `ToHotkeyModifiers` è in [TastiModificatori.cs](../src/BlindPhone.App/TastiModificatori.cs). Tutti i `char.IsDigit` sono diventati `IsAsciiDigit` |
| 4 | D11 | Tolti `implementa_blf.md`, `bct2.wav`, `glifi.json`. Restano recuperabili dalla cronologia |
| 5 | D2, D3 | Tolta la voce «Con scelta esplicita» dalla casella e `ExplicitChoice` dall'enumerazione; il commento di `TransferInteractionMode` dice perché, e un file di configurazione che la contiene ricade sulla modalità predefinita. Nuovo [AudioDeviceMonitor.cs](../src/BlindPhone.Core/Services/AudioDeviceMonitor.cs): annuncio critico del cambio di dispositivo, attivato all'avvio. 4 test in [CambioDispositivoAudioTests.cs](../tests/BlindPhone.Core.Tests/CambioDispositivoAudioTests.cs) |
| — | D1 | Livello di dettaglio realizzato come concordato (§12.3). 24 test in [LivelloDiDettaglioTests.cs](../tests/BlindPhone.Core.Tests/LivelloDiDettaglioTests.cs) |

### 12.3 Il livello di dettaglio, come è stato realizzato

Scelte prese con il committente prima di scrivere il codice:

| Livello | Comportamento |
|---|---|
| **Principiante** | In coda all'annuncio si dicono i tasti che servono in quel momento, presi dal profilo attivo nel momento dell'annuncio. Mentre squilla: *«… F2 risponde, F3 rifiuta»*. Appena in linea, anche quando risponde chi è stato chiamato: *«… F4 attesa, F9 trasferisce, F3 chiude»*. In pausa: *«Chiamata in pausa. F4 la riprende»*. In modalità semplificata si nominano *più* e *diviso*, come nella guida; il trasferimento lì è comporre e poi Invio, e non si suggerisce. La riga braille non porta i tasti |
| **Standard** | Invariato |
| **Esperto** | Pausa, ripresa, risposta data dall'operatore, rifiuto, annullamento e risposta dell'interlocutore a una chiamata fatta da qui si sentono solo come segnale acustico. Riga braille e registro degli annunci si aggiornano; *Ripeti l'ultimo annuncio* li dice a voce. Tutto ciò che arriva da fuori senza essere atteso resta a voce. **Con i segnali acustici spenti, Esperto si comporta come Standard** |

Come è fatto: il livello si applica in un punto solo, [CallAnnouncementMapper.cs](../src/BlindPhone.Core/Services/CallAnnouncementMapper.cs), sopra la tabella Standard che non è cambiata. L'annuncio «solo segnale» è la nuova proprietà `Announcement.EarconOnly`, che [AnnouncementService.cs](../src/BlindPhone.Core/Accessibility/AnnouncementService.cs) tratta suonando il segnale, aggiornando braille e registro e non sollevando `Spoken`. I nomi dei tasti li dà [CallKeyHints.cs](../src/BlindPhone.Core/Services/CallKeyHints.cs). `AnnouncementOptions.Verbosity`, la copia del valore che nessuno leggeva, è stata tolta. Il testo della casella nelle impostazioni descrive ora il comportamento reale.

**Da provare a mano** con lo screen reader (§11.2 punto 4): i tre livelli su una chiamata vera, e lo stacco della cuffia durante una conversazione. I test verificano gli annunci prodotti, non come li rende NVDA o JAWS.

### 12.4 Emerso durante gli interventi, da decidere

| | Dove | Cosa |
|---|---|---|
| **N1** | [FakeTelephonyEngine.cs](../src/BlindPhone.Telephony/FakeTelephonyEngine.cs), `RejectBlindTransfer` | Come i comandi di §5.2, nessuno la imposta mai: il ramo che respinge il trasferimento cieco in modalità simulata non si esegue. Stessa famiglia di D6 |
| **N2** | [NAudioEngine.cs](../src/BlindPhone.Audio/NAudioEngine.cs), `TryGetDefaultDeviceName` | Quando sparisce il microfono, il nome del dispositivo «di riserva» è quello dell'uscita predefinita, non dell'ingresso: la frase sarebbe falsa. Per questo `AudioDeviceMonitor` non annuncia la via del microfono. Correggere il nome permetterebbe di annunciare anche un microfono separato che si stacca |
| **N3** | [SqliteContactRepository.cs](../src/BlindPhone.Contacts/SqliteContactRepository.cs), colonna `presence` | Senza `UpdatePresenceAsync` nessuno la scrive più — ma nessuno la scriveva nemmeno prima, perché il metodo non era chiamato. `Contact.Presence` letto dall'archivio vale sempre «sconosciuto». Togliere la colonna vuol dire cambiare lo schema di un archivio cifrato: non lo si è fatto |

---

## Appendice A — Falsi positivi esclusi

Simboli che lo strumento segnalava come mai usati, e che invece sono usati per vie che l'analisi statica non vede.

| Simboli | Perché sono usati |
|---|---|
| `GridNavigation.SetTabLeavesTable` / `GetTabLeavesTable`, `GruppoDiSchede.SetTitolo` / `GetTitolo` | Metodi d'accesso delle proprietà associate: WPF li chiama quando il XAML scrive `app:GridNavigation.TabLeavesTable` ([Stili.xaml:852](../src/BlindPhone.App/Temi/Stili.xaml)) o `app:GruppoDiSchede.Titolo` ([SettingsWindow.xaml:504](../src/BlindPhone.App/SettingsWindow.xaml)) |
| Proprietà delle righe delle tabelle: `CallHistoryRow`, `ContactRow`, `ColleagueRow`, `QueueRow`, `ConversationRow`, `ChatLine`, `HotkeyRow`, `CodecEntry`, `AccountRow`, `VoceDiRicerca`, `SectionChoice` | Lette dai binding del XAML per nome |
| `DialerSuggestion.this[string]` | Letto dal binding `[{campo.Id}]` costruito in codice ([MainWindow.xaml.cs:1169](../src/BlindPhone.App/MainWindow.xaml.cs)) |
| `TestoDellaCella.Instance` | Letto dal XAML con `x:Static` |
| Campi delle strutture `WINTRUST_DATA`, `WINTRUST_FILE_INFO`, `MapiMessage`, `MapiRecipDesc`, `MapiFileDesc`, `HiddAttributes`, `HidNative.Caps` | Disposizione in memoria delle strutture passate alle API di Windows: togliere un campo sposta gli altri |
| `YeastarQueueCallStatusResponse.RingingList`, `ActiveList`, `HotkeyProfileDocument.SchemaVersion`, `ConfigurationBundle.Versione`, `ConfigurationBundle.CreatoSu` | Letti o scritti dal serializzatore JSON |
| `TransferInteractionMode.ExplicitChoice`, `VerbosityLevel.Beginner`, `VerbosityLevel.Expert` | Convertiti dal testo del `Tag` di un `ComboBoxItem` con `Enum.TryParse`. Sono usati **in ingresso**, ma mai **distinti** dalla logica: è proprio l'oggetto di §3.1 e §3.2 |
| `FileLoggerProvider.RetentionDays` | Il valore scritto finisce in un campo che la pulizia dei registri legge |
| `TrayIcon.MenuLabels` | Interna, letta dai test dell'area di notifica |

## Appendice B — Membri usati solo dai test o dallo strumento di diagnostica

Non sono codice morto: sono **punti di osservazione** per le prove o per [BlindPhone.Diagnostics](../tools/BlindPhone.Diagnostics/Program.cs). Si elencano perché chi modifica uno di questi membri sappia che il prodotto non lo usa, e che un cambiamento si vede solo nei test. **Nessun intervento proposto.**

**Solo dai test (43):** `ContactsSyncResult.Success`, `MainWindowLayout.StationRow`, `MainWindowLayout.AnnouncementRow`, `JitterBufferProvider.ResetCounters`, `DirectoryNumber.IsDiscarded`, `AudioDeviceChangedEventArgs.Route`, `ManualClock.AdvanceMilliseconds`, `SourceTestResult.ContactCount`, `AnnouncementDroppedEventArgs.Reason`, `IAnnouncer.History`, `AudioCodecCatalog.European`, `CallParty.Unknown`, `CallStateMachine.Transitions`, `PhoneNumberKind.Other`, `HeadsetIndicators.IsIdle`, `MessageSummary.UrgentOldMessages`, `ReachabilityRules.ToPresence`, `CallLink.Dial`, `DialerFieldCatalog.All`, `DialerField.Description`, `HeadsetSignalInterpreter.HookSwitchIsMomentary`, `InstantMessagingService.Find`, `IntrusionMonitor.IsActive`, `LineStatusFace.Status`, `MediaAddressDecision.UsesPublicAddress`, `PresenceMonitorService.Seed`, `ShiftBoardService.OnDutyCount`, `TransferOrchestrator.CurrentSession`, `VoicemailService.AccountName`, `MeetingDial.Spoken`, `AppSettings.Language`, `SipSettings.SpeechLabel`, `TelemetrySettings.IsActive`, `CrashReport.Headline`, `CleanupCategory.Explanation`, `HotkeyProfileStore.Activate`, `LogAnonymizer.BuildMap`, `LogAnonymizer.ContactCount`, `LogAnonymizer.NameCount`, `SettingsService.CreateTemporary`, `TelemetryService.IsCollecting`, `TelemetryService.PendingCount`, `UpdateService.ServerUrl`.

**Solo dallo strumento di diagnostica (11):** `SipAudioEndPoint.DuplicateDeliveries`, `StartRecording`, `NegotiatedFormatName`, `ResamplerPaddedBytes`; `CsvContactSource.ReadHeaders`; `CallProgressEventArgs.At`; `StunBinding.Parse`; `YeastarQueueCallStatusResponse.WaitingCalls`; `SipTelephonyEngine.GetMediaAddress`, `RegistrarEndPoint`, `ObserveEventPackage`.
