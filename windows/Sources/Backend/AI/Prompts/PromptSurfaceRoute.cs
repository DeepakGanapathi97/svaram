namespace Svaram.AI.Prompts;

/// <summary>Identifies the coarse target application surface category for prompt routing.</summary>
// macOS: PromptSurfaceRoute
public enum PromptSurfaceRoute
{
    /// <summary>AI assistant or code editor/IDE surface.</summary>
    AiAndIde,

    /// <summary>Chat and team messaging surface.</summary>
    Messaging,

    /// <summary>Email client or webmail surface.</summary>
    Email,

    /// <summary>Notes, docs, or issue tracker surface.</summary>
    NotesAndDocs,

    /// <summary>Unclassified or general desktop/browser surface.</summary>
    General,

    /// <summary>Svaram's own in-app Studio writing surface.</summary>
    Studio,
}
