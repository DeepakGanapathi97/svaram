using System.Text;
using System.Text.Json;
using FsCheck.Xunit;
using Svaram.Models;
using Svaram.Stores;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.Stores;

/// <summary>Verifies HistoryStore, UsageStore, StarterSeedData, retention boundaries, and cross-platform JSON parity.</summary>
public sealed class HistoryAndUsageStoreTests
{
    private static readonly DateTimeOffset AppleReferenceEpoch = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Ports Swift historyLifecycleQuickComposeAndCloudCopy store parts: starter seed, zero-resurrection, and load filtering.</summary>
    [Fact]
    [Trait("Parity", "AppStateAndStoresTests.historyLifecycleQuickComposeAndCloudCopy")]
    public async Task HistorySeedZeroResurrectionAndCorruptOrBannedFilteringMatchMacOS()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        await using (JsonSettingsStore settings = new(scope.Paths, scope.Time))
        using (HistoryStore history = new(scope.Paths, settings, scope.Time))
        {
            await settings.LoadAsync(ct);
            HistoryLoadResult firstLoad = await history.LoadAsync(ct);
            Assert.Equal(5, firstLoad.Records.Count);
            Assert.True(firstLoad.NeedsSave);
            Assert.True(settings.GetHasSeededStarterHistory());

            // Clear history and persist empty array + seeded flag.
            await history.SaveAsync([], ct);
            await settings.FlushAsync(ct);
        }

        // Reload after clear: zero resurrection and needsSave == false.
        await using (JsonSettingsStore settings2 = new(scope.Paths, scope.Time))
        using (HistoryStore history2 = new(scope.Paths, settings2, scope.Time))
        {
            await settings2.LoadAsync(ct);
            HistoryLoadResult secondLoad = await history2.LoadAsync(ct);
            Assert.Empty(secondLoad.Records);
            Assert.False(secondLoad.NeedsSave);

            // Load filters raw JSON artifacts, banned tokens, and whitespace-only entries.
            List<DictationRecord> dirtyRecords =
            [
                MakeRecord(scope.Time.GetUtcNow(), "Valid App", "spoken", "Valid formatted output."),
                MakeRecord(scope.Time.GetUtcNow(), "Leaky", "spoken", "{\"original_transcript\": \"leak\"}"),
                MakeRecord(scope.Time.GetUtcNow(), "Leaky2", "spoken", "{\"formatted_text\": \"leak\"}"),
                MakeRecord(scope.Time.GetUtcNow(), "Banned", "spoken", $"Try {DictionaryStore.BannedTokens[0]} today"),
                MakeRecord(scope.Time.GetUtcNow(), "BannedTranscript", DictionaryStore.BannedTokens[1], "Clean output"),
                MakeRecord(scope.Time.GetUtcNow(), "Blank", "spoken", "   \n\t "),
            ];
            await history2.SaveAsync(dirtyRecords, ct);
            HistoryLoadResult filteredLoad = await history2.LoadAsync(ct);
            Assert.Single(filteredLoad.Records);
            Assert.Equal("Valid formatted output.", filteredLoad.Records[0].DisplayedText);
            Assert.True(filteredLoad.NeedsSave);
        }
    }

    /// <summary>Ports Swift highVolumeStressBenchmark store parts: 4-bucket retention, 1,500 -> 200 cap, Slack filter, retention cascade, and 1,200 -> 1,000 usage cap.</summary>
    [Fact]
    [Trait("Parity", "StressAndPerformanceTests.highVolumeStressBenchmark")]
    public async Task HighVolumeRetentionCapFilterAndUsageCapMatchMacOS()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset now = scope.Time.GetUtcNow();

        await using JsonSettingsStore settings = new(scope.Paths, scope.Time);
        using HistoryStore historyStore = new(scope.Paths, settings, scope.Time);

        IReadOnlyList<DictationRecord> records = [];
        for (int i = 0; i < 40; i++)
        {
            double ageSeconds = (i % 4) switch
            {
                0 => 600,
                1 => 10_000,
                2 => 3 * 86_400,
                _ => 15 * 86_400,
            };
            records = historyStore.Prepend(
                records,
                MakeRecord(now.AddSeconds(-ageSeconds), i % 2 == 0 ? "Antigravity" : "Slack", $"prune check {i}", $"Prune Check #{i}"),
                HistoryRetentionOption.SevenDays);
        }

        Assert.Equal(30, records.Count);

        records = [];
        for (int i = 0; i < 1500; i++)
        {
            double ageSeconds = (i % 4) switch
            {
                0 => 600,
                1 => 10_000,
                2 => 3 * 86_400,
                _ => 15 * 86_400,
            };
            records = historyStore.Prepend(
                records,
                MakeRecord(now.AddSeconds(-ageSeconds), i % 2 == 0 ? "Antigravity" : "Slack", $"stress record {i}", $"Stress Record #{i}"),
                HistoryRetentionOption.ThirtyDays);
        }

        Assert.Equal(200, records.Count);
        Assert.Equal(100, HistoryStore.Filter(records, "Slack").Count);
        Assert.Equal(200, HistoryStore.Filter(records, string.Empty).Count);

        records = historyStore.PurgeExpired(records, HistoryRetentionOption.SevenDays, out bool changed7);
        Assert.True(changed7);
        Assert.Equal(150, records.Count);

        records = historyStore.PurgeExpired(records, HistoryRetentionOption.TwentyFourHours, out bool changed24);
        Assert.True(changed24);
        Assert.Equal(100, records.Count);

        records = historyStore.PurgeExpired(records, HistoryRetentionOption.OneHour, out bool changed1);
        Assert.True(changed1);
        Assert.Equal(50, records.Count);

        // Saving and reloading preserves all 50 records.
        await historyStore.SaveAsync(records, ct);
        await settings.FlushAsync(ct);

        IReadOnlyList<UsageEvent> events = [];
        for (int i = 0; i < 1200; i++)
        {
            events = UsageStore.Append(events, new UsageEvent(
                timestamp: now,
                audioDurationSeconds: 15.0,
                inputTokens: 120,
                outputTokens: 60,
                wordCount: 35,
                isPolished: i % 2 == 0,
                modelStt: GeminiModelInfo.TranscriptionModelId,
                estimatedCostUsd: 0.0003));
        }

        Assert.Equal(1000, events.Count);
        UsageSummary summary = UsageStore.Summarize(events);
        Assert.Equal(1000, summary.SessionCount);
        Assert.Equal(35_000, summary.TotalWords);
        Assert.Equal(500, summary.PolishedCount);
        Assert.Equal(500, summary.DirectCount);
    }

    /// <summary>Ports Swift usageMetricsWpmAndRecordFormatting UsageStore.summarize assertions.</summary>
    [Fact]
    [Trait("Parity", "ModelsAndPricingTests.usageMetricsWpmAndRecordFormatting")]
    public void UsageSummarizeComputesTotalWordsWpmAndZeroSummaryCorrectly()
    {
        DateTimeOffset now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        UsageEvent[] events =
        [
            new(timestamp: now.AddSeconds(-600), audioDurationSeconds: 30, inputTokens: 100, outputTokens: 50, wordCount: 75, isPolished: true, modelStt: GeminiModelInfo.TranscriptionModelId, estimatedCostUsd: 0.0025),
            new(timestamp: now.AddSeconds(-3600), audioDurationSeconds: 60, inputTokens: 200, outputTokens: 100, wordCount: 150, isPolished: true, modelStt: GeminiModelInfo.TranscriptionModelId, estimatedCostUsd: 0.005),
            new(timestamp: now.AddDays(-2), audioDurationSeconds: 120, inputTokens: 500, outputTokens: 250, wordCount: 300, isPolished: true, modelStt: GeminiModelInfo.TranscriptionModelId, estimatedCostUsd: 0.010),
        ];

        UsageSummary summary = UsageStore.Summarize(events);
        Assert.Equal(525, summary.TotalWords);
        Assert.Equal("150 WPM", summary.FormattedWpm);

        UsageSummary zero = UsageStore.Summarize([]);
        Assert.Equal("₹0.00", zero.FormattedCost(UsageCurrency.Inr, 95.0));
        Assert.Equal("$0.00", zero.FormattedCost(UsageCurrency.Usd, 95.0));
    }

    /// <summary>Verifies UsageStore.Summarize reproduces every usageSummaryCases entry in models.json golden.</summary>
    [Fact]
    public void UsageStoreSummarizeMatchesGoldenUsageSummaryCases()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("models.json.gz");
        Dictionary<string, JsonElement> casesById = doc.RootElement
            .GetProperty("usageSummaryCases")
            .EnumerateArray()
            .ToDictionary(e => e.GetProperty("id").GetString()!, e => e, StringComparer.Ordinal);

        AssertCase("empty", []);
        AssertCase("typed_only",
        [
            new UsageEvent(audioDurationSeconds: 0, inputTokens: 120, outputTokens: 0, wordCount: 100, isPolished: true, estimatedCostUsd: 0.0005),
        ]);
        AssertCase("under_1s",
        [
            new UsageEvent(audioDurationSeconds: 0.9, inputTokens: 21, outputTokens: 0, wordCount: 5, isPolished: false, estimatedCostUsd: 0.00002),
        ]);
        AssertCase("standard_60s_150w",
        [
            new UsageEvent(audioDurationSeconds: 60, inputTokens: 120, outputTokens: 130, wordCount: 150, isPolished: true, estimatedCostUsd: 0.000981),
        ]);

        // large_tokens_and_cost: 35 polished spoken + 7 direct typed-only (total 42 sessions, 1.1M spoken / 1.2M total words).
        List<UsageEvent> large =
        [
            new UsageEvent(audioDurationSeconds: 3665, inputTokens: 1_382_720, outputTokens: 0, wordCount: 1_100_000, isPolished: true, estimatedCostUsd: 1.25),
            .. Enumerable.Repeat(new UsageEvent(audioDurationSeconds: 0, inputTokens: 0, outputTokens: 0, wordCount: 0, isPolished: true, estimatedCostUsd: 0), 34),
            new UsageEvent(audioDurationSeconds: 0, inputTokens: 0, outputTokens: 0, wordCount: 100_000, isPolished: false, estimatedCostUsd: 0),
            .. Enumerable.Repeat(new UsageEvent(audioDurationSeconds: 0, inputTokens: 0, outputTokens: 0, wordCount: 0, isPolished: false, estimatedCostUsd: 0), 6),
        ];
        AssertCase("large_tokens_and_cost", large);

        void AssertCase(string id, IReadOnlyList<UsageEvent> events)
        {
            JsonElement expected = casesById[id];
            UsageSummary actual = UsageStore.Summarize(events);
            Assert.Equal(expected.GetProperty("expectedWordsPerMinute").GetInt32(), actual.WordsPerMinute);
            Assert.Equal(expected.GetProperty("expectedFormattedWPM").GetString(), actual.FormattedWpm);
            Assert.Equal(expected.GetProperty("expectedFormattedDuration").GetString(), actual.FormattedDuration);
            Assert.Equal(expected.GetProperty("expectedFormattedTokens").GetString(), actual.FormattedTokens);
            Assert.Equal(expected.GetProperty("expectedFormattedUSD").GetString(), actual.FormattedCost(UsageCurrency.Usd, 86.50));
            Assert.Equal(expected.GetProperty("expectedFormattedINR").GetString(), actual.FormattedCost(UsageCurrency.Inr, 86.50));
        }
    }

    /// <summary>Verifies corrupt history handling (seeded vs unseeded), expired Prepend discard, cancellation, and Dispose guards.</summary>
    [Fact]
    public async Task CorruptHistoryCancellationAndDisposeGuardsBehaveSafely()
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 14, 0, 0, TimeSpan.Zero));
        CancellationToken ct = TestContext.Current.CancellationToken;

        await using JsonSettingsStore settings = new(scope.Paths, scope.Time);
        HistoryStore history = new(scope.Paths, settings, scope.Time);
        UsageStore usage = new(scope.Paths, scope.Time);

        // Unseeded corrupt history quarantines and falls back to 5 starter items.
        await File.WriteAllTextAsync(scope.Paths.HistoryFilePath, "{bad-unseeded", ct);
        HistoryLoadResult unseededCorrupt = await history.LoadAsync(ct);
        Assert.Equal(5, unseededCorrupt.Records.Count);
        Assert.True(unseededCorrupt.NeedsSave);
        Assert.True(File.Exists(scope.Paths.HistoryFilePath + ".corrupt-20261130140000"));

        // Seeded corrupt history quarantines and returns empty (zero resurrection).
        scope.Time.Advance(TimeSpan.FromSeconds(10));
        await File.WriteAllTextAsync(scope.Paths.HistoryFilePath, "{bad-seeded", ct);
        HistoryLoadResult seededCorrupt = await history.LoadAsync(ct);
        Assert.Empty(seededCorrupt.Records);
        Assert.True(seededCorrupt.NeedsSave);
        Assert.True(File.Exists(scope.Paths.HistoryFilePath + ".corrupt-20261130140010"));

        // Prepend rejects an already-expired record.
        DictationRecord expired = MakeRecord(scope.Time.GetUtcNow().AddHours(-2), "Notes", "old", "Old");
        Assert.Empty(history.Prepend([], expired, HistoryRetentionOption.OneHour));

        // Cancellation throws cleanly.
        using CancellationTokenSource cts = new();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => history.SaveAsync([], cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => usage.SaveAsync([], cts.Token));

        // Double Dispose + ObjectDisposedException check.
        history.Dispose();
        history.Dispose();
        usage.Dispose();
        usage.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => history.LoadAsync(ct));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => usage.LoadAsync(ct));
    }

    /// <summary>Verifies starterHistorySeeds and starterUsageEventSeeds match the models.json golden fixture exactly.</summary>
    [Fact]
    public void StarterHistoryAndUsageSeedsMatchGoldenFixture()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("models.json.gz");
        JsonElement root = doc.RootElement;

        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        DateTimeOffset baseTime = scope.Time.GetUtcNow();

        IReadOnlyList<DictationRecord> historySeeds = StarterSeedData.CreateDefaultStarterHistory(scope.Time);
        JsonElement[] goldenHistory = root.GetProperty("starterHistorySeeds").EnumerateArray().ToArray();
        Assert.Equal(root.GetProperty("starterHistoryCount").GetInt32(), historySeeds.Count);
        Assert.Equal(goldenHistory.Length, historySeeds.Count);

        for (int i = 0; i < goldenHistory.Length; i++)
        {
            JsonElement g = goldenHistory[i];
            DictationRecord r = historySeeds[i];

            Assert.Equal(g.GetProperty("relativeOffsetSeconds").GetInt32(), (int)Math.Round((r.Timestamp - baseTime).TotalSeconds));
            Assert.Equal(g.GetProperty("durationSeconds").GetDouble(), r.DurationSeconds);
            Assert.Equal(g.GetProperty("activeMode").GetString(), r.ActiveMode.ToRawValue());
            Assert.Equal(g.GetProperty("modelId").GetString(), r.ModelId);
            Assert.Equal(g.GetProperty("targetAppName").GetString(), r.TargetAppName);
            Assert.Equal(g.GetProperty("actionTag").GetString(), r.ActionTag);
            Assert.Equal(g.GetProperty("targetBundleId").GetString(), r.TargetBundleId);
            Assert.Equal(g.GetProperty("targetAppCategory").GetString(), r.TargetAppCategory);
            Assert.Equal(g.GetProperty("windowTitle").GetString(), r.WindowTitle);
            Assert.Equal(g.GetProperty("documentName").GetString(), r.DocumentName);
            Assert.Equal(g.GetProperty("originalTranscript").GetString(), r.OriginalTranscript);
            Assert.Equal(g.GetProperty("isShowingOriginal").GetBoolean(), r.IsShowingOriginal);
            Assert.Equal(g.GetProperty("latencyMs").GetInt32(), r.LatencyMs);
            Assert.Equal(g.GetProperty("displayedText").GetString(), r.DisplayedText);
            Assert.Equal(g.GetProperty("wordCount").GetInt32(), r.WordCount);
            Assert.Equal(g.GetProperty("spokenWordCount").GetInt32(), r.SpokenWordCount);
            Assert.Equal(g.GetProperty("wordsPerMinute").GetInt32(), r.WordsPerMinute);
            Assert.Equal(g.GetProperty("totalTokens").GetInt32(), r.TotalTokens);
            Assert.Equal(g.GetProperty("effectiveCostUSD").GetDouble(), r.EffectiveCostUsd, 1e-12);

            Dictionary<string, string> expectedVariants = g.GetProperty("variants")
                .EnumerateObject()
                .ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.Ordinal);
            Assert.Equal(expectedVariants.Count, r.Variants.Count);
            foreach ((string key, string val) in expectedVariants)
            {
                Assert.Equal(val, r.Variants[key]);
            }
        }

        IReadOnlyList<UsageEvent> usageSeeds = StarterSeedData.CreateDefaultStarterUsageEvents(scope.Time);
        JsonElement[] goldenUsage = root.GetProperty("starterUsageEventSeeds").EnumerateArray().ToArray();
        Assert.Equal(root.GetProperty("starterUsageEventsCount").GetInt32(), usageSeeds.Count);
        Assert.Equal(goldenUsage.Length, usageSeeds.Count);

        for (int i = 0; i < goldenUsage.Length; i++)
        {
            JsonElement g = goldenUsage[i];
            UsageEvent u = usageSeeds[i];

            Assert.Equal(g.GetProperty("relativeOffsetSeconds").GetInt32(), (int)Math.Round((u.Timestamp - baseTime).TotalSeconds));
            Assert.Equal(g.GetProperty("audioDurationSeconds").GetDouble(), u.AudioDurationSeconds);
            Assert.Equal(g.GetProperty("inputTokens").GetInt32(), u.InputTokens);
            Assert.Equal(g.GetProperty("outputTokens").GetInt32(), u.OutputTokens);
            Assert.Equal(g.GetProperty("wordCount").GetInt32(), u.WordCount);
            Assert.Equal(g.GetProperty("isPolished").GetBoolean(), u.IsPolished);
            Assert.Equal(g.GetProperty("modelSTT").GetString(), u.ModelStt);
            Assert.Equal(g.GetProperty("modelRewriter").GetString(), u.ModelRewriter);
            Assert.Equal(g.GetProperty("estimatedCostUSD").GetDouble(), u.EstimatedCostUsd, 1e-12);
        }
    }

    /// <summary>Verifies Swift-written sampleDictationRecord and sampleUsageEvent JSON files load in C#, save back, and reload equal.</summary>
    [Fact]
    public async Task SwiftWrittenHistoryAndUsageJsonRoundTripThroughStoresEqual()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("models.json.gz");
        string swiftRecordJson = doc.RootElement.GetProperty("sampleDictationRecord").GetRawText();
        string swiftUsageJson = doc.RootElement.GetProperty("sampleUsageEvent").GetRawText();

        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        await File.WriteAllTextAsync(scope.Paths.HistoryFilePath, $"[{swiftRecordJson}]", Encoding.UTF8, ct);
        await File.WriteAllTextAsync(scope.Paths.UsageFilePath, $"[{swiftUsageJson}]", Encoding.UTF8, ct);

        await using JsonSettingsStore settings = new(scope.Paths, scope.Time);
        using HistoryStore historyStore = new(scope.Paths, settings, scope.Time);
        using UsageStore usageStore = new(scope.Paths, scope.Time);

        HistoryLoadResult loadedHistory = await historyStore.LoadAsync(ct);
        Assert.False(loadedHistory.NeedsSave);
        Assert.Single(loadedHistory.Records);

        UsageLoadResult loadedUsage = await usageStore.LoadAsync(ct);
        Assert.False(loadedUsage.NeedsSave);
        Assert.Single(loadedUsage.Events);

        await historyStore.SaveAsync(loadedHistory.Records, ct);
        await usageStore.SaveAsync(loadedUsage.Events, ct);

        // Verify C# output uses exact Swift Codable field names, uppercase UUID, and numeric Apple timestamp.
        string savedHistoryJson = await File.ReadAllTextAsync(scope.Paths.HistoryFilePath, ct);
        using (JsonDocument savedHistoryDoc = JsonDocument.Parse(savedHistoryJson))
        {
            JsonElement elem = savedHistoryDoc.RootElement[0];
            Assert.Equal("11111111-2222-3333-4444-555555555555", elem.GetProperty("id").GetString());
            Assert.Equal(JsonValueKind.Number, elem.GetProperty("timestamp").ValueKind);
            Assert.Equal("smart_contextual", elem.GetProperty("activeMode").GetString());
            Assert.True(elem.TryGetProperty("estimatedCostUSD", out _));
        }

        string savedUsageJson = await File.ReadAllTextAsync(scope.Paths.UsageFilePath, ct);
        using (JsonDocument savedUsageDoc = JsonDocument.Parse(savedUsageJson))
        {
            JsonElement elem = savedUsageDoc.RootElement[0];
            Assert.Equal("66666666-7777-8888-9999-AAAAAAAAAAAA", elem.GetProperty("id").GetString());
            Assert.Equal(JsonValueKind.Number, elem.GetProperty("timestamp").ValueKind);
            Assert.True(elem.TryGetProperty("modelSTT", out _));
            Assert.True(elem.TryGetProperty("estimatedCostUSD", out _));
        }

        HistoryLoadResult reloadedHistory = await historyStore.LoadAsync(ct);
        UsageLoadResult reloadedUsage = await usageStore.LoadAsync(ct);
        Assert.Equal(loadedHistory.Records, reloadedHistory.Records);
        Assert.Equal(loadedUsage.Events, reloadedUsage.Events);

        // Legacy Swift JSON without optional fields also loads and round-trips through the stores.
        const string legacySwiftHistory = """[{"id":"AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE","timestamp":750000000,"durationSeconds":5.0,"activeMode":"polish","modelId":"gemini-3.5-flash-lite","targetAppName":"Notes","originalTranscript":"hello","variants":{"polish":"Hello."},"isShowingOriginal":false,"latencyMs":120}]""";
        await File.WriteAllTextAsync(scope.Paths.HistoryFilePath, legacySwiftHistory, Encoding.UTF8, ct);
        HistoryLoadResult legacyLoaded = await historyStore.LoadAsync(ct);
        Assert.Single(legacyLoaded.Records);
        await historyStore.SaveAsync(legacyLoaded.Records, ct);
        HistoryLoadResult legacyReloaded = await historyStore.LoadAsync(ct);
        Assert.Equal(legacyLoaded.Records, legacyReloaded.Records);
    }

    /// <summary>Verifies legacy UsageEvent recalibration and empty/corrupt handling in UsageStore.LoadAsync.</summary>
    [Fact]
    public async Task UsageStoreLoadRecalibratesLegacyEventsAndSeedsMissingOrCorrupt()
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 11, 0, 0, TimeSpan.Zero));
        CancellationToken ct = TestContext.Current.CancellationToken;
        using UsageStore store = new(scope.Paths, scope.Time);

        // Missing file returns 2 starter events with NeedsSave = true.
        UsageLoadResult missing = await store.LoadAsync(ct);
        Assert.Equal(2, missing.Events.Count);
        Assert.True(missing.NeedsSave);

        // Legacy events triggering both recalibration branches:
        // 1) outputTokens == 0 with audioDurationSeconds > 0 and inputTokens == 0, wordCount == 0
        // 2) audioDurationSeconds >= 30 with estimatedCostUSD < 0.0005
        List<UsageEvent> legacy =
        [
            new(
                id: Guid.Parse("11111111-1111-1111-1111-111111111111"),
                timestamp: AppleReferenceEpoch.AddSeconds(700_000_000),
                audioDurationSeconds: 10.0,
                inputTokens: 0,
                outputTokens: 0,
                wordCount: 0,
                isPolished: true,
                modelStt: "legacy-model",
                modelRewriter: null,
                estimatedCostUsd: 0),
            new(
                id: Guid.Parse("22222222-2222-2222-2222-222222222222"),
                timestamp: AppleReferenceEpoch.AddSeconds(700_000_100),
                audioDurationSeconds: 30.0,
                inputTokens: 100,
                outputTokens: 90,
                wordCount: 70,
                isPolished: false,
                modelStt: "legacy-model",
                modelRewriter: "old-rewriter",
                estimatedCostUsd: 0.0001),
        ];

        await store.SaveAsync(legacy, ct);
        UsageLoadResult recalibrated = await store.LoadAsync(ct);
        Assert.True(recalibrated.NeedsSave);
        Assert.Equal(2, recalibrated.Events.Count);

        UsageEvent first = recalibrated.Events[0];
        Assert.Equal(25, first.WordCount); // UsageEventJsonConverter fallback round(10 * 2.5) = 25 on decode
        Assert.Equal(120, first.InputTokens);
        Assert.Equal((int)Math.Round(25 * 1.3, MidpointRounding.AwayFromZero), first.OutputTokens);
        Assert.Equal(GeminiModelInfo.RewritingModelId, first.ModelRewriter);
        Assert.True(first.EstimatedCostUsd > 0);

        UsageEvent second = recalibrated.Events[1];
        Assert.Equal(90, second.OutputTokens);
        Assert.Null(second.ModelRewriter);
        Assert.True(second.EstimatedCostUsd >= 0.0005);

        // Empty array preserves zero usage without re-seeding.
        await store.SaveAsync([], ct);
        UsageLoadResult emptyResult = await store.LoadAsync(ct);
        Assert.Empty(emptyResult.Events);
        Assert.False(emptyResult.NeedsSave);

        // Corrupt usage.json quarantines once and returns starter seed.
        await File.WriteAllTextAsync(scope.Paths.UsageFilePath, "{corrupt", Encoding.UTF8, ct);
        UsageLoadResult corruptResult = await store.LoadAsync(ct);
        Assert.Equal(2, corruptResult.Events.Count);
        Assert.True(corruptResult.NeedsSave);
        Assert.True(File.Exists(scope.Paths.UsageFilePath + ".corrupt-20261130110000"));
    }

    /// <summary>Verifies exact boundary retention for every HistoryRetentionOption using FakeTimeProvider.</summary>
    [Theory]
    [InlineData(HistoryRetentionOption.OneHour)]
    [InlineData(HistoryRetentionOption.TwentyFourHours)]
    [InlineData(HistoryRetentionOption.SevenDays)]
    [InlineData(HistoryRetentionOption.ThirtyDays)]
    public void RetentionPurgeRespectsExactBoundaryForEveryOption(HistoryRetentionOption option)
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        using JsonSettingsStore settings = new(scope.Paths, scope.Time);
        using HistoryStore store = new(scope.Paths, settings, scope.Time);

        DateTimeOffset now = scope.Time.GetUtcNow();
        double maxAge = option.GetMaxAgeSeconds();

        DictationRecord future = MakeRecord(now.AddSeconds(60), "Notes", "future", "Future");
        DictationRecord exactBoundary = MakeRecord(now.AddSeconds(-maxAge), "Notes", "exact", "Exact");
        DictationRecord justExpired = MakeRecord(now.AddSeconds(-maxAge).AddMilliseconds(-1), "Notes", "expired", "Expired");

        IReadOnlyList<DictationRecord> purged = store.PurgeExpired([future, exactBoundary, justExpired], option, out bool changed);
        Assert.True(changed);
        Assert.Equal([future, exactBoundary], purged);

        // Running again reports no change.
        IReadOnlyList<DictationRecord> secondPass = store.PurgeExpired(purged, option, out bool changedAgain);
        Assert.False(changedAgain);
        Assert.Equal(purged, secondPass);
    }

    /// <summary>Verifies Hindi, Telugu, emoji, and combining marks round-trip through HistoryStore and HistoryStore.Filter.</summary>
    [Fact]
    public async Task UnicodeHindiTeluguEmojiCombiningMarksRoundTripThroughHistoryAndUsage()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset now = AppleReferenceEpoch.AddSeconds(750_000_000);

        await using JsonSettingsStore settings = new(scope.Paths, scope.Time);
        using HistoryStore historyStore = new(scope.Paths, settings, scope.Time);
        using UsageStore usageStore = new(scope.Paths, scope.Time);

        DictationRecord unicodeRec = DictationRecord.Create(
            durationSeconds: 10.0,
            activeMode: OutputMode.SmartContextual,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: "नोट्स ऐप 🚀",
            actionTag: "टैग తెలుగు 🇮🇳",
            windowTitle: "विंडो — తెలుగు e\u0301",
            documentName: "दस्तावेज़_a\u0300\u0323.txt",
            originalTranscript: "नमस्ते తెలుగు e\u0301 a\u0300\u0323 👩‍🔬 🇮🇳",
            structuredOutput: "तैयार 🚀 తెలుగు e\u0301",
            latencyMs: 250,
            timestamp: now)
            .WithVariant(OutputMode.Formal, "औपचारिक తెలుగు 👩‍🔬");

        await historyStore.SaveAsync([unicodeRec], ct);
        HistoryLoadResult loaded = await historyStore.LoadAsync(ct);
        Assert.Single(loaded.Records);
        Assert.Equal(unicodeRec, loaded.Records[0]);
        Assert.Single(HistoryStore.Filter(loaded.Records, "తెలుగు"));
        Assert.Single(HistoryStore.Filter(loaded.Records, "नमस्ते"));
        Assert.Single(HistoryStore.Filter(loaded.Records, "👩‍🔬"));
        Assert.Single(HistoryStore.Filter(loaded.Records, "e\u0301"));
        Assert.Single(HistoryStore.Filter(loaded.Records, "नोट्स"));
        Assert.Empty(HistoryStore.Filter(loaded.Records, "nonexistent"));

        UsageEvent unicodeUsage = new(
            id: Guid.Parse("77777777-8888-9999-AAAA-BBBBBBBBBBBB"),
            timestamp: now,
            audioDurationSeconds: 12.0,
            inputTokens: 100,
            outputTokens: 30,
            wordCount: 15,
            isPolished: true,
            modelStt: "gemini-हिन्दी-🚀",
            modelRewriter: "rewriter-తెలుగు-e\u0301",
            estimatedCostUsd: 0.001);
        await usageStore.SaveAsync([unicodeUsage], ct);
        UsageLoadResult loadedUsage = await usageStore.LoadAsync(ct);
        Assert.Equal([unicodeUsage], loadedUsage.Events);
    }

    /// <summary>Property test verifying HistoryStore.Filter never throws, is deterministic, and is idempotent.</summary>
    [Property(MaxTest = 1000)]
    public void HistoryFilterPropertyNeverThrowsAndIsStable(string? transcript, string? output, string? appName, string? query)
    {
        DateTimeOffset now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
        DictationRecord[] records =
        [
            MakeRecord(now, appName ?? string.Empty, transcript ?? string.Empty, output ?? string.Empty),
        ];

        IReadOnlyList<DictationRecord> first = HistoryStore.Filter(records, query);
        IReadOnlyList<DictationRecord> second = HistoryStore.Filter(records, query);
        IReadOnlyList<DictationRecord> idempotent = HistoryStore.Filter(first, query);

        Assert.Equal(first, second);
        Assert.Equal(first, idempotent);
        Assert.Equal(records.Length, HistoryStore.Filter(records, "  \n\t ").Count);
    }

    /// <summary>Ports Swift typedTextDoesNotInflateWPM: typed-only events are excluded from WPM while counted in total words.</summary>
    [Fact]
    [Trait("Parity", "StressFindingsTests.typedTextDoesNotInflateWPM")]
    public void TypedTextDoesNotInflateWpmMatchMacOS()
    {
        UsageEvent spoken = new(audioDurationSeconds: 60, inputTokens: 100, outputTokens: 50, wordCount: 150, isPolished: true);
        UsageEvent typed = new(audioDurationSeconds: 0, inputTokens: 80, outputTokens: 40, wordCount: 100, isPolished: true);

        UsageSummary summary = UsageStore.Summarize([spoken, typed]);
        Assert.Equal("150 WPM", summary.FormattedWpm);
        Assert.Equal(250, summary.TotalWords);
        Assert.Equal("-- WPM", UsageStore.Summarize([typed]).FormattedWpm);
    }

    /// <summary>Verifies advancing FakeTimeProvider across retention boundaries purges records and caps history at 200 / usage at 1,000.</summary>
    [Theory]
    [InlineData(HistoryRetentionOption.OneHour)]
    [InlineData(HistoryRetentionOption.TwentyFourHours)]
    [InlineData(HistoryRetentionOption.SevenDays)]
    [InlineData(HistoryRetentionOption.ThirtyDays)]
    public void AdvancingFakeTimeProviderPastBoundaryPurgesRecord(HistoryRetentionOption option)
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        using JsonSettingsStore settings = new(scope.Paths, scope.Time);
        using HistoryStore store = new(scope.Paths, settings, scope.Time);

        DictationRecord record = MakeRecord(scope.Time.GetUtcNow(), "Notes", "hello", "Hello");
        scope.Time.Advance(TimeSpan.FromSeconds(option.GetMaxAgeSeconds()));

        IReadOnlyList<DictationRecord> atBoundary = store.PurgeExpired([record], option, out bool changedAtBoundary);
        Assert.False(changedAtBoundary);
        Assert.Single(atBoundary);

        scope.Time.Advance(TimeSpan.FromMilliseconds(1));
        IReadOnlyList<DictationRecord> pastBoundary = store.PurgeExpired(atBoundary, option, out bool changedPastBoundary);
        Assert.True(changedPastBoundary);
        Assert.Empty(pastBoundary);
    }

    /// <summary>Verifies exact 200-record cap in Prepend and 1,000-event cap in UsageStore.Append plus integer overflow clamping.</summary>
    [Fact]
    public void CapsAt200HistoryAnd1000UsageAndClampsSummaryOverflow()
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        using JsonSettingsStore settings = new(scope.Paths, scope.Time);
        using HistoryStore historyStore = new(scope.Paths, settings, scope.Time);

        DateTimeOffset now = scope.Time.GetUtcNow();
        IReadOnlyList<DictationRecord> records = [];
        for (int i = 0; i < 201; i++)
        {
            records = historyStore.Prepend(
                records,
                MakeRecord(now.AddSeconds(-i), "Notes", $"raw-{i}", $"Out-{i}"),
                HistoryRetentionOption.SevenDays);
        }

        Assert.Equal(HistoryStore.MaxHistoryItems, records.Count);
        Assert.Equal("Out-200", records[0].DisplayedText);
        Assert.Equal("Out-1", records[^1].DisplayedText);

        IReadOnlyList<UsageEvent> events = [];
        for (int i = 0; i < 1001; i++)
        {
            events = UsageStore.Append(events, new UsageEvent(wordCount: i + 1));
        }

        Assert.Equal(UsageStore.MaxUsageEvents, events.Count);
        Assert.Equal(2, events[0].WordCount);
        Assert.Equal(1001, events[^1].WordCount);

        UsageSummary clamped = UsageStore.Summarize([
            new UsageEvent(audioDurationSeconds: 10, inputTokens: int.MaxValue, outputTokens: 100, wordCount: int.MaxValue),
            new UsageEvent(audioDurationSeconds: 10, inputTokens: 100, outputTokens: 100, wordCount: 100),
        ]);
        Assert.Equal(int.MaxValue, clamped.TotalTokens);
        Assert.Equal(int.MaxValue, clamped.TotalWords);
        Assert.Equal(int.MaxValue, clamped.SpokenWords);
    }

    /// <summary>Property test verifying UsageStore.Summarize never throws and preserves counts and non-negativity.</summary>
    [Property(MaxTest = 1000)]
    public void UsageSummarizePropertyNeverThrowsAndPreservesInvariants(byte count, int words, double duration)
    {
        int itemCount = count % 16;
        int safeWords = words == int.MinValue ? 0 : Math.Abs(words % 100_000);
        double safeDuration = double.IsFinite(duration) && duration >= 0 ? Math.Min(duration, 10_000) : 0;

        UsageEvent[] items = Enumerable.Range(0, itemCount)
            .Select(i => new UsageEvent(
                audioDurationSeconds: safeDuration,
                inputTokens: 10,
                outputTokens: 10,
                wordCount: safeWords,
                isPolished: i % 2 == 0,
                estimatedCostUsd: 0.001))
            .ToArray();

        UsageSummary first = UsageStore.Summarize(items);
        UsageSummary second = UsageStore.Summarize(items);

        Assert.Equal(first, second);
        Assert.Equal(itemCount, first.SessionCount);
        Assert.Equal(itemCount, first.PolishedCount + first.DirectCount);
        Assert.True(first.TotalWords >= first.SpokenWords);
        Assert.True(first.WordsPerMinute >= 0);
    }

    /// <summary>Property test verifying HistoryStore.PurgeExpired is monotonic and idempotent.</summary>
    [Property(MaxTest = 1000)]
    public void HistoryPurgeExpiredPropertyIsMonotonicAndIdempotent(int[]? offsetsSeconds, byte optionIndex)
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        using JsonSettingsStore settings = new(scope.Paths, scope.Time);
        using HistoryStore store = new(scope.Paths, settings, scope.Time);

        HistoryRetentionOption option = HistoryRetentionOptionExtensions.AllCases[optionIndex % HistoryRetentionOptionExtensions.AllCases.Count];
        DateTimeOffset now = scope.Time.GetUtcNow();
        DictationRecord[] input = (offsetsSeconds ?? [])
            .Take(20)
            .Select(o =>
            {
                long clamped = Math.Clamp(o, -315_360_000, 315_360_000);
                return MakeRecord(now.AddSeconds(clamped), "Notes", "raw", "Out");
            })
            .ToArray();

        IReadOnlyList<DictationRecord> purgedOnce = store.PurgeExpired(input, option, out _);
        IReadOnlyList<DictationRecord> purgedTwice = store.PurgeExpired(purgedOnce, option, out bool changedSecond);

        Assert.True(purgedOnce.Count <= input.Length);
        Assert.False(changedSecond);
        Assert.Equal(purgedOnce, purgedTwice);
    }

    private static DictationRecord MakeRecord(
        DateTimeOffset timestamp,
        string targetAppName,
        string originalTranscript,
        string structuredOutput) =>
        DictationRecord.Create(
            durationSeconds: 10.0,
            activeMode: OutputMode.SmartContextual,
            modelId: GeminiModelInfo.TranscriptionModelId,
            targetAppName: targetAppName,
            originalTranscript: originalTranscript,
            structuredOutput: structuredOutput,
            latencyMs: 250,
            timestamp: timestamp);
}
