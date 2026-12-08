using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;

namespace Svaram.Features;

/// <summary>Studio's 300px right rail displaying up to eight recent dictations with Insert, Copy, and Transcripts navigation.</summary>
public sealed class StudioRecentRail : UserControl
{
    private readonly AppState _appState;
    private readonly StackPanel _listPanel;
    private readonly TextBlock _headerTitle;
    private readonly Dictionary<Guid, (Border Row, DictationRecord Record)> _rows = new();
    private DictationRecord[]? _renderedRecords;
    private Guid? _renderedCopiedId;
    private readonly Button _seeAllButton;

    /// <summary>Initializes a new <see cref="StudioRecentRail"/> bound to <paramref name="appState"/>.</summary>
    public StudioRecentRail(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));

        Grid layout = new();
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(57) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        Grid headerRow = new()
        {
            Padding = new Thickness(SvaramDesignResources.SpaceLg, 0, SvaramDesignResources.SpaceLg, 0),
        };
        headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _headerTitle = SvaramDesignResources.CreateTextBlock("Recent", SvaramTextRole.CardTitle, this);
        _headerTitle.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_headerTitle, 0);
        headerRow.Children.Add(_headerTitle);

        _seeAllButton = SvaramUiControls.CreateButton(
            "See all",
            tone: SvaramButtonTone.Text,
            height: 28,
            horizontalPadding: SvaramDesignResources.SpaceSm,
            tooltip: "Open Transcripts",
            onClick: () => _appState.SelectedTab = HubTab.Transcripts);
        Grid.SetColumn(_seeAllButton, 1);
        headerRow.Children.Add(_seeAllButton);

        Grid.SetRow(headerRow, 0);
        layout.Children.Add(headerRow);

        Border headerDivider = SvaramUiControls.CreateHairlineDivider();
        Grid.SetRow(headerDivider, 1);
        layout.Children.Add(headerDivider);

        _listPanel = new StackPanel
        {
            Orientation = Orientation.Vertical,
        };
        ScrollViewer scrollViewer = new()
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _listPanel,
        };
        Grid.SetRow(scrollViewer, 2);
        layout.Children.Add(scrollViewer);

        Content = SvaramUiControls.CreateCard(layout, padding: new Thickness(0));

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        SvaramUiControls.RegisterThemeUpdater(this, RebuildForTheme);
        Rebuild();
    }

    private void RebuildForTheme()
    {
        _renderedRecords = null;
        Rebuild();
    }

    /// <summary>Detaches event handlers from <see cref="AppState"/>.</summary>
    public void Detach() => _appState.PropertyChanged -= OnAppStatePropertyChanged;

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.History) or nameof(AppState.CopiedRecordId) or null)
        {
            Rebuild();
        }
    }

    /// <summary>
    /// Rebuilds the rail only when the visible records change; a copy confirmation swaps just
    /// the affected rows so the rest of the list keeps its hover and focus state.
    /// </summary>
    private void Rebuild()
    {
        IReadOnlyList<DictationRecord> history = _appState.History;
        int count = Math.Min(8, history.Count);
        DictationRecord[] visible = history.Take(count).ToArray();

        if (_renderedRecords is not null
            && visible.SequenceEqual(_renderedRecords, ReferenceEqualityComparer.Instance))
        {
            if (_renderedCopiedId != _appState.CopiedRecordId)
            {
                Guid? previous = _renderedCopiedId;
                _renderedCopiedId = _appState.CopiedRecordId;
                ReplaceRow(previous);
                ReplaceRow(_renderedCopiedId);
            }

            return;
        }

        _renderedRecords = visible;
        _renderedCopiedId = _appState.CopiedRecordId;
        _headerTitle.Foreground = SvaramDesignResources.ResolveBrush(this, "SvTextPrimaryBrush");
        _listPanel.Children.Clear();
        _rows.Clear();

        if (count == 0)
        {
            StackPanel empty = new()
            {
                Spacing = SvaramDesignResources.SpaceXs,
                Padding = new Thickness(SvaramDesignResources.SpaceLg),
            };
            empty.Children.Add(SvaramDesignResources.CreateTextBlock("No dictations yet", SvaramTextRole.BodyStrong, this));
            empty.Children.Add(SvaramDesignResources.CreateTextBlock(
                "Everything you dictate, here or in other apps, shows up here.",
                SvaramTextRole.Control,
                this,
                "SvTextSecondaryBrush",
                wrap: true));
            _listPanel.Children.Add(empty);
            return;
        }

        for (int i = 0; i < count; i++)
        {
            DictationRecord record = history[i];
            Border row = BuildRecentRow(record);
            _rows[record.Id] = (row, record);
            _listPanel.Children.Add(row);
            if (i < count - 1)
            {
                _listPanel.Children.Add(SvaramUiControls.CreateHairlineDivider(
                    new Thickness(SvaramDesignResources.SpaceLg, 0, SvaramDesignResources.SpaceLg, 0)));
            }
        }
    }

    private void ReplaceRow(Guid? recordId)
    {
        if (recordId is not Guid id || !_rows.TryGetValue(id, out (Border Row, DictationRecord Record) entry))
        {
            return;
        }

        int index = _listPanel.Children.IndexOf(entry.Row);
        if (index < 0)
        {
            return;
        }

        Border replacement = BuildRecentRow(entry.Record);
        _listPanel.Children[index] = replacement;
        _rows[id] = (replacement, entry.Record);
    }

    private Border BuildRecentRow(DictationRecord record)
    {
        bool isCopied = _appState.CopiedRecordId == record.Id;
        string singleLine = (record.DisplayedText ?? string.Empty)
            .Replace("\r\n", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Trim();

        TextBlock previewText = SvaramDesignResources.CreateTextBlock(singleLine, SvaramTextRole.Control, this, wrap: true);
        previewText.MaxLines = 2;
        previewText.TextTrimming = TextTrimming.CharacterEllipsis;

        string[] durationParts = record.FormattedTimeAndDuration.Split(" | ", StringSplitOptions.None);
        string timeOnly = durationParts.Length > 0 ? durationParts[0] : string.Empty;
        string metaJoined = string.IsNullOrWhiteSpace(record.TargetAppName)
            ? timeOnly
            : (string.IsNullOrEmpty(timeOnly) ? record.TargetAppName : $"{timeOnly} · {record.TargetAppName}");
        TextBlock metaText = SvaramDesignResources.CreateTextBlock(metaJoined, SvaramTextRole.Caption, this, "SvTextMutedBrush", tabularDigits: true);

        Grid actionsRow = new() { Margin = new Thickness(0, SvaramDesignResources.SpaceXs, 0, 0) };
        actionsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        actionsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        metaText.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(metaText, 0);
        actionsRow.Children.Add(metaText);

        StackPanel btns = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceXs,
            VerticalAlignment = VerticalAlignment.Center,
        };
        btns.Children.Add(SvaramUiControls.CreateButton(
            "Insert",
            tone: SvaramButtonTone.Text,
            height: 24,
            cornerRadius: SvaramDesignResources.RadiusMicro + 2,
            horizontalPadding: 6,
            tooltip: "Insert into the draft at the cursor",
            onClick: () => _appState.InsertIntoStudioDraft(record.DisplayedText ?? string.Empty)));

        btns.Children.Add(SvaramUiControls.CreateIconButton(
            isCopied ? "check" : "copy",
            size: 24,
            iconSize: SvaramDesignResources.IconSmall,
            tone: SvaramButtonTone.Text,
            brushKey: isCopied ? "SvStatusSuccessInkBrush" : "SvTextSecondaryBrush",
            tooltip: isCopied ? "Copied" : "Copy",
            onClick: () => _appState.CopyRecord(record)));

        Grid.SetColumn(btns, 1);
        actionsRow.Children.Add(btns);

        StackPanel content = new()
        {
            Spacing = SvaramDesignResources.SpaceXs,
        };
        content.Children.Add(previewText);
        content.Children.Add(actionsRow);

        Border row = new()
        {
            Padding = new Thickness(SvaramDesignResources.SpaceLg, SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceLg, SvaramDesignResources.SpaceMd),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Child = content,
        };

        ToolTipService.SetToolTip(row, "Open in Transcripts");
        row.PointerEntered += (_, _) => row.Background = SvaramDesignResources.ResolveBrush(row, "SvBgInsetBrush");
        row.PointerExited += (_, _) => row.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        row.Tapped += (_, e) =>
        {
            if (e.OriginalSource is FrameworkElement fe && IsInsideButton(fe))
            {
                return;
            }

            _appState.SelectedTranscriptRecordId = record.Id;
            _appState.SelectedTab = HubTab.Transcripts;
        };

        return row;
    }

    private static bool IsInsideButton(DependencyObject? element)
    {
        while (element is not null)
        {
            if (element is Button)
            {
                return true;
            }

            element = VisualTreeHelper.GetParent(element);
        }

        return false;
    }
}
