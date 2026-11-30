using System.Text.Json;
using FsCheck.Xunit;
using Svaram.Models;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.Models;

/// <summary>Verifies OutputMode, PromptStructurePreset, and ModeStylePreset parity against macOS goldens.</summary>
public sealed class ModesAndPresetsGoldenTests
{
    private static readonly string[] PlainCopyJargon =
    [
        "Verbatim",
        "verbatim",
        "Role",
        "conversion structure",
        "specialist",
        "high-signal",
        "Distills",
        "execution-ready",
        "Dynamically",
        "warranted",
        "authoritative",
    ];

    /// <summary>Asserts every field, order, grouping, and built-in instruction in modes-and-presets.json matches C# exactly.</summary>
    [Fact]
    [Trait("Parity", "ModelsAndPricingTests.coreModelsExhaustive")]
    public void ModesAndPresetsMatchGoldenFixtureByteForByte()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("modes-and-presets.json.gz");
        JsonElement root = doc.RootElement;

        string[] expectedPrimary = root.GetProperty("primaryPickerModes")
            .EnumerateArray()
            .Select(e => e.GetString()!)
            .ToArray();
        string[] expectedMore = root.GetProperty("morePickerModes")
            .EnumerateArray()
            .Select(e => e.GetString()!)
            .ToArray();

        Assert.Equal(expectedPrimary, OutputModeExtensions.PrimaryPickerModes.Select(m => m.ToRawValue()));
        Assert.Equal(expectedMore, OutputModeExtensions.MorePickerModes.Select(m => m.ToRawValue()));

        JsonElement[] modeEntries = root.GetProperty("modes").EnumerateArray().ToArray();
        Assert.Equal(OutputModeExtensions.AllCases.Count, modeEntries.Length);

        for (int i = 0; i < modeEntries.Length; i++)
        {
            JsonElement entry = modeEntries[i];
            OutputMode mode = OutputModeExtensions.AllCases[i];

            Assert.Equal(entry.GetProperty("rawValue").GetString(), mode.ToRawValue());
            Assert.Equal(entry.GetProperty("id").GetString(), mode.GetId());
            Assert.Equal(entry.GetProperty("title").GetString(), mode.GetTitle());
            Assert.Equal(entry.GetProperty("shortLabel").GetString(), mode.GetShortLabel());
            Assert.Equal(entry.GetProperty("iconName").GetString(), mode.GetIconName());
            Assert.Equal(entry.GetProperty("svaramIconName").GetString(), mode.GetSvaramIconName());
            Assert.Equal(entry.GetProperty("hasSubPresets").GetBoolean(), mode.HasSubPresets());
            Assert.Equal(entry.GetProperty("pickerDescription").GetString(), mode.GetPickerDescription());
            Assert.Equal(entry.GetProperty("studioPickerDescription").GetString(), mode.GetStudioPickerDescription());
            Assert.Equal(entry.GetProperty("summary").GetString(), mode.GetSummary());
            Assert.Equal(entry.GetProperty("processingStatusText").GetString(), mode.GetProcessingStatusText());
            Assert.Equal(entry.GetProperty("completedStatusText").GetString(), mode.GetCompletedStatusText());
            Assert.Equal(entry.GetProperty("copiedStatusText").GetString(), mode.GetCopiedStatusText());
            Assert.Equal(entry.GetProperty("defaultSystemInstruction").GetString(), mode.GetDefaultSystemInstruction());
        }

        JsonElement[] structureEntries = root.GetProperty("promptStructurePresets").EnumerateArray().ToArray();
        Assert.Equal(PromptStructurePresetExtensions.AllCases.Count, structureEntries.Length);

        for (int i = 0; i < structureEntries.Length; i++)
        {
            JsonElement entry = structureEntries[i];
            PromptStructurePreset preset = PromptStructurePresetExtensions.AllCases[i];

            Assert.Equal(entry.GetProperty("rawValue").GetString(), preset.ToRawValue());
            Assert.Equal(entry.GetProperty("id").GetString(), preset.GetId());
            Assert.Equal(entry.GetProperty("title").GetString(), preset.GetTitle());
            Assert.Equal(entry.GetProperty("badge").GetString(), preset.GetBadge());
            Assert.Equal(entry.GetProperty("subtitle").GetString(), preset.GetSubtitle());
            Assert.Equal(entry.GetProperty("previewExample").GetString(), preset.GetPreviewExample());
            Assert.Equal(entry.GetProperty("systemInstruction").GetString(), preset.GetSystemInstruction());
        }

        JsonElement[] styleEntries = root.GetProperty("modeStylePresets").EnumerateArray().ToArray();
        List<(OutputMode Mode, ModeStylePreset Preset)> actualStyles = [];
        foreach (OutputMode mode in OutputModeExtensions.AllCases)
        {
            IReadOnlyList<ModeStylePreset> presets = ModeStylePreset.PresetsFor(mode);
            Assert.NotEmpty(presets);
            Assert.Equal(presets.Count, presets.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count());
            foreach (ModeStylePreset preset in presets)
            {
                actualStyles.Add((mode, preset));
            }
        }

        Assert.Equal(styleEntries.Length, actualStyles.Count);
        for (int i = 0; i < styleEntries.Length; i++)
        {
            JsonElement entry = styleEntries[i];
            (OutputMode mode, ModeStylePreset preset) = actualStyles[i];

            Assert.Equal(entry.GetProperty("mode").GetString(), mode.ToRawValue());
            Assert.Equal(entry.GetProperty("id").GetString(), preset.Id);
            Assert.Equal(entry.GetProperty("title").GetString(), preset.Title);
            Assert.Equal(entry.GetProperty("badge").GetString(), preset.Badge);
            Assert.Equal(entry.GetProperty("subtitle").GetString(), preset.Subtitle);
            Assert.Equal(entry.GetProperty("previewExample").GetString(), preset.PreviewExample);
            Assert.Equal(entry.GetProperty("systemInstruction").GetString(), preset.SystemInstruction);
        }

        JsonElement[] builtInChecks = root.GetProperty("builtInInstructionChecks").EnumerateArray().ToArray();
        Assert.Equal(95, builtInChecks.Length);
        foreach (JsonElement check in builtInChecks)
        {
            string modeRaw = check.GetProperty("mode").GetString()!;
            Assert.True(OutputModeExtensions.TryParseRawValue(modeRaw, out OutputMode mode));
            string instruction = check.GetProperty("instruction").GetString()!;
            bool expected = check.GetProperty("expected").GetBoolean();
            Assert.Equal(expected, ModeStylePreset.IsBuiltInSystemInstruction(instruction, mode));
        }

        JsonElement[] titleCases = root.GetProperty("combinedDisplayTitleCases").EnumerateArray().ToArray();
        Assert.NotEmpty(titleCases);
        foreach (JsonElement titleCase in titleCases)
        {
            string modeLabel = titleCase.GetProperty("modeLabel").GetString()!;
            string modeFullTitle = titleCase.GetProperty("modeFullTitle").GetString()!;
            string? presetTitle = titleCase.GetProperty("presetTitle").ValueKind == JsonValueKind.Null
                ? null
                : titleCase.GetProperty("presetTitle").GetString();
            string expected = titleCase.GetProperty("expected").GetString()!;

            Assert.Equal(expected, ModeStylePreset.CombinedDisplayTitle(modeLabel, modeFullTitle, presetTitle));
        }
    }

    /// <summary>Asserts mode descriptions and Smart/Direct presets use plain language without jargon.</summary>
    [Fact]
    [Trait("Parity", "PlainLanguageCopyTests.modeCopyIsPlain")]
    public void ModeDescriptionsAndSmartDirectPresetsAvoidJargon()
    {
        List<string> texts = [];
        foreach (OutputMode mode in OutputModeExtensions.AllCases)
        {
            texts.Add(mode.GetPickerDescription());
            texts.Add(mode.GetStudioPickerDescription());
            texts.Add(mode.GetSummary());
        }

        foreach (OutputMode mode in new[] { OutputMode.SmartContextual, OutputMode.Direct })
        {
            foreach (ModeStylePreset preset in ModeStylePreset.PresetsFor(mode))
            {
                texts.Add(preset.Title);
                texts.Add(preset.Subtitle);
                texts.Add(preset.PreviewExample);
            }
        }

        List<string> hits = [];
        foreach (string text in texts)
        {
            foreach (string term in PlainCopyJargon)
            {
                if (text.Contains(term, StringComparison.Ordinal))
                {
                    hits.Add($"{term} in: {text}");
                }
            }
        }

        Assert.Empty(hits);
    }

    /// <summary>Asserts Direct mode uses the exact Direct Transcript title everywhere.</summary>
    [Fact]
    [Trait("Parity", "PlainLanguageCopyTests.directIsDirectTranscript")]
    public void DirectModeIsDirectTranscriptEverywhere()
    {
        ModeStylePreset first = ModeStylePreset.PresetsFor(OutputMode.Direct)[0];
        Assert.Equal("Direct Transcript", first.Title);
        Assert.Equal("No Rewriting", first.Badge);
        Assert.Equal(
            "Direct Transcript",
            ModeStylePreset.CombinedDisplayTitle(
                OutputMode.Direct.GetTitle(),
                OutputMode.Direct.GetTitle(),
                first.Title));
    }

    /// <summary>Verifies TryParseRawValue handles valid, invalid, empty, and Unicode inputs.</summary>
    [Theory]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("DIRECT", false)]
    [InlineData("unknown_mode", false)]
    [InlineData("नमस्ते 🚀", false)]
    [InlineData("smart_contextual", true)]
    public void OutputModeAndPresetParseRejectInvalidInputs(string raw, bool expected)
    {
        Assert.Equal(expected, OutputModeExtensions.TryParseRawValue(raw, out _));
        Assert.False(PromptStructurePresetExtensions.TryParseRawValue(raw, out _));
    }

    /// <summary>Verifies CombinedDisplayTitle and IsBuiltInSystemInstruction handle empty, parenthesized, and Unicode inputs.</summary>
    [Fact]
    public void PresetHelpersHandleEdgeCasesAndUnicode()
    {
        Assert.Equal("Smart", ModeStylePreset.CombinedDisplayTitle("Smart", "Smart Contextual", null));
        Assert.Equal("Smart", ModeStylePreset.CombinedDisplayTitle("Smart", "Smart Contextual", ""));
        Assert.Equal("Smart", ModeStylePreset.CombinedDisplayTitle("Smart", "Smart Contextual", "(parenthesized only)"));
        Assert.Equal("Polish · हिन्दी 🚀", ModeStylePreset.CombinedDisplayTitle("Polish", "Polish", "हिन्दी 🚀 (తెలుగు e\u0301)"));
        Assert.Equal("Direct Transcript", ModeStylePreset.CombinedDisplayTitle("Direct", "Direct Transcript", "direct transcript"));

        Assert.True(ModeStylePreset.IsBuiltInSystemInstruction(string.Empty, OutputMode.Polish));
        Assert.True(ModeStylePreset.IsBuiltInSystemInstruction("  \r\n\t ", OutputMode.Direct));
        Assert.False(ModeStylePreset.IsBuiltInSystemInstruction("हिन्दी తెలుగు 🚀 e\u0301", OutputMode.Formal));
    }

    /// <summary>Property test verifying CombinedDisplayTitle never throws and is stable across repeated calls.</summary>
    [Property(MaxTest = 1000)]
    public void CombinedDisplayTitlePropertyNeverThrowsAndIsStable(string? modeLabel, string? modeFullTitle, string? presetTitle)
    {
        string safeLabel = modeLabel ?? string.Empty;
        string safeFull = modeFullTitle ?? string.Empty;

        string first = ModeStylePreset.CombinedDisplayTitle(safeLabel, safeFull, presetTitle);
        string second = ModeStylePreset.CombinedDisplayTitle(safeLabel, safeFull, presetTitle);

        Assert.Equal(first, second);
        if (!string.IsNullOrEmpty(safeLabel) && !string.IsNullOrEmpty(safeFull))
        {
            Assert.False(string.IsNullOrEmpty(first));
        }
    }

    /// <summary>Property test verifying IsBuiltInSystemInstruction never throws, is stable, and ignores outer whitespace.</summary>
    [Property(MaxTest = 1000)]
    public void IsBuiltInSystemInstructionPropertyNeverThrowsAndIsWhitespaceInvariant(string? instruction, OutputMode mode)
    {
        string safe = instruction ?? string.Empty;
        bool first = ModeStylePreset.IsBuiltInSystemInstruction(safe, mode);
        bool second = ModeStylePreset.IsBuiltInSystemInstruction(safe, mode);
        bool padded = ModeStylePreset.IsBuiltInSystemInstruction($" \n\t{safe}\t ", mode);

        Assert.Equal(first, second);
        Assert.Equal(first, padded);
        if (string.IsNullOrWhiteSpace(safe))
        {
            Assert.True(first);
        }
    }
}
