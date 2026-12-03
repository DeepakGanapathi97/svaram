using Svaram.AI;
using Svaram.AI.Prompts;
using Svaram.Models;
using Svaram.Stores;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Verifies deterministic cleanup, phonetic/relevance filtering, and unmentioned dictionary dump guards.</summary>
public sealed class DeterministicTextCleanerTests
{
    /// <summary>Verifies relevance filtering excludes unrelated saved vocabulary while preserving spoken matches.</summary>
    [Fact]
    [Trait("Parity", "PromptBuilderAndSanitizerTests.dictionaryRelevanceAndLeakGuard")]
    public void DictionaryRelevanceFilterAndDumpGuardStopUnrelatedVocabularyLeaks()
    {
        string[] terms = [.. DictionaryStore.DefaultTerms, "CustomTermXYZ"];

        Assert.Empty(DeterministicTextCleaner.FilterRelevantTerms(terms, "okay let's deploy today"));

        string[] matched = DeterministicTextCleaner.FilterRelevantTerms(terms, "deploy swaram on macos with lakh");
        Assert.Contains("Svaram", matched);
        Assert.Contains("macOS", matched);
        Assert.Contains("lakh", matched);
        Assert.DoesNotContain("Quick Dictation", matched);
        Assert.DoesNotContain("CustomTermXYZ", matched);

        string smartTextPrompt = SmartPromptBuilder.BuildSystemInstruction(
            mode: OutputMode.SmartContextual,
            skipPolishing: false,
            appContext: ActiveAppContext.Studio,
            dictionaryTerms: terms,
            sourceText: "can you check this pull request");
        Assert.DoesNotContain("<personal_dictionary>", smartTextPrompt, StringComparison.Ordinal);
        Assert.DoesNotContain("CustomTermXYZ", smartTextPrompt, StringComparison.Ordinal);

        string transformPrompt = SmartPromptBuilder.BuildTextTransformSystemInstruction(
            targetMode: OutputMode.StructuredPrompt,
            customSystemInstruction: string.Empty,
            appContext: ActiveAppContext.Studio,
            dictionaryTerms: terms,
            sourceText: "deploy Svaram today");
        Assert.Contains("Svaram", transformPrompt, StringComparison.Ordinal);
        Assert.DoesNotContain("CustomTermXYZ", transformPrompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Quick Dictation", transformPrompt, StringComparison.Ordinal);

        const string LeakedModelResponse = """
            Objective: Deploy today.
            Requirements: Use Svaram, Gemini 3.5 Flash-Lite, Smart Contextual, Quick Dictation on macOS with Hinglish.
            Constraints: No prepone, lakh, crore.
            """;
        string stripped = DeterministicTextCleaner.StripUnmentionedDictionaryDump(
            output: LeakedModelResponse,
            sourceText: "okay let's deploy today",
            dictionaryTerms: terms);
        Assert.Equal("Objective: Deploy today.", stripped);

        const string LegitimateSpeech = "Objective: Ship Svaram with Gemini 3.5 Flash-Lite on macOS using Smart Contextual.";
        string preserved = DeterministicTextCleaner.StripUnmentionedDictionaryDump(
            output: LegitimateSpeech,
            sourceText: "ship Svaram with Gemini 3.5 Flash-Lite on macOS using Smart Contextual",
            dictionaryTerms: terms);
        Assert.Equal(LegitimateSpeech, preserved);

        string directPreserved = OutputCleanup.SanitizeFinalOutput(
            raw: LeakedModelResponse,
            mode: OutputMode.Direct,
            spokenOrSourceText: "okay let's deploy today",
            dictionaryTerms: terms);
        Assert.Equal(LeakedModelResponse.Replace("\r\n", "\n", StringComparison.Ordinal), directPreserved.Replace("\r\n", "\n", StringComparison.Ordinal));

        string nonDirectStripped = OutputCleanup.SanitizeFinalOutput(
            raw: LeakedModelResponse,
            mode: OutputMode.StructuredPrompt,
            spokenOrSourceText: "okay let's deploy today",
            dictionaryTerms: terms);
        Assert.Equal("Objective: Deploy today.", nonDirectStripped);
    }

    /// <summary>Verifies filler removal, consecutive stutter collapse, fuzzy Soundex dictionary cleanup, and spacing normalization.</summary>
    [Fact]
    public void CleanRemovesFillersCollapsesStuttersAndNormalizesVocabulary()
    {
        string cleaned = DeterministicTextCleaner.Clean(
            "uh I think I think swaram is ready , right ?",
            DictionaryStore.DefaultTerms);
        Assert.Equal("I think Svaram is ready, right?", cleaned);

        Assert.Equal(string.Empty, DeterministicTextCleaner.Clean("   ", DictionaryStore.DefaultTerms));
    }
}
