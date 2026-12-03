using Svaram.Features;
using Svaram.Models;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;
using WinRT.Interop;

namespace Svaram.App;

internal sealed class PlatformUiServices : IPlatformUiServices
{
    private readonly Func<nint> _windowHandleProvider;

    public PlatformUiServices(Func<nint> windowHandleProvider)
    {
        _windowHandleProvider = windowHandleProvider ?? throw new ArgumentNullException(nameof(windowHandleProvider));
    }

    public async Task<string?> PickGgufFileAsync(LocalModelRole role, CancellationToken cancellationToken = default)
    {
        nint hwnd = _windowHandleProvider();
        if (hwnd == 0)
        {
            return null;
        }

        FileOpenPicker picker = new()
        {
            SuggestedStartLocation = PickerLocationId.Downloads,
            CommitButtonText = role == LocalModelRole.Asr ? "Import Speech Model" : "Import LLM Model",
        };
        picker.FileTypeFilter.Add(".gguf");
        InitializeWithWindow.Initialize(picker, hwnd);

        StorageFile? file = await picker.PickSingleFileAsync().AsTask(cancellationToken).ConfigureAwait(true);
        return file?.Path;
    }

    public async Task OpenExternalUriAsync(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        _ = await Launcher.LaunchUriAsync(uri).AsTask().ConfigureAwait(false);
    }

    public async Task OpenMicrophoneSettingsAsync()
    {
        _ = await Launcher.LaunchUriAsync(new Uri("ms-settings:privacy-microphone")).AsTask().ConfigureAwait(false);
    }
}
