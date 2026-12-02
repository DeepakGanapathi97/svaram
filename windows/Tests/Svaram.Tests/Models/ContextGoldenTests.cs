using System.Text.Json;
using FsCheck.Xunit;
using Svaram.Models;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.Models;

/// <summary>Verifies ActiveAppContext categorization, browser detection, and surface inference against macOS goldens.</summary>
public sealed class ContextGoldenTests
{
    private static readonly HashSet<string> ValidCategories =
    [
        "Code / IDE",
        "AI Assistant",
        "Email",
        "Messaging / Chat",
        "Notes / Docs",
        "General",
    ];

    /// <summary>Asserts all 134 categorize cases and 64 context evaluations in context.json match C# byte for byte.</summary>
    [Fact]
    [Trait("Parity", "ModelsAndPricingTests.activeAppContextAndCodable")]
    public void ContextCategorizeAndEvaluationsMatchGoldenFixtureByteForByte()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("context.json.gz");
        JsonElement root = doc.RootElement;

        JsonElement[] categorizeCases = root.GetProperty("categorizeCases").EnumerateArray().ToArray();
        Assert.Equal(134, categorizeCases.Length);

        foreach (JsonElement item in categorizeCases)
        {
            string bundleId = item.GetProperty("bundleId").GetString()!;
            string appName = item.GetProperty("appName").GetString()!;
            string expected = item.GetProperty("expected").GetString()!;

            string actual = ActiveAppContext.Categorize(bundleId, appName);
            Assert.Equal(expected, actual);
        }

        JsonElement[] evalCases = root.GetProperty("contextEvaluations").EnumerateArray().ToArray();
        Assert.Equal(64, evalCases.Length);

        foreach (JsonElement item in evalCases)
        {
            string caseId = item.GetProperty("id").GetString()!;
            string ctxJson = item.GetProperty("context").GetRawText();
            ActiveAppContext? context = JsonSerializer.Deserialize(ctxJson, SvaramJsonContext.Default.ActiveAppContext);
            Assert.NotNull(context);

            string expectedEffectiveCategory = item.GetProperty("expectedEffectiveCategory").GetString()!;
            string expectedInferredSurface = item.GetProperty("expectedInferredSurface").GetString()!;
            bool expectedIsBrowserApp = item.GetProperty("expectedIsBrowserApp").GetBoolean();

            Assert.True(
                string.Equals(expectedEffectiveCategory, context.EffectiveCategory, StringComparison.Ordinal),
                $"Case '{caseId}': expected EffectiveCategory '{expectedEffectiveCategory}', got '{context.EffectiveCategory}'.");
            Assert.True(
                string.Equals(expectedInferredSurface, context.InferredSurface, StringComparison.Ordinal),
                $"Case '{caseId}': expected InferredSurface '{expectedInferredSurface}', got '{context.InferredSurface}'.");
            Assert.True(
                expectedIsBrowserApp == context.IsBrowserApp,
                $"Case '{caseId}': expected IsBrowserApp={expectedIsBrowserApp}, got {context.IsBrowserApp}.");
        }
    }

    /// <summary>Verifies ActiveAppContext presets, WithoutCursorContext, and legacy JSON decoding defaults.</summary>
    [Fact]
    [Trait("Parity", "ModelsAndPricingTests.activeAppContextAndCodable")]
    public void PresetsWithoutCursorContextAndLegacyJsonDecodeMatchMacOS()
    {
        Assert.Equal("Mac", ActiveAppContext.Empty.AppName);
        Assert.Equal("General", ActiveAppContext.Empty.Category);
        Assert.Equal("Svaram Studio", ActiveAppContext.Studio.AppName);
        Assert.Equal("com.deepakganapathi.svaram.studio", ActiveAppContext.Studio.BundleId);
        Assert.Equal("Studio", ActiveAppContext.Studio.Category);

        ActiveAppContext full = new(
            appName: "Cursor",
            bundleId: "com.anysphere.cursor",
            category: "Code / IDE",
            windowTitle: "Main.cs",
            documentName: "Sources/Main.cs",
            selectedText: "var x = 1;",
            surroundingText: "var y = 2;",
            isSecureField: true,
            processIdentifier: 42);

        ActiveAppContext stripped = full.WithoutCursorContext();
        Assert.Equal("Cursor", stripped.AppName);
        Assert.Equal("com.anysphere.cursor", stripped.BundleId);
        Assert.Equal("Code / IDE", stripped.Category);
        Assert.Equal(42, stripped.ProcessIdentifier);
        Assert.Equal(string.Empty, stripped.WindowTitle);
        Assert.Equal(string.Empty, stripped.DocumentName);
        Assert.Equal(string.Empty, stripped.SelectedText);
        Assert.Equal(string.Empty, stripped.SurroundingText);
        Assert.False(stripped.IsSecureField);

        const string legacyJson = """{"appName":"Cursor","bundleId":"com.anysphere.cursor","category":"Code / IDE","selectedText":"let x = 1","surroundingText":"func run()","processIdentifier":42}""";
        ActiveAppContext? decoded = JsonSerializer.Deserialize(legacyJson, SvaramJsonContext.Default.ActiveAppContext);
        Assert.NotNull(decoded);
        Assert.Equal("Cursor", decoded.AppName);
        Assert.Equal(string.Empty, decoded.WindowTitle);
        Assert.Equal(string.Empty, decoded.DocumentName);
        Assert.False(decoded.IsSecureField);
        Assert.Equal("let x = 1", decoded.SelectedText);

        ActiveAppContext? emptyObj = JsonSerializer.Deserialize("{}", SvaramJsonContext.Default.ActiveAppContext);
        Assert.NotNull(emptyObj);
        Assert.Equal(ActiveAppContext.Empty, emptyObj);
    }

    /// <summary>Verifies browser and surface heuristics handle Unicode Hindi, Telugu, emoji, and combining marks.</summary>
    [Fact]
    public void EffectiveCategoryAndInferredSurfaceHandleUnicodeAndMaximumInputs()
    {
        string longTitle = new string('अ', 4000) + " — ChatGPT " + "తెలుగు 🚀 e\u0301";
        ActiveAppContext ctx = new(
            appName: "Google Chrome",
            bundleId: "chrome.exe",
            category: "General",
            windowTitle: longTitle);

        Assert.True(ctx.IsBrowserApp);
        Assert.Equal("AI Assistant", ctx.EffectiveCategory);
        Assert.Contains($"[Browser Tab: {longTitle}]", ctx.InferredSurface, StringComparison.Ordinal);
    }

    /// <summary>Property test verifying Categorize never throws, is deterministic, and always returns a valid category.</summary>
    [Property(MaxTest = 1000)]
    public void CategorizePropertyNeverThrowsIsStableAndReturnsValidCategory(string? bundleId, string? appName)
    {
        string b = bundleId ?? string.Empty;
        string a = appName ?? string.Empty;

        string first = ActiveAppContext.Categorize(b, a);
        string second = ActiveAppContext.Categorize(b, a);

        Assert.Equal(first, second);
        Assert.Contains(first, ValidCategories);
    }

    /// <summary>Property test verifying EffectiveCategory, InferredSurface, and IsBrowserApp never throw and are stable.</summary>
    [Property(MaxTest = 1000)]
    public void ContextEvaluationPropertiesNeverThrowAndAreStable(
        string? appName,
        string? bundleId,
        string? category,
        string? windowTitle,
        string? documentName)
    {
        ActiveAppContext ctx = new(
            appName: appName ?? string.Empty,
            bundleId: bundleId ?? string.Empty,
            category: category ?? string.Empty,
            windowTitle: windowTitle ?? string.Empty,
            documentName: documentName ?? string.Empty);

        Assert.Equal(ctx.EffectiveCategory, ctx.EffectiveCategory);
        Assert.Equal(ctx.InferredSurface, ctx.InferredSurface);
        Assert.Equal(ctx.IsBrowserApp, ctx.IsBrowserApp);
        Assert.False(string.IsNullOrEmpty(ctx.InferredSurface));
    }
}
