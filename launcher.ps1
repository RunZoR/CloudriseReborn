# Optionales Startfenster für Windows PowerShell. Der Start selbst bleibt in start.ps1.
param([switch]$Selbsttest)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, System.Windows.Forms
$window = [Windows.Markup.XamlReader]::Parse([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'launcher.xaml')))
$window.MaxHeight = [System.Windows.SystemParameters]::WorkArea.Height * 0.94
$ui = @{}
foreach ($name in 'Local','Hosting','Public','Joining','Inputs','Hint','Remote','Invitation','Target','Manual','Details','Outside','Reach','Server','Port','LoginPort','Fingerprint','WithPassword','Account','Credentials','Secret','Keep','Create','Confirmation','Repeat','Folder','Browse','OnlyServer','Status','Guests','Invite','GuestsHint','Copy','Launch','Shop','Master','ShopLink','ShopAddress','ShopCopy') {
    $ui[$name] = $window.FindName($name)
    if (-not $ui[$name]) { throw "The window has no field $name" }
}
$settings = Join-Path $PSScriptRoot 'data\server.json'
$known = Join-Path $PSScriptRoot 'data\client-path.txt'
$last = Join-Path $PSScriptRoot 'data\launcher.json'     # last values that worked, passwords encrypted for this Windows user
$servers = Join-Path $PSScriptRoot 'data\known-servers.json'     # fingerprints, written by login.ps1
$exe = Join-Path $PSScriptRoot 'server\bin\Release\net10.0\CloudriseReborn.exe'
$placeholder = '<address>'
# Active: der Server, der auf diesem PC läuft. Mandatory: Die Einstellungen verlangen auch lokal ein Passwort.
$state = @{ Active = $null; Mandatory = $false; Settings = $false; ShopPage = $true
    # Saved: content of launcher.json. Group: Local, Host or Join, each with its own account. Filled: the password comes from Saved.
    Saved = @{}; Group = 'Local'; Names = @{ Local = 'local'; Host = 'local'; Join = '' }; Filled = $false }

function Set-LocalServer($Found) {
    $state.Active = $Found
    $state.Mandatory = if ($Found) { $Found.Mode -ne 'local' } else { $state.Settings }
    $ui.WithPassword.IsChecked = $state.Mandatory -or (-not $Found -and $state.Saved.WithPassword)
    $ui.WithPassword.IsEnabled = -not $state.Mandatory -and -not $Found
}

function Get-LauncherGroup { if ($ui.Joining.IsChecked) { 'Join' } elseif ($ui.Local.IsChecked) { 'Local' } else { 'Host' } }

function Write-LauncherValues {
    try {
        $null = New-Item -ItemType Directory -Force (Split-Path $last)
        [IO.File]::WriteAllText($last, ($state.Saved | ConvertTo-Json))
        return $true
    } catch { return $false }
}

# The fingerprint login.ps1 accepted for this server, for entries saved without one.
function Get-KnownFingerprint($Entry) {
    try { [string](([IO.File]::ReadAllText($servers) | ConvertFrom-Json)."$($Entry.Server):$($Entry.LoginPort)".ToUpperInvariant()) } catch { '' }
}

# Shows the saved server in the window, not only in the fields for manual entry.
function Show-SavedServer {
    $entry = $state.Saved.Join
    if (-not $entry.Server) { return }
    foreach ($field in 'Server','Port','LoginPort','Fingerprint') { $ui[$field].Text = [string]$entry.$field }
    if ($entry.Fingerprint) { $ui.Invitation.Text = "cloudrise:$($entry.Server):$($entry.Port):$($entry.LoginPort):$($entry.Fingerprint)" }
    else { $ui.Invitation.Text = ''; $ui.Manual.IsChecked = $true }
}

# Called after a successful start or login only.
function Save-LauncherValues($Options) {
    $group = Get-LauncherGroup
    $entry = @{ Account = $Options.Account }
    if ($group -eq 'Join') { foreach ($field in 'Server','Port','LoginPort','Fingerprint') { $entry[$field] = [string]$Options[$field] } }
    if ($group -eq 'Join' -and -not $entry.Fingerprint) { $entry.Fingerprint = Get-KnownFingerprint $entry }
    # Without a key this uses the Windows data protection of the current user.
    if ($ui.Keep.IsChecked -and $Options.Password) { $entry.Secret = ConvertFrom-SecureString $Options.Password }
    $state.Saved[$group] = $entry
    $state.Saved.Mode = 'Local','Hosting','Public','Joining' | Where-Object { $ui[$_].IsChecked }
    $state.Saved.Keep = [bool]$ui.Keep.IsChecked
    if ($group -ne 'Join') { $state.Saved.OnlyServer = [bool]$ui.OnlyServer.IsChecked }
    if ($group -eq 'Local') { $state.Saved.WithPassword = [bool]$ui.WithPassword.IsChecked }
    if ($ui.Public.IsChecked) { $state.Saved.Reach = $ui.Reach.Text.Trim() }
    Write-LauncherValues
}

function Restore-LauncherValues {
    $saved = @{}
    if (Test-Path -LiteralPath $last) {
        try { ([IO.File]::ReadAllText($last) | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $saved[$_.Name] = $_.Value } }
        catch { $saved = @{} }      # only a convenience
    }
    # Older versions only kept the server joined last, without groups.
    if ($saved.Server) { $saved = @{ Mode = 'Joining'; Join = [pscustomobject]@{ Server = $saved.Server; Port = $saved.Port; LoginPort = $saved.LoginPort; Account = $saved.Account; Fingerprint = Get-KnownFingerprint $saved } } }
    $state.Saved = $saved
    foreach ($group in 'Local','Host','Join') { if ($saved.$group.Account) { $state.Names[$group] = [string]$saved.$group.Account } }
    Show-SavedServer
    $ui.Reach.Text = [string]$saved.Reach
    $ui.OnlyServer.IsChecked = [bool]$saved.OnlyServer
    $ui.Keep.IsChecked = $saved.Keep -ne $false
    if ($saved.Mode -in 'Local','Hosting','Public','Joining') { $ui[$saved.Mode].IsChecked = $true }
}

# Do the fields still name the account, and for Join the server, that the entry was saved for?
function Test-SavedEntry($Entry) {
    if (-not $Entry -or $ui.Account.Text.Trim() -cne $Entry.Account) { return $false }
    if (-not $ui.Joining.IsChecked) { return $true }
    return $ui.Server.Text.Trim() -eq $Entry.Server -and $ui.Port.Text.Trim() -eq $Entry.Port -and $ui.LoginPort.Text.Trim() -eq $Entry.LoginPort -and
        ($ui.Fingerprint.Text -replace '[:\s-]', '') -eq [string]$Entry.Fingerprint
}

# Fills in the saved password and takes it out again as soon as it would go to another account or server.
function Update-SavedPassword {
    $entry = $state.Saved.(Get-LauncherGroup)
    if (-not $entry.Secret -or $ui.Create.IsChecked -or -not (Test-SavedEntry $entry)) {
        if ($state.Filled) { $ui.Secret.Clear() }
        return
    }
    if ($ui.Secret.SecurePassword.Length) { return }
    try {
        $ui.Secret.Password = (New-Object Net.NetworkCredential('', (ConvertTo-SecureString $entry.Secret))).Password
        $state.Filled = $true
    } catch { }      # saved by another Windows user or on another PC
}

if (-not $Selbsttest) {
    if (Test-Path -LiteralPath $known) { $ui.Folder.Text = [IO.File]::ReadAllText($known).Trim() }
    else { try { $ui.Folder.Text = [string](& (Join-Path $PSScriptRoot 'find-game.ps1')) } catch { } }      # wer nur mitspielt, hat keinen Server, der danach sucht
    if (Test-Path -LiteralPath $settings) {
        try {
            $config = (@(Get-Content -LiteralPath $settings -Encoding UTF8) -notmatch '^\s*//') -join "`n" | ConvertFrom-Json
            $state.Settings = [bool]($config.passwords -or $config.lan)
            if ($null -ne $config.shopPage) { $state.ShopPage = [bool]$config.shopPage }
        } catch { throw "Please check data\server.json. $($_.Exception.Message)" }
    }
}
$running = if (-not $Selbsttest) { & (Join-Path $PSScriptRoot 'server-status.ps1') }
if (-not $Selbsttest) { Restore-LauncherValues }
Set-LocalServer $running
# A running server decides the kind of hosting, unless the last thing was joining somebody else.
if ($running -and -not $ui.Joining.IsChecked) { $ui[$(switch ($running.Mode) { 'lan' { 'Hosting' } 'internet' { 'Public' } default { 'Local' } })].IsChecked = $true }
$state.Group = Get-LauncherGroup
$ui.Account.Text = $state.Names[$state.Group]
$job = @{ Shell = $null; Pending = $null; Password = $null; Options = $null }

# Eine Einladung enthält alles, was Mitspieler brauchen: cloudrise:<Adresse>:<Spielport>:<Login-Port>:<Fingerabdruck>
function Read-Invitation([string]$Text) {
    if ($Text -notmatch 'cloudrise:([^:\s]*):(\d{1,5}):(\d{1,5}):([0-9A-Fa-f]{64})(?![0-9A-Fa-f])') { return }
    [pscustomobject]@{ Server = ($Matches[1] -replace '^<.*>$', ''); Port = $Matches[2]; LoginPort = $Matches[3]; Fingerprint = $Matches[4].ToUpperInvariant() }
}

# Mit Tailscale oder etwas Ähnlichem braucht niemand Einstellungen am Router. Die Adresse dieses PCs dort steht schon in der Einladung.
function Get-TunnelAddress {
    if ($Selbsttest) { return }
    try { Get-NetIPAddress -AddressFamily IPv4 -ErrorAction Stop | Where-Object { $_.InterfaceAlias -like 'Tailscale*' -and $_.IPAddress -like '100.*' } | Select-Object -First 1 -ExpandProperty IPAddress } catch { }
}

function Test-ServerAddress([string]$Address) {
    $ip = $null
    if ($Address -match '[A-Za-z]') { return $Address.Length -le 253 -and $Address -match '\A([A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?\.)*[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?\z' }
    return [Net.IPAddress]::TryParse($Address, [ref]$ip) -and $ip.ToString() -eq $Address -and $ip.AddressFamily -eq 'InterNetwork'
}

# Läuft auf diesem PC schon ein Server, der etwas anderes macht als gewählt? Zwei zugleich gehen nicht.
function Test-ServerConflict {
    if (-not $state.Active -or $ui.Joining.IsChecked) { return $false }
    $wanted = if ($ui.Public.IsChecked) { 'internet' } elseif ($ui.Hosting.IsChecked) { 'lan' } else { 'local','accounts' }
    return $state.Active.Mode -notin $wanted
}

# Beim eigenen Server weiß das Fenster selbst, ob das Konto schon ein Passwort hat.
function Update-AccountChoice {
    if ($Selbsttest -or $ui.Joining.IsChecked) { return }
    $name = $ui.Account.Text.Trim()
    if ($name -cnotmatch '\A[A-Za-z0-9_-]{2,32}\z' -or $name.StartsWith('--')) { return }
    $data = Join-Path $PSScriptRoot 'data'
    if (Test-Path -LiteralPath $exe -PathType Leaf) {
        # --check-config verhindert bei einer alten EXE, dass die Frage den Server startet.
        try { $null = & $exe --has-password $name --check-config --data $data; $ui.Create.IsChecked = $LASTEXITCODE -eq 3 } catch { }
    }
    elseif (-not (Test-Path -LiteralPath (Join-Path $data 'players.db'))) { $ui.Create.IsChecked = $true }
}

function Set-LauncherStatus([string]$Message, [bool]$Problem = $false) {
    if (-not $Message) { $Message = 'The start failed without giving a reason.' }
    $ui.Status.Foreground = if ($Problem) { '#FFBA9E' } else { '#ACBFC8' }
    $ui.Status.Text = $Message
}

# Die Seite läuft neben dem Server. Der Schlüssel steht im Datenordner und bleibt von Start zu Start gleich.
function Get-ShopAddress {
    $file = Join-Path $PSScriptRoot 'data\shop-key.txt'
    if ($Selbsttest -or -not $state.Active -or -not (Test-Path -LiteralPath $file)) { return }
    $port = [Math]::Min($state.Active.Port + 200, 65535)
    "http://127.0.0.1:$port/#$([IO.File]::ReadAllText($file).Trim())"
}

function Update-ShopLink {
    $address = if ($state.ShopPage -and -not $ui.Joining.IsChecked) { Get-ShopAddress }
    $ui.ShopAddress.Text = [string]$address
    $ui.ShopLink.Visibility = if ($address) { 'Visible' } else { 'Collapsed' }
    $ui.Master.Visibility = $ui.ShopLink.Visibility
}

function Update-Launcher {
    Update-SavedPassword
    $join = $ui.Joining.IsChecked
    $local = $ui.Local.IsChecked
    $login = -not $local -or $ui.WithPassword.IsChecked
    $ui.Remote.Visibility = if ($join) { 'Visible' } else { 'Collapsed' }
    $ui.Outside.Visibility = if ($ui.Public.IsChecked) { 'Visible' } else { 'Collapsed' }
    $ui.Details.Visibility = if ($ui.Manual.IsChecked) { 'Visible' } else { 'Collapsed' }
    $ui.Target.Text = if ($ui.Manual.IsChecked) { '' }
        elseif (-not $ui.Server.Text.Trim()) { 'No server chosen yet.' }
        elseif ($state.Saved.Join -and $ui.Server.Text.Trim() -eq $state.Saved.Join.Server) { "Last used server: $($ui.Server.Text)" }
        elseif ($ui.Fingerprint.Text) { "Server: $($ui.Server.Text) · fingerprint included" }
        else { "Server: $($ui.Server.Text)" }
    $ui.OnlyServer.Visibility = if ($join) { 'Collapsed' } else { 'Visible' }
    $ui.Shop.Visibility = if ($join) { 'Collapsed' } else { 'Visible' }
    Update-ShopLink
    $ui.WithPassword.Visibility = if ($local) { 'Visible' } else { 'Collapsed' }
    $ui.Credentials.Visibility = if ($login) { 'Visible' } else { 'Collapsed' }
    $ui.Confirmation.Visibility = if ($ui.Create.IsChecked) { 'Visible' } else { 'Collapsed' }
    $ui.Create.Content = if ($join) { 'Register a new player account' } else { 'Create a new admin account on this PC' }
    $ui.Hint.Text = if ($join -and $state.Saved.Join) { 'Your last server is filled in. For another one, paste its invitation into the first field.' }
        elseif ($join) { 'Paste the invitation you got from the host into the first field. The first time, register a new player account below.' }
        elseif ($ui.Public.IsChecked) { 'Anyone on the internet may connect, and everyone needs a password. You set up router and firewall yourself, as described in docs\HOSTING.md. Use the account "local" to keep your existing characters.' }
        elseif ($ui.Hosting.IsChecked) { 'Other computers in your home network may join. Everyone needs a password. After the start you get an invitation here to send to them. Use the account "local" to keep your existing characters.' }
        elseif ($state.Mandatory) { 'This PC only. The server settings require a password.' }
        elseif ($login) { 'This PC only. The account "local" has the characters you made without a password.' }
        else { 'This PC only. Without a password you have admin rights.' }
    $conflict = Test-ServerConflict
    $ui.Hint.Foreground = if ($conflict) { '#FFBA9E' } else { '#A6C3CC' }
    if ($state.Active -and -not $join) {
        $mode = @{local='this PC only'; accounts='this PC with password'; lan='LAN'; internet='internet'}[$state.Active.Mode]
        $ui.Hint.Text = if ($conflict) { "A server is already running ($mode, port $($state.Active.Port)). Stop it first: click its window and press Ctrl+C. This window then continues by itself. Anyone playing right now gets disconnected." }
            elseif ($state.Active.NewerSources) { 'Server code has changed. Start game will reuse the old server. To update, press Ctrl+C in the server window, then start again. This disconnects all players.' }
            else { "The server is already running ($mode, port $($state.Active.Port))." }
    }
    $ui.Launch.IsEnabled = -not $conflict -and -not $job.Pending
    $ui.Launch.Content = if ($conflict) { 'Stop the running server first' } elseif ($join) { 'Log in and play' } elseif ($ui.OnlyServer.IsChecked) { 'Start server' } else { 'Start game' }
    Set-LauncherStatus $(if ($join) { 'The game folder must be on this PC.' } else { 'Leave the game folder empty to find it automatically.' })
}

function Get-LaunchOptions {
    $join = $ui.Joining.IsChecked
    $login = -not $ui.Local.IsChecked -or $ui.WithPassword.IsChecked
    $name = $ui.Account.Text.Trim()
    if (Test-ServerConflict) { throw 'Please stop the running server first.' }
    if ($name -cnotmatch '\A[A-Za-z0-9_-]{2,32}\z' -or $name.StartsWith('--')) { throw 'The account name needs 2 to 32 characters: letters (A–Z), digits, _ or -. It must not start with --.' }
    $options = @{ Account = $name; Client = $ui.Folder.Text.Trim().Trim('"'); Fenster = $true }
    if ($options.Client -and (-not (Test-Path -LiteralPath (Join-Path $options.Client 'bin64\gujianol.exe') -PathType Leaf) -or
        -not (Test-Path -LiteralPath (Join-Path $options.Client 'data\_index') -PathType Leaf))) { throw 'Choose the game folder that contains bin64 and data.' }
    if ($join) {
        if ($name -eq 'local') { throw 'Enter an account name of your own to join.' }
        $address = $ui.Server.Text.Trim()
        if (-not $address -and -not $ui.Manual.IsChecked) { throw 'Paste the invitation from the host first.' }
        if (-not (Test-ServerAddress $address)) { throw 'Please enter an IPv4 address or the name of the server.' }
        $options.Server = $address
        foreach ($field in 'Port','LoginPort') {
            $port = 0
            if (-not [int]::TryParse($ui[$field].Text, [ref]$port) -or $port -lt 1024 -or $port -gt 65535) { throw 'Both ports must be between 1024 and 65535.' }
            $options[$field] = $port
        }
        if ($options.Port -eq $options.LoginPort) { throw 'Game and login need different ports.' }
        $options.Fingerprint = $ui.Fingerprint.Text.Trim() -replace '[:\s-]', ''
        if ($options.Fingerprint -and $options.Fingerprint -notmatch '^[0-9a-f]{64}$') { throw 'Please paste the complete fingerprint, 64 characters from 0-9 and A-F.' }
    } else {
        $options.Lan = $ui.Hosting.IsChecked
        $options.Internet = $ui.Public.IsChecked
        if ($options.Internet -and $ui.Reach.Text.Trim() -and -not (Test-ServerAddress $ui.Reach.Text.Trim())) { throw 'Your internet address must be an IPv4 address or a name. You can also leave the field empty.' }
        $options.Konten = $login
        $options.NurServer = $ui.OnlyServer.IsChecked
    }
    if ($login) {
        if ($ui.Secret.SecurePassword.Length -lt 8) { throw 'Please enter a password with 8 to 128 characters.' }
        if ($ui.Public.IsChecked -and $ui.Create.IsChecked -and $ui.Secret.SecurePassword.Length -lt 12) { throw 'The admin account of an internet server needs a password with at least 12 characters.' }
        if ($ui.Create.IsChecked -and $ui.Secret.Password -cne $ui.Repeat.Password) { throw 'The passwords do not match.' }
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
        $ui.Guests.Visibility = 'Collapsed'
        # This PC, hosting and joining each have an account of their own. The name comes back when switching back.
        $group = Get-LauncherGroup
        if ($group -ne $state.Group) {
            $state.Names[$state.Group] = $ui.Account.Text
            $state.Group = $group
            $ui.Account.Text = $state.Names[$group]
        }
        if (-not $ui.Local.IsChecked) { Update-AccountChoice }
        if ($ui.Public.IsChecked -and -not $ui.Reach.Text.Trim()) { $ui.Reach.Text = [string](Get-TunnelAddress) }
        Update-Launcher
    })
}
$ui.Account.Add_LostFocus({ if (-not $ui.Local.IsChecked -or $ui.WithPassword.IsChecked) { Update-AccountChoice; Update-Launcher } })
foreach ($field in 'Account','Server','Port','LoginPort','Fingerprint') { $ui[$field].Add_TextChanged({ Update-SavedPassword }) }
$ui.Secret.Add_PasswordChanged({ $state.Filled = $false })
$ui.Keep.Add_Click({
    if ($ui.Keep.IsChecked) { return }
    # Forget at once, not only after the next start.
    foreach ($group in 'Local','Host','Join') { if ($state.Saved.$group) { $state.Saved.$group = $state.Saved.$group | Select-Object * -ExcludeProperty Secret } }
    $state.Saved.Keep = $false
    if ($state.Filled) { $ui.Secret.Clear() }
    if (Write-LauncherValues) { Set-LauncherStatus 'Saved passwords have been deleted from this PC.' }
    else { Set-LauncherStatus "The saved passwords could not be deleted. Please delete $last yourself." $true }
})
$ui.Manual.Add_Click({ Update-Launcher })
$ui.Invitation.Add_TextChanged({
    if (-not $ui.Invitation.Text.Trim()) { return }
    $found = Read-Invitation $ui.Invitation.Text
    if (-not $found) { Set-LauncherStatus 'This is not a complete invitation. It starts with cloudrise: and has to be copied as a whole.' $true; return }
    foreach ($field in 'Server','Port','LoginPort','Fingerprint') { $ui[$field].Text = $found.$field }
    $ui.Manual.IsChecked = -not $found.Server
    Update-Launcher
    if (-not $found.Server) { Set-LauncherStatus 'The invitation has no server address. Ask the host for it and enter it.' $true }
})
$ui.Shop.Add_Click({
    try {
        $address = Get-ShopAddress
        if ($address) {
            # Antwortet die Seite schon, braucht es keinen zweiten Start.
            $probe = New-Object Net.Sockets.TcpClient
            try { $probe.Connect('127.0.0.1', ([Uri]$address).Port) } catch { $address = $null } finally { $probe.Close() }
        }
        if ($address) { Start-Process $address; Set-LauncherStatus 'The shop management opens in your browser.'; return }
        Start-Process (Join-Path $PSScriptRoot 'shop.cmd')
        Set-LauncherStatus 'The shop management opens in your browser. Leave its window open while you use it.'
    } catch { Set-LauncherStatus $_.Exception.GetBaseException().Message $true }
})
$ui.Master.Add_Click({
    try {
        $address = Get-ShopAddress
        if (-not $address) { throw 'Start the server first.' }
        Start-Process $address.Replace('/#', '/master#')
        Set-LauncherStatus 'The window of the game master opens in your browser. Its buttons appear once your character is in the game.'
    } catch { Set-LauncherStatus $_.Exception.GetBaseException().Message $true }
})
$ui.ShopCopy.Add_Click({
    try { [Windows.Clipboard]::SetText($ui.ShopAddress.Text); Set-LauncherStatus 'Link copied. It only works on this PC.' }
    catch { Set-LauncherStatus 'Copying failed. Select the text and press Ctrl+C.' $true }
})
$ui.Copy.Add_Click({
    try { [Windows.Clipboard]::SetText($ui.Invite.Text); Set-LauncherStatus 'Invitation copied. Send it to your players directly, for example in a private chat.' }
    catch { Set-LauncherStatus 'Copying failed. Select the text and press Ctrl+C.' $true }
})
$ui.WithPassword.Add_Click({ if ($ui.WithPassword.IsChecked) { Update-AccountChoice } })
foreach ($box in $ui.WithPassword,$ui.OnlyServer,$ui.Create) {
    $box.Add_Click({ $ui.Repeat.Clear(); Update-Launcher })
}
$ui.Browse.Add_Click({
    $choose = New-Object Windows.Forms.FolderBrowserDialog
    $choose.Description = 'Choose the game folder with bin64 and data'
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
    $ui.Launch.IsEnabled = -not (Test-ServerConflict)
    Update-SavedPassword
}

# Endet der Server, werden die anderen Betriebsarten von selbst frei.
$watch = New-Object Windows.Threading.DispatcherTimer
$watch.Interval = [TimeSpan]::FromSeconds(1)
$watch.Add_Tick({
    if (-not $job.Pending) { Update-ShopLink }
    if (-not $state.Active -or $job.Pending -or (Get-Process -Id $state.Active.ProcessId -ErrorAction SilentlyContinue)) { return }
    Set-LocalServer $null
    $ui.Guests.Visibility = 'Collapsed'
    Update-Launcher
    Set-LauncherStatus 'The server has stopped.'
})
$timer.Add_Tick({
    if (-not $job.Pending.IsCompleted) { return }
    try {
        $result = $job.Shell.EndInvoke($job.Pending)
        # HadErrors taugt nicht: Es zählt auch Fehler mit, die das Skript selbst abgefangen hat.
        if ('StartOK' -notin $result) {
            $problem = $job.Shell.Streams.Error | Select-Object -Last 1
            if (-not $problem) { $problem = $job.Shell.Streams.Information | Select-Object -Last 1 }
            if (-not $problem) { $problem = 'The start failed. Check the server and the game folder.' }
            throw "$problem"
        }
        $ui.Create.IsChecked = $false
        $kept = Save-LauncherValues $job.Options
        if ($job.Options.Server) {
            Show-SavedServer
            # When hosting, the server remembers the game folder itself.
            if ($job.Options.Client) { try { [IO.File]::WriteAllText($known, $job.Options.Client) } catch { $kept = $false } }
        } else { Set-LocalServer (& (Join-Path $PSScriptRoot 'server-status.ps1')) }
        Update-Launcher
        $invite = $result | Where-Object { $_.Invite } | Select-Object -First 1
        if ($invite) {
            $reach = $ui.Reach.Text.Trim()
            $ui.Invite.Text = if ($ui.Public.IsChecked -and $reach) { $invite.Invite.Replace($placeholder, $reach) } else { $invite.Invite }
            $ui.GuestsHint.Text = $invite.Hint
            $ui.Guests.Visibility = 'Visible'
        }
        Set-LauncherStatus $(if ($ui.OnlyServer.IsChecked -and -not $ui.Joining.IsChecked) { 'Server ready. To stop it, press Ctrl+C in the server window.' } else { 'Game started. You can close this window.' })
        if (-not $kept) { $ui.Status.Text += ' Your entries could not be saved for next time.' }
    } catch { Set-LauncherStatus $_.Exception.GetBaseException().Message $true }
    finally { Close-LaunchJob }
})
$ui.Launch.Add_Click({
    try {
        $options = Get-LaunchOptions
        $job.Password = $options.Password
        $job.Options = $options
        $ui.Secret.Clear()
        $ui.Repeat.Clear()
        $ui.Inputs.IsEnabled = $false
        $ui.Launch.IsEnabled = $false
        $ui.Guests.Visibility = 'Collapsed'
        Set-LauncherStatus 'Starting. The first time can take a while …'
        $job.Shell = [PowerShell]::Create()
        [void]$job.Shell.AddCommand((Join-Path $PSScriptRoot 'start.ps1')).AddParameters($options)
        $job.Pending = $job.Shell.BeginInvoke()
        $timer.Start()
    } catch { Close-LaunchJob; Set-LauncherStatus $_.Exception.GetBaseException().Message $true }
})
$window.Add_Closing({ param($sender, $eventArgs)
    if ($job.Pending) { $eventArgs.Cancel = $true; Set-LauncherStatus 'Please wait until the start has finished.' }
})
if (-not $Selbsttest -and -not (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'server'))) { $ui.Joining.IsChecked = $true }      # hier gibt es nur etwas zum Mitspielen
if (-not $ui.Local.IsChecked -or $ui.WithPassword.IsChecked) { Update-AccountChoice }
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
    Test-LauncherResult ($ui.Shop.Visibility -eq 'Visible') 'Shop verwalten bei „Dieser PC“'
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
    Test-LauncherResult ($ui.Account.Text -eq '') 'Eigenes Konto wird beim Beitreten nicht übernommen'
    $ui.Account.Text = 'Gast'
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
    $code = 'cloudrise:spiel.example.org:9001:9101:' + 'ab' * 32
    $ui.Invitation.Text = "Komm auf meinen Server! $code Bis gleich"
    $options = Get-LaunchOptions
    Test-LauncherResult ($options.Server -eq 'spiel.example.org' -and $options.Port -eq 9001 -and $options.LoginPort -eq 9101 -and $options.Fingerprint -eq 'AB' * 32 -and -not $ui.Manual.IsChecked) 'Einladung füllt alle Felder'
    $options.Password.Dispose()
    $ui.Invitation.Text = 'cloudrise:192.168.1.30:9001:9101:' + 'ab' * 31
    Test-LauncherResult ($ui.Server.Text -eq 'spiel.example.org' -and $ui.Status.Text -like 'This is not a complete*') 'Abgeschnittene Einladung erkannt'
    $ui.Invitation.Text = "cloudrise:${placeholder}:8001:8101:" + 'ab' * 32
    Test-LauncherResult ($ui.Manual.IsChecked -and -not $ui.Server.Text -and $ui.Status.Text -like '*has no server address*') 'Einladung ohne Adresse fragt danach'
    $ui.Server.Text = '192.168.1.25'
    $ui.Fingerprint.Text = 'nicht korrekt'
    Test-LauncherRefusal 'Unvollständiger Fingerabdruck abgelehnt'
    $ui.Fingerprint.Text = 'AB' * 32
    $options = Get-LaunchOptions
    Test-LauncherResult ($options.Server -eq '192.168.1.25' -and $options.LoginPort -eq 8101 -and -not $options.Lan -and -not $options.NeuesKonto) 'Beitritt ohne eigenen Server'
    $options.Password.Dispose()
    # Ein laufender Server sperrt andere Betriebsarten, und zwar mit Erklärung.
    Set-LocalServer ([pscustomobject]@{ Mode = 'local'; Port = 8001; ProcessId = 0 })
    foreach ($mode in $ui.Hosting,$ui.Public) {
        $mode.IsChecked = $true
        Test-LauncherResult (-not $ui.Launch.IsEnabled -and $ui.Hint.Text -like '*Ctrl+C*') "Laufender Server erklärt: $($mode.Content)"
    }
    $ui.Joining.IsChecked = $true
    Test-LauncherResult $ui.Launch.IsEnabled 'Beitreten geht trotz laufendem Server'
    $ui.Local.IsChecked = $true
    Test-LauncherResult ($ui.Launch.IsEnabled -and $ui.Hint.Text -like 'The server is already running*') 'Dieselbe Betriebsart geht weiter'
    Set-LocalServer ([pscustomobject]@{ Mode = 'local'; Port = 8001; ProcessId = 0; NewerSources = $true })
    Update-Launcher
    Test-LauncherResult ($ui.Launch.IsEnabled -and $ui.Hint.Text -like '*old server*Ctrl+C*') 'Warnung bei neuerem Servercode'
    $ui.Public.IsChecked = $true
    Set-LocalServer $null
    Update-Launcher
    Test-LauncherResult ($ui.Launch.IsEnabled -and $ui.Launch.Content -eq 'Start game') 'Nach dem Ende des Servers wieder frei'

    # Remembered values, in a file of their own.
    $last = Join-Path ([IO.Path]::GetTempPath()) "cloudrise-launcher-$([guid]::NewGuid().ToString('N')).json"
    function Reset-LauncherFields {
        $ui.Local.IsChecked = $true
        foreach ($field in 'Invitation','Server','Port','LoginPort','Fingerprint','Reach') { $ui[$field].Text = '' }
        $ui.Manual.IsChecked = $false
        $ui.OnlyServer.IsChecked = $false
        $ui.Secret.Clear()
        $state.Names = @{ Local = 'local'; Host = 'local'; Join = '' }
        Restore-LauncherValues
        $state.Group = Get-LauncherGroup
        $ui.Account.Text = $state.Names[$state.Group]
        Update-Launcher
    }
    function Save-TestStart {
        $options = Get-LaunchOptions
        $null = Save-LauncherValues $options
        if ($options.Password) { $options.Password.Dispose() }
    }
    try {
        $ui.Public.IsChecked = $true
        $ui.Create.IsChecked = $false
        $ui.Account.Text = 'Wirt'
        $ui.Reach.Text = 'spiel.example.org'
        $ui.OnlyServer.IsChecked = $true
        $ui.Secret.Password = 'Geheim für Wirt'
        Save-TestStart
        Reset-LauncherFields
        Test-LauncherResult ($ui.Public.IsChecked -and $ui.Account.Text -eq 'Wirt' -and $ui.Reach.Text -eq 'spiel.example.org' -and $ui.OnlyServer.IsChecked) 'Host values come back'
        Test-LauncherResult ($ui.Secret.Password -ceq 'Geheim für Wirt') 'Host password comes back'
        $ui.Joining.IsChecked = $true
        Test-LauncherResult ($ui.Account.Text -eq '' -and $ui.Secret.SecurePassword.Length -eq 0) 'Host values stay out of Join'
        $ui.Invitation.Text = $code
        $ui.Account.Text = 'Anna'
        $ui.Secret.Password = 'Geheim für Anna'
        Save-TestStart
        Reset-LauncherFields
        Test-LauncherResult ($ui.Joining.IsChecked -and $ui.Account.Text -eq 'Anna' -and $ui.Server.Text -eq 'spiel.example.org' -and $ui.Port.Text -eq '9001' -and
            $ui.LoginPort.Text -eq '9101' -and $ui.Fingerprint.Text -eq 'AB' * 32 -and $ui.Secret.Password -ceq 'Geheim für Anna') 'Join values come back'
        Test-LauncherResult ($ui.Invitation.Text -eq $code -and $ui.Hint.Text -like 'Your last server*') 'The saved server is visible as an invitation'
        $text = [IO.File]::ReadAllText($last)
        Test-LauncherResult ($text -notlike '*Geheim*') 'No password in plain text'
        $ui.Hosting.IsChecked = $true
        Test-LauncherResult ($ui.Account.Text -eq 'Wirt' -and $ui.Secret.Password -ceq 'Geheim für Wirt') 'Join leaves the host values alone'
        $ui.Joining.IsChecked = $true
        $ui.Server.Text = 'fremd.example.org'
        Test-LauncherResult ($ui.Secret.SecurePassword.Length -eq 0) 'Saved password is not offered to another server'
        $ui.Server.Text = 'spiel.example.org'
        Test-LauncherResult ($ui.Secret.Password -ceq 'Geheim für Anna') 'Saved password returns with its server'
        $ui.Account.Text = 'Berta'
        Test-LauncherResult ($ui.Secret.SecurePassword.Length -eq 0) 'Saved password is not offered to another account'
        $ui.Secret.Password = 'Selbst getippt'
        $ui.Account.Text = 'Bertha'
        Test-LauncherResult ($ui.Secret.Password -ceq 'Selbst getippt') 'A typed password stays'
        $ui.Keep.IsChecked = $false
        $ui.Keep.RaiseEvent((New-Object Windows.RoutedEventArgs([Windows.Controls.Primitives.ButtonBase]::ClickEvent)))
        Test-LauncherResult ([IO.File]::ReadAllText($last) -notlike '*Secret*') 'Unticking deletes saved passwords'
        Reset-LauncherFields
        Test-LauncherResult ($ui.Account.Text -eq 'Anna' -and -not $ui.Keep.IsChecked -and $ui.Secret.SecurePassword.Length -eq 0) 'Everything else stays without the password'
        [IO.File]::WriteAllText($last, '{"Server":"alt.example.org","Port":8001,"LoginPort":8101,"Account":"Alt"}')
        $servers = "$last.servers"
        Reset-LauncherFields
        Test-LauncherResult ($ui.Joining.IsChecked -and $ui.Server.Text -eq 'alt.example.org' -and $ui.Account.Text -eq 'Alt' -and $ui.Manual.IsChecked) 'File of an older version is read'
        [IO.File]::WriteAllText($servers, '{"alt.example.org:8101":"' + 'CD' * 32 + '"}')
        Reset-LauncherFields
        Test-LauncherResult ($ui.Invitation.Text -eq ('cloudrise:alt.example.org:8001:8101:' + 'CD' * 32) -and -not $ui.Manual.IsChecked) 'A known fingerprint completes the invitation'
        [IO.File]::WriteAllText($last, '{broken')
        Reset-LauncherFields
        Test-LauncherResult ($ui.Local.IsChecked -and $ui.Account.Text -eq 'local') 'Damaged file is ignored'
    }
    finally { Remove-Item -LiteralPath $last, "$last.servers" -ErrorAction SilentlyContinue }
    $window.Close()
    return
}
$watch.Start()
[void]$window.ShowDialog()
$watch.Stop()
