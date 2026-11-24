param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Find-MSBuild {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $path = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        if ($path -and (Test-Path $path)) { return $path }
    }
    $cmd = Get-Command msbuild.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    throw "MSBuild.exe not found. Please install Visual Studio or Visual Studio Build Tools."
}

$msbuild = Find-MSBuild
Write-Host "Using MSBuild: $msbuild"
& $msbuild (Join-Path $root 'C1Border.sln') "/p:Configuration=$Configuration" '/p:Platform=x64' '/v:minimal'
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if (-not $SkipTests) {
    $testExe = Join-Path $root "tests\C1Border.Tests\bin\$Configuration\C1Border.Tests.exe"
    Write-Host "`nRunning tests: $testExe"
    & $testExe
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
