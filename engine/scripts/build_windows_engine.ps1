param(
    [ValidateSet("x64", "arm64")]
    [string]$Architecture = $(if ($env:PROCESSOR_ARCHITECTURE -eq "ARM64") { "arm64" } else { "x64" })
)

$ErrorActionPreference = "Stop"

$EngineDir = Split-Path -Parent $PSScriptRoot
$CacheDir = Join-Path $EngineDir ".cache"
$BuildDir = Join-Path $EngineDir ".build"
$RuntimeDir = Join-Path (Join-Path $BuildDir "windows-$Architecture") "runtime"
$ManifestPath = Join-Path $EngineDir "manifest.json"
$Manifest = Get-Content -Raw -Path $ManifestPath | ConvertFrom-Json

New-Item -ItemType Directory -Force -Path $CacheDir, $BuildDir | Out-Null

function Get-VerifiedArtifact {
    param(
        [object]$Section,
        [string]$UrlKey,
        [string]$ShaKey,
        [string]$DestPath
    )

    $url = $Section.$UrlKey
    $expectedSha = ($Section.$ShaKey).ToLowerInvariant()
    if (-not (Test-Path $DestPath)) {
        Write-Host "==> Downloading $(Split-Path -Leaf $DestPath)..."
        $partPath = "$DestPath.part"
        Remove-Item -Force -ErrorAction SilentlyContinue $partPath
        Invoke-WebRequest -Uri $url -OutFile $partPath -UseBasicParsing
        Move-Item -Force $partPath $DestPath
    }

    $actualSha = (Get-FileHash -Algorithm SHA256 -Path $DestPath).Hash.ToLowerInvariant()
    if ($actualSha -ne $expectedSha) {
        Remove-Item -Force -ErrorAction SilentlyContinue $DestPath
        throw "SHA-256 mismatch for $(Split-Path -Leaf $DestPath): expected $expectedSha, got $actualSha"
    }
}

$llamaKey = if ($Architecture -eq "arm64") { "windows_arm64" } else { "windows_x86_64" }
$transcribeArchive = Join-Path $CacheDir "transcribe-native-0.5.2-windows-x86_64-cpu-vulkan.tar.gz"
$llamaArchive = Join-Path $CacheDir ("llama-b12927-bin-win-" + $Architecture + ".zip")

Get-VerifiedArtifact -Section $Manifest.transcribe_cpp -UrlKey "windows_x86_64_url" -ShaKey "windows_x86_64_sha256" -DestPath $transcribeArchive
Get-VerifiedArtifact -Section $Manifest.llama_cpp -UrlKey "${llamaKey}_url" -ShaKey "${llamaKey}_sha256" -DestPath $llamaArchive

$StageTmp = Join-Path ([System.IO.Path]::GetTempPath()) ("svaram-engine-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $StageTmp | Out-Null

try {
    $TranscribeExtract = Join-Path $StageTmp "transcribe"
    $LlamaExtract = Join-Path $StageTmp "llama"
    New-Item -ItemType Directory -Force -Path $TranscribeExtract, $LlamaExtract | Out-Null

    tar -xf $transcribeArchive -C $TranscribeExtract
    if ($LASTEXITCODE -ne 0) {
        throw "Failed extracting $transcribeArchive"
    }

    Expand-Archive -Path $llamaArchive -DestinationPath $LlamaExtract -Force

    if (Test-Path $RuntimeDir) {
        Remove-Item -Recurse -Force $RuntimeDir
    }
    $RuntimeLlamaDir = Join-Path $RuntimeDir "llama"
    New-Item -ItemType Directory -Force -Path $RuntimeDir, $RuntimeLlamaDir | Out-Null

    # Copy llama-completion.exe and runtime DLLs (Vulkan / ggml / llama)
    $llamaExe = Get-ChildItem -Path $LlamaExtract -Filter "llama-completion.exe" -Recurse | Select-Object -First 1
    if (-not $llamaExe) {
        throw "llama-completion.exe not found in $llamaArchive"
    }
    Copy-Item -Force $llamaExe.FullName (Join-Path $RuntimeLlamaDir "llama-completion.exe")
    Get-ChildItem -Path $LlamaExtract -Filter "*.dll" -Recurse | ForEach-Object {
        Copy-Item -Force $_.FullName (Join-Path $RuntimeLlamaDir $_.Name)
    }

    # Copy transcribe.cpp runtime DLLs alongside svaram-engine.exe so Windows DLL search finds them automatically
    $transcribeDlls = Get-ChildItem -Path $TranscribeExtract -Filter "*.dll" -Recurse
    foreach ($dll in $transcribeDlls) {
        Copy-Item -Force $dll.FullName (Join-Path $RuntimeDir $dll.Name)
    }

    # Note: upstream transcribe.cpp v0.5.2 publishes x86_64 Windows binaries; compile svaram-engine.exe as x64
    # (runs natively on x64 and under x64 emulation on Windows 11 ARM64) when no native ARM64 transcribe.lib exists.
    $transcribeHeader = Get-ChildItem -Path $TranscribeExtract -Filter "transcribe.h" -Recurse | Select-Object -First 1
    if (-not $transcribeHeader) {
        $headersZip = Join-Path $CacheDir "TranscribeCpp.xcframework.zip"
        Get-VerifiedArtifact -Section $Manifest.transcribe_cpp -UrlKey "headers_url" -ShaKey "headers_sha256" -DestPath $headersZip
        $HeadersExtract = Join-Path $StageTmp "headers"
        Expand-Archive -Path $headersZip -DestinationPath $HeadersExtract -Force
        $transcribeHeader = Get-ChildItem -Path $HeadersExtract -Filter "transcribe.h" -Recurse | Select-Object -First 1
    }
    if (-not $transcribeHeader) {
        throw "transcribe.h not found in extracted transcribe artifacts"
    }

    $transcribeLib = Get-ChildItem -Path $TranscribeExtract -Filter "*transcribe*.lib" -Recurse | Select-Object -First 1
    $clCmd = Get-Command cl.exe -ErrorAction SilentlyContinue
    if (-not $clCmd) {
        $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
        if (Test-Path $vswhere) {
            $vsPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath | Select-Object -First 1
            if ($vsPath) {
                $vsDevCmd = Join-Path $vsPath "Common7\Tools\VsDevCmd.bat"
                if (Test-Path $vsDevCmd) {
                    $envDump = cmd /c "`"$vsDevCmd`" -no_logo -arch=x64 && set"
                    foreach ($entry in $envDump) {
                        $idx = $entry.IndexOf('=')
                        if ($idx -gt 0) {
                            $k = $entry.Substring(0, $idx)
                            $v = $entry.Substring($idx + 1)
                            [System.Environment]::SetEnvironmentVariable($k, $v, "Process")
                        }
                    }
                    $clCmd = Get-Command cl.exe -ErrorAction SilentlyContinue
                }
            }
        }
    }

    $dllFile = Get-ChildItem -Path $RuntimeDir -Filter "*transcribe*.dll" | Select-Object -First 1
    if (-not $transcribeLib -and $dllFile) {
        $dumpbinCmd = Get-Command dumpbin.exe -ErrorAction SilentlyContinue
        $libCmd = Get-Command lib.exe -ErrorAction SilentlyContinue
        if ($dumpbinCmd -and $libCmd) {
            Write-Host "==> Generating x64 import library from $($dllFile.Name)..."
            $exportsOutput = & dumpbin.exe /EXPORTS $dllFile.FullName
            $defPath = Join-Path $StageTmp "transcribe.def"
            $generatedLib = Join-Path $StageTmp "transcribe.lib"
            $defLines = [System.Collections.Generic.List[string]]::new()
            $defLines.Add("LIBRARY $($dllFile.BaseName)")
            $defLines.Add("EXPORTS")
            foreach ($line in $exportsOutput) {
                if ($line -match '^\s*\d+\s+[0-9A-Fa-f]+\s+[0-9A-Fa-f]+\s+([A-Za-z_][A-Za-z0-9_@$?]*)') {
                    $sym = $matches[1]
                    if ($sym -ne '[NONAME]') {
                        $defLines.Add("    $sym")
                    }
                }
            }
            if ($defLines.Count -le 2) {
                throw "No exports extracted from $($dllFile.FullName)"
            }
            Set-Content -Path $defPath -Value $defLines -Encoding ASCII
            & lib.exe /NOLOGO "/DEF:$defPath" "/OUT:$generatedLib" /MACHINE:X64
            if ($LASTEXITCODE -eq 0 -and (Test-Path $generatedLib)) {
                $transcribeLib = Get-Item $generatedLib
            }
        }
    }

    $outputExe = Join-Path $RuntimeDir "svaram-engine.exe"
    $mainCpp = Join-Path $EngineDir "src\main.cpp"

    if ($clCmd -and $transcribeLib) {
        Write-Host "==> Compiling svaram-engine.exe (x64 MSVC)..."
        & cl.exe /nologo /std:c++17 /O2 /EHsc "/I$($transcribeHeader.DirectoryName)" $mainCpp "/Fe:$outputExe" /link $transcribeLib.FullName
        if ($LASTEXITCODE -ne 0) {
            throw "cl.exe failed building svaram-engine.exe"
        }
    }
    elseif ((Get-Command clang++.exe -ErrorAction SilentlyContinue) -and $transcribeLib) {
        Write-Host "==> Compiling svaram-engine.exe (x64 clang++)..."
        & clang++.exe --target=x86_64-pc-windows-msvc -D_ALLOW_COMPILER_AND_STL_VERSION_MISMATCH -std=c++17 -O2 "-I$($transcribeHeader.DirectoryName)" $mainCpp $transcribeLib.FullName -o $outputExe
        if ($LASTEXITCODE -ne 0) {
            throw "clang++ failed building svaram-engine.exe"
        }
    }
    else {
        throw "Could not locate MSVC/clang++ and import library to compile svaram-engine.exe."
    }

    Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $PWD "main.obj")
    Write-Host "==> Staged Windows engine runtime ($Architecture) in $RuntimeDir"
}
finally {
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $StageTmp
}
