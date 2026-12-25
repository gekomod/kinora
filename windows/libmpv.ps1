# Pobiera libmpv w ustalonej wersji i sprawdza sumę kontrolną.
# Autor kompilacji kasuje wydania po około dwóch miesiącach, więc pierwsza jest kopia w wydaniach Kinory (robi ją build.yml).
param([string[]]$Sources = @(
    'https://github.com/gekomod/kinora/releases/download/libmpv-20261210',
    'https://github.com/shinchiro/mpv-winbuild-cmake/releases/download/20261210'
))
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$name = 'mpv-dev-x86_64-20261210-git-afd386480c.7z'
$sha = '9f7cb0c52e4e1297aa5ab2e33fe59273b81646a8d93b9361042d8d4c875d3af5'
$dir = Join-Path $PSScriptRoot 'libmpv'
$dll = Join-Path $dir 'libmpv-2.dll'
if (Test-Path $dll) { return }
New-Item -ItemType Directory -Force $dir | Out-Null
$archive = Join-Path $dir $name
$found = $false
foreach ($source in $Sources) {
    try { Invoke-WebRequest "$source/$name" -OutFile $archive -UseBasicParsing } catch { Write-Host "Brak pliku: $source"; continue }
    if ((Get-FileHash $archive -Algorithm SHA256).Hash -eq $sha) { $found = $true; break }
    Write-Host "Zła suma kontrolna: $source"
    Remove-Item $archive
}
if (-not $found) { throw 'Nie udało się pobrać libmpv' }
$zip = (Get-Command 7z -ErrorAction SilentlyContinue).Source
if (-not $zip) { $zip = "$env:ProgramFiles\7-Zip\7z.exe" }
& $zip e $archive "-o$dir" 'libmpv-2.dll' -y | Out-Null
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $dll)) { throw 'Nie udało się rozpakować libmpv' }
# Na GitHubie archiwum trafia jeszcze do kopii.
if (-not $env:CI) { Remove-Item $archive }
