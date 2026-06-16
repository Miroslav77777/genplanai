$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectPath = Join-Path $repoRoot "WindowsFormsApp1\WindowsFormsApp1.csproj"
$msbuild = Get-Command MSBuild.exe -ErrorAction SilentlyContinue

if (-not $msbuild) {
    $defaultMsBuild = "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe"
    if (Test-Path $defaultMsBuild) {
        $msbuild = Get-Item $defaultMsBuild
    }
}

if (-not $msbuild) {
    throw "MSBuild.exe was not found. Build the project from Visual Studio, or install Visual Studio Build Tools."
}

& (Join-Path $repoRoot "build_backend.ps1")
& $msbuild.FullName $projectPath /p:Configuration=Release /p:Platform=AnyCPU

Write-Host "Release folder: $(Join-Path $repoRoot 'WindowsFormsApp1\bin\Release')"
