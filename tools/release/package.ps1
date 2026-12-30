# Builds the downloads of a release: a ZIP for Windows and a tar.gz for Linux, both with .NET inside.
# Only files that are committed and the freshly built server go in. Game data never does, every server reads it from the owner's own game.
param(
    [string]$Output = 'publish/release',
    [string]$Version = 'local',
    [ValidateSet('win-x64', 'linux-x64')][string[]]$Runtime = @('win-x64', 'linux-x64')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$out = [IO.Path]::GetFullPath([IO.Path]::Combine($root, $Output))
$commit = git -C $root rev-parse HEAD
$common = 'bosses', 'docs', 'LICENSE', 'README.md', 'README.de.md', 'CHANGELOG.md', 'AGENTS.md', 'server.example.json', 'compose.yaml'
$windows = 'launcher.cmd', 'launcher.ps1', 'launcher.xaml', 'start.cmd', 'start.ps1', 'get-server.ps1', 'start-client.ps1', 'login.ps1', 'server-status.ps1', 'shop.cmd', 'shop.ps1', 'tunnel.ps1'
# The scripts look for the server where a build from source puts it.
$place = @{ 'win-x64' = 'server/bin/Release/net10.0'; 'linux-x64' = 'app' }
$never = '(^|/)(data|content|analyse|\.git)/|\.(db|db-wal|db-shm|pfx|log|bin|bak|pdb|env)$|(^|/)(oo2|players|server\.json|client-path)[^/]*$'

New-Item -ItemType Directory -Force $out | Out-Null
foreach ($rid in $Runtime) {
    $work = Join-Path $out "work-$rid"
    if (Test-Path $work) { Remove-Item -Recurse -Force $work }
    $folder = Join-Path $work 'CloudriseReborn'
    New-Item -ItemType Directory $folder | Out-Null

    $wanted = $common + $(if ($rid -eq 'win-x64') { $windows })
    foreach ($file in & git -C $root -c core.quotepath=off ls-files -- $wanted) {
        $to = Join-Path $folder $file
        New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
        Copy-Item (Join-Path $root $file) $to
    }
    # The game data of a download only fits the image of the same version.
    if ($Version -ne 'local') {
        $compose = Join-Path $folder 'compose.yaml'
        [IO.File]::WriteAllText($compose, [IO.File]::ReadAllText($compose).Replace('cloudrisereborn:latest', "cloudrisereborn:$Version"))
    }
    dotnet publish (Join-Path $root 'server') -c Release -r $rid --self-contained -p:DebugType=none -o (Join-Path $folder $place[$rid]) --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "The server for $rid could not be built." }
    Set-Content (Join-Path $folder 'VERSION.txt') "CloudriseReborn $Version`nSource: https://github.com/RunZoR/CloudriseReborn/tree/$commit"

    $files = Get-ChildItem $folder -Recurse -File -Force | ForEach-Object { $_.FullName.Substring($folder.Length + 1).Replace('\', '/') }
    $bad = $files | Where-Object { $_ -match $never }
    if ($bad) { throw "These files must not be published:`n$($bad -join "`n")" }

    if ($rid -eq 'win-x64') {
        $file = Join-Path $out 'CloudriseReborn-windows-x64.zip'
        if (Test-Path $file) { Remove-Item $file }
        [IO.Compression.ZipFile]::CreateFromDirectory($work, $file)
    }
    else {
        $file = Join-Path $out 'CloudriseReborn-linux-x64.tar.gz'
        Push-Location $out # GNU tar takes the colon of a Windows path for another computer
        try { tar -czf (Split-Path $file -Leaf) -C "work-$rid" CloudriseReborn } finally { Pop-Location }
        if ($LASTEXITCODE -ne 0) { throw 'The archive for Linux could not be written.' }
    }
    Remove-Item -Recurse -Force $work
    Write-Host "$file ($($files.Count) files, $([math]::Round((Get-Item $file).Length / 1MB)) MB)"
}
