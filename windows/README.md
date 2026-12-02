# Svaram for Windows (`windows/`)

> **Status: In development (Windows MVP).** This folder is a **100% self-contained .NET 10 and WinUI 3 workspace** targeting Windows 11 (22H2+, x64 and arm64), matching the behavior, design tokens, and pipeline parity of `../macos/`.

---

## Target Stack

| Topic | Decision |
| :--- | :--- |
| Runtime | .NET 10 LTS (`net10.0` for portable libraries/tests, `net10.0-windows10.0.22621.0` for Windows projects) |
| UI framework | WinUI 3 on Windows App SDK 2.0 stable (`2.0.1`), unpackaged, `WindowsAppSDKSelfContained=true` |
| Minimum OS | Windows 11 22H2 or later, `x64` and `arm64` |
| Prompts | Port `PromptRouter`, `SmartPromptBuilder`, and `UserTurnBuilder` (`Svaram.AI.Prompts`) locally in C#, proven byte-equal against 2,976 macOS prompt goldens |
| Output cleanup | Port `ResponseParser`, `MarkdownSanitizer`, `ContentFidelityGuard`, and `sanitizeFinalOutput` to C# and prove against macOS-exported goldens |
| Audio codec | 16 kHz mono capture for VAD and duration; upload Ogg Opus (`audio/ogg`) at 24 kbps via `Concentus` (BSD-3-Clause) and RFC 7845 Ogg writer, with WAV fallback |
| Default hotkey | `Ctrl + Win` push-to-talk hold (`>= 0.25s`) or double-tap lock (`<= 0.35s`) (`Ctrl + Win`, `Right Alt`, `Right Ctrl` options) |
| Client key | Injected at build from `SVARAM_CLIENT_KEY` or `%USERPROFILE%\.config\svaram\client-key` into assembly metadata; never committed |
| Settings and data | `%LocalAppData%\Svaram\` holding `settings.json` (`svaram.*` keys matching macOS `UserDefaults`), `history.json`, `usage.json`, `studio-draft.txt`, using macOS JSON field names |
| Distribution | `build_app.ps1` publishes self-contained build, installs per user to `%LocalAppData%\Programs\Svaram`, adds Start menu shortcut; release zip plus SHA-256 |
| Dependencies | Windows App SDK, `CommunityToolkit.Mvvm`, `Microsoft.Windows.CsWin32`, `Concentus` 2.2.3 (BSD-3-Clause), xUnit v3 |

---

## Workspace Tree

```text
windows/
├── AGENTS.md                    # agent rules for this folder
├── README.md
├── Svaram.slnx                  # full solution (portable + WinUI/Platform projects)
├── Svaram.Portable.slnx         # portable net10.0 solution (buildable/testable on any OS)
├── global.json                  # pins the .NET 10 SDK band (10.0.100, latestFeature)
├── Directory.Build.props        # nullable, warnings as errors, LangVersion latest, v2.0.0
├── Directory.Packages.props     # central package versions
├── .editorconfig                # file-scoped namespaces, var rules, naming, analyzer severities
├── build_app.ps1                # build, test gate, publish, install, launch (Phase 5)
├── Packaging/                   # app.manifest (PerMonitorV2, asInvoker), Svaram.ico, installer script
├── Sources/
│   ├── App/                     # Svaram.App: WinUI exe, composition root, tray, windows, --validate-ui
│   ├── Backend/
│   │   ├── Models/              # Svaram.Models        net10.0
│   │   ├── Stores/              # Svaram.Stores        net10.0
│   │   ├── AI/                  # Svaram.AI            net10.0 (compose client, SSE, parser, sanitizer)
│   │   ├── Audio/               # Svaram.Audio         net10.0 (WAV, VAD, meter math, Ogg Opus encoder, interfaces)
│   │   ├── System/              # Svaram.System        net10.0 (hotkey state machine, categorizer, sanitizers, interfaces)
│   │   ├── State/               # Svaram.State         net10.0 (AppState coordinator)
│   │   └── Platform/            # Svaram.Platform      net10.0-windows (WASAPI, hook, UIA, paste, sounds)
│   ├── Frontend/
│   │   ├── Design/              # Svaram.Design        WinUI library (generated SvaramTokens.xaml, SvaramIcons.xaml)
│   │   ├── Components/          # Svaram.Components    WinUI library
│   │   └── Features/            # Svaram.Features      WinUI library (Shell, FloatingPill, Studio, Transcripts, Vocabulary, Preferences, Guide)
│   └── Resources/               # Fonts/Inter-Variable.ttf, OFL-Inter.txt, sound cues
├── Tests/
│   ├── Svaram.Tests/            # net10.0 xUnit v3, runs on macOS, Linux and Windows
│   ├── Svaram.Platform.Tests/   # net10.0-windows xUnit v3, Windows only
│   └── Fixtures/                # goldens exported from macOS (gzipped JSON)
├── Scripts/                     # parity and latency runners, icon generation
└── ui/                          # --validate-ui PNG baselines and README
```

---

## Commands per Host

### Any Host (macOS, Linux, Windows with .NET 10 SDK)

```bash
cd windows
dotnet restore Svaram.Portable.slnx
dotnet build Svaram.Portable.slnx -c Debug
dotnet test Svaram.Portable.slnx
dotnet restore Svaram.slnx
```

### Windows 11 Host Only (x64 or arm64)

```powershell
cd windows
dotnet restore Svaram.slnx
dotnet build Svaram.slnx -c Debug                                  # or -p:Platform=x64 / -p:Platform=ARM64
dotnet build Sources/App/Svaram.App.csproj -c Release -r win-x64   # or -r win-arm64 (unpackaged WinUI 3 + Windows App SDK)
dotnet test Tests/Svaram.Tests -c Release
dotnet test Tests/Svaram.Platform.Tests -c Release
dotnet run --project Sources/App -- --validate-ui
pwsh ./build_app.ps1
```

### CI

GitHub Actions (`.github/workflows/windows.yml`) runs three jobs on manual `workflow_dispatch`, pushes to `main` or `feat/**`, and pull requests touching `windows/**`, `design-system/**`, `scripts/check_windows_fixtures.sh`, `macos/Tests/SvaramTests/WindowsGoldenExportTests.swift`, or `.github/workflows/windows.yml`:

- `portable` (`ubuntu-latest`): runs `dotnet test Svaram.Portable.slnx -c Release --collect "XPlat Code Coverage" --settings Tests/coverlet.runsettings` and uploads `TestResults`.
- `tokens` (`ubuntu-latest`, Node.js 24): runs `node design-system/scripts/sync-tokens.mjs --check`.
- `windows` (`windows-latest` / `win-x64` and `windows-11-arm` / `win-arm64`, `fail-fast: false`): runs `dotnet build Sources/App/Svaram.App.csproj -c Release -r win-<arch>`, `dotnet test Tests/Svaram.Tests -c Release`, and `dotnet test Tests/Svaram.Platform.Tests -c Release --filter "Category!=Interactive"` (with `--validate-ui` snapshot upload queued for Phase 3).

---

## Parity Matrix

| Area | macOS source | Windows target | Windows specifics | Proof |
| :--- | :--- | :--- | :--- | :--- |
| Dictation lifecycle | `Backend/State/AppState.swift`, `AppState+VoiceSession.swift` | `Svaram.State/AppState*.cs` | Same states, timings, queueing (newest owns the pill, older ones paste in order), retry held in memory only | Ported lifecycle tests with fakes |
| Hotkey | `Backend/System/GlobalHotkeyService.swift` | `Svaram.System/HotkeyStateMachine.cs` + `Svaram.Platform/KeyboardHook.cs` | `WH_KEYBOARD_LL` on its own thread; hold `>= 0.25s` to speak and release to finish, double-tap `<= 0.35s` to lock hands-free (isolated single tap expires silently); `0.25s` flutter guard; another key within `0.8s` cancels silently; Esc cancels only while listening and passes through; AltGr fake `LCtrl` filtered by scan code; masking key `0xE8` sent before Win or Alt release so Start menu and menu bars do not open | State machine tests on any OS; hook tests on Windows |
| Capture and VAD | `Backend/Audio/AudioCaptureService.swift`, `AudioCodec.swift` | `Svaram.Audio/*`, `Svaram.Platform/WasapiCapture.cs` | WASAPI shared, event driven, mix format resampled to 16 kHz mono int16; meter every `33ms` in dBFS; voiced when past `0.22s` and avg `> -42` or peak `> -28` for 3 frames; `4.0s` silence abort; PCM check RMS `350`, peak `1200`, 3 windows of `50ms`; `0.25s` trailing silence; device loss raises "Microphone stream interrupted"; denied access deep-links `ms-settings:privacy-microphone` | VAD goldens from macOS WAV fixtures |
| Encoding | `AudioCodec.compressPCMToAACADTS` | `Svaram.Audio/OpusOggEncoder.cs` | Encode 16 kHz mono to 24 kbps Ogg Opus (`audio/ogg`) via `Concentus` 2.2.3 (BSD-3-Clause) and RFC 7845 Ogg writer; on failure send WAV | Ogg structural validator, Concentus round-trip decode, live compose smoke |
| Network | `Backend/AI/GeminiService.swift`, `GeminiStreamParser.swift` | `Svaram.AI/ComposeClient.cs`, `SseParser.cs` | `POST /api/v1/compose`; headers `X-Svaram-Client-Key`, `User-Agent: Svaram/<ver> (Windows; <arch>)` where `<arch>` is `x64` or `arm64`, `X-Svaram-Mode`, `X-Svaram-App-Category`, `X-Svaram-Audio-Seconds`, `X-Svaram-Speech-Seconds`, `X-Svaram-Client-Version`; `HEAD /api/v1/gemini/models?pageSize=1` prewarm at start and every `20s` while recording; timeouts `90s` and `120s`; one retry after `0.6s` (`2.0s` for 429) on 408, 429, 5xx, dropped or timed-out connections; backup request on a second `SocketsHttpHandler` after `2.5s` without text or past expected finish plus `2.5s`; both cancelled and one fresh retry at `8s` plus upload bytes over 100,000 | Mock handler tests ported from `HedgedRequestTests`, `PipelineReliabilityTests` |
| Prompts | `Backend/AI/PromptRouter.swift`, `SmartPromptBuilder.swift`, `GeminiService.swift` user-turn builders | `Svaram.AI/Prompts/` (`PromptRouter.cs`, `SmartPromptBuilder.cs`, `UserTurnBuilder.cs`, supporting enums/record) | Same surface routing, XML target-context isolation, role-framing heuristics, ICU-aligned `\b` boundaries and `U+017F` folding, grapheme metrics, and user-turn templates | 2,976/2,976 prompt goldens (`prompts.json.gz`), ported Swift parity tests, FsCheck property tests |
| Output cleanup | `ResponseParser.swift`, `MarkdownSanitizer.swift`, `ContentFidelityGuard.swift`, `AppState+VoiceSession.sanitizeFinalOutput` | `Svaram.AI/ResponseParser.cs`, `MarkdownSanitizer.cs`, `ContentFidelityGuard.cs` | Pure string code | Post-processing goldens exported from Swift |
| Modes and presets | `Models/OutputMode.swift`, `ModeStylePresets.swift` | `Svaram.Models` | Same raw values, titles, descriptions, preset texts | Preset golden (every string equal) |
| Context | `AccessibilityBridge+Context.swift`, `Models/AppContext.swift` | `Svaram.System/AppCategorizer.cs`, `ContextSanitizer.cs`, `Svaram.Platform/UiaContextReader.cs` | Foreground HWND, process path, `FileDescription` as app name, lowercase exe as `bundleId`; UWP apps under `ApplicationFrameHost.exe` resolved to the real AUMID; UI Automation on a dedicated STA thread with a `180ms` budget; `TextPattern` selection capped at 1,200 characters and balanced surrounding text; `IsPassword` skips text; Windows exe table added to the macOS keyword categorizer | Categorizer table tests; UIA tests on Windows |
| Paste | `AccessibilityBridge+Paste.swift` | `Svaram.Platform/TextInserter.cs`, `ClipboardTransaction.cs`, `ForegroundGuard.cs` | Write text (excluded from clipboard history and cloud clipboard), wait up to `240ms` for hotkey modifiers to rise, restore the saved target window if focus moved, `SendInput` Ctrl+V; elevated target (UIPI) or failed focus copies to clipboard and the pill says so; restore earlier clipboard after `500ms` only when the setting is on and the sequence number is unchanged | Policy tests on any OS; paste tests into Notepad on Windows |
| Self paste | `deliverOutput` | same in `AppState` | Studio dictations insert into the editor, never paste, never show the pill | Lifecycle tests |
| Stores | `Backend/Stores/*` | `Svaram.Stores` | Atomic write (temp file then `File.Replace`); retention sweep; 200-item cap; starter seed; dictionary seed and banned-string filter | Store tests with temp folders |
| Usage and cost | `Models/UsageModels.swift`, `ExchangeRateService.swift` | `Svaram.Models`, `Svaram.AI` | Same estimator constants and the two exchange rate URLs | Pricing tests ported from `ModelsAndPricingTests` |
| Tokens and icons | `design-system/scripts/sync-tokens.mjs` | `Svaram.Design/SvaramTokens.xaml`, `SvaramIcons.xaml` | New generator output: Light and Dark `ThemeDictionaries`, fixed `hud` brushes, radii, spacing, type ramp, Lucide geometry with stroke kept at `1.5` regardless of scale | `sync-tokens.mjs --check` covers the new files |
| Shell | `Frontend/Features/Shell/*` | `Svaram.Features/Shell` | Custom title bar (`ExtendsContentIntoTitleBar`) with brand left, centered tab track, `WPM · ₹ today` and help right; `1100x720`, minimum `900x600`, remembered frame | Snapshot |
| Pill | `Frontend/Features/FloatingPill/*` | `Svaram.Features/FloatingPill` + `Svaram.Platform/NoActivateWindow.cs` | `WS_EX_NOACTIVATE`, `WS_EX_TOOLWINDOW`, `WS_EX_TOPMOST`, shown with `SW_SHOWNOACTIVATE`, bottom center of the monitor holding the cursor, above the taskbar; fixed dark `hud` colors in every theme | Snapshot plus manual focus test |
| Studio, Transcripts, Vocabulary, Preferences, Setup | `Frontend/Features/*` | `Svaram.Features/*` | Shortcuts `Ctrl+Shift+D`, `Ctrl+Shift+F`, `Ctrl+Shift+C`; editor is `RichEditBox` so model edits go through the document and `Ctrl+Z` undoes them; Setup rows are Microphone, Pasting (explains elevated apps), Shortcut, Try it | Snapshots matching each macOS PNG |
| Tray and menus | `App/SvaramApp.swift` status item | `Svaram.App/TrayIcon.cs` | `Shell_NotifyIcon`; items Start or stop dictation, Preview floating pill, Open Svaram, Default output style, Toggle floating pill, Svaram Setup, Quit Svaram | Manual |
| Copy rules | `PlainLanguageCopyTests`, `consumerCopyLint` in `UIContractTests` | `Svaram.Tests/CopyLintTests.cs` | Same banned word list; all user strings live in one `Strings.cs` | Lint test |
| UI harness | `App/UIValidationHarness.swift` | `Svaram.App --validate-ui` | Isolated temp storage, monitors off, renders the 17 macOS screens with `RenderTargetBitmap` to `windows/ui/` | PNGs reviewed against `macos/ui/` |

---

## Testing Plan

| Level | Where | Tool | Bar |
| :--- | :--- | :--- | :--- |
| Unit | `Svaram.Tests`, any host | xUnit, FakeTimeProvider, fake `HttpMessageHandler` | Every Swift test in the ported area has a C# twin with a `Parity` trait |
| Golden parity | `Svaram.Tests/Goldens`, any host | Fixtures exported from Swift | Byte-equal output for every post-processing and preset case |
| Property | `Svaram.Tests/Properties`, any host | FsCheck.Xunit (test-only package) | 1,000 cases per property, no exceptions |
| Mutation | `Svaram.AI`, `Svaram.System`, `Svaram.State` at the end of Phase 1 | Stryker.NET (dotnet tool) | Mutation score at least 70% |
| Coverage | All portable projects | coverlet | Line coverage at least 85%, branch at least 75%; hotkey state machine and response parser at 100% branch |
| Contract | `Svaram.Tests/Contract` | Recorded SSE streams from compose, including error shapes | All proxy statuses in `backend/README.md` mapped to the macOS error copy |
| Live smoke | Opt-in with `SVARAM_LIVE=1` | Real compose call with the client key | One dictate, one transform, one smart transform succeed |
| Platform integration | `Svaram.Platform.Tests`, Windows | xUnit with `Interactive` trait | WASAPI open and close, hook state, paste into a test window |
| UI snapshot | `--validate-ui`, Windows | RenderTargetBitmap | 17 PNGs, reviewed against `macos/ui/` |
| Stress and latency | `windows/Scripts`, Windows | Console runners | Phase 4 gate numbers |
| Manual matrix | Founder, Windows | Checklist in Phase 4 | 98% insertion success |
