namespace Svaram.Platform;

/// <summary>Represents privacy-safe telemetry emitted by <see cref="KeyboardHook"/> without key codes or text.</summary>
public sealed record KeyboardHookLogEvent(
    string EventName,
    long? DurationMs = null,
    int? StatusCode = null,
    int? Count = null);
