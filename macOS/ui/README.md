# Svaram macOS UI Reference & Design Specification

This directory documents the visual identity, screen catalog, and design tokens for **Svaram macOS**. These specifications serve as the reference standard for the cross-platform clients (Android and Windows).

---

## 🎨 Visual Identity & Design Tokens

Svaram uses a warm, precise design language rooted in deep ink surfaces and warm amber accents:
- **Brand Mark:** Warm amber waveform-bars on ink (never multi-color sparkles or third-party palettes).
- **Amber Accent:** `#F2A649` (`accent.fill`) signifies active recording and primary interactive elements.
- **On-Amber Contrast:** Dark text/icons (`#110E1A` / `accent.onFill`) must always be used on amber fills (never white on amber, per UI/UX §4).
- **Dark Mode Support:** Window background follows the macOS system appearance (`#0E0C17` dark, `#FBFAFC` light).
- **Floating Pill:** Non-activating `NSPanel` (260 pt × 64 pt) centered horizontally 44 pt above the bottom dock margin, consistently styled in `#15121FEB` with 14 live audio waveform bars.

---

## ⌨️ Shortcut & Interaction Facts

- **Global Hotkey:** Press-to-toggle (press once to start listening, speak hands-free, press again to stop and insert).
- **Supported Hotkeys:** Right Option (`⌥ Right`, default), Left Option (`⌥ Left`), and Fn/Globe (`fn`).
- **Debounce & Guard:** Key-downs within 250 ms of starting are ignored; pressing another key within 800 ms cancels so system Option shortcuts remain intact.

---

## 🎙️ Output Modes (8 Canonical Modes)

1. **Smart Contextual** (default): Automatically detects frontmost app context (IDE, chat, email, browser) and applies optimal formatting without manual switching.
2. **Polish**: Corrects grammar, removes stutters/fillers, while preserving the user's natural phrasing and structure.
3. **Direct Transcript**: Verbatim transcription with zero rewriting, preserving spoken words exactly.
4. **Structured Prompt**: Formats speech into context and requirement specifications.
5. **Key Points**: Condenses speech into structured bullet summaries.
6. **Formal**: Refines speech for professional executive correspondence.
7. **Short**: Concise summary distillation.
8. **Long**: Thorough, unabridged long-form exposition.

---

## 📸 Screen Catalog

| Tab / View | Key Features |
|---|---|
| **Record** | Direct speech test input, frontmost app context banner, quick transformation testing. |
| **History** | Searchable timeline of up to 200 past dictations, retention options (1h, 24h, 7d default, 30d), copy, and Markdown rendering without raw syntax (BUG-04). |
| **Dictionaries** | Custom vocabulary terms (max 200 terms, max 48 characters each) to guide domain-specific accuracy. |
| **Wallet** | Prepaid minute balance display, trial expiration date, usage statistics, and direct top-up link. |
| **Settings** | Shortcut picker, auto-paste toggle, clipboard restore option, floating pill visibility, and prompt style customizations. |
| **Help** | Quick operating guide, shortcut breakdown, mode explanations, and privacy details. |
| **Status Pill** | Floating 260×64 HUD: Listening (live waveform), Processing (animated waveform), and Completed (1.2s auto-dismiss). |
