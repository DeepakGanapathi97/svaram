using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Represents a user-recorded custom global dictation shortcut (1 to 3 canonical virtual keys).</summary>
// macOS: CustomHotkeyBinding
[JsonConverter(typeof(CustomHotkeyBindingJsonConverter))]
public sealed class CustomHotkeyBinding : IEquatable<CustomHotkeyBinding>
{
    private readonly int[] _keyCodes;

    /// <summary>Initializes a new <see cref="CustomHotkeyBinding"/> with canonical key codes.</summary>
    public CustomHotkeyBinding(IEnumerable<int> keyCodes)
    {
        ArgumentNullException.ThrowIfNull(keyCodes);
        _keyCodes = HotkeyKeyCatalog.SortCanonical(keyCodes);
        if (_keyCodes.Length == 0)
        {
            throw new ArgumentException("At least one valid key code is required.", nameof(keyCodes));
        }

        DisplayName = HotkeyKeyCatalog.FormatDisplayName(_keyCodes);
        PillBadge = HotkeyKeyCatalog.FormatPillBadge(_keyCodes);
        KeyCapLabels = _keyCodes.Select(HotkeyKeyCatalog.GetKeyCapLabel).ToArray();
        ContainsNonModifierKey = _keyCodes.Any(static vk => !HotkeyKeyCatalog.IsModifier(vk));
    }

    /// <summary>Gets the canonical, ordered Windows virtual keys in this binding.</summary>
    public IReadOnlyList<int> KeyCodes => _keyCodes;

    /// <summary>Gets the full display string (for example, <c>"Ctrl + Space"</c> or <c>"F13"</c>).</summary>
    public string DisplayName { get; }

    /// <summary>Gets the compact badge string for pill and footer labels.</summary>
    public string PillBadge { get; }

    /// <summary>Gets the ordered keycap labels rendered in shortcut pills.</summary>
    public IReadOnlyList<string> KeyCapLabels { get; }

    /// <summary>Gets whether the shortcut includes a non-modifier key (such as Caps Lock, Insert, F13, or Space).</summary>
    public bool ContainsNonModifierKey { get; }

    /// <summary>Creates a canonical <see cref="CustomHotkeyBinding"/> from recorded key codes.</summary>
    public static CustomHotkeyBinding Create(IEnumerable<int> keyCodes) => new(keyCodes);

    /// <inheritdoc />
    public bool Equals(CustomHotkeyBinding? other) =>
        other is not null && _keyCodes.AsSpan().SequenceEqual(other._keyCodes);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as CustomHotkeyBinding);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = new();
        foreach (int vk in _keyCodes)
        {
            hash.Add(vk);
        }

        return hash.ToHashCode();
    }

    /// <inheritdoc />
    public override string ToString() => DisplayName;
}
