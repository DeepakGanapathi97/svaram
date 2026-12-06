using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Svaram.Design;
using Svaram.Features;
using Svaram.Models;
using Svaram.State;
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

        RootGrid.ActualThemeChanged += (_, _) => UpdateTitleBarTheme(RootGrid.RequestedTheme);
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

        ApplyAppearance(appState.Appearance);
        appState.PropertyChanged += OnAppStatePropertyChanged;
    }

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

        _shellView?.Detach();
        _shellView = null;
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

    private void UpdateTitleBarTheme(ElementTheme explicitTheme)
    {
        bool isDark = explicitTheme switch
        {
            ElementTheme.Dark => true,
            ElementTheme.Light => false,
            _ => RootGrid.ActualTheme == ElementTheme.Dark,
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

        AppWindowTitleBar titleBar = AppWindow.TitleBar;
        Color bg = ResolveColor("SvBgCanvasBrush", isDark ? Color.FromArgb(255, 0x14, 0x13, 0x12) : Color.FromArgb(255, 0xF7, 0xF6, 0xF3));
        Color fg = ResolveColor("SvTextPrimaryBrush", isDark ? Color.FromArgb(255, 0xED, 0xEB, 0xE7) : Color.FromArgb(255, 0x1C, 0x1B, 0x19));
        Color mutedFg = ResolveColor("SvTextSecondaryBrush", isDark ? Color.FromArgb(255, 0xA9, 0xA4, 0x9C) : Color.FromArgb(255, 0x5A, 0x57, 0x51));
        Color hoverBg = ResolveColor("SvBgRaisedBrush", isDark ? Color.FromArgb(255, 0x26, 0x24, 0x22) : Color.FromArgb(255, 0xEF, 0xED, 0xE8));

        titleBar.BackgroundColor = bg;
        titleBar.InactiveBackgroundColor = bg;
        titleBar.ForegroundColor = fg;
        titleBar.InactiveForegroundColor = mutedFg;
        titleBar.ButtonBackgroundColor = bg;
        titleBar.ButtonInactiveBackgroundColor = bg;
        titleBar.ButtonForegroundColor = fg;
        titleBar.ButtonInactiveForegroundColor = mutedFg;
        titleBar.ButtonHoverBackgroundColor = hoverBg;
        titleBar.ButtonHoverForegroundColor = fg;
        titleBar.ButtonPressedBackgroundColor = hoverBg;
        titleBar.ButtonPressedForegroundColor = fg;
    }

    private Color ResolveColor(string brushKey, Color fallback) =>
        SvaramDesignResources.ResolveBrush(RootGrid, brushKey) is SolidColorBrush solid
            ? solid.Color
            : fallback;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int attributeValue, int attributeSize);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);
}
