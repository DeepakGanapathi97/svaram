# Svaram Repository Rules

These rules apply to the whole repository.

## Architecture

- `macos/` is a self-contained Swift 6 / SwiftUI 6 + AppKit package and app bundle. Source builds, tests, and UI validation run from inside `macos/`; `build_app.sh` stages the shared `engine/` runtime during packaging.
- `windows/` is a self-contained .NET 10 / WinUI 3 workspace. Portable projects build and test on any host with the .NET 10 SDK; the WinUI app, platform tests, and UI validation run on Windows 11, and packaging stages the shared `engine/` runtime into `Helpers/`.
- `engine/` is the self-contained C++ inference runtime (`svaram-engine` plus `llama-completion`) downloaded from pinned, SHA-256-verified upstream releases and bundled into the platform apps.
- `design-system/` is the visual source of truth. Generate platform token and icon files with `node design-system/scripts/sync-tokens.mjs`; do not hand-edit generated files.
- Platform source projects must not depend on sibling source code at build or test time. The shared `engine/` runtime is staged during packaging.

## Build and test

macOS:

```bash
cd macos
swift test
node Tests/E2E/e2e-sequence-tests.spec.js && node Tests/E2E/e2e-smart-polishing.spec.js
swift run Svaram --validate-ui
./build_app.sh
```

Windows portable (any host with .NET 10 SDK):

```bash
cd windows
dotnet test Svaram.Portable.slnx
```

Windows 11:

```powershell
cd windows
dotnet test Tests/Svaram.Platform.Tests -c Release --filter "Category!=Interactive"
dotnet run --project Sources/App/Svaram.App.csproj -c Release -r win-x64 -p:Platform=x64 -- --validate-ui
pwsh ./build_app.ps1 -Architecture x64 -PackageZip
```

Design system and repository gate:

```bash
node design-system/scripts/sync-tokens.mjs --check
./scripts/verify_pre_push.sh
```

## Test isolation

- Never let tests modify live user settings, transcript history, Keychain, Windows Credential Manager, clipboard, microphone, or registry state.
- Use temporary directories, injected settings, ephemeral `UserDefaults`, `enableSystemMonitors: false`, `useKeychain: false`, fake clocks, and mock `URLSession` / `HttpMessageHandler` implementations.
- Tag Windows platform tests that touch the clipboard or keyboard with `[Trait("Category","Interactive")]` and restore state.

## Documentation and release hygiene

- Keep the root `README.md` and each folder README aligned with commands, folder boundaries, features, and versions.
- Do not commit build outputs, downloaded models, Windows UI snapshots, credentials, personal data, or transcripts.
- Keep generated `macos/ui/*.png` baselines unchanged unless intentionally updating visual baselines.
- Follow Conventional Commits (`feat:`, `fix:`, `refactor:`, `docs:`, `test:`, `chore:`).
