# Build & Publish Svara for Windows (Single-File Win64 Executable)
$ErrorActionPreference = "Stop"

Set-Location $PSScriptRoot\Svara.Windows

Write-Host "==> Restoring & publishing Svara.exe (win-x64, net8.0-windows)..." -ForegroundColor Cyan
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -o ..\dist

Write-Host "==> Built Svara for Windows at: $PSScriptRoot\dist\Svara.exe" -ForegroundColor Green
