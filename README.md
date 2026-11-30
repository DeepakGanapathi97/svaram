<div align="center">

<img src="design-system/brand/svaram-icon-1024.png" alt="Svaram" width="116" height="116" />

# Svaram

### Voice to structured text. Speak naturally into any app.

Svaram turns your everyday speech into clean, polished writing or structured prompts—and places it directly into whatever app you are using.

[![Platform](https://img.shields.io/badge/Active%20Platform-macOS-18181B?style=flat-square)](#downloads--installation)
[![Zero Config](https://img.shields.io/badge/Setup-Ready%20Out%20of%20the%20Box-F59E0B?style=flat-square)](#why-svaram)

[Downloads](#downloads--installation) • [How It Works](#how-it-works-in-3-seconds) • [What Svaram Does](#what-svaram-does-to-your-voice) • [Inside the App](#inside-the-app) • [Svaram Cloud](#how-svaram-cloud-works) • [Repository Layout](#repository-layout) • [FAQ](#frequently-asked-questions)

</div>

---

## Why Svaram?

You speak **3× faster** than you type—but raw voice dictation usually leaves behind messy run-on sentences, filler words (*"um", "like", "you know"*), and misspelled names.

**Svaram fixes that.** Instead of just transcribing words, Svaram understands the active app context, cleans up your speech into the exact style you need, and places the finished text right where your cursor is waiting.

- **Works Everywhere You Type:** Emails, Slack, Notion, Google Docs, Word, ChatGPT, Claude, Antigravity, Cursor, or any text box on your Mac.
- **Ready Out of the Box:** Connects cleanly through Svaram Cloud Service with low-latency single-pass processing—zero configuration required.
- **Stays Out of Your Way:** A compact floating capsule appears centered near the bottom of your screen while you speak, then dismisses cleanly once your text is pasted.

---

## Downloads & Installation

Pre-compiled binaries are published on the **[Releases](https://github.com/DeepakGanapathi97/svaram/releases/latest)** page.

### macOS (Apple Silicon M1/M2/M3/M4 & macOS 14+)

| Platform | Download | Format | Description |
| :--- | :--- | :--- | :--- |
| **macOS (Apple Silicon)** | [**`Svaram-v1.2.1-macos-arm64.dmg`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | DMG Installer | Drag-and-drop installer for Apple Silicon Macs |
| **macOS (Portable)** | [**`Svaram-v1.2.1-macos-arm64.zip`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | ZIP Archive | Standalone portable application bundle |

#### Standard macOS Install
1. Download **`Svaram-v1.2.1-macos-arm64.dmg`** from the link above.
2. Open the downloaded `.dmg` file and drag **Svaram** into your **Applications** folder.
3. Open **Svaram** from Applications or Launchpad.

> [!NOTE]
> **First-Time macOS Gatekeeper Notice:**  
> Because standalone GitHub Release builds may not be notarized with Apple yet, macOS Gatekeeper may prompt:  
> *"Svaram can't be opened because Apple cannot check it for malicious software"*.  
> **To approve:**
> 1. Open **System Settings → Privacy & Security**.
> 2. Scroll down to the **Security** section where it says *"Svaram was blocked from use because it is not from an identified developer."*
> 3. Click **Open Anyway** and enter your Mac password.
>
> *Or run this one-line command in Terminal to clear the download quarantine flag:*
> ```bash
> xattr -cr /Applications/Svaram.app
> ```

---

## How It Works in 3 Seconds

| Step | What You Do | What Happens |
| :--- | :--- | :--- |
| **1. Click** | Click into any text box in any app on your device. | Svaram notes the active app and text cursor context. |
| **2. Speak** | Press your shortcut key (**`Right Option ⌥`** by default on Mac) once and talk naturally. | A non-activating floating **"Svaram"** capsule appears at the bottom of your screen to show it is listening hands-free—no need to hold any key down. |
| **3. Done** | Press your shortcut key again when you finish speaking. | Svaram stops listening, formats what you said in a single pass, and **pastes it directly into your text box**. |

> **Hands-Free & Protected:** Press once to speak for as long as you want, and press again when done. You can also click **✓ Done** on the floating bar, press **Esc** while speaking (or click **✕** on the pill) to cancel, or press another key within `0.8s` of Option to let normal macOS Option chords pass through undisturbed. Once you stop speaking, Esc no longer cancels: only **✕** on the pill does. If the cloud call fails, Svaram retries once automatically and keeps that recording in memory for one-tap **Retry**, and quitting mid-dictation waits for it to paste first.

---

## What Svaram Does to Your Voice

Speak rough, unstructured thoughts out loud—even if you pause or change your mind mid-sentence—and Svaram turns them into clear writing.

### Example: Speaking a Prompt or Task

> **What you say out loud:**  
> *"Hey so we need to redesign the checkout page because people are dropping off at shipping, make sure the address form auto-completes and keep the order summary visible on mobile."*

> **What Svaram pastes for you (`Structured Prompt` / `Smart Contextual`):**
> **Role:** Work as a Senior Frontend Product Engineer focused on mobile checkout conversion.
> **Objective:** Redesign the checkout flow to reduce user drop-off during the shipping step.
> **Requirements & Constraints:**
> - Add address auto-completion to the shipping form.
> - Keep the order summary visible on mobile screens.
> **Verification:** Validate mobile checkout completion funnel end-to-end.

---

### Writing & Output Styles

Svaram provides **8 modes** out of the box:

| Style | Best For | What It Produces |
| :--- | :--- | :--- |
| **Smart Contextual** | Everyday workflow across coding IDEs, browsers, chat, and email | Infers active app, window title, cursor context, and spoken intent—adapting between Clean Questions, Agent Directives, Debug Briefs, Code Reviews, Agent Specs, Chat Messages, Notes, or Executive Emails. |
| **Polish** | Everyday messages, Slack, Teams & notes | Removes *"ums"*, resolves self-corrections, preserves technical casing, and keeps your natural voice. |
| **Direct Transcript** | Verbatim capture | Exact speech-to-text with punctuation and zero rewrite formatting. |
| **Structured Prompt** | AI assistants, task specs & project briefs | Adapts messy thoughts into clear prompt structures (Role, Objective, Context & Constraints, Verification) grounded in active window context. |
| **Key Points** | Meeting recaps & quick summaries | Turns long explanations into clean, scannable bullet points. |
| **Formal** | Client emails, reports & announcements | Rewrites casual speech into professional, business-ready prose. |
| **Short** | Quick replies & status updates | Condenses what you said into one or two crisp sentences. |
| **Long** | Articles, documentation & detailed notes | Expands brief spoken notes into well-written paragraphs. |

---

## Inside the App

Svaram is a calm workspace that follows your Mac's light or dark appearance, organized into four sections plus Setup:

1. **Studio:** A writing surface. Pick a mode (Smart, Direct, Polish, Prompt, or More), click **Dictate** or press your shortcut while Studio is open, and your words land at the cursor in the draft. **Format** reformats a selection without speaking, then **Copy** it anywhere.
2. **Transcripts:** Searchable timeline of past dictations with Copy, original speech, Enhance (speak more to extend a result), Delete, and **Rewrite as** any mode.
3. **Vocabulary:** Add personal names, project terms, and phonetic spellings so Svaram gets specialized vocabulary right every time.
4. **Preferences:** **Svaram Cloud Service** connectivity check, Output Modes and instructions, Appearance (System, Light, Dark), Usage (INR or USD), Shortcut (`Right Option`, `Left Option`, or `Fn / Globe`), and Transcript History (`30 Days`, `7 Days`, `24 Hours`, or `1 Hour`).
5. **Setup:** Opens on first launch to allow the microphone and pasting, choose a shortcut, and try a first dictation. Reopen it from the help button or **Help > Svaram Setup**.

---

## How Svaram Cloud Works

Svaram needs no API key. By default the app sends each recording to **Svaram Cloud**, a small hosted service in Mumbai (`bom1`) that forwards it to Google's `gemini-3.5-flash-lite` model and streams the formatted text straight back. People who prefer their own Gemini key can save it in Preferences; it lives in the macOS Keychain and the app then talks to Google directly.

```text
Svaram for Mac ──HTTPS──▶ Svaram Cloud (Vercel, Mumbai) ──HTTPS──▶ Gemini 3.5 Flash-Lite
                ◀──────────── formatted text, streamed ◀────────────
```

What Svaram Cloud does and does not do:

| Topic | Behavior |
| :--- | :--- |
| Storage | Keeps no audio, prompts or results. Each request logs only its route, status, timing and whether a personal key was used. |
| Scope | Accepts only the two calls the app makes (list models, stream one dictation) and only `gemini-3.5-flash-lite`. Every other path or model is refused before Google is contacted. |
| Abuse limits | 60 requests per minute per network, 8 MB per request, and an app key checked on every call once enabled. |
| Accounts (planned) | Sign up in the app, wait for approval, then use Svaram with per-user usage tracking. Not live yet. |

Technical details, the full request contract and deploy steps are in [`backend/README.md`](backend/README.md).

---

## Repository Layout

Each platform lives in a **self-contained directory** so engineers or coding agents can build, test, and package any OS independently from inside its folder:

| Directory | Purpose | Details |
| :--- | :--- | :--- |
| [`macos/`](macos/README.md) | **Active native macOS app** (SwiftUI 6 + AppKit, SwiftPM, Modular `App` / `Frontend` / `Backend` targets) | Build, test & UI validation from `cd macos` |
| [`backend/`](backend/README.md) | **Svaram Cloud** hosted Gemini proxy and web console (Next.js 16 on Vercel `bom1`, Node.js 24, Supabase-backed admin and account pages) | Install, test & build from `cd backend` |
| [`design-system/`](design-system/README.md) | **Visual showcase & copy source of truth** (`tokens.json` light and dark, 43 Lucide icons, Inter, brand mark, sync script) | Colors, typography, icon specs & OS copy guide |
| [`windows/`](windows/README.md) | **In development: .NET 10, WinUI 3 Windows 11 app** | Build & portable tests from `cd windows`; see [`windows/README.md`](windows/README.md) |
| [`android/`](android/README.md) | **Planned Android client** (deferred until macOS stabilizes) | Blueprint for future self-contained Kotlin/Compose build |

---

## Building from Source (macOS)

- **Prerequisites:** Xcode Command Line Tools (`xcode-select --install`), Swift 6, macOS 14+ Sonoma or Sequoia, Node.js 18+.

```bash
git clone https://github.com/DeepakGanapathi97/svaram.git
cd svaram/macos
swift test
./build_app.sh
```

(`./build_app.sh` compiles Release, signs with entitlements, swaps `/Applications/Svaram.app` cleanly, and launches it.)

### Building Svaram Cloud (`backend/`)

- **Prerequisites:** Node.js 24.

```bash
cd svaram/backend
npm ci
npm test
npm run build
```

Pull requests run the same checks in GitHub Actions (`.github/workflows/backend.yml`); Vercel deploys `main` to production.

---

## Frequently Asked Questions

<details>
<summary><strong>Does Svaram talk back to me like a voice assistant?</strong></summary>
<br />
No. Svaram is strictly a <strong>voice-to-text and prompt formatting tool</strong>. You speak, and Svaram writes cleanly into your active app—it never speaks out loud or interrupts your workflow.
</details>

<details>
<summary><strong>Where is my data stored?</strong></summary>
<br />
Your settings, personal vocabulary dictionary, and recording history stay on your own device—never in a Svaram database. Audio travels over HTTPS to Svaram Cloud and Google's Gemini API, and Svaram Cloud keeps none of it: no audio, prompts or results are stored on its servers. Google processes requests under the Gemini API terms. With <strong>Transcript History</strong>, macOS can automatically erase saved transcripts after 30 days, 7 days, 24 hours, or 1 hour.
</details>

<details>
<summary><strong>What if I only want Svaram to copy to my clipboard instead of auto-pasting?</strong></summary>
<br />
You can toggle <strong>Auto-Paste</strong> off anytime in <strong>Preferences</strong>. Your finished text is placed on your clipboard and shown at the top of the <strong>Studio</strong> and <strong>Transcripts</strong> views.
</details>

---

## License & Copyright

All rights reserved. Copyright (c) 2026 Deepak Ganapathi.  
Proprietary and confidential. Not licensed for public distribution or open-source use.
