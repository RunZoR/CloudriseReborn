# Baut den Server, startet ihn in einem eigenen Fenster und danach das Spiel.
param(
    [string]$Client = '',       # Spielordner, falls er nicht von selbst gefunden wird
    [int]$Port = 0,             # 0: aus data\server.json, sonst 8001
    [Alias('ServerOnly')][switch]$NurServer,         # das Spiel nicht starten
    [switch]$Lan,               # andere Rechner im Heimnetz zulassen
    [switch]$Internet,          # jeden aus dem Internet zulassen, vorher docs\HOSTING.de.md lesen
    [Alias('Join')][string]$Server = '',             # Adresse eines anderen Rechners, auf dem der Server läuft
    [string]$Account = 'local', # Kontoname, für jeden Mitspieler ein anderer
    [Alias('Accounts')][switch]$Konten,              # auch ohne LAN Passwörter verlangen, mit -Lan immer
    [Alias('Register')][switch]$NeuesKonto,          # beim Server eines anderen ein Konto anlegen
    [string]$Fingerprint = '',  # Fingerabdruck, den der Betreiber des anderen Servers nennt
    [int]$LoginPort = 0,        # Port der Anmeldung, sonst Port + 100
    [switch]$Fenster,           # vom Startfenster aufgerufen: nichts abfragen, Fehler zurückgeben
    [securestring]$Password     # vom Startfenster, sonst wird abgefragt
)
$ErrorActionPreference = 'Stop'
# Im Fenster sieht niemand die Konsole: Fehler gehen als Ausnahme zurück.
function Stop-WithMessage([string]$Text) {
    if ($Fenster) { throw $Text }
    Write-Host $Text -ForegroundColor Red; exit 1
}
# Das Passwort geht nur an die Anmeldung weiter, wenn eines da ist.
$secret = @{}
if ($Lan -and $Internet) { Stop-WithMessage 'Please use either -Lan or -Internet.' }

# Wohin sich das Spiel verbindet. Verlangt der Server TLS, geht es über tunnel.ps1 auf diesem PC.
function Get-Gate($Login, [string]$Address, [int]$GamePort) {
    if (-not $Login.Tls) { return "${Address}:$GamePort" }
    if ($Address -notmatch '\A[A-Za-z0-9.-]+\z' -or $Login.Fingerprint -notmatch '\A[0-9A-F]{64}\z') { throw 'The address or fingerprint of the server is not valid.' }
    $free = New-Object Net.Sockets.TcpListener([Net.IPAddress]::Loopback, 0)
    $free.Start(); $local = $free.LocalEndpoint.Port; $free.Stop()
    $name = 'Local\Cloudrise-' + [guid]::NewGuid().ToString('N')
    $ready = New-Object Threading.EventWaitHandle($false, [Threading.EventResetMode]::ManualReset, $name)
    try {
        $tunnel = Start-Process powershell.exe -WindowStyle Minimized -PassThru -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $PSScriptRoot 'tunnel.ps1')`" -Server $Address -Port $GamePort -Fingerprint $($Login.Fingerprint) -LocalPort $local -Ready $name"
        for ($i = 0; -not $ready.WaitOne(500); $i++) { if ($tunnel.HasExited -or $i -gt 60) { throw 'The secure connection (tunnel.ps1) did not start.' } }
    }
    finally { $ready.Dispose() }
    Write-Host 'The secure connection runs in its own minimized window. Please leave it open.'
    return "127.0.0.1:$local"
}
if ($Password) { $secret.Password = $Password }
if ($Server) {
    if (-not $Port) { $Port = 8001 }
    if (-not $LoginPort) { $LoginPort = $Port + 100 }
    if ($Account -eq 'local') { Stop-WithMessage 'Please give an account name of your own: start.cmd -Server <address> -Account <name>' }
    $known = Join-Path $PSScriptRoot 'data\client-path.txt'
    if (-not $Client -and -not (Test-Path -LiteralPath $known)) {
        if ($Fenster) { throw 'Please choose the game folder.' }
        $Client = (Read-Host 'Please enter the folder "Swords of Legends Online"').Trim('"', ' ')
    }
    try { $login = & (Join-Path $PSScriptRoot 'login.ps1') -Server $Server -Port $LoginPort -Account $Account -Fingerprint $Fingerprint -NeuesKonto:$NeuesKonto @secret
        $gate = Get-Gate $login $Server $Port }
    catch { Stop-WithMessage $_.Exception.Message }
    & (Join-Path $PSScriptRoot 'start-client.ps1') -Client $Client -Gate $gate -Account $Account -Ticket $login.Ticket -ServerName $login.ServerName
    if ($Fenster) { 'StartOK' }
    exit
}
$data = Join-Path $PSScriptRoot 'data'
$exe = Join-Path $PSScriptRoot 'server\bin\Release\net10.0\CloudriseReborn.exe'

function Get-ServerStatus { & (Join-Path $PSScriptRoot 'server-status.ps1') -Data $data }
$running = Get-ServerStatus
if ($running) {
    if ($Lan -and $running.Mode -ne 'lan') { Stop-WithMessage 'The server is running in another mode. Please stop it before you open a LAN game.' }
    if ($Internet -and $running.Mode -ne 'internet') { Stop-WithMessage 'The server is running in another mode. Please stop it before you open an internet game.' }
    if ($Konten -and $running.Mode -eq 'local') { Stop-WithMessage 'The server is running without passwords. Please stop it before you change that.' }
    if (($Port -and $Port -ne $running.Port) -or ($LoginPort -and $LoginPort -ne $running.LoginPort)) { Stop-WithMessage 'The running server uses other ports.' }
    $state = $running
    Write-Host "The server is already running (PID $($state.ProcessId))."
    if ($running.NewerSources) {
        Write-Warning 'Server code has changed. Reusing the old server. To update, press Ctrl+C in the server window and start again. This disconnects all players.'
    }
}
else {
    # A download from the releases brings the finished server and no sources, so there is nothing to build.
    if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'server\CloudriseReborn.csproj')) {
        $sdk = if (Get-Command dotnet -ErrorAction SilentlyContinue) { dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 10 } }
        if (-not $sdk) { Stop-WithMessage 'The .NET 10 SDK is missing: https://dotnet.microsoft.com/download/dotnet/10.0' }
        Write-Host 'Building the server ...'
        $build = dotnet build (Join-Path $PSScriptRoot 'server') -c Release -v q --nologo
        if ($LASTEXITCODE -ne 0) {
            if ($Fenster) { throw "The server could not be built. Run start.cmd for details.`n$($build | Select-Object -Last 3 | Out-String)" }
            $build | Out-Host; Stop-WithMessage 'The server could not be built.'
        }
    }
    elseif (-not (Test-Path -LiteralPath $exe)) { Stop-WithMessage 'The server is missing. Please unpack the whole download again.' }
    $flags = @()
    if ($Lan) { $flags += '--lan' }
    if ($Internet) { $flags += '--internet' }
    if ($Konten) { $flags += '--accounts' }
    if ($Port) { $flags += '--port', $Port }
    if ($LoginPort) { $flags += '--login-port', $LoginPort }
    $info = & $exe --start-info --data $data @flags
    if ($LASTEXITCODE -ne 0) { Stop-WithMessage 'Please check data\server.json and the ports.' }
    $state = $info | ConvertFrom-Json
}
if ($state.Mode -notin 'local','accounts','lan','internet') { Stop-WithMessage 'The server did not report a valid mode.' }
$Lan = $state.Mode -eq 'lan'
$Internet = $state.Mode -eq 'internet'
$Konten = $state.Mode -ne 'local'
$Port = $state.Port
$LoginPort = $state.LoginPort
$own = $state.Address
$serverName = $state.ServerName
Write-Host "Server mode: $($state.Mode)"

$ErrorActionPreference = 'Continue'       # sonst bricht PowerShell 5 bei jeder Fehlerausgabe des Servers ab
if (-not $Client) {
    & $exe --find-client --data $data 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) {
        if ($Fenster) { throw 'Game folder not found. Please choose the folder "Swords of Legends Online".' }
        $Client = (Read-Host 'Game folder not found. Please enter the folder "Swords of Legends Online"').Trim('"', ' ')
    }
}
$find = @('--find-client', '--data', $data)
if ($Client) { $find += '--client', $Client }
& $exe @find 2>$null | Out-Null
if ($LASTEXITCODE -ne 0) { Stop-WithMessage 'There is no game in this folder (bin64\gujianol.exe is missing). Use: start.cmd -Client "<game folder>"' }
$ErrorActionPreference = 'Stop'
$folder = (Get-Content -LiteralPath (Join-Path $data 'client-path.txt') -Raw -Encoding UTF8).Trim()
Write-Host "Game: $folder"

if ($Konten) {
    & $exe --has-password $Account --data $data
    if ($LASTEXITCODE -eq 3) {
        if ($Fenster) {
            if (-not $NeuesKonto) { throw "The account $Account has no password yet. Tick 'Create a new admin account on this PC'." }
            # Windows PowerShell 5 gibt sonst nur ASCII an Programme weiter, Umlaute gingen verloren.
            $OutputEncoding = New-Object Text.UTF8Encoding($false)
            (New-Object Net.NetworkCredential('', $Password)).Password | & $exe --create-admin $Account --data $data | Out-Null
            if ($LASTEXITCODE -ne 0) { throw "The account $Account could not be created." }
        }
        else {
        Write-Host "The account $Account now gets a password and becomes an admin of this server."
        & $exe --set-password $Account --admin --data $data
        if ($LASTEXITCODE -ne 0) { exit 1 }
        }
    }
    elseif ($LASTEXITCODE -ne 0) { Stop-WithMessage 'The accounts cannot be read.' }
    elseif ($Fenster -and $NeuesKonto) { throw "The account $Account already exists. Untick 'Create a new admin account on this PC'." }
    $Fingerprint = (& $exe --fingerprint --data $data | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $Fingerprint -notmatch '^[0-9A-F]{64}$') { Stop-WithMessage 'The fingerprint of the server is missing.' }
}

if (-not $running) {
    $process = Start-Process $exe -ArgumentList "--data `"$data`" --port $Port --login-port $LoginPort$(if ($Lan) { ' --lan' })$(if ($Internet) { ' --internet' })$(if ($Konten) { ' --accounts' })" -WorkingDirectory $PSScriptRoot -PassThru
    $until = (Get-Date).AddSeconds(300)     # der erste Start liest die Spieldaten, das dauert auf manchen Rechnern Minuten
    while (-not ($ready = Get-ServerStatus)) {
        if ($process.HasExited -or (Get-Date) -gt $until) { Stop-WithMessage "The server did not start. See $data\server.log for details" }
        Start-Sleep -Milliseconds 300
    }
    if ($ready.ProcessId -ne $process.Id -or $ready.Mode -ne $state.Mode -or $ready.Address -ne $own -or $ready.Port -ne $Port -or $ready.LoginPort -ne $LoginPort) {
        Stop-WithMessage 'The server reports other start settings. Please check the running server.'
    }
}
Write-Host "Server ready on ${own}:$Port"
if ($Lan) {
    $ips = Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -match '^(10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.)' } | ForEach-Object IPAddress
    # Zuerst die Adresse des Anschlusses, an dem der Router hängt. Andere gehören oft zu virtuellen Netzen.
    $main = Get-NetIPConfiguration -ErrorAction SilentlyContinue | Where-Object IPv4DefaultGateway | ForEach-Object { $_.IPv4Address.IPAddress }
    $ips = @($ips | Where-Object { $_ -in $main }) + @($ips | Where-Object { $_ -notin $main })
    if ($own -ne '127.0.0.1') { $ips = @($own) }
    $codes = @($ips | ForEach-Object { "cloudrise:${_}:${Port}:${LoginPort}:$Fingerprint" })
    if ($codes) { Write-Host "Invitation for the launcher (launcher.cmd):`n  $($codes[0])" }
    Write-Host 'Players in the same network run this on their computer:'
    $commands = foreach ($ip in $ips) { "start.cmd -Server $ip$(if ($Port -ne 8001) { " -Port $Port" })$(if ($LoginPort -ne $Port + 100) { " -LoginPort $LoginPort" }) -Account <name> -Register -Fingerprint $Fingerprint" }
    foreach ($command in $commands) { Write-Host "  $command" }
    # Das Startfenster zeigt die Einladung zum Kopieren.
    if ($Fenster) {
        $hint = 'Players in the same network paste it in their launcher under "Join". If Windows asks about the firewall, allow private networks only.'
        if ($ips.Count -gt 1) { $hint += " If the address $($ips[0]) does not work, they can enter one of these instead: $($ips[1..($ips.Count - 1)] -join ', ')" }
        [pscustomobject]@{ Invite = "$($codes | Select-Object -First 1)"; Hint = $hint }
    }
    Write-Host 'From the second time on, leave out -Register and -Fingerprint.'
    Write-Host 'If Windows asks about the firewall, allow "private networks" only. Do not open the ports in your router.'
}
if ($Internet) {
    $command = "start.cmd -Server <address>$(if ($Port -ne 8001) { " -Port $Port" })$(if ($LoginPort -ne $Port + 100) { " -LoginPort $LoginPort" }) -Account <name> -Register -Fingerprint $Fingerprint"
    Write-Host 'INTERNET MODE. This script changes nothing in your router or firewall. Guide: docs\HOSTING.md' -ForegroundColor Yellow
    Write-Host "Open TCP $Port (game) and TCP $LoginPort (login). Players run this on their computer:"
    Write-Host "  $command"
    $code = "cloudrise:<address>:${Port}:${LoginPort}:$Fingerprint"
    Write-Host "Invitation for the launcher (launcher.cmd), replace <address> with your internet address:`n  $code"
    if ($Fenster) { [pscustomobject]@{ Invite = $code; Hint = "For players to get in from outside, TCP $Port and TCP $LoginPort must be open in your router and firewall. If the invitation says <address>, replace it with your internet address." } }
}
if (-not $NurServer) {
    $extra = @{ ServerName = $serverName }
    $gate = "${own}:$Port"
    if ($Konten) {
        try {
            $login = & (Join-Path $PSScriptRoot 'login.ps1') -Server $own -Port $LoginPort -Account $Account -Fingerprint $Fingerprint @secret
            $extra.Ticket = $login.Ticket
            $gate = Get-Gate $login $own $Port
        }
        catch { Stop-WithMessage $_.Exception.Message }
    }
    & (Join-Path $PSScriptRoot 'start-client.ps1') -Client $folder -Gate $gate -Account $Account @extra
}
if ($Fenster) { 'StartOK' }
