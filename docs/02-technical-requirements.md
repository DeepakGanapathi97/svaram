# Svaram Technical Requirements Document (TRD)
**Technical Stack & Cross-Platform System Specification**  
*Document ID: DOC-TRD-02 • Version: 2.0.0 • Target: `main` Branch (macOS Active, Web Edge Proxy Active, Android Paused; Windows Removed via TCK-909)*

---

## 1. Locked Technology Stack (Zero-Guessing Contract)

To prevent AI guessing and configuration drift, all implementations on the `main` branch must strictly comply with the following locked architecture:

```mermaid
flowchart TB
    subgraph macOS["macOS Client Target (Active)"]
        M_LANG["Swift 6 (Strict Concurrency)"]
        M_UI["SwiftUI 6 + AppKit (NSPanel) + SvaramTokens"]
        M_AUDIO["AVAudioRecorder 16 kHz Mono PCM WAV"]
        M_AX["AccessibilityBridge (Off-Main AX + CGEvent)"]
        M_KEY["macOS Keychain Services (Optional BYOK)"]
    end

    subgraph Android["Android Client Target (Paused at v1.1.0)"]
        A_LANG["Kotlin 1.9 / 2.0 (Coroutines)"]
        A_UI["Jetpack Compose + Material3"]
        A_AUDIO["AudioRecord 16 kHz PCM + AacEncoder (MediaCodec ADTS 24kbps)"]
        A_AX["SvaramAccessibilityService + InputConnection IME"]
        A_KEY["Android Keystore + EncryptedSharedPreferences"]
    end

    subgraph ServerlessProxy["Svaram Edge Cloud Tier (Vercel)"]
        VERCEL["Vercel Serverless Edge Proxy<br/>svaram-admin-console.vercel.app<br/>Next.js 14 App Router (Edge Runtime)<br/>Remote Secret: GEMINI_API_KEY"]
    end

    subgraph CloudInference["Upstream Google Gemini Boundary"]
        GEMINI["Google Gemini REST API<br/>Model: gemini-3.5-flash-lite (Locked)<br/>Protocol: HTTP/2 TLS 1.3 + SSE Streaming"]
    end

    macOS -->|"Zero-Key Default (HTTP/2 SSE)"| VERCEL
    VERCEL -->|"Server-Side Injected API Key"| GEMINI
    macOS -.->|"BYOK Override (Direct TLS 1.3)"| GEMINI
    Android --> GEMINI
```

---

## 2. Platform-Specific Framework Breakdown

### 2.1 macOS Native Implementation
- **Language & Runtime:** Swift 6 with strict concurrency checking (`-strict-concurrency=complete`). Target: Apple Silicon (`arm64`).
- **UI Framework:** SwiftUI 6 paired with AppKit (`NSPanel`, `NSWindow`), Warm Stone Light hub (`#F5F4F0`) + always-obsidian acoustic capture & compact `360x58` floating pill (`112+ x 34` capsule, `#12141A`), modular `Stores/` (`SettingsStore`, `DictionaryStore`, `HistoryStore`, `UsageStore`), split `Services/AppState+*.swift` extensions, `Views/Theme/` (`SvaramTokens.swift` and `SvaramIcons.swift` generated from `design/tokens.json` v3.0.0 + `31` `design/icons/*.svg` via `scripts/design/build.mjs`, bundling static `Plus Jakarta Sans` & `JetBrains Mono` `.ttf` fonts), `Views/Components/` (`MarkdownTextView`, `SvaramBrandMark`, `SvaramModeControls`), and `Views/Hub/` (`TopCommandBarView`, `StudioTabView`, `TranscriptsTabView`, `VocabularyTabView`, `PreferencesTabView`, `HowItWorksTabView`).
- **Build System:** Swift Package Manager (`Package.swift`) targeting `macOS .v14`.
  - Targets: `SvaramCore` (business logic, services, stores, views), `SvaramLauncher` (executable entrypoint), `SvaramUnitTests` (`59` unit/stress suites).
- **Audio Capture & DSP:** `AVAudioRecorder` capturing 16 kHz, 16-bit mono linear PCM WAV with `prepareToRecord()` prewarmed before cached `NSSound` start cue (`volume = 0.45`) and a `0.22s` VAD chime-transient blanking gate; safe RIFF chunk walking (`findDataChunk(in:)`), calibrated VAD (`avgPower > -42.0 || peakPower > -28.0`), trailing silence padding (`0.25s` / `4,000` frames), `AVCaptureDevice.wasDisconnectedNotification` recovery, and in-RAM ADTS AAC 24 kbps compression (`AudioToolbox`).
- **Input & Accessibility:**
  - Global Modifier Hotkey: `NSEvent.addGlobalMonitorForEvents` / `addLocalMonitorForEvents` (`.flagsChanged`, `.keyDown`, `.keyUp`) for `Right Option` (61), `Left Option` (58), `Fn/Globe` (63) with flutter guards and Option-chord abortion.
  - Non-Activating Status Panel: `360x58` `NSPanel` (`+34pt` bottom offset) with `[.borderless, .nonactivatingPanel]` and `_setPreventsActivation:YES`.
  - Accessibility Bridge: Off-main `captureContextAsync(budgetMs: 180)` inspection with `AXManualAccessibility` for Chromium/Electron. Exclusion of `AXSecureTextField`. Text paste via multi-type `PasteboardItemSnapshot` clipboard preservation + virtual `'v'` key synthesis via `UCKeyTranslate` and `CGEventPost` (`cgSessionEventTap`), with self-paste enabled inside non-History editors.
- **Persistence & Network Routing:** Out of the box, Gemini API calls route transparently via Svaram's centralized Vercel Serverless Edge Proxy (`svaram-admin-console.vercel.app/api/v1/gemini`) with remote `GEMINI_API_KEY` injected server-side. Users can optionally configure a personal BYOK key in Settings, persisted securely in macOS Keychain (`kSecClassGenericPassword`, service: `com.deepakganapathi.svaram`), which routes directly to Google Gemini over TLS 1.3. Local history (`history.json`, max 200) and usage (`usage.json`, max 1000) serialized via dedicated `storageQueue` in `~/Library/Application Support/Svaram/`.

### 2.2 Windows Native Implementation *(Removed from `main` via `TCK-909`)*
- The `.NET 10` / WPF Windows client (`Windows/` and `.github/workflows/windows.yml`) was removed from `main` under `TCK-909` to focus desktop engineering on macOS and the shared Vercel Edge Proxy. Earlier Windows source code remains accessible in Git history if restored in a future milestone.

### 2.3 Android Native Implementation
- **Language & Runtime:** Kotlin 1.9 / 2.0 with Kotlin Coroutines (`kotlinx-coroutines-android`). Min SDK: 33 (Android 13), Target SDK: 35 (Android 15).
- **UI Framework:** Jetpack Compose with Material3.
- **Audio Capture & Compression:** 16 kHz mono `AudioRecord` executing on high-priority audio thread (`THREAD_PRIORITY_URGENT_AUDIO`). Hardware/MediaCodec in-RAM ADTS AAC-LC encoding at 24 kbps (`AacEncoder`) reducing cellular upload size from ~1.2 MB to ~70 KB (>90% reduction), with transparent fallback to `WavEncoder`.
- **Lifecycle & Power Protection:** `SvaramOverlayService` acquires a `PARTIAL_WAKE_LOCK` (capped at 60s timeout) and runs as a `FOREGROUND_SERVICE_MICROPHONE` ensuring uninterrupted capture and streaming under aggressive OEM background task killing.
- **Architecture:** Two isolated processes defined in `AndroidManifest.xml`:
  - Process `:main`: Runs `MainActivity`, `SvaramOverlayService` (foreground `microphone|specialUse` floating pill), `AudioCaptureService`, `GeminiService`, Room SQLite DB (`AppDatabase`), and `SvaramTileService`.
  - Process `:accessibility`: Runs `SvaramAccessibilityService` and `AccessibilityBridgeService` communicating via AIDL (`ISvaramAccessibilityService.aidl`, `ISvaramCallback.aidl`).
- **Text Insertion & Fallback:** Cascading tier: Android 14+ `SvaramInputMethod` `InputConnection.commitText`, fallback to `AccessibilityNodeInfo.ACTION_SET_TEXT`. If accessibility text replacement is rejected by custom webviews or non-standard apps, guaranteed fallback copies to system `ClipboardManager.setPrimaryClip` and displays a user toast to ensure zero text loss.
- **Persistence:** Android Keystore + `EncryptedSharedPreferences` for API key. Room SQLite for local history.

### 2.4 Serverless Edge Cloud Proxy (Vercel)
- **Framework & Deployment:** Next.js 14 App Router deployed to Vercel Edge Runtime (`export const runtime = 'edge'`).
- **Repository Path:** `web/svaram` (Vercel Project: `svaram-admin-console`).
- **Endpoints:**
  - `GET /api/v1/gemini/health`: High-speed socket prewarming probe (<5ms TTFB).
  - `GET /api/v1/gemini/models`: Model availability check forwarding remote `GEMINI_API_KEY`.
  - `POST /api/v1/gemini/stream`: SSE streaming proxy route forwarding multimodal audio/text buffers to Google Gemini.
  - `ALL /api/v1/gemini/[...path]`: Transparent catch-all edge proxy stripping Next.js dynamic routing query artifacts and streaming chunks back to the client.
- **Security & Privacy:** Environment variable `GEMINI_API_KEY` resides strictly on Vercel Edge. Zero request body logging, zero transcript retention, zero telemetry interception.

---

## 3. Cloud Inference Contract & Provider Specifications

1. **AI Model Lock:** Exclusively locked to Google Gemini `gemini-3.5-flash-lite`.
   - Endpoint: `https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent` and `:streamGenerateContent?alt=sse`.
   - Max Output Tokens: `8192`.
   - Thinking Configuration: `thinkingLevel: "minimal"`.
   - HTTP Fallback: If an API endpoint rejects `responseSchema` or `propertyOrdering` with HTTP `400`, the client automatically retries once omitting the structured schema and falls back to JSON string parsing.
2. **Audio Upload Format:**
   - 16 kHz, 16-bit Mono Linear PCM WAV or in-RAM ADTS AAC (24 kbps, 16 kHz mono) encoded via `AudioToolbox` (macOS) / `MediaCodec` (Android).
3. **Response Schema:** Strict JSON payload:
   ```json
   {
     "original_transcript": "string",
     "decision": "string",
     "formatted_text": "string"
   }
   ```
   Direct mode bypasses JSON schema parsing to achieve absolute minimum latency.

---

## 4. Hardware & Network Constraints

- **Network Protocol:** HTTP/2 over TLS 1.3 with socket pre-warming (`HEAD` request prewarm task during initial speech).
- **Latency Budget (SLA):**
  - Audio stop to first token / TTFT: `<= 850 ms` (p50), `<= 1250 ms` (p95).
  - Complete end-to-end insertion: `<= 1.40 s` (p50), `<= 2.20 s` (p95).
- **Memory Footprint:**
  - macOS: `<= 45 MB` resident RAM.
  - Android: `<= 50 MB` runtime heap.
