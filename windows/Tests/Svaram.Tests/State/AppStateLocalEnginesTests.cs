using System.Text;
using Svaram.Models;
using Svaram.State;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.State;

/// <summary>Verifies 2-option AI Engine state transitions, API key verification/persistence, local GGUF &amp; Ollama pipelines, and catalog commands on Windows.</summary>
public sealed class AppStateLocalEnginesTests
{
    /// <summary>Verifies Windows exposes only two speech providers (Open Source and Gemini) and keeps formatter alignment synchronized.</summary>
    [Fact(Timeout = 5000)]
    public async Task WindowsEnginePickerExposesTwoSourcesAndEnforcesFormatterAlignment()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Assert.Equal([TranscriptionSource.LocalOpenSource, TranscriptionSource.GeminiCloud], TranscriptionSourceExtensions.AllCases);

        using StateTestHarness harness = new(initialApiKey: null);
        await harness.State.InitializeAsync(ct);

        Assert.Equal(TranscriptionSource.GeminiCloud, harness.State.TranscriptionSource);
        Assert.Equal(FormatterSource.Gemini, harness.State.EffectiveFormatterSource);
        Assert.True(harness.State.NeedsGeminiKeyForSpeech);
        Assert.True(harness.State.NeedsGeminiKeyForFormatting);
        Assert.False(harness.State.HasReadyEngine);

        // Switching to Open Source aligns formatter cleanly to LocalLLM and hides Gemini speech requirement.
        harness.State.TranscriptionSource = TranscriptionSource.LocalOpenSource;
        Assert.Equal(FormatterSource.LocalLLM, harness.State.FormatterSource);
        Assert.False(harness.State.NeedsGeminiKeyForSpeech);
        Assert.False(harness.State.NeedsGeminiKeyForFormatting);
        Assert.False(harness.State.HasReadyEngine); // No downloaded ASR GGUF yet.

        // Trying to force Gemini formatter under LocalOpenSource coerces back to LocalLLM.
        harness.State.FormatterSource = FormatterSource.Gemini;
        Assert.Equal(FormatterSource.LocalLLM, harness.State.FormatterSource);

        // Ollama formatter persists under LocalOpenSource.
        harness.State.FormatterSource = FormatterSource.Ollama;
        Assert.Equal(FormatterSource.Ollama, harness.State.EffectiveFormatterSource);
        Assert.Equal(FormatterSource.Ollama, AppState.DefaultFormatter(TranscriptionSource.LocalOpenSource, FormatterSource.Ollama));

        // Downloading a curated ASR model marks HasReadyEngine true when binary is present.
        LocalModelEntry curatedAsr = harness.State.SpeechModelsInCatalog.First(static m => m.Role == LocalModelRole.Asr);
        await harness.State.StartModelDownloadAsync(curatedAsr, ct);
        Assert.True(harness.State.HasReadyEngine);
        Assert.Equal(curatedAsr.Name, harness.State.ActiveRecordModelLabel);
    }

    /// <summary>Verifies API key clipboard paste, verification/storage, ReplaceApiKey, and SelectableGeminiModels filtering.</summary>
    [Fact(Timeout = 5000)]
    public async Task ApiKeyPasteVerifyReplaceAndGeminiModelFilteringWorkEndToEnd()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new(initialApiKey: null);
        await harness.State.InitializeAsync(ct);

        harness.Clipboard.CurrentSnapshot = new ClipboardSnapshot(
            [new ClipboardFormatData(13, "CF_UNICODETEXT", Encoding.Unicode.GetBytes("  AIza-clipboard-key  \0"))]);
        await harness.State.PasteApiKeyFromClipboardAsync(ct);
        Assert.Equal("AIza-clipboard-key", harness.State.ApiKey);
        Assert.Equal("••••-key", harness.State.MaskedApiKey);

        harness.GeminiClient.VerifyApiKeyHandler = (_, _, _) => Task.FromResult<IReadOnlyList<string>>(
            ["gemini-2.5-pro", "gemini-2.5-flash-tts", "gemini-embedding-001", GeminiModelInfo.DefaultModelId]);
        await harness.State.VerifyAndSaveApiKeyAsync(ct);

        Assert.True(harness.State.IsApiKeySaved);
        Assert.True(harness.State.HasReadyEngine);
        Assert.Equal("AIza-clipboard-key", harness.SecretStore.LoadApiKey());

        // Non-audio models (tts, embedding) are excluded from SelectableGeminiModels, and default model comes first.
        Assert.Equal([GeminiModelInfo.DefaultModelId, "gemini-2.5-pro"], harness.State.SelectableGeminiModels);

        harness.State.SelectModelCommand.Execute("gemini-2.5-pro");
        Assert.Equal("gemini-2.5-pro", harness.State.SelectedModelId);
        Assert.Equal("gemini-2.5-pro", harness.State.EffectiveModelId);

        // Selecting a non-audio model normalizes back to TranscriptionModelId.
        harness.State.SelectModel("gemini-2.5-flash-tts");
        Assert.Equal(GeminiModelInfo.TranscriptionModelId, harness.State.EffectiveModelId);

        harness.State.ReplaceApiKeyCommand.Execute(null);
        Assert.Equal(string.Empty, harness.State.ApiKey);
        Assert.False(harness.State.IsApiKeySaved);
        Assert.Null(harness.SecretStore.LoadApiKey());
        Assert.Empty(harness.State.FetchedRemoteModels);
    }

    /// <summary>Verifies local Open Source ASR + local LLM and Ollama pipelines skip Opus encoding and record $0.00 cost.</summary>
    [Fact(Timeout = 5000)]
    public async Task LocalOpenSourcePipelineSkipsOpusEncodingAndFormatsWithLocalLlmOrOllama()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using StateTestHarness harness = new(initialApiKey: null);
        await harness.State.InitializeAsync(ct);
        harness.State.AutoPasteIntoActiveApp = false;
        harness.State.TranscriptionSource = TranscriptionSource.LocalOpenSource;
        harness.State.FormatterSource = FormatterSource.LocalLLM;

        LocalModelEntry asr = harness.State.SpeechModelsInCatalog.First(static m => m.Role == LocalModelRole.Asr);
        LocalModelEntry llm = harness.State.LlmModelsInCatalog[0];
        await harness.State.StartModelDownloadAsync(asr, ct);
        await harness.State.StartModelDownloadAsync(llm, ct);

        harness.AudioEncoder.ExceptionToThrow = new InvalidOperationException("Opus encoder must not be called for local WAV ASR");

        harness.State.SelectedMode = OutputMode.Polish;
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Single(harness.LocalEngineSupervisor.TranscribeCalls);
        Assert.Single(harness.LocalEngineSupervisor.FormatCalls);
        Assert.Equal("local spoken text [local]", harness.State.History[0].DisplayedText);
        Assert.Equal(asr.Name, harness.State.History[0].ModelId);
        Assert.Equal(0.0, harness.State.History[0].EstimatedCostUsd);

        // Switch formatter to Ollama and verify /api/tags + /api/chat routing.
        await harness.State.RefreshOllamaModelsAsync(ct);
        Assert.Equal(["qwen3:1.7b", "llama3.2:3b"], harness.State.OllamaAvailableModels);
        Assert.Equal("qwen3:1.7b", harness.State.OllamaModelName);

        harness.State.FormatterSource = FormatterSource.Ollama;
        harness.State.ProcessCapturedAudio(StateTestHarness.MakeSpeechCapture());
        Assert.True(await harness.State.WaitForPendingDictationsAsync(TimeSpan.FromSeconds(5), ct));

        Assert.Single(harness.OllamaFormatter.FormatCalls);
        Assert.Equal("local spoken text [ollama:qwen3:1.7b]", harness.State.History[0].DisplayedText);

        // Custom GGUF import + unload timeout sync + delete cleanup.
        LocalModelEntry? imported = harness.State.ImportCustomGguf(@"C:\models\CustomWhisper.gguf", LocalModelRole.Asr);
        Assert.NotNull(imported);
        Assert.Equal(imported!.Id, harness.State.SelectedLocalAsrModelId);

        harness.State.EngineUnloadTimeout = EngineUnloadTimeout.Immediately;
        Assert.Contains(EngineUnloadTimeout.Immediately, harness.LocalEngineSupervisor.UpdatedTimeouts);

        harness.State.DeleteDownloadedModel(asr);
        Assert.Contains(harness.LocalModelStore.DeletedEntries, e => e.Id == asr.Id);
    }
}
