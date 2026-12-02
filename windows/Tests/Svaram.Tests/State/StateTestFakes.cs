using System.Text;
using Microsoft.Extensions.Time.Testing;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;
using Svaram.State;
using Svaram.Stores;
using Svaram.SystemServices;

namespace Svaram.Tests.State;

internal sealed class StateTestHarness : IDisposable
{
    private readonly Lock _sync = new();

    public StateTestHarness(bool enableSystemMonitors = false, DateTimeOffset? initialTime = null)
    {
        Time = new FakeTimeProvider(initialTime ?? new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        RootDirectory = Path.Combine(Path.GetTempPath(), $"svaram_state_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(RootDirectory);

        Paths = new StoragePaths(RootDirectory);
        Settings = new JsonSettingsStore(Paths, Time);
        HistoryStore = new HistoryStore(Paths, Settings, Time);
        UsageStore = new UsageStore(Paths, Time);
        DictionaryStore = new DictionaryStore(Settings);
        StudioDraftStore = new StudioDraftStore(Paths, Time);
        Dispatcher = new InlineUiDispatcher();

        State = new AppState(
            settingsStore: Settings,
            historyStore: HistoryStore,
            usageStore: UsageStore,
            dictionaryStore: DictionaryStore,
            studioDraftStore: StudioDraftStore,
            composeClient: ComposeClient,
            audioCapture: AudioCapture,
            audioEncoder: AudioEncoder,
            soundCues: SoundCues,
            hotkeySource: HotkeySource,
            contextReader: ContextReader,
            textInserter: TextInserter,
            clipboard: Clipboard,
            foregroundWatcher: ForegroundWatcher,
            processInfo: ProcessInfo,
            timeProvider: Time,
            uiDispatcher: Dispatcher,
            enableSystemMonitors: enableSystemMonitors,
            logSink: entry =>
            {
                lock (_sync)
                {
                    Logs.Add(entry);
                }
            },
            exchangeRateService: ExchangeRateService);

        State.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(AppState.PillState))
            {
                lock (_sync)
                {
                    PillTransitions.Add(State.PillState);
                }
            }
        };
        State.FloatingPillVisibilityChanged += visible =>
        {
            lock (_sync)
            {
                FloatingPillVisibilityTransitions.Add(visible);
            }
        };
    }

    public FakeTimeProvider Time { get; }
    public string RootDirectory { get; }
    public StoragePaths Paths { get; }
    public JsonSettingsStore Settings { get; }
    public HistoryStore HistoryStore { get; }
    public UsageStore UsageStore { get; }
    public DictionaryStore DictionaryStore { get; }
    public StudioDraftStore StudioDraftStore { get; }
    public InlineUiDispatcher Dispatcher { get; }
    public FakeComposeClient ComposeClient { get; } = new();
    public FakeAudioCapture AudioCapture { get; } = new();
    public FakeAudioEncoder AudioEncoder { get; } = new();
    public FakeSoundCues SoundCues { get; } = new();
    public FakeHotkeySource HotkeySource { get; } = new();
    public FakeContextReader ContextReader { get; } = new();
    public FakeTextInserter TextInserter { get; } = new();
    public FakeClipboard Clipboard { get; } = new();
    public FakeForegroundWatcher ForegroundWatcher { get; } = new();
    public FakeProcessInfo ProcessInfo { get; } = new();
    public FakeExchangeRateService ExchangeRateService { get; } = new();
    public List<StateLogEvent> Logs { get; } = [];
    public List<PillIndicatorState> PillTransitions { get; } = [];
    public List<bool> FloatingPillVisibilityTransitions { get; } = [];
    public AppState State { get; }

    public static byte[] MakeSpeechWav(double seconds = 2.0, short amplitude = 9000)
    {
        int sampleCount = Math.Max(1, (int)Math.Round(AudioDefaults.TargetSampleRateHz * seconds));
        short[] samples = new short[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            samples[i] = (short)(amplitude * Math.Sin(2.0 * Math.PI * 220.0 * i / AudioDefaults.TargetSampleRateHz));
        }

        return WavCodec.BuildWav(samples);
    }

    public static byte[] MakeSilentWav(double seconds = 2.0)
    {
        int sampleCount = Math.Max(1, (int)Math.Round(AudioDefaults.TargetSampleRateHz * seconds));
        return WavCodec.BuildWav(new short[sampleCount]);
    }

    public static AudioCaptureResult MakeSpeechCapture(double seconds = 2.0, bool hasDetectedSpeech = true) =>
        new(
            WavData: MakeSpeechWav(seconds),
            Duration: seconds,
            HasDetectedSpeech: hasDetectedSpeech,
            PeakPower: -6.0f,
            AveragePower: -18.0f);

    public static AudioCaptureResult MakeSilentCapture(double seconds = 2.0) =>
        new(
            WavData: MakeSilentWav(seconds),
            Duration: seconds,
            HasDetectedSpeech: false,
            PeakPower: -160.0f,
            AveragePower: -160.0f);

    public void Dispose()
    {
        State.Dispose();
        Settings.Dispose();
        HistoryStore.Dispose();
        UsageStore.Dispose();
        StudioDraftStore.Dispose();
        try
        {
            if (Directory.Exists(RootDirectory))
            {
                Directory.Delete(RootDirectory, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup of test temp folder.
        }
    }
}

internal sealed record RecordedComposeAudioCall(
    byte[] AudioData,
    double AudioDurationSeconds,
    string MimeType,
    double? SpeechDurationSeconds,
    OutputMode Mode,
    bool SkipPolishing,
    string CustomSystemInstruction,
    ActiveAppContext? AppContext,
    IReadOnlyList<string>? DictionaryTerms,
    bool IncludeCursorContext,
    bool EnableDynamicPersona);

internal sealed record RecordedSmartTransformCall(
    string SourceText,
    ActiveAppContext? AppContext,
    IReadOnlyList<string>? DictionaryTerms,
    bool IncludeCursorContext,
    bool EnableDynamicPersona);

internal sealed record RecordedTransformCall(
    string SourceText,
    OutputMode TargetMode,
    string CustomSystemInstruction,
    ActiveAppContext? AppContext,
    IReadOnlyList<string>? DictionaryTerms,
    bool IncludeCursorContext,
    bool EnableDynamicPersona);

internal sealed class FakeComposeClient : IComposeClient
{
    private readonly Lock _sync = new();
    private int _callCounter;
    private int _smartCallCounter;
    private int _transformCallCounter;
    private int _prewarmCount;

    public int PrewarmCount => Volatile.Read(ref _prewarmCount);
    public List<RecordedComposeAudioCall> ProcessAudioCalls { get; } = [];
    public List<RecordedSmartTransformCall> SmartTransformCalls { get; } = [];
    public List<RecordedTransformCall> TransformCalls { get; } = [];

    public Func<int, RecordedComposeAudioCall, Action<string>?, CancellationToken, Task<ComposeDictationResult>>? ProcessAudioHandler { get; set; }
    public Func<int, RecordedSmartTransformCall, CancellationToken, Task<ComposeSmartTransformResult>>? SmartTransformHandler { get; set; }
    public Func<int, RecordedTransformCall, CancellationToken, Task<string>>? TransformHandler { get; set; }
    public Func<TimeSpan, CancellationToken, Task<IReadOnlyList<string>>>? VerifyConnectivityHandler { get; set; }
    public TimeSpan? LastConnectivityCheckTimeout { get; private set; }
    public int VerifyConnectivityCount { get; private set; }

    public Task PrewarmConnectionAsync(CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _prewarmCount);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> VerifyBackendConnectivityAsync(CancellationToken cancellationToken = default) =>
        VerifyBackendConnectivityAsync(TimeSpan.FromSeconds(PipelineDefaults.DefaultRequestTimeoutSeconds), cancellationToken);

    public Task<IReadOnlyList<string>> VerifyBackendConnectivityAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        LastConnectivityCheckTimeout = timeout;
        VerifyConnectivityCount++;
        cancellationToken.ThrowIfCancellationRequested();
        if (VerifyConnectivityHandler is not null)
        {
            return VerifyConnectivityHandler(timeout, cancellationToken);
        }

        return Task.FromResult<IReadOnlyList<string>>([GeminiModelInfo.DefaultModelId]);
    }

    public Task<ComposeDictationResult> ProcessAudioAsync(
        ReadOnlyMemory<byte> audioData,
        double audioDurationSeconds,
        string mimeType = "audio/wav",
        double? speechDurationSeconds = null,
        OutputMode mode = OutputMode.SmartContextual,
        bool skipPolishing = false,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        Action<string>? onStatusUpdate = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RecordedComposeAudioCall call = new(
            audioData.ToArray(),
            audioDurationSeconds,
            mimeType,
            speechDurationSeconds,
            mode,
            skipPolishing,
            customSystemInstruction,
            appContext,
            dictionaryTerms?.ToArray(),
            includeCursorContext,
            enableDynamicPersona);
        lock (_sync)
        {
            ProcessAudioCalls.Add(call);
        }

        int idx = Interlocked.Increment(ref _callCounter);
        if (ProcessAudioHandler is not null)
        {
            return ProcessAudioHandler(idx, call, onStatusUpdate, cancellationToken);
        }

        string appName = string.IsNullOrEmpty(appContext?.AppName) ? "Active App" : appContext.AppName;
        return Task.FromResult(new ComposeDictationResult(
            OriginalTranscript: "ship it",
            StructuredOutput: "Ship it.",
            ActionTag: "Chat Message",
            DisplayStatus: $"{appName} • Chat Message",
            Usage: new GeminiUsageMetadata(900, 120, 1020),
            PromptVersion: "2026-11-30.1"));
    }

    public Task<ComposeSmartTransformResult> SmartTransformTextAsync(
        string sourceText,
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RecordedSmartTransformCall call = new(
            sourceText,
            appContext,
            dictionaryTerms?.ToArray(),
            includeCursorContext,
            enableDynamicPersona);
        lock (_sync)
        {
            SmartTransformCalls.Add(call);
        }

        int idx = Interlocked.Increment(ref _smartCallCounter);
        if (SmartTransformHandler is not null)
        {
            return SmartTransformHandler(idx, call, cancellationToken);
        }

        return Task.FromResult(new ComposeSmartTransformResult(
            sourceText,
            OutputMode.SmartContextual.GetTitle(),
            OutputMode.SmartContextual.GetCompletedStatusText(),
            null,
            null));
    }

    public Task<string> TransformTextAsync(
        string sourceText,
        OutputMode targetMode,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RecordedTransformCall call = new(
            sourceText,
            targetMode,
            customSystemInstruction,
            appContext,
            dictionaryTerms?.ToArray(),
            includeCursorContext,
            enableDynamicPersona);
        lock (_sync)
        {
            TransformCalls.Add(call);
        }

        int idx = Interlocked.Increment(ref _transformCallCounter);
        if (TransformHandler is not null)
        {
            return TransformHandler(idx, call, cancellationToken);
        }

        return Task.FromResult(sourceText);
    }
}

internal sealed class FakeAudioCapture : IAudioCapture
{
    public bool IsRecording { get; set; }
    public bool HasDetectedSpeech { get; set; }
    public double RecordingDurationSeconds { get; set; }
    public IReadOnlyList<double> WaveformLevels { get; set; } = Enumerable.Repeat(AudioDefaults.InitialWaveformLevel, AudioDefaults.WaveformBarCount).ToArray();
    public MicrophonePermissionState PermissionState { get; set; } = MicrophonePermissionState.Granted;

    public int StartCount { get; private set; }
    public int StopCount { get; private set; }
    public int CancelCount { get; private set; }
    public int RequestPermissionCount { get; private set; }
    public int RefreshPermissionCount { get; private set; }

    public Func<CancellationToken, Task<MicrophonePermissionState>>? RequestPermissionHandler { get; set; }
    public Func<CancellationToken, Task>? StartHandler { get; set; }
    public Func<CancellationToken, Task<AudioCaptureResult?>>? StopHandler { get; set; }
    public AudioCaptureResult? NextStopResult { get; set; } = StateTestHarness.MakeSpeechCapture();

    public event EventHandler<IReadOnlyList<double>>? LevelsChanged;
    public event EventHandler? SilenceTimedOut;
    public event EventHandler? Interrupted;

    public void RefreshPermissionState() => RefreshPermissionCount++;

    public async Task<MicrophonePermissionState> RequestPermissionAsync(CancellationToken cancellationToken = default)
    {
        RequestPermissionCount++;
        if (RequestPermissionHandler is not null)
        {
            PermissionState = await RequestPermissionHandler(cancellationToken);
            return PermissionState;
        }

        return PermissionState;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        StartCount++;
        if (StartHandler is not null)
        {
            await StartHandler(cancellationToken);
        }

        IsRecording = true;
    }

    public async Task<AudioCaptureResult?> StopAsync(CancellationToken cancellationToken = default)
    {
        StopCount++;
        if (StopHandler is not null)
        {
            try
            {
                return await StopHandler(cancellationToken);
            }
            finally
            {
                IsRecording = false;
            }
        }

        if (!IsRecording)
        {
            return null;
        }

        IsRecording = false;
        return NextStopResult;
    }

    public void Cancel()
    {
        CancelCount++;
        IsRecording = false;
    }

    public void RaiseSilenceTimedOut() => SilenceTimedOut?.Invoke(this, EventArgs.Empty);

    public void RaiseInterrupted()
    {
        IsRecording = false;
        Interrupted?.Invoke(this, EventArgs.Empty);
    }

    public void RaiseLevelsChanged(IReadOnlyList<double> levels)
    {
        WaveformLevels = levels;
        LevelsChanged?.Invoke(this, levels);
    }
}

internal sealed class FakeAudioEncoder : IAudioEncoder
{
    public int EncodeCount { get; private set; }
    public EncodedAudio? OutputToReturn { get; set; } = new(new byte[] { 0x4F, 0x67, 0x67, 0x53, 0x00, 0x02 }, AudioDefaults.OpusOggMimeType);
    public Exception? ExceptionToThrow { get; set; }
    public Func<ReadOnlyMemory<byte>, EncodedAudio?>? EncodeHandler { get; set; }
    public int? LastEncodeThreadId { get; private set; }

    public EncodedAudio? Encode(ReadOnlyMemory<byte> wavBytes)
    {
        EncodeCount++;
        LastEncodeThreadId = Environment.CurrentManagedThreadId;
        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        if (EncodeHandler is not null)
        {
            return EncodeHandler(wavBytes);
        }

        return OutputToReturn;
    }
}

internal sealed class FakeSoundCues : ISoundCues
{
    private readonly Lock _sync = new();

    public int StartCount { get; private set; }
    public int CompletionCount { get; private set; }
    public int AbortCount { get; private set; }
    public List<string> Events { get; } = [];

    public void Start()
    {
        lock (_sync)
        {
            StartCount++;
            Events.Add("start");
        }
    }

    public void Completion()
    {
        lock (_sync)
        {
            CompletionCount++;
            Events.Add("completion");
        }
    }

    public void Abort()
    {
        lock (_sync)
        {
            AbortCount++;
            Events.Add("abort");
        }
    }
}

internal sealed class FakeHotkeySource : IHotkeySource
{
    private HotkeyStateMachine? _machine;

    public HotkeyOption SelectedHotkey
    {
        get;
        set
        {
            field = value;
            if (_machine is not null)
            {
                _machine.SelectedHotkey = value;
            }
        }
    } = HotkeyOptionExtensions.Default;

    public bool AreTriggerModifiersDown { get; set; }
    public bool IsMonitoring { get; private set; }
    public Exception? StartMonitoringException { get; set; }

    public event EventHandler? StartRequested;
    public event EventHandler? PromoteToLockedRequested;
    public event EventHandler? StopRequested;
    public event EventHandler? CancelRequested;

    public void StartMonitoring(Func<bool> isRecording, Func<bool> isSessionActive)
    {
        if (StartMonitoringException is not null)
        {
            throw StartMonitoringException;
        }

        IsMonitoring = true;
        _machine = new HotkeyStateMachine(SelectedHotkey, isRecording, isSessionActive);
    }

    public void StopMonitoring() => IsMonitoring = false;

    public HotkeyDecision SimulateKeyEvent(HotkeyKeyEvent keyEvent)
    {
        if (_machine is null)
        {
            return default;
        }

        HotkeyDecision decision = _machine.ProcessKeyEvent(keyEvent);
        DispatchSimulatedDecision(decision);
        return decision;
    }

    public HotkeyDecision SimulateDoubleTapTimeout(DateTimeOffset? timestamp = null)
    {
        if (_machine is null)
        {
            return default;
        }

        HotkeyDecision decision = _machine.ExpirePendingDoubleTap(timestamp);
        DispatchSimulatedDecision(decision);
        return decision;
    }

    public void ResetInteractionState() => _machine?.ResetInteractionState();

    private void DispatchSimulatedDecision(HotkeyDecision decision)
    {
        if (decision.Cancel)
        {
            EventArgs args = decision.CancelSilently ? HotkeyCancelEventArgs.SilentCancel : HotkeyCancelEventArgs.LoudCancel;
            CancelRequested?.Invoke(this, args);
        }

        if (decision.Stop)
        {
            StopRequested?.Invoke(this, EventArgs.Empty);
        }

        if (decision.Start)
        {
            StartRequested?.Invoke(this, EventArgs.Empty);
        }
        else if (decision.PromoteToLocked)
        {
            PromoteToLockedRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    public void RaiseStartRequested() => StartRequested?.Invoke(this, EventArgs.Empty);
    public void RaisePromoteToLockedRequested() => PromoteToLockedRequested?.Invoke(this, EventArgs.Empty);
    public void RaiseStopRequested() => StopRequested?.Invoke(this, EventArgs.Empty);
    public void RaiseCancelRequested() => CancelRequested?.Invoke(this, EventArgs.Empty);

    public void Dispose() => StopMonitoring();
}

internal sealed class FakeContextReader : IContextReader
{
    public ActiveAppContext BaselineResult { get; set; } = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
    public ActiveAppContext EnrichedResult { get; set; } = new("Notepad", "notepad.exe", "Notes / Docs", windowTitle: "notes.txt", documentName: "notes.txt", selectedText: "draft", surroundingText: "hello draft", processIdentifier: 2000);
    public Func<TimeSpan, CancellationToken, Task<ActiveAppContext>>? CaptureAsyncHandler { get; set; }

    public int CaptureBaselineCount { get; private set; }
    public int CaptureAsyncCount { get; private set; }
    public TimeSpan? LastBudget { get; private set; }

    public ActiveAppContext CaptureBaseline()
    {
        CaptureBaselineCount++;
        return BaselineResult;
    }

    public Task<ActiveAppContext> CaptureAsync(TimeSpan budget, CancellationToken cancellationToken = default)
    {
        CaptureAsyncCount++;
        LastBudget = budget;
        if (CaptureAsyncHandler is not null)
        {
            return CaptureAsyncHandler(budget, cancellationToken);
        }

        return Task.FromResult(EnrichedResult);
    }
}

internal sealed class FakeTextInserter : ITextInserter
{
    private readonly Lock _sync = new();

    public List<(string Text, ActiveAppContext TargetContext)> ExternalPastes { get; } = [];
    public List<string> OwnFieldPastes { get; } = [];
    public bool NextResult { get; set; } = true;
    public Func<ActiveAppContext, CancellationToken, Task<bool>>? SendPasteHandler { get; set; }

    public Task<bool> SendPasteInputAsync(ActiveAppContext targetContext, CancellationToken cancellationToken = default)
    {
        if (SendPasteHandler is not null)
        {
            return SendPasteHandler(targetContext, cancellationToken);
        }

        lock (_sync)
        {
            ExternalPastes.Add((string.Empty, targetContext));
        }

        return Task.FromResult(NextResult);
    }

    public Task<bool> PasteIntoOwnFieldAsync(string text, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            OwnFieldPastes.Add(text);
        }

        return Task.FromResult(NextResult);
    }
}

internal sealed class FakeClipboard : IClipboard
{
    private readonly Lock _sync = new();
    private uint _sequenceNumber = 1;

    public uint SequenceNumber
    {
        get
        {
            lock (_sync)
            {
                return _sequenceNumber;
            }
        }
        set
        {
            lock (_sync)
            {
                _sequenceNumber = value;
            }
        }
    }

    public ClipboardSnapshot? CurrentSnapshot { get; set; }
    public List<(string Text, bool ExcludeFromHistory)> WrittenTexts { get; } = [];
    public int CaptureSnapshotCount { get; private set; }
    public int RestoreCount { get; private set; }
    public Func<string, bool, CancellationToken, Task<uint>>? SetTextHandler { get; set; }

    public uint GetSequenceNumber() => SequenceNumber;

    public Task<ClipboardSnapshot?> CaptureSnapshotAsync(CancellationToken cancellationToken = default)
    {
        CaptureSnapshotCount++;
        return Task.FromResult(CurrentSnapshot);
    }

    public Task<uint> SetTextAsync(string text, bool excludeFromHistory = true, CancellationToken cancellationToken = default)
    {
        if (SetTextHandler is not null)
        {
            return SetTextHandler(text, excludeFromHistory, cancellationToken);
        }

        uint next;
        lock (_sync)
        {
            WrittenTexts.Add((text, excludeFromHistory));
            _sequenceNumber++;
            next = _sequenceNumber;
            CurrentSnapshot = new ClipboardSnapshot([new ClipboardFormatData(13, "CF_UNICODETEXT", Encoding.Unicode.GetBytes(text + "\0"))]);
        }

        return Task.FromResult(next);
    }

    public Task<bool> RestoreSnapshotAsync(ClipboardSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            RestoreCount++;
            CurrentSnapshot = snapshot;
            _sequenceNumber++;
        }

        return Task.FromResult(true);
    }
}

internal sealed class FakeForegroundWatcher : IForegroundWatcher
{
    public int OwnProcessId { get; set; } = 1000;
    public bool IsOwnAppFrontmost { get; set; }
    public bool IsOwnTextFieldFocused { get; set; }
    public ActiveAppContext LastTargetApp { get; set; } = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 2000);
    public bool ForegroundMatchesTarget { get; set; } = true;
    public bool TryRestoreResult { get; set; } = true;
    public int TryRestoreCount { get; private set; }

    public event EventHandler<ActiveAppContext>? TargetAppChanged;

    public void StartMonitoring() { }
    public void StopMonitoring() { }

    public bool IsForegroundTarget(ActiveAppContext target) => ForegroundMatchesTarget;

    public Task<bool> TryRestoreTargetFocusAsync(ActiveAppContext target, CancellationToken cancellationToken = default)
    {
        TryRestoreCount++;
        return Task.FromResult(TryRestoreResult);
    }

    public void RaiseTargetAppChanged(ActiveAppContext context)
    {
        LastTargetApp = context;
        TargetAppChanged?.Invoke(this, context);
    }

    public void Dispose() { }
}

internal sealed class FakeProcessInfo : IProcessInfo
{
    public int CurrentProcessId { get; set; } = 1000;
    public bool IsCurrentProcessElevated { get; set; }
    public HashSet<int> ElevatedProcessIds { get; } = [];

    public bool IsProcessElevated(int processId) => ElevatedProcessIds.Contains(processId);
}

internal sealed class FakeExchangeRateService : IExchangeRateService
{
    public int CallCount { get; private set; }
    public ExchangeRateResult? NextResult { get; set; } = new(87.25, "ExchangeRate-API");
    public Func<CancellationToken, Task<ExchangeRateResult?>>? FetchHandler { get; set; }

    public Task<ExchangeRateResult?> FetchUsdToInrRateAsync(CancellationToken cancellationToken = default)
    {
        CallCount++;
        cancellationToken.ThrowIfCancellationRequested();
        if (FetchHandler is not null)
        {
            return FetchHandler(cancellationToken);
        }

        return Task.FromResult(NextResult);
    }
}
