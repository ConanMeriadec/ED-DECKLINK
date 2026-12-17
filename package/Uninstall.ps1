# ED-DECKLINK - uninstaller v1.1.1
param([switch]$Yes)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$sd = Join-Path $env:APPDATA 'HotSpot\StreamDock'
$plugDir = Join-Path $sd 'plugins\com.conandecklink.elite.sdPlugin'
$oldPlugDir = Join-Path $sd 'plugins\com.mhwlng.elite.sdPlugin'
$profDir = Join-Path $sd 'profiles'
$ids = @('MD8P7LDG-6QIT-NIK3-TMVU-6782ZHBCKBFF.sdProfile','K7C2QXPD-4MNB-8RTZ-1WVA-9XEH5LGJ3UYS.sdProfile','R5FLB3JG-C5OP-ZPMN-59DH-H3Q8XPQXQRMJ.sdProfile','CHFVO0LT-HQ99-IXKG-BFEU-P5YXQG57MAEM.sdProfile','RH1N0S7V-5A3C-4E8B-9D21-7F6A0C2B1E94.sdProfile','BEEPSC01-7Q2K-4M8N-P3X5-Z9W2R6T1Y4HD.sdProfile','N0MAD5C1-L4ND-ER01-7K3P-Q9W2X6T1Y4HD.sdProfile')

Write-Host ''
Write-Host '=== Desinstallation / Uninstall - ED-DECKLINK ===' -ForegroundColor Cyan
if (-not $Yes) {
    $a = Read-Host 'Supprimer le plugin ED-DECKLINK et ses scenes Elite ? / Remove the ED-DECKLINK plugin and its Elite scenes? (O/Y = oui/yes)'
    if ($a -notmatch '^[OoYy]') { Write-Host 'Annule / Cancelled.'; exit 0 }
}
while ($true) {
    $p = @(Get-Process | Where-Object { $_.ProcessName -match 'StreamDock|HotSpot|VSD ?Craft|Soomfon|Mars ?Gaming|MSD ?Software' })
    if ($p.Count -eq 0) { break }
    if ($Yes) { Write-Host '##ERROR streamdock-running'; exit 3 }
    Write-Host 'Fermez StreamDock completement puis appuyez sur Entree. / Quit StreamDock completely, then press Enter.'
    [void](Read-Host)
}
Get-Process | Where-Object { $_.ProcessName -like 'com.mhwlng.elite*' -or $_.ProcessName -like 'com.conandecklink.elite*' } | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 800
if (Test-Path $plugDir) { Remove-Item $plugDir -Recurse -Force }
if (Test-Path $oldPlugDir) { Remove-Item $oldPlugDir -Recurse -Force }
# Pack d'icones ED-DECKLINK / ED-DECKLINK icon pack
$iconDir = Join-Path $sd 'icons\com.conandecklink.elite.icons.sdIconPack'
if (Test-Path $iconDir) { Remove-Item $iconDir -Recurse -Force }
foreach ($i in $ids) { $d = Join-Path $profDir $i; if (Test-Path $d) { Remove-Item $d -Recurse -Force } }
# Scenes Elite des autres claviers (installees par le plugin) / Elite scenes of the other keyboards
foreach ($m in Get-ChildItem $profDir -Directory -Filter '*.sdProfile') {
    $mf = Join-Path $m.FullName 'manifest.json'
    if ((Test-Path $mf) -and [IO.File]::ReadAllText($mf) -match '"InstalledByPluginUUID"\s*:\s*"com\.conandecklink\.elite\.sdPlugin"') { Remove-Item $m.FullName -Recurse -Force }
}
# Reglages du BEEPER (amis, sons, volumes) / BEEPER settings (friends, sounds, volumes)
foreach ($n in @('ED-DECKLINK', 'EliteStreamDock')) { $d = Join-Path $env:LOCALAPPDATA $n; if (Test-Path $d) { Remove-Item $d -Recurse -Force } }
Write-Host 'Termine / Done.'
if ($Yes) { Write-Host '##DONE 0' }
