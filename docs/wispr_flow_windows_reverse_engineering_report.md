# Wispr Flow for Windows (`wispr-flow-1-5-55.exe`) — Reverse Engineering & Architecture Report

## 1. Artifact Identity & Multi-Stage Unpacking Chain (REA Evidence)

| Stage | Artifact | Size (Bytes) | Format / Arch | SHA-256 | REA Evidence ID |
|---|---|---|---|---|---|
| **Stage 0: Installer** | `/Users/deepakganapathi/Downloads/wispr-flow-1-5-55.exe` | `330,688,631` | PE32 (`i386` Squirrel Setup Stub) | `5cff5da3b5a8a9ec3d6129c2a7158abbb521b1cda398f8f80189ab9d9d8d3310` | `ev_0c1d11958aa99221465d192e5360ee73722f7d71d3aa6c99c01c3bdda39fc136` |
| **Stage 1: Embedded Resource** | `RESOURCE_TYPE_DATA` (`id: 131`, offset `170128`) | `330,518,503` | ZIP Archive (`Setup.exe` + `.nupkg`) | `106d0a6d6a6f75358d58b276ace8ec3e9dc7d5cac7b141e40dc34560502fc813` | `ev_97065329550fae7a01596f35e56dd13b22f8b31ca2e82b03d2ea410d82d8eea1`, `ev_94b42b631cd860ee88f6c5e959b6cbb9e67e9f1561509bd0d9c0101e48a07216` |
| **Stage 2: NuGet Package** | `WisprFlow-1.5.55-full.nupkg` | `328,211,020` | NuGet / ZIP Package | `d1f987cddcfdb89fdbd18c877cafb8cf12e758364f82173db247f0e3fc83307a` | `ev_90753968c22a876b163e12e8fe85b7df6db8c279a59854a0d2fee93d24270e34`, `ev_601aca0398e9529556c7f3877213cb7498656b87a8bb19f091e375a9319b43e2` |
| **Stage 3A: Electron Host** | `lib/net45/Wispr Flow.exe` | `211,234,168` | PE32+ (`x86_64`, Electron 34) | `e78585b7173fc80586771a3b19a9c121bb5c8b97260a5bee0344ab749f159379` | `ev_77eb0c1252391843a31ce2ec813ea49bb4773228dd298a1b21cf17e6ad203ecc` |
| **Stage 3B: Native Helper Host** | `lib/net45/resources/Release/Wispr Flow Helper.exe` | `48,257,632` | PE32+ (`x86_64`, .NET 8 Single-File Bundle) | `062ea0e28681e5aaff9b12020ad4257653b6f0459bc87ca86ce3a92d97eeffff` | `ev_516d34bce1a5d8bb78a05943f701456089638b7634f2732d0fe97c9a4e80f057`, `ev_0a8cbf8c22f1dfcbd741da32b8440750b44251c645954514a46d6ddf3c0cf7a2` |
| **Stage 3C: Helper Managed Core** | `Wispr Flow Helper.dll` (carved at offset `0xB3F000`, size `0x40000`) | `262,144` | .NET 8 (`net8.0`) Managed Assembly | `6951426e17acbe61d621b064b28e302b71a285327a4538ca087f937153682699` | `ev_1a8065712ac3440b5ffbc9e41bb7d13003b403e61963b47f6824b00d4f4f12c9`, `ev_644c4ac4611212e731ff196cebcbae5d2090f476db37a48b70ec04e33c3a58f5`, `ev_c43e647af944ddbb16a3b120703c61df3e1041a0e178be986d7d0322f14d9d80` |
| **Stage 3D: Electron App Bundle** | `lib/net45/resources/app.asar` | `118,090,898` | Electron ASAR Archive | `7224697e301e640eec297543da342528a6b9205e6fdf77553453642012988cbd` | `ev_4c23824b2831e9ae10c3f72183efbd8cae52b8866bb060192902bb14ff6ed4c5` |
| **Stage 3E: Headset Connector** | `jabra-device-connector.exe` | `111,560` | .NET Framework 4.8 Assembly | `c1498b31659c0371158a9a7aa38a79dde38992da2c934014396013bfb7200ace` | `ev_7aafff042fb526dfa8a53147ced80947f6b15b8808d880442423a4ad0bcc4097` |

---

## 2. Two-Process Windows Runtime Architecture

Just as Wispr Flow on macOS pairs an Electron shell (`Flow.app`) with a native Swift companion (`Flow Helper.app`), Wispr Flow on Windows splits execution across two processes communicating over newline-delimited JSON stdio (`IPCClient.SetupStdinReader` / `WriteMessage`):

```mermaid
flowchart LR
    subgraph Electron["Wispr Flow.exe (Electron 34 Main + Renderer)"]
        MainJS[".webpack/main/index.js"]
        HubUI["hub/index.js (Main Hub Window)"]
        StatusUI["status/index.js (Non-Activating Status Pill)"]
        OverlayUI["overlay/index.js (Screen-Saver Topmost Overlay)"]
    end

    subgraph Helper["Wispr Flow Helper.exe (.NET 8 Single-File Native Helper)"]
        IPC["IPCClient (stdin/stdout JSON RPC)"]
        KB["KeyboardService (SetWindowsHookEx WH_KEYBOARD_LL)"]
        UIA["AXContext / Textbox (Interop.UIAutomationClient)"]
        Clip["DelayedClipboardManager + Win32Clipboard"]
        Sim["SimulateKeyboardInput (SendInput Ctrl+V / Shift+Insert)"]
        Audio["VolumeManager (NAudio.Wasapi)"]
    end

    MainJS <-->|"JSON over stdio"| IPC
    KB -->|"KeypressEvent"| IPC
    UIA -->|"TextboxInfo / CursorContextUpdate"| IPC
    IPC -->|"PasteText / SimulateKeyPress"| Clip
    Clip --> Sim
```

---

## 3. Subsystem Deep Dive (Proven by REA Managed Metadata & P/Invoke Tables)

### 3.1 Global Hotkey Listening (`WisprFlowHelper.Keyboard.KeyboardService`)
- **Evidence**: `ev_644c4ac4611212e731ff196cebcbae5d2090f476db37a48b70ec04e33c3a58f5`, `ev_c43e647af944ddbb16a3b120703c61df3e1041a0e178be986d7d0322f14d9d80`
- **P/Invoke Imports**:
  - `user32.dll!SetWindowsHookEx` (`token: 0x0600040c`, `0x0600040d`)
  - `user32.dll!UnhookWindowsHookEx` (`token: 0x0600040e`)
  - `user32.dll!CallNextHookEx` (`token: 0x0600040f`)
  - `user32.dll!GetKeyState` (`token: 0x06000411`)
  - `user32.dll!GetMessageW` / `TranslateMessage` / `DispatchMessageW` (`0x06000412`–`0x06000414`)
- **Mechanism**:
  - Spawns a dedicated Win32 message-pump thread calling `SetWindowsHookEx(WH_KEYBOARD_LL, HookCallback, hMod, 0)` and `SetWindowsHookEx(WH_MOUSE_LL, MouseHookCallback, hMod, 0)`.
  - Tracks pressed keys in `curKeysDown`, detects stale keys via `RemoveStaleKeys()`, and suppresses single-key shortcuts or sends a masking key (`MaskKey` / `SendMaskingSequence`) so pressing `Win` or `Alt` as a Push-to-Talk key does not pop open the Windows Start Menu or application menu bar!

### 3.2 Non-Activating Floating Pill Overlay (`.webpack/main/index.js` + `status/index.js`)
- **Evidence**: `ev_4c23824b2831e9ae10c3f72183efbd8cae52b8866bb060192902bb14ff6ed4c5`
- **Mechanism**:
  - In `.webpack/main/index.js`, the floating status window (`statusWindow`) and screen overlay (`overlay`) are configured with:
    - `statusWindow.setAlwaysOnTop(true, "screen-saver")`
    - `statusWindow.showInactive()` (which maps to Win32 `ShowWindow(hwnd, SW_SHOWNOACTIVATE)` + `WS_EX_NOACTIVATE`)
    - `overlay.setIgnoreMouseEvents(true, { forward: true })`
  - This guarantees the floating pill renders above full-screen and regular windows without ever stealing keyboard focus from the target text editor.

### 3.3 Active Window & Textbox Context Scraping (`WisprFlowHelper.AXContext.*`)
- **Evidence**: `ev_1a8065712ac3440b5ffbc9e41bb7d13003b403e61963b47f6824b00d4f4f12c9`, `ev_644c4ac4611212e731ff196cebcbae5d2090f476db37a48b70ec04e33c3a58f5`
- **Dependencies & P/Invoke Imports**:
  - `Interop.UIAutomationClient 10.0.19041.0` (`CUIAutomation8`, `IUIAutomationElement`)
  - `user32.dll!SetWinEventHook` (`token: 0x06000427`) & `UnhookWinEvent` (`token: 0x06000428`) in `AppChangeMonitor`
  - `user32.dll!GetForegroundWindow` (`token: 0x0600042e`), `GetWindowThreadProcessId` (`token: 0x0600042f`)
- **Mechanism**:
  - `FocusChangeDetector` and `AXContext` query the focused UI element via `CUIAutomation8`.
  - `TextboxContents.IsSensitiveElement` skips password fields (`"Focused element is a password field, returning empty textbox info"`).
  - `AXContext.GetClosestTextFromFocusedTextbox` extracts the text around the caret and injects the marker `" <USER INSERTING TEXT HERE>"` so the LLM knows the exact cursor position.
  - `Refocusing.UpdateDictationStartFocusedElementInfo` saves the focused `IUIAutomationElement` when dictation begins; if focus drifts before paste, `AttemptRefocusDictationStartTextbox` restores focus to the original textbox (`"Attempting to refocus original textbox (started in InTextbox, ended in NotInTextbox)"`).

### 3.4 Direct Text Injection, Delayed Clipboard & 4 Paste Failure Mitigations (`WisprFlowHelper.Textbox` & `SimulateKeyboardInput`)
- **Evidence**: `ev_644c4ac4611212e731ff196cebcbae5d2090f476db37a48b70ec04e33c3a58f5`, `ev_c43e647af944ddbb16a3b120703c61df3e1041a0e178be986d7d0322f14d9d80`
- **P/Invoke Imports**:
  - `user32.dll!SendInput` (`token: 0x06000344`)
  - `user32.dll!OpenClipboard` (`0x06000395`), `EmptyClipboard` (`0x06000397`), `SetClipboardData` (`0x06000399`), `GetClipboardSequenceNumber` (`0x060003b0`)
  - `user32.dll!CreateWindowExW` (`0x0600037f`) in `WisprFlowHelper.Win32.MessageOnlyWindow`
- **How Wispr Flow Guarantees Reliable Paste on Windows**:
  1. **`[PasteFailureCause] 1` — Clipboard Write Verification**:
     - Checks `GetClipboardSequenceNumber()` before and after writing to the clipboard (`"[paste board debug] Clipboard write failed verification (seq unchanged)"`) and retries `OpenClipboard` (`OpenClipboardWithRetry`) if another app temporarily locks the clipboard.
  2. **`[PasteFailureCause] 2` — Held Modifier Keys During Paste**:
     - Checks `GetKeyState` (`getDownModifierKeys`) before calling `SendInput`. If a modifier key (like `Alt` or `Win`) is still held down when dictation stops, it sends an atomic key-up masking sequence (`SendMaskingSequence`) so `Ctrl+V` is never misinterpreted by the target app as `Ctrl+Alt+V` or `Win+Ctrl+V`.
  3. **`[PasteFailureCause] 3` — Focus Drift**:
     - Verifies the foreground window and refocuses the saved `IUIAutomationElement` (`AttemptRefocusDictationStartTextbox`) prior to synthesizing `Ctrl+V`.
  4. **`[PasteFailureCause] 4` — UIPI (User Interface Privilege Isolation)**:
     - Calls `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, ...)` (`token: 0x06000348`) on the foreground window's PID (`DrivingActiveWindowBlocked`) to detect whether the active window is running elevated as Administrator (`UIPI_RESTRICTIONS`).
  5. **Terminal Detection (`Shift+Insert` vs `Ctrl+V`)**:
     - Supports `Shift+Insert` (`Sending Shift+Insert using SimulateKeyboardInput`) alongside `Ctrl+V` (`Sending Ctrl+V using SimulateKeyboardInput`) for console/terminal windows where `Ctrl+V` may not be bound.
  6. **Delayed Clipboard Rendering (`ClipboardDelayedRendering.DelayedClipboardManager`)**:
     - Uses a Win32 `MessageOnlyWindow` (`CreateWindowExW`) to register delayed clipboard rendering (`SetClipboardData(format, NULL)`). When the target app handles `Ctrl+V`, Windows dispatches `WM_RENDERFORMAT` to `ClipboardMessageHandler.WndProc` (`"Clipboard read detected! Rendering delayed data..."`), confirming paste completion before restoring the user's original clipboard snapshot (`RestoreOriginalClipboard`).
