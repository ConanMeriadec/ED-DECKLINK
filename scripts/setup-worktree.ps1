<#
  setup-worktree.ps1 - Prepare un nouveau worktree (lance par orca.yaml).
  1. Copie les fichiers prives du poste (ceux de .git\info\exclude) depuis le checkout principal, sans rien ecraser.
  2. Restaure les paquets NuGet.
#>
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding($false)
$here = Split-Path -Parent $PSScriptRoot
$common = (& git -C $here rev-parse --path-format=absolute --git-common-dir)
if ($LASTEXITCODE -ne 0) { throw 'Depot git introuvable.' }
$main = Split-Path -Parent $common
$exclude = Join-Path $common 'info\exclude'
if ([IO.Path]::GetFullPath($main) -ne [IO.Path]::GetFullPath($here) -and (Test-Path -LiteralPath $exclude)) {
    $n = 0
    foreach ($rel in (& git -C $main -c core.quotepath=off ls-files --others --ignored "--exclude-from=$exclude")) {
        $dst = Join-Path $here $rel
        if (Test-Path -LiteralPath $dst) { continue }
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dst) | Out-Null
        Copy-Item -LiteralPath (Join-Path $main $rel) -Destination $dst
        $n++
    }
    Write-Host "Fichiers prives copies : $n"
}
& (Join-Path $PSScriptRoot 'build.ps1') -RestoreOnly
exit $LASTEXITCODE
