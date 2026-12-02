<div align="center">

<img src="design-system/brand/svaram-icon-1024.png" alt="Svaram" width="116" height="116" />

# Svaram

### Voice to structured text and ready-to-paste prompts, completely under your control.

Svaram turns natural speech into clean prose, structured prompts, key points, or polished replies, and places the result directly into whatever app you are using. Run 100% locally on Apple Silicon, with open-weight GGUF models and Ollama, or bring your own Gemini API key.

[![Release](https://img.shields.io/github/v/release/DeepakGanapathi97/svaram?style=flat-square&color=EA580C)](https://github.com/DeepakGanapathi97/svaram/releases/latest)
[![Platform](https://img.shields.io/badge/macOS-14%2B%20Apple%20Silicon-18181B?style=flat-square)](#downloads--installation)
[![Windows](https://img.shields.io/badge/Windows%2011-.NET%2010%20In%20Progress-52525B?style=flat-square)](#repository-layout)
[![License](https://img.shields.io/badge/License-MIT-F59E0B?style=flat-square)](LICENSE)

[Downloads](#downloads--installation) • [How It Works](#how-it-works) • [Features](#inside-svaram) • [AI Engines](#choose-your-ai-engine) • [Output Modes](#output-modes--style-presets) • [Privacy](#privacy--security) • [Build & Contribute](#building-from-source)

</div>

---

## Why Svaram?

You speak roughly **3x faster** than you type, but raw speech-to-text leaves behind filler words (*"um", "like", "you know"*), false starts, broken capitalization for code symbols, and walls of unstructured text.

**Svaram** fixes the entire workflow without an account, subscription, or hosted relay server:

- **Works inside any app on your Mac:** Mail, Slack, Notion, Google Docs, Xcode, Cursor, Claude, ChatGPT, Antigravity, or any active text field.
- **Zero-account, local-first architecture:** Choose built-in **Apple** (Apple Speech + Apple Intelligence on macOS 26+), **Open Source** (verified Hugging Face GGUF models, custom `.gguf` import, or local Ollama), or **Gemini** using your own Keychain-stored API key.
- **Natural human output:** Automatically strips filler words, resolves mid-sentence self-corrections (*"make it three, actually four items"* becomes *"four items"*), grounds symbol casing in the focused window context, and avoids robotic phrasing and em dashes.
- **Floating Pill when writing elsewhere, Studio when drafting locally:** Dictating outside Svaram brings up a compact dark capsule near the bottom of your screen and pastes straight to your cursor. Dictating inside Studio streams straight into your draft.

---

## Downloads & Installation

Pre-built binaries are published from `main` on **[GitHub Releases](https://github.com/DeepakGanapathi97/svaram/releases/latest)**.

### macOS (Apple Silicon M1/M2/M3/M4, macOS 14+)

| Download | File | Description |
| :--- | :--- | :--- |
| **DMG Installer** | [**`Svaram-v2.0.0-macos-arm64.dmg`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | Drag-and-drop installer containing `Svaram.app` and `/Applications` shortcut |
| **Portable ZIP** | [**`Svaram-v2.0.0-macos-arm64.zip`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | Standalone compressed `Svaram.app` bundle |
| **Checksums** | [**`SHA256SUMS.txt`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | SHA-256 verification sums for all release files |

#### Standard Install
1. Download **`Svaram-v2.0.0-macos-arm64.dmg`** from the latest release.
2. Verify the download if desired (`shasum -a 256 -c SHA256SUMS.txt`).
3. Open the `.dmg` and drag **Svaram** into **Applications**.
4. Open **Svaram** and walk through the 5-step **Setup** guide (Microphone, Accessibility pasting permission, Shortcut, AI Engine, and first test dictation).

> [!NOTE]
> **First-Time macOS Gatekeeper Notice:**
> Open-source GitHub Release builds use ad-hoc code signing with entitlements rather than a paid Apple Developer notarization ticket, so macOS Gatekeeper may warn on first launch:
> *"Svaram can't be opened because Apple cannot check it for malicious software."*
>
> To approve the app:
> 1. Open **System Settings -> Privacy & Security**.
> 2. Scroll to **Security** and click **Open Anyway** next to the Svaram notice.
>
> Or clear the download quarantine attribute directly in Terminal:
> ```bash
> xattr -cr /Applications/Svaram.app
> ```

---

## How It Works

### Push-to-Talk, Double-Tap Lock, and Smart Routing

| Gesture | What You Do | What Happens |
| :--- | :--- | :--- |
| **Hold to Speak (Push-to-Talk)** | Click any text field, hold your shortcut key (`Right Option ⌥` by default) for at least `0.25s`, speak, and release. | Inside **Studio**, dictation runs directly in the Studio draft. In any other app, the non-activating **Floating Pill** appears near the bottom of your screen while listening, then pastes straight at your cursor on release. |
| **Double-Tap Lock (Hands-Free)** | Double-tap your shortcut key within `0.35s`. | Locks hands-free listening so you can speak long explanations comfortably. Tap the shortcut once more (or click **Done** on the pill) when finished. |
| **Isolated Single Tap** | Tap and release quickly without holding or tapping a second time. | Expires silently after `0.35s` so a bare shortcut tap never leaves your modifier key stuck or pops up unwanted captures. |
| **Chord Protection** | Press another key while holding `Option` (`<= 0.8s`). | Cancels listening immediately so normal macOS `Option + ...` keyboard shortcuts pass through cleanly. |
| **Cancel Listening** | Press `Esc` while listening, or click **✕** on the floating pill. | Aborts the recording without pasting anything (once processing starts, only **✕** on the pill cancels). |

---

## Example: Turning Speech into a Prompt

> **What you say out loud:**
> *"Hey so we need to redesign the checkout page because people are dropping off at shipping, make sure the address form auto-completes and keep the order summary visible on mobile."*

> **What Svaram pastes (`Structured Prompt` or `Smart Contextual` in an AI tool):**
> ```text
> Objective: Redesign the checkout flow to reduce user drop-off during the shipping step.
> Constraints:
> - Add address auto-completion to the shipping form.
> - Keep the order summary visible on mobile screens.
> Verification: Validate the mobile checkout completion funnel end-to-end.
> ```

---

## Output Modes & Style Presets

Svaram includes **8 built-in modes** configurable in both **Studio** and **Preferences** (four primary modes directly in the bar plus four additional modes under **More**):

| Mode | Where It Shines | Behavior |
| :--- | :--- | :--- |
| **Smart Contextual** | Everyday dictation across IDEs, terminals, chat, and mail | Reads active app, window title, and selected/nearby text context (outside Studio) or spoken intent inside Studio, choosing between Clean Question, Agent Directive, Debug Brief, Code Review, Agent Spec, Chat Message, Executive Email, Structured Notes, or Polished Speech. |
| **Direct Transcript** | Exact verbatim capture | Produces accurate speech-to-text with punctuation and zero stylistic rewriting. |
| **Polish** | Chat, notes, documentation, and daily writing | Removes fillers and stutters, resolves self-corrections, preserves code casing, and keeps your natural voice. |
| **Structured Prompt** | Coding agents, specs, and task instructions | Structures rough spoken instructions using customizable presets: **Adaptive Spec** (Default), **Direct Prompt (Zero Headers)**, **Explicit Persona**, **Deep Engineering Spec**, or **Custom Prompt Structure**. |
| **Key Points** | Meeting notes and summaries | Turns longer speech into clear, scannable bullet points with concrete action items. |
| **Formal** | Client emails and formal updates | Rewrites conversational speech into crisp business prose. |
| **Short** | Quick Slack/Teams replies | Compresses your spoken thought into one or two direct sentences while keeping numbers and names exact. |
| **Long** | Drafts, docs, and detailed explanations | Expands brief spoken notes into fuller structured paragraphs. |

---

## Choose Your AI Engine

A single unified **AI Engine** control in **Preferences** handles both speech recognition and text formatting for every mode:

### 1. Built-in Apple (`Apple`)
- **Zero extra downloads or API keys.** Uses macOS `SpeechAnalyzer` / `SpeechTranscriber` (with on-demand Apple Speech locale downloads for English India, English US, English UK, Hindi, Tamil, Telugu, Kannada, Marathi, and Bengali) and **Apple Intelligence** (`FoundationModels`) on **macOS 26+**.
- Keeps audio and prompt formatting completely on your Mac.

### 2. Open Source (`Open Source`)
- Runs open-weight models inside an isolated `svaram-engine` worker binary (`transcribe.cpp` + Silero VAD v6.2 + `llama.cpp`) bundled cleanly under `Svaram.app/Contents/Helpers/`.
- **Collapsible Open-Source Model Catalog** (shown when **Open Source** is selected) with pinned Hugging Face revisions, SHA-256 download verification, and automatic reuse of any existing `~/.cache/huggingface/hub` weights:
  - **Speech (ASR) GGUF models:** `Canary 180M Flash`, `Canary 1B v2`, `Whisper Tiny`, `Whisper Base`, `Whisper Small`, `Whisper Medium`, `Whisper Large v3`, `Whisper Large v3 Turbo`, `Parakeet TDT CTC 110M`, `Parakeet TDT 0.6B v3`, `Parakeet Unified English 0.6B`, `Nemotron Streaming 3.5`, `Qwen3 ASR 0.6B`, `Qwen3 ASR 1.7B`, and `SenseVoice Small`.
  - **Voice Activity Detection:** `Silero VAD v6.2`.
  - **Instruction Formatting GGUF models:** `Qwen2.5 0.5B Instruct`, `Qwen2.5 1.5B Instruct`.
- **Custom `.gguf` import:** Import local `.gguf` speech or formatting weights directly after automatic GGUF header inspection.
- **Local Ollama support:** Optionally point Open Source formatting at a running local Ollama server (`http://localhost:11434`) and refresh available models.
- **Memory unload control:** Choose **Right after dictation**, **After 5 minutes**, or **Keep loaded**.

### 3. Google Gemini (`Gemini`, Bring Your Own Key)
- Save your own free or paid Gemini API key (card visible only when **Gemini** is selected, stored in macOS Keychain, or read via `GEMINI_API_KEY`).
- Defaults to **`Gemini 3.5 Flash-Lite`** with an inline refreshable list of audio-capable Gemini models and automatic single-retry protection if a network request drops mid-dictation.

---

## Inside Svaram

Svaram is organized into five clean views matching Light and Dark macOS appearance:

1. **Studio:** Your local writing and dictation desk. Switch output modes inline, record straight into the draft (`Cmd+Shift+D` or your global hotkey), re-run **Format** on any text without re-speaking, copy formatted output in one click, and browse your latest output rail.
2. **Transcripts:** Searchable dictation timeline showing original raw speech alongside the formatted output, spoken WPM stats, one-click **Copy**, **Enhance** (speak further to extend an existing transcript), on-the-spot **Rewrite as** any output mode, and safe deletion confirmation.
3. **Vocabulary:** Add personal names, company acronyms, domain libraries, and phonetic hints so Svaram spells proper nouns accurately on the first pass.
4. **Preferences:**
   - **Shortcut & System Integration:** Switch between `Right Option (⌥ Right)`, `Left Option (⌥ Left)`, and `Fn / Globe`; toggle Auto-Paste, Launch at Login, and Sound Cues; inspect Accessibility/Microphone status; reopen Setup.
   - **Output Modes & Prompt Editor:** Customize mode instructions, pick style presets, and restore defaults per mode.
   - **AI Engine:** Unified `Apple` / `Open Source` / `Gemini` selector (with the collapsible GGUF catalog, custom `.gguf` importer, Ollama toggle, and conditional Gemini Key card).
   - **Transcript History:** Automatic background cleanup after `30 Days`, `7 Days`, `24 Hours`, or `1 Hour`.
   - **Appearance:** Follow `System`, force `Light`, or force `Dark` (the floating pill remains high-contrast dark in all modes).
5. **Setup:** Five-step guided onboarding accessible on first launch or anytime from the Help button / `Help > Svaram Setup`.

---

## Privacy & Security

- **No Svaram servers or telemetry:** Zero accounts, zero analytics beacons, zero intermediate proxy servers.
- **Sensitive field guard:** Accessibility context reads strictly avoid password and secure text fields (`AXSecureTextField` and protected inputs are skipped cleanly).
- **Local storage by default:** Preferences, vocabulary, downloaded GGUF models, and transcript history live strictly on your machine, with macOS Keychain protecting your optional Gemini API key.
- **Clipboard restoration & safe failure recovery:** Svaram keeps failed audio in memory long enough for one-tap retry, restores clipboard contents cleanly when configured, and waits for in-flight pastes before quitting.

---

## Repository Layout

Each platform workspace is **100% self-contained** so contributors can build, test, and verify from inside that folder:

| Directory | Purpose | Details |
| :--- | :--- | :--- |
| [`macos/`](macos/README.md) | **Active macOS application** (`Swift 6`, `SwiftUI 6` + `AppKit`, modular `App` / `Frontend` / `Backend` targets) | Build, unit/UI validation, E2E specs & Release packaging |
| [`engine/`](engine/README.md) | **Local C++ inference helper runtime** (`svaram-engine` wrapping `transcribe.cpp`, Silero VAD, and `llama.cpp`) | Verified binary downloads + reproducible macOS build |
| [`design-system/`](design-system/README.md) | **Design tokens & brand source of truth** (`tokens.json`, 43 Lucide SVG icons, Inter font, parity sync script) | Light/Dark palette, typography & token sync validation |
| [`windows/`](windows/README.md) | **In development: Windows 11 app** (`.NET 10` & WinUI 3 with full behavioral and golden-fixture parity) | Portable test suite runs cross-platform via `dotnet test Svaram.Portable.slnx` |
| [`android/`](android/README.md) | **Planned Android client** | Architectural blueprint stub until desktop platforms finish |

---

## Building from Source

### Prerequisites (macOS)
- **macOS 14+** (macOS 26+ required for Apple Speech / Apple Intelligence APIs, Apple Silicon recommended)
- **Swift 6 / Xcode Command Line Tools** (`xcode-select --install`)
- **Node.js 24** (or 18+ for `sync-tokens.mjs` and E2E pipeline specs)

```bash
git clone https://github.com/DeepakGanapathi97/svaram.git
cd svaram

# 1. Check design token and icon parity
node design-system/scripts/sync-tokens.mjs --check

# 2. Run isolated Swift Testing unit and contract suites
cd macos
swift test

# 3. Run decoupled E2E prompt & sequence specs
node Tests/E2E/e2e-sequence-tests.spec.js && node Tests/E2E/e2e-smart-polishing.spec.js

# 4. Render offscreen UI snapshots (--validate-ui)
swift run Svaram --validate-ui

# 5. Build, sign with entitlements, install to /Applications/Svaram.app, and launch
./build_app.sh
```

To run the Windows portable verification suite on macOS or Linux (requires **.NET 10 SDK**):

```bash
cd windows
dotnet test Svaram.Portable.slnx
```

---

## Contributing & Release Governance

Contributions, bug reports, and ideas are welcome! Please read **[CONTRIBUTING.md](CONTRIBUTING.md)** and **[SECURITY.md](SECURITY.md)** before opening a Pull Request.

To keep official builds trustworthy and reproducible:
- **`main` is the single protected source of truth** for all official builds and GitHub Releases.
- Direct pushes, force-pushes, and branch deletions on `main` are disabled for everyone (including the repository owner).
- All changes must arrive via a **Pull Request** that passes automated CI checks (`tokens-and-hygiene`, `macos`) and receives **owner approval** (`@DeepakGanapathi97`) before merging.

---

## Frequently Asked Questions

<details>
<summary><strong>Can I use Svaram completely offline with zero cloud API calls?</strong></summary>
<br />
Yes. Choose <strong>Apple</strong> (on macOS 26+) or <strong>Open Source</strong> in Setup or Preferences to keep both speech recognition and text formatting completely on your Mac.
</details>

<details>
<summary><strong>Does Svaram talk back to me like a voice assistant?</strong></summary>
<br />
No. Svaram is strictly a voice-to-text and structured prompt tool. It writes cleanly where your cursor sits and never speaks out loud.
</details>

<details>
<summary><strong>Where is my data stored?</strong></summary>
<br />
Preferences, vocabulary, transcript history, and downloaded GGUF models stay locally on your device. If you enable Gemini, your API key lives in macOS Keychain and audio travels directly over HTTPS from your Mac to Google's Gemini API under your own key. Transcript retention can auto-clean history after 30 days, 7 days, 24 hours, or 1 hour.
</details>

<details>
<summary><strong>Can I copy instead of auto-pasting?</strong></summary>
<br />
Yes. Toggle <strong>Auto-Paste</strong> off in <strong>Preferences</strong> anytime. Svaram places the formatted text on your clipboard and keeps it ready in Studio and Transcripts.
</details>

---

## License

Licensed under the **[MIT License](LICENSE)**. Copyright (c) 2026 Deepak Ganapathi.
