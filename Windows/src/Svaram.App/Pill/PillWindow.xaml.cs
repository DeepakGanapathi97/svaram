using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Interop;
using Svaram.Core.Services;
using Svaram.Platform.Windowing;

namespace Svaram.App.Pill;

[SupportedOSPlatform("windows10.0.14393")]
public partial class PillWindow : Window
{
    private const int SwShowNoActivate = 4;

    private readonly SvaramCoordinator _coordinator;
    private HwndSource? _hwndSource;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    public PillWindow(SvaramCoordinator coordinator)
    {
        InitializeComponent();
        _coordinator = coordinator;
        DataContext = coordinator;

        SourceInitialized += OnSourceInitialized;
        _coordinator.FloatingPillVisibilityChanged += OnVisibilityChanged;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        nint hwnd = new WindowInteropHelper(this).Handle;
        NoActivateWindow.ApplyNoActivateStyles(hwnd);
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WndProc);
        Reposition();
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == NoActivateWindow.WmMouseActivate)
        {
            handled = true;
            return NoActivateWindow.MaNoActivate;
        }
        return nint.Zero;
    }

    private void OnVisibilityChanged(bool shouldShow)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (shouldShow && _coordinator.ShouldShowFloatingPill)
            {
                nint hwnd = new WindowInteropHelper(this).EnsureHandle();
                Reposition();
                if (!IsVisible)
                {
                    Show();
                }
                if (hwnd != nint.Zero)
                {
                    ShowWindow(hwnd, SwShowNoActivate);
                }
            }
            else if (IsVisible)
            {
                Hide();
            }
        });
    }

    public void Reposition()
    {
        nint hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != nint.Zero)
        {
            (double leftDip, double topDip) = NoActivateWindow.ComputeCurrentBottomCenterDip(hwnd, Width, Height, bottomMarginDip: 44.0);
            Left = leftDip;
            Top = topDip;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _coordinator.FloatingPillVisibilityChanged -= OnVisibilityChanged;
        _hwndSource?.RemoveHook(WndProc);
        base.OnClosed(e);
    }
}
