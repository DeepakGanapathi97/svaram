using Svaram.AI;

namespace CodecSpike;

/// <summary>Resolves the Svaram client key from <c>SVARAM_CLIENT_KEY</c> or <c>~/.config/svaram/client-key</c> without logging it.</summary>
internal sealed class FileOrEnvClientKeyProvider : IClientKeyProvider
{
    private readonly string _clientKey;

    /// <summary>Initializes the provider and validates that a non-empty client key is present.</summary>
    public FileOrEnvClientKeyProvider()
    {
        string? envKey = Environment.GetEnvironmentVariable(AssemblyClientKeyProvider.ClientKeyEnvironmentVariable)?.Trim();
        if (!string.IsNullOrEmpty(envKey))
        {
            _clientKey = envKey;
            return;
        }

        string home = Environment.GetEnvironmentVariable("HOME")?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(home))
        {
            home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        string[] candidatePaths =
        [
            Path.Combine(home, ".config", "svaram", "client-key"),
            Path.Combine(home, ".config", "svaram", "client_key"),
        ];

        foreach (string path in candidatePaths)
        {
            if (File.Exists(path))
            {
                string fileKey = File.ReadAllText(path).Trim();
                if (!string.IsNullOrEmpty(fileKey))
                {
                    _clientKey = fileKey;
                    return;
                }
            }
        }

        throw new InvalidOperationException(
            "Missing client key. Set SVARAM_CLIENT_KEY or create ~/.config/svaram/client-key.");
    }

    /// <inheritdoc />
    public string? GetClientKey() => _clientKey;
}
