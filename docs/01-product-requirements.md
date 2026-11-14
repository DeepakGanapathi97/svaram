# Svaram Product Requirements Document (PRD)
**Product Requirements Document • Canonical Specification for Svaram Desktop & Mobile**  
*Document ID: DOC-PRD-01 • Version: 2.0.0 • Target: `main` Branch (macOS, Windows, Android)*

---

## 1. Executive Summary & Purpose

### 1.1 What Svaram Is
Svaram is a native, hands-free voice-to-structured-text and prompt engineering workstation for macOS, Windows, and Android. Svaram listens when you speak, understands the context of the application you are currently typing in, dynamically structures and formats your thoughts in a single round-trip AI pass, and pastes the polished result directly into your active text cursor without stealing focus.

### 1.2 Who It Is For
1. **Software Engineers & Technical Leads:** Dictating architecture plans, debugging briefs, pull request reviews, git commit messages, and agent specs directly into VS Code, Cursor, terminal emulators, and GitHub.
2. **Product Managers & Designers:** Transforming rough, spoken user stories and meeting notes into structured user requirements, tickets, and user flow specifications.
3. **Knowledge Workers & Executives:** Composing executive emails in Gmail/Outlook, structuring updates in Slack/Teams, and writing documentation in Notion, Obsidian, and Google Docs.
4. **AI-First Builders:** Prompting local and cloud AI assistants (ChatGPT, Claude, Antigravity, Gemini) by voice with structured context (Role, Objective, Context & Constraints, Verification).

### 1.3 Why the App Exists
- **Typing is a Cognitive Bottleneck:** Humans speak at 140–180 words per minute but type at only 40–60 words per minute.
- **Raw Speech-to-Text is Unusable:** Standard dictation engines (Apple Dictation, Windows Speech Recognition, Whisper STT) output raw, unstructured audio transcripts riddled with verbal filler (*"um", "like", "you know"*), false starts, run-on sentences, and missing domain terminology.
- **Traditional AI Workflows are Fragmented:** Using AI today requires switching windows, copying context, pasting into a chat interface, writing a meta-prompt, waiting for completion, and pasting back. Svaram eliminates this entire friction loop into a single keystroke.

---

## 2. Core Value Propositions & Product Pillars

1. **Zero-Focus-Theft Floating Capture:** Svaram floats as a non-activating status capsule (`WS_EX_NOACTIVATE` on Windows, `_setPreventsActivation:YES` on macOS, system overlay on Android). You never lose cursor placement in your IDE, terminal, or browser.
2. **Hands-Free Tap-to-Talk Ergonomics:** A single tap of your modifier hotkey (`Right Option` on Mac, `Right Alt` on Windows) initiates hands-free listening. You speak for seconds or minutes, and a second tap submits. No physical holding is required.
3. **Single-Pass Multimodal AI Pipeline:** Audio PCM and target app context are dispatched simultaneously to Google Gemini `gemini-3.5-flash-lite`, delivering combined transcription, context grounding, and structured transformation in under 1.2 seconds.
4. **Bring Your Own Key (BYOK) Privacy:** Svaram connects directly from your device to Google Gemini over encrypted TLS. Zero third-party Svaram intermediary servers receive your audio or text.
5. **Contextual Awareness & Secure Redaction:** Svaram inspects the active app title and surrounding cursor text to ground its output, while strictly ignoring password fields (`AXSecureTextField`, `IsPassword`) and stripping URL queries.

---

## 3. Detailed Feature Requirements & Formatting Modes

### 3.1 Output Formatting Modes (The 8 Canonical Styles)

| Mode | Target Surface | Output Transformation | Trigger Rules |
| :--- | :--- | :--- | :--- |
| **1. Smart Contextual** *(Default)* | IDEs, Terminals, Email, Slack, Browsers | Autonomous multi-intent routing: infers app category, window title, cursor text, and speech intent to format as Clean Question, Agent Directive, Debug Brief, Code Review, Agent Spec, Chat Message, or Executive Email. | Active by default. Gated on non-direct mode. |
| **2. Direct Transcript** | Any text input | Verbatim speech-to-text with clean punctuation, numbers, and capitalization. Skips all rewrite steps; 0 rewrite tokens consumed. | User selects Direct mode. |
| **3. Structured Prompt** | AI Chatbots, Agent IDEs, Shells | Formats unstructured spoken ideas into production prompt templates: `**Role:**`, `**Objective:**`, `**Context & Constraints:**`, `**Verification:**`. | Explicit mode or AI Assistant surface. |
| **4. Polish** | Slack, Teams, Messages, Docs | Removes filler words, fixes grammar, resolves self-corrections, but preserves original words, tone, and technical jargon. | Everyday communication. |
| **5. Key points** | Meeting notes, Slack updates, Recaps | Condenses long spoken monologues into concise, scannable bullet points preceded by a summary sentence. | Summaries and notes. |
| **6. Formal** | Client emails, executive reports | Elevates conversational speech into executive, professional business prose. | Professional correspondence. |
| **7. Short** | Quick replies, SMS, chat | Compresses speech into 1–2 crisp, punchy sentences capturing core intent. | Mobile/chat replies. |
| **8. Long** | Essays, documentation, blog drafts | Expands brief verbal notes into well-developed, coherent paragraphs. | Technical writing & docs. |

### 3.2 Floating Status Pill
- **Visual Feedback:** 14-bar live audio waveform visualizer metering input audio between -50 dB and 0 dB. Center bar rendered in Svaram Resonant Amber (`#F2A649`).
- **Symmetric Controls:** Left commit checkmark button (`Done Speaking`), right cancel button (`Cancel`).
- **Processing Indication:** Indeterminate spinning ring with dynamic status text (`Formatting for Cursor`, `Structuring prompt...`).
- **Completion Cue:** Context pill confirmation badge (`⚡ VS Code • Refactoring Plan`, `✨ Gmail • Executive Email`) auto-dismissing after 1.2s.

### 3.3 Desktop Hub Workspaces
1. **Record Studio:** Live recording button, hotkey status badge, Quick Compose text field (clean rough notes without voice), and latest dictation card.
2. **History Vault:** Searchable timeline of past dictations, word counts, speaking pace (WPM), dynamic billing costs, latency metrics, copy button, "See original" comparison, and 8-mode re-style pills.
3. **Personal Dictionaries:** Custom term repository for technical names, colleagues, company jargon, and acronyms injected into Gemini prompts.
4. **Settings:** API key management, model selector lock, prompt structure presets, custom instruction editor, hotkey assignment, auto-paste toggle, clipboard restore toggle, floating pill visibility toggle, and history retention schedules (1h, 24h, 7d, 30d).
5. **How It Works:** Built-in illustrated user onboarding guide detailing shortcuts, privacy rules, and mode guidelines.

---

## 4. Platform Availability & Hardware Support

| Platform | Minimum OS | Architecture | Primary Windowing / Framework | Packaging |
| :--- | :--- | :--- | :--- | :--- |
| **macOS** | macOS 14.0 (Sonoma) | Apple Silicon (arm64) | Swift 6 / SwiftUI / AppKit (`NSPanel`) | DMG / Portable ZIP (`/Applications/Svaram.app`) |
| **Windows** | Windows 10 (1809+) & Windows 11 | x64 / ARM64 | .NET 10 LTS / WPF (`lepoco/wpfui` / Win32) | MSIX / Portable ZIP (`%LocalAppData%\Programs\Svaram`) |
| **Android** | Android 13+ (API 33+) | arm64-v8a / armeabi-v7a | Kotlin / Jetpack Compose (`SYSTEM_ALERT_WINDOW`) | Standalone APK |

---

## 5. Non-Goals & Explicit Boundaries

1. **Not a Voice Assistant:** Svaram will never talk back, answer trivia, or speak through device speakers. It is strictly an input productivity tool.
2. **Zero Centralized Audio Retention:** Svaram does not maintain cloud database servers that store user audio recordings or transcript histories.
3. **No Heavy Local LLM Bloat:** Svaram refuses to load multi-gigabyte models (e.g., 7B parameter models) into user system RAM, preserving memory and battery life for developer IDEs and compilers.
4. **No Strong Copyleft Dependencies:** Shipped binaries must strictly avoid GPL or AGPL libraries to protect proprietary application code.

---

## 6. Cross-Platform Parity Matrix & SLA Benchmarks

### 6.1 P0 Parity Matrix

| Capability | macOS (`main`) | Windows (`net10.0-windows`) | Android (`API 33+`) | Parity Status |
| :--- | :--- | :--- | :--- | :--- |
| **Audio Capture** | `AVAudioEngine` (16kHz mono) | WASAPI Loopback/Capture (16kHz mono) | `AudioRecord` (16kHz mono, `THREAD_PRIORITY_URGENT_AUDIO`) | **P0 Parity Verified** |
| **Audio Compression** | In-RAM ADTS AAC-LC (24 kbps) | In-RAM Ogg Opus (24 kbps) + WAV fallback | In-RAM ADTS AAC-LC (`MediaCodec` 24 kbps) | **P0 Parity Verified** (Payloads < 80 KB) |
| **Lifecycle Protection** | Background daemon / AppKit panel | System tray + MTA background thread | Foreground Service + `PARTIAL_WAKE_LOCK` (60s cap) | **P0 Parity Verified** |
| **App Context Detection** | macOS Accessibility API (`AXUIElement`) | Windows UI Automation (`IUIAutomation`) | Android Accessibility Service (`AccessibilityNodeInfo`) | **P0 Parity Verified** |
| **AI Engine Pipeline** | Gemini 3.5 Flash-Lite (Single-Pass) | Gemini 3.5 Flash-Lite (Single-Pass) | Gemini 3.5 Flash-Lite (Single-Pass) | **P0 Parity Verified** (Identical Prompts) |
| **Text Insertion** | Accessibility AX / synthetic keystroke | UI Automation / `SendInput` (Ctrl+V) | `AccessibilityNodeInfo.ACTION_SET_TEXT` | **P0 Parity Verified** |
| **Failure Fallback** | Clipboard copy with user notification | Private Clipboard Transaction with UIPI check | `ClipboardManager.setPrimaryClip` with Toast | **P0 Parity Verified** (Zero Text Loss) |
| **Telemetry Tracking** | Latency breakdown & token counters | Latency breakdown (`DictationRecord`) & tokens | Latency breakdown & token metrics | **P0 Parity Verified** |

### 6.2 Service Level Agreement (SLA) Targets

| Telemetry Phase | Target SLA | Degraded Threshold | Failure Boundary | Platform Metric |
| :--- | :--- | :--- | :--- | :--- |
| **VAD / Stop Cutoff** | `< 50 ms` | `100 ms` | `> 250 ms` | Trailing silence padding & capture thread drain |
| **In-RAM Compression** | `< 25 ms` | `50 ms` | `> 100 ms` | AAC/Opus encoding time |
| **Network TTFT** | `< 600 ms` | `1200 ms` | `> 2500 ms` | Gemini 3.5 Flash-Lite streaming TTFT |
| **Target Text Insertion**| `< 40 ms` | `100 ms` | `> 300 ms` | AX / UIA / Accessibility insertion latency |
| **Total Turnaround** | `< 1200 ms` | `2000 ms` | `> 3500 ms` | Stop tap to text displayed in target editor |

