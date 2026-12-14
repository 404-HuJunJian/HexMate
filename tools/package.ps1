# Developer-only. The resulting executable does not depend on this script or SDK.
[CmdletBinding()]
param([switch]$Matrix, [switch]$Stress)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
Set-Location -LiteralPath $root
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$privateSdk = Join-Path $root '.work\sdk'
if (Test-Path -LiteralPath (Join-Path $privateSdk 'dotnet.exe')) {
    $env:DOTNET_ROOT = $privateSdk
    $env:PATH = $privateSdk + ';' + $env:PATH
    $env:NUGET_PACKAGES = Join-Path $root '.work\packages'
}
$version = ([xml](Get-Content 'src\HexMate\HexMate.csproj' -Raw -Encoding UTF8)).Project.PropertyGroup.Version
$temp = Join-Path $root ('artifacts\build-' + [Guid]::NewGuid().ToString('N').Substring(0, 10))
$publish = Join-Path $temp 'publish'
$clean = Join-Path $temp '全新机器 模拟目录'
$stage = Join-Path $temp 'package'
$dest = Join-Path $root 'dist'
foreach ($path in @($publish, $clean, $stage, $dest)) {
    New-Item -ItemType Directory -Path $path -Force | Out-Null
}
dotnet restore src/HexMate --locked-mode -r win-x64
if ($LASTEXITCODE -ne 0) { throw 'Restore failed' }
dotnet run --project tests -c Release
if ($LASTEXITCODE -ne 0) { throw 'Core tests failed' }
dotnet publish src/HexMate -r win-x64 -c Release --self-contained true --no-restore -o $publish
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
$files = @(Get-ChildItem -LiteralPath $publish -File)
if ($files.Count -ne 1 -or $files[0].Extension -ne '.exe') { throw 'Expected a single executable' }
$exe = Join-Path $clean $files[0].Name
Copy-Item -LiteralPath $files[0].FullName -Destination $exe
$verify = Join-Path $clean 'verify'
$argsList = @('--check', 'verify')
if ($Matrix) { $argsList += '--matrix' }
if ($Stress) {
    python tools/fixture_set.py
    if ($LASTEXITCODE -ne 0) {throw 'Failed to generate holdout'}
    New-Item -Path $verify -ItemType Directory -Force | Out-Null
    Get-ChildItem -LiteralPath "$root\artifacts\stress" -File | Where-Object { $_.Name -eq 'cases.json' -or $_.Extension -eq '.jpg' } |
        ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination $verify}
    $argsList += '--stress'
}
$oldPath=$env:PATH
$oldRoot=$env:DOTNET_ROOT
$oldLookup=$env:DOTNET_MULTILEVEL_LOOKUP
$oldExtract=$env:DOTNET_BUNDLE_EXTRACT_BASE_DIR
try {
    $env:DOTNET_ROOT=Join-Path $clean 'missing-dotnet'
    $env:DOTNET_MULTILEVEL_LOOKUP='0'
    $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR=Join-Path $temp 'runtime'
    $env:PATH="$env:SystemRoot\system32;$env:SystemRoot"
    $app=Start-Process -FilePath $exe -WindowStyle Hidden -WorkingDirectory $clean -ArgumentList $argsList -PassThru
    if (-not $app.WaitForExit(300000)) {throw "Timed out. Check $clean"}
    if ($app.ExitCode -ne 0) {throw "Self check failed. Check $clean"}
}
finally {
    $env:PATH=$oldPath
    $env:DOTNET_ROOT=$oldRoot
    $env:DOTNET_MULTILEVEL_LOOKUP=$oldLookup
    $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR=$oldExtract
}
$results = Get-Content -LiteralPath (Join-Path $verify 'results.txt') -Encoding UTF8
if ($results[-1] -ne 'END') {throw 'Self check incomplete'}
$results | Select-String -Pattern 'MATRIX|NEGATIVE|JPEG|Chinese OCR'
Copy-Item -LiteralPath $exe -Destination $stage
$guide = Get-Content -LiteralPath 'docs\快速开始.txt' -Encoding UTF8
Set-Content -LiteralPath (Join-Path $stage '快速开始.txt') -Value $guide -Encoding UTF8
$bundle = "海克斯搭档-v$version-win-x64.zip"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$utf8 = [System.Text.Encoding]::UTF8
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage,(Join-Path $temp $bundle),[System.IO.Compression.CompressionLevel]::Fastest,$false,$utf8)
$unpack=Join-Path $temp 'verify-zip'
[System.IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $temp $bundle),$unpack,$utf8)
if ((Get-FileHash -LiteralPath $exe).Hash -ne (Get-FileHash -LiteralPath (Join-Path $unpack $files[0].Name)).Hash) {
    throw 'ZIP integrity failure'
}
Copy-Item -LiteralPath $exe -Destination $dest -Force
Copy-Item -LiteralPath (Join-Path $temp $bundle) -Destination $dest -Force
$releaseFiles = @((Join-Path $dest $files[0].Name), (Join-Path $dest $bundle))
$releaseFiles | ForEach-Object {
    (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + [System.IO.Path]::GetFileName($_)
} | Set-Content -LiteralPath (Join-Path $dest 'SHA256.txt') -Encoding UTF8
Get-ChildItem -LiteralPath $dest | Select-Object Name,Length
Write-Output "Test report: $verify"
