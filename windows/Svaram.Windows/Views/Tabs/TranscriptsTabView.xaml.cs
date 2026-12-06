using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Svaram.Core.Models;
using Svaram.Core.Services;

namespace Svaram.Windows.Views.Tabs;

public partial class TranscriptsTabView : UserControl
{
    private static readonly Brush SelectedWashBrush = CreateFrozenSelectedWashBrush();

    private readonly AppState _appState;
    private readonly List<(Guid Id, Border RowContainer, Border Stripe, Border? WpmBadge, TextBlock? WpmText, TextBlock AppTimeText, TextBlock PreviewText)> _masterRows = new();
    private DictationRecord? _subscribedRecord;
    private bool _syncingSearch;
    private bool _needsRefresh = true;

    public TranscriptsTabView(AppState appState)
    {
        InitializeComponent();
        _appState = appState;

        _appState.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.ActiveTranscriptRecord))
            {
                Dispatcher.InvokeAsync(() =>
                {
                    if (!IsVisible) { _needsRefresh = true; return; }
                    UpdateMasterSelection();
                    RefreshInspector();
                });
            }
            else if (e.PropertyName is nameof(AppState.FilteredHistory) or nameof(AppState.SelectedHotkey))
            {
                Dispatcher.InvokeAsync(RefreshUi);
            }
            else if (e.PropertyName is nameof(AppState.CopiedRecordId)
                or nameof(AppState.EnhancingRecordId)
                or nameof(AppState.SelectedCurrency)
                or nameof(AppState.UsdToInrRate)
                or nameof(AppState.IsTransformingRecord))
            {
                Dispatcher.InvokeAsync(() =>
                {
                    if (!IsVisible) { _needsRefresh = true; return; }
                    RefreshInspector();
                });
            }
        };
        _appState.History.CollectionChanged += (_, _) => Dispatcher.InvokeAsync(RefreshUi);
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && _needsRefresh)
            {
                _needsRefresh = false;
                RefreshUi();
            }
        };
        Loaded += (_, _) =>
        {
            _needsRefresh = false;
            RefreshUi();
        };
    }

    public void RefreshUi()
    {
        if (!IsVisible && IsLoaded)
        {
            _needsRefresh = true;
            return;
        }

        _syncingSearch = true;
        if (TranscriptSearchBox.Text != _appState.HistorySearchQuery)
        {
            TranscriptSearchBox.Text = _appState.HistorySearchQuery;
        }
        _syncingSearch = false;

        int count = _appState.History.Count;
        SearchPlaceholder.Text = $"Search {count} transcripts...";
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(TranscriptSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        ClearSearchButton.Visibility = string.IsNullOrEmpty(TranscriptSearchBox.Text) ? Visibility.Collapsed : Visibility.Visible;

        RebuildMasterList();
        RefreshInspector();
    }

    private void RebuildMasterList()
    {
        IReadOnlyList<DictationRecord> list = _appState.FilteredHistory;
        DictationRecord? active = _appState.ActiveTranscriptRecord;
        _masterRows.Clear();

        if (list.Count == 0)
        {
            EmptyListState.Visibility = Visibility.Visible;
            MasterListScroller.Visibility = Visibility.Collapsed;
            EmptyListHint.Text = $"Press {_appState.SelectedHotkey.PillBadge()} anywhere on Windows to capture.";
            return;
        }

        EmptyListState.Visibility = Visibility.Collapsed;
        MasterListScroller.Visibility = Visibility.Visible;
        MasterSectionsPanel.Children.Clear();

        Brush subtleBg = (Brush)FindResource("BrushBgSurfaceSubtle");
        Brush borderSubtle = (Brush)FindResource("BrushBorderSubtle");
        Brush accentPrimary = (Brush)FindResource("BrushAccentPrimary");
        Brush amberInk = (Brush)FindResource("BrushAccentAmberInk");
        Brush textPrimary = (Brush)FindResource("BrushTextPrimary");
        Brush textSecondary = (Brush)FindResource("BrushTextSecondary");
        Brush textMuted = (Brush)FindResource("BrushTextMuted");
        Brush statusSuccess = (Brush)FindResource("BrushStatusSuccess");
        Brush successWash = (Brush)FindResource("BrushStatusSuccessWash");
        FontFamily fontSans = (FontFamily)FindResource("FontSans");
        FontFamily fontMono = (FontFamily)FindResource("FontMono");

        string? lastDay = null;
        foreach (DictationRecord rec in list)
        {
            if (rec.DaySectionHeader != lastDay)
            {
                lastDay = rec.DaySectionHeader;
                MasterSectionsPanel.Children.Add(new Border
                {
                    Background = subtleBg,
                    BorderBrush = borderSubtle,
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Padding = new Thickness(16, 8, 16, 8),
                    Child = new TextBlock
                    {
                        Text = lastDay.ToUpperInvariant(),
                        FontFamily = fontMono,
                        FontSize = 10.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = textMuted
                    }
                });
            }

            bool isSelected = active?.Id == rec.Id;
            var rowBtn = new Button
            {
                Style = (Style)FindResource("SvaramFlatButton"),
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };

            var rowContainer = new Border
            {
                Background = isSelected ? SelectedWashBrush : Brushes.Transparent,
                BorderBrush = borderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1)
            };

            var rowGrid = new Grid();
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var stripe = new Border { Background = isSelected ? accentPrimary : Brushes.Transparent };
            Grid.SetColumn(stripe, 0);
            rowGrid.Children.Add(stripe);

            var contentStack = new StackPanel { Margin = new Thickness(14, 12, 14, 12) };
            var topDock = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            Border? wpmBadge = null;
            TextBlock? wpmText = null;
            if (rec.WordsPerMinute > 0)
            {
                wpmText = new TextBlock
                {
                    Text = $"{rec.WordsPerMinute} WPM",
                    FontFamily = fontMono,
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = isSelected ? statusSuccess : textMuted
                };
                wpmBadge = new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Background = isSelected ? successWash : Brushes.Transparent,
                    Padding = isSelected ? new Thickness(6, 2, 6, 2) : new Thickness(0),
                    Child = wpmText
                };
                DockPanel.SetDock(wpmBadge, Dock.Right);
                topDock.Children.Add(wpmBadge);
            }

            string appTime = string.IsNullOrWhiteSpace(rec.TargetAppName) ? rec.ShortTime : $"{rec.ShortTime} · {rec.TargetAppName}";
            var appTimeText = new TextBlock
            {
                Text = appTime,
                FontFamily = fontMono,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = isSelected ? amberInk : textMuted,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            topDock.Children.Add(appTimeText);
            contentStack.Children.Add(topDock);

            var previewText = new TextBlock
            {
                Text = SingleLinePreview(rec.DisplayedText),
                FontFamily = fontSans,
                FontSize = 12.5,
                FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Medium,
                Foreground = textPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            contentStack.Children.Add(previewText);

            contentStack.Children.Add(new TextBlock
            {
                Text = $"{rec.ActiveMode.Title()} · {rec.ShortDuration}",
                FontFamily = fontSans,
                FontSize = 11,
                Foreground = textSecondary,
                Margin = new Thickness(0, 4, 0, 0)
            });

            Grid.SetColumn(contentStack, 1);
            rowGrid.Children.Add(contentStack);
            rowContainer.Child = rowGrid;
            rowBtn.Content = rowContainer;
            rowBtn.Click += (_, _) => _appState.SelectedHistoryRecordId = rec.Id;
            MasterSectionsPanel.Children.Add(rowBtn);
            _masterRows.Add((rec.Id, rowContainer, stripe, wpmBadge, wpmText, appTimeText, previewText));
        }
    }

    private void UpdateMasterSelection()
    {
        Guid? activeId = _appState.ActiveTranscriptRecord?.Id;
        Brush accentPrimary = (Brush)FindResource("BrushAccentPrimary");
        Brush amberInk = (Brush)FindResource("BrushAccentAmberInk");
        Brush textMuted = (Brush)FindResource("BrushTextMuted");
        Brush statusSuccess = (Brush)FindResource("BrushStatusSuccess");
        Brush successWash = (Brush)FindResource("BrushStatusSuccessWash");

        foreach ((Guid id, Border rowContainer, Border stripe, Border? wpmBadge, TextBlock? wpmText, TextBlock appTimeText, TextBlock previewText) in _masterRows)
        {
            bool isSelected = activeId == id;
            rowContainer.Background = isSelected ? SelectedWashBrush : Brushes.Transparent;
            stripe.Background = isSelected ? accentPrimary : Brushes.Transparent;
            if (wpmBadge != null && wpmText != null)
            {
                wpmBadge.Background = isSelected ? successWash : Brushes.Transparent;
                wpmBadge.Padding = isSelected ? new Thickness(6, 2, 6, 2) : new Thickness(0);
                wpmText.Foreground = isSelected ? statusSuccess : textMuted;
            }
            appTimeText.Foreground = isSelected ? amberInk : textMuted;
            previewText.FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Medium;
        }
    }

    private void RefreshInspector()
    {
        DictationRecord? record = _appState.ActiveTranscriptRecord;
        if (!ReferenceEquals(_subscribedRecord, record))
        {
            if (_subscribedRecord != null)
            {
                _subscribedRecord.PropertyChanged -= OnActiveRecordPropertyChanged;
            }
            _subscribedRecord = record;
            if (_subscribedRecord != null)
            {
                _subscribedRecord.PropertyChanged += OnActiveRecordPropertyChanged;
            }
        }

        if (record == null)
        {
            EmptyInspectorState.Visibility = Visibility.Visible;
            PopulatedInspectorPanel.Visibility = Visibility.Collapsed;
            return;
        }

        EmptyInspectorState.Visibility = Visibility.Collapsed;
        PopulatedInspectorPanel.Visibility = Visibility.Visible;

        string costStr = record.FormattedCost(_appState.SelectedCurrency, _appState.UsdToInrRate);
        string appPart = string.IsNullOrWhiteSpace(record.TargetAppName) ? "" : $" · {record.TargetAppName}";
        DetailMetaLine.Text = $"{record.DaySectionHeader} · {record.FormattedTimeAndDuration} · {record.WordCount} words · {record.WordsPerMinute} WPM · {costStr}{appPart}";

        string presetTitle = _appState.ActivePreset(record.ActiveMode)?.Title ?? "";
        if (presetTitle.Contains('(')) presetTitle = presetTitle[..presetTitle.IndexOf('(')].Trim();
        DetailHeading.Text = string.IsNullOrEmpty(presetTitle) ? record.ActiveMode.Title() : $"{record.ActiveMode.Title()} · {presetTitle}";

        bool isCopied = _appState.CopiedRecordId == record.Id;
        DetailCopyText.Text = isCopied ? "Copied" : "Copy";
        DetailCopyText.Foreground = (Brush)FindResource(isCopied ? "BrushStatusSuccess" : "BrushTextPrimary");

        bool isEnhancing = _appState.EnhancingRecordId == record.Id;
        DetailRedictateBg.Background = (Brush)FindResource(isEnhancing ? "BrushAccentAmberWash" : "BrushTextPrimary");
        DetailRedictateText.Text = isEnhancing ? "Finish Enhance" : "Re-dictate";
        DetailRedictateText.Foreground = (Brush)FindResource(isEnhancing ? "BrushAccentAmberInk" : "BrushBgSurface");

        bool isTransforming = _appState.IsTransformingRecord(record.Id);
        DetailTransformingBanner.Visibility = isTransforming ? Visibility.Visible : Visibility.Collapsed;
        DetailEnhancingBanner.Visibility = (!isTransforming && isEnhancing) ? Visibility.Visible : Visibility.Collapsed;
        DetailMarkdownViewer.Visibility = (!isTransforming && !isEnhancing) ? Visibility.Visible : Visibility.Collapsed;
        DetailMarkdownViewer.MarkdownText = record.DisplayedText;

        DetailOriginalSection.Visibility = string.IsNullOrWhiteSpace(record.OriginalTranscript) ? Visibility.Collapsed : Visibility.Visible;
        ToggleRawLabel.Text = record.IsShowingOriginal ? "Show formatted output" : "Focus raw verbatim";
        DetailOriginalQuote.Text = $"\"{record.OriginalTranscript}\"";

        RebuildBottomModeChips(record);
    }

    private void RebuildBottomModeChips(DictationRecord record)
    {
        RewriteModesRow.Children.Clear();
        Brush textPrimary = (Brush)FindResource("BrushTextPrimary");
        Brush bgSurface = (Brush)FindResource("BrushBgSurface");
        Brush subtleBg = (Brush)FindResource("BrushBgSurfaceSubtle");
        Brush textSecondary = (Brush)FindResource("BrushTextSecondary");
        Brush borderSubtle = (Brush)FindResource("BrushBorderSubtle");
        FontFamily fontSans = (FontFamily)FindResource("FontSans");

        foreach (OutputMode mode in OutputModeExtensions.All)
        {
            bool isActive = !record.IsShowingOriginal && record.ActiveMode == mode;
            var btn = new Button
            {
                Style = (Style)FindResource("SvaramFlatButton"),
                Margin = new Thickness(0, 0, 6, 0)
            };
            btn.Content = new Border
            {
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(11, 5.5, 11, 5.5),
                Background = isActive ? textPrimary : subtleBg,
                BorderBrush = isActive ? Brushes.Transparent : borderSubtle,
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = mode.ShortLabel(),
                    FontFamily = fontSans,
                    FontSize = 11.5,
                    FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Medium,
                    Foreground = isActive ? bgSurface : textSecondary
                }
            };
            btn.Click += (_, _) => _ = _appState.SelectOrGenerateVariantAsync(record.Id, mode);
            RewriteModesRow.Children.Add(btn);
        }
    }

    private static string SingleLinePreview(string text)
    {
        string cleaned = text.Replace("**", "", StringComparison.Ordinal).Replace("#", "", StringComparison.Ordinal);
        foreach (string line in cleaned.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            string t = line.Trim();
            if (!string.IsNullOrEmpty(t)) return t;
        }
        return cleaned.Trim();
    }

    private void OnActiveRecordPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!IsVisible) { _needsRefresh = true; return; }
        Dispatcher.InvokeAsync(() =>
        {
            RebuildMasterList();
            RefreshInspector();
        });
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncingSearch) return;
        _appState.HistorySearchQuery = TranscriptSearchBox.Text;
    }

    private static Brush CreateFrozenSelectedWashBrush()
    {
        var b = new SolidColorBrush(Color.FromArgb(115, 254, 243, 199));
        b.Freeze();
        return b;
    }

    private void OnClearSearchClicked(object sender, RoutedEventArgs e)
    {
        TranscriptSearchBox.Text = "";
        _appState.HistorySearchQuery = "";
    }

    private void OnCopyDetailClicked(object sender, RoutedEventArgs e)
    {
        if (_appState.ActiveTranscriptRecord != null)
        {
            _appState.CopyRecord(_appState.ActiveTranscriptRecord);
        }
    }

    private void OnRedictateClicked(object sender, RoutedEventArgs e)
    {
        if (_appState.ActiveTranscriptRecord != null)
        {
            _appState.ToggleEnhancePrompt(_appState.ActiveTranscriptRecord.Id);
        }
    }

    private void OnDeleteClicked(object sender, RoutedEventArgs e)
    {
        if (_appState.ActiveTranscriptRecord != null)
        {
            _appState.PendingDeleteRecordId = _appState.ActiveTranscriptRecord.Id;
        }
    }

    private void OnToggleRawClicked(object sender, RoutedEventArgs e)
    {
        if (_appState.ActiveTranscriptRecord != null)
        {
            _appState.ToggleShowOriginal(_appState.ActiveTranscriptRecord.Id);
            RefreshInspector();
        }
    }
}
