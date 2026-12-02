namespace Svaram.AI.Prompts;

/// <summary>Provides canonical Swift raw value strings for <see cref="RoleFramingPolicy"/>.</summary>
public static class RoleFramingPolicyExtensions
{
    /// <summary>Returns the canonical Swift raw value string for the role framing policy.</summary>
    public static string ToRawValue(this RoleFramingPolicy policy) => policy switch
    {
        RoleFramingPolicy.Omit => "omit",
        RoleFramingPolicy.ExplicitOnly => "explicitOnly",
        RoleFramingPolicy.Selective => "selective",
        RoleFramingPolicy.RequiredExplicit => "requiredExplicit",
        _ => throw new ArgumentOutOfRangeException(nameof(policy), policy, null),
    };
}
