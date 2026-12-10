# BlindPhone — Modificare le impostazioni delle postazioni da remoto

**Documento tecnico: modalità possibili, confronto e decisioni da prendere**

| | |
|---|---|
| **Versione** | 1.0, 9 dicembre 2026 |
| **Ambito** | Come un amministratore può cambiare le impostazioni di BlindPhone su postazioni già installate senza sedersi davanti a ciascuna: le modalità possibili, che cosa richiedono all'ente, che cosa costano e quali rischi aprono |
| **Base di codice BlindPhone** | Ramo `codec-opus`, commit `c2a970f` (versione 1.0.26.2): `ConfigurationBundle`, `ConfigurationBundleService`, `ConfigurationPolicy`, `MachinePolicyStore`, `SettingsService`, `SecretStore`, `LiveSettingsApplier`, `UpdateService`, `UpdateSignature`, `CallLinkChannel`, `installer/BlindPhone.wxs`. Per questa analisi non è stata scritta né modificata alcuna riga di codice |
| **Stato delle decisioni** | Da prendere con il committente: elenco in §8 |
| **Stato dei dati** | Il comportamento di BlindPhone è letto nel codice. Quello di centralini, criteri di gruppo e Intune viene dalla loro documentazione: i punti marcati **[DA VERIFICARE]** vanno provati prima dello sviluppo (§9) |

---

## Indice

1. [Sintesi](#1-sintesi)
2. [Che cosa c'è già](#2-che-cosa-ce-già)
3. [Le modalità possibili](#3-le-modalità-possibili)
4. [Confronto](#4-confronto)
5. [Temi comuni a tutte le modalità](#5-temi-comuni-a-tutte-le-modalità)
6. [Che cosa non fare](#6-che-cosa-non-fare)
7. [Proposta a fasi](#7-proposta-a-fasi)
8. [Decisioni da prendere](#8-decisioni-da-prendere)
9. [Verifiche prima dello sviluppo](#9-verifiche-prima-dello-sviluppo)

---

## 1. Sintesi

**Metà del lavoro esiste già, ma solo all'avvio.** BlindPhone sa leggere un pacchetto di configurazione (`.bpcfg`) lasciato in `%ProgramData%\BlindPhone` e un criterio di blocco scritto in `HKLM\SOFTWARE\Policies\BlindPhone`. Entrambi si distribuiscono da remoto con gli strumenti che l'ente ha già: criteri di gruppo, Intune, SCCM, uno script. Mancano quattro cose:

- **il pacchetto si legge solo all'avvio.** Un posto operatore resta acceso tutto il turno, quindi una modifica distribuita alle nove arriva il giorno dopo;
- **non c'è una via che non passi dal dominio.** Le postazioni fuori da Active Directory e da Intune non si raggiungono: comuni piccoli, lavoro agile, sedi staccate;
- **chi amministra non sa che cosa è stato applicato.** Non c'è un riscontro, se non andando a leggere il registro diagnostico postazione per postazione;
- **le password non viaggiano.** È una scelta giusta (DPAPI), ma il cambio della password di un interno resta un intervento sulla postazione.

Le modalità possibili sono sei. Non si escludono: si sommano.

| Modalità | Che cosa fa | Che cosa serve all'ente | Sforzo (stima) | Raccomandazione |
|---|---|---|---|---|
| **A.** Pacchetto distribuito, **applicato a caldo** | Il `.bpcfg` che arriva in `ProgramData` si applica senza riavvio, a linea libera | Criteri di gruppo, Intune o SCCM, come oggi | 2–3 giorni | **Sì, per prima** |
| **B.** **Criteri di gruppo campo per campo** (modelli ADMX) | Valori imposti singolarmente dal registro, come per Edge e Chrome | Criteri di gruppo o Intune | 5–8 giorni | Solo se un ente lo chiede |
| **C.** **Server di configurazione dell'ente**, a richiesta della postazione | La postazione scarica da un indirizzo HTTPS un pacchetto **firmato dall'ente**, comune, per postazione o per utente | Una cartella pubblicata su un server web, come per gli aggiornamenti | 6–10 giorni | **Sì, come seconda fase** |
| **D.** **Console centrale** con collegamento permanente | Elenco delle postazioni accese, modifica immediata, conferma di ritorno | Un servizio da installare, mantenere e mettere in sicurezza | 6–10 settimane | No, per ora |
| **E.** **Avviso dal centralino** (`NOTIFY check-sync`) | Il centralino dice alla postazione «ricontrolla adesso»; il contenuto arriva da C | Asterisk o FreePBX; Yeastar e 3CX **[DA VERIFICARE]** | 1 giorno, sopra C | Facoltativa, con C |
| **F.** **Riga di comando** verso il programma avviato | `BlindPhone.exe --applica pacchetto.bpcfg` o `--imposta Sezione.Campo=valore` da uno script remoto | Qualunque strumento di esecuzione remota: Intune, SCCM, PowerShell | 2–3 giorni | **Sì, insieme ad A** |

La proposta (§7) è **A + F subito**: usano l'infrastruttura che c'è e coprono l'assistenza su una postazione sola. Poi **C**, che è l'unica modalità che raggiunge le postazioni fuori dal dominio. La console (D) va valutata solo se più enti chiedono un inventario: è un prodotto a sé, e diventa il bersaglio più appetibile della rete.

---

## 2. Che cosa c'è già

### 2.1 Pacchetto di configurazione

`src/BlindPhone.Infrastructure/ConfigurationBundle.cs`. Un file JSON `.bpcfg` esportato dal pannello (*Impostazioni → Configurazione → Esporta*). Contiene:

- le **sezioni scelte** della configurazione (account SIP, centralino, audio, accessibilità, chiamate, tasti, rubrica, diagnostica, area di notifica, rete);
- i **profili dei tasti rapidi**;
- un **criterio di blocco**, facoltativo;
- una **revisione** decisa dall'amministratore.

Si applica in tre modi: con l'installatore (`CONFIGURAZIONE=...`), copiandolo in `%ProgramData%\BlindPhone\configurazione-predefinita.bpcfg`, oppure importandolo a mano dal pannello. Le regole che contano per il remoto:

- **si applica solo all'avvio**: `App.ApplyProvisioning` chiama `ApplyProvisioningIfNewer` una volta (`src/BlindPhone.App/App.xaml.cs`, intorno alla riga 338);
- **si applica una volta per revisione**: la postazione ricorda l'ultima (`AppliedConfigurationRevision`). Dopo, l'operatore può cambiare le sezioni non bloccate;
- **si applica solo da una cartella modificabile dai soli amministratori** (`ProtectedLocation.IsAdminOnly`). L'installatore crea `ProgramData\BlindPhone` con quei permessi;
- **sovrascrive solo le sezioni dichiarate**: un pacchetto senza «account SIP» lascia a ogni postazione il suo interno;
- **annuncia l'esito ad alta voce**, e annuncia a parte ogni abbassamento della sicurezza: verifica dei certificati spenta, centralino cambiato, server degli aggiornamenti o dell'assistenza cambiati (`DescribeSecurityDowngrades`).

### 2.2 Criterio di blocco

`src/BlindPhone.Core/Domain/ConfigurationPolicy.cs` e `src/BlindPhone.Infrastructure/MachinePolicyStore.cs`. Il pannello può essere aperto, consultabile ma non modificabile, oppure chiuso da password. Si possono bloccare singole sezioni e lasciare un messaggio per l'operatore. Due livelli:

- **di postazione**, in `HKLM\SOFTWARE\Policies\BlindPhone`: l'unico che sia un vincolo vero, perché l'utente non lo può scrivere. Lo scrivono l'installatore o un criterio di gruppo;
- **dell'utente**, nel pacchetto: protegge dall'errore, non dalla volontà.

Il criterio blocca **sezioni intere**, non singoli campi.

### 2.3 Applicazione senza riavvio

`src/BlindPhone.App/LiveSettingsApplier.cs` porta ogni salvataggio dentro i servizi già avviati. **Account SIP e buffer audio ricostruiscono il motore telefonico, e per questo aspettano che la linea sia libera**, dicendolo all'operatore. È esattamente il comportamento che serve a una modifica arrivata da remoto: la modalità A può appoggiarsi su questo senza riscriverlo.

### 2.4 Segreti

`SecretStore` in `src/BlindPhone.Infrastructure/SettingsService.cs`. Password SIP e Client Secret dell'API stanno sotto DPAPI con ambito utente, e ognuno è **legato all'host per cui è stato inserito**. Se un pacchetto cambia il registrar o il centralino, la password non parte verso il server nuovo: l'operatore sente perché e la reinserisce. Nessuna modalità remota deve indebolire questo legame (§5.4).

### 2.5 Aggiornamenti firmati

`UpdateService` e `UpdateSignature`. Il modello è già quello che serve alla modalità C: **il server è una cartella con dentro dei file**, si accettano solo `https://` e `ftps://`, e ogni pacchetto si verifica con una firma ECDSA P-256. La chiave pubblica è incorporata nel binario. La firma degli aggiornamenti è dell'autore, mentre quella delle configurazioni dovrà essere **dell'ente** (§5.5).

### 2.6 Canale locale fra istanze

`src/BlindPhone.App/CallLinkChannel.cs`. Una named pipe con cui una seconda istanza passa un link di chiamata a quella già avviata, e controlla quale processo risponde. È il canale su cui si appoggia la modalità F.

### 2.7 Che cosa si fa oggi, senza sviluppo

- **Assistenza remota** (Assistenza rapida, desktop remoto) e modifica dal pannello. Funziona, ma il tecnico non sente la sintesi vocale. Inoltre l'operatore non vedente perde il controllo della postazione per tutto l'intervento, e va fatto a linea libera.
- **Un nuovo `.bpcfg` con revisione più alta in `ProgramData`**, con un criterio di gruppo o un pacchetto Intune. Funziona al riavvio successivo di BlindPhone.
- **Un valore nuovo in `HKLM\SOFTWARE\Policies\BlindPhone`**: vale anche questo dal riavvio successivo.
- **Modificare `settings.json` nel profilo dell'utente** tramite la condivisione amministrativa. Da non fare: il programma avviato lo riscrive alla prima modifica, e i segreti non si toccano.

---

## 3. Le modalità possibili

### A. Pacchetto distribuito, applicato a caldo

**Come funziona.** Resta tutto come oggi: stesso file, stessa cartella, stessa verifica dei permessi, stessa revisione. Cambia **quando** si guarda:

- all'avvio, come oggi;
- quando il file cambia: un `FileSystemWatcher` su `%ProgramData%\BlindPhone`, con un ritardo di qualche secondo perché la copia finisca;
- quando Windows applica i criteri: `RegisterGPNotification`, che segnala il termine di ogni aggiornamento dei criteri di gruppo. Con lo stesso segnale si rilegge anche il criterio di blocco in `HKLM`;
- per sicurezza, ogni 15–30 minuti: il watcher può perdere eventi, soprattutto se la cartella viene sostituita intera.

Trovato un pacchetto con revisione più alta, si applica con le regole di §5.2: mai durante una chiamata per account e rete, mai con le impostazioni aperte, sempre annunciato.

**Che cosa serve all'ente.** Niente di nuovo: un criterio di gruppo con le *Preferenze → File*, un'app Win32 o uno script di Intune, una distribuzione SCCM. Per una modifica urgente si forza l'aggiornamento: `gpupdate /force`, oppure *Sincronizza* in Intune.

**Limiti.** Non è istantanea: i criteri di gruppo si riapplicano ogni 90 minuti, più uno scarto casuale fino a 30. Intune si sincronizza circa ogni otto ore **[DA VERIFICARE]** sul tenant dell'ente. Non raggiunge le postazioni fuori dominio. Non dice all'amministratore che cosa è stato applicato, a meno di aggiungere lo stato di §5.6.

**Sforzo.** 2–3 giorni, prove comprese. Il grosso è decidere e collaudare i momenti di applicazione (§5.2), non leggere il file.

### B. Criteri di gruppo campo per campo (modelli ADMX)

**Come funziona.** È il modello dei browser. Sotto `HKLM\SOFTWARE\Policies\BlindPhone` (e `HKCU\SOFTWARE\Policies\BlindPhone` per utente) si scrivono valori singoli:

```
HKLM\SOFTWARE\Policies\BlindPhone\Imposte
    Pbx.Host                REG_SZ     pbx.ente.local
    Audio.VolumeSuoneria    REG_DWORD  80
HKLM\SOFTWARE\Policies\BlindPhone\Predefinite
    Accessibility.Verbosity REG_SZ     Ridotta
```

- **Imposte**: vincono sempre, si rileggono a caldo e nel pannello il campo è in sola lettura con il messaggio dell'amministratore;
- **Predefinite**: valgono finché l'operatore non le cambia.

Con BlindPhone si distribuiscono i file `BlindPhone.admx` e `it-IT\BlindPhone.adml`. Chi amministra trova le voci nell'editor dei criteri di gruppo, in italiano, con la spiegazione di ciascuna.

**Che cosa aggiunge rispetto ad A.** Granularità per campo invece che per sezione. Valori diversi per utente con il *targeting a livello di elemento* delle preferenze di gruppo: per esempio l'interno SIP per ciascun utente. E nessun file da preparare: si spunta una voce nell'editor.

**Limiti.** Ogni impostazione nuova richiede una voce nel catalogo dei criteri e nei modelli: è un costo di manutenzione permanente. Il pannello deve saper bloccare un campo singolo, cosa che oggi non fa. Intune accetta modelli ADMX personalizzati, ma con limiti sulle chiavi che possono scrivere **[DA VERIFICARE]**.

**Sforzo.** 5–8 giorni: catalogo, lettura e precedenza, blocco per campo nel pannello, modelli ADMX/ADML, documentazione.

### C. Server di configurazione dell'ente

**Come funziona.** In `HKLM\SOFTWARE\Policies\BlindPhone` (o con una proprietà dell'installatore) si scrive l'indirizzo di una cartella HTTPS dell'ente, per esempio `https://intranet.ente.it/blindphone/configurazione/`. La postazione vi cerca, in quest'ordine, fino a tre pacchetti, ciascuno con la sua firma `.sig` accanto:

```
comune.bpcfg                  per tutte le postazioni
postazioni/URP-PC03.bpcfg     per il computer (nome di Windows)
utenti/mrossi.bpcfg           per l'utente di Windows
```

Si applicano a strati: il successivo vince sul precedente, sezione per sezione. Si controlla all'avvio, ogni 30 minuti (regolabile) e quando arriva l'avviso di E. La richiesta è condizionale (`If-None-Match`): quando non è cambiato niente il server risponde con poche decine di byte.

Il server è **una cartella con dentro dei file**, come per gli aggiornamenti: IIS, nginx, una condivisione pubblicata, un hosting qualunque. Non c'è un servizio da installare. Sulla rete interna di un ente con Active Directory l'accesso si può limitare con l'autenticazione integrata di Windows: la postazione si presenta con l'utente collegato, senza password da configurare.

**Che cosa aggiunge.** Raggiunge le postazioni fuori dominio e fuori sede, se il server è raggiungibile. Permette valori diversi per postazione o per utente senza criteri di gruppo. È più rapida di A: al massimo l'intervallo di controllo, o subito con E. Funziona uguale per l'ente con mille postazioni e per il comune con tre.

**Che cosa richiede in più.** **La firma dell'ente** (§5.5). La cartella sta su un server di rete, e la verifica dei permessi di A qui non significa niente: senza firma, chi controlla il server o il percorso controlla il centralino di ogni postazione. Serve quindi uno strumento per firmare, una riga nel pannello di esportazione o un comando, e una chiave pubblica distribuita in `HKLM`.

**Sforzo.** 6–10 giorni: scaricamento a strati, firma e strumento per firmare, controllo periodico, prove con un server vero.

### D. Console centrale con collegamento permanente

**Come funziona.** Ogni postazione apre un collegamento **in uscita** (WebSocket o *long polling*) verso un servizio dell'ente. Da una console web l'amministratore:

- vede quali postazioni sono accese, con versione e configurazione;
- modifica un campo e lo spinge subito;
- riceve la conferma di applicazione, o il rifiuto con il motivo.

**Che cosa aggiunge.** Immediatezza, inventario, riscontro, e la lettura a distanza della configurazione di una postazione durante una chiamata di assistenza.

**Che cosa costa.** È un secondo prodotto, non una funzione:

- un servizio con autenticazione degli amministratori e registro delle operazioni;
- una console che deve essere accessibile anch'essa, perché chi amministra può essere non vedente;
- aggiornamenti propri e un collaudo di sicurezza proprio.

Concentra il rischio: chi entra nella console sposta il centralino di tutte le postazioni in un colpo, ed è il bersaglio più appetibile della rete dell'ente. L'inventario di postazioni e utenti è un trattamento di dati personali, da mettere nel registro dei trattamenti dell'ente.

**Sforzo.** 6–10 settimane per una prima versione, poi manutenzione continua.

### E. Avviso dal centralino (`NOTIFY check-sync`)

**Come funziona.** I telefoni da scrivania si fanno riconfigurare così: il centralino manda all'interno un `NOTIFY` SIP con `Event: check-sync`, e il telefono riscarica la sua configurazione. In Asterisk e FreePBX è `pjsip send notify <voce> endpoint <interno>`, con la voce definita in `pjsip_notify.conf`. BlindPhone riceverebbe quel `NOTIFY` e anticiperebbe il controllo della modalità C.

**È un campanello, non un canale.** Il `NOTIFY` non porta contenuto: dice solo «ricontrolla». Il contenuto arriva sempre dal server di C, firmato. Si accetta solo dall'indirizzo del registrar (come già fa `AcceptCallsOnlyFromServer` per le chiamate) e al massimo una volta al minuto. Così un `NOTIFY` falso costa al più uno scaricamento inutile.

**Limiti.** Senza C non ha niente da far ricontrollare: con la sola A potrebbe al più rileggere la cartella locale. Yeastar e 3CX hanno una riconfigurazione dei telefoni legata al proprio provisioning per indirizzo MAC: se sappiano mandare lo stesso avviso a un softphone qualunque è **[DA VERIFICARE]**.

**Sforzo.** 1 giorno sopra C.

### F. Riga di comando verso il programma avviato

**Come funziona.** Una seconda istanza lanciata con un argomento passa il comando a quella già avviata, sullo stesso canale di `CallLinkChannel`, e ne riporta l'esito con un codice di uscita e una riga di testo:

```powershell
BlindPhone.exe --applica "\\server\deploy\urp.bpcfg"
BlindPhone.exe --imposta "Audio.VolumeSuoneria=80"
BlindPhone.exe --stato
```

Qualunque strumento di esecuzione remota dell'ente diventa così un modo di cambiare un'impostazione **adesso** su **una** postazione: gli script di correzione di Intune eseguiti come utente collegato, gli script di SCCM, PowerShell remoto. È il caso dell'assistenza: «alzate la suoneria sul PC dell'URP».

**Sicurezza.** Non dà privilegi nuovi: chi esegue come utente collegato può già modificare `settings.json`. Rispetta però il criterio di blocco, perché una sezione bloccata in `HKLM` non deve aprirsi da riga di comando. La pipe accetta solo processi dello stesso utente e della stessa sessione.

**Sforzo.** 2–3 giorni, riusando l'applicazione di A.

---

## 4. Confronto

| | A. a caldo | B. ADMX | C. server | D. console | E. avviso | F. comando |
|---|---|---|---|---|---|---|
| Postazioni fuori dominio | no | no | **sì** | **sì** | con C | se c'è uno strumento remoto |
| Tempo di arrivo | 90–120 min, oppure forzato | 90–120 min, oppure forzato | ≤ intervallo | **subito** | **subito** | **subito** |
| Valori per postazione o utente | un file per gruppo | **sì**, con il *targeting* | **sì** | **sì** | — | **sì** |
| Granularità | sezione | **campo** | sezione | campo | — | campo |
| Riscontro all'amministratore | con §5.6 | con §5.6 | con §5.6 | **sì** | — | **sì**, codice di uscita |
| Infrastruttura nuova | nessuna | nessuna | una cartella web | un servizio | nessuna | nessuna |
| Superficie d'attacco nuova | nessuna | nessuna | server e firma | **alta** | bassa | nessuna |
| Manutenzione permanente | bassa | **media**, catalogo | bassa | **alta** | bassa | bassa |

---

## 5. Temi comuni a tutte le modalità

### 5.1 Precedenza fra amministratore e operatore

Oggi esistono due cose: il pacchetto, che **predispone** una volta per revisione, e il blocco per sezione, che **vieta**. Una modalità remota deve dire quale dei due fa. Il modello completo ha tre livelli, dal più forte:

1. **Imposto dall'amministratore**: vince sempre, il campo è in sola lettura e l'operatore sente il messaggio dell'amministratore;
2. **Scelto dall'operatore**: le sue regolazioni;
3. **Predisposto dall'amministratore**: vale finché l'operatore non lo cambia.

A, C ed F possono restare sul modello attuale: revisione più blocco per sezione. Il livello «imposto» per singolo campo arriva solo con B o con D. Vedi D3.

### 5.2 Quando applicare

Le regole che `LiveSettingsApplier` già segue, più due nuove:

- **account SIP, rete e buffer audio aspettano la linea libera.** Ricostruiscono il motore telefonico e farebbero cadere la conversazione. Vale già oggi;
- **niente si applica con le impostazioni aperte.** Da quando la finestra non è più modale (commit `c2a970f`) può restare aperta per ore. Non segue `SettingsChanged`, quindi salvando sovrascriverebbe la modifica arrivata nel frattempo con i valori vecchi. Si rinvia alla chiusura, dicendo all'operatore che c'è una configurazione in attesa. Vedi D6;
- **l'annuncio non parte durante una chiamata**: aspetta la linea libera, come gli altri annunci non urgenti.

### 5.3 Dire all'operatore che cosa è cambiato

Già un principio del progetto: una configurazione che cambia da sola, in silenzio, per chi non vede lo schermo è indistinguibile da un guasto. L'annuncio di oggi resta («Configurazione aggiornata dall'amministratore», le sezioni, gli abbassamenti di sicurezza). In più, una voce *Ultima configurazione ricevuta* nel riepilogo diagnostico: da dove, quale revisione, quando, che cosa ha cambiato.

### 5.4 Le password

È il caso più richiesto (la password di un interno cambiata sul centralino) e il più delicato. Tre strade:

| | Come | Pro | Contro |
|---|---|---|---|
| **P1.** Mai da remoto | Come oggi | Nessun segreto in viaggio | Intervento sulla postazione |
| **P2.** Richiesta all'operatore | Il pacchetto dice «la password SIP va reinserita»; alla linea libera BlindPhone lo annuncia e apre il campo | Nessun segreto in viaggio, zero infrastruttura | Serve l'operatore, che deve conoscere la password nuova |
| **P3.** Cifrata per la postazione | Ogni installazione genera una coppia di chiavi (la privata sotto DPAPI) e ne pubblica la parte pubblica; l'amministratore cifra la password per quella postazione nel suo pacchetto di C | Davvero da remoto | Serve un passaggio di registrazione di ogni postazione e uno strumento per cifrare: 1–2 settimane in più |

Qualunque strada mantiene il **legame fra segreto e host** (§2.4). Una password arrivata da remoto vale per l'host dichiarato insieme a lei, non per quello che la configurazione indicherà dopo. Vedi D4.

### 5.5 Da chi arriva una configurazione

- **A, B ed F** si fidano dei **permessi di Windows**: la cartella protetta, il registro `HKLM` o `HKCU\Software\Policies`, la sessione dell'utente. Basta, ed è ciò che si fa oggi.
- **C** si fida di una **firma dell'ente**. La chiave pubblica sta in `HKLM\SOFTWARE\Policies\BlindPhone\ChiaveConfigurazione`, scritta dall'installatore o da un criterio di gruppo. Senza chiave, la modalità C resta spenta. Non si usa la chiave degli aggiornamenti: quella è dell'autore e firma il programma, mentre la configurazione la decide l'ente, e nessuno dei due deve poter firmare al posto dell'altro.
- **D** si fida di un certificato del servizio e dell'autenticazione degli amministratori nella console.

`DescribeSecurityDowngrades` vale per tutte: ogni abbassamento della sicurezza si annuncia, da qualunque parte arrivi.

### 5.6 Riscontro all'amministratore

Senza console, il modo più economico è scrivere lo stato in un posto che gli strumenti dell'ente sanno già leggere. Per esempio `HKCU\Software\BlindPhone\Stato`, con revisione applicata, origine, data ed esito. Uno script di rilevamento di Intune o un inventario SCCM lo raccolgono senza che BlindPhone parli con nessuno. Con C si potrebbe anche mandare lo stato al server, ma allora il server smette di essere una cartella di file. Vedi D5.

### 5.7 Postazioni condivise fra turni

La configurazione è per utente di Windows (`%APPDATA%`), mentre `ProgramData` e `HKLM` valgono per la macchina. Su un PC usato da tre operatori a turno, un pacchetto di postazione si applica a ciascuno al suo prossimo accesso. La revisione applicata è già memorizzata per utente, quindi questo funziona senza modifiche. Con C, lo strato `utenti/` permette di seguire l'operatore su qualunque postazione.

### 5.8 Compatibilità con le postazioni installate

Tutto ciò che è nuovo si accende solo se l'amministratore lo configura: un indirizzo per C, una chiave, un valore ADMX. Una postazione su cui nessuno scrive niente si comporta esattamente come oggi. L'unica eccezione possibile è A: un `.bpcfg` già presente in `ProgramData` con revisione più alta verrebbe applicato durante il turno invece che al riavvio. Vedi D2.

---

## 6. Che cosa non fare

- **Una porta in ascolto sulla postazione.** Ogni modalità sopra fa partire la richiesta dalla postazione. Un BlindPhone che accetta comandi dalla rete sarebbe un servizio esposto su ogni PC dell'ente, con le eccezioni del firewall da gestire e da collaudare.
- **Password in chiaro in un pacchetto**, anche «solo sulla rete interna». Il pacchetto finisce in condivisioni, backup e allegati di posta.
- **Applicare durante una chiamata** ciò che ricostruisce il motore telefonico.
- **Cambiare in silenzio.** Una modifica non annunciata, per un operatore non vedente, è un guasto.
- **Firmare le configurazioni con la chiave degli aggiornamenti**, o fidarsi di un pacchetto scaricato perché arriva in HTTPS. HTTPS dice chi è il server, non chi ha scritto il file.
- **Riapplicare a ogni controllo.** Cancellerebbe le regolazioni dell'operatore nelle sezioni lasciate libere: è il motivo per cui la revisione esiste.

---

## 7. Proposta a fasi

**Fase 1, circa una settimana: A + F + stato.**

- Il pacchetto in `ProgramData` e il criterio in `HKLM` si rileggono a caldo, con le regole di §5.2.
- Riga di comando `--applica`, `--imposta` e `--stato` verso l'istanza avviata.
- Stato in `HKCU\Software\BlindPhone\Stato` e nel riepilogo diagnostico.
- Password: P2, «va reinserita», che costa poco e copre il caso più frequente.

Nessuna infrastruttura nuova per l'ente, nessuna superficie d'attacco nuova.

**Fase 2, circa due settimane: C (+ E).** Server di configurazione dell'ente, a strati e firmato, con lo strumento per firmare. Facoltativo l'avviso dal centralino. È ciò che serve agli enti senza dominio e alle postazioni fuori sede.

**Su richiesta: B.** Se un ente con criteri di gruppo chiede la granularità per campo.

**Non ora: D e P3.** Da riconsiderare se più enti chiedono inventario e cambio delle password a distanza. Prima andrebbe scritto il collaudo di sicurezza che il servizio dovrebbe superare.

Le stime sono di sviluppo e prove automatiche. Non comprendono le prove sul centralino e sulla rete dell'ente (§9).

---

## 8. Decisioni da prendere

| # | Decisione | Opzioni | Raccomandazione |
|---|---|---|---|
| **D1** | Quali modalità e in che ordine | A, B, C, D, E, F, in qualunque combinazione | A + F, poi C; B su richiesta; D no |
| **D2** | Applicazione a caldo del pacchetto in `ProgramData` | (a) sempre; (b) solo se il criterio `HKLM` la accende; (c) solo all'avvio, come oggi | (a): chi mette un pacchetto nuovo vuole che arrivi. Il pacchetto comunque aspetta linea libera e impostazioni chiuse |
| **D3** | Livello «imposto» per singolo campo | (a) no, restano revisione e blocco per sezione; (b) sì, con B | (a) per ora |
| **D4** | Password | P1, P2, P3 (§5.4) | P2 nella fase 1, P3 solo se richiesto |
| **D5** | Riscontro all'amministratore | (a) nessuno; (b) stato in `HKCU` e nella diagnostica; (c) invio al server di C | (b) |
| **D6** | Modifica remota con le impostazioni aperte | (a) rinvio alla chiusura, annunciato; (b) la finestra si ricarica; (c) la remota vince e il salvataggio avvisa | (a) |
| **D7** | Strati di C | (a) solo comune; (b) comune + postazione; (c) comune + postazione + utente | (c): lo strato utente segue l'operatore fra le postazioni |
| **D8** | Intervallo di controllo di C | 15, 30, 60 minuti, regolabile da criterio | 30 minuti, regolabile |
| **D9** | Avviso dal centralino (E) | sì / no | sì, se V1 conferma che il centralino dei clienti lo sa mandare |
| **D10** | Chi firma le configurazioni di C | (a) solo l'ente, con la sua chiave; (b) anche l'autore, per gli enti che si affidano a lui | (a); per (b) l'autore riceve una chiave dall'ente come qualunque altro amministratore |

---

## 9. Verifiche prima dello sviluppo

| # | Verifica | Dove | Serve per |
|---|---|---|---|
| **V1** | **[DA VERIFICARE]** Il centralino dei clienti sa mandare un `NOTIFY` con `Event: check-sync` a un interno registrato da un softphone? Asterisk e FreePBX sì da riga di comando; Yeastar P-Series e 3CX da provare | Centralino di prova, **non** quello di produzione | E, D9 |
| **V2** | **[DA VERIFICARE]** Intune accetta un modello ADMX personalizzato che scrive in `Software\Policies\BlindPhone`, per macchina e per utente? | Tenant di prova dell'ente | B |
| **V3** | **[DA VERIFICARE]** Ogni quanto si sincronizza Intune sulle postazioni dell'ente, e quanto ci mette `gpupdate` a copiare un file con le *Preferenze → File* | Rete dell'ente | Tempi di A, §4 |
| **V4** | **[DA VERIFICARE]** Il `FileSystemWatcher` vede la sostituzione del file fatta dalle preferenze dei criteri di gruppo («Sostituisci» cancella e ricrea)? E `RegisterGPNotification` arriva a un processo eseguito come utente standard? | Postazione nel dominio di prova | A |
| **V5** | **[DA VERIFICARE]** Le postazioni raggiungono in HTTPS un server interno dell'ente con il proxy di sistema, e con l'autenticazione integrata di Windows? | Rete dell'ente | C |
| **V6** | Quante postazioni dei clienti sono condivise fra più utenti di Windows, e quante fuori dominio | Intervista agli enti | D7, priorità di C |
