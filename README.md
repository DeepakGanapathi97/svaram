<div align="center">

<img src="design-system/brand/svaram-icon-1024.png" alt="Svaram" width="116" height="116" />

# Svaram

### Voice to structured text and ready-to-paste prompts, completely under your control.

Svaram turns natural speech into clean prose, structured prompts, key points, or polished replies, and places the result directly into whatever app you are using on **macOS** and **Windows 11**. Run 100% locally with **Apple** (macOS), **Open Source** GGUF models and **Ollama**, or bring your own **Gemini API key**.

[![Release](https://img.shields.io/github/v/release/DeepakGanapathi97/svaram?style=flat-square&color=EA580C)](https://github.com/DeepakGanapathi97/svaram/releases/latest)
[![macOS](https://img.shields.io/badge/macOS-14%2B%20Apple%20Silicon-18181B?style=flat-square)](#downloads--installation)
[![Windows](https://img.shields.io/badge/Windows%2011-x64%20%26%20ARM64%20WinUI%203-0EA5E9?style=flat-square)](#windows-11-x64--arm64)
[![License](https://img.shields.io/badge/License-MIT-F59E0B?style=flat-square)](LICENSE)

[Downloads](#downloads--installation) • [How It Works](#how-it-works) • [Output Modes](#output-modes--style-presets) • [AI Engines](#choose-your-ai-engine) • [Features](#inside-svaram) • [Privacy](#privacy--security) • [Build & Contribute](#building-from-source)

</div>

---

## Why Svaram?

You speak roughly **3x faster** than you type, but raw speech-to-text leaves behind filler words (*"um", "like", "you know"*), false starts, broken capitalization for code symbols, and walls of unstructured text.

**Svaram** fixes the entire workflow without an account, subscription, or hosted relay server:

- **Works inside any app on macOS and Windows:** Mail, Slack, Microsoft Teams, Outlook, Notepad, Notion, Google Docs, Xcode, VS Code, Cursor, Claude, ChatGPT, Antigravity, or any active text field.
- **Zero-account, local-first architecture:**
  - On **macOS**, choose **Apple** (Apple Speech + Apple Intelligence on macOS 26+), **Open Source** (verified Hugging Face GGUF models, custom `.gguf` import, or local Ollama), or **Gemini** using your own macOS Keychain-stored API key.
  - On **Windows 11**, choose **Open Source** (verified Hugging Face GGUF models, custom `.gguf` import, or local Ollama) or **Gemini** using your own Windows Credential Manager-stored API key.
- **Natural human output:** Strips filler words, resolves mid-sentence self-corrections (*"make it three, actually four items"* becomes *"four items"*), grounds vocabulary spelling strictly to terms relevant to what you actually said (so unrelated saved dictionary words never leak into transcripts), and avoids robotic phrasing and em dashes.
- **Floating Pill everywhere, Studio inside Svaram:** Dictating outside Svaram brings up a compact non-activating dark capsule centered near the bottom of your screen and pastes straight to your cursor. Dictating inside **Studio** streams directly into your draft.

---

## Downloads & Installation

Pre-built binaries are published from `main` on **[GitHub Releases](https://github.com/DeepakGanapathi97/svaram/releases/latest)**.

### macOS (Apple Silicon M1/M2/M3/M4, macOS 14+)

| Download | File | Description |
| :--- | :--- | :--- |
| **DMG Installer** | [**`Svaram-v2.1.0-macos-arm64.dmg`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | Drag-and-drop installer containing `Svaram.app` and `/Applications` shortcut |
| **Portable ZIP** | [**`Svaram-v2.1.0-macos-arm64.zip`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | Standalone compressed `Svaram.app` bundle |
| **Checksums** | [**`SHA256SUMS.txt`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | SHA-256 verification sums for all release files |

1. Download **`Svaram-v2.1.0-macos-arm64.dmg`** from the latest release.
2. Open the `.dmg` and drag **Svaram** into **Applications**.
3. Open **Svaram** and walk through the 5-step **Setup** guide (Microphone, Accessibility pasting permission, Shortcut, AI Engine, and first test dictation).

> [!NOTE]
> **First-Time macOS Gatekeeper Notice:**
> Open-source GitHub Release builds use ad-hoc code signing with entitlements rather than a paid Apple Developer notarization ticket, so macOS Gatekeeper may warn on first launch:
> *"Svaram can't be opened because Apple cannot check it for malicious software."*
>
> Approve once via **System Settings -> Privacy & Security -> Open Anyway**, or run:
> ```bash
> xattr -cr /Applications/Svaram.app
> ```

### Windows 11 (`x64` & `ARM64`)

| Download | File | Description |
| :--- | :--- | :--- |
| **Windows x64** | [**`Svaram-Windows-x64.zip`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | Self-contained `.NET 10` & WinUI 3 app with bundled `svaram-engine.exe` + `llama-completion.exe` |
| **Windows ARM64** | [**`Svaram-Windows-arm64.zip`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | Self-contained ARM64 build for Copilot+ and Snapdragon Windows 11 PCs |

1. Download and extract **`Svaram-Windows-x64.zip`** (or **`Svaram-Windows-arm64.zip`**).
2. Run **`Svaram.exe`** and complete the 5-step **Setup** view (Microphone privacy permission, Pasting check, Shortcut, AI Engine, and test dictation).
3. **Svaram** stays accessible in the Windows system tray and listens globally with `Ctrl + Win`, `Right Ctrl`, `Right Alt`, or `Left Alt`.

---

## How It Works

### Push-to-Talk, Double-Tap Lock, and Smart Routing

| Gesture | What You Do | What Happens |
| :--- | :--- | :--- |
| **Hold to Speak (Push-to-Talk)** | Click any text field, hold your shortcut key (`Right Option ⌥` on macOS, `Ctrl + Win` on Windows by default) for at least `0.25s`, speak, and release. | Inside **Studio**, dictation runs directly in the Studio draft. In any other app, the non-activating **Floating Pill** appears near the bottom of your screen while listening, then pastes straight at your cursor on release. |
| **Double-Tap Lock (Hands-Free)** | Double-tap your shortcut key within `0.35s`. | Locks hands-free listening so you can speak long explanations comfortably. Tap the shortcut once more (or click **Done** on the pill) when finished. |
| **Isolated Single Tap** | Tap and release quickly without holding or tapping a second time. | Expires silently after `0.35s` so a bare shortcut tap never locks the modifier key or hijacks normal shortcuts. |
| **Chord Protection** | Press another key while holding the shortcut (`<= 0.8s`). | Cancels listening immediately so native OS chords (`Option + ...` or `Ctrl + ...` / `Win + ...`) pass through untouched. |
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
| **Polish** | Chat, notes, documentation, and daily writing | Removes fillers and stutters, resolves self-corrections, preserves code casing, and keeps your natural voice without adding robotic phrasing or em dashes. |
| **Structured Prompt** | Coding agents, specs, and task instructions | Structures rough spoken instructions using customizable presets: **Adaptive Spec** (Default), **Direct Prompt (Zero Headers)**, **Explicit Persona**, **Deep Engineering Spec**, or **Custom Prompt Structure**. |
| **Key Points** | Meeting notes and summaries | Turns longer speech into clear, scannable bullet points with concrete action items. |
| **Formal** | Client emails and formal updates | Rewrites conversational speech into crisp business prose. |
| **Short** | Quick Slack/Teams replies | Compresses your spoken thought into one or two direct sentences while keeping numbers and names exact. |
| **Long** | Drafts, docs, and detailed explanations | Expands brief spoken notes into fuller structured paragraphs. |

---

## Choose Your AI Engine

A single unified **AI Engine** control in **Preferences** handles both speech recognition and text formatting for every mode:

### 1. Built-in Apple (`Apple` — macOS only)
- **Zero extra downloads or API keys.** Uses macOS `SpeechAnalyzer` / `SpeechTranscriber` (with on-demand Apple Speech locale downloads including English India, English US, English UK, Hindi, Tamil, Telugu, Kannada, Marathi, and Bengali) and **Apple Intelligence** (`FoundationModels`) on **macOS 26+**.
- Keeps audio and prompt formatting completely on your Mac.

### 2. Open Source (`Open Source` — macOS & Windows)
- Runs open-weight models inside an isolated `svaram-engine` worker binary (`transcribe.cpp` + Silero VAD v6.2 + `llama.cpp`) bundled under `Contents/Helpers/` (macOS) or `Helpers/` (Windows).
- **Collapsible Open-Source Model Catalog** (stays collapsed until opened) with pinned Hugging Face revisions, SHA-256 verification, and automatic reuse of existing `~/.cache/huggingface/hub` weights:
  - **Speech (ASR) GGUF models:** `Canary 180M Flash`, `Canary 1B v2`, `Whisper Tiny`, `Whisper Base`, `Whisper Small`, `Whisper Medium`, `Whisper Large v3`, `Whisper Large v3 Turbo`, `Parakeet TDT CTC 110M`, `Parakeet TDT 0.6B v3`, `Parakeet Unified English 0.6B`, `Nemotron Streaming 3.5`, `Qwen3 ASR 0.6B`, `Qwen3 ASR 1.7B`, and `SenseVoice Small`.
  - **Voice Activity Detection:** `Silero VAD v6.2`.
  - **Instruction Formatting GGUF models:** `Qwen2.5 0.5B Instruct`, `Qwen2.5 1.5B Instruct`.
- **Custom `.gguf` import:** Import local `.gguf` speech or formatting weights directly after automatic GGUF header inspection.
- **Local Ollama support:** Optionally point Open Source formatting at a running localhost Ollama server (`http://127.0.0.1:11434`) and refresh available models.
- **Memory unload control:** Choose **Right after dictation**, **After 5 minutes**, or **Keep loaded**.

### 3. Google Gemini (`Gemini` — macOS & Windows, Bring Your Own Key)
- Save your own free or paid Gemini API key (card visible only when **Gemini** is selected; stored in **macOS Keychain** or **Windows Credential Manager**, or via `GEMINI_API_KEY`).
- Defaults to **`Gemini 3.5 Flash-Lite`** with an inline refreshable list of audio-capable Gemini models and dual-connection hedging + automatic single-retry protection.

---

## Inside Svaram

Svaram shares one Warm Stone visual system across macOS and Windows with five cohesive surfaces:

1. **Studio:** Your local writing and dictation desk. Switch output modes inline, dictate straight into the draft with your global shortcut (hold to speak or double-tap to lock), re-run **Format** on any text without re-speaking, copy formatted output in one click, and browse the Recent rail.
2. **Transcripts:** Searchable dictation timeline showing original raw speech alongside the formatted output, WPM stats, one-click **Copy**, **Enhance** (speak further to extend an existing transcript), on-the-spot **Rewrite as** any output mode, and confirmation-guarded deletion.
3. **Vocabulary:** Manage names, project codenames, acronyms, and technical terms. Svaram applies saved terms only when contextually or phonetically relevant to what you actually spoke so saved words never pollute unrelated outputs.
4. **Preferences:**
   - **Shortcut:** Global shortcut selection, live microphone and pasting readiness checks, **Preview Pill**, and clipboard/paste/floating-pill/daily-usage toggles.
   - **Output Modes:** Mode selector, style presets, and collapsible custom instructions editor.
   - **AI Engine:** Engine switcher (`Apple` / `Open Source` / `Gemini` on macOS; `Open Source` / `Gemini` on Windows), collapsible GGUF catalog, custom `.gguf` importer, Ollama support, and conditional Gemini Key card.
   - **Transcript History:** Auto-expiry after `30 Days`, `7 Days`, `24 Hours`, or `1 Hour`, plus `Clear All`.
   - **Appearance:** Placed right below Transcript History (`System`, `Light`, or `Dark`, while the floating pill stays high-contrast dark in every theme).
5. **Setup:** Five-step guided onboarding accessible on first launch or anytime from the Help `?` button.

---

## Privacy & Security

- **No Svaram servers or telemetry:** Zero accounts, zero analytics beacons, zero intermediate servers.
- **Sensitive field guard:** Accessibility (macOS) and UI Automation (Windows) context capture strictly skips password fields and protected credentials, and skips pasting into elevated Administrator windows (falling back to clipboard copy with notification).
- **Local storage by default:** Preferences, vocabulary, downloaded GGUF models, and transcript history live strictly on your machine, with macOS Keychain / Windows Credential Manager protecting your optional Gemini API key.
- **Clipboard restoration & safe shutdown:** Restores prior clipboard contents when enabled (checked against OS clipboard sequence numbers) and waits for in-flight dictations before quitting.

---

## Repository Layout

Each platform workspace is **100% self-contained** so contributors can build, test, and verify from inside that folder:

| Directory | Purpose | Details |
| :--- | :--- | :--- |
| [`macos/`](macos/README.md) | **macOS application** (`Swift 6`, `SwiftUI 6` + `AppKit`, modular targets) | Build, unit/UI validation, E2E specs & Release packaging |
| [`windows/`](windows/README.md) | **Windows 11 application** (`.NET 10`, WinUI 3, `WindowsAppSDK 2.0`) | Portable tests cross-platform + native WinUI build, `--validate-ui`, ZIP packaging |
| [`engine/`](engine/README.md) | **Local C++ inference helper runtime** (`svaram-engine` + `llama-completion`) | Verified binary downloads + reproducible macOS & Windows builds |
| [`design-system/`](design-system/README.md) | **Design tokens & brand source of truth** (`tokens.json`, 43 Lucide SVG icons, Inter font, `sync-tokens.mjs`) | Light/Dark palette, typography & token parity validation |
| [`android/`](android/README.md) | **Planned Android client** | Architectural blueprint stub |

---

## Building from Source

### Prerequisites (macOS)
- **macOS 14+** (macOS 26+ required for Apple Speech / Apple Intelligence APIs, Apple Silicon recommended)
- **Swift 6 / Xcode Command Line Tools** (`xcode-select --install`)
- **Node.js 24** (`sync-tokens.mjs` and E2E pipeline specs)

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

### Prerequisites (Windows 11)
- **Windows 11 (22H2+)** (`x64` or `ARM64`)
- **.NET 10 SDK** (`windows/global.json`) + Visual Studio Build Tools / C++ (for `svaram-engine.exe`)

```powershell
cd svaram\windows

# Portable unit & parity tests (also runs on macOS/Linux)
dotnet test Svaram.Portable.slnx

# Windows native platform tests & UI snapshot generation (Windows 11 only)
dotnet test Tests/Svaram.Platform.Tests -c Release --filter "Category!=Interactive"
dotnet run --project Sources/App/Svaram.App.csproj -c Release -r win-x64 -p:Platform=x64 -- --validate-ui

# Build self-contained bundle + ZIP package
pwsh ./build_app.ps1 -Architecture x64 -PackageZip
```

---

## Contributing & Release Governance

Contributions, bug reports, and ideas are welcome! Please read **[CONTRIBUTING.md](CONTRIBUTING.md)** and **[SECURITY.md](SECURITY.md)** before opening a Pull Request.

To keep official builds trustworthy and reproducible:
- **`main` is the single protected source of truth** for all official builds and GitHub Releases.
- Direct pushes, force-pushes, and branch deletions on `main` are disabled for everyone (including the repository owner).
- All changes must arrive via a **Pull Request** that passes automated CI checks (`tokens-and-hygiene`, `macos`, `portable`, `tokens`, `windows`) and receives **owner approval** (`@DeepakGanapathi97`) before merging.

---

## Frequently Asked Questions

<details>
<summary><strong>Can I use Svaram completely offline with zero cloud API calls?</strong></summary>
<br />
Yes. On macOS, choose <strong>Apple</strong> or <strong>Open Source</strong>. On Windows 11, choose <strong>Open Source</strong> (downloaded GGUF models or local Ollama) to keep both speech recognition and text formatting completely offline on your computer.
</details>

<details>
<summary><strong>Does Svaram talk back to me like a voice assistant?</strong></summary>
<br />
No. Svaram is strictly a voice-to-text and structured prompt tool. It writes cleanly where your cursor sits and never speaks out loud.
</details>

<details>
<summary><strong>Where is my data stored?</strong></summary>
<br />
Preferences, vocabulary, transcript history, and downloaded GGUF models stay locally on your device. If you enable Gemini, your API key lives in macOS Keychain or Windows Credential Manager and audio travels directly over HTTPS from your machine to Google's Gemini API under your own key. Transcript retention can auto-clean history after 30 days, 7 days, 24 hours, or 1 hour.
</details>

<details>
<summary><strong>Can I copy instead of auto-pasting?</strong></summary>
<br />
Yes. Toggle <strong>Auto-Paste</strong> off in <strong>Preferences</strong> anytime. Svaram places the formatted text on your clipboard and keeps it ready in Studio and Transcripts.
</details>

---

## License

Licensed under the **[MIT License](LICENSE)**. Copyright (c) 2026 Deepak Ganapathi.
