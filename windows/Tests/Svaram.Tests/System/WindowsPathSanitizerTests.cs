using System.Text.Json;
using FsCheck.Xunit;
using Svaram.SystemServices;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.SystemServices;

/// <summary>
/// Pins Windows path sanitization in <see cref="ContextSanitizer.SanitizeDocumentName"/> including
/// intentional divergence from macOS goldens <c>sanitizeDocumentNameCases[30]</c> and
/// <c>sanitizeDocumentNameCases[31]</c> in <c>context.json.gz</c>.
/// </summary>
public sealed class WindowsPathSanitizerTests
{
    /// <summary>
    /// Pins updated expected values for context.json.gz goldens <c>sanitizeDocumentNameCases[30]</c>
    /// and <c>sanitizeDocumentNameCases[31]</c> so usernames never leak from Windows drive paths.
    /// </summary>
    [Fact]
    public void ContextGoldens30And31DropWindowsDriveAndUsernameComponents()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("context.json.gz");
        JsonElement[] docCases = doc.RootElement.GetProperty("sanitizeDocumentNameCases").EnumerateArray().ToArray();

        // context.json.gz golden ids: sanitizeDocumentNameCases[30] and sanitizeDocumentNameCases[31]
        JsonElement case30 = docCases[30];
        JsonElement case31 = docCases[31];

        string raw30 = case30.GetProperty("rawDocument").GetString()!;
        string raw31 = case31.GetProperty("rawDocument").GetString()!;

        Assert.Equal(@"C:\Users\Dev\Projects\svaram\App.cs", raw30);
        Assert.Equal(@"C:\Users\Dev\Projects\svaram\App.cs?token=1", raw31);

        // macOS URL(string:) returned "\Users\Dev\Projects\svaram\App.cs"; Windows keeps only last two components.
        Assert.Equal(@"\Users\Dev\Projects\svaram\App.cs", case30.GetProperty("expected").GetString());
        Assert.Equal(@"\Users\Dev\Projects\svaram\App.cs", case31.GetProperty("expected").GetString());

        Assert.Equal("svaram/App.cs", ContextSanitizer.SanitizeDocumentName(raw30));
        Assert.Equal("svaram/App.cs", ContextSanitizer.SanitizeDocumentName(raw31));
    }

    /// <summary>Verifies drive-letter paths, UNC paths, Windows file URLs, plain-path hashes, spaces, Unicode folders, and drive-only roots.</summary>
    [Theory]
    [InlineData(@"C:\Users\Dev\Projects\svaram\App.cs", "svaram/App.cs")]
    [InlineData(@"C:\Users\Dev\Projects\svaram\App.cs?token=1#section-2", "svaram/App.cs")]
    [InlineData(@"C:\Users\Dev\Projects\svaram\App.cs#section-2", "svaram/App.cs#section-2")]
    [InlineData(@"C:\Users\Dev\Projects\C#\App.cs", "C#/App.cs")]
    [InlineData(@"C:\Users\Dev\Projects\C#\App.cs?token=1#section-2", "C#/App.cs")]
    [InlineData(@"d:/Users/dev/Projects/C#/App.cs", "C#/App.cs")]
    [InlineData(@"\\fileserver\share\C#\App.cs", "C#/App.cs")]
    [InlineData(@"\\fileserver\C#", "C#")]
    [InlineData(@"Projects\C#\App.cs", "C#/App.cs")]
    [InlineData(@"C#\App.cs", "C#/App.cs")]
    [InlineData("Projects/C#/App.cs", "C#/App.cs")]
    [InlineData(@"C:\Users\अतिथि\C#\दस्तावेज़#1.md", "C#/दस्तावेज़#1.md")]
    [InlineData(@"C:\Users\name\C#\ఫైల్#2.txt", "C#/ఫైల్#2.txt")]
    [InlineData("\\\\fileserver\\share\\C#\\🚀#notes_e\u0301.md", "C#/🚀#notes_e\u0301.md")]
    [InlineData(@"d:/Users/dev/Projects/svaram/App.cs", "svaram/App.cs")]
    [InlineData(@"C:\App.cs", "App.cs")]
    [InlineData(@"C:\", "/")]
    [InlineData(@"C:/", "/")]
    [InlineData(@"d:\", "/")]
    [InlineData(@"C:\\\\", "/")]
    [InlineData(@"\\fileserver\Engineering\Projects\svaram\App.cs", "svaram/App.cs")]
    [InlineData(@"\\fileserver\share\App.cs", "share/App.cs")]
    [InlineData(@"\\fileserver\share\App.cs?token=secret#frag", "share/App.cs")]
    [InlineData(@"\\fileserver\share", "share")]
    [InlineData(@"\\fileserver\share\", "share")]
    [InlineData(@"\\fileserver\", "/")]
    [InlineData(@"\\fileserver", "")]
    [InlineData(@"\\", "")]
    [InlineData(@"\\?\C:\Users\Dev\Projects\svaram\App.cs", "svaram/App.cs")]
    [InlineData(@"\\?\UNC\fileserver\Engineering\Projects\svaram\App.cs", "svaram/App.cs")]
    [InlineData(@"\\.\C:\Users\Dev\Projects\svaram\App.cs", "svaram/App.cs")]
    [InlineData("file:///C:/Users/Dev/Projects/svaram/App.cs", "svaram/App.cs")]
    [InlineData("file:///C:/Users/Dev/Projects/svaram/App.cs?token=1#frag", "svaram/App.cs")]
    [InlineData("file:///C:/Users/Dev/Projects/svaram/App.cs#section-2", "svaram/App.cs")]
    [InlineData("file:///C:/Users/Dev/Projects/C%23/App.cs#section-2", "C#/App.cs")]
    [InlineData("file:Docs/Spec.md#section-2", "Docs/Spec.md")]
    [InlineData("https://github.com/org/repo/C%23/App.cs#L10", "C#/App.cs")]
    [InlineData(@"file:///C:\Users\Dev\Projects\svaram\App.cs", "svaram/App.cs")]
    [InlineData("file:///C:/App.cs", "App.cs")]
    [InlineData("file:///C:/", "/")]
    [InlineData("file:///C:", "/")]
    [InlineData("file:C:", "/")]
    [InlineData("file://localhost/C:/Users/Dev/Projects/svaram/App.cs", "svaram/App.cs")]
    [InlineData("file:/C:/Users/Dev/Projects/svaram/App.cs", "svaram/App.cs")]
    [InlineData("file:C:/Users/Dev/Projects/svaram/App.cs", "svaram/App.cs")]
    [InlineData("file://C:/Users/Dev/Projects/svaram/App.cs", "svaram/App.cs")]
    [InlineData("file:///C:%5CUsers%5CDev%5CProjects%5Csvaram%5CApp.cs", "svaram/App.cs")]
    [InlineData("file://fileserver/share/Projects/svaram/App.cs", "svaram/App.cs")]
    [InlineData("file:////fileserver/share/Projects/svaram/App.cs", "svaram/App.cs")]
    [InlineData(@"C:\Users\Deepak Ganapathi\My Projects\Svaram App\Main Window.cs", "Svaram App/Main Window.cs")]
    [InlineData(@"\\fileserver\Team Shared\Docs Folder\Spec v1.docx", "Docs Folder/Spec v1.docx")]
    [InlineData("file:///C:/Users/Deepak%20Ganapathi/My%20Projects/Svaram%20App/Main%20Window.cs", "Svaram App/Main Window.cs")]
    [InlineData("file:///C:/Users/Deepak Ganapathi/My Projects/Svaram App/Main Window.cs", "Svaram App/Main Window.cs")]
    [InlineData(@"C:\Users\अतिथि\प्रोजेक्ट\दस्तावेज़.md", "प्रोजेक्ट/दस्तावेज़.md")]
    [InlineData(@"C:\Users\name\ప్రాజెక్ట్\ఫైల్.txt", "ప్రాజెక్ట్/ఫైల్.txt")]
    [InlineData(@"\\fileserver\share\🚀\notes_👩‍🔬.md", "🚀/notes_👩‍🔬.md")]
    [InlineData("C:\\Users\\name\\a\\b\\e\u0301xample.txt", "b/e\u0301xample.txt")]
    [InlineData("file:///C:/Users/अतिथि/प्रोजेक्ट/दस्तावेज़.md?token=1", "प्रोजेक्ट/दस्तावेज़.md")]
    [InlineData(
        "file:///C:/Users/name/%E0%A4%AA%E0%A5%8D%E0%A4%B0%E0%A5%8B%E0%A4%9C%E0%A5%87%E0%A4%95%E0%A5%8D%E0%A4%9F/%E0%A4%A6%E0%A4%B8%E0%A5%8D%E0%A4%A4%E0%A4%BE%E0%A4%B5%E0%A5%87%E0%A4%9C%E0%A4%BC.md",
        "प्रोजेक्ट/दस्तावेज़.md")]
    [InlineData(@"Projects\svaram\App.cs", "svaram/App.cs")]
    [InlineData(@"folder\sub\doc.pdf?download=1#page=2", "sub/doc.pdf")]
    [InlineData(@"C:\Users\Dev\   ", "Users/Dev")]
    public void WindowsPathsAreNormalizedAndCappedToLastTwoComponents(string rawDocument, string expected)
    {
        Assert.Equal(expected, ContextSanitizer.SanitizeDocumentName(rawDocument));
    }

    /// <summary>Verifies the 120-character cap applies identically to Windows drive, UNC, and file URL paths.</summary>
    [Fact]
    public void WindowsLongPathsRespect120CharacterCap()
    {
        string longFile = new string('a', 130) + ".cs";
        string expected = longFile[^120..];

        Assert.Equal(expected, ContextSanitizer.SanitizeDocumentName($@"C:\Users\Dev\folder\{longFile}"));
        Assert.Equal(expected, ContextSanitizer.SanitizeDocumentName($@"\\fileserver\share\folder\{longFile}"));
        Assert.Equal(expected, ContextSanitizer.SanitizeDocumentName($"file:///C:/Users/Dev/folder/{longFile}"));
    }

    /// <summary>Property test verifying generated Windows drive, UNC, and file URL paths never leak usernames, servers, or backslashes.</summary>
    [Property(MaxTest = 1000)]
    public void GeneratedWindowsPathsNeverLeakUserOrServerAndContainNoBackslashes(
        string? rawFolder,
        string? rawFile,
        byte mode)
    {
        string folder = SanitizeSegment(rawFolder, "svaram");
        string file = SanitizeSegment(rawFile, "App.cs");
        string input = (mode % 3) switch
        {
            0 => $@"C:\Users\SecretPerson\{folder}\{file}?token=secret#frag",
            1 => $@"\\SecretServer\SecretShare\{folder}\{file}?token=secret#frag",
            _ => $"file:///C:/Users/SecretPerson/{folder}/{file}?token=secret#frag",
        };

        string result = ContextSanitizer.SanitizeDocumentName(input);
        Assert.Equal(result, ContextSanitizer.SanitizeDocumentName(result));
        Assert.DoesNotContain('\\', result);
        Assert.DoesNotContain("SecretPerson", result, StringComparison.Ordinal);
        Assert.DoesNotContain("SecretServer", result, StringComparison.Ordinal);
        Assert.DoesNotContain("SecretShare", result, StringComparison.Ordinal);
        Assert.DoesNotContain("token=secret", result, StringComparison.Ordinal);
        Assert.False(result.Length >= 2 && result[1] == ':');
    }

    /// <summary>Property test verifying plain Windows paths retain '#' segments while file and web URLs strip fragments.</summary>
    [Property(MaxTest = 1000)]
    public void PlainWindowsPathsPreserveHashesWhileUrlsStripFragments(
        string? rawFolder,
        string? rawFile,
        byte mode)
    {
        string folder = SanitizePlainHashSegment(rawFolder, "C#");
        string file = SanitizePlainHashSegment(rawFile, "App#1.cs");

        string plainInput = (mode % 3) switch
        {
            0 => $@"C:\Users\SecretPerson\{folder}\{file}",
            1 => $@"\\SecretServer\SecretShare\{folder}\{file}",
            _ => $@"workspace\{folder}\{file}",
        };

        string plainResult = ContextSanitizer.SanitizeDocumentName(plainInput);
        Assert.Equal(plainResult, ContextSanitizer.SanitizeDocumentName(plainResult));
        string expectedPlain = $"{folder}/{file}";
        if (expectedPlain.Length <= ContextSanitizer.DefaultMaxDocumentNameLength)
        {
            Assert.Equal(expectedPlain, plainResult);
        }

        Assert.Equal(plainResult, ContextSanitizer.SanitizeDocumentName($"{plainInput}?token=secret#frag"));

        string urlInput = (mode % 2) == 0
            ? $"file:///C:/Users/SecretPerson/folder/{file}#frag"
            : $"https://example.com/folder/{file}#frag";
        string urlResult = ContextSanitizer.SanitizeDocumentName(urlInput);
        Assert.Equal(urlResult, ContextSanitizer.SanitizeDocumentName(urlResult));
        Assert.DoesNotContain("#frag", urlResult, StringComparison.Ordinal);
        Assert.DoesNotContain('#', urlResult);
    }

    private static string SanitizePlainHashSegment(string? candidate, string fallback)
    {
        string baseValue = SanitizeSegment(candidate, fallback);
        string bounded = baseValue.Length > 40 ? baseValue[..40].Trim() : baseValue;
        return bounded.Length == 0 ? fallback : $"{bounded}#";
    }

    private static string SanitizeSegment(string? candidate, string fallback)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return fallback;
        }

        string cleaned = candidate
            .Replace('\\', '_')
            .Replace('/', '_')
            .Replace('?', '_')
            .Replace('#', '_')
            .Replace(':', '_')
            .Replace('%', '_')
            .Trim();

        return cleaned.Length == 0 ? fallback : cleaned;
    }
}
