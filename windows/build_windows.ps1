# Build, Test, Package, & Install Svaram for Windows (.NET 10 WPF)
param(
    [switch]$Package,
    [switch]$SkipTests,
    [switch]$NoLaunch
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$solutionPath = Join-Path $PSScriptRoot "Svaram.slnx"
$projectPath = Join-Path $PSScriptRoot "Svaram.Windows\Svaram.Windows.csproj"
$setupProjectPath = Join-Path $PSScriptRoot "Svaram.Setup\Svaram.Setup.csproj"
$testsPath = Join-Path $PSScriptRoot "Svaram.Tests\Svaram.Tests.csproj"
$installDir = Join-Path $env:LOCALAPPDATA "Programs\Svaram"
$distDir = Join-Path $PSScriptRoot "dist"
$appVersion = "1.2.1"

function Remove-StaleLocaleDirs([string]$rootDir) {
    if (-not (Test-Path $rootDir)) { return }
    foreach ($loc in @("cs","de","es","fr","it","ja","ko","pl","pt-BR","ru","tr","zh-Hans","zh-Hant")) {
        $dir = Join-Path $rootDir $loc
        if (Test-Path $dir) {
            Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue
        }
    }
}

function Register-WindowsApp([string]$targetDir) {
    $exePath = Join-Path $targetDir "Svaram.exe"
    $uninstallPath = Join-Path $targetDir "uninstall.ps1"

    $uninstallScript = @'
param([switch]$PurgeData)
$ErrorActionPreference = "SilentlyContinue"
Get-Process -Name Svaram, Svara -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

$startMenuLink = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Svaram.lnk"
$desktopLink = Join-Path ([Environment]::GetFolderPath("DesktopDirectory")) "Svaram.lnk"
if (Test-Path $startMenuLink) { Remove-Item -Force $startMenuLink }
if (Test-Path $desktopLink) { Remove-Item -Force $desktopLink }

Remove-ItemProperty -Path "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" -Name "Svaram" -ErrorAction SilentlyContinue
Remove-Item -Path "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Svaram" -Recurse -Force -ErrorAction SilentlyContinue

if ($PurgeData) {
    $dataDir = Join-Path $env:LOCALAPPDATA "Svaram"
    if (Test-Path $dataDir) { Remove-Item -Recurse -Force $dataDir }
}

$installRoot = $PSScriptRoot
Start-Process powershell.exe -WindowStyle Hidden -ArgumentList @(
    "-NoProfile",
    "-Command",
    "Start-Sleep -Seconds 1; if (Test-Path '$installRoot') { Remove-Item -Recurse -Force '$installRoot' -ErrorAction SilentlyContinue }"
)
'@
    Set-Content -Path $uninstallPath -Value $uninstallScript -Encoding UTF8

    $startMenuPrograms = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
    New-Item -ItemType Directory -Force -Path $startMenuPrograms | Out-Null
    $shortcutPath = Join-Path $startMenuPrograms "Svaram.lnk"
    $wsh = New-Object -ComObject WScript.Shell
    $sc = $wsh.CreateShortcut($shortcutPath)
    $sc.TargetPath = $exePath
    $sc.WorkingDirectory = $targetDir
    $sc.Description = "Svaram — Voice-First Agent Prompt Architect"
    $sc.IconLocation = "$exePath,0"
    $sc.Save()

    $totalBytes = (Get-ChildItem -Path $targetDir -Recurse -File | Measure-Object -Property Length -Sum).Sum
    $estimatedKb = [int][Math]::Max(1024, [Math]::Floor($totalBytes / 1024))

    $regPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Svaram"
    New-Item -Path $regPath -Force | Out-Null
    Set-ItemProperty -Path $regPath -Name "DisplayName" -Value "Svaram"
    Set-ItemProperty -Path $regPath -Name "DisplayVersion" -Value $appVersion
    Set-ItemProperty -Path $regPath -Name "Publisher" -Value "Deepak Ganapathi"
    Set-ItemProperty -Path $regPath -Name "InstallLocation" -Value $targetDir
    Set-ItemProperty -Path $regPath -Name "DisplayIcon" -Value "$exePath,0"
    Set-ItemProperty -Path $regPath -Name "UninstallString" -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$uninstallPath`""
    Set-ItemProperty -Path $regPath -Name "QuietUninstallString" -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$uninstallPath`""
    Set-ItemProperty -Path $regPath -Name "NoModify" -Value 1 -Type DWord
    Set-ItemProperty -Path $regPath -Name "NoRepair" -Value 1 -Type DWord
    Set-ItemProperty -Path $regPath -Name "EstimatedSize" -Value $estimatedKb -Type DWord
}

Write-Host "==> Checking design token parity..." -ForegroundColor Cyan
node (Join-Path $repoRoot "scripts\design\build.mjs") --check
if ($LASTEXITCODE -ne 0) { throw "Design token verification failed." }

if (-not $SkipTests -and $env:SKIP_TESTS -ne "1") {
    Write-Host "==> Running Svaram.Tests (unit & integration suite)..." -ForegroundColor Cyan
    dotnet test $testsPath -c Release
    if ($LASTEXITCODE -ne 0) { throw "Svaram.Tests failed." }
}

Write-Host "==> Stopping any running Svaram or legacy Svara processes..." -ForegroundColor Yellow
Get-Process -Name Svaram, Svara -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 600

Write-Host "==> Publishing Svaram.exe (win-x64, net10.0-windows) to $installDir..." -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path $installDir | Out-Null
Remove-StaleLocaleDirs $installDir
dotnet publish $projectPath -c Release -r win-x64 --self-contained true -p:SatelliteResourceLanguages=en -o $installDir
if ($LASTEXITCODE -ne 0) { throw "Publish failed." }
Remove-StaleLocaleDirs $installDir
Get-ChildItem -Path $installDir -Filter "*.pdb" -ErrorAction SilentlyContinue | Remove-Item -Force

Register-WindowsApp $installDir
Write-Host "==> Registered Start Menu shortcut & Add/Remove Programs entry (Svaram v$appVersion)." -ForegroundColor Green

if ($Package -or $env:PACKAGE_DIST -eq "1") {
    Write-Host "==> Packaging Windows distribution artifacts into $distDir..." -ForegroundColor Cyan
    New-Item -ItemType Directory -Force -Path $distDir | Out-Null
    $stagingPayload = Join-Path $distDir "staging_payload"
    $stagingSetup = Join-Path $distDir "staging_setup"
    if (Test-Path $stagingPayload) { Remove-Item -Recurse -Force $stagingPayload }
    if (Test-Path $stagingSetup) { Remove-Item -Recurse -Force $stagingSetup }
    New-Item -ItemType Directory -Force -Path $stagingPayload | Out-Null

    Get-ChildItem -Path $installDir | Where-Object { $_.Name -ne "uninstall.ps1" } | Copy-Item -Destination $stagingPayload -Recurse -Force
    $zipPath = Join-Path $distDir "Svaram-v$appVersion-win-x64-portable.zip"
    if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
    Compress-Archive -Path (Join-Path $stagingPayload "*") -DestinationPath $zipPath -CompressionLevel Optimal

    $setupPublishDir = $stagingSetup
    dotnet publish $setupProjectPath -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PayloadZipPath="$zipPath" -o $setupPublishDir
    if ($LASTEXITCODE -ne 0) { throw "Svaram.Setup publish failed." }

    $setupExe = Join-Path $distDir "Svaram-Setup-v$appVersion-win-x64.exe"
    if (Test-Path $setupExe) { Remove-Item -Force $setupExe }
    Move-Item -Force (Join-Path $setupPublishDir "Svaram-Setup.exe") $setupExe

    Remove-Item -Recurse -Force $stagingPayload, $stagingSetup -ErrorAction SilentlyContinue

    $hashesPath = Join-Path $distDir "SHA256SUMS.txt"
    $hashLines = Get-ChildItem -Path $distDir -File | Where-Object { $_.Name -ne "SHA256SUMS.txt" } | ForEach-Object {
        $h = (Get-FileHash -Algorithm SHA256 -Path $_.FullName).Hash.ToLowerInvariant()
        "$h  $($_.Name)"
    }
    Set-Content -Path $hashesPath -Value $hashLines -Encoding ASCII
    Write-Host "==> Packaged: $zipPath" -ForegroundColor Green
    Write-Host "==> Packaged: $setupExe" -ForegroundColor Green
}

if (-not $NoLaunch -and $env:NO_LAUNCH -ne "1") {
    Write-Host "==> Launching latest Svaram on interactive desktop..." -ForegroundColor Cyan
    $exePath = Join-Path $installDir "Svaram.exe"
    Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = "`"$exePath`"" } | Out-Null
    Write-Host "==> Svaram is now running cleanly." -ForegroundColor Green
}
