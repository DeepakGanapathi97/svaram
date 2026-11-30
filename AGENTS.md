# Svaram Workspace Rules

These rules apply across the `/Users/deepakganapathi/Projects/svaram` repository.

## 0. Self-Contained Multi-Platform Architecture Rule

Apply the `self-contained-app-monorepo` skill (`/Users/deepakganapathi/.gemini/config/skills/self-contained-app-monorepo/SKILL.md`) for all structural, feature-organization, and design-system work:

1. **Strict Self-Containment per Platform:**
   - `macos/` is the active, 100% self-contained macOS Swift Package & Application workspace (`macos/Package.swift`, `macos/build_app.sh`, `macos/Packaging/`, `macos/Sources/Svaram/`, `macos/Tests/`, `macos/Scripts/`, `macos/ui/`). Entering `cd macos` must build, test, validate UI, and package `/Applications/Svaram.app` without referencing sibling or parent directories.
   - `backend/` is the self-contained Next.js workspace behind the hosted Gemini proxy (`backend/package.json`, `backend/package-lock.json`, `backend/vercel.json`, `backend/app/`, `backend/lib/`, `backend/tests/`). The Vercel project `svaram-admin-console` builds it as its Root Directory. Entering `cd backend` must install (`npm ci`), test (`npm test`), and build (`npm run build`) without referencing sibling or parent directories. Never commit `.env*` files other than `backend/.env.local.example`.
   - `windows/` is the active, self-contained .NET 10 and WinUI 3 Windows 11 workspace (`windows/Svaram.slnx`, `windows/Svaram.Portable.slnx`, `windows/global.json`, `windows/Directory.Packages.props`, `windows/Sources/`, `windows/Tests/`, `windows/Packaging/`, `windows/Scripts/`, `windows/ui/`). Entering `cd windows` builds and tests portable projects on any OS with the .NET 10 SDK (`dotnet test Svaram.Portable.slnx`) and builds, tests, validates UI, and packages the WinUI app on Windows 11 without referencing sibling or parent directories.
   - `android/` remains a clean stub folder containing only its `README.md` blueprint until its implementation begins.
2. **Feature + Frontend/Backend Layer Segregation (Compiler-Enforced via SwiftPM Targets):**
   - Keep `macos/Sources/Svaram/` strictly separated into separate SwiftPM library targets (`SvaramModels`, `SvaramStores`, `SvaramAudio`, `SvaramAI`, `SvaramSystem`, `SvaramState`, `SvaramDesign`, `SvaramComponents`, `SvaramFeatures`, `SvaramResources`, re-exported as `SvaramCore` from `App/`).
   - Never add direct networking, `UserDefaults`, Keychain, or Accessibility calls inside `Frontend/` views; route all state transitions through `Backend/State/` and `Backend/Stores/`.
   - Keep diagnostic/benchmark runners (`long_speech_validator.swift`, `parity_benchmark.swift`) in `macos/Scripts/`, never in `Backend/` production targets.
3. **Standalone Design System Showcase:**
   - `design-system/` (`tokens.json`, `icons/`, `brand/`, `fonts/`, `scripts/sync-tokens.mjs`, `README.md`) is the visual reference and copy/sync source of truth. Native platform targets never compile directly against `design-system/` at runtime; they hold local copies under `<platform>/Frontend/Design/` and `<platform>/Resources/`.

## 1. Clean Latest-Build-Only Rule (macOS)

After every code change that affects the macOS app, run `cd macos && ./build_app.sh` before reporting the work as done, so the user can validate it in the installed `/Applications/Svaram.app`. Passing `swift build`, `swift test`, or `--validate-ui` alone does not count as done.

Every time the latest macOS application is built locally (`cd macos && ./build_app.sh`), silently clear previous builds so older binaries and installers do not accumulate on the machine:

1. **Terminate Old Running Processes:** Silently quit or stop any running `Svaram` (or legacy `Svara`) process before swapping `/Applications/Svaram.app`.
2. **Clear Old Local Bundles & Installer Clutter:** Silently unregister via LaunchServices (`lsregister -u`) and delete duplicate/older app bundles and staging artifacts (`./Svaram*.app`, `./Svara*.app`, `../Svaram*.app`, `./dmg_staging`, `/Applications/Svara*.app`, `/Applications/Svaram-*.app`, `~/Applications/Svaram*.app`, `~/Applications/Svara*.app`, and local `./dist/*.dmg` / `./dist/*.zip` / `./dist/SHA256SUMS.txt` unless `KEEP_DIST=1` is explicitly passed for a release upload).
3. **Single Canonical App Running:** Install and codesign one canonical bundle at `/Applications/Svaram.app` (using `-r='designated => identifier "com.deepakganapathi.svaram"'`), then launch `/Applications/Svaram.app` so the latest validated build is actively running on the MacBook (skip launch only in headless/CI runs via `NO_LAUNCH=1`).
4. **Version Rollback via Git:** Git history is the version archive. Never delete repository git branches. Only rebuild an older version if explicitly requested.
5. **Preserve User Data:** Never delete `~/Library/Preferences/com.deepakganapathi.svaram.plist`, `~/Library/Application Support/Svaram/`, or macOS Keychain credentials during build cleanup.

## 1b. Windows build rule

Windows-affecting changes are done only after `pwsh ./build_app.ps1` on a Windows 11 host (once it exists in Phase 5) or, before then, after the Windows CI job (`.github/workflows/windows.yml`) passes; portable changes require `(cd windows && dotnet test Svaram.Portable.slnx)` passing. Never claim a Windows-only build, platform test, or `--validate-ui` step passed when run on another host.

## 2. Platform & Testing Safety Rules

1. Focus active implementation and builds on **macOS** (`macos/`) using the stateless cloud backend (`https://svaram-admin-console.vercel.app/api/v1/gemini`) or optional local Keychain override.
2. Keep automated tests (`cd macos && swift test`, `cd macos && swift run Svaram --validate-ui`, `node macos/Tests/E2E/e2e-*.spec.js`) completely isolated using injected `UserDefaults`, temporary storage directories, `enableSystemMonitors: false`, `useKeychain: false`, and mock `URLSession` handlers so live user settings, history, and Keychain items are never modified. Keep Windows tests (`cd windows && dotnet test Svaram.Portable.slnx`, `Tests/Svaram.Platform.Tests`) equally isolated using temporary directories for stores, injected settings, a fake clock, and a fake `HttpMessageHandler` with no real network, microphone, clipboard, hook, or registry access in `Svaram.Tests`, while tagging platform tests that touch the clipboard or keyboard `[Trait("Category","Interactive")]` and saving and restoring state.
3. Keep `macos/ui/*.png` snapshots clean in git after inspecting `--validate-ui` output unless intentionally updating visual baselines.

## 3. Pre-Push Functionality & Latency Parity Gate

Before every `git push` on Svaram:

1. **Enforce Full Parity Gate (`./scripts/verify_pre_push.sh` / `.git/hooks/pre-push`):** Every push must pass:
   - `node design-system/scripts/sync-tokens.mjs --check`,
   - `(cd macos && swift test)` (`100%` passing, isolated state),
   - `node macos/Tests/E2E/e2e-sequence-tests.spec.js && node macos/Tests/E2E/e2e-smart-polishing.spec.js`,
   - Competitor & hygiene scrubbing grep across `macos/`, `backend/`, `design-system/`, `scripts/`, and `windows/` (excluding `windows/Tests/Fixtures/*.gz`),
   - `(cd macos && swift run Svaram --validate-ui)` (with clean unmodified `macos/ui/*.png` restored afterwards),
   - **Baseline Comparison (`macos/Scripts/parity_benchmark.swift`)** comparing Release prompt prefill sizes and per-feature pipeline latencies against the previous commit (`origin/main` / `HEAD~1`) to guarantee zero broken functionality and zero unapproved latency/token regressions,
   - `(cd windows && dotnet test Svaram.Portable.slnx)` (Windows portable tests, when the pushed range or working tree touches `windows/`, `design-system/`, `macos/Sources/Svaram/Backend/`, `macos/Tests/SvaramTests/WindowsGoldenExportTests.swift`, or `scripts/check_windows_fixtures.sh`), and
   - `./scripts/check_windows_fixtures.sh` (Windows parity fixtures exported from macOS and verified byte-for-byte against `windows/Tests/Fixtures/*.json.gz`, under the same trigger).

## 4. Engineering Standards, Feature Workflow & Scoped Documentation

1. **Right-Sizing Classification:**
   - `trivial`: 1 file, a few lines, no new contract.
   - `small`: 1 file / 1 function, clear once code is read.
   - `standard`: 2–5 files, new internal module, architectural choice.
   - `large`: Cross-cutting, new external contract, multi-platform impact.
2. **Research & Reuse First:**
   - Check existing patterns before introducing abstractions and preserve Svaram's zero-dependency native stack (`SwiftUI 6` + `AppKit`, single-pass `gemini-3.5-flash-lite`).
3. **Gated Execution Pipeline:**
   - **Gate 1 (Plan Approval):** Deliver concise architectural impact & task scope before non-trivial production code changes.
   - **TDD Implementation:** Drive fixes and features test-first (`RED -> GREEN -> REFACTOR`) preserving isolation and >= 80% coverage on new paths.
   - **Automated Review:** Verify code quality, security (no secrets, injection guards, AX privacy), and token parity before committing.
   - **Gate 2 (Commit Confirmation):** Present diff summary and conventional commit message (`feat:`, `fix:`, `refactor:`) before running `git commit`.
4. **Scoped README Synchronization:**
   - Keep each folder's `README.md` (`README.md`, `design-system/README.md`, `macos/README.md`, `windows/README.md`, `android/README.md`) aligned whenever build commands, folder boundaries, design tokens/icons, or active features change. Keep internal brainstorming or external planning files out of this repository.

## 5. Obsidian Vault Documentation Sync

The canonical specifications, architecture, design system, audits, and runbooks for Svaram live in the Obsidian vault at `/Users/deepakganapathi/Projects/Second Brain/Svaram/`, never in this repository.

1. **Read First:** Before planning any Svaram task, read the vault's `index.md` and the notes relevant to the task, and follow the vault's own `AGENTS.md` (frontmatter schema, writing rules, "No Replicas" update-in-place policy).
2. **Sync Every Found or Updated Document:** Any document an agent creates, finds, or updates while working on Svaram (assessments, audits, specs, plans, design decisions, release notes, research) must be written into or synchronized with the vault under `wiki/concepts/`, `wiki/entities/`, `wiki/sources/`, or `wiki/syntheses/`. Update the owning canonical note in place instead of creating a parallel copy.
3. **Keep Code Changes and Vault Notes Aligned:** When a code change alters tokens, UI, architecture, pipeline behavior, or build steps, update the matching vault note in the same task so the vault never describes stale values.
4. **Record Every Write:** Add new notes to the vault `index.md` and append a `## [YYYY-MM-DD] capture | <Topic>` entry to the vault `log.md`.
5. **Repository Boundary:** Do not copy vault notes into this repository. Only this `AGENTS.md` names the vault; `README.md` files, `design-system/`, and `macos/` stay free of vault references (enforced by `scripts/verify_pre_push.sh` step 4).
