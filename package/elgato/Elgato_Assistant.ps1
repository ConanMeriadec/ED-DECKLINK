# ED-DECKLINK - assistant des profils Elgato Stream Deck / Elgato Stream Deck profiles assistant
# Le logiciel Elgato ne laisse un plugin changer de profil que vers des profils qu'il a lui-meme installes.
# Cet assistant prend les profils Elite que vous avez exportes et les declare dans le plugin.
param([switch]$NoPrompt, [int]$ModelType = -1, [string]$ExportDir = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$plugDir = Join-Path $env:APPDATA 'Elgato\StreamDeck\Plugins\com.conandecklink.elite.sdPlugin'
$manifestPath = Join-Path $plugDir 'manifest.json'
$exportDir = Join-Path ([Environment]::GetFolderPath('Desktop')) 'ED-DECKLINK profils Elgato'
if ($ExportDir) { $exportDir = $ExportDir }

function Say($fr, $en) {
    if ($NoPrompt) { Write-Host ('##FR ' + $fr); Write-Host ('##EN ' + $en) }
    else { Write-Host $fr; Write-Host ("   " + $en) -ForegroundColor DarkGray }
}
function Pause-Close { if (-not $NoPrompt) { Read-Host 'Entree pour fermer / Enter to close' | Out-Null } }

# Ordre de verification des etats (le plus precis d'abord) / state check order (most specific first)
$known = @('Elite InRhino', 'Elite InNomad', 'Elite InSRV', 'Elite OnFoot', 'Elite Main Combat', 'Elite Main', 'Elite Beeper')

$types = @(
    @{ N = 0; Fr = 'Stream Deck / MK.2 (15 touches)'; En = 'Stream Deck / MK.2 (15 keys)'; Dir = 'StreamDeck' },
    @{ N = 1; Fr = 'Stream Deck Mini (6 touches)'; En = 'Stream Deck Mini (6 keys)'; Dir = 'StreamDeckMini' },
    @{ N = 2; Fr = 'Stream Deck XL (32 touches)'; En = 'Stream Deck XL (32 keys)'; Dir = 'StreamDeckXL' },
    @{ N = 7; Fr = 'Stream Deck + (8 touches, 4 molettes)'; En = 'Stream Deck + (8 keys, 4 dials)'; Dir = 'StreamDeckPlus' },
    @{ N = 9; Fr = 'Stream Deck Neo (8 touches)'; En = 'Stream Deck Neo (8 keys)'; Dir = 'StreamDeckNeo' },
    @{ N = 5; Fr = 'Stream Deck Pedal (3 pedales)'; En = 'Stream Deck Pedal (3 pedals)'; Dir = 'StreamDeckPedal' },
    @{ N = 3; Fr = 'Stream Deck Mobile'; En = 'Stream Deck Mobile'; Dir = 'StreamDeckMobile' }
)

Write-Host ''
Write-Host '=== ED-DECKLINK - assistant des profils Elgato / Elgato profiles assistant ===' -ForegroundColor Cyan
Write-Host ''

if (-not (Test-Path $manifestPath)) {
    Say 'Le plugin ED-DECKLINK n''est pas installe dans le logiciel Elgato.' 'The ED-DECKLINK plugin is not installed in the Elgato software.'
    Say 'Double-cliquez d''abord sur elgato\com.conandecklink.elite.streamDeckPlugin, puis relancez cet assistant.' 'First double-click elgato\com.conandecklink.elite.streamDeckPlugin, then run this assistant again.'
    if ($NoPrompt) { Write-Host '##ERROR plugin-missing' }
    Pause-Close
    exit 1
}

New-Item -ItemType Directory -Force -Path $exportDir | Out-Null

if (-not $NoPrompt) {
Say 'ETAPE 1 - Dans le logiciel Stream Deck, creez vos profils Elite avec EXACTEMENT ces noms :' 'STEP 1 - In the Stream Deck software, create your Elite profiles with EXACTLY these names:'
foreach ($k in @('Elite Main', 'Elite Main Combat', 'Elite InSRV', 'Elite InRhino', 'Elite InNomad', 'Elite OnFoot', 'Elite Beeper')) { Write-Host ('     ' + $k) -ForegroundColor Yellow }
Say '   Placez-y les touches ED-DECKLINK de votre choix. Mettez une touche "Auto Scene (Elite)" dans chacun (retour a la bonne scene),' '   Put the ED-DECKLINK keys you want on them. Add an "Auto Scene (Elite)" key to each (back to the right scene),'
Say '   et la touche BEEPER en mode "ouvrir la scene Beeper" dans Elite Main si vous utilisez Elite Beeper.' '   and the BEEPER key in "open Beeper scene" mode on Elite Main if you use Elite Beeper.'
Say '   Seul Elite Main est obligatoire ; les autres sont facultatifs. D''autres etats du jeu existent (voir le manuel).' '   Only Elite Main is required; the others are optional. Other game states exist (see the manual).'
Write-Host ''
Say ('ETAPE 2 - Exportez chaque profil (Preferences > Profils > clic droit > Exporter) dans ce dossier :') 'STEP 2 - Export each profile (Preferences > Profiles > right-click > Export) into this folder:'
Write-Host ('     ' + $exportDir) -ForegroundColor Yellow
Say '   Gardez le nom de fichier propose (le nom du profil). Un dossier = un modele de Stream Deck.' '   Keep the suggested file name (the profile name). One folder = one Stream Deck model.'
Start-Process explorer.exe $exportDir
Write-Host ''
Read-Host 'Quand les profils sont exportes, appuyez sur Entree / When the profiles are exported, press Enter' | Out-Null
}

$files = @(Get-ChildItem $exportDir -Filter '*.streamDeckProfile')
if ($files.Count -eq 0) {
    Say 'Aucun fichier .streamDeckProfile trouve dans le dossier. Rien n''a ete modifie.' 'No .streamDeckProfile file found in the folder. Nothing was changed.'
    if ($NoPrompt) { Write-Host '##ERROR no-profiles' }
    Pause-Close
    exit 2
}

$t = $null
if ($ModelType -ge 0) { $t = $types | Where-Object { $_.N -eq $ModelType } | Select-Object -First 1 }
if (-not $t) {
Write-Host ''
Say 'ETAPE 3 - Pour quel modele de Stream Deck sont ces profils ?' 'STEP 3 - Which Stream Deck model are these profiles for?'
for ($i = 0; $i -lt $types.Count; $i++) { Write-Host ('   ' + ($i + 1) + '. ' + $types[$i].Fr + ' / ' + $types[$i].En) }
while (-not $t) {
    $a = Read-Host 'Numero / Number'
    $n = 0
    if ([int]::TryParse($a, [ref]$n) -and $n -ge 1 -and $n -le $types.Count) { $t = $types[$n - 1] }
}

}

# Copie dans le plugin / copy into the plugin
$destDir = Join-Path $plugDir ('profiles\' + $t.Dir)
if (Test-Path $destDir) { Remove-Item $destDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $destDir | Out-Null
$entries = @()
foreach ($f in $files) {
    $name = [IO.Path]::GetFileNameWithoutExtension($f.Name)
    Copy-Item $f.FullName (Join-Path $destDir $f.Name) -Force
    $entries += [pscustomobject]@{ Base = $name; Path = ('profiles/' + $t.Dir + '/' + $name) }
}
# Ordre : etats connus d'abord, dans l'ordre de verification, puis les autres / known states first
$sorted = @()
foreach ($k in $known) { $sorted += @($entries | Where-Object { $_.Base -eq $k }) }
$sorted += @($entries | Where-Object { $known -notcontains $_.Base } | Sort-Object Base)

# Manifest : remplace les profils de ce modele / replace this model's profiles
$raw = Get-Content $manifestPath -Raw -Encoding UTF8
$m = $raw | ConvertFrom-Json
$keep = @()
if ($m.Profiles) { $keep = @($m.Profiles | Where-Object { [int]$_.DeviceType -ne $t.N }) }
$new = @()
foreach ($e in $sorted) {
    $new += [pscustomobject]@{ Name = $e.Path; DeviceType = $t.N; ReadOnly = $false; DontAutoSwitchWhenInstalled = $true; AutoInstall = $true }
}
$all = @($keep + $new)
if ($m.PSObject.Properties.Name -contains 'Profiles') { $m.Profiles = $all } else { $m | Add-Member -NotePropertyName Profiles -NotePropertyValue $all }
Copy-Item $manifestPath ($manifestPath + '.backup') -Force
[IO.File]::WriteAllText($manifestPath, ($m | ConvertTo-Json -Depth 20), (New-Object System.Text.UTF8Encoding($false)))

Write-Host ''
Say ($sorted.Count.ToString() + ' profil(s) declare(s) pour ' + $t.Fr + ' :') ($sorted.Count.ToString() + ' profile(s) declared for ' + $t.En + ':')
foreach ($e in $sorted) { Write-Host ('     ' + $e.Base) -ForegroundColor Green }
if (-not ($sorted | Where-Object { $_.Base -eq 'Elite Main' })) {
    Say 'ATTENTION : pas de profil "Elite Main" : le changement automatique ne peut pas revenir au profil de base.' 'WARNING: no "Elite Main" profile: automatic switching cannot return to the base profile.'
}
$odd = @($sorted | Where-Object { $known -notcontains $_.Base })
foreach ($e in $odd) {
    Say ('Note : "' + $e.Base + '" ne correspond a aucun nom Elite connu ; il ne servira que s''il contient un etat du jeu (voir le manuel).') ('Note: "' + $e.Base + '" matches no known Elite name; it is only used if it contains a game state (see the manual).')
}
if (-not $NoPrompt) {
Write-Host ''
Say 'ETAPE 4 - Pour finir :' 'STEP 4 - To finish:'
Say '   1. Dans le logiciel Stream Deck, SUPPRIMEZ les profils Elite que vous venez d''exporter (ils sont maintenant dans le plugin).' '   1. In the Stream Deck software, DELETE the Elite profiles you just exported (they are now inside the plugin).'
Say '   2. Gardez un autre profil actif sur ce Stream Deck, puis quittez Stream Deck completement (icone pres de l''horloge > Quitter).' '   2. Keep another profile active on this Stream Deck, then quit Stream Deck completely (tray icon > Quit).'
Say '   3. Relancez Stream Deck et acceptez l''installation des profils ED-DECKLINK.' '   3. Start Stream Deck again and accept the installation of the ED-DECKLINK profiles.'
Say '   Pour un autre modele de Stream Deck, videz le dossier d''export, exportez ses profils et relancez cet assistant.' '   For another Stream Deck model, empty the export folder, export its profiles and run this assistant again.'
Write-Host ''
}
Say 'Galerie d''icones ED-DECKLINK (facultatif) : double-cliquez sur files\elgato\com.conandecklink.elite.icons.streamDeckIconPack.' 'ED-DECKLINK icon gallery (optional): double-click files\elgato\com.conandecklink.elite.icons.streamDeckIconPack.'
if ($NoPrompt) { Write-Host ('##DONE ' + $sorted.Count) }
Pause-Close
