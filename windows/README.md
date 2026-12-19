# Svaram for Windows (`windows/`)

**100% self-contained .NET 10 and WinUI 3 desktop workspace** targeting **Windows 11 (22H2+, `x64` and `ARM64`)**, matching the behavior, design tokens, prompt pipeline, and golden-fixture parity of `../macos/`.

---

## Target Stack

| Topic | Decision |
| :--- | :--- |
| Runtime | .NET 10 LTS (`net10.0` for portable libraries/tests, `net10.0-windows10.0.22621.0` for Windows projects) |
| UI framework | WinUI 3 on Windows App SDK 2.0 (`2.0.1`), unpackaged, `WindowsAppSDKSelfContained=true` |
| Minimum OS | Windows 11 22H2 or later, `x64` and `arm64` |
| AI Engines | Two options matching Windows capabilities: **Open Source** (local `svaram-engine.exe` + `llama-completion.exe` GGUF models + localhost Ollama) and **Gemini** (direct BYOK HTTPS streaming to Google Gemini with `CredentialManagerStore`, default `gemini-3.5-flash-lite`) |
| Prompts | `PromptRouter`, `SmartPromptBuilder`, and `UserTurnBuilder` (`Svaram.AI/Prompts`) in C#, verified against exported macOS prompt goldens |
| Output cleanup | `ResponseParser`, `MarkdownSanitizer`, `ContentFidelityGuard`, `DeterministicTextCleaner`, `LocalTextPromptHelper`, and `VocabularyGuard` |
| Audio codec | WASAPI shared event-driven 16 kHz mono PCM capture + VAD + Ogg Opus (`audio/ogg`, 24 kbps via `Concentus` 2.2.3 and RFC 7845 writer) for Gemini, or direct PCM/WAV pass-through for local Open Source speech models |
| Default hotkey | `Ctrl + Win` push-to-talk hold (`>= 0.25s`) or double-tap hands-free lock (`<= 0.35s`) (`Ctrl + Win`, `Right Ctrl`, `Right Alt`, `Left Alt`) |
| Settings and data | `%LocalAppData%\Svaram\` holding `settings.json` (`svaram.*` keys matching macOS), `history.json`, `usage.json`, `studio-draft.txt`, and `Models\` |
| Distribution | `build_app.ps1` builds native engine runtime (`Helpers/`), publishes self-contained binaries for `win-x64` / `win-arm64`, and packages release `.zip` artifacts |
| Dependencies | Windows App SDK, `CommunityToolkit.Mvvm`, `Microsoft.Windows.CsWin32`, `Concentus` 2.2.3 (BSD-3-Clause), xUnit v3, FsCheck |

---

## Workspace Tree

```text
windows/
├── AGENTS.md                    # agent rules for this folder
├── README.md
├── Svaram.slnx                  # full solution (portable + WinUI/Platform projects)
├── Svaram.Portable.slnx         # portable net10.0 solution (buildable/testable on any OS)
├── global.json                  # pins the .NET 10 SDK band (10.0.100, latestFeature)
├── Directory.Build.props        # nullable, warnings as errors, LangVersion latest, v2.1.0
├── Directory.Packages.props     # central package versions
├── .editorconfig                # file-scoped namespaces, var rules, naming, analyzer severities
├── build_app.ps1                # builds engine helpers, publishes self-contained app, optional ZIP packaging
├── Packaging/                   # app.manifest (PerMonitorV2, asInvoker), Svaram.ico
├── Sources/
│   ├── App/                     # Svaram.App: WinUI exe, SingleInstanceGuard, TrayIcon, FloatingPillWindow, MainWindow, --validate-ui
│   ├── Backend/
│   │   ├── Models/              # Svaram.Models        net10.0
│   │   ├── Stores/              # Svaram.Stores        net10.0 (JSON settings, history, usage, vocabulary, GGUF model catalog & downloader)
│   │   ├── AI/                  # Svaram.AI            net10.0 (direct GeminiClient, LocalEngineSupervisor, OllamaFormatterService, Prompts, cleaners)
│   │   ├── Audio/               # Svaram.Audio         net10.0 (WAV, VAD, meter math, Ogg Opus encoder, interfaces)
│   │   ├── System/              # Svaram.System        net10.0 (hotkey state machine, categorizer, sanitizers, ISecretStore)
│   │   ├── State/               # Svaram.State         net10.0 (AppState coordinator)
│   │   └── Platform/            # Svaram.Platform      net10.0-windows (WASAPI, WH_KEYBOARD_LL hook, UIA, SendInput paste, CredentialManagerStore, SingleInstanceGuard, TrayIcon, FloatingWindowHelper, SoundCuePlayer)
│   └── Frontend/
│       ├── Design/              # Svaram.Design        WinUI library (generated SvaramTokens.xaml, SvaramIcons.xaml, SvaramDesignResources, PathDataParser)
│       ├── Components/          # Svaram.Components    WinUI library (SvaramIcon, SvaramBrandMark, AcousticLiveBars, SvaramUiControls, SvaramModePicker, MarkdownTextBlock)
│       └── Features/            # Svaram.Features      WinUI library (Shell, FloatingPill, Studio, Transcripts, Vocabulary, Preferences, Guide)
├── Tests/
│   ├── Svaram.Tests/            # net10.0 xUnit v3 + FsCheck property + golden fixture tests (runs on macOS, Linux, Windows)
│   ├── Svaram.Platform.Tests/   # net10.0-windows xUnit v3, Windows only
│   └── Fixtures/                # goldens exported from macOS (gzipped JSON)
├── Scripts/                     # parity and latency helpers
└── ui/                          # --validate-ui PNG output guide and CI artifact folder
```

---

## Commands per Host

### Any Host (macOS, Linux, Windows with .NET 10 SDK)

```bash
cd windows
dotnet restore Svaram.Portable.slnx
dotnet build Svaram.Portable.slnx -c Debug
dotnet test Svaram.Portable.slnx
```

### Windows 11 Host Only (`x64` or `arm64`)

```powershell
cd windows
dotnet restore Svaram.slnx
pwsh ../engine/scripts/build_windows_engine.ps1 -Architecture x64
dotnet build Sources/App/Svaram.App.csproj -c Release -r win-x64 -p:Platform=x64
dotnet test Tests/Svaram.Tests -c Release
dotnet test Tests/Svaram.Platform.Tests -c Release --filter "Category!=Interactive"
dotnet run --project Sources/App/Svaram.App.csproj -c Release -r win-x64 -p:Platform=x64 --no-build -- --validate-ui
pwsh ./build_app.ps1 -Architecture x64 -PackageZip
```

### CI (`.github/workflows/windows.yml`)

- **`portable` (`ubuntu-latest`)**: runs `dotnet test Svaram.Portable.slnx -c Release --collect "XPlat Code Coverage" --settings Tests/coverlet.runsettings` and uploads coverage results.
- **`tokens` (`ubuntu-latest`, Node.js 24)**: runs `node design-system/scripts/sync-tokens.mjs --check`.
- **`windows` (`windows-latest` / `win-x64` and `windows-11-arm` / `win-arm64`, `fail-fast: false`)**: builds `engine/scripts/build_windows_engine.ps1`, compiles `Svaram.App.csproj`, runs `Svaram.Tests` and `Svaram.Platform.Tests`, renders 17 headless UI snapshots via `--validate-ui`, and packages self-contained release `.zip` artifacts (`windows-app-x64`, `windows-app-arm64`).

---

## Feature & Behavior Highlights

- **Dictation lifecycle & retry:** Exact queue ordering, studio-vs-external routing, silent/short-tap detection, and in-memory audio retry matching `macos/`.
- **Global Hotkey (`KeyboardHook` + `HotkeyStateMachine`):** Dedicated low-level hook thread (`WH_KEYBOARD_LL`) with hold-to-speak (`>= 0.25s`), double-tap lock (`<= 0.35s`), isolated single-tap expiry, chord cancellation, AltGr synthetic `LCtrl` filtering, and mask key `0xE8` emission before Win/Alt release.
- **WASAPI capture & VAD:** Shared event-driven capture resampled to 16 kHz mono int16 with rolling 33 ms dBFS meter levels, silence detection, and deep-link to `ms-settings:privacy-microphone` when denied.
- **Direct BYOK Gemini & Local Open Source:** Zero intermediary servers; direct HTTPS streaming via `GeminiClient` (dual `SocketsHttpHandler` hedging + retry) + `CredentialManagerStore` OR offline `svaram-engine.exe` + `llama-completion.exe` + loopback `OllamaFormatterService`.
- **Strict Spoken Vocabulary Filtering:** Saved vocabulary terms are matched by spoken token or orthographic/phonetic similarity (`LocalTextPromptHelper`) and excluded words never bleed into unrelated transcripts.
- **UI Consistency:** Warm Stone Light & Dark `ThemeDictionaries`, fixed dark obsidian floating pill (`WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST`), collapsed Open-Source Model Catalog until opened, and Appearance placed cleanly below Transcript History.
- **Windows 11 Feel:** Mica behind a top bar merged into the title bar (drag, snap layouts, themed caption buttons), one shared button chrome with hover, press (`0.98`), disabled and accent focus-ring states, token motion (`SvaramMotion`: 140/200/320 ms) that turns off with Windows animation effects, and a transparent, shadowed floating pill that fades in on the monitor of the app you dictate into.
