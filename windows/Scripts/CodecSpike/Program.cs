using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Models;

namespace CodecSpike;

internal static class Program
{
    private static readonly string[] DictionaryTerms =
    [
        "Svaram",
        "Concentus",
        "Gemini 3.5 Flash-Lite",
        "Supabase",
        "prepone",
        "lakh",
        "crore",
        "IST",
    ];

    public static async Task<int> Main(string[] args)
    {
        bool dryRun = false;
        bool reportOnly = false;
        int spacingMs = 1300;
        string? explicitSpikeDir = null;

        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--dry-run", StringComparison.OrdinalIgnoreCase))
            {
                dryRun = true;
            }
            else if (string.Equals(args[i], "--report-only", StringComparison.OrdinalIgnoreCase))
            {
                reportOnly = true;
            }
            else if (string.Equals(args[i], "--spacing-ms", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                if (int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) && parsed >= 0)
                {
                    spacingMs = parsed;
                    i++;
                }
            }
            else if (string.Equals(args[i], "--dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                explicitSpikeDir = args[i + 1];
                i++;
            }
        }

        string spikeDir = ResolveSpikeDirectory(explicitSpikeDir);
        string clipsDir = Path.Combine(spikeDir, "clips");

        if (reportOnly)
        {
            string savedResultsPath = Path.Combine(clipsDir, "results.json");
            if (!File.Exists(savedResultsPath))
            {
                Console.Error.WriteLine($"Missing saved results at '{savedResultsPath}'.");
                return 1;
            }

            byte[] savedBytes = await File.ReadAllBytesAsync(savedResultsPath).ConfigureAwait(false);
            SpikeReportDocument savedDoc = JsonSerializer.Deserialize(savedBytes, SpikeJsonContext.Default.SpikeReportDocument)
                ?? throw new InvalidOperationException("Failed to deserialize clips/results.json.");

            string regeneratedPath = Path.Combine(spikeDir, "README.md");
            await File.WriteAllTextAsync(regeneratedPath, SpikeReportMarkdown.Build(savedDoc), new UTF8Encoding(false)).ConfigureAwait(false);
            Console.WriteLine($"==> Regenerated {regeneratedPath} from {savedResultsPath}");
            return 0;
        }

        string manifestPath = Path.Combine(clipsDir, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            Console.Error.WriteLine($"Missing manifest at '{manifestPath}'. Run generate_clips.sh first.");
            return 1;
        }

        byte[] manifestJson = await File.ReadAllBytesAsync(manifestPath).ConfigureAwait(false);
        SpikeClipManifest manifest = JsonSerializer.Deserialize(manifestJson, SpikeJsonContext.Default.SpikeClipManifest)
            ?? throw new InvalidOperationException("Failed to deserialize clips/manifest.json.");

        if (manifest.Clips.Count == 0)
        {
            Console.Error.WriteLine("clips/manifest.json contains zero clips.");
            return 1;
        }

        Console.WriteLine($"==> CodecSpike: loaded {manifest.Clips.Count} clips from {clipsDir}");
        // Warm up Concentus JIT so the first clip's encode timing reflects steady-state throughput.
        _ = OpusOggEncoder.EncodeWavToOggOpus(WavCodec.BuildWav(new short[320]));

        List<ClipEncodingSummary> encodings = [];
        Dictionary<string, (byte[] Wav, byte[] Ogg, byte[] Aac, double DurationSeconds)> audioByClip = new(StringComparer.Ordinal);

        foreach (SpikeClipEntry clip in manifest.Clips)
        {
            string wavPath = Path.Combine(clipsDir, clip.WavFile);
            string aacPath = Path.Combine(clipsDir, clip.AacFile);
            string oggPath = Path.Combine(clipsDir, clip.OggFile);

            byte[] wavBytes = await File.ReadAllBytesAsync(wavPath).ConfigureAwait(false);
            byte[] aacBytes = await File.ReadAllBytesAsync(aacPath).ConfigureAwait(false);
            double wavDuration = WavCodec.PcmDurationSeconds(wavBytes) ?? clip.DurationSeconds;
            bool audible = PcmSpeechCheck.HasAudibleSpeech(wavBytes);

            (byte[] oggBytes, double encodeMs, int inputSamples) = OpusOggEncoder.EncodeWavToOggOpus(wavBytes);
            await File.WriteAllBytesAsync(oggPath, oggBytes).ConfigureAwait(false);
            int decodedSamples = OpusOggEncoder.VerifyRoundTripDecode(oggBytes);

            double oggRatio = oggBytes.Length > 0 ? (double)wavBytes.Length / oggBytes.Length : 0.0;
            double aacRatio = aacBytes.Length > 0 ? (double)wavBytes.Length / aacBytes.Length : 0.0;

            encodings.Add(new ClipEncodingSummary(
                Id: clip.Id,
                Category: clip.Category,
                Voice: clip.Voice,
                DurationSeconds: wavDuration,
                WavBytes: wavBytes.Length,
                OggBytes: oggBytes.Length,
                AacBytes: aacBytes.Length,
                OggEncodeMs: encodeMs,
                OggCompressionRatio: oggRatio,
                AacCompressionRatio: aacRatio,
                InputSamples: inputSamples,
                DecodedOggSamples: decodedSamples,
                HasAudibleSpeech: audible,
                ReferenceText: clip.ReferenceText));

            audioByClip[clip.Id] = (wavBytes, oggBytes, aacBytes, wavDuration);

            Console.WriteLine(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "  [encode] {0,-22} dur={1,5:F2}s wav={2,7}B ogg={3,6}B ({4,4:F1}x, {5,5:F1}ms, dec={6}smp) aac={7,6}B ({8,4:F1}x) vad={9}",
                    clip.Id,
                    wavDuration,
                    wavBytes.Length,
                    oggBytes.Length,
                    oggRatio,
                    encodeMs,
                    decodedSamples,
                    aacBytes.Length,
                    aacRatio,
                    audible));
        }

        if (dryRun)
        {
            Console.WriteLine("==> Dry run complete (--dry-run set; skipped live network calls).");
            return 0;
        }

        FileOrEnvClientKeyProvider keyProvider = new();
        AttemptRecorder recorder = new();
        List<ComposeLogEvent> logEvents = [];
        Lock logLock = new();

        using SocketsHttpHandler primarySockets = TimingDelegatingHandler.CreateSocketsHandler();
        using SocketsHttpHandler backupSockets = TimingDelegatingHandler.CreateSocketsHandler();
        using TimingDelegatingHandler primaryHandler = new(primarySockets, recorder);
        using TimingDelegatingHandler backupHandler = new(backupSockets, recorder);
        List<IDisposable> extraHandlers = [];

        HttpMessageHandler CreateFreshHandler()
        {
            SocketsHttpHandler sockets = TimingDelegatingHandler.CreateSocketsHandler();
            TimingDelegatingHandler wrapped = new(sockets, recorder);
            lock (logLock)
            {
                extraHandlers.Add(wrapped);
                extraHandlers.Add(sockets);
            }

            return wrapped;
        }

        using ComposeClient client = new(
            primaryHandler: primaryHandler,
            backupHandler: backupHandler,
            freshHandlerFactory: CreateFreshHandler,
            clientKeyProvider: keyProvider,
            hedgePolicy: HedgePolicy.Default,
            logSink: evt =>
            {
                lock (logLock)
                {
                    logEvents.Add(evt);
                }
            });

        try
        {
            Console.WriteLine("==> Prewarming Svaram Cloud compose connection...");
            await client.PrewarmConnectionAsync(CancellationToken.None).ConfigureAwait(false);
            await Task.Delay(500).ConfigureAwait(false);

            List<LiveComposeMeasurement> liveRuns = [];
            (string Codec, string Mime)[] codecDefs =
            [
                ("wav", "audio/wav"),
                ("ogg", "audio/ogg"),
                ("aac", "audio/aac"),
            ];

            int callNumber = 0;
            int totalCalls = manifest.Clips.Count * codecDefs.Length * 2;

            for (int clipIdx = 0; clipIdx < manifest.Clips.Count; clipIdx++)
            {
                SpikeClipEntry clip = manifest.Clips[clipIdx];
                (byte[] wav, byte[] ogg, byte[] aac, double duration) = audioByClip[clip.Id];

                for (int offset = 0; offset < codecDefs.Length; offset++)
                {
                    (string codec, string mime) = codecDefs[(clipIdx + offset) % codecDefs.Length];
                    byte[] payload = codec switch
                    {
                        "wav" => wav,
                        "ogg" => ogg,
                        "aac" => aac,
                        _ => throw new InvalidOperationException(),
                    };

                    foreach (OutputMode mode in new[] { OutputMode.Direct, OutputMode.Polish })
                    {
                        callNumber++;
                        LiveComposeMeasurement measurement = await RunSingleComposeCallAsync(
                            client,
                            recorder,
                            logEvents,
                            logLock,
                            clip.Id,
                            codec,
                            mime,
                            payload,
                            duration,
                            mode,
                            CancellationToken.None).ConfigureAwait(false);
                        liveRuns.Add(measurement);

                        string statusText = measurement.Error is null
                            ? string.Format(
                                CultureInfo.InvariantCulture,
                                "ttfb={0,6:F0}ms ttft={1,6}ms total={2,6:F0}ms body={3,7}B in={4} out={5} thk={6} att={7}{8}",
                                measurement.TtfbMs,
                                measurement.TtftMs.HasValue ? measurement.TtftMs.Value.ToString("F0", CultureInfo.InvariantCulture) : "  n/a",
                                measurement.TotalMs,
                                measurement.JsonBodyBytes,
                                measurement.PromptTokens,
                                measurement.CandidateTokens,
                                measurement.ThoughtsTokens,
                                measurement.AttemptCount,
                                measurement.FromBackup ? " [BACKUP]" : string.Empty)
                            : $"ERROR: {measurement.Error}";

                        Console.WriteLine($"  [{callNumber,2}/{totalCalls}] {clip.Id,-22} {codec,-3} {mode,-6} {statusText}");

                        if (callNumber < totalCalls && spacingMs > 0)
                        {
                            await Task.Delay(spacingMs).ConfigureAwait(false);
                        }
                    }
                }
            }

            List<ClipWordDiffSummary> diffs = BuildWordDiffs(manifest.Clips, liveRuns);

            SpikeReportDocument reportDoc = new(
                GeneratedAtUtc: DateTimeOffset.UtcNow,
                EndpointBaseUri: client.BaseUri.AbsoluteUri,
                DotNetVersion: Environment.Version.ToString(),
                RuntimeOs: RuntimeInformation.OSDescription,
                RuntimeArch: RuntimeInformation.ProcessArchitecture.ToString(),
                SpacingMs: spacingMs,
                Encodings: encodings,
                LiveRuns: liveRuns,
                Diffs: diffs);

            string resultsJsonPath = Path.Combine(clipsDir, "results.json");
            byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(reportDoc, SpikeJsonContext.Default.SpikeReportDocument);
            await File.WriteAllBytesAsync(resultsJsonPath, jsonBytes).ConfigureAwait(false);

            string readmePath = Path.Combine(spikeDir, "README.md");
            string markdown = SpikeReportMarkdown.Build(reportDoc);
            await File.WriteAllTextAsync(readmePath, markdown, new UTF8Encoding(false)).ConfigureAwait(false);

            Console.WriteLine($"==> Wrote results JSON (gitignored) to {resultsJsonPath}");
            Console.WriteLine($"==> Wrote markdown report to {readmePath}");
            return liveRuns.Any(r => r.Error is not null) ? 2 : 0;
        }
        finally
        {
            foreach (IDisposable disposable in extraHandlers)
            {
                disposable.Dispose();
            }
        }
    }

    private static async Task<LiveComposeMeasurement> RunSingleComposeCallAsync(
        ComposeClient client,
        AttemptRecorder recorder,
        List<ComposeLogEvent> logEvents,
        Lock logLock,
        string clipId,
        string codec,
        string mimeType,
        byte[] audioBytes,
        double durationSeconds,
        OutputMode mode,
        CancellationToken cancellationToken)
    {
        recorder.SnapshotAndClear();
        int logCountBefore;
        lock (logLock)
        {
            logCountBefore = logEvents.Count;
        }

        long startTs = Stopwatch.GetTimestamp();
        bool skipPolishing = mode == OutputMode.Direct;
        string modeLabel = mode == OutputMode.Direct ? "Direct" : "Polish";

        try
        {
            ComposeDictationResult result = await client.ProcessAudioAsync(
                audioData: audioBytes,
                audioDurationSeconds: durationSeconds,
                mimeType: mimeType,
                speechDurationSeconds: durationSeconds,
                mode: mode,
                skipPolishing: skipPolishing,
                customSystemInstruction: string.Empty,
                appContext: ActiveAppContext.Empty,
                dictionaryTerms: DictionaryTerms,
                includeCursorContext: true,
                enableDynamicPersona: true,
                onStatusUpdate: null,
                cancellationToken: cancellationToken).ConfigureAwait(false);

            double totalMs = Stopwatch.GetElapsedTime(startTs).TotalMilliseconds;
            IReadOnlyList<AttemptTiming> attempts = recorder.SnapshotAndClear();
            List<ComposeLogEvent> callLogs;
            lock (logLock)
            {
                callLogs = logEvents.Skip(logCountBefore).ToList();
            }

            ComposeLogEvent? successEvent = callLogs.LastOrDefault(e => string.Equals(e.EventName, "compose_success", StringComparison.Ordinal));
            bool fromBackup = successEvent?.FromBackup ?? false;
            bool hadRetry = callLogs.Any(e => string.Equals(e.EventName, "compose_retry", StringComparison.Ordinal));

            AttemptTiming? winner = attempts.LastOrDefault(a => a.Completed && a.HttpStatusCode is >= 200 and <= 299)
                ?? attempts.LastOrDefault(a => a.HttpStatusCode is >= 200 and <= 299)
                ?? (attempts.Count > 0 ? attempts[^1] : null);

            return new LiveComposeMeasurement(
                ClipId: clipId,
                Codec: codec,
                MimeType: mimeType,
                Mode: modeLabel,
                RawAudioBytes: audioBytes.Length,
                JsonBodyBytes: winner?.JsonBodyBytes ?? 0,
                TtfbMs: winner?.TtfbMs ?? totalMs,
                TtftMs: winner?.TtftMs,
                TotalMs: totalMs,
                PromptTokens: result.Usage?.PromptTokenCount ?? 0,
                CandidateTokens: result.Usage?.CandidatesTokenCount ?? 0,
                ThoughtsTokens: result.Usage?.ThoughtsTokenCount ?? 0,
                AttemptCount: attempts.Count,
                FromBackup: fromBackup,
                HadRetry: hadRetry,
                PromptVersion: result.PromptVersion ?? winner?.PromptVersion,
                OriginalTranscript: result.OriginalTranscript,
                StructuredOutput: result.StructuredOutput,
                Error: null);
        }
        catch (Exception ex)
        {
            double totalMs = Stopwatch.GetElapsedTime(startTs).TotalMilliseconds;
            IReadOnlyList<AttemptTiming> attempts = recorder.SnapshotAndClear();
            AttemptTiming? last = attempts.Count > 0 ? attempts[^1] : null;
            return new LiveComposeMeasurement(
                ClipId: clipId,
                Codec: codec,
                MimeType: mimeType,
                Mode: modeLabel,
                RawAudioBytes: audioBytes.Length,
                JsonBodyBytes: last?.JsonBodyBytes ?? 0,
                TtfbMs: last?.TtfbMs ?? totalMs,
                TtftMs: last?.TtftMs,
                TotalMs: totalMs,
                PromptTokens: 0,
                CandidateTokens: 0,
                ThoughtsTokens: 0,
                AttemptCount: attempts.Count,
                FromBackup: false,
                HadRetry: false,
                PromptVersion: last?.PromptVersion,
                OriginalTranscript: string.Empty,
                StructuredOutput: string.Empty,
                Error: $"{ex.GetType().Name}: {ex.Message}");
        }
    }

    private static List<ClipWordDiffSummary> BuildWordDiffs(
        IReadOnlyList<SpikeClipEntry> clips,
        IReadOnlyList<LiveComposeMeasurement> runs)
    {
        List<ClipWordDiffSummary> summaries = [];
        foreach (SpikeClipEntry clip in clips)
        {
            string GetText(string codec, string mode) =>
                runs.FirstOrDefault(r =>
                    string.Equals(r.ClipId, clip.Id, StringComparison.Ordinal)
                    && string.Equals(r.Codec, codec, StringComparison.Ordinal)
                    && string.Equals(r.Mode, mode, StringComparison.Ordinal))?.StructuredOutput ?? string.Empty;

            string wavDirect = GetText("wav", "Direct");
            string oggDirect = GetText("ogg", "Direct");
            string aacDirect = GetText("aac", "Direct");

            string oggPolish = GetText("ogg", "Polish");
            string aacPolish = GetText("aac", "Polish");

            summaries.Add(new ClipWordDiffSummary(
                ClipId: clip.Id,
                OpusVsAacDirect: TranscriptDiff.Compare(aacDirect, oggDirect),
                OpusVsWavDirect: TranscriptDiff.Compare(wavDirect, oggDirect),
                AacVsWavDirect: TranscriptDiff.Compare(wavDirect, aacDirect),
                OpusVsRefDirect: TranscriptDiff.Compare(clip.ReferenceText, oggDirect),
                AacVsRefDirect: TranscriptDiff.Compare(clip.ReferenceText, aacDirect),
                WavVsRefDirect: TranscriptDiff.Compare(clip.ReferenceText, wavDirect),
                OpusVsAacPolish: TranscriptDiff.Compare(aacPolish, oggPolish)));
        }

        return summaries;
    }

    private static string ResolveSpikeDirectory(string? explicitDir)
    {
        if (!string.IsNullOrWhiteSpace(explicitDir))
        {
            return Path.GetFullPath(explicitDir);
        }

        string cwdCandidate = Path.Combine(Directory.GetCurrentDirectory(), "clips", "manifest.json");
        if (File.Exists(cwdCandidate))
        {
            return Directory.GetCurrentDirectory();
        }

        string repoCandidate = Path.Combine(Directory.GetCurrentDirectory(), "windows", "Scripts", "CodecSpike");
        if (File.Exists(Path.Combine(repoCandidate, "CodecSpike.csproj")))
        {
            return repoCandidate;
        }

        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "CodecSpike.csproj")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return Directory.GetCurrentDirectory();
    }
}
