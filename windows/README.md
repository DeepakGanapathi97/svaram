# Svaram for Windows (`windows/`)

> **Status: Planned (Empty Blueprint).** Implementation is deferred until the active macOS build finishes hardening. When development starts, this folder will operate as a **100% self-contained Windows application workspace** building standalone from inside `windows/`.

---

## Target Stack & Self-Contained Layout

- **Framework:** Native C# on .NET 9 with WinUI 3, with local `.sln` / `.csproj` and packaging manifests inside `windows/`. Development runs on Windows 11 ARM; release testing runs on an x64 machine.
- **Platform services:** WASAPI capture, Media Foundation AAC encoding, a `WH_KEYBOARD_LL` hook with `Ctrl+Win` held as the default hotkey (`Right Alt` optional), UI Automation for context, and `SendInput` with `Ctrl+V` for paste.
- **AI:** Prompts are built by the Svaram Cloud proxy, so the Windows client only sends audio, mode, app category, nearby text, dictionary terms, and script preference.
- **Visual Parity:** Copy light and dark color tokens, the Inter type scale, the 5-bar waveform squircle `.ico`, and the 43 Lucide icons listed in `icons/manifest.json` from [`../design-system/`](../design-system/README.md) into `Frontend/Design/` and `Resources/`.

```text
windows/
├── README.md
├── Svaram.sln
├── Packaging/                    # `.ico` app icons, MSIX / installer manifests
├── Sources/
│   ├── App/                      # Application entry point, tray icon, dispatcher setup
│   ├── Backend/
│   │   ├── Models/               # Output modes, presets, context models
│   │   ├── Stores/               # Local JSON stores + DPAPI storage for the account session
│   │   ├── State/                # Observable coordinator bridging UI & services
│   │   ├── Audio/                # Event-driven 16kHz WASAPI shared-mode PCM capture & VAD
│   │   ├── AI/                   # Svaram Cloud client and SSE parser (prompts are built server-side)
│   │   └── System/               # `WH_KEYBOARD_LL` hotkey hook (AltGr filter), UI Automation & UIPI paste guard
│   ├── Frontend/
│   │   ├── Design/               # XAML ResourceDictionaries (`SvaramTokens.xaml`, `SvaramIcons.xaml`)
│   │   ├── Components/           # Reusable markdown renderer, mode matrix, 5-bar waveform mark
│   │   └── Features/             # Shell, FloatingPill (`WS_EX_NOACTIVATE`), Studio, Transcripts, Vocabulary, Preferences, Guide
│   └── Resources/                # Local bundled `.ttf` font copies
└── Tests/                        # Isolated xUnit / UI automation suites
```

---

## Feature & Quality Parities to Match macOS

- **Non-Activating HUD Pill:** Topmost no-activate overlay (`WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`) preserving foreground focus.
- **Privacy & Injection Safety:** Exclude password inputs (`IsPassword`, `ES_PASSWORD`), strip URL tokens, guard elevated UIPI targets with clipboard toast fallback, and store the account session exclusively via DPAPI.
- **Consumer Copy:** Keep settings labeled cleanly as **Svaram Cloud Service** with **Check Connection** parity against [`design-system/README.md`](../design-system/README.md).
