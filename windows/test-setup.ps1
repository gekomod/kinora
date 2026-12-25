# Sprawdza zbudowany instalator na prawdziwym systemie. Wymaga administratora i komputera do testów (GitHub Actions).
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'Ten test instaluje i usuwa KINORA z komputera. Uruchamiaj go tylko w CI.' }
$setup = "$PSScriptRoot\out\Kinora-Windows-Setup.exe"
$dir = "$env:ProgramFiles\KINORA"
$key = 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\KINORA'
$links = "$env:PUBLIC\Desktop\KINORA.lnk", "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\KINORA.lnk"
$settings = "$env:LOCALAPPDATA\KINORA"

function Test-That($what, $ok) { if (-not $ok) { throw "Nie zgadza się: $what" }; "ok  $what" }
function Invoke-Setup([string[]]$arguments) {
    $p = Start-Process $setup $arguments -PassThru
    if (-not $p.WaitForExit(240000)) { $p.Kill(); throw 'Instalator nie skończył pracy' }
    $p.ExitCode
}
# Nie -Filter "KINORA.*", bo w Windows pasuje on także do samego folderu KINORA.
function Get-Siblings { $left = @(Get-ChildItem $env:ProgramFiles -Directory | Where-Object Name -match '^KINORA\.(new|old)-'); $left | Get-ChildItem -Recurse -Force | Select-Object -First 10 | ForEach-Object { Write-Host "zostało $($_.FullName)" }; $left.Count }

Test-That 'nowa instalacja' ((Invoke-Setup '/silent') -eq 0)
Test-That 'program jest na miejscu' ((Test-Path "$dir\KINORA.exe") -and (Test-Path "$dir\Uninstall.exe") -and (Test-Path "$dir\install.json"))
Test-That 'skróty' ((Test-Path $links[0]) -and (Test-Path $links[1]))
Test-That 'skrót prowadzi do programu' ((New-Object -ComObject WScript.Shell).CreateShortcut($links[0]).TargetPath -eq "$dir\KINORA.exe")
Test-That 'wpis w systemie' ((Get-ItemProperty $key).InstallLocation -eq $dir)

$app = Start-Process "$dir\KINORA.exe" -PassThru
Start-Sleep 12
$app.Refresh()
Test-That 'program działa' (-not $app.HasExited -and $app.MainWindowTitle -eq 'KINORA')
Test-That 'bez błędów' (-not (Test-Path "$settings\errors.log"))
[void]$app.CloseMainWindow()
Test-That 'program się zamyka' ($app.WaitForExit(10000))

Set-Content "$dir\moje.txt" 'moje'
Remove-Item $links[0]
Test-That 'aktualizacja' ((Invoke-Setup '/silent') -eq 0)
Test-That 'brak folderów roboczych po aktualizacji' ((Get-Siblings) -eq 0)
Test-That 'aktualizacja zostawia obcy plik i nie przywraca skrótu' ((Test-Path "$dir\moje.txt") -and -not (Test-Path $links[0]) -and (Test-Path $links[1]))

$lock = [IO.File]::Open("$dir\LICENSE.txt", 'Open', 'Read', 'None')
try { Test-That 'zajęty plik zgłasza błąd' ((Invoke-Setup '/silent') -eq 1) } finally { $lock.Dispose() }
Test-That 'po błędzie wersja jest cała' ((Test-Path "$dir\KINORA.exe") -and (Test-Path "$dir\libmpv-2.dll") -and (Test-Path "$dir\install.json"))
Test-That 'brak folderów roboczych' ((Get-Siblings) -eq 0)

Start-Process "$dir\Uninstall.exe" '/silent' -Wait
for ($i = 0; $i -lt 60 -and (Test-Path $key); $i++) { Start-Sleep 1 }
Test-That 'odinstalowanie zostawia tylko obcy plik' ((@(Get-ChildItem $dir -Recurse).Name -join ',') -eq 'moje.txt')
Test-That 'brak wpisu i skrótów' (-not (Test-Path $key) -and -not (Test-Path $links[1]))
Test-That 'ustawienia zostają' (Test-Path "$settings\settings.json")
for ($i = 0; $i -lt 20 -and (Get-ChildItem $env:TEMP -Filter "KINORA-uninstall-*"); $i++) { Start-Sleep 1 }
Test-That 'brak kopii dezinstalatora' (@(Get-ChildItem $env:TEMP -Filter 'KINORA-uninstall-*').Count -eq 0)
Remove-Item $dir -Recurse
