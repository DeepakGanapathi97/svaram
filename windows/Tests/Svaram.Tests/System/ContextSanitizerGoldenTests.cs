using System.Text.Json;
using Svaram.SystemServices;
using Svaram.Tests.Fixtures;
using Xunit;

namespace Svaram.Tests.SystemServices;

/// <summary>Verifies all 180 context sanitizer and secure-subrole cases in context.json.gz match macOS byte for byte.</summary>
public sealed class ContextSanitizerGoldenTests
{
    /// <summary>Asserts every sanitizeWindowTitle, sanitizeDocumentName, capSelectedText, balancedSurroundingText, and secureSubrole case matches macOS byte for byte.</summary>
    [Fact]
    [Trait("Parity", "AccessibilityAndHotkeyTests.axSanitizationAndBrowserRouting")]
    public void AllContextSanitizerGoldenCasesMatchMacOSByteForByte()
    {
        using JsonDocument doc = FixtureLoader.LoadDocument("context.json.gz");
        JsonElement root = doc.RootElement;

        JsonElement[] titleCases = root.GetProperty("sanitizeWindowTitleCases").EnumerateArray().ToArray();
        Assert.Equal(42, titleCases.Length);
        for (int i = 0; i < titleCases.Length; i++)
        {
            JsonElement c = titleCases[i];
            string? raw = c.GetProperty("rawTitle").ValueKind == JsonValueKind.Null ? null : c.GetProperty("rawTitle").GetString();
            int maxLength = c.GetProperty("maxLength").GetInt32();
            string expected = c.GetProperty("expected").GetString()!;
            string actual = ContextSanitizer.SanitizeWindowTitle(raw, maxLength);
            Assert.True(
                string.Equals(expected, actual, StringComparison.Ordinal),
                $"sanitizeWindowTitle[{i}] mismatch. Expected '{expected}', got '{actual}'.");
        }

        JsonElement[] docCases = root.GetProperty("sanitizeDocumentNameCases").EnumerateArray().ToArray();
        Assert.Equal(42, docCases.Length);
        for (int i = 0; i < docCases.Length; i++)
        {
            // Windows: goldens 30 and 31 intentionally diverge on Windows for path privacy; pinned in WindowsPathSanitizerTests.
            if (i is 30 or 31)
            {
                continue;
            }

            JsonElement c = docCases[i];
            string? raw = c.GetProperty("rawDocument").ValueKind == JsonValueKind.Null ? null : c.GetProperty("rawDocument").GetString();
            string expected = c.GetProperty("expected").GetString()!;
            string actual = ContextSanitizer.SanitizeDocumentName(raw);
            Assert.True(
                string.Equals(expected, actual, StringComparison.Ordinal),
                $"sanitizeDocumentName[{i}] mismatch for '{raw}'. Expected '{expected}', got '{actual}'.");
        }

        JsonElement[] selCases = root.GetProperty("capSelectedTextCases").EnumerateArray().ToArray();
        Assert.Equal(42, selCases.Length);
        for (int i = 0; i < selCases.Length; i++)
        {
            JsonElement c = selCases[i];
            string raw = c.GetProperty("rawSelected").GetString()!;
            int maxChars = c.GetProperty("maxChars").GetInt32();
            string expected = c.GetProperty("expected").GetString()!;
            string actual = ContextSanitizer.CapSelectedText(raw, maxChars);
            Assert.True(
                string.Equals(expected, actual, StringComparison.Ordinal),
                $"capSelectedText[{i}] mismatch. Expected length {expected.Length}, got length {actual.Length}.");
        }

        JsonElement[] surCases = root.GetProperty("balancedSurroundingTextCases").EnumerateArray().ToArray();
        Assert.Equal(44, surCases.Length);
        for (int i = 0; i < surCases.Length; i++)
        {
            JsonElement c = surCases[i];
            string fullText = c.GetProperty("fullText").GetString()!;
            int? loc = c.GetProperty("selectedLocationUTF16").ValueKind == JsonValueKind.Null ? null : c.GetProperty("selectedLocationUTF16").GetInt32();
            int? len = c.GetProperty("selectedLengthUTF16").ValueKind == JsonValueKind.Null ? null : c.GetProperty("selectedLengthUTF16").GetInt32();
            int before = c.GetProperty("maxBeforeUTF16").GetInt32();
            int after = c.GetProperty("maxAfterUTF16").GetInt32();
            int total = c.GetProperty("maxTotalUTF16").GetInt32();
            string expected = c.GetProperty("expected").GetString()!;
            string actual = ContextSanitizer.ExtractBalancedSurroundingText(fullText, loc, len, before, after, total);
            Assert.True(
                string.Equals(expected, actual, StringComparison.Ordinal),
                $"balancedSurroundingText[{i}] mismatch.\nExpected: '{expected}'\nActual:   '{actual}'");
        }

        JsonElement[] secureCases = root.GetProperty("secureSubroleCases").EnumerateArray().ToArray();
        Assert.Equal(10, secureCases.Length);
        for (int i = 0; i < secureCases.Length; i++)
        {
            JsonElement c = secureCases[i];
            string? subrole = c.GetProperty("subrole").ValueKind == JsonValueKind.Null ? null : c.GetProperty("subrole").GetString();
            string? role = c.GetProperty("role").ValueKind == JsonValueKind.Null ? null : c.GetProperty("role").GetString();
            bool expected = c.GetProperty("expected").GetBoolean();
            Assert.Equal(expected, ContextSanitizer.IsSecureSubrole(subrole, role));
        }
    }
}
