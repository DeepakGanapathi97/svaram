# Svaram for Windows (`/Windows`) — Architecture & Implementation Guide

Svaram for Windows is a high-performance, private AI voice dictation app built with **WPF on .NET 10 (LTS)** in C# with MVVM, maintaining strict 1:1 functional and design parity with the Svaram macOS desktop client.

---

## 🏗️ Architecture & Solution Layout

| Project | Target Framework | Responsibility |
| :--- | :--- | :--- |
| **`src/Svaram.Core`** | `net10.0` | Platform-agnostic business logic: API client, authentication (PKCE), dictation state machine, error catalog, mode presets, and pure managed Ogg Opus audio encoding. Compiles and tests on macOS. |
| **`src/Svaram.Platform`**| `net10.0-windows` | Windows OS integration: CsWin32 P/Invoke, low-level keyboard hook thread, WASAPI audio capture, UI Automation context, clipboard insertion with restore, DPAPI encryption, and single-instance named pipes. |
| **`src/Svaram.App`** | `net10.0-windows` (WPF) | Visual layer: Floating pill overlay, Hub window with Mica backdrop, system tray icon, Svaram design tokens, and MVVM view models (`CommunityToolkit.Mvvm`). |
| **`tests/Svaram.Core.Tests`** | `net10.0` | Cross-platform unit tests runnable on macOS and CI. |
| **`tests/Svaram.Platform.Tests`** | `net10.0-windows` | Windows-specific integration tests executed on Windows CI runner. |

---

## 🛠️ Building and Testing

### 1. Building on macOS
With `EnableWindowsTargeting` enabled in `Directory.Build.props`, the complete solution can be restored and compiled directly on macOS:
```bash
dotnet build Windows/Svaram.slnx
dotnet test Windows/tests/Svaram.Core.Tests/Svaram.Core.Tests.csproj
```

### 2. Building on Windows
Open `Windows/Svaram.slnx` in Visual Studio 2026 or build via CLI:
```powershell
dotnet build Windows/Svaram.slnx -c Release
dotnet test Windows/tests/Svaram.Core.Tests/Svaram.Core.Tests.csproj
dotnet test Windows/tests/Svaram.Platform.Tests/Svaram.Platform.Tests.csproj
```

### 3. Packaging MSIX
```powershell
powershell -ExecutionPolicy Bypass -File Windows/packaging/build-msix.ps1
```

---

## 📋 Founder PC Test Checklist (Deepak)

When running the Windows application on a physical PC:
1. **Trigger & Menu Masking:** Verify Right Alt activates dictation without opening file menus in Notepad, Word, Chrome, and File Explorer.
2. **Audio Drain:** Verify the last word of a sentence is never clipped upon stopping recording.
3. **Pill Positioning:** Verify floating pill appears non-activating at bottom-center 44 DIP above the taskbar.
4. **Insertion:** Verify text inserts directly at cursor in active input field; clipboard content is restored cleanly.
5. **Launch at Login:** Verify toggle in Settings registers the MSIX StartupTask correctly.
