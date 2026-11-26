# Svaram UI/UX Design Brief
**Visual Design Guidelines, Design System Architecture & Layout Specifications**  
*Document ID: DOC-DSGN-04 • Version: 2.0.0 • Target: `main` Branch (macOS Active, Android Paused; Windows Removed via TCK-909)*

---

## 1. Design Philosophy & Creative Direction

Svaram's visual language is engineered around **Acoustic Focus & Low-Cognitive Load**:
- **Calm, Distraction-Free Surfaces:** The interface steps out of the way when the user is creating. Neutral surfaces with high semantic contrast preserve readability across both Light and Dark macOS appearances.
- **Acoustic Resonance Motif:** Audio feedback is visually grounded in organic sound frequencies. Svaram's primary brand accent is **Resonant Warm Amber** (`#F2A649`), evoking warmth, human speech resonance, and intelligent transformation.
- **Native Symbiosis:** macOS integrates natively with Apple's Light and Dark system appearances (`NSVisualEffectView` + adaptive `SvaramTokens` dynamic `NSColor`) without forced `.preferredColorScheme(.light)` overrides or `.white`/`.aqua` window locks.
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

## 4. Typography Hierarchy

Svaram uses clean native system typefaces on macOS (`SF Pro` system sans for UI copy, New York / system editorial serif selectively for hero display titles, and `SF Mono` tabular monospace for timestamps, metrics, and hotkey badges) alongside `Geist`, `Instrument Serif`, and `Geist Mono` tokens defined in `design/tokens.json` (`2.0.0`):

1. **System Sans / `Geist` (UI Copy, Forms & Buttons):**
   - High-legibility sans designed for technical tools and code editors.
   - Scale:
     - `Caption`: 11pt / 14pt leading (Regular/Medium)
     - `Body Small`: 12.5pt / 16pt leading (Regular/Medium)
     - `Body Regular`: 13.5pt / 18pt leading (Regular/Medium)
     - `Body Strong`: 14.5pt / 20pt leading (SemiBold)
     - `Section Title`: 16pt / 22pt leading (SemiBold)
     - `Page Header`: 22pt / 28pt leading (Bold)
2. **System Serif / `Instrument Serif` (Editorial Brand Wordmark & Display Headers):**
   - High-character editorial serif used selectively for hero onboarding and section headers.
3. **System Monospace / `Geist Mono` (Code, Hotkeys & Numerical Metrics):**
   - Tabular monospace used for timestamps (`00:14.2`), WPM pace (`142 WPM`), pricing (`₹0.042`), and hotkey badges (`⌥ Right`).

---

## 5. Component Library & Layout Standards

### 5.1 Open-Source Component Foundations
- **macOS:** Native SwiftUI 6 modular architecture (`Views/Theme/SvaramTokens.swift` generated deterministically from `design/tokens.json` via `scripts/tokens/build.mjs`, `Views/Theme/SvaramTheme.swift`, `Views/Components/{MarkdownText,FlowLayout,SvaramWaveformLogo,DirectAndSmartCards,SvaramHistoryCard}.swift`, `Views/Hub/HubSidebarView.swift`, and `Views/Hub/Tabs/*.swift`) paired with `StatusPillWindow` (`NSPanel`). Zero third-party SwiftPM dependencies.
- **Rich Markdown Rendering (`MarkdownText.swift`):** Renders inline formatting (`**bold**`, `*italic*`, `` `code` ``) and structured bullet/numbered lists natively inside `SvaramHistoryCard` and `LatestDictationCard`.
- **Windows *(Removed via TCK-909)*:** Previously `.NET 10` WPF + `WPF UI`; removed from `main`.
- **Iconography:** Semantic macOS SF Symbols aligned 1:1 with Lucide vector semantics (`lucide.dev`, MIT License).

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
The `400x72` floating pill (`StatusPillWindow.swift` / `SvaramPillOverlay`) implements 5 discrete visual states with fixed-width `.fixedSize(horizontal: true, vertical: false)` status labels to prevent truncation:
1. **Listening State:** Live audio bars dynamically rendered from calibrated RMS volume. Center resonance bars rendered in Resonant Amber (`#F2A649`).
2. **Processing State:** Indeterminate spinner ring with semantic context label (e.g. `Formatting for VS Code...`).
3. **Completed State:** Solid context confirmation pill with green/amber icon cue auto-fading after 1.2s.
4. **Warning / No-Speech & Clipboard Fallback State:** Transition to Amber Warning cue (`#E8C15A`) when silent audio ends after >0.8s (`"Didn't catch that"`, resetting after `1.8s`) or when auto-paste falls back to clipboard (`"Copied to clipboard"`).
5. **Error State:** Coral error indicator (`#F07E70`) with secret-redacted plain-English explanation auto-resetting after 3.0s.

### 5.4 Settings Credential Card States
1. **Out-of-the-Box Cloud Proxy:** Visual badge indicates active zero-configuration cloud inference (`Managed Edge Proxy Active`) requiring zero manual key entry, with a `Test Connection` check routed to `verifyBackendConnectivity()`.
2. **BYOK Personal Override (Expandable Disclosure):** Provides `SecureField` with paste helper and `Save & Verify` button. Upon verification, displays emerald shield badge (`API Key Saved & Active`) with masked bullet indicator and option to revert to Managed Proxy.

### 5.5 Design System Reference Links & Upstream Resources
- Svaram Unified Design System Spec: [docs/svaram-unified-design-system.md](svaram-unified-design-system.md)
- Canonical Token Spec & Exporter: `design/tokens.json`, `scripts/tokens/build.mjs`
- Lucide Icon System: [lucide.dev](https://lucide.dev)
