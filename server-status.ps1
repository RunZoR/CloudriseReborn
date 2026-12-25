# Nur der laufende Server kennt seinen Modus. Ohne laufenden Server gibt es keine Antwort.
param([string]$Data = (Join-Path $PSScriptRoot 'data'))
$exe = Join-Path $PSScriptRoot 'server\bin\Release\net10.0\CloudriseReborn.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { return }
# --check-config verhindert bei einer alten EXE, dass eine Statusabfrage den Server startet.
$answer = & $exe --status --check-config --data $Data
if ($LASTEXITCODE -eq 3) { return }
if ($LASTEXITCODE -ne 0) { throw 'Der laufende Server konnte nicht abgefragt werden.' }
if ($answer) { $answer | ConvertFrom-Json }
