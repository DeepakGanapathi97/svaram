# Svaram UI/UX Design Brief
**Visual Design Guidelines, Design System Architecture & Layout Specifications**  
*Document ID: DOC-DSGN-04 • Version: 2.0.0 • Target: `main` Branch (macOS Active, Android Paused; Windows Removed via TCK-909)*

---

## 1. Design Philosophy & Creative Direction

Svaram's visual language is engineered around **Acoustic Focus & Low-Cognitive Load**:
- **Warm Stone Light Hub & Obsidian Capture:** Pairs the calm Warm Stone canvas (`#F5F4F0`) and crisp white inspector cards (`#FFFFFF`) with an always-obsidian acoustic deck (`#12141A`) and Resonant Amber (`#D97706` / `#F59E0B`) waveform highlights.
- **Single-Source Asset Pipeline:** `design/tokens.json` (v3.0.0), `31` stroke SVG masters under `design/icons/`, and `7` bundled static `.ttf` weights (`Plus Jakarta Sans` + `JetBrains Mono`, SIL OFL 1.1) compile deterministically via `node scripts/design/build.mjs` into SwiftUI, WPF XAML, and Android Compose primitives (see [docs/design-system-cross-platform.md](design-system-cross-platform.md)).
- **Zero-Wrapper Native Performance:** macOS renders pure SwiftUI 6 & AppKit (`1180x780`, min `960x660`) without browser runtimes or third-party SwiftPM dependencies.

---

## 2. Brand Identity & Visual Anchors

### 2.1 The Canonical Brand Mark
- **Svaram Obsidian Squircle:**
  - Container: 32x32 pt/DIP squircle with 8pt corner radius and subtle dark gradient (`#1C1924` to `#0B0912`).
  - 5-Bar Frequency Waveform:
    - Bars 1 & 5: Outer amplitude bars (85% opacity `#FFFFFF`, height 8pt and 7pt).
    - Bars 2 & 4: Mid amplitude bars (95% opacity `#FFFFFF`, height 14pt and 12pt).
    - Bar 3 (Center Resonance): Svaram Resonant Amber (`#F2A649`), height 18pt, width 2.2pt.
- **Eliminated Proprietary Motifs:**
  - Eliminated legacy 4-color sparkle diamond logo in favor of Svaram canonical 5-bar waveform brand mark (`SvaramBrandMark`).
  - Eliminated legacy diamond gradient (`#4285F4`, `#EA4335`, `#FBBC05`, `#34A853`) in favor of Svaram Amber Resonance (`#FBBF24`, `#F59E0B`, `#D97706`).

---

## 3. Comprehensive Color System (WCAG 2.2 AA Verified)

Svaram implements a unified dual-surface token palette (`design/tokens.json`) guaranteeing strict contrast compliance:

```
                      SVARAM COLOR PALETTE SPECIFICATION
 ┌──────────────────────┬────────────────────────┬────────────────────────┐
 │ Token Name           │ Dark Surface (Pill/Hub)│ Light Surface (Hub)    │
 ├──────────────────────┼────────────────────────┼────────────────────────┤
 │ bg.canvas            │ #0E0C17                │ #F8F9FC                │
 │ bg.surface           │ #15121F                │ #FFFFFF                │
 │ bg.surfaceRaised     │ #1D1A29                │ #F0F2F6                │
 │ border.subtle        │ #2A2638                │ #E2E5EC                │
 │ border.strong        │ #3D384D                │ #C8CCD6                │
 │ text.primary         │ #F2F0F5 (13.8:1 AA)    │ #1A1824 (14.2:1 AA)    │
 │ text.secondary       │ #D3CEDB (9.4:1 AA)     │ #524E61 (6.8:1 AA)     │
 │ text.muted           │ #A49FAF (5.8:1 AA)     │ #736F82 (4.6:1 AA)     │
 │ accent.primary       │ #F2A649 (Resonant Amber│ #A85A12 (Deep Amber)   │
 │ accent.onFill        │ #110E1A (Contrast Safe)│ #FFFFFF                │
 │ status.success       │ #74D49A (Emerald)      │ #1E9A5A (Forest Green) │
 │ status.warning       │ #E8C15A (Warm Ochre)   │ #9A6A00 (Deep Amber)   │
 │ status.error         │ #F07E70 (Soft Coral)   │ #C0392B (Ruby Red)     │
 │ status.info          │ #7B88FF (Periwinkle)   │ #4353DB (Royal Indigo) │
 └──────────────────────┴────────────────────────┴────────────────────────┘
```

---

## 4. Typography Hierarchy

Svaram bundles `7` static SIL OFL 1.1 TrueType fonts (`PlusJakartaSans` Regular/Medium/SemiBold/Bold and `JetBrainsMono` Regular/Medium/SemiBold) registered at startup via `SvaramFonts.registerBundledFonts()` from `Contents/Resources/Fonts/`:

1. **`Plus Jakarta Sans` (UI Copy, Forms & Mode Matrix):**
   - High-legibility geometric sans with clean tabular metrics fallback.
2. **`JetBrains Mono` (Metadata, Code Spans, Hotkeys & Cost Figures):**
   - Crisp tabular monospace for timestamps, WPM pace (`150 WPM`), currency (`₹0.22`), and hotkey chips (`⌥ Right`).

---

## 5. Component Library & Layout Standards

### 5.1 Single-Source Component Foundations
- **macOS:** Native SwiftUI 6 V4 Warm Stone Light views (`Views/Hub/TopCommandBarView.swift`, `StudioTabView.swift`, `TranscriptsTabView.swift`, `VocabularyTabView.swift`, `PreferencesTabView.swift`, `HowItWorksTabView.swift`, `Views/Components/{MarkdownTextView,SvaramBrandMark,SvaramModeControls}.swift`, `Views/Theme/{SvaramTokens,SvaramIcons}.swift`) compiled deterministically via `scripts/design/build.mjs`. Zero third-party SwiftPM dependencies.
- **Rich Markdown Rendering (`MarkdownTextView.swift`):** Renders uppercase section headers (`SECTION LABEL:`), dot bullets, bold/italic/code spans cleanly inside `StudioTabView` and `TranscriptsTabView`.
- **Windows *(Removed via TCK-909)*:** Active `.NET 10` WPF source was removed from `main`; future parity blueprint (`design/generated/windows/*.xaml`) is preserved in [docs/design-system-cross-platform.md](design-system-cross-platform.md).
- **Iconography:** `31` custom `24x24` (`1.85px` stroke) Bezier SVG icons in `design/icons/*.svg`, compiled to `SvaramIcons.swift`.

### 5.2 Layout Grids & Spacing
- Radii:
  - `cardRadius`: 16pt
  - `controlRadius`: 12pt
  - `compactRadius`: 8pt
  - `pill`: 999pt

### 5.3 Floating Pill Component States & Fallback Visuals
The `360x58` panel (`112+ x 34` compact `.fixedSize()` capsule inside `StatusPillWindow.swift`) forces `.preferredColorScheme(.dark)` for dark-surface controls and renders 5 discrete visual states with `.fixedSize(horizontal: true, vertical: false)` `11.5pt` labels and `20x20` action buttons:
1. **Listening State:** Left `20x20` high-contrast `Cancel` (`×`) button (`#F3F4F6` `9.5pt` icon on `#363A4A` fill with subtle white rim), centered audio detection indicator (`6pt` status dot + 6-bar `AcousticLiveBarsView` at `2.6pt` width, `2.8pt` spacing, `16pt` max height with bar index `4` in `#F59E0B` Amber), and right `20x20` `Done` (`✓`) amber button inside concentric `7pt` capsule padding.
2. **Processing State:** Scaled (`0.68x`) white `ProgressView()` spinner with cleaned semantic status label.
3. **Completed State:** Green checkmark (`#34D399`) auto-fading after 1.2s.
4. **Warning / No-Speech & Clipboard Fallback State:** Amber waveform cue (`#FBBF24`) when silent audio ends after >0.8s (`"Didn't catch that"`, resetting after `1.8s`).
5. **Error State:** Red alert cue (`#F87171`) with secret-redacted plain-English explanation auto-resetting after 3.0s.

### 5.4 Preferences Card States (`TCK-207`, `TCK-914`)
1. **`Svaram Cloud Service` Card (`TCK-915`):** Displays `"Ready out of the box with secure, low-latency voice processing."`, green `Cloud Service Active` dot, `Single-Pass` badge, `Check Connection` pill button (`appState.checkCloudConnection()` -> `verifyBackendConnectivity()`), and `"All good. Connected and ready to dictate."` feedback (omitting BYOK key fields, `Get Optional Key`, proxy jargon, and model names from consumer UI).
3. **Inline Output Modes, Presets & Below-Mode Collapsible Editor:** `Output Modes & Prompt Style` keeps all 8 mode pills (`Direct Transcript` .. `Long`), active Studio badge (`Set as Active Mode` / `• Active in Studio`), mode overview, and inline Style Preset pills (`SvaramWrapLayout`, zero dropdowns) always visible for instant switching; below the mode overview sits the collapsible `Customize Prompt Instructions` disclosure bar (`appState.isPromptEditorExpanded == false` by default) revealing the `TextEditor`, `EXPECTED OUTPUT SHAPE`, live char/word count, `Reset to Default`, and `Save Format`.

### 5.5 Design System Reference Links & Upstream Resources
- Cross-Platform Asset Spec: [docs/design-system-cross-platform.md](design-system-cross-platform.md)
- Canonical Spec & Exporter: `design/tokens.json` (v3.0.0), `scripts/design/build.mjs`
