using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;

namespace Svaram.Features;

/// <summary>First-launch five-step Setup screen for Windows microphone, pasting, shortcut, AI engine, and first dictation.</summary>
public sealed class SetupView : UserControl
{
    private readonly AppState _appState;
    private readonly IPlatformUiServices _platformUi;
    private readonly StackPanel _root;
    private PasswordBox? _apiKeyBox;
    private string? _structureSignature;

    /// <summary>Initializes a new <see cref="SetupView"/> bound to <paramref name="appState"/>.</summary>
    public SetupView(AppState appState, IPlatformUiServices? platformUi = null)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));
        _platformUi = platformUi ?? NoOpPlatformUiServices.Instance;

        _root = new StackPanel
        {
            Spacing = SvaramDesignResources.SpaceXxl,
            MaxWidth = 640,
            Padding = new Thickness(SvaramDesignResources.SpaceXxl, SvaramDesignResources.SpaceXxxl, SvaramDesignResources.SpaceXxl, SvaramDesignResources.SpaceXxxl),
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _root,
        };

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        SvaramUiControls.RegisterThemeUpdater(this, RebuildForTheme);
        _appState.RefreshLocalEngineStatuses();
        Rebuild();
    }

    /// <summary>Detaches event subscriptions from <see cref="AppState"/>.</summary>
    public void Detach() => _appState.PropertyChanged -= OnAppStatePropertyChanged;

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.SetupSteps)
            or nameof(AppState.HasCompletedSetup)
            or nameof(AppState.HasDictatedOnce)
            or nameof(AppState.IsMicrophonePermissionGranted)
            or nameof(AppState.IsHotkeyHookInstalled)
            or nameof(AppState.SelectedHotkey)
            or nameof(AppState.TranscriptionSource)
            or nameof(AppState.HasReadyEngine)
            or nameof(AppState.ActiveLocalAsrEntry)
            or nameof(AppState.ModelDownloadStates)
            or nameof(AppState.IsApiKeySaved)
            or nameof(AppState.MaskedApiKey)
            or nameof(AppState.ApiKeyVerificationState)
            or nameof(AppState.IsRecording)
            or null)
        {
            if (e.PropertyName is null)
            {
                _structureSignature = null;
            }

            Rebuild();
        }
        else if (e.PropertyName is nameof(AppState.ApiKey))
        {
            GeminiKeyPreferencesCard.SyncPasswordBox(_apiKeyBox, _appState.ApiKey);
        }
    }

    private string BuildSignature() => string.Join(
        '|',
        string.Join(',', _appState.SetupSteps),
        _appState.HasCompletedSetup,
        _appState.HasDictatedOnce,
        _appState.IsMicrophonePermissionGranted,
        _appState.IsHotkeyHookInstalled,
        _appState.SelectedHotkey,
        _appState.TranscriptionSource,
        _appState.HasReadyEngine,
        _appState.ActiveLocalAsrEntry?.Id,
        string.Join(',', _appState.ModelDownloadStates.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}={pair.Value}")),
        _appState.IsApiKeySaved,
        _appState.MaskedApiKey,
        _appState.ApiKeyVerificationState,
        _appState.IsRecording);

    private void RebuildForTheme()
    {
        _structureSignature = null;
        Rebuild();
    }

    /// <summary>Rebuilds the guide only when something it shows has changed, so scroll position and focus survive no-op updates.</summary>
    private void Rebuild()
    {
        string signature = BuildSignature();
        if (string.Equals(signature, _structureSignature, StringComparison.Ordinal))
        {
            return;
        }

        _structureSignature = signature;
        _apiKeyBox = null;
        _root.Children.Clear();

        // Intro
        StackPanel intro = new() { Spacing = SvaramDesignResources.SpaceSm };
        intro.Children.Add(new SvaramBrandMark(size: 40));
        TextBlock heading = SvaramDesignResources.CreateTextBlock("Set up Svaram", SvaramTextRole.PageTitle, this);
        heading.Margin = new Thickness(0, SvaramDesignResources.SpaceSm, 0, 0);
        intro.Children.Add(heading);
        intro.Children.Add(SvaramDesignResources.CreateTextBlock(
            "Speak in any app and Svaram types it for you, formatted for where you are. Five quick steps.",
            SvaramTextRole.Body,
            this,
            "SvTextSecondaryBrush",
            wrap: true));
        _root.Children.Add(intro);

        // Steps card
        StackPanel cardContent = new();
        IReadOnlyList<SetupStep> steps = _appState.SetupSteps;
        SetupStep[] preEngineSteps = steps.Where(s => s.Id != SetupStepID.TryIt).ToArray();
        SetupStep? tryItStep = steps.FirstOrDefault(s => s.Id == SetupStepID.TryIt);

        for (int i = 0; i < preEngineSteps.Length; i++)
        {
            cardContent.Children.Add(BuildStepRow(preEngineSteps[i], i + 1));
            cardContent.Children.Add(SvaramUiControls.CreateHairlineDivider(new Thickness(64, 0, 0, 0)));
        }

        cardContent.Children.Add(BuildEngineStepRow(preEngineSteps.Length + 1));

        if (tryItStep is not null)
        {
            cardContent.Children.Add(SvaramUiControls.CreateHairlineDivider(new Thickness(64, 0, 0, 0)));
            cardContent.Children.Add(BuildStepRow(tryItStep, preEngineSteps.Length + 2));
        }

        _root.Children.Add(SvaramUiControls.CreateCard(cardContent, padding: new Thickness(0)));

        // Footer actions
        Grid footer = new() { ColumnSpacing = SvaramDesignResources.SpaceMd };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Button doneBtn = SvaramUiControls.CreateButton(
            _appState.HasCompletedSetup ? "Back to Studio" : "Done",
            tone: SvaramButtonTone.Inverse,
            height: 36,
            onClick: _appState.CompleteSetup);
        Grid.SetColumn(doneBtn, 0);
        footer.Children.Add(doneBtn);

        if (!_appState.HasCompletedSetup)
        {
            Button skipBtn = SvaramUiControls.CreateButton(
                "Skip for now",
                tone: SvaramButtonTone.Text,
                height: 36,
                onClick: _appState.CompleteSetup);
            Grid.SetColumn(skipBtn, 1);
            footer.Children.Add(skipBtn);
        }

        TextBlock hint = SvaramDesignResources.CreateTextBlock(
            "Reopen this anytime from the help button",
            SvaramTextRole.Caption,
            this,
            "SvTextMutedBrush",
            wrap: true);
        hint.HorizontalAlignment = HorizontalAlignment.Right;
        hint.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(hint, 2);
        footer.Children.Add(hint);

        _root.Children.Add(footer);
    }

    private Grid BuildStepRow(SetupStep step, int number)
    {
        Grid row = new()
        {
            Padding = new Thickness(SvaramDesignResources.SpaceXl, SvaramDesignResources.SpaceLg, SvaramDesignResources.SpaceXl, SvaramDesignResources.SpaceLg),
            ColumnSpacing = SvaramDesignResources.SpaceLg,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid marker = BuildMarker(step.IsComplete, number);
        Grid.SetColumn(marker, 0);
        row.Children.Add(marker);

        StackPanel textCol = new() { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        textCol.Children.Add(SvaramDesignResources.CreateTextBlock(step.Title, SvaramTextRole.BodyStrong, this));
        textCol.Children.Add(SvaramDesignResources.CreateTextBlock(step.Detail, SvaramTextRole.Control, this, "SvTextSecondaryBrush", wrap: true));
        Grid.SetColumn(textCol, 1);
        row.Children.Add(textCol);

        FrameworkElement action = BuildStepAction(step);
        Grid.SetColumn(action, 2);
        row.Children.Add(action);
        return row;
    }

    private StackPanel BuildEngineStepRow(int number)
    {
        StackPanel container = new()
        {
            Spacing = SvaramDesignResources.SpaceMd,
            Padding = new Thickness(SvaramDesignResources.SpaceXl, SvaramDesignResources.SpaceLg, SvaramDesignResources.SpaceXl, SvaramDesignResources.SpaceLg),
        };

        Grid header = new() { ColumnSpacing = SvaramDesignResources.SpaceLg };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid marker = BuildMarker(_appState.HasReadyEngine, number);
        Grid.SetColumn(marker, 0);
        header.Children.Add(marker);

        StackPanel textCol = new() { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        textCol.Children.Add(SvaramDesignResources.CreateTextBlock(AppState.SetupChooseEngineTitle, SvaramTextRole.BodyStrong, this));
        textCol.Children.Add(SvaramDesignResources.CreateTextBlock(
            AppState.SetupChooseEngineDetail,
            SvaramTextRole.Control,
            this,
            "SvTextSecondaryBrush",
            wrap: true));
        Grid.SetColumn(textCol, 1);
        header.Children.Add(textCol);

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

        Grid.SetColumn(track, 2);
        header.Children.Add(track);
        container.Children.Add(header);

        StackPanel indented = new()
        {
            Spacing = SvaramDesignResources.SpaceSm,
            Margin = new Thickness(44, 0, 0, 0),
        };

        if (_appState.TranscriptionSource == TranscriptionSource.LocalOpenSource)
        {
            LocalModelEntry? starter = _appState.CatalogModels.FirstOrDefault(m => m.Id == "canary-180m-flash")
                ?? _appState.CatalogModels.FirstOrDefault(m => m.Role == LocalModelRole.Asr);

            Grid localRow = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
            localRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            localRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (_appState.ActiveLocalAsrEntry is not null)
            {
                TextBlock readyText = SvaramDesignResources.CreateTextBlock(
                    $"Ready: {_appState.ActiveLocalAsrEntry.Name}",
                    SvaramTextRole.Control,
                    this,
                    "SvStatusSuccessInkBrush");
                readyText.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(readyText, 0);
                localRow.Children.Add(readyText);
            }
            else if (starter is not null)
            {
                TextBlock promptText = SvaramDesignResources.CreateTextBlock(
                    $"Download {starter.Name} ({starter.FormattedSize}) or open Preferences for all models.",
                    SvaramTextRole.Control,
                    this,
                    "SvTextSecondaryBrush",
                    wrap: true);
                promptText.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(promptText, 0);
                localRow.Children.Add(promptText);
            }

            StackPanel actions = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = SvaramDesignResources.SpaceSm,
            };
            if (_appState.ActiveLocalAsrEntry is null && starter is not null)
            {
                LocalModelDownloadProgress dlState = _appState.ModelDownloadStates.TryGetValue(starter.Id, out LocalModelDownloadProgress p)
                    ? p
                    : LocalModelDownloadProgress.Idle;
                if (dlState.IsDownloading || dlState.IsVerifying)
                {
                    int pct = (int)Math.Round(dlState.Fraction * 100);
                    actions.Children.Add(SvaramDesignResources.CreateTextBlock($"{pct}%", SvaramTextRole.CaptionStrong, this, "SvTextSecondaryBrush", monospace: true));
                    string starterId = starter.Id;
                    actions.Children.Add(SvaramUiControls.CreateButton("Cancel", tone: SvaramButtonTone.Surface, height: 28, onClick: () => _appState.CancelModelDownload(starterId)));
                }
                else
                {
                    LocalModelEntry target = starter;
                    actions.Children.Add(SvaramUiControls.CreateButton("Download", tone: SvaramButtonTone.Surface, height: 28, onClick: () => _appState.StartModelDownload(target)));
                }
            }

            actions.Children.Add(SvaramUiControls.CreateButton(
                "Open Preferences",
                tone: SvaramButtonTone.Text,
                height: 28,
                onClick: () => _appState.SelectedTab = HubTab.Preferences));
            Grid.SetColumn(actions, 1);
            localRow.Children.Add(actions);
            indented.Children.Add(localRow);
        }
        else if (_appState.IsApiKeySaved)
        {
            Grid savedRow = new() { ColumnSpacing = SvaramDesignResources.SpaceSm };
            savedRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            savedRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string label = string.IsNullOrEmpty(_appState.MaskedApiKey)
                ? "Connected"
                : $"Connected ({_appState.MaskedApiKey})";
            TextBlock connected = SvaramDesignResources.CreateTextBlock(label, SvaramTextRole.CaptionStrong, this, "SvStatusSuccessInkBrush", monospace: true);
            connected.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(connected, 0);
            savedRow.Children.Add(connected);

            Button replaceBtn = SvaramUiControls.CreateButton("Replace", tone: SvaramButtonTone.Surface, height: 28, onClick: _appState.ReplaceApiKey);
            Grid.SetColumn(replaceBtn, 1);
            savedRow.Children.Add(replaceBtn);
            indented.Children.Add(savedRow);
        }
        else
        {
            indented.Children.Add(GeminiKeyPreferencesCard.BuildKeyInputRow(_appState, this, out PasswordBox apiKeyBox));
            _apiKeyBox = apiKeyBox;
            Grid statusRow = new();
            statusRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statusRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            FrameworkElement? banner = GeminiKeyPreferencesCard.BuildStatusBanner(_appState.ApiKeyVerificationState, this);
            if (banner is not null)
            {
                Grid.SetColumn(banner, 0);
                statusRow.Children.Add(banner);
            }

            Button getKeyBtn = SvaramUiControls.CreateButton(
                "Get free key",
                iconName: "external",
                tone: SvaramButtonTone.Text,
                height: 24,
                horizontalPadding: 4,
                onClick: () => FeatureUiHelpers.OpenExternalLink(_platformUi, AppState.GeminiApiKeyPortalUri));
            Grid.SetColumn(getKeyBtn, 1);
            statusRow.Children.Add(getKeyBtn);
            indented.Children.Add(statusRow);
        }

        container.Children.Add(indented);
        return container;
    }

    private Grid BuildMarker(bool isComplete, int number)
    {
        Grid grid = new()
        {
            Width = 28,
            Height = 28,
            VerticalAlignment = VerticalAlignment.Center,
        };
        grid.Children.Add(new Ellipse
        {
            Width = 28,
            Height = 28,
            Fill = SvaramDesignResources.ResolveBrush(this, isComplete ? "SvStatusSuccessWashBrush" : "SvBgRaisedBrush"),
        });

        if (isComplete)
        {
            grid.Children.Add(new SvaramIcon(
                "check",
                size: SvaramDesignResources.IconSmall,
                strokeWidth: 2.0,
                brushKey: "SvStatusSuccessInkBrush"));
        }
        else
        {
            TextBlock numText = SvaramDesignResources.CreateTextBlock(
                number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                SvaramTextRole.ControlStrong,
                this,
                "SvTextSecondaryBrush",
                tabularDigits: true);
            numText.HorizontalAlignment = HorizontalAlignment.Center;
            numText.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(numText);
        }

        return grid;
    }

    private FrameworkElement BuildStepAction(SetupStep step)
    {
        switch (step.Id)
        {
            case SetupStepID.Microphone:
                return step.IsComplete
                    ? DoneLabel("Allowed")
                    : SvaramUiControls.CreateButton("Allow", tone: SvaramButtonTone.Surface, height: 32, onClick: OnAllowMicrophoneClick);

            case SetupStepID.Accessibility:
                return step.IsComplete
                    ? DoneLabel("Ready")
                    : SvaramUiControls.CreateButton("Refresh", tone: SvaramButtonTone.Surface, height: 32, onClick: _appState.NavigateToShortcutSettings);

            case SetupStepID.Shortcut:
                Button hkBtn = SvaramUiControls.CreateButton(
                    _appState.SelectedHotkey.GetPillBadge(),
                    iconName: "chevron.down",
                    tone: SvaramButtonTone.Surface,
                    height: 32);
                MenuFlyout flyout = new();
                foreach (HotkeyOption hk in HotkeyOptionExtensions.AllCases)
                {
                    MenuFlyoutItem item = new() { Text = hk.GetDisplayName() };
                    HotkeyOption captured = hk;
                    item.Click += (_, _) => _appState.SelectedHotkey = captured;
                    flyout.Items.Add(item);
                }

                hkBtn.Flyout = flyout;
                return hkBtn;

            case SetupStepID.TryIt:
                if (step.IsComplete)
                {
                    return DoneLabel("Done");
                }

                Button tryBtn = SvaramUiControls.CreateButton(
                    "Try in Studio",
                    iconName: "mic",
                    tone: SvaramButtonTone.Capture,
                    height: 32,
                    onClick: () =>
                    {
                        _appState.SelectedTab = HubTab.Studio;
                        _appState.ToggleStudioDictation();
                    });
                tryBtn.IsEnabled = !_appState.IsRecording;
                return tryBtn;

            default:
                return DoneLabel("Ready");
        }
    }

    private TextBlock DoneLabel(string text)
    {
        TextBlock label = SvaramDesignResources.CreateTextBlock(text, SvaramTextRole.Control, this, "SvStatusSuccessInkBrush");
        label.VerticalAlignment = VerticalAlignment.Center;
        return label;
    }

    private async void OnAllowMicrophoneClick()
    {
        bool granted = await _appState.RequestMicrophonePermissionAsync().ConfigureAwait(true);
        if (!granted)
        {
            await _platformUi.OpenMicrophoneSettingsAsync().ConfigureAwait(true);
        }
    }
}
