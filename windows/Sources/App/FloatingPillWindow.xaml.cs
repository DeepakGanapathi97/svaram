using System.ComponentModel;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Svaram.Features;
using Svaram.Platform;
using Svaram.State;
using Windows.Foundation;
using WinRT.Interop;

namespace Svaram.App;

/// <summary>Topmost non-activating floating pill window centered above the Windows taskbar.</summary>
public sealed partial class FloatingPillWindow : Window
{
    private readonly AppState _appState;
    private readonly FloatingPillControl _pillControl;
    private readonly nint _hwnd;
    private bool _disposed;

    /// <summary>Initializes a new <see cref="FloatingPillWindow"/> bound to <paramref name="appState"/>.</summary>
    public FloatingPillWindow(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));

        InitializeComponent();
        ExtendsContentIntoTitleBar = true;

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = true;
            presenter.SetBorderAndTitleBar(false, false);
        }

        _hwnd = WindowNative.GetWindowHandle(this);
        FloatingWindowHelper.ConfigureFloatingPillWindow(_hwnd);

        _pillControl = new FloatingPillControl(_appState);
        RootGrid.Children.Add(_pillControl);

        _appState.FloatingPillVisibilityChanged += OnPillVisibilityChanged;
        _appState.PropertyChanged += OnAppStatePropertyChanged;

        UpdateVisibilityAndLayout();
    }

    /// <summary>Detaches subscriptions and closes the floating pill window.</summary>
    public void Shutdown()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _appState.FloatingPillVisibilityChanged -= OnPillVisibilityChanged;
        _appState.PropertyChanged -= OnAppStatePropertyChanged;
        _pillControl.Detach();
        Close();
    }

    private void OnPillVisibilityChanged(bool _) => UpdateVisibilityAndLayout();

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.PillState)
            or nameof(AppState.ShouldShowFloatingPill)
            or nameof(AppState.CanRetryLastDictation)
            or nameof(AppState.ShowFloatingPill))
        {
            UpdateVisibilityAndLayout();
        }
    }

    private void UpdateVisibilityAndLayout()
    {
        if (_disposed || _hwnd == 0)
        {
            return;
        }

        bool visible = _appState.ShouldShowFloatingPill;
        if (!visible)
        {
            FloatingWindowHelper.SetFloatingPillVisibility(_hwnd, visible: false, 0, 0);
            return;
        }

        _pillControl.Measure(new Size(600, 120));
        int widthDip = Math.Clamp((int)Math.Ceiling(_pillControl.DesiredSize.Width) + 12, 120, 560);
        int heightDip = Math.Clamp((int)Math.Ceiling(_pillControl.DesiredSize.Height) + 8, 38, 68);
        double scale = RootGrid.XamlRoot?.RasterizationScale ?? 1.0;

        FloatingWindowHelper.SetFloatingPillVisibility(_hwnd, visible: true, widthDip, heightDip, scale);
    }
}
