// Windows/src/Svaram.App/Pill/PillWindow.xaml.cs
// Window plumbing and lifecycle for non-activating floating pill window

using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using Svaram.Platform.Windowing;

namespace Svaram.App.Pill;

public partial class PillWindow : Window
{
    private readonly PillViewModel _viewModel;

    public PillWindow(PillViewModel viewModel)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = _viewModel;

        InitializeComponent();

        _viewModel.RequestShow += OnRequestShow;
        _viewModel.RequestClose += OnRequestClose;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var helper = new WindowInteropHelper(this);
        NoActivateWindow.ApplyNoActivateStyles(helper.Handle);

        var source = HwndSource.FromHwnd(helper.Handle);
        source?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        return NoActivateWindow.HandleMouseActivate(msg, ref handled);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Reposition();
    }

    private void Reposition()
    {
        var (left, top) = NoActivateWindow.CalculateBottomCenterPosition(
            Width,
            Height,
            bottomMarginDip: 44.0,
            fallbackScreenWidth: SystemParameters.WorkArea.Width,
            fallbackScreenHeight: SystemParameters.WorkArea.Height
        );
        Left = left;
        Top = top;
    }

    private void OnRequestShow()
    {
        Dispatcher.Invoke(() =>
        {
            Reposition();
            Show();

            // 150 ms fade-in animation
            var fadeIn = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(150))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            BeginAnimation(OpacityProperty, fadeIn);
        });
    }

    private void OnRequestClose()
    {
        Dispatcher.Invoke(() =>
        {
            var fadeOut = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(120))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            fadeOut.Completed += (s, e) =>
            {
                Hide();
                WaveformBars.Reset();
            };
            BeginAnimation(OpacityProperty, fadeOut);
        });
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PillViewModel.AudioLevel))
        {
            WaveformBars.UpdateLevel(_viewModel.AudioLevel);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.RequestShow -= OnRequestShow;
        _viewModel.RequestClose -= OnRequestClose;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        base.OnClosed(e);
    }
}
