# Svaram Engineering Roadmap: Windows-to-macOS 100% UI/UX & Feel Parity

**Milestone:** 100% macOS UI/UX Re-creation on Windows  
**Reference Source:** `macos/Sources/Svaram/Views/`, `macos/ui/`, `design-system/`  
**Target Platform:** Windows (WPF / .NET 8 / WinUI) in `windows/Svaram.Windows/`  
**Constraint:** Zero changes to `macos/`. All modifications strictly within `windows/` and shared `design-system/`.

---

## Phases Overview

```mermaid
flowchart TD
    P1["Phase 1: Design System & Tokens Centralization<br/>(COMPLETED)"] --> P2["Phase 2: Typography & WPF Rendering Engine Modernization"]
    P2 --> P3["Phase 3: Studio Navigation Glides & Fluid Tab Transitions"]
    P3 --> P4["Phase 4: Progressive Accordions, Chevrons & Mic Pulse Physics"]
    P4 --> P5["Phase 5: Ambient Floating HUD Spring Physics & Fluid Waveform"]
    P5 --> P6["Phase 6: End-to-End Visual Audit & Automated Parity Verification"]
```

---

### Phase 1: Design System & Tokens Centralization (Status: COMPLETED)
- [x] Extract canonical color palette (`windowWhite`, `canvasBg`, `googleBlue`, `activeCharcoal`, etc.) into `design-system/tokens.json`.
- [x] Standardize 30+ vector geometries matching Apple SF Symbols into `design-system/icons.json`.
- [x] Draft master cross-platform design specifications in `design-system/STANDARDS.md`.

---

### Phase 2: Typography & WPF Rendering Engine Modernization
**Goal:** Match macOS's crisp Apple SF Pro text rendering and optical weights on Windows.
- Enable high-DPI subpixel text formatting (`TextOptions.TextFormattingMode="Display"`, `TextOptions.TextRenderingMode="ClearType"`, `RenderOptions.ClearTypeHint="Enabled"`).
- Adopt `Segoe UI Variable Display` for headers and `Segoe UI Variable Text` for body/labels with optical tracking (-0.3px to +0.2px).
- Create centralized XAML resource dictionary `Themes/DesignTokens.xaml` mapping `tokens.json` to native WPF Brushes, CornerRadii, and FontSizes.

---

### Phase 3: Studio Navigation Glides & Fluid Tab Transitions
**Goal:** Eliminate abrupt WPF view snapping; replicate macOS SwiftUI spring tab navigation and capsule button hovers.
- Replace instant tab swapping (`Visibility.Collapsed/Visible`) with a fluid transition host (`TransitioningContentControl` or custom double-buffered animation container) featuring a 220ms opacity crossfade and 6pt vertical glide.
- Implement smooth 150ms ease-out hover states on all navigation pills, style pills, and card buttons.
- Match macOS capsule selection aesthetics: active `#C2E7FF` fill with `#001D35` text, inactive smooth hover highlight.

---

### Phase 4: Progressive Accordions, Chevrons & Mic Pulse Physics
**Goal:** Replicate macOS collapsible accordions, rotating chevrons, and organic mic halo breathing.
- Implement animated accordion height expansion/collapse (280ms fluid spring curve) for:
  - Gemini Model Selector (with active model pinned and deduplicated alternatives).
  - Contextual Style Presets accordion.
  - Custom Prompt Editor accordion.
  - Hands-Free Shortcut & Diagnostics accordion.
- Animate chevron rotation smoothly 180° (`RotateTransform` with 0.5, 0.5 center).
- Add organic breathing pulse animation to the recording mic halo (92pt disc scaling 1.0 to 1.12 with soft opacity modulation).

---

### Phase 5: Ambient Floating HUD Spring Physics & Fluid Waveform
**Goal:** Match macOS `StatusPillWindow` floating HUD feel, entrance physics, dynamic gradients, and live waveform.
- Replicate macOS spring entrance: pill slides up from 20pt below target while scaling from 0.95 to 1.0 (`response: 0.32, dampingFraction: 0.82`).
- Implement dynamic 1.5pt state gradient borders:
  - Listening: Cyan to Purple (`#4285F4` -> `#9C51E0`).
  - Processing: Blue to Violet (`#4285F4` -> `#8C5CF5`).
  - Completed: Green to Mint (`#34A853` -> `#00E5A3`).
  - Error: Red to Orange (`#EA4335` -> `#FB8C00`).
- Implement smooth 15-bar acoustic waveform with rounded caps (1.5pt radius), gradient fill (`#73B8FF` to `white`), and linear 40ms height interpolation.
- Replicate 1.2-second post-paste delay before smooth slide-down and fade dismissal.

---

### Phase 6: End-to-End Visual Audit & Automated Parity Verification
**Goal:** Verify 100% visual and behavioral parity across all 12 reference screens in `macos/ui/`.
- Verify zero window focus stealing on Windows during dictation and paste across VS Code, Chrome, Notepad, and Windows Terminal.
- Run all 93 unit and regression tests in `windows/Svaram.Tests/`.
- Re-publish and install release binary using `build_windows.ps1` and `install_windows.ps1`.
