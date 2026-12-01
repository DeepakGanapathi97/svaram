using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Streams dictation and text transform requests through Svaram Cloud with hedging, retry, and connection pooling.</summary>
// macOS: GeminiService
public sealed partial class ComposeClient : IDisposable
{
    /// <summary>Default Svaram Cloud host base URI for Windows compose and proxy requests.</summary>
    public static Uri DefaultBaseUri { get; } = new("https://svaram-admin-console.vercel.app");

    /// <summary>HTTP header name used to authenticate Svaram builds with the hosted proxy.</summary>
    // macOS: GeminiService.clientKeyHeader
    public const string ClientKeyHeaderName = "X-Svaram-Client-Key";

    /// <summary>HTTP response header carrying the active server prompt template version.</summary>
    public const string PromptVersionHeaderName = "X-Svaram-Prompt-Version";

    // backend: usage-meter.ts MAX_CLIP_SECONDS
    private const double MaxMeteredClipSeconds = 1800.0;

    private readonly IClientKeyProvider _clientKeyProvider;
    private readonly HedgePolicy _hedgePolicy;
    private readonly TimeProvider _timeProvider;
    private readonly Func<HttpMessageHandler>? _freshHandlerFactory;
    private readonly Action<ComposeLogEvent>? _logSink;
    private readonly string _userAgent;
    private readonly string _clientVersion;
    private readonly Uri _composeUri;
    private readonly Uri _prewarmUri;
    private readonly Uri _modelsUri;
    private readonly Lock _poolLock = new();

    private HandlerPool _primaryPool;
    private HandlerPool? _backupPool;
    private bool _backupInUse;
    private bool _disposed;

    /// <summary>Initializes a production <see cref="ComposeClient"/> with dual <see cref="SocketsHttpHandler"/> pools.</summary>
    public ComposeClient(
        IClientKeyProvider? clientKeyProvider = null,
        Uri? baseUri = null,
        HedgePolicy? hedgePolicy = null,
        TimeProvider? timeProvider = null,
        Action<ComposeLogEvent>? logSink = null)
    {
        _clientKeyProvider = clientKeyProvider ?? new AssemblyClientKeyProvider();
        _hedgePolicy = hedgePolicy ?? HedgePolicy.Default;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _freshHandlerFactory = HttpClientFactory.CreateDefaultSocketsHandler;
        _logSink = logSink;

        BaseUri = NormalizeBaseUri(baseUri);
        (_composeUri, _prewarmUri, _modelsUri) = BuildEndpointUris(BaseUri);

        _clientVersion = ResolveClientVersion();
        _userAgent = FormatUserAgent(versionAssembly: null, architecture: null);

        _primaryPool = new HandlerPool(HttpClientFactory.CreateDefaultSocketsHandler(), ownsHandler: true);
        _backupPool = new HandlerPool(HttpClientFactory.CreateDefaultSocketsHandler(), ownsHandler: true);
    }

    /// <summary>Initializes a <see cref="ComposeClient"/> with injected handlers for isolated testing.</summary>
    public ComposeClient(
        HttpMessageHandler primaryHandler,
        HttpMessageHandler? backupHandler = null,
        Func<HttpMessageHandler>? freshHandlerFactory = null,
        IClientKeyProvider? clientKeyProvider = null,
        Uri? baseUri = null,
        HedgePolicy? hedgePolicy = null,
        TimeProvider? timeProvider = null,
        Action<ComposeLogEvent>? logSink = null)
    {
        ArgumentNullException.ThrowIfNull(primaryHandler);

        _clientKeyProvider = clientKeyProvider ?? new AssemblyClientKeyProvider();
        _hedgePolicy = hedgePolicy ?? HedgePolicy.Default;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _freshHandlerFactory = freshHandlerFactory;
        _logSink = logSink;

        BaseUri = NormalizeBaseUri(baseUri);
        (_composeUri, _prewarmUri, _modelsUri) = BuildEndpointUris(BaseUri);

        _clientVersion = ResolveClientVersion();
        _userAgent = FormatUserAgent(versionAssembly: null, architecture: null);

        _primaryPool = new HandlerPool(primaryHandler, ownsHandler: false);
        _backupPool = backupHandler is not null ? new HandlerPool(backupHandler, ownsHandler: false) : null;
    }

    /// <summary>Gets the normalized Svaram Cloud base URI.</summary>
    public Uri BaseUri { get; }

    /// <summary>Sends a fire-and-forget <c>HEAD</c> prewarm request and swallows all errors.</summary>
    // macOS: GeminiService.prewarmConnection
    public async Task PrewarmConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return;
        }

        DateTimeOffset start = _timeProvider.GetUtcNow();
        using CancellationTokenSource timeoutCts = new(
            TimeSpan.FromSeconds(PipelineDefaults.DefaultRequestTimeoutSeconds),
            _timeProvider);
        using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeoutCts.Token);

        try
        {
            using PoolLease lease = AcquirePrimaryLease();
            using HttpRequestMessage request = new(HttpMethod.Head, _prewarmUri);
            ApplyBaseHeaders(request);

            using HttpResponseMessage response = await lease.Pool.Client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linkedCts.Token)
                .ConfigureAwait(false);

            EmitLog("prewarm", start, httpStatusCode: (int)response.StatusCode);
        }
        catch (Exception)
        {
            // Connection prewarm never surfaces errors to callers.
        }
    }

    /// <summary>Checks backend connectivity and returns available Gemini model identifiers.</summary>
    // macOS: GeminiService.verifyBackendConnectivity (Windows uses pageSize=1 per proxy contract)
    public async Task<IReadOnlyList<string>> VerifyBackendConnectivityAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        DateTimeOffset start = _timeProvider.GetUtcNow();
        using CancellationTokenSource timeoutCts = new(
            TimeSpan.FromSeconds(PipelineDefaults.DefaultRequestTimeoutSeconds),
            _timeProvider);
        using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeoutCts.Token);

        try
        {
            using PoolLease lease = AcquirePrimaryLease();
            using HttpRequestMessage request = new(HttpMethod.Get, _modelsUri);
            ApplyBaseHeaders(request);

            using HttpResponseMessage response = await lease.Pool.Client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linkedCts.Token)
                .ConfigureAwait(false);

            byte[] data = await response.Content.ReadAsByteArrayAsync(linkedCts.Token).ConfigureAwait(false);
            int statusCode = (int)response.StatusCode;

            if (statusCode < 200 || statusCode > 299)
            {
                (string message, string? errorStatus) = ExtractErrorDetails(data, $"Cloud service error");
                EmitLog("connectivity_check", start, httpStatusCode: statusCode);
                throw ComposeServiceException.ApiError(
                    statusCode,
                    message,
                    errorStatus,
                    ParseRetryAfter(response, _timeProvider));
            }

            IReadOnlyList<string> models = DecodeModels(data);
            EmitLog("connectivity_check", start, httpStatusCode: statusCode);
            return models;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException oce)
        {
            throw ComposeServiceException.Timeout("Connectivity check timed out.", oce);
        }
        catch (ComposeServiceException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw ComposeServiceException.NetworkError(ex.Message, ex);
        }
    }

    /// <summary>Processes captured speech audio through <c>POST /api/v1/compose</c> with streaming, hedging, and cleanup.</summary>
    // macOS: GeminiService.processAudio
    public async Task<ComposeDictationResult> ProcessAudioAsync(
        ReadOnlyMemory<byte> audioData,
        string mimeType = "audio/wav",
        double? audioDurationSeconds = null,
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
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        string normalizedMime = ComposeAudioPayload.NormalizeMimeType(mimeType);
        int minByteCount = string.Equals(normalizedMime, "audio/wav", StringComparison.Ordinal) ? 1024 : 64;
        if (audioData.Length <= minByteCount)
        {
            throw ComposeServiceException.EmptyAudio();
        }

        if (!ComposeAudioPayload.IsSupportedMimeType(normalizedMime))
        {
            throw new ArgumentException($"Unsupported audio MIME type '{mimeType}'.", nameof(mimeType));
        }

        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        string appName = string.IsNullOrEmpty(effectiveContext.AppName) ? "Active App" : effectiveContext.AppName;

        if (mode == OutputMode.Direct || skipPolishing)
        {
            onStatusUpdate?.Invoke("Transcribing speech");
        }
        else if (mode == OutputMode.SmartContextual)
        {
            onStatusUpdate?.Invoke($"Formatting for {appName}");
        }
        else
        {
            onStatusUpdate?.Invoke(mode.GetProcessingStatusText());
        }

        bool isSmartOrStyled = mode != OutputMode.Direct && !skipPolishing;
        Action<string>? streamDecisionHandler = isSmartOrStyled
            ? tag => onStatusUpdate?.Invoke($"{appName} • {tag}")
            : null;

        double resolvedDuration = audioDurationSeconds is double d && double.IsFinite(d) && d >= 0.0 ? d : 30.0;
        int expectedOutputTokens = (int)Math.Min(int.MaxValue, resolvedDuration * (isSmartOrStyled ? 6.5 : 3.5));

        ComposeRequest composeRequest = ComposeRequest.Dictate(
            audioData: audioData.Span,
            mimeType: normalizedMime,
            mode: mode,
            skipPolishing: skipPolishing,
            appContext: effectiveContext,
            dictionaryTerms: dictionaryTerms,
            customInstruction: customSystemInstruction ?? string.Empty,
            includeCursorContext: includeCursorContext,
            enableDynamicPersona: enableDynamicPersona,
            audioDurationSeconds: audioDurationSeconds);

        ActiveAppContext headerContext = includeCursorContext ? effectiveContext : effectiveContext.WithoutCursorContext();
        ComposeRawResponse response = await ExecuteComposeWithRetryAsync(
            composeRequest,
            headerContext,
            audioDurationSeconds,
            speechDurationSeconds,
            expectedOutputTokens,
            uploadBytes: audioData.Length,
            onStreamDecision: streamDecisionHandler,
            callerCancellationToken: cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrEmpty(response.Text))
        {
            throw ComposeServiceException.EmptyModelOutput();
        }

        OutputMode effectiveFallbackMode = skipPolishing ? OutputMode.Direct : mode;
        string safeCustom = customSystemInstruction ?? string.Empty;
        SinglePassResult parsed = ResponseParser.ParseResponse(
            rawText: response.Text,
            appName: appName,
            fallbackMode: effectiveFallbackMode,
            appContext: effectiveContext,
            customInstruction: safeCustom,
            isCustomInstructionExplicit: !ModeStylePreset.IsBuiltInSystemInstruction(safeCustom, effectiveFallbackMode));

        string guardedOutput = ContentFidelityGuard.ShouldFallBack(
            parsed.OriginalTranscript,
            parsed.StructuredOutput,
            effectiveFallbackMode)
            ? parsed.OriginalTranscript
            : parsed.StructuredOutput;

        string finalOutput = effectiveFallbackMode == OutputMode.Direct
            ? guardedOutput
            : OutputFraming.JoinChatGreeting(
                OutputFraming.StripUnspokenFraming(guardedOutput, parsed.OriginalTranscript),
                parsed.ActionTag);

        return new ComposeDictationResult(
            OriginalTranscript: parsed.OriginalTranscript,
            StructuredOutput: finalOutput,
            ActionTag: parsed.ActionTag,
            DisplayStatus: parsed.DisplayStatus,
            Usage: response.Usage,
            PromptVersion: response.PromptVersion);
    }

    /// <summary>Re-styles existing text with Smart Contextual routing through <c>POST /api/v1/compose</c>.</summary>
    // macOS: GeminiService.smartTransformText
    public async Task<ComposeSmartTransformResult> SmartTransformTextAsync(
        string sourceText,
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        // Windows: /api/v1/compose rejects empty or whitespace-only params.sourceText with HTTP 400,
        // so blank input (including input that becomes blank after 40,000-char clipping) returns locally.
        if (string.IsNullOrWhiteSpace(ComposeRequest.Clip(sourceText, ComposeParams.MaxSourceTextLength)))
        {
            return new ComposeSmartTransformResult(
                TransformedText: sourceText ?? string.Empty,
                ActionTag: OutputMode.SmartContextual.GetTitle(),
                DisplayStatus: OutputMode.SmartContextual.GetCompletedStatusText(),
                Usage: null,
                PromptVersion: null);
        }

        string appName = string.IsNullOrEmpty(effectiveContext.AppName) ? "Active App" : effectiveContext.AppName;
        ComposeRequest composeRequest = ComposeRequest.SmartTransform(
            sourceText: sourceText!,
            appContext: effectiveContext,
            dictionaryTerms: dictionaryTerms,
            includeCursorContext: includeCursorContext,
            enableDynamicPersona: enableDynamicPersona);

        ActiveAppContext headerContext = includeCursorContext ? effectiveContext : effectiveContext.WithoutCursorContext();
        ComposeRawResponse response = await ExecuteComposeWithRetryAsync(
            composeRequest,
            headerContext,
            audioDurationSeconds: null,
            speechDurationSeconds: null,
            expectedOutputTokens: 400,
            uploadBytes: 0,
            onStreamDecision: null,
            callerCancellationToken: cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrEmpty(response.Text))
        {
            throw ComposeServiceException.EmptyModelOutput();
        }

        bool allowStars = MarkdownSanitizer.ShouldAllowMarkdownStars(
            appContext: effectiveContext,
            spokenOrSourceText: sourceText);

        SinglePassResult parsed = ResponseParser.ParseResponse(
            rawText: response.Text,
            appName: appName,
            fallbackMode: OutputMode.SmartContextual,
            appContext: effectiveContext);

        string sanitized = ResponseParser.StripJSONArtifactsIfNeeded(
            MarkdownSanitizer.SanitizeOutput(parsed.StructuredOutput, allowMarkdownStars: allowStars),
            allowMarkdownStars: allowStars);

        string finalText = OutputFraming.JoinChatGreeting(
            OutputFraming.StripUnspokenFraming(sanitized, sourceText),
            parsed.ActionTag).Trim();

        return new ComposeSmartTransformResult(
            TransformedText: finalText.Length == 0 ? sourceText : finalText,
            ActionTag: parsed.ActionTag,
            DisplayStatus: parsed.DisplayStatus,
            Usage: response.Usage,
            PromptVersion: response.PromptVersion);
    }

    /// <summary>Transforms existing text into a target output mode through <c>POST /api/v1/compose</c>.</summary>
    // macOS: GeminiService.transformText
    public async Task<string> TransformTextAsync(
        string sourceText,
        OutputMode targetMode,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        // Windows: /api/v1/compose rejects blank params.sourceText with HTTP 400, so blank input returns locally like Direct mode.
        if (targetMode == OutputMode.Direct
            || string.IsNullOrWhiteSpace(ComposeRequest.Clip(sourceText, ComposeParams.MaxSourceTextLength)))
        {
            return sourceText ?? string.Empty;
        }

        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        string safeCustom = customSystemInstruction ?? string.Empty;

        ComposeRequest composeRequest = ComposeRequest.Transform(
            sourceText: sourceText!,
            targetMode: targetMode,
            customInstruction: safeCustom,
            appContext: effectiveContext,
            dictionaryTerms: dictionaryTerms,
            includeCursorContext: includeCursorContext,
            enableDynamicPersona: enableDynamicPersona);

        ActiveAppContext headerContext = includeCursorContext ? effectiveContext : effectiveContext.WithoutCursorContext();
        ComposeRawResponse response = await ExecuteComposeWithRetryAsync(
            composeRequest,
            headerContext,
            audioDurationSeconds: null,
            speechDurationSeconds: null,
            expectedOutputTokens: 400,
            uploadBytes: 0,
            onStreamDecision: null,
            callerCancellationToken: cancellationToken).ConfigureAwait(false);

        bool allowStars = MarkdownSanitizer.ShouldAllowMarkdownStars(
            appContext: effectiveContext,
            customInstruction: safeCustom,
            spokenOrSourceText: sourceText,
            isCustomInstructionExplicit: !ModeStylePreset.IsBuiltInSystemInstruction(safeCustom, targetMode));

        string cleaned = ResponseParser.StripJSONArtifactsIfNeeded(
            MarkdownSanitizer.SanitizeOutput(response.Text, allowMarkdownStars: allowStars),
            allowMarkdownStars: allowStars).Trim();

        return cleaned.Length == 0 ? sourceText : cleaned;
    }

    /// <summary>Disposes owned <see cref="SocketsHttpHandler"/> connection pools and HTTP clients.</summary>
    public void Dispose()
    {
        HandlerPool? primary;
        HandlerPool? backup;
        lock (_poolLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            primary = _primaryPool;
            backup = _backupPool;
            _backupPool = null;
        }

        primary.ForceDispose();
        if (backup is not null && !ReferenceEquals(backup, primary))
        {
            backup.ForceDispose();
        }
    }

    internal static string ResolveClientVersion(Assembly? versionAssembly = null)
    {
        Assembly target = versionAssembly ?? ResolveDefaultVersionAssembly();
        string? info = target.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            int plusIndex = info.IndexOf('+', StringComparison.Ordinal);
            string withoutBuildMeta = plusIndex >= 0 ? info[..plusIndex] : info;
            int dashIndex = withoutBuildMeta.IndexOf('-', StringComparison.Ordinal);
            string candidate = (dashIndex >= 0 ? withoutBuildMeta[..dashIndex] : withoutBuildMeta).Trim();
            if (ClientVersionRegex().IsMatch(candidate))
            {
                return candidate;
            }
        }

        Version? asmVersion = target.GetName().Version;
        if (asmVersion is not null && (asmVersion.Major > 0 || asmVersion.Minor > 0 || asmVersion.Build > 0))
        {
            string formatted = asmVersion.Build >= 0
                ? $"{asmVersion.Major}.{asmVersion.Minor}.{asmVersion.Build}"
                : $"{asmVersion.Major}.{asmVersion.Minor}";
            if (ClientVersionRegex().IsMatch(formatted))
            {
                return formatted;
            }
        }

        return "1.2.1";
    }

    internal static string FormatUserAgent(Assembly? versionAssembly = null, string? architecture = null)
    {
        string version = ResolveClientVersion(versionAssembly);
        string arch = string.IsNullOrWhiteSpace(architecture)
            ? (RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64")
            : architecture.Trim();
        return $"Svaram/{version} (Windows; {arch})";
    }

    private static Assembly ResolveDefaultVersionAssembly()
    {
        Assembly? entry = Assembly.GetEntryAssembly();
        string? entryName = entry?.GetName().Name;
        if (entry is not null
            && !string.IsNullOrEmpty(entryName)
            && entryName.StartsWith("Svaram", StringComparison.OrdinalIgnoreCase))
        {
            return entry;
        }

        return typeof(ComposeClient).Assembly;
    }

    private async Task<ComposeRawResponse> ExecuteComposeWithRetryAsync(
        ComposeRequest composeRequest,
        ActiveAppContext appContext,
        double? audioDurationSeconds,
        double? speechDurationSeconds,
        int expectedOutputTokens,
        int uploadBytes,
        Action<string>? onStreamDecision,
        CancellationToken callerCancellationToken)
    {
        byte[] bodyBytes = composeRequest.ToUtf8JsonBytes();
        string wireMode = composeRequest.Kind == ComposeKind.Dictate
            ? (composeRequest.Params.Mode ?? OutputMode.SmartContextual).ToRawValue()
            : "transform";
        string wireCategory = AppCategoryHeader.FromContext(appContext);

        HttpRequestMessage BuildRequest()
        {
            HttpRequestMessage message = new(HttpMethod.Post, _composeUri);
            ApplyBaseHeaders(message);
            message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
            message.Headers.TryAddWithoutValidation("X-Svaram-Mode", wireMode);
            message.Headers.TryAddWithoutValidation("X-Svaram-App-Category", wireCategory);
            message.Headers.TryAddWithoutValidation("X-Svaram-Client-Version", _clientVersion);

            if (TryFormatMeterSeconds(audioDurationSeconds, out string audioSecondsHeader))
            {
                message.Headers.TryAddWithoutValidation("X-Svaram-Audio-Seconds", audioSecondsHeader);
            }

            if (TryFormatMeterSeconds(speechDurationSeconds, out string speechSecondsHeader))
            {
                message.Headers.TryAddWithoutValidation("X-Svaram-Speech-Seconds", speechSecondsHeader);
            }

            ByteArrayContent content = new(bodyBytes);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            message.Content = content;
            return message;
        }

        using CancellationTokenSource totalTimeoutCts = new(
            TimeSpan.FromSeconds(PipelineDefaults.DefaultResourceTimeoutSeconds),
            _timeProvider);
        using CancellationTokenSource operationCts = CancellationTokenSource.CreateLinkedTokenSource(
            callerCancellationToken,
            totalTimeoutCts.Token);

        try
        {
            return await ExecuteHedgedAsync(
                BuildRequest,
                expectedOutputTokens,
                uploadBytes,
                onStreamDecision,
                operationCts.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (RetryPolicy.IsTransient(ex) && !operationCts.IsCancellationRequested)
        {
            DateTimeOffset retryStart = _timeProvider.GetUtcNow();
            EmitLog("compose_retry", retryStart, httpStatusCode: (ex as ComposeServiceException)?.HttpStatusCode);

            TimeSpan delay = RetryPolicy.GetRetryDelay(ex);
            try
            {
                await Task.Delay(delay, _timeProvider, operationCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException oce) when (totalTimeoutCts.IsCancellationRequested && !callerCancellationToken.IsCancellationRequested)
            {
                throw ComposeServiceException.Timeout("The request exceeded the 120 second resource timeout.", oce);
            }

            using PoolLease retryLease = AcquireFreshLease();
            try
            {
                return await SendAttemptAsync(
                    BuildRequest,
                    retryLease.Pool,
                    progress: null,
                    onStreamDecision,
                    attemptNumber: 2,
                    fromBackup: false,
                    operationCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException oce) when (totalTimeoutCts.IsCancellationRequested && !callerCancellationToken.IsCancellationRequested)
            {
                throw ComposeServiceException.Timeout("The request exceeded the 120 second resource timeout.", oce);
            }
            catch (Exception retryEx) when (retryEx is not OperationCanceledException)
            {
                throw NormalizeToComposeException(retryEx);
            }
            finally
            {
                retryLease.Dispose();
                ReleaseOwnedPoolIfNotPrimary(retryLease.Pool);
            }
        }
        catch (OperationCanceledException oce) when (totalTimeoutCts.IsCancellationRequested && !callerCancellationToken.IsCancellationRequested)
        {
            throw ComposeServiceException.Timeout("The request exceeded the 120 second resource timeout.", oce);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw NormalizeToComposeException(ex);
        }
    }

    private async Task<ComposeRawResponse> ExecuteHedgedAsync(
        Func<HttpRequestMessage> buildRequest,
        int expectedOutputTokens,
        int uploadBytes,
        Action<string>? onStreamDecision,
        CancellationToken operationToken)
    {
        using PoolLease primaryLease = AcquirePrimaryLease();
        HandlerPool primaryPool = primaryLease.Pool;
        if (!_hedgePolicy.IsEnabled)
        {
            return await SendAttemptAsync(
                buildRequest,
                primaryPool,
                progress: null,
                onStreamDecision,
                attemptNumber: 1,
                fromBackup: false,
                operationToken).ConfigureAwait(false);
        }

        RequestProgress primaryProgress = new();
        RequestProgress backupProgress = new();
        PoolLease? backupLease = null;
        bool isDedicatedBackupSlot = false;
        TimeSpan deadline = _hedgePolicy.GetStallDeadline(uploadBytes);

        using CancellationTokenSource hedgeCts = CancellationTokenSource.CreateLinkedTokenSource(operationToken);

        Task<HedgeOutcome> primaryTask = RunPrimaryAsync();
        Task<HedgeOutcome> backupTask = RunBackupAsync();
        Task<HedgeOutcome> stallTask = RunStallWatchdogAsync();

        HedgeOutcome? winner = null;
        Exception? firstError = null;
        bool stallExceeded = false;

        try
        {
            await foreach (Task<HedgeOutcome> completed in Task.WhenEach(primaryTask, backupTask, stallTask).ConfigureAwait(false))
            {
                if (completed.IsCanceled)
                {
                    continue;
                }

                if (completed.IsFaulted)
                {
                    Exception failure = completed.Exception!.InnerException ?? completed.Exception;
                    if (failure is StallDeadlineExceededException)
                    {
                        stallExceeded = true;
                        await hedgeCts.CancelAsync().ConfigureAwait(false);
                        break;
                    }

                    if (failure is OperationCanceledException && hedgeCts.IsCancellationRequested && !operationToken.IsCancellationRequested)
                    {
                        continue;
                    }

                    firstError ??= failure;
                }
                else
                {
                    HedgeOutcome outcome = await completed.ConfigureAwait(false);
                    if (outcome.HasAnswer)
                    {
                        winner = outcome;
                        await hedgeCts.CancelAsync().ConfigureAwait(false);
                        break;
                    }
                }

                bool backupInFlight = backupProgress.HasStarted && !backupProgress.IsSettled;
                if (primaryProgress.IsSettled && !backupInFlight && firstError is not null)
                {
                    await hedgeCts.CancelAsync().ConfigureAwait(false);
                    break;
                }
            }
        }
        finally
        {
            await hedgeCts.CancelAsync().ConfigureAwait(false);
            await AwaitAllQuietlyAsync(primaryTask, backupTask, stallTask).ConfigureAwait(false);
            primaryLease.Dispose();
            backupLease?.Dispose();
        }

        if (winner is { HasAnswer: true, Response: not null } winningOutcome)
        {
            if (backupLease is not null)
            {
                HandlerPool backupPool = backupLease.Pool;
                bool backupWonWhilePrimaryQuiet = winningOutcome.FromBackup
                    && !primaryProgress.HasFirstToken
                    && !ReferenceEquals(backupPool, primaryPool)
                    && _freshHandlerFactory is not null;

                if (backupWonWhilePrimaryQuiet)
                {
                    PromoteBackupPool(primaryPool, backupPool);
                }
                else
                {
                    ReleaseBackupPool(backupPool, isDedicatedBackupSlot);
                }
            }

            return winningOutcome.Response;
        }

        if (backupLease is not null)
        {
            ReleaseBackupPool(backupLease.Pool, isDedicatedBackupSlot);
        }

        operationToken.ThrowIfCancellationRequested();

        if (stallExceeded)
        {
            EmitLog("compose_stall_cancel", _timeProvider.GetUtcNow());
            throw ComposeServiceException.Timeout($"Request stalled past {deadline.TotalSeconds:0.0}s deadline.");
        }

        throw firstError ?? new OperationCanceledException(operationToken);

        async Task<HedgeOutcome> RunPrimaryAsync()
        {
            try
            {
                ComposeRawResponse res = await SendAttemptAsync(
                    buildRequest,
                    primaryPool,
                    primaryProgress,
                    onStreamDecision,
                    attemptNumber: 1,
                    fromBackup: false,
                    hedgeCts.Token).ConfigureAwait(false);
                return HedgeOutcome.FromAnswer(res, fromBackup: false);
            }
            finally
            {
                primaryProgress.MarkSettled();
            }
        }

        async Task<HedgeOutcome> RunBackupAsync()
        {
            await Task.Delay(TimeSpan.FromSeconds(_hedgePolicy.FirstTokenDelaySeconds), _timeProvider, hedgeCts.Token).ConfigureAwait(false);
            if (primaryProgress.IsSettled)
            {
                return HedgeOutcome.Skipped;
            }

            if (primaryProgress.HasFirstToken)
            {
                double expectedDecode = Math.Max(1, expectedOutputTokens) / Math.Max(1.0, _hedgePolicy.OutputTokensPerSecond);
                double remaining = expectedDecode + _hedgePolicy.CompletionGraceSeconds - _hedgePolicy.FirstTokenDelaySeconds;
                if (remaining > 0.0)
                {
                    await Task.Delay(TimeSpan.FromSeconds(remaining), _timeProvider, hedgeCts.Token).ConfigureAwait(false);
                }

                if (primaryProgress.IsSettled)
                {
                    return HedgeOutcome.Skipped;
                }
            }

            (backupLease, isDedicatedBackupSlot) = AcquireBackupLease(primaryPool);
            EmitLog("compose_hedge_backup", _timeProvider.GetUtcNow());
            backupProgress.MarkStarted();
            try
            {
                ComposeRawResponse res = await SendAttemptAsync(
                    buildRequest,
                    backupLease.Pool,
                    backupProgress,
                    onStreamDecision,
                    attemptNumber: 1,
                    fromBackup: true,
                    hedgeCts.Token).ConfigureAwait(false);
                return HedgeOutcome.FromAnswer(res, fromBackup: true);
            }
            finally
            {
                backupProgress.MarkSettled();
            }
        }

        async Task<HedgeOutcome> RunStallWatchdogAsync()
        {
            await Task.Delay(deadline, _timeProvider, hedgeCts.Token).ConfigureAwait(false);
            if (primaryProgress.IsSettled || primaryProgress.HasFirstToken || backupProgress.HasFirstToken)
            {
                return HedgeOutcome.Skipped;
            }

            throw new StallDeadlineExceededException();
        }
    }

    private async Task<ComposeRawResponse> SendAttemptAsync(
        Func<HttpRequestMessage> buildRequest,
        HandlerPool pool,
        RequestProgress? progress,
        Action<string>? onStreamDecision,
        int attemptNumber,
        bool fromBackup,
        CancellationToken attemptCancellationToken)
    {
        DateTimeOffset start = _timeProvider.GetUtcNow();
        using CancellationTokenSource requestTimeoutCts = new(
            TimeSpan.FromSeconds(PipelineDefaults.DefaultRequestTimeoutSeconds),
            _timeProvider);
        using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            attemptCancellationToken,
            requestTimeoutCts.Token);

        try
        {
            using HttpRequestMessage request = buildRequest();
            using HttpResponseMessage response = await pool.Client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linkedCts.Token)
                .ConfigureAwait(false);

            int statusCode = (int)response.StatusCode;
            string? promptVersion = ReadHeaderValue(response, PromptVersionHeaderName);
            string? contentType = response.Content.Headers.ContentType?.MediaType;
            bool isExpectedSse = statusCode >= 200
                && statusCode <= 299
                && contentType is not null
                && contentType.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase);

            StringBuilder streamedParts = new();
            StringBuilder streamedAccumulated = new();
            GeminiUsageMetadata? sseUsage = null;
            bool sawSseDataEvent = false;
            bool emittedDecision = false;
            List<string> nonSseLines = [];

            using Stream stream = await response.Content.ReadAsStreamAsync(linkedCts.Token).ConfigureAwait(false);
            using StreamReader reader = new(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);

            while (await reader.ReadLineAsync(linkedCts.Token).ConfigureAwait(false) is string line)
            {
                if (statusCode >= 200
                    && statusCode <= 299
                    && (isExpectedSse || line.StartsWith("data:", StringComparison.Ordinal)))
                {
                    if (!line.StartsWith("data:", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    sawSseDataEvent = true;
                    string payloadStr = line[5..].Trim();
                    if (payloadStr.Length == 0 || string.Equals(payloadStr, "[DONE]", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    (string _, string rawJoinedText, GeminiUsageMetadata? usage) = GeminiStreamParser.ParseCandidatesAndUsage(payloadStr);
                    if (usage is not null)
                    {
                        sseUsage = usage;
                    }

                    if (rawJoinedText.Length > 0)
                    {
                        progress?.MarkFirstToken();
                        streamedParts.Append(rawJoinedText);
                        if (onStreamDecision is not null && !emittedDecision)
                        {
                            streamedAccumulated.Append(rawJoinedText);
                            string? tag = GeminiStreamParser.ExtractCompletedDecisionTag(streamedAccumulated.ToString());
                            if (tag is not null)
                            {
                                emittedDecision = true;
                                onStreamDecision(tag);
                            }
                        }
                    }
                }
                else
                {
                    nonSseLines.Add(line);
                }
            }

            byte[] nonSseBytes = Encoding.UTF8.GetBytes(string.Join('\n', nonSseLines));

            // Windows: Server owns generationConfig in /api/v1/compose, so macOS's HTTP 400 fallback
            // removing thinkingConfig/responseSchema is dropped; 400 surfaces as an error without retry.
            if (statusCode < 200 || statusCode > 299)
            {
                (string errMsg, string? errStatus) = ExtractErrorDetails(nonSseBytes, $"HTTP {statusCode}");
                EmitLog("compose_error", start, httpStatusCode: statusCode, attemptCount: attemptNumber, fromBackup: fromBackup);
                throw ComposeServiceException.ApiError(
                    statusCode,
                    errMsg,
                    errStatus,
                    ParseRetryAfter(response, _timeProvider));
            }

            string finalText;
            GeminiUsageMetadata? finalUsage;
            if (sawSseDataEvent)
            {
                finalText = streamedParts.ToString().Trim();
                finalUsage = sseUsage;
            }
            else
            {
                (string parsedText, string _, GeminiUsageMetadata? parsedUsage) = GeminiStreamParser.ParseCandidatesAndUsage(nonSseBytes);
                finalText = parsedText;
                finalUsage = parsedUsage;
            }

            EmitLog(
                "compose_success",
                start,
                httpStatusCode: statusCode,
                promptTokens: finalUsage?.PromptTokenCount,
                candidateTokens: finalUsage?.CandidatesTokenCount,
                thoughtsTokens: finalUsage?.ThoughtsTokenCount,
                attemptCount: attemptNumber,
                fromBackup: fromBackup);

            return new ComposeRawResponse(finalText, finalUsage, promptVersion);
        }
        catch (OperationCanceledException oce) when (requestTimeoutCts.IsCancellationRequested && !attemptCancellationToken.IsCancellationRequested)
        {
            EmitLog("compose_error", start, httpStatusCode: 408, attemptCount: attemptNumber, fromBackup: fromBackup);
            throw ComposeServiceException.Timeout("The request timed out after 90 seconds.", oce);
        }
    }

    private PoolLease AcquirePrimaryLease()
    {
        lock (_poolLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return new PoolLease(_primaryPool);
        }
    }

    private (PoolLease Lease, bool IsDedicatedBackupSlot) AcquireBackupLease(HandlerPool currentPrimary)
    {
        lock (_poolLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_backupPool is not null && !ReferenceEquals(_backupPool, currentPrimary) && !_backupInUse)
            {
                _backupInUse = true;
                return (new PoolLease(_backupPool), true);
            }
        }

        if (_freshHandlerFactory is not null)
        {
            return (new PoolLease(new HandlerPool(_freshHandlerFactory(), ownsHandler: true)), false);
        }

        return (new PoolLease(currentPrimary), false);
    }

    private PoolLease AcquireFreshLease()
    {
        lock (_poolLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_freshHandlerFactory is null)
            {
                return new PoolLease(_backupPool ?? _primaryPool);
            }
        }

        return new PoolLease(new HandlerPool(_freshHandlerFactory(), ownsHandler: true));
    }

    private void PromoteBackupPool(HandlerPool oldPrimary, HandlerPool winningBackup)
    {
        HandlerPool? poolToRetire = null;
        lock (_poolLock)
        {
            if (ReferenceEquals(_primaryPool, oldPrimary))
            {
                _primaryPool = winningBackup;
                poolToRetire = oldPrimary;
            }

            if (ReferenceEquals(_backupPool, winningBackup))
            {
                _backupInUse = false;
                _backupPool = _freshHandlerFactory is not null
                    ? new HandlerPool(_freshHandlerFactory(), ownsHandler: true)
                    : null;
            }
            else if (poolToRetire is null
                && winningBackup.OwnsHandler
                && !ReferenceEquals(_primaryPool, winningBackup)
                && !ReferenceEquals(_backupPool, winningBackup))
            {
                poolToRetire = winningBackup;
            }
        }

        EmitLog("compose_pool_promoted", _timeProvider.GetUtcNow(), fromBackup: true);
        poolToRetire?.Retire();
    }

    private void ReleaseBackupPool(HandlerPool backupPool, bool isDedicatedBackupSlot)
    {
        if (isDedicatedBackupSlot)
        {
            lock (_poolLock)
            {
                _backupInUse = false;
            }

            return;
        }

        ReleaseOwnedPoolIfNotPrimary(backupPool);
    }

    private void ReleaseOwnedPoolIfNotPrimary(HandlerPool pool)
    {
        bool shouldRetire;
        lock (_poolLock)
        {
            shouldRetire = pool.OwnsHandler && !ReferenceEquals(pool, _primaryPool) && !ReferenceEquals(pool, _backupPool);
        }

        if (shouldRetire)
        {
            pool.Retire();
        }
    }

    private void ApplyBaseHeaders(HttpRequestMessage request)
    {
        request.Headers.TryAddWithoutValidation("User-Agent", _userAgent);
        string? clientKey = _clientKeyProvider.GetClientKey();
        if (!string.IsNullOrWhiteSpace(clientKey))
        {
            request.Headers.TryAddWithoutValidation(ClientKeyHeaderName, clientKey.Trim());
        }
    }

    private void EmitLog(
        string eventName,
        DateTimeOffset startedAt,
        int? httpStatusCode = null,
        int? promptTokens = null,
        int? candidateTokens = null,
        int? thoughtsTokens = null,
        int attemptCount = 1,
        bool fromBackup = false)
    {
        if (_logSink is null)
        {
            return;
        }

        long elapsedMs = Math.Max(0L, (long)(_timeProvider.GetUtcNow() - startedAt).TotalMilliseconds);
        _logSink(new ComposeLogEvent(
            EventName: eventName,
            DurationMs: elapsedMs,
            HttpStatusCode: httpStatusCode,
            PromptTokens: promptTokens,
            CandidateTokens: candidateTokens,
            ThoughtsTokens: thoughtsTokens,
            AttemptCount: attemptCount,
            FromBackup: fromBackup));
    }

    private static ComposeServiceException NormalizeToComposeException(Exception ex)
    {
        if (ex is ComposeServiceException serviceEx)
        {
            return serviceEx;
        }

        if (HasTimeoutException(ex))
        {
            return ComposeServiceException.Timeout("The request timed out.", ex);
        }

        if (ex is HttpRequestException httpEx && httpEx.StatusCode is System.Net.HttpStatusCode statusCode)
        {
            return ComposeServiceException.ApiError((int)statusCode, httpEx.Message, innerException: ex);
        }

        return ComposeServiceException.NetworkError(ex.Message, ex);
    }

    private static bool HasTimeoutException(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is TimeoutException
                || current is SocketException { SocketErrorCode: SocketError.TimedOut })
            {
                return true;
            }
        }

        return false;
    }

    private static List<string> DecodeModels(byte[] utf8Json)
    {
        try
        {
            ModelsListPayload? payload = JsonSerializer.Deserialize(utf8Json, ComposeJsonContext.Default.ModelsListPayload);
            if (payload?.Models is null || payload.Models.Count == 0)
            {
                return [GeminiModelInfo.DefaultModelId];
            }

            List<string> filtered = [];
            foreach (ModelEntryPayload entry in payload.Models)
            {
                if (string.IsNullOrWhiteSpace(entry.Name))
                {
                    continue;
                }

                string clean = entry.Name.Replace("models/", string.Empty, StringComparison.Ordinal);
                if (clean.Contains("flash", StringComparison.Ordinal) || clean.Contains("gemini", StringComparison.Ordinal))
                {
                    filtered.Add(clean);
                }
            }

            return filtered.Count == 0 ? [GeminiModelInfo.DefaultModelId] : filtered;
        }
        catch (JsonException)
        {
            return [GeminiModelInfo.DefaultModelId];
        }
    }

    private static (string Message, string? ErrorStatus) ExtractErrorDetails(byte[] utf8Data, string fallbackMessage)
    {
        string? extractedMessage = GeminiStreamParser.ExtractErrorMessage(utf8Data);
        string message = string.IsNullOrWhiteSpace(extractedMessage) ? fallbackMessage : extractedMessage;

        string? errorStatus = null;
        if (utf8Data.Length > 0)
        {
            try
            {
                GeminiErrorPayload? payload = JsonSerializer.Deserialize(utf8Data, ComposeJsonContext.Default.GeminiErrorPayload);
                string? candidate = payload?.Error?.Status ?? payload?.Status;
                if (!string.IsNullOrWhiteSpace(candidate))
                {
                    errorStatus = candidate.Trim();
                }
            }
            catch (JsonException)
            {
                // Non-JSON error bodies carry no structured status.
            }
        }

        return (message, errorStatus);
    }

    private static TimeSpan? ParseRetryAfter(HttpResponseMessage response, TimeProvider timeProvider)
    {
        RetryConditionHeaderValue? retryAfter = response.Headers.RetryAfter;
        if (retryAfter is null)
        {
            return null;
        }

        if (retryAfter.Delta is TimeSpan delta)
        {
            return delta >= TimeSpan.Zero ? delta : TimeSpan.Zero;
        }

        if (retryAfter.Date is DateTimeOffset date)
        {
            TimeSpan remaining = date - timeProvider.GetUtcNow();
            return remaining >= TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }

        return null;
    }

    private static string? ReadHeaderValue(HttpResponseMessage response, string headerName)
    {
        if (!response.Headers.TryGetValues(headerName, out IEnumerable<string>? values))
        {
            return null;
        }

        string joined = string.Join(", ", values).Trim();
        return joined.Length == 0 ? null : joined;
    }

    private static bool TryFormatMeterSeconds(double? seconds, out string formatted)
    {
        if (seconds is not double value || !double.IsFinite(value) || value < 0.0)
        {
            formatted = string.Empty;
            return false;
        }

        double clamped = Math.Round(Math.Min(value, MaxMeteredClipSeconds), 3, MidpointRounding.AwayFromZero);
        formatted = clamped.ToString("0.###", CultureInfo.InvariantCulture);
        return true;
    }

    private static Uri NormalizeBaseUri(Uri? baseUri)
    {
        Uri effective = baseUri ?? DefaultBaseUri;
        string trimmed = effective.AbsoluteUri.TrimEnd('/');
        return new Uri(trimmed, UriKind.Absolute);
    }

    private static (Uri ComposeUri, Uri PrewarmUri, Uri ModelsUri) BuildEndpointUris(Uri normalizedBase)
    {
        string baseString = normalizedBase.AbsoluteUri.TrimEnd('/');
        return (
            new Uri($"{baseString}/api/v1/compose", UriKind.Absolute),
            new Uri($"{baseString}/api/v1/gemini/models?pageSize=1", UriKind.Absolute),
            new Uri($"{baseString}/api/v1/gemini/models?pageSize=1", UriKind.Absolute));
    }

    private static async Task AwaitAllQuietlyAsync(params Task[] tasks)
    {
        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch
        {
            // Loser cancellations and fallback errors are handled by the caller.
        }
    }

    [GeneratedRegex(@"^\d{1,4}(\.\d{1,4}){0,3}$", RegexOptions.CultureInvariant)]
    private static partial Regex ClientVersionRegex();

    private sealed record ComposeRawResponse(
        string Text,
        GeminiUsageMetadata? Usage,
        string? PromptVersion);

    private sealed class HandlerPool
    {
        private readonly Lock _gate = new();
        private int _activeLeases;
        private bool _retired;
        private bool _disposed;

        public HandlerPool(HttpMessageHandler handler, bool ownsHandler)
        {
            OwnsHandler = ownsHandler;
            Client = HttpClientFactory.CreateClient(handler, disposeHandler: ownsHandler);
        }

        public bool OwnsHandler { get; }

        public HttpClient Client { get; }

        public void AddLease()
        {
            lock (_gate)
            {
                _activeLeases++;
            }
        }

        public void ReleaseLease()
        {
            bool disposeNow;
            lock (_gate)
            {
                _activeLeases = Math.Max(0, _activeLeases - 1);
                disposeNow = _retired && _activeLeases == 0 && !_disposed;
                if (disposeNow)
                {
                    _disposed = true;
                }
            }

            if (disposeNow)
            {
                Client.Dispose();
            }
        }

        public void Retire()
        {
            bool disposeNow;
            lock (_gate)
            {
                _retired = true;
                disposeNow = _activeLeases == 0 && !_disposed;
                if (disposeNow)
                {
                    _disposed = true;
                }
            }

            if (disposeNow)
            {
                Client.Dispose();
            }
        }

        public void ForceDispose()
        {
            bool disposeNow;
            lock (_gate)
            {
                _retired = true;
                disposeNow = !_disposed;
                _disposed = true;
            }

            if (disposeNow)
            {
                Client.Dispose();
            }
        }
    }

    private sealed class PoolLease : IDisposable
    {
        private int _released;

        public PoolLease(HandlerPool pool)
        {
            Pool = pool;
            Pool.AddLease();
        }

        public HandlerPool Pool { get; }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                Pool.ReleaseLease();
            }
        }
    }

    private sealed class RequestProgress
    {
        private int _firstToken;
        private int _settled;
        private int _started;

        public bool HasFirstToken => Volatile.Read(ref _firstToken) != 0;
        public bool IsSettled => Volatile.Read(ref _settled) != 0;
        public bool HasStarted => Volatile.Read(ref _started) != 0;

        public void MarkFirstToken() => Volatile.Write(ref _firstToken, 1);
        public void MarkSettled() => Volatile.Write(ref _settled, 1);
        public void MarkStarted() => Volatile.Write(ref _started, 1);
    }

    private sealed class StallDeadlineExceededException : Exception
    {
    }

    private readonly record struct HedgeOutcome(bool HasAnswer, ComposeRawResponse? Response, bool FromBackup)
    {
        public static HedgeOutcome Skipped => new(false, null, false);

        public static HedgeOutcome FromAnswer(ComposeRawResponse response, bool fromBackup) =>
            new(true, response, fromBackup);
    }
}
