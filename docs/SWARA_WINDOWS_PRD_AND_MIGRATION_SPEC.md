# Svara for Windows: Complete Project Requirements Document (PRD) & Technical Migration Specification

> **Version:** 2.0.0-PROD  
> **Date:** October 17, 2026  
> **Target Platform:** Windows 10 & Windows 11 (x64 / ARM64)  
> **Source Base:** `svara` (macOS Swift/AppKit/SwiftUI) & Reverse-Engineered Wispr Flow for Windows (`v1.6.1174`)  
> **Author:** Antigravity (Advanced Agentic Pair Programmer)

---

## 1. Executive Summary & Problem Statement

### 1.1 The Vision
**Svara** is a private, bring-your-own-key (BYOK) voice-to-structured-text desktop client that combines the minimalist, human-centered aesthetics of **Google AI Edge Eloquent** with the instant, system-wide dictate-and-paste capabilities of **Wispr Flow**.

### 1.2 The Current Gap
While **Svara for macOS** (`Sources/Svara`) delivers a polished experience—featuring non-activating floating pills, real-time 14-bar audio waveforms, single-hop Gemini multimodal streaming (`gemini-3.8-flash`), per-card instant style transformations, and full Google AI Edge Eloquent styling—the current **Windows prototype** (`windows/Svara.Windows`) is lagging significantly:
1. **UI Disparity:** The Windows Hub window only implements rudimentary stubs for History and Settings. The *Dictionaries*, *Modes*, and *Record* tabs are either missing or redirect to History. The signature Google AI Edge 4-color sparkle logo, per-card mode transformation pills (`Prompt`, `Polish`, `Key points`, `Formal`, `Short`, `Long`), "See original" verbatim toggle, quick compose box, and search filter are missing.
2. **Pill Visuals & Animation:** The Windows floating pill is a static placeholder box; it lacks the dynamic dual-color gradient border, live animated RMS waveform bars, non-activating mouse capture, and smooth transition animations.
3. **Native Win32 Robustness:** The Windows keyboard hook suffers from the classic Win32 "Alt-Key Menu Trap" (releasing Right-Alt natively activates application menu bars, intercepting keystrokes), lacks clipboard sequence verification (`GetClipboardSequenceNumber`), and does not detect terminal environments (`Shift+Insert`).

### 1.3 Strategic Advantage
Wispr Flow on Windows distributes a heavy 330 MB installer consisting of an Electron 34 shell communicating over stdio pipes with a native C# helper (`Wispr Flow Helper.exe`). In contrast, **Svara for Windows will be built as a unified, ultra-lightweight pure .NET 8 WPF application**. By consolidating the Eloquent UI frontend and low-level Win32 system services into a single process, Svara achieves:
- **Instant startup** (< 250ms).
- **Zero IPC serialization overhead**.
- **Minimal RAM footprint** (< 45 MB vs Wispr Flow's 350+ MB).
- **Zero local AI memory/battery drain** by leveraging direct multimodal cloud streaming to Gemini.

---

## 2. Reverse Engineering Synthesis & Proven Win32 Architecture

Extensive reverse engineering of Wispr Flow Windows (`v1.6.1174`, REA artifacts `app.asar` and `Wispr Flow Helper.exe`) reveals the exact system-level patterns required to make system-wide voice dictation reliable on Windows:

```mermaid
flowchart TD
    subgraph HotkeyService["1. Global Hotkey Subsystem"]
        Hook["SetWindowsHookEx(WH_KEYBOARD_LL)"] --> Filter{"Key Transition"}
        Filter -->|"Down (Held >= 280ms)"| PTT["Push-to-Talk Active"]
        Filter -->|"Down+Up (< 280ms)"| Lock["Hands-Free Locked Active"]
        Filter -->|"Escape Down"| Cancel["Immediate Cancel"]
        Filter -->|"Alt Key Release"| Mask["Synthesize VK_NONAME (0x07) / Menu Mask"]
    end

    subgraph AudioEngine["2. Audio Engine (WASAPI)"]
        WASAPI["NAudio.WasapiCapture (16kHz Mono 16-bit PCM)"]
        RMS["RMS Metering (30Hz, pow(norm, 1.25))"]
        WAV["In-Memory WAV Buffer"]
        WASAPI --> RMS
        WASAPI --> WAV
    end

    subgraph ContextEngine["3. Context Extraction (UI Automation)"]
        UIA["CUIAutomation8 / IUIAutomation"]
        Focus["GetFocusedElement()"]
        Scrape["Extract Target App, Title & Caret Text"]
        UIA --> Focus --> Scrape
    end

    subgraph GeminiClient["4. Gemini Multimodal Pipeline"]
        Direct["Interactions API / GenerateContent Fallback"]
        Prompt["Directive: Verbatim + ===SVARA_SPLIT=== + Structured Output"]
        Direct --> Prompt
    end

    subgraph PasteEngine["5. Direct Injection Engine"]
        Backup["Read Clipboard & GetClipboardSequenceNumber()"]
        ClearMod["Clear Modifier Keys (GetKeyState -> SendInput KeyUp)"]
        SetData["Set Text & SendInput(Ctrl+V or Shift+Insert)"]
        Verify["Wait for Sequence Change & Restore Clipboard"]
        Backup --> ClearMod --> SetData --> Verify
    end

    HotkeyService --> AudioEngine
    HotkeyService --> ContextEngine
    AudioEngine --> GeminiClient
    ContextEngine --> GeminiClient
    GeminiClient --> PasteEngine
```

### 2.1 Proven Win32 P/Invoke Declarations Discovered in Wispr Flow Helper

#### A. Low-Level Keyboard Hook & Alt Menu Masking
```csharp
[DllImport("user32.dll", SetLastError = true)]
public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

[DllImport("user32.dll", SetLastError = true)]
[return: MarshalAs(UnmanagedType.Bool)]
public static extern bool UnhookWindowsHookEx(IntPtr hhk);

[DllImport("user32.dll")]
public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

[DllImport("user32.dll")]
public static extern short GetKeyState(int nVirtKey);

// Discovered in Wispr Flow Helper: WindowsShortcutMaskingV2
// Synthesizes a neutral virtual key (VK_NONAME = 0x07 or VK_F24) to mask the Alt key
// from opening the window menu bar (File/Edit) upon release.
public static void SendAltMenuMask()
{
    var inputs = new INPUT[2];
    inputs[0].type = INPUT_KEYBOARD;
    inputs[0].u.ki.wVk = 0x07; // VK_NONAME
    inputs[0].u.ki.dwFlags = 0;
    inputs[1].type = INPUT_KEYBOARD;
    inputs[1].u.ki.wVk = 0x07;
    inputs[1].u.ki.dwFlags = KEYEVENTF_KEYUP;
    SendInput(2, inputs, Marshal.SizeOf(typeof(INPUT)));
}
```

#### B. Non-Activating Window Styles (`StatusPillOverlayWindow`)
```csharp
// Win32 Extended Window Styles for Non-Activating Screen-Saver Overlay
public const int WS_EX_NOACTIVATE = 0x08000000;
public const int WS_EX_TOOLWINDOW = 0x00000080;
public const int WS_EX_TOPMOST    = 0x00000008;
public const int WM_MOUSEACTIVATE = 0x0021;
public const int MA_NOACTIVATE    = 3;

protected override void OnSourceInitialized(EventArgs e)
{
    base.OnSourceInitialized(e);
    var helper = new WindowInteropHelper(this);
    int exStyle = GetWindowLong(helper.Handle, GWL_EXSTYLE);
    SetWindowLong(helper.Handle, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST);

    var source = HwndSource.FromHwnd(helper.Handle);
    source?.AddHook(WndProc);
}

private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
{
    if (msg == WM_MOUSEACTIVATE)
    {
        handled = true;
        return (IntPtr)MA_NOACTIVATE;
    }
    return IntPtr.Zero;
}
```

#### C. Reliable Clipboard Sequence Verification & Modifier Clearing
```csharp
[DllImport("user32.dll")]
public static extern uint GetClipboardSequenceNumber();

[DllImport("user32.dll", SetLastError = true)]
public static extern uint SendInput(uint nInputs, [MarshalAs(UnmanagedType.LPArray)] INPUT[] pInputs, int cbSize);

// Checks if target app is console/terminal (e.g. mintty, conhost, Windows Terminal)
// If terminal: send Shift+Insert; Otherwise: send Ctrl+V
public static bool IsTerminalProcess(string processName)
{
    return processName.Equals("cmd", StringComparison.OrdinalIgnoreCase) ||
           processName.Equals("powershell", StringComparison.OrdinalIgnoreCase) ||
           processName.Equals("WindowsTerminal", StringComparison.OrdinalIgnoreCase) ||
           processName.Equals("mintty", StringComparison.OrdinalIgnoreCase);
}
```

---

## 3. Complete UI Design Specification (Google AI Edge Eloquent Palette)

The Windows implementation must replicate the pixel-perfect Google AI Edge Eloquent theme from Svara macOS.

### 3.1 Design Tokens & Color Palette

| Token Name | Hex Code | RGB | Purpose |
|---|---|---|---|
| `WindowWhite` | `#FFFFFF` | `255, 255, 255` | Sidebar background, root window background, card backgrounds |
| `CanvasBg` | `#F3F5F9` | `243, 245, 249` | Inset main canvas container, textfield backgrounds |
| `SidebarActivePill` | `#C2E7FF` | `194, 231, 255` | Selected sidebar pill background |
| `SidebarActiveText` | `#001D35` | `0, 29, 53` | Selected sidebar pill text & icons |
| `SidebarInactiveText` | `#575C61` | `87, 92, 97` | Unselected navigation labels & icons |
| `TextPrimary` | `#1F1F1F` | `31, 31, 31` | Headings, card body text, input text |
| `TextSecondary` | `#747775` | `116, 119, 117` | Subtitles, timestamps, placeholders, captions |
| `PillBorder` | `#C4C7C5` | `196, 199, 197` | Unselected pill borders, action button strokes |
| `BadgeCardBg` | `#EDF2FA` | `237, 242, 250` | Bottom intelligence card bg, active mode badges |
| `BadgeCardStroke` | `#D3E3FD` | `211, 227, 253` | Bottom intelligence card stroke, highlight borders |
| `GoogleBlue` | `#0B57D0` | `11, 87, 208` | Primary CTA buttons, sparkles, brand accents |
| `PillDarkBg` | `#171A21` | `23, 26, 33` | Floating status pill background (96% opacity) |

### 3.2 Visual Identity & Sparkle Logo
The brand header must feature the **Eloquent 4-Color Sparkle Logo**:
- Four-pointed star paths rendered in vectors:
  - Top arm: Google Blue (`#4285F4`)
  - Right arm: Google Red (`#EA4335`)
  - Bottom arm: Google Yellow (`#FBBC05`)
  - Left arm: Google Green (`#34A853`)
- Brand Title: **Svara** (`18pt`, SemiBold, Rounded font) + **AI Voice** (`17pt`, Regular, `#747775`).

---

## 4. Screen-by-Screen Functional Requirements

```mermaid
graph TD
    Root[Svara Desktop Shell] --> Sidebar[Left Navigation Sidebar 248px]
    Root --> Canvas[Right Rounded Canvas #F3F5F9]
    
    Sidebar --> NavHistory[1. History Tab]
    Sidebar --> NavRecord[2. Record & Structure Tab]
    Sidebar --> NavDict[3. Dictionaries Tab]
    Sidebar --> NavSettings[4. Settings Tab]
    Sidebar --> NavHow[5. How It Works Tab]
    Sidebar --> Badge[Bottom Intelligence Badge Card]

    Canvas --> Tab1[History: Date Grouping + Search + Mode Variants + Original Toggle]
    Canvas --> Tab2[Record: Big Mic + Live Waveform + Style Selector + Quick Compose Box]
    Canvas --> Tab3[Dictionaries: Custom Vocabulary Terms + Instant Add]
    Canvas --> Tab4[Settings: API Key DPAPI Masking + Model Catalog + Hotkeys]
    Canvas --> Tab5[How It Works: Architectural Cards & Explanations]
```

### 4.1 Window Layout Architecture
- **Root Window:** Minimum size `1020 x 700`, default size `1100 x 760`.
- **Left Column:** Fixed width `248px`, background `WindowWhite` (`#FFFFFF`).
- **Right Column:** Elastic width, contains an inset canvas rectangle with `24px` continuous corner radius, filled with `CanvasBg` (`#F3F5F9`), padded `12px` from top, bottom, and right window edges.

### 4.2 Tab 1: Dictation History
1. **Header Area:**
   - Title: `Dictation History` (`28pt`, Regular, `#1F1F1F`).
   - Active Recording Actions: If audio is currently recording, display `Done Speaking` (Blue capsule) and `Close` buttons in top-right.
2. **Pill Search Bar:**
   - Full-width white capsule (`46px` height) with search icon, placeholder `"Search for a previous dictation..."`, and clear button (`✕`).
   - Filters history records in real-time across transcript, structured text, application name, and dates.
3. **Date-Grouped History Cards:**
   - Groups records under bold date headers (e.g., `"Today"`, `"Yesterday"`, `"October 15, 2026"`).
   - Each record is rendered as an **Eloquent Dictation Card** (`#FFFFFF`, `16px` corner radius, `16px` padding):
     - **Top Metadata Row:** Timestamp (`"3:42 PM • 4s"`), target application badge (`"• Google Chrome"`), and right-aligned icon buttons:
       - *Copy Button:* Copies active text to clipboard; displays `"Copied ✓"` in green for 1.5s.
       - *Re-Record Button:* Triggers a new voice dictation session.
       - *Delete Button:* Deletes record from local history.
     - **Card Content Area:** Displays the current structured text (or verbatim audio transcript if "See original" is active).
     - **Mode Variant Pills Row:** Displays pill buttons for all 6 output modes:
       - `Prompt`, `Polish`, `Key points`, `Formal`, `Short`, `Long`.
       - Clicking any pill immediately switches the card display to that variant. If the variant hasn't been generated yet, triggers Gemini on-demand transformation with a small spinner.
     - **Bottom Row:**
       - Active mode badge (e.g. `Structured Prompt`).
       - `"See original"` toggle link: switches between verbatim transcript and structured output.

### 4.3 Tab 2: Record & Structure (Voice Studio)
1. **Header Area:**
   - Title: `Record & Structure` (`28pt`, Regular).
2. **Main Studio Card:**
   - Top status pill displaying active shortcut: `Shortcut: Right Alt` (with keyboard icon).
   - Central interactive Mic Button:
     - Outer circle (`92px`): light blue pulse (or red pulse when recording).
     - Inner circle (`68px`): deep Google Blue `#0B57D0` (or Red when recording).
     - Mic / Stop icon in white (`26pt`).
   - Real-time 14-bar Waveform Display:
     - 14 vertical rounded bars driven by WASAPI RMS levels (sampled at 30Hz).
     - Linear gradient from `#73B8FF` to `#0B57D0`.
   - Control Buttons when recording:
     - `Done Speaking & Paste` (Blue capsule with checkmark).
     - `Close / Cancel` (White/canvas capsule with ✕).
   - Style Selector Row:
     - Six clickable pills to set the **default style when speaking**: `Prompt`, `Polish`, `Key points`, `Formal`, `Short`, `Long`.
     - Active pill is styled in solid dark `#121212` with white text; inactive pills in white with `#C4C7C5` border.
     - Summary caption describing the active mode.
3. **Quick Compose Box:**
   - For users who want to paste or type raw thoughts and structure them without speaking.
   - Text input field + `Structure as [Mode]` button with sparkle icon.
4. **Latest Dictation Card Preview:**
   - Renders the most recent dictation card directly below the studio for instant review and variant selection.

### 4.4 Tab 3: Dictionaries (Custom Vocabulary)
1. **Header Area:**
   - Title: `Dictionaries` (`28pt`).
   - Subtitle: `"Add names, technical terms, project codenames, and domain vocabulary so Svara always spells them accurately."`
2. **Add Term Bar:**
   - White capsule input field with `+` icon, placeholder `"Add a custom word, name, or technical term..."`, and `"Add"` button.
   - Enter key triggers immediate addition.
3. **Vocabulary Terms List Card:**
   - White card (`16px` corner radius) listing all custom terms separated by subtle divider lines.
   - Each row shows the word in bold with a delete trash button.
   - Automatically injected into Gemini prompt context as:
     `"Personal Dictionary / Preferred Spellings (always use these exact spellings when phonetically matched): term1, term2, ..."`

### 4.5 Tab 4: Settings
1. **Gemini API Key Card:**
   - Link: `"Get API Key from Google AI Studio ↗"` (opens `https://aistudio.google.com/app/apikey`).
   - Masked state: When saved, displays green shield `API Key Saved & Active`, masked bullet points `••••••••••••`, and `Replace Key` button.
   - Unsaved state: Password / secure text field, `Paste` button (reads clipboard), and `Save & Verify` button.
   - Verification feedback: Spinner during validation, green checkmark with remote models count upon success, or red error message.
   - Stored securely in `%LOCALAPPDATA%\Svara\settings.json` with **Windows DPAPI** (`ProtectedData.Protect`).
2. **Gemini Model Catalog Card:**
   - Radio list of built-in models with badges and latency descriptions:
     - `gemini-3.8-flash`: *"Fast Multimodal Voice (Recommended) • Ultra-low latency voice-to-structured text"* [Badge: Default]
     - `gemini-2.5-flash`: *"Balanced Multimodal • Great speed and reasoning"* [Badge: Fast]
     - `gemini-2.5-pro`: *"Deep Reasoning • Maximum prompt structuring quality"* [Badge: Complex]
   - Custom Model Toggle: Allows entering custom model IDs or selecting from models fetched dynamically via `https://generativelanguage.googleapis.com/v1beta/models`.
3. **Shortcut & Windows System Integration Card:**
   - Hotkey Selector Pills:
     - `Right Alt` (Recommended for Windows)
     - `Right Ctrl`
     - `Alt + Space`
     - `Ctrl + Space`
   - System Toggles:
     - `Auto-paste structured output into active window (Ctrl+V)` [Default: ON]
     - `Restore previous clipboard contents after auto-pasting` [Default: ON]
     - `Show non-activating floating pill at bottom of screen` [Default: ON]
   - Permissions Status:
     - Microphone Access Status (checks Windows audio capture authorization).

### 4.6 Tab 5: How It Works
- Four educational cards explaining:
  1. *Zero Local LLM Memory or Battery Drain* (multimodal audio streaming).
  2. *Non-Activating Floating Pill* (`WS_EX_NOACTIVATE` window management).
  3. *Active Window Context & Direct Paste* (UI Automation + `SendInput`).
  4. *Instant Per-Card Transform Pills* (Verbatim + on-demand styling).

---

## 5. Non-Activating Floating Status Pill Specification

```
+-------------------------------------------------------------------------+
|  (•) Svara    ||||||||||||||||||||    (✓ Done)    (✕ Cancel)            |
+-------------------------------------------------------------------------+
```

### 5.1 Geometry & Placement
- **Dimensions:** `Width: 320px`, `Height: 60px`.
- **Anchor:** Bottom-center of the active display screen, offset `18px` above the Windows Taskbar visible work area (`SystemParameters.WorkArea`).
- **Screen Resolution Awareness:** Dynamically adjusts coordinates when crossing multi-monitor boundaries or DPI changes (`GetDpiForWindow`).

### 5.2 Window Styling & Chromeless Presentation
- **Window Properties:**
  - `WindowStyle = WindowStyle.None`
  - `AllowsTransparency = true`
  - `Background = Brushes.Transparent`
  - `Topmost = true`
  - `ShowInTaskbar = false`
- **Native Win32 Flags:**
  - `WS_EX_NOACTIVATE (0x08000000)`
  - `WS_EX_TOOLWINDOW (0x00000080)`
  - `WS_EX_TOPMOST (0x00000008)`
  - `WM_MOUSEACTIVATE` returns `MA_NOACTIVATE (3)`.

### 5.3 Visual Design & Animations
- **Capsule Body:**
  - Background: `Color.FromArgb(245, 23, 26, 33)` (Dark charcoal with 96% opacity).
  - Corner Radius: `30px` (Full capsule).
  - Drop Shadow: `BlurRadius = 16`, `Color = Black`, `Opacity = 0.35`, `Direction = 270`, `Depth = 5`.
- **Dynamic Gradient Border (1.5px thickness):**
  - *Listening (PTT / Locked):* Linear gradient from Google Blue (`#4285F4`) to Violet (`#9C51E0`).
  - *Processing:* Pulsing gradient from Blue (`#4285F4`) to Indigo (`#6C5CE7`).
  - *Completed:* Emerald green (`#34A853`) to Mint (`#2ECC71`).
  - *Error:* Red (`#EA4335`) to Amber (`#E67E22`).
- **Live 14-Bar Waveform:**
  - 14 vertical rounded bars (`width = 3px`, `spacing = 2.5px`, `corner = 1.5px`).
  - Height ranges from `4px` to `20px` driven by RMS level at 30 Hz.
  - Fill: Linear gradient from `#73B8FF` to `#FFFFFF`.
- **Action Buttons:**
  - `Done Button`: Checkmark icon (`#73B8FF`). Clicking finishes recording, transitions to processing, and pastes.
  - `Cancel Button`: Close icon (`#C4C7C5`). Clicking cancels recording, deletes audio buffer, and hides pill.

---

## 6. End-to-End Dictation & Injection Pipeline

### 6.1 Step 1: Trigger Detection (Dual-Mode Hotkey UX)
- User presses the configured hotkey (e.g., `Right Alt`).
- `GlobalHotkeyService` captures the low-level `WM_KEYDOWN`:
  - Starts WASAPI audio capture.
  - Queries active window and focused textbox context.
  - Shows floating status pill in `Listening` state.
  - Plays subtle "Start" sound (`Tink`).
- **Timing Threshold (280ms):**
  - **Push-to-Talk Mode:** If held for $\ge 280\text{ms}$ and released, recording stops immediately, audio is submitted, and output is pasted.
  - **Hands-Free Locked Mode:** If tapped and released in $< 280\text{ms}$, recording stays active. The user speaks freely, then taps the hotkey again or clicks `Done` on the pill.
- **Alt Masking:** When `Right Alt` is released, Svara injects an atomic dummy keyup (`VK_NONAME` `0x07`) so the Windows active window menu bar never intercepts focus.

### 6.2 Step 2: Audio Recording & Context Extraction
- **Audio Capture:** Linear PCM, `16000 Hz`, `1 channel (mono)`, `16-bit signed integer`.
- **RMS Sampling:** Calculates root-mean-square amplitude every 33ms:
  $$\text{normalized} = \frac{\text{clamp}(dB, -52.0, -2.0) + 52.0}{50.0}$$
  $$\text{level} = \text{clamp}(\text{normalized}^{1.25} \times \text{jitter}, 0.10, 1.0)$$
- **UI Automation Context Scraping:**
  - Reads active window title, process executable name, and category (e.g., `"Code Editor"`, `"Browser"`, `"Email"`).
  - Fetches highlighted text (up to 1,500 characters) or cursor surrounding text (up to 400 characters).

### 6.3 Step 3: Single-Hop Gemini Multimodal API Call
- Audio data is base64-encoded and sent directly to Gemini with system context:
  ```json
  {
    "contents": [{
      "role": "user",
      "parts": [
        { "inlineData": { "mimeType": "audio/wav", "data": "<base64_wav>" } },
        { "text": "Listen to the attached voice recording.\nIf the recording is completely silent or contains no speech, output only: [SILENT]\nOtherwise, return the exact verbatim transcript first, followed by the separator `===SVARA_SPLIT===`, followed by the final 'Structured Prompt' output following your system instructions:\n<verbatim transcript>\n===SVARA_SPLIT===\n<final output>" }
      ]
    }]
  }
  ```
- Response is split on `===SVARA_SPLIT===`:
  - Part 1: Verbatim transcript (saved to record history for "See original").
  - Part 2: Structured text (injected into target app and saved as active variant).

### 6.4 Step 4: Robust Text Injection (Paste Engine)
1. **Clipboard Snapshot:** Reads existing clipboard text and notes `GetClipboardSequenceNumber()`.
2. **Modifier Clearing:** Queries `GetKeyState` for `VK_SHIFT`, `VK_CONTROL`, `VK_MENU` (Alt), and `VK_LWIN`. If any are down, sends synthetic `KEYEVENTF_KEYUP`.
3. **Target Environment Detection:** Checks target process name:
   - If console/terminal (`cmd.exe`, `powershell.exe`, `wt.exe`, `mintty.exe`): synthesize `Shift + Insert`.
   - Otherwise: synthesize `Ctrl + V`.
4. **Clipboard Injection:** Sets clipboard text via `Clipboard.SetText()`.
5. **Paste Keystroke:** Calls `SendInput` with keydown and keyup for the paste combination.
6. **Clipboard Restoration:** If enabled in settings, waits 150ms for the target application to process the paste message, then restores previous clipboard content.

---

## 7. Complete Svara Windows Class Architecture

```
windows/Svara.Windows/
├── App.xaml / App.xaml.cs                         # Application entry & single-instance mutex
├── Svara.Windows.csproj                           # .NET 8 WPF project file
├── Models/
│   ├── AppModels.cs                               # OutputMode, HotkeyOption, HubTab, DictationRecord
│   ├── GeminiModelInfo.cs                         # Built-in models catalog & metadata
│   └── AppSettings.cs                             # User configuration & DPAPI encrypted key
├── Services/
│   ├── AppState.cs                                # Central MVVM state manager & coordinator
│   ├── AudioCaptureService.cs                     # NAudio WASAPI capture & 30Hz RMS waveform
│   ├── GeminiService.cs                           # Direct Google Gemini REST API client
│   ├── GlobalHotkeyService.cs                     # Low-level WH_KEYBOARD_LL hook & Alt masking
│   ├── UIAutomationService.cs                     # CUIAutomation context & caret scraper
│   └── PasteEngine.cs                             # Win32 SendInput, sequence check, clipboard restore
├── Views/
│   ├── HubWindow.xaml / HubWindow.xaml.cs         # Full 5-Tab Google AI Edge Eloquent Window
│   ├── StatusPillOverlayWindow.xaml / .cs         # Non-activating floating pill with dynamic border
│   └── Controls/
│       ├── EloquentSparkleLogo.xaml / .cs         # 4-color Google AI Edge vector sparkle
│       ├── EloquentHistoryCard.xaml / .cs         # Date card with 6 variant pills & "See original"
│       └── LiveWaveformControl.xaml / .cs         # 14 animated audio level bars
```

---

## 8. Migration Plan & Milestones

| Phase | Milestone Objective | Deliverables | Verification Criteria |
|---|---|---|---|
| **Phase 1** | **Win32 Core & Hotkey Stabilization** | Upgrade `GlobalHotkeyService.cs` with Alt-masking, dual-mode timing (280ms), and Escape cancel. Integrate `PasteEngine.cs` with modifier clearing and terminal `Shift+Insert`. | Pressing Right-Alt records voice without triggering application menus. Text pastes reliably in Notepad, Chrome, and Windows Terminal. |
| **Phase 2** | **Floating Status Pill Overhaul** | Rebuild `StatusPillOverlayWindow.xaml` to 320x60 capsule, dual-color gradient border, live 14-bar RMS waveform, and non-activating mouse capture. | Pill never steals window focus; live bars animate during speech; Done and Cancel buttons respond smoothly. |
| **Phase 3** | **Eloquent Hub UI (Tabs 1 & 2)** | Implement complete 5-tab Eloquent shell: sidebar, Sparkle logo, 24px canvas, full History tab with date grouping, search bar, mode variant pills, and Voice Studio. | History displays cards with per-card mode pills; clicking "Polish" or "Key points" switches or generates variants on the fly. |
| **Phase 4** | **Eloquent Hub UI (Tabs 3, 4 & 5)** | Implement Dictionaries tab (word list + add), Settings tab (DPAPI API key masking, model catalog, hotkey picker), and How It Works tab. | API key can be pasted, verified against Gemini, and masked with DPAPI; dictionary words persist and enrich Gemini system prompt. |
| **Phase 5** | **Packaging & Verification** | Release build, self-contained single-file publish, installer script, and end-to-end smoke test. | Clean launch on fresh Windows installation without external dependencies. |

---

## 9. Alignment & Open Technical Questions for User

1. **Framework Confirmation:** The PRD specifies a pure **.NET 8 WPF** architecture for Svara Windows. This eliminates all Electron overhead (saving 300+ MB of disk and 300+ MB of RAM) while providing hardware-accelerated vector rendering for the Eloquent UI. Does this align with your vision?
2. **Push-to-Talk Default Key:** On macOS, the default hotkey is `Right Option`. On Windows, the closest physical analog is `Right Alt` (AltGr). With our reverse-engineered `WindowsShortcutMaskingV2` algorithm, `Right Alt` operates cleanly without popping up the Windows menu bar. Do you prefer `Right Alt` or `Alt + Space` as the default?
3. **Installer Format:** Would you like a single standalone `.exe` (portable) or an MSI / InnoSetup installer that places desktop shortcuts and auto-starts on login?
