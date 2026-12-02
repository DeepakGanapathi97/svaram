namespace Svaram.AI.Prompts;

/// <summary>Controls whether and when a synthetic Role header is permitted in prompt output.</summary>
// macOS: RoleFramingPolicy
public enum RoleFramingPolicy
{
    /// <summary>Never emit a synthetic Role header.</summary>
    Omit,

    /// <summary>Emit a Role header only when the speaker asks explicitly.</summary>
    ExplicitOnly,

    /// <summary>Emit a Role header only when explicit or warranted by deep specialist scope.</summary>
    Selective,

    /// <summary>Require framing anchored to an explicit user or role request.</summary>
    RequiredExplicit,
}
