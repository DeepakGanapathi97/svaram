<div align="center">

<img src="assets/icons/svaram-icon-1024.png" alt="Svaram" width="116" height="116" />

# Svaram

### Voice to structured text. Speak naturally into any app.

Svaram turns your everyday speech into clean, polished writing or structured promptsâ€”and types it directly into whatever app you are using.

[![Platforms](https://img.shields.io/badge/Available%20on-macOS%20%E2%80%A2%20Android-18181B?style=flat-square)](#downloads--installation)
[![Zero Subscription](https://img.shields.io/badge/Pricing-Bring%20Your%20Own%20Key-F59E0B?style=flat-square)](#why-svaram)

[Downloads](#downloads--installation) â€¢ [How It Works](#how-it-works-in-3-seconds) â€¢ [What Svaram Does](#what-svaram-does-to-your-voice) â€¢ [App Tour](#inside-the-app) â€¢ [FAQ](#frequently-asked-questions)

</div>

---

## Why Svaram?

You speak **3Ã— faster** than you typeâ€”but raw voice dictation usually leaves behind messy run-on sentences, filler words (*"um", "like", "you know"*), and misspelled names.

**Svaram fixes that.** Instead of just transcribing words, Svaram understands what you mean, cleans it up into the exact style you want, and places the finished text right where your cursor is waiting.

- **Works Everywhere You Type:** Emails, Slack, Notion, Google Docs, Word, ChatGPT, Claude, Cursor, or any text box on your computer.
- **No Monthly Subscription:** You simply connect your own Google Gemini API keyâ€”no Svaram account or subscription required.
- **Stays Out of Your Way:** A tiny floating bar appears at the bottom of your screen only while you speak, then disappears the moment your text is pasted.

---

## Downloads & Installation

Pre-compiled, standalone binaries are published for every version on the **[Releases](https://github.com/DeepakGanapathi97/svaram/releases/latest)** page.

### macOS (Apple Silicon M1/M2/M3/M4 & macOS 14+)

| Platform | Download | Format | Description |
| :--- | :--- | :--- | :--- |
| **macOS (Apple Silicon)** | [**`Svaram-v1.0.0-macos-arm64.dmg`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | DMG Installer | Drag-and-drop installer for Apple Silicon Macs |
| **macOS (Portable)** | [**`Svaram-v1.0.0-macos-arm64.zip`**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | ZIP Archive | Standalone portable application bundle |

#### Standard macOS Install:
1. Download **`Svaram-v1.0.0-macos-arm64.dmg`** from the link above.
2. Open the downloaded `.dmg` file and drag **Svaram** into your **Applications** folder.
3. Open **Svaram** from Applications or Launchpad.

> [!NOTE]
> **First-Time macOS Gatekeeper Notice:**  
> Because Svaram is a standalone application, macOS Gatekeeper may prompt:  
> *"Svaram can't be opened because Apple cannot check it for malicious software"*.  
> **To approve:**
> 1. Open **System Settings â†’ Privacy & Security**.
> 2. Scroll down to the **Security** section where it says *"Svaram was blocked from use because it is not from an identified developer."*
> 3. Click **Open Anyway** and enter your Mac password.
>
> *Or run this one-line command in Terminal to clear the download quarantine flag:*
> ```bash
> xattr -cr /Applications/Svaram.app
> ```

---

### Android (Android 8.0 through Android 15+)

| Platform | Download | Format | Description |
| :--- | :--- | :--- | :--- |
| **Android (Universal APK)** | [**Svaram-v1.1.0-android.apk**](https://github.com/DeepakGanapathi97/svaram/releases/latest) | Standalone APK | Direct installable APK with Floating Pill, Quick Settings Tile & Direct IME hook |

1. Download **Svaram-v1.1.0-android.apk** onto your Android device.
2. Tap the file to install (enable *"Install unknown apps"* if prompted).
3. Open **Svaram**, connect your Google Gemini API key in Settings, and enable Accessibility & Overlay permissions to activate the floating pill and auto-typing into WhatsApp, Slack, Gmail, etc.

---
## How It Works in 3 Seconds

| Step | What You Do | What Happens |
| :--- | :--- | :--- |
| **1. Click** | Click into any text box in any app on your computer. | Svaram quietly notes where you are typing. |
| **2. Speak** | Press your shortcut key (**Right Option `âŒ¥`** on Mac) once and talk naturally. | A small floating **"Svaram"** bar appears at the bottom of your screen to show it is listening hands-free. No need to hold any key down! |
| **3. Done** | Press your shortcut key again when you finish speaking. | Svaram stops listening, polishes or structures what you said, and **pastes it directly into your text box**. |

> **Hands-Free & Seamless:** Press once to speak for as long as you want, and press again when done. You can also click **âœ“ Done Speaking** on the floating bar, or press **Esc** (or click **âœ•**) anytime to cancel.

---

## What Svaram Does to Your Voice

Speak rough, unstructured thoughts out loudâ€”even if you pause or change your mind mid-sentenceâ€”and Svaram turns them into clear writing.

### Example: Speaking a Prompt or Task

> **What you say out loud:**  
> *"Hey so we need to redesign the checkout page because people are dropping off at shipping, make sure the address form auto-completes and keep the order summary visible on mobile."*

> **What Svaram pastes for you (Structured Prompt mode):**
> - **Objective:** Redesign the checkout flow to reduce user drop-off during the shipping step.
> - **Key Requirements:**
>   - Add address auto-completion to the shipping form.
>   - Keep the order summary visible on mobile screens.

---

### 6 One-Click Writing Styles

You can pick your favorite default styleâ€”or switch any past recording into another style with a single click:

| Style | Best For | What It Produces |
| :--- | :--- | :--- |
| **Structured Prompt** | AI assistants, task specs & project briefs | Organizes messy thoughts into clear sections (*Objective, Context, Requirements*). |
| **Polish** | Everyday messages, Slack, Teams & notes | Removes *"ums"*, fixes grammar, and keeps your natural voice. |
| **Key Points** | Meeting recaps & quick summaries | Turns long explanations into clean, scannable bullet points. |
| **Formal** | Client emails, reports & announcements | Rewrites casual speech into professional, business-ready tone. |
| **Short** | Quick replies & status updates | Condenses what you said into one or two crisp sentences. |
| **Long** | Articles, documentation & detailed emails | Expands brief spoken notes into well-written paragraphs. |

---

## Inside the App

Svaram features a calm, distraction-free workspace organized into five simple sections:

### 1. Record
Your home base. It displays your **most recent recording** right at the top so you can review it, copy it, or switch its writing style (*Polish, Structured Prompt, Key Points, Formal, Short, Long*) with one click. You can also type or paste rough notes here to clean them up without speaking.

### 2. History
A searchable timeline of everything you have dictated. From any card in your history, you can:
- **Copy** the finished text with one click.
- Click **"See original"** to view the exact words you spoke vs. the polished version.
- Click any style pill to reformat an old recording into a new style on the spot.
- **Delete** individual recordings whenever you like.

### 3. Dictionaries
Tired of voice tools misspelling your name, your company, or industry terms? Add any word, name, brand, or abbreviation to your **Personal Dictionary** once, and Svaram will spell it right every time you speak.

### 4. Settings
Tailor Svaram to the way you work:
- **API Key:** Paste your Google Gemini API key and click **Save & Verify**. Once saved, your key is hidden behind a privacy mask so it is never visible on screen.
- **AI Model:** Defaults to **Gemini 3.5 Transcribe (Recommended)**â€”purpose-built for fast, accurate voice transcriptionâ€”with options to switch to Gemini 3.8 Flash or Pro anytime.
- **Default Prompt Format:** Choose how Svaram structures your prompts (*Standard Spec, Direct & Concise, Role â€¢ Task â€¢ Constraints, Full Spec*, or write your own custom template).
- **Shortcut Key:** Pick the shortcut key that feels most comfortable (**Right Option**, **Fn**, **Option + Space**, or **Control + Space** on Mac). Press once to speak hands-free, and press again when done to paste.
- **History Auto-Cleanup:** Choose how long your past recordings are kept (**30 Days**, **7 Days**, **24 Hours**, or **1 Hour**). Svaram automatically clears expired items in the background so the app always stays fast and lightweight.

### 5. How It Works
A built-in, plain-English quick guide inside the app so you never have to guess how a feature works.

---

## Building from Source

### Prerequisites
- **macOS:** Xcode Command Line Tools (`xcode-select --install`), macOS 14+ Sonoma or Sequoia.

### macOS Build:
```bash
git clone https://github.com/DeepakGanapathi97/svaram.git
cd svaram
chmod +x build_app.sh
./build_app.sh
open /Applications/Svaram.app
```

---

## Frequently Asked Questions

<details>
<summary><strong>Does Svaram talk back to me like a voice assistant?</strong></summary>
<br />
No. Svaram is strictly a <strong>voice-to-text and prompt writing tool</strong>. You speak, and Svaram writes cleanly into your active appâ€”it never speaks out loud or interrupts your workflow.
</details>

<details>
<summary><strong>Where is my data stored?</strong></summary>
<br />
Your settings, personal dictionary, and recording history are stored locally on your own computerâ€”never on a third-party Svaram server. Plus, with <strong>History Auto-Cleanup</strong>, you can set your history to automatically erase itself after 30 days, 7 days, 24 hours, or even 1 hour.
</details>

<details>
<summary><strong>What if I only want Svaram to copy to my clipboard instead of auto-pasting?</strong></summary>
<br />
You can toggle <strong>Auto-Paste</strong> on or off anytime in <strong>Settings</strong>. Even when Auto-Paste is on, your latest text is always available in your clipboard and at the top of the <strong>Record</strong> tab.
</details>

---

## License & Copyright

All rights reserved. Copyright (c) 2026 Deepak Ganapathi.  
Proprietary and confidential. Not licensed for public distribution or open-source use.
