# Svaram macOS Native Architecture & System Specification

## 1. System Vision & Overview

Svaram is a native macOS voice dictation, prompt structuring, and contextual text formatting application built with Swift 6, SwiftUI, and AppKit (`SvaramCore`, `SvaramLauncher`, and `SvaramUnitTests` targets in [`Package.swift`](../../Package.swift)).

Rather than wrapping Electron or loading multi-gigabyte local models into unified memory, Svaram runs directly against native macOS APIs:
- **Zero-Hold Global Hotkey Monitoring (`NSEvent`):** Listens for bare modifier transitions on `Right Option` (`keyCode 61`), `Left Option` (`keyCode 58`), or `Fn / Globe` (`keyCode 63`) in hands-free toggle mode with `Escape` cancellation and Option-chord protection.
- **Non-Activating Floating Pill (`NSPanel`):** A native AppKit panel with `.nonactivatingPanel` and `_setPreventsActivation:YES` displays live waveform bars, processing status, and completion cues without stealing focus from the user's cursor.
- **Accessibility Context & Direct Insertion (`AXUIElement` + `CGEvent`):** Offloads `AXManualAccessibility` activation, `0.25s` messaging timeout, and focus queries off `@MainActor` via `captureContextAsync(budgetMs: 180)`. Excludes `AXSecureTextField` password inputs, strips URL query parameters, uses boundary-safe browser/extension classification (`Obsidian` != browser, `docs.google.com` != `.go`), and inserts text via multi-type `PasteboardItemSnapshot` backup/restore + synthesized `Cmd+V` (`CGEventPost`), `AXSelectedText`, or `.cghidEventTap` fallback.
- **Single-Pass Multimodal AI Pipeline (`gemini-3.5-flash-lite`):** Compresses 16 kHz mono PCM WAV into 24 kbps ADTS AAC in RAM (`compressPCMToAACADTS`), streams via `:streamGenerateContent?alt=sse` (`temperature: 0.0` Direct / `0.2` Smart & Styled), and routes zero-key traffic through `https://svaram-admin-console.vercel.app/api/v1/gemini` with optional Keychain BYOK override.

---

## 2. Native System Architecture

```mermaid
flowchart TB
    subgraph macOS["macOS Application (SvaramCore + SvaramLauncher)"]
        direction TB
        subgraph InputPipeline["1. Event & Audio Capture"]
            HOTKEY["GlobalHotkeyService<br/>NSEvent .flagsChanged + .keyDown<br/>(Right Option / Left Option / Fn)"]
            AUDIO["AudioCaptureService<br/>AVAudioRecorder 16 kHz Mono WAV<br/>RIFF Chunk Walk + PCM VAD"]
        end

        subgraph CoreEngine["2. AppState & macOS Integration"]
            APPSTATE["AppState (@MainActor Observable)<br/>Session ID Guard + Cancelable Tasks"]
            PILL["NonActivatingStatusPanel<br/>Obsidian Floating Pill<br/>(_setPreventsActivation:YES)"]
            AX["AccessibilityBridge<br/>AXUIElement Context + Cmd+V Paste<br/>+ TCC Designated Requirement Reset"]
            CACHE[("Local Persistence<br/>Application Support JSON + Keychain")]
        end

        subgraph CloudEngine["3. Single-Pass Gemini Pipeline"]
            GEMINI["GeminiService (Actor)<br/>URLSession HTTP/2 + Prewarm<br/>gemini-3.5-flash-lite (8192 max tokens)"]
        end
    end

    HOTKEY -- "Tap Toggle / Esc Cancel" --> APPSTATE
    APPSTATE --> PILL
    APPSTATE --> AUDIO
    APPSTATE -- "Query Foreground Context" --> AX
    AX -- "AppName, Category, Neighborhood" --> APPSTATE
    AUDIO -- "16 kHz WAV (Trailing 0.25s Pad)" --> GEMINI
    APPSTATE -- "Audio + SmartPromptBuilder JSON Prompt" --> GEMINI
    GEMINI -- "Original Transcript + Formatted Output" --> APPSTATE
    APPSTATE -- "Auto-Paste & Clipboard Restore" --> AX
    APPSTATE --> CACHE
```

---

## 3. Subsystem Breakdown

### 3.1 Hands-Free Modifier Hotkeys (`GlobalHotkeyService`)
- Uses `NSEvent.addGlobalMonitorForEvents` and `NSEvent.addLocalMonitorForEvents` matching `.flagsChanged`, `.keyDown`, and `.keyUp` (no `CGEventTap` input hook).
- Isolates bare modifier keys strictly by hardware keycode:
  - `Right Option`: `keyCode == 61` (leaves `Left Option` free for symbols and navigation)
  - `Left Option`: `keyCode == 58`
  - `Fn / Globe`: `keyCode == 63` (plus `.function` flag transition check)
- **Hands-Free Toggle & Safety Guards:**
  1. Press once to start recording and promote immediately to hands-free listening (`onStartPushToTalk` + `onPromoteToLockedMode`). Releasing the key does not stop recording.
  2. Press again (after a `0.25s` switch-flutter guard) to stop recording, run Gemini inference, and paste.
  3. Pressing `Escape` (`keyCode 53`) cancels only when an active recording or non-resting floating pill session exists (`isSessionActive`).
  4. Pressing another key within `0.8s` while physically holding Option—or combining with `Cmd` / `Ctrl`—aborts recording so OS shortcuts (`Option+Backspace`, `Option+Arrow`, etc.) continue working normally.

### 3.2 Audio Capture, RIFF Parsing & VAD (`AudioCaptureService`)
- Records `16 kHz`, 16-bit mono Linear PCM `.wav` files via `AVAudioRecorder`, prepares the recorder and plays the subtle `"Tink"` chime (`volume = 0.45`) before `recorder.record()`, and applies a `0.22s` VAD chime-transient blanking gate so speaker bleed neither leaks ahead of speech nor falsifies speech detection.
- **VAD & Hardware Interruption Guard:** Calibrated to `-42 dB` avg / `-28 dB` peak (plus raw PCM `RMS > 350`, `peak > 1200`), observes `AVCaptureDevice.wasDisconnectedNotification` to abort cleanly if the active mic disconnects, and displays `"Didn't catch that"` on empty >0.8s sessions or 4.0s timeouts.
- **Safe RIFF Chunk Walking & Padding (`findDataChunk`, `appendTrailingSilence`, `compressPCMToAACADTS`):** Walks RIFF/WAVE subchunks sequentially, appends `0.25s` (`4,000` frames) trailing silence, and compresses to `24 kbps` ADTS AAC in RAM (~9-10x smaller payload).

### 3.3 Non-Activating Status Pill (`StatusPillWindow`)
- Uses `NSPanel` with `[.borderless, .nonactivatingPanel]` at `.statusBar` level (`collectionBehavior: [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]`) and invokes `_setPreventsActivation:YES` so overlay updates never defocus active cursors in IDE, chat, or browser windows.
- Displays symmetric controls in hands-free mode on the `#12141A` layered obsidian capsule (`360x58` panel at `+34pt`, `112+ x 34` compact `.fixedSize()` capsule with `Cancel` `20x20` cross button on the left, centered `6pt` recording dot + `6` live RMS bars with index-4 Amber highlight in the middle, `Done` `20x20` amber checkmark button on the right, amber `"Didn't catch that"` cue, and fixed-size `11.5pt` status labels).

### 3.4 Context Capture & Cascading Paste (`AccessibilityBridge`)
- Inspects `NSWorkspace.shared.frontmostApplication` and captures `AXUIElement` focus attributes off `@MainActor` inside a `180ms` task-group budget (`AXManualAccessibility` enabled with a `15ms` Chromium settle window and `0.25s` AX messaging timeout) while classifying browsers and file extensions accurately.
- On paste (`pasteText(_:restoreClipboard:preserveTargetApp:)`):
  1. Snapshots every `NSPasteboardItem` and data type via `PasteboardItemSnapshot` (non-string data preserved).
  2. Writes output string, supports focused Svaram editors on Record/Settings while protecting History search, and reactivates external target PIDs.
  3. Translates virtual `'v'` key via `UCKeyTranslate` and posts `Cmd+V` through `CGEventPost` (`cgSessionEventTap`).
  4. Verifies focus/AX state with fallbacks to direct `AXSelectedText` assignment and `.cghidEventTap`.
  5. Restores the multi-type pasteboard snapshot asynchronously after 500ms only if `changeCount` matches.

### 3.5 Single-Pass Gemini Client & Prompt Contract (`GeminiService` + `SmartPromptBuilder`)
- Pre-warms TLS/HTTP/2 socket with `HEAD` while the user speaks (`prewarmConnection(apiKey:)`).
- Locks macOS inference to `gemini-3.5-flash-lite` (`defaultMaxOutputTokens = 8192`, `thinkingLevel: "minimal"`, `temperature: 0.0` Direct / `0.2` Smart & Styled, with selective HTTP `400` retry preserving `temperature` and redacting `AIza...` / `?key=` secrets in error output).
- Bypasses Branch 2 tag/line stripping for `.direct` mode and preserves user `"Line N: ..."` prose while still stripping bracketed scaffolding artifacts.

### 3.6 Persistence, Modular Stores & Test Isolation (`AppState` + `Stores/` + `KeychainHelper`)
- **API Credentials:** Zero-key Vercel Edge Proxy (`svaram-admin-console.vercel.app/api/v1/gemini`) by default; optional BYOK keys reside exclusively in macOS Keychain under service `com.deepakganapathi.svaram`.
- **Modular Stores:** Extracted `DictionaryStore`, `HistoryStore`, `SettingsStore`, `UsageStore`, plus `AppState+VoiceSession`, `AppState+Transforms`, and `AppState+UsageAndSettings`. `DictationRecord` persists `actionTag`, `targetBundleId`, `targetAppCategory`, `windowTitle`, and `documentName` with backward-compatible `Codable` decoding and computes `wordsPerMinute` from `originalTranscript`.
- **Dependency Injection for Testing:** `SvaramMain.runUIValidation()` and `SvaramUnitTests` (`59` suites) inject isolated `UserDefaults`, temporary storage directories, `useKeychain: false`, `enableSystemMonitors: false`, and `MockGeminiURLProtocol` `URLSession` instances.

### 3.7 Warm Stone Light V4 & Cross-Platform Asset Pipeline (`design/` + SwiftUI)
- **Single-Source Asset Pipeline (`design/`):** `design/tokens.json` (v3.0.0), `31` stroke SVG icons under `design/icons/`, and `7` bundled static `.ttf` fonts (`Plus Jakarta Sans` + `JetBrains Mono`) compile via `scripts/design/build.mjs` into `Views/Theme/SvaramTokens.swift` and `SvaramIcons.swift`, packaged into `Contents/Resources/Fonts/` via `Package.swift` + `build_app.sh`.
- **Modular V4 Hub & Obsidian Capture (`Views/Hub/` & `Views/Components/`):** `HubWindowView` hosts `TopCommandBarView` (`54pt` command header), `StudioTabView`, `TranscriptsTabView`, `VocabularyTabView`, `PreferencesTabView` (with collapsible `Customize Prompt Instructions`), and `HowItWorksTabView` paired with `MarkdownTextView`, `SvaramBrandMark`, `SvaramModeControls` (`OutputModeMatrixTile` + `ModePresetPopoverView`), and the compact `360x58` (`112+ x 34` capsule) obsidian `StatusPillWindow`.
- **Automated Visual Validation:** Thirteen reference PNG snapshots (`macos/ui/01` through `12`, including `04b`) run through `SvaramMain.runUIValidation()` to gate UI regressions offscreen in isolated ephemeral storage without modifying user defaults.
