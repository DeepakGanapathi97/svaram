using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;

namespace Svaram.Features;

/// <summary>Two-pane Transcripts explorer grouping dictations by date on the left with markdown inspection and rewrite picker on the right.</summary>
public sealed class TranscriptsView : UserControl
{
    private readonly AppState _appState;
    private readonly TextBox _searchBox;
    private readonly Button _clearSearchBtn;
    private readonly StackPanel _listContent;
    private readonly Grid _detailContainer;
    private readonly Dictionary<Guid, RowView> _rows = new();
    private IReadOnlyList<DictationRecord>? _renderedRecords;
    private string? _emptyHotkeyBadge;
    private string? _detailSignature;

    /// <summary>Persistent controls for one transcript row, updated in place on selection or content change.</summary>
    private sealed class RowView
    {
        public required Button Row { get; init; }
        public required Border Chrome { get; init; }
        public required TextBlock Title { get; init; }
        public required TextBlock Meta { get; init; }
        public DictationRecord Record { get; set; } = null!;
        public bool IsSelected { get; set; }
        public bool IsHovered { get; set; }
    }

    /// <summary>Initializes a new <see cref="TranscriptsView"/> bound to <paramref name="appState"/>.</summary>
    public TranscriptsView(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));

        Grid outer = new()
        {
            Padding = new Thickness(SvaramDesignResources.SpaceXl),
            ColumnSpacing = SvaramDesignResources.SpaceLg,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left pane
        Grid masterGrid = new();
        masterGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        masterGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        masterGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        Grid searchShellGrid = new()
        {
            Padding = new Thickness(SvaramDesignResources.SpaceMd, 0, SvaramDesignResources.SpaceSm, 0),
            Height = 32,
            ColumnSpacing = SvaramDesignResources.SpaceSm,
        };
        searchShellGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchShellGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        searchShellGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        SvaramIcon searchIcon = new("search", size: SvaramDesignResources.IconSmall, brushKey: "SvTextMutedBrush");
        Grid.SetColumn(searchIcon, 0);
        searchShellGrid.Children.Add(searchIcon);

        _searchBox = new TextBox
        {
            PlaceholderText = "Search",
            FontFamily = SvaramDesignResources.FontFamily,
            FontSize = 13,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        _searchBox.Resources["TextControlBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _searchBox.Resources["TextControlBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _searchBox.Resources["TextControlBackgroundFocused"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _searchBox.Resources["TextControlBorderBrush"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _searchBox.Resources["TextControlBorderBrushPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _searchBox.Resources["TextControlBorderBrushFocused"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _searchBox.TextChanged += (_, _) =>
        {
            string query = _searchBox.Text ?? string.Empty;
            if (!string.Equals(_appState.HistorySearchQuery, query, StringComparison.Ordinal))
            {
                _appState.HistorySearchQuery = query;
            }
        };
        Grid.SetColumn(_searchBox, 1);
        searchShellGrid.Children.Add(_searchBox);

        _clearSearchBtn = SvaramUiControls.CreateIconButton(
            "close",
            size: 24,
            iconSize: 12,
            tone: SvaramButtonTone.Text,
            brushKey: "SvTextSecondaryBrush",
            tooltip: "Clear search",
            onClick: () => _appState.HistorySearchQuery = string.Empty);
        _clearSearchBtn.Visibility = Visibility.Collapsed;
        Grid.SetColumn(_clearSearchBtn, 2);
        searchShellGrid.Children.Add(_clearSearchBtn);

        Border searchContainer = new()
        {
            Margin = new Thickness(SvaramDesignResources.SpaceMd),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
            BorderThickness = new Thickness(1),
            Child = searchShellGrid,
        };
        SvaramUiControls.RegisterThemeUpdater(searchContainer, () =>
        {
            searchContainer.Background = SvaramDesignResources.ResolveBrush(searchContainer, "SvBgInsetBrush");
            searchContainer.BorderBrush = SvaramDesignResources.ResolveBrush(searchContainer, "SvBorderHairlineBrush");
        });
        searchContainer.Background = SvaramDesignResources.ResolveBrush(this, "SvBgInsetBrush");
        searchContainer.BorderBrush = SvaramDesignResources.ResolveBrush(this, "SvBorderHairlineBrush");

        Grid.SetRow(searchContainer, 0);
        masterGrid.Children.Add(searchContainer);

        Border listDivider = SvaramUiControls.CreateHairlineDivider();
        Grid.SetRow(listDivider, 1);
        masterGrid.Children.Add(listDivider);

        _listContent = new StackPanel { Orientation = Orientation.Vertical };
        ScrollViewer listScroll = new()
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _listContent,
        };
        Grid.SetRow(listScroll, 2);
        masterGrid.Children.Add(listScroll);

        Border masterCard = SvaramUiControls.CreateCard(masterGrid, padding: new Thickness(0));
        Grid.SetColumn(masterCard, 0);
        outer.Children.Add(masterCard);

        // Right detail inspector
        _detailContainer = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        Border detailCard = SvaramUiControls.CreateCard(_detailContainer, padding: new Thickness(0));
        Grid.SetColumn(detailCard, 1);
        outer.Children.Add(detailCard);

        Content = outer;

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        SvaramUiControls.RegisterThemeUpdater(this, RebuildForTheme);

        if (_appState.SelectedTranscriptRecordId is null && _appState.FilteredHistory.Count > 0)
        {
            _appState.SelectedTranscriptRecordId = _appState.FilteredHistory[0].Id;
        }

        Rebuild();
    }

    /// <summary>Detaches event listeners from <see cref="AppState"/>.</summary>
    public void Detach() => _appState.PropertyChanged -= OnAppStatePropertyChanged;

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppState.PendingDeleteRecordId) && _appState.PendingDeleteRecordId is Guid pendingId)
        {
            FeatureUiHelpers.ShowConfirmationDialog(
                this,
                "Delete this dictation?",
                "It will be permanently removed from this PC.",
                "Delete",
                () =>
                {
                    _appState.DeleteHistoryRecord(pendingId);
                    _appState.PendingDeleteRecordId = null;
                });
            return;
        }

        if (e.PropertyName is nameof(AppState.History)
            or nameof(AppState.HistorySearchQuery)
            or nameof(AppState.SelectedTranscriptRecordId)
            or nameof(AppState.TransformingRecordIds)
            or nameof(AppState.TransformingRecordId)
            or nameof(AppState.EnhancingRecordId)
            or nameof(AppState.CopiedRecordId)
            or null)
        {
            Rebuild();
        }
    }

    private DictationRecord? ResolveActiveRecord(IReadOnlyList<DictationRecord> records)
    {
        if (_appState.SelectedTranscriptRecordId is Guid selectedId)
        {
            DictationRecord? match = records.FirstOrDefault(r => r.Id == selectedId);
            if (match is not null)
            {
                return match;
            }
        }

        return records.Count > 0 ? records[0] : null;
    }

    private void Rebuild()
    {
        if (!string.Equals(_searchBox.Text, _appState.HistorySearchQuery, StringComparison.Ordinal))
        {
            _searchBox.Text = _appState.HistorySearchQuery;
        }

        _searchBox.Foreground = SvaramDesignResources.ResolveBrush(this, "SvTextPrimaryBrush");
        _clearSearchBtn.Visibility = string.IsNullOrEmpty(_appState.HistorySearchQuery)
            ? Visibility.Collapsed
            : Visibility.Visible;

        IReadOnlyList<DictationRecord> records = _appState.FilteredHistory;
        DictationRecord? active = ResolveActiveRecord(records);

        UpdateMasterList(records, active);
        UpdateDetailPane(active);
    }

    private void RebuildForTheme()
    {
        _renderedRecords = null;
        _detailSignature = null;
        Rebuild();
    }

    /// <summary>
    /// Rebuilds the list only when its set or order of records changes; otherwise refreshes
    /// changed rows and moves the selection in place so focus and scroll position survive.
    /// </summary>
    private void UpdateMasterList(IReadOnlyList<DictationRecord> records, DictationRecord? active)
    {
        string badge = _appState.SelectedHotkey.GetPillBadge();
        bool sameShape = _renderedRecords is not null
            && _renderedRecords.Count == records.Count
            && (records.Count > 0 || string.Equals(badge, _emptyHotkeyBadge, StringComparison.Ordinal))
            && _renderedRecords.Select(static r => r.Id).SequenceEqual(records.Select(static r => r.Id))
            && _renderedRecords.Select(static r => r.DaySectionHeader).SequenceEqual(records.Select(static r => r.DaySectionHeader), StringComparer.Ordinal);

        if (!sameShape)
        {
            _renderedRecords = records;
            _emptyHotkeyBadge = badge;
            RebuildMasterList(records, active);
            return;
        }

        _renderedRecords = records;
        foreach (DictationRecord record in records)
        {
            if (!_rows.TryGetValue(record.Id, out RowView? view))
            {
                continue;
            }

            if (!ReferenceEquals(view.Record, record))
            {
                ApplyRowContent(view, record);
            }

            bool selected = active?.Id == record.Id;
            if (view.IsSelected != selected)
            {
                view.IsSelected = selected;
                ApplyRowSelection(view);
            }
        }
    }

    private void UpdateDetailPane(DictationRecord? active)
    {
        string signature = active is null
            ? "none"
            : string.Join('|',
                RuntimeHelpers.GetHashCode(active),
                active.Id,
                _appState.IsTransformingRecord(active.Id),
                _appState.EnhancingRecordId == active.Id,
                _appState.CopiedRecordId == active.Id,
                _appState.CombinedModePresetTitle(active.ActiveMode));

        if (string.Equals(signature, _detailSignature, StringComparison.Ordinal))
        {
            return;
        }

        _detailSignature = signature;
        RebuildDetailPane(active);
    }

    private void RebuildMasterList(IReadOnlyList<DictationRecord> records, DictationRecord? active)
    {
        _listContent.Children.Clear();
        _rows.Clear();

        if (records.Count == 0)
        {
            StackPanel empty = new()
            {
                Spacing = SvaramDesignResources.SpaceMd,
                Padding = new Thickness(SvaramDesignResources.SpaceXl),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, SvaramDesignResources.SpaceXxxl, 0, 0),
            };
            empty.Children.Add(new SvaramIcon("waveform", size: 24, brushKey: "SvTextMutedBrush"));
            TextBlock title = SvaramDesignResources.CreateTextBlock("No dictations found", SvaramTextRole.CardTitle, this);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Children.Add(title);

            TextBlock subtitle = SvaramDesignResources.CreateTextBlock(
                $"Press {_appState.SelectedHotkey.GetPillBadge()} anywhere on your PC to capture",
                SvaramTextRole.Control,
                this,
                "SvTextSecondaryBrush",
                wrap: true);
            subtitle.TextAlignment = TextAlignment.Center;
            empty.Children.Add(subtitle);

            _listContent.Children.Add(empty);
            return;
        }

        string? currentSection = null;
        foreach (DictationRecord record in records)
        {
            if (!string.Equals(currentSection, record.DaySectionHeader, StringComparison.Ordinal))
            {
                currentSection = record.DaySectionHeader;
                TextBlock header = SvaramDesignResources.CreateTextBlock(
                    currentSection,
                    SvaramTextRole.CaptionStrong,
                    this,
                    "SvTextSecondaryBrush");
                header.Padding = new Thickness(
                    SvaramDesignResources.SpaceLg + SvaramDesignResources.SpaceXs,
                    SvaramDesignResources.SpaceLg,
                    SvaramDesignResources.SpaceLg,
                    SvaramDesignResources.SpaceXs);
                _listContent.Children.Add(header);
            }

            bool isSelected = active?.Id == record.Id;
            _listContent.Children.Add(BuildListRow(record, isSelected));
        }
    }

    private Button BuildListRow(DictationRecord record, bool isSelected)
    {
        Button rowButton = new()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(0),
            Margin = new Thickness(SvaramDesignResources.SpaceSm, 1, SvaramDesignResources.SpaceSm, 1),
            MinHeight = 0,
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
        };
        rowButton.Resources["ButtonBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        rowButton.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        rowButton.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        rowButton.Resources["ButtonBorderThickness"] = new Thickness(0);

        StackPanel stack = new()
        {
            Spacing = 2,
            Padding = new Thickness(SvaramDesignResources.SpaceMd, 10, SvaramDesignResources.SpaceMd, 10),
        };

        TextBlock title = SvaramDesignResources.CreateTextBlock(string.Empty, SvaramTextRole.Body, this);
        stack.Children.Add(title);

        TextBlock meta = SvaramDesignResources.CreateTextBlock(
            string.Empty,
            SvaramTextRole.Caption,
            this,
            "SvTextMutedBrush",
            tabularDigits: true);
        stack.Children.Add(meta);

        Border chrome = new()
        {
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
            Child = stack,
        };
        rowButton.Content = chrome;

        RowView view = new() { Row = rowButton, Chrome = chrome, Title = title, Meta = meta, IsSelected = isSelected };
        ApplyRowContent(view, record);
        ApplyRowSelection(view);
        _rows[record.Id] = view;

        rowButton.PointerEntered += (_, _) =>
        {
            view.IsHovered = true;
            ApplyRowSelection(view);
        };
        rowButton.PointerExited += (_, _) =>
        {
            view.IsHovered = false;
            ApplyRowSelection(view);
        };
        rowButton.PointerCaptureLost += (_, _) =>
        {
            view.IsHovered = false;
            ApplyRowSelection(view);
        };
        rowButton.Click += (_, _) => _appState.SelectedTranscriptRecordId = view.Record.Id;
        return rowButton;
    }

    private static void ApplyRowContent(RowView view, DictationRecord record)
    {
        view.Record = record;
        view.Title.Text = SingleLinePreview(record.DisplayedText);

        string[] durationParts = record.FormattedTimeAndDuration.Split(" | ", StringSplitOptions.None);
        string time = durationParts.Length > 0 ? durationParts[0] : record.FormattedTimeAndDuration;
        string[] metaParts = new[] { time, record.TargetAppName, record.ActiveMode.GetTitle() }
            .Where(static p => !string.IsNullOrWhiteSpace(p))
            .ToArray();
        view.Meta.Text = string.Join(" · ", metaParts);
    }

    private void ApplyRowSelection(RowView view)
    {
        SvaramDesignResources.ApplyTypography(view.Title, view.IsSelected ? SvaramTextRole.BodyStrong : SvaramTextRole.Body);
        view.Chrome.Background = view.IsSelected
            ? SvaramDesignResources.ResolveBrush(this, "SvBgRaisedBrush")
            : view.IsHovered
                ? SvaramDesignResources.ResolveBrush(this, "SvBgInsetBrush")
                : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }

    private void RebuildDetailPane(DictationRecord? record)
    {
        _detailContainer.Children.Clear();
        _detailContainer.RowDefinitions.Clear();

        if (record is null)
        {
            StackPanel empty = new()
            {
                Spacing = SvaramDesignResources.SpaceMd,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            empty.Children.Add(new SvaramBrandMark(size: 40));
            TextBlock heading = SvaramDesignResources.CreateTextBlock("Select a transcript", SvaramTextRole.SectionTitle, this);
            heading.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Children.Add(heading);
            TextBlock sub = SvaramDesignResources.CreateTextBlock(
                "Pick a dictation on the left to read, copy or rewrite it",
                SvaramTextRole.Body,
                this,
                "SvTextSecondaryBrush",
                wrap: true);
            sub.MaxWidth = 320;
            sub.TextAlignment = TextAlignment.Center;
            empty.Children.Add(sub);
            _detailContainer.Children.Add(empty);
            return;
        }

        _detailContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _detailContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _detailContainer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _detailContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _detailContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        bool isTransforming = _appState.IsTransformingRecord(record.Id);
        bool isEnhancing = _appState.EnhancingRecordId == record.Id;
        bool isCopied = _appState.CopiedRecordId == record.Id;

        // 1. Detail header
        Grid header = new()
        {
            Padding = new Thickness(SvaramDesignResources.SpaceXl, SvaramDesignResources.SpaceLg, SvaramDesignResources.SpaceXl, SvaramDesignResources.SpaceLg),
            ColumnSpacing = SvaramDesignResources.SpaceMd,
        };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel titleCol = new() { Spacing = SvaramDesignResources.SpaceXs };
        titleCol.Children.Add(SvaramDesignResources.CreateTextBlock(
            _appState.CombinedModePresetTitle(record.ActiveMode),
            SvaramTextRole.SectionTitle,
            this));
        titleCol.Children.Add(SvaramDesignResources.CreateTextBlock(
            BuildDetailMeta(record),
            SvaramTextRole.Caption,
            this,
            "SvTextMutedBrush",
            tabularDigits: true));
        Grid.SetColumn(titleCol, 0);
        header.Children.Add(titleCol);

        StackPanel actions = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
            VerticalAlignment = VerticalAlignment.Center,
        };
        actions.Children.Add(SvaramUiControls.CreateButton(
            isCopied ? "Copied" : "Copy",
            iconName: isCopied ? "check" : "copy",
            tone: SvaramButtonTone.Surface,
            height: 32,
            onClick: () => _appState.CopyRecord(record)));
        actions.Children.Add(SvaramUiControls.CreateButton(
            isEnhancing ? "Finish" : "Enhance",
            iconName: "mic.plus",
            tone: isEnhancing ? SvaramButtonTone.Capture : SvaramButtonTone.Inverse,
            height: 32,
            tooltip: "Speak more to extend this result",
            onClick: () => _appState.ToggleEnhancePrompt(record.Id)));
        actions.Children.Add(SvaramUiControls.CreateButton(
            "Delete",
            iconName: "trash",
            tone: SvaramButtonTone.Surface,
            height: 32,
            onClick: () => _appState.PendingDeleteRecordId = record.Id));

        Grid.SetColumn(actions, 1);
        header.Children.Add(actions);

        Grid.SetRow(header, 0);
        _detailContainer.Children.Add(header);

        Border divTop = SvaramUiControls.CreateHairlineDivider();
        Grid.SetRow(divTop, 1);
        _detailContainer.Children.Add(divTop);

        // 2. Detail body
        StackPanel bodyContent = new()
        {
            Spacing = SvaramDesignResources.SpaceLg,
            MaxWidth = 800,
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(SvaramDesignResources.SpaceXl),
        };

        if (isTransforming)
        {
            StackPanel working = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = SvaramDesignResources.SpaceSm,
                Padding = new Thickness(0, SvaramDesignResources.SpaceMd, 0, SvaramDesignResources.SpaceMd),
            };
            working.Children.Add(new ProgressRing { Width = 14, Height = 14, IsActive = true });
            working.Children.Add(SvaramDesignResources.CreateTextBlock("Rewriting transcript", SvaramTextRole.BodyStrong, this, "SvTextSecondaryBrush"));
            bodyContent.Children.Add(working);
        }
        else if (isEnhancing)
        {
            StackPanel listening = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = SvaramDesignResources.SpaceSm,
            };
            listening.Children.Add(new Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = SvaramDesignResources.ResolveBrush(this, "SvAccentBaseBrush"),
            });
            listening.Children.Add(SvaramDesignResources.CreateTextBlock(
                "Listening for follow-up instructions",
                SvaramTextRole.BodyStrong,
                this,
                "SvAccentInkBrush"));
            bodyContent.Children.Add(listening);
        }
        else
        {
            MarkdownTextBlock md = new();
            md.Update(record.DisplayedText, 14);
            bodyContent.Children.Add(md);
        }

        if (!string.IsNullOrWhiteSpace(record.OriginalTranscript))
        {
            StackPanel originalSection = new()
            {
                Spacing = SvaramDesignResources.SpaceSm,
                Margin = new Thickness(0, SvaramDesignResources.SpaceXs, 0, 0),
            };

            Grid origHeader = new();
            origHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            origHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock origTitle = SvaramDesignResources.CreateTextBlock("Original speech", SvaramTextRole.CaptionStrong, this, "SvTextSecondaryBrush");
            origTitle.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(origTitle, 0);
            origHeader.Children.Add(origTitle);

            Button toggleOrig = SvaramUiControls.CreateButton(
                record.IsShowingOriginal ? "Show formatted" : "Show original",
                tone: SvaramButtonTone.Text,
                height: 24,
                horizontalPadding: SvaramDesignResources.SpaceXs,
                onClick: () => _appState.ToggleShowOriginal(record.Id));
            Grid.SetColumn(toggleOrig, 1);
            origHeader.Children.Add(toggleOrig);
            originalSection.Children.Add(origHeader);

            TextBlock origText = SvaramDesignResources.CreateTextBlock(
                $"\"{record.OriginalTranscript}\"",
                SvaramTextRole.Body,
                this,
                "SvTextSecondaryBrush",
                wrap: true);
            origText.LineHeight = 22;
            origText.IsTextSelectionEnabled = true;

            originalSection.Children.Add(SvaramUiControls.CreateCard(
                origText,
                padding: new Thickness(SvaramDesignResources.SpaceLg),
                radius: SvaramDesignResources.RadiusControl,
                backgroundKey: "SvBgInsetBrush"));

            bodyContent.Children.Add(originalSection);
        }

        ScrollViewer bodyScroll = new()
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = bodyContent,
        };
        Grid.SetRow(bodyScroll, 2);
        _detailContainer.Children.Add(bodyScroll);

        Border divBottom = SvaramUiControls.CreateHairlineDivider();
        Grid.SetRow(divBottom, 3);
        _detailContainer.Children.Add(divBottom);

        // 3. Rewrite footer
        StackPanel rewriteBar = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceMd,
            Padding = new Thickness(SvaramDesignResources.SpaceXl, SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceXl, SvaramDesignResources.SpaceMd),
            VerticalAlignment = VerticalAlignment.Center,
        };
        TextBlock rewriteLabel = SvaramDesignResources.CreateTextBlock("Rewrite as", SvaramTextRole.Control, this, "SvTextSecondaryBrush");
        rewriteLabel.VerticalAlignment = VerticalAlignment.Center;
        rewriteBar.Children.Add(rewriteLabel);

        SvaramModePicker rewritePicker = new();
        rewritePicker.Update(record.ActiveMode, selectedPresetId: null, disabled: isTransforming || isEnhancing);
        Guid capturedRecordId = record.Id;
        rewritePicker.ModeSelected += mode => _appState.SelectOrGenerateVariant(capturedRecordId, mode);
        rewriteBar.Children.Add(rewritePicker);

        Grid.SetRow(rewriteBar, 4);
        _detailContainer.Children.Add(rewriteBar);
    }

    private static string BuildDetailMeta(DictationRecord rec)
    {
        List<string> parts =
        [
            rec.DaySectionHeader,
            rec.FormattedTimeAndDuration.Replace(" | ", " · ", StringComparison.Ordinal),
        ];
        if (!string.IsNullOrWhiteSpace(rec.TargetAppName))
        {
            parts.Add(rec.TargetAppName);
        }

        parts.Add($"{rec.WordCount} words");
        if (rec.WordsPerMinute > 0)
        {
            parts.Add($"{rec.WordsPerMinute} WPM");
        }

        return string.Join(" · ", parts);
    }

    private static string SingleLinePreview(string text)
    {
        string cleaned = (text ?? string.Empty)
            .Replace("**", string.Empty, StringComparison.Ordinal)
            .Replace("#", string.Empty, StringComparison.Ordinal);

        foreach (string line in cleaned.Split(["\r\n", "\n"], StringSplitOptions.None))
        {
            string trimmed = line.Trim();
            if (trimmed.Length > 0)
            {
                return trimmed;
            }
        }

        return text ?? string.Empty;
    }
}
