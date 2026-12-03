using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Streams audio and text directly to the Google Gemini v1beta API with dual-pool hedging and single-retry recovery.</summary>
// macOS: GeminiService
public sealed class GeminiClient : IGeminiClient, IDisposable
{
    /// <summary>Default UI-bound timeout applied when verifying a Gemini API key from Preferences or Setup.</summary>
    public static readonly TimeSpan DefaultConnectivityCheckTimeout = TimeSpan.FromSeconds(10);
    private readonly Lock _poolLock = new();
    private readonly Uri _baseUri;
    private readonly Uri _prewarmUri;
    private readonly Uri _verifyUri;
    private readonly HedgePolicy _hedgePolicy;
    private readonly TimeProvider _timeProvider;
    private readonly Action<GeminiLogEvent>? _logSink;
    private readonly Func<HttpMessageHandler>? _freshHandlerFactory;
    private readonly bool _ownsFreshHandlers;

    private HandlerPool _primaryPool;
    private HandlerPool? _backupPool;
    private bool _backupInUse;
    private bool _disposed;

    /// <summary>Initializes a production <see cref="GeminiClient"/> with dual <see cref="SocketsHttpHandler"/> pools.</summary>
    public GeminiClient(
        Uri? baseUri = null,
        HedgePolicy? hedgePolicy = null,
        TimeProvider? timeProvider = null,
        Action<GeminiLogEvent>? logSink = null)
    {
        _baseUri = GeminiRequestBuilder.NormalizeBaseUri(baseUri);
        _prewarmUri = GeminiRequestBuilder.BuildPrewarmUri(_baseUri);
        _verifyUri = GeminiRequestBuilder.BuildVerifyApiKeyUri(_baseUri);
        _hedgePolicy = hedgePolicy ?? HedgePolicy.Default;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logSink = logSink;
        _freshHandlerFactory = HttpClientFactory.CreateDefaultSocketsHandler;
        _ownsFreshHandlers = true;

        _primaryPool = new HandlerPool(HttpClientFactory.CreateDefaultSocketsHandler(), ownsHandler: true);
        _backupPool = new HandlerPool(HttpClientFactory.CreateDefaultSocketsHandler(), ownsHandler: true);
    }

    /// <summary>Initializes a <see cref="GeminiClient"/> with injected handlers and deterministic time for testing or live hooks.</summary>
    public GeminiClient(
        HttpMessageHandler primaryHandler,
        HttpMessageHandler? backupHandler = null,
        Func<HttpMessageHandler>? freshHandlerFactory = null,
        Uri? baseUri = null,
        HedgePolicy? hedgePolicy = null,
        TimeProvider? timeProvider = null,
        Action<GeminiLogEvent>? logSink = null)
    {
        ArgumentNullException.ThrowIfNull(primaryHandler);

        _baseUri = GeminiRequestBuilder.NormalizeBaseUri(baseUri);
        _prewarmUri = GeminiRequestBuilder.BuildPrewarmUri(_baseUri);
        _verifyUri = GeminiRequestBuilder.BuildVerifyApiKeyUri(_baseUri);
        _hedgePolicy = hedgePolicy ?? HedgePolicy.Default;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logSink = logSink;
        _freshHandlerFactory = freshHandlerFactory ?? (backupHandler is null ? () => primaryHandler : null);
        _ownsFreshHandlers = freshHandlerFactory is not null;

        _primaryPool = new HandlerPool(primaryHandler, ownsHandler: false);
        _backupPool = backupHandler is not null ? new HandlerPool(backupHandler, ownsHandler: false) : null;
    }

    /// <summary>Gets the normalized Gemini API base URI.</summary>
    public Uri BaseUri => _baseUri;

    /// <inheritdoc />
    // macOS: GeminiService.prewarmConnection
    public async Task PrewarmConnectionAsync(string apiKey, CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return;
        }

        string trimmedKey = TrimApiKey(apiKey);
        if (trimmedKey.Length == 0)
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
            request.Headers.TryAddWithoutValidation(GeminiRequestBuilder.ApiKeyHeaderName, trimmedKey);

            using HttpResponseMessage response = await lease.Pool.Client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linkedCts.Token)
                .ConfigureAwait(false);

            EmitLog("gemini_prewarm", start, httpStatusCode: (int)response.StatusCode);
        }
        catch (Exception)
        {
            // Connection prewarm never surfaces errors to callers.
        }
    }

    /// <inheritdoc />
    // macOS: GeminiService.verifyApiKey
    public Task<IReadOnlyList<string>> VerifyApiKeyAsync(string apiKey, CancellationToken cancellationToken = default) =>
        VerifyApiKeyAsync(
            apiKey,
            TimeSpan.FromSeconds(PipelineDefaults.DefaultRequestTimeoutSeconds),
            cancellationToken);

    /// <inheritdoc />
    // macOS: GeminiService.verifyApiKey
    public async Task<IReadOnlyList<string>> VerifyApiKeyAsync(
        string apiKey,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        cancellationToken.ThrowIfCancellationRequested();

        string trimmedKey = RequireTrimmedApiKey(apiKey);
        DateTimeOffset start = _timeProvider.GetUtcNow();
        using CancellationTokenSource timeoutCts = new(timeout, _timeProvider);
        using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeoutCts.Token);

        try
        {
            using PoolLease lease = AcquirePrimaryLease();
            using HttpRequestMessage request = new(HttpMethod.Get, _verifyUri);
            request.Headers.TryAddWithoutValidation(GeminiRequestBuilder.ApiKeyHeaderName, trimmedKey);

            using HttpResponseMessage response = await lease.Pool.Client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linkedCts.Token)
                .ConfigureAwait(false);

            byte[] data = await response.Content.ReadAsByteArrayAsync(linkedCts.Token).ConfigureAwait(false);
            int statusCode = (int)response.StatusCode;

            if (statusCode < 200 || statusCode > 299)
            {
                (string message, string? errorStatus, string? errorReason) = ExtractErrorDetails(data, "Invalid API key or network error");
                EmitLog("gemini_verify", start, httpStatusCode: statusCode);
                throw GeminiServiceException.ApiError(
                    statusCode,
                    message,
                    errorStatus,
                    errorReason,
                    ParseRetryAfter(response, _timeProvider));
            }

            IReadOnlyList<string> models = DecodeModels(data);
            EmitLog("gemini_verify", start, httpStatusCode: statusCode);
            return models;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException oce)
        {
            throw GeminiServiceException.Timeout("Connectivity check timed out.", oce);
        }
        catch (GeminiServiceException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw GeminiServiceException.NetworkError(ex.Message, ex);
        }
    }

    /// <inheritdoc />
    // macOS: GeminiService.processAudio
    public async Task<GeminiDictationResult> ProcessAudioAsync(
        ReadOnlyMemory<byte> audioData,
        double? audioDurationSeconds = null,
        string mimeType = GeminiRequestBuilder.DefaultOpusMimeType,
        string apiKey = "",
        string modelId = GeminiModelInfo.DefaultModelId,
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

        string trimmedKey = RequireTrimmedApiKey(apiKey);
        string normalizedMime = GeminiRequestBuilder.NormalizeAudioMimeType(mimeType);
        if (!GeminiRequestBuilder.IsSupportedAudioMimeType(normalizedMime))
        {
            throw new ArgumentException($"Unsupported audio MIME type '{mimeType}'.", nameof(mimeType));
        }

        if (audioData.Length <= GeminiRequestBuilder.MinimumAudioByteCount(normalizedMime))
        {
            throw GeminiServiceException.EmptyAudio();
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

        double? resolvedDuration = GeminiRequestBuilder.ResolveAudioDurationSeconds(
            audioData.Span,
            normalizedMime,
            audioDurationSeconds);
        int expectedOutputTokens = (int)Math.Min(int.MaxValue, (resolvedDuration ?? 30.0) * (isSmartOrStyled ? 6.5 : 3.5));

        Uri endpointUri = GeminiRequestBuilder.BuildStreamGenerateContentUri(_baseUri, modelId);
        string safeCustom = customSystemInstruction ?? string.Empty;

        GeminiRawResponse response = await ExecuteGenerateContentWithRetryAsync(
            buildRequest: (includeThinking, includeSchema) =>
            {
                GeminiGenerateContentRequest payload = GeminiRequestBuilder.BuildDictationRequest(
                    audioData: audioData,
                    mimeType: normalizedMime,
                    audioDurationSeconds: resolvedDuration,
                    mode: mode,
                    skipPolishing: skipPolishing,
                    customSystemInstruction: safeCustom,
                    appContext: effectiveContext,
                    dictionaryTerms: dictionaryTerms,
                    includeCursorContext: includeCursorContext,
                    enableDynamicPersona: enableDynamicPersona,
                    includeThinking: includeThinking,
                    includeResponseSchema: includeSchema);
                return GeminiRequestBuilder.BuildGenerateContentHttpRequest(
                    endpointUri,
                    trimmedKey,
                    GeminiRequestBuilder.SerializeToUtf8Bytes(payload));
            },
            initialIncludeThinking: true,
            initialIncludeResponseSchema: isSmartOrStyled,
            expectedOutputTokens: expectedOutputTokens,
            uploadBytes: audioData.Length,
            onStreamDecision: streamDecisionHandler,
            callerCancellationToken: cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrEmpty(response.Text))
        {
            throw GeminiServiceException.EmptyModelOutput();
        }

        OutputMode effectiveFallbackMode = skipPolishing ? OutputMode.Direct : mode;
        SinglePassResult parsed = ResponseParser.ParseResponse(
            rawText: response.Text,
            appName: appName,
            fallbackMode: effectiveFallbackMode,
            appContext: effectiveContext,
            customInstruction: safeCustom,
            isCustomInstructionExplicit: !ModeStylePreset.IsBuiltInSystemInstruction(safeCustom, effectiveFallbackMode));

        string leakGuarded = effectiveFallbackMode == OutputMode.Direct
            ? parsed.StructuredOutput
            : DeterministicTextCleaner.StripUnmentionedDictionaryDump(
                parsed.StructuredOutput,
                parsed.OriginalTranscript,
                dictionaryTerms);
        string guardedOutput = ContentFidelityGuard.ShouldFallBack(
            parsed.OriginalTranscript,
            leakGuarded,
            effectiveFallbackMode)
            ? parsed.OriginalTranscript
            : leakGuarded;

        string finalOutput = effectiveFallbackMode == OutputMode.Direct
            ? guardedOutput
            : OutputFraming.JoinChatGreeting(
                OutputFraming.StripUnspokenFraming(guardedOutput, parsed.OriginalTranscript),
                parsed.ActionTag);

        return new GeminiDictationResult(
            OriginalTranscript: parsed.OriginalTranscript,
            StructuredOutput: finalOutput,
            ActionTag: parsed.ActionTag,
            DisplayStatus: parsed.DisplayStatus,
            Usage: response.Usage);
    }

    /// <inheritdoc />
    // macOS: GeminiService.smartTransformText
    public async Task<GeminiSmartTransformResult> SmartTransformTextAsync(
        string sourceText,
        string apiKey = "",
        string modelId = GeminiModelInfo.DefaultModelId,
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        string trimmedKey = RequireTrimmedApiKey(apiKey);
        string safeSource = sourceText ?? string.Empty;
        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        string appName = string.IsNullOrEmpty(effectiveContext.AppName) ? "Active App" : effectiveContext.AppName;
        Uri endpointUri = GeminiRequestBuilder.BuildStreamGenerateContentUri(_baseUri, modelId);

        GeminiRawResponse response = await ExecuteGenerateContentWithRetryAsync(
            buildRequest: (includeThinking, includeSchema) =>
            {
                GeminiGenerateContentRequest payload = GeminiRequestBuilder.BuildSmartTransformRequest(
                    sourceText: safeSource,
                    appContext: effectiveContext,
                    dictionaryTerms: dictionaryTerms,
                    includeCursorContext: includeCursorContext,
                    enableDynamicPersona: enableDynamicPersona,
                    includeThinking: includeThinking,
                    includeResponseSchema: includeSchema);
                return GeminiRequestBuilder.BuildGenerateContentHttpRequest(
                    endpointUri,
                    trimmedKey,
                    GeminiRequestBuilder.SerializeToUtf8Bytes(payload));
            },
            initialIncludeThinking: true,
            initialIncludeResponseSchema: true,
            expectedOutputTokens: GeminiRequestBuilder.DefaultTransformExpectedOutputTokens,
            uploadBytes: 0,
            onStreamDecision: null,
            callerCancellationToken: cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrEmpty(response.Text))
        {
            throw GeminiServiceException.EmptyModelOutput();
        }

        bool allowStars = MarkdownSanitizer.ShouldAllowMarkdownStars(
            appContext: effectiveContext,
            spokenOrSourceText: safeSource);

        SinglePassResult parsed = ResponseParser.ParseResponse(
            rawText: response.Text,
            appName: appName,
            fallbackMode: OutputMode.SmartContextual,
            appContext: effectiveContext);

        string framed = OutputFraming.JoinChatGreeting(
            OutputFraming.StripUnspokenFraming(
                ResponseParser.StripJSONArtifactsIfNeeded(
                    MarkdownSanitizer.SanitizeOutput(parsed.StructuredOutput, allowMarkdownStars: allowStars),
                    allowMarkdownStars: allowStars),
                safeSource),
            parsed.ActionTag).Trim();
        string cleaned = DeterministicTextCleaner.StripUnmentionedDictionaryDump(
            framed,
            safeSource,
            dictionaryTerms);

        return new GeminiSmartTransformResult(
            TransformedText: cleaned.Length == 0 ? safeSource : cleaned,
            ActionTag: parsed.ActionTag,
            DisplayStatus: parsed.DisplayStatus,
            Usage: response.Usage);
    }

    /// <inheritdoc />
    // macOS: GeminiService.transformText
    public async Task<string> TransformTextAsync(
        string sourceText,
        OutputMode targetMode,
        string apiKey = "",
        string modelId = GeminiModelInfo.DefaultModelId,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        bool includeCursorContext = true,
        bool enableDynamicPersona = true,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        string safeSource = sourceText ?? string.Empty;
        if (targetMode == OutputMode.Direct)
        {
            return safeSource;
        }

        string trimmedKey = RequireTrimmedApiKey(apiKey);
        ActiveAppContext effectiveContext = appContext ?? ActiveAppContext.Empty;
        string safeCustom = customSystemInstruction ?? string.Empty;
        Uri endpointUri = GeminiRequestBuilder.BuildStreamGenerateContentUri(_baseUri, modelId);

        GeminiRawResponse response = await ExecuteGenerateContentWithRetryAsync(
            buildRequest: (includeThinking, _) =>
            {
                GeminiGenerateContentRequest payload = GeminiRequestBuilder.BuildTransformRequest(
                    sourceText: safeSource,
                    targetMode: targetMode,
                    customSystemInstruction: safeCustom,
                    appContext: effectiveContext,
                    dictionaryTerms: dictionaryTerms,
                    includeCursorContext: includeCursorContext,
                    enableDynamicPersona: enableDynamicPersona,
                    includeThinking: includeThinking);
                return GeminiRequestBuilder.BuildGenerateContentHttpRequest(
                    endpointUri,
                    trimmedKey,
                    GeminiRequestBuilder.SerializeToUtf8Bytes(payload));
            },
            initialIncludeThinking: true,
            initialIncludeResponseSchema: false,
            expectedOutputTokens: GeminiRequestBuilder.DefaultTransformExpectedOutputTokens,
            uploadBytes: 0,
            onStreamDecision: null,
            callerCancellationToken: cancellationToken).ConfigureAwait(false);

        bool allowStars = MarkdownSanitizer.ShouldAllowMarkdownStars(
            appContext: effectiveContext,
            customInstruction: safeCustom,
            spokenOrSourceText: safeSource,
            isCustomInstructionExplicit: !ModeStylePreset.IsBuiltInSystemInstruction(safeCustom, targetMode));

        string cleaned = DeterministicTextCleaner.StripUnmentionedDictionaryDump(
            ResponseParser.StripJSONArtifactsIfNeeded(
                MarkdownSanitizer.SanitizeOutput(response.Text, allowMarkdownStars: allowStars),
                allowMarkdownStars: allowStars).Trim(),
            safeSource,
            dictionaryTerms);

        return cleaned.Length == 0 ? safeSource : cleaned;
    }

    /// <summary>Disposes owned <see cref="SocketsHttpHandler"/> connection pools and HTTP clients.</summary>
    public void Dispose()
    {
        HandlerPool primary;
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

    private async Task<GeminiRawResponse> ExecuteGenerateContentWithRetryAsync(
        Func<bool, bool, HttpRequestMessage> buildRequest,
        bool initialIncludeThinking,
        bool initialIncludeResponseSchema,
        int expectedOutputTokens,
        int uploadBytes,
        Action<string>? onStreamDecision,
        CancellationToken callerCancellationToken)
    {
        using CancellationTokenSource totalTimeoutCts = new(
            TimeSpan.FromSeconds(PipelineDefaults.DefaultResourceTimeoutSeconds),
            _timeProvider);
        using CancellationTokenSource operationCts = CancellationTokenSource.CreateLinkedTokenSource(
            callerCancellationToken,
            totalTimeoutCts.Token);

        try
        {
            return await ExecuteHedgedAsync(
                buildRequest,
                initialIncludeThinking,
                initialIncludeResponseSchema,
                expectedOutputTokens,
                uploadBytes,
                onStreamDecision,
                operationCts.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (RetryPolicy.IsTransient(ex) && !operationCts.IsCancellationRequested)
        {
            DateTimeOffset retryStart = _timeProvider.GetUtcNow();
            EmitLog("gemini_retry", retryStart, httpStatusCode: (ex as GeminiServiceException)?.HttpStatusCode);

            TimeSpan delay = RetryPolicy.GetRetryDelay(ex);
            try
            {
                await Task.Delay(delay, _timeProvider, operationCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException oce) when (totalTimeoutCts.IsCancellationRequested && !callerCancellationToken.IsCancellationRequested)
            {
                throw GeminiServiceException.Timeout("The request exceeded the 120 second resource timeout.", oce);
            }

            using PoolLease retryLease = AcquireFreshLease();
            try
            {
                return await SendAttemptAsync(
                    buildRequest,
                    retryLease.Pool,
                    progress: null,
                    onStreamDecision,
                    includeThinking: initialIncludeThinking,
                    includeResponseSchema: initialIncludeResponseSchema,
                    attemptNumber: 2,
                    fromBackup: false,
                    operationCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException oce) when (totalTimeoutCts.IsCancellationRequested && !callerCancellationToken.IsCancellationRequested)
            {
                throw GeminiServiceException.Timeout("The request exceeded the 120 second resource timeout.", oce);
            }
            catch (Exception retryEx) when (retryEx is not OperationCanceledException)
            {
                throw NormalizeToGeminiException(retryEx);
            }
            finally
            {
                retryLease.Dispose();
                ReleaseOwnedPoolIfNotPrimary(retryLease.Pool);
            }
        }
        catch (OperationCanceledException oce) when (totalTimeoutCts.IsCancellationRequested && !callerCancellationToken.IsCancellationRequested)
        {
            throw GeminiServiceException.Timeout("The request exceeded the 120 second resource timeout.", oce);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw NormalizeToGeminiException(ex);
        }
    }

    private async Task<GeminiRawResponse> ExecuteHedgedAsync(
        Func<bool, bool, HttpRequestMessage> buildRequest,
        bool initialIncludeThinking,
        bool initialIncludeResponseSchema,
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
                includeThinking: initialIncludeThinking,
                includeResponseSchema: initialIncludeResponseSchema,
                attemptNumber: 1,
                fromBackup: false,
                operationToken).ConfigureAwait(false);
        }

        PoolLease? backupLease = null;
        bool isDedicatedBackupSlot = false;
        HedgeCoordinator.HedgeWinner<GeminiRawResponse> winner;

        try
        {
            try
            {
                winner = await HedgeCoordinator.ExecuteAsync(
                    runPrimaryAsync: (progress, ct) => SendAttemptAsync(
                        buildRequest,
                        primaryPool,
                        progress,
                        onStreamDecision,
                        includeThinking: initialIncludeThinking,
                        includeResponseSchema: initialIncludeResponseSchema,
                        attemptNumber: 1,
                        fromBackup: false,
                        ct),
                    runBackupAsync: (progress, ct) =>
                    {
                        (backupLease, isDedicatedBackupSlot) = AcquireBackupLease(primaryPool);
                        EmitLog("gemini_hedge_backup", _timeProvider.GetUtcNow());
                        return SendAttemptAsync(
                            buildRequest,
                            backupLease.Pool,
                            progress,
                            onStreamDecision,
                            includeThinking: initialIncludeThinking,
                            includeResponseSchema: initialIncludeResponseSchema,
                            attemptNumber: 1,
                            fromBackup: true,
                            ct);
                    },
                    policy: _hedgePolicy,
                    expectedOutputTokens: expectedOutputTokens,
                    uploadBytes: uploadBytes,
                    timeProvider: _timeProvider,
                    onStallCanceled: () => EmitLog("gemini_stall_cancel", _timeProvider.GetUtcNow()),
                    operationToken: operationToken).ConfigureAwait(false);
            }
            finally
            {
                primaryLease.Dispose();
                backupLease?.Dispose();
            }
        }
        catch
        {
            if (backupLease is not null)
            {
                ReleaseBackupPool(backupLease.Pool, isDedicatedBackupSlot);
            }

            throw;
        }

        if (backupLease is not null)
        {
            HandlerPool backupPool = backupLease.Pool;
            bool backupWonWhilePrimaryQuiet = winner.FromBackup
                && !winner.PrimaryHadFirstToken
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

        return winner.Response;
    }

    private async Task<GeminiRawResponse> SendAttemptAsync(
        Func<bool, bool, HttpRequestMessage> buildRequest,
        HandlerPool pool,
        HedgeCoordinator.RequestProgress? progress,
        Action<string>? onStreamDecision,
        bool includeThinking,
        bool includeResponseSchema,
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
            using HttpRequestMessage request = buildRequest(includeThinking, includeResponseSchema);
            using HttpResponseMessage response = await pool.Client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linkedCts.Token)
                .ConfigureAwait(false);

            int statusCode = (int)response.StatusCode;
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

            // macOS: HTTP 400 selective fallback removes rejected thinkingConfig / responseSchema once per rejected feature.
            if (statusCode == 400 && (includeThinking || includeResponseSchema))
            {
                (string errMsg400, _, _) = ExtractErrorDetails(nonSseBytes, "HTTP 400");
                string lowerMsg = errMsg400.ToLowerInvariant();
                bool mentionsThinking = includeThinking
                    && (lowerMsg.Contains("thinking", StringComparison.Ordinal)
                        || lowerMsg.Contains("thinkinglevel", StringComparison.Ordinal));
                bool mentionsSchema = includeResponseSchema
                    && (lowerMsg.Contains("schema", StringComparison.Ordinal)
                        || lowerMsg.Contains("responseschema", StringComparison.Ordinal)
                        || lowerMsg.Contains("response_schema", StringComparison.Ordinal)
                        || lowerMsg.Contains("propertyordering", StringComparison.Ordinal)
                        || lowerMsg.Contains("property_ordering", StringComparison.Ordinal));

                if (mentionsThinking || mentionsSchema)
                {
                    EmitLog("gemini_400_fallback", start, httpStatusCode: 400, attemptCount: attemptNumber, fromBackup: fromBackup);
                    return await SendAttemptAsync(
                        buildRequest,
                        pool,
                        progress,
                        onStreamDecision,
                        includeThinking: mentionsThinking ? false : includeThinking,
                        includeResponseSchema: mentionsSchema ? false : includeResponseSchema,
                        attemptNumber: attemptNumber,
                        fromBackup: fromBackup,
                        attemptCancellationToken: attemptCancellationToken).ConfigureAwait(false);
                }
            }

            if (statusCode < 200 || statusCode > 299)
            {
                (string errMsg, string? errStatus, string? errReason) = ExtractErrorDetails(nonSseBytes, $"HTTP {statusCode}");
                EmitLog("gemini_error", start, httpStatusCode: statusCode, attemptCount: attemptNumber, fromBackup: fromBackup);
                throw GeminiServiceException.ApiError(
                    statusCode,
                    errMsg,
                    errStatus,
                    errReason,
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
                "gemini_success",
                start,
                httpStatusCode: statusCode,
                promptTokens: finalUsage?.PromptTokenCount,
                candidateTokens: finalUsage?.CandidatesTokenCount,
                thoughtsTokens: finalUsage?.ThoughtsTokenCount,
                attemptCount: attemptNumber,
                fromBackup: fromBackup);

            return new GeminiRawResponse(finalText, finalUsage);
        }
        catch (OperationCanceledException oce) when (requestTimeoutCts.IsCancellationRequested && !attemptCancellationToken.IsCancellationRequested)
        {
            EmitLog("gemini_error", start, httpStatusCode: 408, attemptCount: attemptNumber, fromBackup: fromBackup);
            throw GeminiServiceException.Timeout("The request timed out after 90 seconds.", oce);
        }
        catch (OperationCanceledException oce) when (!attemptCancellationToken.IsCancellationRequested && HasTimeoutException(oce))
        {
            EmitLog("gemini_error", start, httpStatusCode: 408, attemptCount: attemptNumber, fromBackup: fromBackup);
            throw GeminiServiceException.Timeout("The request timed out.", oce);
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

            HandlerPool fallbackPool = _freshHandlerFactory is not null
                ? new HandlerPool(_freshHandlerFactory(), ownsHandler: _ownsFreshHandlers)
                : currentPrimary;
            return (new PoolLease(fallbackPool), false);
        }
    }

    private PoolLease AcquireFreshLease()
    {
        lock (_poolLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            HandlerPool pool = _freshHandlerFactory is not null
                ? new HandlerPool(_freshHandlerFactory(), ownsHandler: _ownsFreshHandlers)
                : _primaryPool;
            return new PoolLease(pool);
        }
    }

    private void PromoteBackupPool(HandlerPool oldPrimary, HandlerPool winningBackup)
    {
        HandlerPool? poolToRetire = null;
        lock (_poolLock)
        {
            if (_disposed)
            {
                return;
            }

            if (ReferenceEquals(_backupPool, winningBackup))
            {
                _backupInUse = false;
                if (_freshHandlerFactory is not null)
                {
                    _backupPool = new HandlerPool(_freshHandlerFactory(), ownsHandler: _ownsFreshHandlers);
                }
                else
                {
                    _backupPool = null;
                }
            }

            if (ReferenceEquals(_primaryPool, oldPrimary))
            {
                _primaryPool = winningBackup;
                poolToRetire = oldPrimary;
            }
            else if (!ReferenceEquals(_primaryPool, winningBackup) && !ReferenceEquals(_backupPool, winningBackup))
            {
                poolToRetire = winningBackup;
            }
        }

        EmitLog("gemini_pool_promoted", _timeProvider.GetUtcNow(), fromBackup: true);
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
        _logSink(new GeminiLogEvent(
            EventName: eventName,
            DurationMs: elapsedMs,
            HttpStatusCode: httpStatusCode,
            PromptTokens: promptTokens,
            CandidateTokens: candidateTokens,
            ThoughtsTokens: thoughtsTokens,
            AttemptCount: attemptCount,
            FromBackup: fromBackup));
    }

    private static string TrimApiKey(string? apiKey) =>
        string.IsNullOrWhiteSpace(apiKey) ? string.Empty : apiKey.Trim();

    private static string RequireTrimmedApiKey(string? apiKey)
    {
        string trimmed = TrimApiKey(apiKey);
        if (trimmed.Length == 0)
        {
            throw GeminiServiceException.MissingApiKey();
        }

        return trimmed;
    }

    private static GeminiServiceException NormalizeToGeminiException(Exception ex)
    {
        if (ex is GeminiServiceException serviceEx)
        {
            return serviceEx;
        }

        if (HasTimeoutException(ex))
        {
            return GeminiServiceException.Timeout("The request timed out.", ex);
        }

        if (ex is HttpRequestException httpEx && httpEx.StatusCode is System.Net.HttpStatusCode statusCode)
        {
            return GeminiServiceException.ApiError((int)statusCode, httpEx.Message, innerException: ex);
        }

        return GeminiServiceException.NetworkError(ex.Message, ex);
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

    // macOS: GeminiService.decodeModels
    private static List<string> DecodeModels(byte[] utf8Json)
    {
        try
        {
            ModelsListPayload? payload = JsonSerializer.Deserialize(utf8Json, GeminiJsonContext.Default.ModelsListPayload);
            if (payload?.Models is null || payload.Models.Count == 0)
            {
                return [];
            }

            List<string> modelIds = [];
            foreach (ModelEntryPayload entry in payload.Models)
            {
                if (string.IsNullOrEmpty(entry.Name))
                {
                    continue;
                }

                modelIds.Add(entry.Name.Replace("models/", string.Empty, StringComparison.Ordinal));
            }

            return modelIds;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static (string Message, string? ErrorStatus, string? ErrorReason) ExtractErrorDetails(
        byte[] utf8Data,
        string fallbackMessage)
    {
        (string? extractedMessage, string? errorStatus, string? errorReason) = GeminiStreamParser.ExtractErrorDetails(utf8Data);
        string message = string.IsNullOrWhiteSpace(extractedMessage) ? fallbackMessage : extractedMessage;
        return (message, errorStatus, errorReason);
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

    private sealed record GeminiRawResponse(string Text, GeminiUsageMetadata? Usage);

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
}
