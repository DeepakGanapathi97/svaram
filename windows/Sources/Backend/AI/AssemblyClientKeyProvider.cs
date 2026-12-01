using System.Reflection;

namespace Svaram.AI;

/// <summary>Reads the client key from assembly metadata <c>SvaramClientKey</c> first and then <c>SVARAM_CLIENT_KEY</c>.</summary>
public sealed class AssemblyClientKeyProvider : IClientKeyProvider
{
    /// <summary>Assembly metadata key embedded by build scripts.</summary>
    // Windows: Injected via <AssemblyMetadata Include="SvaramClientKey" ... /> at build time.
    public const string ClientKeyMetadataKey = "SvaramClientKey";

    /// <summary>Environment variable name checked when assembly metadata does not specify a client key.</summary>
    // macOS: GeminiService.bundledClientKey reads SVARAM_CLIENT_KEY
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
        if (_metadataAssembly is not null)
        {
            string? explicitMeta = ReadFromAssembly(_metadataAssembly);
            if (explicitMeta is not null)
            {
                return explicitMeta;
            }
        }
        else
        {
            if (Assembly.GetEntryAssembly() is Assembly entryAssembly)
            {
                string? entryMeta = ReadFromAssembly(entryAssembly);
                if (entryMeta is not null)
                {
                    return entryMeta;
                }
            }

            string? libraryMeta = ReadFromAssembly(typeof(AssemblyClientKeyProvider).Assembly);
            if (libraryMeta is not null)
            {
                return libraryMeta;
            }
        }

        string? envValue = _environmentVariableReader(ClientKeyEnvironmentVariable)?.Trim();
        return string.IsNullOrEmpty(envValue) ? null : envValue;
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
