# Build, Publish, & Install Svaram for Windows (.NET 10 WPF Self-Contained)
$ErrorActionPreference = "Stop"

$projectPath = Join-Path $PSScriptRoot "Svaram.Windows\Svaram.Windows.csproj"
$installDir = Join-Path $env:LOCALAPPDATA "Programs\Svaram"

Write-Host "==> Stopping any running Svaram process..." -ForegroundColor Yellow
Get-Process -Name Svaram -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 600

Write-Host "==> Restoring & publishing Svaram.exe (win-x64, net10.0-windows)..." -ForegroundColor Cyan
dotnet publish $projectPath -c Release -r win-x64 --self-contained true -o $installDir

Write-Host "==> Published Svaram to $installDir\Svaram.exe" -ForegroundColor Green

if ($env:NO_LAUNCH -ne "1") {
    Write-Host "==> Launching latest Svaram on desktop..." -ForegroundColor Cyan
    Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = "$installDir\Svaram.exe" }
    Write-Host "==> Svaram is now running on interactive desktop." -ForegroundColor Green
}
