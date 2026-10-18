# Contributing to Svaram

Thank you for your interest in contributing to **Svaram**! This document covers the repository structure, build commands, and technical guidelines for contributors.

For deep-dive platform internals, see:
- [macOS Architecture (`docs/architecture-macos.md`)](docs/architecture-macos.md)
- [Windows Architecture (`docs/architecture-windows.md`)](docs/architecture-windows.md)

---

## Repository Structure

```text
svaram/
├── README.md                                     # User-facing product overview & quickstart
├── LICENSE                                       # MIT open-source license
├── CONTRIBUTING.md                               # Contributor workflow, directory layout & build guide
├── Package.swift                                 # Root Swift Package manifest (targets macos/Sources/Svaram)
├── build_app.sh                                  # One-command macOS release build, bundle & signing script
├── assets/icons/                                 # Cross-platform icon assets (.svg, .png, .icns, .ico)
├── macos/                                        # Native macOS App (Swift 6, SwiftUI + AppKit)
│   ├── Info.plist                                # Bundle metadata & permission descriptions
│   ├── Svaram.entitlements                       # Audio input & Apple Events entitlements
│   └── Sources/Svaram/                           # Models, Services, Views & SvaramApp entry point
├── windows/                                      # Native Windows App (.NET 8 WPF + Win32 + WASAPI)
│   ├── build_windows.ps1                         # Single-file self-contained win-x64 publish script
│   └── Svaram.Windows/                           # Models, Services, Views & .csproj
├── android/                                      # Android Platform Target (IME + Accessibility Service)
├── scripts/generate_icons.swift                  # Deterministic CoreGraphics icon generator
└── docs/                                         # Platform architecture & publishing documentation
```

---

## Local Development & Build

### macOS
```bash
git clone https://github.com/DeepakGanapathi97/svaram.git
cd svaram
chmod +x build_app.sh
./build_app.sh
open /Applications/Svaram.app
```

### Windows
```powershell
git clone https://github.com/DeepakGanapathi97/svaram.git
cd svaram\windows
.\build_windows.ps1
.\dist\Svaram.exe
```

---

## Pull Request Guidelines

1. Create a feature branch (`git checkout -b feat/your-feature-name`).
2. Test your changes locally on macOS (`./build_app.sh`) or Windows (`.\windows\build_windows.ps1`).
3. Use Conventional Commits (`feat:`, `fix:`, `docs:`) and open a Pull Request.
