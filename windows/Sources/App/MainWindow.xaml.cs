using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Svaram.Design;
using Svaram.Features;
using Svaram.Models;
using Svaram.State;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI;
using WinRT.Interop;

namespace Svaram.App;

/// <summary>Primary desktop hub window hosting Studio, Transcripts, Vocabulary, Preferences, and Setup.</summary>
public sealed partial class MainWindow : Window
{
    private const int DefaultWidthDip = 1140;
    private const int DefaultHeightDip = 760;
    private const int MinWidthDip = 900;
    private const int MinHeightDip = 600;
    private const int DwmwaUseImmersiveDarkMode = 20;

    private AppState? _appState;
    private HubShellView? _shellView;
    private bool _allowClose;
    private bool _isClampingSize;

    /// <summary>Initializes a new <see cref="MainWindow"/>.</summary>
    public MainWindow()
    {
        InitializeComponent();
        Title = "Svaram";
        AppWindow.Title = "Svaram";
        AppWindow.Resize(new SizeInt32(ScaleDip(DefaultWidthDip), ScaleDip(DefaultHeightDip)));

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Svaram.ico");
        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }

        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            ExtendsContentIntoTitleBar = true;
            AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        }

        RootGrid.ActualThemeChanged += (_, _) => UpdateTitleBarTheme(RootGrid.RequestedTheme);
        RootGrid.Loaded += (_, _) =>
        {
            UpdateTitleBarTheme(RootGrid.RequestedTheme);
            UpdateTitleBarMetrics();
        };
        RootGrid.SizeChanged += (_, _) => UpdateTitleBarMetrics();
        AppWindow.Closing += OnAppWindowClosing;
        AppWindow.Changed += OnAppWindowChanged;
        UpdateTitleBarTheme(ElementTheme.Default);
    }

    /// <summary>Gets the native HWND handle for this window.</summary>
    public nint Handle => WindowNative.GetWindowHandle(this);

    /// <summary>Binds the shell content to <paramref name="appState"/> and <paramref name="platformUi"/>.</summary>
    public void BindState(AppState appState, IPlatformUiServices platformUi)
    {
        ArgumentNullException.ThrowIfNull(appState);
        ArgumentNullException.ThrowIfNull(platformUi);

        DetachState();
        _appState = appState;
        _shellView = new HubShellView(appState, platformUi);
        RootGrid.Children.Clear();
        RootGrid.Children.Add(_shellView);

        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            SetTitleBar(_shellView.TopBarDragElement);
            _shellView.TopBarView.SizeChanged += OnTopBarLayoutChanged;
            _shellView.TopBarView.LayoutUpdated += OnTopBarLayoutUpdated;
        }

        ApplyAppearance(appState.Appearance);
        UpdateTitleBarMetrics();
        appState.PropertyChanged += OnAppStatePropertyChanged;
    }

    private void OnTopBarLayoutChanged(object sender, SizeChangedEventArgs e) => UpdateTitleBarMetrics();

    private void OnTopBarLayoutUpdated(object? sender, object e) => UpdateTitleBarMetrics();

    /// <summary>Brings the window forward cleanly when opened from the tray icon or secondary launch.</summary>
    public void ShowAndActivate()
    {
        AppWindow.Show(true);
        Activate();
    }

    /// <summary>Allows the window to close permanently instead of minimizing to the system tray.</summary>
    public void CloseForShutdown()
    {
        _allowClose = true;
        DetachState();
        Close();
    }

    internal void ApplyAppearance(AppearancePreference preference)
    {
        ElementTheme targetTheme = preference switch
        {
            AppearancePreference.Light => ElementTheme.Light,
            AppearancePreference.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        RootGrid.RequestedTheme = targetTheme;
        _shellView?.RefreshTheme(targetTheme);
        UpdateTitleBarTheme(targetTheme);
    }

    private void DetachState()
    {
        if (_appState is not null)
        {
            _appState.PropertyChanged -= OnAppStatePropertyChanged;
            _appState = null;
        }

        if (_shellView is not null)
        {
            _shellView.TopBarView.SizeChanged -= OnTopBarLayoutChanged;
            _shellView.TopBarView.LayoutUpdated -= OnTopBarLayoutUpdated;
            _shellView.Detach();
            _shellView = null;
        }
    }

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_appState is not null && e.PropertyName == nameof(AppState.Appearance))
        {
            ApplyAppearance(_appState.Appearance);
        }
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (!_allowClose)
        {
            args.Cancel = true;
            AppWindow.Hide();
        }
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (!args.DidSizeChange || _isClampingSize)
        {
            return;
        }

        int minWidthPx = ScaleDip(MinWidthDip);
        int minHeightPx = ScaleDip(MinHeightDip);
        SizeInt32 size = sender.Size;
        if (size.Width < minWidthPx || size.Height < minHeightPx)
        {
            _isClampingSize = true;
            try
            {
                sender.Resize(new SizeInt32(
                    Math.Max(minWidthPx, size.Width),
                    Math.Max(minHeightPx, size.Height)));
            }
            finally
            {
                _isClampingSize = false;
            }
        }
    }

    private int ScaleDip(int dip)
    {
        nint hwnd = Handle;
        uint dpi = hwnd != 0 ? GetDpiForWindow(hwnd) : 96;
        double scale = dpi > 0 ? dpi / 96.0 : 1.0;
        return (int)Math.Round(dip * scale);
    }

    private void UpdateTitleBarMetrics()
    {
        if (_shellView is null || !AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        double scale = RootGrid.XamlRoot?.RasterizationScale
            ?? (Handle != 0 ? Math.Max(1.0, GetDpiForWindow(Handle) / 96.0) : 1.0);
        int rightInsetPx = AppWindow.TitleBar.RightInset;
        double rightInsetDip = rightInsetPx > 0
            ? Math.Max(0, (rightInsetPx / scale) - 4)
            : 136;
        _shellView.SetTitleBarRightInset(rightInsetDip);

        if (RootGrid.XamlRoot is null)
        {
            return;
        }

        try
        {
            List<RectInt32> passthroughRects = [];
            foreach (FrameworkElement element in _shellView.TopBarPassthroughElements)
            {
                if (element.ActualWidth <= 0 || element.ActualHeight <= 0)
                {
                    continue;
                }

                GeneralTransform transform = element.TransformToVisual(null);
                Rect bounds = transform.TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
                passthroughRects.Add(new RectInt32(
                    (int)Math.Floor(bounds.X * scale),
                    (int)Math.Floor(bounds.Y * scale),
                    (int)Math.Ceiling(bounds.Width * scale),
                    (int)Math.Ceiling(bounds.Height * scale)));
            }

            InputNonClientPointerSource nonClient = InputNonClientPointerSource.GetForWindowId(AppWindow.Id);
            nonClient.SetRegionRects(NonClientRegionKind.Passthrough, [.. passthroughRects]);
        }
        catch
        {
        }
    }

    private void UpdateTitleBarTheme(ElementTheme explicitTheme)
    {
        bool isDark = explicitTheme switch
        {
            ElementTheme.Dark => true,
            ElementTheme.Light => false,
            _ => RootGrid.IsLoaded
                ? RootGrid.ActualTheme == ElementTheme.Dark
                : Application.Current?.RequestedTheme == ApplicationTheme.Dark,
        };

        nint hwnd = Handle;
        if (hwnd != 0)
        {
            int darkFlag = isDark ? 1 : 0;
            _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref darkFlag, sizeof(int));
        }

        if (!AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        ElementTheme resolvedTheme = isDark ? ElementTheme.Dark : ElementTheme.Light;
        Color fg = SvaramDesignResources.ResolveColor(resolvedTheme, "SvTextPrimaryBrush");
        Color mutedFg = SvaramDesignResources.ResolveColor(resolvedTheme, "SvTextMutedBrush");
        Color hoverBg = isDark ? Color.FromArgb(24, 0xFF, 0xFF, 0xFF) : Color.FromArgb(18, 0x00, 0x00, 0x00);
        Color pressedBg = isDark ? Color.FromArgb(38, 0xFF, 0xFF, 0xFF) : Color.FromArgb(30, 0x00, 0x00, 0x00);

        AppWindowTitleBar titleBar = AppWindow.TitleBar;
        titleBar.BackgroundColor = Colors.Transparent;
        titleBar.InactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ForegroundColor = fg;
        titleBar.InactiveForegroundColor = mutedFg;
        titleBar.ButtonForegroundColor = fg;
        titleBar.ButtonInactiveForegroundColor = mutedFg;
        titleBar.ButtonHoverBackgroundColor = hoverBg;
        titleBar.ButtonHoverForegroundColor = fg;
        titleBar.ButtonPressedBackgroundColor = pressedBg;
        titleBar.ButtonPressedForegroundColor = fg;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int attributeValue, int attributeSize);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);
}
