<div align="center">

<img src="assets/icons/svara-icon-1024.png" alt="Svara" width="116" height="116" />

# Svara

### Voice to structured text. Speak naturally into any app.

Svara turns your everyday speech into clean, polished writing or structured prompts—and types it directly into whatever app you are using.

[![Platforms](https://img.shields.io/badge/Available%20on-macOS%20%E2%80%A2%20Windows%20%E2%80%A2%20Android-18181B?style=flat-square)](#getting-started)
[![Zero Subscription](https://img.shields.io/badge/Pricing-Free%20%26%20Open%20Source%20(Bring%20Your%20Own%20Key)-F59E0B?style=flat-square)](#why-svara)
[![License: MIT](https://img.shields.io/badge/License-MIT-15803D?style=flat-square)](LICENSE)

[How It Works](#how-it-works-in-3-seconds) • [What Svara Does](#what-svara-does-to-your-voice) • [App Tour](#inside-the-app) • [Getting Started](#getting-started) • [FAQ](#frequently-asked-questions)

</div>

---

## Why Svara?

You speak **3× faster** than you type—but raw voice dictation usually leaves behind messy run-on sentences, filler words (*"um", "like", "you know"*), and misspelled names.

**Svara fixes that.** Instead of just transcribing words, Svara understands what you mean, cleans it up into the exact style you want, and places the finished text right where your cursor is waiting.

- **Works Everywhere You Type:** Emails, Slack, Notion, Google Docs, Word, ChatGPT, Claude, Cursor, or any text box on your computer.
- **No Monthly Subscription:** Svara is 100% free and open source. You simply connect your own Google Gemini API key—no Svara account or login required.
- **Stays Out of Your Way:** A tiny floating bar appears at the bottom of your screen only while you speak, then disappears the moment your text is pasted.

---

## How It Works in 3 Seconds

| Step | What You Do | What Happens |
| :--- | :--- | :--- |
| **1. Click** | Click into any text box in any app on your computer. | Svara quietly notes where you are typing. |
| **2. Speak** | Hold down your shortcut key (**Right Option `⌥`** on Mac, **Right Alt** on Windows) and talk naturally. | A small floating **"Svara"** bar appears at the bottom of your screen to show it is listening. |
| **3. Release** | Let go of the key when you finish your thought. | Svara polishes or structures what you said and **pastes it directly into your text box**. |

> **Tip for longer thoughts:** Double-tap your shortcut key to lock recording on hands-free. When you are done speaking, press the key once more (or click **✓** on the floating bar). Press **Esc** (or click **✕**) anytime to cancel.

---

## What Svara Does to Your Voice

Speak rough, unstructured thoughts out loud—even if you pause or change your mind mid-sentence—and Svara turns them into clear writing.

### Example: Speaking a Prompt or Task

> **What you say out loud:**  
> *"Hey so we need to redesign the checkout page because people are dropping off at shipping, make sure the address form auto-completes and keep the order summary visible on mobile."*

> **What Svara pastes for you (Structured Prompt mode):**
> - **Objective:** Redesign the checkout flow to reduce user drop-off during the shipping step.
> - **Key Requirements:**
>   - Add address auto-completion to the shipping form.
>   - Keep the order summary visible on mobile screens.

---

### 6 One-Click Writing Styles

You can pick your favorite default style—or switch any past recording into another style with a single click:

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

Svara features a calm, distraction-free workspace organized into five simple sections:

### 1. Record
Your home base. It displays your **most recent recording** right at the top so you can review it, copy it, or switch its writing style (*Polish, Structured Prompt, Key Points, Formal, Short, Long*) with one click. You can also type or paste rough notes here to clean them up without speaking.

### 2. History
A searchable timeline of everything you have dictated. From any card in your history, you can:
- **Copy** the finished text with one click.
- Click **"See original"** to view the exact words you spoke vs. the polished version.
- Click any style pill to reformat an old recording into a new style on the spot.
- **Delete** individual recordings whenever you like.

### 3. Dictionaries
Tired of voice tools misspelling your name, your company, or industry terms? Add any word, name, brand, or abbreviation to your **Personal Dictionary** once, and Svara will spell it right every time you speak.

### 4. Settings
Tailor Svara to the way you work:
- **API Key:** Paste your Google Gemini API key and click **Save & Verify**. Once saved, your key is hidden behind a privacy mask so it is never visible on screen.
- **AI Model:** Defaults to **Gemini 3.5 Transcribe (Recommended)**—purpose-built for fast, accurate voice transcription—with options to switch to Gemini 3.8 Flash or Pro anytime.
- **Default Prompt Format:** Choose how Svara structures your prompts (*Standard Spec, Direct & Concise, Role • Task • Constraints, Full Spec*, or write your own custom template).
- **Shortcut Key:** Pick the Push-to-Talk key that feels most comfortable (**Right Option**, **Fn**, **Right Command**, or **Control + Space** on Mac; **Right Alt**, **Left Alt**, or **Right Ctrl** on Windows).
- **History Auto-Cleanup:** Choose how long your past recordings are kept (**30 Days**, **7 Days**, **24 Hours**, or **1 Hour**). Svara automatically clears expired items in the background so the app always stays fast and lightweight.

### 5. How It Works
A built-in, plain-English quick guide inside the app so you never have to guess how a feature works.

---

## Getting Started

### Step 1: Get a Free Gemini API Key
1. Visit **[Google AI Studio](https://aistudio.google.com/app/apikey)** and sign in with your Google account.
2. Click **Create API Key** and copy it.

### Step 2: Install & Launch Svara

#### On Mac (macOS 14+)
1. Download or clone this repository, open **Terminal** in the folder, and run:
   ```bash
   ./build_app.sh
   open -a /Applications/Svara.app
   ```
2. Open **Svara → Settings**, paste your API key, and click **Save & Verify**.
3. When prompted by macOS, allow **Microphone** access (to hear your voice) and **Accessibility** access in *System Settings → Privacy & Security → Accessibility* (so Svara can paste directly into your apps).

#### On Windows (Windows 10 & 11)
1. Open **PowerShell** in the `windows` folder and run:
   ```powershell
   .\build_windows.ps1
   .\dist\Svara.exe
   ```
2. Open **Svara → Settings**, paste your API key, and click **Save & Verify**.

---

## Frequently Asked Questions

<details>
<summary><strong>Does Svara talk back to me like a voice assistant?</strong></summary>
<br />
No. Svara is strictly a <strong>voice-to-text and prompt writing tool</strong>. You speak, and Svara writes cleanly into your active app—it never speaks out loud or interrupts your workflow.
</details>

<details>
<summary><strong>Where is my data stored?</strong></summary>
<br />
Your settings, personal dictionary, and recording history are stored locally on your own computer—never on a third-party Svara server. Plus, with <strong>History Auto-Cleanup</strong>, you can set your history to automatically erase itself after 30 days, 7 days, 24 hours, or even 1 hour.
</details>

<details>
<summary><strong>What if I only want Svara to copy to my clipboard instead of auto-pasting?</strong></summary>
<br />
You can toggle <strong>Auto-Paste</strong> on or off anytime in <strong>Settings</strong>. Even when Auto-Paste is on, your latest text is always available in your clipboard and at the top of the <strong>Record</strong> tab.
</details>

---

## Contributing & License

Want to help improve Svara or build new features? See our [Contributor Guide](CONTRIBUTING.md).

Svara is open-source software licensed under the [MIT License](LICENSE).
