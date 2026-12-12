# BlindPhone

Posto operatore di centralino telefonico progettato per essere usato senza vista.

Non è un softphone a cui è stata aggiunta l'accessibilità: l'interazione primaria è
la tastiera e l'interfaccia primaria è l'audio. PBX di riferimento **Yeastar
P-Series**, mercato di riferimento la **Pubblica Amministrazione italiana**.

## Documenti di progetto

L'elenco completo, con lo scopo e il pubblico di ogni documento, è in
[docs/README.md](docs/README.md).

| Documento | Contenuto |
|---|---|
| [docs/GUIDA-FUNZIONI.md](docs/GUIDA-FUNZIONI.md) | Che cosa fa ogni funzione, dove si regola e perché si comporta così |
| [docs/CONFIGURAZIONE.md](docs/CONFIGURAZIONE.md) | File della postazione, aggiornamenti, statistiche d'uso, lavoro agile, certificati, preconfigurazione, blocco delle impostazioni, diagnostica |
| [docs/STATO-IMPLEMENTAZIONE.md](docs/STATO-IMPLEMENTAZIONE.md) | Che cosa è completo e che cosa resta da completare |
| [ANALISI-BLINDPHONE.md](docs/ANALISI-BLINDPHONE.md) | Analisi tecnico-funzionale completa |
| [YEASTAR-INTEGRAZIONE.md](docs/YEASTAR-INTEGRAZIONE.md) | Connettore Yeastar: API, eventi, checklist pre-vendita |
| [CISCO-INTEGRAZIONE.md](docs/CISCO-INTEGRAZIONE.md) | Connettore Cisco: CUCM, UDS, AXL, Finesse, scheda dati cliente |
| [3CX-INTEGRAZIONE.md](docs/3CX-INTEGRAZIONE.md) | Connettore 3CX V20: Call Control API e XAPI |
| [ZOOM-INTEGRAZIONE.md](docs/ZOOM-INTEGRAZIONE.md) | Ingresso in riunione Zoom via Cloud Room Connector (funzione secondaria) |
| [PIATTAFORME-PA.md](docs/PIATTAFORME-PA.md) | Quali centralini sono diffusi nella PA italiana e quali connettori li coprono |
| [CONFORMITA-PA-ITALIANA.md](docs/CONFORMITA-PA-ITALIANA.md) | Normativa, requisiti cogenti, percorso di acquisto |
| [SCHEDA-TASTI-RAPIDI.md](docs/SCHEDA-TASTI-RAPIDI.md) | Scheda tasti per screen reader e stampa braille |
| [docs/ARCHITETTURA.md](docs/ARCHITETTURA.md) | Mappa dei progetti e punti di estensione |
| [docs/CONTRIBUIRE-ACCESSIBILITA.md](docs/CONTRIBUIRE-ACCESSIBILITA.md) | Regole vincolanti per chi tocca il codice |
| [docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md) | Pacchetto `.msi`: costruzione, distribuzione, aggiornamento |

## Requisiti di sviluppo

- Windows 10 22H2 o Windows 11
- .NET SDK 10.0 (la soluzione targetta `net10.0` e `net10.0-windows`)
  - **banda unica**: la via di ritorno alla .NET 9 è stata rimossa a settembre 2026,
    perché SIPSorcery dalla 10.0.16 pretende la 10. Il target resta governato da
    `BandaDotNet` in `Directory.Build.props`, che serve al prossimo salto di banda

## Compilare ed eseguire

```bash
dotnet build BlindPhone.sln
```

```bash
dotnet test tests/BlindPhone.Core.Tests/BlindPhone.Core.Tests.csproj
```

```bash
dotnet run --project src/BlindPhone.App/BlindPhone.App.csproj
```

Senza account SIP configurato l'applicazione si avvia in **modalità simulata**: le
scorciatoie e le sequenze di trasferimento funzionano tutte, nessuna telefonata
parte. È la modalità con cui addestrare un operatore appena assunto senza occupare
una linea di servizio.

## Pacchetto di installazione

```powershell
powershell -ExecutionPolicy Bypass -File tools\crea-installatore.ps1
```

Produce `dist\BlindPhone-<versione>-x64.msi`: circa 62 MB, senza prerequisiti
perché include il motore di esecuzione .NET. Installa in `C:\Program Files\BlindPhone`
per tutti gli utenti, crea i collegamenti nel menu Start e sul desktop, e si
aggiorna installando la versione nuova sopra la vecchia.

Con `-Architettura arm64` produce il pacchetto per Windows on ARM, che è un
pacchetto distinto e non intercambiabile con quello x64. I dettagli, comprese le
due cartelle di aggiornamento che servono per distribuirli entrambi, stanno in
[docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md).

La cartella dei dati dell'operatore (`%APPDATA%\BlindPhone`: configurazione,
rubrica, registri) non viene toccata né dall'aggiornamento né dalla
disinstallazione.

Serve WiX 5 una volta sola, e la distribuzione su più postazioni si fa senza
interazione: entrambe le cose sono in
[docs/INSTALLAZIONE.md](docs/INSTALLAZIONE.md).

## Struttura della soluzione

```
src/
  BlindPhone.Core            dominio, macchine a stati, pipeline di annuncio (net10.0)
  BlindPhone.Accessibility   bridge NVDA e JAWS, voce interna
  BlindPhone.Telephony       ITelephonyEngine su SIPSorcery, motore simulato
  BlindPhone.Audio           WASAPI a quattro vie, earcon a sintesi
  BlindPhone.Pbx.Yeastar     IQueueProvider e rubrica su Open API Yeastar
  BlindPhone.Contacts        archivio SQLite, importazione CSV
  BlindPhone.Infrastructure  impostazioni, segreti DPAPI, scorciatoie globali
  BlindPhone.App             shell WPF
tests/
  BlindPhone.Core.Tests      623 test sul core, incluso il gate di copertura annunci
  BlindPhone.Windows.Tests   110 test su impostazioni, archivi cifrati e instradamento voce
```

## Licenza

**GPL-3.0-only.** Il testo integrale è in [LICENSE](LICENSE), ed è quello che fa fede.

Copyright © 2026 Stefano Curti. Il programma è distribuito **senza alcuna garanzia**,
nei limiti consentiti dalla legge: vedi le sezioni 15 e 16 della licenza.

### Autore e contatti

**Stefano Curti** — [curti92@live.it](mailto:curti92@live.it)

È l'indirizzo per segnalare un problema, proporre una modifica o chiedere informazioni,
anche da parte di un ente che valuta il prodotto. Chi scrive per un guasto non alleghi
il pacchetto per l'assistenza senza il permesso dell'ente: contiene i registri, con i
numeri chiamati e chiamanti.

Gli stessi dati stanno nelle proprietà dei binari ([Directory.Build.props](Directory.Build.props)),
nell'elenco delle app installate di Windows ([installer/BlindPhone.wxs](installer/BlindPhone.wxs)),
nel catalogo del riuso ([publiccode.yml](publiccode.yml)) e nella guida in linea,
argomento «Licenza e autore».

La scelta ha conseguenze concrete, ed è il motivo per cui è dichiarata qui e non
lasciata implicita: incide sullo stack SIP — [SIPSorcery](https://github.com/sipsorcery-org/sipsorcery)
è MIT, quindi compatibile e riusabile senza vincoli aggiuntivi — e sulla risposta alla
valutazione comparativa dell'art. 68 CAD, che nelle gare della PA arriva sempre. Vedi
[CONFORMITA-PA-ITALIANA.md §3.2](docs/CONFORMITA-PA-ITALIANA.md).

**Che cosa comporta per chi riusa il programma.** La GPL-3.0 consente di usarlo,
studiarlo, modificarlo e ridistribuirlo, a una condizione: chi distribuisce una
versione modificata deve rilasciarne il sorgente con la stessa licenza. È la clausola
che rende il software effettivamente riusabile da un'altra amministrazione ai sensi
dell'art. 69 CAD, invece che soltanto visibile.

**Il client controller di NVDA è LGPL-2.1**, e sta in [lib/nvda/](lib/nvda) con il
proprio testo di licenza accanto. Le due licenze convivono: la LGPL-2.1 permette
espressamente di usare la libreria dentro un programma licenziato GPL, e la libreria
resta sotto la propria licenza.

La dichiarazione per il catalogo del riuso è in [publiccode.yml](publiccode.yml), alla
voce `legal.license`.
