# Svara — Native macOS AI Voice-to-Structured-Prompt Studio

**Svara** combines the clean, minimal UI of **Google AI Edge Eloquent** with the zero-local-LLM cloud architecture of **Wispr Flow**—powered by your own **Gemini API Key** (`gemini-3.8-flash`, `gemini-3.5-flash-lite`, `gemini-3.1-flash-lite`, `gemini-3.5-transcribe`, or `gemini-4-argon`) with **no login or subscription required**.

---

## Why Svara?

| Feature | Google AI Edge Eloquent | Wispr Flow | **Svara** |
| :--- | :--- | :--- | :--- |
| **Local LLM RAM / Battery Drain** | High (loads local Gemma model in RAM) | Zero (cloud pipeline) | **Zero (0 MB local model RAM, 0% idle CPU)** |
| **App Footprint** | Native | ~303 MB Electron bundle | **~2.0 MB Pure Native Swift (`arm64`)** |
| **Subscription / Account** | Free (local hardware cost) | Paid Subscription + Login | **No Login • Bring Your Own Gemini API Key** |
| **UI Aesthetic** | Clean Material 3 Light UI | Heavy Multi-Window Hub | **Google Eloquent UI + Non-Activating Bottom Pill** |
| **Instant Per-Card Transforms** | `Polish`, `Key points`, `Formal`, `Short`, `Long` | Separate Transforms Tab | **`Polish`, `Structured Prompt`, `Key points`, `Formal`, `Short`, `Long` + `See original`** |

---

## Key Features

1. **Global Push-to-Talk & Hands-Free Shortcut**:
   - Hold **Right Option (`⌥`)**, **Fn / Globe (`🌐`)**, **Option + Space (`⌥Space`)**, or **Control + Space (`⌃Space`)** anywhere on macOS to speak.
   - Release to immediately structure your voice with Gemini and paste (`⌘V`) into your active window.
   - Tap quickly to lock into **Hands-Free Mode**.
2. **Non-Activating Floating Bottom Pill (`_setPreventsActivation:YES`)**:
   - Uses `NSPanel` with `.nonactivatingPanel` and Objective-C `_setPreventsActivation:YES` so your active editor, browser, or terminal cursor never loses focus.
3. **Google AI Edge Eloquent Dictation History & Per-Card Transform Pills**:
   - Searchable dictation history grouped by date.
   - Toggle **`See original`** on any card to view your verbatim spoken words.
   - Click **`Polish`**, **`Structured Prompt`**, **`Key points`**, **`Formal`**, **`Short`**, or **`Long`** on any card to re-transform it in place and copy to clipboard.
4. **Active Window Accessibility Context (`AXUIElement`)**:
   - Reads the active application, highlighted text (`AXSelectedText`), and cursor neighborhood (`AXValue`) so Gemini adapts to your active context.

---

## Build & Run

```bash
chmod +x build_app.sh
./build_app.sh
open Svara.app
```

---

## Documentation

- [How Wispr Flow Works — Reverse-Engineering Manual](docs/WISPR_FLOW_REVERSE_ENGINEERING.md)
