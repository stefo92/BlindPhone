# BlindPhone — WiX per l'installatore: restare sulla 5 o salire alla 7

**Documento tecnico complementare a [INSTALLAZIONE.md](INSTALLAZIONE.md)**

| | |
|---|---|
| **Versione** | 1.0, 15 dicembre 2026 |
| **Ambito** | Che cosa dell'installatore dipende da WiX, che cosa comporta restare sulla 5.0.2, che cosa comporta salire alla 7.0.1, e la decisione che serve |
| **Fonti** | `installer/BlindPhone.wxs` e `tools/crea-installatore.ps1` al commit `2382b4a` del ramo `chore/sistemazioni-librerie`; il pacchetto `dist/BlindPhone-1.0.29-arm64.msi`, aperto in sola lettura; le pagine di rilascio, ciclo di vita, quota di manutenzione e pacchetti NuGet di WiX, lette il 15 dicembre 2026 (elenco in §8) |
| **Base di codice** | Per questa analisi non è stata scritta né modificata alcuna riga dell'installatore: né `installer\BlindPhone.wxs` né `tools\crea-installatore.ps1` |
| **Stato delle decisioni** | Una sola, D1 (§6), che aspetta Stefano. Nessun intervento parte senza la sua risposta |
| **Stato dei dati** | I punti marcati **[DA VERIFICARE]** vanno provati costruendo l'installatore con la versione nuova (§7). Le condizioni della quota di manutenzione (§4.3) sono riportate da pagine lette in sintesi: vanno lette da Stefano nel testo dei termini prima di rispondere a D1 |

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

---

## 1. Sintesi

L'installatore si costruisce oggi con **WiX 5.0.2** (5 ottobre 2024, ultima della serie 5) e con le estensioni `WixToolset.UI.wixext` e `WixToolset.Util.wixext` 5.0.2: lo conferma `wix --version` sulla macchina di sviluppo. La serie 5 è **fuori dal supporto della comunità**. L'ultima versione è la **7.0.1** (26 ottobre 2026); la 6.0.2 è del 28 agosto 2025.

Il fatto che pesa di più non è tecnico: **dalla serie 6 i pacchetti binari di WiX hanno una quota di manutenzione** (Open Source Maintenance Fee), dovuta da chi usa WiX e genera ricavi, e va accettata con un contratto d'uso. La 5.0.2 ha la licenza MS-RL e non ha quota. Accettare quel contratto è una scelta di Stefano, non una scelta di compilazione.

Dal lato tecnico, salire è poca cosa: le note di rilascio non riportano modifiche incompatibili dalla 5 alla 6 e ne riportano una sola nella 7, che a prima vista non tocca questo installatore. Il lavoro vero sono le prove (§4.4).

| Strada | Quota | Correzioni di sicurezza fino al | Lavoro | Raccomandazione |
|---|---|---|---|---|
| **A.** Restare sulla 5.0.2 | no | già scadute (5 febbraio 2026) | nessuno | **sì, per ora**, con una revisione datata (§5) |
| **B.** Salire alla 7.0.1 | sì, se i ricavi superano la soglia dei termini | 5 febbraio 2028 | 1–2 giorni più prove (stima) | sì, **se Stefano risponde sì a D1** |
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
| Costruzione | `wix build -arch -culture it-IT -ext ... -d ... -o`; lo script controlla che `wix` e le due estensioni siano installati e **nomina la versione `5.*` e `5.0.2` in cinque punti**: tre righe del commento d'uso e due messaggi d'errore | Da cambiare insieme alla versione |
| Firma | **Non dipende da WiX.** La firma applicativa è ECDSA con `openssl`, in un file `.sig` accanto all'`.msi`. La firma Authenticode, se si fa, è un passo a parte con `signtool` (INSTALLAZIONE.md, «La firma Authenticode») | Niente |

**Che cosa di WiX arriva sulle postazioni.** Aprendo in sola lettura il pacchetto `BlindPhone-1.0.29-arm64.msi`, la tabella `Binary` contiene due librerie di azioni di WiX: `Wix4UtilCA_A64` (azione `WixShellExec`, la casella «Avvia BlindPhone») e `WixUiCa_A64` (azioni `PrintEula` e `ValidatePath` della procedura guidata). Sono l'unico codice di WiX che gira sulle postazioni, durante l'installazione. Il compilatore e le estensioni restano sulla macchina di chi costruisce.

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

---

## 7. Verifiche

| | Che cosa | Come |
|---|---|---|
| V1 | Condizioni della quota: soglia, che cosa conta come «ricavi», uso non commerciale, effetto sui pacchetti già distribuiti | Leggere il testo dei termini 1.1 su `docs.firegiant.com/wix/osmf/`. Questa nota ne riporta una sintesi |
| V2 | La libreria `Wix4UtilCA_*` esiste con quel nome nella 7.0.1 | Costruire il pacchetto con la 7 su una copia del sorgente, fuori dal repository, senza modificare l'installatore in uso, e leggere la tabella `Binary` |
| V3 | `Files` con percorso assoluto non cambia comportamento nella 7 | Stessa costruzione: confrontare l'elenco dei file del pacchetto con quello attuale |
| V4 | `wix extension add -g WixToolset.UI.wixext/7.0.1` e l'analogo per Util, e il tool 7.0.1 su una macchina con il solo SDK 10 | Su una macchina o un profilo puliti |
| V5 | Ultime righe delle note di rilascio e pagina «Novità» di WiX, non lette | Leggerle |
| V6 | Aggiornamento dalla 1.0.29 costruita con WiX 5 a un pacchetto costruito con la 7 | Prova 2 del §4.4 |
| V7 | Pacchetto arm64: prove 1 e 4 su una postazione Windows on ARM | Serve una macchina o una macchina virtuale ARM |

---

## 8. Fonti

Pagine lette il 15 dicembre 2026. Quelle marcate *sintesi* sono state lette attraverso un riassunto della pagina e non nel testo.

- Versioni e date: `github.com/wixtoolset/wix/releases`; pagine NuGet dei pacchetti `wix`, `WixToolset.UI.wixext` e `WixToolset.Util.wixext`
- Supporto: `firegiant.com/wixtoolset/` (da `wixtoolset.org`); `docs.firegiant.com/wix/`, tabella del ciclo di vita (*sintesi*)
- Quota di manutenzione: `docs.firegiant.com/wix/osmf/` (*sintesi*) e `docs.firegiant.com/wix/osmf/faq/` (*sintesi*); `opensourcemaintenancefee.org`
- Modifiche: `docs.firegiant.com/wix/whatsnew/releasenotes/`, letta quasi per intero (restano non lette le ultime righe)
- Sicurezza: `github.com/wixtoolset/wix/security/advisories`; il post di FireGiant del 26 ottobre 2026 sulla 7.0.1
- Licenza della 5.0.2: pagina NuGet del pacchetto `wix` 5.0.2 (MS-RL). La licenza delle due estensioni 5.0.2 non è stata letta e si assume uguale
