# Svaram App Flow Document
**Navigation Hierarchy, State Machine Transitions & Interaction Flows**  
*Document ID: DOC-FLOW-03 • Version: 2.0.0 • Target: `main` Branch (macOS Active, Android Paused; Windows Removed via TCK-909)*

---

## 1. High-Level System Architecture & Navigation Topology

Svaram operates across two distinct UI tiers:
1. **The Transient Floating Tier (Global Capture):** An always-available, non-activating floating status pill hovering above the active workspace without taking window focus.
2. **The Persistent Hub Tier (Management & Exploration):** A dedicated 2-column desktop window providing history analysis, vocabulary training, and customization.

```mermaid
stateDiagram-v2
    [*] --> Idle: App Launch (Background Daemon)
    
    state "Floating Pill Subsystem" as Pill {
        Idle --> ListeningPTT: Press Hotkey (Hold >= 0.55s)
        Idle --> ListeningLocked: Tap Hotkey (< 0.55s)
        
        ListeningPTT --> Processing: Release Hotkey
        ListeningLocked --> Processing: Tap Hotkey / Click 'Done'
        
        ListeningPTT --> Idle: Press Escape / Click 'Cancel' / Silence Timeout (4s)
        ListeningLocked --> Idle: Press Escape / Click 'Cancel' / Silence Timeout (4s)
        
        Processing --> Completed: Gemini Returns Text
        Processing --> Error: Network / Auth Failure
        Processing --> Idle: Press Escape (Abort Inference)
        
        Completed --> Idle: Auto-Dismiss (1.2s) / Keystroke
        Error --> Idle: Dismiss / Auto-Timeout
    }

    state "Desktop Hub Window (Cmd/Ctrl + Shift + S)" as Hub {
        RecordTab --> HistoryTab: Select Sidebar
        HistoryTab --> DictionariesTab: Select Sidebar
        DictionariesTab --> SettingsTab: Select Sidebar
        SettingsTab --> HowItWorksTab: Select Sidebar
    }
```

---

## 2. Floating Pill Interaction & State Transitions

### 2.1 State 1: Idle / Resting
- **Visual State:** Hidden completely on macOS; compact non-intrusive floating bubble on Android.
- **Entry Trigger:** Application launch, session completion, or manual cancellation.
- **User Actions:**
  - `Right Option`, `Left Option`, or `Fn / Globe` (macOS): Single tap initiates listening.
  - Shortcut chord detection: If user presses `Option + Backspace`, `Option + Left`, or `Option + Space` within 0.8s, the session does not start.

### 2.2 State 2: Listening (PTT & Hands-Free Toggle)
- **Visual State:** Compact `360x58` panel (`34pt`-tall `#12141A` obsidian capsule) on macOS with `✕ Cancel` button on left, centered audio detection indicator (`●` + `6` live waveform bars with Svaram Amber `#F59E0B` index-4 highlight) in the middle, and `✓ Done` button on right.
- **State Invariants:**
  - Does not steal focus: Cursor remains in active text field (VS Code, Chrome, Slack, etc.), while background `Task.detached` captures AX context within a `180ms` budget.
  - `prepareToRecord()` initializes the microphone stream before playing the cached `NSSound` start cue (`volume = 0.45`), with a `0.22s` VAD chime-transient blanking gate and calibrated speech detection (`avgPower > -42.0 || peakPower > -28.0`). If silent or empty after >0.8s, Svaram shows amber `"Didn't catch that"` and resets after `1.8s`.
- **Exit Transitions:**
  - Press hotkey second time: Promotes to `Processing`.
  - Click `✓ Done Speaking`: Promotes to `Processing`.
  - Press `Escape` or click `✕`: Immediately cancels recording, plays `cancel.wav` / `Pop` sound, deletes temporary WAV file, returns to `Idle`.

### 2.3 State 3: Processing & Uploading
- **Visual State:** Left spinner ring, center mode-aware status label (`Formatting for VS Code...`, `Structuring prompt...`), right cancel `✕` button.
- **Background Tasks:**
  - Audio capture stops; trailing 0.25s silence pad is appended to prevent syllable clipping.
  - Pre-warmed TLS socket dispatches audio payload and XML-escaped app context. Routing evaluates API key availability: if no local key is saved, requests dispatch to Svaram's Vercel Serverless Edge Proxy (`svaram-admin-console.vercel.app/api/v1/gemini`) with server-side injected `GEMINI_API_KEY`; if a local BYOK key exists in Keychain/vault, requests dispatch directly to Google's `generativelanguage.googleapis.com`.
  - Telemetry timer starts measuring TTFT (Time to First Token) and total latency.
- **Exit Transitions:**
  - HTTP 200 stream completes with valid JSON: Transitions to `Completed`.
  - HTTP error / timeout: Transitions to `Error`.
  - User presses `Escape`: Cancels in-flight network request, returns to `Idle`.

### 2.4 State 4: Completed & Direct Insertion
- **Visual State:** Status pill flashes green/amber context confirmation badge (`⚡ VS Code • Refactoring Plan`, `✨ Gmail • Executive Email`, `Smart adapted & pasted!`).
- **Cascade Text Paste & Fallback Flow:**
  1. Target application PID reactivated / verified (including Svaram's own non-History compose/input editors).
  2. Multi-type `PasteboardItemSnapshot` captures every representation of the active clipboard (if clipboard restoration is enabled).
  3. Direct accessibility / input connection insertion attempted (`AXUIElement` on macOS, `InputConnection.commitText` / `ACTION_SET_TEXT` on Android).
  4. If direct accessibility succeeds: Pill displays context badge and auto-dismisses after 1.2s.
  5. If direct accessibility fails:
     - Formatted text is written cleanly to `NSPasteboard` (or `ClipboardManager.setPrimaryClip` on Android) with `writtenChangeCount` tracked.
     - Synthetic `Cmd+V` (macOS) is posted via `CGEventPost`.
     - If clipboard insertion fallback is required on Android: Toast `"Copied to Clipboard"` ensures zero user text loss.
     - Sequence-checked clipboard restoration (`writtenChangeCount == pasteboard.changeCount`) restores all prior clipboard flavors (`PasteboardItemSnapshot`) if unchanged by the user.
- **Auto-Dismiss:** Pill smoothly fades out after 1.2s delay or immediately upon user typing.

### 2.5 State 5: Error / Retrying
- **Visual State:** Orange-red banner with plain-English consumer copy (`Didn't catch that`, `Out of minutes`, `Couldn't finish`).
- **User Actions:** Click `Retry` (re-runs inference with same idempotency key) or click `✕` to dismiss.

---

## 3. Desktop Hub Window Navigation & User Actions

The Hub window is organized into 5 primary tabs accessible via the 248pt left sidebar:

```
┌──────────────────┬────────────────────────────────────────────────────────────────────────┐
│ Sidebar (248 pt) │ Detail Content Canvas (min 732 pt width)                               │
├──────────────────┼────────────────────────────────────────────────────────────────────────┤
│ [Icon] Svaram    │ Header: [Tab Name]                    [Action Button / Status Badge]   │
│                  ├────────────────────────────────────────────────────────────────────────┤
│ (•) Record       │                                                                        │
│ ( ) History      │ Active View Area (Record Studio, History Timeline, Dictionary Manager, │
│ ( ) Dictionaries │                   Settings Accordions, or Illustrated Guide)           │
│ ( ) Settings     │                                                                        │
│ ( ) How It Works │                                                                        │
│                  │                                                                        │
│ ──────────────── │                                                                        │
│ Usage Widget     │                                                                        │
│ ₹42.80 • 142 WPM │                                                                        │
└──────────────────┴────────────────────────────────────────────────────────────────────────┘
```

### 3.1 Record Studio Tab
- **Actions:**
  - Big Record Button: Toggle recording directly from Hub.
  - Mode Chip Bar: Quick selector for the 8 output modes.
  - Quick Compose Box: Multi-line text field allowing users to type or paste rough unformatted notes and click `Enhance` to trigger single-pass Gemini polishing without using the microphone.
  - Recent Dictation Card: Mirrors the top history card for instant review.

### 3.2 History Vault Tab
- **Actions:**
  - Search Capsule: Real-time filtering across transcript and formatted text.
  - Filter Pills: Filter by active mode or target app.
  - Dictation Card Actions:
    - `Copy`: Copies formatted text with animated "Copied" checkmark.
    - `Enhance with Voice`: Records supplementary voice instructions to amend the existing card.
    - `Delete`: Opens inline destructive confirmation modal ("Delete this prompt from history?").
    - `See Original / Hide Original`: Toggles original verbatim speech comparison.
    - `Mode Re-style Carousel`: Horizontal pill bar (`Smart Contextual`, `Polish`, `Direct`, etc.) to transform the existing transcript into a different style on demand.

### 3.3 Dictionaries Tab
- **Actions:**
  - Add New Term Field: Type word/phrase and press `Enter` or click `+ Add Term`.
  - Term Chips: Display seeded and user terms with one-click `✕` deletion.
  - Seeded Baseline: Ships with default terms (`Svaram`, `Gemini 3.5 Flash-Lite`, `SwiftUI`, `Hinglish`, `prepone`, `crore`, `lakh`).

### 3.4 Settings Tab
- **Sections (Collapsible Accordions):**
  1. `API Key Configuration`: Out-of-the-box active state backed by Svaram Vercel Serverless Edge Proxy (no key entry required); optional BYOK input field with password masking, `Save & Verify` button, and visual shield verification indicator (`Verified & Encrypted in Keychain`).
  2. `Style Presets`: Radio selector cards for all 8 modes with live template previews.
  3. `Prompt Editor`: Editable draft instructions per mode with `Save Custom Instructions` and `Reset to Default`.
  4. `Shortcuts & Diagnostics`: Hotkey selector (`Right Option`, `Left Option`, `Fn/Globe`), `Auto-Paste` toggle, `Restore Clipboard` toggle, `Show Floating Pill` toggle, and one-click `Reset & Re-Authorize Accessibility` button.
  5. `History Retention`: 4-option radio selector (`30 Days`, `7 Days`, `24 Hours`, `1 Hour`).

### 3.5 How It Works Tab
- **Actions:** Interactive card carousel explaining hands-free hotkeys, smart context grounding, privacy guarantees, and custom prompt templates.
