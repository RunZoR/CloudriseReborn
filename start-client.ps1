# Startet den installierten Client gegen den lokalen Prototyp-Server.
# Es wird keine Datei des Clients geaendert: Die Adresse steht nur in den
# Umgebungsvariablen dieses einen Prozesses.
param(
    [string]$Client = '',       # leer: der Ordner, den der Server gefunden hat
    [string]$Gate = '127.0.0.1:8001',
    [string]$Account = 'local',
    [string]$Ticket = 'local-prototype',    # von login.ps1, wenn der Server Passwörter verlangt
    [string]$ServerName = 'CloudriseReborn'  # steht im Spiel vor der Anmeldung
)
$ErrorActionPreference = 'Stop'
$known = Join-Path $PSScriptRoot 'data\client-path.txt'
if (-not $Client -and (Test-Path -LiteralPath $known)) { $Client = (Get-Content -LiteralPath $known -Raw -Encoding UTF8).Trim() }
if (-not $Client) { throw 'Spielordner unbekannt. Bitte start.cmd benutzen oder -Client "<Spielordner>" angeben.' }
$exe = Join-Path $Client 'bin64\gujianol.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "Client nicht gefunden: $exe" }
if ($Account -notmatch '^[A-Za-z0-9_-]+$') { throw 'Account darf nur Buchstaben, Ziffern, _ und - enthalten.' }

$old = @{}
$vars = @{
    # Gruppe:Zone:Servername:Kontotyp:Konto:Benutzernummer
    gj_uinfo  = "1:90:$($ServerName -replace '[:\p{Cc}]', ' '):local:${Account}:1"
    gj_gates  = $Gate
    gj_ticket = $Ticket
}
foreach ($k in $vars.Keys) {
    $old[$k] = [Environment]::GetEnvironmentVariable($k)
    [Environment]::SetEnvironmentVariable($k, $vars[$k])
}
try {
    # --fs ist dasselbe Argument, das auch Steam uebergibt (Name des Datenarchivs).
    $p = Start-Process -FilePath $exe -ArgumentList '--fs=data:_index:_index' -WorkingDirectory $Client -PassThru
    Write-Host "Client gestartet (PID $($p.Id)), Server $Gate"
}
finally {
    foreach ($k in $vars.Keys) { [Environment]::SetEnvironmentVariable($k, $old[$k]) }
}
