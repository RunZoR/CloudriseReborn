# Starts an unpacked download the way a new owner would, as far as that is possible without the game. Needs no installed .NET.
param([Parameter(Mandatory)][string]$Folder, [string]$Server = 'server/bin/Release/net10.0/CloudriseReborn.exe')
$ErrorActionPreference = 'Stop'
$Folder = (Resolve-Path $Folder).Path
$exe = Join-Path $Folder $Server
$data = Join-Path ([IO.Path]::GetTempPath()) "cloudrise-try-$([guid]::NewGuid().ToString('N'))"
function Test-Step([string]$What, [bool]$Passed) { if (-not $Passed) { throw "FAILED: $What" }; Write-Host "ok  $What" }
# The error output of a program must not end the script on its own.
function Invoke-Server { $ErrorActionPreference = 'Continue'; & $exe @args 2>&1 | ForEach-Object { "$_" } }

Push-Location $Folder
try {
    Invoke-Server --check-config --data $data | Out-Null
    Test-Step 'the server runs and accepts the default settings' ($LASTEXITCODE -eq 0)
    $info = Invoke-Server --start-info --data $data | ConvertFrom-Json
    Test-Step 'without a switch it stays on this computer' ($info.Mode -eq 'local' -and $info.Address -eq '127.0.0.1')
    $secret = [guid]::NewGuid().ToString('N')
    $secret | & $exe --create-admin tester --data $data | Out-Null
    Test-Step 'an account can be created, so the database works' ($LASTEXITCODE -eq 0)
    Test-Step 'the account is listed as administrator' ((Invoke-Server --list-accounts --data $data | Out-String) -match "tester\tadmin")
    Test-Step 'the certificate has a fingerprint' ((Invoke-Server --fingerprint --data $data | Out-String).Trim() -match '^[0-9A-F]{64}$')
    # The folder without a game keeps a computer that has one from starting for real.
    $answer = Invoke-Server --data $data --client $data | Out-String
    Test-Step 'without the game it says what is missing' ($LASTEXITCODE -eq 2 -and $answer -match 'was not found|game data is missing')
    Test-Step 'the boss fights are included' (@(Get-ChildItem (Join-Path $Folder 'bosses') -Filter *.json).Count -gt 0)
    if (Test-Path (Join-Path $Folder 'launcher.ps1')) {
        powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $Folder 'launcher.ps1') -Selbsttest
        Test-Step 'the launcher passes its self-test' ($LASTEXITCODE -eq 0)
    }
}
finally {
    Pop-Location
    if (Test-Path $data) { Remove-Item -Recurse -Force $data }
}
# The last program was meant to fail. Its code must not become the one of this script.
exit 0
