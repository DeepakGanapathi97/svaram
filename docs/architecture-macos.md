# Svaram macOS Native Architecture & System Specification

## 1. System Vision & Overview

Svaram is a high-performance, native macOS voice dictation, prompt engineering, and intelligent contextual speech assistant built with 100% native Swift and SwiftUI.

Unlike heavy Electron-based wrappers or local LLMs that consume gigabytes of unified memory and exhaust laptop battery, Svaram operates as an ultra-lightweight, native, zero-friction operating system companion:
- **Instant Hardware Triggering:** Native `CGEventTap` and `IOHIDManager` hooks monitor hardware keys (`Right Option`, `Fn / Globe`, and custom shortcuts) globally with zero CPU overhead.
- **Non-Activating Floating Pill:** A native AppKit `NSPanel` floating HUD window with `_setPreventsActivation:YES` renders smooth waveform telemetry and status cues without ever stealing focus from your cursor.
- **Deep Operating System Context (`AXUIElement`):** Svaram reads the active application bundle identifier, window title, highlighted text, and surrounding cursor text to understand intent.
- **Single-Model Multimodal AI Engine:** Speech audio and contextual metadata are processed in a single fast pass by **Gemini 3.5 Flash-Lite**, achieving end-to-end latencies under 1200ms.
- **Direct Cursor Insertion:** Synthesized `Cmd+V` insertion via `CGEvent` with `AXUIElement` verification and automatic clipboard preservation.

---

## 2. Complete Native System Architecture

```mermaid
flowchart TB
    subgraph macOS["macOS Local Application (Native Swift / AppKit)"]
        direction TB
        subgraph InputPipeline["1. Global Event & Audio Capture"]
            HOTKEY["GlobalHotkeyService<br/>CGEventTap + IOHIDManager<br/>(Right Option / Fn / Shortcuts)"]
            AUDIO["AudioCaptureService<br/>AVAudioEngine 16 kHz Mono<br/>Hardware Low-Latency Buffers"]
        end

        subgraph CoreEngine["2. AppState & Accessibility Controller"]
            APPSTATE["AppState (@MainActor Observable)<br/>State Machine + Session Lifecycle"]
            PILL["NonActivatingStatusPanel<br/>SwiftUI Obsidian Floating Pill<br/>(_setPreventsActivation:YES)"]
            AX["AccessibilityBridge<br/>AXUIElement (Target PID, App Name,<br/>Cursor Neighborhood, Direct Paste)"]
            CACHE[("Local Persistence<br/>history.json + UserDefaults")]
        end

        subgraph CloudEngine["3. Unified Gemini AI Pipeline"]
            GEMINI["GeminiService<br/>REST Client (BYOK + Managed Wallet)<br/>Model: Gemini 3.5 Flash-Lite"]
        end
    end

    HOTKEY -- "Key Hold / Tap Toggle" --> APPSTATE
    APPSTATE --> PILL
    APPSTATE --> AUDIO
    APPSTATE -- "Query Foreground Context" --> AX
    AX -- "AppName, WindowTitle, Context" --> APPSTATE
    AUDIO -- "16 kHz Mono WAV Stream" --> GEMINI
    APPSTATE -- "Audio + Active App + Context Prompts" --> GEMINI
    GEMINI -- "Clean Transcribed / Structured Text" --> APPSTATE
    APPSTATE -- "Paste Generated Text" --> AX
    APPSTATE --> CACHE
```

---

## 3. Subsystem Breakdown

### 3.1 Global Hardware Triggering (`GlobalHotkeyService`)
- Standard macOS application shortcuts (`NSEvent.addGlobalMonitorForEvents`) cannot intercept bare modifier keys (like `Right Option` or Apple `Fn/Globe`) or suppress key repeat events.
- **Svaram's Implementation:**
  1. Creates an active `CGEventTap` (`.cghidEventTap` / `.cgSessionEventTap`) listening for `flagsChanged`, `keyDown`, and `keyUp`.
  2. Pairs it with `IOHIDManager` callback listeners to reliably detect single modifier keys and specific physical hardware keys.
  3. Supports two interaction modes:
     - **Push-to-Talk (PTT):** Hold the modifier to record; release to finish transcription and paste.
     - **Hands-Free Lock:** Tap to open dictation; speaks freely; tap Done (✓) or press Escape to cancel.

### 3.2 Non-Activating Status Pill (`StatusPillWindow`)
- When recording begins, an elegant obsidian status capsule floats at the bottom-center of the screen.
- To prevent macOS from switching active application focus (which would blur the user's cursor in Cursor, Antigravity, Slack, or Xcode):
  - Uses `NSPanel` with `.nonactivatingPanel` style mask.
  - Invokes `_setPreventsActivation:YES` to strictly prevent focus stealing.
  - Pill levels set to `.statusBar` to float above regular windows.

### 3.3 Deep Context Scraping (`AccessibilityBridge`)
- Captures active application metadata before processing begins:
  - **App Classification:** Distinguishes between IDEs (`Antigravity`, `Cursor`, `VS Code`), Chat (`Slack`, `WhatsApp`), Mail (`Mail`, `Outlook`), and Browsers.
  - **Cursor Context:** Scrapes surrounding text and highlighted selections via `kAXFocusedUIElementAttribute` and `kAXSelectedTextAttribute`.
  - Enables `AXManualAccessibility` for Chromium / Electron applications.

### 3.4 Unified Prompt Engineering & Formatting
- Svaram's prompt builder dynamically optimizes the output format:
  - **Smart Contextual:** Automatically formats short queries as clean questions and complex instructions as structured task specifications.
  - **Structured Prompt:** Converts rambling spoken requirements into formal LLM prompts with clear Objectives, Requirements, Context, and Constraints.
  - **Polish:** Removes filler words, fixes grammar, and improves flow while preserving authorial voice.
  - **Direct:** Raw, verbatim transcription.

### 3.5 Robust Cascading Paste Pipeline
1. Snapshots current `NSPasteboard` contents and change count.
2. Writes the generated text to the general pasteboard.
3. Reactivates target application process ID and focused UI element.
4. Posts `Cmd+V` key events via `CGEventPost(.cgSessionEventTap)`.
5. Verifies insertion via `AXUIElement` inspection; falls back to direct `AXSelectedText` assignment or HID event tap if required.
6. Restores original clipboard contents if clipboard preservation is enabled.
