using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;

namespace Svaram.Features;

/// <summary>Two-column Preferences screen coordinating shortcut, output modes, AI engine, Gemini key, transcript history, and appearance.</summary>
public sealed class PreferencesView : UserControl
{
    private readonly AppState _appState;
    private readonly ShortcutPreferencesCard _shortcutCard;
    private readonly PromptModesPreferencesCard _promptModesCard;
    private readonly AiEnginePreferencesCard _aiEngineCard;
    private readonly GeminiKeyPreferencesCard _geminiKeyCard;
    private readonly HistoryRetentionPreferencesCard _historyCard;
    private readonly AppearancePreferencesCard _appearanceCard;

    /// <summary>Initializes a new <see cref="PreferencesView"/> bound to <paramref name="appState"/>.</summary>
    public PreferencesView(AppState appState, IPlatformUiServices? platformUi = null)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));
        IPlatformUiServices ui = platformUi ?? NoOpPlatformUiServices.Instance;

        _shortcutCard = new ShortcutPreferencesCard(_appState, ui);
        _promptModesCard = new PromptModesPreferencesCard(_appState);
        _aiEngineCard = new AiEnginePreferencesCard(_appState, ui);
        _geminiKeyCard = new GeminiKeyPreferencesCard(_appState, ui);
        _historyCard = new HistoryRetentionPreferencesCard(_appState);
        _appearanceCard = new AppearancePreferencesCard(_appState);

        StackPanel leftColumn = new() { Spacing = SvaramDesignResources.SpaceLg };
        leftColumn.Children.Add(_shortcutCard);
        leftColumn.Children.Add(_promptModesCard);

        StackPanel rightColumn = new() { Spacing = SvaramDesignResources.SpaceLg };
        rightColumn.Children.Add(_aiEngineCard);
        rightColumn.Children.Add(_geminiKeyCard);
        rightColumn.Children.Add(_historyCard);
        rightColumn.Children.Add(_appearanceCard);

        Grid columns = new()
        {
            MaxWidth = 1180,
            Padding = new Thickness(SvaramDesignResources.SpaceXl),
            ColumnSpacing = SvaramDesignResources.SpaceLg,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
        };
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(leftColumn, 0);
        columns.Children.Add(leftColumn);
        Grid.SetColumn(rightColumn, 1);
        columns.Children.Add(rightColumn);

        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = columns,
        };

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        UpdateGeminiKeyVisibility();
        _appState.RefreshLocalEngineStatuses();
    }

    /// <summary>Detaches event handlers from <see cref="AppState"/>.</summary>
    public void Detach() => _appState.PropertyChanged -= OnAppStatePropertyChanged;

    internal void ApplyTheme(ElementTheme theme)
    {
        RequestedTheme = theme;
        _shortcutCard.RequestedTheme = theme;
        _promptModesCard.RequestedTheme = theme;
        _aiEngineCard.RequestedTheme = theme;
        _geminiKeyCard.RequestedTheme = theme;
        _historyCard.RequestedTheme = theme;
        _appearanceCard.RequestedTheme = theme;

        _shortcutCard.Rebuild();
        _promptModesCard.Rebuild();
        _aiEngineCard.Rebuild();
        _geminiKeyCard.Rebuild();
        _historyCard.Rebuild();
        _appearanceCard.Rebuild();
    }

    private void UpdateGeminiKeyVisibility() =>
        _geminiKeyCard.Visibility = _appState.TranscriptionSource == TranscriptionSource.GeminiCloud
            ? Visibility.Visible
            : Visibility.Collapsed;

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppState.SelectedHotkey):
            case nameof(AppState.IsMicrophonePermissionGranted):
            case nameof(AppState.IsHotkeyHookInstalled):
            case nameof(AppState.IsPastingReady):
            case nameof(AppState.AutoPasteIntoActiveApp):
            case nameof(AppState.RestoreClipboardAfterPaste):
            case nameof(AppState.ShowFloatingPill):
            case nameof(AppState.ShowDailyStatistics):
                _shortcutCard.Rebuild();
                break;

            case nameof(AppState.ScrollToShortcutSettingsTrigger):
                _shortcutCard.StartBringIntoView();
                break;

            case nameof(AppState.SelectedMode):
                _promptModesCard.SyncEditorToMode(_appState.SelectedMode);
                _promptModesCard.Rebuild();
                break;

            case nameof(AppState.SelectedModePresets):
            case nameof(AppState.PromptStructurePreset):
            case nameof(AppState.CustomPrompts):
            case nameof(AppState.IsPromptEditorExpanded):
            case nameof(AppState.DraftInstructionText):
            case nameof(AppState.EditingMode):
                _promptModesCard.Rebuild();
                break;

            case nameof(AppState.TranscriptionSource):
                _aiEngineCard.HandleSourceChanged(_appState.TranscriptionSource);
                UpdateGeminiKeyVisibility();
                break;

            case nameof(AppState.FormatterSource):
            case nameof(AppState.EffectiveFormatterSource):
            case nameof(AppState.SelectedLocalAsrModelId):
            case nameof(AppState.SelectedLocalLlmModelId):
            case nameof(AppState.EngineUnloadTimeout):
            case nameof(AppState.ShowAllCatalogModels):
            case nameof(AppState.CatalogModels):
            case nameof(AppState.ModelDownloadStates):
            case nameof(AppState.OllamaBaseUrl):
            case nameof(AppState.OllamaModelName):
            case nameof(AppState.OllamaAvailableModels):
            case nameof(AppState.IsApiKeySaved):
                _aiEngineCard.Rebuild();
                _geminiKeyCard.Rebuild();
                break;

            case nameof(AppState.ApiKey):
            case nameof(AppState.MaskedApiKey):
            case nameof(AppState.ApiKeyVerificationState):
            case nameof(AppState.SelectedModelId):
            case nameof(AppState.EffectiveModelId):
            case nameof(AppState.SelectableGeminiModels):
            case nameof(AppState.FetchedRemoteModels):
                _geminiKeyCard.Rebuild();
                break;

            case nameof(AppState.History):
            case nameof(AppState.HistoryRetention):
                _historyCard.Rebuild();
                break;

            case nameof(AppState.Appearance):
                _appearanceCard.Rebuild();
                break;

            case null:
                _shortcutCard.Rebuild();
                _promptModesCard.Rebuild();
                _aiEngineCard.Rebuild();
                _geminiKeyCard.Rebuild();
                UpdateGeminiKeyVisibility();
                _historyCard.Rebuild();
                _appearanceCard.Rebuild();
                break;
        }
    }
}
