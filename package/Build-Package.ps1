# ED-DECKLINK - assemblage du paquet d'installation v1.1.0 (sans PDF ni zip)
# Assembles dist\ED-DECKLINK_v1.1.0\ from the Release build, scenes\ and package\.
# Prerequis : Elite.sln compile en Release (Elite et EDDeckLinkSetup).
# Ecrit uniquement dans <projet>\dist\.
$ErrorActionPreference = 'Stop'
$version = '1.1.0'

$pkg = $PSScriptRoot
$proj = Split-Path -Parent $pkg
$dist = Join-Path $proj 'dist'
$out = Join-Path $dist ('ED-DECKLINK_v' + $version)

# Sources
$setupExe = Join-Path $proj 'EDDeckLinkSetup\bin\Release\ED-DECKLINK Setup.exe'
$pluginSrc = Join-Path $proj 'Elite\bin\Release\com.conandecklink.elite.sdPlugin'
$scenesSrc = Join-Path $proj 'scenes'

$missing = @()
foreach ($p in @($setupExe, $pluginSrc, (Join-Path $scenesSrc 'full'), (Join-Path $scenesSrc 'base'),
                 (Join-Path $proj 'LICENSE'), (Join-Path $proj 'licenses'), (Join-Path $proj 'THIRD-PARTY-NOTICES.txt'),
                 (Join-Path $pkg 'LISEZMOI_README.txt'), (Join-Path $pkg 'binds_required.json'), (Join-Path $pkg 'elgato'))) {
    if (-not (Test-Path -LiteralPath $p)) { $missing += $p }
}
if ($missing.Count -gt 0) {
    Write-Host 'ERREUR : sources introuvables (compilez Elite.sln en Release) :' -ForegroundColor Red
    $missing | ForEach-Object { Write-Host ('  ' + $_) }
    exit 1
}

# Garde-fou : la cible doit etre dans <projet>\dist\
$distFull = [IO.Path]::GetFullPath($dist).TrimEnd('\') + '\'
$outFull = [IO.Path]::GetFullPath($out)
if (-not $outFull.StartsWith($distFull, [StringComparison]::OrdinalIgnoreCase)) {
    Write-Host ('ERREUR : cible hors de dist\ : ' + $outFull) -ForegroundColor Red
    exit 1
}

# Vidage puis assemblage
if (Test-Path -LiteralPath $outFull) { Remove-Item -LiteralPath $outFull -Recurse -Force }
$files = Join-Path $outFull 'files'
New-Item -ItemType Directory -Force -Path (Join-Path $files 'plugin') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $files 'scenes') | Out-Null

# Installeur graphique
Copy-Item -LiteralPath $setupExe -Destination (Join-Path $outFull 'ED-DECKLINK Setup.exe')

# Plugin StreamDock
Copy-Item -LiteralPath $pluginSrc -Destination (Join-Path $files 'plugin') -Recurse

# Scenes
foreach ($s in @('full', 'base')) {
    Copy-Item -LiteralPath (Join-Path $scenesSrc $s) -Destination (Join-Path $files 'scenes') -Recurse
}

# Scripts du paquet (Build-Package.ps1 exclu)
Get-ChildItem -LiteralPath $pkg -File | Where-Object {
    ($_.Extension -eq '.ps1' -and $_.Name -ne 'Build-Package.ps1') -or $_.Extension -eq '.bat' -or $_.Name -eq 'binds_required.json'
} | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $files }
Copy-Item -LiteralPath (Join-Path $pkg 'elgato') -Destination $files -Recurse

# Racine : licences et lisez-moi
Copy-Item -LiteralPath (Join-Path $proj 'LICENSE') -Destination $outFull
Copy-Item -LiteralPath (Join-Path $proj 'licenses') -Destination $outFull -Recurse
Copy-Item -LiteralPath (Join-Path $proj 'THIRD-PARTY-NOTICES.txt') -Destination $outFull
Copy-Item -LiteralPath (Join-Path $pkg 'LISEZMOI_README.txt') -Destination $outFull

$count = @(Get-ChildItem -LiteralPath $outFull -Recurse -File).Count
Write-Host ('Paquet assemble : ' + $outFull + ' (' + $count + ' fichiers)') -ForegroundColor Green
