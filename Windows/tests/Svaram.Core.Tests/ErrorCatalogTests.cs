// Windows/tests/Svaram.Core.Tests/ErrorCatalogTests.cs
// Unit tests for ErrorCatalog mapping, retryability, and vendor/model name sanitization

using Svaram.Core.Errors;
using Xunit;

namespace Svaram.Core.Tests;

public class ErrorCatalogTests
{
    [Theory]
    [InlineData("INSUFFICIENT_BALANCE", "Out of minutes", false)]
    [InlineData("NO_SPEECH_DETECTED", "Didn't catch that", true)]
    [InlineData("AUDIO_EMPTY", "Didn't catch that", true)]
    [InlineData("AUDIO_TOO_SHORT", "Speech was too brief", true)]
    [InlineData("AUDIO_TOO_LONG", "Recording too long", false)]
    [InlineData("RATE_LIMITED", "Slow down", false)]
    [InlineData("ENGINE_UNAVAILABLE", "Couldn't finish", true)]
    [InlineData("SERVICE_PAUSED", "Service paused", false)]
    [InlineData("UNAUTHENTICATED", "Sign in required", false)]
    [InlineData("NETWORK_ERROR", "Network connection lost", true)]
    [InlineData("UNKNOWN_CODE", "Something went wrong", false)]
    public void TestErrorMappingTitleAndRetryability(string code, string expectedTitle, bool expectedRetryable)
    {
        var error = ErrorCatalog.Map(code);
        Assert.Equal(expectedTitle, error.Title);
        Assert.Equal(expectedRetryable, error.IsRetryable);
    }

    [Fact]
    public void TestBannedWordsSanitizationStripsModelAndVendorNames()
    {
        var serverMessage = "Engine timeout while calling OpenAI whisper API and Google gemini fallback on anthropic claude";
        var sanitized = ErrorCatalog.Sanitize(serverMessage);

        Assert.NotNull(sanitized);
        Assert.DoesNotContain("OpenAI", sanitized, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("whisper", sanitized, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Google", sanitized, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("gemini", sanitized, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("anthropic", sanitized, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("claude", sanitized, System.StringComparison.OrdinalIgnoreCase);

        var userError = ErrorCatalog.Map("INTERNAL", serverMessage);
        Assert.DoesNotContain("OpenAI", userError.Body, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("gemini", userError.Body, System.StringComparison.OrdinalIgnoreCase);
    }
}
