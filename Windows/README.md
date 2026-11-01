# Svaram Windows Client

Native Windows desktop client for Svaram, powered by .NET 8 / WinUI 3.

## Architecture
- **Global Dictation Hotkey**: Low-level keyboard hook (Win32 API `SetWindowsHookEx`) bound to `Ctrl + Shift + Space` or user shortcut.
- **Floating Status Pill**: Non-activating, top-most borderless WinUI window (`WS_EX_NOACTIVATE | WS_EX_TOPMOST`) positioned dynamically relative to active caret or screen bottom.
- **Active App Context Bridge**: Interops with `GetForegroundWindow`, UI Automation (`IUIAutomation`), and accessibility trees to detect the target editor and application window title.
- **Direct Synthetic Injection**: Injects transcribed & formatted text via `SendInput` or UI Automation `IValueProvider`.
- **Zero Client Keys**: Connects directly to the Svaram Cloud Gateway (`https://svaram.in/api/transcribe`) using user Supabase JWT authentication.
