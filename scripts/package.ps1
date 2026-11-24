param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

& (Join-Path $PSScriptRoot 'build.ps1') -Configuration $Configuration
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$binDir = Join-Path $root "src\C1Border\bin\$Configuration"
$distDir = Join-Path $root 'dist'
$stageDir = Join-Path $distDir 'stage'
$packagePath = Join-Path $distDir 'C1Border.coplugin'

if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
if (Test-Path $packagePath) { Remove-Item $packagePath -Force }
New-Item -ItemType Directory -Force -Path $stageDir | Out-Null

$requiredFiles = @('C1Border.dll', 'manifest.xml', 'icon.png', 'actionIcon.png')
foreach ($file in $requiredFiles) {
    $src = Join-Path $binDir $file
    if (-not (Test-Path $src)) {
        throw "Expected build output missing: $src"
    }
    Copy-Item $src (Join-Path $stageDir $file)
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $packagePath)
Remove-Item $stageDir -Recurse -Force

Write-Host "`nPackaged Capture One plugin: $packagePath"
