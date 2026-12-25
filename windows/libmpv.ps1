# Pobiera libmpv w ustalonej wersji i sprawdza sumę kontrolną.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$name = 'mpv-dev-x86_64-20261210-git-afd386480c.7z'
$url = "https://github.com/shinchiro/mpv-winbuild-cmake/releases/download/20261210/$name"
$sha = '9f7cb0c52e4e1297aa5ab2e33fe59273b81646a8d93b9361042d8d4c875d3af5'
$dir = Join-Path $PSScriptRoot 'libmpv'
$dll = Join-Path $dir 'libmpv-2.dll'
if (Test-Path $dll) { return }
New-Item -ItemType Directory -Force $dir | Out-Null
$archive = Join-Path $dir $name
Invoke-WebRequest $url -OutFile $archive -UseBasicParsing
if ((Get-FileHash $archive -Algorithm SHA256).Hash -ne $sha) { Remove-Item $archive; throw 'Zła suma kontrolna libmpv' }
$zip = (Get-Command 7z -ErrorAction SilentlyContinue).Source
if (-not $zip) { $zip = "$env:ProgramFiles\7-Zip\7z.exe" }
& $zip e $archive "-o$dir" 'libmpv-2.dll' -y | Out-Null
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $dll)) { throw 'Nie udało się rozpakować libmpv' }
Remove-Item $archive
