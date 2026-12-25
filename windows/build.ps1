# Buduje instalator: windows/out/Kinora-Windows-Setup.exe i windows.json dla aktualizacji.
param([string]$Version = '0.1.0', [int]$Build = 0)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
# Parametry -p: muszą być w cudzysłowie, inaczej PowerShell 7 rozdziela je na dwa.
function Invoke-Dotnet { dotnet @args; if ($LASTEXITCODE) { throw "dotnet $($args[0]): $LASTEXITCODE" } }

if (-not (Test-Path libmpv/libmpv-2.dll)) { ./libmpv.ps1 }
if (Test-Path out) { Remove-Item out -Recurse -Force }
$app = "$PSScriptRoot/out/app"

Invoke-Dotnet publish Kinora.App -c Release -r win-x64 --self-contained true -o $app "-p:Version=$Version" "-p:KinoraBuild=$Build" '-p:DebugType=none' '-p:PublishReadyToRun=true' -v q --nologo
# Ten sam program bez pakietu jest dezinstalatorem.
Invoke-Dotnet build Kinora.Setup -c Release -o "$PSScriptRoot/out/uninstall" "-p:Version=$Version" '-p:DebugType=none' -v q --nologo
Copy-Item out/uninstall/Kinora-Windows-Setup.exe "$app/Uninstall.exe"
Copy-Item ../LICENSE "$app/LICENSE.txt"
Copy-Item LICENSES.md, Kinora.App/Fonts/OFL-Figtree.txt, Kinora.App/Fonts/OFL-Montserrat.txt $app
Get-ChildItem $app -Recurse -Include *.xml, *.pdb | Remove-Item
foreach ($name in 'KINORA.exe', 'libmpv-2.dll', 'Uninstall.exe', 'WebView2Loader.dll', 'vulkan-1.dll') { if (-not (Get-ChildItem $app -Recurse -Filter $name)) { throw "Brak $name" } }

# ZIP z ukośnikami "/", których wymaga format
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::Open("$PSScriptRoot/out/payload.zip", 'Create')
foreach ($f in Get-ChildItem $app -Recurse -File) {
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $f.FullName, $f.FullName.Substring((Resolve-Path $app).Path.Length + 1).Replace('\', '/'), 'Optimal')
}
$zip.Dispose()

Invoke-Dotnet build Kinora.Setup -c Release -o "$PSScriptRoot/out/setup" "-p:Version=$Version" "-p:Payload=$PSScriptRoot/out/payload.zip" '-p:DebugType=none' -v q --nologo --no-incremental
Move-Item out/setup/Kinora-Windows-Setup.exe out/
$hash = (Get-FileHash out/Kinora-Windows-Setup.exe -Algorithm SHA256).Hash.ToLower()
[IO.File]::WriteAllText("$PSScriptRoot/out/windows.json", (@{ build = $Build; version = $Version; sha256 = $hash } | ConvertTo-Json))
Remove-Item out/setup, out/uninstall, out/payload.zip -Recurse
'{0:N0} MB, aplikacja {1:N0} MB' -f ((Get-Item out/Kinora-Windows-Setup.exe).Length / 1MB), ((Get-ChildItem out/app -Recurse | Measure-Object Length -Sum).Sum / 1MB)
