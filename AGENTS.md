# Svaram Workspace Rules

These rules apply across the `/Users/deepakganapathi/Projects/svaram` repository.

## 0. Second Brain Context-First Rule

Before making any code or architecture changes on any project, always check and search the Second Brain (`C:\Users\ganap\Documents\second-brain` on Windows, `~/Projects/Second Brain` on macOS) for relevant files, design systems, system architecture, and product requirements. Read the relevant documents thoroughly to gain complete context before making any modifications.

## 1. Clean Latest-Build-Only Rule (macOS)

Every time the latest macOS application is built locally (`./build_app.sh` or manual packaging), silently clear previous builds so older binaries and installers do not accumulate on the machine:

1. **Terminate Old Running Processes:** Silently quit or stop any running `Svaram` (or legacy `Svara`) process before swapping `/Applications/Svaram.app`.
2. **Clear Old Local Bundles & Installer Clutter:** Silently unregister via LaunchServices (`lsregister -u`) and delete duplicate/older app bundles and staging artifacts (`./Svaram*.app`, `./Svara*.app`, `./dmg_staging`, `/Applications/Svara*.app`, `/Applications/Svaram-*.app`, `~/Applications/Svaram*.app`, `~/Applications/Svara*.app`, and local `./dist/*.dmg` / `./dist/*.zip` / `./dist/SHA256SUMS.txt` unless `KEEP_DIST=1` is explicitly passed for a release upload).
3. **Single Canonical App Running:** Install and codesign one canonical bundle at `/Applications/Svaram.app` (using `-r='designated => identifier "com.deepakganapathi.svaram"'`), then launch `/Applications/Svaram.app` so the latest validated build is actively running on the MacBook (skip launch only in headless/CI runs via `NO_LAUNCH=1`).
4. **Version Rollback via Git:** Git history is the version archive. Only keep or rebuild an older version if the user explicitly asks to revert or check out a specific commit/file change and rebuild that version cleanly (clearing the prior local bundle when doing so).
5. **Preserve User Data:** Never delete `~/Library/Preferences/com.deepakganapathi.svaram.plist`, `~/Library/Application Support/Svaram/`, or macOS Keychain credentials during build cleanup.

## 2. Platform & Testing Safety Rules

1. Focus validation and builds on **macOS** (Windows client and workflow removed via `TCK-909`; Android remains paused in `Android/` unless explicitly requested).
2. Keep automated tests (`swift run SvaramUnitTests`, `swift run Svaram --validate-ui`, Node E2E specs) completely isolated using injected `UserDefaults`, temporary storage directories, `enableSystemMonitors: false`, `useKeychain: false`, and mock `URLSession` handlers so live user settings, history, and Keychain items are never modified.
3. Keep `macos/ui/*.png` snapshots clean in git after inspecting `--validate-ui` output unless intentionally updating visual baselines.

## 3. Pre-Push Functionality, Latency Parity & Second Brain Rule

Before every `git push` on Svaram:

1. **Query Second Brain First:** Check `/Users/deepakganapathi/Projects/Second Brain` (`index.md`, `Svaram - Operations and Release Runbook.md`, `Svaram - AI Pipeline and Prompts.md`, `Svaram - Security, Privacy and Issues Register.md`) to confirm active latency SLAs, prompt contracts, and open regressions before editing or validating.
2. **Enforce Full Parity Gate (`./scripts/verify_pre_push.sh` / `.git/hooks/pre-push`):** Every push must pass:
   - `swift run SvaramUnitTests` (`100%` passing, isolated state),
   - `node tests/e2e-sequence-tests.spec.js && node tests/e2e-smart-polishing.spec.js`,
   - Competitor scrubbing grep,
   - `swift run Svaram --validate-ui` (with clean unmodified `macos/ui/*.png` restored afterwards), and
   - **Baseline Comparison (`scripts/parity_benchmark.swift`)** comparing Release prompt prefill sizes and per-feature pipeline latencies against the previous version (`origin/main` / `HEAD~1`) to guarantee zero broken functionality and zero unapproved latency/token regressions.
3. **Sync Second Brain:** Update the canonical Second Brain notes in place (applying `introvert`, `humanizer`, and `obsidian-markdown` formatting) plus `log.md` whenever features, prompt routing, test suites, or release builds change.

## 4. ECC Rule Set & Continuous Feature Detection Tracking (Antigravity Agent Rules)

The Antigravity agent operating in this repository must strictly adhere to the Enterprise Custom Commands (ECC) rule set and execute continuous feature detection tracking:

1. **Continuous Feature Intake & Detection:**
   - When a user prompt, conversation trajectory, or code inspection introduces a new capability, UI modification, or architectural alteration, the agent must immediately detect and classify the feature.
   - **Right-Sizing Classification (ECC Size Classifier):**
     - `trivial`: 1 file, a few lines, no new contract.
     - `small`: 1 file / 1 function, clear once code is read.
     - `standard`: 2–5 files, new internal module, architectural choice.
     - `large`: Cross-cutting, new external contract, multi-platform, or specification doc.
   - **Immediate Ticket Logging:**
     - The agent must log every newly detected feature into [docs/09-feature-ticket-list.md](file:///Users/deepakganapathi/Projects/svaram/docs/09-feature-ticket-list.md) under the appropriate Epic with its Size Tier, target platforms, and acceptance criteria.
     - The agent must record the detection event in the Second Brain log (`/Users/deepakganapathi/Projects/Second Brain/Svaram/log.md`).

2. **Mandatory Step 0: Research & Reuse First:**
   - Before implementing any detected feature, execute `gh search repos` and `gh search code` to inspect existing patterns.
   - Lock into existing frameworks defined in [docs/02-technical-requirements.md](file:///Users/deepakganapathi/Projects/svaram/docs/02-technical-requirements.md) (SwiftUI 6, Next.js 14 Edge Proxy on Vercel, Jetpack Compose [paused], single-pass `gemini-3.5-flash-lite`). Zero unauthorized frameworks or package bloat.

3. **Gated Execution Pipeline:**
   - **Gate 1 (Plan Approval):** Deliver the implementation task list and architectural impact before writing production code.
   - **TDD Implementation:** Drive implementation through write-tests-first (RED -> GREEN -> REFACTOR) maintaining `>= 80%` test coverage.
   - **Automated Review:** Run code review and security review before any commit.
   - **Gate 2 (Commit Confirmation):** Present diff summary and conventional commit message (`feat:`, `fix:`, `refactor:`) before committing.

4. **10-Document Synchronization Invariant:**
   - Whenever a feature is designed, modified, or implemented, the agent must synchronize the 10 canonical documents in `docs/`:
     - `docs/01-product-requirements.md` (PRD)
     - `docs/02-technical-requirements.md` (Technical Requirements)
     - `docs/03-app-flow.md` (App Flow)
     - `docs/04-ui-ux-design-brief.md` (UI/UX Design Brief)
     - `docs/05-backend-schema.md` (Backend Schema)
     - `docs/06-api-integration.md` (API Integration)
     - `docs/07-security-and-access.md` (Security & Access)
     - `docs/08-ai-guardrails.md` (AI Guardrails)
     - `docs/09-feature-ticket-list.md` (Feature Ticket List)
     - `docs/10-deployment-testing-runbook.md` (Deployment & Testing Runbook)

