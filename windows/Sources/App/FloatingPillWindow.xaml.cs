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
    private bool _isShown;
    private bool _isHiding;

    /// <summary>Initializes a new <see cref="FloatingPillWindow"/> bound to <paramref name="appState"/>.</summary>
    public FloatingPillWindow(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));

        InitializeComponent();
        SystemBackdrop = new TransparentBackdrop();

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

        AppWindow.Changed += OnAppWindowChanged;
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
        AppWindow.Changed -= OnAppWindowChanged;
        _appState.FloatingPillVisibilityChanged -= OnPillVisibilityChanged;
        _appState.PropertyChanged -= OnAppStatePropertyChanged;
        FloatingWindowHelper.DetachFloatingPillWindow(_hwnd);
        _pillControl.Detach();
        Close();
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (_disposed || _hwnd == 0)
        {
            return;
        }

        if (args.DidPresenterChange || args.DidVisibilityChange)
        {
            FloatingWindowHelper.EnsureFloatingPillWindowChrome(_hwnd);
        }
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
            if (_isShown && !_isHiding)
            {
                _isHiding = true;
                _pillControl.AnimateOut(() =>
                {
                    _isHiding = false;
                    if (_disposed || _appState.ShouldShowFloatingPill)
                    {
                        return;
                    }

                    _isShown = false;
                    FloatingWindowHelper.SetFloatingPillVisibility(_hwnd, visible: false, 0, 0);
                    _pillControl.HideImmediate();
                });
            }

            return;
        }

        _pillControl.SyncState();

        // The window is larger than the capsule by the shadow margin on every side; DWM per-pixel
        // alpha + the transparent backdrop keep that margin invisible while letting the shadow show.
        int margin = FloatingPillControl.ShadowMargin * 2;
        _pillControl.Measure(new Size(600, 120));
        int widthDip = Math.Clamp((int)Math.Ceiling(_pillControl.DesiredSize.Width) + margin, 120, 560 + margin);
        int heightDip = Math.Clamp((int)Math.Ceiling(_pillControl.DesiredSize.Height) + margin, 38, 68 + margin);
        double scale = RootGrid.XamlRoot?.RasterizationScale ?? 1.0;

        // Keep the capsule where it sat before the shadow margin existed: 28 DIPs above the work area.
        int bottomMarginDip = Math.Max(0, 28 - FloatingPillControl.ShadowMargin);

        if (!_isShown)
        {
            _pillControl.PrepareForShow();
            FloatingWindowHelper.PositionFloatingPillWindow(_hwnd, widthDip, heightDip, scale, bottomMarginDip);
            RootGrid.UpdateLayout();

            _isShown = true;
            _isHiding = false;
            FloatingWindowHelper.SetFloatingPillVisibility(_hwnd, visible: true, widthDip, heightDip, scale, bottomMarginDip);
            _pillControl.AnimateIn();
            return;
        }

        FloatingWindowHelper.SetFloatingPillVisibility(_hwnd, visible: true, widthDip, heightDip, scale, bottomMarginDip);
        RootGrid.UpdateLayout();
        if (_isHiding)
        {
            _isHiding = false;
            _pillControl.AnimateIn();
        }
    }
}
