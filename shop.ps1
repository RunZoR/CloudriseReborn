# Shop-Verwaltung im Browser. Baut den Server, falls noch nicht geschehen, und öffnet die Seite. Ein laufender Server darf weiterlaufen.
param([int]$Port = 0, [switch]$NoBrowser)
$ErrorActionPreference = 'Stop'
$sdk = if (Get-Command dotnet -ErrorAction SilentlyContinue) { dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 10 } }
if (-not $sdk) { Write-Host 'Es fehlt das .NET 10 SDK: https://dotnet.microsoft.com/download/dotnet/10.0' -ForegroundColor Red; exit 1 }
Write-Host 'Shop-Verwaltung wird gebaut ... / building ...'
$build = dotnet build (Join-Path $PSScriptRoot 'server') -c Release -v q --nologo
if ($LASTEXITCODE -ne 0) {
    $build | Out-Host
    Write-Host 'Bauen ging nicht. Nach einem Update zuerst den laufenden Server beenden. / Stop the running server first after an update.' -ForegroundColor Red
    exit 1
}
$exe = Join-Path $PSScriptRoot 'server\bin\Release\net10.0\CloudriseReborn.exe'
$more = @()
if ($Port) { $more += '--shop-port', $Port }
if ($NoBrowser) { $more += '--no-browser' }
& $exe --shop-admin --data (Join-Path $PSScriptRoot 'data') @more
exit $LASTEXITCODE
