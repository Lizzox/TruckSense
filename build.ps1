param([switch]$HardwareTest)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $testArgs = @('run', '--project', 'tests/TruckSense.Tests', '-c', 'Release')
    if ($HardwareTest) { $testArgs += @('--', '--hardware') }
    & dotnet @testArgs
    if ($LASTEXITCODE -ne 0) { throw 'Regression checks failed.' }
    & node tests/verify-viewer.cjs
    if ($LASTEXITCODE -ne 0) { throw '3D asset validation failed.' }
    & dotnet publish src/TruckSense.App/TruckSense.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o artifacts/windows
    if ($LASTEXITCODE -ne 0) { throw 'Windows publish failed.' }
    Copy-Item README.md,LICENSE,THIRD-PARTY-NOTICES.md,CHANGELOG.md,VALIDATION.md,PERFORMANCE.md artifacts/windows
    Copy-Item licenses artifacts/windows/licenses -Recurse -Force
    $sdkPath = Split-Path (Get-Command dotnet).Source
    if (Test-Path "$sdkPath/LICENSE.txt") { Copy-Item "$sdkPath/LICENSE.txt" artifacts/windows/DOTNET-LICENSE.txt }
    if (Test-Path "$sdkPath/ThirdPartyNotices.txt") { Copy-Item "$sdkPath/ThirdPartyNotices.txt" artifacts/windows/DOTNET-ThirdPartyNotices.txt }
    Compress-Archive -Path artifacts/windows/* -DestinationPath artifacts/TruckSense-Windows-x64.zip -Force
    Get-FileHash artifacts/TruckSense-Windows-x64.zip -Algorithm SHA256
} finally { Pop-Location }
