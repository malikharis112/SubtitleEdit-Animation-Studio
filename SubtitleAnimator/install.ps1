$ErrorActionPreference = "Stop"
$root = Join-Path $env:LOCALAPPDATA "SubtitleAnimator"
Write-Host "Installing Animation Studio..." -ForegroundColor Cyan
New-Item -ItemType Directory -Path $root -Force | Out-Null
python -m venv "$root\.venv"
if ($LASTEXITCODE -ne 0) { throw "Python environment creation failed." }
$python = Join-Path $root ".venv\Scripts\python.exe"
& $python -m pip install -r "$PSScriptRoot\requirements.txt"
if ($LASTEXITCODE -ne 0) { throw "Dependency installation failed." }
Copy-Item "$PSScriptRoot\animation_engine_v2.py" "$root\animation_engine_v2.py" -Force
Write-Host "Animation Studio installed successfully!" -ForegroundColor Green
