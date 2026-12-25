# Baut den Server, startet ihn in einem eigenen Fenster und danach das Spiel.
param(
    [string]$Client = '',       # Spielordner, falls er nicht von selbst gefunden wird
    [int]$Port = 0,             # 0: aus data\server.json, sonst 8001
    [Alias('ServerOnly')][switch]$NurServer,         # das Spiel nicht starten
    [switch]$Lan,               # andere Rechner im Heimnetz zulassen
    [Alias('Join')][string]$Server = '',             # Adresse eines anderen Rechners, auf dem der Server läuft
    [string]$Account = 'local', # Kontoname, für jeden Mitspieler ein anderer
    [Alias('Accounts')][switch]$Konten,              # auch ohne LAN Passwörter verlangen, mit -Lan immer
    [Alias('Register')][switch]$NeuesKonto,          # beim Server eines anderen ein Konto anlegen
    [string]$Fingerprint = '',  # Fingerabdruck, den der Betreiber des anderen Servers nennt
    [int]$LoginPort = 0         # Port der Anmeldung, sonst Port + 100
)
$ErrorActionPreference = 'Stop'
if ($Server) {
    if (-not $Port) { $Port = 8001 }
    if (-not $LoginPort) { $LoginPort = $Port + 100 }
    if ($Account -eq 'local') { Write-Host 'Bitte einen eigenen Kontonamen angeben: start.cmd -Server <Adresse> -Account <Name>' -ForegroundColor Red; exit 1 }
    $known = Join-Path $PSScriptRoot 'data\client-path.txt'
    if (-not $Client -and -not (Test-Path -LiteralPath $known)) { $Client = (Read-Host 'Bitte den Ordner "Swords of Legends Online" eingeben').Trim('"', ' ') }
    try { $login = & (Join-Path $PSScriptRoot 'login.ps1') -Server $Server -Port $LoginPort -Account $Account -Fingerprint $Fingerprint -NeuesKonto:$NeuesKonto }
    catch { Write-Host $_.Exception.Message -ForegroundColor Red; exit 1 }
    & (Join-Path $PSScriptRoot 'start-client.ps1') -Client $Client -Gate "${Server}:$Port" -Account $Account -Ticket $login.Ticket -ServerName $login.ServerName
    exit
}
$data = Join-Path $PSScriptRoot 'data'
$exe = Join-Path $PSScriptRoot 'server\bin\Release\net10.0\CloudriseReborn.exe'

function Stop-WithMessage([string]$Text) { Write-Host $Text -ForegroundColor Red; exit 1 }
function Get-ServerStatus { & (Join-Path $PSScriptRoot 'server-status.ps1') -Data $data }
$running = Get-ServerStatus
if ($running) {
    if ($Lan -and $running.Mode -ne 'lan') { Stop-WithMessage 'Der Server läuft lokal. Bitte vor dem Wechsel ins LAN den Server beenden.' }
    if ($Konten -and $running.Mode -eq 'local') { Stop-WithMessage 'Der Server läuft ohne Passwortpflicht. Bitte vor dem Wechsel den Server beenden.' }
    if (($Port -and $Port -ne $running.Port) -or ($LoginPort -and $LoginPort -ne $running.LoginPort)) { Stop-WithMessage 'Der laufende Server verwendet andere Ports.' }
    $state = $running
    Write-Host "Der Server läuft bereits (PID $($state.ProcessId))."
}
else {
    $sdk = if (Get-Command dotnet -ErrorAction SilentlyContinue) { dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 10 } }
    if (-not $sdk) { Stop-WithMessage 'Es fehlt das .NET 10 SDK: https://dotnet.microsoft.com/download/dotnet/10.0' }
    Write-Host 'Server wird gebaut ...'
    $build = dotnet build (Join-Path $PSScriptRoot 'server') -c Release -v q --nologo
    if ($LASTEXITCODE -ne 0) { $build | Out-Host; Stop-WithMessage 'Der Server ließ sich nicht bauen.' }
    $flags = @()
    if ($Lan) { $flags += '--lan' }
    if ($Konten) { $flags += '--accounts' }
    if ($Port) { $flags += '--port', $Port }
    if ($LoginPort) { $flags += '--login-port', $LoginPort }
    $info = & $exe --start-info --data $data @flags
    if ($LASTEXITCODE -ne 0) { Stop-WithMessage 'Bitte data\server.json und die Ports prüfen.' }
    $state = $info | ConvertFrom-Json
}
if ($state.Mode -notin 'local','accounts','lan') { Stop-WithMessage 'Der Server hat keinen gültigen Betriebsmodus gemeldet.' }
$Lan = $state.Mode -eq 'lan'
$Konten = $state.Mode -ne 'local'
$Port = $state.Port
$LoginPort = $state.LoginPort
$own = $state.Address
$serverName = $state.ServerName
Write-Host "Betriebsart des Servers: $($state.Mode)"

$ErrorActionPreference = 'Continue'       # sonst bricht PowerShell 5 bei jeder Fehlerausgabe des Servers ab
if (-not $Client) {
    & $exe --find-client --data $data 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) { $Client = (Read-Host 'Spielordner nicht gefunden. Bitte den Ordner "Swords of Legends Online" eingeben').Trim('"', ' ') }
}
$find = @('--find-client', '--data', $data)
if ($Client) { $find += '--client', $Client }
& $exe @find 2>$null | Out-Null
if ($LASTEXITCODE -ne 0) { Stop-WithMessage 'In diesem Ordner liegt kein Spiel (bin64\gujianol.exe fehlt). Aufruf: start.cmd -Client "<Spielordner>"' }
$ErrorActionPreference = 'Stop'
$folder = (Get-Content -LiteralPath (Join-Path $data 'client-path.txt') -Raw -Encoding UTF8).Trim()
Write-Host "Spiel: $folder"

if ($Konten) {
    & $exe --has-password $Account --data $data
    if ($LASTEXITCODE -eq 3) {
        Write-Host "Das Konto $Account bekommt jetzt ein Passwort und wird Verwalter dieses Servers."
        & $exe --set-password $Account --admin --data $data
        if ($LASTEXITCODE -ne 0) { exit 1 }
    }
    elseif ($LASTEXITCODE -ne 0) { Stop-WithMessage 'Die Konten lassen sich nicht lesen.' }
    $Fingerprint = (& $exe --fingerprint --data $data | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $Fingerprint -notmatch '^[0-9A-F]{64}$') { Stop-WithMessage 'Der Fingerabdruck des Servers fehlt.' }
}

if (-not $running) {
    $process = Start-Process $exe -ArgumentList "--data `"$data`" --port $Port --login-port $LoginPort$(if ($Lan) { ' --lan' })$(if ($Konten) { ' --accounts' })" -WorkingDirectory $PSScriptRoot -PassThru
    $until = (Get-Date).AddSeconds(60)      # der erste Start liest die Spieldaten
    while (-not ($ready = Get-ServerStatus)) {
        if ($process.HasExited -or (Get-Date) -gt $until) { Stop-WithMessage "Der Server ist nicht gestartet. Mehr dazu steht in $data\server.log" }
        Start-Sleep -Milliseconds 300
    }
    if ($ready.ProcessId -ne $process.Id -or $ready.Mode -ne $state.Mode -or $ready.Address -ne $own -or $ready.Port -ne $Port -or $ready.LoginPort -ne $LoginPort) {
        Stop-WithMessage 'Der Server meldet andere Starteinstellungen. Bitte den laufenden Server prüfen.'
    }
}
Write-Host "Server bereit auf ${own}:$Port"
if ($Lan) {
    $ips = Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -match '^(10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.)' } | ForEach-Object IPAddress
    if ($own -ne '127.0.0.1') { $ips = $own }
    Write-Host 'Mitspieler im selben Netz starten auf ihrem Rechner:'
    foreach ($ip in $ips) { Write-Host "  start.cmd -Server $ip$(if ($Port -ne 8001) { " -Port $Port" })$(if ($LoginPort -ne $Port + 100) { " -LoginPort $LoginPort" }) -Account <Name> -NeuesKonto -Fingerprint $Fingerprint" }
    Write-Host 'Beim zweiten Mal genügt der Befehl ohne -NeuesKonto und -Fingerprint.'
    Write-Host 'Fragt Windows nach der Firewall, nur "Private Netzwerke" erlauben. Die Ports nicht im Router freigeben.'
}
if (-not $NurServer) {
    $extra = @{ ServerName = $serverName }
    if ($Konten) {
        try { $extra.Ticket = (& (Join-Path $PSScriptRoot 'login.ps1') -Server $own -Port $LoginPort -Account $Account -Fingerprint $Fingerprint).Ticket }
        catch { Stop-WithMessage $_.Exception.Message }
    }
    & (Join-Path $PSScriptRoot 'start-client.ps1') -Client $folder -Gate "${own}:$Port" -Account $Account @extra
}
