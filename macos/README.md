# Svaram for macOS (`macos/`)

**100% self-contained native macOS Swift Package and application bundle** targeting **macOS 14+ (Apple Silicon)**. You can build, test, validate UI snapshots, and package `/Applications/Svaram.app` directly from inside `macos/` with zero external workspace dependencies.

---

## Quick Start (Standalone inside `macos/`)

```bash
cd macos

# 1. Run isolated Swift Testing unit & real-module stress suites (`SvaramTests`)
swift test

# 2. Run decoupled E2E pipeline specs
node Tests/E2E/e2e-sequence-tests.spec.js && node Tests/E2E/e2e-smart-polishing.spec.js

# 3. Validate all 13 offscreen UI screen renders into ui/
swift run Svaram --validate-ui

# 4. Build Release binary, codesign, replace old instances, install & launch /Applications/Svaram.app
./build_app.sh
```

> **Note (`build_app.sh`):** Enforces the Clean Latest-Build-Only workflow — terminates prior `Svaram` processes, clears stale local bundles and installer clutter while preserving user preferences/history/Keychain, installs one signed canonical bundle at `/Applications/Svaram.app`, and launches it (pass `NO_LAUNCH=1` for headless CI builds).

> **Proxy client key:** when `SVARAM_CLIENT_KEY` is set, or `~/.config/svaram/client-key` exists, `build_app.sh` embeds it in `Info.plist` and the app sends it as `X-Svaram-Client-Key` on hosted-proxy requests. Never commit the key.

---

## Self-Contained Architecture (`Compiler-Enforced Feature + Frontend/Backend Modules`)

```text
macos/
├── Package.swift                 # Swift 6 Package enforcing 11 modular targets (SvaramCore umbrella, Svaram, SvaramTests)
├── build_app.sh                  # Release compile, codesign, clean swap, & launch script
├── Packaging/                    # Bundle metadata & app icons (excluded from SPM target sources)
│   ├── Info.plist
│   ├── Svaram.entitlements
│   └── Icons/                    # AppIcon.icns + AppIcon-1024.png
├── Sources/
│   ├── SvaramLauncher/
│   │   └── main.swift            # Thin executable entry invoking SvaramMain.runMain()
│   └── Svaram/                   # Modular targets aggregated into SvaramCore
│       ├── App/                  # `SvaramCoreExports.swift`, `SvaramApp.swift`, `#if DEBUG` `UIValidationHarness.swift`
│       ├── Backend/              # Pure domain, data, AI inference, audio & macOS API integration
│       │   ├── Models/           # Focused model files (`GeminiModelInfo`, `OutputMode`, `ModeStylePresets`, `AppContext`, `DictationRecord`, `UsageModels`, `PreferencesModels`)
│       │   ├── Stores/           # Atomic JSON & UserDefaults stores (`PreferencesKeys`, `StarterSeedData`, `DictionaryStore`, `SettingsStore`, `HistoryStore`, `UsageStore`)
│       │   ├── State/            # Main coordinator, session orchestration & feature state extensions (`AppState*.swift`)
│       │   ├── Audio/            # WAV/AAC codecs & VAD (`AudioCodec.swift`) + 16kHz PCM capture (`AudioCaptureService.swift`)
│       │   ├── AI/               # Context routing (`PromptRouter`), prompt composition (`SmartPromptBuilder`), envelope parsing (`ResponseParser`), sanitization (`MarkdownSanitizer`), Gemini SSE (`GeminiService`, `GeminiStreamParser`), FX (`ExchangeRateService`)
│       │   └── System/           # AXUIElement reader/paste (`AccessibilityBridge*.swift`), hotkeys (`GlobalHotkeyService`), Keychain, `SoundCuePlayer`
│       ├── Frontend/             # Pure SwiftUI presentation modules (`SvaramDesign`, `SvaramComponents`, `SvaramFeatures`)
│       │   ├── Design/           # Local tokens, bundled font registration & 31 geometric shapes
│       │   ├── Components/       # Decoupled UI controls (`MarkdownTextView`, `SvaramBrandMark`, `SvaramModeControls`, `SvaramWrapLayout`)
│       │   └── Features/         # Segregated by user-facing screen/surface
│       │       ├── Shell/        # `HubWindowView`, `TopCommandBarView`
│       │       ├── FloatingPill/ # `StatusPillWindowController`, `StatusPillView`
│       │       ├── Studio/       # Acoustic Capture, Quick Format, Output Modes, Latest Output
│       │       ├── Transcripts/  # Searchable history timeline, original compare, on-spot rewrites
│       │       ├── Vocabulary/   # Custom phonetic dictionary manager
│       │       ├── Preferences/  # Split card views (`PreferencesTabView`, `CloudServiceCardView`, `PromptModesCardView`, `UsageEstimatorCardView`, `ShortcutIntegrationCardView`, `HistoryRetentionCardView`)
│       │       └── Guide/        # First-launch Setup (`SetupTabView`)
│       └── Resources/
│           ├── SvaramResources.swift # Typed `Bundle.module` accessor for fonts/resources
│           └── Fonts/                # Local bundled copy of Inter (Inter-Variable.ttf)
├── Scripts/                      # macOS-only generators, long-speech validator & parity/live latency benchmarks
├── Tests/
│   ├── SvaramTests/              # Modular Swift Testing (`@Suite`) unit & stress suites (`swift test`)
│   └── E2E/                      # Shared test harness (`lib/mini-test.js`) + Node/Playwright pipeline specs
└── ui/                           # 13 offscreen PNG baselines + catalog (`ui/README.md`)
```

---

## Dependency & Isolation Rules

1. **Compiler-Enforced Module Boundaries (`Package.swift`):** `SvaramModels` has zero UI deps; `SvaramStores`, `SvaramAudio`, `SvaramAI`, and `SvaramSystem` depend only on `SvaramModels` (+ `SvaramAudio` for `SvaramAI`); `SvaramComponents` depends only on `SvaramModels` and `SvaramDesign` (decoupled from `AppState`); `SvaramFeatures` depends on `SvaramModels`, `SvaramAudio`, `SvaramState`, `SvaramDesign`, and `SvaramComponents` (never `SvaramSystem`, `SvaramStores`, or `SvaramAI`).
2. **Test Isolation:** All Swift Testing suites in `Tests/SvaramTests/*.swift` and `--validate-ui` use ephemeral `UserDefaults` domains, temporary storage directories, `enableSystemMonitors: false`, `useKeychain: false`, and isolated `URLProtocol` mocks (`MockGeminiURLProtocol` / `AppStateMockURLProtocol` / `DelayedMockGeminiURLProtocol`) so live user settings, transcripts, and Keychain data stay untouched.
3. **Design Token Sync:** Color tokens (`SvaramTokens.swift`) and vector icons (`SvaramIcons.swift`) inside `Frontend/Design/` stay synced with [`../design-system/`](../design-system/README.md) via `node ../design-system/scripts/sync-tokens.mjs`.
