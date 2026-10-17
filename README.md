# Svara — AI Voice-to-Structured-Prompt Engine (macOS, Windows & Android)

**Svara** (Sanskrit: *Voice / Musical Note*) is a lightweight, zero-local-LLM voice dictation and prompt-structuring suite inspired by **Wispr Flow** and styled after **Google AI Edge Eloquent**.

Unlike local-LLM dictation tools that keep multi-gigabyte models loaded in RAM and drain battery, **Svara** uses a **0 MB local LLM footprint** and connects directly to your own **Google Gemini API Key** (no account, no login, and no monthly subscription required).

---

## Multi-Platform Roadmap & Repository Architecture

Just like Wispr Flow ships across desktop and mobile environments, **Svara** is designed across three native targets:

| Platform | Target Artifact | Core OS Integration | Status |
|---|---|---|---|
| **1. macOS (MacBook)** | `Svara.app` (`/Applications/Svara.app`) | `AVAudioEngine` (16 kHz mono WAV) + `NonActivatingStatusPanel` (`_setPreventsActivation:YES`) + `AXUIElement` active-window context + `CGEventPost(Cmd+V)` direct auto-paste | **Built & Active** (`Sources/Svara`) |
| **2. Windows** | `Svara-Setup.exe` (Win32 / WPF / Tauri) | WASAPI 16 kHz PCM capture + `WS_EX_NOACTIVATE \| WS_EX_TOPMOST` floating pill + Windows UI Automation (`IUIAutomation`) + `SendInput(Ctrl+V)` auto-paste | **Planned (Phase 2)** (`platforms/windows`) |
| **3. Android** | `Svara.apk` (Kotlin / Jetpack Compose) | Android `InputMethodService` (Custom Voice IME Keyboard) + `AccessibilityService` floating pill overlay + `AudioRecord` 16 kHz WAV + `InputConnection.commitText()` direct insertion | **Planned (Phase 3)** (`platforms/android`) |

---

## Key Features (macOS)

1. **Google AI Edge Eloquent UI**:
   - Clean light-mode interface (`#FFFFFF` sidebar, `#F3F5F9` rounded canvas, `#C2E7FF` active pill navigation).
   - **Dictation History** cards with `See original` / `Hide original` toggle and 1-click transform pills: **Structured Prompt**, **Polish**, **Key points**, **Formal**, **Short**, and **Long**.
2. **Bring-Your-Own Gemini API Key (Settings Only, Locked After Save)**:
   - Enter your Gemini API key once in **Settings** (`Save & Verify`).
   - Once saved & verified, the key is locked and hidden (`••••••••••••••••••••••••••••••••`) so it can never be viewed in plain text.
3. **Auto-Hiding Floating Pill (`Svara`)**:
   - Hidden when idle—appears **only** when you press **Option (`⌥`)**.
   - Displays only **`Svara`**, live audio waveform bars, a **Done (`✓`)** button, and a **Close (`✕`)** button.
   - Automatically disappears as soon as your structured text is pasted into your active text box.
4. **Direct Auto-Paste into Active Text Box**:
   - Reads the active application context via `AXUIElement` and synthesizes pure `⌘V` (`CGEventSource(stateID: .privateState)`) directly into the focused text field of any app (Antigravity, Cursor, VS Code, Chrome, Notes, Slack, etc.).

---

## Building & Installing on macOS

```bash
./build_app.sh
open /Applications/Svara.app
```

> **Note on macOS Accessibility Permission (Direct Auto-Paste)**:
> After building `/Applications/Svara.app`, enable **Svara** once in **System Settings → Privacy & Security → Accessibility** so macOS allows Svara to synthesize `⌘V` into your active text box.
