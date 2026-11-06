# Svaram Architecture & Phase Two Handoff Specification

> **Partly stale (audited 2026-11-02).** Several statements no longer match the code. For example, capture uses
> `AVAudioRecorder` (not AVAudioEngine), the pill doesn't hold a completion tag, and paths are `macOS/`. See DOC-01 in
> [04-security-and-known-issues.md](04-security-and-known-issues.md#documentation-drift-doc). Current architecture:
> [02-system-architecture.md](02-system-architecture.md).

## 1. Executive Summary

Svaram is a high-performance native voice-to-structured-text dictation application built natively for **macOS (SwiftUI/AppKit)** and **Android (Jetpack Compose)**. 

This document serves as the formal architectural handoff consolidating all Phase One features, components, test suites, and branching conventions prior to transitioning into the major Phase Two development cycle.

---

## 2. Core Architecture & Pipeline Specification

```mermaid
flowchart TD
    subgraph Input Capture
        A["Hotkey Tap (Right Option ⌥)"] --> B["AudioCaptureService (AVAudioEngine)"]
        B --> C["16kHz Mono PCM WAV Buffer"]
    end

    subgraph OS Context Awareness
        D["AccessibilityBridge"] --> E["ActiveAppContext (App Name, Bundle ID, Category)"]
        E -->|"Categorization"| F{"Category Match"}
        F -->|"Cursor, Xcode, Antigravity"| G["Code / IDE & AI Assistant"]
        F -->|"Slack, Teams, Messages"| H["Messaging / Chat"]
        F -->|"Mail, Outlook"| I["Email"]
        F -->|"Chrome, Safari, Notes"| J["General / Docs"]
    end

    subgraph Dual-Model AI Pipeline
        C --> K["Phase 1: Gemini 3.5 Transcribe (gemini-3.5-flash-preview)"]
        K --> L["Raw Punctuated Speech Transcript"]
        
        L --> M{"isSmartContextualPolishingEnabled?"}
        M -->|"False / Direct Mode"| N["Direct Verbatim Output (0 Rewrite Tokens)"]
        M -->|"True"| O["Phase 2: Gemini 3.5 Flash-Lite (Unified Brain)"]
        
        G & H & I & J --> O
        
        O --> P{"Speech Length & Intent"}
        P -->|"Short Query (< 2 sentences)"| Q["[DECISION: Clean Question]\nClean direct question"]
        P -->|"Detailed Thought / Multi-Sentence"| R["[DECISION: Structured Prompt]\n**Context & Goal:** ...\n**Requirements & Details:** ..."]
        P -->|"Chat Utterance"| S["[DECISION: Chat Message]\nNatural conversational voice"]
        P -->|"Executive Note"| T["[DECISION: Executive Email]\nPolished formal paragraphs"]
    end

    subgraph Output Insertion & Dynamic HUD
        Q & R & S & T & N --> U["Phase 3: AccessibilityBridge.pasteText()"]
        U --> V["Target Input Field (In-Place Paste)"]
        
        U --> W["Phase 4: StatusPillWindow HUD"]
        W --> X["⚡ Antigravity • Clean Question\n✨ Antigravity • Structured Prompt\n💬 Slack • Chat Message"]
    end
```

---

## 3. Real-Time Dynamic Status Pipeline

The floating pill HUD streams real-time status transitions throughout every millisecond of speech processing:

| Pipeline Step | Trigger Event | Status Text Displayed |
| :--- | :--- | :--- |
| **Capture Start** | User taps **Right Option `⌥`** | `🎤 Listening...` |
| **Transcription** | User taps **Right Option `⌥`** to stop | `⚡ Transcribing speech...` |
| **Smart Rewriting** | STT finishes; model inspects active target | `✨ Structuring for [AppName]...` (IDEs)<br>`💬 Formatting for [AppName]...` (Chat)<br>`✉️ Polishing for [AppName]...` (Email) |
| **Pasting** | Rewriting finishes; bridge acquires focus | `📋 Pasting to [AppName]...` |
| **Completion** | Text inserted into active application | `✨ [AppName] • Structured Prompt` (Held for 2.2s) |
| **Idle** | 2.2s timeout expires | Pill smoothly animates to `.resting` |

---

## 4. Component Inventory & Directory Map

### 4.1 macOS Source Code (`macos/Sources/Svaram/`)

- [`Models/AppModels.swift`](file:///Users/deepakganapathi/Projects/svaram/macos/Sources/Svaram/Models/AppModels.swift):
  - `OutputMode`: All 8 dictation modes (`smartContextual`, `polish`, `direct`, `structuredPrompt`, `keyPoints`, `formal`, `short`, `long`).
  - `ActiveAppContext`: OS-level bundle identifier and application categorization engine (`Code / IDE`, `AI Assistant`, `Email`, `Messaging / Chat`, `Notes / Docs`, `General`).
  - `ModeStylePreset`: Preset styling configurations per mode.
  - `DictationRecord`: History entries with durations, word counts, timestamps, and model IDs.
  - `GeminiPricingEstimator`: Accurate micro-token usage and INR currency calculations.
- [`Services/AppState.swift`](file:///Users/deepakganapathi/Projects/svaram/macos/Sources/Svaram/Services/AppState.swift):
  - Central `@ObservableObject` state controller managing voice sessions, history persistence, live metrics, and HUD visibility.
  - Controls `isSmartContextualPolishingEnabled` and `shouldShowOutputStyleControls`.
- [`Services/GeminiService.swift`](file:///Users/deepakganapathi/Projects/svaram/macos/Sources/Svaram/Services/GeminiService.swift):
  - Interacts with Google Gemini APIs (`callInteractionsAPI` & `callGenerateContentAPI`).
  - `smartTransformText`: Context-preserving intelligent prompting with zero loss of background reasoning.
  - `parseDecisionAndText`: Extracts `[DECISION: <Tag>]` markers and builds display tags.
- [`Services/AccessibilityBridge.swift`](file:///Users/deepakganapathi/Projects/svaram/macos/Sources/Svaram/Services/AccessibilityBridge.swift):
  - System-level AXUIElement inspector and synthetic event poster (`Cmd+V` / direct clipboard paste).
- [`Services/AudioCaptureService.swift`](file:///Users/deepakganapathi/Projects/svaram/macos/Sources/Svaram/Services/AudioCaptureService.swift):
  - Low-latency 16kHz PCM WAV audio capture via `AVAudioEngine`.
- [`Views/HubWindowView.swift`](file:///Users/deepakganapathi/Projects/svaram/macos/Sources/Svaram/Views/HubWindowView.swift):
  - Main application window featuring Record, History, Metrics, and Settings tabs.
  - Simplified single-row Smart Contextual Polishing toggle with instant 1-click turn-off.
- [`Views/StatusPillWindow.swift`](file:///Users/deepakganapathi/Projects/svaram/macos/Sources/Svaram/Views/StatusPillWindow.swift):
  - Floating HUD pill overlay with spring animations and live audio waveform feedback.

---

## 5. Test Suites & Verification

### 5.1 Swift Unit Tests (`macos/Tests/SvaramTests/main.swift`)
21 independent unit test suites covering:
1. History retention duration calculation.
2. App categorization heuristics.
3. Verbatim transcript and structured delimiter parsing.
4. Dual-model fixed pipeline specification.
5. Keychain helper security roundtrip.
6. Output sanitation and cleanup.
7. Mode-specific preset isolation.
8. Dynamic pill status text.
9. Model selection locks.
10. Collapsible UI architecture & state transitions.
11. Single-tap toggle state machine & flutter guards.
12. Left Option vs Right Option key collision guards.
13. Calendar day usage counters and rolling 24h filters.
14. Audio feedback sound mapping (`Tink` and `Pop`).
15. INR currency calculations.
16. Direct mode zero rewrite token verification.
17. WPM and spoken word counting.
18. Authentication and approval quota engines.
19. Smart Contextual decision tag parser.
20. Smart Contextual settings flag and route resolution.
21. Output style controls visibility guard and guidance note.

### 5.2 Playwright End-to-End Tests (`tests/e2e-smart-polishing.spec.js`)
7 comprehensive automated tests verifying:
1. Multi-app context categorization.
2. Short queries in Antigravity producing clean direct questions.
3. 1-minute speech in Antigravity strictly preserving context and technical requirements.
4. Slack messaging context formatting naturally without headers.
5. Dynamic 4-phase real-time status progression.
6. Dynamic status text adapting for messaging and email.
7. Settings visibility guards and 1-click turn-off actions.

---

## 6. Branching Architecture & Consolidation

### 6.1 Clean Branch Structure
- **`main`:** Canonical release branch containing fully tested, production-grade code.
- **`backup/smart-polishing-pre-merge`:** Updated to serve as a clean, aligned copy of `main`.
- **`feat/smart-contextual-polishing`:** Feature development branch merged cleanly into `main`.
