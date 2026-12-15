# Prova del kit Jabra

Programma a riga di comando per decidere se BlindPhone debba usare il kit di
sviluppo di Jabra (Jabra.NET.Sdk 4.10.2.2, modulo Easy Call Control a più
chiamate) per le cuffie Jabra, al posto della lettura diretta dei pulsanti che fa
oggi `HidHeadsetDevice`. Non fa parte della soluzione e non entra negli
installatori.

Nasce dal guasto del 26 novembre 2026: la Jabra Evolve 30 II manda un secondo
rapporto seicento millisecondi dopo ogni cambio della spia, e BlindPhone lo ha
preso per una pressione. Con il kit le stranezze del firmware le gestisce Jabra.

## Risultati già raccolti

Prova del 27 novembre 2026 su un PC senza cuffia Jabra e senza Jabra Direct.

| Domanda | Esito |
|---|---|
| Parte senza chiave partner? | Sì, in 0,4–1,3 secondi. Avverte che non è consigliato andare in produzione senza: la chiave «garantisce l'interoperabilità con le altre app di Jabra» e attenua i conflitti con altri softphone |
| Si fa vedere da Jabra Direct senza chiave? | **No**: «Unable to register with Jabra Direct: PartnerKey missing in Config». Per comparire in Jabra Direct serve la chiave, da chiedere a Jabra con il modulo di assistenza del sito per sviluppatori |
| Va in rete? | No. In 30 secondi né il programma né il connettore hanno aperto connessioni TCP o porte UDP, e la cache DNS non ha nomi nuovi. Nei binari non ci sono indirizzi internet né client HTTP: `System.Net.Sockets` compare solo nel modulo Bluetooth |
| Che cosa si porta dietro? | Un processo a parte, `jabra-device-connector.exe` (.NET Framework 4.8, già presente in Windows 10 e 11), che parte con il kit e si chiude con lui. Circa 9,7 MB di file accanto all'eseguibile |
| Licenza | Apache-2.0 per il kit e per il connettore Windows (compatibile con la GPL-3.0 di BlindPhone); System.Reactive MIT. I connettori Linux e macOS non dichiarano licenza nel pacchetto, ma su Windows non servono |
| Come convive con altri programmi? | Il connettore pubblica nome e stato del softphone in una memoria condivisa di sistema (`JabraSoftphoneInfoMemoryMappedFile`), riserva la cuffia a un programma alla volta (call lock, solo per i collegamenti USB, dongle compresi), sa se Jabra Direct è installato e riceve l'avviso «softphone in primo piano» |

Restano da provare, con una cuffia vera, i comandi di chiamata e la convivenza con
Jabra Direct acceso.

## Come fare la prova su una postazione con la cuffia

Il pacchetto pronto, che non richiede .NET installato, si ricostruisce con:

```powershell
dotnet publish tools\ProvaJabraSdk -c Release -r win-x64 --self-contained true -o artifacts\prova-jabra-sdk-win-x64
```

Si copia la cartella sulla postazione e si chiude BlindPhone, che altrimenti legge
la stessa cuffia e risponde ai suoi pulsanti.

1. **Rete.** In PowerShell, dalla cartella: `powershell -ExecutionPolicy Bypass -File osserva-rete.ps1 -Argomenti "--solo-avvio 60"`. Con la cuffia collegata deve dire ancora «Nessuna connessione».
2. **Comandi.** Da una finestra del terminale: `.\prova-jabra-sdk.exe`, poi i tasti del menu. Ogni pressione della cuffia compare come `EVENTO`. Da provare, annotando l'ora:
   - `1` e risposta dal pulsante della cuffia: deve comparire `chiamate in corso: 1`;
   - chiusura dal pulsante: `chiamate in corso: 0`;
   - `1` e rifiuto dalla cuffia (pressione lunga o doppia, secondo il modello): `ESITO squillo: rifiutata`;
   - `8`, lo scenario del 26 novembre: risposta da tastiera, chiusura dopo 0,6 s, nuova chiamata. Se dopo la seconda risposta compare `chiamate in corso: 0` senza aver toccato niente, il guasto c'è anche con il kit;
   - `2` (chiamata in uscita) e chiusura dalla cuffia;
   - il tasto del microfono della cuffia, e `6`/`7` da tastiera: `EVENTO microfono`;
   - due chiamate: `2`, poi `1` e risposta dalla cuffia; poi la pressione che la cuffia usa per alternare: `EVENTO richiesta di alternare`.
3. **Jabra Direct acceso.** Ripetere il punto 2 con Jabra Direct aperto, e guardare in Jabra Direct, Impostazioni, Softphone preferito, se compare «BlindPhone (prova)». Senza chiave partner ci si aspetta di no.
4. **Con la chiave partner**, quando ci sarà: impostarla per la sola finestra del terminale con `$env:JABRA_PARTNER_KEY = "..."` e ripetere il punto 3. La chiave non va scritta sulla riga di comando e il programma non la registra.

Ogni avvio lascia accanto all'eseguibile un registro `prova-jabra-AAAAMMGG-HHMMSS.txt`
con l'ora al millesimo di ogni comando e di ogni evento: è quello da riportare.
