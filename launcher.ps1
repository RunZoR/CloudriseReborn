# Optionales Startfenster für Windows PowerShell. Der Start selbst bleibt in start.ps1.
param([switch]$Selbsttest)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, System.Windows.Forms
$window = [Windows.Markup.XamlReader]::Parse([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'launcher.xaml')))
$window.MaxHeight = [System.Windows.SystemParameters]::WorkArea.Height * 0.94
$ui = @{}
foreach ($name in 'Local','Hosting','Public','Joining','Inputs','Hint','Remote','Server','Port','LoginPort','Fingerprint','WithPassword','Account','Credentials','Secret','Create','Confirmation','Repeat','Folder','Browse','OnlyServer','Status','Invite','Launch') {
    $ui[$name] = $window.FindName($name)
    if (-not $ui[$name]) { throw "Fenster enthält kein Feld $name" }
}
$settings = Join-Path $PSScriptRoot 'data\server.json'
$known = Join-Path $PSScriptRoot 'data\client-path.txt'
$mandatory = $false
$active = $null
if (-not $Selbsttest) {
    if (Test-Path -LiteralPath $known) { $ui.Folder.Text = [IO.File]::ReadAllText($known).Trim() }
    $active = & (Join-Path $PSScriptRoot 'server-status.ps1')
    if ($active) {
        $mandatory = $active.Mode -ne 'local'
        $ui.Hosting.IsChecked = $active.Mode -eq 'lan'
        $ui.Public.IsChecked = $active.Mode -eq 'internet'
        $ui.Hosting.IsEnabled = $ui.Hosting.IsChecked
        $ui.Public.IsEnabled = $ui.Public.IsChecked
        $ui.Local.IsEnabled = -not $ui.Hosting.IsChecked -and -not $ui.Public.IsChecked
    } elseif (Test-Path -LiteralPath $settings) {
        try {
            $config = (@(Get-Content -LiteralPath $settings -Encoding UTF8) -notmatch '^\s*//') -join "`n" | ConvertFrom-Json
            $mandatory = $config.passwords -or $config.lan
        } catch { throw "Bitte data\server.json prüfen. $($_.Exception.Message)" }
    }
}
$ui.WithPassword.IsChecked = $mandatory
$ui.WithPassword.IsEnabled = -not $mandatory -and -not $active
$job = @{ Shell = $null; Pending = $null; Password = $null }

function Set-LauncherStatus([string]$Message, [bool]$Problem = $false) {
    $ui.Status.Foreground = if ($Problem) { '#FFBA9E' } else { '#ACBFC8' }
    $ui.Status.Text = $Message
}

function Update-Launcher {
    $join = $ui.Joining.IsChecked
    $local = $ui.Local.IsChecked
    $login = -not $local -or $ui.WithPassword.IsChecked
    $ui.Remote.Visibility = if ($join) { 'Visible' } else { 'Collapsed' }
    $ui.OnlyServer.Visibility = if ($join) { 'Collapsed' } else { 'Visible' }
    $ui.WithPassword.Visibility = if ($local) { 'Visible' } else { 'Collapsed' }
    $ui.Credentials.Visibility = if ($login) { 'Visible' } else { 'Collapsed' }
    $ui.Confirmation.Visibility = if ($ui.Create.IsChecked) { 'Visible' } else { 'Collapsed' }
    $ui.Create.Content = if ($join) { 'Neues Spielerkonto registrieren' } else { 'Neues Verwalterkonto auf diesem PC anlegen' }
    $ui.Hint.Text = if ($join) { 'Gib die Adresse des Gastgebers ein. Vergleiche den Fingerabdruck vor der ersten Anmeldung.' }
        elseif ($ui.Public.IsChecked) { 'Jeder aus dem Internet darf sich verbinden, alle brauchen ein Passwort. Lies vorher docs\HOSTING.de.md. Router und Firewall stellst du selbst ein.' }
        elseif ($ui.Hosting.IsChecked) { 'Andere Rechner im Heimnetz dürfen mitspielen. Alle benötigen ein Passwort. Die Adresse steht nach dem Start im Serverfenster.' }
        elseif ($mandatory) { 'Nur dieser PC. Die Servereinstellungen verlangen ein Passwort.' }
        elseif ($login) { 'Nur dieser PC. Mit „local“ erreichst du die Figuren aus dem Standardstart.' }
        else { 'Nur dieser PC. Ohne Passwort hast du Verwalterrechte.' }
    if ($active -and -not $join) {
        $mode = @{local='Lokaler Testbetrieb'; accounts='Lokal mit Passwort'; lan='LAN mit Passwort'; internet='Internet mit Passwort'}[$active.Mode]
        $ui.Hint.Text = "Server läuft · $mode · Port $($active.Port). Für einen Wechsel zuerst den Server beenden."
    }
    $ui.Launch.Content = if ($join) { 'Anmelden und spielen' } elseif ($ui.OnlyServer.IsChecked) { 'Server starten' } else { 'Spiel starten' }
    Set-LauncherStatus $(if ($join) { 'Der Spielordner muss auf diesem PC vorhanden sein.' } else { 'Spielordner leer lassen für die automatische Suche.' })
}

function Get-LaunchOptions {
    $join = $ui.Joining.IsChecked
    $login = -not $ui.Local.IsChecked -or $ui.WithPassword.IsChecked
    $name = $ui.Account.Text.Trim()
    if ($name -cnotmatch '\A[A-Za-z0-9_-]{2,32}\z' -or $name.StartsWith('--')) { throw 'Kontoname bitte mit 2 bis 32 Buchstaben (A–Z), Ziffern, _ oder - angeben. Nicht mit -- beginnen.' }
    $options = @{ Account = $name; Client = $ui.Folder.Text.Trim().Trim('"'); Fenster = $true }
    if ($options.Client -and (-not (Test-Path -LiteralPath (Join-Path $options.Client 'bin64\gujianol.exe') -PathType Leaf) -or
        -not (Test-Path -LiteralPath (Join-Path $options.Client 'data\_index') -PathType Leaf))) { throw 'Wähle den Spielordner, der bin64 und data enthält.' }
    if ($join) {
        if ($name -eq 'local') { throw 'Gib zum Beitreten einen eigenen Kontonamen ein.' }
        $ip = $null
        $address = $ui.Server.Text.Trim()
        $isName = $address.Length -le 253 -and $address -match '\A([A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?\.)*[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?\z' -and $address -match '[A-Za-z]'
        if (-not $isName -and (-not [Net.IPAddress]::TryParse($address, [ref]$ip) -or $ip.ToString() -ne $address -or $ip.AddressFamily -ne 'InterNetwork')) { throw 'Bitte eine IPv4-Adresse oder den Namen des Servers angeben.' }
        $options.Server = $address
        foreach ($field in 'Port','LoginPort') {
            $port = 0
            if (-not [int]::TryParse($ui[$field].Text, [ref]$port) -or $port -lt 1024 -or $port -gt 65535) { throw 'Beide Ports müssen zwischen 1024 und 65535 liegen.' }
            $options[$field] = $port
        }
        if ($options.Port -eq $options.LoginPort) { throw 'Spiel und Anmeldung benötigen unterschiedliche Ports.' }
        $options.Fingerprint = $ui.Fingerprint.Text.Trim() -replace '[:\s-]', ''
        if ($options.Fingerprint -and $options.Fingerprint -notmatch '^[0-9a-f]{64}$') { throw 'Bitte den vollständigen Fingerabdruck mit 64 Hexadezimalstellen einfügen.' }
    } else {
        $options.Lan = $ui.Hosting.IsChecked
        $options.Internet = $ui.Public.IsChecked
        $options.Konten = $login
        $options.NurServer = $ui.OnlyServer.IsChecked
    }
    if ($login) {
        if ($ui.Secret.SecurePassword.Length -lt 8) { throw 'Das Passwort muss 8 bis 128 Zeichen haben.' }
        if ($ui.Public.IsChecked -and $ui.Create.IsChecked -and $ui.Secret.SecurePassword.Length -lt 12) { throw 'Für das Verwalterkonto eines Internet-Servers bitte mindestens 12 Zeichen nehmen.' }
        if ($ui.Create.IsChecked -and $ui.Secret.Password -cne $ui.Repeat.Password) { throw 'Die Passwörter stimmen nicht überein.' }
        $options.NeuesKonto = $ui.Create.IsChecked
        $options.Password = $ui.Secret.SecurePassword
    }
    return $options
}

foreach ($mode in $ui.Local,$ui.Hosting,$ui.Public,$ui.Joining) {
    $mode.Add_Checked({
        $ui.Secret.Clear()
        $ui.Repeat.Clear()
        $ui.Create.IsChecked = $false
        Update-Launcher
    })
}
foreach ($box in $ui.WithPassword,$ui.OnlyServer,$ui.Create) {
    $box.Add_Click({ $ui.Repeat.Clear(); Update-Launcher })
}
$ui.Browse.Add_Click({
    $choose = New-Object Windows.Forms.FolderBrowserDialog
    $choose.Description = 'Spielordner mit bin64 und data auswählen'
    $choose.ShowNewFolderButton = $false
    try {
        $choose.SelectedPath = $ui.Folder.Text
        if ($choose.ShowDialog() -eq 'OK') { $ui.Folder.Text = $choose.SelectedPath }
    } finally { $choose.Dispose() }
})

# Build, TLS and server startup run away from the UI thread, in the same process.
$timer = New-Object Windows.Threading.DispatcherTimer
$timer.Interval = [TimeSpan]::FromMilliseconds(150)
function Close-LaunchJob {
    $timer.Stop()
    if ($job.Shell) { $job.Shell.Dispose(); $job.Shell = $null }
    if ($job.Password) { $job.Password.Dispose(); $job.Password = $null }
    $job.Pending = $null
    $ui.Inputs.IsEnabled = $true
    $ui.Launch.IsEnabled = $true
}
$timer.Add_Tick({
    if (-not $job.Pending.IsCompleted) { return }
    try {
        $result = $job.Shell.EndInvoke($job.Pending)
        # HadErrors taugt nicht: Es zählt auch Fehler mit, die das Skript selbst abgefangen hat.
        if ('StartOK' -notin $result) {
            $problem = $job.Shell.Streams.Error | Select-Object -Last 1
            if (-not $problem) { $problem = $job.Shell.Streams.Information | Select-Object -Last 1 }
            if (-not $problem) { $problem = 'Start fehlgeschlagen. Prüfe Server und Spielordner.' }
            throw "$problem"
        }
        $ui.Create.IsChecked = $false
        Update-Launcher
        $invite = $result | Where-Object { $_.Invite } | Select-Object -First 1
        if ($invite) { $ui.Invite.Text = $invite.Invite; $ui.Invite.Visibility = 'Visible' }
        Set-LauncherStatus $(if ($ui.OnlyServer.IsChecked -and -not $ui.Joining.IsChecked) { 'Server bereit. Zum Beenden im Serverfenster Strg+C drücken.' } else { 'Spiel gestartet. Dieses Fenster kannst du schließen.' })
    } catch { Set-LauncherStatus $_.Exception.GetBaseException().Message $true }
    finally { Close-LaunchJob }
})
$ui.Launch.Add_Click({
    try {
        $options = Get-LaunchOptions
        $job.Password = $options.Password
        $ui.Secret.Clear()
        $ui.Repeat.Clear()
        $ui.Inputs.IsEnabled = $false
        $ui.Launch.IsEnabled = $false
        $ui.Invite.Visibility = 'Collapsed'
        Set-LauncherStatus 'Start läuft. Beim ersten Mal kann es etwas dauern …'
        $job.Shell = [PowerShell]::Create()
        [void]$job.Shell.AddCommand((Join-Path $PSScriptRoot 'start.ps1')).AddParameters($options)
        $job.Pending = $job.Shell.BeginInvoke()
        $timer.Start()
    } catch { Close-LaunchJob; Set-LauncherStatus $_.Exception.GetBaseException().Message $true }
})
$window.Add_Closing({ param($sender, $eventArgs)
    if ($job.Pending) { $eventArgs.Cancel = $true; Set-LauncherStatus 'Bitte warte, bis der Start abgeschlossen ist.' }
})
Update-Launcher

if ($Selbsttest) {
    function Test-LauncherResult([bool]$Passed, [string]$Task) {
        if (-not $Passed) { throw "FEHL $Task" }
        Write-Output "ok   $Task"
    }
    function Test-LauncherRefusal([string]$Task) {
        try { $null = Get-LaunchOptions } catch { Write-Output "ok   $Task"; return }
        throw "FEHL $Task"
    }
    $options = Get-LaunchOptions
    Test-LauncherResult ($options.Account -eq 'local' -and -not $options.Lan -and -not $options.Konten -and -not $options.Password) 'Lokale Vorgabe'
    $ui.Hosting.IsChecked = $true
    Test-LauncherRefusal 'LAN ohne Passwort abgelehnt'
    $ui.Account.Text = 'Gast'
    $ui.Secret.Password = 'Nur ein Test'
    $ui.Create.IsChecked = $true
    Test-LauncherRefusal 'Fehlende Bestätigung abgelehnt'
    $ui.Repeat.Password = $ui.Secret.Password
    $options = Get-LaunchOptions
    Test-LauncherResult ($options.Lan -and $options.Konten -and $options.NeuesKonto -and $options.Password -is [securestring]) 'Lokales Verwalterkonto'
    $options.Password.Dispose()
    $ui.Public.IsChecked = $true
    Test-LauncherRefusal 'Internet ohne Passwort abgelehnt'
    $ui.Create.IsChecked = $true
    $ui.Secret.Password = $ui.Repeat.Password = 'Nur kurz'
    Test-LauncherRefusal 'Kurzes Verwalterpasswort im Internet abgelehnt'
    $ui.Secret.Password = $ui.Repeat.Password = 'Nur ein Test, aber lang'
    $options = Get-LaunchOptions
    Test-LauncherResult ($options.Internet -and -not $options.Lan -and $options.Konten) 'Internet nur ausdrücklich'
    $options.Password.Dispose()
    $ui.Joining.IsChecked = $true
    Test-LauncherResult ($ui.Secret.SecurePassword.Length -eq 0 -and -not $ui.Create.IsChecked) 'Beim Wechsel kein Passwort übertragen'
    $ui.Secret.Password = 'Test für LAN'
    foreach ($bad in '', '8.8.8', '300.1.1.1', '::1', 'a b', '-x.example', 'server.example -Fenster') {
        $ui.Server.Text = $bad
        Test-LauncherRefusal "Adresse abgelehnt: '$bad'"
    }
    $ui.Server.Text = 'spiel.example.org'
    $options = Get-LaunchOptions
    Test-LauncherResult ($options.Server -eq 'spiel.example.org' -and -not $options.Internet) 'Beitritt mit Namen'
    $options.Password.Dispose()
    $ui.Server.Text = '192.168.1.25'
    $ui.LoginPort.Text = '8001'
    Test-LauncherRefusal 'Kollision der Ports abgelehnt'
    $ui.LoginPort.Text = '8101'
    $ui.Fingerprint.Text = 'nicht korrekt'
    Test-LauncherRefusal 'Unvollständiger Fingerabdruck abgelehnt'
    $ui.Fingerprint.Text = 'AB' * 32
    $options = Get-LaunchOptions
    Test-LauncherResult ($options.Server -eq '192.168.1.25' -and $options.LoginPort -eq 8101 -and -not $options.Lan -and -not $options.NeuesKonto) 'Beitritt ohne eigenen Server'
    $options.Password.Dispose()
    $window.Close()
    return
}
[void]$window.ShowDialog()
