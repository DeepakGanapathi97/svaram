using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Svaram.Design;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI;

namespace Svaram.Features;

/// <summary>
/// Makes the hub window feel native to Windows 11: Mica behind the shell, the top bar merged into the
/// title bar (drag, double-click to maximize, snap layouts on the caption buttons), clickable tabs and
/// buttons inside it, and caption buttons themed from Svaram tokens.
/// </summary>
public sealed class WindowChromeController
{
    private readonly Window _window;
    private readonly HubShellView _shell;

    /// <summary>Applies the backdrop and title bar integration to <paramref name="window"/> hosting <paramref name="shell"/>.</summary>
    public WindowChromeController(Window window, HubShellView shell)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _shell = shell ?? throw new ArgumentNullException(nameof(shell));

        if (MicaController.IsSupported())
        {
            _window.SystemBackdrop = new MicaBackdrop { Kind = MicaKind.Base };
            _shell.UseSystemBackdrop = true;
        }

        if (!AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        _window.ExtendsContentIntoTitleBar = true;
        _window.AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        _window.SetTitleBar(_shell.TitleBarRegion);

        _shell.TitleBarLayoutChanged += (_, _) => UpdateTitleBarRegions();
        _shell.TitleBarRegion.SizeChanged += (_, _) => UpdateTitleBarRegions();
        _shell.Loaded += (_, _) => UpdateTitleBarRegions();
        _shell.ActualThemeChanged += (_, _) => ApplyCaptionButtonColors();
        _window.AppWindow.Changed += (_, args) =>
        {
            if (args.DidSizeChange || args.DidPresenterChange)
            {
                UpdateTitleBarRegions();
            }
        };

        ApplyCaptionButtonColors();
        UpdateTitleBarRegions();
    }

    /// <summary>Re-applies caption button colors after an explicit appearance change.</summary>
    public void RefreshTheme() => ApplyCaptionButtonColors();

    private void UpdateTitleBarRegions()
    {
        if (_shell.XamlRoot is not XamlRoot root || !_window.ExtendsContentIntoTitleBar)
        {
            return;
        }

        double scale = root.RasterizationScale;
        AppWindowTitleBar titleBar = _window.AppWindow.TitleBar;
        _shell.SetCaptionInsets(titleBar.LeftInset / scale, titleBar.RightInset / scale);

        List<RectInt32> passthrough = [];
        foreach (FrameworkElement element in _shell.TitleBarInteractiveElements)
        {
            if (element.Visibility != Visibility.Visible || element.ActualWidth <= 0 || element.ActualHeight <= 0)
            {
                continue;
            }

            Rect bounds = element.TransformToVisual(null).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            passthrough.Add(new RectInt32(
                (int)Math.Round(bounds.X * scale),
                (int)Math.Round(bounds.Y * scale),
                (int)Math.Round(bounds.Width * scale),
                (int)Math.Round(bounds.Height * scale)));
        }

        InputNonClientPointerSource.GetForWindowId(_window.AppWindow.Id)
            .SetRegionRects(NonClientRegionKind.Passthrough, [.. passthrough]);
    }

    private void ApplyCaptionButtonColors()
    {
        if (!AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        Color text = ColorOf("SvTextPrimaryBrush");
        Color muted = ColorOf("SvTextMutedBrush");
        Color clear = Microsoft.UI.Colors.Transparent;
        AppWindowTitleBar titleBar = _window.AppWindow.TitleBar;

        titleBar.ButtonBackgroundColor = clear;
        titleBar.ButtonInactiveBackgroundColor = clear;
        titleBar.ButtonForegroundColor = text;
        titleBar.ButtonHoverForegroundColor = text;
        titleBar.ButtonPressedForegroundColor = text;
        titleBar.ButtonInactiveForegroundColor = muted;
        titleBar.ButtonHoverBackgroundColor = Color.FromArgb(0x14, text.R, text.G, text.B);
        titleBar.ButtonPressedBackgroundColor = Color.FromArgb(0x24, text.R, text.G, text.B);
    }

    private Color ColorOf(string key) =>
        SvaramDesignResources.ResolveBrush(_shell, key) is SolidColorBrush solid
            ? solid.Color
            : Microsoft.UI.Colors.Gray;
}
