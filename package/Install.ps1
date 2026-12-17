# ED-DECKLINK - Elite Dangerous plugin for StreamDock (Streonor S15) - installer v1.1.0 (universal)
# Installe le plugin ED-DECKLINK et les 7 scenes Elite / Installs the ED-DECKLINK plugin and the 7 Elite scenes
param([switch]$NoPrompt)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$sd = Join-Path $env:APPDATA 'HotSpot\StreamDock'
$plugDir = Join-Path $sd 'plugins\com.conandecklink.elite.sdPlugin'
$oldPlugDir = Join-Path $sd 'plugins\com.mhwlng.elite.sdPlugin'
$profDir = Join-Path $sd 'profiles'
$srcPlug = Join-Path $root 'plugin\com.conandecklink.elite.sdPlugin'
$srcScenes = Join-Path $root 'scenes'

function Say($fr, $en) {
    if ($NoPrompt) { Write-Host ('##FR ' + $fr); Write-Host ('##EN ' + $en) }
    else { Write-Host $fr; Write-Host ("   " + $en) -ForegroundColor DarkGray }
}
function Step($n) { if ($NoPrompt) { Write-Host ('##STEP ' + $n) } }

Write-Host ''
Write-Host '=== ED-DECKLINK v1.1.0 - Elite Dangerous pour StreamDock / for StreamDock ===' -ForegroundColor Cyan
Write-Host ''

if (-not (Test-Path $srcPlug) -or -not (Test-Path $srcScenes)) {
    Say 'ERREUR : dossiers "plugin" et "scenes" introuvables. Decompressez TOUT le zip avant de lancer ce fichier.' 'ERROR: "plugin" and "scenes" folders not found. Extract the WHOLE zip before running this file.'
    exit 1
}
if (-not (Test-Path $profDir)) {
    Say ('ERREUR : StreamDock est introuvable (' + $profDir + '). Installez et lancez StreamDock au moins une fois.') ('ERROR: StreamDock not found (' + $profDir + '). Install and start StreamDock at least once.')
    exit 1
}

# 1. StreamDock doit etre ferme / StreamDock must be closed
Step 1
while ($true) {
    $p = @(Get-Process | Where-Object { $_.ProcessName -match 'StreamDock|HotSpot|VSD ?Craft|Soomfon|Mars ?Gaming|MSD ?Software' })
    if ($p.Count -eq 0) { break }
    if ($NoPrompt) { Write-Host '##ERROR streamdock-running'; exit 3 }
    Say 'StreamDock est ouvert. Fermez-le completement (clic droit sur son icone de la zone de notification > Quitter), puis appuyez sur Entree.' 'StreamDock is running. Quit it completely (right-click its tray icon > Quit), then press Enter.'
    [void](Read-Host)
}
Get-Process | Where-Object { $_.ProcessName -like 'com.mhwlng.elite*' -or $_.ProcessName -like 'com.conandecklink.elite*' } | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 800

Step 2
# 2. Plugin
Say 'Installation du plugin ED-DECKLINK...' 'Installing the ED-DECKLINK plugin...'
New-Item -ItemType Directory -Force -Path $plugDir | Out-Null
Copy-Item -Path (Join-Path $srcPlug '*') -Destination $plugDir -Recurse -Force

# 2b. Ancien plugin "Elite Dangerous" (com.mhwlng.elite) : reprise des compteurs puis retrait
#     Previous "Elite Dangerous" plugin (com.mhwlng.elite): counters carried over, then removed
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backup = Join-Path $sd ('elite-backup-' + $stamp)
if (Test-Path $oldPlugDir) {
    foreach ($f in @('countermeasures_max.txt', 'countermeasures_premium.txt', 'ship_notoriety.txt')) {
        $src = Join-Path $oldPlugDir $f
        $dst = Join-Path $plugDir $f
        if ((Test-Path $src) -and -not (Test-Path $dst)) { Copy-Item $src $dst -Force }
    }
    New-Item -ItemType Directory -Force -Path $backup | Out-Null
    Move-Item -Path $oldPlugDir -Destination (Join-Path $backup 'com.mhwlng.elite.sdPlugin') -Force
    Say 'Ancien plugin "Elite Dangerous" remplace par ED-DECKLINK (compteurs repris, ancienne version sauvegardee).' 'Previous "Elite Dangerous" plugin replaced by ED-DECKLINK (counters kept, old version backed up).'
}

# 2c. Pack d'icones ED-DECKLINK (galerie d'icones de StreamDock et compatibles : VSD Craft, Soomfon, Mars Gaming)
#     ED-DECKLINK icon pack (icon gallery of StreamDock and compatible software)
$srcIcons = Join-Path $root 'iconpack\com.conandecklink.elite.icons.sdIconPack'
$iconDir = Join-Path $sd 'icons\com.conandecklink.elite.icons.sdIconPack'
if (Test-Path $srcIcons) {
    try {
        if (Test-Path $iconDir) { Remove-Item $iconDir -Recurse -Force }
        New-Item -ItemType Directory -Force -Path $iconDir | Out-Null
        Copy-Item -Path (Join-Path $srcIcons '*') -Destination $iconDir -Recurse -Force
        Say 'Pack d''icones ED-DECKLINK installe (galerie d''icones du logiciel du deck).' 'ED-DECKLINK icon pack installed (icon gallery of the deck software).'
    } catch {
        Say ('Pack d''icones non installe (' + $_.Exception.Message + ') : le plugin fonctionne sans.') 'Icon pack not installed: the plugin works without it.'
    }
} else {
    Say 'Pack d''icones introuvable (dossier iconpack) : non installe, le plugin fonctionne sans.' 'Icon pack not found (iconpack folder): not installed, the plugin works without it.'
}

Step 3
# 3. Claviers StreamDock branches / StreamDock keyboards
#    Lus dans config\StreamDockConfig.ini (un clavier = DeviceUUID + numero de serie), modele lu dans vos scenes existantes
$utf8 = New-Object System.Text.UTF8Encoding($false)
$md5 = [Security.Cryptography.MD5]::Create()
# Modeles qui recoivent les scenes completes (15 touches + ecran d'info, Streonor S15)
# VSD 293 V3 (VSD Craft) : meme code 20GBA9901 que le S15
$fullModels = @('20GBA9901')
$defaultModel = $fullModels[0]   # modele suppose pour un clavier non reconnu / assumed model for an unknown keyboard
$fullOrder = @('MD8P7LDG', 'K7C2QXPD', 'R5FLB3JG', 'RH1N0S7V', 'N0MAD5C1', 'CHFVO0LT', 'BEEPSC01')
$baseOrder = @('BASEMAIN', 'BASECMBT', 'BASESRV0', 'BASERHNO', 'BASENMAD', 'BASEFOOT', 'BASEBEEP')

function New-SceneId([string]$seed) {
    $b = $md5.ComputeHash([Text.Encoding]::UTF8.GetBytes($seed))
    $chars = '0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ'
    $s = -join (($b + $b) | ForEach-Object { $chars[$_ % 36] })
    return $s.Substring(0, 8) + '-' + $s.Substring(8, 4) + '-' + $s.Substring(12, 4) + '-' + $s.Substring(16, 4) + '-' + $s.Substring(20, 12)
}

# Scenes existantes : appareil de chaque scene / existing scenes: device of each scene
$known = @()
foreach ($m in Get-ChildItem $profDir -Directory -Filter '*.sdProfile') {
    $mf = Join-Path $m.FullName 'manifest.json'
    if (-not (Test-Path $mf)) { continue }
    $t = [IO.File]::ReadAllText($mf)
    $o = [pscustomobject]@{ Id = $m.Name; Uuid = ''; Serial = ''; Model = '' }
    if ($t -match '"DeviceUUID"\s*:\s*"([^"]*)"') { $o.Uuid = $Matches[1] }
    if ($t -match '"DeviceSerialNumber"\s*:\s*"([^"]*)"') { $o.Serial = $Matches[1] }
    if ($t -match '"DeviceModel"\s*:\s*"([^"]*)"') { $o.Model = $Matches[1] }
    $known += $o
}

# Claviers lus dans StreamDockConfig.ini / keyboards read from StreamDockConfig.ini
#  - [<uuid><serie>DeviceConfig] + DeviceUUID= ; le nom de section peut contenir des "_" (VSD Craft : [VSD_293SV3...])
#  - secours : [StreamDockCurrentDevice], lignes <uuid>\SerialNumber=<serie>
function Get-IniKeyboards([string]$path) {
    $list = @()
    if (-not (Test-Path $path)) { return $list }
    $lines = Get-Content $path -Encoding UTF8
    $sec = $null
    foreach ($line in $lines) {
        if ($line -match '^\[(.+)DeviceConfig\]\s*$') { $sec = $Matches[1]; continue }
        if ($line -match '^\[') { $sec = $null; continue }
        if ($sec -and $line -match '^DeviceUUID=(.+)$') {
            $u = $Matches[1].Trim()
            $secN = $sec.Replace('_', '')
            if ($secN.StartsWith($u) -and $secN.Length -gt $u.Length) {
                $sn = $secN.Substring($u.Length)
                if (-not ($list | Where-Object { $_.Uuid -eq $u -and $_.Serial -eq $sn })) {
                    $list += [pscustomobject]@{ Uuid = $u; Serial = $sn; Model = '' }
                }
            }
        }
    }
    $inCur = $false
    foreach ($line in $lines) {
        if ($line -match '^\[(.+)\]\s*$') { $inCur = ($Matches[1] -eq 'StreamDockCurrentDevice'); continue }
        if ($inCur -and $line -match '^(.+)\\SerialNumber=(.*)$') {
            $u = $Matches[1].Trim()
            $sn = $Matches[2].Trim()
            if ($u -and $sn -and -not ($list | Where-Object { $_.Uuid -eq $u -and $_.Serial -eq $sn })) {
                $list += [pscustomobject]@{ Uuid = $u; Serial = $sn; Model = '' }
            }
        }
    }
    return $list
}

$ini = Join-Path $sd 'config\StreamDockConfig.ini'
$devices = @(Get-IniKeyboards $ini)
if ($devices.Count -eq 0) {
    # Ancienne methode : un Streonor S15 trouve dans vos scenes / fallback: a Streonor S15 found in your scenes
    $k = $known | Where-Object { ($fullModels -contains $_.Model) -and $_.Serial -and $_.Serial -ne '@@SERIAL@@' } | Select-Object -First 1
    if ($k) { $devices += [pscustomobject]@{ Uuid = $k.Uuid; Serial = $k.Serial; Model = '' } }
}
foreach ($d in $devices) {
    $k = $known | Where-Object { $_.Uuid -eq $d.Uuid -and $_.Serial -eq $d.Serial -and $_.Model } | Select-Object -First 1
    if (-not $k) { $k = $known | Where-Object { $_.Uuid -eq $d.Uuid -and $_.Model } | Select-Object -First 1 }
    if ($k) { $d.Model = $k.Model }
}

# Clavier qui garde les identifiants de scene d'origine (mises a jour des anciennes versions)
$primary = $null
$installed = $known | Where-Object { $_.Id -like 'MD8P7LDG*' } | Select-Object -First 1
if ($installed) { $primary = $devices | Where-Object { ($fullModels -contains $_.Model) -and $_.Serial -eq $installed.Serial } | Select-Object -First 1 }
if (-not $primary) { $primary = $devices | Where-Object { $fullModels -contains $_.Model } | Select-Object -First 1 }

Step 4
# 4. Scenes Elite pour chaque clavier / Elite scenes for each keyboard
$escPlug = ($plugDir + '\').Replace('\', '\\')
$orderByTable = @{}
$installedCount = 0
if ($devices.Count -eq 0) {
    $iniState = $(if (Test-Path $ini) { '' } else { ' (introuvable)' })
    $iniStateEn = $(if (Test-Path $ini) { '' } else { ' (not found)' })
    Say ('ATTENTION : aucun clavier StreamDock detecte (fichier lu : ' + $ini + $iniState + '). Branchez votre clavier, creez une scene vide sur votre clavier dans le logiciel du deck, quittez-le, puis relancez Install.bat.') ('WARNING: no StreamDock keyboard found (file read: ' + $ini + $iniStateEn + '). Plug in your keyboard, create an empty scene on it in the deck software, quit the software, then run Install.bat again.')
    if ($NoPrompt) { Write-Host '##WARN no-keyboard' }
}
foreach ($d in $devices) {
    $unknown = (-not $d.Model)
    $devModel = $(if ($unknown) { $defaultModel } else { $d.Model })
    $isFull = ($unknown -or ($fullModels -contains $d.Model))
    $set = Join-Path $srcScenes ($(if ($isFull) { 'full' } else { 'base' }))
    $ord = $(if ($isFull) { $fullOrder } else { $baseOrder })
    $keep = ($isFull -and $primary -and $d.Uuid -eq $primary.Uuid -and $d.Serial -eq $primary.Serial)
    if (-not $orderByTable.ContainsKey($d.Uuid)) { $orderByTable[$d.Uuid] = New-Object System.Collections.Generic.List[string] }

    foreach ($pre in $ord) {
        $tpl = Get-ChildItem $set -Directory | Where-Object { $_.Name.StartsWith($pre) } | Select-Object -First 1
        if (-not $tpl) { continue }
        $map = @{}
        $tplId = $tpl.Name -replace '\.sdProfile$', ''
        $map[$tplId] = $(if ($keep) { $tplId } else { New-SceneId ($d.Uuid + '|' + $d.Serial + '|' + $tplId) })
        $sub = Join-Path $tpl.FullName 'profiles'
        if (Test-Path $sub) {
            foreach ($pg in Get-ChildItem $sub -Directory) {
                $pgId = $pg.Name -replace '\.sdProfile$', ''
                $map[$pgId] = $(if ($keep) { $pgId } else { New-SceneId ($d.Uuid + '|' + $d.Serial + '|' + $pgId) })
            }
        }
        $dest = Join-Path $profDir ($map[$tplId] + '.sdProfile')
        if (Test-Path $dest) {
            New-Item -ItemType Directory -Force -Path $backup | Out-Null
            Move-Item -Path $dest -Destination (Join-Path $backup (Split-Path $dest -Leaf)) -Force
        }
        Copy-Item -Path $tpl.FullName -Destination $dest -Recurse -Force
        $dsub = Join-Path $dest 'profiles'
        if ((Test-Path $dsub) -and -not $keep) {
            foreach ($pg in Get-ChildItem $dsub -Directory) {
                $pgId = $pg.Name -replace '\.sdProfile$', ''
                Rename-Item -Path $pg.FullName -NewName ($map[$pgId] + '.sdProfile')
            }
        }
        foreach ($f in Get-ChildItem $dest -Recurse -Filter 'manifest.json') {
            $txt = [IO.File]::ReadAllText($f.FullName)
            $txt = $txt.Replace('@@PLUGINDIR@@', $escPlug).Replace('@@SERIAL@@', $d.Serial).Replace('@@DEVICEUUID@@', $d.Uuid).Replace('@@DEVICEMODEL@@', $devModel)
            foreach ($k in $map.Keys) { if ($map[$k] -ne $k) { $txt = $txt.Replace($k, $map[$k]) } }
            [IO.File]::WriteAllText($f.FullName, $txt, $utf8)
        }
        $orderByTable[$d.Uuid].Add($map[$tplId] + '.sdProfile')
        $installedCount++
    }
    if ($unknown) {
        Say ('Clavier ' + $d.Uuid + ' (' + $d.Serial + ') : modele non reconnu, scenes completes installees (modele S15 suppose). Si elles n''apparaissent pas, creez une scene vide sur ce clavier puis relancez l''installation.') ('Keyboard ' + $d.Uuid + ': model not recognised, full scenes installed (S15 model assumed). If they do not appear, create an empty scene on this keyboard then run the installation again.')
        if ($NoPrompt) { Write-Host ('##WARN unknown-model ' + $d.Uuid) }
    } elseif ($isFull) {
        Say ('Clavier ' + $d.Uuid + ' (' + $d.Serial + ') : 7 scenes Elite completes installees.') ('Keyboard ' + $d.Uuid + ': 7 full Elite scenes installed.')
    } else {
        Say ('Clavier ' + $d.Uuid + ' (' + $d.Serial + ') : 7 scenes Elite de base installees (Auto Scene + BEEPER) : placez-y vos touches.') ('Keyboard ' + $d.Uuid + ': 7 basic Elite scenes installed (Auto Scene + BEEPER): add your own keys.')
    }
}

Step 5
# 4b. Vos propres scenes : les touches de l'ancien plugin passent a ED-DECKLINK
#     Your own scenes: keys from the previous plugin are moved to ED-DECKLINK
$eliteIds = @('MD8P7LDG','K7C2QXPD','R5FLB3JG','RH1N0S7V','CHFVO0LT','BEEPSC01','N0MAD5C1')
$newLogo = Join-Path $plugDir 'Images\AutoScene.png'
# ancien logo Elite Dangerous (image par defaut de la touche Auto Scene) / old Elite Dangerous logo
$oldLogos = @('19d157d642482fe1fcb13cb7d4a88c9e','d6082d9f2439f74416ab19350d559586','84459c3b7dc6c55e0c563798bb0ce6a1','dcc44d19c18ef4710b6d84f3bc6d9bba','d0a17c121e8452e82d6144a6df7c2f14','71106ca36b19c5d1cd0d7a69c7043e3e','ec6242f8c4bdff650e90b15b4722b87b')
foreach ($prof in Get-ChildItem $profDir -Directory -Filter '*.sdProfile') {
    if ($eliteIds -contains $prof.Name.Substring(0, 8)) { continue }
    if ([IO.File]::Exists((Join-Path $prof.FullName 'manifest.json')) -and [IO.File]::ReadAllText((Join-Path $prof.FullName 'manifest.json')) -match '"InstalledByPluginUUID"\s*:\s*"com\.conandecklink\.elite\.sdPlugin"') { continue }
    try {
        $files = @(Get-ChildItem $prof.FullName -Recurse -Filter 'manifest.json' | Where-Object { [IO.File]::ReadAllText($_.FullName).Contains('com.mhwlng.elite') })
        if ($files.Count -eq 0) { continue }
        New-Item -ItemType Directory -Force -Path $backup | Out-Null
        Copy-Item -Path $prof.FullName -Destination (Join-Path $backup $prof.Name) -Recurse -Force
        foreach ($f in $files) {
            $txt = [IO.File]::ReadAllText($f.FullName).Replace('com.mhwlng.elite', 'com.conandecklink.elite')
            [IO.File]::WriteAllText($f.FullName, $txt, $utf8)
            $j = $txt | ConvertFrom-Json
            if ($j.Actions) {
                foreach ($a in $j.Actions.PSObject.Properties) {
                    if ($a.Value.UUID -ne 'com.conandecklink.elite.autoscene') { continue }
                    foreach ($st in @($a.Value.States)) {
                        if (-not $st.Image) { continue }
                        $img = Join-Path $f.DirectoryName ('Images\' + $st.Image)
                        if (-not (Test-Path $img)) { continue }
                        $h = -join ($md5.ComputeHash([IO.File]::ReadAllBytes($img)) | ForEach-Object { $_.ToString('x2') })
                        if ($oldLogos -contains $h) { Copy-Item $newLogo $img -Force }
                    }
                }
            }
        }
        $name = ((Get-Content (Join-Path $prof.FullName 'manifest.json') -Raw -Encoding UTF8) | ConvertFrom-Json).Name
        Say ('Scene "' + $name + '" : touches mises a jour pour ED-DECKLINK (copie dans le dossier de sauvegarde).') ('Scene "' + $name + '": keys updated for ED-DECKLINK (copy in the backup folder).')
    } catch {
        Say ('Scene ' + $prof.Name + ' : mise a jour impossible, a refaire a la main (' + $_.Exception.Message + ')') ('Scene ' + $prof.Name + ': could not be updated, redo it by hand')
    }
}

Step 6
# 5. Ordre des scenes dans StreamDock, pour chaque type de clavier / scene order for each keyboard type
#    Main, Main Combat, InSRV, InRhino, InNomad, OnFoot, Beeper (config\DataCache.db, apres vos autres scenes)
$db = Join-Path $sd 'config\DataCache.db'
if ((Test-Path $db) -and $orderByTable.Count -gt 0) {
    try {
        Copy-Item $db ($db + '.elite-backup-' + $stamp) -Force
        if (-not ('EliteWinSqlite' -as [type])) {
            Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class EliteWinSqlite {
    [DllImport("winsqlite3.dll", CharSet = CharSet.Unicode)] public static extern int sqlite3_open16(string filename, out IntPtr db);
    [DllImport("winsqlite3.dll")] public static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr callback, IntPtr arg, IntPtr errmsg);
    [DllImport("winsqlite3.dll")] public static extern int sqlite3_close(IntPtr db);
    public static int Exec(IntPtr db, string sql) { return sqlite3_exec(db, System.Text.Encoding.UTF8.GetBytes(sql + "\0"), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); }
}
"@
        }
        $h = [IntPtr]::Zero
        if ([EliteWinSqlite]::sqlite3_open16($db, [ref]$h) -eq 0) {
            foreach ($tbl in $orderByTable.Keys) {
                $order = $orderByTable[$tbl]
                $t = '"' + $tbl.Replace('"', '""') + '"'
                if ($order.Count -eq 0) { continue }
                if ([EliteWinSqlite]::Exec($h, ('SELECT Profile FROM ' + $t + ' LIMIT 1')) -ne 0) { continue }
                $list = ($order | ForEach-Object { "'" + $_ + "'" }) -join ','
                $values = ($order | ForEach-Object { "('" + $_ + "')" }) -join ','
                $sql = 'BEGIN; DELETE FROM ' + $t + ' WHERE Profile IN (' + $list + '); INSERT INTO ' + $t + '(Profile) VALUES ' + $values + '; COMMIT;'
                if ([EliteWinSqlite]::Exec($h, $sql) -eq 0) {
                    Say ('Ordre des scenes Elite applique (' + $tbl + ').') ('Elite scene order applied (' + $tbl + ').')
                } else {
                    [void][EliteWinSqlite]::Exec($h, 'ROLLBACK;')
                    Say 'Ordre des scenes non modifie (vous pouvez les ranger a la main dans StreamDock).' 'Scene order not changed (you can sort them by hand in StreamDock).'
                }
            }
            [void][EliteWinSqlite]::sqlite3_close($h)
        }
    } catch {
        Say 'Ordre des scenes non modifie (vous pouvez les ranger a la main dans StreamDock).' 'Scene order not changed (you can sort them by hand in StreamDock).'
    }
}


# 6. Touches du jeu necessaires / required game keys
$chk = Join-Path $root 'Check-Binds.ps1'
if ((Test-Path $chk) -and -not $NoPrompt) {
    try { & $chk -NoPause } catch { Say 'Verification des touches impossible : lancez Verifier_touches.bat.' 'Key check failed: run Verifier_touches.bat.' }
}

Write-Host ''
if ($installedCount -eq 0) {
    if ($devices.Count -eq 0) {
        $causeFr = 'aucun clavier detecte dans ' + $ini + ' (creez une scene vide sur votre clavier dans le logiciel du deck, quittez-le, relancez Install.bat)'
        $causeEn = 'no keyboard found in ' + $ini + ' (create an empty scene on your keyboard in the deck software, quit it, run Install.bat again)'
    } else {
        $causeFr = 'modeles de scenes introuvables dans ' + $srcScenes + ' (decompressez tout le zip)'
        $causeEn = 'scene templates not found in ' + $srcScenes + ' (extract the whole zip)'
    }
    Say ('PLUGIN INSTALLE, MAIS AUCUNE SCENE INSTALLEE : ' + $causeFr + '.') ('PLUGIN INSTALLED, BUT NO SCENE INSTALLED: ' + $causeEn + '.')
} else {
    Say ('TERMINE. Lancez StreamDock : plugin ED-DECKLINK installe, ' + $installedCount + ' scenes Elite ajoutees ("Elite Main", "Elite Main Combat", "Elite InSRV", "Elite InRhino", "Elite InNomad", "Elite OnFoot", "Elite Beeper").') ('DONE. Start StreamDock: ED-DECKLINK plugin installed, ' + $installedCount + ' Elite scenes added.')
}
if (Test-Path $backup) { Say ('Sauvegarde : ' + $backup) ('Backup: ' + $backup) }
Write-Host ''
Step 7
if ($installedCount -eq 0) {
    # plugin installe mais aucune scene : code 4 / plugin installed but no scene: exit code 4
    if ($NoPrompt) { Write-Host '##DONE 0' }
    exit 4
}
if ($NoPrompt) { Write-Host ('##DONE ' + $installedCount) }
