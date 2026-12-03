using Svaram.Models;

namespace Svaram.Features;

/// <summary>Platform UI services bridged from <c>Svaram.App</c> without introducing platform references into <c>Svaram.Features</c>.</summary>
public interface IPlatformUiServices
{
    /// <summary>Opens a file picker filtering for <c>.gguf</c> model files and returns the chosen path, or null if cancelled.</summary>
    Task<string?> PickGgufFileAsync(LocalModelRole role, CancellationToken cancellationToken = default);

    /// <summary>Launches an external web URL or Windows settings URI safely.</summary>
    Task OpenExternalUriAsync(Uri uri);

    /// <summary>Opens the Windows microphone privacy settings page.</summary>
    Task OpenMicrophoneSettingsAsync();
}

/// <summary>Safe no-op platform UI implementation used during offscreen UI validation snapshots and tests.</summary>
public sealed class NoOpPlatformUiServices : IPlatformUiServices
{
    /// <summary>Shared singleton instance.</summary>
    public static NoOpPlatformUiServices Instance { get; } = new();

    private NoOpPlatformUiServices()
    {
    }

    /// <inheritdoc />
    public Task<string?> PickGgufFileAsync(LocalModelRole role, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    /// <inheritdoc />
    public Task OpenExternalUriAsync(Uri uri) => Task.CompletedTask;

    /// <inheritdoc />
    public Task OpenMicrophoneSettingsAsync() => Task.CompletedTask;
}
