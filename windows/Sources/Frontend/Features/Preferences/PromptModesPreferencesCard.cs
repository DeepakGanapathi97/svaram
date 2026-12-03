using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;

namespace Svaram.Features;

/// <summary>Output modes selector, inline style preset selector, and collapsible custom instructions editor.</summary>
public sealed class PromptModesPreferencesCard : UserControl
{
    private readonly AppState _appState;
    private readonly StackPanel _root;

    /// <summary>Initializes a new <see cref="PromptModesPreferencesCard"/>.</summary>
    public PromptModesPreferencesCard(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));
        _root = new StackPanel { Spacing = SvaramDesignResources.SpaceLg };
        Content = SvaramUiControls.CreateCard(_root);

        SvaramUiControls.RegisterThemeUpdater(this, Rebuild);
        SyncEditorToMode(_appState.SelectedMode);
        Rebuild();
    }

    /// <summary>Syncs the draft instruction editor when switching output modes.</summary>
    public void SyncEditorToMode(OutputMode mode)
    {
        if (_appState.EditingMode != mode)
        {
            _appState.EditingMode = mode;
            _appState.DraftInstructionText = _appState.Instruction(mode);
        }
    }

    /// <summary>Rebuilds card controls matching the current mode, preset, and expansion state.</summary>
    public void Rebuild()
    {
        _root.Children.Clear();

        OutputMode mode = _appState.SelectedMode;
        ModeStylePreset activePreset = _appState.ActivePreset(mode);
        bool isModified = string.Equals(_appState.SelectedPresetId(mode), "custom_template", StringComparison.Ordinal);
        int draftWords = FeatureUiHelpers.CountWords(_appState.DraftInstructionText);
        string rulesStatus = isModified
            ? $"Custom · {draftWords} words"
            : (mode == OutputMode.Direct ? "No rewriting" : $"Default · {draftWords} words");

        // Header
        StackPanel header = new() { Spacing = SvaramDesignResources.SpaceXs };
        header.Children.Add(SvaramDesignResources.CreateTextBlock("Output Modes", SvaramTextRole.CardTitle, this));
        header.Children.Add(SvaramDesignResources.CreateTextBlock(
            "Choose how Svaram formats what you say",
            SvaramTextRole.Control,
            this,
            "SvTextSecondaryBrush"));
        _root.Children.Add(header);

        // Mode picker
        SvaramModePicker picker = new();
        picker.Update(mode, _appState.SelectedPresetId(mode), stackStyleRow: true);
        picker.ModeSelected += selected =>
        {
            _appState.SelectedMode = selected;
            SyncEditorToMode(selected);
        };
        picker.PresetSelected += presetId =>
        {
            _appState.SetPreset(presetId, mode);
            _appState.DraftInstructionText = _appState.Instruction(mode);
        };
        _root.Children.Add(picker);

        string summary = !string.IsNullOrWhiteSpace(activePreset.Subtitle)
            ? activePreset.Subtitle
            : mode.GetSummary();
        _root.Children.Add(SvaramDesignResources.CreateTextBlock(
            summary,
            SvaramTextRole.Control,
            this,
            "SvTextSecondaryBrush",
            wrap: true));

        _root.Children.Add(SvaramUiControls.CreateHairlineDivider());

        // Collapsible toggle header
        _root.Children.Add(BuildCollapsibleHeader(mode, rulesStatus));

        if (_appState.IsPromptEditorExpanded)
        {
            _root.Children.Add(mode == OutputMode.Direct
                ? BuildDirectDetailsPanel()
                : BuildPromptEditorPanel(mode, activePreset, draftWords, isModified));
        }
    }

    private Button BuildCollapsibleHeader(OutputMode mode, string rulesStatus)
    {
        Grid row = new()
        {
            ColumnSpacing = SvaramDesignResources.SpaceMd,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel left = new() { Spacing = SvaramDesignResources.SpaceXs };
        left.Children.Add(SvaramDesignResources.CreateTextBlock(
            mode == OutputMode.Direct ? "Direct Transcript Details" : "Customize Instructions",
            SvaramTextRole.BodyStrong,
            this));
        left.Children.Add(SvaramDesignResources.CreateTextBlock(
            mode == OutputMode.Direct
                ? "Pastes exactly what you say, with no rewriting"
                : (_appState.IsPromptEditorExpanded
                    ? "Edit the instructions below, then save"
                    : "Change how this mode formats your speech"),
            SvaramTextRole.Caption,
            this,
            "SvTextSecondaryBrush"));
        Grid.SetColumn(left, 0);
        row.Children.Add(left);

        StackPanel right = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
            VerticalAlignment = VerticalAlignment.Center,
        };
        right.Children.Add(SvaramDesignResources.CreateTextBlock(
            rulesStatus,
            SvaramTextRole.Caption,
            this,
            "SvTextMutedBrush",
            tabularDigits: true));
        SvaramIcon chevron = new("chevron.down", size: 14, brushKey: "SvTextSecondaryBrush")
        {
            RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5),
            RenderTransform = new RotateTransform { Angle = _appState.IsPromptEditorExpanded ? 180 : 0 },
        };
        right.Children.Add(chevron);
        Grid.SetColumn(right, 1);
        row.Children.Add(right);

        Button btn = new()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(0),
            Content = row,
        };
        btn.Resources["ButtonBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        btn.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        btn.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        btn.Resources["ButtonBorderThickness"] = new Thickness(0);
        btn.Click += (_, _) => _appState.IsPromptEditorExpanded = !_appState.IsPromptEditorExpanded;
        return btn;
    }

    private Border BuildDirectDetailsPanel()
    {
        StackPanel stack = new() { Spacing = SvaramDesignResources.SpaceMd };
        stack.Children.Add(SvaramDesignResources.CreateTextBlock("Direct Transcript", SvaramTextRole.ControlStrong, this));
        stack.Children.Add(SvaramDesignResources.CreateTextBlock(
            "Pastes exactly what you said, with no rewriting, for the fastest result.",
            SvaramTextRole.Control,
            this,
            "SvTextSecondaryBrush",
            wrap: true));

        StackPanel chips = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceMd,
        };
        chips.Children.Add(BuildTelemetryChip("Rewriting", "None"));
        chips.Children.Add(BuildTelemetryChip("Self-corrections", "Kept as spoken"));
        stack.Children.Add(chips);

        return SvaramUiControls.CreateCard(
            stack,
            padding: new Thickness(SvaramDesignResources.SpaceLg),
            radius: SvaramDesignResources.RadiusControl,
            backgroundKey: "SvBgInsetBrush");
    }

    private Border BuildTelemetryChip(string label, string value)
    {
        StackPanel stack = new() { Spacing = SvaramDesignResources.SpaceXs };
        stack.Children.Add(SvaramDesignResources.CreateTextBlock(label, SvaramTextRole.Caption, this, "SvTextMutedBrush"));
        stack.Children.Add(SvaramDesignResources.CreateTextBlock(value, SvaramTextRole.CaptionStrong, this, "SvTextPrimaryBrush", monospace: true));
        return SvaramUiControls.CreateCard(
            stack,
            padding: new Thickness(SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceSm, SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceSm),
            radius: SvaramDesignResources.RadiusCompact,
            backgroundKey: "SvBgSurfaceBrush");
    }

    private StackPanel BuildPromptEditorPanel(OutputMode mode, ModeStylePreset activePreset, int draftWords, bool isModified)
    {
        StackPanel stack = new() { Spacing = SvaramDesignResources.SpaceMd };

        TextBox editor = new()
        {
            Text = _appState.DraftInstructionText,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = SvaramDesignResources.MonoFontFamily,
            FontSize = 12,
            MinHeight = 112,
            MaxHeight = 160,
            Padding = new Thickness(SvaramDesignResources.SpaceMd),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusControl),
            BorderThickness = new Thickness(1),
            Background = SvaramDesignResources.ResolveBrush(this, "SvBgInsetBrush"),
            BorderBrush = SvaramDesignResources.ResolveBrush(this, "SvBorderHairlineBrush"),
            Foreground = SvaramDesignResources.ResolveBrush(this, "SvTextPrimaryBrush"),
        };
        ScrollViewer.SetVerticalScrollBarVisibility(editor, ScrollBarVisibility.Auto);
        editor.TextChanged += (_, _) => _appState.DraftInstructionText = editor.Text ?? string.Empty;
        stack.Children.Add(editor);

        if (!string.IsNullOrWhiteSpace(activePreset.PreviewExample))
        {
            StackPanel exampleStack = new() { Spacing = SvaramDesignResources.SpaceXs };
            exampleStack.Children.Add(SvaramDesignResources.CreateTextBlock("Expected output", SvaramTextRole.CaptionStrong, this, "SvTextMutedBrush"));
            exampleStack.Children.Add(SvaramDesignResources.CreateTextBlock(
                activePreset.PreviewExample,
                SvaramTextRole.Caption,
                this,
                "SvTextSecondaryBrush",
                monospace: true,
                wrap: true));
            stack.Children.Add(SvaramUiControls.CreateCard(
                exampleStack,
                padding: new Thickness(SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceSm, SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceSm),
                radius: SvaramDesignResources.RadiusControl,
                backgroundKey: "SvBgCanvasBrush"));
        }

        Grid footer = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        string customTag = isModified ? " · Custom" : string.Empty;
        TextBlock countLabel = SvaramDesignResources.CreateTextBlock(
            $"{_appState.DraftInstructionText.Length} chars · {draftWords} words{customTag}",
            SvaramTextRole.CaptionStrong,
            this,
            "SvTextMutedBrush",
            monospace: true);
        countLabel.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(countLabel, 0);
        footer.Children.Add(countLabel);

        StackPanel buttons = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
        };
        buttons.Children.Add(SvaramUiControls.CreateButton(
            "Reset to Default",
            tone: SvaramButtonTone.Surface,
            height: 32,
            onClick: () => _appState.ResetInstruction(mode)));
        buttons.Children.Add(SvaramUiControls.CreateButton(
            "Save",
            tone: SvaramButtonTone.Inverse,
            height: 32,
            onClick: () => _appState.SetInstruction(_appState.DraftInstructionText, mode)));
        Grid.SetColumn(buttons, 1);
        footer.Children.Add(buttons);
        stack.Children.Add(footer);

        return stack;
    }
}
