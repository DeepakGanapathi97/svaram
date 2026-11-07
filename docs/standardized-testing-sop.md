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

### Tier 1: Native macOS Core Unit Tests (33 Suites)
Validates model invariants, hotkey separation, currency conversion, dictionary sanitization, JSON guards, and state machines.
```bash
swift run SvaramUnitTests
```
*Expected Result:* `🎉 All 33 Svaram Unit Test Suites Passed Successfully!`

### Tier 2: Real-Time Latency & Sequence Benchmarks (14 E2E Suites)
Validates cross-app context detection (Antigravity, Cursor, Slack, Mail), live speech dynamics, and token accumulation against Gemini 3.5 Flash-Lite rates.
```bash
node tests/e2e-sequence-tests.spec.js && node tests/e2e-smart-polishing.spec.js
```
*Expected Result:* `14 passed, 0 failed`

### Tier 3: Android Release Unit Tests
Validates Android AIDL IPC bridge, audio recording buffers, and preference encryption.
```bash
cd Android && ./gradlew testReleaseUnitTest --quiet && cd ..
```
*Expected Result:* Gradle build successful with 0 failures.

### Tier 4: Sanitization & Cleanliness Gate
Ensures no competitor names, test scraps, or orphaned binaries exist in the codebase.
```bash
git grep -i "wispr"
git grep -i "whisper flow"
```
*Expected Result:* Exit code 1 (0 matches found).

---

## 3. Build & Deployment Procedure

Once all 4 test tiers are green, compile the hardened Release binary and deploy:

```bash
# 1. Compile Release arm64, assemble .app bundle, codesign with entitlements
./build_app.sh

# 2. Terminate existing running instance cleanly
pkill -x Svaram || true

# 3. Launch newly deployed /Applications/Svaram.app
open /Applications/Svaram.app

# 4. Verify process is running
pgrep -l Svaram
```

---

## 4. Manual Smoke Test Verification Matrix

Perform this 60-second smoke check on the deployed app:

1. **Floating Pill Test:** Press and hold `Right Option`. Speak: *"Testing quick dictation in Antigravity"*. Release. Verify clean insertion at the cursor.
2. **Silence / Empty Audio Test:** Press and immediately release `Right Option` without speaking. Verify pill shows *"No speech detected"* and pastes nothing (no JSON blobs).
3. **Dictionary Verification:** Open Svaram Hub -> Dictionaries. Verify default terms (`Svaram`, `Gemini 3.5 Flash-Lite`, `Smart Contextual`, `Quick Dictation`, `macOS`) and confirm competitor names are absent.
4. **Navigation Auto-Scroll:** Click the bottom-left sidebar usage card. Verify Hub opens and scrolls directly to the *Usage & Cost Estimator* card.
