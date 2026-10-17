using System.Windows;
using Svaram.Windows.Services;
using Svaram.Windows.Views;

namespace Svaram.Windows;

public partial class App : Application
{
    private HubMainWindow? _hubWindow;
    private StatusPillOverlayWindow? _pillWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _pillWindow = new StatusPillOverlayWindow();
        _pillWindow.Hide(); // Hidden when idle until Push-to-Talk is pressed

        _hubWindow = new HubMainWindow();
        _hubWindow.Show();

        AppState.Shared.OnOpenHubRequested += () =>
        {
            Dispatcher.Invoke(() =>
            {
                _hubWindow?.Show();
                _hubWindow?.Activate();
            });
        };

        AppState.Shared.HotkeyService.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppState.Shared.HotkeyService.Dispose();
        AppState.Shared.AudioService.Dispose();
        base.OnExit(e);
    }
}
