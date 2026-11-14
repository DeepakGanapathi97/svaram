using Svaram.Core.Services;

namespace Svaram.Platform.Storage;

public sealed class WindowsApiKeyStore : ISecureKeyStore
{
    private readonly string _secretFilePath;

    public WindowsApiKeyStore(string? directory = null)
    {
        string baseDir = string.IsNullOrWhiteSpace(directory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Svaram", "secrets")
            : directory;
        Directory.CreateDirectory(baseDir);
        _secretFilePath = Path.Combine(baseDir, "gemini_api_key.dpapi");
    }

    public string? LoadApiKey()
    {
        string? loaded = ProtectedFile.ReadProtectedText(_secretFilePath);
        return string.IsNullOrWhiteSpace(loaded) ? null : loaded.Trim();
    }

    public void SaveApiKey(string apiKey)
    {
        string trimmed = (apiKey ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            DeleteApiKey();
            return;
        }
        ProtectedFile.WriteProtectedText(_secretFilePath, trimmed);
    }

    public void DeleteApiKey()
    {
        try
        {
            if (File.Exists(_secretFilePath))
            {
                File.Delete(_secretFilePath);
            }
        }
        catch
        {
            // Ignore cleanup failure
        }
    }
}
