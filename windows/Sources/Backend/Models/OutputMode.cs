using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Defines the available speech transcription and output transformation modes.</summary>
[JsonConverter(typeof(OutputModeJsonConverter))]
public enum OutputMode
{
    /// <summary>Outputs the direct spoken transcript without rewriting.</summary>
    Direct,

    /// <summary>Adapts output format dynamically based on active application context and spoken intent.</summary>
    SmartContextual,

    /// <summary>Structures speech into an execution-ready AI prompt.</summary>
    StructuredPrompt,

    /// <summary>Removes fillers and stutters while fixing grammar in the speaker's voice.</summary>
    Polish,

    /// <summary>Distills speech into concise topic-labeled bullet points.</summary>
    KeyPoints,

    /// <summary>Rewrites speech into formal professional communication.</summary>
    Formal,

    /// <summary>Condenses speech while keeping key numbers, names, and constraints.</summary>
    ShortForm,

    /// <summary>Expands brief spoken points into a fuller structured write-up.</summary>
    LongForm,
}
