namespace Svaram.Models;

/// <summary>Represents the immutable floating pill state and its optional status message.</summary>
public readonly record struct PillIndicatorState
{
    private PillIndicatorState(PillIndicatorKind kind, string message)
    {
        Kind = kind;
        Message = message;
    }

    /// <summary>Gets the resting pill state.</summary>
    public static PillIndicatorState Resting { get; } = new(PillIndicatorKind.Resting, string.Empty);

    /// <summary>Gets the push-to-talk listening pill state.</summary>
    public static PillIndicatorState ListeningPtt { get; } = new(PillIndicatorKind.ListeningPtt, string.Empty);

    /// <summary>Gets the locked hands-free listening pill state.</summary>
    public static PillIndicatorState ListeningLocked { get; } = new(PillIndicatorKind.ListeningLocked, string.Empty);

    /// <summary>Gets the state kind.</summary>
    public PillIndicatorKind Kind { get; }

    /// <summary>Gets the associated status or error message, or empty when none applies.</summary>
    public string Message { get; }

    /// <summary>Gets a value indicating whether the pill is resting.</summary>
    public bool IsResting => Kind == PillIndicatorKind.Resting;

    /// <summary>Gets a value indicating whether the pill is actively listening.</summary>
    public bool IsListening => Kind is PillIndicatorKind.ListeningPtt or PillIndicatorKind.ListeningLocked;

    /// <summary>Gets a value indicating whether the pill is processing audio.</summary>
    public bool IsProcessing => Kind == PillIndicatorKind.Processing;

    /// <summary>Gets a value indicating whether the pill displays a completed status.</summary>
    public bool IsCompleted => Kind == PillIndicatorKind.Completed;

    /// <summary>Gets a value indicating whether the pill displays an error.</summary>
    public bool IsError => Kind == PillIndicatorKind.Error;

    /// <summary>Creates a processing pill state with the specified status text.</summary>
    public static PillIndicatorState Processing(string status) =>
        new(PillIndicatorKind.Processing, status ?? string.Empty);

    /// <summary>Creates a completed pill state with the specified status text.</summary>
    public static PillIndicatorState Completed(string status) =>
        new(PillIndicatorKind.Completed, status ?? string.Empty);

    /// <summary>Creates an error pill state with the specified error message.</summary>
    public static PillIndicatorState Error(string message) =>
        new(PillIndicatorKind.Error, message ?? string.Empty);
}
