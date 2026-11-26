<div align="center">

<img src="assets/icons/svaram-icon-1024.png" alt="Svaram" width="116" height="116" />

# Svaram

### Voice to structured text. Speak naturally into any app.

Svaram turns your everyday speech into clean, polished writing or structured prompts—and places it directly into whatever app you are using.

[![Platforms](https://img.shields.io/badge/Available%20on-macOS%20%E2%80%A2%20Android-18181B?style=flat-square)](#downloads--installation)
[![Zero Config](https://img.shields.io/badge/Setup-Zero%20Config%20Edge%20Proxy%20%E2%80%A2%20Optional%20BYOK-F59E0B?style=flat-square)](#why-svaram)

[Downloads](#downloads--installation) • [How It Works](#how-it-works-in-3-seconds) • [What Svaram Does](#what-svaram-does-to-your-voice) • [App Tour](#inside-the-app) • [FAQ](#frequently-asked-questions)

</div>

---

## Why Svaram?

You speak **3× faster** than you type—but raw voice dictation usually leaves behind messy run-on sentences, filler words (*"um", "like", "you know"*), and misspelled names.

**Svaram fixes that.** Instead of just transcribing words, Svaram understands the active app context, cleans up your speech into the exact style you need, and places the finished text right where your cursor is waiting.

- **Works Everywhere You Type:** Emails, Slack, Notion, Google Docs, Word, ChatGPT, Claude, Antigravity, Cursor, or any text box on your computer or phone.
- **Zero-Key Setup or Bring Your Own Key:** Works out of the box via Svaram's stateless Vercel Serverless Edge Proxy (`svaram-admin-console.vercel.app/api/v1/gemini`), or plug in your own Google Gemini API key (BYOK) in Settings for direct TLS 1.3 requests.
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

### Android (Android 13+ / API 33+, Target Android 15)

| Platform | Download | Format | Description |
| :--- | :--- | :--- | :--- |
| **Android (APK)** | [**`Svaram-v1.1.0-android.apk`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | Standalone APK | Direct installable APK with Floating Pill, Quick Settings Tile & Accessibility/IME paste bridge |

1. Download **`Svaram-v1.1.0-android.apk`** onto your Android 13+ device.
2. Tap the file to install (enable *"Install unknown apps"* if prompted).
3. Open **Svaram**, save your Google Gemini API key in Settings, and enable Display Over Other Apps & Accessibility permissions to activate the floating pill and auto-insertion into WhatsApp, Slack, Gmail, and browsers.

---

## How It Works in 3 Seconds

| Step | What You Do | What Happens |
| :--- | :--- | :--- |
| **1. Click** | Click into any text box in any app on your device. | Svaram notes the active app and text cursor context. |
| **2. Speak** | Press your shortcut key (**`Right Option ⌥`** by default on Mac) once and talk naturally. | A non-activating floating **"Svaram"** capsule appears at the bottom of your screen to show it is listening hands-free—no need to hold any key down. |
| **3. Done** | Press your shortcut key again when you finish speaking. | Svaram stops listening, formats what you said in a single pass with **Gemini 3.5 Flash-Lite**, and **pastes it directly into your text box**. |

> **Hands-Free & Protected:** Press once to speak for as long as you want, and press again when done. You can also click **✓ Done Speaking** on the floating bar, press **Esc** (or click **✕**) anytime to cancel, or press another key within `0.8s` of Option to let normal macOS Option chords pass through undisturbed.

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

macOS provides **8 modes** out of the box (while Android v1.0.0 includes the 6 core formatting modes):

| Style | Platform | Best For | What It Produces |
| :--- | :--- | :--- | :--- |
| **Smart Contextual** | macOS | Everyday workflow across coding IDEs, browsers, chat, and email | Infers active app, window title, cursor context, spoken intent, and dynamic *"Work as..."* personas—adapting between Clean Questions, Agent Directives, Debug Briefs, Code Reviews, Agent Specs, Chat Messages, Notes, or Executive Emails. |
| **Polish** | macOS, Android | Everyday messages, Slack, Teams & notes | Removes *"ums"*, resolves self-corrections, preserves technical casing, and keeps your natural voice. |
| **Direct Transcript** | macOS | Verbatim capture | Exact speech-to-text with punctuation and zero rewrite formatting. |
| **Structured Prompt** | macOS, Android | AI assistants, task specs & project briefs | Adapts messy thoughts into clear prompt structures (Role, Objective, Context & Constraints, Verification) grounded in active window context. |
| **Key points** | macOS, Android | Meeting recaps & quick summaries | Turns long explanations into clean, scannable bullet points. |
| **Formal** | macOS, Android | Client emails, reports & announcements | Rewrites casual speech into professional, business-ready prose. |
| **Short** | macOS, Android | Quick replies & status updates | Condenses what you said into one or two crisp sentences. |
| **Long** | macOS, Android | Articles, documentation & detailed notes | Expands brief spoken notes into well-written paragraphs. |

---

## Inside the App

Svaram features a calm, light workspace organized into five sections:

### 1. Record
Your home base. It shows your active shortcut indicator, live recording button with waveform levels, Quick Compose text cleanup (refine typed or pasted rough notes via **Enhance** without speaking), and your **most recent recording** with one-click copy or style switching.

### 2. History
A searchable timeline of your past dictations (auto-cleaned on your schedule). From any card in your history, you can:
- **Copy** the finished text with one click.
- Click **"See original"** to compare your spoken transcript against the formatted output.
- Click any style pill to reformat an earlier recording into another style on the spot, or run **Enhance**.
- **Delete** individual recordings anytime.

### 3. Dictionaries
Add names, brands, project terms, and abbreviations to your **Personal Dictionary** so Svaram spells specialized vocabulary accurately on every turn.

### 4. Settings
Tailor Svaram to your workflow:
- **API Routing (Zero-Key Default or Optional BYOK):** Out of the box, macOS routes requests cleanly through Svaram's Managed Edge Proxy with a one-click **Test Connection** check. Prefer your own quota? Expand the optional **API Key Override (BYOK)** card, paste your Google Gemini key, and click **Save & Verify** to store it in encrypted macOS Keychain (`com.deepakganapathi.svaram`) (or Android `EncryptedSharedPreferences`).
- **AI Engine & Cost Telemetry:** macOS uses a fixed single-pass **Gemini 3.5 Flash-Lite** (`gemini-3.5-flash-lite`) pipeline for predictable latency and low cost, with live words-per-minute (WPM) and USD/INR cost tracking (auto-detects INR in India with live ExchangeRate-API / ECB rates). Android also lets you inspect or pick verified Gemini models.
- **Appearance & Design System:** Warm Stone Light (`#F5F4F0`) Hub paired with an obsidian acoustic capture deck and floating pill (`#12141A`) powered by `SvaramTokens` and `31` vector icons generated from `design/`.
- **Output Formatting & Prompt Editor:** Choose your default mode, switch formatting presets (including **Custom Prompt Structure**), or customize instructions per mode.
- **Shortcut Key & Permissions (macOS):** Pick **`Right Option` (`⌥ Right`, default)**, **`Left Option` (`⌥ Left`)**, or **`Fn / Globe` (`🌐`)**, configure **Auto-Paste**, **Restore Clipboard**, and **Floating Pill**, and verify Microphone / Accessibility permissions (including one-click **Reset & Re-Authorize TCC** after local rebuilds).
- **History Auto-Cleanup:** Automatically expire saved history after **30 Days**, **7 Days**, **24 Hours**, or **1 Hour**.

### 5. How It Works
A built-in, plain-English quick guide inside the app so you can verify shortcuts, modes, and privacy boundaries anytime.

---

## Building from Source

### Prerequisites
- **macOS:** Xcode Command Line Tools (`xcode-select --install`), Swift 6, macOS 14+ Sonoma or Sequoia, Node.js 18+ (for token checks & E2E scripts).

### macOS Build & Test
```bash
git clone https://github.com/DeepakGanapathi97/svaram.git
cd svaram
node scripts/design/build.mjs --check
swift run SvaramUnitTests
chmod +x build_app.sh
./build_app.sh
```
(`./build_app.sh` builds, signs, installs, and launches `/Applications/Svaram.app`.)

For Android builds (`Android/`, JDK 17 + Android SDK 35) and detailed architecture/testing SOPs, see [`docs/`](docs/).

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
Your settings, personal dictionary, and recording history stay on your own device—never in a Svaram database. Spoken audio is sent over HTTPS TLS either through Svaram's stateless Vercel Serverless Edge Proxy (zero retention) or directly to Google's official Gemini API when using a personal BYOK key. With <strong>History Auto-Cleanup</strong>, macOS can automatically erase history after 30 days, 7 days, 24 hours, or 1 hour.
</details>

<details>
<summary><strong>What if I only want Svaram to copy to my clipboard instead of auto-pasting?</strong></summary>
<br />
You can toggle <strong>Auto-Paste</strong> off anytime in <strong>Settings</strong>. Your finished text is placed on your clipboard and shown at the top of the <strong>Record</strong> and <strong>History</strong> tabs.
</details>

---

## License & Copyright

All rights reserved. Copyright (c) 2026 Deepak Ganapathi.  
Proprietary and confidential. Not licensed for public distribution or open-source use.
