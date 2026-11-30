namespace Svaram.Stores;

/// <summary>Resolves Svaram storage paths under an injected root directory or %LocalAppData%\Svaram.</summary>
public sealed class StoragePaths : IStoragePaths
{
    /// <summary>Gets the production root directory under LocalApplicationData without creating it on disk.</summary>
    // Windows: %LocalAppData%\Svaram replaces macOS ~/Library/Application Support/Svaram; no legacy Svara Windows folder existed.
    public static string DefaultRootDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Svaram");

    /// <summary>Initializes storage paths targeting the default production Svaram data directory.</summary>
    public StoragePaths()
        : this(DefaultRootDirectory)
    {
    }

    /// <summary>Initializes storage paths rooted at the specified directory.</summary>
    public StoragePaths(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        RootDirectory = rootDirectory;
        SettingsFilePath = Path.Combine(rootDirectory, "settings.json");
        HistoryFilePath = Path.Combine(rootDirectory, "history.json");
        UsageFilePath = Path.Combine(rootDirectory, "usage.json");
        StudioDraftFilePath = Path.Combine(rootDirectory, "studio-draft.txt");
    }

    /// <inheritdoc />
    public string RootDirectory { get; }

    /// <inheritdoc />
    public string SettingsFilePath { get; }

    /// <inheritdoc />
    public string HistoryFilePath { get; }

    /// <inheritdoc />
    public string UsageFilePath { get; }

    /// <inheritdoc />
    public string StudioDraftFilePath { get; }
}
