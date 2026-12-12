# BlindPhone — Stato dell'implementazione

Che cosa è completo e collaudato, e che cosa resta da completare.

**Completo e collaudato**

- Dominio, macchina a stati della chiamata, pipeline di annuncio con priorità,
  accorpamento, anti-ripetizione e soppressione contestuale
- Trasferimento a combinazione unica con recupero automatico in tutti gli esiti
- Conferenza a tre con missaggio locale, indipendente dal centralino
- Account SIP multipli con predefinito e cambio rapido senza riavviare
- Preconfigurazione esportabile e blocco delle impostazioni a due livelli
- Segnalazione all'assistenza in un gesto, con cattura automatica degli errori gravi
- Segnalazione SIP su TLS con richiesta di fiducia sui certificati non verificabili
- Lavoro agile dietro NAT: segnale di mantenimento verso il centralino (doppio a
  capo ogni 25 secondi, su UDP, TCP e TLS), server STUN facoltativo per account
  interrogato dal socket audio, indirizzo pubblico nell'SDP solo quando la postazione
  è davvero dietro NAT, indirizzo del collegamento verso il centralino nella prima
  offerta per la VPN parziale, NAT letto da `received` e `rport` (RFC 3581), avviso
  vocale dopo sei secondi di audio a senso unico
- ICE (RFC 8445) facoltativo per account, pensato per il centralino in VPN: la
  postazione annuncia gli indirizzi di tutte le schede di rete, tunnel compresi,
  verifica con il centralino quale coppia si raggiunge e ci sposta la voce; agente
  completo, controllante sulle chiamate uscenti e con i centralini ICE lite, RTCP sul
  socket dell'RTP (RFC 5761)
- Connettore Yeastar: token con rinnovo proattivo, WebSocket con heartbeat e
  riconnessione, interrogazione adattiva, correlazione SIP/API con degrado sicuro
- Segnalazione SIP: registrazione, chiamate, attesa, REFER cieco e con Replaces,
  DTMF, interpretazione dei NOTIFY di esito
- Segreteria telefonica con avviso dei messaggi in attesa (MWI, RFC 3842):
  sottoscrizione `message-summary` per l'account in uso, con rinnovo anticipato
  quando il centralino concede meno tempo, e lettura dei NOTIFY non sollecitati.
  L'avviso vocale («2 nuovi messaggi in segreteria») parte solo quando i messaggi
  nuovi aumentano, non a ogni rinnovo; lo stato compare nella finestra principale,
  nell'icona dell'area di notifica e nel riepilogo dello stato. Numero della
  segreteria per account in *Impostazioni → Account SIP*, con la proposta del
  centralino da confermare, e chiamata con `Ctrl+Alt+V`. Collaudata con un
  centralino simulato sul trasporto SIP vero; manca la prova su un centralino reale
- Scelta e ordinamento dei codec audio, con riordino da tastiera e avviso di
  conformità (vedi [Codec audio](GUIDA-FUNZIONI.md#codec-audio))
- Audio a quattro vie con gestione del collegamento a caldo, earcon a sintesi con
  posizionamento stereo
- Bridge NVDA e JAWS, voce interna SAPI su dispositivo dedicato, disattivabile da
  *Impostazioni → Accessibilità* quando duplicherebbe lo screen reader
- Scorciatoie locali e globali, riassegnabili dalle impostazioni, con rilevamento dei
  conflitti (Windows, altri comandi anche fra ambiti, screen reader) e prova immediata
  delle globali presso Windows
- Controllo delle chiamate dai pulsanti della cuffia USB (pagina Telefonia HID:
  gancio, microfono, attesa, richiamata), con le spie di squillo, linea e muto
  tenute allineate, collegamento a caldo e ripiego facoltativo sul tasto Play e
  pausa. Accesso diretto con `hid.dll` e CfgMgr32, senza SDK di produttori: vedi
  [Come si parla alla cuffia](GUIDA-FUNZIONI.md#come-si-parla-alla-cuffia)
- Rubrica SQLite con ricerca testuale e T9, importazione CSV e da backup SQL,
  sorgente Yeastar, collegamento a SQL Server
- Sorgenti rubrica LDAP / Active Directory e Outlook classico, con riallineamento
  periodico nella copia locale cifrata (vedi [Directory e Outlook](GUIDA-FUNZIONI.md#directory-e-outlook))
- Elenco delle ultime chiamate su archivio separato, diviso in perse, ricevute ed
  effettuate, con conservazione configurabile e cancellazione manuale
- Link di chiamata `tel:` (RFC 3966), `sip:` e `sips:` (RFC 3261) e `callto:` da
  gestionali, pagine web e posta: il numero arriva nel campo di composizione della
  copia già aperta, la voce lo legge e la chiamata parte **solo con Invio**. Codici
  di servizio, intestazioni SIP e caratteri di controllo vengono rifiutati. BlindPhone
  si candida nelle App predefinite di Windows; come sceglierlo, anche per criterio
  di gruppo, è in [docs/INSTALLAZIONE.md](INSTALLAZIONE.md)
- Archivi locali cifrati a riposo con SQLCipher, chiave sotto DPAPI, conversione
  automatica di quelli nati in chiaro
- Shell WPF accessibile con regioni dinamiche UI Automation

- **Percorso audio della conversazione**: `SipAudioEndPoint` implementa
  `IAudioSource` e `IAudioSink` su WASAPI, con ricampionamento alla frequenza del
  codec negoziato e framing a 20 ms. Scritto su misura invece di usare
  `SIPSorceryMedia.Windows`, che nella versione compatibile con SIPSorcery 10
  richiede .NET 10 e nella precedente porta una vulnerabilità nota
  ([GHSA-28gm-jrmw-xx93](https://github.com/advisories/GHSA-28gm-jrmw-xx93)) —
  inaccettabile per un prodotto destinato alla PA. Serviva comunque un endpoint
  proprio, perché quello standard non offre l'instradamento su dispositivi distinti.
- **Strumento diagnostico** a riga di comando (vedi
  [CONFIGURAZIONE.md](CONFIGURAZIONE.md#lo-strumento-diagnostico-a-riga-di-comando))

**Da completare**

- Collaudo dal vivo dei pulsanti della cuffia su più modelli. Su una Sennheiser USB
  headset (1395:0024) sono verificati il riconoscimento, l'apertura in ascolto e la
  chiusura; la pressione dei pulsanti e il comando delle spie sono verificati solo
  dai test, perché quella cuffia non ha spie e la prova è stata fatta senza
  nessuno a premere
- Storico annunci come finestra WPF: il comando è assegnato (`Ctrl+Shift+A`) ma
  risponde «funzione non ancora disponibile»
- Collaudo sul campo delle sorgenti LDAP e Outlook: abbinamento, numeri ed errori
  sono provati senza server, il collegamento vero (LDAPS, StartTLS, lettura a
  pagine oltre le mille voci, COM di Outlook) va verificato presso un ente
- Rubrica dalla casella di Microsoft 365 tramite Microsoft Graph, l'unica strada
  per i contatti del nuovo Outlook
- Parcheggio, risposta per assente
- Prova sul campo dei link di chiamata con i browser, i client di posta e i
  gestionali dell'ente: interpretazione, consegna alla copia aperta e registrazione
  nell'installatore sono verificate dai test e dal pacchetto costruito, non ancora
  da un'installazione su una postazione reale
- Collaudo delle statistiche d'uso con un PostHog vero: il formato dei lotti, i
  rifiuti e i tentativi sono provati contro un server HTTPS finto sulla postazione,
  non ancora contro PostHog Cloud UE né contro un'istanza propria
- Decisione su RTT (EN 301 549 §6.2): implementarlo o dichiarare lo scostamento
  nell'Accessibility Conformance Report
- Prova di ICE su un centralino reale in VPN: le verifiche, la nomina e lo spostamento
  della voce sono provati fra due sessioni vere sulla postazione, con un candidato che
  non risponde scritto anche nelle righe `c=` e `m=`, non ancora contro un centralino.
  Mancano, per scelta, il riavvio di ICE chiesto dal centralino, il secondo componente
  per l'RTCP separato e TURN: vedi [docs/INSTALLAZIONE.md](INSTALLAZIONE.md), §7-bis
