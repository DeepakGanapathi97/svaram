# Build & Publish Svaram for Windows (Single-File Win64 Executable)
$ErrorActionPreference = "Stop"

Set-Location $PSScriptRoot\Svaram.Windows

Write-Host "==> Restoring & publishing Svaram.exe (win-x64, net8.0-windows)..." -ForegroundColor Cyan
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -o ..\dist

Write-Host "==> Built Svaram for Windows at: $PSScriptRoot\dist\Svaram.exe" -ForegroundColor Green
