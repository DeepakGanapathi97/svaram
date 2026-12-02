namespace Svaram.AI.Prompts;

/// <summary>Identifies the formatting technique selected by prompt routing heuristics.</summary>
// macOS: ConversionTechnique
public enum ConversionTechnique
{
    /// <summary>Direct verbatim transcription without rewriting.</summary>
    Verbatim,

    /// <summary>Natural conversational prose for messaging or general speech.</summary>
    Conversational,

    /// <summary>Concise headerless direct question or imperative directive.</summary>
    ConciseDirect,

    /// <summary>Focused engineering prose or lean brief.</summary>
    FocusedStructured,

    /// <summary>Structured specialist framing for explicit roles or deep engineering.</summary>
    SpecialistStructured,

    /// <summary>Professional email formatting.</summary>
    ExecutiveEmail,

    /// <summary>Structured bullet notes and action items.</summary>
    StructuredNotes,

    /// <summary>Explicitly named style mode.</summary>
    NamedStyle,
}
