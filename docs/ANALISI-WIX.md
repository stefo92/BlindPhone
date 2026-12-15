# BlindPhone — WiX per l'installatore: restare sulla 5 o salire alla 7

**Documento tecnico complementare a [INSTALLAZIONE.md](INSTALLAZIONE.md)**

| | |
|---|---|
| **Versione** | 1.1, 15 dicembre 2026. La 1.0, dello stesso giorno, è l'analisi che precede la decisione D1; la 1.1 aggiunge la decisione, gli esiti delle prove e il §9 |
| **Ambito** | Che cosa dell'installatore dipende da WiX, che cosa comporta restare sulla 5.0.2, che cosa comporta salire alla 7.0.1, la decisione che serve e, dopo la decisione, che cosa si è cambiato e provato |
| **Fonti** | `installer/BlindPhone.wxs` e `tools/crea-installatore.ps1` al commit `2382b4a` del ramo `chore/sistemazioni-librerie`; il pacchetto `dist/BlindPhone-1.0.29-arm64.msi`, aperto in sola lettura; le pagine di rilascio, ciclo di vita, quota di manutenzione e pacchetti NuGet di WiX, lette il 15 dicembre 2026 (elenco in §8); per la 1.1, i quattro pacchetti di prova del §9, costruiti fuori dal repository |
| **Base di codice** | Dalla 1.1: `tools/crea-installatore.ps1`, `docs/INSTALLAZIONE.md` §1 e `README.md` sono cambiati (§9.1). `installer/BlindPhone.wxs` **no**: con la 7.0.1 si compila com'è |
| **Stato delle decisioni** | D1 (§6) **decisa: sì**, il 15 dicembre 2026 («Sì, passiamo alla 7») |
| **Stato dei dati** | Le prove sul pacchetto sono fatte e riportate nel §7 e nel §9. **Restano da fare le prove con installazione reale** (§9.3): servono i privilegi di amministratore e una macchina di prova. Il testo del contratto è stato letto per intero, ma da Claude e non da una persona del progetto: conviene che lo legga una persona prima del primo rilascio con la 7 (§9.5) |

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Che cosa dell'installatore dipende da WiX](#2-che-cosa-dellinstallatore-dipende-da-wix)
3. [Restare su WiX 5](#3-restare-su-wix-5)
4. [Salire alla versione corrente](#4-salire-alla-versione-corrente)
5. [Raccomandazione](#5-raccomandazione)
6. [Decisione da prendere](#6-decisione-da-prendere)
7. [Verifiche](#7-verifiche)
8. [Fonti](#8-fonti)
9. [Esito della salita alla 7.0.1](#9-esito-della-salita-alla-701)

---

## 1. Sintesi

> **Esito (versione 1.1).** D1 è decisa: **sì, si passa alla 7.0.1**. Lo script costruisce ora con la 7.0.1 e accetta i termini della quota con `-acceptEula wix7`. `installer/BlindPhone.wxs` non è stato toccato. Il pacchetto costruito con la 7 contiene gli stessi 335 file, identici byte per byte, e le stesse regole di installazione e di aggiornamento di quello costruito con la 5; **cambiano la procedura guidata** (sparisce la libreria `WixUiCa_*` e il controllo della cartella passa a eventi nativi) **e il codice del prodotto**, che cambia a ogni costruzione. **Non è stata provata nessuna installazione reale**, né l'aggiornamento dalla 1.0.29: serve un amministratore (§9.3).
>
> Il resto di questa sezione e i §2–§6 sono l'analisi com'era prima della decisione e **non vanno letti come stato attuale**.

L'installatore si costruiva fino alla 1.0.29 con **WiX 5.0.2** (5 ottobre 2024, ultima della serie 5) e con le estensioni `WixToolset.UI.wixext` e `WixToolset.Util.wixext` 5.0.2: lo conferma `wix --version` sulla macchina di sviluppo. La serie 5 è **fuori dal supporto della comunità**. L'ultima versione è la **7.0.1** (26 ottobre 2026); la 6.0.2 è del 28 agosto 2025.

Il fatto che pesa di più non è tecnico: **dalla serie 6 i pacchetti binari di WiX hanno una quota di manutenzione** (Open Source Maintenance Fee), dovuta da chi usa WiX e genera ricavi, e va accettata con un contratto d'uso. La 5.0.2 ha la licenza MS-RL e non ha quota. Accettare quel contratto è una scelta di Stefano, non una scelta di compilazione.

Dal lato tecnico, salire è poca cosa: le note di rilascio non riportano modifiche incompatibili dalla 5 alla 6 e ne riportano una sola nella 7, che a prima vista non tocca questo installatore. Il lavoro vero sono le prove (§4.4).

| Strada | Quota | Correzioni di sicurezza fino al | Lavoro | Raccomandazione |
|---|---|---|---|---|
| **A.** Restare sulla 5.0.2 | no | già scadute (5 febbraio 2026) | nessuno | era «sì, per ora, con una revisione datata (§5)»; **superata da D1** |
| **B.** Salire alla 7.0.1 | sì, se i ricavi superano la soglia dei termini | 5 febbraio 2028 | 1–2 giorni più prove (stima) | era «sì, se si risponde sì a D1»; **scelta, D1 = sì (§6, §9)** |
| **C.** Salire alla 6.0.2 | come B | 5 febbraio 2027 | come B | no: stessa quota, scadenza più vicina |
| **D.** Costruire WiX dal sorgente | secondo le FAQ non si applica ai sorgenti (non confermato) | a nostro carico | alto | no |
| **E.** Cambiare tecnologia d'installazione | — | — | alto | non valutata in questa nota |

**La decisione che serve (D1, §6):** passare a WiX 7.0.1 nel prossimo ciclo di rilascio, accettando i termini della quota di manutenzione per i pacchetti costruiti con essa? Sì o no.

---

## 2. Che cosa dell'installatore dipende da WiX

L'installatore è un solo file, `installer/BlindPhone.wxs`, costruito da `tools/crea-installatore.ps1` con `wix build`. Non fa parte di `BlindPhone.sln`. Tutto quello che segue è letto nel sorgente.

| Parte | Come è scritta oggi | Che cosa potrebbe cambiare |
|---|---|---|
| Schema del file | Spazio dei nomi `http://wixtoolset.org/schemas/v4/wxs`, più `ui` e `util` | Gli esempi della 7.0.1 usano ancora lo schema `v4`; nessun cambio dichiarato |
| Pacchetto | `Package` con `UpgradeCode`, `Scope="perMachine"`, `InstallerVersion="500"`; la 6 aggiunge a `Package` un attributo `Id` | Nessuna modifica incompatibile dichiarata |
| Aggiornamento | `MajorUpgrade` con `AllowSameVersionUpgrades`, che serve alle correzioni a quattro numeri (la 1.0.20.1) | Niente dichiarato |
| Raccolta dei file | `Files Include="$(var.CartellaPubblicazione)\**"`: 334 o 335 file, letti dalla cartella di pubblicazione. Il percorso è assoluto, passato dallo script | **La 7.0.0 cambia i percorsi relativi di `Files`**, che diventano relativi al percorso del sorgente. Il nostro è assoluto: probabilmente non cambia niente **[DA VERIFICARE]** |
| Procedura guidata | `ui:WixUI Id="WixUI_InstallDir"`; tre `Publish` che saltano la pagina della licenza fra `WelcomeDlg` e `InstallDirDlg`; casella «Avvia BlindPhone» nell'ultima pagina; due immagini con `WixVariable` | La 6 riduce le azioni ausiliarie della procedura e rende facoltativa una verifica estesa del percorso (`ExtendedPathValidation`); la 7 cambia `WixUI_Advanced`, che non usiamo. I nomi delle pagine e l'ordine dei `Publish` vanno riprovati **[DA VERIFICARE]** |
| Azione «Avvia BlindPhone» | `CustomAction` con `BinaryRef="Wix4UtilCA_$(sys.BUILDARCHSHORT)"` e `DllEntry="WixShellExec"`: la libreria è una per architettura (`_X64`, `_A64`) e il suffisso arriva da `-arch`. **Non c'è nessun elemento `util:` nel file**: l'estensione Util serve solo a questo | Il nome `Wix4UtilCA_*` è scritto nel sorgente. Se la 7 lo rinomina la compilazione si ferma **[DA VERIFICARE]** |
| Permessi di `%ProgramData%\BlindPhone` | `PermissionEx` dell'elemento del nucleo (tabella `MsiLockPermissionsEx`), con stringa SDDL scritta a mano | Niente dichiarato. È la parte più delicata per la sicurezza: da riprovare con i permessi veri (§4.4) |
| Registro e collegamenti | `RegistryKey`, `RegistryValue` con `ForceDeleteOnUninstall`, `RegistrySearch` con `Bitness="always64"`, `Shortcut`, `CopyFile` con `SourceProperty`, `SetProperty` dopo `CostFinalize`, proprietà `Secure` per la riga di comando | Niente dichiarato |
| Costruzione | `wix build -arch -culture it-IT -ext ... -d ... -o`; lo script controllava che `wix` e le due estensioni fossero installati e **nominava la versione `5.*` e `5.0.2` in cinque punti**: tre righe del commento d'uso e due messaggi d'errore | Da cambiare insieme alla versione. **Fatto nella 1.1:** la versione sta in `$versioneWix`, in un punto solo (§9.1) |
| Firma | **Non dipende da WiX.** La firma applicativa è ECDSA con `openssl`, in un file `.sig` accanto all'`.msi`. La firma Authenticode, se si fa, è un passo a parte con `signtool` (INSTALLAZIONE.md, «La firma Authenticode») | Niente |

**Che cosa di WiX arriva sulle postazioni.** Aprendo in sola lettura il pacchetto `BlindPhone-1.0.29-arm64.msi`, la tabella `Binary` contiene due librerie di azioni di WiX: `Wix4UtilCA_A64` (azione `WixShellExec`, la casella «Avvia BlindPhone») e `WixUiCa_A64` (azioni `PrintEula` e `ValidatePath` della procedura guidata). Sono l'unico codice di WiX che gira sulle postazioni, durante l'installazione. Il compilatore e le estensioni restano sulla macchina di chi costruisce. **Con la 7.0.1 le librerie sono una sola**: `WixUiCa_*` non c'è più (§9.2).

I punti marcati **[DA VERIFICARE]** in questo §2 e nel §4 sono sciolti nel §7 e nel §9.

---

## 3. Restare su WiX 5

**Supporto.** La pagina di WiX dice che le serie 3, 4 e 5 sono fuori dal supporto della comunità. Nella tabella del ciclo di vita la fine delle correzioni di sicurezza per la serie 5 è il **5 febbraio 2026**, quindi già passata. Esiste un supporto esteso a pagamento di FireGiant per le serie 3, 4 e 5: il prezzo non è stato verificato.

**Sicurezza.** Sul repository di WiX non c'è nessun avviso di sicurezza pubblicato (verificato il 15 dicembre 2026). La 7.0.1 è uscita il 26 ottobre 2026 in risposta a una correzione di un assembly .NET; il post di annuncio dice che non è una vulnerabilità di WiX e che l'assembly sta nello SDK di WiX, che non lo usa. **Non c'è quindi una falla nota nella 5 che la salita risolva.** Quello che manca è la garanzia che, se ne uscisse una, la 5 sarebbe corretta. Il rischio riguarda soprattutto le due librerie di azioni che stanno dentro il pacchetto (§2): codice di WiX che gira sulle postazioni durante l'installazione.

**Compatibilità.** Il tool 5.0.2 gira oggi sulla macchina di sviluppo, dove sono installati i runtime .NET 6, 8, 9 e 10. Non c'è un impedimento noto con gli SDK futuri, ma nessuno li sta provando: è il tipo di rottura che si scopre il giorno di un rilascio. Il tool 7.0.1 dichiara .NET 8 come framework di destinazione; se funzioni su una macchina con il solo SDK 10 è da provare **[DA VERIFICARE]**.

**Costo di restare:** nessuno oggi; cresce con il tempo, e un ente che chiedesse la catena di costruzione dell'installatore nell'audit si sentirebbe rispondere «un toolset senza supporto dal febbraio 2026».

---

## 4. Salire alla versione corrente

### 4.1 Quale versione

La **7.0.1** (26 ottobre 2026): è l'ultima, ha le correzioni di sicurezza per i consumatori fino al 5 febbraio 2028 e le stesse estensioni UI e Util alla stessa versione. La 6.0.2 costerebbe quanto la 7 (stessa quota) e scadrebbe un anno prima: non c'è ragione di scegliere la 6.

### 4.2 Modifiche incompatibili note

Dalle note di rilascio ufficiali (lette quasi per intero, §7 V5):

- **dalla 5 alla 6:** nessuna modifica incompatibile elencata; le note la dicono volutamente compatibile con la 5;
- **dalla 6 alla 7:** una sola, i percorsi relativi di `Files` (§2);
- **estensioni UI e Util:** niente di segnalato come incompatibile per gli elementi che usiamo. Non risulta documentato se il nome delle librerie `Wix4UtilCA_*` resti lo stesso né se `wix extension add -g Nome/Versione` funzioni come oggi **[DA VERIFICARE]**.

La pagina «Novità» di WiX non è stata letta: potrebbe elencare di più.

### 4.3 La quota di manutenzione

Quello che risulta dalle pagine di WiX, lette in sintesi **[DA VERIFICARE nel testo dei termini]**:

- **da quale versione:** dalla serie 6 in poi, per i pacchetti binari (compresi quelli NuGet). Le serie 3, 4 e 5 non la prevedono. La 6 ha termini propri (1.0), la 7 i termini 1.1;
- **chi deve pagare:** chi usa WiX **e genera ricavi**. Per la 7 la soglia riportata è di 10.000 dollari di ricavi lordi annui. Un prodotto gratuito è coperto se sostiene attività che generano ricavi; la FAQ cita come esempi la pubblicità e i servizi a pagamento. Un'esenzione per l'uso non commerciale non è stata trovata;
- **come si accetta:** con `-acceptEula wix7` nel comando `wix build`, o con `<AcceptEula>wix7</AcceptEula>` in un file di progetto, o una volta per utente con `wix eula accept wix7`. Senza accettazione la costruzione si ferma con l'errore `WIX7015`;
- **chi ne è esonerato:** chi paga i manutentori per il supporto;
- **sorgente:** le FAQ indicano come alternativa costruire WiX dal sorgente, sotto MS-RL. Non è confermato che eviti la quota, e comporta mantenere la catena di costruzione di WiX.

**Come si applica a BlindPhone.** BlindPhone è gratuito e libero (GPL-3.0-only). La domanda dei termini non è se il prodotto costa, ma se l'attività che gli sta intorno, cioè compensi per sviluppo, installazione, assistenza o formazione, genera ricavi e supera la soglia. Lo sa solo Stefano.

### 4.4 Lavoro e prove

**Lavoro** (stima, non misurata): da uno a due giorni, di cui la parte maggiore sono le prove.

- `tools/crea-installatore.ps1`: versione e controlli (`5.*` e `5.0.2` nei cinque punti del §2), aggiunta di `-acceptEula wix7`;
- `docs/INSTALLAZIONE.md` §1 e `README.md` («Serve WiX 5»): le istruzioni di installazione;
- `installer/BlindPhone.wxs`: solo se la costruzione lo chiede (nome delle librerie di azioni, percorso di `Files`).

**Prove necessarie**, tutte con il pacchetto costruito dalla versione nuova:

1. installazione pulita, x64 e arm64: file, collegamenti, voce nell'elenco delle app, casella «Avvia BlindPhone» e programma che parte con l'utenza dell'operatore;
2. **aggiornamento dalla 1.0.29**, costruita con WiX 5, alla versione nuova (stesso `UpgradeCode`): una sola voce nell'elenco, dati dell'operatore intatti, collegamenti e registrazioni dei link di chiamata al loro posto;
3. disinstallazione: le cartelle dei dati dell'operatore restano, il criterio sotto `HKLM\SOFTWARE\Policies\BlindPhone` e le chiavi dei link spariscono;
4. installazione silenziosa con le proprietà (`DESKTOP=0`, `CONFIGURAZIONE`, `PANNELLO`, `SEZIONIBLOCCATE`, `MESSAGGIO`);
5. i permessi di `%ProgramData%\BlindPhone` letti dopo l'installazione: devono essere quelli della stringa SDDL, con l'ereditarietà interrotta;
6. la pagina della licenza resta saltata, in avanti e indietro.

La prova 2 è la più importante: un aggiornamento che lascia due voci o tocca i dati di un centralinista è il guasto costoso.

---

## 5. Raccomandazione

*Scritta prima della decisione. D1 ha avuto risposta sì, quindi vale il secondo caso, «Se la risposta a D1 è sì».*

**Restare sulla 5.0.2 finché Stefano non ha risposto a D1, e rispondere entro il prossimo rilascio.** I motivi:

1. nulla di noto rende la 5.0.2 pericolosa oggi: nessun avviso su WiX, e la correzione dell'ottobre 2026 non riguardava la 5;
2. la salita obbliga ad accettare un contratto d'uso. Non è una scelta tecnica, e finché non è decisa la strada giusta è quella che non costringe a nulla;
3. il lavoro per salire è modesto e non peggiora aspettando qualche settimana. Peggiora il rischio: la 5 non riceve più correzioni, e le due librerie di azioni stanno nel pacchetto.

**Se la risposta a D1 è sì:** salire alla 7.0.1 nel prossimo ciclo di rilascio, con le prove del §4.4.

**Se la risposta è no:** restare sulla 5.0.2 e fissare una revisione. Proposta: **entro il 30 giugno 2027**, o prima se un ente chiede nell'audit la catena di costruzione dell'installatore, o se esce un avviso di sicurezza sulle azioni ausiliarie di WiX.

---

## 6. Decisione da prendere

| | Decisione | Sì | No |
|---|---|---|---|
| **D1** | Si passa a WiX 7.0.1 nel prossimo ciclo di rilascio, accettando i termini della quota di manutenzione (OSMF, termini 1.1) per i pacchetti costruiti con essa? | Si apre il lavoro del §4.4. Prima va letto il testo dei termini e va verificata la soglia | Resta la 5.0.2, con revisione entro il 30 giugno 2027 |

**Raccomandazione:** rispondere dopo aver letto i termini (V1). Se la quota non riguarda BlindPhone, o Stefano la accetta, la risposta tecnicamente migliore è sì.

**Risposta, 15 dicembre 2026: sì** («Sì, passiamo alla 7»). Il testo dei termini non era stato letto da una persona al momento della risposta: è stato letto per intero da Claude subito dopo, e quello che dice sta nel §9.5. Chi risponde per l'ente deve ancora confrontarlo con i propri ricavi (§9.5): **la risposta sì vale come scelta tecnica e come accettazione dei termini nello script, non come verifica che la quota non sia dovuta o che sia già pagata.**

---

## 7. Verifiche

| | Che cosa | Come | Esito (15 dicembre 2026) |
|---|---|---|---|
| V1 | Condizioni della quota: soglia, che cosa conta come «ricavi», uso non commerciale, effetto sui pacchetti già distribuiti | Leggere il testo dei termini 1.1 su `docs.firegiant.com/wix/osmf/`. Questa nota ne riporta una sintesi | **Fatta in parte.** Il testo del contratto (`OSMFEULA.txt`) è stato letto per intero; le FAQ solo in sintesi. Soglia, importi e che cosa si accetta sono nel §9.5. Non trovati: effetto retroattivo, trattamento di donazioni e stipendi. Manca la lettura da parte di una persona |
| V2 | La libreria `Wix4UtilCA_*` esiste con quel nome nella 7.0.1 | Costruire il pacchetto con la 7 su una copia del sorgente, fuori dal repository, senza modificare l'installatore in uso, e leggere la tabella `Binary` | **Sì.** `Wix4UtilCA_X64` e `Wix4UtilCA_A64` ci sono, con lo stesso nome, firmate e dell'architettura giusta. **Sparisce `WixUiCa_*`** (§9.2) |
| V3 | `Files` con percorso assoluto non cambia comportamento nella 7 | Stessa costruzione: confrontare l'elenco dei file del pacchetto con quello attuale | **Sì.** 335 file nel pacchetto x64, identici byte per byte alla pubblicazione; tabelle `File`, `Component`, `Directory` e `Feature` identiche a quelle costruite con la 5 |
| V4 | `wix extension add -g WixToolset.UI.wixext/7.0.1` e l'analogo per Util, e il tool 7.0.1 su una macchina con il solo SDK 10 | Su una macchina o un profilo puliti | **In parte.** Tool ed estensioni 7.0.1 si installano e girano, ma con `-acceptEula wix7` anche su `extension add` e `extension list`. **La macchina non era pulita** (runtime .NET 6, 8, 9 e 10 installati): «col solo SDK 10» non è provato. Scoperto il comportamento della cache delle estensioni (§9.4) |
| V5 | Ultime righe delle note di rilascio e pagina «Novità» di WiX, non lette | Leggerle | **Non fatta** |
| V6 | Aggiornamento dalla 1.0.29 costruita con WiX 5 a un pacchetto costruito con la 7 | Prova 2 del §4.4 | **Solo staticamente.** Le tabelle `Upgrade`, `Property` (compresi `UpgradeCode` e `ProductVersion`), `Component` e le sequenze sono identiche; cambia solo `ProductCode`, come a ogni costruzione. **L'aggiornamento vero non è stato provato** (§9.3) |
| V7 | Pacchetto arm64: prove 1 e 4 su una postazione Windows on ARM | Serve una macchina o una macchina virtuale ARM | **Non fatta**: nessuna macchina ARM. Il pacchetto arm64 si costruisce, ha le stesse differenze dell'x64 e `Wix4UtilCA_A64` è davvero una libreria arm64 |
| V8 | Procedura guidata: che cosa si vede e si sente quando si sceglie una cartella non valida (§9.2) | A schermo, con NVDA, su una macchina di prova | **Aperta**, nata dal confronto delle tabelle |

---

## 8. Fonti

Pagine lette il 15 dicembre 2026. Quelle marcate *sintesi* sono state lette attraverso un riassunto della pagina e non nel testo.

- Versioni e date: `github.com/wixtoolset/wix/releases`; pagine NuGet dei pacchetti `wix`, `WixToolset.UI.wixext` e `WixToolset.Util.wixext`
- Supporto: `firegiant.com/wixtoolset/` (da `wixtoolset.org`); `docs.firegiant.com/wix/`, tabella del ciclo di vita (*sintesi*)
- Quota di manutenzione: `docs.firegiant.com/wix/osmf/` (*sintesi*) e `docs.firegiant.com/wix/osmf/faq/` (*sintesi*); `opensourcemaintenancefee.org`
- Modifiche: `docs.firegiant.com/wix/whatsnew/releasenotes/`, letta quasi per intero (restano non lette le ultime righe)
- Sicurezza: `github.com/wixtoolset/wix/security/advisories`; il post di FireGiant del 26 ottobre 2026 sulla 7.0.1
- Licenza della 5.0.2: pagina NuGet del pacchetto `wix` 5.0.2 (MS-RL). La licenza delle due estensioni 5.0.2 non è stata letta e si assume uguale
- Termini della quota, versione 1.1 (aggiunte della 1.1 della nota): `github.com/wixtoolset/wix/blob/main/OSMFEULA.txt`, letto **per intero** ma senza numero di versione né data nel testo (la pagina del repository lo etichetta «v1.1»); FAQ `docs.firegiant.com/wix/osmf/faq/` e pagina `docs.firegiant.com/wix/osmf/`, **in sintesi**. Non lette: `opensourcemaintenancefee.org`, le ancore delle FAQ, i termini della 6

---

## 9. Esito della salita alla 7.0.1

Aggiunta della versione 1.1. Quello che segue è misurato il 15 dicembre 2026, tranne dove è scritto **[non provato]**.

### 9.1 Che cosa è cambiato nel repository

| File | Che cosa |
|---|---|
| `tools/crea-installatore.ps1` | `$versioneWix = '7.0.1'` e `$eulaWix = 'wix7'`, ciascuno in un punto solo. Controlla che il tool sia la 7.0.1 (altrimenti dice di aggiornarlo) e che le due estensioni ci siano alla stessa versione, leggendo la riga intera dell'elenco. Passa `-acceptEula wix7` alla costruzione e all'elenco delle estensioni, e lo scrive a video. Indica la versione in ogni `-ext`. Il commento d'uso dice che **chi lo esegue accetta i termini** |
| `docs/INSTALLAZIONE.md` §1 | Installazione di WiX 7.0.1 e delle estensioni, come aggiornare la 5, e un paragrafo sulla quota |
| `README.md` | «Serve WiX 7» e che lo script ne accetta i termini |
| `installer/BlindPhone.wxs` | **Non modificato** |

Lo script è stato provato su una copia fuori dal repository, perché scrive in `dist\`, dove stanno i pacchetti firmati della 1.0.29. Con la 7 costruisce. Con la 5 sul `PATH` si ferma e dice di aggiornarla. Con la 7 ma senza le estensioni 7.0.1 si ferma e dice come installarle. Il pacchetto che ne esce è equivalente a quello costruito a mano: differiscono il codice del prodotto e il nome, perché a mano l'etichetta era scritta senza «beta».

Due scelte da conoscere:

- lo script **accetta i termini per chiunque lo esegua**, come prevedeva il §4.4. Se un giorno il pacchetto lo costruiranno altre persone, un interruttore esplicito (per esempio `-AccettoTerminiWix`) farebbe accettare a ciascuno i termini da sé. Non è stato fatto perché nessuno lo ha chiesto;
- il controllo delle estensioni **non guarda il codice di uscita dell'elenco**: su una macchina senza nessuna estensione WiX risponde con codice 2 e nessuna riga, ed è il caso in cui deve uscire il messaggio che dice come installarle.

### 9.2 Confronto dei pacchetti

Stesso `.wxs`, stessa pubblicazione (335 file per x64, 334 per arm64), costruiti con la 5.0.2 e con la 7.0.1 e con le estensioni dichiarate con la versione. Le tabelle MSI di ciascun pacchetto sono state scaricate in sola lettura e confrontate riga per riga.

| | x64 | arm64 |
|---|---|---|
| Dimensione con la 5.0.2 | 69.425.989 byte | 63.150.798 byte |
| Dimensione con la 7.0.1 | 69.270.074 byte | 62.994.883 byte |
| Differenza | −155.915 byte | −155.915 byte |
| Tabelle, 5 → 7 | 37 → 37 | 37 → 37 |
| Righe scaricate, 5 → 7 | 1.965 → 1.955 | 1.962 → 1.952 |

**Ogni altra tabella è identica riga per riga**: `Property` (salvo `ProductCode`; `UpgradeCode` e `ProductVersion` sono uguali), `Upgrade`, `LaunchCondition`, `Feature`, `Component`, `File`, `MsiFileHash`, `Directory`, `Registry`, `Shortcut`, `MsiLockPermissionsEx` (la stringa SDDL dei permessi di `%ProgramData%\BlindPhone`), `AppSearch`, `RegLocator`, `Media` e le sequenze di installazione.

**Che cosa cambia:**

1. **Il codice del prodotto**, che si genera a ogni costruzione.
2. **`WixUiCa_X64` e `WixUiCa_A64` non ci sono più** nella tabella `Binary` (179.472 e 175.888 byte), e con loro le azioni `WixUIValidatePath_*` e `WixUIPrintEula_*`. **`Wix4UtilCA_X64` e `Wix4UtilCA_A64` restano** con lo stesso nome (400.144 → 423.352 byte per x64, 394.512 → 417.712 per arm64): versione 7.0.1.0, firma Authenticode valida, architettura verificata dall'intestazione del file (x64 e arm64). La differenza di dimensione è questa: −179 KB di una libreria tolta, +23 KB dell'altra cresciuta.
3. **La scelta della cartella.** Con la 5, «Avanti» nella pagina della cartella lanciava `WixUIValidatePath` e, se il percorso non risultava valido, apriva `InvalidDirDlg` («La directory di installazione deve trovarsi su un disco rigido locale.»). Con la 7 usa l'evento nativo `CheckTargetPath`, e `InvalidDirDlg` (un dialogo e tre controlli) non c'è più. Lo stesso vale per «OK» nella finestra «Sfoglia». Il pulsante «Stampa» della pagina della licenza usa `MsiPrint`: per noi è irrilevante, la pagina è saltata. **[non provato]** che cosa si vede e che cosa legge NVDA quando si sceglie una cartella non valida (un disco di rete, un'unità rimovibile, un percorso che non esiste): è V8. Nelle installazioni silenziose (`/qn`) non c'è procedura guidata, quindi nessuno dei due controlli si applica.
4. **29 righe di linea dei dialoghi** passano da 370 a 373 di larghezza: un ritocco grafico di tre unità.

**Contenuto.** Con un'installazione amministrativa (`msiexec /a`) del pacchetto x64 costruito con la 7, in una cartella di prova, sono usciti 335 file più la copia del pacchetto. Confrontati per percorso e per SHA-256 con la cartella di pubblicazione: nessun file in più, nessuno in meno, nessuno diverso. Le sequenze amministrative contengono solo la copia dei file, senza azioni personalizzate.

**Regole ICE.** `wix msi validate` dà lo stesso risultato sui due pacchetti x64: ICE38, ICE43 e ICE57 sui componenti `CollegamentoMenuAvvio` e `CollegamentoDesktop` (sei errori) e ICE61 sull'`AllowSameVersionUpgrades` (un avviso). Sono giudizi che il `.wxs` produceva già con la 5 e non nascono con questa salita; non sono stati toccati.

### 9.3 Che cosa non è stato provato

La sessione non ha privilegi di amministratore, e installare un pacchetto per tutti gli utenti li richiede. **Non è stata fatta nessuna installazione, nessun aggiornamento e nessuna disinstallazione.** Restano da fare, su una macchina di prova, le prove 1–6 del §4.4 e V8.

La più importante è la 2: installare il pacchetto firmato `dist\BlindPhone-1.0.29-x64.msi`, costruito con la 5, e poi sopra un pacchetto della stessa versione costruito con la 7 (con `-SaltaFirma`, che basta alla prova). Deve restare una sola voce nell'elenco delle app, con i dati dell'operatore intatti e i collegamenti e i link di chiamata al loro posto. Le tabelle dicono che deve andare, perché `UpgradeCode`, tabella `Upgrade` e GUID dei componenti sono uguali; non dicono che vada.

Per arm64 serve una macchina Windows on ARM (V7).

### 9.4 La cache delle estensioni: tre fatti scoperti provando

1. **Con due versioni della stessa estensione nella cache, un `-ext Nome` senza versione sceglie la più alta**, qualunque tool lo lanci. Con le 7.0.1 installate, la WiX 5 con il vecchio comando si fermava con `WIX0144` («extension could not be found»). Per questo lo script indica sempre la versione di ogni estensione. Chi costruisce da un ramo che usa ancora la 5 deve indicarla anche lui, o togliere le 7.0.1 dalla cache.
2. Ogni tool segnala come `(damaged)`, con l'avviso `WIX6101`, le estensioni dell'altra famiglia. È un avviso: restano nell'elenco e si usano se richieste con la versione.
3. **`wix extension remove -g Nome/7.0.1`, lanciato con il tool 7, ha tolto dalla cache anche le 5.0.2**: dopo, la cartella `%USERPROFILE%\.wix\extensions` non c'era più. Il comando sembra togliere l'estensione con tutte le sue versioni **[visto in un caso solo]**. Le 5.0.2 sono state reinstallate con `wix extension add -g Nome/5.0.2` e la 5 costruisce di nuovo lo stesso pacchetto (69.425.989 byte). Per togliere una sola versione basta cancellare a mano la sua cartella in `%USERPROFILE%\.wix\extensions\<nome>\<versione>`, ed è come si è fatto nelle prove successive.

Con nessuna estensione installata l'elenco risponde con codice 2 e nessuna riga. Il tool globale 5.0.2 della macchina di sviluppo non è stato toccato: la 7.0.1 si è provata da una cartella temporanea della sessione, e per usare lo script la 7.0.1 va installata come dice INSTALLAZIONE.md §1.

### 9.5 I termini della quota: che cosa si accetta

Il testo del contratto (`OSMFEULA.txt`) è stato letto per intero; le FAQ e la pagina OSMF solo in sintesi. **Non li ha ancora letti una persona del progetto.**

| Punto | Che cosa risulta | Fonte |
|---|---|---|
| Chi deve pagare | Chi usa i binari di WiX 7 in attività che generano ricavi, con **ricavi lordi annui di almeno 10.000 dollari**. Sotto soglia si è esenti. È esente anche chi paga ai manutentori un supporto separato | Contratto, §1 (testo integrale) |
| Unità | L'organizzazione: un pagamento copre sviluppatori, macchine di costruzione e prodotti, comprese controllate, divisioni e consulenti sui suoi progetti. Una persona conta i ricavi lordi dei lavori che usano WiX | FAQ (sintesi) |
| Prodotti gratuiti | Contano se sostengono attività che generano ricavi (esempi: pubblicità, servizi a pagamento); altrimenti vale la soglia | FAQ (sintesi) |
| Enti pubblici | Imposte, stanziamenti e sovvenzioni contano come ricavi lordi. **Da valutare se il pacchetto lo costruisce un ente pubblico o chi lavora per uno** | FAQ (sintesi) |
| Importi | FireGiant, all'anno: 120 dollari sotto i 20 dipendenti, 480 da 20 a 100, 720 sopra. GitHub Sponsors, al mese: 10, 40 e 60. **Il contratto non contiene importi** e rimanda ai termini di pagamento del progetto | FAQ (sintesi): da verificare |
| Che cosa si accetta | Il contratto riguarda solo i binari e **non è una licenza**: il sorgente resta sotto MS-RL. Il mancato rispetto dei termini di pagamento «può comportare la sospensione dell'accesso ai binari»; non impedisce di ottenere o ridistribuire binari da altre fonti né di compilarli da sé | Contratto, §2–§4 |
| Pacchetti prodotti | Il contratto non limita la ridistribuzione degli installatori che si producono, e chi li installa non paga. Restano gli avvisi delle licenze open source delle parti di WiX che finiscono nei pacchetti | Contratto, §4; FAQ |
| Come si accetta | `-acceptEula wix7` a ogni comando, oppure `<AcceptEula>wix7</AcceptEula>` nel progetto, oppure `wix eula accept wix7` (una volta per utente e macchina). Va fatto anche se si è esenti. Senza: `error WIX7015: You must accept the Open Source Maintenance Fee (OSMF) EULA to use WiX Toolset v7` | Pagina OSMF (sintesi); il messaggio è stato osservato |
| Che cosa dà | Finanzia la manutenzione, comprese le correzioni di sicurezza; non garantisce correzioni di errori né supporto | FAQ (sintesi) |
| Come smettere | Usare una serie senza quota (3, 4 o 5) o costruire WiX dal sorgente | FAQ (sintesi) |

**Non trovato nei testi letti:** l'effetto sui pacchetti già distribuiti, il trattamento di donazioni, stipendi e consulenze, e il numero di versione e la data del contratto (l'etichetta «v1.1» sta nella pagina del repository, non nel testo).

**Che cosa resta a chi risponde per l'ente:** stabilire se i ricavi lordi annui dell'organizzazione che costruisce BlindPhone raggiungono i 10.000 dollari, e in quel caso pagare la quota o tornare alla 5.0.2.

**Come tornare indietro.** Annullare il commit di questa salita, riportare il tool con `dotnet tool update --global wix --version 5.0.2` e, se mancano, reinstallare le estensioni 5.0.2 come nella versione precedente di INSTALLAZIONE.md §1. Nessun pacchetto già costruito dipende dalla 7.
