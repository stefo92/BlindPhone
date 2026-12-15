<#
.SYNOPSIS
    Costruisce il pacchetto di installazione di BlindPhone.

.DESCRIPTION
    Fa due cose in sequenza: pubblica l'applicazione in una cartella e ne ricava
    un pacchetto .msi. Il risultato finisce in dist\, che Git ignora: note e
    firme delle versioni pubblicate stanno nelle loro GitHub Releases.

    PREREQUISITI
      - SDK .NET 10
      - WiX 7.0.1, con le estensioni per l'interfaccia e per le azioni ausiliarie
        alla stessa versione:

            dotnet tool install --global wix --version 7.0.1
            wix extension add -g -acceptEula wix7 WixToolset.UI.wixext/7.0.1
            wix extension add -g -acceptEula wix7 WixToolset.Util.wixext/7.0.1

        Chi ha ancora la 5 sostituisce il primo comando con
        "dotnet tool update --global wix --version 7.0.1". Le estensioni 5.0.2 gia'
        installate possono restare dove sono: le due versioni convivono, ma per
        questo lo script indica sempre la versione di ogni estensione (vedi sotto).

    TERMINI DI WIX 7
      Dalla serie 6 i pacchetti binari di WiX hanno una quota di manutenzione (Open
      Source Maintenance Fee), e la 7 si rifiuta di lavorare finche' i termini non
      sono accettati: senza, ogni comando si ferma con l'errore WIX7015. Questo
      script li accetta passando -acceptEula wix7 a ogni comando di WiX che lancia,
      e lo dice a video: CHI LO ESEGUE ACCETTA I TERMINI, per se' o per il proprio
      ente. La decisione di adottare la 7, che cosa dicono i termini e che cosa fare
      in alternativa sono in docs\ANALISI-WIX.md (§4.3 e §6).

.PARAMETER Versione
    Versione del pacchetto, nella forma X.Y.Z oppure X.Y.Z.W. Se omessa si legge
    da Directory.Build.props, cosi' che i binari e il pacchetto non possano
    divergere.

    Il quarto numero serve alle correzioni di una versione gia' pubblicata, come
    la 1.0.20.1. L'installatore di Windows lo ignora quando confronta due
    versioni, quindi per lui la 1.0.20.1 e' uguale alla 1.0.20: la sostituisce
    lo stesso perche' il pacchetto ammette gli aggiornamenti alla stessa versione
    (AllowSameVersionUpgrades in installer\BlindPhone.wxs). Il controllo degli
    aggiornamenti di BlindPhone invece lo legge, e propone la 1.0.20.1 a chi ha
    la 1.0.20.

.PARAMETER Architettura
    Architettura del processore della postazione: x64 (predefinita) oppure arm64.

    Sono due pacchetti distinti e non intercambiabili, e vanno distribuiti come
    tali: il nome del file porta l'architettura apposta. Un pacchetto x64 si
    installa anche su Windows on ARM, dove l'emulazione lo fa funzionare, ma paga
    l'emulazione su un programma che deve stare dietro all'audio in tempo reale.
    Il contrario non vale affatto: un pacchetto arm64 su una postazione x64 non
    parte.

.PARAMETER Autonomo
    Se vero (predefinito) il pacchetto porta dentro di se' il motore di
    esecuzione .NET e non ha prerequisiti. Se falso produce un pacchetto molto
    piu' piccolo, che pero' pretende .NET Desktop Runtime 10 gia' installato sulla
    postazione: ha senso solo dove il motore di esecuzione e' gestito
    centralmente.

.PARAMETER SaltaPubblicazione
    Riusa la cartella di pubblicazione esistente. Utile per provare modifiche al
    solo file .wxs senza ricompilare l'applicazione. La cartella riusata e' quella
    dell'architettura richiesta, non l'ultima costruita: le due stanno in cartelle
    separate proprio perche' non si possano scambiare.

.PARAMETER ChiaveFirma
    Percorso della chiave privata ECDSA P-256 con cui firmare il pacchetto. Se
    omesso si legge dalla variabile d'ambiente BLINDPHONE_CHIAVE_FIRMA.

    LA CHIAVE NON STA NEL REPOSITORY E NON DEVE ENTRARCI. E' l'unica cosa che un
    attaccante non puo' procurarsi controllando il server degli aggiornamenti, ed
    e' quello che rende utile la firma.

    La firma prodotta finisce accanto al pacchetto come <nome>.msi.sig, ed e' il
    file che le postazioni verificano prima di installare: senza, l'aggiornamento
    automatico viene rifiutato. La chiave pubblica corrispondente va incorporata
    in UpdateSignature.PublicKeySpki. La procedura completa sta in
    docs\INSTALLAZIONE.md §10.

    Generazione, una volta sola:

        openssl ecparam -name prime256v1 -genkey -noout -out blindphone-update.key
        openssl ec -in blindphone-update.key -pubout -outform DER | openssl base64 -A

.PARAMETER SaltaFirma
    Costruisce il pacchetto senza firmarlo. Serve per le prove locali, e il
    pacchetto che ne esce NON e' distribuibile come aggiornamento: le postazioni
    lo rifiutano. Un rilascio non si fa con questo interruttore.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\crea-installatore.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\crea-installatore.ps1 -Versione 1.0.0

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools\crea-installatore.ps1 -Architettura arm64
#>

[CmdletBinding()]
param(
    [string] $Versione,
    [ValidateSet('x64', 'arm64')]
    [string] $Architettura = 'x64',
    [bool] $Autonomo = $true,
    [switch] $SaltaPubblicazione,
    [string] $ChiaveFirma,
    [switch] $SaltaFirma
)

$ErrorActionPreference = 'Stop'

$radice = $PSScriptRoot
if ([string]::IsNullOrEmpty($radice)) { $radice = Split-Path -Parent $PSCommandPath }
if ([string]::IsNullOrEmpty($radice)) { $radice = (Get-Location).Path }
$radice = Split-Path -Parent $radice

$progetto = Join-Path $radice 'src\BlindPhone.App\BlindPhone.App.csproj'
$sorgenteWix = Join-Path $radice 'installer\BlindPhone.wxs'
$cartellaGrafica = Join-Path $radice 'installer'
$fileIcona = Join-Path $radice 'src\BlindPhone.App\blindphone.ico'
$cartellaDist = Join-Path $radice 'dist'

# Una cartella di pubblicazione per architettura, e non una sola riusata a turno.
# Con una cartella unica, -SaltaPubblicazione dopo una compilazione x64 avrebbe
# infilato binari x64 dentro un pacchetto dichiarato arm64: un pacchetto che si
# installa senza un errore e poi non parte, cioe' il guasto piu' costoso da capire
# fra quelli possibili qui.
$cartellaPubblicazione = Join-Path $radice "artifacts\pubblicazione-$Architettura"

# ---------------------------------------------------------------------------
# Versione
# ---------------------------------------------------------------------------

# La versione sta in un posto solo. Se la si ripetesse qui, prima o poi il pacchetto
# direbbe una versione e i binari un'altra, e la segnalazione di un guasto diventerebbe
# impossibile da collocare.
$props = Join-Path $radice 'Directory.Build.props'
$xml = [xml] (Get-Content $props -Raw)

if ([string]::IsNullOrWhiteSpace($Versione)) {
    $Versione = ($xml.Project.PropertyGroup.Version | Where-Object { $_ }) | Select-Object -First 1
}

# L'etichetta e' la versione come la legge una persona: e' quella che porta la parola
# "beta", che l'installatore di Windows non accetterebbe nel numero di versione.
# Compare nel nome del prodotto e nell'elenco delle app installate.
$etichetta = ($xml.Project.PropertyGroup.InformationalVersion | Where-Object { $_ }) | Select-Object -First 1
if ([string]::IsNullOrWhiteSpace($etichetta)) { $etichetta = $Versione }

if ($Versione -notmatch '^\d+\.\d+\.\d+(\.\d+)?$') {
    throw "Versione non valida: '$Versione'. L'installatore di Windows accetta le sole forme X.Y.Z e X.Y.Z.W."
}

Write-Host "BlindPhone $etichetta (versione del pacchetto $Versione)" -ForegroundColor Cyan
Write-Host "Architettura $Architettura"
Write-Host ("Pacchetto {0}" -f $(if ($Autonomo) { 'autonomo (include .NET)' } else { 'dipendente da .NET Desktop Runtime 10' }))

# ---------------------------------------------------------------------------
# Verifica dei prerequisiti, prima di lavorare per due minuti a vuoto
# ---------------------------------------------------------------------------

# La versione di WiX sta qui e in nessun altro punto del codice. Il tool e le sue
# due estensioni devono essere alla stessa versione: la 7 cerca le estensioni nella
# propria famiglia e una versione diversa la dichiara "damaged".
$versioneWix = '7.0.1'

# I termini della quota di manutenzione di WiX (OSMF, termini 1.1). Senza questo
# valore ogni comando di WiX 7 si ferma con WIX7015, anche l'elenco delle estensioni.
# Passarlo qui significa che chi esegue lo script li accetta: vedi il commento
# d'uso in testa e docs\ANALISI-WIX.md.
$eulaWix = 'wix7'

$wix = Get-Command wix -ErrorAction SilentlyContinue
if (-not $wix) {
    throw "WiX non trovato. Installalo con: dotnet tool install --global wix --version $versioneWix"
}

# Il tool di una versione diversa non va bene nemmeno "per provare": la 5 non conosce
# -acceptEula e risponde con WIX0118 ("argomento inatteso"), un errore che non dice
# che il guaio e' la versione.
$versioneTool = ((& wix --version) | Select-Object -First 1)
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($versioneTool) -or -not "$versioneTool".StartsWith($versioneWix)) {
    throw ("Serve WiX $versioneWix e su questa macchina c'e' '$versioneTool'. " +
           "Aggiornala con: dotnet tool update --global wix --version $versioneWix")
}

# Un'estensione si riconosce dalla riga intera "nome versione". Una riga con lo
# stesso nome ma un'altra versione, o con "(damaged)" in coda, non e' quella che serve:
# con piu' versioni nella cache e senza versione nel -ext, WiX sceglie la piu' alta
# e le costruzioni con un tool piu' vecchio smettono di trovare le proprie.
#
# Il codice di uscita dell'elenco non si controlla, e non e' una dimenticanza: con
# nessuna estensione installata, cioe' su una macchina nuova, WiX risponde con codice 2
# e nessuna riga. E' il caso in cui il messaggio giusto e' quello qui sotto, che dice
# come installarle, e non un errore sul comando di elenco.
$estensioni = @(& wix extension list -g -acceptEula $eulaWix)

$righeEstensioni = @($estensioni | ForEach-Object { "$_".Trim() })
foreach ($richiesta in @('WixToolset.UI.wixext', 'WixToolset.Util.wixext')) {
    if ($righeEstensioni -notcontains "$richiesta $versioneWix") {
        throw "Estensione WiX mancante. Installala con: wix extension add -g -acceptEula $eulaWix $richiesta/$versioneWix"
    }
}

foreach ($file in @($sorgenteWix, $fileIcona,
                    (Join-Path $cartellaGrafica 'striscia.bmp'),
                    (Join-Path $cartellaGrafica 'riquadro.bmp'))) {
    if (-not (Test-Path $file)) {
        throw "File mancante: $file. Se e' grafica, rigenerala con tools\genera-icona.ps1"
    }
}

# ---------------------------------------------------------------------------
# Chiave di firma: si controlla ADESSO, non dopo la costruzione
# ---------------------------------------------------------------------------
#
# Un pacchetto senza .sig accanto viene rifiutato dalle postazioni, quindi
# scoprirlo a cose fatte significa aver costruito per niente. Il controllo e'
# bloccante: un rilascio non firmato non e' un rilascio, e -SaltaFirma esiste
# proprio perche' la via per non firmare sia una scelta scritta e non una
# dimenticanza.

if ([string]::IsNullOrWhiteSpace($ChiaveFirma)) { $ChiaveFirma = $env:BLINDPHONE_CHIAVE_FIRMA }

if ($SaltaFirma) {
    Write-Warning ("Pacchetto NON firmato (-SaltaFirma). Le postazioni rifiuteranno di installarlo " +
                   "come aggiornamento automatico: va bene per una prova locale, non per un rilascio.")
}
else {
    if ([string]::IsNullOrWhiteSpace($ChiaveFirma)) {
        throw ("Nessuna chiave di firma. Indicala con -ChiaveFirma o nella variabile d'ambiente " +
               "BLINDPHONE_CHIAVE_FIRMA, oppure usa -SaltaFirma per una prova locale. " +
               "Vedi docs\INSTALLAZIONE.md §10.")
    }

    if (-not (Test-Path $ChiaveFirma)) {
        throw "Chiave di firma non trovata: $ChiaveFirma"
    }

    if (-not (Get-Command openssl -ErrorAction SilentlyContinue)) {
        throw ("openssl non trovato: serve per firmare il pacchetto. Arriva con Git per Windows " +
               "(in C:\Program Files\Git\usr\bin) oppure si installa a parte.")
    }

    # La chiave privata dentro il repository, o dentro la cartella che finisce nel
    # pacchetto, e' il modo piu' diretto di rendere inutile tutta questa procedura.
    $chiaveRisolta = (Resolve-Path $ChiaveFirma).Path
    foreach ($vietata in @($radice, $cartellaPubblicazione)) {
        $prefisso = $vietata.TrimEnd('\', '/') + [System.IO.Path]::DirectorySeparatorChar
        if ($chiaveRisolta.StartsWith($prefisso, [System.StringComparison]::OrdinalIgnoreCase)) {
            throw ("La chiave privata di firma si trova in $vietata. Spostala fuori: dentro il " +
                   "repository o nella cartella di pubblicazione finirebbe distribuita.")
        }
    }
}

# ---------------------------------------------------------------------------
# Pubblicazione
# ---------------------------------------------------------------------------

if ($SaltaPubblicazione) {
    if (-not (Test-Path (Join-Path $cartellaPubblicazione 'BlindPhone.App.exe'))) {
        throw "Nessuna pubblicazione da riusare in $cartellaPubblicazione"
    }

    Write-Host "`nPubblicazione riusata: $cartellaPubblicazione"
}
else {
    Write-Host "`nPubblicazione in corso..."

    # Si parte da una cartella vuota: i file rimasti da una pubblicazione
    # precedente finirebbero dentro al pacchetto senza che nessuno se ne accorga.
    if (Test-Path $cartellaPubblicazione) {
        Remove-Item $cartellaPubblicazione -Recurse -Force
    }

    $argomenti = @(
        'publish', $progetto,
        '-c', 'Release',
        '-r', "win-$Architettura",
        "--self-contained=$($Autonomo.ToString().ToLower())",
        '-o', $cartellaPubblicazione,
        '--nologo', '-v', 'q'
    )

    & dotnet @argomenti
    if ($LASTEXITCODE -ne 0) { throw "Pubblicazione non riuscita (codice $LASTEXITCODE)" }

    # La documentazione dei tipi non va installata: serve a chi scrive codice, non
    # al programma. Si riconosce dal fatto che accanto al .xml c'e' un assembly con
    # lo stesso nome — cosi' un eventuale .xml di configurazione resta al suo posto.
    #
    # I .pdb invece restano, e non e' una svista: senza, l'eccezione registrata da
    # una postazione arriva con una traccia di indirizzi al posto dei nomi dei
    # metodi, cioe' illeggibile proprio quando serve.
    $documentazione = Get-ChildItem $cartellaPubblicazione -Filter *.xml | Where-Object {
        $base = Join-Path $cartellaPubblicazione ([System.IO.Path]::GetFileNameWithoutExtension($_.Name))
        (Test-Path "$base.dll") -or (Test-Path "$base.exe")
    }

    if ($documentazione) {
        $documentazione | Remove-Item -Force
        Write-Host "  rimossi $($documentazione.Count) file di documentazione"
    }
}

$fileP = Get-ChildItem $cartellaPubblicazione -Recurse -File
Write-Host ("  {0} file, {1:N1} MB" -f $fileP.Count, (($fileP | Measure-Object Length -Sum).Sum / 1MB))

# ---------------------------------------------------------------------------
# Il motore di esecuzione incluso non e' piu' vecchio della banda dei pacchetti
# ---------------------------------------------------------------------------
#
# Il pacchetto autonomo porta dentro il motore di esecuzione .NET, e quel motore
# non lo sceglie Directory.Build.props: e' quello che accompagna l'SDK installato
# su questa macchina. Con un SDK rimasto indietro i pacchetti salgono alla banda e
# il motore no, e l'installatore distribuisce proprio i difetti di sicurezza che la
# banda dichiara corretti, senza che niente lo dica. Il controllo e' bloccante per
# questo: e' l'unico punto in cui la differenza si vede.

if ($Autonomo) {
    $banda = $xml.Project.PropertyGroup | ForEach-Object { $_.BandaPacchetti } | Where-Object { $_ } | Select-Object -First 1
    if ($banda -is [System.Xml.XmlElement]) { $banda = $banda.InnerText }

    $nucleo = Join-Path $cartellaPubblicazione 'System.Private.CoreLib.dll'
    $motore = if (Test-Path $nucleo) { ((Get-Item $nucleo).VersionInfo.ProductVersion -split '[-+]')[0] } else { $null }

    if ([string]::IsNullOrWhiteSpace($banda) -or [string]::IsNullOrWhiteSpace($motore)) {
        throw "Impossibile confrontare il motore di esecuzione incluso ('$motore') con la banda dei pacchetti ('$banda')."
    }

    if ([version] $motore -lt [version] $banda) {
        throw ("Il motore di esecuzione incluso e' il $motore, piu' vecchio della banda dei pacchetti $banda " +
               "(Directory.Build.props): l'installatore porterebbe difetti di sicurezza gia' corretti. " +
               "Installa l'SDK .NET che accompagna il motore $banda, per esempio con " +
               "'winget install Microsoft.DotNet.SDK.10', e ricostruisci.")
    }

    Write-Host "  motore di esecuzione incluso $motore, banda dei pacchetti $banda"
}

# ---------------------------------------------------------------------------
# Nessun dato personale nel pacchetto
# ---------------------------------------------------------------------------
#
# Il pacchetto viene distribuito ad altri enti. La cartella dei dati
# dell'operatore (%APPDATA%\BlindPhone) non e' dichiarata nel file .wxs e non
# viene mai pubblicata, quindi in condizioni normali qui non arriva nulla di
# personale. Ma "in condizioni normali" non e' una garanzia: basta una copia fatta
# a mano dentro artifacts\, o un domani un file di configurazione aggiunto al
# progetto come contenuto, e il pacchetto porterebbe in giro l'account SIP e la
# rubrica di chi lo ha costruito.
#
# Il controllo e' bloccante di proposito. Un pacchetto gia' firmato e distribuito
# non si richiama indietro, e i dati di traffico telefonico sono dati personali:
# meglio una compilazione fermata che una segnalazione al Garante.

$nomiVietati = @(
    'settings.json',            # account SIP, indirizzo del centralino, dispositivi
    'secrets.dat',              # password SIP e Client Secret, cifrati ma personali
    'hotkeys.json',             # profili di tasti di un operatore specifico
    'contacts.db',              # la rubrica
    'contacts.db-wal',
    'contacts.db-shm',
    'history.db',               # dati di traffico: chi ha chiamato chi, e quando
    'history.db-wal',
    'history.db-shm',
    'certificati-fidati.json'   # quali certificati questa postazione ha approvato
)

# .zip e' l'estensione del pacchetto per l'assistenza, che contiene registri e
# rapporti di errore. .bpcfg e' quella del pacchetto di configurazione, che contiene
# account SIP, indirizzo del centralino e criterio della postazione su cui e' stato
# preparato: chi lo distribuisce lo passa all'installatore con la proprieta'
# CONFIGURAZIONE, che lo copia in ProgramData senza farlo entrare nel prodotto.
$estensioniVietate = @('.log', '.wav', '.csv', '.bak', '.zip', '.bpcfg')

# Le cartelle dei dati dell'operatore non devono comparire nella pubblicazione, e i
# nomi dei file che contengono non bastano a intercettarle: un rapporto di errore si
# chiama "errore-20260807-221530-1.txt", cioe' un nome che nessun elenco puo'
# prevedere.
$cartelleVietate = @(
    'errori',                   # rapporti di errore: tracce di stack, percorsi, utenza
    'log'                       # registri: numeri chiamati e chiamanti riga per riga
)

$sospetti = $fileP | Where-Object {
    ($nomiVietati -contains $_.Name) -or
    ($estensioniVietate -contains $_.Extension.ToLowerInvariant()) -or
    ($_.Name -like 'errore-*.txt')
}

# Il controllo sulle cartelle si fa in un passaggio separato e non dentro il filtro
# qui sopra: annidando un Where-Object dentro l'altro la variabile automatica si
# ombreggia, e il risultato e' un controllo che non controlla piu' nulla continuando a
# rispondere "nessun dato personale". E' il modo peggiore in cui una guardia puo'
# rompersi, perche' il messaggio rassicurante resta.
$percorsoPubblicazione = (Resolve-Path $cartellaPubblicazione).Path

$sospettiCartella = $fileP | Where-Object {
    $relativo = $_.FullName.Substring($percorsoPubblicazione.Length).TrimStart('\', '/')
    $primo = ($relativo -split '[\\/]')[0]
    $cartelleVietate -contains $primo.ToLowerInvariant()
}

$sospetti = @($sospetti) + @($sospettiCartella) | Sort-Object FullName -Unique

# LE SUONERIE DEL PROGRAMMA SONO WAV, E PASSANO SOLO SE SONO PROPRIO LORO.
#
# Un .wav nella pubblicazione di solito e' la registrazione di una chiamata, e resta
# vietato. Fanno eccezione i file della cartella Suonerie identici, byte per byte, a
# quelli di assets\ringtone nel repository: li copia li' BlindPhone.App.csproj. Un
# file con lo stesso nome ma un contenuto diverso, o un .wav in qualunque altra
# cartella, resta un sospetto e ferma il pacchetto. Un filtro solo, senza
# Where-Object annidati, per la ragione detta sopra.
$cartellaSuonerieRepo = Join-Path $radice 'assets\ringtone'
$suoneriePermesse = @{}
if (Test-Path $cartellaSuonerieRepo) {
    foreach ($suoneria in Get-ChildItem $cartellaSuonerieRepo -File -Filter '*.wav') {
        $suoneriePermesse[$suoneria.Name.ToLowerInvariant()] = (Get-FileHash $suoneria.FullName -Algorithm SHA256).Hash
    }
}

$sospetti = @($sospetti | Where-Object {
    $parti = $_.FullName.Substring($percorsoPubblicazione.Length).TrimStart('\', '/') -split '[\\/]'
    $nome = $_.Name.ToLowerInvariant()
    $eUnaSuoneria = $parti.Count -eq 2 -and $parti[0] -ieq 'Suonerie' -and $suoneriePermesse.ContainsKey($nome) -and
        (Get-FileHash $_.FullName -Algorithm SHA256).Hash -eq $suoneriePermesse[$nome]
    -not $eUnaSuoneria
})

if ($sospetti) {
    $elenco = ($sospetti | ForEach-Object { "  " + $_.FullName }) -join "`n"
    throw "Dati personali nella cartella di pubblicazione: il pacchetto non verra' costruito.`n$elenco"
}

Write-Host "  nessun dato personale nella pubblicazione (verificati nomi, estensioni e cartelle a rischio)"

# ---------------------------------------------------------------------------
# Pacchetto
# ---------------------------------------------------------------------------

if (-not (Test-Path $cartellaDist)) { New-Item -ItemType Directory -Path $cartellaDist -Force | Out-Null }

$suffisso = if ($Autonomo) { '' } else { '-richiede-dotnet' }
$pacchetto = Join-Path $cartellaDist "BlindPhone-$Versione-$Architettura$suffisso.msi"

Write-Host "`nCostruzione del pacchetto con WiX $versioneWix..."
Write-Host "  termini della quota di manutenzione di WiX accettati con -acceptEula $eulaWix (docs\ANALISI-WIX.md, sezione 4.3)"

# Le due estensioni portano la versione: senza, con piu' versioni nella cache WiX
# prende la piu' alta, qualunque sia il tool che sta girando.
$argomentiWix = @(
    'build', $sorgenteWix,
    '-acceptEula', $eulaWix,
    '-arch', $Architettura,
    '-culture', 'it-IT',
    '-ext', "WixToolset.UI.wixext/$versioneWix",
    '-ext', "WixToolset.Util.wixext/$versioneWix",
    '-d', "Versione=$Versione",
    '-d', "EtichettaVersione=$etichetta",
    '-d', "CartellaPubblicazione=$cartellaPubblicazione",
    '-d', "CartellaGrafica=$cartellaGrafica",
    '-d', "FileIcona=$fileIcona",
    '-o', $pacchetto
)

& wix @argomentiWix
if ($LASTEXITCODE -ne 0) { throw "Costruzione del pacchetto non riuscita (codice $LASTEXITCODE)" }

$dimensione = (Get-Item $pacchetto).Length

# ---------------------------------------------------------------------------
# Firma applicativa e impronta
# ---------------------------------------------------------------------------
#
# La firma e' quello che una postazione puo' verificare senza fidarsi del server
# da cui ha scaricato: la chiave privata non sta sul server, quindi chi lo
# controlla non riesce a produrla. L'impronta nel file delle novita' resta, ma
# copre una cosa diversa — il file arrivato a metà — perche' chi puo' cambiare il
# pacchetto puo' cambiare anche le note.

$impronta = (Get-FileHash $pacchetto -Algorithm SHA256).Hash
$fileNote = [System.IO.Path]::ChangeExtension($pacchetto, '.txt')

if ($SaltaFirma) {
    Write-Host "`nFirma saltata: il pacchetto non e' distribuibile come aggiornamento." -ForegroundColor Yellow
    $fileFirma = $null
}
else {
    Write-Host "`nFirma del pacchetto..."

    $fileFirma = "$pacchetto.sig"

    & openssl dgst -sha256 -sign $ChiaveFirma -out $fileFirma $pacchetto
    if ($LASTEXITCODE -ne 0) { throw "Firma del pacchetto non riuscita (codice $LASTEXITCODE)" }

    if (-not (Test-Path $fileFirma)) { throw "openssl non ha prodotto il file di firma $fileFirma" }

    # Una firma vuota o enorme non e' una firma: la postazione la rifiuterebbe, e
    # tanto vale accorgersene qui invece che sul campo. Una ECDSA P-256 in forma DER
    # sta in settantadue byte, e il limite e' lo stesso che applica
    # UpdateSignature.MaxSignatureBytes.
    $byteFirma = (Get-Item $fileFirma).Length
    if ($byteFirma -eq 0 -or $byteFirma -gt 1024) {
        throw "Il file di firma e' di $byteFirma byte: non e' una firma ECDSA P-256 valida."
    }

    Write-Host ("  {0} ({1} byte)" -f $fileFirma, $byteFirma)
}

# L'impronta va nel file delle novita', sulla riga SHA256:. Si scrive qui e non a
# mano perche' un'impronta ricopiata a mano, prima o poi, e' l'impronta del
# pacchetto precedente — e la postazione rifiuterebbe quello giusto.
if (Test-Path $fileNote) {
    $righe = @(Get-Content $fileNote | Where-Object { $_ -notmatch '^\s*SHA256\s*:' })
}
else {
    # dist\ e' fuori dal controllo di versione: in una copia appena clonata la
    # nota non c'e'. Quella della versione precedente, da cui parte la nuova, si
    # scarica dalla sua GitHub Release.
    Write-Warning ("Manca {0}: la creo senza novita'. La nota della versione precedente si scarica dalla sua GitHub Release (docs\INSTALLAZIONE.md, sezione 10)." -f [System.IO.Path]::GetFileName($fileNote))
    $righe = @(
        "# Novita' della versione $etichetta. Una riga per novita'.",
        "# Le righe che cominciano con # non compaiono a schermo.",
        "# La riga SHA256: la scrive tools\crea-installatore.ps1: non modificarla a mano."
    )
}

($righe + @("SHA256: $impronta")) | Set-Content $fileNote -Encoding UTF8

Write-Host "`nFatto." -ForegroundColor Green
Write-Host ("  {0}" -f $pacchetto)
Write-Host ("  {0:N1} MB" -f ($dimensione / 1MB))
Write-Host ("  SHA-256 {0}" -f $impronta)
Write-Host ("  note    {0}" -f $fileNote)
if ($fileFirma) { Write-Host ("  firma   {0}" -f $fileFirma) }
Write-Host ""
Write-Host "Da pubblicare nella cartella degli aggiornamenti, tutti e tre insieme:"
Write-Host ("  {0}" -f [System.IO.Path]::GetFileName($pacchetto))
Write-Host ("  {0}" -f [System.IO.Path]::GetFileName($fileNote))
if ($fileFirma) {
    Write-Host ("  {0}" -f [System.IO.Path]::GetFileName($fileFirma))
}
else {
    Write-Warning "Manca il .sig: le postazioni rifiuteranno questo aggiornamento."
}
Write-Host "Nota e firma vanno anche nella GitHub Release della versione: dist\ e' fuori"
Write-Host "dal controllo di versione (docs\INSTALLAZIONE.md, sezione 10)."
Write-Host ""
Write-Host "Installazione senza interazione:  msiexec /i `"$pacchetto`" /qn"
Write-Host "Senza collegamento sul desktop:   msiexec /i `"$pacchetto`" /qn DESKTOP=0"
