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

## 2. Standard 5-Tier Test & Pre-Push Parity Protocol

Before committing, building, or pushing any change to remote, run the complete pre-push verification script (`./scripts/verify_pre_push.sh`, also enforced automatically by `.git/hooks/pre-push`), or execute the 5 tiers individually:

### Tier 1: Native macOS Core Unit & Stress Tests (54 Suites)
Validates model invariants, hotkey separation, currency conversion, dictionary sanitization, JSON/RIFF recovery guards, AX context redaction & UTF-16 balanced windowing, XML prompt-injection defense, zero unauthorized markdown star enforcement, selective context/role routing, state machines, `MockGeminiURLProtocol` service integration, and 1,500-record storage stress checks (`SvaramCore` + `SvaramUnitTests`).
```bash
swift run SvaramUnitTests
```
*Expected Result:* All `54` suites pass with zero failures.

### Tier 2: Real-Time Latency & Sequence Benchmarks (18 E2E Specs)
Validates cross-app & browser sub-surface context detection (Antigravity, Cursor, Slack, Mail, Chrome Gmail/GitHub PRs), intent diversity (`Agent Directive`, `Debug Brief`, `Code Review`, `Agent Spec`), selective dynamic role framing (`Work as...` only when explicitly requested or deep specialist engineering warrants it), live speech dynamics, and token accumulation against Gemini 3.5 Flash-Lite rates.
```bash
node tests/e2e-sequence-tests.spec.js && node tests/e2e-smart-polishing.spec.js
```
*Expected Result:* `18 passed, 0 failed` (`5` sequence + `13` smart polishing)

### Tier 3: Baseline Latency & Prompt-Size Parity Gate (Every Push)
Compiles both the previous pushed/committed baseline (`origin/main` or `HEAD~1`) in a clean temporary worktree and the current tree in `-c release`, running `scripts/parity_benchmark.swift` side-by-side across all modes and surfaces:
```bash
./scripts/verify_pre_push.sh
```
- **Prompt Prefill Size:** Verifies Direct mode stays compact (`<= prev * 1.15 + 120` chars) and Smart Contextual / Named modes stay free of accidental prompt bloat.
- **Per-Feature Pipeline Latency:** Fails automatically if any local parsing/sanitization, VAD/audio, prompt-building, mocked Gemini pipeline, or isolated 200-record `AppState` search path regresses beyond tolerance compared to the previous version.
- **Optional Live Gemini API SLAs:** When `GEMINI_API_KEY` (or `LIVE_BENCH=1`) is set, executes `scripts/run_latency_benchmark.swift` and enforces the Tier 1 live SLA targets (`Direct <= 1600ms`, `Smart Contextual <= 3500ms`, `Structured Prompt <= 4500ms`).

### Tier 4: Android Release Unit Tests (When Android Changes)
Validates Android AIDL IPC bridge, audio recording buffers, and preference encryption (`AGENTS.md` scopes routine validation to macOS unless Android/Windows is explicitly requested).
```bash
cd Android && ./gradlew testReleaseUnitTest --quiet && cd ..
```
*Expected Result:* Gradle build successful with 0 failures.

### Tier 5: Sanitization & Cleanliness Gate
Ensures no competitor names, test scraps, or orphaned binaries exist in production sources, scripts, or JS test specs.
```bash
git grep -iE "wispr|whisper flow" -- macos/Sources tests scripts
```
*Expected Result:* Exit code 1 (0 matches found).

> [!NOTE]
> `macos/Tests/SvaramTests/main.swift` contains intentional negative test vectors asserting competitor names are stripped from default dictionaries; keep Tier 5 scoped to `-- macos/Sources tests scripts`.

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
