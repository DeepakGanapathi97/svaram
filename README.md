# Svara — Cross-Platform Voice-to-Structured-Prompt Assistant (macOS, Windows, Android)

**Svara** is a fast, native, zero-local-LLM voice dictation and prompt-structuring assistant powered by your own **Google Gemini API key** (no account, no login, no subscription). It combines **Google AI Edge Eloquent's** clean light-mode UI (`#F4F4EE`) and one-click style transforms (`Structured Prompt`, `Polish`, `Key points`, `Formal`, `Short`, `Long`) with **Wispr Flow's** non-activating floating overlay and active-window direct paste architecture.

---

## 1. Repository Structure & Module Separation

```text
svara/
├── README.md                                  # Multi-platform architecture, build & debug guide
├── Package.swift                              # Swift 6.0 Package manifest for macOS (arm64 / x86_64)
├── Info.plist                                 # macOS app bundle metadata & TCC privacy descriptions
├── AppIcon.icns                               # Svara custom app icon
├── build_app.sh                               # Builds & signs canonical /Applications/Svara.app
├── Sources/Svara/                             # macOS SwiftUI + AppKit source tree
│   ├── SvaraApp.swift                         # NSApplicationDelegate, MainMenu (⌘V/⌘C), StatusBar, Hub window
│   ├── Models/Models.swift                    # OutputMode, HotkeyOption, DictationRecord, ActiveAppContext
│   ├── Services/
│   │   ├── AppState.swift                     # Central @MainActor ObservableObject state & persistence
│   │   ├── AudioCaptureService.swift          # AVAudioEngine 16 kHz mono PCM WAV capture + RMS metering
│   │   ├── AccessibilityBridge.swift          # AXUIElement context reader, refocusing & 4-event CGEvent ⌘V paste
│   │   ├── GlobalHotkeyService.swift          # Global/local NSEvent.addGlobalMonitorForEvents Push-to-Talk
│   │   └── GeminiService.swift                # Multimodal Gemini API client (audio/wav + context -> JSON)
│   └── Views/
│       ├── HubWindowView.swift                # Google AI Edge Eloquent 5-tab main window UI
│       └── StatusPillWindow.swift             # Non-activating NSPanel (_setPreventsActivation:YES) floating pill
├── macos/                                     # macOS platform directory (links to root Swift package & build script)
│   └── README.md                              # macOS build, TCC signing & debugging instructions
├── windows/                                   # Windows (.NET 8 WPF + Win32 P/Invoke + UIAutomation + NAudio)
│   ├── build_windows.ps1                      # Publishes single-file self-contained Svara.exe (win-x64)
│   └── Svara.Windows/
│       ├── Svara.Windows.csproj               # .NET 8 (net8.0-windows) project with NAudio.Wasapi & UIAutomationClient
│       ├── app.manifest                       # PerMonitorV2 DPI & execution level manifest
│       ├── App.xaml / App.xaml.cs             # Windows application lifecycle & global hook startup
│       ├── Models/SvaraModels.cs              # Shared modes, hotkeys, and dictation record models
│       ├── Services/
│       │   ├── AppState.cs                    # State management, %LOCALAPPDATA%\Svara persistence
│       │   ├── Win32KeyboardHookService.cs    # SetWindowsHookEx(WH_KEYBOARD_LL) global Push-to-Talk hook
│       │   ├── UIAutomationBridge.cs          # CUIAutomation8 context reader + SendInput(Ctrl+V / Shift+Insert)
│       │   ├── WasapiAudioCaptureService.cs   # 16 kHz mono WAV recorder + RMS waveform publisher
│       │   └── GeminiService.cs               # Multimodal Gemini API client for Windows
│       └── Views/
│           ├── HubMainWindow.xaml / .cs       # Google AI Edge Eloquent UI for Windows
│           └── StatusPillOverlayWindow.xaml / .cs # Win32 WS_EX_NOACTIVATE | WS_EX_TOPMOST floating pill
├── android/                                   # Android platform workspace (prepared for Wispr Flow APK port)
│   └── README.md                              # Android InputMethodService + AccessibilityService architecture spec
└── docs/                                      # Reverse-engineering & architecture documentation
    ├── wispr_flow_macos_reverse_engineering_report.md
    └── wispr_flow_windows_reverse_engineering_report.md
```

---

## 2. Platform Architecture Overview

### 2.1 macOS (`/macos` & `/Sources/Svara`)
- **Non-Activating Floating Pill ([`StatusPillWindow.swift`](Sources/Svara/Views/StatusPillWindow.swift))**:
  - Uses `NSPanel` with `.nonactivatingPanel`, `.canJoinAllSpaces`, `.fullScreenAuxiliary`, `level = .screenSaver`, and private Objective-C selector `_setPreventsActivation:true` (`ev_954d4bae878532770019b1d4a79dd9b8b38424d58df02527e93fd6c3bf44888e`).
  - Hidden (`orderOut(nil)`) when idle; appears only during active voice capture/processing, displays strictly **`"Svara"`**, and includes **Done (`✓`)** and **Close (`✕`)** buttons.
- **Direct Paste & Active Context ([`AccessibilityBridge.swift`](Sources/Svara/Services/AccessibilityBridge.swift))**:
  - Reads the active application (`NSWorkspace.shared.frontmostApplication`) and focused `AXUIElement` (`kAXFocusedUIElementAttribute`, `kAXSelectedTextAttribute`, `kAXValueAttribute`).
  - Saves `savedFocusedElement` at dictation start and refocuses it prior to pasting if focus drifted.
  - Waits for physical `Option` (`⌥`) key release, clears any lingering `Option` key state on a private `CGEventSource(stateID: .privateState)`, and posts the 4-event `⌘V` sequence (`cmdDown 0x37` → `vDown 0x09` → `vUp 0x09` → `cmdUp 0x37`) to `.cghidEventTap`.
  - **TCC Signing Stability**: [`build_app.sh`](build_app.sh) installs a single canonical `/Applications/Svara.app` bundle signed with an explicit designated requirement (`-r='designated => identifier "com.deepakganapathi.svara"'`) so macOS TCC (`TCC.db`) authorizes the bundle identifier rather than a per-build `cdhash`.

### 2.2 Windows (`/windows/Svara.Windows`)
Modeled directly on our REA reverse-engineering of `wispr-flow-1-5-55.exe` and `Wispr Flow Helper.exe` ([`docs/wispr_flow_windows_reverse_engineering_report.md`](docs/wispr_flow_windows_reverse_engineering_report.md)):
- **Global Hotkey Hook ([`Win32KeyboardHookService.cs`](windows/Svara.Windows/Services/Win32KeyboardHookService.cs))**:
  - Uses `user32.dll!SetWindowsHookEx(WH_KEYBOARD_LL)` to intercept Push-to-Talk (`Right Alt`, `Left Alt`, `Right Ctrl`, `Ctrl+Space`), double-tap lock, and `Esc` cancel while ignoring synthetic `LLKHF_INJECTED` events.
- **Non-Activating Floating Pill ([`StatusPillOverlayWindow.xaml.cs`](windows/Svara.Windows/Views/StatusPillOverlayWindow.xaml.cs))**:
  - Applies `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST` via `SetWindowLongPtr` and intercepts `WM_MOUSEACTIVATE` returning `MA_NOACTIVATE (3)` so clicking `✓` or `✕` never steals focus from the active Windows editor.
- **UI Automation & `SendInput` Paste ([`UIAutomationBridge.cs`](windows/Svara.Windows/Services/UIAutomationBridge.cs))**:
  - Extracts focused element context via `Interop.UIAutomationClient` (`CUIAutomation8`), skips password fields (`CurrentIsPassword`), verifies clipboard writes via `GetClipboardSequenceNumber()`, clears held `Alt` modifiers, refocuses the saved `IUIAutomationElement`, and dispatches atomic `Ctrl+V` (or `Shift+Insert` for terminals) via `user32.dll!SendInput`.

---

## 3. Setup, Build & Debug Instructions (For Developers & Autonomous Coding Agents)

### macOS Build & Run
```bash
# Build Release binary, package /Applications/Svara.app, sign with stable TCC requirement, and launch:
./build_app.sh
open /Applications/Svara.app
```
- **Compiler Note for Coding Agents on macOS**: When building with `/Library/Developer/CommandLineTools` (Swift 6.4 without full Xcode.app), do **not** use `@State` macros inside SwiftUI views (`libSwiftUIMacros` is not bundled in CommandLineTools). Store view state on `@ObservedObject var appState: AppState`.
- **Verifying macOS Accessibility Trust**:
  ```bash
  codesign -dv -r- /Applications/Svara.app
  # Must show: designated => identifier "com.deepakganapathi.svara"
  ```

### Windows Build & Run (Windows 10/11 x64 with .NET 8 SDK)
```powershell
cd windows
.\build_windows.ps1
.\dist\Svara.exe
```
