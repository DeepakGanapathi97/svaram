namespace Svaram.SystemServices;

/// <summary>Queries process elevation metadata to detect UIPI paste restrictions.</summary>
public interface IProcessInfo
{
    /// <summary>Gets the current process identifier.</summary>
    int CurrentProcessId { get; }

    /// <summary>Gets a value indicating whether Svaram itself is running with elevated privileges.</summary>
    bool IsCurrentProcessElevated { get; }

    /// <summary>Returns whether the specified target process runs elevated relative to standard user privilege.</summary>
    bool IsProcessElevated(int processId);
}
