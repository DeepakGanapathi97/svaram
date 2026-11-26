# Svaram Feature Ticket List & Implementation Backlog
**Granular Feature Breakdown, Engineering Tasks & Verification Status**  
*Document ID: DOC-TASK-09 • Version: 2.1.0 • Target: `main` Branch (macOS active; Web Edge Proxy active; Android paused)*

---

## 1. Feature Epics Overview

```
┌─────────────────────────────────────────────────────────────────────────────┐
│ Svaram Engineering Epics Matrix                                            │
├───────┬──────────────────────────────────────────┬──────────────┬───────────┤
│ Epic  │ Title                                    │ Platform     │ Status    │
├───────┼──────────────────────────────────────────┼──────────────┼───────────┤
│ EPC-1 │ Audio Capture & Signal Processing        │ macOS / Andr │ Complete  │
│ EPC-2 │ Single-Pass Multimodal Gemini Pipeline   │ macOS / Web  │ Complete  │
│ EPC-3 │ Hands-Free Modifier Hotkeys & Focus      │ macOS        │ Complete  │
│ EPC-4 │ Context Awareness & Secure Injection     │ macOS        │ Complete  │
│ EPC-5 │ Svaram Unified Design System (UDS)       │ macOS / Web  │ Complete  │
│ EPC-6 │ Local Data Persistence & Privacy         │ macOS        │ Complete  │
│ EPC-7 │ Continuous Verification & Latency Parity │ macOS        │ Complete  │
│ EPC-8 │ Cross-Platform Hardening & Telemetry     │ Android      │ Complete  │
│ EPC-9 │ macOS Pipeline Hardening & Architecture  │ macOS        │ Complete  │
└───────┴──────────────────────────────────────────┴──────────────┴───────────┘
```

---

## 2. Granular Task & Ticket Breakdown

### Epic 1: Audio Capture & Signal Processing
- [x] **TCK-101 (macOS):** Implement `AVAudioRecorder` 16 kHz mono linear PCM capture.
- [x] **TCK-102 (macOS):** Implement RIFF chunk walking (`findDataChunk(in:)`) and odd-chunk alignment handling.
- [x] **TCK-103 (macOS):** Implement PCM energy gating (`RMS > 350`, `peak > 1200`) and 4.0s silence auto-abort.
- [x] **TCK-104 (macOS):** Add 0.25s (4,000 frames) trailing silence pad to prevent syllable clipping.
- [x] **TCK-105 (macOS):** Add in-RAM ADTS AAC (24 kbps) audio converter via `AudioToolbox`.
- [x] **TCK-106 (Windows):** Implement event-driven WASAPI shared mode capture (`WasapiRecorder`).
- [x] **TCK-107 (Windows):** Implement real-time 14-bar audio visualizer metering in WPF.
- [x] **TCK-108 (Android):** Implement 16 kHz PCM `AudioRecord` with WAV encoder and silence timeout.

### Epic 2: Single-Pass Gemini Inference Pipeline
- [x] **TCK-201 (All):** Lock cloud inference to `gemini-3.5-flash-lite` with minimal thinking.
- [x] **TCK-202 (All):** Implement single-pass multimodal prompt combining audio PCM and app context.
- [x] **TCK-203 (All):** Build SSE streaming response parser (`:streamGenerateContent?alt=sse`).
- [x] **TCK-204 (All):** Implement truncated-JSON field recovery parser (`extractJSONStringField`).
- [x] **TCK-205 (All):** Add automatic HTTP 400 retry omitting `responseSchema` on regional endpoint failures.
- [x] **TCK-206 (All):** Implement zero-rewrite Direct Transcript mode with 0 rewrite tokens consumed.
- [x] **TCK-207 (macOS / Web):** Route macOS Gemini inference through Vercel serverless environment variables (`GEMINI_API_KEY`), removing local key storage requirement while retaining BYOK override in Keychain. (Size Tier: Standard; Platforms: macOS, Web; Status: Complete)


### Epic 3: Hands-Free Modifier Hotkeys & Focus Preservation
- [x] **TCK-301 (macOS):** Implement `NSEvent` global monitor for `Right Option` (61), `Left Option` (58), and `Fn/Globe` (63).
- [x] **TCK-302 (macOS):** Add 0.25s flutter guard and 0.8s chord abortion for system shortcuts.
- [x] **TCK-303 (macOS):** Build non-activating status panel (`NSPanel` with `_setPreventsActivation:YES`).
- [x] **TCK-304 (Windows):** Implement CsWin32 `WH_KEYBOARD_LL` hook thread with AltGr `VK_LCONTROL` pair filter.
- [x] **TCK-305 (Windows):** Add `0xFF` Alt-masking to suppress Windows menu-bar activation flicker.
- [x] **TCK-306 (Windows):** Build `NoActivateWindow` (`WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST`).

### Epic 4: Context Awareness & Secure Injection
- [x] **TCK-401 (macOS):** Implement `AXUIElement` active app title and document name reader.
- [x] **TCK-402 (macOS):** Implement UTF-16 cursor-balanced surrounding text extractor.
- [x] **TCK-403 (All):** Strict exclusion of password fields (`AXSecureTextField`, `IsPassword`, `ES_PASSWORD`).
- [x] **TCK-404 (All):** URL query parameter and token stripper (`sanitizeDocumentName`).
- [x] **TCK-405 (All):** XML prompt injection defense wrapping context in `<target_context trust="untrusted_reference_data">`.
- [x] **TCK-406 (Windows):** Private clipboard transaction (`ExcludeClipboardContentFromMonitorProcessing = 1`).
- [x] **TCK-407 (Windows):** UIPI elevation guard preventing `SendInput` into Administrator windows.

### Epic 5: Svaram Unified Design System (UDS) & Cross-Platform UI
- [x] **TCK-501 (Architecture):** Create canonical Design System specification ([docs/svaram-unified-design-system.md](svaram-unified-design-system.md)).
- [x] **TCK-502 (Architecture):** Deprecate legacy prototype UI elements and non-standard sparkle logos (`DES-01`).
- [x] **TCK-503 (Tokens):** Create W3C DTCG-compliant token hierarchy (`design/tokens.json`) with WCAG 2.2 AA dual-mode matrix.
- [ ] **TCK-504 (Windows):** Add `WPF UI` (`lepoco/wpfui`) NuGet dependency to `Svaram.App.csproj`.
- [x] **TCK-505 (Windows):** Replace legacy theme dictionary with `Theme/SvaramTheme.xaml` utilizing Svaram UDS and Lucide vector paths.
- [x] **TCK-506 (Windows):** Refactor `DictationCardControl.xaml`, `RecordTabView.xaml`, and `SettingsTabView.xaml` to Svaram UDS tokens and `SvaramToggleSwitchStyle`.
- [x] **TCK-507 (macOS):** Standardize `SvaramTheme`, remove legacy sparkle logo canvas, and rename history cards to `SvaramHistoryCard` in `HubWindowView.swift`.
- [x] **TCK-508 (Validation):** Verify offscreen UI snapshot renders matching baselines across all 12 reference screens (`--validate-ui`).

### Epic 6: Local Persistence, Retention & Security
- [x] **TCK-601 (macOS):** BYOK API key storage in macOS Keychain (`com.deepakganapathi.svaram`).
- [x] **TCK-602 (Windows):** BYOK API key encryption via Windows DPAPI (`DataProtectionScope.CurrentUser`).
- [x] **TCK-603 (Android):** BYOK API key encryption in `EncryptedSharedPreferences` backed by Keystore.
- [x] **TCK-604 (macOS/Win):** Atomic file persistence for `history.json` and `usage.json` via `.tmp` swap on `storageQueue`.
- [x] **TCK-605 (All):** History auto-purge retention logic (1h, 24h, 7d, 30d).

### Epic 7: Continuous Verification & Latency Parity
- [x] **TCK-701 (Testing):** Build 58 unit and real-module stress test suites (`swift run SvaramUnitTests`).
- [x] **TCK-702 (Testing):** Maintain Playwright E2E sequence and smart contextual polishing test specs.
- [x] **TCK-703 (Testing):** Build pre-push verification script (`scripts/verify_pre_push.sh`) gating on latency parity and clean snapshots.
- [x] **TCK-704 (Build):** Enforce clean latest-build-only rule in `build_app.sh` (terminates old process, cleans dist clutter, signs canonical `/Applications/Svaram.app`).

### Epic 8: Cross-Platform Hardening & Telemetry Parity
- [x] **TCK-801 (Android):** Implement in-RAM MediaCodec ADTS AAC-LC encoder at 24 kbps (`AacEncoder.kt`), reducing audio payload by >90%.
- [x] **TCK-802 (Android):** Upgrade audio capture thread priority to `THREAD_PRIORITY_URGENT_AUDIO` in `AudioCaptureService.kt`.
- [x] **TCK-803 (Android):** Add `PARTIAL_WAKE_LOCK` (capped at 60s timeout) and `WAKE_LOCK` permission in `AndroidManifest.xml` and `SvaramOverlayService.kt`.
- [x] **TCK-804 (Android):** Fix silent clipboard data loss: fallback to `ClipboardManager.setPrimaryClip` when accessibility text replacement fails, with Toast notification.
- [x] **TCK-805 (Windows):** Implement latency telemetry breakdown contract in `DictationRecord` (`AudioRecordMs`, `ApiTotalMs`, `TextInsertionMs`, `TotalTurnaroundMs`, `InsertionMethod`).
- [x] **TCK-806 (Windows, Archived):** Implement target injection fallback toast (`Copied to clipboard (paste blocked)`) when `SendInput` is blocked by elevated UIPI windows.
- [x] **TCK-807 (Windows, Archived):** WASAPI device invalidation recovery (`AUDCLNT_E_DEVICE_INVALIDATED` COM exception handling).

### Epic 9: macOS Pipeline Hardening, Zero-Key Proxy Completion, UDS & Modularization
- [x] **TCK-901 (macOS):** Fix Gemini inference temperature control (`0.0` Direct, `0.2` Smart/Transform, preserved on HTTP 400 retry) and redact `AIza...` / `?key=` API secrets in `extractErrorMessage`. (Size Tier: Small)
- [x] **TCK-902 (macOS):** Fix `ActiveAppContext.isBrowserApp` (`Obsidian` substring false positive), `effectiveCategory` (`.go` false positive on `docs.google.com` / `*.google.com`), `OutputMode.smartContextual` JSON key ordering, and `DictationRecord` context metadata + `originalTranscript`-based WPM calculation. (Size Tier: Standard)
- [x] **TCK-903 (macOS):** Bypass Branch 2 stripping in `SmartPromptBuilder.parseResponse` when `fallbackMode == .direct` and narrow `isTemplatePlaceholder`/`sanitizeArtifactRegexes` to stop deleting genuine `"Line N: ..."` user prose. (Size Tier: Small)
- [x] **TCK-904 (macOS):** Fix `AudioCaptureService` `"Tink"` start-chime recording bleed, add `AVCaptureDevice.wasDisconnectedNotification` / route-change interruption hook, calibrate VAD thresholds (`-42 dB` / `-28 dB`), and surface `"Didn't catch that"` feedback. (Size Tier: Standard)
- [x] **TCK-905 (macOS):** Offload `AccessibilityBridge` AX context reads from `@MainActor` with bounded timeout, upgrade clipboard save/restore to full multi-type `NSPasteboardItem` snapshots, and fix Svaram self-paste routing. (Size Tier: Standard)
- [x] **TCK-906 (macOS / Web):** Complete `TCK-207` `AppState` & `SettingsTab` zero-key Vercel Edge Proxy UX (remove empty-key hard blocks, wire connectivity check, remove dead legacy toggles, add Indian English/Hinglish dictionary anchors). (Size Tier: Standard)
- [x] **TCK-907 (macOS / Tokens):** Migrate to `design/tokens.json`, generate `SvaramTokens.swift`, and render History via Markdown views. (Size Tier: Large)
- [x] **TCK-908 (macOS):** Modularize `AppState.swift` into focused `Stores/` (`DictionaryStore`, `HistoryStore`, `SettingsStore`, `UsageStore`) and `AppState+*.swift` extensions while preserving `SvaramCore` parity benchmark symbols. (Size Tier: Large)
- [x] **TCK-909 (Repo Cleanup):** Remove Windows codebase (`Windows/`, `windows/`, `.github/workflows/windows.yml`, Windows `.ico` generation) from `main` while keeping `Android/` paused and untouched. (Size Tier: Small)
- [x] **TCK-910 (macOS / Design Pipeline):** Integrate `149831c` Warm Stone Light V4 UI (`TopCommandBarView`, `StudioTabView`, `TranscriptsTabView`, `VocabularyTabView`, `PreferencesTabView`, `HowItWorksTabView`), `scripts/design/build.mjs` (`31` SVG icons, `7` `Plus Jakarta Sans` + `JetBrains Mono` `.ttf` fonts), move `@State` properties off CommandLineTools macro path onto `AppState`, wire `TCK-207` Edge Proxy UI in `PreferencesTabView`/`TopCommandBarView`, and harden dark-appearance `StatusPillWindow`. (Size Tier: Large)
- [x] **TCK-911 (macOS / UI):** Make `Customize Prompt Instructions` collapsible in `PreferencesTabView.swift` (`appState.isPromptEditorExpanded` defaults `false` behind a compact `mode.shortLabel · preset` summary pill + chevron toggle) and shrink `StatusPillWindow.swift` to a compact `360x58` panel (`+34pt`) / `112+ x 34` capsule. (Size Tier: Small)
- [x] **TCK-912 (macOS / UI):** Reposition `StatusPillView` listening controls (`StatusPillView.listeningSlotOrder`) so `Cancel` (`×`) sits on the left, the audio detection indicator (`6pt` status dot + `6` live bars) centers in the middle, and `Done` (`✓`) sits on the right inside symmetric `7pt` concentric caps. (Size Tier: Small)
- [x] **TCK-913 (macOS / UI):** Deduplicate mode + preset header labels (`ModeStylePreset.combinedDisplayTitle`) so `"Smart Contextual"` never renders twice in `TranscriptsTabView`/`PreferencesTabView`, and boost `StatusPillView` `closeButton` contrast (`textOnObsidian`, `#363A4A` fill + subtle border, `9.5pt` stroke). (Size Tier: Small)
- [x] **TCK-914 (macOS / UI & AI Pipeline):** Move the `Customize Prompt Instructions` collapsible section below the 8-mode & inline style preset switcher in `PreferencesTabView.swift` so users can switch modes/presets without opening a dropdown while keeping prompt customization + `Reset to Default` collapsible; honor `customInstruction` on `.smartContextual` and streamline prompt prefill token overhead across all modes (`SmartPromptBuilder.swift`, `AppModels.swift`, `GeminiService.swift`). (Size Tier: Standard)
- [x] **TCK-915 (macOS / UI):** Remove BYOK API key fields, `Get Optional Key` link, `Gemini 3.5 Flash-Lite` model labels, and developer `Edge Proxy` / `50 models available` copy from user-facing Hub/Pill views (`PreferencesTabView`, `StudioTabView`, `TranscriptsTabView`, `VocabularyTabView`, `HowItWorksTabView`, `StatusPillWindow`, `GeminiServiceError`), replacing them with `Svaram Cloud Service`, `Check Connection`, and `"All good. Connected and ready to dictate."`. (Size Tier: Small)
