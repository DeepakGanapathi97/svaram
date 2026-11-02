# 05 · Windows Rebuild to macOS Parity

The previous Windows app was deleted because it did not compile, did not look like Svaram, and did not work reliably. This document is a from-scratch rebuild whose specification is the macOS app as it stands after doc 02. Where this document and macOS disagree, macOS wins unless the difference is listed in the platform-differences table.

Stack (D-P2-07): **WPF on .NET 10 (LTS)** with the built-in Fluent theme, C#, MVVM. Windows 10 22H2 and Windows 11, x64 and Arm64. Launch target 15 January 2027.

## Why the last attempt failed (do not repeat)

Recovered from git history (the old code was WPF on .NET 8, not WinUI as some docs claim):
1. **It never compiled.** Three errors: `AppState.cs` around line 320, `HubMainWindow.xaml.cs` around line 770, `HubMainWindow.xaml` line 94. Nobody ran `dotnet build`. Rule here: every ticket ends with a clean build and tests, enforced by CI.
2. **Wrong API use.** It sent JSON mode and a system instruction to the transcription model. The server owns all of that now; the client only uploads audio.
3. **Hook callback did real work.** UI Automation and microphone start ran inside the keyboard hook callback on the UI thread. Windows silently removes a low-level hook whose callback is slow, so the hotkey died at random.
4. **Bare Right Alt opened menus** in the focused app because nothing masked the Alt release.
5. **Audio used WinMM** at whatever format the device offered and stopped without draining, clipping the last word.
6. **Clipboard and focus were naive.** No retry when another process held the clipboard, no restore, no check for elevated windows, so pastes failed silently.
7. **Looked nothing like macOS.** Default WPF controls, a static pill with no waveform, no brand fonts.
8. **Plaintext secrets.** The API key sat in a JSON file.

Keep one idea from the deleted `architecture-windows.md`: a paste-failure checklist shown in Help when insertion fails.

## Development environment

- The coding agent works on the Mac. Set `EnableWindowsTargeting` to true in `Windows/Directory.Build.props` so `dotnet build` compiles the WPF projects on macOS; `Svaram.Core` tests run on macOS too. The app itself runs only on Windows.
- Deepak tests on a real Windows PC (Q7). Each ticket's Verify section lists what must be checked on that PC; the agent writes those as a checklist in its report and does not claim them as done.
- `.github/workflows/windows.yml` builds, tests, and packages on a Windows runner for every push to a branch touching `Windows/`.

## Solution layout

| Path | Target | Responsibility |
|---|---|---|
| `Windows/Svaram.slnx` | | Solution (use the `.sln` format if the installed SDK does not support `.slnx`) |
| `Windows/Directory.Build.props` | | Nullable on, warnings as errors, latest C# version, analyzers on, `EnableWindowsTargeting`, invariant globalization off (India formats needed), deterministic builds |
| `Windows/Directory.Packages.props` | | Central package versions. Every version verified on NuGet at the time of writing the ticket |
| `Windows/src/Svaram.Core/` | `net10.0` | Platform-free logic: API client and DTOs, auth (PKCE helpers, token refresh), mode and preset metadata from `/config`, the dictation state machine, error catalog, history model and retention, metrics, Ogg Opus writer wrapper. No WPF and no Win32. |
| `Windows/src/Svaram.Platform/` | `net10.0-windows` | Win32 and COM: keyboard hook thread, WASAPI capture, UI Automation context, clipboard and `SendInput`, foreground and elevation checks, Credential Manager, DPAPI, single-instance pipe, protocol activation. P/Invoke generated with CsWin32 (`NativeMethods.txt`), not hand-written signatures. |
| `Windows/src/Svaram.App/` | `net10.0-windows`, WPF | Views, view models (CommunityToolkit.Mvvm source generators), theme resources generated from tokens, pill window, hub window, tray, onboarding, `--validate-ui` renderer. |
| `Windows/tests/Svaram.Core.Tests/` | `net10.0` | Unit tests (runs on macOS and CI). |
| `Windows/tests/Svaram.Platform.Tests/` | `net10.0-windows` | Tests that need Windows (clipboard round trip, DPAPI, hook state logic via a fake input source). CI only. |
| `Windows/packaging/` | | `Package.appxmanifest`, logo assets, `Svaram.appinstaller` template, `build-msix.ps1` (publish, `makeappx`, `signtool`) |
| `Windows/ui/` | | Parity screenshots from the harness (WIN-10) |
| `Windows/README.md` | | Build, run, test, package, and the PC test checklist |

**Threads.** UI thread (WPF dispatcher) for views only. One dedicated hook thread with its own message loop. One audio thread owned by WASAPI capture plus an encoder task. A background STA worker for UI Automation calls. Network on the thread pool with `async`/`await` end to end. No `.Result`, `.Wait()`, or `Thread.Sleep` anywhere on the UI thread.

## Parity matrix

| Area | macOS (reference) | Windows implementation | Ticket |
|---|---|---|---|
| Trigger | Press-to-toggle on Right Option (default), Left Option, or Fn; 0.25 s debounce; Cmd or Ctrl plus trigger cancels; another key within 0.8 s cancels | Press-to-toggle on Right Alt (default), Right Ctrl, or Left Alt plus Win; same debounce and cancel rules; Alt release masked so menus do not open | WIN-03 |
| Escape | Cancels only while recording (after BUG-01 fix) | Hook swallows Esc only while recording | WIN-03 |
| Sounds | Tink on start and stop, Pop on cancel | Bundled short WAVs played with a preloaded player so there is no first-play delay | WIN-04 |
| Recording | 16 kHz mono AAC, 30 Hz meter, 0.6 s minimum, 10 min cap | WASAPI shared capture, resampled to 16 kHz mono, Opus in Ogg at about 24 kbps (D-P2-12), 30 Hz meter, same limits | WIN-04 |
| Context | Frontmost app name and category, selected or nearby text, 150 ms budget, background thread | UI Automation on a background STA worker: process name, window title, focused element control type, selected text via `TextPattern`; same budget | WIN-06 |
| Insertion | Clipboard plus Cmd+V with verification, `AXSelectedText` fallback, restore all pasteboard items | Clipboard with retry plus `SendInput` Ctrl+V, verification via UI Automation where available, restore all common formats, exclude from clipboard history | WIN-06 |
| Pill | 260 by 64 non-activating panel, bottom-center 44 pt above the dock, capsule `#171A21` at 96%, gradient border, 14 bars listening, 6 bars processing, completed state, error with Retry | Borderless non-activating topmost tool window, same size in DIPs, bottom-center of the monitor under the cursor 44 DIP above the work area, same visuals and states | WIN-05 |
| Hub window | 1040 by 700, minimum 980 by 660, 248 sidebar, rounded canvas, tabs Record, History, Dictionaries, Wallet, Settings, Help | Same sizes in DIPs, Mica backdrop on Windows 11 (solid fallback on 10), same tabs and order | WIN-07, WIN-08 |
| Modes | Eight modes, Smart default, presets, custom style up to 1,000 characters, from `/config` | Same, from `/config` | WIN-07 |
| History | Day groups, search, 200 cap, retention 30 d / 7 d default / 24 h / 1 h, encrypted at rest (MAC-10) | Same rules; file protected with DPAPI for the current user | WIN-09 |
| Menu bar | Status item with minutes left, mode, Top up, Open, Quit | Tray icon with the same menu; left-click opens the hub | WIN-08 |
| Sign-in | Browser PKCE, `svaram://auth/callback`, refresh token in Keychain | Browser PKCE, protocol activation forwarded to the running instance by named pipe, refresh token in Credential Manager | WIN-02 |
| Launch at login | Login item | MSIX `StartupTask`, off by default, toggle in Settings | WIN-08 |
| Distribution | Notarized DMG | Signed MSIX with App Installer auto-update | WIN-11 |

**Platform differences (allowed):** keyboard keys and their names; Mica instead of macOS vibrancy; tray instead of menu bar; Opus instead of AAC; Windows-style title bar buttons. Everything else, including copy, spacing, colors, and type scale, matches macOS.

## Tickets

### WIN-01 · Scaffold, conventions, CI
- **Files:** everything in the layout table above as empty, building projects; `.github/workflows/windows.yml` (restore, build, test, publish x64 and Arm64, upload the unsigned MSIX as an artifact); `Windows/README.md`; `.gitignore` (bin, obj, packaging output).
- **Change:** pin the SDK with `Windows/global.json` to the installed .NET 10 SDK feature band. Turn on ReadyToRun and tiered PGO for publish; do not enable trimming or Native AOT (WPF does not support them). Check whether the WPF Fluent `ThemeMode` API is still marked experimental in the installed SDK; if it is, suppress only that specific diagnostic in `Svaram.App.csproj` with a comment naming the diagnostic id.
- **Acceptance:** `dotnet build Windows/Svaram.slnx` and `dotnet test Windows/tests/Svaram.Core.Tests` pass on macOS; the workflow passes on the Windows runner.

### WIN-02 · Core: API client, auth, state machine
- **Depends on:** FND-11, FND-13, FND-14.
- **Files:** `Svaram.Core/Api/SvaramApiClient.cs` (one `HttpClient` from `SocketsHttpHandler` with HTTP/2 preferred, pooled connection lifetime 5 minutes, connect timeout 5 s, request timeout 20 s, multipart upload, typed error envelope), `Svaram.Core/Api/Dtos.cs` (records with source-generated `System.Text.Json` context, no reflection serialization), `Svaram.Core/Auth/AuthClient.cs` (PKCE verifier and challenge, code exchange, refresh with a single-flight lock so concurrent requests refresh once), `Svaram.Core/Session/DictationStateMachine.cs` (idle, recording, uploading, inserting, completed, failed; transitions are pure and unit-tested), `Svaram.Core/Errors/ErrorCatalog.cs` (codes to consumer copy, mirrors [UI/UX §9.4](../03-ui-ux-design-system.md#94-error-catalog-server-code--user-copy)), `Svaram.Platform/Auth/CredentialStore.cs` (refresh token in Windows Credential Manager), `Svaram.Platform/App/SingleInstance.cs` (named mutex plus named pipe that forwards protocol URLs and "show hub" to the running instance).
- **Acceptance:** Core tests cover every state transition, error mapping, refresh single-flight, and idempotency-key reuse on retry.
- **Complexity:** High.

### WIN-03 · Global hotkey
- **Files:** `Svaram.Platform/Input/KeyboardHookThread.cs` (dedicated thread, installs the low-level keyboard hook, runs its own message loop, uninstalls on shutdown), `Svaram.Platform/Input/HotkeyStateMachine.cs` (pure logic, testable with synthetic events), `Svaram.Platform/Input/AltMask.cs`.
- **Change:**
  - The hook callback only reads the key code, flags, and time, updates the small state machine, and posts an event to a channel read by the app. It returns in microseconds. It never touches UI, audio, UI Automation, or the network.
  - Toggle rules match macOS exactly (see the parity matrix). Ignore injected events (the injected flag) so our own `SendInput` never retriggers.
  - **Alt masking:** when Right Alt or Left Alt is used as the trigger, inject an unassigned virtual key (0xE8) press and release before the Alt release reaches the app, so the focused window does not activate its menu bar.
  - **AltGr layouts:** on layouts where Right Alt is AltGr (it arrives as a synthetic Left Ctrl plus Right Alt, common on European layouts and the Devanagari InScript layout), default the trigger to Right Ctrl and tell the user in onboarding. Detect this from the current keyboard layout of the foreground thread, rechecked when it changes.
  - Swallow Esc only while recording.
  - If the hook is removed by the system (detect by a periodic no-op health check), reinstall it and log a metric.
- **Acceptance:** unit tests cover toggle, debounce, combo cancel, injected-event ignore, AltGr detection. **PC checklist:** Right Alt in Notepad, Word, Chrome, and File Explorer never opens a menu; Alt+Tab still works; hotkey survives 30 minutes of heavy typing.
- **Complexity:** High.

### WIN-04 · Audio capture and encoding
- **Depends on:** FND-04 (confirms Ogg Opus acceptance).
- **Files:** `Svaram.Platform/Audio/WasapiRecorder.cs` (shared-mode capture of the default communications or console device, chosen in Settings; event-driven buffers; level metering at 30 Hz from RMS), `Svaram.Core/Audio/OpusOggEncoder.cs` (resample to 16 kHz mono and encode Opus at about 24 kbps in voice mode into an Ogg stream in memory; a pure managed library such as Concentus and its Ogg writer, versions verified on NuGet), `Svaram.Platform/Audio/SoundPlayer.cs` (preloaded start, stop, cancel sounds), `Svaram.App/Assets/Sounds/*`.
- **Change:** start capture on the hotkey event without waiting for anything else; on stop, keep capturing for 150 ms then drain the final buffer before closing, so the last word is kept. Enforce the 0.6 s minimum and the 10-minute cap with a warning at 9 minutes 30 seconds. Handle device removal mid-recording as a failed state with clear copy.
- **Acceptance:** Core tests check that encoded Ogg duration (final granule position) matches input length within 20 ms. **PC checklist:** hotkey to recording under 150 ms; last word of a sentence ending in "stop" is transcribed; unplugging a USB mic shows an error, not a hang.

### WIN-05 · Pill window
- **Depends on:** MAC-07 screenshots, DSN-01.
- **Files:** `Svaram.App/Pill/PillWindow.xaml` and code-behind (window plumbing only), `Svaram.App/Pill/PillViewModel.cs`, `Svaram.App/Pill/Waveform.cs` (a lightweight custom element that draws bars in `OnRender` from a fixed array; no per-frame allocations, no per-bar child elements), `Svaram.Platform/Windowing/NoActivateWindow.cs` (extended styles: no-activate, tool window, topmost; `ShowActivated` false).
- **Change:** transparent borderless window sized 260 by 64 DIP, per-monitor DPI aware (v2 in the app manifest), placed bottom-center of the monitor under the cursor, 44 DIP above the work area so it clears the taskbar wherever it is docked. Visual states, colors, gradients, bar geometry (14 bars, 3 wide, 2.5 spacing, height max(4, level × 20)), processing animation, completed state 1.2 s, error with Retry, and fade-in 150 ms all follow MAC-07 and [UI/UX §5](../03-ui-ux-design-system.md#5-floating-pill-specification). Clicking the pill never steals focus from the target app.
- **Acceptance:** side-by-side screenshots with macOS for each state (WIN-10). **PC checklist:** typing continues into the target app while the pill animates; the pill appears on the correct monitor with mixed DPI.

### WIN-06 · Context capture and text insertion
- **Files:** `Svaram.Platform/Context/UiaContextReader.cs` (runs on the background STA worker; process name and executable description for the label, window title, focused control type, selected text through `TextPattern`, nearby text capped at 500 characters; returns whatever it has at 150 ms), `Svaram.Platform/Context/AppCategoryMap.cs` (process names to the same categories macOS uses), `Svaram.Platform/Insertion/ClipboardTransaction.cs` (open with retry for up to 500 ms; snapshot text, Unicode text, HTML, RTF, file drop, and bitmap formats; set the dictation as Unicode text and mark it with the formats that exclude it from clipboard history and cloud sync; restore the snapshot 400 ms after the paste, off the critical path), `Svaram.Platform/Insertion/TextInserter.cs`, `Svaram.Platform/Insertion/ForegroundGuard.cs`.
- **Change:**
  - Remember the foreground window when recording starts. Before pasting, if the foreground window changed, try to restore it; if that fails, leave the text on the clipboard and show "Copied · press Ctrl+V".
  - Wait (up to 300 ms) for the trigger key to be released before sending Ctrl+V, and release any held modifiers, mirroring the macOS Option-release wait.
  - If the target process is elevated and Svaram is not, do not attempt `SendInput` (it is blocked by the system); copy and show the same message, plus a Help link.
  - If the focused element is a password field, do not insert; show "Can't dictate into password fields".
  - Verify through UI Automation where the control supports it; when verification is impossible, trust the paste.
- **Acceptance:** **PC checklist:** inserts correctly into Notepad, Word, Outlook, Chrome (Gmail and Docs), Edge, Slack, WhatsApp desktop, VS Code, and Windows Terminal; clipboard content before dictation is restored; Win+V history does not show dictations; an elevated Notepad gets the copy fallback.
- **Complexity:** High.

### WIN-07 · Hub window, theme, Record, History, Dictionaries
- **Depends on:** DSN-01, WIN-02.
- **Files:** `Svaram.App/Theme/SvaramTokens.xaml` (generated by DSN-01, never hand-edited), `Svaram.App/Theme/Theme.xaml` (semantic brushes and text styles built from tokens, light and dark), `Svaram.App/Assets/Fonts/*` (Instrument Serif and Geist with license files), `Svaram.App/Hub/HubWindow.xaml` (shell: sidebar, canvas, Mica), `Svaram.App/Hub/Sidebar.xaml`, `Svaram.App/Hub/Tabs/RecordTab.xaml`, `HistoryTab.xaml`, `DictionaryTab.xaml`, one view model per tab, `Svaram.App/Controls/*` (Card, Chip, FlowPanel, MarkdownText, SectionHeader, StatusBadge; the same component set as macOS).
- **Change:** port layout and copy from the macOS tab files created in MAC-03, not from screenshots alone. History uses UI virtualization (`VirtualizingStackPanel` with recycling) and loads grouped data in a view model, not in code-behind.
- **Acceptance:** no XAML file over 300 lines and no code-behind logic beyond window plumbing; screenshots match macOS within the allowed differences.

### WIN-08 · Settings, Wallet, Help, onboarding, tray
- **Depends on:** WIN-07, FND-13.
- **Files:** `Svaram.App/Hub/Tabs/SettingsTab.xaml`, `WalletTab.xaml`, `HelpTab.xaml` (includes the paste-failure checklist), `Svaram.App/Onboarding/*` (sign in, waiting for approval, microphone permission check with a deep link to Windows privacy settings, hotkey choice with the AltGr note, 20-second try-it), `Svaram.App/Tray/TrayIcon.cs` (a maintained WPF tray library verified on NuGet, else the Windows Forms notify icon), `Windows/packaging/Package.appxmanifest` (protocol `svaram`, startup task).
- **Acceptance:** every Settings card on macOS has its Windows counterpart; Top up opens the browser at `/account/topup`; balance refreshes on window activation.

### WIN-09 · Local storage and privacy
- **Files:** `Svaram.Platform/Storage/ProtectedFile.cs` (DPAPI current-user protection for `history.dat`), `Svaram.Core/Storage/SettingsStore.cs`, `HistoryStore.cs`, `UsageStore.cs` (JSON with source-generated contexts; atomic write by temp file and replace; all under `%LOCALAPPDATA%\Svaram\`, or the directory given by `--data-dir` for tests).
- **Acceptance:** history is unreadable as text on disk; retention purge runs at launch and hourly; uninstalling the MSIX removes app data.

### WIN-10 · Parity harness and performance validation
- **Files:** `Svaram.App/Validation/UiValidator.cs` (`--validate-ui <out-dir> --data-dir <temp-dir>` renders every tab and pill state with fixture data to PNG through `RenderTargetBitmap`, writing nothing to real user data), `Windows/ui/*` (output), `docs/phase-development/07-performance-and-code-standards.md` (record Windows numbers).
- **Change:** produce a side-by-side sheet with the macOS screenshots for review.
- **Acceptance:** **PC checklist and numbers to record:** cold start to tray under 1.5 s; idle memory under 120 MB; idle CPU near 0%; hotkey to recording under 150 ms; key-up to inserted p50 ≤ 1.5 s and p95 ≤ 3.0 s over 50 dictations.

### WIN-11 · Packaging, signing, updates
- **Depends on:** Q-04.
- **Files:** `Windows/packaging/build-msix.ps1`, `Windows/packaging/Svaram.appinstaller` (update check on launch, every 24 hours), `.github/workflows/windows.yml` (signing step using repository secrets, only on tags), `web/svaram/app/download/[platform]/route.ts` (add Windows), `docs/02-system-architecture.md` §10.
- **Acceptance:** a clean Windows 11 PC installs from the download link without a security warning and auto-updates to a newer build. **Founder action:** choose and set up code signing (Q-04) and add the signing secrets to the repository by name.
