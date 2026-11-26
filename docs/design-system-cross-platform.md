# Svaram Cross-Platform Design Architecture (macOS, Windows, Android)

All visual tokens, vector icon geometry, and font binaries live once under `design/` and compile deterministically into native UI primitives for macOS (SwiftUI), Windows (WPF XAML), and Android (Jetpack Compose) via `scripts/design/build.mjs`.

## Single Source of Truth Layout

| Source Path | Role | Generated / Consumed Target |
| :--- | :--- | :--- |
| `design/tokens.json` | Warm Stone Light (`#F5F4F0`), Surface (`#FFFFFF`), Obsidian Capture (`#12141A`), Amber (`#D97706` / `#F59E0B`), Radii (`16 / 12 / 8 / 999`), Spacing (`4..24`), Stroke (`1.85`), Typography | `SvaramTokens.swift`, `design/generated/windows/SvaramTokens.xaml`, `design/generated/android/SvaramTokens.kt` |
| `design/icons/*.svg` | 31 pure Bezier `24x24` `1.85px` round-stroke icons (zero Unicode emojis, zero SF Symbols) | `SvaramIcons.swift`, `design/generated/windows/SvaramIcons.xaml`, `design/generated/android/SvaramIcons.kt` |
| `design/fonts/*.ttf` | Bundled SIL OFL weights (`PlusJakartaSans` Regular/Medium/SemiBold/Bold, `JetBrainsMono` Regular/Medium/SemiBold) | `macos/Sources/Svaram/Resources/Fonts/`, WPF `/Assets/Fonts/#...`, Android `res/font/` (lowercase underscore names mapped in `SvaramTypography`) |
| `assets/icons/svaram-icon.svg` | Canonical 5-bar obsidian and amber squircle brand mark | macOS `.icns`, Windows `.ico`, Android `mipmap-*/ic_launcher.png`, inline vector marks |

## Verification Gate

Run `node scripts/design/build.mjs --check` in CI or before builds to confirm that SwiftUI, WPF XAML, and Compose generated outputs match `design/` cleanly across macOS (`LF`), Linux, and Windows (`CRLF`).

## Cross-Platform Consumption Blueprint (Windows & Android)

### Android (Jetpack Compose)
When resuming `Android/`:
1. Copy `design/generated/android/SvaramTokens.kt` (`SvaramColors`, `SvaramRadii`, `SvaramSpacing`, `SvaramTypography`) and `design/generated/android/SvaramIcons.kt` into `app/src/main/java/com/deepakganapathi/svaram/ui/theme/`.
2. Copy the 7 static weights from `design/fonts/*.ttf` into `app/src/main/res/font/` as lowercase underscores (`plus_jakarta_sans_regular.ttf`..`bold.ttf`, `jetbrains_mono_regular.ttf`..`semibold.ttf`) to construct Compose `FontFamily` instances matching `SvaramFonts`.
3. Mirror the 5-tab top command shell and floating overlay pill (`SvaramColors.bgObsidian`, `SvaramColors.accentAmber`, `SvaramIcons.Mic`/`Check`/`Close`).

### Implementing Identical UI on Windows (WPF) After macOS Stabilization

When rebuilding `Svaram.Windows` on `.NET 10`:

1. **Resources & Merge Dictionaries**: Include `design/generated/windows/SvaramTokens.xaml` and `design/generated/windows/SvaramIcons.xaml` inside `App.xaml` `<ResourceDictionary.MergedDictionaries>` and copy `design/fonts/*.ttf` with `<Resource Include="Assets\Fonts\*.ttf"/>` so `FontSans` and `FontMono` render identically to macOS `SvaramFonts`.
2. **Icons Without Emojis**: Replace all Unicode nav glyphs with `<Path Data="{StaticResource IconMic}" Stroke="{StaticResource BrushTextSecondary}" StrokeThickness="1.85" StrokeStartLineCap="Round" StrokeEndLineCap="Round" StrokeLineJoin="Round" Width="15" Height="15" Stretch="Uniform"/>`.
3. **Unified Top Command Bar**: Build a `54` DIP Grid header with a rendered 5-bar `SvaramBrandMark` custom control, centered 4-tab switcher (`Studio`, `Transcripts`, `Vocabulary`, `Preferences`), active hotkey badge (`Right Alt`), live INR/WPM metric badge, and trailing `?` help toggle (`How It Works`).
4. **Acoustic Capture Card & Split Mode Matrix**: Keep `Acoustic Capture` calm and dotted when idle (`IsRecording == false`), and bind its 8 waveform bar heights + the `WS_EX_NOACTIVATE` obsidian Floating Pill directly to real-time NAudio PCM RMS frames. Use split buttons inside the `2x4` Output Mode Matrix where clicking the trailing chevron opens a WPF `<Popup Placement="Bottom">` preset list matching `ModePresetPopoverView`.
5. **Master-Detail Transcripts, Vocabulary & Preferences**: Match macOS's two-pane `TranscriptsTabView`, pill add bar in `VocabularyTabView`, and asymmetrical two-column `PreferencesTabView` layout (Left: compact `Svaram Cloud Service` card showing `Cloud Service Active`, `Single-Pass`, and `Check Connection` above always-visible `Output Modes & Prompt Style` with 8 mode pills + inline style preset chips and a collapsible `Customize Prompt Instructions` editor + `Reset to Default` below; Right: `Usage & Cost Estimator` on top, compact `Hands-Free Shortcut & macOS Integration` with Hotkey/TCC dropdowns and compact vertical divided switches in the middle, and `History Auto-Cleanup & Expiration` at the bottom) using `BrushBgCanvas` (`#F5F4F0`) and `BrushBgSurface` (`#FFFFFF`) borders (`BrushBorderSubtle`).
