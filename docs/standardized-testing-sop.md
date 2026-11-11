# Svaram Standardized Verification & Performance Testing Protocol (SOP)

This document establishes the official verification, regression prevention, and latency benchmarking procedure for all major code changes across Svaram (macOS, Android, and Core AI Pipelines).

---

## 1. Quality & Performance SLA Requirements

Every build must satisfy strict response time, processing speed, and accuracy thresholds before deployment:

| Metric / Scenario | Target SLA | Hard Regression Gate |
| :--- | :--- | :--- |
| **Direct Mode Latency** | $< 1200\text{ ms}$ | $> 1600\text{ ms}$ (Fail) |
| **Smart Contextual Latency** | $< 2500\text{ ms}$ | $> 3500\text{ ms}$ (Fail) |
| **Structured Prompt Latency** | $< 3000\text{ ms}$ | $> 4500\text{ ms}$ (Fail) |
| **Empty Speech Handling** | $< 400\text{ ms}$ | Any raw JSON leakage `{"original_transcript": ""}` (Fail) |
| **Pill Animation Render Time** | $60\text{ fps}$ ($\sim 16.6\text{ ms}$) | UI thread stall or focus stealing (Fail) |
| **Competitor Scrubbing** | $0$ references | Any occurrence in strings or binaries (Fail) |
| **Test Suite Coverage** | $100\%$ green | Any single assertion failure (Fail) |

---

## 2. Standard 4-Tier Test Execution Protocol

Before building and deploying any release, run the following automated test suites in order:

### Tier 1: Native macOS Core Unit & Stress Tests (52 Suites)
Validates model invariants, hotkey separation, currency conversion, dictionary sanitization, JSON/RIFF recovery guards, AX context redaction & UTF-16 balanced windowing, XML prompt-injection defense, state machines, `MockGeminiURLProtocol` service integration, and 1,500-record storage stress checks (`SvaramCore` + `SvaramUnitTests`).
```bash
swift run SvaramUnitTests
```
*Expected Result:* All `52` suites pass with zero failures.

### Tier 2: Real-Time Latency & Sequence Benchmarks (17 E2E Specs)
Validates cross-app & browser sub-surface context detection (Antigravity, Cursor, Slack, Mail, Chrome Gmail/GitHub PRs), intent diversity (`Agent Directive`, `Debug Brief`, `Code Review`, `Agent Spec`), dynamic personas (`Work as...`), live speech dynamics, and token accumulation against Gemini 3.5 Flash-Lite rates.
```bash
node tests/e2e-sequence-tests.spec.js && node tests/e2e-smart-polishing.spec.js
```
*Expected Result:* `17 passed, 0 failed` (`5` sequence + `12` smart polishing)

### Tier 3: Android Release Unit Tests
Validates Android AIDL IPC bridge, audio recording buffers, and preference encryption.
```bash
cd Android && ./gradlew testReleaseUnitTest --quiet && cd ..
```
*Expected Result:* Gradle build successful with 0 failures.

### Tier 4: Sanitization & Cleanliness Gate
Ensures no competitor names, test scraps, or orphaned binaries exist in production sources, scripts, or JS test specs.
```bash
git grep -iE "wispr|whisper flow" -- macos/Sources tests scripts
```
*Expected Result:* Exit code 1 (0 matches found).

> [!NOTE]
> `macos/Tests/SvaramTests/main.swift` contains intentional negative test vectors asserting competitor names are stripped from default dictionaries; keep Tier 4 scoped to `-- macos/Sources tests scripts`.

---

## 3. Build & Deployment Procedure

Once all 4 test tiers are green, verify the 13 UI reference screens, compile the hardened Release binary, and deploy:

```bash
# 1. Verify UI rendering cleanly in ephemeral state (renders 13 PNGs in macos/ui/)
swift run Svaram --validate-ui

# 2. Restore snapshot PNGs if baselines are unchanged
git checkout -- macos/ui/*.png

# 3. Compile Release arm64, silently clear old running instances & stale .app/.dmg/.zip clutter, install/sign /Applications/Svaram.app, and launch it
./build_app.sh

# 4. Confirm only the canonical /Applications/Svaram.app process is running
pgrep -fl /Applications/Svaram.app/Contents/MacOS/Svaram
```

---

## 4. Manual Smoke Test Verification Matrix

Perform this 60-second smoke check on the deployed app:

1. **Floating Pill Test:** Press `Right Option` once to start hands-free dictation. Speak: *"Testing quick dictation in Antigravity"*. Press `Right Option` again to stop. Verify clean insertion at the cursor.
2. **Silence / Empty Audio Test:** Press `Right Option` to start recording, then stop immediately or stay silent for `4.0s`. Verify pill shows *"No speech detected"* and pastes nothing (no JSON blobs).
3. **Dictionary Verification:** Open Svaram Hub -> Dictionaries. Verify default terms (`Svaram`, `Gemini 3.5 Flash-Lite`, `Smart Contextual`, `Quick Dictation`, `macOS`) and confirm competitor names are absent.
4. **Navigation Auto-Scroll:** Click the bottom-left sidebar usage card. Verify Hub opens and scrolls directly to the *Usage & Cost Estimator* card.
