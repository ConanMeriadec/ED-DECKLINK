# ED-DECKLINK - verification des touches du jeu / game key bindings check
# Lit vos controles d'Elite Dangerous (preset actif) et liste les commandes qui doivent avoir une touche CLAVIER
# pour que toutes les touches du plugin fonctionnent. Ecrit un rapport sur le Bureau.
param([string]$ListPath = '', [switch]$NoPause, [string]$JsonOut = '', [switch]$NoNotepad)

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $ListPath) { $ListPath = Join-Path $here 'binds_required.json' }

$list = (Get-Content $ListPath -Raw -Encoding UTF8) | ConvertFrom-Json
$catNames = @('General', 'Ship', 'Srv', 'OnFoot')

# --- 1. Preset actif (StartPreset) ---------------------------------------------------------------
$bindDir = Join-Path $env:LOCALAPPDATA 'Frontier Developments\Elite Dangerous\Options\Bindings'
$start = $null
foreach ($n in @('StartPreset.4.start', 'StartPreset.start')) {
    $p = Join-Path $bindDir $n
    if (Test-Path $p) { $start = $p; break }
}
$presets = @('', '', '', '')
if ($start) {
    $lines = @((Get-Content $start -Raw -Encoding UTF8) -split "`r?`n" | Where-Object { $_.Trim() -ne '' })
    for ($i = 0; $i -lt 4; $i++) {
        if ($i -lt $lines.Count) { $presets[$i] = $lines[$i].Trim() } elseif ($lines.Count -gt 0) { $presets[$i] = $lines[0].Trim() }
    }
}

# --- 2. Dossiers ou chercher les presets (perso, puis presets du jeu : Steam, Epic, Frontier) -----
$dirs = New-Object System.Collections.Generic.List[string]
$dirs.Add($bindDir)
$products = @('elite-dangerous-odyssey-64', 'elite-dangerous-64')
$roots = New-Object System.Collections.Generic.List[string]
try {
    $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction Stop).SteamPath
    if ($steam) {
        $roots.Add((Join-Path $steam 'steamapps\common\Elite Dangerous\Products'))
        $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) {
            foreach ($m in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"')) {
                $roots.Add((Join-Path ($m.Groups[1].Value.Replace('\\', '\')) 'steamapps\common\Elite Dangerous\Products'))
            }
        }
    }
} catch { }
$roots.Add('C:\Program Files\Epic Games\EliteDangerous\Products')
$roots.Add('C:\Program Files (x86)\Frontier\Products')
$roots.Add('C:\Program Files\Frontier\Products')
foreach ($r in $roots) { foreach ($pr in $products) { $dirs.Add((Join-Path $r ($pr + '\ControlSchemes'))) } }

function Find-Binds([string]$name) {
    if (-not $name) { return $null }
    foreach ($d in $dirs) {
        foreach ($suffix in @('.4.2.binds', '.4.1.binds', '.4.0.binds', '.3.0.binds', '.binds')) {
            $f = Join-Path $d ($name + $suffix)
            if (Test-Path $f) { return $f }
        }
        if (Test-Path $d) {
            $g = Get-ChildItem $d -Filter ($name + '.*binds') -ErrorAction SilentlyContinue | Sort-Object Name -Descending | Select-Object -First 1
            if ($g) { return $g.FullName }
        }
    }
    return $null
}

$xmlByCat = @($null, $null, $null, $null)
$fileByCat = @($null, $null, $null, $null)
for ($i = 0; $i -lt 4; $i++) {
    $f = Find-Binds $presets[$i]
    if ($f) {
        $fileByCat[$i] = $f
        try { [xml]$x = Get-Content $f -Raw -Encoding UTF8; $xmlByCat[$i] = $x } catch { $xmlByCat[$i] = $null }
    }
}

function Describe($slot) {
    $k = $slot.Key -replace '^Key_', ''
    $mods = @($slot.Modifier | Where-Object { $_ } | ForEach-Object { $_.Key -replace '^Key_', '' })
    if ($mods.Count -gt 0) { return (($mods + $k) -join ' + ') }
    return $k
}

# --- 3. Verification -----------------------------------------------------------------------------
$groups = [ordered]@{
    'ship'     = @('VAISSEAU', 'SHIP')
    'general'  = @('INTERFACE ET CAMERA', 'INTERFACE AND CAMERA')
    'srv'      = @('SRV', 'SRV')
    'onfoot'   = @('A PIED', 'ON FOOT')
    'counters' = @('COMPTEURS (clavier OU HOTAS)', 'COUNTERS (keyboard OR HOTAS)')
}
$results = @()
foreach ($e in $list) {
    $x = $xmlByCat[[int]$e.cat]
    $state = 'unknown'; $detail = ''
    if ($x) {
        $node = $x.Root.SelectSingleNode($e.cmd)
        $kb = $null; $other = $null
        if ($node) {
            foreach ($sn in @('Primary', 'Secondary')) {
                $s = $node.SelectSingleNode($sn)
                if (-not $s -or -not $s.Key -or $s.Device -eq '{NoDevice}') { continue }
                if ($s.Device -eq 'Keyboard') { if (-not $kb) { $kb = $s } } elseif (-not $other) { $other = $s }
            }
        }
        if ($kb) { $state = 'ok'; $detail = (Describe $kb) }
        elseif ($e.required -eq $false -and $other) { $state = 'ok'; $detail = ($other.Device + ' ' + $other.Key) }
        elseif ($other) { $state = 'nokb'; $detail = ($other.Device + ' ' + $other.Key) }
        else { $state = 'missing' }
    }
    $results += [pscustomobject]@{ E = $e; State = $state; Detail = $detail }
}

$missing = @($results | Where-Object { $_.State -eq 'missing' -or $_.State -eq 'nokb' })
$unknown = @($results | Where-Object { $_.State -eq 'unknown' })

# --- 4. Affichage et rapport ---------------------------------------------------------------------
$report = New-Object System.Text.StringBuilder
function Out2([string]$t, [string]$color = 'Gray') { Write-Host $t -ForegroundColor $color; [void]$report.AppendLine($t) }

Out2 ''
Out2 '=== TOUCHES DU JEU NECESSAIRES A ED-DECKLINK / GAME KEYS REQUIRED BY ED-DECKLINK ===' 'Cyan'
Out2 'Le plugin appuie a votre place sur des touches CLAVIER : chaque commande ci-dessous doit avoir une touche' 'Gray'
Out2 'clavier dans les controles du jeu (Options > Controles), en association principale ou secondaire.' 'Gray'
Out2 '   The plugin presses KEYBOARD keys for you: every command below needs a keyboard key in the game controls.' 'DarkGray'
Out2 ''
if ($start) {
    $shown = @($presets | Select-Object -Unique) -join ', '
    Out2 ('Preset du jeu / game preset : ' + $shown) 'Gray'
} else {
    Out2 'Controles du jeu introuvables (lancez le jeu une fois) : liste a verifier a la main.' 'Yellow'
    Out2 '   Game controls not found (start the game once): check the list by hand.' 'DarkGray'
}
Out2 ''

foreach ($g in $groups.Keys) {
    $items = @($results | Where-Object { $_.E.where -eq $g })
    if ($items.Count -eq 0) { continue }
    Out2 ('--- ' + $groups[$g][0] + ' / ' + $groups[$g][1] + ' ---') 'White'
    foreach ($r in $items) {
        $label = $r.E.fr + ' / ' + $r.E.en + '  [' + $r.E.cmd + ']'
        switch ($r.State) {
            'ok'      { Out2 ('  OK        ' + $label + '  -> ' + $r.Detail) 'Green' }
            'nokb'    { Out2 ('  PAS CLAVIER ' + $label + '  (' + $r.Detail + ' : ajoutez une touche clavier / add a keyboard key)') 'Red' }
            'missing' { if ($r.E.required) { Out2 ('  MANQUANTE ' + $label) 'Red' } else { Out2 ('  CONSEILLE ' + $label + '  (sans touche, le compteur ne baisse pas / without a key the counter does not go down)') 'Yellow' } }
            default   { Out2 ('  A VERIFIER ' + $label) 'Yellow' }
        }
    }
    Out2 ''
}

$realMissing = @($missing | Where-Object { $_.E.required })
if ($unknown.Count -gt 0) {
    Out2 ('Verification impossible pour ' + $unknown.Count + ' commande(s) : preset introuvable. Verifiez-les dans le jeu.') 'Yellow'
    Out2 ('   Could not check ' + $unknown.Count + ' command(s): preset not found. Check them in the game.') 'DarkGray'
} elseif ($realMissing.Count -eq 0) {
    Out2 'Tout est pret : toutes les commandes ont une touche clavier.' 'Green'
    Out2 '   All set: every command has a keyboard key.' 'DarkGray'
} else {
    Out2 ($realMissing.Count.ToString() + ' commande(s) sans touche clavier : les touches du plugin correspondantes ne feront rien.') 'Red'
    Out2 '   Assignez-leur une touche dans le jeu (Options > Controles), le plugin la prendra en compte aussitot.' 'Red'
    Out2 ('   ' + $realMissing.Count + ' command(s) without a keyboard key: bind them in the game, the plugin picks it up at once.') 'DarkGray'
}

$desk = [Environment]::GetFolderPath('Desktop')
$out = Join-Path $desk 'ED-DECKLINK - touches du jeu.txt'
try {
    [IO.File]::WriteAllText($out, $report.ToString(), (New-Object System.Text.UTF8Encoding($true)))
    Write-Host ''
    Write-Host ('Rapport enregistre sur le Bureau / report saved on the Desktop : ' + $out) -ForegroundColor Cyan
    if (($realMissing.Count -gt 0 -or $unknown.Count -gt 0) -and -not $NoNotepad) { Start-Process notepad.exe $out }
} catch { }

# Resultats pour l'installeur graphique / results for the graphical setup
if ($JsonOut) {
    $rows = @($results | ForEach-Object {
        [pscustomobject]@{ cmd = $_.E.cmd; fr = $_.E.fr; en = $_.E.en; group = $_.E.where; required = [bool]$_.E.required; state = $_.State; detail = $_.Detail }
    })
    $doc = [pscustomobject]@{ preset = (@($presets | Select-Object -Unique) -join ', '); found = [bool]$start; report = $out; items = $rows }
    [IO.File]::WriteAllText($JsonOut, ($doc | ConvertTo-Json -Depth 5), (New-Object System.Text.UTF8Encoding($false)))
}

if (-not $NoPause) { Write-Host ''; Read-Host 'Entree pour fermer / Enter to close' | Out-Null }
exit $realMissing.Count
