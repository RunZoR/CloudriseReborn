# Opens the window of the game master in the browser: buttons for travelling, dungeons and equipment while the server runs on this PC.
$ErrorActionPreference = 'Stop'
$running = & (Join-Path $PSScriptRoot 'server-status.ps1')
$file = Join-Path $PSScriptRoot 'data\shop-key.txt'
if (-not $running) { Write-Host 'The server is not running. Start it first with launcher.cmd or start.cmd.' -ForegroundColor Red; exit 1 }
if (-not (Test-Path -LiteralPath $file)) { Write-Host 'The page is switched off: shopPage in data\server.json.' -ForegroundColor Red; exit 1 }
$port = [Math]::Min($running.Port + 200, 65535)
Start-Process "http://127.0.0.1:$port/master#$([IO.File]::ReadAllText($file).Trim())"
Write-Host 'The window of the game master opens in your browser. Log in to the game with your character, then its buttons appear.'
