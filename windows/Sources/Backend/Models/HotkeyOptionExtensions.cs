namespace Svaram.Models;

// Windows: Windows uses Ctrl + Win (default), Right Alt, and Right Ctrl with Windows-specific
// raw values and labels because macOS Option/Fn keys do not exist on standard Windows keyboards.
/// <summary>Provides raw values, labels, and usage hints for <see cref="HotkeyOption"/>.</summary>
public static class HotkeyOptionExtensions
{
    /// <summary>Default Windows hotkey option when none is persisted.</summary>
    public const HotkeyOption Default = HotkeyOption.CtrlWin;

    /// <summary>Gets all Windows hotkey options in display order.</summary>
    public static IReadOnlyList<HotkeyOption> AllCases { get; } =
    [
        HotkeyOption.CtrlWin,
        HotkeyOption.RightAlt,
        HotkeyOption.RightCtrl,
    ];

    /// <summary>Parses a persisted raw value string into a <see cref="HotkeyOption"/>.</summary>
    public static bool TryParseRawValue(string? rawValue, out HotkeyOption option)
    {
        switch (rawValue)
        {
            case "ctrl_win":
                option = HotkeyOption.CtrlWin;
                return true;
            case "right_alt":
                option = HotkeyOption.RightAlt;
                return true;
            case "right_ctrl":
                option = HotkeyOption.RightCtrl;
                return true;
            default:
                option = default;
                return false;
        }
    }

    /// <summary>Returns the canonical raw value string for the hotkey option.</summary>
    public static string ToRawValue(this HotkeyOption option) => option switch
    {
        HotkeyOption.CtrlWin => "ctrl_win",
        HotkeyOption.RightAlt => "right_alt",
        HotkeyOption.RightCtrl => "right_ctrl",
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };

    /// <summary>Returns the stable identifier matching the raw value.</summary>
    public static string GetId(this HotkeyOption option) => option.ToRawValue();

    /// <summary>Returns the full display label for the hotkey option.</summary>
    public static string GetDisplayName(this HotkeyOption option) => option switch
    {
        HotkeyOption.CtrlWin => "Ctrl + Win",
        HotkeyOption.RightAlt => "Right Alt",
        HotkeyOption.RightCtrl => "Right Ctrl",
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };

    /// <summary>Returns the short badge text displayed on the floating pill.</summary>
    public static string GetPillBadge(this HotkeyOption option) => option switch
    {
        HotkeyOption.CtrlWin => "Ctrl Win",
        HotkeyOption.RightAlt => "R Alt",
        HotkeyOption.RightCtrl => "R Ctrl",
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };

    /// <summary>Returns the shared plain-language usage hint for hotkey dictation.</summary>
    public static string GetUsageHint(this HotkeyOption option)
    {
        _ = option;
        return "Hold to speak and release to finish • Double-tap to lock hands-free";
    }
}
