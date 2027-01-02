# Makes sure the server program is there and returns its path. start.ps1 and shop.ps1 use it.
# A download from the releases brings it. With the sources and the .NET SDK it is built. With the sources alone the newest release of $source is fetched,
# if one is named. A version of one's own names none: it would be replaced by another server without a word.
param(
    [string]$Output = '',      # build into another folder, because a running server holds the files of the normal one
    [switch]$Quiet             # started by the launcher: put the reason of a failed build into the error
)
$ErrorActionPreference = 'Stop'
$source = 'RunZoR/CloudriseReborn' # a version of one's own empties this, or it would be replaced by another server
$folder = Join-Path $PSScriptRoot 'server\bin\Release\net10.0'
$exe = Join-Path $folder 'CloudriseReborn.exe'
$note = Join-Path $folder 'release.txt'       # only a fetched server has it, a build of one's own replaces nothing by itself

if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'server\CloudriseReborn.csproj'))) {
    if (-not (Test-Path -LiteralPath $exe)) { throw 'The server is missing. Please unpack the whole download again.' }
    return $exe
}

$sdk = if (Get-Command dotnet -ErrorAction SilentlyContinue) { dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 10 } }
if ($sdk) {
    Write-Host 'Building the server ...'
    if ($Output) {
        $Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
        $exe = Join-Path $Output 'CloudriseReborn.exe'
    }
    # What a release left behind does not belong to a build of one's own.
    elseif (Test-Path -LiteralPath $note) { Remove-Item -LiteralPath $folder -Recurse -Force }
    $more = if ($Output) { @('-o', $Output) } else { @() }
    # The SDK looks for global.json from the working directory.
    Push-Location -LiteralPath $PSScriptRoot
    try { $build = dotnet build (Join-Path $PSScriptRoot 'server') -c Release -v q --nologo @more }
    finally { Pop-Location }
    if ($LASTEXITCODE -ne 0) {
        if ($Quiet) { throw "The server could not be built. Run start.cmd for details.`n$($build | Select-Object -Last 3 | Out-String)" }
        $build | Out-Host
        throw 'The server could not be built.'
    }
    return $exe
}

if (-not $source) {
    if (-not (Test-Path -LiteralPath $exe)) { throw 'The .NET 10 SDK is missing: https://dotnet.microsoft.com/download/dotnet/10.0' }
    Write-Warning 'The .NET 10 SDK is missing. Using the server that is already here.'
    return $exe
}
$have = if ((Test-Path -LiteralPath $exe) -and (Test-Path -LiteralPath $note)) { [IO.File]::ReadAllText($note).Trim() } else { '' }
# The shop next to a running server uses the same files, they cannot be replaced now.
if ($Output -and (Test-Path -LiteralPath $exe)) { return $exe }
$work = Join-Path $PSScriptRoot 'server\bin\download'
try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $ProgressPreference = 'SilentlyContinue'  # Windows PowerShell 5 loads many times slower with it
    $agent = @{ UseBasicParsing = $true; UserAgent = 'CloudriseReborn-launcher' }
    $latest = Invoke-RestMethod "https://api.github.com/repos/$source/releases/latest" -TimeoutSec 20 @agent
    if ($have -eq $latest.tag_name) { return $exe }
    $file = $latest.assets | Where-Object name -eq 'CloudriseReborn-windows-x64.zip'
    if (-not $file -or $file.digest -notmatch '\Asha256:([0-9a-f]{64})\z') { throw 'The newest release has no download for Windows.' }
    $sum = $Matches[1]
    Write-Host "No SDK for .NET 10 found. Downloading the finished server $($latest.tag_name) from GitHub ($([math]::Round($file.size / 1MB)) MB) ..."
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
    New-Item -ItemType Directory $work | Out-Null
    $zip = Join-Path $work 'server.zip'
    Invoke-WebRequest $file.browser_download_url -OutFile $zip -TimeoutSec 600 @agent
    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $sum) { throw 'The download is damaged.' }
    Expand-Archive -LiteralPath $zip -DestinationPath $work
    $fresh = Join-Path $work 'CloudriseReborn\server\bin\Release\net10.0'
    if (-not (Test-Path -LiteralPath (Join-Path $fresh 'CloudriseReborn.exe'))) { throw 'The download has no server.' }
    [IO.File]::WriteAllText((Join-Path $fresh 'release.txt'), $latest.tag_name)
    # server-status.ps1 compares this time with the sources.
    (Get-Item -LiteralPath (Join-Path $fresh 'CloudriseReborn.dll')).LastWriteTime = Get-Date
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
    New-Item -ItemType Directory -Force (Split-Path $folder) | Out-Null
    Move-Item -LiteralPath $fresh -Destination $folder
    return $exe
}
catch {
    if (-not (Test-Path -LiteralPath $exe)) {
        throw "The finished server could not be downloaded: $($_.Exception.Message)`nTry again later, or install the .NET 10 SDK to build it: https://dotnet.microsoft.com/download/dotnet/10.0"
    }
    Write-Warning "Cannot look for a newer server: $($_.Exception.Message) Using the one that is already here."
    return $exe
}
finally { if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } }
