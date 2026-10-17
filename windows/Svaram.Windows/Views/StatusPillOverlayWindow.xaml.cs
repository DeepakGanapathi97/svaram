using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Svaram.Windows.Services;

namespace Svaram.Windows.Views;

/// <summary>
/// Non-activating bottom overlay pill for Windows.
/// Uses WS_EX_NOACTIVATE (0x08000000) | WS_EX_TOPMOST (0x00000008) | WS_EX_TOOLWINDOW (0x00000080)
/// and returns MA_NOACTIVATE (3) on WM_MOUSEACTIVATE so clicking ✓ or ✕ never steals focus
/// from the user's active editor window. Hidden when idle (PillStateKind.Resting).
/// </summary>
public partial class StatusPillOverlayWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_NOACTIVATE = 3;

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    public StatusPillOverlayWindow()
    {
        InitializeComponent();
        PositionAtBottomCenter();

        AppState.Shared.OnFloatingPillVisibilityChanged += visible =>
        {
            Dispatcher.Invoke(() =>
            {
                if (visible)
                {
                    PositionAtBottomCenter();
                    Show();
                }
                else
                {
                    Hide();
                }
            });
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var helper = new WindowInteropHelper(this);
        IntPtr exStyle = GetWindowLongPtr(helper.Handle, GWL_EXSTYLE);
        SetWindowLongPtr(
            helper.Handle,
            GWL_EXSTYLE,
            new IntPtr(exStyle.ToInt64() | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST));

        HwndSource.FromHwnd(helper.Handle)?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(MA_NOACTIVATE);
        }
        return IntPtr.Zero;
    }

    private void PositionAtBottomCenter()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Left + (workArea.Width - Width) / 2.0;
        Top = workArea.Bottom - Height - 18.0;
    }

    private void DoneButton_Click(object sender, RoutedEventArgs e)
    {
        AppState.Shared.FinishVoiceSession();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        AppState.Shared.CancelVoiceSession();
    }
}
