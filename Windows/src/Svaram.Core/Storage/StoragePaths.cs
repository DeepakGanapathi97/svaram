// Windows/src/Svaram.Core/Storage/StoragePaths.cs
// Resolves application data directory, supporting --data-dir override for tests.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.IO;

namespace Svaram.Core.Storage;

public static class StoragePaths
{
    private static string? _customDataDir;

    /// <summary>
    /// Explicitly override the data directory (e.g., from command-line arguments or test fixtures).
    /// </summary>
    public static void SetCustomDataDirectory(string? directoryPath)
    {
        _customDataDir = directoryPath;
    }

    /// <summary>
    /// Parses command-line arguments to check for --data-dir &lt;path&gt;.
    /// </summary>
    public static void InitializeFromArgs(string[]? args)
    {
        if (args == null) return;

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("--data-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                SetCustomDataDirectory(args[i + 1]);
                return;
            }
        }
    }

    /// <summary>
    /// Gets the active data directory and ensures it exists.
    /// </summary>
    public static string GetDataDirectory()
    {
        if (!string.IsNullOrEmpty(_customDataDir))
        {
            Directory.CreateDirectory(_customDataDir);
            return _customDataDir;
        }

        var envVar = Environment.GetEnvironmentVariable("SVARAM_DATA_DIR");
        if (!string.IsNullOrEmpty(envVar))
        {
            Directory.CreateDirectory(envVar);
            return envVar;
        }

        string basePath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(basePath))
        {
            basePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
        }

        string appDir = Path.Combine(basePath, "Svaram");
        Directory.CreateDirectory(appDir);
        return appDir;
    }

    public static string GetSettingsPath(string? dataDir = null) =>
        Path.Combine(dataDir ?? GetDataDirectory(), "settings.json");

    public static string GetHistoryPath(string? dataDir = null) =>
        Path.Combine(dataDir ?? GetDataDirectory(), "history.dat");

    public static string GetUsagePath(string? dataDir = null) =>
        Path.Combine(dataDir ?? GetDataDirectory(), "usage.json");
}
