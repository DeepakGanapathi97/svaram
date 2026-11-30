using System.Globalization;
using System.Text.Json;
using FsCheck.Xunit;
using Microsoft.Extensions.Time.Testing;
using Svaram.Models;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.Models;

/// <summary>Verifies enums, constants, pricing, token estimation, usage summaries, and record math against macOS goldens.</summary>
public sealed class ModelsGoldenTests
{
    private static readonly DateTimeOffset AppleReferenceEpoch = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Asserts enums (skipping HotkeyOption), retention seconds, setup steps, preferences keys, model IDs, and constants match models.json.</summary>
    [Fact]
    [Trait("Parity", "ModelsAndPricingTests.coreModelsExhaustive")]
    public void ModelsEnumsConstantsAndKeysMatchGoldenFixture()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("models.json.gz");
        JsonElement root = doc.RootElement;

        // HistoryRetentionOption (skipping HotkeyOption per Windows spec)
        JsonElement[] retentionEntries = root.GetProperty("historyRetentionOptions").EnumerateArray().ToArray();
        Assert.Equal(HistoryRetentionOptionExtensions.AllCases.Count, retentionEntries.Length);
        for (int i = 0; i < retentionEntries.Length; i++)
        {
            JsonElement entry = retentionEntries[i];
            HistoryRetentionOption option = HistoryRetentionOptionExtensions.AllCases[i];
            Assert.Equal(entry.GetProperty("rawValue").GetString(), option.ToRawValue());
            Assert.Equal(entry.GetProperty("id").GetString(), option.GetId());
            Assert.Equal(entry.GetProperty("displayName").GetString(), option.GetDisplayName());
            Assert.Equal(entry.GetProperty("maxAgeSeconds").GetDouble(), option.GetMaxAgeSeconds(), precision: 9);
            Assert.Equal(entry.GetProperty("summaryDescription").GetString(), option.GetSummaryDescription());
        }

        // AppearancePreference
        JsonElement[] appearanceEntries = root.GetProperty("appearancePreferences").EnumerateArray().ToArray();
        Assert.Equal(AppearancePreferenceExtensions.AllCases.Count, appearanceEntries.Length);
        for (int i = 0; i < appearanceEntries.Length; i++)
        {
            JsonElement entry = appearanceEntries[i];
            AppearancePreference pref = AppearancePreferenceExtensions.AllCases[i];
            Assert.Equal(entry.GetProperty("rawValue").GetString(), pref.ToRawValue());
            Assert.Equal(entry.GetProperty("id").GetString(), pref.GetId());
            Assert.Equal(entry.GetProperty("title").GetString(), pref.GetTitle());
            Assert.Equal(entry.GetProperty("svaramIconName").GetString(), pref.GetSvaramIconName());
        }

        // HubTab
        JsonElement[] tabEntries = root.GetProperty("hubTabs").EnumerateArray().ToArray();
        Assert.Equal(HubTabExtensions.AllCases.Count, tabEntries.Length);
        for (int i = 0; i < tabEntries.Length; i++)
        {
            JsonElement entry = tabEntries[i];
            HubTab tab = HubTabExtensions.AllCases[i];
            Assert.Equal(entry.GetProperty("rawValue").GetString(), tab.ToRawValue());
            Assert.Equal(entry.GetProperty("id").GetString(), tab.GetId());
            Assert.Equal(entry.GetProperty("topBarTitle").GetString(), tab.GetTopBarTitle());
            Assert.Equal(entry.GetProperty("svaramIconName").GetString(), tab.GetSvaramIconName());
        }

        // SetupStepID & SetupStep defaults
        string[] expectedStepIds = root.GetProperty("setupStepIDs").EnumerateArray().Select(e => e.GetString()!).ToArray();
        Assert.Equal(expectedStepIds, SetupStepIDExtensions.AllCases.Select(s => s.ToRawValue()));

        JsonElement[] stepEntries = root.GetProperty("setupSteps").EnumerateArray().ToArray();
        IReadOnlyList<SetupStep> defaultSteps = SetupStep.CreateDefaultSteps();
        Assert.Equal(stepEntries.Length, defaultSteps.Count);
        for (int i = 0; i < stepEntries.Length; i++)
        {
            JsonElement entry = stepEntries[i];
            SetupStep step = defaultSteps[i];
            Assert.Equal(entry.GetProperty("id").GetString(), step.Id.ToRawValue());
            Assert.Equal(entry.GetProperty("title").GetString(), step.Title);
            Assert.Equal(entry.GetProperty("detail").GetString(), step.Detail);
        }

        // PreferencesKeys (19 canonical keys + 16 legacy svara.* migrations)
        JsonElement[] prefEntries = root.GetProperty("preferencesKeys").EnumerateArray().ToArray();
        Assert.Equal(19, prefEntries.Length);
        Dictionary<string, string?> expectedLegacyByCanonical = new(StringComparer.Ordinal);
        foreach (JsonElement entry in prefEntries)
        {
            string name = entry.GetProperty("name").GetString()!;
            string canonical = entry.GetProperty("canonicalKey").GetString()!;
            string? legacy = entry.GetProperty("legacyKey").ValueKind == JsonValueKind.Null
                ? null
                : entry.GetProperty("legacyKey").GetString();
            Assert.True(
                PreferencesKeys.AllCanonicalKeys.TryGetValue(name, out string? actualCanonical),
                $"Missing PreferencesKeys constant for '{name}'.");
            Assert.Equal(canonical, actualCanonical);
            if (legacy is not null)
            {
                expectedLegacyByCanonical[canonical] = legacy;
            }
        }

        Assert.Equal(expectedLegacyByCanonical.Count, PreferencesKeys.LegacyMigrations.Count);
        foreach ((string legacyKey, string canonicalKey) in PreferencesKeys.LegacyMigrations)
        {
            Assert.True(expectedLegacyByCanonical.TryGetValue(canonicalKey, out string? expectedLegacy));
            Assert.Equal(expectedLegacy, legacyKey);
        }

        // GeminiModelInfo
        Assert.Equal(GeminiModelInfo.DefaultModelId, root.GetProperty("defaultModelId").GetString());
        Assert.Equal(GeminiModelInfo.TranscriptionModelId, root.GetProperty("transcriptionModelId").GetString());
        Assert.Equal(GeminiModelInfo.RewritingModelId, root.GetProperty("rewritingModelId").GetString());

        JsonElement[] modelEntries = root.GetProperty("geminiModels").EnumerateArray().ToArray();
        Assert.Equal(GeminiModelInfo.BuiltInModels.Count, modelEntries.Length);
        Assert.Equal("gemini-3.5-flash-lite", GeminiModelInfo.SortedModels[0].ModelId);
        for (int i = 0; i < modelEntries.Length; i++)
        {
            JsonElement entry = modelEntries[i];
            GeminiModelInfo model = GeminiModelInfo.BuiltInModels[i];
            Assert.Equal(entry.GetProperty("modelId").GetString(), model.ModelId);
            Assert.Equal(entry.GetProperty("displayName").GetString(), model.DisplayName);
            Assert.Equal(entry.GetProperty("badge").GetString(), model.Badge);
            Assert.Equal(entry.GetProperty("subtitle").GetString(), model.Subtitle);
            Assert.Equal(entry.GetProperty("isRecommended").GetBoolean(), model.IsRecommended);
        }

        // Pricing & pipeline constants
        JsonElement constants = root.GetProperty("pricingConstants");
        Assert.Equal(GeminiPricingEstimator.CostPerInputToken, constants.GetProperty("costPerInputToken").GetDouble(), 1e-15);
        Assert.Equal(GeminiPricingEstimator.CostPerOutputToken, constants.GetProperty("costPerOutputToken").GetDouble(), 1e-15);
        Assert.Equal(GeminiPricingEstimator.SttCostPerSecond, constants.GetProperty("sttCostPerSecond").GetDouble(), 1e-15);
        Assert.Equal(GeminiPricingEstimator.RewriterCostPerInputToken, constants.GetProperty("rewriterCostPerInputToken").GetDouble(), 1e-15);
        Assert.Equal(GeminiPricingEstimator.RewriterCostPerOutputToken, constants.GetProperty("rewriterCostPerOutputToken").GetDouble(), 1e-15);
        Assert.Equal(GeminiPricingEstimator.AudioTokensPerSecond, constants.GetProperty("audioTokensPerSecond").GetDouble(), 1e-12);
        Assert.Equal(GeminiPricingEstimator.TextCharsPerToken, constants.GetProperty("textCharsPerToken").GetDouble(), 1e-12);
        Assert.Equal(PipelineDefaults.DefaultRequestTimeoutSeconds, constants.GetProperty("defaultRequestTimeoutSeconds").GetDouble(), 1e-12);
        Assert.Equal(PipelineDefaults.DefaultResourceTimeoutSeconds, constants.GetProperty("defaultResourceTimeoutSeconds").GetDouble(), 1e-12);
        Assert.Equal(PipelineDefaults.DefaultMaxOutputTokens, constants.GetProperty("defaultMaxOutputTokens").GetInt32());
        Assert.Equal(PipelineDefaults.TransientRetryDelaySeconds, constants.GetProperty("transientRetryDelaySeconds").GetDouble(), 1e-12);
        Assert.Equal(PipelineDefaults.DefaultStopTailPaddingSeconds, constants.GetProperty("defaultStopTailPaddingSeconds").GetDouble(), 1e-12);
        Assert.Equal(PipelineDefaults.QuitDeferralTimeoutSeconds, constants.GetProperty("quitDeferralTimeoutSeconds").GetDouble(), 1e-12);
        Assert.Equal(PipelineDefaults.FidelityMinimumTranscriptWords, constants.GetProperty("fidelityMinimumTranscriptWords").GetInt32());
        Assert.Equal(PipelineDefaults.FidelityMinimumRetainedRatio, constants.GetProperty("fidelityMinimumRetainedRatio").GetDouble(), 1e-12);
        Assert.Equal(constants.GetProperty("defaultBackendBaseURL").GetString(), PipelineDefaults.DefaultBackendBaseUrl.ToString());

        // Exchange rate defaults & URLs
        Assert.Equal(PipelineDefaults.DefaultUsdToInrRate, root.GetProperty("defaultUsdToInrRate").GetDouble(), 1e-12);
        string[] expectedUrls = root.GetProperty("exchangeRateUrls").EnumerateArray().Select(e => e.GetString()!).ToArray();
        Assert.Equal(expectedUrls, PipelineDefaults.ExchangeRateUrls.Select(u => u.ToString()));

        // UsageCurrency
        JsonElement[] currencyEntries = root.GetProperty("usageCurrencies").EnumerateArray().ToArray();
        Assert.Equal(UsageCurrencyExtensions.AllCases.Count, currencyEntries.Length);
        for (int i = 0; i < currencyEntries.Length; i++)
        {
            JsonElement entry = currencyEntries[i];
            UsageCurrency currency = UsageCurrencyExtensions.AllCases[i];
            Assert.Equal(entry.GetProperty("rawValue").GetString(), currency.ToRawValue());
            Assert.Equal(entry.GetProperty("id").GetString(), currency.GetId());
            Assert.Equal(entry.GetProperty("code").GetString(), currency.GetCode());
            Assert.Equal(entry.GetProperty("symbol").GetString(), currency.GetSymbol());
            Assert.Equal(entry.GetProperty("displayName").GetString(), currency.GetDisplayName());
        }

        Assert.Equal(UsageCurrency.Inr, UsageCurrencyExtensions.DefaultCurrency(new RegionInfo("IN")));
        Assert.Equal(UsageCurrency.Usd, UsageCurrencyExtensions.DefaultCurrency(new RegionInfo("US")));

        // 34 Pricing cases
        JsonElement[] pricingCases = root.GetProperty("geminiPricingCases").EnumerateArray().ToArray();
        Assert.Equal(34, pricingCases.Length);
        foreach (JsonElement item in pricingCases)
        {
            string caseId = item.GetProperty("id").GetString()!;
            int? actualPrompt = item.GetProperty("actualPromptTokens").ValueKind == JsonValueKind.Null
                ? null
                : item.GetProperty("actualPromptTokens").GetInt32();
            int? actualCand = item.GetProperty("actualCandidateTokens").ValueKind == JsonValueKind.Null
                ? null
                : item.GetProperty("actualCandidateTokens").GetInt32();
            double duration = item.GetProperty("audioDurationSeconds").GetDouble();
            int inTok = item.GetProperty("inputTokens").GetInt32();
            int outTok = item.GetProperty("outputTokens").GetInt32();

            int expectedAudioTok = item.GetProperty("expectedAudioTokens").GetInt32();
            double expectedCost = item.GetProperty("expectedCostUSD").GetDouble();
            string expectedUsd = item.GetProperty("expectedFormattedUSD").GetString()!;
            string expectedInr = item.GetProperty("expectedFormattedINR").GetString()!;
            string expectedInr9414 = item.GetProperty("expectedFormattedINR9414").GetString()!;

            int actualAudioTok = GeminiPricingEstimator.EstimateAudioTokens(duration);
            double cost = GeminiPricingEstimator.CalculateCost(
                actualPromptTokens: actualPrompt,
                actualCandidateTokens: actualCand,
                audioDurationSeconds: duration,
                inputTokens: inTok,
                outputTokens: outTok);

            Assert.True(expectedAudioTok == actualAudioTok, $"Case '{caseId}': expected audio tokens {expectedAudioTok}, got {actualAudioTok}.");
            Assert.True(Math.Abs(expectedCost - cost) < 1e-12, $"Case '{caseId}': expected cost {expectedCost}, got {cost}.");
            Assert.Equal(expectedUsd, GeminiPricingEstimator.FormatCost(cost, UsageCurrency.Usd, 86.50));
            Assert.Equal(expectedInr, GeminiPricingEstimator.FormatCost(cost, UsageCurrency.Inr, 86.50));
            Assert.Equal(expectedInr9414, GeminiPricingEstimator.FormatCost(cost, UsageCurrency.Inr, 94.14));
        }

        // 9 Text token estimate cases
        JsonElement[] tokenCases = root.GetProperty("textTokenEstimateCases").EnumerateArray().ToArray();
        Assert.Equal(9, tokenCases.Length);
        foreach (JsonElement item in tokenCases)
        {
            string text = item.GetProperty("text").GetString()!;
            int expectedTokens = item.GetProperty("expectedTokens").GetInt32();
            int expectedWords = item.GetProperty("expectedWordCount").GetInt32();

            Assert.Equal(expectedTokens, GeminiPricingEstimator.EstimateTextTokens(text));
            Assert.Equal(expectedWords, GeminiPricingEstimator.CountWords(text));
        }

        // 5 Usage summary cases
        JsonElement[] summaryCases = root.GetProperty("usageSummaryCases").EnumerateArray().ToArray();
        Assert.Equal(5, summaryCases.Length);
        foreach (JsonElement item in summaryCases)
        {
            UsageSummary summary = new(
                audioDurationSeconds: item.GetProperty("audioDurationSeconds").GetDouble(),
                totalTokens: item.GetProperty("totalTokens").GetInt32(),
                totalWords: item.GetProperty("totalWords").GetInt32(),
                spokenWords: item.GetProperty("spokenWords").GetInt32(),
                estimatedCostUsd: item.GetProperty("estimatedCostUSD").GetDouble(),
                sessionCount: item.GetProperty("sessionCount").GetInt32(),
                polishedCount: item.GetProperty("polishedCount").GetInt32(),
                directCount: item.GetProperty("directCount").GetInt32());

            Assert.Equal(item.GetProperty("expectedWordsPerMinute").GetInt32(), summary.WordsPerMinute);
            Assert.Equal(item.GetProperty("expectedFormattedWPM").GetString(), summary.FormattedWpm);
            Assert.Equal(item.GetProperty("expectedFormattedDuration").GetString(), summary.FormattedDuration);
            Assert.Equal(item.GetProperty("expectedFormattedTokens").GetString(), summary.FormattedTokens);
            Assert.Equal(item.GetProperty("expectedFormattedUSD").GetString(), summary.FormattedCost(UsageCurrency.Usd, 86.50));
            Assert.Equal(item.GetProperty("expectedFormattedINR").GetString(), summary.FormattedCost(UsageCurrency.Inr, 86.50));
        }
    }

    /// <summary>Ports Swift Gemini 3.5 Flash-Lite pricing formula, audio tokens, speech dynamics, and benchmarks tests.</summary>
    [Fact]
    [Trait("Parity", "ModelsAndPricingTests.geminiPricingAndDynamics")]
    public void GeminiPricingFormulaAudioTokensAndBenchmarksMatchMacOS()
    {
        Assert.True(Math.Abs(GeminiPricingEstimator.CostPerInputToken - (0.30 / 1_000_000.0)) < 1e-12);
        Assert.True(Math.Abs(GeminiPricingEstimator.CostPerOutputToken - (2.50 / 1_000_000.0)) < 1e-12);
        Assert.Equal(1920, GeminiPricingEstimator.EstimateAudioTokens(60));
        Assert.Equal(2880, GeminiPricingEstimator.EstimateAudioTokens(90));

        double cost60s = GeminiPricingEstimator.CalculateCost(audioDurationSeconds: 60.0, inputTokens: 100, outputTokens: 150);
        Assert.True(Math.Abs(cost60s - 0.000981) < 0.000001);

        double cost90s = GeminiPricingEstimator.CalculateCost(audioDurationSeconds: 90.0, inputTokens: 120, outputTokens: 270);
        Assert.True(Math.Abs(cost90s - 0.001575) < 0.000001);

        double actualCost = GeminiPricingEstimator.CalculateCost(
            actualPromptTokens: 3012,
            actualCandidateTokens: 265,
            audioDurationSeconds: 90.0,
            inputTokens: 0,
            outputTokens: 0);
        double expectedActual = (3012.0 * 0.0000003) + (265.0 * 0.0000025);
        Assert.True(Math.Abs(actualCost - expectedActual) < 1e-9);

        (double Duration, int Words)[] profiles =
        [
            (60.0, 220),
            (60.0, 140),
            (60.0, 50),
            (60.0, 15),
        ];
        double[] costs = profiles.Select(p =>
            GeminiPricingEstimator.CalculateCost(
                audioDurationSeconds: p.Duration,
                inputTokens: 100,
                outputTokens: Math.Max(1, (int)Math.Round(p.Words * 1.3, MidpointRounding.AwayFromZero))))
            .ToArray();

        Assert.True(costs[0] > costs[1]);
        Assert.True(costs[1] > costs[2]);
        Assert.True(costs[2] > costs[3]);

        double rapidInr = costs[0] * 86.50;
        double slowInr = costs[2] * 86.50;
        Assert.InRange(rapidInr, 0.10, 0.13);
        Assert.InRange(slowInr, 0.05, 0.08);

        double paise10s = GeminiPricingEstimator.CalculateCost(audioDurationSeconds: 10, inputTokens: 120, outputTokens: 33) * 94.14 * 100.0;
        double paise30s = GeminiPricingEstimator.CalculateCost(audioDurationSeconds: 30, inputTokens: 120, outputTokens: 98) * 94.14 * 100.0;
        double paise60s = GeminiPricingEstimator.CalculateCost(audioDurationSeconds: 60, inputTokens: 120, outputTokens: 195) * 94.14 * 100.0;
        Assert.InRange(paise10s, 1.5, 3.0);
        Assert.InRange(paise30s, 4.5, 6.5);
        Assert.InRange(paise60s, 9.0, 12.0);
    }

    /// <summary>Ports Swift DictationRecord WPM, token formatting, INR/USD formatting, and UsageSummary assertions.</summary>
    [Fact]
    [Trait("Parity", "ModelsAndPricingTests.usageMetricsWpmAndRecordFormatting")]
    public void DictationRecordMetricsAndFormattingMatchMacOS()
    {
        FakeTimeProvider fakeTime = new(new DateTimeOffset(2026, 11, 30, 14, 30, 0, TimeSpan.Zero));
        string transcript210 = string.Join(" ", Enumerable.Repeat("word", 210));

        DictationRecord rec90 = DictationRecord.Create(
            durationSeconds: 90.0,
            activeMode: OutputMode.StructuredPrompt,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Cursor",
            originalTranscript: transcript210,
            structuredOutput: "Structured output",
            latencyMs: 220,
            promptTokens: 3000,
            candidateTokens: 273,
            estimatedCostUsd: 0.0015825,
            timeProvider: fakeTime);

        Assert.Equal(3273, rec90.TotalTokens);
        Assert.Equal("3.3k tok", rec90.FormattedTokens);
        Assert.Equal("₹0.14", rec90.FormattedCost(UsageCurrency.Inr, 86.50));
        Assert.Equal("$0.002", rec90.FormattedCost(UsageCurrency.Usd, 86.50));
        Assert.Equal("02:30 PM | 01:30", rec90.FormatTimeAndDuration(TimeZoneInfo.Utc));
        Assert.Equal("Mon, Nov 30, 2026", rec90.FormatDaySectionHeader(TimeZoneInfo.Utc));

        DictationRecord wpmRec = DictationRecord.Create(
            durationSeconds: 30.0,
            activeMode: OutputMode.ShortForm,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Slack",
            originalTranscript: "one two three four five six seven eight nine ten",
            structuredOutput: "One two.",
            latencyMs: 250,
            timeProvider: fakeTime);

        Assert.Equal(20, wpmRec.WordsPerMinute);
        Assert.Equal(10, wpmRec.SpokenWordCount);
        Assert.Equal(2, wpmRec.WordCount);
        Assert.Equal("One two.", wpmRec.DisplayedText);

        DictationRecord showingOriginal = wpmRec with { IsShowingOriginal = true };
        Assert.Equal("one two three four five six seven eight nine ten", showingOriginal.DisplayedText);

        // Typed text with 0s duration omits "| mm:ss" and uses fallback calculations when cost/tokens omitted
        DictationRecord typedRec = DictationRecord.Create(
            durationSeconds: 0.0,
            activeMode: OutputMode.Polish,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "Cursor",
            targetBundleId: "com.anysphere.cursor",
            originalTranscript: "",
            structuredOutput: "Hello world",
            latencyMs: 180,
            timestamp: AppleReferenceEpoch);

        Assert.Equal("Hello world", typedRec.OriginalTranscript);
        Assert.Equal("12:00 AM", typedRec.FormatTimeAndDuration(TimeZoneInfo.Utc));
        Assert.Equal(0, typedRec.WordsPerMinute);
        Assert.Equal(120 + 3, typedRec.TotalTokens);
        Assert.Equal("123 tok", typedRec.FormattedTokens);
        Assert.True(typedRec.EffectiveCostUsd > 0);
        Assert.Equal("Code / IDE", typedRec.TargetAppContext.Category);

        DictationRecord emptyCtxRec = DictationRecord.Create(
            durationSeconds: 1.0,
            activeMode: OutputMode.Direct,
            modelId: GeminiModelInfo.DefaultModelId,
            targetAppName: "",
            originalTranscript: "hi",
            structuredOutput: "hi",
            latencyMs: 100,
            timeProvider: fakeTime);
        Assert.Equal(ActiveAppContext.Empty, emptyCtxRec.TargetAppContext);

        // Million-token formatting branch
        DictationRecord hugeRec = DictationRecord.Create(
            durationSeconds: 10.0,
            activeMode: OutputMode.Direct,
            modelId: GeminiModelInfo.DefaultModelId,
            targetAppName: "Notes",
            originalTranscript: "word",
            structuredOutput: "word",
            latencyMs: 100,
            promptTokens: 1_200_000,
            candidateTokens: 50_000,
            timeProvider: fakeTime);
        Assert.Equal("1.2M tok", hugeRec.FormattedTokens);

        // UsageSummary defaults & word formatting tiers
        UsageSummary implicitSpoken = new(audioDurationSeconds: 60.0, totalTokens: 1500, totalWords: 1234);
        Assert.Equal(1234, implicitSpoken.SpokenWords);
        Assert.Equal("1,234 words", implicitSpoken.FormattedWords);
        Assert.Equal("1,234 words", implicitSpoken.PreciseWordsFormatted);
        Assert.Equal("1234 WPM", implicitSpoken.FormattedWpm);

        UsageSummary tenKWords = new(totalWords: 10_500);
        Assert.Equal("10.5k words", tenKWords.FormattedWords);

        UsageSummary millionWords = new(totalWords: 2_500_000);
        Assert.Equal("2.5M words", millionWords.FormattedWords);
    }

    /// <summary>Verifies PillIndicatorState equality, kinds, messages, and PillIndicatorState != ListeningLocked.</summary>
    [Fact]
    [Trait("Parity", "ModelsAndPricingTests.coreModelsExhaustive")]
    public void PillIndicatorStateBehavesLikeSwiftEnum()
    {
        Assert.NotEqual(PillIndicatorState.Resting, PillIndicatorState.ListeningLocked);
        Assert.NotEqual(PillIndicatorState.ListeningPtt, PillIndicatorState.ListeningLocked);
        Assert.Equal(PillIndicatorState.Processing("Polishing"), PillIndicatorState.Processing("Polishing"));
        Assert.NotEqual(PillIndicatorState.Processing("A"), PillIndicatorState.Processing("B"));
        Assert.NotEqual(PillIndicatorState.Completed("Done"), PillIndicatorState.Error("Done"));

        Assert.True(PillIndicatorState.Resting.IsResting);
        Assert.True(PillIndicatorState.ListeningPtt.IsListening);
        Assert.True(PillIndicatorState.ListeningLocked.IsListening);
        Assert.True(PillIndicatorState.Processing("x").IsProcessing);
        Assert.True(PillIndicatorState.Completed("x").IsCompleted);
        Assert.True(PillIndicatorState.Error("x").IsError);
    }

    /// <summary>Verifies GeminiUsageMetadata token math and missing-field decoding.</summary>
    [Fact]
    public void GeminiUsageMetadataHandlesMissingFieldsAndThinkingTokens()
    {
        GeminiUsageMetadata meta = new(promptTokenCount: 100, candidatesTokenCount: 40, totalTokenCount: 160, thoughtsTokenCount: 20);
        Assert.Equal(60, meta.BillableOutputTokenCount);

        const string partialJson = """{"promptTokenCount":120,"candidatesTokenCount":35}""";
        GeminiUsageMetadata? decoded = JsonSerializer.Deserialize(partialJson, SvaramJsonContext.Default.GeminiUsageMetadata);
        Assert.NotNull(decoded);
        Assert.Equal(120, decoded.PromptTokenCount);
        Assert.Equal(35, decoded.CandidatesTokenCount);
        Assert.Equal(155, decoded.TotalTokenCount);
        Assert.Equal(0, decoded.ThoughtsTokenCount);
        Assert.Equal(35, decoded.BillableOutputTokenCount);
    }

    /// <summary>Verifies DictationTarget and StudioDraftEditor UTF-16 insertion rules including Unicode.</summary>
    [Fact]
    public void StudioDraftEditorAndDictationTargetHandleSelectionsAndUnicode()
    {
        Assert.Equal("external", DictationTarget.External.ToRawValue());
        Assert.Equal("studio", DictationTarget.Studio.ToRawValue());

        // Empty draft, null selection
        Assert.Equal(("hello", 5), StudioDraftEditor.Insert("  hello\n", string.Empty, null));

        // Append as new paragraph when selection is null or out of range
        Assert.Equal(("First.\n\nSecond.", 15), StudioDraftEditor.Insert("Second.", "First.  ", null));
        Assert.Equal(("First.\n\nSecond.", 15), StudioDraftEditor.Insert("Second.", "First.", (-1, 0)));
        Assert.Equal(("First.\n\nSecond.", 15), StudioDraftEditor.Insert("Second.", "First.", (10, 5)));

        // Insert between words adds separating spaces; before punctuation omits trailing space
        Assert.Equal(("Hello world!", 11), StudioDraftEditor.Insert("world", "Hello!", (5, 0)));
        Assert.Equal(("Hello kind world", 11), StudioDraftEditor.Insert("kind", "Helloworld", (5, 0)));

        // Unicode UTF-16 offset (🚀 is 2 UTF-16 code units)
        string draftWithEmoji = "🚀test";
        (string updated, int cursor) = StudioDraftEditor.Insert("नमस्ते", draftWithEmoji, (2, 0));
        Assert.Equal("🚀 नमस्ते test", updated);
        Assert.Equal(2 + 1 + "नमस्ते".Length + 1, cursor);
    }

    /// <summary>Verifies invalid raw values are rejected by all model enum TryParseRawValue methods.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("नमस्ते")]
    public void EnumParsersRejectUnknownValues(string raw)
    {
        Assert.False(AppearancePreferenceExtensions.TryParseRawValue(raw, out _));
        Assert.False(SetupStepIDExtensions.TryParseRawValue(raw, out _));
        Assert.False(HubTabExtensions.TryParseRawValue(raw, out _));
        Assert.False(HistoryRetentionOptionExtensions.TryParseRawValue(raw, out _));
        Assert.False(DictationTargetExtensions.TryParseRawValue(raw, out _));
        Assert.False(UsageCurrencyExtensions.TryParseRawValue(raw, out _));
    }

    /// <summary>Verifies DictationRecord equality, WithVariant, partial tokens, UsageEvent.Create, GeminiModelInfo.Id, and out-of-range enum guards.</summary>
    [Fact]
    public void RecordEqualityWithVariantUsageEventCreateAndEnumGuardsBehaveCorrectly()
    {
        FakeTimeProvider fakeTime = new(new DateTimeOffset(2026, 11, 30, 9, 15, 0, TimeSpan.Zero));
        UsageEvent createdEvent = UsageEvent.Create(
            fakeTime,
            audioDurationSeconds: 15.0,
            inputTokens: 100,
            outputTokens: 45,
            wordCount: 30,
            isPolished: true,
            modelRewriter: GeminiModelInfo.RewritingModelId,
            estimatedCostUsd: 0.0005);
        Assert.Equal(fakeTime.GetUtcNow(), createdEvent.Timestamp);
        Assert.Equal(30, createdEvent.WordCount);

        Assert.Throws<ArgumentNullException>(() => UsageEvent.Create(null!));

        DictationRecord baseRec = DictationRecord.Create(
            durationSeconds: 10.0,
            activeMode: OutputMode.Polish,
            modelId: GeminiModelInfo.DefaultModelId,
            targetAppName: "",
            targetBundleId: "com.apple.mail",
            originalTranscript: "hello",
            structuredOutput: "Hello.",
            latencyMs: 120,
            promptTokens: 500,
            candidateTokens: null,
            estimatedCostUsd: 0.0,
            stageTimings: new Dictionary<string, int>(StringComparer.Ordinal) { ["model"] = 80 },
            timeProvider: fakeTime);

        Assert.Equal("Email", baseRec.TargetAppContext.Category);
        Assert.True(baseRec.EffectiveCostUsd > 0);
        Assert.Equal(120 + 320 + 1, baseRec.TotalTokens);
        Assert.False(string.IsNullOrEmpty(baseRec.FormattedTimeAndDuration));
        Assert.False(string.IsNullOrEmpty(baseRec.DaySectionHeader));

        DictationRecord updatedRec = baseRec.WithVariant(OutputMode.Formal, "Dear Sir, Hello.");
        Assert.NotEqual(baseRec, updatedRec);
        Assert.Equal("Dear Sir, Hello.", updatedRec.Variants["formal"]);
        Assert.False(baseRec.Equals(null));
        Assert.True(baseRec.Equals(baseRec));
        Assert.NotEqual(baseRec.GetHashCode(), updatedRec.GetHashCode());

        DictationRecord diffStageNull = baseRec with { StageTimings = null };
        DictationRecord diffStageKey = baseRec with { StageTimings = new Dictionary<string, int>(StringComparer.Ordinal) { ["total"] = 80 } };
        DictationRecord diffStageVal = baseRec with { StageTimings = new Dictionary<string, int>(StringComparer.Ordinal) { ["model"] = 90 } };
        Assert.NotEqual(baseRec, diffStageNull);
        Assert.NotEqual(diffStageNull, baseRec);
        Assert.NotEqual(baseRec, diffStageKey);
        Assert.NotEqual(baseRec, diffStageVal);
        Assert.NotEqual(diffStageNull.GetHashCode(), baseRec.GetHashCode());

        DictationRecord sameClone = baseRec with { };
        Assert.Equal(baseRec, sameClone);
        Assert.Equal(baseRec.GetHashCode(), sameClone.GetHashCode());

        // Fallback when variants does not contain activeMode
        DictationRecord missingVariant = new(
            id: baseRec.Id,
            timestamp: baseRec.Timestamp,
            durationSeconds: 10.0,
            activeMode: OutputMode.Formal,
            modelId: GeminiModelInfo.DefaultModelId,
            targetAppName: "Notes",
            actionTag: null,
            targetBundleId: "",
            targetAppCategory: "",
            windowTitle: "",
            documentName: "",
            originalTranscript: "raw fallback",
            variants: new Dictionary<string, string>(StringComparer.Ordinal),
            isShowingOriginal: false,
            latencyMs: 10);
        Assert.Equal("raw fallback", missingVariant.DisplayedText);

        Assert.Equal(GeminiModelInfo.DefaultModelId, GeminiModelInfo.BuiltInModels[0].Id);
        UsageSummary s = new(estimatedCostUsd: 1.0);
        Assert.Equal("$1.00", s.FormattedCost());
        _ = UsageCurrencyExtensions.IsDeviceInIndia();

        // Invalid enum values throw ArgumentOutOfRangeException across extension methods
        OutputMode badMode = (OutputMode)999;
        Assert.Throws<ArgumentOutOfRangeException>(() => badMode.ToRawValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => badMode.GetTitle());
        Assert.Throws<ArgumentOutOfRangeException>(() => badMode.GetShortLabel());
        Assert.Throws<ArgumentOutOfRangeException>(() => badMode.GetIconName());
        Assert.Throws<ArgumentOutOfRangeException>(() => badMode.GetSvaramIconName());
        Assert.Throws<ArgumentOutOfRangeException>(() => badMode.GetPickerDescription());
        Assert.Throws<ArgumentOutOfRangeException>(() => badMode.GetSummary());
        Assert.Throws<ArgumentOutOfRangeException>(() => badMode.GetProcessingStatusText());
        Assert.Throws<ArgumentOutOfRangeException>(() => badMode.GetCompletedStatusText());
        Assert.Throws<ArgumentOutOfRangeException>(() => badMode.GetCopiedStatusText());
        Assert.Throws<ArgumentOutOfRangeException>(() => badMode.GetDefaultSystemInstruction());
        Assert.Throws<ArgumentOutOfRangeException>(() => ModeStylePreset.PresetsFor(badMode));

        PromptStructurePreset badPreset = (PromptStructurePreset)999;
        Assert.Throws<ArgumentOutOfRangeException>(() => badPreset.ToRawValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => badPreset.GetTitle());
        Assert.Throws<ArgumentOutOfRangeException>(() => badPreset.GetBadge());
        Assert.Throws<ArgumentOutOfRangeException>(() => badPreset.GetSubtitle());
        Assert.Throws<ArgumentOutOfRangeException>(() => badPreset.GetPreviewExample());
        Assert.Throws<ArgumentOutOfRangeException>(() => badPreset.GetSystemInstruction());

        HotkeyOption badHotkey = (HotkeyOption)999;
        Assert.Throws<ArgumentOutOfRangeException>(() => badHotkey.ToRawValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => badHotkey.GetDisplayName());
        Assert.Throws<ArgumentOutOfRangeException>(() => badHotkey.GetPillBadge());

        AppearancePreference badAppearance = (AppearancePreference)999;
        Assert.Throws<ArgumentOutOfRangeException>(() => badAppearance.ToRawValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => badAppearance.GetTitle());
        Assert.Throws<ArgumentOutOfRangeException>(() => badAppearance.GetSvaramIconName());

        SetupStepID badStep = (SetupStepID)999;
        Assert.Throws<ArgumentOutOfRangeException>(() => badStep.ToRawValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => badStep.GetTitle());
        Assert.Throws<ArgumentOutOfRangeException>(() => badStep.GetDetail());

        HubTab badTab = (HubTab)999;
        Assert.Throws<ArgumentOutOfRangeException>(() => badTab.ToRawValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => badTab.GetSvaramIconName());

        HistoryRetentionOption badRetention = (HistoryRetentionOption)999;
        Assert.Throws<ArgumentOutOfRangeException>(() => badRetention.ToRawValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => badRetention.GetDisplayName());
        Assert.Throws<ArgumentOutOfRangeException>(() => badRetention.GetMaxAgeSeconds());
        Assert.Throws<ArgumentOutOfRangeException>(() => badRetention.GetSummaryDescription());

        DictationTarget badTarget = (DictationTarget)999;
        Assert.Throws<ArgumentOutOfRangeException>(() => badTarget.ToRawValue());

        UsageCurrency badCurrency = (UsageCurrency)999;
        Assert.Throws<ArgumentOutOfRangeException>(() => badCurrency.ToRawValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => badCurrency.GetSymbol());
        Assert.Throws<ArgumentOutOfRangeException>(() => badCurrency.GetDisplayName());
    }

    /// <summary>Property test verifying GeminiPricingEstimator never throws and preserves non-negativity.</summary>
    [Property(MaxTest = 1000)]
    public void PricingEstimatorPropertyNeverThrowsAndIsNonNegative(double duration, int inTok, int outTok, string? text)
    {
        int audioTok = GeminiPricingEstimator.EstimateAudioTokens(duration);
        Assert.True(audioTok >= 0);

        int safeIn = inTok < 0 ? 0 : Math.Min(inTok, 10_000_000);
        int safeOut = outTok < 0 ? 0 : Math.Min(outTok, 10_000_000);
        double safeDuration = double.IsFinite(duration) && duration >= 0 ? Math.Min(duration, 100_000) : 0;

        double cost = GeminiPricingEstimator.CalculateCost(
            audioDurationSeconds: safeDuration,
            inputTokens: safeIn,
            outputTokens: safeOut);
        Assert.True(cost >= 0 && double.IsFinite(cost));

        string formattedUsd = GeminiPricingEstimator.FormatCost(cost, UsageCurrency.Usd, 86.50);
        string formattedInr = GeminiPricingEstimator.FormatCost(cost, UsageCurrency.Inr, 86.50);
        Assert.StartsWith("$", formattedUsd, StringComparison.Ordinal);
        Assert.StartsWith("₹", formattedInr, StringComparison.Ordinal);

        string safeText = text ?? string.Empty;
        int tokens = GeminiPricingEstimator.EstimateTextTokens(safeText);
        int words = GeminiPricingEstimator.CountWords(safeText);
        Assert.True(tokens >= 0);
        Assert.True(words >= 0);
        Assert.Equal(string.IsNullOrWhiteSpace(safeText), tokens == 0);
        Assert.Equal(string.IsNullOrWhiteSpace(safeText), words == 0);
        Assert.Equal(tokens, GeminiPricingEstimator.EstimateTextTokens(safeText));
        Assert.Equal(words, GeminiPricingEstimator.CountWords(safeText));
    }

    /// <summary>Property test verifying StudioDraftEditor.Insert never throws and keeps cursor in bounds.</summary>
    [Property(MaxTest = 1000)]
    public void StudioDraftEditorPropertyNeverThrowsAndKeepsCursorInBounds(string? text, string? draft, int loc, int len)
    {
        string safeText = text ?? string.Empty;
        string safeDraft = draft ?? string.Empty;

        (string resultDraft, int cursor) = StudioDraftEditor.Insert(safeText, safeDraft, (loc, len));
        (string resultDraft2, int cursor2) = StudioDraftEditor.Insert(safeText, safeDraft, (loc, len));

        Assert.Equal(resultDraft, resultDraft2);
        Assert.Equal(cursor, cursor2);
        Assert.InRange(cursor, 0, resultDraft.Length);
    }
}
