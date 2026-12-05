## Summary

Describe what changed and why.

## Scope & Platform

- [ ] macOS (`macos/`)
- [ ] Local C++ Engine (`engine/`)
- [ ] Design System (`design-system/`)
- [ ] Windows (`windows/`)
- [ ] Documentation / Governance

## Verification Checklist

- [ ] `node design-system/scripts/sync-tokens.mjs --check` passes
- [ ] `(cd macos && swift test)` passes with 100% isolated state
- [ ] `node macos/Tests/E2E/e2e-sequence-tests.spec.js && node macos/Tests/E2E/e2e-smart-polishing.spec.js` pass
- [ ] `(cd macos && swift run Svaram --validate-ui)` renders cleanly (`macos/ui/*.png` left unmodified unless intentionally updating baselines)
- [ ] `(cd windows && dotnet test Svaram.Portable.slnx)` and `./scripts/check_windows_fixtures.sh` pass (if Windows, design-system, or macOS backend files changed)
- [ ] No API keys, credentials, personal user data, or secrets committed
