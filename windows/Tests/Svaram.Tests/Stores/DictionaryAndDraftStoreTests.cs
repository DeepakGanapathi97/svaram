using System.Text;
using System.Text.Json;
using FsCheck.Xunit;
using Svaram.Stores;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.Stores;

/// <summary>Verifies DictionaryStore, StudioDraftStore, StoragePaths, and FsCheck properties.</summary>
public sealed class DictionaryAndDraftStoreTests
{
    /// <summary>Verifies DictionaryStore defaults, banned base64 tokens, Sanitize, and CanInsert match models.json golden cases.</summary>
    [Fact]
    public void DictionaryDefaultsBannedTokensSanitizeAndCanInsertMatchGoldenFixture()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("models.json.gz");
        JsonElement root = doc.RootElement;

        string[] expectedDefaults = root.GetProperty("dictionaryDefaultTerms").EnumerateArray().Select(e => e.GetString()!).ToArray();
        Assert.Equal(expectedDefaults, DictionaryStore.DefaultTerms);

        string[] expectedBanned = root.GetProperty("dictionaryBannedTokens").EnumerateArray().Select(e => e.GetString()!).ToArray();
        Assert.Equal(expectedBanned, DictionaryStore.BannedTokens);

        string[] expectedBannedBase64 = root.GetProperty("dictionaryBannedTokensBase64").EnumerateArray().Select(e => e.GetString()!).ToArray();
        Assert.Equal(expectedBannedBase64.Length, DictionaryStore.BannedTokens.Count);
        for (int i = 0; i < expectedBannedBase64.Length; i++)
        {
            string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(expectedBannedBase64[i])).ToLowerInvariant();
            Assert.Equal(decoded, DictionaryStore.BannedTokens[i]);
        }

        string[] bannedSubstrings = root.GetProperty("dictionaryBannedSubstrings").EnumerateArray().Select(e => e.GetString()!).ToArray();
        foreach (string bannedSubstring in bannedSubstrings)
        {
            Assert.Empty(DictionaryStore.Sanitize([bannedSubstring, bannedSubstring.ToUpperInvariant()]));
        }

        foreach (JsonElement item in root.GetProperty("dictionarySanitizeCases").EnumerateArray())
        {
            string[] input = item.GetProperty("input").EnumerateArray().Select(e => e.GetString()!).ToArray();
            string[] expected = item.GetProperty("expected").EnumerateArray().Select(e => e.GetString()!).ToArray();
            Assert.Equal(expected, DictionaryStore.Sanitize(input));
        }

        foreach (JsonElement item in root.GetProperty("dictionaryCanInsertCases").EnumerateArray())
        {
            string raw = item.GetProperty("raw").GetString()!;
            string[] existing = item.GetProperty("existing").EnumerateArray().Select(e => e.GetString()!).ToArray();
            string? expected = item.GetProperty("expected").ValueKind == JsonValueKind.Null
                ? null
                : item.GetProperty("expected").GetString();
            Assert.Equal(expected, DictionaryStore.CanInsert(raw, existing));
        }
    }

    /// <summary>Verifies DictionaryStore.LoadTerms migrates legacy keys, merges defaults, and filters banned items.</summary>
    [Fact]
    public async Task DictionaryStoreLoadTermsMigratesLegacyAndMergesDefaults()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        string bannedTerm = DictionaryStore.BannedTokens[0];
        string json = $$"""{"svara.dictionaryTerms":["  CoreAudio  ","{{JsonEncodedText.Encode(bannedTerm).Value}}","Gemini 3.8 Flash","CoreAudio"]}""";
        await File.WriteAllTextAsync(scope.Paths.SettingsFilePath, json, Encoding.UTF8, ct);

        await using JsonSettingsStore settings = new(scope.Paths, scope.Time);
        await settings.LoadAsync(ct);

        DictionaryStore dictionary = new(settings);
        IReadOnlyList<string> loaded = dictionary.LoadTerms();
        Assert.Equal(["CoreAudio", .. DictionaryStore.DefaultTerms], loaded);
        Assert.False(settings.ContainsKey("svara.dictionaryTerms"));

        // Empty stored list restores defaults.
        settings.SetDictionaryTerms([]);
        Assert.Equal(DictionaryStore.DefaultTerms, dictionary.LoadTerms());
    }

    /// <summary>Ports Swift StudioWritingSurfaceTests.draftPersists: empty default, persist across launches, and clear deletes file.</summary>
    [Fact]
    [Trait("Parity", "StudioWritingSurfaceTests.draftPersists")]
    public async Task StudioDraftPersistsAcrossInstancesUntilCleared()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        using (StudioDraftStore store1 = new(scope.Paths, scope.Time))
        {
            Assert.Equal(string.Empty, await store1.LoadAsync(ct));
            await store1.SaveAsync("Draft that survives a relaunch", ct);
            Assert.True(File.Exists(scope.Paths.StudioDraftFilePath));
        }

        using (StudioDraftStore store2 = new(scope.Paths, scope.Time))
        {
            Assert.Equal("Draft that survives a relaunch", await store2.LoadAsync(ct));
            await store2.SaveAsync(string.Empty, ct);
            Assert.False(File.Exists(scope.Paths.StudioDraftFilePath));
        }

        using (StudioDraftStore store3 = new(scope.Paths, scope.Time))
        {
            Assert.Equal(string.Empty, await store3.LoadAsync(ct));
        }
    }

    /// <summary>Verifies StudioDraftStore handles large drafts, Hindi/Telugu/emoji/combining marks, whitespace drafts, and corrupt UTF-8.</summary>
    [Fact]
    public async Task StudioDraftHandlesUnicodeLargeTextWhitespaceAndCorruptBytes()
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 15, 0, 0, TimeSpan.Zero));
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StudioDraftStore store = new(scope.Paths, scope.Time);

        string unicodeLarge = string.Concat(Enumerable.Repeat("नमस्ते తెలుగు 🚀✨👩‍🔬 e\u0301 a\u0300\u0323\n", 2000));
        await store.SaveAsync(unicodeLarge, ct);
        Assert.Equal(unicodeLarge, await store.LoadAsync(ct));

        // Whitespace-only is non-empty in Swift (text.isEmpty == false) and must persist.
        await store.SaveAsync("   ", ct);
        Assert.True(File.Exists(scope.Paths.StudioDraftFilePath));
        Assert.Equal("   ", await store.LoadAsync(ct));

        // Corrupt UTF-8 bytes quarantine once and load as empty.
        await File.WriteAllBytesAsync(scope.Paths.StudioDraftFilePath, [0xFF, 0xFE, 0x80, 0x81], ct);
        Assert.Equal(string.Empty, await store.LoadAsync(ct));
        Assert.True(File.Exists(scope.Paths.StudioDraftFilePath + ".corrupt-20261130150000"));

        // Blacklisted null/empty check and Sanitize null element check.
        Assert.False(DictionaryStore.IsBlacklistedTerm(null));
        Assert.False(DictionaryStore.IsBlacklistedTerm(string.Empty));
        Assert.Empty(DictionaryStore.Sanitize([null, "  "]));

        // Cancellation and double Dispose checks.
        using CancellationTokenSource cts = new();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.SaveAsync("text", cts.Token));

        store.Dispose();
        store.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => store.LoadAsync(ct));
    }

    /// <summary>Verifies StoragePaths constructs default and custom paths without creating production directories.</summary>
    [Fact]
    public void StoragePathsResolvesExpectedFileNamesAndRejectsBlankRoot()
    {
        StoragePaths defaultPaths = new();
        Assert.EndsWith(Path.Combine("Svaram"), defaultPaths.RootDirectory, StringComparison.Ordinal);
        Assert.Equal(Path.Combine(defaultPaths.RootDirectory, "settings.json"), defaultPaths.SettingsFilePath);
        Assert.Equal(Path.Combine(defaultPaths.RootDirectory, "history.json"), defaultPaths.HistoryFilePath);
        Assert.Equal(Path.Combine(defaultPaths.RootDirectory, "usage.json"), defaultPaths.UsageFilePath);
        Assert.Equal(Path.Combine(defaultPaths.RootDirectory, "studio-draft.txt"), defaultPaths.StudioDraftFilePath);

        Assert.Throws<ArgumentException>(() => new StoragePaths("   "));
    }

    /// <summary>Property test verifying DictionaryStore.Sanitize never throws, is idempotent, and satisfies all invariants.</summary>
    [Property(MaxTest = 1000)]
    public void DictionarySanitizePropertyNeverThrowsAndSatisfiesInvariants(string?[]? terms)
    {
        string?[] safeTerms = terms ?? [];
        IReadOnlyList<string> first = DictionaryStore.Sanitize(safeTerms);
        IReadOnlyList<string> second = DictionaryStore.Sanitize(first);

        Assert.Equal(first, second);
        Assert.Equal(first.Count, first.Distinct(StringComparer.Ordinal).Count());
        foreach (string item in first)
        {
            Assert.False(string.IsNullOrWhiteSpace(item));
            Assert.Equal(item, item.Trim());
            Assert.False(DictionaryStore.IsBlacklistedTerm(item));
            Assert.DoesNotContain("gemini 3.8 flash", item, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Property test verifying DictionaryStore.CanInsert never throws and rejects duplicates or banned terms.</summary>
    [Property(MaxTest = 1000)]
    public void DictionaryCanInsertPropertyNeverThrowsAndEnforcesCaseInsensitiveUniqueness(string? raw, string?[]? existingRaw)
    {
        string[] existing = (existingRaw ?? []).Where(x => x is not null).Select(x => x!).ToArray();
        string? candidate = DictionaryStore.CanInsert(raw, existing);
        string? second = DictionaryStore.CanInsert(raw, existing);

        Assert.Equal(candidate, second);
        if (candidate is not null)
        {
            Assert.False(string.IsNullOrWhiteSpace(candidate));
            Assert.False(DictionaryStore.IsBlacklistedTerm(candidate));
            Assert.DoesNotContain(existing, item => string.Equals(item, candidate, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>Ports Swift dictionarySanitization: removes banned competitors and Gemini 3.8 Flash while preserving technical terms.</summary>
    [Fact]
    [Trait("Parity", "PromptBuilderAndSanitizerTests.dictionarySanitization")]
    public void DictionaryBlacklistSanitizationPreservesTechnicalTerms()
    {
        string legacyCompetitor1 = Encoding.UTF8.GetString(Convert.FromBase64String("V2lzcHIgRmxvdw=="));
        string legacyCompetitor2 = Encoding.UTF8.GetString(Convert.FromBase64String("d2hpc3BlcmZsb3c="));
        string[] dirty = ["Svaram", "Gemini 3.8 Flash", legacyCompetitor1, legacyCompetitor2, "Antigravity", "macOS", "SwiftUI"];
        IReadOnlyList<string> cleaned = DictionaryStore.Sanitize(dirty);

        Assert.DoesNotContain(legacyCompetitor1, cleaned);
        Assert.DoesNotContain(legacyCompetitor2, cleaned);
        Assert.DoesNotContain("Gemini 3.8 Flash", cleaned);
        Assert.Contains("Svaram", cleaned);
        Assert.Contains("Antigravity", cleaned);
    }

    /// <summary>Ports Swift caseOnlyDuplicateIsRejected: rejects case-only duplicates and trims valid candidates.</summary>
    [Fact]
    [Trait("Parity", "VocabularyFindingsTests.caseOnlyDuplicateIsRejected")]
    public void CaseOnlyDuplicateIsRejectedMatchMacOS()
    {
        Assert.Null(DictionaryStore.CanInsert("svaram", ["Svaram"]));
        Assert.Null(DictionaryStore.CanInsert("  SVARAM ", ["Svaram"]));
        Assert.Equal("Supabase", DictionaryStore.CanInsert("Supabase", ["Svaram"]));
    }

    /// <summary>Ports Swift historyLifecycleQuickComposeAndCloudCopy dictionary insertion/removal checks with Unicode support.</summary>
    [Fact]
    [Trait("Parity", "AppStateAndStoresTests.historyLifecycleQuickComposeAndCloudCopy")]
    public async Task DictionaryCanInsertAndUnicodeRoundTripMatchMacOS()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;
        string blockedCompetitor = Encoding.UTF8.GetString(Convert.FromBase64String("V2lzcHIgRmxvdw=="));

        await using JsonSettingsStore settings = new(scope.Paths, scope.Time);
        DictionaryStore dictionary = new(settings);
        List<string> terms = [.. dictionary.LoadTerms()];

        Assert.Null(DictionaryStore.CanInsert(blockedCompetitor, terms));
        Assert.Null(DictionaryStore.CanInsert("Gemini 3.8 Flash", terms));
        Assert.Null(DictionaryStore.CanInsert("   ", terms));
        Assert.Null(DictionaryStore.CanInsert("Svaram", terms));
        Assert.Contains("Hinglish", terms);

        Assert.Equal("CoreAudio", DictionaryStore.CanInsert("CoreAudio", terms));
        terms.Add("CoreAudio");
        terms.Add(DictionaryStore.CanInsert("  नमस्ते తెలుగు 🚀 e\u0301  ", terms)!);
        settings.SetDictionaryTerms(terms);
        await settings.FlushAsync(ct);

        await using JsonSettingsStore reloaded = new(scope.Paths, scope.Time);
        await reloaded.LoadAsync(ct);
        IReadOnlyList<string> reloadedTerms = DictionaryStore.LoadTerms(reloaded);
        Assert.Contains("CoreAudio", reloadedTerms);
        Assert.Contains("नमस्ते తెలుగు 🚀 e\u0301", reloadedTerms);
        Assert.Null(DictionaryStore.CanInsert("नमस्ते తెలుగు 🚀 e\u0301", reloadedTerms));
    }

    /// <summary>Verifies DictionaryStore handles large 1,000-term lists cleanly.</summary>
    [Fact]
    public async Task DictionaryStoreHandlesLargeTermList()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        List<string> largeTerms = Enumerable.Range(0, 1000)
            .Select(i => $"Term_{i}_नमस्ते_తెలుగు")
            .ToList();

        await using JsonSettingsStore settings = new(scope.Paths, scope.Time);
        settings.SetDictionaryTerms(largeTerms);
        await settings.FlushAsync(ct);

        await using JsonSettingsStore reloaded = new(scope.Paths, scope.Time);
        await reloaded.LoadAsync(ct);
        IReadOnlyList<string> loaded = DictionaryStore.LoadTerms(reloaded);
        Assert.Equal(1000 + DictionaryStore.DefaultTerms.Count, loaded.Count);
    }

    /// <summary>Property test verifying DictionaryStore.IsBlacklistedTerm never throws and rejects decoded tokens.</summary>
    [Property(MaxTest = 1000)]
    public void DictionaryIsBlacklistedPropertyNeverThrowsAndMatchesSanitize(string? text)
    {
        bool blacklisted = DictionaryStore.IsBlacklistedTerm(text);
        if (blacklisted)
        {
            Assert.Empty(DictionaryStore.Sanitize([text]));
        }

        Assert.Equal(blacklisted, DictionaryStore.IsBlacklistedTerm(text));
    }
}
