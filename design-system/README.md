# Svaram Design System (`design-system/`)

> **Showcase & Copy Source of Truth:** This directory holds Svaram's platform-agnostic visual identity, color tokens, typography binaries, brand marks, and 31 geometric icons so **macOS**, **Windows**, and **Android** look and behave as one product.  
> Platform implementations stay **100% self-contained** — they copy assets locally into their own project tree (and verify alignment explicitly via `node design-system/scripts/sync-tokens.mjs`) rather than coupling builds to sibling folders.

---

## 1. Design Philosophy: Warm Stone Light + Obsidian Acoustic Focus

Svaram pairs a calm daytime writing workspace (**Warm Stone Light**) with a focused dark hardware-style capture deck and floating HUD (**Obsidian**) punctuated by **Resonant Amber** accents:

- **Low Cognitive Load:** Warm neutral canvas (`#F5F4F0`) and crisp elevated cards (`#FFFFFF`) keep dictated text effortless to scan without harsh stark-white glare.
- **High-Contrast Active Capture:** Voice capture surfaces (`Acoustic Capture` deck and the non-activating Floating Status Pill) always render on Warm Obsidian (`#151412`) so live audio bars and `Done` / `Cancel` controls stay unmistakable over any application window.
- **Zero-Emoji Iconography:** Every navigation tab, output mode tile, and button uses deterministic `24×24` single-stroke vector geometry (`1.5px` stroke, round caps & joins) — never OS-inconsistent emoji glyphs.

---

## 2. Canonical Brand Mark (`brand/`)

- **Assets:** [`brand/svaram-icon.svg`](file:///Users/deepakganapathi/Projects/svaram/design-system/brand/svaram-icon.svg) and [`brand/svaram-icon-1024.png`](file:///Users/deepakganapathi/Projects/svaram/design-system/brand/svaram-icon-1024.png)
- **Container Squircle:** Rounded square on `#1B1D24` → `#0D0E11` vertical dark gradient (`850×850`, `rx=191` inside `1024×1024` canvas, `6px` subtle `#FFFFFF` rim at `13%` opacity).
- **5-Bar Waveform Geometry:** Five vertical rounded pill bars (`66px` width, `rx=33` in `1024×1024` space):
  - **Bar 1 (Ivory):** `x=278, y=452, height=187` (`#FAFAFA` → `#E1E2E6`)
  - **Bar 2 (Ivory):** `x=379, y=308, height=357` (`#FAFAFA` → `#E1E2E6`)
  - **Bar 3 (Ivory, tallest peak):** `x=479, y=274, height=476` (`#FAFAFA` → `#E1E2E6`)
  - **Bar 4 (Resonant Amber highlight):** `x=579, y=376, height=323` (`#FBBF24` → `#F59E0B` → `#D97706`)
  - **Bar 5 (Ivory):** `x=680, y=393, height=170` (`#FAFAFA` → `#E1E2E6`)
- **Consistency Rule:** Use the 5-bar dark obsidian waveform squircle exclusively for app icons, installers, toolbars, and small header badges across all OS targets.

---

## 3. Color Palette (`tokens.json` v3.1.0)

Defined in [`tokens.json`](file:///Users/deepakganapathi/Projects/svaram/design-system/tokens.json):

| Token | Hex | Surface / Semantic Role |
| :--- | :--- | :--- |
| `bg.canvas` | `#F5F4F0` | Warm Stone main application background |
| `bg.surface` | `#FFFFFF` | Cards, Top Command Bar, inspector panels |
| `bg.surfaceSubtle` | `#FAF9F6` | Inset containers, raw transcript boxes, search inputs |
| `bg.surfaceRaised` | `#EFECE4` | Hover fills, active selection surfaces, inactive mode tracks |
| `bg.obsidian` | `#151412` | Acoustic Capture bay & Floating HUD Status Pill |
| `bg.obsidianBay` | `#1D1B18` | Recessed inner bay inside dark surfaces |
| `bg.obsidianControl` | `#282520` | Secondary interactive buttons on Obsidian |
| `bg.obsidianMuted` | `#4A4740` | Inactive acoustic meter dots on Obsidian |
| `border.subtle` | `#E5E2D9` | Default Warm Stone card hairlines (`1px`/`1pt`) |
| `border.strong` | `#D8D4C8` | Emphasized dividers and active selection edges |
| `border.obsidian` | `#2E2B25` | Obsidian panel perimeter ring |
| `border.obsidianStrong` | `#3D3931` | Dark pill Cancel (`✕`) control fill & contrast ring |
| `text.primary` | `#1A1916` | Headings and primary dictated output copy |
| `text.secondary` | `#57544E` | Supporting descriptions and subtitles |
| `text.muted` | `#6B675F` | Section captions, counts, tabular metadata (WCAG AA on light surfaces) |
| `text.onObsidian` | `#F5F3EE` | Primary text & icon stroke inside Obsidian containers |
| `text.onObsidianMuted` | `#A8A296` | Secondary hints inside Obsidian containers |
| `text.onAccent` | `#151412` | High-contrast ink over bright Amber controls |
| `accent.primary` | `#D97706` | Active nav icons, primary indicators, focus edges |
| `accent.amber` | `#F59E0B` | Active waveform resonance bar & Floating Pill `Done` button |
| `accent.amberBright` | `#FBBF24` | High-visibility Amber highlight & no-speech HUD cue |
| `accent.amberWash` | `#FEF3C7` | Soft amber highlight tint behind active tags |
| `accent.amberWashStrong` | `#FDE68A` | Emphasized amber tag surface over `amberWash` |
| `accent.amberInk` | `#92400E` | Accessible dark amber ink over light & `amberWash` surfaces |
| `status.success` / `Ink` / `Bright` / `Wash` | `#059669` / `#047857` / `#34D399` / `#ECFDF5` | Connection active, WCAG AA success text, copied/pasted confirmations |
| `status.error` / `Ink` / `Bright` / `Wash` | `#DC2626` / `#B91C1C` / `#FCA5A5` / `#FEF2F2` | Failure alerts, WCAG AA error text, destructive controls |
| `status.warning` | `#D97706` | Permission prompts and caution notices |

---

## 4. Layout Metrics, Radii & Spacing Scale

| Token | Value (`px` / `pt` / `dp`) | Usage |
| :--- | :--- | :--- |
| `radius.card` | `16` | Main cards, Acoustic Capture deck, inspector containers |
| `radius.control` | `12` | Mode matrix tiles, inset panels, editors, segmented tracks |
| `radius.compact` | `8` | Action buttons, nav segments, filter chips, nested controls |
| `radius.micro` | `4` | Tags, status badges, keycaps |
| `radius.pill` | `999` | Floating Status Pill HUD |
| `icon.strokeWidth` | `1.5` | Uniform geometric SVG stroke weight |
| `spacing.xs` → `xxxl` | `4, 8, 12, 16, 20, 24, 32` | Strict 4px/4pt spatial grid |

---

## 5. Typography (`fonts/`)

Bundled statically under [`fonts/`](file:///Users/deepakganapathi/Projects/svaram/design-system/fonts/) under **SIL Open Font License 1.1** (see [`FONT-LICENSES.md`](file:///Users/deepakganapathi/Projects/svaram/design-system/fonts/FONT-LICENSES.md)):

| Family | Weights Included | Usage |
| :--- | :--- | :--- |
| **Plus Jakarta Sans** | Regular (`400`), Medium (`500`), SemiBold (`600`), Bold (`700`) | All UI copy, tabs, mode cards, form labels, dictated prose |
| **JetBrains Mono** | Regular (`400`), Medium (`500`), SemiBold (`600`) | Tabular WPM, currency telemetry (`₹`/`$`), timestamps, inline code, shortcut chips (`⌥ Right`) |

---

## 6. Vector Icon Library (`icons/`, 31 SVG Masters)

All `31` UI icons sit inside [`icons/`](file:///Users/deepakganapathi/Projects/svaram/design-system/icons/) (`24×24` `viewBox`, `fill="none"`, `stroke="currentColor"`, `stroke-width="1.5"`, `stroke-linecap="round"`, `stroke-linejoin="round"`):

| Category | Icon Names (`icons/<name>.svg`) |
| :--- | :--- |
| **Navigation & Chrome (5)** | `mic` (Studio), `history` (Transcripts), `book` (Vocabulary), `sliders` (Preferences), `help` (How It Works) |
| **Output Modes (8)** | `compass` (Smart Contextual), `feather` (Polish), `waveform` (Direct Transcript), `terminal` (Structured Prompt), `list` (Key points), `briefcase` (Formal), `compress` (Short), `expand` (Long) |
| **Actions, Controls & Status (18)** | `stop`, `check`, `close`, `copy`, `clipboard`, `mic-plus`, `trash`, `search`, `plus`, `keyboard`, `globe`, `shield-check`, `alert`, `refresh`, `chevron-down`, `external`, `pill`, `bolt` |

---

## 7. Cross-Platform Parity & Consumption Rules

| Platform | Target Destination (`Local Copy`) | Sync Mechanism | Status |
| :--- | :--- | :--- | :--- |
| **macOS (SwiftUI 6 + AppKit)** | `macos/Sources/Svaram/Frontend/Design/{SvaramTokens,SvaramIcons}.swift` & `macos/Sources/Svaram/Resources/Fonts/*.ttf` | `node design-system/scripts/sync-tokens.mjs` (verified via `--check`) | Active |
| **Windows (WinUI 3 / WPF UI)** | `windows/` Resource Dictionaries (`SvaramTokens.xaml`, `SvaramIcons.xaml`) + Segoe / bundled fonts | Copy/convert from `tokens.json` + `icons/*.svg` when Windows build begins | Planned |
| **Android (Kotlin / Jetpack Compose)** | `android/` Compose `Color.kt`, `Type.kt`, VectorDrawables (`icons/*.svg`) + bundled fonts | Copy/convert from `tokens.json` + `icons/*.svg` when Android build begins | Planned |

### Consumer UI Copy Standards Across Every OS
- Keep end-user copy clean and human-friendly: show **Svaram Cloud Service**, **Cloud Service Active**, **Check Connection**, and `"All good. Connected and ready to dictate."`.
- Omit raw model IDs, API key fields, developer proxy labels, and technical endpoint jargon from consumer settings and floating status UI.
