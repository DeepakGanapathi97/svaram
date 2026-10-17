<div align="center">

<img src="assets/icons/svara-icon-1024.png" alt="Svara Logo" width="112" height="112" />

# Svara

**Native Cross-Platform Voice-to-Text & Structured Prompt Engine**  
*Hold one key in any app, speak naturally, and release to auto-paste clean text or structured engineering prompts.*

[![Platform](https://img.shields.io/badge/Platform-macOS%20%7C%20Windows%20%7C%20Android-18181B?style=flat-square)](#architecture--directory-structure)
[![macOS](https://img.shields.io/badge/macOS-14.0%2B%20(Swift%206)-0D0E11?style=flat-square&logo=apple&logoColor=white)](#macos-quickstart)
[![Windows](https://img.shields.io/badge/Windows-10%2F11%20(.NET%208%20WPF)-0078D4?style=flat-square&logo=windows&logoColor=white)](#windows-quickstart)
[![Gemini API](https://img.shields.io/badge/Powered%20by-Gemini%203.5%20Transcribe-F59E0B?style=flat-square&logo=googlegemini&logoColor=white)](#key-features)
[![License: MIT](https://img.shields.io/badge/License-MIT-15803D?style=flat-square)](LICENSE)

[Overview](#overview) • [Key Features](#key-features) • [Architecture](#architecture--directory-structure) • [Prerequisites](#prerequisites) • [Quickstart](#quickstart--installation) • [Usage](#usage) • [Contributing](#contributing)

</div>

---

## Overview

**Svara** is an open-source, lightweight, native desktop and mobile voice workflow assistant powered directly by your own **Google Gemini API key** (BYOK — no account, no subscription, and no local LLM memory overhead).

Inspired by the clean light-mode workspace of **Google AI Edge Eloquent** and the system-level OS integration of **Wispr Flow**, Svara captures 16 kHz mono PCM audio from your microphone, reads the active window context, transforms your speech using **Gemini 3.5 Transcribe** (or Gemini 3.8 Flash / Pro), and injects the formatted text directly into whichever editor, terminal, browser, or chat window you are typing in.

---

## Key Features

- **Zero-Focus-Steal Floating Pill**: Uses a non-activating system overlay (`NSPanel` with `_setPreventsActivation:YES` on macOS; `WS_EX_NOACTIVATE | WS_EX_TOPMOST` on Windows) that appears only while recording or processing and never steals keyboard focus from your active app.
- **Direct Active-Window Auto-Paste**: Reads the focused UI element via Accessibility / UI Automation (`AXUIElement` on macOS, `CUIAutomation8` on Windows), waits for physical modifier release, and injects keystrokes (`⌘V` / `Ctrl+V` / `Shift+Insert` for terminals) directly at your cursor.
- **6 Instant Writing & Prompt Modes**: Switch between **Structured Prompt**, **Polish**, **Key Points**, **Formal**, **Short**, and **Long** with a single click—either as your default dictation mode or retroactively on any card in History.
- **Customizable Prompt Structuring**: Choose from 5 built-in prompt presets (**Standard Spec**, **Direct & Concise**, **Role • Task • Constraints**, **Full Engineering Spec**, or **Custom Template**) or edit the underlying system instruction directly in Settings.
- **Gemini 3.5 Transcribe Prioritized**: Pre-configured with **Gemini 3.5 Transcribe** (`gemini-3.5-transcribe`) as the top recommended model for low-latency voice transcription and prompt structuring, alongside Gemini 3.8 Flash, Pro, and custom model IDs.
- **Personal Dictionary**: Teach Svara custom names, project codenames, frameworks, and acronyms so they are spelled accurately every time you speak.
- **Automatic History Expiration**: Configure automatic background cleanup (**30 Days**, **7 Days**, **24 Hours**, or **1 Hour**) so expired recordings are purged automatically every 60 seconds to keep local storage light.
- **Secure API Key Masking**: Your Gemini API key is verified against the live API, stored locally on your machine, and permanently masked (`••••••••••••`) in the UI once saved.

---

## Technical Stack & Engineering Highlights

| Domain | macOS Implementation (`macos/`) | Windows Implementation (`windows/`) | Android Target (`android/`) |
| :--- | :--- | :--- | :--- |
| **UI Framework** | Swift 6, SwiftUI + AppKit | C# 12, .NET 8 WPF (`net8.0-windows`) | Kotlin, Jetpack Compose IME |
| **Floating Overlay** | `NSPanel` (`.nonactivatingPanel`, `_setPreventsActivation`) | Win32 `WS_EX_NOACTIVATE \| WS_EX_TOOLWINDOW` + `MA_NOACTIVATE` | `InputMethodService` + Overlay |
| **Global Hotkeys** | `NSEvent` Global/Local Monitors (`flagsChanged` / `keyDown`) | `user32.dll!SetWindowsHookEx(WH_KEYBOARD_LL)` | Hardware / IME Voice Key |
| **Audio Pipeline** | `AVAudioEngine` → 16 kHz 16-bit Mono PCM WAV + RMS meter | `NAudio.Wasapi` (`WaveInEvent`) → 16 kHz Mono PCM WAV | `AudioRecord` 16 kHz PCM |
| **Context & Paste** | `AXUIElement` + 4-Event `CGEvent` (`0x37` / `0x09`) to `.cghidEventTap` | `CUIAutomation8` + `user32.dll!SendInput` (`Ctrl+V` / `Shift+Insert`) | `AccessibilityService` + `InputConnection` |

---

## Architecture & Directory Structure

### Voice-to-Paste Execution Pipeline

```mermaid
flowchart LR
    A["Hold Shortcut Key\n(Right ⌥ / Right Alt)"] --> B["Capture Active App Context\n(AXUIElement / UIAutomation)"]
    B --> C["Record 16 kHz Mono WAV\n(AVAudioEngine / WASAPI)"]
    C --> D["Multimodal Gemini API\n(Gemini 3.5 Transcribe + Dictionary)"]
    D --> E["Direct Cursor Injection\n(CGEvent ⌘V / SendInput Ctrl+V)"]
    E --> F["Save to Auto-Expiring\nLocal History"]
```

### Repository Directory Tree

```text
svara/
├── README.md                                     # Project documentation, quickstart & architecture guide
├── LICENSE                                       # MIT open-source license
├── CONTRIBUTING.md                               # Contributor workflow & platform guidelines
├── .gitignore                                    # Cross-platform build & local state exclusions
├── Package.swift                                 # Root Swift Package manifest (targets macos/Sources/Svara)
├── build_app.sh                                  # One-command macOS release build, bundle & TCC signing script
├── assets/                                       # Shared cross-platform brand & icon assets
│   └── icons/
│       ├── svara-icon.svg                        # Master vector icon specification
│       ├── svara-icon-1024.png                   # 1024×1024 master preview PNG
│       ├── macos/
│       │   └── AppIcon.icns                      # Compiled macOS Retina icon bundle
│       ├── windows/
│       │   └── Svara.ico                         # Multi-resolution Windows icon (16–256px)
│       └── android/
│           └── playstore-icon-512.png            # 512×512 Android store icon
├── macos/                                        # Native macOS Application (Swift 6, SwiftUI + AppKit)
│   ├── README.md                                 # macOS TCC code-signing & debugging notes
│   ├── Info.plist                                # Bundle metadata & microphone/accessibility usage strings
│   ├── Svara.entitlements                        # Audio input & Apple Events entitlements
│   └── Sources/
│       └── Svara/
│           ├── SvaraApp.swift                    # App delegate, menu bar item & window controller
│           ├── Models/
│           │   └── AppModels.swift               # Modes, prompt presets, hotkeys & retention models
│           ├── Services/
│           │   ├── AppState.swift                # Central observable state, settings & retention timer
│           │   ├── AudioCaptureService.swift     # AVAudioEngine 16 kHz mono WAV capture + RMS metering
│           │   ├── AccessibilityBridge.swift     # AXUIElement context reader & 4-event CGEvent ⌘V paste
│           │   ├── GlobalHotkeyService.swift     # Global Push-to-Talk, double-tap lock & Esc cancel
│           │   └── GeminiService.swift           # Multimodal Gemini API client
│           └── Views/
│               ├── HubWindowView.swift           # 5-tab main desktop window (Record, History, Dictionary, Settings, Guide)
│               └── StatusPillWindow.swift        # Non-activating floating NSPanel overlay
├── windows/                                      # Native Windows Application (.NET 8 WPF + Win32 + WASAPI)
│   ├── build_windows.ps1                         # Single-file self-contained win-x64 publish script
│   └── Svara.Windows/
│       ├── Svara.Windows.csproj                  # .NET 8 project (NAudio.Wasapi + UIAutomationClient)
│       ├── app.manifest                          # PerMonitorV2 DPI & UAC execution level manifest
│       ├── App.xaml                              # WPF application resources
│       ├── App.xaml.cs                           # Application startup & global hook lifecycle
│       ├── Assets/
│       │   └── Svara.ico                         # Embedded Windows window & taskbar icon
│       ├── Models/
│       │   └── SvaraModels.cs                    # Modes, prompt presets, hotkeys & retention models
│       ├── Services/
│       │   ├── AppState.cs                       # State management, %LOCALAPPDATA% persistence & retention sweep
│       │   ├── WasapiAudioCaptureService.cs      # 16 kHz mono WAV recorder + RMS waveform publisher
│       │   ├── UIAutomationBridge.cs             # CUIAutomation8 context reader + SendInput Ctrl+V / Shift+Insert
│       │   ├── Win32KeyboardHookService.cs       # Low-level WH_KEYBOARD_LL global hotkey hook
│       │   └── GeminiService.cs                  # Multimodal Gemini API client
│       └── Views/
│           ├── HubMainWindow.xaml                # 5-tab main desktop window UI (XAML)
│           ├── HubMainWindow.xaml.cs             # Main window interaction logic
│           ├── StatusPillOverlayWindow.xaml      # Non-activating floating status pill UI (XAML)
│           └── StatusPillOverlayWindow.xaml.cs   # Win32 WS_EX_NOACTIVATE overlay interop
├── android/                                      # Android Platform Target (IME + Accessibility Service)
│   ├── README.md                                 # Android InputMethodService & AccessibilityService spec
│   └── res/                                      # Adaptive launcher mipmap resources (mdpi–xxxhdpi)
├── scripts/                                      # Build & asset automation scripts
│   └── generate_icons.swift                      # Deterministic CoreGraphics cross-platform icon generator
└── docs/                                         # Deep-dive systems & architecture documentation
    ├── architecture-macos.md                     # macOS NSPanel, TCC & CGEvent direct-paste internals
    └── architecture-windows.md                   # Windows WH_KEYBOARD_LL, UIAutomation & SendInput internals
```

---

## Prerequisites

### 1. Google Gemini API Key (All Platforms)
- Generate a free or paid API key from [Google AI Studio](https://aistudio.google.com/app/apikey).
- No third-party account or backend server is required; Svara communicates directly with `https://generativelanguage.googleapis.com`.

### 2. Platform Toolchains
- **macOS**:
  - **OS**: macOS 14.0 (Sonoma) or later (Apple Silicon `arm64` or Intel `x86_64`).
  - **Compiler**: Xcode 15.4+ **or** Xcode Command Line Tools (`xcode-select --install`, Swift 5.10 / 6.0+).
- **Windows**:
  - **OS**: Windows 10 (19041+) or Windows 11 (`x64` or `ARM64`).
  - **SDK**: [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (`net8.0-windows`).

---

## Quickstart & Installation

### 1. Clone the Repository

```bash
git clone https://github.com/DeepakGanapathi97/svara.git
cd svara
```

### 2. macOS Quickstart

Run the included build script to compile the release binary, package the `.icns` icon and `Info.plist`, install the canonical bundle to `/Applications/Svara.app`, and sign it with a stable TCC designated requirement:

```bash
chmod +x build_app.sh
./build_app.sh
open -a /Applications/Svara.app
```

**First-Run macOS Permissions:**
1. Open **Svara → Settings**, paste your **Gemini API Key**, and click **Save & Verify**.
2. Grant **Microphone** access when prompted on your first recording.
3. To enable automatic pasting into other apps, open **System Settings → Privacy & Security → Accessibility** and toggle on **Svara** (`/Applications/Svara.app`).
   > **Note on Rebuilds:** `build_app.sh` signs `/Applications/Svara.app` with `designated => identifier "com.deepakganapathi.svara"`, ensuring macOS retains your Accessibility permission across local code changes and rebuilds.

### 3. Windows Quickstart

Open PowerShell and run the Windows build script to compile and publish a self-contained single-file executable (`windows/dist/Svara.exe`):

```powershell
cd windows
.\build_windows.ps1
.\dist\Svara.exe
```

Or run directly during development with the .NET CLI:

```powershell
dotnet run --project windows\Svara.Windows\Svara.Windows.csproj -c Release
```

---

## Usage

### Global Voice Dictation & Direct Paste
1. Click into **any text box** in any application (VS Code, Cursor, Chrome, Slack, Notion, Terminal, Word, etc.).
2. **Push-to-Talk**: Hold down your configured shortcut key (**Right Option `⌥`** on macOS; **Right Alt** on Windows) and speak naturally.
3. **Hands-Free Lock**: Double-tap your shortcut key to lock recording on for longer thoughts; press the shortcut key again (or click **✓** on the floating pill) when finished, or press **Esc** (or click **✕**) to cancel.
4. Release the key—Svara formats your speech using your active mode and pastes the result directly at your cursor.

### Workspace Sections
- **Record**: View and copy your most recent recording immediately, switch between output styles (**Polish**, **Structured Prompt**, **Key Points**, **Formal**, **Short**, **Long**) with one click, or type rough notes to structure them.
- **History**: Search past recordings, toggle **"See original"** to compare your raw speech against the structured output, re-run any recording through a different mode, or delete individual items.
- **Dictionaries**: Add custom names, product terms, and abbreviations so Gemini spells them accurately every time.
- **Settings**:
  - **API Key**: Save and verify your Gemini API key (automatically masked once saved).
  - **Model Selection**: Choose **Gemini 3.5 Transcribe (Recommended)**, Gemini 3.8 Flash, Gemini 3.8 Pro, or a custom model ID.
  - **Prompt Structuring**: Select your default output mode, pick a structured prompt preset, or customize the system instruction template.
  - **History Auto-Cleanup**: Set your automatic expiration timeline (**30 Days**, **7 Days**, **24 Hours**, or **1 Hour**).
- **How It Works**: Built-in, non-technical quick reference guide for everyday users.

---

## Contributing

Contributions are welcome! Please read [CONTRIBUTING.md](CONTRIBUTING.md) before submitting a pull request.

1. Fork the repository and create your branch (`git checkout -b feat/amazing-feature`).
2. Test your changes locally (`./build_app.sh` on macOS or `.\windows\build_windows.ps1` on Windows).
3. Commit using Conventional Commits (`git commit -m "feat: add amazing feature"`).
4. Push to your fork and open a Pull Request.

---

## License

Distributed under the **MIT License**. See [LICENSE](LICENSE) for full details.
