param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$Junction
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

& (Join-Path $PSScriptRoot 'build.ps1') -Configuration $Configuration
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$binDir = Join-Path $root "src\C1Border\bin\$Configuration"
$pluginsRoot = Join-Path $env:LOCALAPPDATA 'CaptureOne\Plugins'
$targetDir = Join-Path $pluginsRoot 'com.c1border.plugin'

New-Item -ItemType Directory -Force -Path $pluginsRoot | Out-Null

if (Test-Path $targetDir) {
    $item = Get-Item $targetDir -Force
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        cmd /c rmdir "$targetDir" | Out-Null
    } else {
        Remove-Item $targetDir -Recurse -Force
    }
}

if ($Junction) {
    cmd /c mklink /j "$targetDir" "$binDir"
    if ($LASTEXITCODE -ne 0) { throw "Failed to create directory junction." }
    Write-Host "`nLinked C1Border (dev junction): $targetDir -> $binDir"
} else {
    New-Item -ItemType Directory -Force -Path $targetDir | Out-Null
    foreach ($file in @('C1Border.dll', 'manifest.xml', 'icon.png', 'actionIcon.png')) {
        Copy-Item (Join-Path $binDir $file) (Join-Path $targetDir $file)
    }
    Write-Host "`nInstalled C1Border to: $targetDir"
}

Write-Host "Restart Capture One (or toggle C1Border off/on in Edit > Preferences > Plugins) to load the plugin."
