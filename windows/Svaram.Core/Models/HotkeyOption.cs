using System.Collections.Generic;

namespace Svaram.Core.Models;

/// <summary>
/// Supported Windows global hands-free trigger keys.
/// </summary>
public enum HotkeyOption
{
    RightAlt,
    LeftAlt,
    RightCtrl,
    CtrlSpace
}

public static class HotkeyOptionExtensions
{
    public static readonly IReadOnlyList<HotkeyOption> All =
    [
        HotkeyOption.RightAlt,
        HotkeyOption.LeftAlt,
        HotkeyOption.RightCtrl,
        HotkeyOption.CtrlSpace
    ];

    public static string StorageKey(this HotkeyOption option) => option switch
    {
        HotkeyOption.RightAlt => "right_alt",
        HotkeyOption.LeftAlt => "left_alt",
        HotkeyOption.RightCtrl => "right_ctrl",
        HotkeyOption.CtrlSpace => "ctrl_space",
        _ => "right_alt"
    };

    public static HotkeyOption ParseStorageKey(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        "rightalt" or "right_alt" or "right_option" => HotkeyOption.RightAlt,
        "leftalt" or "left_alt" or "left_option" => HotkeyOption.LeftAlt,
        "rightctrl" or "right_ctrl" => HotkeyOption.RightCtrl,
        "ctrlspace" or "ctrl_space" => HotkeyOption.CtrlSpace,
        _ => HotkeyOption.RightAlt
    };

    public static string DisplayName(this HotkeyOption option) => option switch
    {
        HotkeyOption.RightAlt => "Right Alt (Alt Right)",
        HotkeyOption.LeftAlt => "Left Alt (Alt Left)",
        HotkeyOption.RightCtrl => "Right Ctrl (Ctrl Right)",
        HotkeyOption.CtrlSpace => "Ctrl + Space",
        _ => "Right Alt (Alt Right)"
    };

    public static string PillBadge(this HotkeyOption option) => option switch
    {
        HotkeyOption.RightAlt => "Alt Right",
        HotkeyOption.LeftAlt => "Alt Left",
        HotkeyOption.RightCtrl => "Ctrl Right",
        HotkeyOption.CtrlSpace => "Ctrl+Space",
        _ => "Alt Right"
    };

    public static string UsageHint(this HotkeyOption option) =>
        "Press once to speak hands-free · Press again when done to paste";
}
