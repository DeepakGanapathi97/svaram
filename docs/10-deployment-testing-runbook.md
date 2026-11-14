# Svaram Deployment & Testing Runbook
**Automated Test Battery, Build Packaging, Pre-Push Parity & Production Release SOP**  
*Document ID: DOC-RUN-10 • Version: 2.0.0 • Target: `main` Branch (macOS, Windows, Android)*

---

## 1. Local Automated Testing Protocols

### 1.1 macOS Unit & Stress Test Suites
Run the full 56-suite automated battery from the workspace root:

```bash
swift run SvaramUnitTests
```
- **Execution Target:** 56 suites passing, 0 failures, 0 regressions.
- **Safety Invariant:** All runs inject mock protocols and isolated storage directories. Never touches live user defaults or macOS Keychain.

### 1.2 Playwright & Node E2E Test Suites
Verify prompt formatting and sequence integrity against real Gemini endpoints:

```bash
node tests/e2e-sequence-tests.spec.js
node tests/e2e-smart-polishing.spec.js
```
- **Requirements:** Node.js 18+, valid test API key configured via environment variable `GEMINI_API_KEY`.

### 1.3 Windows Unit & Platform Tests (PowerShell / macOS)
Execute on a development host:

```powershell
# Core MVVM & prompt tests (runs on macOS or Windows)
dotnet test Windows/tests/Svaram.Core.Tests/Svaram.Core.Tests.csproj -c Release

# Native Win32 Platform tests (requires Windows host)
dotnet test Windows/tests/Svaram.Platform.Tests/Svaram.Platform.Tests.csproj -c Release
```
- **Expected Baselines:** 28/28 passing in `Svaram.Core.Tests`, 7/7 passing in `Svaram.Platform.Tests`.

### 1.4 Android Unit Tests (Gradle)
Execute Android JVM unit tests verifying audio encoding and mode contracts:

```bash
cd android && ./gradlew testDebugUnitTest
```
- **Expected Baselines:** All unit tests (`AacEncoderTest`, `OutputModeTest`, `WavEncoderTest`) passing 100% green.

### 1.5 Headless UI Snapshot Validation (`--validate-ui`)
Verify visual layout across all screens offscreen without modifying live user settings:

- **macOS:**
  ```bash
  swift run Svaram --validate-ui
  ```
  Renders snapshots into temporary storage; restores unmodified `macos/ui/*.png` baseline files upon completion.
- **Windows:**
  ```powershell
  $out = Join-Path $env:TEMP "svaram-win-ui"
  Windows\src\Svaram.App\bin\Release\net10.0-windows\Svaram.exe --validate-ui $out
  Get-ChildItem $out -Filter *.png | Format-Table Name, Length
  ```

---

## 2. Pre-Push Functionality & Latency Parity Gate

Before pushing any commit to `origin/main`, the automated pre-push gate (`./scripts/verify_pre_push.sh`) executes:

```mermaid
flowchart LR
    S1["1. Unit Tests<br/>(56 Suites)"] --> S2["2. E2E Specs<br/>(Sequence & Polish)"]
    S2 --> S3["3. Competitor Scrub<br/>(Zero competitor grep)"]
    S3 --> S4["4. UI Validation<br/>(--validate-ui)"]
    S4 --> S5["5. Parity Benchmark<br/>(scripts/parity_benchmark.swift)"]
    S5 --> PASS["PASS: Git Push Allowed"]
```

Command:
```bash
./scripts/verify_pre_push.sh
```

**Pass Criteria:**
1. `swift run SvaramUnitTests` passes 100% green.
2. Both Node E2E test specs complete successfully.
3. Competitor code search confirms zero matches for prohibited proprietary competitor terms.
4. UI validation completes with clean git working tree on `macos/ui/*.png`.
5. `parity_benchmark.swift` verifies that prompt token sizes and pipeline latencies show zero regressions against `origin/main`.

---

## 3. Production Release Packaging Protocols

### 3.1 macOS Release Build (`./build_app.sh`)
Execute the canonical release packaging script on macOS:

```bash
chmod +x ./build_app.sh
./build_app.sh
```

**Clean Latest-Build-Only Automation:**
1. **Process Termination:** Silently checks for and stops any active `Svaram` or `Svara` processes.
2. **Clutter Purge:** Silently unregisters duplicate app instances via LaunchServices (`/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister -u`) and deletes older duplicate bundles (`./Svaram*.app`, `./dmg_staging`, `/Applications/Svaram-*.app`, and `./dist/*.dmg`).
3. **Canonical Installation:** Installs one canonical bundle at `/Applications/Svaram.app`.
4. **Code Signing:** Signs with designated requirement identifier `com.deepakganapathi.svaram` and entitlements `macos/Svaram.entitlements`.
5. **Immediate Launch:** Starts the canonical `/Applications/Svaram.app` instance so the tested build runs live on the developer's desktop.

### 3.2 Windows MSIX & Portable ZIP Packaging
Execute on a Windows build host with Windows SDK installed:

```powershell
pwsh Windows/packaging/build-msix.ps1 -Runtime win-x64 -Configuration Release
```
- Outputs signed MSIX bundle (`Svaram-v1.2.1-win-x64.msix`) and standalone portable ZIP package (`Svaram-v1.2.1-win-x64.zip`) under `Windows/dist/`.

### 3.3 Android APK Packaging
Execute from repository root:

```bash
cd Android
./gradlew assembleRelease
```
- Outputs release APK at `Android/app/build/outputs/apk/release/app-release.apk`.

---

## 4. Production Release Checklist

Before tagging and publishing a GitHub Release:

- [ ] All 56 unit and stress test suites pass on macOS (`swift run SvaramUnitTests`).
- [ ] Windows test suite passes 100% green (`dotnet test Windows/Svaram.slnx -c Release`).
- [ ] Android lint and unit tests pass (`./gradlew testReleaseUnitTest`).
- [ ] Pre-push parity benchmark confirms zero token size or latency regressions against prior release.
- [ ] No hardcoded secrets, test keys, or proprietary terms present in git diff.
- [ ] Second Brain documentation notes (`wiki/`) and `log.md` updated in place.
- [ ] Release notes created in `docs/releases/v{VERSION}-notes.md`.
- [ ] Binaries generated and verified with SHA-256 checksums (`shasum -a 256 dist/* > dist/SHA256SUMS.txt`).
