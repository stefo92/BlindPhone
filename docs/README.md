# Documentazione di BlindPhone

Qui sono elencati tutti i documenti del progetto: per ognuno, che cosa contiene e per chi è scritto. Il [README](../README.md) presenta il programma, come si installa, i tasti essenziali e come si compila.

I documenti si citano a vicenda per paragrafo, e il codice cita per nome e paragrafo [ANALISI-BLINDPHONE.md](ANALISI-BLINDPHONE.md), [YEASTAR-INTEGRAZIONE.md](YEASTAR-INTEGRAZIONE.md) e [CONFORMITA-PA-ITALIANA.md](CONFORMITA-PA-ITALIANA.md). Chi rinumera un paragrafo di questi tre aggiorna anche i commenti che lo citano.

## Usare BlindPhone

| Documento | Che cosa contiene | Per chi |
|---|---|---|
| [Guida alle funzioni](GUIDA-FUNZIONI.md) | Che cosa fa ogni funzione, dove si regola e perché si comporta così: finestra principale, barre dei comandi, modalità semplificata, rubrica, ultime chiamate, conferenza, toni, stato degli interni, account multipli, guida in linea, area di notifica, tasti rapidi, cuffia, audio, segnalazione all'assistenza | Operatori, tecnici dell'ente |
| [Scheda tasti rapidi predefiniti](SCHEDA-TASTI-RAPIDI.md) | Tutte le combinazioni predefinite, in un formato da leggere con lo screen reader e da stampare in braille | Operatori |

## Installare e gestire le postazioni

| Documento | Che cosa contiene | Per chi |
|---|---|---|
| [Configurazione delle postazioni](CONFIGURAZIONE.md) | File della postazione, archivi cifrati e credenziali, aggiornamenti dal server dell'ente, statistiche d'uso, lavoro agile dietro NAT, segnalazione cifrata e certificati, preconfigurazione, blocco delle impostazioni, pannello e strumento di diagnostica | Tecnici dell'ente |
| [Novità delle versioni](../CHANGELOG.md) | Le novità di ogni versione, dalla 1.0.28 alla 1.0.1, con la data: le stesse righe che BlindPhone mostra prima di installare un aggiornamento | Operatori, tecnici dell'ente |
| [Pacchetto di installazione](INSTALLAZIONE.md) | Costruzione e firma del pacchetto `.msi`, che cosa fa, aggiornamenti, distribuzione su più postazioni, link di chiamata, lavoro dietro NAT, preconfigurazione e blocco delle impostazioni, server delle statistiche d'uso | Tecnici dell'ente, chi prepara i rilasci |

## Sviluppare BlindPhone

| Documento | Che cosa contiene | Per chi |
|---|---|---|
| [Stato dell'implementazione](STATO-IMPLEMENTAZIONE.md) | Che cosa è completo e collaudato, e che cosa resta da completare | Sviluppatori, committente |
| [Analisi tecnico-funzionale completa](ANALISI-BLINDPHONE.md) | Il documento di progetto del 3 agosto 2026: utenti e scenari, requisiti di accessibilità, architettura, scelta dello stack, modello di interazione da tastiera, rischi, decisioni aperte | Sviluppatori, committente |
| [Architettura di BlindPhone](ARCHITETTURA.md) | Dove sono finite nel codice le scelte di progetto: progetti e dipendenze, flusso di un evento, punti di estensione, concorrenza, debito tecnico noto | Sviluppatori |
| [Regole vincolanti per chi tocca il codice](CONTRIBUIRE-ACCESSIBILITA.md) | Le regole di accessibilità che, se violate, rendono il programma inutilizzabile per chi non vede | Sviluppatori |
| [Client controller di NVDA](../lib/nvda/LEGGIMI.md) | Perché `nvdaControllerClient.dll` è nel repository, da dove viene, come si verifica e si aggiorna, che cosa cambia se manca, licenza | Sviluppatori, chi prepara i rilasci |
| [Migrazione a NAudio 3.0](MIGRAZIONE-NAUDIO-3.md) | Il piano eseguito nella 1.0.11 e com'è andata. La §11, sul lavoro che resta (`WasapiOut` e `WasapiCapture` deprecati, avviso `CS0618` silenziato in `BlindPhone.Audio.csproj`), è ancora attuale | Sviluppatori |
| [Portabilità su macOS](PORTABILITA-MACOS.md) | Piano di lavoro per macOS su Apple Silicon. Non è stato eseguito | Sviluppatori, committente |

## Centralini e integrazioni

| Documento | Che cosa contiene | Per chi |
|---|---|---|
| [Quali centralini integrare](PIATTAFORME-PA.md) | Le piattaforme telefoniche installate nella PA italiana, come vengono acquistate e quali connettori le coprono | Committente, prevendita |
| [Connettore Yeastar P-Series](YEASTAR-INTEGRAZIONE.md) | Progetto del connettore verso il centralino di riferimento: API, eventi, controllo della chiamata, checklist prima della vendita | Sviluppatori, prevendita |
| [Asterisk e FreePBX](ANALISI-ASTERISK-FREEPBX.md) | Analisi del connettore verso i centralini basati su Asterisk, con le decisioni del 30 novembre 2026 | Sviluppatori, committente |
| [Centrali Cisco](CISCO-INTEGRAZIONE.md) | Valutazione preliminare del collegamento a Unified Communications Manager, Unified Contact Center e Webex Calling | Sviluppatori, prevendita |
| [Connettore 3CX V20](3CX-INTEGRAZIONE.md) | Progetto del connettore sulla Call Control API e sulla Configuration API (XAPI) | Sviluppatori, prevendita |
| [Ingresso in riunione Zoom](ZOOM-INTEGRAZIONE.md) | Entrare in una riunione Zoom dal posto operatore tramite Cloud Room Connector, come funzione secondaria | Sviluppatori, committente |

## Conformità e Pubblica Amministrazione

| Documento | Che cosa contiene | Per chi |
|---|---|---|
| [Conformità normativa e mercato della PA](CONFORMITA-PA-ITALIANA.md) | Quadro normativo, requisiti tecnici cogenti, percorso di acquisto, documenti per la gara. La §7.2 è la base delle scelte sulle statistiche d'uso | Committente, enti |
| [Dichiarazione di accessibilità](CONFORMITA-EN-301-549.md) | Dichiarazione sul modello europeo (Decisione di esecuzione (UE) 2018/1523) per la 1.0.29, valutata sulla EN 301 549 V4.1.1: parzialmente conforme, con gli scostamenti spiegati. L'allegato C elenca le verifiche da fare prima di usarla in un'offerta | Committente, enti |

## Analisi delle funzioni

Ognuna è stata scritta prima dello sviluppo, con le decisioni prese con il committente una per una; molte registrano anche che cosa è stato sviluppato. I punti marcati **[DA VERIFICARE]** aspettano una prova su un centralino o su una postazione reale.

| Documento | Che cosa contiene | Per chi |
|---|---|---|
| [Impostazioni dell'account SIP](ANALISI-ACCOUNT-SIP.md) | Le impostazioni dell'account a confronto con quelle di un softphone di riferimento | Sviluppatori, committente |
| [Attesa su interno occupato](ANALISI-ATTESA-SU-OCCUPATO.md) | Il cliente trasferito a un collega occupato aspetta con musica e messaggio e gli passa appena si libera | Sviluppatori, committente |
| [I codec audio](ANALISI-CODEC-AUDIO.md) | Quali codec del softphone di riferimento SIPSorcery sa già codificare, e quali conviene portare in BlindPhone | Sviluppatori, committente |
| [I pulsanti della cuffia](ANALISI-CUFFIE.md) | Come il softphone di riferimento legge i pulsanti delle cuffie e comanda le spie. Decisioni ancora da prendere | Sviluppatori, committente |
| [Esportare la rubrica](ANALISI-ESPORTAZIONE-RUBRICA.md) | Esportazione in CSV e nel formato cifrato di BlindPhone, e le protezioni possibili per il file | Sviluppatori, committente |
| [Passare da una finestra all'altra con ALT+TAB](ANALISI-FINESTRE-E-FOCUS.md) | Le finestre che BlindPhone apre oltre alla principale, e come tornare alla principale con lo screen reader | Sviluppatori, committente |
| [Guadagno del microfono](ANALISI-GUADAGNO-MICROFONO.md) | Il cursore della scheda Audio che alza o abbassa la voce trasmessa | Sviluppatori, committente |
| [Impostazioni da remoto](ANALISI-IMPOSTAZIONI-DA-REMOTO.md) | Come cambiare le impostazioni delle postazioni già installate senza sedersi davanti a ciascuna. Decisioni ancora da prendere | Sviluppatori, committente, tecnici dell'ente |
| [Parcheggio delle chiamate](ANALISI-PARCHEGGIO-CHIAMATE.md) | Parcheggio su uno stallo del centralino, ripresa dalla stessa postazione o da un collega, ritorno della chiamata non ripresa | Sviluppatori, committente |
| [Rubrica personale e suoneria degli interni](ANALISI-RUBRICA-PERSONALE.md) | Contatti propri dell'operatore, consultati insieme alla rubrica dell'ente, e una suoneria per gli interni diversa da quella degli esterni. Decisioni prese e sviluppate il 14 dicembre 2026 | Sviluppatori, committente |
| [Elenco dei colleghi da un server](ANALISI-ELENCO-COLLEGHI-CLOUD.md) | BlindPhone chiede a un server, dell'autore o dell'ente, quali colleghi sorvegliare: come si riconosce l'ente, che cosa si accetta nell'elenco, privacy e qualificazione cloud per la PA. In alternativa senza cloud, l'elenco viaggia nella rubrica cifrata: questa modalità è sviluppata. Decisioni prese il 17 dicembre 2026 | Sviluppatori, committente, tecnici dell'ente |
| [WiX per l'installatore](ANALISI-WIX.md) | Che cosa dell'installatore dipende da WiX, che cosa comporta restare sulla 5 o salire alla 7, e la quota di manutenzione dalla 6 in poi. Decisione ancora da prendere | Sviluppatori, committente |

## Analisi dei guasti

| Documento | Che cosa contiene | Per chi |
|---|---|---|
| [Chiamate uscenti sulla linea TIM](ANALISI-CHIAMATE-USCENTI-TIM.md) | Perché sulla linea TIM la chiamata uscente restava senza tono di libero e l'interlocutore sentiva un suono metallico. Corretto nella 1.0.26.1 | Sviluppatori |
| [Chiamate messe in pausa dalla cuffia Jabra](ANALISI-PAUSA-DALLA-CUFFIA.md) | Perché dal 5 dicembre 2026 ogni chiamata a cui si rispondeva andava in attesa da sola. Corretto nella 1.0.26.2 | Sviluppatori |

## Argomenti trattati in più documenti

Nessun documento è la copia di un altro: in tutto il repository c'è un solo paragrafo uguale in due documenti (verifica del 12 dicembre 2026). Alcuni argomenti però compaiono in più punti, con scopi diversi.

| Argomento | Documento di riferimento | Dove altro se ne parla, e perché |
|---|---|---|
| Tasti rapidi | [Scheda tasti rapidi](SCHEDA-TASTI-RAPIDI.md) | Il [README](../README.md) riporta i più usati; la [guida alle funzioni](GUIDA-FUNZIONI.md#tasti-rapidi) spiega come si riassegnano; [ANALISI-BLINDPHONE.md](ANALISI-BLINDPHONE.md) §10 e §14 è il modello di progetto, citato dal codice |
| Aggiornamenti, statistiche d'uso, lavoro dietro NAT, preconfigurazione e blocco delle impostazioni | [Pacchetto di installazione](INSTALLAZIONE.md), per le procedure | [CONFIGURAZIONE.md](CONFIGURAZIONE.md) descrive come si comportano e perché, con un testo proprio: è quello che stava nel README fino al 12 dicembre 2026 |
| Architettura | [Architettura di BlindPhone](ARCHITETTURA.md) | [ANALISI-BLINDPHONE.md](ANALISI-BLINDPHONE.md) §5 contiene la motivazione delle scelte |
| Conformità e accessibilità | [Conformità normativa e mercato della PA](CONFORMITA-PA-ITALIANA.md) | La [dichiarazione di accessibilità](CONFORMITA-EN-301-549.md) è il documento da allegare a un'offerta, dopo le verifiche del suo allegato C |
| Centralini | [Quali centralini integrare](PIATTAFORME-PA.md) | Ogni connettore ha il suo documento, con una struttura simile |
| Novità delle versioni | [CHANGELOG.md](../CHANGELOG.md), per leggerle tutte | Le note allegate alle [GitHub Releases](https://github.com/stefo92/BlindPhone/releases) hanno le stesse righe: sono i file che il portale pubblica e che BlindPhone mostra nella finestra Aggiornamenti, e ognuna ripete quelle delle versioni precedenti |
