using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;
using Windows.System;

namespace Svaram.Features;

/// <summary>Studio writing surface with live mode/style picker, undoable draft editor, audio meter, and recent rail.</summary>
public sealed class StudioView : UserControl
{
    private const double ReadingColumnWidth = 720;

    private readonly AppState _appState;
    private readonly StudioRecentRail _recentRail;
    private readonly SvaramModePicker _modePicker;
    private readonly TextBlock _wordCountText;
    private readonly TextBlock _modeDescriptionText;
    private readonly TextBox _draftEditor;
    private readonly StackPanel _emptyOverlay;
    private readonly TextBlock _emptyHeadingLabel;
    private readonly StackPanel _hintRowsPanel;
    private readonly StackPanel _footerLeftPanel;
    private readonly StackPanel _footerRightPanel;
    private AcousticLiveBars? _studioBars;
    private TextBlock? _timerLabel;
    private bool _applyingModelText;

    /// <summary>Initializes a new <see cref="StudioView"/> bound to <paramref name="appState"/>.</summary>
    public StudioView(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));

        Grid outerGrid = new()
        {
            MaxWidth = 1320,
            Padding = new Thickness(SvaramDesignResources.SpaceLg),
            ColumnSpacing = SvaramDesignResources.SpaceLg,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        outerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        outerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });

        // Document card
        Grid docGrid = new()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        docGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        docGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        docGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        docGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        docGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(64) });

        // 1. Toolbar
        _modePicker = new SvaramModePicker();
        _modePicker.ModeSelected += mode => _appState.SelectedMode = mode;
        _modePicker.PresetSelected += presetId => _appState.SetPreset(presetId, _appState.SelectedMode);

        _wordCountText = SvaramDesignResources.CreateTextBlock(string.Empty, SvaramTextRole.Caption, this, "SvTextMutedBrush", tabularDigits: true);
        _wordCountText.VerticalAlignment = VerticalAlignment.Center;

        Button editInstructionsBtn = SvaramUiControls.CreateIconButton(
            "sliders",
            size: 32,
            iconSize: SvaramDesignResources.IconDefault,
            tone: SvaramButtonTone.Text,
            brushKey: "SvTextSecondaryBrush",
            tooltip: "Edit formatting instructions",
            onClick: () =>
            {
                _appState.EditingMode = _appState.SelectedMode;
                _appState.DraftInstructionText = _appState.Instruction(_appState.SelectedMode);
                _appState.IsPromptEditorExpanded = true;
                _appState.SelectedTab = HubTab.Preferences;
            });

        StackPanel toolbarRight = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
            VerticalAlignment = VerticalAlignment.Center,
        };
        toolbarRight.Children.Add(_wordCountText);
        toolbarRight.Children.Add(editInstructionsBtn);

        Grid toolbarTop = new()
        {
            MinHeight = 32,
            ColumnSpacing = SvaramDesignResources.SpaceSm,
        };
        toolbarTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        toolbarTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _modePicker.HorizontalAlignment = HorizontalAlignment.Left;
        Grid.SetColumn(_modePicker, 0);
        toolbarTop.Children.Add(_modePicker);
        Grid.SetColumn(toolbarRight, 1);
        toolbarTop.Children.Add(toolbarRight);

        _modeDescriptionText = SvaramDesignResources.CreateTextBlock(
            string.Empty,
            SvaramTextRole.Control,
            this,
            "SvTextSecondaryBrush",
            wrap: true);
        _modeDescriptionText.MaxLines = 2;
        _modeDescriptionText.MaxWidth = ReadingColumnWidth;
        _modeDescriptionText.HorizontalAlignment = HorizontalAlignment.Left;

        StackPanel toolbar = new()
        {
            Orientation = Orientation.Vertical,
            Spacing = SvaramDesignResources.SpaceSm,
            Padding = new Thickness(SvaramDesignResources.SpaceLg, SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceLg, SvaramDesignResources.SpaceMd),
        };
        toolbar.Children.Add(toolbarTop);
        toolbar.Children.Add(_modeDescriptionText);
        Grid.SetRow(toolbar, 0);
        docGrid.Children.Add(toolbar);

        Border topDivider = SvaramUiControls.CreateHairlineDivider();
        Grid.SetRow(topDivider, 1);
        docGrid.Children.Add(topDivider);

        // 2. Editor surface
        _draftEditor = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = SvaramDesignResources.FontFamily,
            FontSize = 14,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(SvaramDesignResources.SpaceLg),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            MaxWidth = ReadingColumnWidth,
        };
        _draftEditor.Resources["TextControlBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _draftEditor.Resources["TextControlBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _draftEditor.Resources["TextControlBackgroundFocused"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _draftEditor.Resources["TextControlBorderBrush"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _draftEditor.Resources["TextControlBorderBrushPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _draftEditor.Resources["TextControlBorderBrushFocused"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        _draftEditor.TextChanged += OnDraftEditorTextChanged;
        _draftEditor.SelectionChanged += OnDraftEditorSelectionChanged;

        _hintRowsPanel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = SvaramDesignResources.SpaceSm,
        };
        _emptyOverlay = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = SvaramDesignResources.SpaceMd,
            Padding = new Thickness(SvaramDesignResources.SpaceLg),
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        _emptyHeadingLabel = SvaramDesignResources.CreateTextBlock("Start dictating or type here", SvaramTextRole.Reading, this, "SvTextMutedBrush");
        _emptyOverlay.Children.Add(_emptyHeadingLabel);
        _emptyOverlay.Children.Add(_hintRowsPanel);

        Grid editorHost = new()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        ScrollViewer.SetVerticalScrollBarVisibility(_draftEditor, ScrollBarVisibility.Auto);
        editorHost.Children.Add(_draftEditor);
        editorHost.Children.Add(_emptyOverlay);
        Grid.SetRow(editorHost, 2);
        docGrid.Children.Add(editorHost);

        Border bottomDivider = SvaramUiControls.CreateHairlineDivider();
        Grid.SetRow(bottomDivider, 3);
        docGrid.Children.Add(bottomDivider);

        // 3. Footer
        _footerLeftPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceMd,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _footerRightPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };

        Grid footer = new()
        {
            Height = 64,
            Padding = new Thickness(SvaramDesignResources.SpaceLg, 0, SvaramDesignResources.SpaceLg, 0),
        };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_footerLeftPanel, 0);
        footer.Children.Add(_footerLeftPanel);
        Grid.SetColumn(_footerRightPanel, 1);
        footer.Children.Add(_footerRightPanel);
        Grid.SetRow(footer, 4);
        docGrid.Children.Add(footer);

        Border documentCard = SvaramUiControls.CreateCard(docGrid, padding: new Thickness(0));
        Grid.SetColumn(documentCard, 0);
        outerGrid.Children.Add(documentCard);

        _recentRail = new StudioRecentRail(_appState);
        Grid.SetColumn(_recentRail, 1);
        outerGrid.Children.Add(_recentRail);

        Content = outerGrid;

        RegisterKeyboardAccelerators();
        _appState.PropertyChanged += OnAppStatePropertyChanged;
        _appState.StudioTextEditRequested += OnStudioTextEditRequested;
        SvaramUiControls.RegisterThemeUpdater(this, Rebuild);
        Rebuild();
    }

    /// <summary>Detaches event handlers from <see cref="AppState"/> and child controls.</summary>
    public void Detach()
    {
        _appState.PropertyChanged -= OnAppStatePropertyChanged;
        _appState.StudioTextEditRequested -= OnStudioTextEditRequested;
        _recentRail.Detach();
    }

    private void RegisterKeyboardAccelerators()
    {
        AddAccelerator(VirtualKey.D, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, () => _appState.ToggleStudioDictation());
        AddAccelerator(VirtualKey.F, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, () =>
        {
            if (!_appState.IsQuickTransforming && !string.IsNullOrWhiteSpace(_appState.StudioDraft))
            {
                _appState.FormatStudioDraft();
            }
        });
        AddAccelerator(VirtualKey.C, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, () =>
        {
            if (!string.IsNullOrWhiteSpace(_appState.StudioDraft))
            {
                _appState.CopyStudioDraft();
            }
        });
    }

    private void AddAccelerator(VirtualKey key, VirtualKeyModifiers modifiers, Action handler)
    {
        KeyboardAccelerator accel = new()
        {
            Key = key,
            Modifiers = modifiers,
        };
        accel.Invoked += (_, e) =>
        {
            handler();
            e.Handled = true;
        };
        KeyboardAccelerators.Add(accel);
    }

    private void OnDraftEditorTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_applyingModelText)
        {
            return;
        }

        string updated = LineEndings.NormalizeToLf(_draftEditor.Text ?? string.Empty);
        if (!string.Equals(_appState.StudioDraft, updated, StringComparison.Ordinal))
        {
            _appState.StudioDraft = updated;
        }

        UpdateWordCountAndOverlay();
    }

    private void OnDraftEditorSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (_applyingModelText)
        {
            return;
        }

        _appState.StudioSelection = (_draftEditor.SelectionStart, _draftEditor.SelectionLength);
    }

    private void OnStudioTextEditRequested(object? sender, StudioTextEditOperation op)
    {
        _applyingModelText = true;
        try
        {
            SvaramUiControls.ReplaceTextBoxRange(
                _draftEditor,
                op.RangeLocation,
                op.RangeLength,
                op.ReplacementText,
                op.SelectionLocation,
                op.SelectionLength);
            string next = LineEndings.NormalizeToLf(_draftEditor.Text ?? string.Empty);
            if (!string.Equals(_appState.StudioDraft, next, StringComparison.Ordinal))
            {
                _appState.StudioDraft = next;
            }
        }
        finally
        {
            _applyingModelText = false;
        }

        UpdateWordCountAndOverlay();
    }

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.WaveformLevels) or nameof(AppState.RecordingDurationSeconds))
        {
            if (_studioBars is not null)
            {
                bool active = IsStudioRecordingActive();
                _studioBars.Update(_appState.WaveformLevels, active);
            }

            if (_timerLabel is not null)
            {
                _timerLabel.Text = FeatureUiHelpers.FormatTimer(_appState.RecordingDurationSeconds);
            }

            return;
        }

        if (e.PropertyName is nameof(AppState.StudioDraft)
            or nameof(AppState.StudioSelection)
            or nameof(AppState.SelectedMode)
            or nameof(AppState.SelectedModePresets)
            or nameof(AppState.PromptStructurePreset)
            or nameof(AppState.SelectedHotkey)
            or nameof(AppState.CustomHotkey)
            or nameof(AppState.ActiveDictationTarget)
            or nameof(AppState.PillState)
            or nameof(AppState.IsRecording)
            or nameof(AppState.IsQuickTransforming)
            or nameof(AppState.StudioDraftCopied)
            or nameof(AppState.CanRetryLastDictation)
            or null)
        {
            Rebuild();
        }
    }

    private bool IsStudioSession => _appState.ActiveDictationTarget == DictationTarget.Studio;
    private bool IsStudioProcessing => _appState.PillState.IsProcessing && IsStudioSession;
    private bool IsStudioRecordingActive() => _appState.IsRecording && IsStudioSession && !IsStudioProcessing;
    private bool IsRecordingElsewhere => _appState.IsRecording && !IsStudioSession;

    private void Rebuild()
    {
        _draftEditor.Foreground = SvaramDesignResources.ResolveBrush(this, "SvTextPrimaryBrush");
        _draftEditor.SelectionHighlightColor = SvaramDesignResources.ResolveBrush(this, "SvAccentStrongBrush");
        _emptyHeadingLabel.Foreground = SvaramDesignResources.ResolveBrush(this, "SvTextMutedBrush");

        string currentLf = LineEndings.NormalizeToLf(_draftEditor.Text ?? string.Empty);
        if (!string.Equals(currentLf, _appState.StudioDraft, StringComparison.Ordinal))
        {
            _applyingModelText = true;
            try
            {
                _draftEditor.Text = _appState.StudioDraft;
                int cursor = Math.Clamp(_appState.StudioSelection?.Location ?? _appState.StudioDraft.Length, 0, _appState.StudioDraft.Length);
                int selLen = Math.Clamp(_appState.StudioSelection?.Length ?? 0, 0, _appState.StudioDraft.Length - cursor);
                _draftEditor.SelectionStart = cursor;
                _draftEditor.SelectionLength = selLen;
            }
            finally
            {
                _applyingModelText = false;
            }
        }

        _modePicker.Update(
            _appState.SelectedMode,
            _appState.SelectedPresetId(_appState.SelectedMode),
            disabled: IsStudioRecordingActive());

        _modeDescriptionText.Text = _appState.SelectedMode.GetStudioPickerDescription();
        _modeDescriptionText.Foreground = SvaramDesignResources.ResolveBrush(this, "SvTextSecondaryBrush");

        RebuildEmptyHints();
        UpdateWordCountAndOverlay();
        RebuildFooter();
    }

    private void RebuildEmptyHints()
    {
        _hintRowsPanel.Children.Clear();
        _hintRowsPanel.Children.Add(BuildHintRow(["Ctrl", "Shift", "D"], "Dictate into this draft"));
        _hintRowsPanel.Children.Add(BuildHintRow(
            [.. _appState.ActiveHotkeyKeyCapLabels],
            "Hold to dictate here or in any other app, release to finish, or double-tap to lock"));
    }

    private Grid BuildHintRow(string[] keys, string label)
    {
        Grid row = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 112 });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel caps = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 3,
            VerticalAlignment = VerticalAlignment.Center,
        };
        foreach (string key in keys)
        {
            caps.Children.Add(FeatureUiHelpers.CreateKeycap(key, this));
        }

        Grid.SetColumn(caps, 0);
        row.Children.Add(caps);

        TextBlock text = SvaramDesignResources.CreateTextBlock(label, SvaramTextRole.Control, this, "SvTextMutedBrush");
        text.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        return row;
    }

    private void UpdateWordCountAndOverlay()
    {
        int words = FeatureUiHelpers.CountWords(_appState.StudioDraft);
        _wordCountText.Text = words > 0 ? $"{words} words" : string.Empty;
        _wordCountText.Foreground = SvaramDesignResources.ResolveBrush(this, "SvTextMutedBrush");
        _emptyOverlay.Visibility = string.IsNullOrEmpty(_draftEditor.Text) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RebuildFooter()
    {
        _footerLeftPanel.Children.Clear();
        _footerRightPanel.Children.Clear();
        _studioBars = null;
        _timerLabel = null;

        bool isRecordingStudio = IsStudioRecordingActive();
        bool hasDraft = !string.IsNullOrWhiteSpace(_appState.StudioDraft);

        if (isRecordingStudio)
        {
            _footerLeftPanel.Children.Add(SvaramUiControls.CreateButton(
                "Done",
                iconName: "check",
                tone: SvaramButtonTone.Capture,
                height: 40,
                cornerRadius: SvaramDesignResources.RadiusControl,
                horizontalPadding: SvaramDesignResources.SpaceLg,
                tooltip: "Finish and add to the draft (Ctrl+Shift+D)",
                onClick: _appState.ToggleStudioDictation));

            _studioBars = new AcousticLiveBars(barCount: 8, barWidth: 3, barSpacing: 3, maxHeight: 20, restingHeight: 4, highlightIndex: 4, onSurface: true);
            _studioBars.Update(_appState.WaveformLevels, true);
            _footerLeftPanel.Children.Add(_studioBars);

            _timerLabel = SvaramDesignResources.CreateTextBlock(
                FeatureUiHelpers.FormatTimer(_appState.RecordingDurationSeconds),
                SvaramTextRole.Control,
                this,
                "SvTextSecondaryBrush",
                tabularDigits: true);
            _timerLabel.VerticalAlignment = VerticalAlignment.Center;
            _footerLeftPanel.Children.Add(_timerLabel);

            _footerLeftPanel.Children.Add(SvaramUiControls.CreateButton(
                "Cancel",
                tone: SvaramButtonTone.Text,
                height: 32,
                tooltip: "Cancel this dictation (Esc)",
                onClick: _appState.CancelVoiceSession));
        }
        else
        {
            Button dictateBtn = SvaramUiControls.CreateButton(
                "Dictate",
                iconName: "mic",
                tone: SvaramButtonTone.Capture,
                height: 40,
                cornerRadius: SvaramDesignResources.RadiusControl,
                horizontalPadding: SvaramDesignResources.SpaceLg,
                tooltip: "Dictate into the draft (Ctrl+Shift+D)",
                onClick: _appState.ToggleStudioDictation);
            dictateBtn.IsEnabled = !IsRecordingElsewhere;
            dictateBtn.Opacity = IsRecordingElsewhere ? 0.5 : 1.0;
            _footerLeftPanel.Children.Add(dictateBtn);

            _studioBars = new AcousticLiveBars(barCount: 8, barWidth: 3, barSpacing: 3, maxHeight: 20, restingHeight: 4, highlightIndex: 4, onSurface: true);
            _studioBars.Update(_appState.WaveformLevels, false);
            _footerLeftPanel.Children.Add(_studioBars);
        }

        AddSessionStatus(_footerLeftPanel, isRecordingStudio);

        if (hasDraft && !isRecordingStudio)
        {
            bool hasSelection = (_appState.StudioSelection?.Length ?? 0) > 0;
            Button formatBtn = SvaramUiControls.CreateButton(
                _appState.IsQuickTransforming ? "Formatting" : (hasSelection ? "Format selection" : "Format all"),
                iconName: "feather",
                tone: SvaramButtonTone.Surface,
                height: 32,
                tooltip: $"Rewrite {(hasSelection ? "the selection" : "the whole draft")} as {_appState.SelectedMode.GetTitle()} (Ctrl+Shift+F)",
                onClick: _appState.FormatStudioDraft);
            formatBtn.IsEnabled = !_appState.IsQuickTransforming;
            _footerRightPanel.Children.Add(formatBtn);

            _footerRightPanel.Children.Add(SvaramUiControls.CreateButton(
                _appState.StudioDraftCopied ? "Copied" : "Copy",
                iconName: _appState.StudioDraftCopied ? "check" : "copy",
                tone: SvaramButtonTone.Surface,
                height: 32,
                tooltip: "Copy the whole draft (Ctrl+Shift+C)",
                onClick: _appState.CopyStudioDraft));

            _footerRightPanel.Children.Add(SvaramUiControls.CreateButton(
                "Clear",
                tone: SvaramButtonTone.Text,
                height: 32,
                horizontalPadding: SvaramDesignResources.SpaceSm,
                tooltip: "Clear the draft",
                onClick: () => FeatureUiHelpers.ShowConfirmationDialog(
                    this,
                    "Clear the Studio draft?",
                    "Dictations stay in Transcripts.",
                    "Clear Draft",
                    _appState.ClearStudioDraft)));
        }
    }

    private void AddSessionStatus(StackPanel parent, bool isRecordingStudio)
    {
        if (isRecordingStudio)
        {
            StackPanel status = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = SvaramDesignResources.SpaceSm,
                VerticalAlignment = VerticalAlignment.Center,
            };
            status.Children.Add(new Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = SvaramDesignResources.ResolveBrush(this, "SvAccentBaseBrush"),
            });
            status.Children.Add(SvaramDesignResources.CreateTextBlock(
                _appState.PillState == PillIndicatorState.ListeningLocked ? "Listening hands-free" : "Listening",
                SvaramTextRole.ControlStrong,
                this,
                "SvTextPrimaryBrush"));
            parent.Children.Add(status);
            return;
        }

        if (IsStudioSession)
        {
            if (_appState.PillState.IsProcessing)
            {
                StackPanel status = new()
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = SvaramDesignResources.SpaceSm,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                status.Children.Add(new ProgressRing { Width = 14, Height = 14, IsActive = true });
                status.Children.Add(SvaramDesignResources.CreateTextBlock(
                    FloatingPillControl.DisplayLabel(_appState.PillState.Message),
                    SvaramTextRole.Control,
                    this,
                    "SvTextSecondaryBrush"));
                parent.Children.Add(status);
                return;
            }

            if (_appState.PillState.IsCompleted)
            {
                StackPanel status = new()
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = SvaramDesignResources.SpaceXs,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                status.Children.Add(new SvaramIcon("check", size: SvaramDesignResources.IconSmall, brushKey: "SvStatusSuccessInkBrush"));
                status.Children.Add(SvaramDesignResources.CreateTextBlock(
                    FloatingPillControl.DisplayLabel(_appState.PillState.Message),
                    SvaramTextRole.Control,
                    this,
                    "SvStatusSuccessInkBrush"));
                parent.Children.Add(status);
                return;
            }

            if (_appState.PillState.IsError)
            {
                StackPanel status = new()
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = SvaramDesignResources.SpaceSm,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                status.Children.Add(SvaramDesignResources.CreateTextBlock(
                    FloatingPillControl.DisplayLabel(_appState.PillState.Message),
                    SvaramTextRole.Control,
                    this,
                    "SvStatusErrorInkBrush"));
                if (_appState.CanRetryLastDictation)
                {
                    status.Children.Add(SvaramUiControls.CreateButton(
                        "Retry",
                        tone: SvaramButtonTone.Text,
                        height: 24,
                        horizontalPadding: SvaramDesignResources.SpaceXs,
                        onClick: _appState.RetryLastFailedDictation));
                }

                parent.Children.Add(status);
                return;
            }
        }

        if (IsRecordingElsewhere)
        {
            parent.Children.Add(SvaramDesignResources.CreateTextBlock(
                "Dictating into another app",
                SvaramTextRole.Control,
                this,
                "SvTextMutedBrush"));
            return;
        }

        StackPanel hint = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        IReadOnlyList<string> labels = _appState.ActiveHotkeyKeyCapLabels;
        StackPanel caps = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 3,
            VerticalAlignment = VerticalAlignment.Center,
        };
        foreach (string capLabel in labels)
        {
            caps.Children.Add(FeatureUiHelpers.CreateKeycap(capLabel, this));
        }

        hint.Children.Add(caps);
        hint.Children.Add(SvaramDesignResources.CreateTextBlock(
            "hold to speak, double-tap to lock",
            SvaramTextRole.Control,
            this,
            "SvTextMutedBrush"));
        parent.Children.Add(hint);
    }
}
