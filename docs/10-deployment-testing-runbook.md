# Svaram Deployment & Testing Runbook
**Automated Test Battery, Build Packaging, Pre-Push Parity & Production Release SOP**  
*Document ID: DOC-RUN-10 • Version: 2.0.0 • Target: `main` Branch (macOS Active, Web Edge Proxy Active, Android Paused; Windows Removed via TCK-909)*

---

## 1. Local Automated Testing Protocols

### 1.1 macOS Unit & Stress Test Suites
Run the full `60`-suite automated battery from the workspace root:

```bash
swift run SvaramUnitTests
```
- **Execution Target:** `60` suites passing, `0` failures, `0` regressions.
- **Safety Invariant:** All runs inject mock protocols and isolated storage directories. Never touches live user defaults or macOS Keychain.

### 1.2 Node E2E & Design Token Checks
Verify prompt formatting, sequence integrity against Gemini endpoints, and UDS token generation determinism:

```bash
node tests/e2e-sequence-tests.spec.js
node tests/e2e-smart-polishing.spec.js
node scripts/design/build.mjs --check
```
- **Requirements:** Node.js 18+, valid test API key configured via environment variable `GEMINI_API_KEY` (when running live prompt checks).

### 1.3 Windows Unit & Platform Tests *(Retired via TCK-909)*
- Windows `.NET 10` source and CI workflow (`.github/workflows/windows.yml`) were removed from `main` under `TCK-909`.

### 1.4 Android Unit Tests (Gradle — Paused at `v1.1.0`)
Execute Android JVM unit tests verifying audio encoding and mode contracts:

```bash
cd Android && ./gradlew testDebugUnitTest
```
- **Expected Baselines:** All unit tests (`AacEncoderTest`, `OutputModeTest`, `WavEncoderTest`) passing 100% green.

### 1.5 Headless UI Snapshot Validation (`--validate-ui`)
Verify visual layout across all `13` screens/states offscreen without modifying live user settings:

```bash
swift run Svaram --validate-ui
```
Renders snapshots into `macos/ui/` (`01` through `13`). After manual visual inspection, keep `macos/ui/*.png` clean unless intentionally updating visual baselines.

---

## 2. Pre-Push Functionality & Latency Parity Gate

Before pushing any commit to `origin/main`, the automated pre-push gate (`./scripts/verify_pre_push.sh`) executes:

```mermaid
flowchart LR
    S1["1. Unit Tests<br/>(60 Suites)"] --> S2["2. E2E Specs<br/>(Sequence & Polish)"]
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

### 3.2 Windows Packaging *(Retired via TCK-909)*
- Windows MSIX/ZIP builds were removed from `main` alongside `Windows/` and `.github/workflows/windows.yml`.

### 3.3 Android APK Packaging *(Paused at `v1.1.0`)*
Execute from repository root:

```bash
cd Android
./gradlew assembleRelease
```
- Outputs release APK at `Android/app/build/outputs/apk/release/app-release.apk`.

### 3.4 Vercel Serverless Edge Proxy Deployment
Execute from repository root:

```bash
bunx vercel deploy --prod
```
- **Target Project:** `svaram-admin-console` (`web/svaram`)
- **Required Remote Secret:** `GEMINI_API_KEY` (configured in Vercel project environment variables)
- **Live Health & Route Verification:**
  ```bash
  curl -s https://svaram-admin-console.vercel.app/api/v1/gemini/health
  curl -s https://svaram-admin-console.vercel.app/api/v1/gemini/models
  ```

---

## 4. Production Release Checklist

Before tagging and publishing a GitHub Release:

- [ ] All `60` unit and stress test suites pass on macOS (`swift run SvaramUnitTests`).
- [ ] `node scripts/design/build.mjs --check` exits `0` (31 icons + design tokens match across SwiftUI, WPF XAML, and Android Compose).
- [ ] Android lint and unit tests pass (`./gradlew testReleaseUnitTest`, when modifying `Android/`).
- [ ] Pre-push parity benchmark confirms zero token size or latency regressions against prior release.
- [ ] No hardcoded secrets, test keys, or proprietary terms present in git diff.
- [ ] Second Brain documentation notes (`wiki/`) and `log.md` updated in place.
- [ ] Release notes created in `docs/releases/v{VERSION}-notes.md`.
- [ ] Binaries generated and verified with SHA-256 checksums (`shasum -a 256 dist/* > dist/SHA256SUMS.txt`).
