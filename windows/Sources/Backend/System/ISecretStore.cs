namespace Svaram.SystemServices;

/// <summary>Stores and retrieves the user's Gemini API key from secure OS credential storage.</summary>
// macOS: KeychainHelper
public interface ISecretStore
{
    /// <summary>Loads the stored Gemini API key, or returns <see langword="null"/> if absent or empty.</summary>
    string? LoadApiKey();

    /// <summary>Saves the Gemini API key into secure OS credential storage.</summary>
    bool SaveApiKey(string apiKey);

    /// <summary>Deletes the stored Gemini API key from secure OS credential storage.</summary>
    bool DeleteApiKey();
}

/// <summary>Thread-safe in-memory <see cref="ISecretStore"/> for isolated unit tests and ephemeral runs.</summary>
public sealed class InMemorySecretStore : ISecretStore
{
    private readonly Lock _sync = new();
    private string? _apiKey;

    /// <summary>Initializes an in-memory secret store with an optional initial key.</summary>
    public InMemorySecretStore(string? initialApiKey = null)
    {
        _apiKey = string.IsNullOrWhiteSpace(initialApiKey) ? null : initialApiKey.Trim();
    }

    /// <inheritdoc />
    public string? LoadApiKey()
    {
        lock (_sync)
        {
            return _apiKey;
        }
    }

    /// <inheritdoc />
    public bool SaveApiKey(string apiKey)
    {
        string trimmed = (apiKey ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        lock (_sync)
        {
            _apiKey = trimmed;
        }

        return true;
    }

    /// <inheritdoc />
    public bool DeleteApiKey()
    {
        lock (_sync)
        {
            _apiKey = null;
        }

        return true;
    }
}
