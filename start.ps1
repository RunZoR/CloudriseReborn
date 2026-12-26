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
if ($Lan -and $Internet) { Stop-WithMessage 'Bitte entweder -Lan oder -Internet angeben.' }

# Wohin sich das Spiel verbindet. Verlangt der Server TLS, geht es über tunnel.ps1 auf diesem PC.
function Get-Gate($Login, [string]$Address, [int]$GamePort) {
    if (-not $Login.Tls) { return "${Address}:$GamePort" }
    if ($Address -notmatch '\A[A-Za-z0-9.-]+\z' -or $Login.Fingerprint -notmatch '\A[0-9A-F]{64}\z') { throw 'Adresse oder Fingerabdruck des Servers sind ungültig.' }
    $free = New-Object Net.Sockets.TcpListener([Net.IPAddress]::Loopback, 0)
    $free.Start(); $local = $free.LocalEndpoint.Port; $free.Stop()
    $name = 'Local\Cloudrise-' + [guid]::NewGuid().ToString('N')
    $ready = New-Object Threading.EventWaitHandle($false, [Threading.EventResetMode]::ManualReset, $name)
    try {
        $tunnel = Start-Process powershell.exe -WindowStyle Minimized -PassThru -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $PSScriptRoot 'tunnel.ps1')`" -Server $Address -Port $GamePort -Fingerprint $($Login.Fingerprint) -LocalPort $local -Ready $name"
        for ($i = 0; -not $ready.WaitOne(500); $i++) { if ($tunnel.HasExited -or $i -gt 60) { throw 'Die sichere Verbindung (tunnel.ps1) ist nicht gestartet.' } }
    }
    finally { $ready.Dispose() }
    Write-Host 'Die sichere Verbindung läuft in einem eigenen, minimierten Fenster. Bitte offen lassen.'
    return "127.0.0.1:$local"
}
if ($Password) { $secret.Password = $Password }
if ($Server) {
    if (-not $Port) { $Port = 8001 }
    if (-not $LoginPort) { $LoginPort = $Port + 100 }
    if ($Account -eq 'local') { Stop-WithMessage 'Bitte einen eigenen Kontonamen angeben: start.cmd -Server <Adresse> -Account <Name>' }
    $known = Join-Path $PSScriptRoot 'data\client-path.txt'
    if (-not $Client -and -not (Test-Path -LiteralPath $known)) {
        if ($Fenster) { throw 'Bitte den Spielordner wählen.' }
        $Client = (Read-Host 'Bitte den Ordner "Swords of Legends Online" eingeben').Trim('"', ' ')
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
    if ($Lan -and $running.Mode -ne 'lan') { Stop-WithMessage 'Der Server läuft in einer anderen Betriebsart. Bitte vor dem Wechsel ins LAN den Server beenden.' }
    if ($Internet -and $running.Mode -ne 'internet') { Stop-WithMessage 'Der Server läuft in einer anderen Betriebsart. Bitte vor dem Wechsel ins Internet den Server beenden.' }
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
    if ($LASTEXITCODE -ne 0) {
        if ($Fenster) { throw "Der Server ließ sich nicht bauen. Mehr dazu zeigt start.cmd.`n$($build | Select-Object -Last 3 | Out-String)" }
        $build | Out-Host; Stop-WithMessage 'Der Server ließ sich nicht bauen.'
    }
    $flags = @()
    if ($Lan) { $flags += '--lan' }
    if ($Internet) { $flags += '--internet' }
    if ($Konten) { $flags += '--accounts' }
    if ($Port) { $flags += '--port', $Port }
    if ($LoginPort) { $flags += '--login-port', $LoginPort }
    $info = & $exe --start-info --data $data @flags
    if ($LASTEXITCODE -ne 0) { Stop-WithMessage 'Bitte data\server.json und die Ports prüfen.' }
    $state = $info | ConvertFrom-Json
}
if ($state.Mode -notin 'local','accounts','lan','internet') { Stop-WithMessage 'Der Server hat keinen gültigen Betriebsmodus gemeldet.' }
$Lan = $state.Mode -eq 'lan'
$Internet = $state.Mode -eq 'internet'
$Konten = $state.Mode -ne 'local'
$Port = $state.Port
$LoginPort = $state.LoginPort
$own = $state.Address
$serverName = $state.ServerName
Write-Host "Betriebsart des Servers: $($state.Mode)"

$ErrorActionPreference = 'Continue'       # sonst bricht PowerShell 5 bei jeder Fehlerausgabe des Servers ab
if (-not $Client) {
    & $exe --find-client --data $data 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) {
        if ($Fenster) { throw 'Spielordner nicht gefunden. Bitte den Ordner "Swords of Legends Online" wählen.' }
        $Client = (Read-Host 'Spielordner nicht gefunden. Bitte den Ordner "Swords of Legends Online" eingeben').Trim('"', ' ')
    }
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
        if ($Fenster) {
            if (-not $NeuesKonto) { throw "Das Konto $Account hat noch kein Passwort. Setze den Haken bei 'Neues Verwalterkonto auf diesem PC anlegen'." }
            # Windows PowerShell 5 gibt sonst nur ASCII an Programme weiter, Umlaute gingen verloren.
            $OutputEncoding = New-Object Text.UTF8Encoding($false)
            (New-Object Net.NetworkCredential('', $Password)).Password | & $exe --create-admin $Account --data $data | Out-Null
            if ($LASTEXITCODE -ne 0) { throw "Das Konto $Account ließ sich nicht anlegen." }
        }
        else {
        Write-Host "Das Konto $Account bekommt jetzt ein Passwort und wird Verwalter dieses Servers."
        & $exe --set-password $Account --admin --data $data
        if ($LASTEXITCODE -ne 0) { exit 1 }
        }
    }
    elseif ($LASTEXITCODE -ne 0) { Stop-WithMessage 'Die Konten lassen sich nicht lesen.' }
    elseif ($Fenster -and $NeuesKonto) { throw "Das Konto $Account gibt es schon. Entferne den Haken bei 'Neues Verwalterkonto auf diesem PC anlegen'." }
    $Fingerprint = (& $exe --fingerprint --data $data | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $Fingerprint -notmatch '^[0-9A-F]{64}$') { Stop-WithMessage 'Der Fingerabdruck des Servers fehlt.' }
}

if (-not $running) {
    $process = Start-Process $exe -ArgumentList "--data `"$data`" --port $Port --login-port $LoginPort$(if ($Lan) { ' --lan' })$(if ($Internet) { ' --internet' })$(if ($Konten) { ' --accounts' })" -WorkingDirectory $PSScriptRoot -PassThru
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
    # Zuerst die Adresse des Anschlusses, an dem der Router hängt. Andere gehören oft zu virtuellen Netzen.
    $main = Get-NetIPConfiguration -ErrorAction SilentlyContinue | Where-Object IPv4DefaultGateway | ForEach-Object { $_.IPv4Address.IPAddress }
    $ips = @($ips | Where-Object { $_ -in $main }) + @($ips | Where-Object { $_ -notin $main })
    if ($own -ne '127.0.0.1') { $ips = @($own) }
    $codes = @($ips | ForEach-Object { "cloudrise:${_}:${Port}:${LoginPort}:$Fingerprint" })
    if ($codes) { Write-Host "Einladung für das Startfenster (launcher.cmd):`n  $($codes[0])" }
    Write-Host 'Mitspieler im selben Netz starten auf ihrem Rechner:'
    $commands = foreach ($ip in $ips) { "start.cmd -Server $ip$(if ($Port -ne 8001) { " -Port $Port" })$(if ($LoginPort -ne $Port + 100) { " -LoginPort $LoginPort" }) -Account <Name> -NeuesKonto -Fingerprint $Fingerprint" }
    foreach ($command in $commands) { Write-Host "  $command" }
    # Das Startfenster zeigt die Einladung zum Kopieren.
    if ($Fenster) {
        $hint = 'Mitspieler im selben Netz fügen sie in ihrem Startfenster unter „Beitreten“ ein. Fragt Windows nach der Firewall, nur private Netzwerke erlauben.'
        if ($ips.Count -gt 1) { $hint += " Klappt die Adresse $($ips[0]) nicht, sollen sie eine von diesen eintragen: $($ips[1..($ips.Count - 1)] -join ', ')" }
        [pscustomobject]@{ Invite = "$($codes | Select-Object -First 1)"; Hint = $hint }
    }
    Write-Host 'Beim zweiten Mal genügt der Befehl ohne -NeuesKonto und -Fingerprint.'
    Write-Host 'Fragt Windows nach der Firewall, nur "Private Netzwerke" erlauben. Die Ports nicht im Router freigeben.'
}
if ($Internet) {
    $command = "start.cmd -Server <Adresse>$(if ($Port -ne 8001) { " -Port $Port" })$(if ($LoginPort -ne $Port + 100) { " -LoginPort $LoginPort" }) -Account <Name> -NeuesKonto -Fingerprint $Fingerprint"
    Write-Host 'INTERNET-BETRIEB. An Router und Firewall ändert dieses Skript nichts. Anleitung: docs\HOSTING.de.md' -ForegroundColor Yellow
    Write-Host "Freizugeben sind TCP $Port (Spiel) und TCP $LoginPort (Anmeldung). Mitspieler starten auf ihrem Rechner:"
    Write-Host "  $command"
    $code = "cloudrise:<Adresse>:${Port}:${LoginPort}:$Fingerprint"
    Write-Host "Einladung für das Startfenster (launcher.cmd), <Adresse> durch deine Internetadresse ersetzen:`n  $code"
    if ($Fenster) { [pscustomobject]@{ Invite = $code; Hint = "Damit jemand von außen hereinkommt, müssen TCP $Port und TCP $LoginPort in Router und Firewall frei sein. Steht <Adresse> in der Einladung, ersetze es durch deine Internetadresse." } }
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
