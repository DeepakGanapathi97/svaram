# Svaram macOS Native Architecture & System Specification

## 1. System Vision & Overview

Svaram is a native macOS voice dictation, prompt structuring, and contextual text formatting application built with Swift 6, SwiftUI, and AppKit (`SvaramCore`, `SvaramLauncher`, and `SvaramUnitTests` targets in [`Package.swift`](../../Package.swift)).

Rather than wrapping Electron or loading multi-gigabyte local models into unified memory, Svaram runs directly against native macOS APIs:
- **Zero-Hold Global Hotkey Monitoring (`NSEvent`):** Listens for bare modifier transitions on `Right Option` (`keyCode 61`), `Left Option` (`keyCode 58`), or `Fn / Globe` (`keyCode 63`) in hands-free toggle mode with `Escape` cancellation and Option-chord protection.
- **Non-Activating Floating Pill (`NSPanel`):** A native AppKit panel with `.nonactivatingPanel` and `_setPreventsActivation:YES` displays live waveform bars, processing status, and completion cues without stealing focus from the user's cursor.
- **Accessibility Context & Direct Insertion (`AXUIElement` + `CGEvent`):** Reads active application identity, window title, sanitized document path, selected text, and UTF-16 cursor-balanced surrounding characters (`<= 1200` UTF-16 code units, excluding `AXSecureTextField` password inputs), infers browser tab sub-surfaces (`Gmail`, `GitHub PR`, `AI Web Chats`, `Slack`, `Notion`), and inserts text via pasteboard snapshot + synthesized `Cmd+V` (`CGEventPost`), `AXSelectedText`, or `.cghidEventTap` fallback.
- **Single-Pass Multimodal AI Pipeline (`gemini-3.5-flash-lite`):** Sends 16 kHz mono PCM WAV audio and active app metadata directly to Google Gemini `gemini-3.5-flash-lite` (`thinkingLevel: "minimal"`, HTTP/2 pre-warmed socket) in one round-trip.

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
- Records `16 kHz`, 16-bit mono Linear PCM `.wav` files via `AVAudioRecorder` with 30 Hz live waveform metering.
- **4-Second Silence Timeout:** Tracks consecutive/total metering frames above `-50 dB`; triggers `onSilenceTimeout` if `>= 4.0s` elapse with zero detected speech.
- **Safe RIFF Chunk Walking & Padding (`findDataChunk`, `appendTrailingSilence`):** Walks RIFF/WAVE subchunks sequentially (avoiding false byte matches inside metadata chunks like `LIST`, handling odd chunk padding, and using `loadUnaligned` loads) to trim/measure raw PCM samples and append `0.25s` (`4,000` frames) trailing silence so final syllables are never clipped.
- **PCM Energy Gate:** Verifies captured samples exceed `RMS > 350` and `peak > 1200` over at least three `50ms` windows before making a Gemini API request.

### 3.3 Non-Activating Status Pill (`StatusPillWindow`)
- Uses `NSPanel` with `[.borderless, .nonactivatingPanel]` at `.statusBar` level (`collectionBehavior: [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]`) and invokes `_setPreventsActivation:YES` so overlay updates never defocus active cursors in IDE, chat, or browser windows.
- Displays symmetric controls in hands-free mode (`Done Speaking` checkmark, live waveform bars, `Cancel` X button).

### 3.4 Context Capture & Cascading Paste (`AccessibilityBridge`)
- Inspects `NSWorkspace.shared.frontmostApplication` and `AXUIElement` focus attributes (`AXManualAccessibility` enabled for Electron/Chromium apps) to classify foreground apps (and browser tab window titles) into `AI Assistant`, `Code / IDE`, `Email`, `Messaging / Chat`, `Notes / Docs`, or `General`, read sanitized window/document metadata and UTF-16 cursor-balanced text (`extractBalancedSurroundingText`), and automatically exclude `AXSecureTextField` inputs.
- On paste (`pasteText(_:restoreClipboard:preserveTargetApp:)`):
  1. Snapshots general pasteboard items/changeCount.
  2. Writes output string and reactivates the target PID.
  3. Translates virtual `'v'` key via `UCKeyTranslate` and posts `Cmd+V` through `CGEventPost` (`cgSessionEventTap`).
  4. Verifies focus/AX state with fallbacks to direct `AXSelectedText` assignment and `.cghidEventTap`.
  5. Schedules optional clipboard restoration after paste settles.
- **TCC Stale Cache Recovery:** Includes `resetAndReauthorizeAccessibility()` (`tccutil reset Accessibility com.deepakganapathi.svaram`) so ad-hoc signed rebuilds bind cleanly to the designated requirement without requiring manual System Settings deletion.
- **Clean Latest-Build Deployment (`build_app.sh`):** Compiling a release build silently stops any running old `Svaram` / `Svara` instance, clears previous duplicate `.app` bundles and stale `dist/` archives (`*.dmg`, `*.zip`, `SHA256SUMS.txt` unless `KEEP_DIST=1`), installs one canonical `/Applications/Svaram.app`, signs it with `macos/Svaram.entitlements`, and launches the updated build.

### 3.5 Single-Pass Gemini Client & Prompt Contract (`GeminiService` + `SmartPromptBuilder`)
- Pre-warms TLS/HTTP/2 socket with `HEAD` while the user speaks (`prewarmConnection(apiKey:)`).
- Locks macOS inference to `gemini-3.5-flash-lite` (`defaultMaxOutputTokens = 8192`, `thinkingLevel: "minimal"`, with automatic retry omitting `thinkingConfig` if an API endpoint returns HTTP `400`).
- Supports all **8 `OutputMode` modes**: `Smart Contextual`, `Direct Transcript`, `Structured Prompt`, `Polish`, `Key points`, `Formal`, `Short`, and `Long`, with autonomous surface-scoped dynamic context routing (`PromptSurfaceRoute`, `RoleFramingPolicy`, `ConversionTechnique`), XML-escaped `<target_context trust="untrusted_reference_data">`, `<source_text>`, and `<input_text>` delimiters, and selective `"Work as..."` persona gating that omits role boilerplate on simple/conversational tasks.
- Expects strict JSON `{"original_transcript","decision","formatted_text"}` for non-direct modes, paired with multi-intent routing (`Clean Question`, `Agent Directive`, `Debug Brief`, `Code Review`, `Agent Spec`, `Architecture Plan`, `Structured Prompt`, `Chat Message`, `Executive Email`, `Structured Notes`, `Polished Speech`), truncated-JSON field extraction (`extractJSONStringField`), and `[SILENT]` normalization so raw JSON keys never leak to the cursor.

### 3.6 Persistence & Test Isolation (`AppState` + `KeychainHelper`)
- **API Key:** Stored exclusively in macOS Keychain under service `com.deepakganapathi.svaram` (`kSecClassGenericPassword`).
- **Local JSON & Preferences:** `history.json` (max 200 items, auto-purged by retention window `1h` / `24h` / `7d` / `30d`) and `usage.json` (max 1,000 events) written serially via `storageQueue` inside `~/Library/Application Support/Svaram/`, alongside `svara.*` keys in `UserDefaults`.
- **Dependency Injection for Testing:** `SvaramMain.runUIValidation()` and `SvaramUnitTests` inject isolated `UserDefaults`, temporary storage directories, `useKeychain: false`, `enableSystemMonitors: false`, and `MockGeminiURLProtocol` `URLSession` instances so automated runs never touch live user preferences or Keychain items.

### 3.7 Unified Design System & Hub Window Architecture (SwiftUI)
- **Svaram Unified Design System (UDS):** Establishes the canonical Svaram design system (`docs/svaram-unified-design-system.md`). The brand anchor is the obsidian squircle with a 5-bar audio waveform and central resonant warm amber bar (`#F2A649`).
- **Two-Column Hub Architecture (`HubWindowView`):** Implements a fixed `248pt` sidebar alongside a rounded content canvas (`radius 20pt`, inset `12pt`) spanning five primary workspaces: `Record Studio`, `History Vault`, `Vocabulary Dictionaries`, `System Settings`, and `How It Works Guide`.
- **History Card Component (`SvaramHistoryCard`):** Standardizes metadata display (timestamp, duration, word count, WPM badge, active app, dynamic token cost, and latency badge), animated copy feedback, inline "See original" comparison, and an 8-mode horizontal pill selector carousel.
- **Automated Visual Validation:** Thirteen reference PNG snapshots (`macos/ui/01` through `12b`) run through `SvaramMain.runUIValidation()` to gate UI regressions offscreen in isolated ephemeral storage without modifying user defaults.
