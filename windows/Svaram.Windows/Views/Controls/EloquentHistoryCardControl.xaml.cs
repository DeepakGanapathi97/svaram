using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Svaram.Windows.Models;
using Svaram.Windows.Services;

namespace Svaram.Windows.Views.Controls;

public partial class EloquentHistoryCardControl : UserControl
{
    public static readonly DependencyProperty RecordProperty =
        DependencyProperty.Register(
            nameof(Record),
            typeof(DictationRecord),
            typeof(EloquentHistoryCardControl),
            new PropertyMetadata(null, OnRecordChanged));

    public DictationRecord? Record
    {
        get => (DictationRecord?)GetValue(RecordProperty);
        set => SetValue(RecordProperty, value);
    }

    private static readonly OutputMode[] SupportedPillModes = new[]
    {
        OutputMode.SmartContextual,
        OutputMode.Direct,
        OutputMode.StructuredPrompt,
        OutputMode.Polish,
        OutputMode.KeyPoints,
        OutputMode.Formal,
        OutputMode.Short,
        OutputMode.Long
    };

    public EloquentHistoryCardControl()
    {
        InitializeComponent();
    }

    private static void OnRecordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is EloquentHistoryCardControl control)
        {
            control.BindRecord(e.NewValue as DictationRecord);
        }
    }

    private void BindRecord(DictationRecord? record)
    {
        if (record == null) return;

        TimeAndDurationText.Text = record.FormattedTimeAndDuration;
        AppNameText.Text = string.IsNullOrWhiteSpace(record.TargetAppName) ? "" : $"• {record.TargetAppName}";
        DisplayedContentText.Text = record.DisplayedText;
        ModeBadgeText.Text = record.ActiveModeTitle;
        ToggleOriginalLabel.Text = record.IsShowingOriginal ? "See structured output" : "See original";

        RebuildModePills(record);

        record.PropertyChanged += (_, _) =>
        {
            Dispatcher.Invoke(() =>
            {
                DisplayedContentText.Text = record.DisplayedText;
                ModeBadgeText.Text = record.ActiveModeTitle;
                ToggleOriginalLabel.Text = record.IsShowingOriginal ? "See structured output" : "See original";
                RebuildModePills(record);
            });
        };
    }

    private void RebuildModePills(DictationRecord record)
    {
        ModePillsPanel.Children.Clear();

        foreach (var mode in SupportedPillModes)
        {
            bool isSelected = (!record.IsShowingOriginal && record.ActiveMode == mode);
            var btn = new Button
            {
                Content = mode.PillTitle(),
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Padding = new Thickness(12, 5, 12, 5),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = System.Windows.Input.Cursors.Hand,
                Background = isSelected ? new SolidColorBrush(Color.FromRgb(0x12, 0x12, 0x12)) : Brushes.White,
                Foreground = isSelected ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x1F, 0x1F, 0x1F)),
                BorderThickness = new Thickness(1),
                BorderBrush = isSelected ? Brushes.Transparent : new SolidColorBrush(Color.FromRgb(0xC4, 0xC7, 0xC5))
            };

            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
            borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Button.Background)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding(nameof(Button.BorderBrush)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding(nameof(Button.BorderThickness)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });

            var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
            contentPresenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentPresenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentPresenter);

            template.VisualTree = borderFactory;
            btn.Template = template;

            btn.Click += async (_, _) =>
            {
                if (record.IsShowingOriginal)
                {
                    record.IsShowingOriginal = false;
                }
                await AppState.Shared.SelectOrGenerateVariantAsync(record.Id, mode);
            };

            ModePillsPanel.Children.Add(btn);
        }
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (Record == null) return;
        AppState.Shared.CopyRecord(Record);
        CopyIconText.Text = "✓";
        CopyLabelText.Text = "Copied";
        CopyLabelText.Foreground = new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32));
        CopyIconText.Foreground = new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32));

        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            CopyIconText.Text = "📋";
            CopyLabelText.Text = "Copy";
            CopyLabelText.Foreground = new SolidColorBrush(Color.FromRgb(0x1F, 0x1F, 0x1F));
            CopyIconText.Foreground = new SolidColorBrush(Color.FromRgb(0x1F, 0x1F, 0x1F));
        };
        timer.Start();
    }

    private void ReRecordButton_Click(object sender, RoutedEventArgs e)
    {
        AppState.Shared.StartVoiceSession(locked: true);
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (Record == null) return;
        AppState.Shared.DeleteHistoryRecord(Record.Id);
    }

    private void ToggleOriginalButton_Click(object sender, RoutedEventArgs e)
    {
        if (Record == null) return;
        AppState.Shared.ToggleShowOriginal(Record.Id);
    }
}
