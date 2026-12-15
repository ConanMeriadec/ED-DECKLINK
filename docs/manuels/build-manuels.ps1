<#
  build-manuels.ps1 - Génère les PDF des manuels ED-DECKLINK à partir des fichiers HTML.

  Usage (depuis n'importe quel dossier) :
    powershell -ExecutionPolicy Bypass -File build-manuels.ps1

  Navigateur : Google Chrome en priorité, sinon Microsoft Edge. Impression sans en-tête ni pied
  de page du navigateur (le pied de page vient de la CSS). Sortie : out\Manuel_FR.pdf, out\Manual_EN.pdf.
  Après chaque PDF, le script compare le nombre de pages au total écrit dans le pied de page du HTML.
#>
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$out  = Join-Path $here 'out'

function Find-Browser {
    $candidates = @(
        "$env:ProgramFiles\Google\Chrome\Application\chrome.exe",
        "${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe",
        "$env:LOCALAPPDATA\Google\Chrome\Application\chrome.exe"
    )
    foreach ($key in 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe',
                     'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe') {
        if (Test-Path $key) { $candidates += (Get-ItemProperty $key).'(default)' }
    }
    $candidates += @(
        "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
        "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
        "$env:LOCALAPPDATA\Microsoft\Edge\Application\msedge.exe"
    )
    foreach ($key in 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe',
                     'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe') {
        if (Test-Path $key) { $candidates += (Get-ItemProperty $key).'(default)' }
    }
    foreach ($c in $candidates) {
        if ($c -and (Test-Path -LiteralPath $c)) { return $c }
    }
    return $null
}

$browser = Find-Browser
if (-not $browser) {
    Write-Host "ERREUR : ni Google Chrome ni Microsoft Edge n'a été trouvé. Installez l'un des deux puis relancez." -ForegroundColor Red
    exit 1
}
Write-Host "Navigateur : $browser"

if (-not (Test-Path $out)) { New-Item -ItemType Directory $out | Out-Null }

# Profil temporaire : n'utilise ni ne modifie le profil habituel du navigateur.
$profileDir = Join-Path ([IO.Path]::GetTempPath()) ("ed-decklink-manuels-" + [guid]::NewGuid().ToString('N'))
$failed = $false
try {
    foreach ($name in 'Manuel_FR', 'Manual_EN') {
        $html = Join-Path $here "$name.html"
        $pdf  = Join-Path $out  "$name.pdf"
        if (-not (Test-Path -LiteralPath $html)) { Write-Host "Absent : $html" -ForegroundColor Red; $failed = $true; continue }
        if (Test-Path -LiteralPath $pdf) { Remove-Item -LiteralPath $pdf }
        $uri = ([Uri](Resolve-Path -LiteralPath $html).Path).AbsoluteUri
        $browserArgs = @('--headless', '--no-first-run', '--no-default-browser-check', '--disable-gpu',
                  "--user-data-dir=`"$profileDir`"", "--print-to-pdf=`"$pdf`"", '--no-pdf-header-footer', $uri)
        Start-Process -FilePath $browser -ArgumentList $browserArgs -Wait -WindowStyle Hidden
        if (-not (Test-Path -LiteralPath $pdf)) { Write-Host "ÉCHEC : $pdf non créé" -ForegroundColor Red; $failed = $true; continue }

        # Contrôle du nombre de pages : couverture + sommaire + total annoncé dans le pied de page.
        $bytes = [IO.File]::ReadAllBytes($pdf)
        $text  = [Text.Encoding]::GetEncoding(28591).GetString($bytes)
        $pages = ([regex]::Matches($text, '/Type\s*/Page(?![s\w])')).Count
        $m = [regex]::Match([IO.File]::ReadAllText($html), 'counter\(page\)\s*"\s*/\s*(\d+)"')
        $declared = if ($m.Success) { [int]$m.Groups[1].Value } else { -1 }
        Write-Host ("{0} : {1} pages ({2:N0} octets)" -f $pdf, $pages, $bytes.Length)
        if ($declared -ge 0 -and $pages -ne $declared + 2) {
            Write-Host ("  ATTENTION : le pied de page annonce {0} pages numérotées, le PDF en a {1}. " -f $declared, ($pages - 2)) -ForegroundColor Yellow
            Write-Host ("  Corrigez « / {0} » dans le <style> de {1}.html, et les numéros du sommaire si besoin." -f $declared, $name) -ForegroundColor Yellow
        }
    }
} finally {
    if (Test-Path -LiteralPath $profileDir) { Remove-Item -LiteralPath $profileDir -Recurse -Force -ErrorAction SilentlyContinue }
}
if ($failed) { exit 1 }
