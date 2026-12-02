using System.Reflection;
using System.Reflection.Emit;
using System.Text.Json;
using Svaram.AI;
using Svaram.Models;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Verifies compose request shapes, compose.ts clipping limits, category header mapping, client key provider, and User-Agent format.</summary>
public sealed class ComposeRequestContractTests
{
    /// <summary>Verifies dictate, smart_transform, and transform requests serialize into valid compose.ts payloads without prompt or generationConfig fields.</summary>
    [Fact]
    public void RequestBuildersProduceValidComposePayloadsForAllKinds()
    {
        byte[] aacBytes = Enumerable.Range(0, 128).Select(i => (byte)(i & 0xFF)).ToArray();
        ActiveAppContext ctx = new(
            appName: "Cursor",
            bundleId: "cursor.exe",
            category: "Code / IDE",
            windowTitle: "Program.cs",
            documentName: "Sources/Program.cs",
            selectedText: "var x = 1;",
            surroundingText: "void Run() {}");

        foreach (OutputMode mode in OutputModeExtensions.AllCases)
        {
            ComposeRequest dictate = ComposeRequest.Dictate(
                audioData: aacBytes,
                mimeType: "audio/aac",
                mode: mode,
                skipPolishing: mode == OutputMode.Direct,
                appContext: ctx,
                dictionaryTerms: ["Svaram", "Fastify"],
                customInstruction: "Keep symbols exact.",
                includeCursorContext: true,
                enableDynamicPersona: true,
                audioDurationSeconds: 4.5);

            Assert.Equal(ComposeKind.Dictate, dictate.Kind);
            string json = dictate.ToJsonString();
            (bool ok, string? err) = ComposeContractValidator.ValidateComposeBody(json);
            Assert.True(ok, err);

            using JsonDocument doc = JsonDocument.Parse(json);
            Assert.Equal("dictate", doc.RootElement.GetProperty("kind").GetString());
            Assert.Equal(mode.ToRawValue(), doc.RootElement.GetProperty("params").GetProperty("mode").GetString());
            Assert.Equal("audio/aac", doc.RootElement.GetProperty("audio").GetProperty("mimeType").GetString());
            Assert.Equal(Convert.ToBase64String(aacBytes), doc.RootElement.GetProperty("audio").GetProperty("data").GetString());
        }

        ComposeRequest smartTransform = ComposeRequest.SmartTransform(
            sourceText: "deploy the release today",
            appContext: ctx,
            dictionaryTerms: ["Svaram"],
            includeCursorContext: true,
            enableDynamicPersona: false);
        Assert.Equal(ComposeKind.SmartTransform, smartTransform.Kind);
        string smartJson = smartTransform.ToJsonString();
        (bool smartOk, string? smartErr) = ComposeContractValidator.ValidateComposeBody(smartJson);
        Assert.True(smartOk, smartErr);
        using (JsonDocument doc = JsonDocument.Parse(smartJson))
        {
            Assert.Equal("smart_transform", doc.RootElement.GetProperty("kind").GetString());
            Assert.False(doc.RootElement.TryGetProperty("audio", out _));
        }

        ComposeRequest transform = ComposeRequest.Transform(
            sourceText: "we need like two weeks",
            targetMode: OutputMode.Formal,
            customInstruction: "Keep it concise.",
            appContext: ctx,
            dictionaryTerms: ["Svaram"],
            includeCursorContext: false,
            enableDynamicPersona: true);
        Assert.Equal(ComposeKind.Transform, transform.Kind);
        string transformJson = transform.ToJsonString();
        (bool transformOk, string? transformErr) = ComposeContractValidator.ValidateComposeBody(transformJson);
        Assert.True(transformOk, transformErr);
        using (JsonDocument doc = JsonDocument.Parse(transformJson))
        {
            Assert.Equal("transform", doc.RootElement.GetProperty("kind").GetString());
            Assert.Equal("formal", doc.RootElement.GetProperty("params").GetProperty("mode").GetString());
            Assert.False(doc.RootElement.GetProperty("params").GetProperty("includeCursorContext").GetBoolean());
            Assert.Equal(string.Empty, doc.RootElement.GetProperty("params").GetProperty("appContext").GetProperty("selectedText").GetString());
            Assert.False(doc.RootElement.TryGetProperty("audio", out _));
        }
    }

    /// <summary>Verifies every field clips to compose.ts limits without splitting surrogate pairs and handles Unicode (Hindi, Telugu, emoji, combining marks).</summary>
    [Fact]
    public void OversizedAndUnicodeFieldsClipToComposeLimitsSafely()
    {
        byte[] wavBytes = Enumerable.Repeat((byte)0x41, 1500).ToArray();

        // Place an emoji surrogate pair right across the 200, 500, 8000, and 40000 boundaries.
        string prefix199 = new string('a', 199) + "🚀tail";
        string prefix59 = new string('b', 59) + "🚀tail";
        string prefix499 = new string('c', 499) + "🚀tail";
        string prefix7999 = string.Concat(Enumerable.Repeat("न", 7999)) + "🚀" + "e\u0301తెలుగు";
        string prefix39999 = string.Concat(Enumerable.Repeat("త", 39999)) + "🚀" + "नमस्ते";
        string[] bigTerms = Enumerable.Range(0, 450)
            .Select(i => i == 0 ? new string('d', 119) + "🚀overflow" : $"term_{i}_{new string('x', 130)}")
            .ToArray();

        ActiveAppContext hugeContext = new(
            appName: prefix199,
            bundleId: prefix199,
            category: prefix59,
            windowTitle: prefix499,
            documentName: prefix499,
            selectedText: prefix7999,
            surroundingText: prefix7999,
            isSecureField: false);

        ComposeRequest dictate = ComposeRequest.Dictate(
            audioData: wavBytes,
            mimeType: "AUDIO/WAV",
            mode: OutputMode.Polish,
            appContext: hugeContext,
            dictionaryTerms: bigTerms,
            customInstruction: prefix7999,
            audioDurationSeconds: -5.0);

        string dictateJson = dictate.ToJsonString();
        (bool ok1, string? err1) = ComposeContractValidator.ValidateComposeBody(dictateJson);
        Assert.True(ok1, err1);

        Assert.Equal(199, dictate.Params.AppContext.AppName.Length);
        Assert.Equal(59, dictate.Params.AppContext.Category.Length);
        Assert.Equal(499, dictate.Params.AppContext.WindowTitle.Length);
        Assert.Equal(7999, dictate.Params.AppContext.SelectedText.Length);
        Assert.Equal(7999, dictate.Params.CustomInstruction.Length);
        Assert.Equal(400, dictate.Params.DictionaryTerms.Count);
        Assert.Equal(119, dictate.Params.DictionaryTerms[0].Length);
        Assert.All(dictate.Params.DictionaryTerms, t => Assert.True(t.Length <= 120));
        Assert.Null(dictate.Params.AudioDurationSeconds);

        ComposeRequest transform = ComposeRequest.Transform(
            sourceText: prefix39999,
            targetMode: OutputMode.ShortForm,
            customInstruction: prefix7999,
            appContext: hugeContext,
            dictionaryTerms: bigTerms);
        string transformJson = transform.ToJsonString();
        (bool ok2, string? err2) = ComposeContractValidator.ValidateComposeBody(transformJson);
        Assert.True(ok2, err2);
        Assert.Equal(39999, transform.Params.SourceText!.Length);
        Assert.False(char.IsHighSurrogate(transform.Params.SourceText[^1]));

        // Non-finite durations normalize to null.
        ComposeRequest nanDur = ComposeRequest.Dictate(wavBytes, audioDurationSeconds: double.NaN);
        ComposeRequest infDur = ComposeRequest.Dictate(wavBytes, audioDurationSeconds: double.PositiveInfinity);
        Assert.Null(nanDur.Params.AudioDurationSeconds);
        Assert.Null(infDur.Params.AudioDurationSeconds);

        // Secure fields clear selectedText and surroundingText before serialization.
        ActiveAppContext secureCtx = new(
            appName: "1Password",
            bundleId: "1password.exe",
            category: "General",
            windowTitle: "Vault",
            selectedText: "TOP_SECRET_PASSWORD",
            surroundingText: "SECRET_NEIGHBOR",
            isSecureField: true);
        ComposeRequest secureReq = ComposeRequest.Dictate(wavBytes, appContext: secureCtx);
        Assert.Equal(string.Empty, secureReq.Params.AppContext.SelectedText);
        Assert.Equal(string.Empty, secureReq.Params.AppContext.SurroundingText);
        Assert.True(secureReq.Params.AppContext.IsSecureField);
    }

    /// <summary>Verifies all supported audio MIME types and rejection of unsupported MIME types or empty inputs.</summary>
    [Fact]
    public void AudioMimeTypesAndBuilderGuardsValidateStrictContract()
    {
        byte[] sampleAudio = Enumerable.Repeat((byte)0x55, 80).ToArray();
        foreach (string mime in new[] { "audio/wav", "audio/aac", "audio/mp4", "audio/ogg", "audio/webm", "audio/mpeg" })
        {
            ComposeRequest req = ComposeRequest.Dictate(sampleAudio, mimeType: mime);
            (bool ok, string? err) = ComposeContractValidator.ValidateComposeBody(req.ToJsonString());
            Assert.True(ok, $"{mime}: {err}");
        }

        Assert.Throws<ArgumentException>(() => ComposeRequest.Dictate(sampleAudio, mimeType: "video/mp4"));
        Assert.Throws<ArgumentException>(() => ComposeRequest.Dictate(new byte[10], mimeType: "audio/aac"));
        Assert.Throws<ArgumentException>(() => new ComposeAudioPayload("audio/wav", new string('!', 64)));
        Assert.Throws<ArgumentException>(() => new ComposeAudioPayload("audio/wav", "abc"));
        Assert.Throws<ArgumentException>(() => ComposeRequest.SmartTransform("   "));
        Assert.Throws<ArgumentException>(() => ComposeRequest.Transform("", OutputMode.Formal));
        Assert.Throws<ArgumentException>(() => ComposeRequest.SmartTransform(new string(' ', 40_000) + "clipped"));
        Assert.Throws<ArgumentException>(() => ComposeRequest.Transform(new string(' ', 40_000) + "clipped", OutputMode.Formal));
        Assert.Equal(string.Empty, ComposeRequest.Clip("🚀", 1));
    }

    /// <summary>Verifies AppCategoryHeader maps every Svaram category and inferred browser category to usage-meter.ts values.</summary>
    [Theory]
    [InlineData("Code / IDE", "code")]
    [InlineData("AI Assistant", "ai_assistant")]
    [InlineData("Email", "email")]
    [InlineData("Messaging / Chat", "chat")]
    [InlineData("Notes / Docs", "notes")]
    [InlineData("General", "general")]
    [InlineData("Studio", "general")]
    [InlineData("", "general")]
    [InlineData(null, "general")]
    [InlineData("code", "code")]
    [InlineData("ai_assistant", "ai_assistant")]
    [InlineData("email", "email")]
    [InlineData("chat", "chat")]
    [InlineData("notes", "notes")]
    [InlineData("general", "general")]
    public void AppCategoryHeaderMapsEveryCategoryToUsageMeterValue(string? category, string expected)
    {
        string mapped = AppCategoryHeader.FromCategory(category);
        Assert.Equal(expected, mapped);
        Assert.True(ComposeContractValidator.IsValidUsageCategoryHeader(mapped));
    }

    /// <summary>Verifies AppCategoryHeader.FromContext uses EffectiveCategory for browser tabs like Chrome + Gmail.</summary>
    [Fact]
    public void AppCategoryHeaderUsesEffectiveCategoryFromContext()
    {
        ActiveAppContext chromeGmail = new(
            appName: "Google Chrome",
            bundleId: "chrome.exe",
            category: "General",
            windowTitle: "Inbox - Gmail");
        Assert.Equal("email", AppCategoryHeader.FromContext(chromeGmail));

        ActiveAppContext studio = ActiveAppContext.Studio;
        Assert.Equal("general", AppCategoryHeader.FromContext(studio));
        Assert.Equal("general", AppCategoryHeader.FromContext(null));
    }

    /// <summary>Verifies AssemblyClientKeyProvider prefers SVARAM_CLIENT_KEY env var over SvaramClientKey assembly metadata and trims whitespace, matching macOS.</summary>
    [Fact]
    [Trait("Parity", "GeminiService.bundledClientKey")]
    public void AssemblyClientKeyProviderPrefersEnvironmentVariableThenAssemblyMetadata()
    {
        Assembly asmWithKey = CreateAssemblyWithClientKey("  meta-client-key  ");
        Assembly asmBlankKey = CreateAssemblyWithClientKey("   ");
        Assembly asmNoKey = typeof(ComposeRequestContractTests).Assembly;

        AssemblyClientKeyProvider envWins = new(
            asmWithKey,
            name => name == "SVARAM_CLIENT_KEY" ? "  env-client-key  " : null);
        Assert.Equal("env-client-key", envWins.GetClientKey());

        AssemblyClientKeyProvider blankEnvFallsBackToMeta = new(
            asmWithKey,
            name => name == "SVARAM_CLIENT_KEY" ? "   " : null);
        Assert.Equal("meta-client-key", blankEnvFallsBackToMeta.GetClientKey());

        AssemblyClientKeyProvider missingEnvFallsBackToMeta = new(
            asmWithKey,
            _ => null);
        Assert.Equal("meta-client-key", missingEnvFallsBackToMeta.GetClientKey());

        AssemblyClientKeyProvider noMetaUsesEnv = new(
            asmNoKey,
            name => name == "SVARAM_CLIENT_KEY" ? "env-only-key" : null);
        Assert.Equal("env-only-key", noMetaUsesEnv.GetClientKey());

        AssemblyClientKeyProvider blankEverywhere = new(
            asmBlankKey,
            _ => "   ");
        Assert.Null(blankEverywhere.GetClientKey());

        AssemblyClientKeyProvider missingEverywhere = new(
            asmNoKey,
            _ => null);
        Assert.Null(missingEverywhere.GetClientKey());
    }

    /// <summary>Verifies User-Agent formatting matches Svaram/&lt;version&gt; (Windows; &lt;x64|arm64&gt;) and X-Svaram-Client-Version satisfies usage-meter.ts.</summary>
    [Fact]
    public void UserAgentAndClientVersionHeadersMatchSpecification()
    {
        Assembly dynamicAsm = CreateAssemblyWithVersion("2.0.0+abcdef123", new Version(2, 0, 0, 0));
        Assembly prereleaseAsm = CreateAssemblyWithVersion("1.3.0-beta.1+sha", new Version(1, 3, 0, 0));
        Assembly invalidInfoAsm = CreateAssemblyWithVersion("not-a-semver", new Version(2, 4, 6, 0));
        Assembly emptyAsm = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName($"EmptyVer_{Guid.NewGuid():N}"), AssemblyBuilderAccess.Run);

        string x64Ua = ComposeClient.FormatUserAgent(dynamicAsm, "x64");
        string arm64Ua = ComposeClient.FormatUserAgent(dynamicAsm, "arm64");
        string clientVersion = ComposeClient.ResolveClientVersion(dynamicAsm);

        Assert.Equal("Svaram/2.0.0 (Windows; x64)", x64Ua);
        Assert.Equal("Svaram/2.0.0 (Windows; arm64)", arm64Ua);
        Assert.Equal("2.0.0", clientVersion);
        Assert.Equal("1.3.0", ComposeClient.ResolveClientVersion(prereleaseAsm));
        Assert.Equal("2.4.6", ComposeClient.ResolveClientVersion(invalidInfoAsm));
        Assert.Equal("2.0.0", ComposeClient.ResolveClientVersion(emptyAsm));
        Assert.True(ComposeContractValidator.IsValidClientVersionHeader(clientVersion));

        using ComposeClient prodDefaults = new();
        Assert.Equal(ComposeClient.DefaultBaseUri, prodDefaults.BaseUri);
    }

    /// <summary>Verifies source-generated ComposeJsonContext round-trips all ComposeRequest kinds and rejects invalid ComposeKind tokens.</summary>
    [Fact]
    public void SourceGeneratedContextRoundTripsAllComposeRequestsAndRejectsInvalidKind()
    {
        byte[] audio = Enumerable.Repeat((byte)0x33, 80).ToArray();
        ComposeRequest[] requests =
        [
            ComposeRequest.Dictate(audio, "audio/ogg", OutputMode.StructuredPrompt, audioDurationSeconds: 2.5),
            ComposeRequest.SmartTransform("hello world"),
            ComposeRequest.Transform("hello world", OutputMode.Formal, "Be polite."),
        ];

        foreach (ComposeRequest req in requests)
        {
            string json = req.ToJsonString();
            ComposeRequest? roundTripped = JsonSerializer.Deserialize(json, ComposeJsonContext.Default.ComposeRequest);
            Assert.NotNull(roundTripped);
            Assert.Equal(req.Kind, roundTripped.Kind);
            Assert.Equal(req.Params.Mode, roundTripped.Params.Mode);
            Assert.Equal(req.Params.SourceText, roundTripped.Params.SourceText);
            Assert.Equal(req.Audio?.MimeType, roundTripped.Audio?.MimeType);
            Assert.Equal(req.Audio?.Data, roundTripped.Audio?.Data);
        }

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("123", ComposeJsonContext.Default.ComposeKind));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize("\"chat\"", ComposeJsonContext.Default.ComposeKind));
    }

    private static AssemblyBuilder CreateAssemblyWithClientKey(string clientKey)
    {
        AssemblyName name = new($"TestKeyAsm_{Guid.NewGuid():N}");
        ConstructorInfo attrCtor = typeof(AssemblyMetadataAttribute).GetConstructor([typeof(string), typeof(string)])!;
        CustomAttributeBuilder builder = new(attrCtor, ["SvaramClientKey", clientKey]);
        return AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run, [builder]);
    }

    private static AssemblyBuilder CreateAssemblyWithVersion(string informationalVersion, Version assemblyVersion)
    {
        AssemblyName name = new($"TestVerAsm_{Guid.NewGuid():N}") { Version = assemblyVersion };
        ConstructorInfo infoCtor = typeof(AssemblyInformationalVersionAttribute).GetConstructor([typeof(string)])!;
        CustomAttributeBuilder infoBuilder = new(infoCtor, [informationalVersion]);
        return AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run, [infoBuilder]);
    }
}
