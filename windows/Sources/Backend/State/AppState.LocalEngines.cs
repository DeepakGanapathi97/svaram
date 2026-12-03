using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.Stores;
using Svaram.SystemServices;

namespace Svaram.State;

public sealed partial class AppState
{
    private readonly Lock _localCatalogLock = new();
    private readonly Dictionary<string, CancellationTokenSource> _activeModelDownloadCts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, LocalModelDownloadProgress> _modelDownloadStates = new(StringComparer.Ordinal);
    private readonly Lock _ollamaLock = new();
    private CancellationTokenSource? _ollamaRefreshCts;

    private string _apiKey = string.Empty;
    private bool _isApiKeySaved;
    private bool _isByokKeyOverrideExpanded;
    private ApiKeyVerificationState _apiKeyVerificationState = ApiKeyVerificationState.Idle;
    private TranscriptionSource _transcriptionSource = TranscriptionSource.GeminiCloud;
    private FormatterSource _formatterSource = FormatterSource.Gemini;
    private string _selectedLocalAsrModelId = OpenSourceModelCatalog.DefaultSpeechModelId;
    private string _selectedLocalLlmModelId = OpenSourceModelCatalog.DefaultLlmModelId;
    private EngineUnloadTimeout _engineUnloadTimeout = EngineUnloadTimeout.Minutes5;
    private bool _showAllCatalogModels;
    private string _ollamaBaseUrl = OpenSourceModelCatalog.DefaultOllamaBaseUrl;
    private string _ollamaModelName = string.Empty;
    private IReadOnlyList<string> _ollamaAvailableModels = [];
    private IReadOnlyList<LocalModelEntry> _catalogModels = [];
    private IReadOnlyDictionary<string, LocalModelDownloadProgress> _modelDownloadStatesSnapshot =
        new Dictionary<string, LocalModelDownloadProgress>(StringComparer.Ordinal);

    /// <summary>Aligns the active formatter engine cleanly with the chosen transcription source on Windows.</summary>
    // macOS: AppState.defaultFormatter
    public static FormatterSource DefaultFormatter(
        TranscriptionSource source,
        FormatterSource? preferredLocalFormatter = null) =>
        source switch
        {
            TranscriptionSource.LocalOpenSource => preferredLocalFormatter == FormatterSource.Ollama
                ? FormatterSource.Ollama
                : FormatterSource.LocalLLM,
            TranscriptionSource.GeminiCloud => FormatterSource.Gemini,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
        };

    /// <summary>Gets or sets the user's Gemini API key, removing deprecated plaintext settings keys when edited.</summary>
    public string ApiKey
    {
        get => _apiKey;
        set
        {
            string next = value ?? string.Empty;
            if (SetProperty(ref _apiKey, next))
            {
                _settingsStore.PurgeDeprecatedKeys();
                OnPropertyChanged(nameof(MaskedApiKey));
                OnPropertyChanged(nameof(IsApiKeySaved));
                OnPropertyChanged(nameof(HasReadyEngine));
            }
        }
    }

    /// <summary>Gets a masked preview of <see cref="ApiKey"/> showing only the final four characters.</summary>
    public string MaskedApiKey
    {
        get
        {
            string trimmed = _apiKey.Trim();
            if (trimmed.Length == 0)
            {
                return string.Empty;
            }

            return trimmed.Length >= 4
                ? "••••" + trimmed[^4..]
                : "••••";
        }
    }

    /// <summary>Gets whether a verified Gemini API key is saved cleanly.</summary>
    public bool IsApiKeySaved
    {
        get => _isApiKeySaved;
        private set
        {
            if (SetProperty(ref _isApiKeySaved, value))
            {
                OnPropertyChanged(nameof(HasReadyEngine));
            }
        }
    }

    /// <summary>Gets or sets whether the optional override API key section is expanded when local open source is active.</summary>
    public bool IsByokKeyOverrideExpanded
    {
        get => _isByokKeyOverrideExpanded;
        set => SetProperty(ref _isByokKeyOverrideExpanded, value);
    }

    /// <summary>Gets the latest Gemini API key verification status.</summary>
    public ApiKeyVerificationState ApiKeyVerificationState
    {
        get => _apiKeyVerificationState;
        private set => SetProperty(ref _apiKeyVerificationState, value);
    }

    /// <summary>Gets the ordered Gemini model identifiers available for dictation selection.</summary>
    // macOS: AppState.selectableGeminiModels
    public IReadOnlyList<string> SelectableGeminiModels
    {
        get
        {
            List<string> ordered = [];
            const string Preferred = GeminiModelInfo.DefaultModelId;
            string[] filteredRemote = _fetchedRemoteModels
                .Where(static m => GeminiModelInfo.SupportsAudioTranscription(m))
                .ToArray();

            if (filteredRemote.Contains(Preferred, StringComparer.Ordinal)
                || string.Equals(EffectiveModelId, Preferred, StringComparison.Ordinal))
            {
                ordered.Add(Preferred);
            }

            string active = EffectiveModelId;
            if (active.Length > 0 && !ordered.Contains(active, StringComparer.Ordinal))
            {
                ordered.Add(active);
            }

            foreach (string model in filteredRemote.OrderBy(
                         static m => GeminiModelInfo.FormatDisplayName(m),
                         StringComparer.OrdinalIgnoreCase))
            {
                if (!ordered.Contains(model, StringComparer.Ordinal))
                {
                    ordered.Add(model);
                }
            }

            if (ordered.Count == 0)
            {
                ordered.Add(Preferred);
            }

            return ordered;
        }
    }

    /// <summary>Gets or sets the active Windows speech transcription source (<see cref="TranscriptionSource.LocalOpenSource"/> or <see cref="TranscriptionSource.GeminiCloud"/>).</summary>
    public TranscriptionSource TranscriptionSource
    {
        get => _transcriptionSource;
        set
        {
            if (SetProperty(ref _transcriptionSource, value))
            {
                _settingsStore.SetTranscriptionSource(value);
                FormatterSource aligned = DefaultFormatter(value, _formatterSource);
                if (_formatterSource != aligned)
                {
                    FormatterSource = aligned;
                }

                OnPropertyChanged(nameof(EffectiveFormatterSource));
                OnPropertyChanged(nameof(NeedsGeminiKeyForSpeech));
                OnPropertyChanged(nameof(NeedsGeminiKeyForFormatting));
                OnPropertyChanged(nameof(ActiveRecordModelLabel));
                OnPropertyChanged(nameof(HasReadyEngine));
            }
        }
    }

    /// <summary>Gets or sets the active non-direct formatting source.</summary>
    public FormatterSource FormatterSource
    {
        get => _formatterSource;
        set
        {
            FormatterSource enforced = DefaultFormatter(_transcriptionSource, value);
            if (SetProperty(ref _formatterSource, enforced))
            {
                _settingsStore.SetFormatterSource(enforced);
                OnPropertyChanged(nameof(EffectiveFormatterSource));
                OnPropertyChanged(nameof(NeedsGeminiKeyForFormatting));
            }
        }
    }

    /// <summary>Gets the resolved formatter source after enforcing transcription-source compatibility.</summary>
    public FormatterSource EffectiveFormatterSource => DefaultFormatter(_transcriptionSource, _formatterSource);

    /// <summary>Gets whether the active speech source requires a Gemini API key.</summary>
    public bool NeedsGeminiKeyForSpeech => _transcriptionSource == TranscriptionSource.GeminiCloud;

    /// <summary>Gets whether non-direct formatting currently requires a Gemini API key.</summary>
    public bool NeedsGeminiKeyForFormatting =>
        SelectedMode != OutputMode.Direct && EffectiveFormatterSource == FormatterSource.Gemini;

    /// <summary>Gets or sets the selected open-source GGUF speech model identifier.</summary>
    public string SelectedLocalAsrModelId
    {
        get => _selectedLocalAsrModelId;
        set
        {
            string normalized = string.IsNullOrWhiteSpace(value)
                ? OpenSourceModelCatalog.DefaultSpeechModelId
                : value.Trim();
            if (SetProperty(ref _selectedLocalAsrModelId, normalized))
            {
                _settingsStore.SetSelectedLocalAsrModelId(normalized);
                NotifyLocalCatalogDerivedPropertiesChanged();
            }
        }
    }

    /// <summary>Gets or sets the selected open-source GGUF formatter model identifier.</summary>
    public string SelectedLocalLlmModelId
    {
        get => _selectedLocalLlmModelId;
        set
        {
            string normalized = string.IsNullOrWhiteSpace(value)
                ? OpenSourceModelCatalog.DefaultLlmModelId
                : value.Trim();
            if (SetProperty(ref _selectedLocalLlmModelId, normalized))
            {
                _settingsStore.SetSelectedLocalLlmModelId(normalized);
                OnPropertyChanged(nameof(ActiveLocalLlmEntry));
                OnPropertyChanged(nameof(ActiveLocalLlmDisplayName));
            }
        }
    }

    /// <summary>Gets or sets when idle local GGUF inference workers unload model weights from RAM.</summary>
    public EngineUnloadTimeout EngineUnloadTimeout
    {
        get => _engineUnloadTimeout;
        set
        {
            if (SetProperty(ref _engineUnloadTimeout, value))
            {
                _settingsStore.SetEngineUnloadTimeout(value);
                _ = _localEngineSupervisor.UpdateUnloadTimeoutAsync(value);
            }
        }
    }

    /// <summary>Gets or sets whether the extended open-source model catalog is displayed.</summary>
    public bool ShowAllCatalogModels
    {
        get => _showAllCatalogModels;
        set
        {
            if (SetProperty(ref _showAllCatalogModels, value))
            {
                _settingsStore.SetShowAllCatalogModels(value);
                RefreshCatalogModels();
            }
        }
    }

    /// <summary>Gets or sets the loopback Ollama server URL.</summary>
    public string OllamaBaseUrl
    {
        get => _ollamaBaseUrl;
        set
        {
            string normalized = string.IsNullOrWhiteSpace(value)
                ? OpenSourceModelCatalog.DefaultOllamaBaseUrl
                : value.Trim();
            if (SetProperty(ref _ollamaBaseUrl, normalized))
            {
                _settingsStore.SetOllamaBaseUrl(normalized);
            }
        }
    }

    /// <summary>Gets or sets the selected Ollama model name.</summary>
    public string OllamaModelName
    {
        get => _ollamaModelName;
        set
        {
            string normalized = (value ?? string.Empty).Trim();
            if (SetProperty(ref _ollamaModelName, normalized))
            {
                _settingsStore.SetOllamaModelName(normalized);
            }
        }
    }

    /// <summary>Gets the model names discovered from the local Ollama server.</summary>
    public IReadOnlyList<string> OllamaAvailableModels
    {
        get => _ollamaAvailableModels;
        private set => SetProperty(ref _ollamaAvailableModels, value);
    }

    /// <summary>Gets the catalog plus custom GGUF models annotated with disk availability.</summary>
    public IReadOnlyList<LocalModelEntry> CatalogModels
    {
        get => _catalogModels;
        private set
        {
            if (SetProperty(ref _catalogModels, value))
            {
                NotifyLocalCatalogDerivedPropertiesChanged();
            }
        }
    }

    /// <summary>Gets current download/verification states keyed by model identifier.</summary>
    public IReadOnlyDictionary<string, LocalModelDownloadProgress> ModelDownloadStates => _modelDownloadStatesSnapshot;

    /// <summary>Gets the resolved downloaded ASR model entry for the current selection or first downloaded ASR model.</summary>
    public LocalModelEntry? ActiveLocalAsrEntry => ResolvedLocalAsrEntry();

    /// <summary>Gets the resolved downloaded local LLM entry for the current selection or first downloaded LLM model.</summary>
    public LocalModelEntry? ActiveLocalLlmEntry => ResolvedLocalLlmEntry();

    /// <summary>Gets the display name of the selected local ASR model.</summary>
    public string ActiveLocalAsrDisplayName =>
        CatalogModels.FirstOrDefault(m => string.Equals(m.Id, _selectedLocalAsrModelId, StringComparison.Ordinal))?.Name
        ?? OpenSourceModelCatalog.AllCatalogEntries.FirstOrDefault(m => string.Equals(m.Id, _selectedLocalAsrModelId, StringComparison.Ordinal))?.Name
        ?? "Open Source Speech Model";

    /// <summary>Gets the display name of the selected local LLM formatter model.</summary>
    public string ActiveLocalLlmDisplayName =>
        CatalogModels.FirstOrDefault(m => string.Equals(m.Id, _selectedLocalLlmModelId, StringComparison.Ordinal))?.Name
        ?? OpenSourceModelCatalog.AllCatalogEntries.FirstOrDefault(m => string.Equals(m.Id, _selectedLocalLlmModelId, StringComparison.Ordinal))?.Name
        ?? "Open Source LLM";

    /// <summary>Gets catalog speech and VAD models.</summary>
    public IReadOnlyList<LocalModelEntry> SpeechModelsInCatalog =>
        CatalogModels.Where(static m => m.Role is LocalModelRole.Asr or LocalModelRole.Vad).ToArray();

    /// <summary>Gets catalog instruction-tuned LLM models.</summary>
    public IReadOnlyList<LocalModelEntry> LlmModelsInCatalog =>
        CatalogModels.Where(static m => m.Role == LocalModelRole.Llm).ToArray();

    /// <summary>Gets how many open-source speech models are downloaded on disk.</summary>
    public int DownloadedSpeechModelsCount =>
        CatalogModels.Count(static m => m.Role == LocalModelRole.Asr && m.IsDownloaded);

    /// <summary>Gets the label recorded in history metadata for the active speech engine.</summary>
    public string ActiveRecordModelLabel =>
        _transcriptionSource == TranscriptionSource.LocalOpenSource
            ? ActiveLocalAsrEntry?.Name ?? _selectedLocalAsrModelId
            : EffectiveModelId;

    /// <summary>Gets whether the active speech engine is ready (downloaded local GGUF + binary, or saved Gemini API key).</summary>
    public bool HasReadyEngine =>
        _transcriptionSource switch
        {
            TranscriptionSource.LocalOpenSource => _localEngineSupervisor.IsEngineBinaryAvailable && ActiveLocalAsrEntry?.IsDownloaded == true,
            TranscriptionSource.GeminiCloud => _isApiKeySaved && !string.IsNullOrWhiteSpace(_apiKey),
            _ => false,
        };

    /// <summary>Selects a transcription-capable Gemini model ID.</summary>
    public void SelectModel(string? modelId = GeminiModelInfo.TranscriptionModelId)
    {
        if (_disposed)
        {
            return;
        }

        string trimmed = (modelId ?? string.Empty).Trim();
        SelectedModelId = GeminiModelInfo.SupportsAudioTranscription(trimmed)
            ? trimmed
            : GeminiModelInfo.TranscriptionModelId;
    }

    /// <summary>Reads clipboard text into <see cref="ApiKey"/> in the background and clears prior invalid verification error state.</summary>
    public void PasteApiKeyFromClipboard() =>
        _ = PasteApiKeyFromClipboardAsync(CancellationToken.None);

    /// <summary>Reads clipboard text into <see cref="ApiKey"/> asynchronously and clears prior invalid verification error state.</summary>
    public async Task PasteApiKeyFromClipboardAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return;
        }

        using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
        ClipboardSnapshot? snapshot;
        try
        {
            snapshot = await _clipboard.CaptureSnapshotAsync(linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return;
        }

        string trimmed = (snapshot?.TryExtractText() ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return;
        }

        await _uiDispatcher.InvokeAsync(() =>
        {
            if (_disposed)
            {
                return;
            }

            ApiKey = trimmed;
            if (ApiKeyVerificationState.IsInvalid)
            {
                ApiKeyVerificationState = ApiKeyVerificationState.Idle;
            }
        }, CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Verifies <see cref="ApiKey"/> against Google Gemini in the background and saves it in Credential Manager.</summary>
    public void VerifyAndSaveApiKey() =>
        _ = VerifyAndSaveApiKeyInternalAsync(observeCallerCancellation: false, CancellationToken.None);

    /// <summary>Verifies <see cref="ApiKey"/> against Google Gemini asynchronously and persists valid keys in secure storage.</summary>
    public Task VerifyAndSaveApiKeyAsync(CancellationToken cancellationToken = default) =>
        VerifyAndSaveApiKeyInternalAsync(observeCallerCancellation: true, cancellationToken);

    /// <summary>Clears the stored Gemini API key from memory and secure storage.</summary>
    public void ReplaceApiKey()
    {
        if (_disposed)
        {
            return;
        }

        CancelAndDispose(ref _apiKeyVerificationCts);
        ApiKey = string.Empty;
        _secretStore.DeleteApiKey();
        IsApiKeySaved = false;
        FetchedRemoteModels = [];
        ApiKeyVerificationState = ApiKeyVerificationState.Idle;
    }

    /// <summary>Reloads local GGUF catalog state and checks bundled helper availability.</summary>
    public void RefreshLocalEngineStatuses()
    {
        if (_disposed)
        {
            return;
        }

        RefreshCatalogModels();
    }

    /// <summary>Reloads curated/all catalog entries from <see cref="ILocalModelStore"/>.</summary>
    public void RefreshCatalogModels()
    {
        if (_disposed)
        {
            return;
        }

        CatalogModels = _localModelStore.LoadEntries(_showAllCatalogModels);
    }

    /// <summary>Starts downloading and verifying a catalog GGUF model asynchronously.</summary>
    public void StartModelDownload(LocalModelEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (_disposed)
        {
            return;
        }

        _ = StartModelDownloadAsync(entry, CancellationToken.None);
    }

    /// <summary>Downloads and verifies a catalog GGUF model asynchronously.</summary>
    public async Task StartModelDownloadAsync(LocalModelEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (_disposed)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        CancellationTokenSource runCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
        CancellationTokenSource? previousCts;
        lock (_localCatalogLock)
        {
            _activeModelDownloadCts.TryGetValue(entry.Id, out previousCts);
            _activeModelDownloadCts[entry.Id] = runCts;
        }

        CancelAndDispose(ref previousCts);
        SetModelDownloadState(entry.Id, LocalModelDownloadProgress.Downloading(0.0, 0L, entry.SizeBytes));

        try
        {
            _ = await _localModelStore.DownloadModelAsync(
                entry,
                progress => _uiDispatcher.Enqueue(() =>
                {
                    if (!_disposed && IsCurrentDownloadCts(entry.Id, runCts))
                    {
                        SetModelDownloadState(entry.Id, progress);
                    }
                }),
                runCts.Token).ConfigureAwait(false);

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (_disposed || !IsCurrentDownloadCts(entry.Id, runCts))
                {
                    return;
                }

                SetModelDownloadState(entry.Id, LocalModelDownloadProgress.Idle);
                RefreshCatalogModels();
                if (entry.Role == LocalModelRole.Asr
                    && !CatalogModels.Any(m => string.Equals(m.Id, _selectedLocalAsrModelId, StringComparison.Ordinal) && m.IsDownloaded))
                {
                    SelectedLocalAsrModelId = entry.Id;
                }
                else if (entry.Role == LocalModelRole.Llm
                    && !CatalogModels.Any(m => string.Equals(m.Id, _selectedLocalLlmModelId, StringComparison.Ordinal) && m.IsDownloaded))
                {
                    SelectedLocalLlmModelId = entry.Id;
                }
            }, CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (runCts.IsCancellationRequested || _disposeCts.IsCancellationRequested)
        {
            await _uiDispatcher.InvokeAsync(() =>
            {
                if (!_disposed && IsCurrentDownloadCts(entry.Id, runCts))
                {
                    SetModelDownloadState(entry.Id, LocalModelDownloadProgress.Idle);
                }
            }, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await _uiDispatcher.InvokeAsync(() =>
            {
                if (!_disposed && IsCurrentDownloadCts(entry.Id, runCts))
                {
                    SetModelDownloadState(entry.Id, LocalModelDownloadProgress.Failed(ex.Message));
                }
            }, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            lock (_localCatalogLock)
            {
                if (_activeModelDownloadCts.TryGetValue(entry.Id, out CancellationTokenSource? current)
                    && ReferenceEquals(current, runCts))
                {
                    _activeModelDownloadCts.Remove(entry.Id);
                }
            }

            runCts.Dispose();
        }
    }

    /// <summary>Cancels an active catalog model download and clears transient progress.</summary>
    public void CancelModelDownload(string modelId)
    {
        if (_disposed || string.IsNullOrWhiteSpace(modelId))
        {
            return;
        }

        CancellationTokenSource? cts;
        lock (_localCatalogLock)
        {
            _activeModelDownloadCts.Remove(modelId, out cts);
        }

        CancelAndDispose(ref cts);
        SetModelDownloadState(modelId, LocalModelDownloadProgress.Idle);
    }

    /// <summary>Deletes a downloaded or custom GGUF model from disk and refreshes catalog state.</summary>
    public void DeleteDownloadedModel(LocalModelEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (_disposed)
        {
            return;
        }

        _localModelStore.DeleteModel(entry);
        RefreshCatalogModels();
    }

    /// <summary>Validates and imports a user-selected <c>.gguf</c> file into Svaram's local model store.</summary>
    public LocalModelEntry? ImportCustomGguf(string filePath, LocalModelRole role)
    {
        if (_disposed)
        {
            return null;
        }

        try
        {
            LocalModelEntry imported = _localModelStore.ImportCustomModel(filePath, role);
            RefreshCatalogModels();
            if (role == LocalModelRole.Asr)
            {
                SelectedLocalAsrModelId = imported.Id;
            }
            else if (role == LocalModelRole.Llm)
            {
                SelectedLocalLlmModelId = imported.Id;
            }

            return imported;
        }
        catch (Exception ex)
        {
            PillState = PillIndicatorState.Error(ex.Message);
            SchedulePillReset(TimeSpan.FromSeconds(NonRetryableErrorPillResetSeconds));
            return null;
        }
    }

    /// <summary>Queries the configured loopback Ollama server for installed models.</summary>
    public void RefreshOllamaModels() =>
        _ = RefreshOllamaModelsAsync(CancellationToken.None);

    /// <summary>Queries the configured loopback Ollama server for installed models asynchronously.</summary>
    public async Task RefreshOllamaModelsAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        CancellationTokenSource runCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
        CancellationTokenSource? previous;
        using (_ollamaLock.EnterScope())
        {
            previous = _ollamaRefreshCts;
            _ollamaRefreshCts = runCts;
        }

        CancelAndDispose(ref previous);

        try
        {
            IReadOnlyList<string> models = await _ollamaFormatter
                .ListModelsAsync(_ollamaBaseUrl, runCts.Token)
                .ConfigureAwait(false);

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (_disposed || runCts.IsCancellationRequested)
                {
                    return;
                }

                OllamaAvailableModels = models;
                if (string.IsNullOrWhiteSpace(_ollamaModelName) && models.Count > 0)
                {
                    OllamaModelName = models[0];
                }
            }, CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            await _uiDispatcher.InvokeAsync(() =>
            {
                if (_disposed || runCts.IsCancellationRequested)
                {
                    return;
                }

                OllamaAvailableModels = [];
                PillState = PillIndicatorState.Error(ex.Message);
                SchedulePillReset(TimeSpan.FromSeconds(NonRetryableErrorPillResetSeconds));
            }, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            using (_ollamaLock.EnterScope())
            {
                if (ReferenceEquals(_ollamaRefreshCts, runCts))
                {
                    _ollamaRefreshCts = null;
                }
            }

            runCts.Dispose();
        }
    }

    internal LocalModelEntry? ResolvedLocalAsrEntry(string? modelIdOverride = null)
    {
        string targetId = string.IsNullOrWhiteSpace(modelIdOverride) ? _selectedLocalAsrModelId : modelIdOverride;
        return CatalogModels.FirstOrDefault(m =>
                string.Equals(m.Id, targetId, StringComparison.Ordinal) && m.Role == LocalModelRole.Asr && m.IsDownloaded)
            ?? CatalogModels.FirstOrDefault(static m => m.Role == LocalModelRole.Asr && m.IsDownloaded);
    }

    internal LocalModelEntry? ResolvedLocalLlmEntry() =>
        CatalogModels.FirstOrDefault(m =>
            string.Equals(m.Id, _selectedLocalLlmModelId, StringComparison.Ordinal) && m.Role == LocalModelRole.Llm && m.IsDownloaded)
        ?? CatalogModels.FirstOrDefault(static m => m.Role == LocalModelRole.Llm && m.IsDownloaded);

    internal async Task<string> TranscribeAudioOnlyAsync(
        byte[] wavSnapshot,
        EncodedAudio preparedAudio,
        double wavDuration,
        TranscriptionSource source,
        string localModelId,
        string apiKey,
        string geminiModelId,
        IReadOnlyList<string> dictionaryTerms,
        Action<string> onStatusUpdate,
        CancellationToken cancellationToken)
    {
        if (source == TranscriptionSource.LocalOpenSource)
        {
            LocalModelEntry asrEntry = ResolvedLocalAsrEntry(localModelId)
                ?? throw LocalEngineException.ModelNotDownloaded(ActiveLocalAsrDisplayName);
            string asrPath = asrEntry.LocalPath ?? throw LocalEngineException.ModelNotDownloaded(ActiveLocalAsrDisplayName);
            string? vadPath = _localModelStore.GetDownloadedPath(OpenSourceModelCatalog.SileroVadId);
            string? langHint = asrEntry.Languages.Count == 1 && string.Equals(asrEntry.Languages[0], "en", StringComparison.Ordinal)
                ? "en"
                : OpenSourceModelCatalog.DefaultLocalSpeechLanguage;

            onStatusUpdate("Transcribing locally");
            LocalAudioSpeechResult localResult = await _localEngineSupervisor.TranscribeAudioAsync(
                wavData: wavSnapshot,
                modelPath: asrPath,
                vadModelPath: vadPath,
                language: langHint,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            return localResult.Transcript;
        }

        string trimmedKey = (apiKey ?? string.Empty).Trim();
        if (trimmedKey.Length == 0)
        {
            throw GeminiServiceException.MissingApiKey();
        }

        GeminiDictationResult cloudResult = await _geminiClient.ProcessAudioAsync(
            audioData: preparedAudio.Bytes,
            audioDurationSeconds: wavDuration,
            mimeType: preparedAudio.MimeType,
            apiKey: trimmedKey,
            modelId: geminiModelId,
            mode: OutputMode.Direct,
            skipPolishing: true,
            customSystemInstruction: string.Empty,
            appContext: NormalizeContextForCompose(ActiveAppContext.Empty),
            dictionaryTerms: dictionaryTerms,
            includeCursorContext: true,
            enableDynamicPersona: true,
            onStatusUpdate: onStatusUpdate,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return cloudResult.OriginalTranscript;
    }

    internal async Task<(string FormattedText, string ActionTag, GeminiUsageMetadata? Usage)> FormatTextUsingSourceAsync(
        string sourceText,
        FormatterSource formatter,
        OutputMode mode,
        string customSystemInstruction,
        ActiveAppContext appContext,
        IReadOnlyList<string> dictionaryTerms,
        string? apiKeyOverride = null,
        string? geminiModelIdOverride = null,
        CancellationToken cancellationToken = default)
    {
        string trimmed = (sourceText ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return (string.Empty, mode.GetTitle(), null);
        }

        if (mode == OutputMode.Direct)
        {
            return (trimmed, OutputMode.Direct.GetTitle(), null);
        }

        switch (formatter)
        {
            case FormatterSource.LocalLLM:
                if (!_localEngineSupervisor.IsLocalLlmExecutableAvailable
                    || ResolvedLocalLlmEntry() is not { LocalPath: { } llmPath })
                {
                    return (trimmed, mode.GetTitle(), null);
                }

                (string localFormatted, string localTag) = await _localEngineSupervisor.FormatWithLocalLlmAsync(
                    sourceText: trimmed,
                    modelPath: llmPath,
                    targetMode: mode,
                    customSystemInstruction: customSystemInstruction,
                    appContext: appContext,
                    dictionaryTerms: dictionaryTerms,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
                return (localFormatted, localTag, null);

            case FormatterSource.Ollama:
                (string ollamaFormatted, string ollamaTag) = await _ollamaFormatter.FormatTextAsync(
                    sourceText: trimmed,
                    baseUrl: _ollamaBaseUrl,
                    modelName: _ollamaModelName,
                    targetMode: mode,
                    customSystemInstruction: customSystemInstruction,
                    appContext: appContext,
                    dictionaryTerms: dictionaryTerms,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
                return (ollamaFormatted, ollamaTag, null);

            case FormatterSource.Gemini:
            {
                string resolvedKey = (apiKeyOverride ?? _apiKey).Trim();
                if (resolvedKey.Length == 0)
                {
                    throw GeminiServiceException.MissingApiKey();
                }

                string resolvedModel = string.IsNullOrWhiteSpace(geminiModelIdOverride) ? EffectiveModelId : geminiModelIdOverride;
                ActiveAppContext composeContext = NormalizeContextForCompose(appContext);

                if (mode == OutputMode.SmartContextual)
                {
                    GeminiSmartTransformResult smartResult = await _geminiClient.SmartTransformTextAsync(
                        sourceText: trimmed,
                        apiKey: resolvedKey,
                        modelId: resolvedModel,
                        appContext: composeContext,
                        dictionaryTerms: dictionaryTerms,
                        includeCursorContext: true,
                        enableDynamicPersona: true,
                        cancellationToken: cancellationToken).ConfigureAwait(false);
                    string tag = string.IsNullOrEmpty(smartResult.ActionTag) ? mode.GetTitle() : smartResult.ActionTag;
                    return (smartResult.TransformedText, tag, smartResult.Usage);
                }

                string transformed = await _geminiClient.TransformTextAsync(
                    sourceText: trimmed,
                    targetMode: mode,
                    apiKey: resolvedKey,
                    modelId: resolvedModel,
                    customSystemInstruction: customSystemInstruction,
                    appContext: composeContext,
                    dictionaryTerms: dictionaryTerms,
                    includeCursorContext: true,
                    enableDynamicPersona: true,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
                return (transformed, mode.GetTitle(), null);
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(formatter), formatter, null);
        }
    }

    internal async Task<(SinglePassResult Result, GeminiUsageMetadata? Usage)> ProcessDictationPipelineAsync(
        byte[] wavSnapshot,
        EncodedAudio preparedAudio,
        double wavDuration,
        double? speechDurationSeconds,
        TranscriptionSource transcriptionSource,
        FormatterSource formatterSource,
        string localAsrModelId,
        string apiKey,
        string geminiModelId,
        OutputMode mode,
        string customInstruction,
        ActiveAppContext appContext,
        IReadOnlyList<string> dictionaryTerms,
        Action<string> onStatusUpdate,
        CancellationToken cancellationToken)
    {
        ActiveAppContext composeContext = NormalizeContextForCompose(appContext);
        if (transcriptionSource == TranscriptionSource.GeminiCloud
            && (mode == OutputMode.Direct || formatterSource == FormatterSource.Gemini))
        {
            string trimmedKey = (apiKey ?? string.Empty).Trim();
            if (trimmedKey.Length == 0)
            {
                throw GeminiServiceException.MissingApiKey();
            }

            GeminiDictationResult directResult = await _geminiClient.ProcessAudioAsync(
                audioData: preparedAudio.Bytes,
                audioDurationSeconds: wavDuration,
                mimeType: preparedAudio.MimeType,
                apiKey: trimmedKey,
                modelId: geminiModelId,
                mode: mode,
                skipPolishing: mode == OutputMode.Direct,
                customSystemInstruction: customInstruction,
                appContext: composeContext,
                dictionaryTerms: dictionaryTerms,
                includeCursorContext: true,
                enableDynamicPersona: true,
                onStatusUpdate: onStatusUpdate,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            return (
                new SinglePassResult(
                    originalTranscript: directResult.OriginalTranscript,
                    structuredOutput: directResult.StructuredOutput,
                    actionTag: directResult.ActionTag,
                    displayStatus: directResult.DisplayStatus),
                directResult.Usage);
        }

        if (mode != OutputMode.Direct
            && formatterSource == FormatterSource.Gemini
            && string.IsNullOrWhiteSpace(apiKey))
        {
            throw GeminiServiceException.MissingApiKey();
        }

        string rawSpeech = await TranscribeAudioOnlyAsync(
            wavSnapshot: wavSnapshot,
            preparedAudio: preparedAudio,
            wavDuration: wavDuration,
            source: transcriptionSource,
            localModelId: localAsrModelId,
            apiKey: apiKey,
            geminiModelId: geminiModelId,
            dictionaryTerms: dictionaryTerms,
            onStatusUpdate: onStatusUpdate,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        string cleanedSpeech = DeterministicTextCleaner.Clean(rawSpeech, dictionaryTerms).Trim();
        if (cleanedSpeech.Length == 0)
        {
            return (
                new SinglePassResult(
                    originalTranscript: string.Empty,
                    structuredOutput: string.Empty,
                    actionTag: mode.GetTitle(),
                    displayStatus: mode.GetCompletedStatusText()),
                null);
        }

        if (mode == OutputMode.Direct)
        {
            return (
                new SinglePassResult(
                    originalTranscript: cleanedSpeech,
                    structuredOutput: cleanedSpeech,
                    actionTag: OutputMode.Direct.GetTitle(),
                    displayStatus: OutputMode.Direct.GetCompletedStatusText()),
                null);
        }

        string appLabel = string.IsNullOrWhiteSpace(appContext.AppName) ? "Active App" : appContext.AppName;
        onStatusUpdate(mode == OutputMode.SmartContextual ? $"Formatting for {appLabel}" : mode.GetProcessingStatusText());

        (string formattedText, string actionTag, GeminiUsageMetadata? usage) = await FormatTextUsingSourceAsync(
            sourceText: cleanedSpeech,
            formatter: formatterSource,
            mode: mode,
            customSystemInstruction: customInstruction,
            appContext: appContext,
            dictionaryTerms: dictionaryTerms,
            apiKeyOverride: apiKey,
            geminiModelIdOverride: geminiModelId,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        return (
            new SinglePassResult(
                originalTranscript: cleanedSpeech,
                structuredOutput: formattedText,
                actionTag: actionTag,
                displayStatus: mode.GetCompletedStatusText()),
            usage);
    }

    private async Task VerifyAndSaveApiKeyInternalAsync(bool observeCallerCancellation, CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        string trimmed = ApiKey.Trim();
        ApiKey = trimmed;

        if (trimmed.Length == 0)
        {
            CancelAndDispose(ref _apiKeyVerificationCts);
            _secretStore.DeleteApiKey();
            IsApiKeySaved = false;
            FetchedRemoteModels = [];
            ApiKeyVerificationState = ApiKeyVerificationState.Invalid(GeminiServiceException.MissingApiKey().ConsumerMessage);
            return;
        }

        Guid runToken = Guid.NewGuid();
        CancellationTokenSource runCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
        CancellationTokenSource? previousCts;

        using (_apiKeyVerificationLock.EnterScope())
        {
            if (_disposed)
            {
                runCts.Dispose();
                return;
            }

            previousCts = _apiKeyVerificationCts;
            _apiKeyVerificationCts = runCts;
            _apiKeyVerificationRunToken = runToken;
        }

        CancelAndDispose(ref previousCts);
        IsApiKeySaved = false;
        ApiKeyVerificationState = ApiKeyVerificationState.Verifying;
        DateTimeOffset startClock = _timeProvider.GetUtcNow();

        try
        {
            IReadOnlyList<string> models = await _geminiClient
                .VerifyApiKeyAsync(trimmed, ApiKeyVerificationTimeout, runCts.Token)
                .ConfigureAwait(false);

            if (runCts.IsCancellationRequested || !IsCurrentApiKeyVerificationToken(runToken))
            {
                if (observeCallerCancellation && cancellationToken.IsCancellationRequested)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                return;
            }

            string[] sortedModels = models
                .OrderBy(static m => m, StringComparer.Ordinal)
                .ToArray();

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (_disposed
                    || runCts.IsCancellationRequested
                    || !IsCurrentApiKeyVerificationToken(runToken)
                    || !string.Equals(ApiKey.Trim(), trimmed, StringComparison.Ordinal))
                {
                    return;
                }

                _ = _secretStore.SaveApiKey(trimmed);
                FetchedRemoteModels = sortedModels;
                ApiKeyVerificationState = ApiKeyVerificationState.Valid(sortedModels.Length);
                IsApiKeySaved = true;
            }, CancellationToken.None).ConfigureAwait(false);

            EmitLog("api_key_verified", durationMs: ElapsedMs(startClock), statusCode: 200);
        }
        catch (OperationCanceledException) when (observeCallerCancellation && cancellationToken.IsCancellationRequested)
        {
            await _uiDispatcher.InvokeAsync(() =>
            {
                if (!_disposed && IsCurrentApiKeyVerificationToken(runToken))
                {
                    ApiKeyVerificationState = ApiKeyVerificationState.Idle;
                }
            }, CancellationToken.None).ConfigureAwait(false);

            throw;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (runCts.IsCancellationRequested || _disposeCts.IsCancellationRequested || !IsCurrentApiKeyVerificationToken(runToken))
            {
                return;
            }

            int? statusCode = (ex as GeminiServiceException)?.HttpStatusCode;
            EmitLog("api_key_verification_failed", durationMs: ElapsedMs(startClock), statusCode: statusCode);

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (_disposed
                    || runCts.IsCancellationRequested
                    || !IsCurrentApiKeyVerificationToken(runToken)
                    || !string.Equals(ApiKey.Trim(), trimmed, StringComparison.Ordinal))
                {
                    return;
                }

                _secretStore.DeleteApiKey();
                IsApiKeySaved = false;
                FetchedRemoteModels = [];
                ApiKeyVerificationState = ApiKeyVerificationState.Invalid(ex.Message);
            }, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            using (_apiKeyVerificationLock.EnterScope())
            {
                if (ReferenceEquals(_apiKeyVerificationCts, runCts))
                {
                    _apiKeyVerificationCts = null;
                }

                if (_apiKeyVerificationRunToken == runToken)
                {
                    _apiKeyVerificationRunToken = null;
                }
            }

            runCts.Dispose();
        }
    }

    private bool IsCurrentDownloadCts(string modelId, CancellationTokenSource runCts)
    {
        lock (_localCatalogLock)
        {
            return _activeModelDownloadCts.TryGetValue(modelId, out CancellationTokenSource? current)
                && ReferenceEquals(current, runCts);
        }
    }

    private void SetModelDownloadState(string modelId, LocalModelDownloadProgress progress)
    {
        lock (_localCatalogLock)
        {
            _modelDownloadStates[modelId] = progress;
            _modelDownloadStatesSnapshot = new Dictionary<string, LocalModelDownloadProgress>(
                _modelDownloadStates,
                StringComparer.Ordinal);
        }

        OnPropertyChanged(nameof(ModelDownloadStates));
    }

    private void NotifyLocalCatalogDerivedPropertiesChanged()
    {
        OnPropertyChanged(nameof(SpeechModelsInCatalog));
        OnPropertyChanged(nameof(LlmModelsInCatalog));
        OnPropertyChanged(nameof(DownloadedSpeechModelsCount));
        OnPropertyChanged(nameof(ActiveLocalAsrEntry));
        OnPropertyChanged(nameof(ActiveLocalLlmEntry));
        OnPropertyChanged(nameof(ActiveLocalAsrDisplayName));
        OnPropertyChanged(nameof(ActiveLocalLlmDisplayName));
        OnPropertyChanged(nameof(ActiveRecordModelLabel));
        OnPropertyChanged(nameof(HasReadyEngine));
    }

    private void DisposeLocalEngineResourcesOnDispose()
    {
        List<CancellationTokenSource> downloads = [];
        lock (_localCatalogLock)
        {
            downloads.AddRange(_activeModelDownloadCts.Values);
            _activeModelDownloadCts.Clear();
        }

        foreach (CancellationTokenSource downloadCts in downloads)
        {
            CancellationTokenSource? c = downloadCts;
            CancelAndDispose(ref c);
        }

        CancelAndDispose(ref _ollamaRefreshCts);
    }

    private sealed class NoOpLocalModelStore : ILocalModelStore
    {
        public string ModelsDirectory => string.Empty;

        public IReadOnlyList<LocalModelEntry> LoadEntries(bool showAll) =>
            OpenSourceModelCatalog.DefaultCatalog(showAll);

        public string GetLocalFilePath(LocalModelEntry entry) => string.Empty;

        public string? GetDownloadedPath(string modelId) => null;

        public LocalModelEntry ImportCustomModel(string sourceFilePath, LocalModelRole role) =>
            throw LocalModelStoreException.UnsupportedSourceFile();

        public void DeleteModel(LocalModelEntry entry)
        {
        }

        public Task<string> DownloadModelAsync(
            LocalModelEntry entry,
            Action<LocalModelDownloadProgress> onProgress,
            CancellationToken cancellationToken = default) =>
            Task.FromException<string>(LocalModelStoreException.MissingDownloadUrl(entry.Name));
    }

    private sealed class NoOpLocalEngineSupervisor : ILocalEngineSupervisor
    {
        public bool IsEngineBinaryAvailable => false;

        public bool IsLocalLlmExecutableAvailable => false;

        public Task<LocalAudioSpeechResult> TranscribeAudioAsync(
            ReadOnlyMemory<byte> wavData,
            string modelPath,
            string? vadModelPath = null,
            string? language = null,
            CancellationToken cancellationToken = default) =>
            Task.FromException<LocalAudioSpeechResult>(LocalEngineException.HelperBinaryMissing("svaram-engine.exe"));

        public Task<(string FormattedText, string ActionTag)> FormatWithLocalLlmAsync(
            string sourceText,
            string modelPath,
            OutputMode targetMode,
            string customSystemInstruction = "",
            ActiveAppContext? appContext = null,
            IReadOnlyList<string>? dictionaryTerms = null,
            CancellationToken cancellationToken = default) =>
            Task.FromException<(string, string)>(LocalEngineException.HelperBinaryMissing("llama-completion.exe"));

        public Task UpdateUnloadTimeoutAsync(EngineUnloadTimeout timeout) => Task.CompletedTask;

        public Task UnloadImmediatelyAsync() => Task.CompletedTask;
    }

    private sealed class NoOpOllamaFormatterService : IOllamaFormatterService
    {
        public Task<IReadOnlyList<string>> ListModelsAsync(string baseUrl, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);

        public Task<(string FormattedText, string ActionTag)> FormatTextAsync(
            string sourceText,
            string baseUrl,
            string modelName,
            OutputMode targetMode,
            string customSystemInstruction = "",
            ActiveAppContext? appContext = null,
            IReadOnlyList<string>? dictionaryTerms = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult((sourceText, targetMode.GetTitle()));
    }
}
