param(
    [ValidateSet("x64", "arm64")]
    [string]$Architecture = $(if ($env:PROCESSOR_ARCHITECTURE -eq "ARM64") { "arm64" } else { "x64" }),
    [string]$Configuration = "Release",
    [switch]$SkipEngineBuild,
    [switch]$PackageZip
)

$ErrorActionPreference = "Stop"

$WindowsRoot = $PSScriptRoot
$RepoRoot = Split-Path -Parent $WindowsRoot
$EngineBuildScript = Join-Path $RepoRoot "engine\scripts\build_windows_engine.ps1"
$AppProject = Join-Path $WindowsRoot "Sources\App\Svaram.App.csproj"
$DistDir = Join-Path $WindowsRoot "dist"
$Platform = if ($Architecture -eq "arm64") { "ARM64" } else { "x64" }
$RuntimeId = "win-$Architecture"

if (-not $SkipEngineBuild) {
    Write-Host "==> Building Windows native engine runtime ($Architecture)..."
    & $EngineBuildScript -Architecture $Architecture
    if ($LASTEXITCODE -ne 0) {
        throw "Engine build failed for architecture $Architecture"
    }
}

$PublishDir = Join-Path $DistDir "Svaram-$RuntimeId"
if (Test-Path $PublishDir) {
    Remove-Item -Recurse -Force $PublishDir
}

Write-Host "==> Publishing Svaram.App ($Configuration, $RuntimeId)..."
dotnet publish $AppProject -c $Configuration -p:Platform=$Platform -r $RuntimeId --self-contained -o $PublishDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed for $RuntimeId"
}

$PublishedPri = Join-Path $PublishDir "Svaram.pri"
if (-not (Test-Path $PublishedPri)) {
    throw "Published WinUI app is missing Svaram.pri at $PublishedPri"
}

if ($PackageZip) {
    New-Item -ItemType Directory -Force -Path $DistDir | Out-Null
    $ZipPath = Join-Path $DistDir "Svaram-Windows-$Architecture.zip"
    Remove-Item -Force -ErrorAction SilentlyContinue $ZipPath
    Compress-Archive -Path "$PublishDir\*" -DestinationPath $ZipPath -Force
    Write-Host "==> Packaged $ZipPath"
}
else {
    Write-Host "==> Published self-contained app at $PublishDir"
}
