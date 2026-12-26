# Meldet ein Konto beim Server an und gibt Ticket und Servernamen für den Spielstart zurück.
# Das Passwort geht nur verschlüsselt (TLS) an den Server und wird nirgends gespeichert.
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
    invalid  = 'Der Server versteht die Anfrage nicht. Haben beide dieselbe Version?'
    name     = 'Der Kontoname darf 2 bis 32 Zeichen haben: Buchstaben, Ziffern, _ und -'
    password = 'Das Passwort muss 8 bis 128 Zeichen haben.'
    wait     = 'Zu viele Versuche. Bitte einige Minuten warten.'
    taken    = 'Diesen Kontonamen gibt es schon. Bitte einen anderen wählen.'
    closed   = 'Dieser Server lässt keine neuen Konten zu. Bitte den Betreiber fragen.'
    banned   = 'Dieses Konto ist gesperrt. Bitte den Betreiber fragen.'
    wrong    = 'Kontoname oder Passwort ist falsch. Ein neues Konto anlegen: start.cmd mit -NeuesKonto'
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
    try { if (-not $tcp.ConnectAsync($Server, $Port).Wait(5000)) { throw 'Zeit abgelaufen' } }
    catch { throw "Die Anmeldung auf $place antwortet nicht. Läuft der Server?" }
    $tcp.ReceiveTimeout = 15000; $tcp.SendTimeout = 15000
    # Der Server hat ein eigenes Zertifikat. Ob es das richtige ist, zeigt der Fingerabdruck, und zwar bevor das Passwort gesendet wird.
    $tls = New-Object Net.Security.SslStream($tcp.GetStream(), $false, [Net.Security.RemoteCertificateValidationCallback] { $true })
    $tls.AuthenticateAsClient('CloudriseReborn', $null, [Security.Authentication.SslProtocols]::Tls12, $false)
    $sha = [Security.Cryptography.SHA256]::Create()
    $seen = -join ($sha.ComputeHash($tls.RemoteCertificate.GetRawCertData()) | ForEach-Object { $_.ToString('X2') })
    if ($Fingerprint) {
        if ($seen -ne $Fingerprint) { throw "Der Fingerabdruck stimmt nicht. Das ist nicht der erwartete Server, es wurde kein Passwort gesendet.`nErwartet: $Fingerprint`nErhalten: $seen" }
    }
    elseif ($known.ContainsKey($place)) {
        if ($seen -ne $known[$place]) { throw "Der Server auf $place hat einen anderen Fingerabdruck als beim letzten Mal. Es wurde kein Passwort gesendet.`nBitte den Betreiber fragen und den neuen mit -Fingerprint angeben." }
    }
    else {
        Write-Host "Neuer Server $place. Sein Fingerabdruck ist:`n  $seen"
        # Ohne Konsole (Startfenster) kann niemand antworten.
        try { $answer = Read-Host 'Stimmt er mit dem überein, den der Betreiber nennt? (j/n)' }
        catch { throw "Neuer Server $place. Füge die Einladung des Betreibers ein oder trage seinen Fingerabdruck ein. Es wurde kein Passwort gesendet." }
        if ($answer -notmatch '^[jJyY]') { throw 'Abgebrochen, es wurde kein Passwort gesendet.' }
    }
    if ($known[$place] -ne $seen) {
        $known[$place] = $seen
        New-Item -ItemType Directory -Force (Split-Path $knownFile) | Out-Null
        $known | ConvertTo-Json | Set-Content -LiteralPath $knownFile -Encoding UTF8
    }

    if (-not $Password) {
        $tcp.Close()       # der Server wartet nicht, bis jemand getippt hat
        $Password = Read-Host "Passwort für $Account" -AsSecureString
        if ($NeuesKonto) {
            $again = Read-Host 'Noch einmal' -AsSecureString
            if ((New-Object Net.NetworkCredential('', $again)).Password -cne (New-Object Net.NetworkCredential('', $Password)).Password) { throw 'Die beiden Eingaben sind verschieden.' }
        }
        return & $PSCommandPath -Server $Server -Port $Port -Account $Account -Fingerprint $seen -NeuesKonto:$NeuesKonto -Password $Password
    }

    $plain = (New-Object Net.NetworkCredential('', $Password)).Password
    $line = @{ op = $(if ($NeuesKonto) { 'register' } else { 'login' }); account = $Account; password = $plain } | ConvertTo-Json -Compress
    $bytes = [Text.Encoding]::UTF8.GetBytes($line + "`n")
    $tls.Write($bytes, 0, $bytes.Length)
    $tls.Flush()
    $reply = (New-Object IO.StreamReader($tls, [Text.Encoding]::UTF8)).ReadLine() | ConvertFrom-Json
    if (-not $reply.ok) { throw $(if ($texts[[string]$reply.error]) { $texts[[string]$reply.error] } else { 'Der Server hat die Anmeldung abgelehnt.' }) }
    # Tls: Der Server nimmt auch das Spiel nur verschlüsselt an, siehe tunnel.ps1.
    [pscustomobject]@{ Ticket = [string]$reply.ticket; ServerName = [string]$reply.server; Tls = [bool]$reply.tls; Fingerprint = $seen }
}
finally {
    $plain = $null
    if ($tls) { $tls.Dispose() }
    $tcp.Close()
}
