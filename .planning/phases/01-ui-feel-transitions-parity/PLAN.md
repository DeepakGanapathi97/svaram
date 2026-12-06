# GSD Plan: 100% macOS UI/UX, Transitions, Typography & HUD Feel Parity on Windows

**Document:** `PLAN.md`  
**Phase:** 01-ui-feel-transitions-parity  
**Owner:** Antigravity Pairing Assistant  
**Target:** `windows/Svaram.Windows/`  
**Strict Invariant:** Zero modifications to `macos/`.

---

## 1. Executive Summary & Objective

While the Windows app currently matches the functional capabilities, color hex codes, and vector icon geometries of macOS, its **tactile feel, motion dynamics, font clarity, and transition smoothness** remain behind the native macOS SwiftUI implementation.

This plan details the exact architectural refactor to reconstruct the tactile "glides, springs, and crisp typography" of macOS onto Windows WPF / .NET 8.

---

## 2. Gap Analysis: macOS vs Current Windows

| Dimension | macOS Implementation (`macos/`) | Current Windows Implementation (`windows/`) | Parity Target |
| :--- | :--- | :--- | :--- |
| **Typography & Subpixel Hinting** | Apple SF Pro (Display, Text, Rounded) with subpixel anti-aliasing and tight negative tracking (-0.3px) | Default Segoe UI with default WPF GDI-like rendering mode (slight blurriness at 12–14pt) | Explicit `Display` mode, `ClearTypeHint="Enabled"`, `Segoe UI Variable Display` & `Text` with matching optical tracking |
| **Tab Navigation Transition** | Smooth fluid spring gliding (`.animation(.spring(response: 0.32, dampingFraction: 0.82))`) | Instant snap between views (`Visibility = Collapsed / Visible`) | Double-buffered transition container with 220ms crossfade and 6pt vertical glide |
| **Button & Pill Hover Feedback** | Smooth 150ms ease-out background and scale interpolation | Abrupt WPF color changes or default button chrome | Custom WPF ControlTemplates with smooth 150ms Storyboard color transitions |
| **Accordions & Chevrons** | Fluid spring height expansion + 180° animated chevron rotation | Instant height snap + static chevron geometry swap | Smooth height/layout animation (280ms) + 180° rotating `RotateTransform` on chevron |
| **Recording Mic Halo** | Continuous organic breathing pulse (scale 1.0 to 1.15) | Static red circle ellipse | Looping WPF Storyboard scale/opacity animation during recording |
| **Floating HUD Entrance** | Spring slide-up from -20pt combined with scale 0.95 -> 1.0 | Immediate window pop-in | Spring-eased slide & scale entrance animation |
| **HUD Border Gradient** | State-driven dynamic linear gradient (Cyan-Purple, Blue-Violet, Green-Mint, Red-Orange) | Solid or simple stroke | Multi-stop `LinearGradientBrush` dynamically interpolated per state |
| **HUD Waveform Dynamics** | 15 bars, 40ms linear level interpolation, rounded caps, gradient fill (`#73B8FF` to `white`) | 15 static or stepped height changes | Animated height transitions with 40ms dispatcher loop and rounded 1.5pt caps |
| **HUD Auto-Dismiss** | 1.2s delay after completion followed by smooth slide-down and fade | Immediate hide | Timed storyboard fade & slide exit |

---

## 3. Phased Task Breakdown

### Task 1: Centralize Standards & Tokens (Done)
- Created `design-system/tokens.json`, `design-system/icons.json`, and `design-system/STANDARDS.md`.
- Established master source of truth for colors, typography, layout dimensions, spring curves, and icon geometries.

### Task 2: Modernize Windows Typography & Render Options
- Update `HubMainWindow.xaml` and `App.xaml`:
  - Set `TextOptions.TextFormattingMode="Display"`
  - Set `TextOptions.TextRenderingMode="ClearType"`
  - Set `TextOptions.TextHintingMode="Fixed"`
  - Set `RenderOptions.ClearTypeHint="Enabled"`
- Set primary font family to `Segoe UI Variable Display, Segoe UI` for titles and `Segoe UI Variable Text, Segoe UI` for body text.
- Apply optical tracking and letter spacing matching macOS specifications.

### Task 3: Implement Fluid Tab Gliding & Smooth Navigation
- Create a reusable transition host in `HubMainWindow.xaml` replacing the raw `Visibility` toggles.
- Animate active sidebar pill with smooth capsule background transition.
- Implement smooth 150ms hover feedback on sidebar items, mode pills, and action buttons.

### Task 4: Progressive Accordions, Rotating Chevrons & Mic Pulse Animation
- Add smooth height/opacity animation (`DoubleAnimation` with cubic ease) to:
  - Model Selector accordion
  - Style Presets accordion
  - Custom Prompt Editor accordion
  - Diagnostics accordion
- Add `RotateTransform` to `ToggleModelListChevron`, `ToggleStylePresetsChevron`, and `ToggleShortcutMoreChevron`, animating from 0° to 180°.
- Add a looping breathing pulse Storyboard (`ScaleTransform` from 1.0 to 1.12 with soft opacity modulation) to `RecordMicHalo` when recording is active.

### Task 5: Ambient Floating HUD Spring Physics, Dynamic Halo & Waveform
- In `StatusPillOverlayWindow.xaml` and `.cs`:
  - Implement spring-eased slide-up and scale entrance (`RenderTransform` with `TranslateTransform` and `ScaleTransform`).
  - Add state-reactive dynamic gradient borders:
    - Listening: `#4285F4` to `#9C51E0` (Cyan to Purple)
    - Processing: `#4285F4` to `#8C5CF5` (Blue to Violet)
    - Completed: `#34A853` to `#00E5A3` (Green to Mint)
    - Error: `#EA4335` to `#FB8C00` (Red to Orange)
  - Connect live audio levels to waveform bar height animations (40ms linear interpolation with `#73B8FF` to `white` gradient).
  - Implement 1.2s auto-dismissal delay with smooth fade and slide-down exit.

### Task 6: Visual Audit, Automated Testing & Packaging
- Compare running Windows app directly against the 12 reference screens in `macos/ui/`.
- Ensure zero window focus loss during dictation across VS Code, Chrome, Terminal, and Notepad.
- Run all 93 unit tests in `windows/Svaram.Tests/`.
- Compile and install the final package via `build_windows.ps1` and `install_windows.ps1`.

---

## 4. Verification & Acceptance Criteria

1. **Visual Parity:**
   - Sidebar, canvas stage, cards, pills, and HUD match `macos/ui/` pixel metrics.
   - Text is crisp with zero blurriness using Windows ClearType display formatting.
2. **Feel & Glide Parity:**
   - Tab switching glides with an opacity crossfade and vertical translation instead of an abrupt snap.
   - Accordions expand smoothly with 180° chevron rotation.
   - Mic halo breathes organically during recording.
   - Status pill slides up gracefully from the bottom of the screen with spring physics.
3. **Behavioral Parity:**
   - Zero focus hijacking when recording starts or finishes.
   - Hotkey triggers hands-free recording; second tap finishes and direct-pastes.
   - 100% test pass rate across `Svaram.Tests`.
   - Zero modifications to `macos/`.
