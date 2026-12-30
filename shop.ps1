# Shop-Verwaltung im Browser. Baut den Server, falls noch nicht geschehen, und öffnet die Seite. Ein laufender Server darf weiterlaufen.
param([int]$Port = 0, [switch]$NoBrowser)
$ErrorActionPreference = 'Stop'
# A folder of its own for the build: a running game server holds the files of the normal one.
try { $exe = & (Join-Path $PSScriptRoot 'get-server.ps1') -Output (Join-Path $PSScriptRoot 'server\bin\Shop') }
catch { Write-Host "$($_.Exception.Message)`nIs the shop management already open in another window?" -ForegroundColor Red; exit 1 }
$more = @()
if ($Port) { $more += '--shop-port', $Port }
if ($NoBrowser) { $more += '--no-browser' }
& $exe --shop-admin --data (Join-Path $PSScriptRoot 'data') @more
exit $LASTEXITCODE
