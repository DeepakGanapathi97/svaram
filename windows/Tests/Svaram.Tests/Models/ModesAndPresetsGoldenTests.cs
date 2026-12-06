using System.Text.Json;
using FsCheck.Xunit;
using Microsoft.Extensions.Time.Testing;
using Svaram.AI;
using Svaram.Models;
using Svaram.Stores;
using Svaram.SystemServices;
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

    /// <summary>Scans every user-visible and server-bound string table and starter seed for stray carriage returns.</summary>
    [Fact]
    public void AllUserVisibleAndServerBoundStringsContainNoCarriageReturn()
    {
        foreach (OutputMode mode in OutputModeExtensions.AllCases)
        {
            AssertNoCarriageReturn($"{mode}.ToRawValue", mode.ToRawValue());
            AssertNoCarriageReturn($"{mode}.GetId", mode.GetId());
            AssertNoCarriageReturn($"{mode}.GetTitle", mode.GetTitle());
            AssertNoCarriageReturn($"{mode}.GetShortLabel", mode.GetShortLabel());
            AssertNoCarriageReturn($"{mode}.GetIconName", mode.GetIconName());
            AssertNoCarriageReturn($"{mode}.GetSvaramIconName", mode.GetSvaramIconName());
            AssertNoCarriageReturn($"{mode}.GetPickerDescription", mode.GetPickerDescription());
            AssertNoCarriageReturn($"{mode}.GetStudioPickerDescription", mode.GetStudioPickerDescription());
            AssertNoCarriageReturn($"{mode}.GetSummary", mode.GetSummary());
            AssertNoCarriageReturn($"{mode}.GetProcessingStatusText", mode.GetProcessingStatusText());
            AssertNoCarriageReturn($"{mode}.GetCompletedStatusText", mode.GetCompletedStatusText());
            AssertNoCarriageReturn($"{mode}.GetCopiedStatusText", mode.GetCopiedStatusText());
            AssertNoCarriageReturn($"{mode}.GetDefaultSystemInstruction", mode.GetDefaultSystemInstruction());

            foreach (ModeStylePreset preset in ModeStylePreset.PresetsFor(mode))
            {
                string prefix = $"{mode}.Preset[{preset.Id}]";
                AssertNoCarriageReturn($"{prefix}.Id", preset.Id);
                AssertNoCarriageReturn($"{prefix}.Title", preset.Title);
                AssertNoCarriageReturn($"{prefix}.Badge", preset.Badge);
                AssertNoCarriageReturn($"{prefix}.Subtitle", preset.Subtitle);
                AssertNoCarriageReturn($"{prefix}.PreviewExample", preset.PreviewExample);
                AssertNoCarriageReturn($"{prefix}.SystemInstruction", preset.SystemInstruction);
            }
        }

        foreach (PromptStructurePreset preset in PromptStructurePresetExtensions.AllCases)
        {
            AssertNoCarriageReturn($"{preset}.ToRawValue", preset.ToRawValue());
            AssertNoCarriageReturn($"{preset}.GetId", preset.GetId());
            AssertNoCarriageReturn($"{preset}.GetTitle", preset.GetTitle());
            AssertNoCarriageReturn($"{preset}.GetBadge", preset.GetBadge());
            AssertNoCarriageReturn($"{preset}.GetSubtitle", preset.GetSubtitle());
            AssertNoCarriageReturn($"{preset}.GetPreviewExample", preset.GetPreviewExample());
            AssertNoCarriageReturn($"{preset}.GetSystemInstruction", preset.GetSystemInstruction());
        }

        foreach (HotkeyOption option in HotkeyOptionExtensions.AllCases)
        {
            AssertNoCarriageReturn($"{option}.ToRawValue", option.ToRawValue());
            AssertNoCarriageReturn($"{option}.GetId", option.GetId());
            AssertNoCarriageReturn($"{option}.GetDisplayName", option.GetDisplayName());
            AssertNoCarriageReturn($"{option}.GetPillBadge", option.GetPillBadge());
            AssertNoCarriageReturn($"{option}.GetUsageHint", option.GetUsageHint());
        }

        foreach (AppearancePreference appearance in AppearancePreferenceExtensions.AllCases)
        {
            AssertNoCarriageReturn($"{appearance}.ToRawValue", appearance.ToRawValue());
            AssertNoCarriageReturn($"{appearance}.GetId", appearance.GetId());
            AssertNoCarriageReturn($"{appearance}.GetTitle", appearance.GetTitle());
            AssertNoCarriageReturn($"{appearance}.GetSvaramIconName", appearance.GetSvaramIconName());
        }

        foreach (HistoryRetentionOption retention in HistoryRetentionOptionExtensions.AllCases)
        {
            AssertNoCarriageReturn($"{retention}.ToRawValue", retention.ToRawValue());
            AssertNoCarriageReturn($"{retention}.GetId", retention.GetId());
            AssertNoCarriageReturn($"{retention}.GetDisplayName", retention.GetDisplayName());
            AssertNoCarriageReturn($"{retention}.GetSummaryDescription", retention.GetSummaryDescription());
        }

        foreach (HubTab tab in HubTabExtensions.AllCases)
        {
            AssertNoCarriageReturn($"{tab}.ToRawValue", tab.ToRawValue());
            AssertNoCarriageReturn($"{tab}.GetId", tab.GetId());
            AssertNoCarriageReturn($"{tab}.GetTopBarTitle", tab.GetTopBarTitle());
            AssertNoCarriageReturn($"{tab}.GetSvaramIconName", tab.GetSvaramIconName());
        }

        foreach (SetupStepID stepId in SetupStepIDExtensions.AllCases)
        {
            AssertNoCarriageReturn($"{stepId}.ToRawValue", stepId.ToRawValue());
            AssertNoCarriageReturn($"{stepId}.GetId", stepId.GetId());
            AssertNoCarriageReturn($"{stepId}.GetTitle", stepId.GetTitle());
            AssertNoCarriageReturn($"{stepId}.GetDetail", stepId.GetDetail());
        }

        foreach (SetupStep step in SetupStep.CreateDefaultSteps())
        {
            AssertNoCarriageReturn($"SetupStep[{step.Id}].Title", step.Title);
            AssertNoCarriageReturn($"SetupStep[{step.Id}].Detail", step.Detail);
        }

        foreach (UsageCurrency currency in UsageCurrencyExtensions.AllCases)
        {
            AssertNoCarriageReturn($"{currency}.ToRawValue", currency.ToRawValue());
            AssertNoCarriageReturn($"{currency}.GetId", currency.GetId());
            AssertNoCarriageReturn($"{currency}.GetCode", currency.GetCode());
            AssertNoCarriageReturn($"{currency}.GetSymbol", currency.GetSymbol());
            AssertNoCarriageReturn($"{currency}.GetDisplayName", currency.GetDisplayName());
        }

        foreach (DictationTarget target in DictationTargetExtensions.AllCases)
        {
            AssertNoCarriageReturn($"{target}.ToRawValue", target.ToRawValue());
        }

        AssertNoCarriageReturn("GeminiModelInfo.DefaultModelId", GeminiModelInfo.DefaultModelId);
        AssertNoCarriageReturn("GeminiModelInfo.TranscriptionModelId", GeminiModelInfo.TranscriptionModelId);
        AssertNoCarriageReturn("GeminiModelInfo.RewritingModelId", GeminiModelInfo.RewritingModelId);
        foreach (GeminiModelInfo model in GeminiModelInfo.SortedModels)
        {
            AssertNoCarriageReturn($"Model[{model.ModelId}].ModelId", model.ModelId);
            AssertNoCarriageReturn($"Model[{model.ModelId}].DisplayName", model.DisplayName);
            AssertNoCarriageReturn($"Model[{model.ModelId}].Badge", model.Badge);
            AssertNoCarriageReturn($"Model[{model.ModelId}].Subtitle", model.Subtitle);
        }

        foreach ((string exe, string category) in WindowsAppCatalog.ExecutableCategories)
        {
            AssertNoCarriageReturn($"WindowsAppCatalog.Key[{exe}]", exe);
            AssertNoCarriageReturn($"WindowsAppCatalog.Category[{exe}]", category);
        }

        foreach (string browser in WindowsAppCatalog.BrowserExecutables)
        {
            AssertNoCarriageReturn($"WindowsAppCatalog.Browser[{browser}]", browser);
        }

        foreach (Uri rateUrl in PipelineDefaults.ExchangeRateUrls)
        {
            AssertNoCarriageReturn("PipelineDefaults.ExchangeRateUrl", rateUrl.ToString());
        }

        AssertNoCarriageReturn("SystemStrings.AddedToStudio", SystemStrings.AddedToStudio);
        AssertNoCarriageReturn("SystemStrings.CopiedElevatedTarget", SystemStrings.CopiedElevatedTarget);
        AssertNoCarriageReturn("SystemStrings.CopiedFocusLost", SystemStrings.CopiedFocusLost);
        AssertNoCarriageReturn("SystemStrings.FormatAddedAsTag", SystemStrings.FormatAddedAsTag("Prompt"));
        AssertNoCarriageReturn("SystemStrings.FormatPastingIntoApp", SystemStrings.FormatPastingIntoApp("Notepad"));
        AssertNoCarriageReturn("SystemStrings.FormatPastingIntoApp(null)", SystemStrings.FormatPastingIntoApp(null));

        AssertNoCarriageReturn("GeminiServiceException.MissingApiKey", GeminiServiceException.MissingApiKey().ConsumerMessage);
        AssertNoCarriageReturn("GeminiServiceException.InvalidApiKey(401)", GeminiServiceException.ApiError(401, "API key not valid").ConsumerMessage);
        AssertNoCarriageReturn("GeminiServiceException.QuotaExceeded(429)", GeminiServiceException.ApiError(429, "Quota exceeded").ConsumerMessage);
        AssertNoCarriageReturn("GeminiServiceException.EmptyAudio", GeminiServiceException.EmptyAudio().ConsumerMessage);
        AssertNoCarriageReturn("GeminiServiceException.EmptyModelOutput", GeminiServiceException.EmptyModelOutput().ConsumerMessage);
        AssertNoCarriageReturn("GeminiServiceException.ApiError", GeminiServiceException.ApiError(500, "Backend failure").ConsumerMessage);
        AssertNoCarriageReturn("GeminiServiceException.Timeout", GeminiServiceException.Timeout("Stalled").ConsumerMessage);
        AssertNoCarriageReturn("GeminiServiceException.NetworkError", GeminiServiceException.NetworkError("Offline").ConsumerMessage);

        foreach (string term in DictionaryStore.DefaultTerms)
        {
            AssertNoCarriageReturn("DictionaryStore.DefaultTerm", term);
        }

        FakeTimeProvider fakeTime = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        foreach (DictationRecord seed in StarterSeedData.CreateDefaultStarterHistory(fakeTime))
        {
            AssertNoCarriageReturn($"StarterHistory[{seed.Id}].TargetAppName", seed.TargetAppName);
            AssertNoCarriageReturn($"StarterHistory[{seed.Id}].TargetBundleId", seed.TargetBundleId);
            AssertNoCarriageReturn($"StarterHistory[{seed.Id}].TargetAppCategory", seed.TargetAppCategory);
            AssertNoCarriageReturn($"StarterHistory[{seed.Id}].WindowTitle", seed.WindowTitle);
            AssertNoCarriageReturn($"StarterHistory[{seed.Id}].DocumentName", seed.DocumentName);
            AssertNoCarriageReturn($"StarterHistory[{seed.Id}].OriginalTranscript", seed.OriginalTranscript);
            AssertNoCarriageReturn($"StarterHistory[{seed.Id}].DisplayedText", seed.DisplayedText);
            AssertNoCarriageReturn($"StarterHistory[{seed.Id}].ActionTag", seed.ActionTag);
            foreach ((string variantKey, string variantValue) in seed.Variants)
            {
                AssertNoCarriageReturn($"StarterHistory[{seed.Id}].VariantKey[{variantKey}]", variantKey);
                AssertNoCarriageReturn($"StarterHistory[{seed.Id}].Variant[{variantKey}]", variantValue);
            }
        }

        foreach (UsageEvent usage in StarterSeedData.CreateDefaultStarterUsageEvents(fakeTime))
        {
            AssertNoCarriageReturn($"StarterUsage[{usage.Id}].ModelStt", usage.ModelStt);
            AssertNoCarriageReturn($"StarterUsage[{usage.Id}].ModelRewriter", usage.ModelRewriter);
        }
    }

    /// <summary>Verifies ModeStylePreset, SettingsResolver, and GeminiRequestBuilder instructions normalize CRLF and CR to LF.</summary>
    [Fact]
    public void ModeStylePresetAndResolvedInstructionsNormalizeCarriageReturns()
    {
        ModeStylePreset preset = new(
            Id: "custom_lf_check",
            Title: "Title\r\nLine",
            Badge: "Badge\rTag",
            Subtitle: "Sub\r\ntitle",
            PreviewExample: "Preview\r\n1\r2",
            SystemInstruction: "Line 1\r\nLine 2\rLine 3");

        Assert.Equal("Title\nLine", preset.Title);
        Assert.Equal("Badge\nTag", preset.Badge);
        Assert.Equal("Sub\ntitle", preset.Subtitle);
        Assert.Equal("Preview\n1\n2", preset.PreviewExample);
        Assert.Equal("Line 1\nLine 2\nLine 3", preset.SystemInstruction);

        ModeStylePreset updated = preset with { SystemInstruction = "Updated\r\nPrompt\rBody" };
        Assert.Equal("Updated\nPrompt\nBody", updated.SystemInstruction);
        Assert.Equal(preset with { SystemInstruction = "Updated\nPrompt\nBody" }, updated);

        Dictionary<string, string> presetsMap = new(StringComparer.Ordinal) { ["formal"] = "custom_template" };
        Dictionary<string, string> customMap = new(StringComparer.Ordinal) { ["formal"] = "  Keep short.\r\nUse numbers.\rEnd.  " };
        string resolved = SettingsResolver.ResolvedInstruction(
            OutputMode.Formal,
            presetsMap,
            PromptStructurePreset.StandardSpec,
            customMap);
        Assert.Equal("Keep short.\nUse numbers.\nEnd.", resolved);

        GeminiGenerateContentRequest dictate = GeminiRequestBuilder.BuildDictationRequest(
            audioData: new byte[128],
            mimeType: "audio/ogg",
            mode: OutputMode.Formal,
            customSystemInstruction: "First line\r\nSecond line\rThird line");
        string dictateJson = System.Text.Encoding.UTF8.GetString(GeminiRequestBuilder.SerializeToUtf8Bytes(dictate));
        Assert.DoesNotContain("\r", dictateJson, StringComparison.Ordinal);
        Assert.DoesNotContain("\\r", dictateJson, StringComparison.Ordinal);

        GeminiGenerateContentRequest transform = GeminiRequestBuilder.BuildTransformRequest(
            sourceText: "spoken text",
            targetMode: OutputMode.Polish,
            customSystemInstruction: "Rule A\r\nRule B");
        string transformJson = System.Text.Encoding.UTF8.GetString(GeminiRequestBuilder.SerializeToUtf8Bytes(transform));
        Assert.DoesNotContain("\r", transformJson, StringComparison.Ordinal);
        Assert.DoesNotContain("\\r", transformJson, StringComparison.Ordinal);
    }

    /// <summary>Verifies LineEndings.NormalizeToLf handles empty input, mixed line breaks, zero-allocation LF passthrough, and Unicode.</summary>
    [Fact]
    public void LineEndingsNormalizeToLfHandlesEdgeCasesAndUnicode()
    {
        Assert.Throws<ArgumentNullException>(() => LineEndings.NormalizeToLf(null!));
        Assert.Equal(string.Empty, LineEndings.NormalizeToLf(string.Empty));

        string alreadyLf = "line1\nline2\nनमस्ते తెలుగు 🚀 e\u0301";
        Assert.Same(alreadyLf, LineEndings.NormalizeToLf(alreadyLf));

        Assert.Equal("a\nb\nc\nd\n\ne", LineEndings.NormalizeToLf("a\r\nb\rc\nd\r\n\re"));
        Assert.Equal("नमस्ते\nతెలుగు\n🚀 e\u0301", LineEndings.NormalizeToLf("नमस्ते\r\nతెలుగు\r🚀 e\u0301"));
    }

    /// <summary>Verifies ModeStylePreset.ShortTitle strips parenthetical suffixes consistently for compact pickers.</summary>
    [Fact]
    public void ModeStylePresetShortTitleStripsParentheticalsCleanly()
    {
        Assert.Equal(string.Empty, ModeStylePreset.ShortTitle(null));
        Assert.Equal(string.Empty, ModeStylePreset.ShortTitle("   "));
        Assert.Equal("Balanced Polish", ModeStylePreset.ShortTitle("Balanced Polish (Grammar & Flow)"));
        Assert.Equal("Adaptive Spec", ModeStylePreset.ShortTitle("Adaptive Spec (Goal • Constraints • Done • Selective Role)"));
        Assert.Equal("Custom Short Template", ModeStylePreset.ShortTitle("Custom Short Template"));

        foreach (OutputMode mode in OutputModeExtensions.AllCases)
        {
            foreach (ModeStylePreset preset in ModeStylePreset.PresetsFor(mode))
            {
                string shortTitle = ModeStylePreset.ShortTitle(preset.Title);
                Assert.False(string.IsNullOrWhiteSpace(shortTitle));
                Assert.DoesNotContain("(", shortTitle, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>Property test verifying LineEndings.NormalizeToLf never throws, emits no carriage returns, and is idempotent.</summary>
    [Property(MaxTest = 1000)]
    public void LineEndingsNormalizeToLfIsIdempotentAndEmitsNoCarriageReturns(string? rawText)
    {
        string input = rawText ?? string.Empty;
        string once = LineEndings.NormalizeToLf(input);
        string twice = LineEndings.NormalizeToLf(once);

        Assert.Equal(once, twice);
        Assert.DoesNotContain("\r", once, StringComparison.Ordinal);
        if (!input.Contains('\r', StringComparison.Ordinal))
        {
            Assert.Same(input, once);
        }
    }

    private static void AssertNoCarriageReturn(string sourceName, string? value)
    {
        if (value is null)
        {
            return;
        }

        Assert.False(
            value.Contains('\r', StringComparison.Ordinal),
            $"String '{sourceName}' contains an unexpected '\\r' carriage return character.");
    }
}
