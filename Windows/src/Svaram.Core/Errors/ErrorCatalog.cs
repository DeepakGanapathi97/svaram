// Windows/src/Svaram.Core/Errors/ErrorCatalog.cs
// Consumer error catalog mapping server error codes to consumer copy (UI/UX §9.4)
// Enforces strict ban on model and vendor names (UI/UX §9.2)

using System;
using System.Text.RegularExpressions;

namespace Svaram.Core.Errors;

public sealed record UserError(
    string Code,
    string Title,
    string Body,
    bool IsRetryable
);

public static class ErrorCatalog
{
    private static readonly Regex BannedWordsRegex = new(
        @"\b(anthropic|claude|openai|chatgpt|gpt(?:-[345o]|turbo)?|google|gemini|deepgram|whisper|groq|mistral|sonnet|haiku|flash-lite)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static UserError Map(string? code, string? serverMessage = null)
    {
        var normalizedCode = (code ?? "INTERNAL").Trim().ToUpperInvariant();

        var (title, body, retryable) = normalizedCode switch
        {
            "INSUFFICIENT_BALANCE" => (
                "Out of minutes",
                "Your dictation is saved. Add minutes from ₹10.",
                false
            ),
            "NO_SPEECH_DETECTED" or "AUDIO_EMPTY" => (
                "Didn't catch that",
                "No charge. Try again a little closer to the mic.",
                true
            ),
            "AUDIO_TOO_SHORT" => (
                "Speech was too brief",
                "Please hold to record a little longer.",
                true
            ),
            "AUDIO_TOO_LONG" => (
                "Recording too long",
                "Maximum recording length is 10 minutes.",
                false
            ),
            "RATE_LIMITED" => (
                "Slow down",
                "Too many requests. Please wait a few seconds.",
                false
            ),
            "SERVICE_PAUSED" => (
                "Service paused",
                "Svaram is temporarily paused for maintenance.",
                false
            ),
            "ENGINE_UNAVAILABLE" => (
                "Couldn't finish",
                "Saved to History. We'll retry automatically.",
                true
            ),
            "ACCOUNT_PENDING" => (
                "Approval pending",
                "Your account is in the founding access queue.",
                false
            ),
            "ACCOUNT_SUSPENDED" => (
                "Account suspended",
                "Please contact support@svaram.app.",
                false
            ),
            "CLIENT_UPDATE_REQUIRED" => (
                "Update required",
                "A newer version of Svaram is required.",
                false
            ),
            "UNAUTHENTICATED" or "INVALID_TOKEN" or "UNAUTHORIZED" => (
                "Sign in required",
                "Please sign in to continue using Svaram.",
                false
            ),
            "NETWORK_ERROR" or "CONNECT_TIMEOUT" or "REQUEST_TIMEOUT" => (
                "Network connection lost",
                "Please check your internet connection.",
                true
            ),
            _ => (
                "Something went wrong",
                Sanitize(serverMessage) ?? "Please try again in a moment.",
                false
            )
        };

        return new UserError(normalizedCode, title, body, retryable);
    }

    public static string? Sanitize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        return BannedWordsRegex.Replace(text, "service");
    }
}

public sealed class SvaramApiException : Exception
{
    public UserError UserError { get; }
    public string? RequestId { get; }

    public SvaramApiException(UserError userError, string? requestId = null, Exception? inner = null)
        : base($"{userError.Title}: {userError.Body}", inner)
    {
        UserError = userError;
        RequestId = requestId;
    }
}
