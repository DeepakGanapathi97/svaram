using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

// Windows: Windows has no Fn/Option keys and Right Alt maps to AltGr on many layouts,
// so Windows uses Ctrl + Win (default), Right Alt, and Right Ctrl instead of macOS hotkeys.
/// <summary>Defines the selectable global dictation hotkey options on Windows.</summary>
[JsonConverter(typeof(HotkeyOptionJsonConverter))]
public enum HotkeyOption
{
    /// <summary>Default Windows shortcut: Left/Right Ctrl + Win pressed together.</summary>
    CtrlWin,

    /// <summary>Single-key shortcut using the right Alt key.</summary>
    RightAlt,

    /// <summary>Single-key shortcut using the right Ctrl key.</summary>
    RightCtrl,
}
