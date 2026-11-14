# Svaram for Windows (.NET 10 WPF)

Hands-free voice-to-prompt workstation for Windows 10 and Windows 11 with the Svaram Unified Design System (UDS) and single-pass `gemini-3.5-flash-lite` BYOK pipeline parity with the macOS app.

## Architecture

- **`src/Svaram.Core`** (`net10.0`): Cross-platform engine containing `SmartPromptBuilder`, `GeminiService` (SSE `:streamGenerateContent`, single-pass audio + smart rewrite envelope), `AudioBufferAnalyzer`, `OpusOggEncoder` (Concentus 24 kbps 16 kHz mono Ogg Opus), `ExchangeRateService`, `JsonFileAppStorage`, and `SvaramCoordinator` MVVM ViewModel.
- **`src/Svaram.Platform`** (`net10.0-windows`): Native Win32/COM implementations:
  - `WasapiRecorder`: Event-driven WASAPI shared-mode capture (`IMMDeviceEnumerator` / `IAudioClient` / `IAudioCaptureClient`), real-time 14-bar waveform metering, 4.0s no-speech cutoff, and `winmm.dll` sound cues.
  - `KeyboardHookThread` + `HotkeyStateMachine`: Low-level keyboard hook (`WH_KEYBOARD_LL`) supporting Right Alt (with AltGr `VK_LCONTROL` pair discrimination), Right Ctrl, and Left Alt (`0.55s` hold-to-talk vs tap-toggle, chord abort, `Esc` cancel).
  - `UiaContextReader`: `GetGUIThreadInfo` + bounded 250ms COM `IUIAutomation` reader for active app, window title, document name, and surrounding cursor text (strictly skipping `ES_PASSWORD` / `IsPassword` fields).
  - `TextInserter` + `ClipboardTransaction` + `ForegroundGuard`: Non-destructive private clipboard transaction (`ExcludeClipboardContentFromMonitorProcessing`, `CanIncludeInClipboardHistory = 0`, `CanUploadToCloudClipboard = 0`) + UIPI elevation guard + `SendInput` `Ctrl+V` + 500ms sequence-checked restore.
  - `NoActivateWindow`: `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST` + PerMonitorV2 bottom-center positioning above the Windows taskbar.
  - `WindowsApiKeyStore`: Windows DPAPI (`DataProtectionScope.CurrentUser`) API key encryption under `%LocalAppData%\Svaram`.
- **`src/Svaram.App`** (`net10.0-windows`): WPF + Tray application featuring the 5-tab Svaram Hub (`Record`, `History`, `Dictionaries`, `Settings`, `How It Works`) built on the Svaram Unified Design System (`docs/svaram-unified-design-system.md`) with lightweight open-source desktop controls (`WPF UI`), non-activating dark capsule Floating Pill, and `--validate-ui` offscreen screenshot validator.

## Build & Test

```powershell
# Build entire Windows solution
dotnet build Windows/Svaram.slnx -c Release

# Run cross-platform Core test suite
dotnet test Windows/tests/Svaram.Core.Tests/Svaram.Core.Tests.csproj -c Release

# Run Windows Platform unit tests (on Windows host)
dotnet test Windows/tests/Svaram.Platform.Tests/Svaram.Platform.Tests.csproj -c Release

# Validate offscreen UI renders into %TEMP%\SvaramUiSnapshots (isolated temp storage)
Windows/src/Svaram.App/bin/Release/net10.0-windows/Svaram.exe --validate-ui

# Build portable ZIP & MSIX staging (on Windows)
pwsh Windows/packaging/build-msix.ps1 -Runtime win-x64
```
