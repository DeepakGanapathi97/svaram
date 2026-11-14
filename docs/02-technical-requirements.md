# Svaram Technical Requirements Document (TRD)
**Technical Stack & Cross-Platform System Specification**  
*Document ID: DOC-TRD-02 • Version: 2.0.0 • Target: `main` Branch (macOS, Windows, Android)*

---

## 1. Locked Technology Stack (Zero-Guessing Contract)

To prevent AI guessing and configuration drift, all implementations on the `main` branch must strictly comply with the following locked architecture:

```mermaid
flowchart TB
    subgraph macOS["macOS Client Target"]
        M_LANG["Swift 6 (Strict Concurrency)"]
        M_UI["SwiftUI 6 + AppKit (NSPanel)"]
        M_AUDIO["AVAudioRecorder 16 kHz Mono PCM WAV"]
        M_AX["AccessibilityBridge (AXUIElement + CGEvent)"]
        M_KEY["macOS Keychain Services"]
    end

    subgraph Windows["Windows Client Target"]
        W_LANG["C# 13 / .NET 10 LTS"]
        W_UI["WPF + WPF UI (lepoco/wpfui Fluent 2)"]
        W_AUDIO["WasapiRecorder (WASAPI Shared Mode)"]
        W_AX["UiaContextReader (COM IUIAutomation) + SendInput"]
        W_KEY["Windows DPAPI (DataProtectionScope.CurrentUser)"]
    end

    subgraph Android["Android Client Target"]
        A_LANG["Kotlin 1.9 / 2.0 (Coroutines)"]
        A_UI["Jetpack Compose + Material3"]
        A_AUDIO["AudioRecord 16 kHz PCM + AacEncoder (MediaCodec ADTS 24kbps)"]
        A_AX["SvaramAccessibilityService + InputConnection IME"]
        A_KEY["Android Keystore + EncryptedSharedPreferences"]
    end

    subgraph CloudInference["Cloud Inference Boundary"]
        GEMINI["Google Gemini REST API<br/>Model: gemini-3.5-flash-lite (Locked)<br/>Protocol: HTTP/2 TLS 1.3 + SSE Streaming"]
    end

    macOS --> GEMINI
    Windows --> GEMINI
    Android --> GEMINI
```

---

## 2. Platform-Specific Framework Breakdown

### 2.1 macOS Native Implementation
- **Language & Runtime:** Swift 6 with strict concurrency checking (`-strict-concurrency=complete`). Target: Apple Silicon (`arm64`).
- **UI Framework:** SwiftUI 6 paired with AppKit (`NSPanel`, `NSWindow`, `NSVisualEffectView`).
- **Build System:** Swift Package Manager (`Package.swift`) targeting `macOS .v14`.
  - Targets: `SvaramCore` (business logic, services, views), `SvaramLauncher` (executable entrypoint), `SvaramUnitTests` (56 unit/stress suites).
- **Audio Capture & DSP:** `AVAudioRecorder` capturing 16 kHz, 16-bit mono linear PCM WAV. Safe RIFF chunk walking (`findDataChunk(in:)`), energy gate (`RMS > 350`, `peak > 1200`), trailing silence padding (0.25s / 4,000 frames), and in-RAM ADTS AAC 24 kbps compression (`AudioToolbox`).
- **Input & Accessibility:**
  - Global Modifier Hotkey: `NSEvent.addGlobalMonitorForEvents` / `addLocalMonitorForEvents` (`.flagsChanged`, `.keyDown`, `.keyUp`) for `Right Option` (61), `Left Option` (58), `Fn/Globe` (63) with flutter guards and Option-chord abortion.
  - Non-Activating Status Panel: `NSPanel` with `[.borderless, .nonactivatingPanel]` and `_setPreventsActivation:YES`.
  - Accessibility Bridge: `AXUIElement` inspection with `AXManualAccessibility` for Chromium/Electron. Exclusion of `AXSecureTextField`. Text paste via pasteboard snapshot + virtual `'v'` key synthesis via `UCKeyTranslate` and `CGEventPost` (`cgSessionEventTap`).
- **Persistence:** BYOK API key in macOS Keychain (`kSecClassGenericPassword`, service: `com.deepakganapathi.svaram`). Local history (`history.json`, max 200) and usage (`usage.json`, max 1000) serialized via dedicated `storageQueue` in `~/Library/Application Support/Svaram/`.

### 2.2 Windows Native Implementation
- **Language & Runtime:** C# 13 running on **.NET 10 LTS** (`net10.0` cross-platform core and `net10.0-windows` platform/WPF targets).
- **UI Framework:** Windows Presentation Foundation (WPF) modernised with **`WPF UI`** (`lepoco/wpfui`, MIT License). Delivered as a single NuGet package (~2 MB).
- **Build System:** Microsoft .NET Solution (`Windows/Svaram.slnx`) with Central Package Management (`Directory.Packages.props`).
  - Projects: `Svaram.Core` (MVVM, models, prompt builder, audio DSP), `Svaram.Platform` (WASAPI, Win32 hooks, UIA, DPAPI), `Svaram.App` (WPF UI, tray icon, `--validate-ui` headless renderer).
- **Audio Capture & DSP:** Event-driven WASAPI capture (`WasapiRecorder`) converting 32-bit float or 16-bit PCM to 16 kHz mono WAV with real-time 14-bar visualizer, 4.0s silence abort, and graceful `AUDCLNT_E_DEVICE_INVALIDATED` (`0x88890004`) COM disconnection handling.
- **Input & Accessibility:**
  - Low-Level Keyboard Hook: CsWin32 `WH_KEYBOARD_LL` thread (`KeyboardHookThread`) paired with `HotkeyStateMachine` supporting `Right Alt` (with synthetic AltGr `VK_LCONTROL` pair filter), `Right Ctrl`, and `Left Alt`. `0xFF` Alt-masking stops Windows menu flicker.
  - Floating Pill: Win32 extended style `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST` positioned 44 DIP above taskbar (`GetDpiForMonitor`).
  - UIA Context Reader: COM `IUIAutomation` MTA worker thread with bounded 250ms timeout. Skips `IsPassword` and `ES_PASSWORD`.
  - Clipboard Injection & Telemetry: Non-destructive private clipboard transaction setting `ExcludeClipboardContentFromMonitorProcessing = 1`, `CanIncludeInClipboardHistory = 0`, and `CanUploadToCloudClipboard = 0`. UIPI elevation guard falls back to clean clipboard copy with a user toast if target is elevated. Detailed telemetry (`AudioRecordMs`, `ApiTotalMs`, `TextInsertionMs`, `TotalTurnaroundMs`, `InsertionMethod`) recorded per dictation.
- **Persistence:** Windows DPAPI (`ProtectedData`, `DataProtectionScope.CurrentUser`) storing encrypted key at `%LocalAppData%\Svaram\secrets\gemini_api_key.dpapi`. Atomic JSON storage for history and dictionary.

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

---

## 3. Cloud Inference Contract & Provider Specifications

1. **AI Model Lock:** Exclusively locked to Google Gemini `gemini-3.5-flash-lite`.
   - Endpoint: `https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent` and `:streamGenerateContent?alt=sse`.
   - Max Output Tokens: `8192`.
   - Thinking Configuration: `thinkingLevel: "minimal"`.
   - HTTP Fallback: If an API endpoint rejects `responseSchema` or `propertyOrdering` with HTTP `400`, the client automatically retries once omitting the structured schema and falls back to JSON string parsing.
2. **Audio Upload Format:**
   - 16 kHz, 16-bit Mono Linear PCM WAV or in-RAM ADTS AAC (24 kbps, 16 kHz mono) encoded via `AudioToolbox` (macOS) / `Concentus` Ogg Opus (Windows).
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
  - Windows: `<= 65 MB` working set RAM.
  - Android: `<= 50 MB` runtime heap.
