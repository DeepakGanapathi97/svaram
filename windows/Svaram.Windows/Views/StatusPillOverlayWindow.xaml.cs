using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Svaram.Windows.Services;

namespace Svaram.Windows.Views;

public partial class StatusPillOverlayWindow : Window
{
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int GWL_EXSTYLE = -20;
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_NOACTIVATE = 3;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    private readonly AppState _appState;
    private readonly Rectangle[] _barElements = new Rectangle[14];

    public StatusPillOverlayWindow() : this(AppState.Shared)
    {
    }

    public StatusPillOverlayWindow(AppState appState)
    {
        _appState = appState;
        InitializeComponent();

        InitializeWaveformBars();

        _appState.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.PillState) || e.PropertyName == nameof(AppState.PillStatusLabel))
            {
                Dispatcher.Invoke(UpdateVisualState);
            }
        };

        _appState.AudioService.OnWaveformLevelsUpdated += levels =>
        {
            Dispatcher.Invoke(() => UpdateWaveform(levels));
        };

        _appState.OnFloatingPillVisibilityChanged += visible =>
        {
            Dispatcher.Invoke(() =>
            {
                if (visible)
                {
                    RepositionAtBottomCenter();
                    Show();
                }
                else
                {
                    Hide();
                }
            });
        };

        Loaded += (_, _) => UpdateVisualState();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var handle = new WindowInteropHelper(this).Handle;
        int exStyle = GetWindowLong(handle, GWL_EXSTYLE);
        SetWindowLong(handle, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST);

        var source = HwndSource.FromHwnd(handle);
        source?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_MOUSEACTIVATE)
        {
            handled = true;
            return (IntPtr)MA_NOACTIVATE;
        }
        return IntPtr.Zero;
    }

    private void InitializeWaveformBars()
    {
        WaveformContainer.Children.Clear();
        var barBrush = new LinearGradientBrush(
            Color.FromRgb(0x73, 0xB8, 0xFF),
            Color.FromRgb(0xFF, 0xFF, 0xFF),
            new Point(0, 1),
            new Point(0, 0));

        for (int i = 0; i < 14; i++)
        {
            var rect = new Rectangle
            {
                Width = 3,
                Height = 6,
                RadiusX = 1.5,
                RadiusY = 1.5,
                Margin = new Thickness(1.25, 0, 1.25, 0),
                Fill = barBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            _barElements[i] = rect;
            WaveformContainer.Children.Add(rect);
        }
    }

    private void UpdateWaveform(float[] levels)
    {
        if (_appState.PillState != PillStateKind.ListeningPtt && _appState.PillState != PillStateKind.ListeningLocked)
            return;

        int count = Math.Min(levels.Length, _barElements.Length);
        for (int i = 0; i < count; i++)
        {
            double height = Math.Clamp(levels[i] * 22.0, 4.0, 22.0);
            _barElements[i].Height = height;
        }
    }

    private void UpdateVisualState()
    {
        switch (_appState.PillState)
        {
            case PillStateKind.ListeningPtt:
            case PillStateKind.ListeningLocked:
                BorderGradient.GradientStops[0].Color = Color.FromRgb(0x42, 0x85, 0xF4);
                BorderGradient.GradientStops[1].Color = Color.FromRgb(0x9C, 0x51, 0xE0);
                StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0x59, 0xA5, 0xFF));
                WaveformContainer.Visibility = Visibility.Visible;
                ProcessingContainer.Visibility = Visibility.Collapsed;
                CompletedContainer.Visibility = Visibility.Collapsed;
                ErrorContainer.Visibility = Visibility.Collapsed;
                DoneButton.Visibility = Visibility.Visible;
                CancelButton.Visibility = Visibility.Visible;
                break;

            case PillStateKind.Processing:
                BorderGradient.GradientStops[0].Color = Color.FromRgb(0x42, 0x85, 0xF4);
                BorderGradient.GradientStops[1].Color = Color.FromRgb(0x6C, 0x5C, 0xE7);
                StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0x6C, 0x5C, 0xE7));
                WaveformContainer.Visibility = Visibility.Collapsed;
                ProcessingContainer.Visibility = Visibility.Visible;
                CompletedContainer.Visibility = Visibility.Collapsed;
                ErrorContainer.Visibility = Visibility.Collapsed;
                DoneButton.Visibility = Visibility.Collapsed;
                CancelButton.Visibility = Visibility.Visible;
                break;

            case PillStateKind.Completed:
                BorderGradient.GradientStops[0].Color = Color.FromRgb(0x34, 0xA8, 0x53);
                BorderGradient.GradientStops[1].Color = Color.FromRgb(0x2E, 0xCC, 0x71);
                StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0x34, 0xA8, 0x53));
                WaveformContainer.Visibility = Visibility.Collapsed;
                ProcessingContainer.Visibility = Visibility.Collapsed;
                CompletedContainer.Visibility = Visibility.Visible;
                ErrorContainer.Visibility = Visibility.Collapsed;
                DoneButton.Visibility = Visibility.Collapsed;
                CancelButton.Visibility = Visibility.Collapsed;
                break;

            case PillStateKind.Error:
                BorderGradient.GradientStops[0].Color = Color.FromRgb(0xEA, 0x43, 0x35);
                BorderGradient.GradientStops[1].Color = Color.FromRgb(0xE6, 0x7E, 0x22);
                StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0xEA, 0x43, 0x35));
                WaveformContainer.Visibility = Visibility.Collapsed;
                ProcessingContainer.Visibility = Visibility.Collapsed;
                CompletedContainer.Visibility = Visibility.Collapsed;
                ErrorContainer.Visibility = Visibility.Visible;
                DoneButton.Visibility = Visibility.Collapsed;
                CancelButton.Visibility = Visibility.Visible;
                break;

            case PillStateKind.Resting:
            default:
                break;
        }
    }

    public void RepositionAtBottomCenter()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Left + (workArea.Width - Width) / 2.0;
        Top = workArea.Bottom - Height - 18.0;
    }

    private void DoneButton_Click(object sender, RoutedEventArgs e)
    {
        _appState.FinishVoiceSession();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        _appState.CancelVoiceSession();
    }
}
