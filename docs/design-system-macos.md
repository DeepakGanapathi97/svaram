# Svaram Master Design System Specification (macOS & Cross-Platform Canonical Reference)

**Document Status:** Master Source of Truth  
**Version:** 1.2.0  
**Target Platform:** macOS 14.0+ (Sonoma & Sequoia) — Apple Silicon (arm64) & Intel (x86_64)  
**Cross-Platform Parity Target:** Windows (WPF / .NET 8 / WinUI) in `windows/Svaram.Windows/`  
**Reference UI Captures:** `macos/ui/` (`01_record_tab.png` through `12_floating_pill_completed.png`)  
**Design Lineage:** Google AI Edge Eloquent (Calm Desktop Canvas) + Wispr Flow (Ambient Non-Activating HUD) + Apple Human Interface Guidelines (macOS HIG)

---

## 1. Executive Summary & Design Vision

**Svaram** is an ultra-lightweight, native voice dictation and prompt-structuring engine. Unlike heavy legacy dictation suites or local LLM wrappers that consume gigabytes of unified memory and exhaust battery life, Svaram operates as a **zero-overhead native hardware bridge**. It intercepts speech across any text field on your computer, transcribes and structures it via cloud models (Google Gemini API via Bring-Your-Own-Key), and pastes the output directly at the active cursor without stealing window focus.

The user interface is architected around two complementary modalities:
1. **The Ambient Voice HUD (`StatusPillWindow`):** A transient, non-activating floating capsule at the bottom of the active display. It appears during speech, delivers real-time acoustic feedback, displays dynamic mode-aware processing states, confirms pasting, and auto-dismisses in 1.2 seconds.
2. **The Desktop Management Studio (`HubWindowView`):** A distraction-free desktop workspace inspired by **Google AI Edge Eloquent**. It features a clean 248pt white sidebar, an inset `#F3F5F9` canvas with 24pt continuous rounded corners, pill-shaped navigation, structured dictation cards, and progressive disclosure accordions in Settings.

```
+---------------------------------------------------------------------------------------------------+
|  Svaram Dual-Interface Operating Model                                                           |
+---------------------------------------------------------------------------------------------------+
|                                                                                                   |
|  [1] Ambient Voice HUD (Non-Activating NSPanel)                                                  |
|  +---------------------------------------------------------------------------------------------+  |
|  |  (•) Svaram     | | | | | | | | (Acoustic Waveform)       [✓ Done & Paste]    [✕ Cancel]   |  |
|  +---------------------------------------------------------------------------------------------+  |
|  - Window Level: .statusBar | Style: .nonactivatingPanel | Zero Focus Loss                        |
|  - Placement: Screen visibleFrame.midX, elevated 44pt above bottom Dock/bezel                     |
|  - Visuals: Dark Capsule (#171921, 96% alpha), cyan/purple gradient border, zero window shadow   |
|                                                                                                   |
|  [2] Desktop Management Studio (NSWindow - 1040x700 Centered)                                    |
|  +---------------------------------------------------------------------------------------------+  |
|  | Sidebar (248pt, #FFFFFF)        | Inset Stage (12pt inset, #F3F5F9 fill, 24pt continuous R)  |  |
|  | - Svaram (28pt Rounded Bold)    | ---------------------------------------------------------  |  |
|  | ( ) Record                      | [Active View Content Router]                               |  |
|  | ( ) History                     | - Record: Mic Studio, Style Pills, Latest Dictation Card   |  |
|  | ( ) Dictionaries                | - History: Search Bar, Grouped Date Timeline Cards        |  |
|  | ( ) Settings                    | - Dictionaries: Add Word Capsule, Custom Vocabulary Chips  |  |
|  | ( ) How It Works                | - Settings: Progressive Accordions (Models, Presets, TCC)  |  |
|  | (Clean whitespace - no clutter) | - How It Works: Plain-English System Guides                |  |
|  +---------------------------------------------------------------------------------------------+  |
+---------------------------------------------------------------------------------------------------+
```

### Core Design Tenets
- **Zero Focus Hijacking:** The application must **never** steal focus from the user's active cursor in Xcode, Cursor, VS Code, Slack, Chrome, or Terminal. Activating the app would deselect the cursor and break direct `⌘V` paste.
- **Seamless Hands-Free Dictation:** Tap the global hotkey once (`⌥ Option` or `⌥ Space`) to begin recording hands-free. Speak naturally without holding any key down. Tap again to finish and paste. Press `Esc` or click `✕` anytime to cancel.
- **Progressive Disclosure & Vertical Compactness:** Settings are organized into collapsible accordions (Model Picker, Style Presets, Prompt Editor, Diagnostics). Critical retention controls remain reachable without excessive vertical scrolling.
- **Contextual Model Deduplication:** In model selection, the active model is pinned at the top with an `Active` badge; the dropdown selector deduplicates and completely excludes the active model from the selectable alternative options.
- **Platform Integrity & Native Ergonomics:** Native Swift 6 + SwiftUI + AppKit on macOS, paired with native WPF / .NET 8 on Windows. Standard menu shortcuts (`⌘Z`, `⌘X`, `⌘C`, `⌘V`, `⌘A`), Keychain encryption (`kSecClassGenericPassword`), and TCC permission recovery.

---

## 2. Screen-by-Screen Visual Catalog & UI Blueprint

Every screen in Svaram is captured at high resolution in `macos/ui/`. The following catalog defines the exact layout, metrics, controls, and behavioral specifications for each screen.

### 2.1 Screen 01: Record & Structure Tab (`01_record_tab.png`)

![Record Tab](file:///c:/Users/ganap/Downloads/projects/svaram/macos/ui/01_record_tab.png)

#### Layout & Metrics
- **Canvas Header:** `"Record & Structure"` (28pt Regular, `#1F1F1F`).
- **Card 1: Recording Studio (`EloquentCardStyle`, R=16pt continuous, white fill, 24pt padding):**
  - **Active Shortcut Badge:** Capsule container (`#EDF2FA` fill) with keyboard icon and text `"Shortcut: Option (⌥)"` (13pt Semibold).
  - **Center Mic Button:**
    - Outer Halo: 92×92pt circle (`#C2E7FF` at 65% opacity when idle; `#EF4444` at 14% opacity when recording).
    - Inner Mic Disc: 68×68pt circle (`#0B57D0` when idle; `#DC2626` when recording) with soft drop shadow (`radius: 10, y: 4`).
    - Icon: SF Symbol `mic.fill` or `stop.fill` in pure white (26pt Semibold).
  - **Instructional Microcopy:**
    - Primary: `"Press Option (⌥) anywhere on your Mac, or click the mic above"` (14pt Medium, `#1F1F1F`).
    - Subtitle: `"Your spoken words are structured and automatically pasted into your active text box."` (12.5pt Regular, `#747775`).
  - **Horizontal Divider:** 1pt `#F3F5F9`.
  - **Default Output Style Selector:**
    - Label: `"Default Output Style When You Speak:"` (12.5pt Semibold, `#747775`).
    - 6 Capsule Mode Pills: `Structured Prompt`, `Polish`, `Key points`, `Formal`, `Short`, `Long`.
    - Active Pill: Solid `#121212` charcoal fill, pure white text.
    - Inactive Pills: White fill, 1pt `#C4C7C5` border, `#1F1F1F` text.
    - Dynamic summary caption explaining the currently active mode.
- **Card 2: Quick Text-to-Prompt Box (R=16pt, white fill, 20pt padding):**
  - **Header:** `"Or Type / Paste Rough Thoughts to Structure"` (14pt Semibold) on left; Action Button `"✦ Structure as [Mode]"` (black capsule, white text, 12.5pt Semibold) on right.
  - **Input Box:** Inset `#F3F5F9` text field (R=10pt, 12pt padding, 14pt regular text) with placeholder `"Type messy notes here to test Svaram's Gemini structuring without speaking..."`. Supports `Enter` key submission.
- **Card 3: Latest Dictation Section:**
  - Section title: `"Latest Dictation"` (15pt Bold, `#1F1F1F`).
  - Embeds the full `EloquentHistoryCard` of the most recent recording.

---

### 2.2 Screen 02: Dictation History Tab (`02_history_tab.png`)

![History Tab](file:///c:/Users/ganap/Downloads/projects/svaram/macos/ui/02_history_tab.png)

#### Layout & Metrics
- **Canvas Header:** `"Dictation History"` (28pt Regular). If recording is in progress, the header displays right-aligned action buttons: `"✓ Done Speaking"` (blue capsule) and `"Close"` (white capsule).
- **Search Bar:**
  - Full-width pill container (`height: 46pt`, Capsule shape, white fill, horizontal padding 18pt).
  - Leading SF Symbol `magnifyingglass` (15pt Semibold, `#1F1F1F`).
  - Search placeholder: `"Search for a previous dictation..."` (14.5pt regular).
  - Trailing `✕` clear button when text is present.
- **Timeline Date Grouping:**
  - Section Headers: Format `"EEE, MMM d, yyyy"` (e.g. `"Sun, Oct 18, 2026"`), 15pt Bold, `#1F1F1F`, top padding 4pt.
- **History Card (`EloquentHistoryCard`, R=16pt, white fill, 22pt padding):**
  - **Metadata Row:**
    - Left: Timestamp and duration (`"03:19 PM | 00:22"`), 12.5pt regular `#747775`.
    - App Context Badge: `"• Antigravity"` or `"• Cursor"`, 12pt medium `#747775`.
    - Right: Action icons (`16pt` spacing):
      - Copy Button (`doc.on.doc`): Clicking transforms icon to green `checkmark` and displays `"Copied"` badge for 2 seconds.
      - Re-record Button (`mic.badge.plus`): Starts a new voice session.
      - Delete Button (`trash`): Deletes item from SQLite / local array with fade-out animation.
  - **Main Dictation Body:**
    - 14.5pt Semibold, `#1F1F1F`, `lineSpacing: 4pt`, `.textSelection(.enabled)`.
    - Supports Markdown bolding (`**Role:**`, `**Task:**`, bullet points).
    - In-progress transformation state displays `ProgressView().controlSize(.small)` + `"Transforming with Gemini..."`.
  - **Expandable Original Toggle:**
    - Underlined link button: `"See original"` / `"Hide original"` (12.5pt Regular, `#1F1F1F`).
    - When active, replaces the formatted prompt with the verbatim spoken transcript.
  - **Horizontal Re-Styling Pill Deck:**
    - Scrollable horizontal row of all 6 style pills (`Polish`, `Structured Prompt`, `Key points`, `Formal`, `Short`, `Long`).
    - Clicking any pill re-invokes Gemini asynchronously, caches the variant in `record.variants[mode]`, and updates the card display without modifying the original transcript.

---

### 2.3 Screen 03: Dictionaries Tab (`03_dictionaries_tab.png`)

![Dictionaries Tab](file:///c:/Users/ganap/Downloads/projects/svaram/macos/ui/03_dictionaries_tab.png)

#### Layout & Metrics
- **Canvas Header:** `"Dictionaries"` (28pt Regular).
- **Subtitle:** `"Add names, technical terms, project codenames, and domain vocabulary so Svaram always spells them accurately."` (14pt, `#747775`).
- **Add Word Bar:**
  - Capsule container (`height: 48pt`, white fill, 18pt horizontal padding).
  - Blue plus circle icon (`plus.circle.fill`, 16pt, `#0B57D0`).
  - Text field: `"Add a custom word, name, or technical term..."` (14.5pt regular).
  - Submit Button: `"Add"` (black capsule `#121212`, white text, 13pt Semibold, 16pt h-padding, 7pt v-padding). Supports `Enter` key submission.
- **Vocabulary Card Container (R=16pt, white fill):**
  - Displays all registered terms (`Svaram`, `Gemini 3.8 Flash`, `Wispr Flow`, `Antigravity`, `macOS`, `SwiftUI`).
  - Each row: 14.5pt Semibold text, right-aligned `trash` icon button, separated by a 1pt divider.
  - Removing a term animates out smoothly.

---

### 2.4 Screen 04: Settings Tab — Compact Default Layout (`04_settings_compact_default.png`)

![Settings Compact](file:///c:/Users/ganap/Downloads/projects/svaram/macos/ui/04_settings_compact_default.png)

#### Layout & Architecture
Settings utilizes **Progressive Disclosure Accordions** so the entire configuration fits comfortably on screen without overwhelming the user:

1. **Card 1: Gemini API Key (No Login Required):**
   - Header: `"Gemini API Key (No Login Required)"` (16pt Bold) with right-aligned link `"Get API Key from Google AI Studio ↗"` (12.5pt Semibold, `#0B57D0`).
   - Subtitle: `"Your API key is stored locally on your MacBook and connects directly to Google's Gemini API."`
   - **Saved State:** Inset `#F3F5F9` card with green shield icon (`lock.shield.fill`), `"API Key Saved & Active"`, masked dots (`••••••••••••••••••••••••••••••••`), and `"Replace Key"` button.
   - **Input State:** Monospace `SecureField` with `"Paste"` button (⌘V) and `"Save & Verify"` black capsule button.
   - **Verification Banner:** Live verification indicator connecting to `v1beta/models` to validate token validity.
2. **Card 2: Gemini Model (Collapsible):**
   - Header with toggle switch: `"Custom Model ID"`.
   - **Active Model Preview Box:** Inset `#EDF2FA` container with 1.5pt blue border, blue radio circle, display name, monospace ID, green `"★ Recommended"` badge, subtitle, and right-aligned button `"Change Model ⌵"`.
3. **Card 3: Output Formatting & Style Presets (Collapsible):**
   - Default Mode Pills: `Structured Prompt`, `Polish`, `Key points`, `Formal`, `Short`, `Long`.
   - **Active Style Summary Box:** Displays current preset title (e.g. `"Balanced Polish (Grammar & Flow)"`), badge (`"Default"`), subtitle, monospace example preview, and two action buttons: `"Change Style ⌵"` and `"✎ Edit"`.
4. **Card 4: Hands-Free Shortcut & macOS Integration (Collapsible):**
   - Header with right-aligned button: `"More Options ⌵"`.
   - Hotkey Selector Pills: `Option (⌥)`, `Fn / Globe (🌐)`, `Option + Space (⌥Space)`, `Control + Space (^Space)`.
   - Status Chips: `"● Mic Ready"`, `"● Direct Paste Ready"`, and `"||| Preview Pill (5s)"` button.
5. **Card 5: History Auto-Cleanup & Expiration:**
   - Header with right-aligned red action button: `"🗑 Clear All (28)"`.
   - Retention Selector Pills: `30 Days`, `7 Days`, `24 Hours`, `1 Hour`.
   - Explanatory description: `"Dictations older than your selected retention period are automatically pruned in the background."`

---

### 2.5 Screen 05: Settings Tab — Model Selector Expanded & Deduplicated (`05_settings_model_selector_expanded.png`)

![Model Selector Expanded](file:///c:/Users/ganap/Downloads/projects/svaram/macos/ui/05_settings_model_selector_expanded.png)

#### Behavioral Invariant: Deduplication
When `"Change Model ⌵"` is clicked, the accordion expands using `.spring(response: 0.32, dampingFraction: 0.82)`.
- The **Active Model** is pinned at the top with `"Hide Models ⌃"`.
- The alternative options list **strictly excludes the currently active model**:
  $$\text{AlternativeModels} = \text{AllModels} \setminus \{\text{ActiveModel}\}$$
- The 4 alternative models are displayed:
  1. **`Gemini 3.8 Flash`** (`gemini-3.8-flash`) — `[Multimodal]` badge — *"Balanced speed, audio understanding, and structured prompt engineering"* — `[Switch]` button.
  2. **`Gemini 3.5 Flash-Lite`** (`gemini-3.5-flash-lite`) — `[Ultra-Fast]` badge — *"Lowest latency & lowest cost 3.5 model for instant voice-to-prompt"* — `[Switch]` button.
  3. **`Gemini 3.1 Flash-Lite`** (`gemini-3.1-flash-lite`) — `[Lightweight]` badge — *"High-frequency, super lightweight model for rapid dictation"* — `[Switch]` button.
  4. **`Gemini 4 Argon`** (`gemini-4-argon`) — `[Max Reasoning]` badge — *"Most powerful reasoning model for turning complex monologues into deep specs"* — `[Switch]` button.
- Clicking `[Switch]` immediately updates `appState.selectModel(modelId)`, collapses the accordion, and notifies all dependent services.

---

### 2.6 Screen 06: Settings Tab — Style Presets Expanded (`06_settings_style_presets_expanded.png`)

![Style Presets Expanded](file:///c:/Users/ganap/Downloads/projects/svaram/macos/ui/06_settings_style_presets_expanded.png)

#### Layout & Controls
Clicking `"Change Style ⌵"` expands the preset options contextual to the currently selected mode:
- **Polish Mode Presets:**
  1. `Balanced Polish (Grammar & Flow)` [Default] — Fixes grammar, removes filler words, preserves authentic voice.
  2. `Light Touch (Punctuation Only)` [Authentic] — Keeps exact spoken vocabulary; only corrects punctuation and capitalization.
  3. `Crisp & Direct (Punchy Editorial)` [Punchy] — Trims redundancy and sharpens sentences.
  4. `Custom Polish Template` [Custom] — Activates custom prompt instructions.
- Selecting any option saves the preset and updates the summary card.

---

### 2.7 Screen 07: Settings Tab — Prompt Editor Expanded (`07_settings_prompt_editor_expanded.png`)

![Prompt Editor Expanded](file:///c:/Users/ganap/Downloads/projects/svaram/macos/ui/07_settings_prompt_editor_expanded.png)

#### Layout & Controls
Clicking `"✎ Edit"` opens an inline system instruction editor:
- **Header:** `"Customize Prompt Instructions ([Mode])"` on left; `"Controls Gemini system prompt for '[Mode]'"` on right.
- **Monospace Text Editor:** `TextEditor` with 12pt `.monospaced` font, minHeight 110pt, maxHeight 150pt, scrollable, inset inside `#F3F5F9`.
- **Action Buttons:**
  - `"✔ Save Format"` (Black capsule, 12pt Semibold).
  - `"Reset to Default"` (Gray capsule, 12pt Semibold).
  - `"Close"` (Text link, `#747775`).

---

### 2.8 Screen 08: Settings Tab — Shortcuts & Diagnostics Expanded (`08_settings_shortcuts_and_diagnostics_expanded.png`)

![Shortcuts Expanded](file:///c:/Users/ganap/Downloads/projects/svaram/macos/ui/08_settings_shortcuts_and_diagnostics_expanded.png)

#### Layout & Controls
Clicking `"More Options ⌵"` reveals advanced system controls:
- **Toggle Checkboxes:**
  - `[x] Auto-paste structured output into active window (⌘V)`
  - `[ ] Restore previous clipboard contents after auto-pasting`
  - `[x] Show non-activating floating pill at bottom of screen`
- **macOS System Permissions & Diagnostics Section:**
  - Header: `"macOS System Permissions & Diagnostics"` with right-aligned button `"↻ Refresh Status"`.
  - Button `"Reset & Re-Authorize TCC"` (Clears stale binary signatures in TCC.db and registers stable designated requirement).
  - Button `"Open System Settings ↗"` (Deep links directly to `x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility`).

---

### 2.9 Screen 09: How It Works Tab (`09_how_it_works_tab.png`)

![How It Works](file:///c:/Users/ganap/Downloads/projects/svaram/macos/ui/09_how_it_works_tab.png)

#### Layout & Content
Presents 5 structured guidance cards explaining the application in plain language:
1. **Quick Start — Speak Into Any App:** Place cursor, tap hotkey, speak naturally, tap hotkey again to paste.
2. **Record:** Studio dictation, live waveform, quick text-to-prompt.
3. **History:** Timeline management, "See original", re-styling pills, auto-cleanup.
4. **Dictionaries:** Custom vocabulary and domain terms.
5. **Settings:** API key security, model selection, prompt customization, history expiration.

---

### 2.10 Screens 10–12: Floating HUD Status Pill Lifecycle

The floating HUD pill is an ultra-clean, non-activating capsule with **zero window shadow or rectangular backdrop artifacts**. It floats centered at the bottom of the active display, 44pt above the Dock or display edge.

```
+---------------------------------------------------------------------------------------------------+
|  Floating HUD Pill Visual Progression                                                            |
+---------------------------------------------------------------------------------------------------+
|                                                                                                   |
|  [Screen 10] Listening State (Hands-Free Active)                                                 |
|  +---------------------------------------------------------------------------------------------+  |
|  |  (•) Svaram     | | | | | | | | (8-bar Acoustic Waveform)     (✓ Done)    (✕ Dismiss)       |  |
|  +---------------------------------------------------------------------------------------------+  |
|  - Border Glow: LinearGradient [#4285F4] ------------------------> [#9C52E0]                      |
|  - Waveform: LinearGradient [#73B8FF, #FFFFFF], animated 40ms RMS decibel levels                  |
|  - Done Button: Cyan circle checkmark (invokes stopRecording and triggers paste)                  |
|                                                                                                   |
|  [Screen 11] Processing State (Dynamic Mode-Aware)                                               |
|  +---------------------------------------------------------------------------------------------+  |
|  |  [ProgressSpinner]   Polishing text...                                    (✕ Dismiss)       |  |
|  +---------------------------------------------------------------------------------------------+  |
|  - Border Glow: LinearGradient [#4285F4] ------------------------> [#8E5CE6]                      |
|  - Status Text: Dynamic per OutputMode ("Polishing text...", "Structuring prompt...")              |
|                                                                                                   |
|  [Screen 12] Completed State (Auto-Dismiss after 1.2s)                                           |
|  +---------------------------------------------------------------------------------------------+  |
|  |  (✓)   Polished & Pasted                                                  (✕ Dismiss)       |  |
|  +---------------------------------------------------------------------------------------------+  |
|  - Border Glow: LinearGradient [#34A853] ------------------------> [#00C49F]                      |
|  - Status Icon: SF Symbol checkmark.circle.fill in vivid green                                   |
|  - Confirmation: "Polished & Pasted", "Prompt Pasted", "Transcript Copied"                        |
+---------------------------------------------------------------------------------------------------+
```

- **Screen 10 (`10_floating_pill_listening.png`):** Listening state during hands-free speech. Shows brand chip, live acoustic waveform, done button, and close button.
- **Screen 11 (`11_floating_pill_processing.png`):** Indeterminate progress spinner with dynamic status text.
- **Screen 12 (`12_floating_pill_completed.png`):** Completed state with green checkmark confirmation.

---

## 3. Design Tokens & Multi-Platform Parity Matrix

To ensure complete parity between macOS (SwiftUI/AppKit) and Windows (WPF/XAML), all design variables are mapped to identical semantic tokens.

### 3.1 Color Tokens Matrix

| Semantic Token | macOS Value (`Color`) | Windows Value (`Brush`) | Usage Context |
| :--- | :--- | :--- | :--- |
| **`surface.window`** | `Color.white` (`#FFFFFF`) | `#FFFFFF` | Window backdrop, content cards |
| **`surface.sidebar`** | `Color.white` (`#FFFFFF`) | `#F8F9FA` | Sidebar background |
| **`surface.canvas`** | `#F3F5F9` | `#F3F5F9` | Main right-hand inset stage |
| **`surface.sidebar.active`** | `#C2E7FF` | `#C2E7FF` | Selected tab capsule background |
| **`surface.badge`** | `#EDF2FA` | `#EDF2FA` | Active model container, info badges |
| **`stroke.badge`** | `#D3E3FD` | `#D3E3FD` | 1pt border around highlighted containers |
| **`stroke.pill`** | `#C4C7C5` | `#C4C7C5` | 1pt border around unselected mode pills |
| **`text.primary`** | `#1F1F1F` | `#1F1F1F` | Primary titles, dictation body text |
| **`text.secondary`** | `#747775` | `#747775` | Subtitles, timestamps, captions |
| **`text.sidebar.active`** | `#001D35` | `#001D35` | Active tab text and icon color |
| **`accent.primary`** | `#0B57D0` | `#0B57D0` | Primary buttons, active mic disc, links |
| **`accent.recommended`** | `#DEF7E3` (Text: `#14803D`) | `#DEF7E3` (Text: `#14803D`) | Recommended model badge |
| **`hud.background`** | `#171921` (`alpha: 0.96`) | `#F5171921` | Floating HUD capsule fill |
| **`hud.border.listening`** | `[#4285F4, #9B51E0]` | `[#4285F4, #9B51E0]` | HUD listening border gradient |
| **`hud.border.processing`**| `[#4285F4, #8C5CF5]` | `[#4285F4, #8C5CF5]` | HUD processing border gradient |
| **`hud.border.completed`** | `[#34A853, #00C49F]` | `[#34A853, #00C49F]` | HUD completed border gradient |
| **`hud.border.error`** | `[#EA4335, #FBBC05]` | `[#EA4335, #FBBC05]` | HUD error border gradient |

---

### 3.2 Typography Tokens Matrix

| Role | Font Size | Weight | macOS Design | Windows Font Family | Usage |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Brand Wordmark** | `28 pt` | **Bold** | `SF Pro Rounded` | `Segoe UI Variable Display` | Sidebar header `"Svaram"` |
| **Page Title** | `28 pt` | Regular | `SF Pro` | `Segoe UI Variable Display` | Screen titles |
| **Section Header** | `16 pt` | **Bold** | `SF Pro` | `Segoe UI Variable Text` | Card headers |
| **Card Header Meta** | `12.5 pt`| Regular | `SF Pro` | `Segoe UI Variable Text` | Timestamps & duration |
| **Dictation Body** | `14.5 pt`| **Semibold** | `SF Pro` (`+4pt` leading) | `Segoe UI Variable Text` | Main prompt/dictation text |
| **Nav Tab Label** | `14 pt` | Semibold/Medium| `SF Pro` | `Segoe UI Variable Text` | Sidebar navigation pills |
| **HUD Status Text** | `13 pt` | **Semibold** | `SF Pro Rounded` | `Segoe UI Variable Text` | Floating HUD status message |
| **Preset Title** | `13.5 pt`| **Semibold** | `SF Pro` | `Segoe UI Variable Text` | Model and preset titles |
| **Helper Subtitle** | `12–12.5 pt`| Regular | `SF Pro` | `Segoe UI Variable Text` | Explanatory card captions |
| **Micro Badges** | `10.5–11 pt`| **Bold** | `SF Pro` | `Segoe UI Variable Text` | `"Recommended"`, `"Default"` |
| **Monospace / Code**| `12–13.5 pt`| Regular | `SF Mono` | `Consolas` / `Cascadia Code`| Prompt editor, model IDs |

---

### 3.3 Spatial Metrics & Dimensions

| Component | Dimensions / Inset | Corner Radius | Elevation / Layer |
| :--- | :--- | :--- | :--- |
| **Main Hub Window** | `1040 × 700 pt` (min: `980 × 660 pt`) | N/A (Standard Window) | Normal Window Level |
| **Sidebar Navigation** | `Width: 248 pt`, full window height | N/A | Flat (`#FFFFFF`) |
| **Sidebar Nav Pill** | `Height: 44 pt`, horizontal padding `18 pt` | `Capsule()` (Full Round) | Inset in Sidebar |
| **Main Inset Stage** | `12 pt` padding (top, bottom, trailing) | `24 pt` continuous | Flat (`#F3F5F9`) |
| **Content Cards** | Variable height, padding `20–24 pt` | `16 pt` continuous | Flat (`#FFFFFF`) |
| **Search / Add Bar** | `Height: 46–48 pt`, padding `18 pt` | `Capsule()` (Full Round) | Flat (`#FFFFFF`) |
| **Floating HUD Pill** | `360 × 48 pt` (visual) / `360 × 72 pt` (panel bounds) | `Capsule()` (R=24pt) | `.statusBar` (Floats above all) |
| **HUD Elevation** | `+44 pt` above bottom visible display frame | N/A | Center horizontally on active display |

---

## 4. Interaction Engine & State Machine

### 4.1 Hands-Free Toggle Workflow

```mermaid
sequenceDiagram
    autonumber
    actor User
    participant Hotkey as Global Hotkey Service (⌥)
    participant State as AppState Store
    participant Audio as AudioCaptureService (16 kHz Mono)
    participant HUD as StatusPillWindow (NSPanel)
    participant Gemini as Google Gemini API
    participant AX as AccessibilityBridge (AXUIElement)

    User->>Hotkey: Tap Hotkey (Option / Option+Space)
    Hotkey->>State: startVoiceSession()
    State->>Audio: startRecording()
    State->>HUD: setPillState(.listeningLocked)
    HUD-->>User: Floating HUD appears with live dynamic waveform
    Note over User,Audio: User speaks hands-free (no key held down)
    
    User->>Hotkey: Tap Hotkey again (or click ✓ Done)
    Hotkey->>State: finishVoiceSession()
    State->>Audio: stopRecording() -> WAV / Float32 buffer
    State->>HUD: setPillState(.processing("Polishing text..."))
    HUD-->>User: Indeterminate spinner & mode-aware message
    
    State->>Gemini: Stream audio + context + prompt instructions
    Gemini-->>State: Structured prompt / polished text
    
    State->>AX: pasteTextAtCursor(output)
    AX->>User: Simulates ⌘V directly at active text cursor
    State->>HUD: setPillState(.completed("Polished & Pasted"))
    HUD-->>User: Green checkmark & confirmation badge
    
    Note over HUD: Auto-dismiss timer fires after 1.2s
    State->>HUD: setPillState(.resting)
    HUD-->>User: HUD fades out smoothly
```

### 4.2 Dynamic Mode-Aware Status Messaging

When transitioning to `.processing` and `.completed`, the text string displayed on the HUD pill dynamically reflects the active `OutputMode`:

| Output Mode | Processing Status Text | Completed Status Text |
| :--- | :--- | :--- |
| **Structured Prompt** | `"Structuring prompt..."` | `"Prompt pasted!"` |
| **Polish** | `"Polishing text..."` | `"Polished & pasted!"` |
| **Key points** | `"Extracting key points..."` | `"Key points pasted!"` |
| **Formal** | `"Formalizing tone..."` | `"Formal text pasted!"` |
| **Short** | `"Condensing text..."` | `"Summary pasted!"` |
| **Long** | `"Expanding text..."` | `"Expanded text pasted!"` |

---

## 5. Technical Implementation & Source Recipes

### 5.1 Focus-Preservation Invariant (`NonActivatingStatusPanel`)

To prevent cursor focus loss in target applications, `StatusPillWindow.swift` implements the following AppKit invariants:

```swift
public final class NonActivatingStatusPanel: NSPanel {
    public init(contentRect: NSRect) {
        super.init(
            contentRect: contentRect,
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false
        )
        self.isFloatingPanel = true
        self.level = .statusBar
        self.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        self.isOpaque = false
        self.backgroundColor = .clear
        self.hasShadow = false
        self.hidesOnDeactivate = false
        self.isMovableByWindowBackground = false

        // Private AppKit selector discovered via Wispr Flow reverse engineering:
        let selector = NSSelectorFromString("_setPreventsActivation:")
        if self.responds(to: selector) {
            self.perform(selector, with: NSNumber(value: true))
        }
    }

    public override var canBecomeKey: Bool { false }
    public override var canBecomeMain: Bool { false }
}
```

### 5.2 Model Deduplication Logic (`HubWindowView.swift`)

In the Settings Model Selector, the active model is extracted and excluded from the dropdown selection:

```swift
let activeModel = GeminiModelInfo.sortedModels.first(where: { $0.modelId == appState.selectedModelId })
    ?? GeminiModelInfo.sortedModels.first!

// Pinned Active Model Header
Button {
    withAnimation(.spring(response: 0.32, dampingFraction: 0.82)) {
        appState.isModelListExpanded.toggle()
    }
} label: {
    // Renders activeModel with "★ Recommended" / "Active" badge and "Hide Models ⌃"
}

// Collapsible Alternative Options List (Active Model strictly excluded)
if appState.isModelListExpanded {
    let alternativeModels = GeminiModelInfo.sortedModels.filter { $0.modelId != activeModel.modelId }
    VStack(spacing: 8) {
        ForEach(alternativeModels) { model in
            Button {
                appState.selectModel(model.modelId)
                withAnimation(.spring(response: 0.32, dampingFraction: 0.82)) {
                    appState.isModelListExpanded = false
                }
            } label: {
                // Renders alternative model with [Switch] action button
            }
        }
    }
}
```

### 5.3 Acoustic Waveform Interpolator (`StatusPillView.swift`)

The audio engine produces 8 normalized decibel levels (`waveformLevels: [CGFloat]`):

```swift
HStack(alignment: .center, spacing: 2.5) {
    ForEach(Array(audioService.waveformLevels.enumerated()), id: \.offset) { _, level in
        RoundedRectangle(cornerRadius: 1.5)
            .fill(
                LinearGradient(
                    colors: [Color(red: 0.45, green: 0.72, blue: 1.0), .white],
                    startPoint: .bottom,
                    endPoint: .top
                )
            )
            .frame(width: 3, height: max(4, level * 20))
            .animation(.linear(duration: 0.04), value: level)
    }
}
.frame(height: 20)
```

---

## 6. Verification & Contributor Checklist

When modifying or porting Svaram features to other platforms (such as Windows WPF in `windows/Svaram.Windows/`), verify every item on this checklist:

1. **[ ] Zero Window Activation:** Confirm that opening and dismissing the floating HUD does **not** steal focus from an active text cursor in VS Code, Slack, or Chrome.
2. **[ ] Hands-Free Hotkey Cycling:** Confirm that tapping the hotkey once starts recording, and tapping again finishes recording and triggers paste.
3. **[ ] Model Selection Deduplication:** Ensure that when opening the model selector, the active model is displayed at the top and is **never** repeated in the list below.
4. **[ ] Dynamic HUD Text:** Ensure the processing message matches the active style (`"Polishing text..."` vs. `"Structuring prompt..."`).
5. **[ ] Progressive Disclosure Accordions:** Ensure all collapsible cards in Settings (`Model Selector`, `Style Presets`, `Prompt Editor`, `Diagnostics`) expand and collapse smoothly with spring animations without causing layout overflow.
6. **[ ] Complete Color Parity:** Verify that backgrounds use `#FFFFFF` and `#F3F5F9`, borders use `#C4C7C5` and `#D3E3FD`, and primary accents use `#0B57D0`.
7. **[ ] Auto-Dismiss Timing:** Ensure the completed pill auto-dismisses after exactly 1.2 seconds, and errors dismiss after 3.5 seconds.
