param(
    [string]$Python = "",
    [switch]$Clean
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$backendDir = Join-Path $repoRoot "WindowsFormsApp1\apps\OllamaFormatter"
$venvDir = Join-Path $backendDir ".venv"
$venvPython = Join-Path $venvDir "Scripts\python.exe"
$tempDir = Join-Path $repoRoot ".tmp"
New-Item -ItemType Directory -Force -Path $tempDir | Out-Null
$env:TEMP = $tempDir
$env:TMP = $tempDir

if ([string]::IsNullOrWhiteSpace($Python)) {
    $localPython = Join-Path $env:LOCALAPPDATA "Programs\Python\Python312\python.exe"
    if (Test-Path $localPython) {
        $Python = $localPython
    }
    else {
        $Python = "py"
    }
}

if ($Clean) {
    Remove-Item -LiteralPath (Join-Path $backendDir "build") -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath (Join-Path $backendDir "dist") -Recurse -Force -ErrorAction SilentlyContinue
}

if (-not (Test-Path $venvPython)) {
    Push-Location $backendDir
    try {
        if ($Python -eq "py") {
            & py -3 -m venv .venv
        }
        else {
            & $Python -m venv .venv
        }
    }
    finally {
        Pop-Location
    }
}

& $venvPython -m pip install --upgrade pip
& $venvPython -m pip install -r (Join-Path $backendDir "requirements.txt") pyinstaller

Push-Location $backendDir
try {
    & $venvPython -m PyInstaller `
        --noconfirm `
        --clean `
        --onedir `
        --name OllamaFormatter `
        --collect-submodules fastapi `
        --collect-submodules pydantic `
        --collect-submodules uvicorn `
        run_backend.py
}
finally {
    Pop-Location
}

$exePath = Join-Path $backendDir "dist\OllamaFormatter.exe"
if (-not (Test-Path $exePath)) {
    throw "Backend executable was not created: $exePath"
}

Write-Host "Backend executable created: $exePath"
