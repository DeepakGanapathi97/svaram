# Svaram UI/UX Design Brief
**Visual Design Guidelines, Design System Architecture & Layout Specifications**  
*Document ID: DOC-DSGN-04 • Version: 2.0.0 • Target: `main` Branch (macOS, Windows, Android)*

---

## 1. Design Philosophy & Creative Direction

Svaram's visual language is engineered around **Acoustic Focus & Low-Cognitive Load**:
- **Calm, Distraction-Free Surfaces:** The interface steps out of the way when the user is creating. Neutral surfaces with high semantic contrast ensure readability in high-density development environments.
- **Acoustic Resonance Motif:** Audio feedback is visually grounded in organic sound frequencies. Svaram's primary brand accent is **Resonant Warm Amber** (`#F2A649`), evoking warmth, human speech resonance, and intelligent transformation.
- **Native Symbiosis:** Desktop interfaces blend naturally into macOS and Windows 11/10 without artificial web wrappers or faux mobile ports.
- **Open-Source Freedom:** Eliminates all legacy prototype artifacts, multi-color diamond sparkles, and hand-traced icon clones in favor of permissively licensed open standards.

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
  - Eliminated legacy 4-color sparkle diamond logo in favor of Svaram canonical 5-bar waveform logo (`SvaramWaveformLogo`).
  - Eliminated legacy diamond gradient (`#4285F4`, `#EA4335`, `#FBBC05`, `#34A853`) in favor of Svaram Amber Resonance (`#F2A649` to `#A85A12`).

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

## 4. Typography Hierarchy (SIL OFL 1.1)

All typefaces are bundled offline under the **SIL Open Font License 1.1** without network font loading:

1. **`Geist` (UI Copy, Forms & Buttons):**
   - Geometric sans designed by Vercel for technical tools and code editors.
   - Scale:
     - `Caption`: 11pt / 14pt leading (Regular/Medium)
     - `Body Small`: 12.5pt / 16pt leading (Regular/Medium)
     - `Body Regular`: 13.5pt / 18pt leading (Regular/Medium)
     - `Body Strong`: 14.5pt / 20pt leading (SemiBold)
     - `Section Title`: 16pt / 22pt leading (SemiBold)
     - `Page Header`: 22pt / 28pt leading (Bold)
2. **`Instrument Serif` (Editorial Brand Wordmark & Display Headers):**
   - High-character serif used selectively for the Svaram wordmark (`size: 24pt`) and hero onboarding statements.
3. **`Geist Mono` / `Cascadia Mono` (Code, Hotkeys & Numerical Metrics):**
   - Tabular monospace used for timestamps (`00:14.2`), WPM pace (`142 WPM`), pricing (`₹0.042`), and hotkey badges (`⌥ Option`, `Right Alt`).

---

## 5. Component Library & Layout Standards

### 5.1 Open-Source Component Foundations
- **macOS:** Native SwiftUI 6 views (`SvaramHistoryCard`, `NonActivatingStatusPanel`) styled via `SvaramTokens.swift`. Zero 3rd-party SwiftPM dependencies.
- **Windows:** Native .NET 10 WPF integrated with **`WPF UI`** (`lepoco/wpfui`, MIT License). Provides native Windows 11 Fluent 2 controls, native progress rings, modern toggle switches, and Mica backdrops without installer bloat.
- **Iconography:** Standardized on **`Lucide Icons`** (MIT License, 24x24 viewBox, 2.0px stroke). Clean geometric paths replacing the 40+ raw SF Symbol clone paths on Windows and mapped 1:1 on macOS.

### 5.2 Layout Grids & Spacing
- Standard 8pt modular grid:
  - `space-3xs`: 2pt
  - `space-2xs`: 4pt
  - `space-xs`: 8pt
  - `space-sm`: 12pt
  - `space-md`: 16pt
  - `space-lg`: 24pt
  - `space-xl`: 32pt
- Radii:
  - `radius-control`: 8pt
  - `radius-card`: 14pt
  - `radius-sheet`: 20pt
  - `radius-pill`: 999pt (capsule)

### 5.3 Floating Pill Component States & Fallback Visuals
The floating pill (`SvaramFloatingPillView` / `PillWindow.xaml` / `SvaramPillOverlay`) implements 5 discrete visual states:
1. **Listening State:** 14 live audio bars (height 6pt to 28pt) dynamically rendered from RMS volume. Center resonance bar rendered in Resonant Amber (`#F2A649`).
2. **Processing State:** Indeterminate spinner ring with semantic context label (e.g. `Formatting for VS Code...`).
3. **Completed State:** Solid context confirmation pill with green/amber icon cue auto-fading after 1.2s.
4. **Fallback Toast State:** When target app blocks direct paste (e.g. elevated window or custom webview), the pill transitions to an Amber Warning cue (`#E8C15A`) displaying `Copied to clipboard (paste blocked)` with Lucide `ClipboardCopy` icon, confirming safe clipboard copy with zero text loss.
5. **Error State:** Coral error indicator (`#F07E70`) with plain-English explanation auto-resetting after 3.0s.

### 5.4 Design System Reference Links & Upstream Resources
- Svaram Unified Design System Spec: [docs/svaram-unified-design-system.md](svaram-unified-design-system.md)
- WPF UI Open-Source Library: [github.com/lepoco/wpfui](https://github.com/lepoco/wpfui)
- Lucide Icon System: [lucide.dev](https://lucide.dev)
- Geist Font Family: [github.com/vercel/geist-font](https://github.com/vercel/geist-font)
- Instrument Serif: [github.com/Instrument/instrument-serif](https://github.com/Instrument/instrument-serif)
