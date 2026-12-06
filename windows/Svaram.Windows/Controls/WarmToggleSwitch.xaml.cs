using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Svaram.Windows.Controls;

public partial class WarmToggleSwitch : UserControl
{
    public static readonly DependencyProperty IsCheckedProperty =
        DependencyProperty.Register(
            nameof(IsChecked),
            typeof(bool),
            typeof(WarmToggleSwitch),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnCheckedChanged));

    public bool IsChecked
    {
        get => (bool)GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    public event RoutedEventHandler? Toggled;

    private Brush? _onBrush;
    private Brush? _offBrush;

    public WarmToggleSwitch()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateVisuals(animate: false);
    }

    private static void OnCheckedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is WarmToggleSwitch sw)
        {
            sw.UpdateVisuals(animate: sw.IsLoaded);
            if (UIElementAutomationPeer.FromElement(sw) is WarmToggleAutomationPeer peer && e.OldValue is bool oldVal && e.NewValue is bool newVal)
            {
                peer.RaiseToggleStateChanged(oldVal, newVal);
            }
        }
    }

    private void OnToggleClicked(object sender, MouseButtonEventArgs e)
    {
        ToggleFromUser();
        e.Handled = true;
    }

    private void OnToggleKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Space or Key.Enter)
        {
            ToggleFromUser();
            e.Handled = true;
        }
    }

    internal void ToggleFromUser()
    {
        IsChecked = !IsChecked;
        Toggled?.Invoke(this, new RoutedEventArgs());
    }

    private void UpdateVisuals(bool animate)
    {
        _onBrush ??= Application.Current?.TryFindResource("BrushAccentPrimary") as Brush ?? Brushes.DarkOrange;
        _offBrush ??= Application.Current?.TryFindResource("BrushBorderStrong") as Brush ?? Brushes.LightGray;
        TrackBorder.Background = IsChecked ? _onBrush : _offBrush;

        double targetX = IsChecked ? 16.0 : 0.0;
        if (!animate)
        {
            KnobTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            KnobTranslate.X = targetX;
            return;
        }

        var slide = new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(110))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        KnobTranslate.BeginAnimation(TranslateTransform.XProperty, slide);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new WarmToggleAutomationPeer(this);

    private sealed class WarmToggleAutomationPeer(WarmToggleSwitch owner)
        : FrameworkElementAutomationPeer(owner), IToggleProvider
    {
        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.Toggle ? this : base.GetPattern(patternInterface);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.CheckBox;

        public ToggleState ToggleState => owner.IsChecked ? ToggleState.On : ToggleState.Off;

        public void Toggle() => owner.ToggleFromUser();

        public void RaiseToggleStateChanged(bool oldVal, bool newVal) =>
            RaisePropertyChangedEvent(
                TogglePatternIdentifiers.ToggleStateProperty,
                oldVal ? ToggleState.On : ToggleState.Off,
                newVal ? ToggleState.On : ToggleState.Off);
    }
}
