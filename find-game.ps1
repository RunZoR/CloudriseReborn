# Looks for the game in the libraries of Steam, as the server does (server/ClientFolder.cs). Returns nothing if it is not there.
param([string]$Steam = '')
if (-not $Steam) { try { $Steam = [string](Get-ItemProperty -LiteralPath 'HKCU:\Software\Valve\Steam' -ErrorAction Stop).SteamPath } catch { return } }
if (-not $Steam) { return }
$libraries = @($Steam)
$list = Join-Path $Steam 'steamapps\libraryfolders.vdf'
if (Test-Path -LiteralPath $list) {
    $libraries += [regex]::Matches([IO.File]::ReadAllText($list), '"path"\s+"([^"]+)"') | ForEach-Object { $_.Groups[1].Value.Replace('\\', '\') }
}
foreach ($library in $libraries) {
    $manifest = Join-Path $library 'steamapps\appmanifest_1418100.acf'
    if (-not (Test-Path -LiteralPath $manifest)) { continue }
    if ([IO.File]::ReadAllText($manifest) -notmatch '"installdir"\s+"([^"]+)"') { continue }
    $folder = Join-Path $library "steamapps\common\$($Matches[1])"
    if ((Test-Path -LiteralPath (Join-Path $folder 'bin64\gujianol.exe')) -and (Test-Path -LiteralPath (Join-Path $folder 'data\_index'))) { return $folder }
}
