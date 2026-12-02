namespace Svaram.AI.Prompts;

/// <summary>Provides canonical Swift raw value strings for <see cref="ConversionTechnique"/>.</summary>
public static class ConversionTechniqueExtensions
{
    /// <summary>Returns the canonical Swift raw value string for the conversion technique.</summary>
    public static string ToRawValue(this ConversionTechnique technique) => technique switch
    {
        ConversionTechnique.Verbatim => "verbatim",
        ConversionTechnique.Conversational => "conversational",
        ConversionTechnique.ConciseDirect => "conciseDirect",
        ConversionTechnique.FocusedStructured => "focusedStructured",
        ConversionTechnique.SpecialistStructured => "specialistStructured",
        ConversionTechnique.ExecutiveEmail => "executiveEmail",
        ConversionTechnique.StructuredNotes => "structuredNotes",
        ConversionTechnique.NamedStyle => "namedStyle",
        _ => throw new ArgumentOutOfRangeException(nameof(technique), technique, null),
    };
}
