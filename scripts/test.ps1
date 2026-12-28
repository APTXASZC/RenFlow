param(
    [string]$Configuration = "Debug",
    [switch]$SkipSimulate
)

$ErrorActionPreference = "Stop"

function Find-MSBuild {
    $vsWhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vsWhere) {
        $found = & $vsWhere -latest -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" | Select-Object -First 1
        if ($found -and (Test-Path $found)) {
            return $found
        }
    }

    $candidates = @(
        "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe",
        "C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe",
        "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\MSBuild.exe",
        "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe"
    )
    foreach ($c in $candidates) {
        if (Test-Path $c) { return $c }
    }

    throw "MSBuild.exe not found. Please install Visual Studio 2022 or Build Tools."
}

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$slnPath = Join-Path $repoRoot "Tools\Nindoryu.sln"
$msbuild = Find-MSBuild

Write-Host "=== Building Nindoryu Pure-C# Solution ($Configuration) ===" -ForegroundColor Cyan
Write-Host "MSBuild: $msbuild"
& $msbuild $slnPath /t:Rebuild /p:Configuration=$Configuration /m /nologo /v:minimal
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$runnerExe = Join-Path $repoRoot "Tools\Projects\Nindoryu.HeadlessRunner\bin\$Configuration\Nindoryu.HeadlessRunner.exe"
if (-not (Test-Path $runnerExe)) {
    throw "HeadlessRunner executable not found at $runnerExe"
}

Write-Host ""
& $runnerExe --test
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

if (-not $SkipSimulate) {
    Write-Host ""
    & $runnerExe --simulate --seed 20261228 --days 360
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

Write-Host ""
Write-Host "ALL CHECKS PASSED." -ForegroundColor Green
