# Windows/packaging/build-msix.ps1
# Builds, publishes, and packages Svaram into an MSIX package.

param(
    [string]$Configuration = "Release",
    [string]$Architecture = "x64",
    [string]$OutputDir = "$PSScriptRoot/../../dist",
    [switch]$Sign = $false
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

# 4. Code Signing (Optional / CI Tag Release)
if ($Sign) {
    Write-Host "Signing MSIX package: $MsixFile..."
    $CertBase64 = $env:WINDOWS_CERTIFICATE_BASE64
    $CertPass = $env:WINDOWS_CERTIFICATE_PASSWORD

    if (-not [string]::IsNullOrEmpty($CertBase64)) {
        $PfxPath = "$PSScriptRoot/temp_cert.pfx"
        try {
            [System.IO.File]::WriteAllBytes($PfxPath, [System.Convert]::FromBase64String($CertBase64))
            & signtool.exe sign /fd SHA256 /a /f $PfxPath /p $CertPass /tr http://timestamp.digicert.com /td SHA256 $MsixFile
            Write-Host "Successfully signed $MsixFile"
        }
        finally {
            if (Test-Path $PfxPath) { Remove-Item $PfxPath -Force }
        }
    }
    elseif (-not [string]::IsNullOrEmpty($env:WINDOWS_CERTIFICATE_THUMBPRINT)) {
        $Thumbprint = $env:WINDOWS_CERTIFICATE_THUMBPRINT
        & signtool.exe sign /fd SHA256 /sha1 $Thumbprint /tr http://timestamp.digicert.com /td SHA256 $MsixFile
        Write-Host "Successfully signed $MsixFile with thumbprint $Thumbprint"
    }
    else {
        Write-Warning "Sign flag was set, but no certificate secrets were found. MSIX left unsigned."
    }
}

Write-Host "MSIX Packaging Complete: $MsixFile"
