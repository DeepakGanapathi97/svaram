# Contributing to Svaram

Thank you for helping improve Svaram!

## Workspace Layout

- `macos/`: Self-contained Swift 6 (`SwiftUI 6` + `AppKit`) package and app bundle (`macos/README.md`).
- `engine/`: Local C++ inference worker (`svaram-engine` wrapping `transcribe.cpp`, Silero VAD, and `llama.cpp`) (`engine/README.md`).
- `design-system/`: Single source of truth for tokens, typography, and Lucide icons (`design-system/README.md`).
- `windows/`: Self-contained `.NET 10` / WinUI 3 Windows 11 workspace (`windows/README.md`).
- `android/`: Planned Kotlin + Jetpack Compose blueprint (`android/README.md`).

## Branch & Merge Policy

- `main` is strictly protected: direct pushes and force-pushes are disabled for everyone.
- Open a Pull Request targeting `main` from your fork or feature branch.
- Every Pull Request must pass automated CI checks (`tokens-and-hygiene`, `macos`, plus `windows` checks when touching Windows files) and receive review approval from the repository owner (`@DeepakGanapathi97`) via [CODEOWNERS](.github/CODEOWNERS).

## Build and Test Commands

### Design Tokens

```bash
node design-system/scripts/sync-tokens.mjs --check
```

### macOS

```bash
cd macos
swift test
node Tests/E2E/e2e-sequence-tests.spec.js && node Tests/E2E/e2e-smart-polishing.spec.js
swift run Svaram --validate-ui
```

### Windows Portable Suite (any host with .NET 10 SDK)

```bash
cd windows
dotnet test Svaram.Portable.slnx
```

### Pre-Push Gate

Run `./scripts/verify_pre_push.sh` from the repository root before pushing.

## Testing & Isolation Rules

- Automated tests must never modify live user settings (`~/Library/Preferences/com.deepakganapathi.svaram.plist`), history (`~/Library/Application Support/Svaram/`), `%LocalAppData%\Svaram`, or macOS Keychain / Windows Credential Manager entries.
- Inject isolated `UserDefaults` domains, temporary directories, `enableSystemMonitors: false`, `useKeychain: false`, and mock `URLProtocol` / `HttpMessageHandler` stubs.
- Never hardcode API keys, personal user data, or credentials.

## Commit Style

Follow [Conventional Commits](https://www.conventionalcommits.org/): `feat:`, `fix:`, `refactor:`, `docs:`, `test:`, `chore:`.
