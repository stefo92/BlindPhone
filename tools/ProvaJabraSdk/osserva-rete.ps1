<#
.SYNOPSIS
    Lancia la prova del kit Jabra e annota ogni collegamento di rete che apre.

.DESCRIPTION
    Avvia prova-jabra-sdk.exe con gli argomenti dati e, finche' resta acceso,
    guarda quattro volte al secondo le connessioni TCP e le porte UDP del programma
    e del suo connettore (jabra-device-connector.exe). Confronta anche la cache DNS
    di Windows prima e dopo, per vedere se e' stato chiesto qualche nome.

    Non e' un'analisi del traffico pacchetto per pacchetto: un collegamento aperto e
    chiuso in meno di un quarto di secondo puo' sfuggire. Per quello serve una
    cattura vera, per esempio con pktmon.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File osserva-rete.ps1 -Argomenti "--solo-avvio 30"
#>

[CmdletBinding()]
param(
    [string] $Eseguibile,
    # Una stringa sola e non un elenco: con powershell -File un elenco arriva come
    # un'unica parola con le virgole.
    [string] $Argomenti = '--solo-avvio 30'
)

$ErrorActionPreference = 'Stop'

# Windows PowerShell 5.1 non sempre conosce la cartella dello script mentre legge i
# valori predefiniti dei parametri: la si ricava qui.
if ([string]::IsNullOrWhiteSpace($Eseguibile)) {
    # Accanto allo script nel pacchetto pronto per la postazione, nella cartella di
    # compilazione dentro il repository.
    $cartella = Split-Path -Parent $MyInvocation.MyCommand.Path
    $Eseguibile = Join-Path $cartella 'prova-jabra-sdk.exe'
    if (-not (Test-Path $Eseguibile)) {
        $Eseguibile = Join-Path $cartella 'bin\Release\net10.0-windows\prova-jabra-sdk.exe'
    }
}

if (-not (Test-Path $Eseguibile)) { throw "Eseguibile non trovato: $Eseguibile. Compila prima con: dotnet build -c Release" }

$dnsPrima = @(Get-DnsClientCache -ErrorAction SilentlyContinue | ForEach-Object { $_.Entry }) | Sort-Object -Unique

$processo = Start-Process -FilePath $Eseguibile -ArgumentList $Argomenti -PassThru -NoNewWindow
$visti = @{}
$pids = @{}

while (-not $processo.HasExited) {
    $pids[$processo.Id] = 'prova-jabra-sdk'
    Get-Process -Name 'jabra-device-connector' -ErrorAction SilentlyContinue | ForEach-Object { $pids[$_.Id] = 'jabra-device-connector' }

    foreach ($id in @($pids.Keys)) {
        Get-NetTCPConnection -OwningProcess $id -ErrorAction SilentlyContinue | ForEach-Object {
            $chiave = "TCP $($pids[$id]) $($_.LocalAddress):$($_.LocalPort) -> $($_.RemoteAddress):$($_.RemotePort) $($_.State)"
            if (-not $visti.ContainsKey($chiave)) { $visti[$chiave] = Get-Date; Write-Host "  [rete] $chiave" -ForegroundColor Yellow }
        }
        Get-NetUDPEndpoint -OwningProcess $id -ErrorAction SilentlyContinue | ForEach-Object {
            $chiave = "UDP $($pids[$id]) $($_.LocalAddress):$($_.LocalPort)"
            if (-not $visti.ContainsKey($chiave)) { $visti[$chiave] = Get-Date; Write-Host "  [rete] $chiave" -ForegroundColor Yellow }
        }
    }

    Start-Sleep -Milliseconds 250
}

$dnsDopo = @(Get-DnsClientCache -ErrorAction SilentlyContinue | ForEach-Object { $_.Entry }) | Sort-Object -Unique
$nuoviNomi = @($dnsDopo | Where-Object { $dnsPrima -notcontains $_ })

Write-Host ""
Write-Host "Processi osservati:"
$pids.GetEnumerator() | ForEach-Object { Write-Host ("  pid {0} {1}" -f $_.Key, $_.Value) }

Write-Host ""
if ($visti.Count -eq 0) {
    Write-Host "Nessuna connessione TCP e nessuna porta UDP aperta dal programma o dal connettore." -ForegroundColor Green
}
else {
    Write-Host "Collegamenti osservati:"
    $visti.Keys | Sort-Object | ForEach-Object { Write-Host "  $_" }
    $esterni = @($visti.Keys | Where-Object { $_ -like 'TCP*' -and $_ -notmatch '-> (127\.0\.0\.1|::1|0\.0\.0\.0|::):' })
    if ($esterni.Count -eq 0) { Write-Host "Nessun collegamento TCP verso altre macchine: solo locali." -ForegroundColor Green }
    else { Write-Host "Collegamenti TCP verso altre macchine: $($esterni.Count)" -ForegroundColor Red }
}

Write-Host ""
if ($nuoviNomi.Count -eq 0) {
    Write-Host "Cache DNS: nessun nome nuovo durante la prova." -ForegroundColor Green
}
else {
    Write-Host "Cache DNS: nomi comparsi durante la prova (anche di altri programmi accesi):"
    $nuoviNomi | ForEach-Object { Write-Host "  $_" }
}

Write-Host ""
Write-Host "Codice di uscita della prova: $($processo.ExitCode)"
