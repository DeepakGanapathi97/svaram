using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Abstract interface for isolated open-source GGUF speech and text inference workers on Windows.</summary>
// macOS: LocalEngineProviding
public interface ILocalEngineSupervisor
{
    /// <summary>Gets whether the bundled <c>svaram-engine</c> executable is present next to the app.</summary>
    bool IsEngineBinaryAvailable { get; }

    /// <summary>Gets whether the bundled <c>llama-completion</c> executable is present next to the app.</summary>
    bool IsLocalLlmExecutableAvailable { get; }

    /// <summary>Transcribes WAV PCM audio locally using <c>svaram-engine</c> and optional Silero VAD chunking.</summary>
    Task<LocalAudioSpeechResult> TranscribeAudioAsync(
        ReadOnlyMemory<byte> wavData,
        string modelPath,
        string? vadModelPath = null,
        string? language = null,
        CancellationToken cancellationToken = default);

    /// <summary>Formats dictated text locally using a downloaded GGUF instruction model and <c>llama-completion</c>.</summary>
    Task<(string FormattedText, string ActionTag)> FormatWithLocalLlmAsync(
        string sourceText,
        string modelPath,
        OutputMode targetMode,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        CancellationToken cancellationToken = default);

    /// <summary>Updates when the speech worker unloads model weights from memory after dictation finishes.</summary>
    Task UpdateUnloadTimeoutAsync(EngineUnloadTimeout timeout);

    /// <summary>Unloads and shuts down the persistent local inference worker immediately.</summary>
    Task UnloadImmediatelyAsync();
}

internal sealed record WorkerCommandRequest(
    [property: JsonPropertyName("cmd")] string Cmd,
    [property: JsonPropertyName("path")] string? Path = null,
    [property: JsonPropertyName("backend")] string? Backend = null,
    [property: JsonPropertyName("wav_path")] string? WavPath = null,
    [property: JsonPropertyName("language")] string? Language = null);

internal sealed record WorkerCommandResponse(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("code")] int? Code = null,
    [property: JsonPropertyName("error")] string? Error = null,
    [property: JsonPropertyName("text")] string? Text = null,
    [property: JsonPropertyName("language")] string? Language = null,
    [property: JsonPropertyName("backend")] string? Backend = null);

[JsonSourceGenerationOptions(
    GenerationMode = JsonSourceGenerationMode.Metadata,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(WorkerCommandRequest))]
[JsonSerializable(typeof(WorkerCommandResponse))]
internal sealed partial class WorkerIpcJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Supervises the isolated <c>svaram-engine.exe</c> (<c>transcribe.cpp</c> + Silero VAD) child process
/// and isolated <c>llama-completion.exe</c> (<c>llama.cpp</c>) runner in <c>Helpers\</c>.
/// Guarantees automatic GPU-to-CPU fallback and immediate memory reclaim on unload.
/// </summary>
// macOS: LocalEngineSupervisor
public sealed class LocalEngineSupervisor : ILocalEngineSupervisor, IDisposable
{
    private sealed class WorkerBackendRetryException(string message) : Exception(message);

    private readonly string? _customEngineBinaryPath;
    private readonly string? _customLlamaBinaryPath;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _workerGate = new(1, 1);
    private readonly Lock _timerLock = new();

    private ITimer? _idleUnloadTimer;
    private EngineUnloadTimeout _unloadTimeout = EngineUnloadTimeout.Minutes5;
    private Process? _workerProcess;
    private StreamWriter? _stdinWriter;
    private StreamReader? _stdoutReader;
    private bool _forceCpuBackendForSession;
    private string? _activeAsrModelPath;
    private string? _activeVadModelPath;
    private bool _disposed;

    /// <summary>Initializes a new local engine supervisor with optional explicit helper executable paths.</summary>
    public LocalEngineSupervisor(
        string? engineBinaryPath = null,
        string? llamaBinaryPath = null,
        TimeProvider? timeProvider = null)
    {
        _customEngineBinaryPath = string.IsNullOrWhiteSpace(engineBinaryPath) ? null : engineBinaryPath;
        _customLlamaBinaryPath = string.IsNullOrWhiteSpace(llamaBinaryPath) ? null : llamaBinaryPath;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public bool IsEngineBinaryAvailable => ResolveEngineExecutablePath() is not null;

    /// <inheritdoc />
    public bool IsLocalLlmExecutableAvailable => ResolveLlamaExecutablePath() is not null;

    internal string? ResolveEngineExecutablePath()
    {
        if (_customEngineBinaryPath is not null && File.Exists(_customEngineBinaryPath))
        {
            return _customEngineBinaryPath;
        }

        string exeName = OperatingSystem.IsWindows() ? "svaram-engine.exe" : "svaram-engine";
        return LocateHelperExecutable(exeName, Path.Combine("Helpers", exeName));
    }

    internal string? ResolveLlamaExecutablePath()
    {
        if (_customLlamaBinaryPath is not null && File.Exists(_customLlamaBinaryPath))
        {
            return _customLlamaBinaryPath;
        }

        string exeName = OperatingSystem.IsWindows() ? "llama-completion.exe" : "llama-completion";
        return LocateHelperExecutable(
            Path.Combine("Helpers", "llama", exeName),
            Path.Combine("Helpers", exeName),
            Path.Combine("llama", exeName),
            exeName);
    }

    private static string? LocateHelperExecutable(params string[] relativeCandidates)
    {
        string baseDir = AppContext.BaseDirectory;
        foreach (string rel in relativeCandidates)
        {
            string full = Path.GetFullPath(Path.Combine(baseDir, rel));
            if (File.Exists(full))
            {
                return full;
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async Task UpdateUnloadTimeoutAsync(EngineUnloadTimeout timeout)
    {
        _unloadTimeout = timeout;
        await ScheduleIdleUnloadIfNeededAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task UnloadImmediatelyAsync()
    {
        StopIdleUnloadTimer();
        await _workerGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await TerminateWorkerGracefullyLockedAsync().ConfigureAwait(false);
        }
        finally
        {
            _workerGate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<LocalAudioSpeechResult> TranscribeAudioAsync(
        ReadOnlyMemory<byte> wavData,
        string modelPath,
        string? vadModelPath = null,
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        StopIdleUnloadTimer();

        string enginePath = ResolveEngineExecutablePath()
            ?? throw LocalEngineException.HelperBinaryMissing("svaram-engine");
        if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
        {
            throw LocalEngineException.ModelNotDownloaded(
                string.IsNullOrWhiteSpace(modelPath) ? "Open Source Speech Model" : Path.GetFileNameWithoutExtension(modelPath));
        }

        string tempWavPath = Path.Combine(Path.GetTempPath(), $"svaram_local_asr_{Guid.NewGuid():N}.wav");
        await File.WriteAllBytesAsync(tempWavPath, wavData, cancellationToken).ConfigureAwait(false);

        try
        {
            await _workerGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                try
                {
                    return await ExecuteTranscriptionAttemptLockedAsync(
                        enginePath,
                        tempWavPath,
                        modelPath,
                        vadModelPath,
                        language,
                        _forceCpuBackendForSession ? "cpu" : "auto",
                        cancellationToken).ConfigureAwait(false);
                }
                catch (WorkerBackendRetryException) when (!_forceCpuBackendForSession)
                {
                    _forceCpuBackendForSession = true;
                    KillWorkerImmediatelyLocked();
                    return await ExecuteTranscriptionAttemptLockedAsync(
                        enginePath,
                        tempWavPath,
                        modelPath,
                        vadModelPath,
                        language,
                        "cpu",
                        cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                _workerGate.Release();
            }
        }
        finally
        {
            TryDeletePath(tempWavPath, isDirectory: false);
        }
    }

    /// <inheritdoc />
    public async Task<(string FormattedText, string ActionTag)> FormatWithLocalLlmAsync(
        string sourceText,
        string modelPath,
        OutputMode targetMode,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        string trimmed = (sourceText ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return (string.Empty, targetMode.GetTitle());
        }

        if (targetMode == OutputMode.Direct)
        {
            return (trimmed, OutputMode.Direct.GetTitle());
        }

        string llamaPath = ResolveLlamaExecutablePath()
            ?? throw LocalEngineException.HelperBinaryMissing("llama-completion");
        if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
        {
            throw LocalEngineException.ModelNotDownloaded(
                string.IsNullOrWhiteSpace(modelPath) ? "Open Source LLM" : Path.GetFileNameWithoutExtension(modelPath));
        }

        (string systemPrompt, string userPrompt) = LocalTextPromptHelper.BuildSystemAndUserPrompts(
            sourceText: trimmed,
            targetMode: targetMode,
            customSystemInstruction: customSystemInstruction,
            appContext: appContext,
            dictionaryTerms: dictionaryTerms);

        string tmpDir = Path.Combine(Path.GetTempPath(), $"svaram_llm_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmpDir);
        string sysFile = Path.Combine(tmpDir, "system.txt");
        string usrFile = Path.Combine(tmpDir, "user.txt");

        try
        {
            await File.WriteAllTextAsync(sysFile, systemPrompt, new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
            await File.WriteAllTextAsync(usrFile, userPrompt, new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);

            string rawOutput = await RunLlamaCompletionAsync(
                llamaPath,
                modelPath,
                sysFile,
                usrFile,
                cancellationToken).ConfigureAwait(false);

            (string formattedText, string actionTag) = LocalTextPromptHelper.ParseFormattedOutput(
                rawResponse: rawOutput,
                sourceText: trimmed,
                targetMode: targetMode,
                appContext: appContext,
                customInstruction: customSystemInstruction,
                dictionaryTerms: dictionaryTerms);

            if (formattedText.Length == 0)
            {
                throw new LocalEngineException("Local language model returned empty output.");
            }

            return (formattedText, actionTag);
        }
        finally
        {
            TryDeletePath(tmpDir, isDirectory: true);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopIdleUnloadTimer();
        lock (_timerLock)
        {
            _idleUnloadTimer?.Dispose();
            _idleUnloadTimer = null;
        }

        KillWorkerImmediatelyLocked();
        _workerGate.Dispose();
    }

    private async Task<LocalAudioSpeechResult> ExecuteTranscriptionAttemptLockedAsync(
        string enginePath,
        string wavPath,
        string modelPath,
        string? vadModelPath,
        string? language,
        string backend,
        CancellationToken cancellationToken)
    {
        await EnsureWorkerRunningLockedAsync(enginePath, cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(vadModelPath)
            && File.Exists(vadModelPath)
            && !string.Equals(_activeVadModelPath, vadModelPath, StringComparison.Ordinal))
        {
            WorkerCommandResponse vadResp = await SendCommandLockedAsync(
                new WorkerCommandRequest("load_vad", Path: vadModelPath),
                TimeSpan.FromSeconds(30),
                cancellationToken).ConfigureAwait(false);
            if (vadResp.Ok)
            {
                _activeVadModelPath = vadModelPath;
            }
        }

        if (!string.Equals(_activeAsrModelPath, modelPath, StringComparison.Ordinal))
        {
            WorkerCommandResponse loadResp = await SendCommandLockedAsync(
                new WorkerCommandRequest("load_asr", Path: modelPath, Backend: backend),
                TimeSpan.FromSeconds(180),
                cancellationToken).ConfigureAwait(false);
            if (!loadResp.Ok)
            {
                int code = loadResp.Code ?? -1;
                string message = loadResp.Error ?? "Failed loading GGUF model";
                if (string.Equals(backend, "auto", StringComparison.Ordinal) && code == 8)
                {
                    throw new WorkerBackendRetryException(message);
                }

                throw new LocalEngineException(message);
            }

            _activeAsrModelPath = modelPath;
        }

        WorkerCommandResponse runResp = await SendCommandLockedAsync(
            new WorkerCommandRequest(
                "transcribe_wav",
                WavPath: wavPath,
                Language: string.IsNullOrWhiteSpace(language) ? null : language.Trim()),
            TimeSpan.FromSeconds(180),
            cancellationToken).ConfigureAwait(false);
        if (!runResp.Ok)
        {
            int code = runResp.Code ?? -1;
            string message = runResp.Error ?? "Local speech decoding failed";
            if (string.Equals(backend, "auto", StringComparison.Ordinal) && code == 8)
            {
                throw new WorkerBackendRetryException(message);
            }

            throw new LocalEngineException(message);
        }

        string rawText = (runResp.Text ?? string.Empty).Trim();
        if (rawText.Length == 0)
        {
            throw LocalEngineException.EmptyTranscript();
        }

        string? detectedLanguage = string.IsNullOrWhiteSpace(runResp.Language) ? null : runResp.Language.Trim();
        string activeBackend = string.IsNullOrWhiteSpace(runResp.Backend) ? backend : runResp.Backend.Trim();
        await ScheduleIdleUnloadIfNeededAsync().ConfigureAwait(false);

        return new LocalAudioSpeechResult(
            Transcript: rawText,
            DetectedLanguage: detectedLanguage,
            ProviderLabel: $"Open Source ({activeBackend.ToUpperInvariant()})");
    }

    private async Task EnsureWorkerRunningLockedAsync(string enginePath, CancellationToken cancellationToken)
    {
        if (_workerProcess is { HasExited: false } && _stdinWriter is not null && _stdoutReader is not null)
        {
            return;
        }

        KillWorkerImmediatelyLocked();

        ProcessStartInfo startInfo = new()
        {
            FileName = enginePath,
            WorkingDirectory = Path.GetDirectoryName(enginePath) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        Process process = new() { StartInfo = startInfo };
        process.ErrorDataReceived += static (_, _) => { };
        if (!process.Start())
        {
            process.Dispose();
            throw new LocalEngineException("Could not start local speech engine worker.");
        }

        process.BeginErrorReadLine();
        _workerProcess = process;
        _stdinWriter = process.StandardInput;
        _stdinWriter.AutoFlush = true;
        _stdoutReader = process.StandardOutput;
        _activeAsrModelPath = null;
        _activeVadModelPath = null;

        WorkerCommandResponse ping = await SendCommandLockedAsync(
            new WorkerCommandRequest("ping"),
            TimeSpan.FromSeconds(15),
            cancellationToken).ConfigureAwait(false);
        if (!ping.Ok)
        {
            KillWorkerImmediatelyLocked();
            throw new LocalEngineException("svaram-engine failed handshake.");
        }
    }

    private async Task<WorkerCommandResponse> SendCommandLockedAsync(
        WorkerCommandRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (_workerProcess is null || _workerProcess.HasExited || _stdinWriter is null || _stdoutReader is null)
        {
            throw new LocalEngineException("Local inference worker is not running.");
        }

        string line = JsonSerializer.Serialize(request, WorkerIpcJsonContext.Default.WorkerCommandRequest);
        await _stdinWriter.WriteLineAsync(line.AsMemory(), cancellationToken).ConfigureAwait(false);

        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        string? responseLine;
        try
        {
            responseLine = await _stdoutReader.ReadLineAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new WorkerBackendRetryException($"Local inference worker timed out after {(int)timeout.TotalSeconds}s.");
        }

        if (responseLine is null)
        {
            throw new WorkerBackendRetryException("Local inference worker exited unexpectedly.");
        }

        try
        {
            WorkerCommandResponse? parsed = JsonSerializer.Deserialize(
                responseLine,
                WorkerIpcJsonContext.Default.WorkerCommandResponse);
            return parsed ?? throw new LocalEngineException("Malformed response from local inference worker.");
        }
        catch (JsonException)
        {
            throw new LocalEngineException("Malformed response from local inference worker.");
        }
    }

    private static async Task<string> RunLlamaCompletionAsync(
        string executablePath,
        string modelPath,
        string systemPromptFile,
        string userPromptFile,
        CancellationToken cancellationToken)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = executablePath,
            WorkingDirectory = Path.GetDirectoryName(executablePath) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        string[] args =
        [
            "-m", modelPath,
            "-sysf", systemPromptFile,
            "-f", userPromptFile,
            "-st",
            "--no-display-prompt",
            "--no-warmup",
            "--reasoning", "off",
            "--reasoning-budget", "0",
            "-n", "1024",
            "--temp", "0.2",
            "--log-disable",
        ];
        foreach (string arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using Process process = new() { StartInfo = startInfo };
        if (!process.Start())
        {
            throw new LocalEngineException("Could not start local language model process.");
        }

        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
            }

            throw;
        }

        string stdout = (await stdoutTask.ConfigureAwait(false)).Trim();
        string stderr = (await stderrTask.ConfigureAwait(false)).Trim();

        if (process.ExitCode != 0 && stdout.Length == 0)
        {
            string detail = stderr.Length == 0 ? $"exit code {process.ExitCode}" : stderr;
            throw new LocalEngineException($"Local LLM failed: {detail}");
        }

        return stdout;
    }

    private async Task ScheduleIdleUnloadIfNeededAsync()
    {
        if (_disposed)
        {
            return;
        }

        TimeSpan? delay = _unloadTimeout.GetIdleDelay();
        if (delay is null)
        {
            StopIdleUnloadTimer();
            return;
        }

        if (delay.Value <= TimeSpan.Zero)
        {
            StopIdleUnloadTimer();
            await TerminateWorkerGracefullyAsync().ConfigureAwait(false);
            return;
        }

        lock (_timerLock)
        {
            if (_disposed)
            {
                return;
            }

            if (_idleUnloadTimer is null)
            {
                _idleUnloadTimer = _timeProvider.CreateTimer(
                    static state => _ = ((LocalEngineSupervisor)state!).UnloadImmediatelyAsync(),
                    this,
                    delay.Value,
                    Timeout.InfiniteTimeSpan);
            }
            else
            {
                _idleUnloadTimer.Change(delay.Value, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void StopIdleUnloadTimer()
    {
        lock (_timerLock)
        {
            _idleUnloadTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    private async Task TerminateWorkerGracefullyAsync()
    {
        if (!await _workerGate.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            await TerminateWorkerGracefullyLockedAsync().ConfigureAwait(false);
        }
        finally
        {
            _workerGate.Release();
        }
    }

    private async Task TerminateWorkerGracefullyLockedAsync()
    {
        if (_workerProcess is { HasExited: false } && _stdinWriter is not null)
        {
            try
            {
                await _stdinWriter.WriteLineAsync("{\"cmd\":\"unload\"}").ConfigureAwait(false);
                _stdinWriter.Close();
            }
            catch
            {
            }
        }

        KillWorkerImmediatelyLocked();
    }

    private void KillWorkerImmediatelyLocked()
    {
        try
        {
            _stdinWriter?.Dispose();
        }
        catch
        {
        }

        try
        {
            _stdoutReader?.Dispose();
        }
        catch
        {
        }

        if (_workerProcess is { } process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
            }

            process.Dispose();
        }

        _stdinWriter = null;
        _stdoutReader = null;
        _workerProcess = null;
        _activeAsrModelPath = null;
        _activeVadModelPath = null;
    }

    private static void TryDeletePath(string path, bool isDirectory)
    {
        try
        {
            if (isDirectory)
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, recursive: true);
                }
            }
            else if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }
}
