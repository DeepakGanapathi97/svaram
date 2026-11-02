# Windows/packaging/build-msix.ps1
# Builds, publishes, and packages Svaram into an MSIX package.

param(
    [string]$Configuration = "Release",
    [string]$Architecture = "x64",
    [string]$OutputDir = "$PSScriptRoot/../../dist"
)

$ErrorActionPreference = "Stop"

Write-Host "=================================================="
Write-Host "Building Svaram MSIX Package"
Write-Host "Config: $Configuration | Arch: $Architecture"
Write-Host "=================================================="

$ProjectDir = "$PSScriptRoot/../src/Svaram.App"
$PublishDir = "$ProjectDir/bin/$Configuration/net10.0-windows/win-$Architecture/publish"

# 1. Publish WPF App with ReadyToRun & Tiered PGO
Write-Host "Publishing Svaram.App..."
dotnet publish "$ProjectDir/Svaram.App.csproj" `
    -c $Configuration `
    -r "win-$Architecture" `
    --self-contained false `
    -o $PublishDir

# 2. Prepare layout
$LayoutDir = "$PSScriptRoot/layout"
if (Test-Path $LayoutDir) { Remove-Item $LayoutDir -Recurse -Force }
New-Item -ItemType Directory -Path $LayoutDir -Force | Out-Null

Copy-Item "$PublishDir/*" -Destination $LayoutDir -Recurse -Force
Copy-Item "$PSScriptRoot/Package.appxmanifest" -Destination "$LayoutDir/AppxManifest.xml"

# 3. Create MSIX package
if (-not (Test-Path $OutputDir)) { New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null }
$MsixFile = "$OutputDir/Svaram-$Architecture.msix"

Write-Host "Creating MSIX: $MsixFile"
& makeappx.exe pack /d $LayoutDir /p $MsixFile /nv

Write-Host "MSIX Packaging Complete: $MsixFile"
