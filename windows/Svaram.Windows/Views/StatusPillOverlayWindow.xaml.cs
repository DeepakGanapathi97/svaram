using System;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Svaram.Win32.Shell;

namespace Svaram.Windows.Views;

/// <summary>
/// Non-activating obsidian HUD overlay floating 44 DIP above the active monitor taskbar
/// with WS_EX_NOACTIVATE + WM_MOUSEACTIVATE guard so button clicks never steal cursor focus.
/// </summary>
public partial class StatusPillOverlayWindow : Window
{
    private const int WmMouseActivate = 0x0021;
    private static readonly IntPtr MaNoActivate = new(3);
    private static readonly Brush[] AmberPulseBrushes = CreateFrozenAmberPulseBrushes();

    private readonly AppState _appState;
    private Storyboard? _spinnerStoryboard;
    private Brush? _amberBrush;
    private Brush? _primaryBrush;
    private Brush? _greenBrush;
    private Brush? _amberBrightBrush;
    private Brush? _redBrush;
    private int _lastAmberBin = -1;

    public StatusPillOverlayWindow(AppState appState)
    {
        InitializeComponent();
        _appState = appState;

        _appState.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AppState.PillState) or nameof(AppState.SelectedMode) or nameof(AppState.ShowFloatingPill))
            {
                Dispatcher.InvokeAsync(SyncVisualState);
            }
        };

        _appState.AudioService.WaveformUpdated += levels =>
        {
            if (!_appState.AudioService.IsRecording) return;
            Dispatcher.InvokeAsync(() => UpdateWaveforms(levels));
        };

        _appState.FloatingPillVisibilityChanged += visible =>
        {
            Dispatcher.InvokeAsync(() =>
            {
                if (visible && !_appState.PillState.IsResting)
                {
                    RepositionOnActiveMonitor();
                    SyncVisualState();
                    if (!IsVisible)
                    {
                        PillCapsule.Opacity = 0;
                        Show();
                        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120))
                        {
                            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                        };
                        PillCapsule.BeginAnimation(OpacityProperty, fadeIn);
                    }
                }
                else
                {
                    StopSpinner();
                    if (IsVisible) Hide();
                }
            });
        };

        SyncVisualState();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        MonitorDpiHelper.MakeNonActivatingOverlay(hwnd);
        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
        RepositionOnActiveMonitor();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmMouseActivate)
        {
            handled = true;
            return MaNoActivate;
        }
        return IntPtr.Zero;
    }

    public void RepositionOnActiveMonitor()
    {
        MonitorWorkBoundsDip bounds = MonitorDpiHelper.GetActiveMonitorWorkBoundsDip();
        Left = bounds.Left + ((bounds.Width - Width) / 2.0);
        Top = bounds.Top + bounds.Height - Height - 44.0;
    }

    private void UpdateWaveforms(double[] levels)
    {
        if (!IsVisible && !_appState.PillState.IsListening) return;

        double peak = levels.Length > 0 ? levels.Max() : 0.12;
        bool isCapturing = _appState.AudioService.IsRecording && peak > 0.14;
        PillWaveBars.UpdateState(levels, isCapturing);

        if (_appState.PillState.IsListening)
        {
            double intensity = Math.Clamp(peak, 0.45, 1.0);
            int bin = (int)Math.Round(((intensity - 0.45) / 0.55) * (AmberPulseBrushes.Length - 1));
            bin = Math.Clamp(bin, 0, AmberPulseBrushes.Length - 1);
            if (bin != _lastAmberBin)
            {
                _lastAmberBin = bin;
                PillCapsule.BorderBrush = AmberPulseBrushes[bin];
            }
        }
    }

    public void SyncVisualState()
    {
        PillIndicatorState st = _appState.PillState;
        ListeningPanel.Visibility = Visibility.Collapsed;
        ProcessingPanel.Visibility = Visibility.Collapsed;
        CompletedPanel.Visibility = Visibility.Collapsed;
        ErrorPanel.Visibility = Visibility.Collapsed;
        StopSpinner();
        _lastAmberBin = -1;

        _amberBrush ??= (Brush)FindResource("BrushAccentAmber");
        _primaryBrush ??= (Brush)FindResource("BrushAccentPrimary");
        _greenBrush ??= (Brush)FindResource("BrushStatusSuccessBright");
        _amberBrightBrush ??= (Brush)FindResource("BrushAccentAmberBright");
        _redBrush ??= (Brush)FindResource("BrushStatusErrorBright");

        switch (st.Kind)
        {
            case PillStateKind.ListeningPtt:
            case PillStateKind.ListeningLocked:
                ListeningPanel.Visibility = Visibility.Visible;
                PillWaveBars.UpdateState(_appState.AudioService.WaveformLevels, _appState.AudioService.IsRecording);
                PillCapsule.BorderBrush = _amberBrush;
                break;

            case PillStateKind.Processing:
                ProcessingPanel.Visibility = Visibility.Visible;
                ProcessingLabel.Text = string.IsNullOrWhiteSpace(st.Message)
                    ? _appState.SelectedMode.ProcessingStatusText()
                    : st.Message.TrimEnd('.', '…');
                PillCapsule.BorderBrush = _primaryBrush;
                StartSpinner();
                break;

            case PillStateKind.Completed:
                CompletedPanel.Visibility = Visibility.Visible;
                string msg = string.IsNullOrWhiteSpace(st.Message) ? _appState.SelectedMode.CompletedStatusText() : st.Message;
                bool isNoSpeech = msg.Contains("No speech", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("Too short", StringComparison.OrdinalIgnoreCase);
                Brush statusBrush = isNoSpeech ? _amberBrightBrush : _greenBrush;
                CompletedDot.Fill = statusBrush;
                CompletedIcon.IconKey = isNoSpeech ? "IconWaveform" : "IconCheck";
                CompletedIcon.IconBrush = statusBrush;
                CompletedLabel.Foreground = statusBrush;
                CompletedLabel.Text = msg;
                PillCapsule.BorderBrush = isNoSpeech ? _primaryBrush : _greenBrush;
                break;

            case PillStateKind.Error:
                ErrorPanel.Visibility = Visibility.Visible;
                ErrorLabel.Text = string.IsNullOrWhiteSpace(st.Message) ? "Set Gemini API Key in Preferences" : st.Message;
                PillCapsule.BorderBrush = _redBrush;
                break;
        }
    }

    private static Brush[] CreateFrozenAmberPulseBrushes()
    {
        var brushes = new Brush[8];
        for (int i = 0; i < brushes.Length; i++)
        {
            double alpha = 0.45 + (0.55 * i / (brushes.Length - 1));
            var b = new SolidColorBrush(Color.FromArgb((byte)(alpha * 255), 245, 158, 11));
            b.Freeze();
            brushes[i] = b;
        }
        return brushes;
    }

    private void StartSpinner()
    {
        if (_spinnerStoryboard != null) return;
        var anim = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(950))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        Storyboard.SetTarget(anim, SpinnerRotate);
        Storyboard.SetTargetProperty(anim, new PropertyPath(RotateTransform.AngleProperty));
        _spinnerStoryboard = new Storyboard();
        _spinnerStoryboard.Children.Add(anim);
        _spinnerStoryboard.Begin();
    }

    private void StopSpinner()
    {
        _spinnerStoryboard?.Stop();
        _spinnerStoryboard = null;
        SpinnerRotate.Angle = 0;
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e) =>
        _ = _appState.FinishVoiceSessionAsync();

    private void OnCancelClicked(object sender, RoutedEventArgs e) =>
        _appState.CancelVoiceSession();
}
