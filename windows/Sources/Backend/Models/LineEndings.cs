namespace Svaram.Models;

/// <summary>Normalizes line endings so prompts, presets, and copy remain identical across checkout settings.</summary>
public static class LineEndings
{
    /// <summary>Converts CRLF and bare CR sequences in <paramref name="text"/> to LF without allocating when already LF.</summary>
    public static string NormalizeToLf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!text.Contains('\r', StringComparison.Ordinal))
        {
            return text;
        }

        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
    }
}
