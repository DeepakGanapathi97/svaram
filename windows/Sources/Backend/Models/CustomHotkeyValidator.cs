namespace Svaram.Models;

/// <summary>Validation outcome for a candidate custom dictation shortcut.</summary>
public readonly record struct HotkeyValidationResult(
    bool IsValid,
    string? ErrorMessage = null,
    HotkeyOption? MatchingPreset = null);

/// <summary>Validates custom dictation shortcuts against typing interference and reserved Windows shortcuts.</summary>
public static class CustomHotkeyValidator
{
    private static readonly int[][] LeftRightPairs =
    [
        [HotkeyKeyCatalog.LeftControl, HotkeyKeyCatalog.RightControl],
        [HotkeyKeyCatalog.LeftWin, HotkeyKeyCatalog.RightWin],
        [HotkeyKeyCatalog.LeftAlt, HotkeyKeyCatalog.RightAlt],
        [HotkeyKeyCatalog.LeftShift, HotkeyKeyCatalog.RightShift],
    ];

    /// <summary>Validates recorded virtual keys for standalone safety, modifier pairing, length, and OS shortcut conflicts.</summary>
    public static HotkeyValidationResult Validate(IEnumerable<int> keyCodes)
    {
        ArgumentNullException.ThrowIfNull(keyCodes);
        int[] canonical = HotkeyKeyCatalog.SortCanonical(keyCodes);

        if (canonical.Length == 0)
        {
            return new HotkeyValidationResult(false, "Press a key or combination to set your shortcut.");
        }

        if (canonical.Contains(HotkeyKeyCatalog.Escape))
        {
            return new HotkeyValidationResult(false, "Escape cancels dictation and cannot be assigned.");
        }

        if (canonical.Length > 3)
        {
            return new HotkeyValidationResult(false, "Use 3 or fewer keys for a shortcut.");
        }

        foreach (int[] pair in LeftRightPairs)
        {
            if (canonical.Contains(pair[0]) && canonical.Contains(pair[1]))
            {
                return new HotkeyValidationResult(false, "Cannot combine left and right sides of the same key.");
            }
        }

        if (canonical.Length == 1)
        {
            int single = canonical[0];
            if (!HotkeyKeyCatalog.IsSafeStandalone(single))
            {
                return new HotkeyValidationResult(
                    false,
                    "Include a modifier key or use Caps Lock, Insert, Pause, Scroll Lock, or F13-F24.");
            }
        }
        else if (!canonical.Any(HotkeyKeyCatalog.IsModifier))
        {
            return new HotkeyValidationResult(false, "Multi-key shortcuts must include Ctrl, Alt, Shift, or Win.");
        }

        if (IsReservedWindowsShortcut(canonical))
        {
            string label = HotkeyKeyCatalog.FormatDisplayName(canonical);
            return new HotkeyValidationResult(false, $"{label} is reserved by Windows. Choose another shortcut.");
        }

        HotkeyOption? presetMatch = DetectPresetMatch(canonical);
        return new HotkeyValidationResult(true, ErrorMessage: null, MatchingPreset: presetMatch);
    }

    private static HotkeyOption? DetectPresetMatch(int[] canonical)
    {
        if (canonical.Length == 1)
        {
            if (canonical[0] == HotkeyKeyCatalog.RightAlt)
            {
                return HotkeyOption.RightAlt;
            }

            if (canonical[0] == HotkeyKeyCatalog.RightControl)
            {
                return HotkeyOption.RightCtrl;
            }

            return null;
        }

        if (canonical.Length == 2
            && canonical.Any(HotkeyKeyCatalog.IsControlKey)
            && canonical.Any(HotkeyKeyCatalog.IsWinKey))
        {
            return HotkeyOption.CtrlWin;
        }

        return null;
    }

    private static bool IsReservedWindowsShortcut(int[] keys)
    {
        // Normalize left/right modifiers to generic roles for reserved OS shortcut checks.
        bool hasCtrl = keys.Any(HotkeyKeyCatalog.IsControlKey);
        bool hasAlt = keys.Any(HotkeyKeyCatalog.IsAltKey);
        bool hasShift = keys.Any(HotkeyKeyCatalog.IsShiftKey);
        bool hasWin = keys.Any(HotkeyKeyCatalog.IsWinKey);
        int[] nonMods = keys.Where(static vk => !HotkeyKeyCatalog.IsModifier(vk)).ToArray();

        if (keys.Length == 1 && !hasCtrl && !hasAlt && !hasShift && !hasWin)
        {
            int single = keys[0];
            return single is HotkeyKeyCatalog.PrintScreen or HotkeyKeyCatalog.Home or HotkeyKeyCatalog.End or HotkeyKeyCatalog.F5 or HotkeyKeyCatalog.F11;
        }

        if (keys.Length == 1 && hasCtrl && !hasAlt && !hasShift && !hasWin && keys[0] == HotkeyKeyCatalog.LeftControl)
        {
            return false; // Single Left Control is intentionally allowed for dictation trigger.
        }

        if (hasCtrl && !hasAlt && !hasShift && !hasWin && nonMods.Length == 1)
        {
            int k = nonMods[0];
            return k is 'A' or 'B' or 'C' or 'F' or 'G' or 'I' or 'K' or 'N' or 'O' or 'P' or 'R' or 'S' or 'T' or 'U' or 'V' or 'W' or 'X' or 'Y' or 'Z'
                or HotkeyKeyCatalog.F5 or HotkeyKeyCatalog.Home or HotkeyKeyCatalog.End
                or HotkeyKeyCatalog.Backspace or HotkeyKeyCatalog.Delete
                or HotkeyKeyCatalog.OemPlus or HotkeyKeyCatalog.OemMinus or '0';
        }

        if (hasCtrl && hasShift && !hasAlt && !hasWin && nonMods.Length == 1)
        {
            int k = nonMods[0];
            return k is 'R' or 'T' or HotkeyKeyCatalog.Escape or HotkeyKeyCatalog.Home or HotkeyKeyCatalog.End;
        }

        if (hasCtrl && hasAlt && !hasShift && !hasWin && nonMods.Length == 1 && nonMods[0] == HotkeyKeyCatalog.Delete)
        {
            return true;
        }

        if (hasAlt && !hasCtrl && !hasShift && !hasWin && nonMods.Length == 1)
        {
            int k = nonMods[0];
            return k is HotkeyKeyCatalog.Tab or HotkeyKeyCatalog.F4 or HotkeyKeyCatalog.LeftArrow or HotkeyKeyCatalog.RightArrow or HotkeyKeyCatalog.PrintScreen;
        }

        if (hasShift && !hasCtrl && !hasAlt && !hasWin && nonMods.Length == 1)
        {
            int k = nonMods[0];
            return k is HotkeyKeyCatalog.F3 or HotkeyKeyCatalog.Home or HotkeyKeyCatalog.End;
        }

        if (hasWin && !hasCtrl && !hasAlt && !hasShift && nonMods.Length == 1)
        {
            int k = nonMods[0];
            return k is 'E' or 'R' or 'L' or 'D' or 'I' or 'S' or 'X' or 'P' or 'Q' or HotkeyKeyCatalog.Tab or HotkeyKeyCatalog.UpArrow or HotkeyKeyCatalog.DownArrow;
        }

        return false;
    }
}
