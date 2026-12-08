using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;

namespace Svaram.Features;

/// <summary>
/// Unified Windows AI Engine card with two options: Open Source (GGUF + Ollama) or Gemini (BYOK).
/// Open-source model catalog remains collapsed by default and opens only when requested.
/// </summary>
public sealed class AiEnginePreferencesCard : UserControl
{
    private readonly AppState _appState;
    private readonly IPlatformUiServices _platformUi;
    private readonly StackPanel _root;
    private bool _isCatalogExpanded;
    private string? _importErrorMessage;
    private string? _structureSignature;
    private readonly Dictionary<string, (ProgressBar Bar, TextBlock Label)> _progressViews = new(StringComparer.Ordinal);

    /// <summary>Initializes a new <see cref="AiEnginePreferencesCard"/>.</summary>
    public AiEnginePreferencesCard(AppState appState, IPlatformUiServices platformUi)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));
        _platformUi = platformUi ?? throw new ArgumentNullException(nameof(platformUi));

        _root = new StackPanel { Spacing = SvaramDesignResources.SpaceMd };
        Content = SvaramUiControls.CreateCard(_root);

        SvaramUiControls.RegisterThemeUpdater(this, RebuildForTheme);
        Rebuild();
    }

    private void RebuildForTheme()
    {
        _structureSignature = null;
        Rebuild();
    }

    /// <summary>Resets catalog drawer expansion when the user leaves Open Source engine mode.</summary>
    public void HandleSourceChanged(TranscriptionSource newSource)
    {
        if (newSource != TranscriptionSource.LocalOpenSource)
        {
            _isCatalogExpanded = false;
        }

        Rebuild();
    }

    /// <summary>Rebuilds card contents for the active engine, downloads, and Ollama server state.</summary>
    public void Rebuild()
    {
        string signature = BuildSignature();
        if (string.Equals(signature, _structureSignature, StringComparison.Ordinal))
        {
            UpdateProgressInPlace();
            return;
        }

        _structureSignature = signature;
        BuildAll();
    }

    /// <summary>
    /// Captures everything the card shows except live download fractions, so progress ticks
    /// update the existing bars instead of recreating the card.
    /// </summary>
    private string BuildSignature()
    {
        IEnumerable<string> catalog = _appState.CatalogModels.Select(entry =>
        {
            LocalModelDownloadProgress dl = _appState.ModelDownloadStates.TryGetValue(entry.Id, out LocalModelDownloadProgress p)
                ? p
                : LocalModelDownloadProgress.Idle;
            return string.Join(':', entry.Id, entry.IsDownloaded, dl.Kind, dl.ErrorMessage);
        });

        return string.Join('|',
            _appState.TranscriptionSource,
            _appState.IsApiKeySaved,
            _appState.FormatterSource,
            _appState.EffectiveFormatterSource,
            _appState.SelectedLocalAsrModelId,
            _appState.SelectedLocalLlmModelId,
            _appState.EngineUnloadTimeout,
            _appState.ShowAllCatalogModels,
            _appState.OllamaBaseUrl,
            _appState.OllamaModelName,
            string.Join(',', _appState.OllamaAvailableModels),
            _isCatalogExpanded,
            _importErrorMessage,
            string.Join(';', catalog));
    }

    private void UpdateProgressInPlace()
    {
        foreach ((string id, (ProgressBar bar, TextBlock label)) in _progressViews)
        {
            if (!_appState.ModelDownloadStates.TryGetValue(id, out LocalModelDownloadProgress dl) || !dl.IsDownloading)
            {
                continue;
            }

            bar.Value = Math.Clamp(dl.Fraction, 0, 1);
            label.Text = FormatProgress(dl);
        }
    }

    private static string FormatProgress(LocalModelDownloadProgress dl) =>
        $"{(int)Math.Round(dl.Fraction * 100)}% ({FeatureUiHelpers.FormatByteCount(dl.DownloadedBytes)} / {FeatureUiHelpers.FormatByteCount(dl.TotalBytes)})";

    private void BuildAll()
    {
        _root.Children.Clear();
        _progressViews.Clear();

        StackPanel header = new() { Spacing = SvaramDesignResources.SpaceXs };
        header.Children.Add(SvaramDesignResources.CreateTextBlock("AI Engine", SvaramTextRole.CardTitle, this));
        header.Children.Add(SvaramDesignResources.CreateTextBlock(
            "Choose whether open-source models or Gemini handles speech and formatting.",
            SvaramTextRole.Control,
            this,
            "SvTextSecondaryBrush",
            wrap: true));
        _root.Children.Add(header);

        // Two-option Engine row (Open Source | Gemini — no Apple option on Windows)
        Grid engineRow = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        engineRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        engineRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        TextBlock engineLabel = SvaramDesignResources.CreateTextBlock("Engine", SvaramTextRole.ControlStrong, this);
        engineLabel.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(engineLabel, 0);
        engineRow.Children.Add(engineLabel);

        Border track = SvaramUiControls.CreateSegmentedTrack(out StackPanel trackPanel);
        foreach (TranscriptionSource source in TranscriptionSourceExtensions.AllCases)
        {
            bool selected = _appState.TranscriptionSource == source;
            TranscriptionSource captured = source;
            trackPanel.Children.Add(SvaramUiControls.CreateSegmentButton(
                source.GetTitle(),
                iconName: null,
                selected,
                () => _appState.TranscriptionSource = captured));
        }

        Grid.SetColumn(track, 1);
        engineRow.Children.Add(track);
        _root.Children.Add(engineRow);

        if (_appState.TranscriptionSource == TranscriptionSource.GeminiCloud)
        {
            _root.Children.Add(SvaramDesignResources.CreateTextBlock(
                _appState.IsApiKeySaved
                    ? "Uses your saved Gemini API key below for speech and text formatting."
                    : "Save your Gemini API key below to dictate and format with Gemini.",
                SvaramTextRole.Caption,
                this,
                _appState.IsApiKeySaved ? "SvStatusSuccessInkBrush" : "SvTextMutedBrush",
                wrap: true));
            return;
        }

        _root.Children.Add(BuildOpenSourceDetails());
        _root.Children.Add(SvaramUiControls.CreateHairlineDivider());
        _root.Children.Add(BuildCatalogHeaderRow());

        if (_isCatalogExpanded)
        {
            _root.Children.Add(BuildCatalogSection());
        }
    }

    private StackPanel BuildOpenSourceDetails()
    {
        StackPanel container = new() { Spacing = SvaramDesignResources.SpaceSm };
        LocalModelEntry[] downloadedSpeech = _appState.CatalogModels.Where(m => m.Role == LocalModelRole.Asr && m.IsDownloaded).ToArray();
        LocalModelEntry[] downloadedLlms = _appState.LlmModelsInCatalog.Where(m => m.IsDownloaded).ToArray();
        FormatterSource[] localFormatters = [FormatterSource.LocalLLM, FormatterSource.Ollama];

        StackPanel cardStack = new() { Spacing = SvaramDesignResources.SpaceSm };

        // Speech model row
        Grid speechRow = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        speechRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        speechRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel speechStatus = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
            VerticalAlignment = VerticalAlignment.Center,
        };
        bool hasAsr = _appState.ActiveLocalAsrEntry is not null;
        speechStatus.Children.Add(new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = SvaramDesignResources.ResolveBrush(this, hasAsr ? "SvStatusSuccessBrush" : "SvAccentStrongBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        speechStatus.Children.Add(SvaramDesignResources.CreateTextBlock(
            hasAsr ? $"Speech: {_appState.ActiveLocalAsrEntry!.Name}" : "Download a speech model below to dictate offline",
            SvaramTextRole.CaptionStrong,
            this,
            hasAsr ? "SvStatusSuccessInkBrush" : "SvTextPrimaryBrush",
            wrap: true));
        Grid.SetColumn(speechStatus, 0);
        speechRow.Children.Add(speechStatus);

        if (downloadedSpeech.Length > 0)
        {
            Button asrBtn = SvaramUiControls.CreateButton(
                _appState.ActiveLocalAsrEntry?.Name ?? "Choose model",
                iconName: "chevron.down",
                tone: SvaramButtonTone.Surface,
                height: 30);
            MenuFlyout asrMenu = new();
            foreach (LocalModelEntry entry in downloadedSpeech)
            {
                ToggleMenuFlyoutItem item = new()
                {
                    Text = entry.Name,
                    IsChecked = string.Equals(_appState.SelectedLocalAsrModelId, entry.Id, StringComparison.Ordinal),
                };
                string capturedId = entry.Id;
                item.Click += (_, _) => _appState.SelectedLocalAsrModelId = capturedId;
                asrMenu.Items.Add(item);
            }

            asrBtn.Flyout = asrMenu;
            Grid.SetColumn(asrBtn, 1);
            speechRow.Children.Add(asrBtn);
        }

        cardStack.Children.Add(speechRow);
        cardStack.Children.Add(SvaramUiControls.CreateHairlineDivider());

        // Formatting source row
        Grid formatRow = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        formatRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        formatRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        TextBlock formatLabel = SvaramDesignResources.CreateTextBlock("Formatting", SvaramTextRole.CaptionStrong, this);
        formatLabel.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(formatLabel, 0);
        formatRow.Children.Add(formatLabel);

        Button fmtBtn = SvaramUiControls.CreateButton(
            _appState.EffectiveFormatterSource.GetTitle(),
            iconName: "chevron.down",
            tone: SvaramButtonTone.Surface,
            height: 26);
        MenuFlyout fmtMenu = new();
        foreach (FormatterSource opt in localFormatters)
        {
            ToggleMenuFlyoutItem item = new()
            {
                Text = opt.GetTitle(),
                IsChecked = _appState.EffectiveFormatterSource == opt,
            };
            FormatterSource captured = opt;
            item.Click += (_, _) => _appState.FormatterSource = captured;
            fmtMenu.Items.Add(item);
        }

        fmtBtn.Flyout = fmtMenu;
        Grid.SetColumn(fmtBtn, 1);
        formatRow.Children.Add(fmtBtn);
        cardStack.Children.Add(formatRow);

        if (_appState.EffectiveFormatterSource == FormatterSource.Ollama)
        {
            cardStack.Children.Add(BuildOllamaConfigRow());
        }
        else if (downloadedLlms.Length == 0)
        {
            cardStack.Children.Add(SvaramDesignResources.CreateTextBlock(
                "Uses built-in text cleanup until you download a formatting model below (such as Qwen2.5 0.5B Instruct).",
                SvaramTextRole.Caption,
                this,
                "SvTextSecondaryBrush",
                wrap: true));
        }
        else
        {
            Grid llmRow = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
            llmRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            llmRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock llmLabel = SvaramDesignResources.CreateTextBlock("Active formatting model", SvaramTextRole.Caption, this, "SvTextSecondaryBrush");
            llmLabel.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(llmLabel, 0);
            llmRow.Children.Add(llmLabel);

            Button llmBtn = SvaramUiControls.CreateButton(
                _appState.ActiveLocalLlmEntry?.Name ?? _appState.ActiveLocalLlmDisplayName,
                iconName: "chevron.down",
                tone: SvaramButtonTone.Surface,
                height: 26);
            MenuFlyout llmMenu = new();
            foreach (LocalModelEntry model in downloadedLlms)
            {
                ToggleMenuFlyoutItem item = new()
                {
                    Text = model.Name,
                    IsChecked = string.Equals(_appState.SelectedLocalLlmModelId, model.Id, StringComparison.Ordinal),
                };
                string capturedId = model.Id;
                item.Click += (_, _) => _appState.SelectedLocalLlmModelId = capturedId;
                llmMenu.Items.Add(item);
            }

            llmBtn.Flyout = llmMenu;
            Grid.SetColumn(llmBtn, 1);
            llmRow.Children.Add(llmBtn);
            cardStack.Children.Add(llmRow);
        }

        container.Children.Add(SvaramUiControls.CreateCard(
            cardStack,
            padding: new Thickness(SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceSm, SvaramDesignResources.SpaceMd, SvaramDesignResources.SpaceSm),
            radius: SvaramDesignResources.RadiusControl,
            backgroundKey: "SvBgInsetBrush"));

        // Memory unload timeout row
        Grid unloadRow = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        unloadRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        unloadRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        TextBlock unloadLabel = SvaramDesignResources.CreateTextBlock("Memory unload", SvaramTextRole.Caption, this, "SvTextSecondaryBrush");
        unloadLabel.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(unloadLabel, 0);
        unloadRow.Children.Add(unloadLabel);

        Button unloadBtn = SvaramUiControls.CreateButton(
            _appState.EngineUnloadTimeout.GetTitle(),
            iconName: "chevron.down",
            tone: SvaramButtonTone.Surface,
            height: 26);
        MenuFlyout unloadMenu = new();
        foreach (EngineUnloadTimeout opt in EngineUnloadTimeoutExtensions.AllCases)
        {
            ToggleMenuFlyoutItem item = new()
            {
                Text = opt.GetTitle(),
                IsChecked = _appState.EngineUnloadTimeout == opt,
            };
            EngineUnloadTimeout captured = opt;
            item.Click += (_, _) => _appState.EngineUnloadTimeout = captured;
            unloadMenu.Items.Add(item);
        }

        unloadBtn.Flyout = unloadMenu;
        Grid.SetColumn(unloadBtn, 1);
        unloadRow.Children.Add(unloadBtn);
        container.Children.Add(unloadRow);

        return container;
    }

    private StackPanel BuildOllamaConfigRow()
    {
        StackPanel stack = new() { Spacing = SvaramDesignResources.SpaceXs };

        Grid inputs = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        TextBox urlBox = FeatureUiHelpers.CreateStyledInputBox("http://127.0.0.1:11434", monospace: true, height: 28);
        urlBox.Text = _appState.OllamaBaseUrl;
        urlBox.LostFocus += (_, _) => _appState.OllamaBaseUrl = urlBox.Text;
        Grid.SetColumn(urlBox, 0);
        inputs.Children.Add(urlBox);

        TextBox modelBox = FeatureUiHelpers.CreateStyledInputBox("Model name", monospace: true, height: 28);
        modelBox.Text = _appState.OllamaModelName;
        modelBox.LostFocus += (_, _) => _appState.OllamaModelName = modelBox.Text;
        Grid.SetColumn(modelBox, 1);
        inputs.Children.Add(modelBox);

        Button checkBtn = SvaramUiControls.CreateButton(
            "Check",
            iconName: "refresh",
            tone: SvaramButtonTone.Surface,
            height: 28,
            onClick: () =>
            {
                _appState.OllamaBaseUrl = urlBox.Text;
                _appState.OllamaModelName = modelBox.Text;
                _appState.RefreshOllamaModels();
            });
        Grid.SetColumn(checkBtn, 2);
        inputs.Children.Add(checkBtn);
        stack.Children.Add(inputs);

        if (_appState.OllamaAvailableModels.Count > 0)
        {
            Button detectedBtn = SvaramUiControls.CreateButton(
                $"Detected models: {string.Join(", ", _appState.OllamaAvailableModels)}",
                tone: SvaramButtonTone.Text,
                height: 24,
                horizontalPadding: 0);
            MenuFlyout modelMenu = new();
            foreach (string name in _appState.OllamaAvailableModels)
            {
                MenuFlyoutItem item = new() { Text = name };
                string captured = name;
                item.Click += (_, _) => _appState.OllamaModelName = captured;
                modelMenu.Items.Add(item);
            }

            detectedBtn.Flyout = modelMenu;
            stack.Children.Add(detectedBtn);
        }

        return stack;
    }

    private Button BuildCatalogHeaderRow()
    {
        Grid row = new()
        {
            ColumnSpacing = SvaramDesignResources.SpaceSm,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel left = new() { Spacing = 2 };
        left.Children.Add(SvaramDesignResources.CreateTextBlock("Open-Source Model Catalog", SvaramTextRole.BodyStrong, this));
        left.Children.Add(SvaramDesignResources.CreateTextBlock(
            $"{_appState.DownloadedSpeechModelsCount} speech models downloaded · Download from Hugging Face or import GGUF",
            SvaramTextRole.Caption,
            this,
            "SvTextSecondaryBrush",
            wrap: true));
        Grid.SetColumn(left, 0);
        row.Children.Add(left);

        SvaramIcon chevron = new("chevron.down", size: 14, brushKey: "SvTextSecondaryBrush")
        {
            RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5),
            RenderTransform = new RotateTransform { Angle = _isCatalogExpanded ? 180 : 0 },
        };
        Grid.SetColumn(chevron, 1);
        row.Children.Add(chevron);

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
        btn.Click += (_, _) =>
        {
            _isCatalogExpanded = !_isCatalogExpanded;
            Rebuild();
        };
        return btn;
    }

    private StackPanel BuildCatalogSection()
    {
        StackPanel stack = new() { Spacing = SvaramDesignResources.SpaceSm };

        Grid controlsRow = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        controlsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        controlsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        CheckBox showAllCheck = new()
        {
            Content = "Show all catalog models",
            IsChecked = _appState.ShowAllCatalogModels,
            FontFamily = SvaramDesignResources.FontFamily,
            FontSize = 11,
            Foreground = SvaramDesignResources.ResolveBrush(this, "SvTextSecondaryBrush"),
            MinWidth = 0,
        };
        showAllCheck.Checked += (_, _) => _appState.ShowAllCatalogModels = true;
        showAllCheck.Unchecked += (_, _) => _appState.ShowAllCatalogModels = false;
        Grid.SetColumn(showAllCheck, 0);
        controlsRow.Children.Add(showAllCheck);

        StackPanel importButtons = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
        };
        importButtons.Children.Add(SvaramUiControls.CreateButton(
            "Import Speech GGUF",
            iconName: "plus",
            tone: SvaramButtonTone.Surface,
            height: 28,
            onClick: () => OnImportGgufClick(LocalModelRole.Asr)));
        importButtons.Children.Add(SvaramUiControls.CreateButton(
            "Import LLM GGUF",
            iconName: "plus",
            tone: SvaramButtonTone.Surface,
            height: 28,
            onClick: () => OnImportGgufClick(LocalModelRole.Llm)));
        Grid.SetColumn(importButtons, 1);
        controlsRow.Children.Add(importButtons);

        stack.Children.Add(controlsRow);

        if (!string.IsNullOrWhiteSpace(_importErrorMessage))
        {
            stack.Children.Add(SvaramDesignResources.CreateTextBlock(
                _importErrorMessage,
                SvaramTextRole.Caption,
                this,
                "SvStatusErrorInkBrush",
                wrap: true));
        }

        foreach (LocalModelEntry entry in _appState.CatalogModels)
        {
            stack.Children.Add(BuildCatalogRow(entry));
        }

        return stack;
    }

    private Border BuildCatalogRow(LocalModelEntry entry)
    {
        LocalModelDownloadProgress dlState = _appState.ModelDownloadStates.TryGetValue(entry.Id, out LocalModelDownloadProgress progress)
            ? progress
            : LocalModelDownloadProgress.Idle;

        bool isSelected = (entry.Role == LocalModelRole.Asr && string.Equals(_appState.SelectedLocalAsrModelId, entry.Id, StringComparison.Ordinal))
            || (entry.Role == LocalModelRole.Llm && _appState.EffectiveFormatterSource == FormatterSource.LocalLLM && string.Equals(_appState.SelectedLocalLlmModelId, entry.Id, StringComparison.Ordinal));

        StackPanel cardStack = new() { Spacing = SvaramDesignResources.SpaceXs };

        Grid top = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel metaCol = new() { Spacing = 2 };
        StackPanel titleRow = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceXs,
            VerticalAlignment = VerticalAlignment.Center,
        };
        titleRow.Children.Add(SvaramDesignResources.CreateTextBlock(entry.Name, SvaramTextRole.ControlStrong, this));

        Border badge = new()
        {
            Padding = new Thickness(6, 2, 6, 2),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusPill),
            Background = SvaramDesignResources.ResolveBrush(this, "SvBgRaisedBrush"),
            Child = SvaramDesignResources.CreateTextBlock(entry.LanguageBadge, SvaramTextRole.Caption, this, "SvTextSecondaryBrush"),
        };
        titleRow.Children.Add(badge);
        titleRow.Children.Add(SvaramDesignResources.CreateTextBlock(entry.FormattedSize, SvaramTextRole.Caption, this, "SvTextMutedBrush", monospace: true));

        metaCol.Children.Add(titleRow);
        metaCol.Children.Add(SvaramDesignResources.CreateTextBlock(entry.Description, SvaramTextRole.Caption, this, "SvTextSecondaryBrush", wrap: true));
        Grid.SetColumn(metaCol, 0);
        top.Children.Add(metaCol);

        FrameworkElement actionWidget = BuildCatalogRowActions(entry, dlState, isSelected);
        Grid.SetColumn(actionWidget, 1);
        top.Children.Add(actionWidget);
        cardStack.Children.Add(top);

        if (dlState.IsDownloading)
        {
            Grid progressRow = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
            progressRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            progressRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            ProgressBar bar = new()
            {
                Minimum = 0,
                Maximum = 1,
                Value = Math.Clamp(dlState.Fraction, 0, 1),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(bar, 0);
            progressRow.Children.Add(bar);

            TextBlock pctText = SvaramDesignResources.CreateTextBlock(
                FormatProgress(dlState),
                SvaramTextRole.Caption,
                this,
                "SvTextSecondaryBrush",
                monospace: true);
            Grid.SetColumn(pctText, 1);
            progressRow.Children.Add(pctText);
            _progressViews[entry.Id] = (bar, pctText);
            cardStack.Children.Add(progressRow);
        }
        else if (dlState.IsVerifying)
        {
            cardStack.Children.Add(SvaramDesignResources.CreateTextBlock(
                "Verifying checksum cleanly",
                SvaramTextRole.Caption,
                this,
                "SvTextSecondaryBrush"));
        }
        else if (dlState.IsFailed && !string.IsNullOrWhiteSpace(dlState.ErrorMessage))
        {
            cardStack.Children.Add(SvaramDesignResources.CreateTextBlock(
                dlState.ErrorMessage,
                SvaramTextRole.Caption,
                this,
                "SvStatusErrorInkBrush",
                wrap: true));
        }

        Border card = SvaramUiControls.CreateCard(
            cardStack,
            padding: new Thickness(SvaramDesignResources.SpaceSm),
            radius: SvaramDesignResources.RadiusControl,
            backgroundKey: isSelected ? "SvBgRaisedBrush" : "SvBgInsetBrush");
        card.BorderBrush = SvaramDesignResources.ResolveBrush(this, isSelected ? "SvAccentStrongBrush" : "SvBorderHairlineBrush");
        return card;
    }

    private FrameworkElement BuildCatalogRowActions(LocalModelEntry entry, LocalModelDownloadProgress dlState, bool isSelected)
    {
        if (dlState.IsDownloading || dlState.IsVerifying)
        {
            string cancelId = entry.Id;
            return SvaramUiControls.CreateButton(
                "Cancel",
                iconName: "close",
                tone: SvaramButtonTone.Surface,
                height: 28,
                onClick: () => _appState.CancelModelDownload(cancelId));
        }

        if (entry.IsDownloaded)
        {
            StackPanel actions = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = SvaramDesignResources.SpaceXs,
                VerticalAlignment = VerticalAlignment.Center,
            };
            LocalModelEntry captured = entry;

            if (entry.Role == LocalModelRole.Asr)
            {
                actions.Children.Add(SvaramUiControls.CreateButton(
                    isSelected ? "Active" : "Use",
                    tone: isSelected ? SvaramButtonTone.Inverse : SvaramButtonTone.Surface,
                    height: 28,
                    onClick: () => _appState.SelectedLocalAsrModelId = captured.Id));
            }
            else if (entry.Role == LocalModelRole.Llm)
            {
                actions.Children.Add(SvaramUiControls.CreateButton(
                    isSelected ? "Active" : "Use",
                    tone: isSelected ? SvaramButtonTone.Inverse : SvaramButtonTone.Surface,
                    height: 28,
                    onClick: () => _appState.SelectedLocalLlmModelId = captured.Id));
            }
            else
            {
                actions.Children.Add(SvaramDesignResources.CreateTextBlock(
                    "Ready",
                    SvaramTextRole.CaptionStrong,
                    this,
                    "SvStatusSuccessInkBrush"));
            }

            actions.Children.Add(SvaramUiControls.CreateIconButton(
                "trash",
                size: 28,
                iconSize: 13,
                tone: SvaramButtonTone.Text,
                brushKey: "SvStatusErrorInkBrush",
                tooltip: "Delete model file from this PC",
                onClick: () => FeatureUiHelpers.ShowConfirmationDialog(
                    this,
                    "Delete downloaded model?",
                    $"Removes {captured.Name} ({captured.FormattedSize}) from this PC.",
                    "Delete Model",
                    () => _appState.DeleteDownloadedModel(captured))));

            return actions;
        }

        LocalModelEntry downloadTarget = entry;
        return SvaramUiControls.CreateButton(
            dlState.IsFailed ? "Retry" : "Download",
            tone: SvaramButtonTone.Surface,
            height: 28,
            onClick: () => _appState.StartModelDownload(downloadTarget));
    }

    private async void OnImportGgufClick(LocalModelRole role)
    {
        string? filePath = await _platformUi.PickGgufFileAsync(role).ConfigureAwait(true);
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        LocalModelEntry? imported = _appState.ImportCustomGguf(filePath, role);
        _importErrorMessage = imported is null ? "Unable to import selected GGUF file." : null;
        Rebuild();
    }
}
