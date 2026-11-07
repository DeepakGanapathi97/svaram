# Svaram UI Reference Guide for Windows Implementation

This directory contains high-resolution reference captures of the **Svaram macOS** interface. These screens serve as the canonical visual and interaction design reference for the **Windows (WPF / WinUI)** implementation located in `windows/Svaram.Windows/`.

---

## 📸 Screen Catalog

### 1. Main Hub Window

| # | Screen File | Tab / View | Description |
|---|---|---|---|
| **01** | `01_record_tab.png` | **Record** | Active shortcut indicator (`⌥ Space` toggle), style selection pills (*Polish, Clean Transcript, Structured Prompt, Notes, Email*), and last recording comparison card showing original speech vs. polished output with copy action. Sidebar is clean with no redundant bottom cards. |
| **02** | `02_history_tab.png` | **History** | Searchable timeline of past dictations with relative timestamps, output style badges, quick re-formatting buttons, copy, and deletion actions. |
| **03** | `03_dictionaries_tab.png` | **Dictionaries** | Custom phonetic vocabulary dictionary allowing users to add specialized terms, acronyms, and names with quick-add bar and chip removal. |
| **04** | `04_settings_compact_default.png` | **Settings (Default)** | Compact, clean settings view. Collapsible accordions are collapsed by default so the user can easily reach the bottom of the page. Shows API key input, active model summary, active style summary, hands-free toggle banner, and history retention. |
| **05** | `05_settings_model_selector_expanded.png` | **Settings (AI Engine)** | Pre-configured dual-model pipeline view displaying Gemini 3.5 Transcribe as the dedicated speech-to-text engine and Gemini 3.5 Flash-Lite with minimal thinking for text rewriting, with all model selection controls removed for zero user cognitive load. |
| **06** | `06_settings_style_presets_expanded.png` | **Settings (Style Presets)** | Expanded style customization showing structure and tone controls for Polish and Structured modes. |
| **07** | `07_settings_prompt_editor_expanded.png` | **Settings (Prompt Editor)** | Monospace template editor allowing advanced customization of the Gemini system instructions. |
| **08** | `08_settings_shortcuts_and_diagnostics_expanded.png` | **Settings (Shortcuts & Diagnostics)** | Push-to-talk shortcut selector (`⌥ Space`, `⌃ Space`, `⌘⇧ Space`), auto-paste toggle, and system permission diagnostic pills (Microphone & Accessibility). |
| **09** | `09_how_it_works_tab.png` | **How It Works** | Built-in plain-English quick guide, hands-free shortcut instructions, style modes breakdown, and dictionary tips. |

---

### 2. Floating HUD Status Pill

The floating status pill appears centered at the bottom of the screen when dictating. It has an ultra-clean capsule layout with a subtle cyan/purple gradient glow and a completely transparent background (zero shadow or window artifact borders).

| # | Screen File | HUD State | Description |
|---|---|---|---|
| **10** | `10_floating_pill_listening.png` | **Listening (Hands-Free)** | Displayed while recording. Shows live pulsing waveform visualizer, recording indicator, and active mode label. User presses the shortcut once to start, speaks hands-free, and presses again to stop. |
| **11** | `11_floating_pill_processing.png` | **Processing (Dynamic Text)** | Displayed while Gemini processes the audio. Displays an animated spinner and **dynamic mode-aware text** (e.g. *"Polishing text..."*, *"Structuring prompt..."*, *"Drafting notes..."*) matching the user's selected mode. |
| **12** | `12_floating_pill_completed.png` | **Completed / Pasted** | Green checkmark and confirmation message (*"Polished & Pasted"* or *"Transcript Copied"*). Auto-dismisses after 1.2 seconds. |

---

## 🎨 Design System & Visual Tokens for Windows Parity

When implementing the Windows interface in `windows/Svaram.Windows/Views/`, adhere to the following design system tokens:

### Color Palette

| Token Name | Light Mode Hex | Dark Mode Hex | Usage |
|---|---|---|---|
| `WindowBackground` | `#FFFFFF` | `#121212` | Main window content background |
| `SidebarBackground` | `#F8F9FA` | `#18181B` | Left navigation sidebar background |
| `CardBackground` | `#FFFFFF` | `#1F1F23` | Content cards and elevated containers |
| `BorderColor` | `#E4E4E7` | `#27272A` | Card borders, dividers, chip outlines |
| `TextPrimary` | `#18181B` | `#F4F4F5` | Headings, primary labels, main text |
| `TextSecondary` | `#71717A` | `#A1A1AA` | Subtitles, timestamps, helper text |
| `AccentPrimary` | `#0B57D0` | `#3B82F6` | Primary buttons, active tab indicators, selected pills |
| `AccentLight` | `#EDF2FA` | `#1E293B` | Selected tab background, subtle hover states |
| `SuccessGreen` | `#10B981` | `#34D399` | Completion checkmarks, active status badges |
| `WaveformGlow` | `#06B6D4` / `#8B5CF6` | `#22D3EE` / `#A78BFA` | HUD pill gradient border and dynamic waveform |

### Typography

- **Windows Font Family:** `Segoe UI Variable Text`, `Segoe UI`, or system default font.
- **Monospace Font:** `Consolas`, `Cascadia Code`, or system monospace font for prompt templates.
- **Scale:**
  - Page Titles: 20pt / Semibold
  - Section Headers: 14pt / Semibold
  - Body Text: 12pt / Regular
  - Captions / Metadata: 10pt / Regular
  - Keyboard Shortcut Badges: 11pt / Medium

### Dimensions & Metrics

- **Hub Main Window:** 860px width × 600px height (minimum); auto-scaling content with vertical scrollbar.
- **Sidebar Width:** 220px fixed width.
- **Card Corner Radius:** 10px to 12px.
- **Button / Pill Corner Radius:** 6px (standard controls) or 16px (full capsule pills).
- **Floating HUD Pill:** 360px width × 48px height, capsule corner radius 24px, centered horizontally at bottom of primary display.

---

## ⚡ Key Interaction Rules for Windows

1. **Hands-Free Toggle Mode:**
   - Press the global hotkey once to start dictation (`Listening`).
   - User does **not** need to hold the hotkey down.
   - Press the hotkey again to finish speaking and trigger processing (`Processing`).
2. **Dynamic HUD Status Messaging:**
   - The processing message on the HUD pill must reflect the active mode:
     - `Polish` $\rightarrow$ *"Polishing text..."*
     - `Structured Prompt` $\rightarrow$ *"Structuring prompt..."*
     - `Clean Transcript` $\rightarrow$ *"Cleaning transcript..."*
     - `Notes` $\rightarrow$ *"Drafting notes..."*
     - `Email` $\rightarrow$ *"Composing email..."*
3. **Model Selection Deduplication:**
   - In the Settings model picker, the currently active model is displayed prominently at the top with an `Active` badge.
   - The dropdown / selection list of alternative models **must not** contain the currently active model.
   - Selecting a new model immediately updates the global state store and notifies all dependent views.
4. **Collapsible Accordions in Settings:**
   - Settings sections (Model Picker, Style Presets, Prompt Editor, Advanced Shortcuts) must be collapsible to preserve vertical screen space and keep controls easily reachable.
