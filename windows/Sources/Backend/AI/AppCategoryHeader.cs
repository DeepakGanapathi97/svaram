using Svaram.Models;

namespace Svaram.AI;

/// <summary>Maps Svaram application categories to the wire values accepted by the backend usage meter.</summary>
public static class AppCategoryHeader
{
    /// <summary>Maps a Svaram display category or wire token to a usage-meter category string.</summary>
    public static string FromCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return "general";
        }

        return category.Trim() switch
        {
            "Code / IDE" or "code" => "code",
            "AI Assistant" or "ai_assistant" => "ai_assistant",
            "Email" or "email" => "email",
            "Messaging / Chat" or "chat" => "chat",
            "Notes / Docs" or "notes" => "notes",
            _ => "general",
        };
    }

    /// <summary>Maps an <see cref="ActiveAppContext"/> using its effective inferred category.</summary>
    public static string FromContext(ActiveAppContext? appContext) =>
        FromCategory((appContext ?? ActiveAppContext.Empty).EffectiveCategory);
}
