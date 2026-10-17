# Contributing to Svara

Thank you for your interest in contributing to **Svara**! We welcome bug fixes, platform enhancements, prompt presets, and documentation improvements across macOS, Windows, and Android.

---

## Development Workflow

1. **Fork & Clone**
   ```bash
   git clone https://github.com/<your-username>/svara.git
   cd svara
   ```
2. **Create a Feature Branch**
   ```bash
   git checkout -b feat/your-feature-name
   ```
3. **Build & Verify Locally**
   - **macOS**: Run `./build_app.sh` to compile the release binary and verify `/Applications/Svara.app` launches and retains TCC Accessibility trust.
   - **Windows**: Run `cd windows && .\build_windows.ps1` to verify the `.NET 8` WPF build and single-file publish.
4. **Open a Pull Request**
   - Keep pull requests focused on a single concern.
   - Use Conventional Commits (`feat(macos): ...`, `fix(windows): ...`, `docs: ...`).

---

## Platform Guidelines

- **macOS (`macos/Sources/Svara`)**:
  - Maintain compatibility with both full Xcode and CommandLineTools (`swift build -c release`).
  - Preserve the designated code-signing requirement (`designated => identifier "com.deepakganapathi.svara"`) in `build_app.sh` so rebuilds do not invalidate macOS Accessibility permissions.
- **Windows (`windows/Svara.Windows`)**:
  - Ensure `StatusPillOverlayWindow` preserves `WS_EX_NOACTIVATE | WS_EX_TOPMOST` so clicking the floating pill never steals focus from the user's active editor.
- **Icons & Brand Assets (`scripts/generate_icons.swift`)**:
  - Regenerate cross-platform icons deterministically via `swift scripts/generate_icons.swift` rather than committing hand-edited raster files.
