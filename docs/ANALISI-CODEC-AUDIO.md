# BlindPhone — I codec audio: il softphone di riferimento, SIPSorcery e BlindPhone

**Documento tecnico complementare a [ANALISI-ACCOUNT-SIP.md](ANALISI-ACCOUNT-SIP.md) e ad [ANALISI-CUFFIE.md](ANALISI-CUFFIE.md), che usano lo stesso riferimento**

| | |
|---|---|
| **Versione** | 1.0, 2 dicembre 2026 |
| **Ambito** | I codec audio del softphone SIP open source preso a riferimento (in questo documento «il riferimento»), quali di questi la libreria SIPSorcery sa già codificare, e quali conviene portare in BlindPhone |
| **Fonti** | Il riferimento: sorgente 3.23.7 (`mainDlg.cpp`, `define.h`, `settings.cpp`, `SettingsDlg.cpp`), pagina principale, guida e registro delle modifiche del sito. SIPSorcery 10.0.17 e Concentus 2.2.2: prove in laboratorio sulla libreria installata (§3). BlindPhone: `Principale`, commit `1aeddfd`, versione 1.0.26 |
| **Base di codice** | Per questa analisi non è stata scritta né modificata alcuna riga di codice |
| **Stato delle decisioni** | Prese con il committente il 2 dicembre 2026: elenco in §7. Su D1 e D2 la scelta è diversa dalla proposta iniziale |
| **Stato dei dati** | I punti marcati **[DA VERIFICARE]** vanno provati su un centralino reale (§8) |

---

## Indice

1. [Sintesi](#1-sintesi)
2. [I codec del riferimento](#2-i-codec-del-riferimento)
3. [Che cosa sa fare SIPSorcery 10.0.17](#3-che-cosa-sa-fare-sipsorcery-10017)
4. [I codec di BlindPhone oggi](#4-i-codec-di-blindphone-oggi)
5. [Confronto, codec per codec](#5-confronto-codec-per-codec)
6. [Proposte](#6-proposte)
7. [Decisioni da prendere](#7-decisioni-da-prendere)
8. [Verifiche prima dello sviluppo](#8-verifiche-prima-dello-sviluppo)

---

## 1. Sintesi

Il riferimento elenca **14 codec**, in 28 varianti di frequenza e canali. Di questi, SIPSorcery 10.0.17 ne sa **codificare 6**. BlindPhone ne usa già 4: G.711 A-law e mu-law, G.722, G.729. Gli altri due si possono portare **senza aggiungere librerie**:

- **Opus.** La libreria lo implementa con **Concentus 2.2.2**, una versione di Opus interamente in C# che è già negli installer come dipendenza di SIPSorcery, con licenza in stile BSD compatibile con la GPL-3.0. È l'unico codec nuovo che vale la pena portare.
- **L16**, PCM lineare a 8 e 16 kHz. Si può, ma non serve: occupa da 128 a 256 kbit/s e nessun centralino lo usa con i telefoni.

Gli altri 8 codec del riferimento (G.722.1, G.723.1, GSM, GSM-EFR, AMR, AMR-WB, iLBC, Speex, SILK) **non sono nella libreria**. Per averli servirebbero librerie native per due architetture, e in diversi casi licenze di brevetto. In più Opus li supera tutti.

La verifica ha però trovato una cosa più importante di un codec nuovo (§6 C): **sulle chiamate in arrivo BlindPhone non usa il proprio ordine dei codec ma quello del centralino**. Se il centralino offre G.711 per primo, la conversazione va in G.711 anche quando G.722, la banda larga, è disponibile da tutte e due le parti. Per un posto operatore le chiamate in arrivo sono la maggioranza, e la banda larga è quella che EN 301 549 §6.1 chiede e che migliora la comprensione per chi lavora solo con l'udito. Il riferimento ha un'opzione apposta.

| Proposta | Valore | Sforzo | Raccomandazione |
|---|---|---|---|
| **A.** Opus dalla libreria, come codec in più dell'account | medio | 1,5–2 giorni | sì, spento di partenza, dopo V1. **Deciso: subito** |
| **B.** Opus con la ricostruzione dei pacchetti persi | alto da casa e in VPN | 3–4 giorni dopo A | dopo A e dopo una prova su rete che perde pacchetti. **Deciso: insieme ad A** |
| **C.** Banda larga anche sulle chiamate in arrivo | **alto** | 2–3 giorni | sì, spenta di partenza, dopo V2. **Deciso come proposto** |
| **D.** L16 | nullo | — | no |
| **E.** Gli altri codec del riferimento | basso | da settimane a mai | no |

---

## 2. I codec del riferimento

**Dove stanno.** Il riferimento non ha un elenco proprio: chiede i codec alla sua libreria SIP (pjsip) all'avvio. Nel sorgente c'è solo una tabella dei nomi da mostrare, 28 varianti, e il codice toglie quelle che la versione distribuita non contiene e aggiunge quelle che non conosce. La pagina principale del sito dichiara:

> Opus, G.711 A-law e μ-law, G.722, G.722.1, G.723, G.729, GSM, AMR, AMR-WB, iLBC, Speex, SILK e PCM lineare.

| Codec | Varianti nel riferimento | Note dal sorgente e dal registro delle modifiche |
|---|---|---|
| Opus | 48 kHz, mostrato come «24 kHz» | Il motore audio lavora a 24 kHz quando Opus è attivo; un'opzione stereo porta il codec a 96 kbit/s (3.20.5). Velocità portata a 64 kbit/s nella 3.19.29 |
| G.711 A-law, μ-law | 8 kHz | **Gli unici attivi di partenza** (`_GLOBAL_CODECS_ENABLED`) |
| G.722 | 16 kHz | |
| G.722.1 | 16 e 32 kHz | Aggiunto nella 3.19.28 |
| G.723.1 | 8 kHz | «Senza licenza, uso limitato» (3.16.4) |
| G.729 | 8 kHz | Allegati A e B dalla 3.17.3 |
| GSM, GSM-EFR | 8 kHz | |
| AMR, AMR-WB | 8 e 16 kHz | Parametri resi compatibili con il compositore SIP di Android (3.18.5) |
| iLBC | 8 kHz | |
| Speex | 8, 16, 32 kHz | |
| SILK | 8, 12, 16, 24 kHz | |
| L16 (PCM lineare) | da 8 a 48 kHz, anche stereo | |

**Altre impostazioni che riguardano i codec:**
- **Ordine e attivazione:** l'ordine conta per le chiamate in uscita.
- **«Force codec for incoming»:** sulle chiamate in arrivo sceglie chi riceve invece di chi chiama. Nel codice dice alla libreria di non preferire l'ordine della controparte (`set_prefer_remote_codec_order(false)`).
- **Avvertenza della guida:** con troppi codec attivi la descrizione di sessione supera la dimensione di un pacchetto, e le chiamate possono fallire. È lo stesso problema che il trasporto «UDP e TCP» di BlindPhone 1.0.26 risolve.

---

## 3. Che cosa sa fare SIPSorcery 10.0.17

Provato con un programma che usa la libreria installata, la stessa degli installer.

**Elenco dei codec che la libreria conosce per nome** (`AudioCodecsEnum`): PCMU, GSM, G723, DVI4, LPC, PCMA, G722, L16, QCELP, CN, MPA, G728, G729, OPUS, PCM_S16LE. **Conoscere il nome non vuol dire saperlo codificare**: GSM, G.723, G.728, DVI4, LPC, QCELP e MPA servono solo a riconoscerli in una descrizione di sessione.

**Che cosa sa codificare** (`AudioEncoder`, con i due parametri `includeLinearFormats` e `includeOpus`):

| Formato | Tipo RTP | Frequenza | Canali | Di partenza | Classe |
|---|---|---|---|---|---|
| PCMU | 0 | 8 kHz | 1 | sì | `MuLawEncoder/Decoder` |
| PCMA | 8 | 8 kHz | 1 | sì | `ALawEncoder/Decoder` |
| G722 | 9 | 16 kHz, orologio RTP 8 kHz | 1 | sì | `G722Codec` |
| G729 | 18 | 8 kHz | 1 | sì | `G729Encoder/Decoder` |
| L16 | 117, 118 | 16 e 8 kHz | 1 | solo con `includeLinearFormats` | interna |
| OPUS | 111 | 48 kHz | 2 dichiarati, `useinbandfec=1` | solo con `includeOpus` | Concentus |

**Prova di codifica e decodifica**, un tono a 1 kHz per un secondo di conversazione, misurata dopo il riscaldamento su questa postazione (x64):

| Codec | Banda | CPU per secondo di conversazione, codifica più decodifica |
|---|---|---|
| PCMA | 64 kbit/s | 0,4 ms |
| PCMU | 64 kbit/s | 1,3 ms |
| G.722 | 64 kbit/s | 13 ms |
| G.729 | 8 kbit/s | 22 ms |
| L16 16 kHz | 256 kbit/s | 3,6 ms |
| **Opus** | **49 kbit/s** | **47 ms**, circa il 5% di un core |

Su Opus la prova ha mostrato tre cose:
- accetta campioni **mono** a 48 kHz e li restituisce mono, anche se nella descrizione di sessione si dichiara a 2 canali, come vuole la RFC 7587;
- la velocità resta **intorno ai 49 kbit/s** e il codificatore della libreria non la fa regolare;
- dichiara la correzione degli errori in banda (`useinbandfec=1`), ma la decodifica della libreria (`DecodeAudio`) riceve un pacchetto alla volta e **non ha un modo di chiedere la ricostruzione di quello perso**. Concentus lo prevede, decodificando un pacchetto vuoto o con `decode_fec`; la libreria non lo usa.

**La prova sulle chiamate in arrivo.** Una sessione con l'ordine dell'account G.722, PCMA, G.729, come la prepara BlindPhone, riceve un'offerta del centralino PCMA, G.722, G.729:

| | Ordine dell'account | Esito |
|---|---|---|
| Offerta della postazione, chiamata in uscita | G.722, PCMA, G.729 | segue l'account |
| Risposta della postazione, chiamata in arrivo | — | `8 9 18`: **segue il centralino** |
| Codec con cui la postazione trasmette | — | **PCMA**, cioè G.711 a banda stretta |

Lo stesso con Opus primo nell'account: la risposta toglie Opus, che il centralino non ha offerto, e trasmette in PCMA.

---

## 4. I codec di BlindPhone oggi

- **Quattro codec**, `AudioCodec`: G.722, PCMA, G.729, PCMU. L'ordine predefinito è G.729, G.722, PCMA. G.729 sta primo perché è quello che i centralini di riferimento negoziano; G.722 resta per la conformità a EN 301 549 §6.1.
- **L'ordine è dell'account** (`SipSettings.CodecPreference`) e si cambia nelle Avanzate, con le caselle e i tasti Alt freccia. `ApplyCodecOrder` riordina le capacità della sessione, e la descrizione di sessione in uscita le segue.
- **Il codificatore è quello della libreria**, `new AudioEncoder()`: senza Opus e senza L16.
- **Il percorso audio non ha frequenze fisse.** `SipAudioEndPoint` ricampiona alla frequenza del codec negoziato e usa quella del flusso per i tempi dei pacchetti. Il ponte della conferenza ricampiona per ogni chiamata, e la registrazione scrive alla frequenza della linea. Un codec a 48 kHz entra senza modifiche al percorso.
- **Un pacchetto perso diventa silenzio**, per tutti i codec: il buffer di ricezione completa con silenzio e lo conta.

---

## 5. Confronto, codec per codec

| Codec | Riferimento | SIPSorcery 10.0.17 | BlindPhone 1.0.26 | Esito |
|---|---|---|---|---|
| G.711 A-law | sì, attivo di partenza | sì | sì, nell'ordine predefinito | presente |
| G.711 μ-law | sì, attivo di partenza | sì | sì, spento | presente |
| G.722 | sì | sì | sì | presente |
| G.729 | sì, allegati A e B | sì | sì, primo | presente |
| **Opus** | sì | **sì, con Concentus** | no | **da portare**: §6 A e B |
| L16 | sì, 8–48 kHz, anche stereo | sì, 8 e 16 kHz | no | si potrebbe, non serve: §6 D |
| G.722.1 | sì | no | no | non disponibile |
| G.723.1 | sì | solo il nome | no | non disponibile |
| GSM, GSM-EFR | sì | solo il nome GSM | no | non disponibile |
| AMR, AMR-WB | sì | no | no | non disponibile, brevetti |
| iLBC | sì | no | no | non disponibile |
| Speex | sì | no | no | non disponibile, superato da Opus |
| SILK | sì | no | no | non disponibile, superato da Opus |

---

## 6. Proposte

**Il vincolo di sempre:** niente cambia su una postazione installata a un aggiornamento. Ogni proposta nasce spenta, e l'ordine predefinito dei codec resta quello di oggi.

### A. Opus dalla libreria

**A cosa serve.**
- **Banda larga e oltre:** Opus porta la voce fino a 20 kHz, ben oltre i 7 kHz che EN 301 549 §6.1 chiede. Per chi lavora solo con l'udito, la differenza fra le consonanti si sente.
- **Banda:** meno di G.722, circa 49 kbit/s contro 64, con una qualità almeno pari.
- **Colleghi:** con i telefoni e le app che lo usano, come le app per cellulare dei centralini o altri softphone, le chiamate interne vanno in Opus senza conversioni.

**Il limite che decide il valore.** Opus serve solo se il centralino lo accetta (§8, V1). E serve davvero solo se non lo deve convertire: una chiamata dall'esterno arriva in G.711 o G.729 dalla linea, e se il centralino la converte in Opus verso la postazione la qualità non migliora, mentre il centralino spende calcolo e aggiunge ritardo. **Per le chiamate esterne Opus non aggiunge niente; per quelle interne sì.**

**Come.**
- `AudioCodec.Opus` nel dominio, con la sua voce nel catalogo (`OPUS`, 48 kHz). Non entra nell'ordine predefinito.
- Il codificatore della sessione diventa `new AudioEncoder(includeOpus: true)`, anche per la sorgente di silenzio di ripiego. `ToSipSorceryCodec` riconosce Opus, e il filtro dei formati lo lascia passare solo se l'account lo ha attivo.
- Nel pannello Opus compare nell'elenco dei codec, spento. La descrizione dice che serve il centralino, e che va messo primo solo se il centralino lo usa senza convertirlo.
- Le prove: catalogo, ordine, descrizione di sessione con e senza Opus, e una chiamata su loopback in Opus con il motore vero, come quelle del finto centralino.

**Rischi.**
- **CPU:** il 5% di un core per chiamata su x64, quindi circa il 15% con una conferenza a tre. **Su arm64 non è misurato** (§8, V3).
- **Descrizione di sessione:** due righe in più, da tenere presenti con ICE e UDP.
- Le prove automatiche che contano i codec del catalogo (`AudioCodecTests`, l'elenco europeo di tre voci) vanno aggiornate.

**Sforzo:** 1,5–2 giorni. **Priorità:** media, dopo V1.

### B. Opus con la ricostruzione dei pacchetti persi

**A cosa serve.** È il motivo per cui Opus è nato per Internet. Quando un pacchetto si perde, il decodificatore ricostruisce un pezzo di voce plausibile invece del silenzio. Se il pacchetto successivo porta la copia ridotta di quello perso (la correzione in banda), lo ricostruisce quasi intero. Da casa, sul Wi-Fi e in VPN, con perdite dell'1–5%, è la differenza fra una voce a scatti e una voce integra.

**Perché non basta A.** La decodifica della libreria non chiede la ricostruzione. La correzione dichiarata nella descrizione di sessione resterebbe inutile, e oggi BlindPhone riempie di silenzio ogni pacchetto perso, per tutti i codec.

**Come.** Un codificatore e un decodificatore Opus propri, costruiti su Concentus (`OpusCodecFactory`), che è già negli installer:
- mono, profilo voce (`OpusApplication.OPUS_APPLICATION_VOIP`), velocità regolabile fra 24 e 32 kbit/s, correzione in banda accesa;
- in ricezione, il buco nei numeri di sequenza RTP fa chiamare il decodificatore con il pacchetto successivo e `decode_fec` attivo, oppure con un pacchetto vuoto per la sola ricostruzione.

Si collega in `SipAudioEndPoint`, nel percorso di ricezione, solo per Opus.

**Sforzo:** 3–4 giorni dopo A, con prove che simulano le perdite. **Priorità:** alta per il lavoro agile, ma solo dopo A e dopo una prova su una rete che perde pacchetti (§8, V4).

**Nota fuori ambito.** Anche G.711 ha una ricostruzione standard dei pacchetti persi (G.711 Appendice I). Varrebbe per tutte le chiamate di oggi, ed è un lavoro a parte.

### C. Banda larga anche sulle chiamate in arrivo

**Il guasto che la prova ha mostrato.** Sulle chiamate in arrivo la libreria segue l'ordine del centralino: G.711 se il centralino lo offre per primo, anche quando G.722 è disponibile da tutte e due le parti. Il posto operatore riceve molte più chiamate di quante ne faccia, quindi la banda larga oggi si usa soprattutto in uscita, cioè nel caso meno frequente.

**Perché non copiare l'opzione del riferimento così com'è.** «Usa il mio ordine sulle chiamate in arrivo», con l'ordine predefinito di BlindPhone che ha G.729 primo, porterebbe molte chiamate in arrivo **da G.711 a G.729**, cioè da una voce piena a una compressa. È il contrario di quello che si cerca.

**Proposta.** Una regola più stretta: **«Sulle chiamate in arrivo preferisci la banda larga»**. Se il centralino offre un codec a banda larga che l'account ha attivo (G.722, e Opus con la proposta A), la postazione risponde mettendolo primo e trasmette con quello. Altrimenti segue il centralino, come oggi.

**Come.**
- `AudioOnlyMediaSession.CreateAnswer` riordina i formati della risposta.
- Il formato di trasmissione segue il primo della risposta. Se la libreria non permette di sceglierlo dall'esterno, si riordinano le capacità prima di applicare l'offerta: è la parte da verificare sulla libreria.
- Per la RFC 3264 l'ordine della risposta esprime la preferenza di chi risponde. Se il centralino poi trasmetta con il primo della risposta è **[DA VERIFICARE]** (§8, V2).

**Dove.** Nell'account, accanto all'ordine dei codec, spenta di partenza: cambia il codec di chiamate che oggi funzionano.

**Rischi.**
- Un centralino che ignora l'ordine della risposta e trasmette con il proprio primo codec farebbe viaggiare la voce in due codec diversi nelle due direzioni. È ammesso, ma va visto.
- G.722 consuma la stessa banda di G.711 e più calcolo, 13 ms contro meno di uno per secondo: irrilevante per una postazione, da sapere per il centralino.

**Sforzo:** 2–3 giorni. **Priorità:** alta.

### D. L16

128–256 kbit/s, nessun centralino lo usa con i telefoni, e la qualità non è migliore di G.722 a parità di frequenza. Servirebbe solo per provare il percorso audio in laboratorio, e lì si può accendere da codice. **Non va nel pannello.**

### E. Gli altri codec del riferimento

| Codec | Perché no |
|---|---|
| G.722.1, G.722.1C | Nessuna implementazione .NET. La licenza del titolare è gratuita ma va sottoscritta. Banda larga che G.722 e Opus coprono già |
| G.723.1 | Nessuna implementazione .NET mantenuta. Qualità bassa, uso residuo |
| GSM 06.10, GSM-EFR | Windows ha un codificatore GSM 06.10 utilizzabile da NAudio, ma la qualità è inferiore a G.729 e i centralini non lo chiedono |
| AMR, AMR-WB | Brevetti in licenza. Servono a interconnessioni mobili che passano dal centralino |
| iLBC | Senza brevetti, ma nessuna implementazione .NET: servirebbe una libreria nativa per x64 e per arm64. Opus fa meglio lo stesso lavoro |
| Speex, SILK | Superati da Opus, che ne è il successore. Speex non ha più manutenzione |

---

## 7. Decisioni da prendere

Prese il 2 dicembre 2026.

| # | Decisione | Proposta | **Deciso** |
|---|---|---|---|
| D1 | Opus come codec dell'account (§6 A) | Sì, spento di partenza, dopo V1 | **Diverso: subito**, senza aspettare V1. Resta spento di partenza |
| D2 | Opus con la ricostruzione dei pacchetti persi (§6 B) | Dopo A, e dopo la prova V4 | **Diverso: insieme ad A.** Opus nasce già con il proprio codificatore e decodificatore su Concentus |
| D3 | La banda larga sulle chiamate in arrivo (§6 C) | Sì, spenta di partenza, dopo V2 | **Come proposto** |
| D4 | L16 (§6 D) | No | **Come proposto** |
| D5 | Gli altri codec del riferimento (§6 E) | No | **Come proposto** |

**Conseguenze delle due scelte diverse dalla proposta:**

- **A e B diventano un lavoro solo, di circa 5 giorni.** Opus non passa dalla versione della libreria: la descrizione di sessione lo offre come oggi fa SIPSorcery (tipo 111, `opus/48000/2`, `useinbandfec=1`), ma codifica e decodifica le fa un componente di BlindPhone su Concentus.
  - **Codifica:** mono, profilo voce, velocità regolabile fra 24 e 32 kbit/s, correzione in banda accesa.
  - **Decodifica:** ricostruisce i pacchetti persi a partire dai buchi nei numeri di sequenza RTP.
  - **Gli altri codec** restano al codificatore della libreria, senza cambiamenti.
- **Senza V1 prima dello sviluppo, V1 si sposta prima dell'uso.** Opus nasce spento, e la guida e la descrizione nel pannello dicono di accenderlo solo dopo aver verificato che il centralino lo accetti senza convertirlo. V1 resta la prima prova da fare su ogni centralino.
- **V3 (arm64) e V4 (perdite) vanno fatte sul lavoro finito**, prima del rilascio, invece che prima di cominciare. V4 diventa la prova che la ricostruzione funziona davvero.

---

## 8. Verifiche prima dello sviluppo

| # | Che cosa verificare | Su | Perché |
|---|---|---|---|
| V1 | Se il centralino accetta Opus dagli interni, se lo usa fra due interni senza convertirlo, e quanto gli costa convertirlo verso le linee esterne | Yeastar P-Series, 3CX, Cisco: le pagine dei codec di estensioni e linee, e una chiamata di prova | Proposta A |
| V2 | Con una risposta che mette G.722 prima di G.711, con che codec il centralino trasmette verso la postazione | Chiamata in arrivo da un esterno e da un interno, con il codec letto nella diagnostica di BlindPhone e nel registro del centralino | Proposta C |
| V3 | CPU di Opus su una postazione arm64, una chiamata e una conferenza a tre | Una postazione Windows on ARM | Proposta A |
| V4 | Qualità con perdite dell'1, 3 e 5% di pacchetti, con e senza la ricostruzione | Un collegamento con perdite simulate (per esempio clumsy su Windows) e una registrazione delle due prove | Proposta B |

---

## 9. Esito dello sviluppo di Opus

Sviluppato il 2 dicembre 2026 sul ramo `codec-opus`, partito da `Principale` (`7515449`, versione 1.0.26.1), secondo D1 e D2. Non ancora salvato in un commit.

Il 5 dicembre 2026, per scelta del committente, è entrato negli installatori della 1.0.26.2 insieme alla correzione della cuffia Jabra (docs/ANALISI-PAUSA-DALLA-CUFFIA.md §11). È spento di partenza, e V3 e V4 del §9.4 non sono ancora state fatte.

### 9.1 Che cosa c'è

- **Dominio:** `AudioCodec.Opus`, nel catalogo come «Opus banda intera», 48 kHz, con la sua descrizione. Non entra nell'ordine predefinito né nell'elenco europeo, quindi nessuna postazione lo offre da sola.
- **Il codec** (`OpusVoiceCodec`, su Concentus, costruttori gestiti e non la fabbrica, che caricherebbe da sola una libreria nativa trovata sul sistema):
  - **codifica:** mono a 48 kHz, profilo voce, 32 kbit/s, correzione in banda con perdita attesa del 10%, senza trasmissione discontinua. Le durate di pacchetto che non sono un frame Opus, come 30 ms, diventano più frame nello stesso pacchetto;
  - **decodifica:** prima del pacchetto arrivato restituisce quelli persi. L'ultimo si ricostruisce con la copia che il pacchetto stesso porta, gli altri con la ricostruzione del decodificatore, fino a 5 di fila. Oltre, il buco è una pausa del flusso e non si riempie. Un pacchetto arrivato dopo essere già stato ricostruito, o un doppione, si scarta.
- **Accanto ai codec della libreria** (`VoiceCodecs`): G.711, G.722 e G.729 restano al codificatore di SIPSorcery, senza nessun cambiamento. Opus si dichiara nella descrizione di sessione come la libreria lo fa: tipo 111, `opus/48000/2`, `useinbandfec=1`.
- **Percorso audio:** `SipAudioEndPoint` riconosce un decodificatore che ricostruisce (`IPacketRecoveryDecoder`). La perdita la vede:
  - dal numero di sequenza, sulla porta che lo dà;
  - dalla durata dal pacchetto precedente, sulla porta che la libreria in uso adopera davvero.

  Con tutti gli altri codec decodifica come prima.
- **Diagnostica:** con una chiamata in Opus compare la riga «Pacchetti persi e ricostruiti». Dice quanti pacchetti sono arrivati, quanti sono stati ricostruiti con la copia o senza, quanti sono arrivati in ritardo e quante interruzioni del flusso sono rimaste in silenzio.
- **Pannello:**
  - Opus compare nell'elenco dei codec, spento.
  - Quando lo si accende, un avviso dice di provarlo: con Opus primo ricorda che, se il centralino lo converte verso le linee esterne, conviene metterlo dopo G.722.
  - Il salvataggio rifiuta una durata dei pacchetti che non sia multipla di 5 ms, se un account ha Opus attivo.
- **Guida:** un paragrafo «Codec» nel capitolo delle impostazioni.

### 9.2 Misure di laboratorio

**Codec:**

| | Opus della libreria | Opus di BlindPhone |
|---|---|---|
| Velocità | 49 kbit/s, fissa | 32 kbit/s nominali; le prove la tengono sotto i 42 |
| CPU per secondo di conversazione, codifica più decodifica, x64 | 47 ms | **37,6 ms**, meno del 4% di un core |
| Pacchetto perso | silenzio | ricostruito |

**Pacchetti persi** (V4 in laboratorio):
- **Segnale:** 30 secondi simili alla voce, con armoniche di una fondamentale variabile e l'inviluppo delle sillabe.
- **Perdite:** a caso, con seme fisso.
- **Misura:** la distanza spettrale dall'originale su 32 bande, in dB, sui soli pacchetti persi. Più bassa è meglio; senza perdite vale 12,0 dB.

| Perdita | Silenzio, come oggi | Solo ricostruzione del decodificatore | Ricostruzione con la copia |
|---|---|---|---|
| 1% | 23,8 dB | 18,2 dB | **15,9 dB** |
| 3% | 20,2 dB | 19,2 dB | **14,5 dB** |
| 5% | 20,4 dB | 19,0 dB | **15,5 dB** |
| 10% | 21,8 dB | 19,9 dB | **15,0 dB** |

La copia portata dal pacchetto successivo riporta il pacchetto perso vicino alla qualità normale, mentre la sola ricostruzione del decodificatore migliora poco rispetto al silenzio. È la ragione per cui D2 andava fatta insieme a D1. **La prova V4 su una rete vera e ad ascolto resta da fare**: questa è una misura su un segnale sintetico.

### 9.3 Prove automatiche

- `BlindPhone.Core.Tests`: 1862 su 1862. Nuove in `AudioCodecTests`:
  - Opus è nel catalogo ma non in quelli di partenza;
  - è banda larga;
  - un elenco salvato prima non lo contiene;
  - il suo nome coincide con quello della libreria.

  Una prova esistente pretendeva che «OPUS» non fosse riconosciuto: ora usa SILK e GSM.
- `BlindPhone.Windows.Tests`: 1083 su 1083, tre giri completi di fila.
  - `CodecOpusTests` (21 casi): codifica e decodifica; velocità; pacchetto perso ricostruito con la copia; tre di fila; buco troppo lungo; pacchetto in ritardo e doppione; giro del numero di sequenza; perdita vista dalla sola durata; durate da 10 a 60 ms e quella non codificabile; codec della libreria invariati; percorso audio vero con un pacchetto perso; percorso audio invariato con G.711.
  - In `MotoreSulCentralinoFintoTests`, con il motore vero contro il finto centralino: con Opus attivo l'invito lo offre per primo con `useinbandfec=1`; senza Opus l'invito resta quello di sempre.

### 9.4 Che cosa resta

- **V1**, prima di accenderlo su una postazione: il centralino accetta Opus? Lo usa fra interni senza convertirlo?
- **V3**, prima del rilascio: la CPU su arm64.
- **V4 su una rete vera**, ad ascolto, con perdite simulate per esempio con clumsy.
- **D3**, la banda larga sulle chiamate in arrivo: decisa ma non sviluppata, attende V2.
