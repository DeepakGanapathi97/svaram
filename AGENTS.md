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

1. Focus validation and builds on **macOS** unless Android or Windows is explicitly requested.
2. Keep automated tests (`swift run SvaramUnitTests`, `swift run Svaram --validate-ui`, Node E2E specs) completely isolated using injected `UserDefaults`, temporary storage directories, `enableSystemMonitors: false`, `useKeychain: false`, and mock `URLSession` handlers so live user settings, history, and Keychain items are never modified.
3. Keep `macos/ui/*.png` snapshots clean in git after inspecting `--validate-ui` output unless intentionally updating visual baselines.
