# Exercises Windows startup with local fixtures. Run with Windows PowerShell 5.1.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$temp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$work = Join-Path $temp "Cloudrise fresh install $([guid]::NewGuid().ToString('N'))"
$bin = 'server/bin/Release/net10.0'
$failures = [Collections.Generic.List[string]]::new()

function Test-Step([string]$Name, [scriptblock]$Run) {
    try { & $Run; Write-Host "ok  $Name" }
    catch {
        $failures.Add("$Name - $($_.Exception.Message)")
        Write-Host "FAIL  $($failures[$failures.Count - 1])"
    }
}

function Assert-Equal($Actual, $Expected) {
    if ($Actual -cne $Expected) { throw "Expected '$Expected', got '$Actual'." }
}

function Assert-Error([scriptblock]$Run, [string]$Message) {
    try { $null = & $Run }
    catch {
        if ($_.Exception.Message -like $Message) { return }
        throw "Expected '$Message', got '$($_.Exception.Message)'."
    }
    throw "Expected '$Message', but the command succeeded."
}

function New-Install([string]$Name, [switch]$Source) {
    $place = Join-Path $work $Name
    New-Item -ItemType Directory (Join-Path $place $bin) | Out-Null
    foreach ($script in 'get-server.ps1', 'start.ps1', 'server-status.ps1') {
        Copy-Item -LiteralPath (Join-Path $root $script) -Destination $place
    }
    if ($Source) { New-Item -ItemType File (Join-Path $place 'server/CloudriseReborn.csproj') | Out-Null }
    return $place
}

# These commands shadow the real SDK, HTTP operations and the process launch in the copied scripts.
function dotnet {
    $sdkConfig.Probes++
    if ($args[0] -eq '--list-sdks') { return $sdkConfig.Versions }
    Assert-Equal $args[0] 'build'
    Assert-Equal $PWD.Path $clone
    Assert-Equal $args[1] (Join-Path $clone 'server')
    Assert-Equal $args[7] '-o'
    Assert-Equal $args[8] $buildOutput
    Copy-Item -LiteralPath $stub -Destination (Join-Path $buildOutput 'CloudriseReborn.exe')
    $global:LASTEXITCODE = 0
}

function Invoke-RestMethod($Uri, $TimeoutSec, [switch]$UseBasicParsing, $UserAgent) {
    $releaseInfo.Lookups++
    Assert-Equal $Uri 'https://api.github.com/repos/RunZoR/CloudriseReborn/releases/latest'
    if ($releaseInfo.Offline) { throw 'Fixture release unavailable' }
    return @{ tag_name = 'v-fixture'; assets = @(
        [pscustomobject]@{
            name = 'CloudriseReborn-windows-x64.zip'
            digest = "sha256:$($releaseInfo.Digest)"
            browser_download_url = 'fixture://windows'
            size = (Get-Item -LiteralPath $releaseInfo.Zip).Length
        }
    ) }
}

function Invoke-WebRequest($Uri, $OutFile, $TimeoutSec, [switch]$UseBasicParsing, $UserAgent) {
    $releaseInfo.Downloads++
    Assert-Equal $Uri 'fixture://windows'
    Copy-Item -LiteralPath $releaseInfo.Zip -Destination $OutFile
}

function Start-Process($FilePath, $ArgumentList, $WorkingDirectory, [switch]$PassThru) {
    Assert-Equal $FilePath (Join-Path $package "$bin/CloudriseReborn.exe")
    Assert-Equal $WorkingDirectory $package
    Assert-Equal $ArgumentList ('--data "' + (Join-Path $package 'data') + '" --port 8001 --login-port 8101')
    throw 'Fixture intercepted server launch'
}

$sdkConfig = @{ Probes = 0; Versions = "10.0.100 [$work\Fixture SDK]" }
$releaseInfo = @{ Lookups = 0; Downloads = 0; Offline = $false; Digest = '' }
$oldExit = $global:LASTEXITCODE
$oldProtocol = [Net.ServicePointManager]::SecurityProtocol
New-Item -ItemType Directory $work | Out-Null
try {
    $package = New-Install 'Unpacked Windows release'
    $clone = New-Install 'Source checkout' -Source
    $fresh = New-Install 'Source without a build' -Source
    $caller = Join-Path $work 'Caller directory'
    $buildOutput = Join-Path $caller 'Build output'
    $game = Join-Path $work 'Fixture game folder'
    New-Item -ItemType Directory $buildOutput, (Join-Path $game 'bin64'), (Join-Path $game 'data') | Out-Null
    New-Item -ItemType File (Join-Path $game 'bin64/gujianol.exe') | Out-Null

    # A local executable exercises native argument passing. It has no networking and only answers startup probes.
    $stub = Join-Path $work 'FixtureServer.exe'
    Add-Type -OutputAssembly $stub -OutputType ConsoleApplication -TypeDefinition @'
using System;
using System.IO;

public static class FixtureServer
{
    public static int Main(string[] args)
    {
        if (args.Length == 4 && args[0] == "--status" &&
            args[1] == "--check-config" && args[2] == "--data") return 3;
        if (args.Length < 3 || args[1] != "--data") return 7;
        string data = args[2];
        if (args[0] == "--start-info" && args.Length == 3)
        {
            Console.WriteLine("{\"Mode\":\"local\",\"Address\":\"127.0.0.1\",\"Port\":8001,\"LoginPort\":8101}");
            return 0;
        }
        if (args[0] != "--find-client" || args.Length != 5 || args[3] != "--client") return 7;
        string client = args[4];
        if (!File.Exists(Path.Combine(client, @"bin64\gujianol.exe")) ||
            !File.Exists(Path.Combine(client, @"data\_index"))) return 2;
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, "client-path.txt"), client);
        return 0;
    }
}
'@
    $packageExe = Join-Path $package "$bin/CloudriseReborn.exe"
    Test-Step 'incomplete extracted release asks for the whole download' {
        Assert-Error { & (Join-Path $package 'get-server.ps1') } '*unpack the whole download*'
    }
    Copy-Item -LiteralPath $stub -Destination $packageExe
    Test-Step 'extracted release skips both SDK and download' {
        Assert-Equal (& (Join-Path $package 'get-server.ps1')) $packageExe
        Assert-Equal $sdkConfig.Probes 0
        Assert-Equal $releaseInfo.Lookups 0
    }

    Push-Location $caller
    try {
        Test-Step 'SDK builds from the checkout and respects a relative output path with spaces' {
            $result = & (Join-Path $clone 'get-server.ps1') -Output 'Build output'
            Assert-Equal (Get-Item -LiteralPath $result).FullName (Join-Path $buildOutput 'CloudriseReborn.exe')
            Assert-Equal $PWD.Path $caller
            Assert-Equal $releaseInfo.Lookups 0
        }
    }
    finally { Pop-Location }

    $sdkConfig.Versions = "9.0.100 [$work\Fixture SDK]"
    $payload = Join-Path $work "Archive staging/CloudriseReborn/$bin"
    New-Item -ItemType Directory $payload | Out-Null
    Copy-Item -LiteralPath $stub -Destination (Join-Path $payload 'CloudriseReborn.exe')
    New-Item -ItemType File (Join-Path $payload 'CloudriseReborn.dll') | Out-Null
    $releaseInfo.Zip = Join-Path $work 'Offline release.zip'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory((Join-Path $work 'Archive staging'), $releaseInfo.Zip)

    Test-Step 'a bad release checksum is reported with the SDK alternative' {
        $releaseInfo.Digest = '0' * 64
        Assert-Error { & (Join-Path $fresh 'get-server.ps1') } '*download is damaged*install the .NET 10 SDK*'
        Assert-Equal (Test-Path -LiteralPath (Join-Path $fresh "$bin/CloudriseReborn.exe")) $false
    }
    Test-Step 'an older SDK selects the Windows release and reuses the same tag' {
        $releaseInfo.Digest = (Get-FileHash -LiteralPath $releaseInfo.Zip -Algorithm SHA256).Hash
        $expectedExe = Join-Path $fresh "$bin/CloudriseReborn.exe"
        Assert-Equal (& (Join-Path $fresh 'get-server.ps1')) $expectedExe
        Assert-Equal ([IO.File]::ReadAllText((Join-Path $fresh "$bin/release.txt"))) 'v-fixture'
        $downloads = $releaseInfo.Downloads
        Assert-Equal (& (Join-Path $fresh 'get-server.ps1')) $expectedExe
        Assert-Equal $releaseInfo.Downloads $downloads
    }
    Test-Step 'an unavailable release gives a fresh checkout a recovery message' {
        $releaseInfo.Offline = $true
        Assert-Error { & (Join-Path $clone 'get-server.ps1') } '*Fixture release unavailable*install the .NET 10 SDK*'
    }
    Test-Step 'an unavailable release leaves an existing server usable' {
        Assert-Equal (& (Join-Path $fresh 'get-server.ps1')) (Join-Path $fresh "$bin/CloudriseReborn.exe")
    }
    Test-Step 'missing game index is named in the startup error' {
        Assert-Error { & (Join-Path $package 'start.ps1') -Fenster -ServerOnly -Client $game } '*bin64\gujianol.exe*data\_index*'
    }
    Test-Step 'a valid game folder with spaces is passed intact and remembered' {
        New-Item -ItemType File (Join-Path $game 'data/_index') | Out-Null
        Assert-Error { & (Join-Path $package 'start.ps1') -Fenster -ServerOnly -Client $game } 'Fixture intercepted server launch'
        Assert-Equal ([IO.File]::ReadAllText((Join-Path $package 'data/client-path.txt'))) $game
    }
    Test-Step 'a packaged join with no helper or saved folder asks for the game before login' {
        $join = New-Install 'Unpacked Windows release for guest'
        Set-Content -LiteralPath (Join-Path $join 'login.ps1') -Value "throw 'Unexpected login attempt'"
        Assert-Error { & (Join-Path $join 'start.ps1') -Fenster -Server fixture.invalid -Account guest } '*Please choose the game folder*'
    }
}
finally {
    [Net.ServicePointManager]::SecurityProtocol = $oldProtocol
    $global:LASTEXITCODE = $oldExit
    $resolved = (Resolve-Path -LiteralPath $work).Path
    if ([IO.Path]::GetDirectoryName($resolved).TrimEnd('\') -ne $temp.TrimEnd('\') -or
        [IO.Path]::GetFileName($resolved) -notlike 'Cloudrise fresh install *') { throw "Refusing to remove $resolved" }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
if ($failures.Count) { throw "$($failures.Count) Windows startup check(s) failed." }
