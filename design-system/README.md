# Svaram Design System (`design-system/`)

The visual source of truth for Svaram on macOS, Windows and Android: color tokens for light and dark, the Inter type scale, the Lucide icon set and the brand mark. Platforms never read this folder at runtime. Each one copies the values into its own project through a sync step (macOS: `node design-system/scripts/sync-tokens.mjs`, verified in the pre-push gate with `--check`).

## Principles

- Minimal and calm for a general audience: neutral surfaces, hairline borders, one accent.
- Amber is the only brand accent. It marks the primary capture action, keyboard focus and anything live (recording dot, meter bar, the pill's Done). Selection is neutral, never amber.
- Light and dark follow the system by default. The floating pill uses fixed dark `hud` colors so it reads over any app.
- One interface typeface (Inter) on every platform. Code inside dictated output uses the platform's system monospaced font.
- Every text pair meets WCAG AA (4.5:1) and every accent mark meets 3:1 in both themes. The sync script fails if a token change breaks this.

## Files

| Path | Contents |
| :--- | :--- |
| `tokens.json` (v4.0.0) | Semantic colors with `light` and `dark` values, fixed `hud` colors, radii, spacing, icon sizes, motion and the type scale |
| `icons/*.svg` | Lucide originals (`lucide-static@1.84.0`, ISC, `icons/LICENSE-lucide.txt`) |
| `icons/manifest.json` | Svaram icon names mapped to Lucide files, shared by every platform |
| `fonts/Inter-Variable.ttf` | Inter variable font (weights 100 to 900, optical size), SIL OFL 1.1 (`fonts/OFL-Inter.txt`) |
| `brand/svaram-icon.svg`, `brand/svaram-icon-1024.png` | App icon master |
| `scripts/sync-tokens.mjs` | Contrast audit, then generates `SvaramTokens.{swift,xaml}` and `SvaramIcons.{swift,xaml}` |

## Color

Semantic roles (light / dark):

| Token | Light | Dark | Use |
| :--- | :--- | :--- | :--- |
| `bg.canvas` | `#F7F6F3` | `#141312` | Window background |
| `bg.surface` | `#FFFFFF` | `#1C1B19` | Cards, top bar |
| `bg.raised` | `#EFEDE8` | `#262422` | Hover, selected rows |
| `bg.inset` | `#F3F2EE` | `#181715` | Inputs, quoted original speech |
| `bg.selected` | `#1C1B19` | `#EDEBE7` | Selected chip in a choice group (ink) |
| `text.primary` | `#1C1B19` | `#EDEBE7` | Headings, body |
| `text.secondary` | `#5A5751` | `#A9A49C` | Descriptions |
| `text.muted` | `#6F6B64` | `#8F8A82` | Meta, captions |
| `text.onSelected` | `#FFFFFF` | `#141312` | Text on `bg.selected` |
| `border.hairline` | primary at 8% | primary at 9% | Card and divider hairlines |
| `border.strong` | primary at 14% | primary at 16% | Emphasized edges |
| `accent.base` | `#F59E0B` | `#F59E0B` | Capture button fill, live bar |
| `accent.strong` | `#C2650A` | `#F59E0B` | Accent marks and toggles on surfaces |
| `accent.ink` | `#9A4A0C` | `#F7B955` | Accent text and icons |
| `accent.wash` | `#FDF0D5` | `#3A2C14` | Soft accent background |
| `accent.ring` | `#C2650A` at 50% | `#F59E0B` at 50% | Keyboard focus ring |
| `status.success*` | `#059669`, ink `#047857`, wash `#ECFDF5` | `#34D399`, ink `#6EE7B7`, wash `#0F2A20` | Ready, copied |
| `status.error*` | `#DC2626`, ink `#B91C1C`, wash `#FEF2F2` | `#F87171`, ink `#FCA5A5`, wash `#3B1615` | Failures, destructive confirm |

Fixed `hud` colors for the floating pill: `bg #151412`, `bay #1D1B18`, `control #282520`, `border #2E2B25`, `text #F5F3EE`, `textMuted #A8A296`, `live #F59E0B`, `success #34D399`, `error #FCA5A5`.

`legacyAliases` keeps former macOS token names compiling while views move to the semantic names; aliases are removed once no view uses them.

## Type

Inter on every platform, weights 400 and 500 only (600 is reserved for the wordmark).

| Role | Size / line height | Weight |
| :--- | :--- | :--- |
| `pageTitle` | 20 / 26 | 500 |
| `sectionTitle` | 15 / 20 | 500 |
| `cardTitle` | 14 / 20 | 500 |
| `reading` (dictated output) | 14 / 22 | 400 |
| `body` / `bodyStrong` | 13 / 18 | 400 / 500 |
| `control` / `controlStrong` | 12 / 16 | 400 / 500 |
| `caption` / `captionStrong` | 11 / 14 | 400 / 500 |
| `figure` (stat numbers) | 20 / 24 | 500, tabular digits |

Numbers use tabular digits wherever they line up in a column.

## Icons

Lucide at a 1.5 stroke with round caps and joins, 16 px by default and 14 px in dense rows, colored with the text role they sit next to. `icons/manifest.json` lists the 43 semantic names (for example `close` maps to `x`, `trash` to `trash-2`, `waveform` to `audio-lines`). To change an icon, add the Lucide SVG to `icons/` and edit one manifest line.

## Spacing, radius and motion

- Spacing: 4, 8, 12, 16, 20, 24, 32 (4 px grid).
- Radius: card 16, control 12, compact 8, micro 4, pill fully rounded. Inner radius equals outer radius minus padding, never below 4.
- Motion: one curve `cubic-bezier(0.22, 1, 0.36, 1)` at 140, 200 and 320 ms. Hover is a surface tint, press scales to 0.98, keyboard focus shows a 2 px `accent.ring`.

## Brand mark

A warm obsidian squircle (`#22201C` to `#121110`) with five rounded bars. Four are ivory and the fourth is flat amber `#F59E0B`, the same value as the live accent. Use it for app icons, installers and the in-app header mark. It looks the same in light and dark mode.

## Platform consumption

| Platform | Local copy | Sync | Status |
| :--- | :--- | :--- | :--- |
| macOS (SwiftUI + AppKit) | `macos/Sources/Svaram/Frontend/Design/{SvaramTokens,SvaramIcons}.swift`, `macos/Sources/Svaram/Resources/Fonts/Inter-Variable.ttf` | `node design-system/scripts/sync-tokens.mjs` (`--check` in the pre-push gate) | Active |
| Windows (WinUI 3) | `windows/Sources/Frontend/Design/{SvaramTokens,SvaramIcons}.xaml`, `windows/Sources/Resources/Fonts/Inter-Variable.ttf` | `node design-system/scripts/sync-tokens.mjs` (`--check` covers both XAML files) | Active |
| Android (Jetpack Compose) | `Color.kt` light and dark schemes, `Type.kt` with Inter, VectorDrawables from Lucide | Generate from `tokens.json` and `icons/manifest.json` when the Android build starts | Planned |

### Windows XAML naming convention

`sync-tokens.mjs` emits two WinUI 3 `ResourceDictionary` files under `windows/Sources/Frontend/Design/` using `Sv` PascalCase keys (converting any 8-digit CSS `#RRGGBBAA` or `rgba()` alpha values to XAML `#AARRGGBB`):

- **`SvaramTokens.xaml`**:
  - `ThemeDictionaries` `"Light"` and `"Dark"`: `<Color x:Key="Sv<Group><Role>Color">` and `<SolidColorBrush x:Key="Sv<Group><Role>Brush">` for every semantic token (for example `SvBgCanvasColor`, `SvBgCanvasBrush`).
  - `ThemeDictionaries` `"HighContrast"`: every semantic `Sv<Group><Role>Brush` mapped to `{ThemeResource SystemColor...Color}` (`Window`, `WindowText`, `Highlight`, `HighlightText`, `GrayText`, `ButtonFace`).
  - Fixed pill tokens: `SvHud<Role>Color` and `SvHud<Role>Brush` outside `ThemeDictionaries`.
  - Metrics & motion: `CornerRadius` (`SvRadiusCard`..`SvRadiusPill`), `x:Double` spacing (`SvSpacingXs`..`SvSpacingXxxl`), icon metrics (`SvIconStroke`, `SvIconSmall`, `SvIconDefault`), `x:String` `TimeSpan` durations (`SvMotionFast`, `SvMotionStandard`, `SvMotionSmooth`), and four `x:Double` Bezier points (`SvMotionEaseX1`, `SvMotionEaseY1`, `SvMotionEaseX2`, `SvMotionEaseY2`).
  - Typography: `FontFamily` (`SvFontFamily` -> `ms-appx:///Fonts/Inter-Variable.ttf#Inter`), plus `x:Double` `SvType<Name>Size`, `SvType<Name>LineHeight`, and `FontWeight` `SvType<Name>Weight` (`Normal`, `Medium`, `SemiBold`).
- **`SvaramIcons.xaml`**: one `<x:String x:Key="SvIcon<PascalName>">` per manifest icon holding `24x24` Lucide Path mini-language geometry (`M`, `L`, `C`, `Z` commands, arcs pre-converted to cubics).

## Consumer copy

Use plain, user-friendly product copy: describe the Gemini API key card, model selection, and setup steps clearly while keeping internal implementation terms (such as TCC, proxy, or internal pipeline labels) out of the interface.
