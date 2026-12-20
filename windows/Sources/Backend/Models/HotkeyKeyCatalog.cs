using System.Collections.Frozen;

namespace Svaram.Models;

/// <summary>Canonical Windows virtual-key definitions, ordering, normalization, and UI keycap formatting for custom shortcuts.</summary>
public static class HotkeyKeyCatalog
{
    /// <summary>Backspace virtual key (VK_BACK).</summary>
    public const int Backspace = 0x08;
    /// <summary>Tab virtual key (VK_TAB).</summary>
    public const int Tab = 0x09;
    /// <summary>Enter virtual key (VK_RETURN).</summary>
    public const int Enter = 0x0D;
    /// <summary>Generic Shift virtual key (VK_SHIFT).</summary>
    public const int GenericShift = 0x10;
    /// <summary>Generic Control virtual key (VK_CONTROL).</summary>
    public const int GenericControl = 0x11;
    /// <summary>Generic Alt virtual key (VK_MENU).</summary>
    public const int GenericAlt = 0x12;
    /// <summary>Pause virtual key (VK_PAUSE).</summary>
    public const int Pause = 0x13;
    /// <summary>Caps Lock virtual key (VK_CAPITAL).</summary>
    public const int CapsLock = 0x14;
    /// <summary>Escape virtual key (VK_ESCAPE).</summary>
    public const int Escape = 0x1B;
    /// <summary>Space virtual key (VK_SPACE).</summary>
    public const int Space = 0x20;
    /// <summary>Page Up virtual key (VK_PRIOR).</summary>
    public const int PageUp = 0x21;
    /// <summary>Page Down virtual key (VK_NEXT).</summary>
    public const int PageDown = 0x22;
    /// <summary>End virtual key (VK_END).</summary>
    public const int End = 0x23;
    /// <summary>Home virtual key (VK_HOME).</summary>
    public const int Home = 0x24;
    /// <summary>Left Arrow virtual key (VK_LEFT).</summary>
    public const int LeftArrow = 0x25;
    /// <summary>Up Arrow virtual key (VK_UP).</summary>
    public const int UpArrow = 0x26;
    /// <summary>Right Arrow virtual key (VK_RIGHT).</summary>
    public const int RightArrow = 0x27;
    /// <summary>Down Arrow virtual key (VK_DOWN).</summary>
    public const int DownArrow = 0x28;
    /// <summary>Print Screen virtual key (VK_SNAPSHOT).</summary>
    public const int PrintScreen = 0x2C;
    /// <summary>Insert virtual key (VK_INSERT).</summary>
    public const int Insert = 0x2D;
    /// <summary>Delete virtual key (VK_DELETE).</summary>
    public const int Delete = 0x2E;
    /// <summary>Left Windows virtual key (VK_LWIN).</summary>
    public const int LeftWin = 0x5B;
    /// <summary>Right Windows virtual key (VK_RWIN).</summary>
    public const int RightWin = 0x5C;
    /// <summary>Context Menu virtual key (VK_APPS).</summary>
    public const int Apps = 0x5D;
    /// <summary>F1 virtual key (VK_F1).</summary>
    public const int F1 = 0x70;
    /// <summary>F3 virtual key (VK_F3).</summary>
    public const int F3 = 0x72;
    /// <summary>F4 virtual key (VK_F4).</summary>
    public const int F4 = 0x73;
    /// <summary>F5 virtual key (VK_F5).</summary>
    public const int F5 = 0x74;
    /// <summary>F11 virtual key (VK_F11).</summary>
    public const int F11 = 0x7A;
    /// <summary>F12 virtual key (VK_F12).</summary>
    public const int F12 = 0x7B;
    /// <summary>F13 virtual key (VK_F13).</summary>
    public const int F13 = 0x7C;
    /// <summary>F20 virtual key (VK_F20).</summary>
    public const int F20 = 0x83;
    /// <summary>F24 virtual key (VK_F24).</summary>
    public const int F24 = 0x87;
    /// <summary>Num Lock virtual key (VK_NUMLOCK).</summary>
    public const int NumLock = 0x90;
    /// <summary>Scroll Lock virtual key (VK_SCROLL).</summary>
    public const int ScrollLock = 0x91;
    /// <summary>Left Shift virtual key (VK_LSHIFT).</summary>
    public const int LeftShift = 0xA0;
    /// <summary>Right Shift virtual key (VK_RSHIFT).</summary>
    public const int RightShift = 0xA1;
    /// <summary>Left Control virtual key (VK_LCONTROL).</summary>
    public const int LeftControl = 0xA2;
    /// <summary>Right Control virtual key (VK_RCONTROL).</summary>
    public const int RightControl = 0xA3;
    /// <summary>Left Alt virtual key (VK_LMENU).</summary>
    public const int LeftAlt = 0xA4;
    /// <summary>Right Alt virtual key (VK_RMENU).</summary>
    public const int RightAlt = 0xA5;
    /// <summary>OEM Semicolon virtual key (VK_OEM_1).</summary>
    public const int OemSemicolon = 0xBA;
    /// <summary>OEM Plus virtual key (VK_OEM_PLUS).</summary>
    public const int OemPlus = 0xBB;
    /// <summary>OEM Comma virtual key (VK_OEM_COMMA).</summary>
    public const int OemComma = 0xBC;
    /// <summary>OEM Minus virtual key (VK_OEM_MINUS).</summary>
    public const int OemMinus = 0xBD;
    /// <summary>OEM Period virtual key (VK_OEM_PERIOD).</summary>
    public const int OemPeriod = 0xBE;
    /// <summary>OEM Slash virtual key (VK_OEM_2).</summary>
    public const int OemSlash = 0xBF;
    /// <summary>OEM Backtick virtual key (VK_OEM_3).</summary>
    public const int OemBacktick = 0xC0;
    /// <summary>OEM Open Bracket virtual key (VK_OEM_4).</summary>
    public const int OemOpenBracket = 0xDB;
    /// <summary>OEM Backslash virtual key (VK_OEM_5).</summary>
    public const int OemBackslash = 0xDC;
    /// <summary>OEM Close Bracket virtual key (VK_OEM_6).</summary>
    public const int OemCloseBracket = 0xDD;
    /// <summary>OEM Quote virtual key (VK_OEM_7).</summary>
    public const int OemQuote = 0xDE;

    internal sealed record KeyDescriptor(string KeyCap, string DisplayName, string CompactBadge, bool IsModifier, bool IsSafeStandalone, int SortOrder);

    private static readonly FrozenDictionary<int, KeyDescriptor> Descriptors = BuildDescriptors();

    /// <summary>Maps generic OS modifier codes (<c>VK_SHIFT</c>, <c>VK_CONTROL</c>, <c>VK_MENU</c>) to side-specific codes.</summary>
    public static int NormalizeVirtualKey(int virtualKey, int scanCode = 0, bool isExtended = false) => virtualKey switch
    {
        GenericShift => scanCode == 0x36 ? RightShift : LeftShift,
        GenericControl => isExtended ? RightControl : LeftControl,
        GenericAlt => isExtended ? RightAlt : LeftAlt,
        _ => virtualKey,
    };

    /// <summary>Gets whether <paramref name="virtualKey"/> represents a modifier key.</summary>
    public static bool IsModifier(int virtualKey) =>
        Descriptors.TryGetValue(NormalizeVirtualKey(virtualKey), out KeyDescriptor? info) && info.IsModifier;

    /// <summary>Gets whether <paramref name="virtualKey"/> is allowed as an unmodified single-key shortcut.</summary>
    public static bool IsSafeStandalone(int virtualKey)
    {
        int normalized = NormalizeVirtualKey(virtualKey);
        return Descriptors.TryGetValue(normalized, out KeyDescriptor? info) && info.IsSafeStandalone;
    }

    /// <summary>Gets whether <paramref name="virtualKey"/> maps to the Windows key (left or right).</summary>
    public static bool IsWinKey(int virtualKey) => virtualKey is LeftWin or RightWin;

    /// <summary>Gets whether <paramref name="virtualKey"/> maps to an Alt key (left or right).</summary>
    public static bool IsAltKey(int virtualKey) => virtualKey is LeftAlt or RightAlt or GenericAlt;

    /// <summary>Gets whether <paramref name="virtualKey"/> maps to a Control key (left or right).</summary>
    public static bool IsControlKey(int virtualKey) => virtualKey is LeftControl or RightControl or GenericControl;

    /// <summary>Gets whether <paramref name="virtualKey"/> maps to a Shift key (left or right).</summary>
    public static bool IsShiftKey(int virtualKey) => virtualKey is LeftShift or RightShift or GenericShift;

    /// <summary>Gets a compact keycap label suitable for keyboard chip badges.</summary>
    public static string GetKeyCapLabel(int virtualKey)
    {
        int normalized = NormalizeVirtualKey(virtualKey);
        return Descriptors.TryGetValue(normalized, out KeyDescriptor? info)
            ? info.KeyCap
            : FormatUnknownKey(normalized);
    }

    /// <summary>Gets the readable part name joined inside <see cref="CustomHotkeyBinding.DisplayName"/>.</summary>
    public static string GetDisplayPart(int virtualKey)
    {
        int normalized = NormalizeVirtualKey(virtualKey);
        return Descriptors.TryGetValue(normalized, out KeyDescriptor? info)
            ? info.DisplayName
            : FormatUnknownKey(normalized);
    }

    /// <summary>Gets the compact badge part joined inside <see cref="CustomHotkeyBinding.PillBadge"/>.</summary>
    public static string GetBadgePart(int virtualKey)
    {
        int normalized = NormalizeVirtualKey(virtualKey);
        return Descriptors.TryGetValue(normalized, out KeyDescriptor? info)
            ? info.CompactBadge
            : FormatUnknownKey(normalized);
    }

    /// <summary>Returns canonical, de-duplicated, deterministically ordered virtual keys.</summary>
    public static int[] SortCanonical(IEnumerable<int> virtualKeys)
    {
        ArgumentNullException.ThrowIfNull(virtualKeys);
        return virtualKeys
            .Select(static vk => NormalizeVirtualKey(vk))
            .Where(static vk => vk > 0)
            .Distinct()
            .OrderBy(static vk => Descriptors.TryGetValue(vk, out KeyDescriptor? info) ? info.SortOrder : 1000 + vk)
            .ThenBy(static vk => vk)
            .ToArray();
    }

    /// <summary>Formats ordered display parts for a canonical key set, collapsing left-modifier prefixes inside chords.</summary>
    public static string FormatDisplayName(IReadOnlyList<int> canonicalKeyCodes)
    {
        if (canonicalKeyCodes.Count == 1)
        {
            return GetDisplayPart(canonicalKeyCodes[0]);
        }

        return string.Join(" + ", canonicalKeyCodes.Select(static vk => vk switch
        {
            LeftControl => "Ctrl",
            LeftAlt => "Alt",
            LeftShift => "Shift",
            _ => GetDisplayPart(vk),
        }));
    }

    /// <summary>Formats compact badge text for a canonical key set.</summary>
    public static string FormatPillBadge(IReadOnlyList<int> canonicalKeyCodes)
    {
        if (canonicalKeyCodes.Count == 1)
        {
            return GetBadgePart(canonicalKeyCodes[0]);
        }

        return string.Join(" ", canonicalKeyCodes.Select(GetBadgePart));
    }

    private static string FormatUnknownKey(int vk) =>
        vk is >= 0x41 and <= 0x5A or >= 0x30 and <= 0x39
            ? ((char)vk).ToString()
            : $"Key {vk}";

    private static FrozenDictionary<int, KeyDescriptor> BuildDescriptors()
    {
        Dictionary<int, KeyDescriptor> map = new()
        {
            [LeftControl] = new("Ctrl", "Left Ctrl", "Ctrl", IsModifier: true, IsSafeStandalone: true, SortOrder: 10),
            [RightControl] = new("Ctrl R", "Right Ctrl", "R Ctrl", IsModifier: true, IsSafeStandalone: true, SortOrder: 11),
            [LeftWin] = new("Win", "Win", "Win", IsModifier: true, IsSafeStandalone: true, SortOrder: 20),
            [RightWin] = new("Win R", "Right Win", "R Win", IsModifier: true, IsSafeStandalone: true, SortOrder: 21),
            [LeftAlt] = new("Alt", "Left Alt", "Alt", IsModifier: true, IsSafeStandalone: true, SortOrder: 30),
            [RightAlt] = new("Alt R", "Right Alt", "R Alt", IsModifier: true, IsSafeStandalone: true, SortOrder: 31),
            [LeftShift] = new("Shift", "Left Shift", "Shift", IsModifier: true, IsSafeStandalone: true, SortOrder: 40),
            [RightShift] = new("Shift R", "Right Shift", "R Shift", IsModifier: true, IsSafeStandalone: true, SortOrder: 41),

            [CapsLock] = new("Caps Lock", "Caps Lock", "Caps", IsModifier: false, IsSafeStandalone: true, SortOrder: 100),
            [Insert] = new("Insert", "Insert", "Insert", IsModifier: false, IsSafeStandalone: true, SortOrder: 101),
            [Pause] = new("Pause", "Pause", "Pause", IsModifier: false, IsSafeStandalone: true, SortOrder: 102),
            [ScrollLock] = new("Scroll Lock", "Scroll Lock", "Scroll", IsModifier: false, IsSafeStandalone: true, SortOrder: 103),

            [Space] = new("Space", "Space", "Space", IsModifier: false, IsSafeStandalone: false, SortOrder: 200),
            [Tab] = new("Tab", "Tab", "Tab", IsModifier: false, IsSafeStandalone: false, SortOrder: 201),
            [Enter] = new("Enter", "Enter", "Enter", IsModifier: false, IsSafeStandalone: false, SortOrder: 202),
            [Backspace] = new("Backspace", "Backspace", "Back", IsModifier: false, IsSafeStandalone: false, SortOrder: 203),
            [Delete] = new("Delete", "Delete", "Del", IsModifier: false, IsSafeStandalone: false, SortOrder: 204),
            [Escape] = new("Esc", "Esc", "Esc", IsModifier: false, IsSafeStandalone: false, SortOrder: 205),
            [PrintScreen] = new("Print Screen", "Print Screen", "PrtSc", IsModifier: false, IsSafeStandalone: false, SortOrder: 206),
            [NumLock] = new("Num Lock", "Num Lock", "NumLock", IsModifier: false, IsSafeStandalone: false, SortOrder: 207),
            [Home] = new("Home", "Home", "Home", IsModifier: false, IsSafeStandalone: false, SortOrder: 210),
            [End] = new("End", "End", "End", IsModifier: false, IsSafeStandalone: false, SortOrder: 211),
            [PageUp] = new("Page Up", "Page Up", "PgUp", IsModifier: false, IsSafeStandalone: false, SortOrder: 212),
            [PageDown] = new("Page Down", "Page Down", "PgDn", IsModifier: false, IsSafeStandalone: false, SortOrder: 213),
            [LeftArrow] = new("Left", "Left", "Left", IsModifier: false, IsSafeStandalone: false, SortOrder: 214),
            [UpArrow] = new("Up", "Up", "Up", IsModifier: false, IsSafeStandalone: false, SortOrder: 215),
            [RightArrow] = new("Right", "Right", "Right", IsModifier: false, IsSafeStandalone: false, SortOrder: 216),
            [DownArrow] = new("Down", "Down", "Down", IsModifier: false, IsSafeStandalone: false, SortOrder: 217),
            [Apps] = new("Menu", "Menu", "Menu", IsModifier: false, IsSafeStandalone: false, SortOrder: 218),

            [OemSemicolon] = new(";", ";", ";", IsModifier: false, IsSafeStandalone: false, SortOrder: 400),
            [OemPlus] = new("=", "=", "=", IsModifier: false, IsSafeStandalone: false, SortOrder: 401),
            [OemComma] = new(",", ",", ",", IsModifier: false, IsSafeStandalone: false, SortOrder: 402),
            [OemMinus] = new("-", "-", "-", IsModifier: false, IsSafeStandalone: false, SortOrder: 403),
            [OemPeriod] = new(".", ".", ".", IsModifier: false, IsSafeStandalone: false, SortOrder: 404),
            [OemSlash] = new("/", "/", "/", IsModifier: false, IsSafeStandalone: false, SortOrder: 405),
            [OemBacktick] = new("`", "`", "`", IsModifier: false, IsSafeStandalone: false, SortOrder: 406),
            [OemOpenBracket] = new("[", "[", "[", IsModifier: false, IsSafeStandalone: false, SortOrder: 407),
            [OemBackslash] = new("\\", "\\", "\\", IsModifier: false, IsSafeStandalone: false, SortOrder: 408),
            [OemCloseBracket] = new("]", "]", "]", IsModifier: false, IsSafeStandalone: false, SortOrder: 409),
            [OemQuote] = new("'", "'", "'", IsModifier: false, IsSafeStandalone: false, SortOrder: 410),
        };

        for (int n = 1; n <= 24; n++)
        {
            int vk = F1 + (n - 1);
            bool safeStandalone = n >= 13;
            string label = $"F{n}";
            map[vk] = new(label, label, label, IsModifier: false, IsSafeStandalone: safeStandalone, SortOrder: safeStandalone ? 110 + n : 250 + n);
        }

        for (char c = 'A'; c <= 'Z'; c++)
        {
            string s = c.ToString();
            map[c] = new(s, s, s, IsModifier: false, IsSafeStandalone: false, SortOrder: 300 + c);
        }

        for (char d = '0'; d <= '9'; d++)
        {
            string s = d.ToString();
            map[d] = new(s, s, s, IsModifier: false, IsSafeStandalone: false, SortOrder: 350 + d);
        }

        for (int i = 0; i <= 9; i++)
        {
            string label = $"Num {i}";
            map[0x60 + i] = new(label, label, $"N{i}", IsModifier: false, IsSafeStandalone: false, SortOrder: 380 + i);
        }

        return map.ToFrozenDictionary();
    }
}
