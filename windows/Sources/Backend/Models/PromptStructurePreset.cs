using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Defines structured prompt formatting presets configurable in preferences.</summary>
[JsonConverter(typeof(PromptStructurePresetJsonConverter))]
public enum PromptStructurePreset
{
    /// <summary>Adaptive specification with selective role and verification sections.</summary>
    StandardSpec,

    /// <summary>Plain-prose prompt with zero section headers.</summary>
    DirectNoHeaders,

    /// <summary>Persona-anchored prompt with role, task, constraints, and verification.</summary>
    RoleTaskConstraints,

    /// <summary>Detailed engineering brief with context, scope, plan, and criteria.</summary>
    FullTechnicalSpec,

    /// <summary>User-defined custom prompt structure template.</summary>
    CustomTemplate,
}
