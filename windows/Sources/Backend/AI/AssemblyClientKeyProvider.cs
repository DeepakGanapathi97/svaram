using System.Reflection;

namespace Svaram.AI;

/// <summary>Reads the client key from <c>SVARAM_CLIENT_KEY</c> first and falls back to <c>SvaramClientKey</c> assembly metadata, matching macOS.</summary>
public sealed class AssemblyClientKeyProvider : IClientKeyProvider
{
    /// <summary>Assembly metadata key embedded by build scripts.</summary>
    // Windows: Injected via <AssemblyMetadata Include="SvaramClientKey" ... /> at build time.
    public const string ClientKeyMetadataKey = "SvaramClientKey";

    /// <summary>Environment variable name checked before assembly metadata so local runs can override without a bundle.</summary>
    // macOS: GeminiService.bundledClientKey reads SVARAM_CLIENT_KEY first
    public const string ClientKeyEnvironmentVariable = "SVARAM_CLIENT_KEY";

    private readonly Assembly? _metadataAssembly;
    private readonly Func<string, string?> _environmentVariableReader;

    /// <summary>Initializes a client key provider using the executing assembly metadata and process environment.</summary>
    public AssemblyClientKeyProvider()
        : this(metadataAssembly: null, environmentVariableReader: null)
    {
    }

    /// <summary>Initializes a client key provider with injectable metadata assembly and environment reader.</summary>
    public AssemblyClientKeyProvider(
        Assembly? metadataAssembly,
        Func<string, string?>? environmentVariableReader = null)
    {
        _metadataAssembly = metadataAssembly;
        _environmentVariableReader = environmentVariableReader ?? Environment.GetEnvironmentVariable;
    }

    /// <inheritdoc />
    public string? GetClientKey()
    {
        string? envValue = _environmentVariableReader(ClientKeyEnvironmentVariable)?.Trim();
        if (!string.IsNullOrEmpty(envValue))
        {
            return envValue;
        }

        if (_metadataAssembly is not null)
        {
            return ReadFromAssembly(_metadataAssembly);
        }

        if (Assembly.GetEntryAssembly() is Assembly entryAssembly)
        {
            string? entryMeta = ReadFromAssembly(entryAssembly);
            if (entryMeta is not null)
            {
                return entryMeta;
            }
        }

        return ReadFromAssembly(typeof(AssemblyClientKeyProvider).Assembly);
    }

    private static string? ReadFromAssembly(Assembly assembly)
    {
        foreach (AssemblyMetadataAttribute attr in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            if (string.Equals(attr.Key, ClientKeyMetadataKey, StringComparison.Ordinal))
            {
                string? trimmed = attr.Value?.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    return trimmed;
                }
            }
        }

        return null;
    }
}
