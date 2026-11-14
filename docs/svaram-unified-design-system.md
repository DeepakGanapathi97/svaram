# Svaram Unified Design System (UDS) & Cross-Platform Specification
**Lead Product Designer & Cross-Platform Architect Specification**  
*Document Version: 2.0.0 • Target Platforms: macOS (SwiftUI/AppKit) & Windows (.NET 10 WPF/Win32) • Status: Active*

---

## 1. Executive Summary & Diagnostic Audit

### 1.1 Problem Statement
Svaram's user interfaces across macOS and Windows historically evolved through platform-specific prototypes:
1. **macOS Hub & Card UI:** Early prototype iterations inherited generic color palettes, legacy 4-color diamond sparkle assets, and prototype naming conventions (`LegacyTheme`, `LegacyHistoryCard`).
2. **Windows Desktop Parity:** Implemented in WPF (.NET 10) by attempting to recreate macOS UI styling using platform-specific workarounds and hand-crafted raw SVG path strings inside legacy theme dictionaries (`IconDocOnDoc`, `IconClockArrowCirclepath`, `IconGearshape2`).
3. **Consistency & Maintenance Bottlenecks:**
   - Visual discrepancies: Differences in corner radius smoothing (Apple continuous squircle vs WPF circular `CornerRadius`), font rendering baselines between CoreText and DirectWrite, and static vs animated progress indicators.
   - Architectural leakage: Fragmented naming conventions and non-standard visual motifs that do not represent Svaram's brand.
   - Dark/Light mode divergence: Windows forced an exclusive light palette while macOS users and floating pills demanded seamless dark mode parity.

### 1.2 The Resolution: Svaram Open-Source Unified Design System
This document establishes the **Svaram Unified Design System (UDS)**:
- **Unified Design Standards:** Eradicates all legacy prototype tokens, non-standard diamond gradients, and ad-hoc icon hacks in favor of standardized Svaram design tokens.
- **Brand Consistency:** Centers the visual language on Svaram's authentic identity—the Obsidian squircle with a 5-bar audio waveform and a resonant warm amber central bar (`#F2A649` / `#A85A12`).
- **Open-Source Foundations without Installation Bloat:** Pairs native macOS SwiftUI with `WPF UI` (`lepoco/wpfui` via a single lightweight NuGet package) on Windows, standardized on `Lucide Icons` (MIT) and SIL Open Font License typefaces (`Geist`, `Instrument Serif`, `Geist Mono`).
- **Single Source of Truth:** A unified W3C Design Tokens Community Group (DTCG) specification (`design/tokens.json`) driving cross-platform styling across macOS, Windows, Android, and Web.

---

## 2. Open-Source Ecosystem & Component Library Selection

To avoid heavy multi-package installer downloads, Electron dependencies, or bloated C++ runtime toolchains, Svaram standardizes on native system toolkits extended by lightweight, battle-tested open-source libraries:

```mermaid
flowchart TD
    subgraph TOKENS["1. Design Token Layer (W3C DTCG Standard)"]
        JSON["design/tokens.json<br/>(Colors, Spacing, Typography, Radii, Shadows, Motion)"]
    end

    subgraph COMPILERS["2. Build-Time Token Exporters"]
        SWIFT_GEN["Token Exporter<br/>SvaramTokens.swift"]
        XAML_GEN["Token Exporter<br/>SvaramTokens.xaml"]
    end

    subgraph PLATFORMS["3. Native Target Runtimes"]
        subgraph MACOS["macOS Target"]
            SWIFTUI["Native SwiftUI 6 & AppKit<br/>Zero 3rd-party SwiftPM bloat"]
            SF_LUCIDE["Unified SVG / Vector Icons<br/>Lucide Standardized Mappings"]
        end

        subgraph WIN["Windows Target"]
            WPFUI["WPF UI (lepoco/wpfui)<br/>Lightweight 2MB NuGet • Fluent 2 • MIT"]
            LUCIDE_XAML["Standardized Lucide Vector Geometries<br/>24x24 viewBox • Crisp High-DPI Paths"]
        end
    end

    JSON --> SWIFT_GEN --> SWIFTUI
    JSON --> XAML_GEN --> WPFUI
```

### 2.1 Component Library Rationale

| Dimension | macOS Implementation | Windows Implementation | Cross-Platform Guarantee |
| :--- | :--- | :--- | :--- |
| **Framework** | Native SwiftUI 6 + AppKit | .NET 10 WPF + `WPF UI` (`lepoco/wpfui`) | 60+ FPS hardware-accelerated rendering with native accessibility trees (`AXUIElement` / `UIAutomation`). |
| **Installer Footprint** | 0 KB additional package size (Apple system frameworks). | Single lightweight NuGet package (`WPF-UI` ~2 MB); zero npm, Node, or WebView2 runtime downloads. | Native self-contained single-file or MSIX/DMG distribution. |
| **Window & Backdrop** | `NSVisualEffectView` (.underWindowBackground / .sidebar). | `WPF UI` Backdrop (`MicaAlt` on Win11, clean Acrylic/Canvas on Win10). | True desktop operating system harmony without imitation layers. |
| **Iconography** | Vector Lucide SVGs & Semantic System Mappings. | Normalized Lucide 24x24 XAML `Geometry` paths. | Identical icon shapes, stroke widths (2px), and optical visual weights. |
| **Typography** | `Geist` (UI), `Instrument Serif` (Display), `Geist Mono`. | `Geist` (UI), `Instrument Serif` (Display), `Cascadia / Geist Mono`. | Bundled offline under SIL Open Font License 1.1; identical typographic scales. |

---

## 3. Brand Identity & Design Token Architecture

### 3.1 Svaram Brand Anchor & Motif
- **Primary Brand Mark:** Svaram Obsidian Squircle Icon.
  - Background: Dark obsidian gradient (`#1C1924` to `#0B0912`, 8pt continuous corner radius).
  - Audio Waveform: 5 vertical audio bars representing human speech frequencies.
  - Bars 1 & 5: Outer amplitude bars (85% opacity `#FFFFFF`).
  - Bars 2 & 4: Mid amplitude bars (95% opacity `#FFFFFF`).
  - Bar 3 (Center): Svaram Resonant Warm Amber (`#F2A649`), signifying active intelligence and voice transformation.
- **Eliminated Proprietary Asset:** The Google 4-color sparkle diamond and gradient (`#4285F4`, `#EA4335`, `#FBBC05`, `#34A853`) are completely deprecated and removed from all codebases.

### 3.2 Color Token Architecture (Dual-Track Dark & Light)
All color combinations meet or exceed **WCAG 2.2 Level AA** contrast standards (minimum 4.5:1 for body copy, 3.0:1 for graphical UI elements).

```
                      SVARAM COLOR PALETTE MATRIX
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

### 3.3 Typography Standards
Bundled under `SIL Open Font License 1.1` across `macos/Sources/Svaram/Resources/Fonts/` and `Windows/src/Svaram.App/Assets/Fonts/`:

1. **`Geist` (UI Copy & Controls):**
   - Clean, geometric grotesk with high x-height designed specifically for high-density developer tools.
   - Optical weights: `Regular (400)`, `Medium (500)`, `SemiBold (600)`, `Bold (700)`.
2. **`Instrument Serif` (Display & Wordmark):**
   - High-character editorial serif used selectively for the Svaram brand wordmark and major onboarding headers.
3. **`Geist Mono` / `Cascadia Mono` (Code, Hotkeys & Metrics):**
   - Strict tabular monospace for timestamps (`00:14`), WPM metrics (`148 WPM`), currency figures (`₹0.042`), and hotkey badges (`Right Alt`, `⌥ Space`).

### 3.4 Spatial & Elevation Hierarchy
- **Base Grid:** 4pt subgrid / 8pt standard modular scale:
  - `space-3xs`: 2pt (hairline dividers, micro gaps)
  - `space-2xs`: 4pt (icon-to-label spacing, badge padding)
  - `space-xs`: 8pt (button inner padding, compact stack spacing)
  - `space-sm`: 12pt (card internal item spacing, pill margins)
  - `space-md`: 16pt (standard card padding, group spacing)
  - `space-lg`: 24pt (section padding, hub margins)
  - `space-xl`: 32pt (major structural boundaries)
- **Radii:**
  - `radius-control`: 8pt (buttons, input fields, checkboxes)
  - `radius-card`: 14pt (dictation cards, preset tiles, accordion panels)
  - `radius-sheet`: 20pt (modal dialogs, floating canvases)
  - `radius-pill`: 999pt (status pill, mode selection chips, badge pills)
- **Shadows & Elevation:**
  - `elevation-card`: Light 1px border `border.subtle`, no muddy drop shadow.
  - `elevation-pill`: `0 16px 36px -8px rgba(0, 0, 0, 0.45)`, providing high contrast over any desktop wallpaper or active IDE/browser window.

---

## 4. Cross-Platform Layout & Component Standards

### 4.1 The Hub Window Layout
Both macOS and Windows implementations enforce an identical two-column split:

```
┌─────────────────────────────────────────────────────────────────────────────────┐
│ Svaram Desktop Hub (Minimum 980 x 660 DIP / pt)                                 │
├─────────────────────┬───────────────────────────────────────────────────────────┤
│ [Icon] Svaram       │ [Tab Title]                          [Status / Action]    │
│                     ├───────────────────────────────────────────────────────────┤
│  Navigation:        │                                                           │
│  (•) Record         │  Main Content Canvas                                      │
│  ( ) History        │  (Rounded 20pt corner radius, inset 12pt from window edge)│
│  ( ) Dictionaries   │                                                           │
│  ( ) Settings       │  • Record Studio: Real-time waveform & Quick-Compose      │
│  ( ) How It Works   │  • History: Dynamic cards, filter pills, latency tooltips │
│                     │  • Dictionaries: Custom vocabulary chip clouds            │
│ ─────────────────── │  • Settings: Collapsible accordions with clear switches   │
│  Usage / Balance    │  • How It Works: Illustrated capability guide             │
│  ₹48.20 remaining   │                                                           │
│  312 words today    │                                                           │
└─────────────────────┴───────────────────────────────────────────────────────────┘
```

1. **Left Sidebar:** Fixed width `248 pt/DIP`. Contains brand header, 5 navigation pills with smooth active transitions, and bottom usage/balance status widget.
2. **Detail Canvas:** Rounded container inset `12 pt` from top/right/bottom window edges with `20 pt` corner radius. Uses `bg.canvas` background to establish clear depth above the sidebar.
3. **Window Chrome:**
   - macOS: Integrated transparent AppKit toolbar with standard macOS window buttons.
   - Windows: Clean custom caption bar utilizing `WPF UI` title bar controls, respecting Windows 11 Snap Layouts and minimizing into the system tray.

### 4.2 Standardized Dictation History Card
Standardizes on the unified `SvaramHistoryCard`:

```
┌─────────────────────────────────────────────────────────────────────────────────┐
│ 10:42 AM • 14s • 42 words (180 WPM) • VS Code • ₹0.042 • 0.8s       [⎘] [🎙+] [🗑] │
├─────────────────────────────────────────────────────────────────────────────────┤
│ "Refactor the accessibility bridge to dispatch virtual keycodes asynchronously  │
│  without holding the main actor lock during long clipboard sync operations."    │
│                                                                                 │
│ See original transcript                                                         │
├─────────────────────────────────────────────────────────────────────────────────┤
│ [✨ Smart Contextual] [⚡ Polish] [Direct] [Structured Prompt] [Key points] ...  │
└─────────────────────────────────────────────────────────────────────────────────┘
```

- **Top Metadata Ribbon:**
  - Time & duration in muted ink (`text.secondary`).
  - Word count and WPM badge (`#1E9A5A` / `#74D49A` in dark mode).
  - Target application badge.
  - Svaram Dynamic Session Cost (calculated dynamically via token metrics).
  - Response latency badge with hover tooltip (`Response Latency: 840ms`).
  - Action buttons: Copy (with inline `Copied` green feedback), Voice Enhance (`mic.badge.plus` / Lucide `MicPlus`), Delete (`trash` / Lucide `Trash2`).
- **Body Section:**
  - Selectable text container using `Geist Sans` 14.5pt with 4pt line spacing.
  - Inline "See original" / "Hide original" link toggle.
  - Dynamic Gemini state indicator: Smooth indeterminate spinning ring during transformations, red pulsing beacon during voice enhancement.
- **Bottom Transformation Carousel:**
  - Horizontal scroll of 8 standardized mode pills: `Smart Contextual`, `Polish`, `Direct`, `Structured Prompt`, `Key points`, `Formal`, `Short`, `Long`.
  - Active state: Solid high-contrast fill (`accent.primary` amber highlight or deep obsidian ink) with crisp foreground text.
  - Inactive state: Bordered pill with `border.subtle` stroke, highlighting on hover.

### 4.3 Non-Activating Floating Status Pill
The floating pill is the heart of hands-free dictation, requiring zero focus theft from the active IDE, shell, or browser window.

```
┌──────────────────────────────────────────────────────────────────────┐
│  (✓ Done)      ||||||||||||||||||||||||||||      (✕ Cancel)          │
│                [14-Bar Dynamic Live Waveform]                        │
└──────────────────────────────────────────────────────────────────────┘
                  ▲ Svaram Non-Activating Pill (360 x 72 DIP)
```

- **Windowing Guarantees:**
  - macOS: `NSPanel` with `[.borderless, .nonactivatingPanel]`, `.statusBar` level, and `_setPreventsActivation:YES`.
  - Windows: Win32 extended style `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST`, positioned `44 DIP` above the primary/foreground display taskbar via `GetDpiForMonitor`.
- **States & Visual Contracts:**
  1. **Idle / Resting:** Hidden on desktop; compact sleep state.
  2. **Listening (PTT & Locked Toggle):**
     - Symmetrical action buttons: Left `Done Speaking` (Checkmark), Right `Cancel` (X).
     - Center: 14 dynamic live audio waveform bars metering PCM energy between `-50 dB` and `0 dB`. Center bar rendered in Svaram Amber (`#F2A649`).
  3. **Processing:**
     - Left: Indeterminate circular spinner.
     - Center: Context-aware status text (`Structuring prompt...`, `Formatting for Cursor`).
     - Right: Cancel button (`Escape` hotkey active).
  4. **Completed / Inserting:**
     - Context badge: Clean pill showing target application and active intent (`⚡ Cursor • Refactoring Plan`, `✨ Gmail • Executive Email`).
     - Success tint (`status.success`). Auto-dismisses after 1.2s delay or upon cursor typing.
  5. **Error:**
     - Clear consumer error card (`Didn't catch that`, `Out of minutes`) with retry action button. Zero technical exception dumps or leaked API keys.

---

## 5. Standardized Iconography Contract

To eliminate the 40+ raw SF Symbols SVG approximations in Windows, both platforms adopt a 1:1 mapped **Lucide Vector Specification** (MIT License, 24x24 viewBox, 2.0px optical stroke):

| UI Action / Role | Unified Concept | macOS SwiftUI Symbol | Windows WPF UI / Lucide Asset |
| :--- | :--- | :--- | :--- |
| **Microphone / Dictate** | Audio Input | `mic.fill` | `Lucide.Mic` |
| **Stop Recording** | Action Stop | `stop.fill` | `Lucide.Square` (Filled) |
| **Cancel / Close** | Abort Action | `xmark` | `Lucide.X` |
| **Check / Done** | Commit Action | `checkmark` | `Lucide.Check` |
| **Copy to Clipboard** | Clipboard Action | `doc.on.doc` | `Lucide.Copy` |
| **Enhance with Voice** | Add Voice Context | `mic.badge.plus` | `Lucide.MicPlus` |
| **Delete Record** | Destructive Action| `trash` | `Lucide.Trash2` |
| **Smart / AI Mode** | Autonomous Intel | `sparkles` | `Lucide.Sparkles` |
| **Waveform / Audio** | Acoustic Wave | `waveform` | `Lucide.AudioWaveform` |
| **Vocabulary / Dict** | Knowledge Library | `book.closed` | `Lucide.BookMarked` |
| **Settings / Config** | System Preferences| `gearshape` | `Lucide.Settings` |
| **History Vault** | Activity Log | `clock.arrow.circlepath` | `Lucide.History` |
| **Security Shield** | API Key Guard | `lock.shield.fill` | `Lucide.ShieldCheck` |
| **Search Filter** | Query Filter | `magnifyingglass` | `Lucide.Search` |

---

## 6. Implementation Architecture & Code Alignment

### 6.1 Token Exporter Pipeline (`design/tokens.json`)
The design tokens compile deterministically via `scripts/tokens/build.mjs`:
- Outputs `macos/Sources/Svaram/Theme/SvaramTokens.swift`: Generates type-safe SwiftUI `Color` and `Font` structures under namespace `SvaramTokens`.
- Outputs `Windows/src/Svaram.App/Theme/SvaramTokens.xaml`: Generates standard WPF `ResourceDictionary` containing `SolidColorBrush`, `Color`, and `ControlTemplate` keys.

### 6.2 Codebase Refactoring Tasks (Phase Plan)

```mermaid
flowchart LR
    P1["Phase 1: Design System & Tokens Spec"] --> P2["Phase 2: Windows WPF UI Migration"]
    P2 --> P3["Phase 3: macOS SwiftUI Theme Alignment"]
    P3 --> P4["Phase 4: Automated UI Snapshot Validation"]
    P4 --> P5["Phase 5: Release Verification & Documentation Sync"]
```

1. **Step 1: Replace legacy theme dictionary in Windows with `SvaramTheme.xaml`:**
   - Migrated resources to `Theme/SvaramTheme.xaml`.
   - Replaced legacy prototype diamond brushes and geometries with canonical Svaram 5-bar waveform mark (`GeometrySvaramWaveform` & `SvaramAmberResonanceGradientBrush`).
   - Refactored legacy mode pill styles to `SvaramPillButtonStyle`.
   - Refactored legacy toggle switch styles to `SvaramToggleSwitchStyle`.
   - Replaced legacy blue brush tokens across all XAML views with `SvaramAccentBlueBrush`.
2. **Step 2: Clean `HubWindowView.swift` in macOS:**
   - Standardized `enum SvaramTheme` (pointing directly to unified tokens).
   - Removed legacy sparkle logo canvas and introduced `SvaramWaveformLogo`.
   - Renamed history card view to `SvaramHistoryCard`.
   - Removed all legacy theme backwards-compatibility aliases.
   - Updated all UI references to "Svaram Unified Design System".
3. **Step 3: Validate Headless UI Snapshots:**
   - macOS: Verify `swift run Svaram --validate-ui` generates clean PNG baselines in `macos/ui/`.
   - Windows: Verify `Svaram.exe --validate-ui` produces matching 15 PNG snapshots without clipping or baseline misalignment.

---

## 7. Accessibility & Compliance Verification

- **Contrast Ratios:** Every text token tested against its backing surface passes WCAG 2.2 AA (>= 4.5:1 for normal copy, >= 3.0:1 for large display titles and icons).
- **Reduced Motion Support:** Respects `prefers-reduced-motion` on macOS and `SystemParameters.ClientAreaAnimation` on Windows, collapsing waveform bar animations to gentle opacity fades when enabled.
- **Focus Indicators:** High-visibility 2pt outer focus ring in Svaram Amber (`#F2A649`) on keyboard tab navigation.
- **Audio & Haptic Redundancy:** Subtle sound cues (`Tink` on macOS, bundled clean `.wav` on Windows) accompany all state transitions for eyes-free dictation confidence.

---

*This specification is the canonical UI/UX design and architectural contract for Svaram across macOS and Windows.*
