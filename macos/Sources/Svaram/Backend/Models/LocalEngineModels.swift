import Foundation

/// Active speech-to-text provider selected by the user.
public enum TranscriptionSource: String, CaseIterable, Codable, Identifiable, Sendable {
    case appleSpeech = "apple_speech"
    case localOpenSource = "local_model"
    case geminiCloud = "gemini_cloud"

    public var id: String { rawValue }

    public var title: String {
        switch self {
        case .appleSpeech: return "Apple"
        case .localOpenSource: return "Open Source"
        case .geminiCloud: return "Gemini"
        }
    }

    public var subtitle: String {
        switch self {
        case .appleSpeech: return "Apple Speech and Apple Intelligence on this Mac"
        case .localOpenSource: return "Downloaded GGUF speech and formatting models"
        case .geminiCloud: return "Cloud speech and text formatting with your API key"
        }
    }
}

/// Active text-formatting engine used for non-direct output modes and rewrites.
public enum FormatterSource: String, CaseIterable, Codable, Identifiable, Sendable {
    case appleIntelligence = "apple_intelligence"
    case localLLM = "local_llm"
    case ollama = "ollama"
    case gemini = "gemini"

    public var id: String { rawValue }

    public var title: String {
        switch self {
        case .appleIntelligence: return "Apple Intelligence"
        case .localLLM: return "Downloaded GGUF"
        case .ollama: return "Ollama"
        case .gemini: return "Gemini"
        }
    }

    public var subtitle: String {
        switch self {
        case .appleIntelligence: return "Built-in on-device formatting on macOS"
        case .localLLM: return "Downloaded GGUF instruction model"
        case .ollama: return "Local Ollama server on localhost"
        case .gemini: return "Cloud formatting with your API key"
        }
    }
}

/// Controls when the isolated C++ inference worker unloads model weights from memory.
public enum EngineUnloadTimeout: String, CaseIterable, Codable, Identifiable, Sendable {
    case immediately = "immediately"
    case minutes5 = "minutes_5"
    case never = "never"

    public var id: String { rawValue }

    public var title: String {
        switch self {
        case .immediately: return "Right after dictation"
        case .minutes5: return "After 5 minutes"
        case .never: return "Keep loaded"
        }
    }

    public var idleSeconds: TimeInterval? {
        switch self {
        case .immediately: return 0
        case .minutes5: return 300
        case .never: return nil
        }
    }
}

/// Availability reported for Apple's built-in on-device speech recognizer.
public enum AppleSpeechStatus: Equatable, Sendable {
    case availableInstalled
    case needsAssetDownload(String)
    case downloading(Double)
    case unsupported(String)

    public var isReady: Bool {
        if case .availableInstalled = self { return true }
        return false
    }

    public var statusText: String {
        switch self {
        case .availableInstalled:
            return "Ready on this Mac"
        case .needsAssetDownload(let locale):
            return "Voice download needed for \(locale)"
        case .downloading(let progress):
            return "Downloading Apple voice (\(Int((progress * 100).rounded()))%)"
        case .unsupported(let reason):
            return reason
        }
    }
}

/// Availability reported for macOS Apple Intelligence (`FoundationModels`).
public enum AppleIntelligenceStatus: Equatable, Sendable {
    case available
    case notEnabled
    case modelNotReady
    case unsupported(String)

    public var isReady: Bool {
        self == .available
    }

    public var statusText: String {
        switch self {
        case .available:
            return "Ready on this Mac"
        case .notEnabled:
            return "Turn on Apple Intelligence in System Settings"
        case .modelNotReady:
            return "Apple Intelligence model is preparing"
        case .unsupported(let reason):
            return reason
        }
    }
}

public enum LocalModelRole: String, Codable, Sendable {
    case asr
    case vad
    case llm
}

public enum LocalModelDownloadProgress: Equatable, Sendable {
    case idle
    case downloading(fraction: Double, downloadedBytes: Int64, totalBytes: Int64)
    case verifying
    case failed(String)
}

/// Static + custom downloadable open-weight GGUF model entry.
public struct LocalModelEntry: Identifiable, Codable, Equatable, Sendable {
    public let id: String
    public let name: String
    public let description: String
    public let repository: String
    public let revision: String
    public let filename: String
    public let sizeBytes: Int64
    public let sha256: String
    public let role: LocalModelRole
    public let family: String
    public let parameters: String
    public let quantization: String
    public let languages: [String]
    public let curated: Bool
    public let supportsStreaming: Bool
    public var isDownloaded: Bool
    public var isCustom: Bool
    public var localPath: String?

    public init(
        id: String,
        name: String,
        description: String,
        repository: String,
        revision: String,
        filename: String,
        sizeBytes: Int64,
        sha256: String,
        role: LocalModelRole,
        family: String,
        parameters: String,
        quantization: String,
        languages: [String],
        curated: Bool,
        supportsStreaming: Bool = false,
        isDownloaded: Bool = false,
        isCustom: Bool = false,
        localPath: String? = nil
    ) {
        self.id = id
        self.name = name
        self.description = description
        self.repository = repository
        self.revision = revision
        self.filename = filename
        self.sizeBytes = sizeBytes
        self.sha256 = sha256
        self.role = role
        self.family = family
        self.parameters = parameters
        self.quantization = quantization
        self.languages = languages
        self.curated = curated
        self.supportsStreaming = supportsStreaming
        self.isDownloaded = isDownloaded
        self.isCustom = isCustom
        self.localPath = localPath
    }

    public var huggingFaceURL: URL? {
        guard !repository.isEmpty, !revision.isEmpty, !filename.isEmpty else { return nil }
        return URL(string: "https://huggingface.co/\(repository)/resolve/\(revision)/\(filename)")
    }

    public var mirrorFallbackURL: URL? {
        guard repository.hasPrefix("handy-computer/"), !revision.isEmpty, !filename.isEmpty else { return nil }
        return URL(string: "https://blob.handy.computer/\(repository)/\(revision)/\(filename)")
    }

    public var formattedSize: String {
        guard sizeBytes > 0 else { return "Unknown size" }
        let mb = Double(sizeBytes) / 1_000_000.0
        if mb >= 1000.0 {
            return String(format: "%.1f GB", Double(sizeBytes) / 1_000_000_000.0)
        }
        return String(format: "%.0f MB", max(1.0, mb))
    }

    public var languageBadge: String {
        if role == .vad { return "VAD" }
        if role == .llm { return "Formatter" }
        if languages == ["en"] { return "English" }
        if languages.contains("hi") { return "Multilingual + Hindi" }
        if languages.count > 10 { return "Multilingual (\(languages.count)+)" }
        return languages.joined(separator: ", ").uppercased()
    }
}

public struct LocalAudioSpeechResult: Sendable {
    public let transcript: String
    public let detectedLanguage: String?
    public let providerLabel: String

    public init(transcript: String, detectedLanguage: String?, providerLabel: String) {
        self.transcript = transcript
        self.detectedLanguage = detectedLanguage
        self.providerLabel = providerLabel
    }
}

/// Curated and extended open-weight GGUF catalog with pinned Hugging Face revisions and SHA-256 checksums.
public enum OpenSourceModelCatalog {
    public static let sileroVadId = "silero-vad-v6.2"
    public static let defaultSpeechModelId = "parakeet-unified-en-0.6b"
    public static let defaultLlmModelId = "qwen2.5-0.5b-instruct"

    public static let builtInAppleLocaleOptions: [(id: String, name: String)] = [
        ("en-IN", "English (India)"),
        ("en-US", "English (US)"),
        ("en-GB", "English (UK)"),
        ("hi-IN", "Hindi (India)"),
        ("ta-IN", "Tamil (India)"),
        ("te-IN", "Telugu (India)"),
        ("kn-IN", "Kannada (India)"),
        ("mr-IN", "Marathi (India)"),
        ("bn-IN", "Bengali (India)")
    ]

    public static let allCatalogEntries: [LocalModelEntry] = [
        // MARK: Curated Speech (ASR) GGUFs
        LocalModelEntry(
            id: "canary-180m-flash",
            name: "Canary 180M Flash",
            description: "Tiny and ultra-fast on CPU and Apple Silicon for English and major European languages.",
            repository: "handy-computer/canary-180m-flash-gguf",
            revision: "46b86384d1db59108d6e060a0fc00924cb58499f",
            filename: "canary-180m-flash-Q8_0.gguf",
            sizeBytes: 218_447_648,
            sha256: "f942ab746040b531a29ab78ca3afc8dc9564efd8e4c942b5541e53644be9c408",
            role: .asr,
            family: "canary",
            parameters: "189M",
            quantization: "Q8_0",
            languages: ["en", "de", "es", "fr"],
            curated: true,
            supportsStreaming: false
        ),
        LocalModelEntry(
            id: "whisper-small",
            name: "Whisper Small",
            description: "Compact open-source model covering 99 languages cleanly with modest memory use.",
            repository: "handy-computer/whisper-small-gguf",
            revision: "c0214bd34be9296695486f838e0142f900803159",
            filename: "whisper-small-Q8_0.gguf",
            sizeBytes: 269_751_136,
            sha256: "9b9c8811bbcc82a7766f0fb0925614bdacb0923b2cc630daeac17108b655b860",
            role: .asr,
            family: "whisper",
            parameters: "242M",
            quantization: "Q8_0",
            languages: ["en", "hi", "es", "fr", "de", "ja", "zh"],
            curated: true,
            supportsStreaming: false
        ),
        LocalModelEntry(
            id: "parakeet-unified-en-0.6b",
            name: "Parakeet Unified English 0.6B",
            description: "Balanced accuracy and speed for English dictation on Apple Silicon.",
            repository: "handy-computer/parakeet-unified-en-0.6b-gguf",
            revision: "7e948f21b7bdbac698d3318db9d350f1096f3b6c",
            filename: "parakeet-unified-en-0.6b-Q8_0.gguf",
            sizeBytes: 731_357_568,
            sha256: "4b50b6dd862bf6e346929aaf4f5eaacec003bfa3f56462d6c874b41ef2f38795",
            role: .asr,
            family: "parakeet",
            parameters: "618M",
            quantization: "Q8_0",
            languages: ["en"],
            curated: true,
            supportsStreaming: true
        ),
        LocalModelEntry(
            id: "nemotron-3.5-asr-streaming-0.6b",
            name: "Nemotron Streaming 3.5",
            description: "Fast multilingual speech recognition with strong English and Hindi support.",
            repository: "handy-computer/nemotron-3.5-asr-streaming-0.6b-gguf",
            revision: "6d44e540bc31b0de1dbe174a3cea87f53a7f22fb",
            filename: "nemotron-3.5-asr-streaming-0.6b-Q8_0.gguf",
            sizeBytes: 751_094_240,
            sha256: "b94545b313b3223fda7b2857a52681da813935c2127643d1e9ff0c23d988089c",
            role: .asr,
            family: "parakeet",
            parameters: "638M",
            quantization: "Q8_0",
            languages: ["en", "hi", "es", "fr", "de", "it", "pt", "ja"],
            curated: true,
            supportsStreaming: true
        ),
        LocalModelEntry(
            id: "Qwen3-ASR-0.6B",
            name: "Qwen3 ASR 0.6B",
            description: "Compact multilingual model with punctuation and strong Asian plus English accuracy.",
            repository: "handy-computer/Qwen3-ASR-0.6B-gguf",
            revision: "e4e16599b900eb0cb36e524514756bb92eb092b7",
            filename: "Qwen3-ASR-0.6B-Q8_0.gguf",
            sizeBytes: 850_423_456,
            sha256: "f081b2d5e23bd669d92cc331d722a8a0681943b8e6f34b48996fd5c319b5acd8",
            role: .asr,
            family: "qwen3_asr",
            parameters: "782M",
            quantization: "Q8_0",
            languages: ["en", "hi", "zh", "ja", "ko", "fr", "de", "es"],
            curated: true,
            supportsStreaming: false
        ),
        LocalModelEntry(
            id: "whisper-large-v3-turbo",
            name: "Whisper Large v3 Turbo",
            description: "High-accuracy 100-language Whisper tuned for fast Metal inference.",
            repository: "handy-computer/whisper-large-v3-turbo-gguf",
            revision: "5eaf945c7978e564bae5b28a5b1639dd93c2bfb1",
            filename: "whisper-large-v3-turbo-Q8_0.gguf",
            sizeBytes: 886_381_760,
            sha256: "b2e30cc286bc9f3aba4db9099fc7403543497c05ce7100d0d83091ddfd25a183",
            role: .asr,
            family: "whisper",
            parameters: "809M",
            quantization: "Q8_0",
            languages: ["en", "hi", "es", "fr", "de", "ja", "zh", "ar"],
            curated: true,
            supportsStreaming: false
        ),
        LocalModelEntry(
            id: "Qwen3-ASR-1.7B",
            name: "Qwen3 ASR 1.7B",
            description: "Top accuracy open-weight model for English and Hindi on Apple Silicon.",
            repository: "handy-computer/Qwen3-ASR-1.7B-gguf",
            revision: "92282af1610a2db19d66f2bef1e260f5deca782d",
            filename: "Qwen3-ASR-1.7B-Q8_0.gguf",
            sizeBytes: 2_185_030_624,
            sha256: "9a0d81792dfea2d5f278b8a63deb3ea6e02139ce42c2301f32ea19c4f77526b7",
            role: .asr,
            family: "qwen3_asr",
            parameters: "2.0B",
            quantization: "Q8_0",
            languages: ["en", "hi", "zh", "ja", "ko", "fr", "de", "es"],
            curated: true,
            supportsStreaming: false
        ),

        // MARK: VAD Helper
        LocalModelEntry(
            id: "silero-vad-v6.2",
            name: "Silero VAD v6.2",
            description: "Tiny 1 MB voice activity detector used to split long recordings at natural pauses.",
            repository: "handy-computer/silero-vad-v6.2-gguf",
            revision: "97bbd75179f535e4708bccdf61e9278b8b60dfc7",
            filename: "silero-vad-v6.2-F32.gguf",
            sizeBytes: 1_241_056,
            sha256: "0d871a800c420fdd5d1b17a3aea4296d1c39608f0ff4a9295eb76457eb1c88e6",
            role: .vad,
            family: "silero_vad",
            parameters: "1M",
            quantization: "F32",
            languages: [],
            curated: true,
            supportsStreaming: true
        ),

        // MARK: Curated Text LLM Formatters
        LocalModelEntry(
            id: "qwen2.5-0.5b-instruct",
            name: "Qwen2.5 0.5B Instruct",
            description: "Compact offline instruction model for fast cleanup, email formatting, and bullet points.",
            repository: "Qwen/Qwen2.5-0.5B-Instruct-GGUF",
            revision: "main",
            filename: "qwen2.5-0.5b-instruct-q4_k_m.gguf",
            sizeBytes: 491_400_032,
            sha256: "74a4da8c9fdbcd15bd1f6d01d621410d31c6fc00986f5eb687824e7b93d7a9db",
            role: .llm,
            family: "llama",
            parameters: "0.5B",
            quantization: "Q4_K_M",
            languages: ["en", "zh", "multilingual"],
            curated: true
        ),
        LocalModelEntry(
            id: "qwen2.5-1.5b-instruct",
            name: "Qwen2.5 1.5B Instruct",
            description: "Stronger local open-weight formatter for structured developer prompts and rewrites.",
            repository: "Qwen/Qwen2.5-1.5B-Instruct-GGUF",
            revision: "main",
            filename: "qwen2.5-1.5b-instruct-q4_k_m.gguf",
            sizeBytes: 1_117_320_736,
            sha256: "6a1a2eb6d15622bf3c96857206351ba97e1af16c30d7a74ee38970e434e9407e",
            role: .llm,
            family: "llama",
            parameters: "1.5B",
            quantization: "Q4_K_M",
            languages: ["en", "zh", "multilingual"],
            curated: true
        ),

        // MARK: Extended Speech Catalog (shown when "Show all catalog models" is enabled)
        LocalModelEntry(
            id: "whisper-tiny",
            name: "Whisper Tiny",
            description: "Lightest 46 MB Whisper model for quick local tests and tight memory budgets.",
            repository: "handy-computer/whisper-tiny-gguf",
            revision: "6687f30c99641ee265df421e582354adbc8848fc",
            filename: "whisper-tiny-Q8_0.gguf",
            sizeBytes: 45_981_088,
            sha256: "325b9c7997cd1eff81ef709d55766565e71be696130cc3a3d444713798706834",
            role: .asr,
            family: "whisper",
            parameters: "38M",
            quantization: "Q8_0",
            languages: ["en", "hi", "es", "fr", "de"],
            curated: false
        ),
        LocalModelEntry(
            id: "whisper-base",
            name: "Whisper Base",
            description: "85 MB balanced starter Whisper model for low-resource machines.",
            repository: "handy-computer/whisper-base-gguf",
            revision: "e0f69524f648720eca44c024d1d0dbb7027d1fa0",
            filename: "whisper-base-Q8_0.gguf",
            sizeBytes: 84_962_880,
            sha256: "81c069428bc8a24551a8169cf31cf09bcfd9d4cf50389ae281323c9aa9648c81",
            role: .asr,
            family: "whisper",
            parameters: "73M",
            quantization: "Q8_0",
            languages: ["en", "hi", "es", "fr", "de"],
            curated: false
        ),
        LocalModelEntry(
            id: "parakeet-tdt_ctc-110m",
            name: "Parakeet TDT CTC 110M",
            description: "Tiny 135 MB English model with near-instant decoding even on CPU.",
            repository: "handy-computer/parakeet-tdt_ctc-110m-gguf",
            revision: "9d66d34f9e1594075c5dd72c90c0f4c321b29f21",
            filename: "parakeet-tdt_ctc-110m-Q8_0.gguf",
            sizeBytes: 135_373_280,
            sha256: "7dd44c74a331d788a4e5f8b16913b3feb29ced22cf5613aad0e0f6cd30516296",
            role: .asr,
            family: "parakeet",
            parameters: "114M",
            quantization: "Q8_0",
            languages: ["en"],
            curated: false
        ),
        LocalModelEntry(
            id: "SenseVoiceSmall",
            name: "SenseVoice Small",
            description: "Fast Mandarin, Japanese, Korean, Cantonese, and English model.",
            repository: "handy-computer/SenseVoiceSmall-gguf",
            revision: "4a08b8e900b38a977e32eb08d5d0697d6e72ba04",
            filename: "SenseVoiceSmall-Q8_0.gguf",
            sizeBytes: 252_684_608,
            sha256: "6c759ee4c9748c9b3f7a5a60ca74f0f7e685fb9d45d1378fce7cfd62f59adf29",
            role: .asr,
            family: "sensevoice",
            parameters: "234M",
            quantization: "Q8_0",
            languages: ["zh", "yue", "en", "ja", "ko"],
            curated: false
        ),
        LocalModelEntry(
            id: "parakeet-tdt-0.6b-v3",
            name: "Parakeet TDT 0.6B v3",
            description: "Fast and accurate model across 25 European languages.",
            repository: "handy-computer/parakeet-tdt-0.6b-v3-gguf",
            revision: "85ac09ea12fc4b1112fa76810059364bc6adc9de",
            filename: "parakeet-tdt-0.6b-v3-Q8_0.gguf",
            sizeBytes: 739_508_576,
            sha256: "5859f77944efcd8eafa23a6350731960b2b55b2203df51f319665c807d802cc7",
            role: .asr,
            family: "parakeet",
            parameters: "627M",
            quantization: "Q8_0",
            languages: ["en", "de", "fr", "es", "it", "pt"],
            curated: false
        ),
        LocalModelEntry(
            id: "whisper-medium",
            name: "Whisper Medium",
            description: "Broad 99-language Whisper model balancing accuracy and disk size.",
            repository: "handy-computer/whisper-medium-gguf",
            revision: "ec78f06fded51aa82cde751678b78f76f78c8b7f",
            filename: "whisper-medium-Q8_0.gguf",
            sizeBytes: 831_538_144,
            sha256: "09e6a65e7de377aa5b10bae24608bc6f8ca2ed04b3993ef10d4a02bcd9a82adf",
            role: .asr,
            family: "whisper",
            parameters: "764M",
            quantization: "Q8_0",
            languages: ["en", "hi", "es", "fr", "de", "ja", "zh"],
            curated: false
        ),
        LocalModelEntry(
            id: "canary-1b-v2",
            name: "Canary 1B v2",
            description: "High-accuracy 1B model across European languages.",
            repository: "handy-computer/canary-1b-v2-gguf",
            revision: "58d13c2c0102229aad45f7e19a77ddc42b41dd9a",
            filename: "canary-1b-v2-Q8_0.gguf",
            sizeBytes: 1_144_290_016,
            sha256: "224f83d1bc487b3303b495a7d6874912fdece93de19d1a04b550829c30a5d289",
            role: .asr,
            family: "canary",
            parameters: "980M",
            quantization: "Q8_0",
            languages: ["en", "de", "fr", "es", "it", "pt"],
            curated: false
        ),
        LocalModelEntry(
            id: "whisper-large-v3",
            name: "Whisper Large v3",
            description: "Full 1.5B Whisper model with maximum multilingual coverage.",
            repository: "handy-computer/whisper-large-v3-gguf",
            revision: "e3e29bee6389c7da4a141406f07bb80ddac5337c",
            filename: "whisper-large-v3-Q8_0.gguf",
            sizeBytes: 1_668_741_440,
            sha256: "2fa1a5f179f8a511a53e2108db270aa4af3ce08cd976af4180e2854666bb4ba3",
            role: .asr,
            family: "whisper",
            parameters: "1.5B",
            quantization: "Q8_0",
            languages: ["en", "hi", "es", "fr", "de", "ja", "zh", "ar"],
            curated: false
        )
    ]

    public static func defaultCatalog(showAll: Bool) -> [LocalModelEntry] {
        showAll ? allCatalogEntries : allCatalogEntries.filter(\.curated)
    }
}
