using Svaram.Models;

namespace Svaram.AI.Prompts;

/// <summary>Provides canonical wire values and <see cref="ActiveAppContext"/> mapping for <see cref="PromptSurfaceRoute"/>.</summary>
public static class PromptSurfaceRouteExtensions
{
    /// <summary>Returns the canonical Swift raw value string for the surface route.</summary>
    public static string ToRawValue(this PromptSurfaceRoute route) => route switch
    {
        PromptSurfaceRoute.AiAndIde => "ai_and_ide",
        PromptSurfaceRoute.Messaging => "messaging",
        PromptSurfaceRoute.Email => "email",
        PromptSurfaceRoute.NotesAndDocs => "notes_and_docs",
        PromptSurfaceRoute.General => "general",
        PromptSurfaceRoute.Studio => "studio",
        _ => throw new ArgumentOutOfRangeException(nameof(route), route, null),
    };

    /// <summary>Maps an <see cref="ActiveAppContext"/> to its target <see cref="PromptSurfaceRoute"/>.</summary>
    // macOS: PromptSurfaceRoute.from(appContext:)
    public static PromptSurfaceRoute FromAppContext(ActiveAppContext? appContext)
    {
        ActiveAppContext effective = appContext ?? ActiveAppContext.Empty;
        return effective.EffectiveCategory switch
        {
            "AI Assistant" or "Code / IDE" => PromptSurfaceRoute.AiAndIde,
            "Messaging / Chat" => PromptSurfaceRoute.Messaging,
            "Email" => PromptSurfaceRoute.Email,
            "Notes / Docs" => PromptSurfaceRoute.NotesAndDocs,
            "Studio" => PromptSurfaceRoute.Studio,
            _ => PromptSurfaceRoute.General,
        };
    }
}
