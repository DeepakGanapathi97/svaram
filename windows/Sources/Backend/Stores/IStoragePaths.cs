namespace Svaram.Stores;

/// <summary>Provides file paths for Svaram's local settings, history, usage, and Studio draft stores.</summary>
public interface IStoragePaths
{
    /// <summary>Gets the root directory containing Svaram's persisted user files.</summary>
    string RootDirectory { get; }

    /// <summary>Gets the full path to the JSON settings file.</summary>
    string SettingsFilePath { get; }

    /// <summary>Gets the full path to the JSON dictation history file.</summary>
    string HistoryFilePath { get; }

    /// <summary>Gets the full path to the JSON usage telemetry file.</summary>
    string UsageFilePath { get; }

    /// <summary>Gets the full path to the plain-text Studio draft file.</summary>
    string StudioDraftFilePath { get; }
}
