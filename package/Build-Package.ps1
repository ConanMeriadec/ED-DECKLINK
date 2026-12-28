# ED-DECKLINK - paquet de publication v1.1.1
# Assembles dist\ED-DECKLINK_v1.1.1\ and dist\ED-DECKLINK_v1.1.1.zip from the Release build, scenes\, iconpack\, docs\manuels\ and package\.
# Prerequis : Elite.sln compile en Release (Elite et EDDeckLinkSetup), Google Chrome ou Microsoft Edge (PDF des manuels), git.
# Ecrit uniquement dans <projet>\dist\ (et docs\manuels\out\ par build-manuels.ps1). Le depot git n'est que lu.
$ErrorActionPreference = 'Stop'
$version = '1.1.1'

$pkg = $PSScriptRoot
$proj = Split-Path -Parent $pkg
$dist = Join-Path $proj 'dist'
$name = 'ED-DECKLINK_v' + $version
$out = Join-Path $dist $name
$zip = Join-Path $dist ($name + '.zip')
$tmp = Join-Path $dist '_build-tmp'

# Sources
$setupExe = Join-Path $proj 'EDDeckLinkSetup\bin\Release\ED-DECKLINK Setup.exe'
$pluginName = 'com.conandecklink.elite.sdPlugin'
$pluginSrc = Join-Path $proj ('Elite\bin\Release\' + $pluginName)
$elgatoManifest = Join-Path $proj 'Elite\manifest.elgato.json'
$iconName = 'com.conandecklink.elite.icons.sdIconPack'
$iconSrc = Join-Path $proj ('iconpack\' + $iconName)
$scenesSrc = Join-Path $proj 'scenes'
$manuels = Join-Path $proj 'docs\manuels'

$missing = @()
foreach ($p in @($setupExe, $pluginSrc, $elgatoManifest, $iconSrc, (Join-Path $scenesSrc 'full'), (Join-Path $scenesSrc 'base'),
                 (Join-Path $manuels 'build-manuels.ps1'),
                 (Join-Path $proj 'LICENSE'), (Join-Path $proj 'licenses'), (Join-Path $proj 'THIRD-PARTY-NOTICES.txt'),
                 (Join-Path $pkg 'LISEZMOI_README.txt'), (Join-Path $pkg 'binds_required.json'), (Join-Path $pkg 'elgato'))) {
    if (-not (Test-Path -LiteralPath $p)) { $missing += $p }
}
if ($missing.Count -gt 0) {
    Write-Host 'ERREUR : sources introuvables (compilez Elite.sln en Release) :' -ForegroundColor Red
    $missing | ForEach-Object { Write-Host ('  ' + $_) }
    exit 1
}

# Garde-fou : toutes les cibles doivent etre dans <projet>\dist\
$distFull = [IO.Path]::GetFullPath($dist).TrimEnd('\') + '\'
function Assert-InDist([string]$path) {
    $full = [IO.Path]::GetFullPath($path)
    if (-not $full.StartsWith($distFull, [StringComparison]::OrdinalIgnoreCase)) {
        Write-Host ('ERREUR : cible hors de dist\ : ' + $full) -ForegroundColor Red
        exit 1
    }
    return $full
}
$outFull = Assert-InDist $out
$zipFull = Assert-InDist $zip
$tmpFull = Assert-InDist $tmp

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
# Archive zip d'un dossier, le dossier lui-meme a la racine de l'archive.
# Entrees ecrites une a une avec des separateurs / (ZipFile.CreateFromDirectory met des \ sous Windows PowerShell 5.1).
function New-ZipOfFolder([string]$folder, [string]$target) {
    $target = Assert-InDist $target
    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Force }
    $folderFull = [IO.Path]::GetFullPath($folder).TrimEnd('\')
    $base = Split-Path -Leaf $folderFull
    $parentLen = $folderFull.Length - $base.Length
    $zipArchive = [IO.Compression.ZipFile]::Open($target, [IO.Compression.ZipArchiveMode]::Create)   # noms non ASCII en UTF-8 (bit 11)
    try {
        foreach ($f in Get-ChildItem -LiteralPath $folderFull -Recurse -File) {
            $entry = $f.FullName.Substring($parentLen).Replace('\', '/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zipArchive, $f.FullName, $entry, [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $zipArchive.Dispose() }
}

# 1. Manuels PDF (navigateur en mode headless) ; arret si le total de pages ne correspond pas
Write-Host 'Manuels PDF...' -ForegroundColor Cyan
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $manuels 'build-manuels.ps1')
if ($LASTEXITCODE -ne 0) { Write-Host 'ERREUR : generation des PDF en echec.' -ForegroundColor Red; exit 1 }
$pdfs = @()
foreach ($m in @('Manuel_FR', 'Manual_EN')) {
    $pdf = Join-Path $manuels ('out\' + $m + '.pdf')
    if (-not (Test-Path -LiteralPath $pdf)) { Write-Host ('ERREUR : ' + $pdf + ' absent.') -ForegroundColor Red; exit 1 }
    $text = [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes($pdf))
    $pages = ([regex]::Matches($text, '/Type\s*/Page(?![s\w])')).Count
    $dm = [regex]::Match([IO.File]::ReadAllText((Join-Path $manuels ($m + '.html'))), 'counter\(page\)\s*"\s*/\s*(\d+)"')
    if (-not $dm.Success -or $pages -ne [int]$dm.Groups[1].Value + 2) {
        Write-Host ('ERREUR : ' + $m + '.pdf a ' + $pages + ' pages, ecart avec le total du pied de page. Paquet non assemble.') -ForegroundColor Red
        exit 1
    }
    $pdfs += $pdf
}

# 2. Vidage puis assemblage
foreach ($p in @($outFull, $tmpFull)) { if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force } }
if (Test-Path -LiteralPath $zipFull) { Remove-Item -LiteralPath $zipFull -Force }
$files = Join-Path $outFull 'files'
New-Item -ItemType Directory -Force -Path (Join-Path $files 'plugin') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $files 'scenes') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $files 'iconpack') | Out-Null
New-Item -ItemType Directory -Force -Path $tmpFull | Out-Null

# Installeur graphique
Copy-Item -LiteralPath $setupExe -Destination (Join-Path $outFull 'ED-DECKLINK Setup.exe')

# Plugin StreamDock
Copy-Item -LiteralPath $pluginSrc -Destination (Join-Path $files 'plugin') -Recurse

# Scenes
foreach ($s in @('full', 'base')) {
    Copy-Item -LiteralPath (Join-Path $scenesSrc $s) -Destination (Join-Path $files 'scenes') -Recurse
}

# Pack d'icones StreamDock et compatibles (copie par Install.ps1)
Copy-Item -LiteralPath $iconSrc -Destination (Join-Path $files 'iconpack') -Recurse

# Scripts du paquet (Build-Package.ps1 exclu)
Get-ChildItem -LiteralPath $pkg -File | Where-Object {
    ($_.Extension -eq '.ps1' -and $_.Name -ne 'Build-Package.ps1') -or $_.Extension -eq '.bat' -or $_.Name -eq 'binds_required.json'
} | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $files }
Copy-Item -LiteralPath (Join-Path $pkg 'elgato') -Destination $files -Recurse
$elgatoOut = Join-Path $files 'elgato'

# Plugin Elgato : sortie Release + manifest Elgato, zippe avec com.conandecklink.elite.sdPlugin\ a la racine
$elgatoStage = Join-Path $tmpFull $pluginName
Copy-Item -LiteralPath $pluginSrc -Destination $tmpFull -Recurse
Copy-Item -LiteralPath $elgatoManifest -Destination (Join-Path $elgatoStage 'manifest.json') -Force
New-ZipOfFolder $elgatoStage (Join-Path $elgatoOut 'com.conandecklink.elite.streamDeckPlugin')

# Pack d'icones Elgato : dossier .sdIconPack a la racine de l'archive
New-ZipOfFolder $iconSrc (Join-Path $elgatoOut 'com.conandecklink.elite.icons.streamDeckIconPack')

# Racine : manuels, licences et lisez-moi
foreach ($pdf in $pdfs) { Copy-Item -LiteralPath $pdf -Destination $outFull }
Copy-Item -LiteralPath (Join-Path $proj 'LICENSE') -Destination $outFull
Copy-Item -LiteralPath (Join-Path $proj 'licenses') -Destination $outFull -Recurse
Copy-Item -LiteralPath (Join-Path $proj 'THIRD-PARTY-NOTICES.txt') -Destination $outFull
Copy-Item -LiteralPath (Join-Path $pkg 'LISEZMOI_README.txt') -Destination $outFull

# Sources : fichiers suivis par git (lecture seule du depot)
$psi = New-Object Diagnostics.ProcessStartInfo 'git'
$psi.Arguments = '-c core.quotepath=off ls-files -z'
$psi.WorkingDirectory = $proj
$psi.UseShellExecute = $false
$psi.RedirectStandardOutput = $true
$psi.StandardOutputEncoding = New-Object Text.UTF8Encoding($false)   # noms de fichiers accentues
$git = [Diagnostics.Process]::Start($psi)
$tracked = $git.StandardOutput.ReadToEnd()
$git.WaitForExit()
if ($git.ExitCode -ne 0 -or -not $tracked) { Write-Host 'ERREUR : git ls-files en echec.' -ForegroundColor Red; exit 1 }
$source = Join-Path $outFull 'source'
$internal = @('PROJECT.md', 'DECISIONS.md', 'TODO.md', 'CLAUDE.md', 'orca.yaml', '.gitignore', '.gitattributes', '.github/workflows/build.yml')   # notes internes, hors paquet
$nSrc = 0
foreach ($rel in ($tracked -split "`0")) {
    if (-not $rel -or $internal -contains $rel) { continue }
    $src = Join-Path $proj ($rel -replace '/', '\')
    if (-not (Test-Path -LiteralPath $src -PathType Leaf)) { continue }   # suivi mais supprime du disque
    $dst = Assert-InDist (Join-Path $source ($rel -replace '/', '\'))
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dst) | Out-Null
    Copy-Item -LiteralPath $src -Destination $dst
    $nSrc++
}

Remove-Item -LiteralPath $tmpFull -Recurse -Force

# Zip du paquet : dossier ED-DECKLINK_v1.1.1\ a la racine
New-ZipOfFolder $outFull $zipFull

$count = @(Get-ChildItem -LiteralPath $outFull -Recurse -File).Count
Write-Host ('Paquet assemble : ' + $outFull + ' (' + $count + ' fichiers, dont ' + $nSrc + ' sources)') -ForegroundColor Green
Write-Host ('Zip : ' + $zipFull + ' (' + [math]::Round((Get-Item -LiteralPath $zipFull).Length / 1MB, 1) + ' Mo)') -ForegroundColor Green
