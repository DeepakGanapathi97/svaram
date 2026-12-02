# Svaram for Windows: agent rules

This folder is a self-contained .NET 10 and WinUI 3 workspace. The macOS app in `../macos` is the
behavior reference; this folder never reads it at build or test time.

## Hosts
- Any host (macOS, Linux, Windows) with the .NET 10 SDK: `dotnet test Tests/Svaram.Tests`.
- Windows 11 host only: building `Svaram.App`, `Tests/Svaram.Platform.Tests`, `--validate-ui`, `build_app.ps1`.
- Say in your report which steps you could not run and why. Never claim a Windows-only step passed
  when you ran it on another host.

## Commands
- `dotnet build Svaram.Portable.slnx -c Debug`           (portable, any host)
- `dotnet build Svaram.slnx -c Debug`                    (Windows only; add `-p:Platform=ARM64` or `-p:Platform=x64` for native arch)
- `dotnet test Tests/Svaram.Tests`                       (portable, required on every change)
- `dotnet test Tests/Svaram.Platform.Tests`              (Windows only)
- `dotnet run --project Sources/App -- --validate-ui`    (Windows only, writes ui/*.png)
- `pwsh ./build_app.ps1`                                 (Windows only; NO_LAUNCH=1 in CI)

## Layering (enforced by project references)
- Windows APIs live only in `Sources/Backend/Platform`. Portable projects declare interfaces.
- `Sources/Frontend/*` reads `AppState` and calls its commands. No networking, files, registry,
  clipboard, hooks or P/Invoke in Frontend.
- New package: add to `Directory.Packages.props` with a reason in the PR; prefer the BCL.

## How to port a feature
1. Find the row in the parity matrix (in `README.md`) and read the macOS source and its tests.
2. Write the C# test first from the macOS test or golden. Run it red.
3. Implement until green. Keep names, raw values, timings and copy identical to macOS.
4. Where Windows must differ, add a `// Windows:` comment with the reason and a test for it.

## Tests must be isolated
- Temp directories for stores, injected settings, fake clock, fake `HttpMessageHandler`.
- No real network, microphone, clipboard, hook or registry in `Svaram.Tests`.
- Platform tests that touch the clipboard or keyboard save and restore state and are tagged
  `[Trait("Category","Interactive")]` so CI can skip them.

## Copy and design
- User strings live in `Sources/Frontend/Features/Strings.cs` and pass `CopyLintTests`.
- Colors, radii, spacing, type and icons come only from generated `SvaramTokens.xaml` and
  `SvaramIcons.xaml`. Regenerate with `node design-system/scripts/sync-tokens.mjs` from the
  repo root (or `node ../design-system/scripts/sync-tokens.mjs` from `windows/`); never hand-edit generated files.
- UI work is done only after `--validate-ui` snapshots are compared with the matching macOS PNG.

## Done means
- Portable tests green, Windows tests green where a Windows host exists, coverage of new code at
  least 80%, `--validate-ui` PNGs reviewed and restored unless baselines changed on purpose,
  `build_app.ps1` run on a Windows host for any change to the app, README updated when commands,
  folders or features change, conventional commit message proposed before committing.
