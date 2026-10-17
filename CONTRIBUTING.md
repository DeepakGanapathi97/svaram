# Contributing to Svara

Thank you for your interest in contributing to **Svara**! This document covers the repository structure, build commands, and technical guidelines for contributors.

For deep-dive platform internals, see:
- [macOS Architecture (`docs/architecture-macos.md`)](docs/architecture-macos.md)
- [Windows Architecture (`docs/architecture-windows.md`)](docs/architecture-windows.md)

---

## Repository Structure

```text
svara/
├── README.md                                     # User-facing product overview & quickstart
├── LICENSE                                       # MIT open-source license
├── CONTRIBUTING.md                               # Contributor workflow, directory layout & build guide
├── Package.swift                                 # Root Swift Package manifest (targets macos/Sources/Svara)
├── build_app.sh                                  # One-command macOS release build, bundle & signing script
├── assets/icons/                                 # Cross-platform icon assets (.svg, .png, .icns, .ico)
├── macos/                                        # Native macOS App (Swift 6, SwiftUI + AppKit)
│   ├── Info.plist                                # Bundle metadata & permission descriptions
│   ├── Svara.entitlements                        # Audio input & Apple Events entitlements
│   └── Sources/Svara/                            # Models, Services, Views & SvaraApp entry point
├── windows/                                      # Native Windows App (.NET 8 WPF + Win32 + WASAPI)
│   ├── build_windows.ps1                         # Single-file self-contained win-x64 publish script
│   └── Svara.Windows/                            # Models, Services, Views & .csproj
├── android/                                      # Android Platform Target (IME + Accessibility Service)
├── scripts/generate_icons.swift                  # Deterministic CoreGraphics icon generator
└── docs/                                         # Platform architecture documentation
```

---

## Local Development & Build

### macOS
```bash
git clone https://github.com/DeepakGanapathi97/svara.git
cd svara
chmod +x build_app.sh
./build_app.sh
open -a /Applications/Svara.app
```

### Windows
```powershell
git clone https://github.com/DeepakGanapathi97/svara.git
cd svara\windows
.\build_windows.ps1
.\dist\Svara.exe
```

---

## Pull Request Guidelines

1. Create a feature branch (`git checkout -b feat/your-feature-name`).
2. Test your changes locally on macOS (`./build_app.sh`) or Windows (`.\windows\build_windows.ps1`).
3. Use Conventional Commits (`feat:`, `fix:`, `docs:`) and open a Pull Request.
