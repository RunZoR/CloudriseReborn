# Makes the game pack: one file with what a server without the game needs from it, for example in a container. See docs/HOSTING.md#docker
param(
    [string]$Client = '',      # folder of the game, if it is not found by itself
    [string]$Output = ''       # the file, normally game\game.pack beside compose.yaml
)
$ErrorActionPreference = 'Stop'
if (-not $Output) { $Output = Join-Path $PSScriptRoot 'game\game.pack' }
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
# A folder of its own for the build: a running game server holds the files of the normal one.
try { $exe = & (Join-Path $PSScriptRoot 'get-server.ps1') -Output (Join-Path $PSScriptRoot 'server\bin\Pack') }
catch { Write-Host $_.Exception.Message -ForegroundColor Red; exit 1 }
$more = @()
if ($Client) { $more += '--client', $Client }
& $exe --make-pack $Output --data (Join-Path $PSScriptRoot 'data') @more
exit $LASTEXITCODE
