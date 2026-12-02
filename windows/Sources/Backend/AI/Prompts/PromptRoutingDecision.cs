namespace Svaram.AI.Prompts;

/// <summary>Represents the surface, conversion technique, and role-framing decision produced by <see cref="PromptRouter"/>.</summary>
// macOS: PromptRoutingDecision
public sealed record PromptRoutingDecision
{
    /// <summary>Initializes a routing decision record.</summary>
    public PromptRoutingDecision(
        PromptSurfaceRoute surfaceRoute,
        ConversionTechnique technique,
        RoleFramingPolicy rolePolicy,
        bool hasExplicitRoleRequest,
        bool needsDeepContextualEngineering,
        bool isSimpleOrConciseQuery,
        string reason)
    {
        SurfaceRoute = surfaceRoute;
        Technique = technique;
        RolePolicy = rolePolicy;
        HasExplicitRoleRequest = hasExplicitRoleRequest;
        NeedsDeepContextualEngineering = needsDeepContextualEngineering;
        IsSimpleOrConciseQuery = isSimpleOrConciseQuery;
        Reason = reason ?? string.Empty;
    }

    /// <summary>Gets the target application surface route.</summary>
    public PromptSurfaceRoute SurfaceRoute { get; init; }

    /// <summary>Gets the selected conversion technique.</summary>
    public ConversionTechnique Technique { get; init; }

    /// <summary>Gets the role-framing policy for synthetic Role headers.</summary>
    public RoleFramingPolicy RolePolicy { get; init; }

    /// <summary>Gets a value indicating whether the source text requested an explicit role or perspective.</summary>
    public bool HasExplicitRoleRequest { get; init; }

    /// <summary>Gets a value indicating whether the input requires deep contextual engineering framing.</summary>
    public bool NeedsDeepContextualEngineering { get; init; }

    /// <summary>Gets a value indicating whether the query is short, simple, or conversational.</summary>
    public bool IsSimpleOrConciseQuery { get; init; }

    /// <summary>Gets the diagnostic summary explaining the routing outcome.</summary>
    public string Reason { get; init; }
}
