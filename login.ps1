# Meldet ein Konto beim Server an und gibt Ticket und Servernamen für den Spielstart zurück.
# Das Passwort geht nur verschlüsselt (TLS) an den Server und wird hier nicht gespeichert.
param(
    [Parameter(Mandatory)][string]$Server,      # Adresse des Servers
    [Parameter(Mandatory)][int]$Port,           # Port der Anmeldung, nicht des Spiels
    [Parameter(Mandatory)][string]$Account,
    [string]$Fingerprint = '',                  # Fingerabdruck, den der Betreiber nennt
    [switch]$NeuesKonto,
    [securestring]$Password                     # leer: wird abgefragt
)
$ErrorActionPreference = 'Stop'
$texts = @{
    invalid  = 'The server does not understand the request. Do both sides have the same version?'
    name     = 'The account name needs 2 to 32 characters: letters, digits, _ and -'
    password = 'The password needs 8 to 128 characters.'
    wait     = 'Too many attempts. Please wait a few minutes.'
    taken    = 'This account name is already taken. Please choose another one.'
    closed   = 'This server does not accept new accounts. Please ask the host.'
    banned   = 'This account is banned. Please ask the host.'
    wrong    = 'Wrong account name or password. No account yet? Tick "Register a new player account" in the launcher or use start.cmd with -Register.'
}
$knownFile = Join-Path $PSScriptRoot 'data\known-servers.json'
$known = @{}
if (Test-Path -LiteralPath $knownFile) { (Get-Content -LiteralPath $knownFile -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $known[$_.Name] = $_.Value } }
$place = "${Server}:$Port".ToLowerInvariant()
$Fingerprint = ($Fingerprint -replace '[^0-9A-Fa-f]', '').ToUpperInvariant()

$tcp = New-Object Net.Sockets.TcpClient
$tls = $null
$plain = $null
try {
    try { if (-not $tcp.ConnectAsync($Server, $Port).Wait(5000)) { throw 'Timed out' } }
    catch { throw "The login at $place does not answer. Is the server running?" }
    $tcp.ReceiveTimeout = 15000; $tcp.SendTimeout = 15000
    # Der Server hat ein eigenes Zertifikat. Ob es das richtige ist, zeigt der Fingerabdruck, und zwar bevor das Passwort gesendet wird.
    $tls = New-Object Net.Security.SslStream($tcp.GetStream(), $false, [Net.Security.RemoteCertificateValidationCallback] { $true })
    $tls.AuthenticateAsClient('CloudriseReborn', $null, [Security.Authentication.SslProtocols]::Tls12, $false)
    $sha = [Security.Cryptography.SHA256]::Create()
    $seen = -join ($sha.ComputeHash($tls.RemoteCertificate.GetRawCertData()) | ForEach-Object { $_.ToString('X2') })
    if ($Fingerprint) {
        if ($seen -ne $Fingerprint) { throw "The fingerprint does not match. This is not the expected server, no password was sent.`nExpected: $Fingerprint`nReceived: $seen" }
    }
    elseif ($known.ContainsKey($place)) {
        if ($seen -ne $known[$place]) { throw "The server at $place has a different fingerprint than last time. No password was sent.`nAsk the host. If it really changed, use the new invitation or -Fingerprint." }
    }
    else {
        Write-Host "New server $place. Its fingerprint is:`n  $seen"
        # Ohne Konsole (Startfenster) kann niemand antworten.
        try { $answer = Read-Host 'Is it the same as the one from the host? (y/n)' }
        catch { throw "New server $place. Paste the invitation from the host or enter the fingerprint. No password was sent." }
        if ($answer -notmatch '^[jJyY]') { throw 'Cancelled, no password was sent.' }
    }
    if ($known[$place] -ne $seen) {
        $known[$place] = $seen
        New-Item -ItemType Directory -Force (Split-Path $knownFile) | Out-Null
        $known | ConvertTo-Json | Set-Content -LiteralPath $knownFile -Encoding UTF8
    }

    if (-not $Password) {
        $tcp.Close()       # der Server wartet nicht, bis jemand getippt hat
        $Password = Read-Host "Password for $Account" -AsSecureString
        if ($NeuesKonto) {
            $again = Read-Host 'Once more' -AsSecureString
            if ((New-Object Net.NetworkCredential('', $again)).Password -cne (New-Object Net.NetworkCredential('', $Password)).Password) { throw 'The two entries are different.' }
        }
        return & $PSCommandPath -Server $Server -Port $Port -Account $Account -Fingerprint $seen -NeuesKonto:$NeuesKonto -Password $Password
    }

    $plain = (New-Object Net.NetworkCredential('', $Password)).Password
    $line = @{ op = $(if ($NeuesKonto) { 'register' } else { 'login' }); account = $Account; password = $plain } | ConvertTo-Json -Compress
    $bytes = [Text.Encoding]::UTF8.GetBytes($line + "`n")
    $tls.Write($bytes, 0, $bytes.Length)
    $tls.Flush()
    $reply = (New-Object IO.StreamReader($tls, [Text.Encoding]::UTF8)).ReadLine() | ConvertFrom-Json
    if (-not $reply.ok) { throw $(if ($texts[[string]$reply.error]) { $texts[[string]$reply.error] } else { 'The server refused the login.' }) }
    # Tls: Der Server nimmt auch das Spiel nur verschlüsselt an, siehe tunnel.ps1.
    [pscustomobject]@{ Ticket = [string]$reply.ticket; ServerName = [string]$reply.server; Tls = [bool]$reply.tls; Fingerprint = $seen }
}
finally {
    $plain = $null
    if ($tls) { $tls.Dispose() }
    $tcp.Close()
}
