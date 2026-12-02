namespace CodecSpike;

/// <summary>Captures local encoding verification metrics for one test clip across WAV, Ogg Opus, and ADTS AAC.</summary>
internal sealed record ClipEncodingSummary(
    string Id,
    string Category,
    string Voice,
    double DurationSeconds,
    int WavBytes,
    int OggBytes,
    int AacBytes,
    double OggEncodeMs,
    double OggCompressionRatio,
    double AacCompressionRatio,
    int InputSamples,
    int DecodedOggSamples,
    bool HasAudibleSpeech,
    string ReferenceText);

/// <summary>Captures one live compose call result, wire metrics, timing, and captured output.</summary>
internal sealed record LiveComposeMeasurement(
    string ClipId,
    string Codec,
    string MimeType,
    string Mode,
    int RawAudioBytes,
    long JsonBodyBytes,
    double TtfbMs,
    double? TtftMs,
    double TotalMs,
    int PromptTokens,
    int CandidateTokens,
    int ThoughtsTokens,
    int AttemptCount,
    bool FromBackup,
    bool HadRetry,
    string? PromptVersion,
    string OriginalTranscript,
    string StructuredOutput,
    string? Error);

/// <summary>Captures per-clip normalized word-level comparison metrics across codecs.</summary>
internal sealed record ClipWordDiffSummary(
    string ClipId,
    WordDiffResult OpusVsAacDirect,
    WordDiffResult OpusVsWavDirect,
    WordDiffResult AacVsWavDirect,
    WordDiffResult OpusVsRefDirect,
    WordDiffResult AacVsRefDirect,
    WordDiffResult WavVsRefDirect,
    WordDiffResult OpusVsAacPolish);

/// <summary>Represents the complete saved spike output written to <c>clips/results.json</c>.</summary>
internal sealed record SpikeReportDocument(
    DateTimeOffset GeneratedAtUtc,
    string EndpointBaseUri,
    string DotNetVersion,
    string RuntimeOs,
    string RuntimeArch,
    int SpacingMs,
    IReadOnlyList<ClipEncodingSummary> Encodings,
    IReadOnlyList<LiveComposeMeasurement> LiveRuns,
    IReadOnlyList<ClipWordDiffSummary> Diffs);
