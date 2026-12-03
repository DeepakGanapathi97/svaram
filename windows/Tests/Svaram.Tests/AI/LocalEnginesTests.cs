using System.Net;
using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Verifies LocalTextPromptHelper, OllamaFormatterService loopback &amp; formatting, and LocalEngineSupervisor safety guards.</summary>
public sealed class LocalEnginesTests
{
    /// <summary>Verifies prompt filtering, think-tag stripping, JSON extraction, star sanitization, and vocabulary dump protection.</summary>
    [Fact]
    public void LocalTextPromptHelperFiltersVocabularyStripsThinkBlocksAndGuardsDumps()
    {
        (string sysPrompt, string userPrompt) = LocalTextPromptHelper.BuildSystemAndUserPrompts(
            sourceText: "um okay so talk to svaram team about release",
            targetMode: OutputMode.Polish,
            appContext: new ActiveAppContext("Slack", "slack.exe", "Messaging / Chat"),
            dictionaryTerms: ["Svaram", "UnrelatedCustomBrandXYZ", "PostgreSQL"]);

        Assert.Contains("Slack", sysPrompt, StringComparison.Ordinal);
        Assert.Contains("Svaram", sysPrompt, StringComparison.Ordinal);
        Assert.DoesNotContain("UnrelatedCustomBrandXYZ", sysPrompt, StringComparison.Ordinal);
        Assert.DoesNotContain("PostgreSQL", sysPrompt, StringComparison.Ordinal);
        Assert.Contains("um okay so talk to svaram team about release", userPrompt, StringComparison.Ordinal);

        (string parsed, string tag) = LocalTextPromptHelper.ParseFormattedOutput(
            rawResponse: "<think>internal reasoning</think>\n{\"formatted_text\":\"**Talk to Svaram** about release.\",\"decision\":\"Chat Message\"}",
            sourceText: "talk to svaram about release",
            targetMode: OutputMode.SmartContextual,
            dictionaryTerms: ["Svaram", "UnrelatedCustomBrandXYZ"]);

        Assert.Equal("Talk to Svaram about release.", parsed);
        Assert.Equal("Chat Message", tag);

        // Standalone vocabulary dump from small local LLM falls back to cleaned spoken text without unrelated vocabulary.
        (string fallback, _) = LocalTextPromptHelper.ParseFormattedOutput(
            rawResponse: "Svaram, PostgreSQL, UnrelatedCustomBrandXYZ",
            sourceText: "please check the calendar invite for friday",
            targetMode: OutputMode.Polish,
            dictionaryTerms: ["Svaram", "PostgreSQL", "UnrelatedCustomBrandXYZ"]);

        Assert.DoesNotContain("PostgreSQL", fallback, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UnrelatedCustomBrandXYZ", fallback, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Verifies Ollama loopback URI validation, /api/tags parsing, /api/chat formatting, and HTTP error handling.</summary>
    [Fact(Timeout = 5000)]
    public async Task OllamaFormatterEnforcesLoopbackOnlyAndFormatsResponsesCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Assert.NotNull(OllamaFormatterService.ValidatedLocalhostUri("http://127.0.0.1:11434"));
        Assert.NotNull(OllamaFormatterService.ValidatedLocalhostUri("http://localhost:11434"));
        Assert.NotNull(OllamaFormatterService.ValidatedLocalhostUri("http://[::1]:11434"));
        Assert.Null(OllamaFormatterService.ValidatedLocalhostUri("https://remote.example.com:11434"));
        Assert.Null(OllamaFormatterService.ValidatedLocalhostUri("http://192.168.1.25:11434"));
        Assert.Null(OllamaFormatterService.ValidatedLocalhostUri("http://user:pass@127.0.0.1:11434"));
        Assert.Null(OllamaFormatterService.ValidatedLocalhostUri("file:///etc/passwd"));

        TestTimeProvider time = new();
        int step = 0;
        using FakeHttpMessageHandler handler = new(time, (_, req) =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("/api/tags", StringComparison.Ordinal))
            {
                return step == 0
                    ? ScriptedHttpResponse.Json(HttpStatusCode.OK, """{"models":[{"name":"llama3.2:3b"},{"name":"gemma3:4b"}]}""")
                    : ScriptedHttpResponse.Json(HttpStatusCode.ServiceUnavailable, "{}");
            }

            Assert.Contains("\"think\":false", req.BodyText, StringComparison.Ordinal);
            return ScriptedHttpResponse.Json(
                HttpStatusCode.OK,
                """{"message":{"role":"assistant","content":"<think>drafting</think>Team standup moved to 10 AM."}}""");
        });

        using OllamaFormatterService ollama = new(handler);
        IReadOnlyList<string> models = await ollama.ListModelsAsync("http://127.0.0.1:11434", ct);
        Assert.Equal(["gemma3:4b", "llama3.2:3b"], models);

        (string directOut, string directTag) = await ollama.FormatTextAsync(
            "raw spoken line",
            "http://localhost:11434",
            "gemma3:4b",
            OutputMode.Direct,
            cancellationToken: ct);
        Assert.Equal("raw spoken line", directOut);
        Assert.Equal("Direct Transcript", directTag);

        (string formatted, string tag) = await ollama.FormatTextAsync(
            "um team standup moved to ten am",
            "http://localhost:11434",
            "gemma3:4b",
            OutputMode.Polish,
            cancellationToken: ct);
        Assert.Equal("Team standup moved to 10 AM.", formatted);
        Assert.Equal("Polish", tag);

        step = 1;
        await Assert.ThrowsAsync<LocalEngineException>(() => ollama.ListModelsAsync("http://127.0.0.1:11434", ct));
        await Assert.ThrowsAsync<LocalEngineException>(() => ollama.ListModelsAsync("https://evil.example.com", ct));
        await Assert.ThrowsAsync<LocalEngineException>(() =>
            ollama.FormatTextAsync("hello", "http://127.0.0.1:11434", "", OutputMode.Polish, cancellationToken: ct));
    }

    /// <summary>Verifies missing helper binary errors, unload timeout updates, and safe disposal without launching external processes.</summary>
    [Fact(Timeout = 5000)]
    public async Task LocalEngineSupervisorGuardsMissingBinariesCleanly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string nonexistentEngine = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "svaram-engine.exe");
        string nonexistentLlama = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "llama-completion.exe");

        using LocalEngineSupervisor supervisor = new(
            engineBinaryPath: nonexistentEngine,
            llamaBinaryPath: nonexistentLlama,
            timeProvider: new TestTimeProvider());

        Assert.False(supervisor.IsEngineBinaryAvailable);
        Assert.False(supervisor.IsLocalLlmExecutableAvailable);

        await supervisor.UpdateUnloadTimeoutAsync(EngineUnloadTimeout.Immediately);
        await supervisor.UpdateUnloadTimeoutAsync(EngineUnloadTimeout.Never);
        await supervisor.UnloadImmediatelyAsync();

        await Assert.ThrowsAsync<LocalEngineException>(() =>
            supervisor.TranscribeAudioAsync(new byte[] { 1, 2, 3, 4 }, "missing.gguf", cancellationToken: ct));

        await Assert.ThrowsAsync<LocalEngineException>(() =>
            supervisor.FormatWithLocalLlmAsync("hello", "missing.gguf", OutputMode.Polish, cancellationToken: ct));
    }
}
