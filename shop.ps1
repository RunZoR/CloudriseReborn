# Shop-Verwaltung im Browser. Baut den Server, falls noch nicht geschehen, und öffnet die Seite. Ein laufender Server darf weiterlaufen.
param([int]$Port = 0, [switch]$NoBrowser)
$ErrorActionPreference = 'Stop'
# A download from the releases brings the finished server and no sources, so there is nothing to build.
if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'server\CloudriseReborn.csproj')) {
    $sdk = if (Get-Command dotnet -ErrorAction SilentlyContinue) { dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 10 } }
    if (-not $sdk) { Write-Host 'The .NET 10 SDK is missing: https://dotnet.microsoft.com/download/dotnet/10.0' -ForegroundColor Red; exit 1 }
    Write-Host 'Building the shop management ...'
    # A folder of its own: a running game server holds the files of the normal build.
    $out = Join-Path $PSScriptRoot 'server\bin\Shop'
    $build = dotnet build (Join-Path $PSScriptRoot 'server') -c Release -v q --nologo -o $out
    if ($LASTEXITCODE -ne 0) {
        $build | Out-Host
        Write-Host 'The build failed. Is the shop management already open in another window?' -ForegroundColor Red
        exit 1
    }
}
else { $out = Join-Path $PSScriptRoot 'server\bin\Release\net10.0' }
$exe = Join-Path $out 'CloudriseReborn.exe'
$more = @()
if ($Port) { $more += '--shop-port', $Port }
if ($NoBrowser) { $more += '--no-browser' }
& $exe --shop-admin --data (Join-Path $PSScriptRoot 'data') @more
exit $LASTEXITCODE
