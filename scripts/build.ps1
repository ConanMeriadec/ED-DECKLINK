<#
  build.ps1 - Restaure les paquets NuGet et compile Elite.sln (Visual Studio ou Build Tools requis, .NET Framework 4.8).

  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1               restauration + Release
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1 -RestoreOnly  restauration seule (nouveau worktree Orca)
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build.ps1 -Package      Release + paquet dist\ (package\Build-Package.ps1)

  Ecrit seulement dans le depot (packages\, bin\, obj\, dist\) et le cache NuGet. N'installe pas le plugin.
#>
param(
    [ValidateSet('Release', 'Debug')][string]$Configuration = 'Release',
    [switch]$RestoreOnly,
    [switch]$Package
)
$ErrorActionPreference = 'Stop'
if ($Package -and ($RestoreOnly -or $Configuration -ne 'Release')) { throw '-Package demande une compilation Release complete.' }
$root = Split-Path -Parent $PSScriptRoot
$sln = Join-Path $root 'Elite.sln'

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path -LiteralPath $vswhere)) { throw 'Visual Studio (ou Build Tools) introuvable.' }
$msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'MSBuild introuvable : ajoutez la charge de travail "Developpement .NET Desktop".' }

& $msbuild $sln -t:Restore -p:RestorePackagesConfig=true -v:minimal -nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if ($RestoreOnly) { exit 0 }

# PathMap : pas de chemin local (C:\Users\...) dans les binaires publies
& $msbuild $sln -t:Build "-p:Configuration=$Configuration" "-p:PathMap=$root=ED-DECKLINK" -m -v:minimal -nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if ($Package) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'package\Build-Package.ps1')
    exit $LASTEXITCODE
}
