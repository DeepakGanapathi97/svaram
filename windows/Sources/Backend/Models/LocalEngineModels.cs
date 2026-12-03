using System.Globalization;
using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Active speech-to-text provider selected by the user on Windows (Open Source or Gemini).</summary>
// macOS: TranscriptionSource (omitting macOS-only Apple Speech case on Windows)
public enum TranscriptionSource
{
    /// <summary>Downloaded GGUF open-source speech and formatting models.</summary>
    LocalOpenSource,

    /// <summary>Cloud speech and formatting using the user's Gemini API key.</summary>
    GeminiCloud,
}

/// <summary>Metadata and raw serialization helpers for <see cref="TranscriptionSource"/>.</summary>
public static class TranscriptionSourceExtensions
{
    /// <summary>Gets all Windows-supported transcription sources in UI picker order.</summary>
    public static IReadOnlyList<TranscriptionSource> AllCases { get; } =
    [
        TranscriptionSource.LocalOpenSource,
        TranscriptionSource.GeminiCloud,
    ];

    /// <summary>Parses a persisted raw string into <see cref="TranscriptionSource"/>.</summary>
    public static bool TryParseRawValue(string? rawValue, out TranscriptionSource parsed)
    {
        switch (rawValue)
        {
            case "local_model":
                parsed = TranscriptionSource.LocalOpenSource;
                return true;
            case "gemini_cloud":
                parsed = TranscriptionSource.GeminiCloud;
                return true;
            default:
                parsed = default;
                return false;
        }
    }

    /// <summary>Returns the canonical wire/settings raw string.</summary>
    public static string ToRawValue(this TranscriptionSource source) => source switch
    {
        TranscriptionSource.LocalOpenSource => "local_model",
        TranscriptionSource.GeminiCloud => "gemini_cloud",
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
    };

    /// <summary>Returns the short segmented picker title ("Open Source" or "Gemini").</summary>
    public static string GetTitle(this TranscriptionSource source) => source switch
    {
        TranscriptionSource.LocalOpenSource => "Open Source",
        TranscriptionSource.GeminiCloud => "Gemini",
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
    };

    /// <summary>Returns a concise subtitle describing how this engine works.</summary>
    public static string GetSubtitle(this TranscriptionSource source) => source switch
    {
        TranscriptionSource.LocalOpenSource => "Downloaded GGUF speech and formatting models",
        TranscriptionSource.GeminiCloud => "Cloud speech and text formatting with your key",
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
    };
}

/// <summary>Active text-formatting engine used for non-direct output modes and rewrites on Windows.</summary>
// macOS: FormatterSource
public enum FormatterSource
{
    /// <summary>Downloaded GGUF instruction model via llama-completion.</summary>
    LocalLLM,

    /// <summary>Local Ollama server on localhost.</summary>
    Ollama,

    /// <summary>Cloud formatting via Google Gemini.</summary>
    Gemini,
}

/// <summary>Metadata and raw serialization helpers for <see cref="FormatterSource"/>.</summary>
public static class FormatterSourceExtensions
{
    /// <summary>Gets all Windows-supported formatter sources in UI order.</summary>
    public static IReadOnlyList<FormatterSource> AllCases { get; } =
    [
        FormatterSource.LocalLLM,
        FormatterSource.Ollama,
        FormatterSource.Gemini,
    ];

    /// <summary>Parses a persisted raw string into <see cref="FormatterSource"/>.</summary>
    public static bool TryParseRawValue(string? rawValue, out FormatterSource parsed)
    {
        switch (rawValue)
        {
            case "local_llm":
                parsed = FormatterSource.LocalLLM;
                return true;
            case "ollama":
                parsed = FormatterSource.Ollama;
                return true;
            case "gemini":
                parsed = FormatterSource.Gemini;
                return true;
            default:
                parsed = default;
                return false;
        }
    }

    /// <summary>Returns the canonical wire/settings raw string.</summary>
    public static string ToRawValue(this FormatterSource source) => source switch
    {
        FormatterSource.LocalLLM => "local_llm",
        FormatterSource.Ollama => "ollama",
        FormatterSource.Gemini => "gemini",
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
    };

    /// <summary>Returns the display title shown in Preferences.</summary>
    public static string GetTitle(this FormatterSource source) => source switch
    {
        FormatterSource.LocalLLM => "Downloaded GGUF",
        FormatterSource.Ollama => "Ollama",
        FormatterSource.Gemini => "Gemini",
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
    };

    /// <summary>Returns the subtitle explaining the formatter source.</summary>
    public static string GetSubtitle(this FormatterSource source) => source switch
    {
        FormatterSource.LocalLLM => "Downloaded GGUF instruction model",
        FormatterSource.Ollama => "Local Ollama server on localhost",
        FormatterSource.Gemini => "Cloud formatting with your key",
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
    };
}

/// <summary>Controls when the isolated C++ inference worker unloads model weights from memory.</summary>
// macOS: EngineUnloadTimeout
public enum EngineUnloadTimeout
{
    /// <summary>Unload immediately after dictation finishes.</summary>
    Immediately,

    /// <summary>Unload after 5 minutes of idle time.</summary>
    Minutes5,

    /// <summary>Keep weights resident until app exit or manual unload.</summary>
    Never,
}

/// <summary>Metadata and raw serialization helpers for <see cref="EngineUnloadTimeout"/>.</summary>
public static class EngineUnloadTimeoutExtensions
{
    /// <summary>Gets all memory unload timeout options in UI order.</summary>
    public static IReadOnlyList<EngineUnloadTimeout> AllCases { get; } =
    [
        EngineUnloadTimeout.Immediately,
        EngineUnloadTimeout.Minutes5,
        EngineUnloadTimeout.Never,
    ];

    /// <summary>Parses a persisted raw string into <see cref="EngineUnloadTimeout"/>.</summary>
    public static bool TryParseRawValue(string? rawValue, out EngineUnloadTimeout parsed)
    {
        switch (rawValue)
        {
            case "immediately":
                parsed = EngineUnloadTimeout.Immediately;
                return true;
            case "minutes_5":
                parsed = EngineUnloadTimeout.Minutes5;
                return true;
            case "never":
                parsed = EngineUnloadTimeout.Never;
                return true;
            default:
                parsed = default;
                return false;
        }
    }

    /// <summary>Returns the canonical settings raw value.</summary>
    public static string ToRawValue(this EngineUnloadTimeout timeout) => timeout switch
    {
        EngineUnloadTimeout.Immediately => "immediately",
        EngineUnloadTimeout.Minutes5 => "minutes_5",
        EngineUnloadTimeout.Never => "never",
        _ => throw new ArgumentOutOfRangeException(nameof(timeout), timeout, null),
    };

    /// <summary>Returns the UI option label.</summary>
    public static string GetTitle(this EngineUnloadTimeout timeout) => timeout switch
    {
        EngineUnloadTimeout.Immediately => "Right after dictation",
        EngineUnloadTimeout.Minutes5 => "After 5 minutes",
        EngineUnloadTimeout.Never => "Keep loaded",
        _ => throw new ArgumentOutOfRangeException(nameof(timeout), timeout, null),
    };

    /// <summary>Returns the idle timeout duration, or <see langword="null"/> when keeping weights loaded indefinitely.</summary>
    public static TimeSpan? GetIdleDelay(this EngineUnloadTimeout timeout) => timeout switch
    {
        EngineUnloadTimeout.Immediately => TimeSpan.Zero,
        EngineUnloadTimeout.Minutes5 => TimeSpan.FromMinutes(5),
        EngineUnloadTimeout.Never => null,
        _ => throw new ArgumentOutOfRangeException(nameof(timeout), timeout, null),
    };
}

/// <summary>Classifies a GGUF model's role in the local pipeline.</summary>
[JsonConverter(typeof(LocalModelRoleJsonConverter))]
public enum LocalModelRole
{
    /// <summary>Speech recognition (ASR) model.</summary>
    Asr,

    /// <summary>Voice activity detection helper.</summary>
    Vad,

    /// <summary>Instruction-tuned local formatting LLM.</summary>
    Llm,
}

/// <summary>Raw string helpers for <see cref="LocalModelRole"/>.</summary>
public static class LocalModelRoleExtensions
{
    /// <summary>Parses `"asr"`, `"vad"`, or `"llm"`.</summary>
    public static bool TryParseRawValue(string? rawValue, out LocalModelRole parsed)
    {
        switch (rawValue)
        {
            case "asr":
                parsed = LocalModelRole.Asr;
                return true;
            case "vad":
                parsed = LocalModelRole.Vad;
                return true;
            case "llm":
                parsed = LocalModelRole.Llm;
                return true;
            default:
                parsed = default;
                return false;
        }
    }

    /// <summary>Converts to canonical lowercase role string.</summary>
    public static string ToRawValue(this LocalModelRole role) => role switch
    {
        LocalModelRole.Asr => "asr",
        LocalModelRole.Vad => "vad",
        LocalModelRole.Llm => "llm",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null),
    };
}

/// <summary>Progress phase for a GGUF model download.</summary>
public enum LocalModelDownloadKind
{
    /// <summary>No download active.</summary>
    Idle,

    /// <summary>Streaming bytes to disk.</summary>
    Downloading,

    /// <summary>Validating GGUF magic bytes and SHA-256 checksum.</summary>
    Verifying,

    /// <summary>Download or validation failed with an error message.</summary>
    Failed,
}

/// <summary>Represents the immutable download status for a local model catalog item.</summary>
public readonly record struct LocalModelDownloadProgress(
    LocalModelDownloadKind Kind,
    double Fraction,
    long DownloadedBytes,
    long TotalBytes,
    string ErrorMessage)
{
    /// <summary>Gets the idle progress state.</summary>
    public static LocalModelDownloadProgress Idle { get; } =
        new(LocalModelDownloadKind.Idle, 0.0, 0L, 0L, string.Empty);

    /// <summary>Gets the verifying checksum state.</summary>
    public static LocalModelDownloadProgress Verifying { get; } =
        new(LocalModelDownloadKind.Verifying, 1.0, 0L, 0L, string.Empty);

    /// <summary>Creates a downloading progress snapshot.</summary>
    public static LocalModelDownloadProgress Downloading(double fraction, long downloadedBytes, long totalBytes) =>
        new(LocalModelDownloadKind.Downloading, Math.Clamp(fraction, 0.0, 1.0), Math.Max(0L, downloadedBytes), Math.Max(0L, totalBytes), string.Empty);

    /// <summary>Creates a failed progress snapshot.</summary>
    public static LocalModelDownloadProgress Failed(string message) =>
        new(LocalModelDownloadKind.Failed, 0.0, 0L, 0L, message ?? string.Empty);

    /// <summary>Gets whether the download is actively transferring bytes.</summary>
    public bool IsDownloading => Kind == LocalModelDownloadKind.Downloading;

    /// <summary>Gets whether SHA-256 verification is in progress.</summary>
    public bool IsVerifying => Kind == LocalModelDownloadKind.Verifying;

    /// <summary>Gets whether a download failed.</summary>
    public bool IsFailed => Kind == LocalModelDownloadKind.Failed;
}

/// <summary>Describes a built-in or user-imported open-weight GGUF model entry.</summary>
// macOS: LocalModelEntry
public sealed record LocalModelEntry(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("repository")] string Repository,
    [property: JsonPropertyName("revision")] string Revision,
    [property: JsonPropertyName("filename")] string Filename,
    [property: JsonPropertyName("sizeBytes")] long SizeBytes,
    [property: JsonPropertyName("sha256")] string Sha256,
    [property: JsonPropertyName("role")] LocalModelRole Role,
    [property: JsonPropertyName("family")] string Family,
    [property: JsonPropertyName("parameters")] string Parameters,
    [property: JsonPropertyName("quantization")] string Quantization,
    [property: JsonPropertyName("languages")] IReadOnlyList<string> Languages,
    [property: JsonPropertyName("curated")] bool Curated,
    [property: JsonPropertyName("supportsStreaming")] bool SupportsStreaming = false,
    [property: JsonPropertyName("isDownloaded")] bool IsDownloaded = false,
    [property: JsonPropertyName("isCustom")] bool IsCustom = false,
    [property: JsonPropertyName("localPath")] string? LocalPath = null)
{
    /// <summary>Gets the primary Hugging Face download URI, or <see langword="null"/> for custom local imports.</summary>
    [JsonIgnore]
    public Uri? HuggingFaceUri =>
        !string.IsNullOrEmpty(Repository) && !string.IsNullOrEmpty(Revision) && !string.IsNullOrEmpty(Filename)
            && Uri.TryCreate($"https://huggingface.co/{Repository}/resolve/{Revision}/{Filename}", UriKind.Absolute, out Uri? uri)
            ? uri
            : null;

    /// <summary>Gets an optional CDN mirror fallback URI for official repository artifacts.</summary>
    [JsonIgnore]
    public Uri? MirrorFallbackUri =>
        Repository.StartsWith("handy-computer/", StringComparison.Ordinal)
            && !string.IsNullOrEmpty(Revision)
            && !string.IsNullOrEmpty(Filename)
            && Uri.TryCreate($"https://blob.handy.computer/{Repository}/{Revision}/{Filename}", UriKind.Absolute, out Uri? uri)
            ? uri
            : null;

    /// <summary>Gets a human-readable rounded MB or GB file size label.</summary>
    [JsonIgnore]
    public string FormattedSize
    {
        get
        {
            if (SizeBytes <= 0)
            {
                return "Unknown size";
            }

            double mb = SizeBytes / 1_000_000.0;
            if (mb >= 1000.0)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:F1} GB", SizeBytes / 1_000_000_000.0);
            }

            return string.Format(CultureInfo.InvariantCulture, "{0:F0} MB", Math.Max(1.0, mb));
        }
    }

    /// <summary>Gets a short badge summarizing role or language support.</summary>
    [JsonIgnore]
    public string LanguageBadge
    {
        get
        {
            if (Role == LocalModelRole.Vad)
            {
                return "VAD";
            }

            if (Role == LocalModelRole.Llm)
            {
                return "Formatter";
            }

            if (Languages.Count == 1 && string.Equals(Languages[0], "en", StringComparison.Ordinal))
            {
                return "English";
            }

            if (Languages.Contains("hi", StringComparer.Ordinal))
            {
                return "Multilingual + Hindi";
            }

            if (Languages.Count > 10)
            {
                return $"Multilingual ({Languages.Count}+)";
            }

            return string.Join(", ", Languages.Select(l => l.ToUpperInvariant()));
        }
    }
}

/// <summary>Captures the raw transcript and detected backend/language from an offline GGUF speech run.</summary>
public sealed record LocalAudioSpeechResult(
    string Transcript,
    string? DetectedLanguage,
    string ProviderLabel);

/// <summary>Curated and extended open-weight GGUF catalog with pinned Hugging Face revisions and SHA-256 checksums.</summary>
// macOS: OpenSourceModelCatalog
public static class OpenSourceModelCatalog
{
    /// <summary>Default Silero VAD GGUF model identifier.</summary>
    public const string SileroVadId = "silero-vad-v6.2";

    /// <summary>Default curated English/fast ASR model identifier.</summary>
    public const string DefaultSpeechModelId = "parakeet-unified-en-0.6b";

    /// <summary>Default curated offline formatter GGUF model identifier.</summary>
    public const string DefaultLlmModelId = "qwen2.5-0.5b-instruct";

    /// <summary>Default Ollama server loopback base URL.</summary>
    public const string DefaultOllamaBaseUrl = "http://127.0.0.1:11434";

    /// <summary>Default recognition language hint used for multilingual local ASR models.</summary>
    public const string DefaultLocalSpeechLanguage = "en";

    /// <summary>All built-in curated and extended GGUF models matching macOS pinned revisions and SHA-256 hashes.</summary>
    public static IReadOnlyList<LocalModelEntry> AllCatalogEntries { get; } =
    [
        // Curated Speech (ASR) GGUFs
        new LocalModelEntry(
            Id: "canary-180m-flash",
            Name: "Canary 180M Flash",
            Description: "Tiny and ultra-fast on CPU and GPU for English and major European languages.",
            Repository: "handy-computer/canary-180m-flash-gguf",
            Revision: "46b86384d1db59108d6e060a0fc00924cb58499f",
            Filename: "canary-180m-flash-Q8_0.gguf",
            SizeBytes: 218_447_648,
            Sha256: "f942ab746040b531a29ab78ca3afc8dc9564efd8e4c942b5541e53644be9c408",
            Role: LocalModelRole.Asr,
            Family: "canary",
            Parameters: "189M",
            Quantization: "Q8_0",
            Languages: ["en", "de", "es", "fr"],
            Curated: true,
            SupportsStreaming: false),
        new LocalModelEntry(
            Id: "whisper-small",
            Name: "Whisper Small",
            Description: "Compact open-source model covering 99 languages cleanly with modest memory use.",
            Repository: "handy-computer/whisper-small-gguf",
            Revision: "c0214bd34be9296695486f838e0142f900803159",
            Filename: "whisper-small-Q8_0.gguf",
            SizeBytes: 269_751_136,
            Sha256: "9b9c8811bbcc82a7766f0fb0925614bdacb0923b2cc630daeac17108b655b860",
            Role: LocalModelRole.Asr,
            Family: "whisper",
            Parameters: "242M",
            Quantization: "Q8_0",
            Languages: ["en", "hi", "es", "fr", "de", "ja", "zh"],
            Curated: true,
            SupportsStreaming: false),
        new LocalModelEntry(
            Id: "parakeet-unified-en-0.6b",
            Name: "Parakeet Unified English 0.6B",
            Description: "Balanced accuracy and speed for English dictation.",
            Repository: "handy-computer/parakeet-unified-en-0.6b-gguf",
            Revision: "7e948f21b7bdbac698d3318db9d350f1096f3b6c",
            Filename: "parakeet-unified-en-0.6b-Q8_0.gguf",
            SizeBytes: 731_357_568,
            Sha256: "4b50b6dd862bf6e346929aaf4f5eaacec003bfa3f56462d6c874b41ef2f38795",
            Role: LocalModelRole.Asr,
            Family: "parakeet",
            Parameters: "618M",
            Quantization: "Q8_0",
            Languages: ["en"],
            Curated: true,
            SupportsStreaming: true),
        new LocalModelEntry(
            Id: "nemotron-3.5-asr-streaming-0.6b",
            Name: "Nemotron Streaming 3.5",
            Description: "Fast multilingual speech recognition with strong English and Hindi support.",
            Repository: "handy-computer/nemotron-3.5-asr-streaming-0.6b-gguf",
            Revision: "6d44e540bc31b0de1dbe174a3cea87f53a7f22fb",
            Filename: "nemotron-3.5-asr-streaming-0.6b-Q8_0.gguf",
            SizeBytes: 751_094_240,
            Sha256: "b94545b313b3223fda7b2857a52681da813935c2127643d1e9ff0c23d988089c",
            Role: LocalModelRole.Asr,
            Family: "parakeet",
            Parameters: "638M",
            Quantization: "Q8_0",
            Languages: ["en", "hi", "es", "fr", "de", "it", "pt", "ja"],
            Curated: true,
            SupportsStreaming: true),
        new LocalModelEntry(
            Id: "Qwen3-ASR-0.6B",
            Name: "Qwen3 ASR 0.6B",
            Description: "Compact multilingual model with punctuation and strong Asian plus English accuracy.",
            Repository: "handy-computer/Qwen3-ASR-0.6B-gguf",
            Revision: "e4e16599b900eb0cb36e524514756bb92eb092b7",
            Filename: "Qwen3-ASR-0.6B-Q8_0.gguf",
            SizeBytes: 850_423_456,
            Sha256: "f081b2d5e23bd669d92cc331d722a8a0681943b8e6f34b48996fd5c319b5acd8",
            Role: LocalModelRole.Asr,
            Family: "qwen3_asr",
            Parameters: "782M",
            Quantization: "Q8_0",
            Languages: ["en", "hi", "zh", "ja", "ko", "fr", "de", "es"],
            Curated: true,
            SupportsStreaming: false),
        new LocalModelEntry(
            Id: "whisper-large-v3-turbo",
            Name: "Whisper Large v3 Turbo",
            Description: "High-accuracy 100-language Whisper tuned for fast GPU and CPU inference.",
            Repository: "handy-computer/whisper-large-v3-turbo-gguf",
            Revision: "5eaf945c7978e564bae5b28a5b1639dd93c2bfb1",
            Filename: "whisper-large-v3-turbo-Q8_0.gguf",
            SizeBytes: 886_381_760,
            Sha256: "b2e30cc286bc9f3aba4db9099fc7403543497c05ce7100d0d83091ddfd25a183",
            Role: LocalModelRole.Asr,
            Family: "whisper",
            Parameters: "809M",
            Quantization: "Q8_0",
            Languages: ["en", "hi", "es", "fr", "de", "ja", "zh", "ar"],
            Curated: true,
            SupportsStreaming: false),
        new LocalModelEntry(
            Id: "Qwen3-ASR-1.7B",
            Name: "Qwen3 ASR 1.7B",
            Description: "Top accuracy open-weight model for English and Hindi dictation.",
            Repository: "handy-computer/Qwen3-ASR-1.7B-gguf",
            Revision: "92282af1610a2db19d66f2bef1e260f5deca782d",
            Filename: "Qwen3-ASR-1.7B-Q8_0.gguf",
            SizeBytes: 2_185_030_624,
            Sha256: "9a0d81792dfea2d5f278b8a63deb3ea6e02139ce42c2301f32ea19c4f77526b7",
            Role: LocalModelRole.Asr,
            Family: "qwen3_asr",
            Parameters: "2.0B",
            Quantization: "Q8_0",
            Languages: ["en", "hi", "zh", "ja", "ko", "fr", "de", "es"],
            Curated: true,
            SupportsStreaming: false),

        // VAD Helper
        new LocalModelEntry(
            Id: "silero-vad-v6.2",
            Name: "Silero VAD v6.2",
            Description: "Tiny 1 MB voice activity detector used to split long recordings at natural pauses.",
            Repository: "handy-computer/silero-vad-v6.2-gguf",
            Revision: "97bbd75179f535e4708bccdf61e9278b8b60dfc7",
            Filename: "silero-vad-v6.2-F32.gguf",
            SizeBytes: 1_241_056,
            Sha256: "0d871a800c420fdd5d1b17a3aea4296d1c39608f0ff4a9295eb76457eb1c88e6",
            Role: LocalModelRole.Vad,
            Family: "silero_vad",
            Parameters: "1M",
            Quantization: "F32",
            Languages: [],
            Curated: true,
            SupportsStreaming: true),

        // Curated Text LLM Formatters
        new LocalModelEntry(
            Id: "qwen2.5-0.5b-instruct",
            Name: "Qwen2.5 0.5B Instruct",
            Description: "Compact offline instruction model for fast cleanup, email formatting, and bullet points.",
            Repository: "Qwen/Qwen2.5-0.5B-Instruct-GGUF",
            Revision: "main",
            Filename: "qwen2.5-0.5b-instruct-q4_k_m.gguf",
            SizeBytes: 491_400_032,
            Sha256: "74a4da8c9fdbcd15bd1f6d01d621410d31c6fc00986f5eb687824e7b93d7a9db",
            Role: LocalModelRole.Llm,
            Family: "llama",
            Parameters: "0.5B",
            Quantization: "Q4_K_M",
            Languages: ["en", "zh", "multilingual"],
            Curated: true),
        new LocalModelEntry(
            Id: "qwen2.5-1.5b-instruct",
            Name: "Qwen2.5 1.5B Instruct",
            Description: "Stronger local open-weight formatter for structured developer prompts and rewrites.",
            Repository: "Qwen/Qwen2.5-1.5B-Instruct-GGUF",
            Revision: "main",
            Filename: "qwen2.5-1.5b-instruct-q4_k_m.gguf",
            SizeBytes: 1_117_320_736,
            Sha256: "6a1a2eb6d15622bf3c96857206351ba97e1af16c30d7a74ee38970e434e9407e",
            Role: LocalModelRole.Llm,
            Family: "llama",
            Parameters: "1.5B",
            Quantization: "Q4_K_M",
            Languages: ["en", "zh", "multilingual"],
            Curated: true),

        // Extended Speech Catalog (shown when "Show all catalog models" is enabled)
        new LocalModelEntry(
            Id: "whisper-tiny",
            Name: "Whisper Tiny",
            Description: "Lightest 46 MB Whisper model for quick local tests and tight memory budgets.",
            Repository: "handy-computer/whisper-tiny-gguf",
            Revision: "6687f30c99641ee265df421e582354adbc8848fc",
            Filename: "whisper-tiny-Q8_0.gguf",
            SizeBytes: 45_981_088,
            Sha256: "325b9c7997cd1eff81ef709d55766565e71be696130cc3a3d444713798706834",
            Role: LocalModelRole.Asr,
            Family: "whisper",
            Parameters: "38M",
            Quantization: "Q8_0",
            Languages: ["en", "hi", "es", "fr", "de"],
            Curated: false),
        new LocalModelEntry(
            Id: "whisper-base",
            Name: "Whisper Base",
            Description: "85 MB balanced starter Whisper model for low-resource machines.",
            Repository: "handy-computer/whisper-base-gguf",
            Revision: "e0f69524f648720eca44c024d1d0dbb7027d1fa0",
            Filename: "whisper-base-Q8_0.gguf",
            SizeBytes: 84_962_880,
            Sha256: "81c069428bc8a24551a8169cf31cf09bcfd9d4cf50389ae281323c9aa9648c81",
            Role: LocalModelRole.Asr,
            Family: "whisper",
            Parameters: "73M",
            Quantization: "Q8_0",
            Languages: ["en", "hi", "es", "fr", "de"],
            Curated: false),
        new LocalModelEntry(
            Id: "parakeet-tdt_ctc-110m",
            Name: "Parakeet TDT CTC 110M",
            Description: "Tiny 135 MB English model with near-instant decoding even on CPU.",
            Repository: "handy-computer/parakeet-tdt_ctc-110m-gguf",
            Revision: "9d66d34f9e1594075c5dd72c90c0f4c321b29f21",
            Filename: "parakeet-tdt_ctc-110m-Q8_0.gguf",
            SizeBytes: 135_373_280,
            Sha256: "7dd44c74a331d788a4e5f8b16913b3feb29ced22cf5613aad0e0f6cd30516296",
            Role: LocalModelRole.Asr,
            Family: "parakeet",
            Parameters: "114M",
            Quantization: "Q8_0",
            Languages: ["en"],
            Curated: false),
        new LocalModelEntry(
            Id: "SenseVoiceSmall",
            Name: "SenseVoice Small",
            Description: "Fast Mandarin, Japanese, Korean, Cantonese, and English model.",
            Repository: "handy-computer/SenseVoiceSmall-gguf",
            Revision: "4a08b8e900b38a977e32eb08d5d0697d6e72ba04",
            Filename: "SenseVoiceSmall-Q8_0.gguf",
            SizeBytes: 252_684_608,
            Sha256: "6c759ee4c9748c9b3f7a5a60ca74f0f7e685fb9d45d1378fce7cfd62f59adf29",
            Role: LocalModelRole.Asr,
            Family: "sensevoice",
            Parameters: "234M",
            Quantization: "Q8_0",
            Languages: ["zh", "yue", "en", "ja", "ko"],
            Curated: false),
        new LocalModelEntry(
            Id: "parakeet-tdt-0.6b-v3",
            Name: "Parakeet TDT 0.6B v3",
            Description: "Fast and accurate model across 25 European languages.",
            Repository: "handy-computer/parakeet-tdt-0.6b-v3-gguf",
            Revision: "85ac09ea12fc4b1112fa76810059364bc6adc9de",
            Filename: "parakeet-tdt-0.6b-v3-Q8_0.gguf",
            SizeBytes: 739_508_576,
            Sha256: "5859f77944efcd8eafa23a6350731960b2b55b2203df51f319665c807d802cc7",
            Role: LocalModelRole.Asr,
            Family: "parakeet",
            Parameters: "627M",
            Quantization: "Q8_0",
            Languages: ["en", "de", "fr", "es", "it", "pt"],
            Curated: false),
        new LocalModelEntry(
            Id: "whisper-medium",
            Name: "Whisper Medium",
            Description: "Broad 99-language Whisper model balancing accuracy and disk size.",
            Repository: "handy-computer/whisper-medium-gguf",
            Revision: "ec78f06fded51aa82cde751678b78f76f78c8b7f",
            Filename: "whisper-medium-Q8_0.gguf",
            SizeBytes: 831_538_144,
            Sha256: "09e6a65e7de377aa5b10bae24608bc6f8ca2ed04b3993ef10d4a02bcd9a82adf",
            Role: LocalModelRole.Asr,
            Family: "whisper",
            Parameters: "764M",
            Quantization: "Q8_0",
            Languages: ["en", "hi", "es", "fr", "de", "ja", "zh"],
            Curated: false),
        new LocalModelEntry(
            Id: "canary-1b-v2",
            Name: "Canary 1B v2",
            Description: "High-accuracy 1B model across European languages.",
            Repository: "handy-computer/canary-1b-v2-gguf",
            Revision: "58d13c2c0102229aad45f7e19a77ddc42b41dd9a",
            Filename: "canary-1b-v2-Q8_0.gguf",
            SizeBytes: 1_144_290_016,
            Sha256: "224f83d1bc487b3303b495a7d6874912fdece93de19d1a04b550829c30a5d289",
            Role: LocalModelRole.Asr,
            Family: "canary",
            Parameters: "980M",
            Quantization: "Q8_0",
            Languages: ["en", "de", "fr", "es", "it", "pt"],
            Curated: false),
        new LocalModelEntry(
            Id: "whisper-large-v3",
            Name: "Whisper Large v3",
            Description: "Full 1.5B Whisper model with maximum multilingual coverage.",
            Repository: "handy-computer/whisper-large-v3-gguf",
            Revision: "e3e29bee6389c7da4a141406f07bb80ddac5337c",
            Filename: "whisper-large-v3-Q8_0.gguf",
            SizeBytes: 1_668_741_440,
            Sha256: "2fa1a5f179f8a511a53e2108db270aa4af3ce08cd976af4180e2854666bb4ba3",
            Role: LocalModelRole.Asr,
            Family: "whisper",
            Parameters: "1.5B",
            Quantization: "Q8_0",
            Languages: ["en", "hi", "es", "fr", "de", "ja", "zh", "ar"],
            Curated: false),
    ];

    /// <summary>Returns either curated-only or the full model catalog.</summary>
    public static IReadOnlyList<LocalModelEntry> DefaultCatalog(bool showAll) =>
        showAll ? AllCatalogEntries : AllCatalogEntries.Where(static e => e.Curated).ToArray();
}
