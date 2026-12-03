using System.Collections.ObjectModel;
using Svaram.AI;
using Svaram.Models;
using Svaram.Stores;

namespace Svaram.State;

public sealed partial class AppState
{
    /// <summary>Consumer title for the Gemini API key card in Preferences and Setup.</summary>
    public const string GeminiKeyTitle = "Gemini API key";

    /// <summary>Consumer subtitle explaining direct Gemini API key billing and free AI Studio keys.</summary>
    public const string GeminiKeySubtitle = "Svaram sends your audio straight to Google with your own key. Get a free key at aistudio.google.com/apikey.";

    /// <summary>Status badge displayed when a verified Gemini API key is saved.</summary>
    public const string GeminiKeyReadyStatus = "API key saved";

    /// <summary>Status text shown while Gemini API key verification is in flight.</summary>
    public const string GeminiKeyCheckingMessage = "Checking API key";

    /// <summary>Consumer title for the open-source GGUF engine option in Setup and Preferences.</summary>
    public const string OpenSourceEngineTitle = "Open Source";

    /// <summary>Consumer subtitle explaining offline open-source speech and formatting models.</summary>
    public const string OpenSourceEngineSubtitle = "Download GGUF speech and formatting models to run offline on your PC.";

    /// <summary>Portal URL where users can create a free Google Gemini API key.</summary>
    public static readonly Uri GeminiApiKeyPortalUri = new("https://aistudio.google.com/apikey");

    /// <summary>UI-bound timeout applied when verifying a user's Gemini API key.</summary>
    public static readonly TimeSpan ApiKeyVerificationTimeout = GeminiClient.DefaultConnectivityCheckTimeout;

    private const string CustomTemplatePresetId = "custom_template"; // macOS: AppState+UsageAndSettings.setInstruction

    private readonly Lock _apiKeyVerificationLock = new();
    private CancellationTokenSource? _apiKeyVerificationCts;
    private Guid? _apiKeyVerificationRunToken;

    private IReadOnlyList<string> _fetchedRemoteModels = [];
    private string _newDictionaryWord = string.Empty;
    private bool _isPillHovering;
    private bool _isModelListExpanded;
    private bool _isShortcutSettingsExpanded;
    private int _scrollToShortcutSettingsTrigger;
    private int _scrollToUsageSettingsTrigger;

    /// <summary>Gets the built-in default vocabulary terms seeded on fresh installs.</summary>
    // macOS: AppState.defaultDictionaryTerms
    public static IReadOnlyList<string> DefaultDictionaryTerms => DictionaryStore.DefaultTerms;

    /// <summary>Gets the sorted Gemini model identifiers returned by the last API key check.</summary>
    public IReadOnlyList<string> FetchedRemoteModels
    {
        get => _fetchedRemoteModels;
        private set
        {
            if (SetProperty(ref _fetchedRemoteModels, value))
            {
                OnPropertyChanged(nameof(SelectableGeminiModels));
            }
        }
    }

    /// <summary>Gets or sets the draft term text entered in the Vocabulary add input.</summary>
    public string NewDictionaryWord
    {
        get => _newDictionaryWord;
        set => SetProperty(ref _newDictionaryWord, value ?? string.Empty);
    }

    /// <summary>Gets or sets whether the pointer is currently hovering over the floating pill.</summary>
    public bool IsPillHovering
    {
        get => _isPillHovering;
        set => SetProperty(ref _isPillHovering, value);
    }

    /// <summary>Gets or sets whether the Preferences model details panel is expanded.</summary>
    public bool IsModelListExpanded
    {
        get => _isModelListExpanded;
        set => SetProperty(ref _isModelListExpanded, value);
    }

    /// <summary>Gets or sets whether shortcut details are expanded in Preferences.</summary>
    public bool IsShortcutSettingsExpanded
    {
        get => _isShortcutSettingsExpanded;
        set => SetProperty(ref _isShortcutSettingsExpanded, value);
    }

    /// <summary>Gets the monotonically incrementing trigger to scroll Preferences to the shortcut card.</summary>
    public int ScrollToShortcutSettingsTrigger
    {
        get => _scrollToShortcutSettingsTrigger;
        private set => SetProperty(ref _scrollToShortcutSettingsTrigger, value);
    }

    /// <summary>Gets the monotonically incrementing trigger to scroll Preferences to the usage card.</summary>
    public int ScrollToUsageSettingsTrigger
    {
        get => _scrollToUsageSettingsTrigger;
        private set => SetProperty(ref _scrollToUsageSettingsTrigger, value);
    }

    /// <summary>Returns whether <paramref name="text"/> contains a banned term case-insensitively.</summary>
    // macOS: AppState.isBlacklistedTerm
    public static bool IsBlacklistedTerm(string? text) =>
        DictionaryStore.IsBlacklistedTerm(text);

    /// <summary>Returns the active style preset identifier for <paramref name="mode"/>.</summary>
    // macOS: AppState+UsageAndSettings.selectedPresetId
    public string SelectedPresetId(OutputMode mode) =>
        SettingsResolver.SelectedPresetId(mode, SelectedModePresets, PromptStructurePreset);

    /// <summary>Returns the resolved style preset metadata for <paramref name="mode"/>.</summary>
    // macOS: AppState+UsageAndSettings.activePreset
    public ModeStylePreset ActivePreset(OutputMode mode) =>
        SettingsResolver.ActivePreset(mode, SelectedModePresets, PromptStructurePreset);

    /// <summary>Formats a non-redundant mode and preset display title for <paramref name="mode"/>.</summary>
    // macOS: AppState+UsageAndSettings.combinedModePresetTitle
    public string CombinedModePresetTitle(OutputMode mode, bool concise = false) =>
        ModeStylePreset.CombinedDisplayTitle(
            modeLabel: concise ? mode.GetShortLabel() : mode.GetTitle(),
            modeFullTitle: mode.GetTitle(),
            presetTitle: ActivePreset(mode).Title);

    /// <summary>Selects a preset for <paramref name="mode"/> and syncs the prompt editor draft.</summary>
    // macOS: AppState+UsageAndSettings.setPreset
    public void SetPreset(string presetId, OutputMode mode)
    {
        if (_disposed || string.IsNullOrWhiteSpace(presetId))
        {
            return;
        }

        Dictionary<string, string> updated = new(SelectedModePresets, StringComparer.Ordinal)
        {
            [mode.ToRawValue()] = presetId,
        };
        SelectedModePresets = new ReadOnlyDictionary<string, string>(updated);

        if (mode == OutputMode.StructuredPrompt
            && PromptStructurePresetExtensions.TryParseRawValue(presetId, out PromptStructurePreset structurePreset))
        {
            PromptStructurePreset = structurePreset;
        }

        EditingMode = mode;
        DraftInstructionText = Instruction(mode);
    }

    /// <summary>Saves a custom system instruction for <paramref name="mode"/> and marks it as custom when altered.</summary>
    // macOS: AppState+UsageAndSettings.setInstruction
    public void SetInstruction(string? text, OutputMode mode)
    {
        if (_disposed)
        {
            return;
        }

        string trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return;
        }

        Dictionary<string, string> updated = new(CustomPrompts, StringComparer.Ordinal)
        {
            [mode.ToRawValue()] = trimmed,
        };
        CustomPrompts = new ReadOnlyDictionary<string, string>(updated);

        IReadOnlyList<ModeStylePreset> presets = ModeStylePreset.PresetsFor(mode);
        string activePresetId = SelectedPresetId(mode);
        string? activeSystemInstruction = null;
        for (int i = 0; i < presets.Count; i++)
        {
            if (string.Equals(presets[i].Id, activePresetId, StringComparison.Ordinal))
            {
                activeSystemInstruction = presets[i].SystemInstruction;
                break;
            }
        }

        if (!string.Equals(activeSystemInstruction, trimmed, StringComparison.Ordinal))
        {
            SetPreset(CustomTemplatePresetId, mode);
        }
    }

    /// <summary>Clears any custom instruction for <paramref name="mode"/> and restores its default preset.</summary>
    // macOS: AppState+UsageAndSettings.resetInstruction
    public void ResetInstruction(OutputMode mode)
    {
        if (_disposed)
        {
            return;
        }

        string key = mode.ToRawValue();
        if (CustomPrompts.ContainsKey(key))
        {
            Dictionary<string, string> updated = new(CustomPrompts, StringComparer.Ordinal);
            updated.Remove(key);
            CustomPrompts = new ReadOnlyDictionary<string, string>(updated);
        }

        IReadOnlyList<ModeStylePreset> presets = ModeStylePreset.PresetsFor(mode);
        string defaultPresetId = presets.Count > 0 ? presets[0].Id : "default";
        SetPreset(defaultPresetId, mode);
        DraftInstructionText = Instruction(mode);
    }

    /// <summary>Validates and appends a vocabulary term to the personal dictionary.</summary>
    // macOS: AppState+UsageAndSettings.addDictionaryTerm
    public bool AddDictionaryTerm(string? raw)
    {
        if (_disposed)
        {
            return false;
        }

        string? sanitized = DictionaryStore.CanInsert(raw, DictionaryTerms);
        if (sanitized is null)
        {
            return false;
        }

        List<string> updated = new(DictionaryTerms.Count + 1);
        updated.AddRange(DictionaryTerms);
        updated.Add(sanitized);
        DictionaryTerms = updated.AsReadOnly();
        return true;
    }

    /// <summary>Removes an exact vocabulary term from the personal dictionary.</summary>
    // macOS: AppState+UsageAndSettings.removeDictionaryTerm
    public void RemoveDictionaryTerm(string? term)
    {
        if (_disposed || term is null)
        {
            return;
        }

        List<string> updated = new(DictionaryTerms.Count);
        bool removed = false;
        for (int i = 0; i < DictionaryTerms.Count; i++)
        {
            string entry = DictionaryTerms[i];
            if (string.Equals(entry, term, StringComparison.Ordinal))
            {
                removed = true;
                continue;
            }

            updated.Add(entry);
        }

        if (removed)
        {
            DictionaryTerms = updated.AsReadOnly();
        }
    }

    /// <summary>Attempts to add <see cref="NewDictionaryWord"/> and clears the input when accepted or blocked.</summary>
    // macOS: VocabularyTabView.addDictionaryWord
    public void AddDictionaryTermFromUi()
    {
        if (_disposed)
        {
            return;
        }

        string raw = NewDictionaryWord;
        if (AddDictionaryTerm(raw)
            || IsBlacklistedTerm(raw)
            || raw.Contains("gemini 3.8 flash", StringComparison.OrdinalIgnoreCase))
        {
            NewDictionaryWord = string.Empty;
        }
    }

    /// <summary>Switches to Preferences and triggers scrolling to the shortcut settings card.</summary>
    // macOS: AppState.navigateToShortcutSettings
    public void NavigateToShortcutSettings()
    {
        if (_disposed)
        {
            return;
        }

        SelectedTab = HubTab.Preferences;
        ScrollToShortcutSettingsTrigger++;
    }

    /// <summary>Switches to Preferences and triggers scrolling to the usage settings card.</summary>
    // macOS: AppState.navigateToUsageSettings
    public void NavigateToUsageSettings()
    {
        if (_disposed)
        {
            return;
        }

        SelectedTab = HubTab.Preferences;
        ScrollToUsageSettingsTrigger++;
    }

    private bool IsCurrentApiKeyVerificationToken(Guid runToken)
    {
        using (_apiKeyVerificationLock.EnterScope())
        {
            return _apiKeyVerificationRunToken == runToken;
        }
    }
}
