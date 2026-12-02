using Svaram.SystemServices;

namespace Svaram.Platform;

/// <summary>Strips query strings, fragments, and whitespace from browser address bar values before document sanitization.</summary>
internal static class BrowserAddressBarSanitizer
{
    /// <summary>Sanitizes a raw browser address bar string into a safe compact document identifier.</summary>
    public static string Sanitize(string? rawAddress)
    {
        if (string.IsNullOrWhiteSpace(rawAddress))
        {
            return string.Empty;
        }

        string cleaned = rawAddress
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Replace('\t', ' ')
            .Trim();

        int queryOrFragmentIndex = cleaned.IndexOfAny(['?', '#']);
        if (queryOrFragmentIndex == 0)
        {
            return string.Empty;
        }

        string withoutQueryOrFragment = queryOrFragmentIndex > 0
            ? cleaned[..queryOrFragmentIndex]
            : cleaned;

        string sanitized = ContextSanitizer.SanitizeDocumentName(withoutQueryOrFragment);
        return sanitized.Length == 0
            ? string.Empty
            : sanitized
                .Replace('\r', ' ')
                .Replace('\n', ' ')
                .Replace('\t', ' ')
                .Trim();
    }
}
