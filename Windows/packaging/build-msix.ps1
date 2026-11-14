[CmdletBinding()]
param(
    [ValidateSet("win-x64", "win-arm64")]
    [string]$Runtime = "win-x64",
    [string]$Version = "1.0.0.0",
    [string]$CertThumbprint = ""
)

$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $PSScriptRoot
$AppProj = Join-Path $Root "src\Svaram.App\Svaram.App.csproj"
$PublishDir = Join-Path $Root "dist\$Runtime\publish"
$StagingDir = Join-Path $Root "dist\$Runtime\msix-staging"
$OutMsix = Join-Path $Root "dist\Svaram-$Runtime.msix"
$OutZip = Join-Path $Root "dist\Svaram-$Runtime-portable.zip"

if (Test-Path $PublishDir) { Remove-Item -Recurse -Force $PublishDir }
if (Test-Path $StagingDir) { Remove-Item -Recurse -Force $StagingDir }
New-Item -ItemType Directory -Force -Path $PublishDir | Out-Null
New-Item -ItemType Directory -Force -Path $StagingDir | Out-Null

Write-Host "Publishing Svaram ($Runtime, Release)..."
dotnet publish $AppProj `
    -c Release `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=false `
    -p:PublishReadyToRun=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $PublishDir

Write-Host "Creating portable ZIP package..."
if (Test-Path $OutZip) { Remove-Item -Force $OutZip }
Compress-Archive -Path (Join-Path $PublishDir "*") -DestinationPath $OutZip

Write-Host "Staging MSIX payload..."
Copy-Item -Recurse -Force (Join-Path $PublishDir "*") $StagingDir
$AssetsSrc = Join-Path $Root "src\Svaram.App\Assets"
$AssetsDst = Join-Path $StagingDir "Assets"
New-Item -ItemType Directory -Force -Path $AssetsDst | Out-Null
Copy-Item -Force (Join-Path $AssetsSrc "*.png") $AssetsDst

$Arch = if ($Runtime -eq "win-arm64") { "arm64" } else { "x64" }
$ManifestRaw = Get-Content (Join-Path $PSScriptRoot "Package.appxmanifest") -Raw
$ManifestRaw = $ManifestRaw.Replace('ProcessorArchitecture="x64"', "ProcessorArchitecture=`"$Arch`"")
$ManifestRaw = $ManifestRaw.Replace('Version="1.0.0.0"', "Version=`"$Version`"")
Set-Content -Path (Join-Path $StagingDir "AppxManifest.xml") -Value $ManifestRaw -Encoding UTF8

$MakeAppx = Get-Command makeappx.exe -ErrorAction SilentlyContinue
if ($null -ne $MakeAppx) {
    if (Test-Path $OutMsix) { Remove-Item -Force $OutMsix }
    & $MakeAppx.Source pack /d $StagingDir /p $OutMsix /o
    if (-not [string]::IsNullOrWhiteSpace($CertThumbprint)) {
        $SignTool = Get-Command signtool.exe -ErrorAction SilentlyContinue
        if ($null -ne $SignTool) {
            & $SignTool.Source sign /fd SHA256 /sha1 $CertThumbprint /tr http://timestamp.digicert.com /td SHA256 $OutMsix
        }
    }
    Write-Host "MSIX built at $OutMsix"
} else {
    Write-Warning "makeappx.exe not found in PATH; MSIX manifest staged cleanly at $StagingDir."
}
