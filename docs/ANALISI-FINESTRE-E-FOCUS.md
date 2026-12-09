# BlindPhone — Passare da una finestra all'altra con ALT+TAB

**Perché con lo screen reader non si torna dalla Rubrica, dalla Guida o dalle Impostazioni alla finestra principale senza chiudere la sottofinestra, e che cosa si può fare: anche se i thread separati servono**

| | |
|---|---|
| **Versione** | 1.1, 9 dicembre 2026. La 1.0 era la sola analisi; questa registra le decisioni e lo sviluppo (§10) |
| **Ambito** | Tutte le finestre che BlindPhone apre oltre alla principale: come si aprono, se sono modali, se hanno una proprietaria, se compaiono in ALT+TAB e dove porta ALT+TAB |
| **Sintomo segnalato** | Con lo screen reader, ALT+TAB non sposta il fuoco fra la finestra principale e le sottofinestre (Impostazioni, Aggiornamenti, Rubrica, Guida in linea…). Per tornare alla principale bisogna chiudere la sottofinestra |
| **Base di codice** | Commit `aedde8f` (versione 1.0.26.2), ramo `codec-opus` |
| **Misure** | Programma di prova `tools/ProvaAltTab` (§9), eseguito tre volte il 9 dicembre 2026 su Windows 11 build 26300 con NVDA attivo. Usa finestre WPF costruite apposta, non BlindPhone |
| **Stato delle decisioni** | Prese con il committente il 9 dicembre 2026, tutte come proposte al §7. D1–D5 sviluppate, D5 nella versione piena (§10); D6 e D7 non richiedono codice. Niente ancora in git |
| **Stato dei dati** | Il comportamento di ALT+TAB è misurato. Che BlindPhone si comporti come le finestre di prova, con JAWS, su Windows 11 22H2 delle postazioni e in desktop remoto è da confermare, ed è marcato **[DA VERIFICARE]** (§8) |

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Le finestre di BlindPhone oggi](#2-le-finestre-di-blindphone-oggi)
3. [Che cosa è stato misurato](#3-che-cosa-è-stato-misurato)
4. [Perché succede](#4-perché-succede)
5. [I thread separati](#5-i-thread-separati)
6. [Le strade possibili](#6-le-strade-possibili)
7. [Decisioni da prendere](#7-decisioni-da-prendere)
8. [Verifiche](#8-verifiche)
9. [Come rilanciare la prova](#9-come-rilanciare-la-prova)
10. [Che cosa è stato sviluppato](#10-che-cosa-è-stato-sviluppato)

---

## 1. Sintesi

**Il fuoco non si perde per colpa dei thread: si perde per colpa della proprietaria.** Quasi tutte le sottofinestre di BlindPhone dichiarano come proprietaria la finestra principale (`Owner = this`). Per Windows una finestra e quelle di sua proprietà sono un gruppo. Quando ALT+TAB sceglie la principale, il fuoco va alla sottofinestra del gruppo usata per ultima. Quindi dalla sottofinestra non si torna mai alla principale: ALT+TAB **resta sulla sottofinestra**, oppure **salta a un altro programma** (§3).

**La correzione precedente ha risolto metà del problema.** Mettere `ShowInTaskbar="True"` su Rubrica, Guida, Ultime chiamate, Messaggi e Impostazioni le ha fatte comparire in ALT+TAB: oggi dalla principale si arriva alla sottofinestra. Ma il ritorno è rimasto rotto, e ce ne si accorge solo andando e tornando.

**Le Impostazioni sono un caso a parte, perché sono modali.** Finché sono aperte, la principale è disabilitata, e nessun gesto ci porta il fuoco in modo utile.

**I thread separati non servono.** Misurato: con la proprietaria, una finestra modale su un altro thread lascia la principale abilitata, ma ALT+TAB resta bloccato sulla sottofinestra come prima. Senza proprietaria funziona, ma funziona allo stesso modo anche sullo stesso thread. Inoltre WPF non accetta una proprietaria creata su un altro thread. Il costo invece sarebbe alto: ogni servizio, tema e finestra dovrebbe sapere su quale thread vive (§5).

**Che cosa funziona, misurato:**

- **Una sottofinestra non modale senza proprietaria.** ALT+TAB va e torna fra principale e sottofinestra, ogni volta (caso B al §3).
- **Portare avanti una finestra dal codice** (`Activate`). Riesce sempre, anche con la proprietaria. Su questo si può costruire un comando di BlindPhone per passare da una finestra all'altra, che non dipende da ALT+TAB (§6 B).

**La proposta**, da decidere al §7:

1. Togliere la proprietaria alle finestre di lavoro: Rubrica, Guida, Ultime chiamate, Messaggi, conversazioni (D1).
2. Aggiungere un comando «finestra successiva di BlindPhone», per esempio ALT+F6 (D2).
3. Con una finestra modale aperta, CONTROL+MAIUSC+B e la chiamata entrante devono portare avanti la finestra modale invece della principale disabilitata (D3).
4. Rendere non modali le Impostazioni, come seconda fase, con le cautele del §6 D (D4).

---

## 2. Le finestre di BlindPhone oggi

| Finestra | Dove si apre | Modale | Proprietaria | In ALT+TAB | Caso del §3 |
|---|---|---|---|---|---|
| Rubrica | `MainWindow.xaml.cs:4231`, attraverso `FinestreNonModali` | no | principale | sì | A |
| Guida | `MainWindow.xaml.cs:3864`, `FinestreNonModali`; anche da Rubrica, Ultime chiamate, Messaggi e conversazioni | no | principale | sì | A |
| Ultime chiamate | `MainWindow.xaml.cs:4049`, `FinestreNonModali` | no | principale | sì | A |
| Messaggi, conversazioni | `FinestreDeiMessaggi.cs:121` e `:147` | no | principale | sì | A |
| **Impostazioni** | `MainWindow.xaml.cs:4097` | **sì** | principale | sì | C |
| **Aggiornamenti** | `MainWindow.xaml.cs:990`; `SettingsWindow.xaml.cs:1591` | **sì** | principale o Impostazioni | **no**, se la principale è visibile (`ShowInTaskbar = !IsVisible`) | D |
| Guida aperta con F1 dalle Impostazioni | `SettingsWindow.xaml.cs:2098` | **sì**, ed è una seconda Guida, separata da quella di `FinestreNonModali` | Impostazioni | sì | C |
| Account SIP | `MainWindow.xaml.cs:4184` | sì | principale | sì | C |
| Segnalazione all'assistenza | `MainWindow.xaml.cs:4129`; `SettingsWindow.xaml.cs:755` | sì | principale o Impostazioni | sì | C |
| Sblocco delle impostazioni | `MainWindow.xaml.cs:4087`; `SettingsWindow.xaml.cs:3374` | sì | principale o Impostazioni | sì | C |
| Cattura di una combinazione, salvataggio del profilo dei tasti | `SettingsWindow.xaml.cs:4567`, `:4810` | sì | Impostazioni | no, apposta | — |
| Certificato, consenso alle statistiche, avviso beta | `CertificateTrustWindow.xaml.cs:156`, `App.xaml.cs:588`, `:523` | sì | — o principale | sì | — |

In ALT+TAB vuol dire con lo stile `WS_EX_APPWINDOW`, che WPF mette quando `ShowInTaskbar` è vero. La regola è difesa da `FinestreInAltTabTests`. Le Impostazioni restano modali per scelta, e anche questa scelta è difesa da una prova: `LeImpostazioniRestanoModali`.

---

## 3. Che cosa è stato misurato

`tools/ProvaAltTab` apre una finestra principale e una seconda finestra in ciascuna delle configurazioni del §2. Poi preme ALT+TAB due volte con `SendInput` e legge quale finestra ha il primo piano dopo ogni pressione. Se il primo piano esce dalla prova, smette di premere: non deve spostare le finestre di altri programmi. In tutte le prove la principale aveva già lo stile `WS_EX_APPWINDOW`.

Si parte sempre dalla seconda finestra appena aperta, che è dove si trova l'operatore. L'unica eccezione è il caso A′.

| Caso | Come in BlindPhone | Principale abilitata | 1° ALT+TAB porta a | 2° ALT+TAB porta a | Ultimo popup attivo della principale |
|---|---|---|---|---|---|
| **A** Proprietaria, non modale | Rubrica, Guida, Ultime chiamate, Messaggi | sì | **un altro programma** | (non inviato) | la seconda |
| **A′** Come A, ma partendo dalla principale | idem | sì | la seconda ✓ | **resta sulla seconda** | la principale |
| **B** Senza proprietaria, non modale | nessuna, oggi | sì | **la principale ✓** | **la seconda ✓** | la principale |
| **C** Proprietaria, modale, in barra | Impostazioni, Account SIP, Segnalazione | **no** | **resta sulla seconda** | resta sulla seconda | la seconda |
| **D** Proprietaria, modale, fuori barra | Aggiornamenti | **no** | **un altro programma** | (non inviato) | la seconda |
| **E** Modale su un altro thread, con proprietaria | l'idea dei thread separati | sì | **resta sulla seconda** | resta sulla seconda | la seconda |
| **F** Modale su un altro thread, senza proprietaria | idem | sì | la principale ✓ | la seconda ✓ | la principale |
| **G** Come A, con `WS_EX_APPWINDOW` forzato di nuovo sulla principale | possibile correzione economica | sì | **un altro programma** | (non inviato) | la seconda |

Altri risultati:

- **ALT+F6 non fa niente.** Era la combinazione di Windows per passare fra le finestre dello stesso programma. Provata nei casi A, B e C: il fuoco resta dove si trova. Con le finestre WPF su Windows 11, se la si vuole, va scritta in BlindPhone.
- **`Activate()` sulla principale le dà sempre il primo piano**, in tutti i casi. Anche **quando è disabilitata** (C e D): in quel caso il primo piano va a una finestra che non accetta tasti. È il gesto che BlindPhone usa con CONTROL+MAIUSC+B e alla chiamata entrante (§6 C).
- **Nel caso E, WPF ha rifiutato la proprietaria** creata sull'altro thread: `Window.Owner` ha sollevato `InvalidOperationException`. La relazione si è potuta dichiarare solo a livello Win32, con `WindowInteropHelper.Owner`.

Le due esecuzioni con ALT+TAB hanno dato risultati identici. La lettura con UI Automation dell'elenco mostrato dal commutatore di ALT+TAB non è riuscita: non si sa in quale posizione dell'elenco fosse la principale. L'effetto per l'operatore però è misurato, ed è quello della tabella.

---

## 4. Perché succede

**La colonna di destra della tabella spiega i risultati.** Windows tiene per ogni finestra il suo «ultimo popup attivo»: fra le finestre di sua proprietà, quella usata per ultima (`GetLastActivePopup`). Nella prova:

- In **tutti** i casi in cui ALT+TAB non riporta alla principale, il suo ultimo popup attivo è la seconda finestra (A, C, D, E).
- In **tutti** i casi in cui ALT+TAB funziona, il suo ultimo popup attivo è lei stessa (B, F, e il primo passo di A′).

Quando una finestra ha una proprietaria, Windows non tratta più la principale come una finestra a sé, ma come la testa di un gruppo. Sceglierla con ALT+TAB riporta il fuoco nel gruppo, alla finestra usata per ultima. Per una finestra modale questo è voluto: chi torna al programma deve ritrovare la domanda a cui non ha ancora risposto. Per una finestra non modale è proprio il difetto segnalato.

**La proprietaria era stata tenuta per buone ragioni**, scritte in `FinestreNonModali.cs`:

- una finestra di proprietà si chiude insieme alla principale, quindi nessuna resta orfana;
- resta davanti alla principale invece di finirle dietro;
- si centra sulla principale (`WindowStartupLocation="CenterOwner"`).

Le prime due servono soprattutto a chi guarda lo schermo. Il prezzo l'hanno pagato gli operatori che non lo guardano.

**Perché la correzione precedente non è bastata.** `ShowInTaskbar="True"` ha messo le sottofinestre nell'elenco di ALT+TAB: senza, non ci sarebbero proprio arrivati. Ma per tornare indietro conta la proprietaria, non l'elenco: la principale ha già `WS_EX_APPWINDOW`. Il caso G della prova lo ha confermato: forzare di nuovo lo stile sulla principale non cambia niente.

**La modalità è un secondo meccanismo, indipendente dal primo.** `ShowDialog` di WPF disabilita tutte le finestre visibili del thread: la principale, e anche Rubrica e Guida se sono aperte. Finché una finestra modale è aperta, nessun'altra finestra di BlindPhone accetta tasti. Su questo ALT+TAB non può niente.

---

## 5. I thread separati

L'idea era aprire ogni sottofinestra su un suo thread, con un suo dispatcher, così che una finestra modale non blocchi le altre. **La parte vera dell'idea:** `ShowDialog` disabilita solo le finestre del proprio thread. Una finestra modale su un altro thread lascia la principale abilitata, e la prova lo conferma (caso E, «principale abilitata: sì»).

**Perché non basta:**

1. **ALT+TAB resta bloccato lo stesso** se la sottofinestra ha la proprietaria (caso E). Il blocco viene dalla proprietaria, non dal thread.
2. **WPF non permette la proprietaria fra thread diversi.** Va dichiarata a mano con `WindowInteropHelper`. In più, quando una finestra ha la proprietaria su un altro thread, Windows aggancia le code di input dei due thread, e l'indipendenza promessa dai thread si perde in buona parte.
3. **Senza la proprietaria funziona (caso F), ma funziona uguale sullo stesso thread (caso B).** Il thread non aggiunge niente.

**Che cosa costerebbe in BlindPhone:**

- **I temi.** Le risorse di `Application.Resources` (`SurfaceBrush` e le altre) appartengono al thread principale, e `ThemeService` le sostituisce mentre il programma gira. Una finestra su un altro thread che le legge rischia `InvalidOperationException`, se le risorse non sono tutte congelate. E ogni cambio di tema andrebbe propagato a ogni dispatcher.
- **I servizi.** Chiamate, annunci, impostazioni e messaggi alzano eventi che oggi le finestre ricevono tramite il dispatcher principale. `FinestreDeiMessaggi` e `MainWindow` lo catturano e ci contano. Ogni finestra spostata dovrebbe fare il passaggio di thread su ogni evento, e un passaggio dimenticato è un'eccezione in produzione.
- **I registri delle finestre** (`FinestreNonModali`, `FinestreDeiMessaggi`) dichiarano di vivere su un solo thread e non hanno sincronizzazione.
- **La chiusura e gli errori.** Ogni dispatcher va spento a parte, e `DispatcherUnhandledException` vale per un dispatcher solo: il `CrashReporter` andrebbe agganciato a ciascuno.

**Conclusione: non consigliato.** Tutto il beneficio si ottiene togliendo la proprietaria e la modalità sul thread che c'è.

---

## 6. Le strade possibili

### A. Togliere la proprietaria alle finestre di lavoro (D1)

**Che cosa cambia.** In `FinestreNonModali.MostraOAttiva` e in `FinestreDeiMessaggi.Show` non si imposta più `Owner`. La misura è il caso B: ALT+TAB va e torna.

**Che cosa va rimpiazzato:**

| Effetto della proprietaria | Senza proprietaria | Rimedio |
|---|---|---|
| Si chiude con la principale | **Resta aperta.** Con l'area di notifica spenta, chiudere la principale con la X la chiude davvero. `ShutdownMode` è `OnLastWindowClose` (`App.xaml.cs:313`), quindi una Rubrica rimasta aperta tiene vivo il processo con il motore telefonico già fermato (`OnClosed`, `MainWindow.xaml.cs:6556`) | In `OnClosed` della principale, chiudere le finestre registrate o chiamare `Application.Current.Shutdown()`. Esci passa già da `Shutdown()` (`MainWindow.xaml.cs:1868`) e non cambia |
| Resta davanti alla principale | Può finirle dietro, per chi usa il mouse | Accettabile: è il comportamento di ogni finestra indipendente. Da sentire con chi guarda [V6] |
| Si riduce a icona con la principale | Resta visibile | Accettabile, forse migliore: la Guida resta consultabile |
| `CenterOwner` | Senza proprietaria non ha effetto | Calcolare la posizione dalla principale prima di `Show()`, o usare `CenterScreen` |
| Riposta la principale nell'area di notifica | Le sottofinestre restano aperte e in ALT+TAB | Accettabile. Altrimenti si nascondono insieme alla principale |

**Prove da aggiornare:** `FinestreInAltTabTests` va estesa con una regola nuova: le finestre aperte da `FinestreNonModali` e `FinestreDeiMessaggi` non hanno proprietaria. **Costo:** piccolo.

### B. Un comando «finestra successiva di BlindPhone» (D2)

Un comando locale, attivo in ogni finestra di BlindPhone, che porta avanti la finestra successiva in ordine di uso e ne dice il titolo, per esempio «Rubrica, 2 di 3». Con MAIUSC va all'indietro.

**Perché in aggiunta ad A, e non al suo posto:**

- **Non dipende da ALT+TAB.** `Activate()` riesce sempre (§3), anche con la proprietaria.
- **Ha un ordine prevedibile.** ALT+TAB mescola le finestre di BlindPhone con quelle di tutti gli altri programmi aperti: con il gestionale, il browser e la posta, la principale può essere la quinta voce.
- **Funziona in desktop remoto e Citrix.** Lì ALT+TAB, se la sessione non è a tutto schermo, va spesso al PC locale [V5].
- **Con una finestra modale aperta** salta le finestre disabilitate e dice perché: «Impostazioni aperte: chiudile per tornare alla postazione».

**La combinazione.** Si propone **ALT+F6**:

- è libera nel profilo predefinito: F6 è la Rubrica, CONTROL+MAIUSC+F6 la Rubrica globale;
- è la combinazione storica di Windows per lo stesso gesto;
- Word la usa ancora per passare da una finestra di dialogo non modale al documento.

Va controllato che non la usino NVDA, JAWS o i profili dei tasti già personalizzati sulle postazioni [V5]. Come gli altri tasti, dovrebbe entrare nel profilo come `HotkeyCommand` personalizzabile. **Costo:** medio. Il comando va intercettato in ogni finestra: le finestre hanno già un loro `PreviewKeyDown`.

### C. Con una finestra modale aperta, non portare avanti la principale disabilitata (D3)

`RestoreWindow` (`MainWindow.xaml.cs:1785`) chiama `Activate()` e `ForegroundActivator.TryTake` sulla principale, senza guardare se è aperta una finestra modale. Lo fanno:

- **CONTROL+MAIUSC+B** (`ShowWindow`, `MainWindow.xaml.cs:2550`);
- **la chiamata entrante**, con «riapri la finestra alla chiamata» attivo, che è il valore predefinito (`AppSettings.cs:1023`; chiamata a `MainWindow.xaml.cs:5833`).

La prova mostra che la principale prende il primo piano anche da disabilitata. L'operatore sente il nome della finestra principale, preme F2, e il tasto non arriva a niente **[DA VERIFICARE V4]**.

**Proposta:** se `ComponentDispatcher.IsThreadModal`, portare avanti la finestra modale aperta e dirlo. Lo fa già `BringOpenDialogForward` (`MainWindow.xaml.cs:1124`), usata oggi solo dal menu dell'area di notifica. Per la chiamata entrante, l'annuncio può aggiungere il tasto globale di risposta, per esempio «le Impostazioni sono aperte: rispondi con CONTROL MAIUSC F2». **Costo:** piccolo. **Serve anche se D4 viene fatta,** perché i dialoghi momentanei restano modali.

### D. Impostazioni non modali (D4)

Le Impostazioni sono la finestra in cui l'operatore resta di più, ed è la prima finestra citata nella segnalazione. Non modali e senza proprietaria, si comporterebbero come nel caso B. La prova `LeImpostazioniRestanoModali` dice che il rischio è «modificare la configurazione mentre l'applicazione la sta usando». Oggi quel rischio è più piccolo di quando la prova è stata scritta, per due ragioni: le impostazioni salvate valgono subito, e il salvataggio parte da `_settingsService.Current` letto al momento (`SettingsWindow.xaml.cs:3474`), non da una copia presa all'apertura. Restano però dei punti da trattare:

1. **`DialogResult`.** Salva e Annulla lo impostano (`SettingsWindow.xaml.cs:3725`, `:3999`). Su una finestra non modale WPF solleva `InvalidOperationException`: va sostituito con `Close()`.
2. **Gli account SIP sono una copia.** Il salvataggio prende l'elenco degli account e l'account predefinito dalla copia della finestra. Se intanto l'operatore cambia account dalla finestra Account SIP (`SipAccountSwitcher.cs:165`), Salva lo riporta indietro. Si può impedire il cambio mentre le Impostazioni sono aperte, oppure far rileggere l'elenco alle Impostazioni.
3. **Il dopo-chiusura.** `RefreshSuggestionColumnsAsync` oggi parte quando `ShowDialog` ritorna (`MainWindow.xaml.cs:4107`): va spostato sull'evento `Closed`.
4. **Una sola finestra.** Le Impostazioni si aprono dalla principale, dall'area di notifica, dalla diagnostica e dalla finestra Account SIP. Passando da `FinestreNonModali`, chi le apre di nuovo ritrova quelle già aperte.
5. **La Guida aperta con F1 dalle Impostazioni** è modale ed è una seconda copia (`SettingsWindow.xaml.cs:2098`). Va aperta con `FinestreNonModali`, come fanno Rubrica e Ultime chiamate.
6. **I dialoghi interni restano modali:** cattura della combinazione, salvataggio del profilo, sblocco, scelta dei file. Mentre sono aperti, tutte le finestre di BlindPhone sono disabilitate: va bene, durano pochi secondi.
7. **Il criterio di configurazione** chiede la password prima di aprire. Si chiede alla prima apertura, non quando si riporta avanti una finestra già aperta.

**Costo:** medio, con prove nuove sui punti 1–4. **Consiglio:** farla dopo A, B e C, come rilascio a sé. Così se qualcosa del punto 2 sfugge, si sa da dove viene.

### E. La finestra degli aggiornamenti (D5)

Oggi è modale e, quando la principale è visibile, fuori dalla barra delle applicazioni. ALT+TAB la lascia per un altro programma (caso D). Tornarci passa dalla voce della principale, che riporta alla finestra degli aggiornamenti. Funziona, ma l'operatore non sente arrivare la finestra che cercava. Le possibilità sono due:

- **minima:** `ShowInTaskbar = true` sempre. Diventa come il caso C: ALT+TAB resta sulla finestra degli aggiornamenti finché non si risponde. È prevedibile;
- **piena:** non modale e senza proprietaria, come Rubrica e Guida. L'operatore può guardare la postazione, per esempio una chiamata in coda, prima di decidere se installare.

### F. I dialoghi momentanei restano come sono (D6)

Cattura della combinazione, salvataggio del profilo, sblocco, certificato, consenso alle statistiche, avviso beta: sono domande a cui si risponde, e la modalità li protegge. La cattura, in più, deve restare fuori da ALT+TAB, e lo difende `LaFinestraCheCatturaLeCombinazioniRestaFuori`. Account SIP e Segnalazione all'assistenza potrebbero diventare non modali più avanti, ma nessuno ne ha segnalato il bisogno.

---

## 7. Decisioni da prendere

| # | Decisione | Proposta | Costo |
|---|---|---|---|
| **D1** | Togliere la proprietaria a Rubrica, Guida, Ultime chiamate, Messaggi e conversazioni, chiudendole esplicitamente con la principale (§6 A) | **Sì.** È la correzione misurata del difetto segnalato | Piccolo |
| **D2** | Comando «finestra successiva di BlindPhone» su ALT+F6, con MAIUSC all'indietro, personalizzabile (§6 B) | **Sì.** Combinazione da confermare dopo V5 | Medio |
| **D3** | Con una finestra modale aperta, CONTROL+MAIUSC+B e la chiamata entrante portano avanti la finestra modale invece della principale disabilitata (§6 C) | **Sì**, dopo V4 | Piccolo |
| **D4** | Impostazioni non modali e senza proprietaria (§6 D) | **Sì, in un rilascio successivo** a D1–D3 | Medio |
| **D5** | Finestra degli aggiornamenti: sempre in barra (minima) oppure non modale (piena) (§6 E) | Minima subito; piena insieme a D4 | Minimo / piccolo |
| **D6** | I dialoghi momentanei restano modali (§6 F) | **Sì** | — |
| **D7** | Thread separati per le sottofinestre (§5) | **No** | — |

---

## 8. Verifiche

| # | Che cosa | Come | Perché conta |
|---|---|---|---|
| **V1** | Che BlindPhone si comporti come le finestre di prova | Aprire la Rubrica con F6, premere ALT+TAB e ascoltare dove va il fuoco. Ripetere con la Guida e con le Impostazioni | La prova usa finestre WPF semplici. BlindPhone ha la stessa configurazione, ma è la conferma che serve prima di D1 |
| **V2** | Con JAWS | Come V1. Provare anche l'elenco delle finestre di JAWS (INSERT+F10) | NVDA e JAWS seguono il primo piano allo stesso modo, ma l'elenco di JAWS attiva le finestre per conto suo |
| **V3** | Sulla versione di Windows delle postazioni | Rilanciare `tools/ProvaAltTab` su Windows 11 22H2 (build 22621, la versione dell'interno 50) e, se ce ne sono, su Windows 10 | Il commutatore di ALT+TAB è cambiato più volte tra una versione e l'altra |
| **V4** | Chiamata entrante con le Impostazioni aperte | Con il motore simulato o un interno di prova, **non il centralino di produzione**: Impostazioni aperte, far squillare, ascoltare che cosa dice lo screen reader e provare F2 e CONTROL+MAIUSC+F2 | Conferma il difetto descritto al §6 C |
| **V5** | ALT+F6 libero | Controllare le combinazioni di NVDA e JAWS e i profili dei tasti personalizzati distribuiti. Provare ALT+TAB e ALT+F6 in desktop remoto e Citrix, se in uso | Decide la combinazione di D2 |
| **V6** | Chi guarda lo schermo | Dopo D1, chiedere a un operatore vedente se le sottofinestre che finiscono dietro la principale danno fastidio | È l'unico costo di D1 per chi vede |

---

## 9. Come rilanciare la prova

`tools/ProvaAltTab` non fa parte della soluzione e non entra negli installatori.

```powershell
dotnet build tools\ProvaAltTab -c Debug
```

```powershell
tools\ProvaAltTab\bin\Debug\net10.0-windows\prova-alt-tab.exe
```

Senza argomenti prova tutti i casi del §3; si possono anche nominare, per esempio `ProprietariaNonModale ProprietariaModale`. Con `--altf6` preme ALT+F6 invece di ALT+TAB.

**Durante la prova non va toccata la tastiera.** Dura circa 40 secondi e ruba il primo piano: lo screen reader legge le finestre della prova. Alla fine il primo piano torna alla finestra che lo aveva prima. Se il primo piano esce dalla prova, ALT+TAB non viene premuto. Dell'elenco di ALT+TAB la prova riporta solo le proprie finestre: i titoli delle altre finestre aperte sul PC non vengono scritti.

---

## 10. Che cosa è stato sviluppato

Sviluppo del 9 dicembre 2026, sopra il commit `aedde8f`, con le modifiche non ancora salvate in git. Il lavoro è stato diviso fra tre agenti in copie separate del repository (D1+D3, D2, D4+D5), poi unito e provato insieme.

### D1: le finestre di lavoro senza proprietaria

- **Apertura senza proprietaria.** `FinestreNonModali.MostraOAttiva` e `FinestreDeiMessaggi.Show` non impostano più `Owner`. La finestra da cui si apre serve solo a decidere la posizione.
- **Posizione.** La calcola `PosizioneDellaFinestra`:
  - si centra sulla finestra da cui si apre, se è visibile e non ridotta a icona; altrimenti va al centro del monitor;
  - resta sempre dentro l'area di lavoro del monitor, e se non ci sta si rimpicciolisce.

  Negli XAML `CenterScreen` resta solo come riserva.
- **Chiusura con la principale.** Alla chiusura vera della principale, `OnClosed` chiude prima tutte le finestre di lavoro (`ChiudiTutte` nei due registri), poi ferma il telefono. Riporre la principale nell'area di notifica le lascia aperte.
- **Cambiano anche le altre finestre.** Senza proprietaria ora si aprono anche Impostazioni, Aggiornamenti e la Guida aperta dalle Impostazioni (D4, D5).

### D2: ALT+F6, il giro delle finestre di BlindPhone

- **Due comandi nuovi.** «Passa alla finestra successiva di BlindPhone» (ALT+F6) e «…precedente…» (ALT+MAIUSC+F6). Sono solo locali, in ogni profilo fornito, e personalizzabili come gli altri tasti.
  - Un profilo già salvato sulla postazione li riceve senza perdere le sue personalizzazioni.
  - Se la combinazione è già usata da un altro comando, il comando nuovo resta senza tasto invece di rubarla.
- **Vale in ogni finestra di BlindPhone.** Lo fa un gestore registrato una volta all'avvio su tutte le finestre (`PassaggioFraLeFinestre`). Lascia intatti i tasti nella finestra di cattura delle combinazioni.
- **Si comporta come ALT+TAB.**
  - Premuto e lasciato, torna alla finestra usata prima.
  - Tenendo giù ALT e ripremendo F6, scorre tutte le finestre in un ordine fermato all'inizio del giro; con MAIUSC va indietro.
  - Una finestra ridotta a icona viene ripristinata. La principale riposta nell'area di notifica resta fuori: per lei c'è CONTROL+MAIUSC+B.
- **Che cosa dice.** Con lo screen reader acceso dice solo «Finestra 2 di 3», perché il titolo lo legge già lui. Senza dice «Rubrica, finestra 2 di 3».
- **Quando non si può.** Con una modale aperta la porta avanti e dice «E' aperta la finestra X: chiudila per passare alle altre». Con una finestra sola dice «Nessun'altra finestra di BlindPhone aperta».
- **Documentazione.** Nuovo argomento nella guida in linea e due righe in `SCHEDA-TASTI-RAPIDI.md`.

### D3: con una modale aperta si porta avanti la modale

- **Un solo punto di ricerca.** `FinestraModaleAperta` è l'unico punto in cui BlindPhone cerca la finestra modale aperta. Lo usano `RestoreWindow`, il menu dell'area di notifica e il giro di ALT+F6.
  - Sceglie l'ultima finestra visibile e abilitata, preferendo quelle con una proprietaria. Così una Rubrica aperta con il tasto globale sopra un dialogo non viene scambiata per il dialogo.
  - Porta avanti la modale solo se la principale è davvero disabilitata.
- **CONTROL+MAIUSC+B, «Apri BlindPhone» dall'area di notifica e il secondo avvio** portano avanti la modale e dicono «E' aperta la finestra X: chiudila per tornare alla postazione».
- **Chiamata entrante.** L'annuncio della chiamata resta per primo. Segue, ad alta priorità ma non critico, «E' aperta la finestra X: rispondi con CONTROL MAIUSC F2, che funziona da qualunque finestra». Il tasto è quello del profilo attivo.

### D4: Impostazioni non modali

- **Un pannello solo.** Si aprono con `FinestreNonModali`: da ovunque le si chieda (postazione, area di notifica, diagnostica, Account SIP), se sono già aperte si riporta avanti il pannello aperto, con le modifiche ancora da salvare.
  - La password del criterio di configurazione si chiede solo alla prima apertura.
  - Il comando della diagnostica porta il pannello già aperto sulla diagnostica.
- **Chiusura.** Salva e Annulla chiudono con `Close()` al posto di `DialogResult`. I valori di prova (guadagno del microfono, livello del registro) tornano a quelli salvati a ogni chiusura senza salvare: Annulla, ESC, X, ALT+F4.
- **Le colonne della rubrica** si rileggono alla chiusura del pannello, tranne quando a chiuderlo è lo spegnimento della postazione.
- **L'account SIP predefinito** non si cambia dalla finestra Account SIP mentre le Impostazioni sono aperte. BlindPhone lo dice: le Impostazioni tengono una copia degli account, e salvando l'avrebbero riportato indietro. Attivare un account resta possibile.
- **La Guida aperta con F1 dalle Impostazioni** è la stessa guida unica e non modale delle altre finestre.
- **La proposta automatica dell'aggiornamento** aspetta che le Impostazioni siano chiuse.

### D5: finestra degli aggiornamenti non modale (versione piena)

- **Sempre in ALT+TAB.** Non modale, senza proprietaria e sempre nella barra delle applicazioni. Ce n'è una sola: se è già aperta si riporta avanti com'è, senza interrompere lo scaricamento.
- **Due casi nuovi, che da modale non esistevano:**
  - chiusa durante lo scaricamento, non installa, e dice che l'aggiornamento verrà proposto al prossimo avvio;
  - con una chiamata in corso, «Installa adesso» non chiude BlindPhone: il pacchetto resta pronto e il pulsante torna attivo.
- **La proposta a tempo** non riporta avanti una finestra dell'aggiornamento già aperta, per non interrompere lo screen reader di chi lavora.

### Prove

| Classe | Che cosa prova |
|---|---|
| `FinestreSenzaProprietariaTests` | Nessuna proprietaria (WPF e Win32), `ChiudiTutte`, posizione dentro l'area di lavoro, chiusura con la principale |
| `FinestraModaleApertaTests` | Scelta della modale, anche con un `ShowDialog` vero e la Rubrica aperta prima e dopo |
| `AvvisoFinestraModaleTests` (Core) | Testi degli avvisi |
| `GiroDelleFinestreTests` (Core) | Comandi, valori predefiniti in ogni profilo, conflitti, migrazione, regola d'ordine, frasi |
| `PassaggioFraLeFinestreTests` | Il tasto in ogni finestra: niente doppio comando, giro con ALT e MAIUSC, finestra di cattura, modale, finestra sola. I tasti sono simulati: lo schermo non cambia e lo screen reader non legge niente |
| `ImpostazioniNonModaliTests` | Apertura unica, password solo alla prima apertura, chiusura, account predefinito rifiutato a pannello aperto |
| `AggiornamentiNonModaliTests` | Chiusura, linea occupata, proposta automatica |
| `FinestreInAltTabTests` | Aggiornata di proposito: `LeImpostazioniNonSonoPiuModali`, cinque finestre aperte senza bloccare la principale, `UpdateWindow` fra le finestre di lavoro |

La suite completa è stata eseguita tre volte, con esito identico: 1912 prove del Core e 1160 Windows, tutte superate. Prima erano 1875 e 1083.

Le prove con finestre vere le aprono senza attivarle (`ShowActivated = false`). Le prove di ALT+F6 simulano i tasti dentro WPF, senza premerli davvero.

### Che cosa resta da provare a mano

Le verifiche del §8 restano valide e vanno fatte sulla build di debug. In più:

1. **ALT+F6 con NVDA e con JAWS.** «Finestra n di m» deve arrivare dopo il titolo, senza interromperlo. Lasciando ALT, il cursore non deve finire sul titolo della finestra. Provare anche ALT+MAIUSC+F6 dove ALT+MAIUSC cambia la lingua della tastiera.
2. **Chiusura con la X.** Con l'area di notifica spenta, chiudere la principale con la Rubrica aperta: il processo deve terminare.
3. **Una modale aperta (Account SIP), senza centralino di produzione:**
   - CONTROL+MAIUSC+B e il secondo avvio: devono nominare la finestra modale;
   - una chiamata entrante: ordine degli annunci, e risposta con CONTROL+MAIUSC+F2.
4. **Impostazioni:**
   - chiuse con ESC, Annulla (anche rispondendo «no»), X e ALT+F4: guadagno del microfono e livello del registro devono tornare com'erano;
   - «Rendi predefinito» dagli Account SIP a Impostazioni aperte: deve arrivare il messaggio di rifiuto.
5. **Aggiornamenti:** chiusura della finestra a scaricamento in corso, e «Installa adesso» con una chiamata in corso.
6. **Posizione delle finestre** su due monitor e con la barra delle applicazioni in posizioni diverse (V6).

