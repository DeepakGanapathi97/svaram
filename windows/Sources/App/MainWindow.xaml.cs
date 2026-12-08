using System.ComponentModel;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Svaram.Features;
using Svaram.Models;
using Svaram.State;
using Windows.Graphics;
using WinRT.Interop;

namespace Svaram.App;

/// <summary>Primary desktop hub window hosting Studio, Transcripts, Vocabulary, Preferences, and Setup.</summary>
public sealed partial class MainWindow : Window
{
    private const int MinWidthPx = 780;
    private const int MinHeightPx = 540;

    private AppState? _appState;
    private HubShellView? _shellView;
    private WindowChromeController? _chrome;
    private bool _allowClose;
    private bool _isClampingSize;

    /// <summary>Initializes a new <see cref="MainWindow"/>.</summary>
    public MainWindow()
    {
        InitializeComponent();
        Title = "Svaram";
        AppWindow.Title = "Svaram";
        AppWindow.Resize(new SizeInt32(1140, 760));

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Svaram.ico");
        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }

        AppWindow.Closing += OnAppWindowClosing;
        AppWindow.Changed += OnAppWindowChanged;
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
        _chrome = new WindowChromeController(this, _shellView);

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
        _chrome?.RefreshTheme();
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

        SizeInt32 size = sender.Size;
        if (size.Width < MinWidthPx || size.Height < MinHeightPx)
        {
            _isClampingSize = true;
            try
            {
                sender.Resize(new SizeInt32(
                    Math.Max(MinWidthPx, size.Width),
                    Math.Max(MinHeightPx, size.Height)));
            }
            finally
            {
                _isClampingSize = false;
            }
        }
    }
}
