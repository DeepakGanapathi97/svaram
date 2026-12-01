namespace Svaram.State;

/// <summary>Represents the immutable Svaram Cloud connectivity status shown in Preferences.</summary>
// macOS: AppState.VerificationState
public readonly record struct CloudConnectionState
{
    private CloudConnectionState(CloudConnectionKind kind, int modelCount, string message)
    {
        Kind = kind;
        ModelCount = modelCount;
        Message = message;
    }

    /// <summary>Gets the idle connectivity state.</summary>
    public static CloudConnectionState Idle { get; } = new(CloudConnectionKind.Idle, 0, string.Empty);

    /// <summary>Gets the in-flight checking connectivity state.</summary>
    public static CloudConnectionState Checking { get; } =
        new(CloudConnectionKind.Checking, 0, AppState.CloudConnectionCheckingMessage);

    /// <summary>Gets the connection state kind.</summary>
    public CloudConnectionKind Kind { get; }

    /// <summary>Gets the number of available models reported by the cloud service.</summary>
    public int ModelCount { get; }

    /// <summary>Gets the user-facing status or error message.</summary>
    public string Message { get; }

    /// <summary>Gets a value indicating whether no check is active.</summary>
    public bool IsIdle => Kind == CloudConnectionKind.Idle;

    /// <summary>Gets a value indicating whether a connectivity check is currently in flight.</summary>
    public bool IsChecking => Kind == CloudConnectionKind.Checking;

    /// <summary>Gets a value indicating whether Svaram Cloud verified as ready.</summary>
    public bool IsConnected => Kind == CloudConnectionKind.Connected;

    /// <summary>Gets a value indicating whether the latest check failed.</summary>
    public bool IsError => Kind == CloudConnectionKind.Error;

    /// <summary>Creates a connected state with the reported model count and consumer-ready copy.</summary>
    public static CloudConnectionState Connected(int modelCount) =>
        new(CloudConnectionKind.Connected, Math.Max(0, modelCount), AppState.CloudConnectionReadyMessage);

    /// <summary>Creates an error state with a consumer-safe failure message.</summary>
    public static CloudConnectionState Error(string message) =>
        new(CloudConnectionKind.Error, 0, message ?? string.Empty);
}
