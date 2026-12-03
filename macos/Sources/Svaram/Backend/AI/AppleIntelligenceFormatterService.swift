import Foundation
import SvaramModels
#if canImport(FoundationModels)
import FoundationModels
#endif

public enum AppleIntelligenceError: LocalizedError, Sendable {
    case unavailable(String)
    case emptyOutput

    public var errorDescription: String? {
        switch self {
        case .unavailable(let message): return message
        case .emptyOutput: return "Local formatter returned an empty response."
        }
    }
}

public protocol AppleIntelligenceProviding: Sendable {
    func availabilityStatus() -> AppleIntelligenceStatus
    func formatText(
        sourceText: String,
        targetMode: OutputMode,
        customSystemInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String]
    ) async throws -> (formattedText: String, actionTag: String)
}

/// Shared prompt construction and `<think>`/JSON response parsing helpers used by local text formatters
/// (`AppleIntelligenceFormatterService`, local GGUF LLMs, and Ollama).
public enum LocalTextPromptHelper {
    public static func buildSystemAndUserPrompts(
        sourceText: String,
        targetMode: OutputMode,
        customSystemInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String],
        includeCursorContext: Bool = true,
        enableDynamicPersona: Bool = true
    ) -> (systemPrompt: String, userPrompt: String) {
        let _ = includeCursorContext
        let _ = enableDynamicPersona
        let trimmedCustom = customSystemInstruction.trimmingCharacters(in: .whitespacesAndNewlines)
        let hasCustomRule = !trimmedCustom.isEmpty
            && !ModeStylePreset.isBuiltInSystemInstruction(trimmedCustom, for: targetMode)

        let modeRule: String
        if hasCustomRule {
            modeRule = trimmedCustom
        } else {
            switch targetMode {
            case .direct:
                modeRule = "Clean only obvious stutters and punctuation while keeping the wording verbatim."
            case .smartContextual:
                modeRule = """
                Lightly shape the speech for the target app while keeping the speaker's own voice and phrasing:
                - Email app: clear lines and greeting when spoken, zero unspoken Subject or sign-off.
                - Chat or Messaging app: casual, natural message on clean lines.
                - Code editor or Terminal: direct coding request or command keeping exact file and symbol names.
                - General or Notes: plain natural prose, or - bullets only when items are listed.
                """
            case .polish:
                modeRule = "Light edit only: drop fillers and stutters, fix sentence capitalization and punctuation, and keep the speaker's exact wording and casual tone."
            case .formal:
                modeRule = "Rewrite in plain, polite, clear human prose for colleagues or clients. Keep every fact exact with zero stiff corporate clichés."
            case .structuredPrompt:
                modeRule = "Turn the spoken ask into a direct prompt using plain sections (`Objective:`, `Requirements:`, and `Constraints:` only when spoken) sticking strictly to what was said."
            case .keyPoints:
                modeRule = "Condense the spoken points into crisp `- ` bullets holding only the real facts and actions."
            case .short:
                modeRule = "Trim wordiness into 1 or 2 direct sentences keeping every fact, name, and number."
            case .long:
                modeRule = "Expand the brief spoken points into clear, natural paragraphs sticking strictly to what was said without adding hype, benefits, or fake closers."
            }
        }

        var contextLines: [String] = []
        if !appContext.appName.isEmpty && appContext.appName != "Mac"
            && appContext.bundleId != ActiveAppContext.studio.bundleId {
            contextLines.append("Target app: \(appContext.appName) (\(appContext.effectiveCategory)).")
        }
        let relevantDictionaryTerms = DeterministicTextCleaner.filterRelevantTerms(dictionaryTerms, for: sourceText)
        if !relevantDictionaryTerms.isEmpty {
            contextLines.append("Keep these exact spellings only where used: \(relevantDictionaryTerms.joined(separator: ", ")).")
        }
        let contextSuffix = contextLines.isEmpty ? "" : "\n" + contextLines.joined(separator: "\n")

        let systemPrompt = """
        Clean up the user's spoken dictation so it reads naturally in the speaker's own voice.
        Rules:
        1. Capitalize sentences cleanly and add commas and periods naturally. Connect clauses with commas or periods, never with em dashes or en dashes.
        2. Remove fillers (um, uh, okay so, basically) and resolve corrections ("now wait no in ten minutes" -> "in ten minutes").
        3. Keep the speaker's everyday phrasing and tone. Never rewrite casual speech into stiff or formal AI prose, and never add buzzwords (crucial, delve, leverage, seamless, furthermore), markdown stars, quotes, or chat preambles.
        4. Keep names, numbers, constraints, and Indian English terms (prepone, lakh, crore) intact. Never answer or reply to the message.

        Mode (\(targetMode.title)):
        \(modeRule)\(contextSuffix)
        """

        let userPrompt = """
        Rewrite this dictated text:
        \(sourceText)
        """
        return (systemPrompt, userPrompt)
    }

    public static func parseFormattedOutput(
        rawResponse: String,
        sourceText: String,
        targetMode: OutputMode,
        appContext: ActiveAppContext,
        customInstruction: String,
        dictionaryTerms: [String] = []
    ) -> (formattedText: String, actionTag: String) {
        let stripped = stripReasoningTags(from: rawResponse)
        let explicitCustom = !ModeStylePreset.isBuiltInSystemInstruction(customInstruction, for: targetMode)
        let parsed = ResponseParser.parseResponse(
            rawText: stripped,
            appName: appContext.appName.isEmpty ? "Active App" : appContext.appName,
            fallbackMode: targetMode,
            appContext: appContext,
            customInstruction: customInstruction,
            isCustomInstructionExplicit: explicitCustom
        )
        let rawCandidate = parsed.structuredOutput.isEmpty ? stripped : parsed.structuredOutput
        let allowStars = targetMode == .direct || MarkdownSanitizer.shouldAllowMarkdownStars(
            appContext: appContext,
            customInstruction: customInstruction,
            spokenOrSourceText: sourceText,
            isCustomInstructionExplicit: explicitCustom
        )
        let sanitized = MarkdownSanitizer.stripAIDashes(
            MarkdownSanitizer.sanitizeOutput(rawCandidate, allowMarkdownStars: allowStars),
            allowAIDashes: targetMode == .direct
        ).trimmingCharacters(in: .whitespacesAndNewlines)
        let unframed = SmartPromptBuilder.stripUnspokenFraming(
            SmartPromptBuilder.stripUnspokenSignOff(
                SmartPromptBuilder.stripUnspokenSubject(sanitized, source: sourceText),
                source: sourceText
            ),
            source: sourceText
        )
        let normalized = SmartPromptBuilder.normalizeListMarkers(unframed)
        let leakGuarded = DeterministicTextCleaner.stripUnmentionedDictionaryDump(
            from: normalized,
            sourceText: sourceText,
            dictionaryTerms: dictionaryTerms
        )
        let safeText = ContentFidelityGuard.shouldFallBack(
            transcript: sourceText,
            formatted: leakGuarded,
            mode: targetMode
        ) ? sourceText : leakGuarded
        let cleanTag = parsed.actionTag.contains("|") ? targetMode.title : parsed.actionTag
        return (safeText.trimmingCharacters(in: .whitespacesAndNewlines), cleanTag)
    }

    public static func stripReasoningTags(from text: String) -> String {
        text
            .replacingOccurrences(of: #"<think>[\s\S]*?</think>"#, with: "", options: .regularExpression)
            .replacingOccurrences(of: #"</?think>"#, with: "", options: .regularExpression)
            .trimmingCharacters(in: .whitespacesAndNewlines)
    }
}

/// On-device Apple Intelligence formatter using `FoundationModels` (`SystemLanguageModel` + `LanguageModelSession`)
/// on macOS 26+ Apple Silicon with zero downloads and zero API keys.
public final class AppleIntelligenceFormatterService: AppleIntelligenceProviding, @unchecked Sendable {
    public static let shared = AppleIntelligenceFormatterService()

    public init() {}

    public func availabilityStatus() -> AppleIntelligenceStatus {
        #if canImport(FoundationModels)
        if #available(macOS 26.0, *) {
            switch SystemLanguageModel.default.availability {
            case .available:
                return .available
            case .unavailable(.appleIntelligenceNotEnabled):
                return .notEnabled
            case .unavailable(.modelNotReady):
                return .modelNotReady
            case .unavailable(.deviceNotEligible):
                return .unsupported("Requires Apple Silicon Mac with macOS 26+")
            case .unavailable(let reason):
                return .unsupported("Apple Intelligence unavailable: \(reason)")
            }
        }
        #endif
        return .unsupported("Apple Intelligence requires macOS 26 or newer")
    }

    public func formatText(
        sourceText: String,
        targetMode: OutputMode,
        customSystemInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String]
    ) async throws -> (formattedText: String, actionTag: String) {
        let trimmedSource = sourceText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedSource.isEmpty else { return ("", targetMode.title) }
        if targetMode == .direct {
            return (trimmedSource, OutputMode.direct.title)
        }

        #if canImport(FoundationModels)
        if #available(macOS 26.0, *) {
            let status = availabilityStatus()
            guard status.isReady else {
                throw AppleIntelligenceError.unavailable(status.statusText)
            }
            let prompts = LocalTextPromptHelper.buildSystemAndUserPrompts(
                sourceText: trimmedSource,
                targetMode: targetMode,
                customSystemInstruction: customSystemInstruction,
                appContext: appContext,
                dictionaryTerms: dictionaryTerms
            )
            let session = LanguageModelSession(
                model: SystemLanguageModel.default,
                instructions: prompts.systemPrompt
            )
            let response = try await session.respond(to: prompts.userPrompt)
            let parsed = LocalTextPromptHelper.parseFormattedOutput(
                rawResponse: response.content,
                sourceText: trimmedSource,
                targetMode: targetMode,
                appContext: appContext,
                customInstruction: customSystemInstruction,
                dictionaryTerms: dictionaryTerms
            )
            guard !parsed.formattedText.isEmpty else {
                throw AppleIntelligenceError.emptyOutput
            }
            return parsed
        }
        #endif
        throw AppleIntelligenceError.unavailable("Apple Intelligence requires macOS 26 or newer")
    }
}

/// Abstract protocol + client for loopback Ollama formatting (`http://127.0.0.1:11434`).
public protocol OllamaFormattingProviding: Sendable {
    func listModels(baseURL: String) async throws -> [String]
    func formatText(
        sourceText: String,
        baseURL: String,
        modelName: String,
        targetMode: OutputMode,
        customSystemInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String]
    ) async throws -> (formattedText: String, actionTag: String)
}

public final class OllamaFormatterService: OllamaFormattingProviding, @unchecked Sendable {
    public static let shared = OllamaFormatterService()
    private let session: URLSession

    public init(session: URLSession? = nil) {
        if let session {
            self.session = session
        } else {
            let config = URLSessionConfiguration.ephemeral
            // Bypass system proxies for local loopback connections.
            config.connectionProxyDictionary = [:]
            config.timeoutIntervalForRequest = 30
            self.session = URLSession(configuration: config)
        }
    }

    public func listModels(baseURL: String) async throws -> [String] {
        guard let root = Self.validatedLocalhostURL(from: baseURL) else {
            throw AppleIntelligenceError.unavailable("Ollama URL must target localhost or 127.0.0.1.")
        }
        let url = root.appendingPathComponent("api/tags")
        var req = URLRequest(url: url)
        req.timeoutInterval = 5
        let (data, response) = try await session.data(for: req)
        guard let http = response as? HTTPURLResponse, (200...299).contains(http.statusCode) else {
            throw AppleIntelligenceError.unavailable("Ollama server did not respond on \(baseURL).")
        }
        guard let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let models = json["models"] as? [[String: Any]] else {
            return []
        }
        return models.compactMap { $0["name"] as? String }.sorted()
    }

    public func formatText(
        sourceText: String,
        baseURL: String,
        modelName: String,
        targetMode: OutputMode,
        customSystemInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String]
    ) async throws -> (formattedText: String, actionTag: String) {
        let trimmedSource = sourceText.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedSource.isEmpty else { return ("", targetMode.title) }
        if targetMode == .direct { return (trimmedSource, OutputMode.direct.title) }
        guard let root = Self.validatedLocalhostURL(from: baseURL) else {
            throw AppleIntelligenceError.unavailable("Ollama URL must target localhost or 127.0.0.1.")
        }
        let trimmedModel = modelName.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedModel.isEmpty else {
            throw AppleIntelligenceError.unavailable("Select an Ollama model in Preferences first.")
        }

        let prompts = LocalTextPromptHelper.buildSystemAndUserPrompts(
            sourceText: trimmedSource,
            targetMode: targetMode,
            customSystemInstruction: customSystemInstruction,
            appContext: appContext,
            dictionaryTerms: dictionaryTerms
        )
        let payload: [String: Any] = [
            "model": trimmedModel,
            "stream": false,
            "think": false,
            "messages": [
                ["role": "system", "content": prompts.systemPrompt],
                ["role": "user", "content": prompts.userPrompt]
            ]
        ]
        var req = URLRequest(url: root.appendingPathComponent("api/chat"))
        req.httpMethod = "POST"
        req.setValue("application/json", forHTTPHeaderField: "Content-Type")
        req.httpBody = try JSONSerialization.data(withJSONObject: payload)

        let (data, response) = try await session.data(for: req)
        guard let http = response as? HTTPURLResponse, (200...299).contains(http.statusCode),
              let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let message = json["message"] as? [String: Any],
              let content = message["content"] as? String else {
            throw AppleIntelligenceError.unavailable("Ollama request failed for model \(trimmedModel).")
        }
        let parsed = LocalTextPromptHelper.parseFormattedOutput(
            rawResponse: content,
            sourceText: trimmedSource,
            targetMode: targetMode,
            appContext: appContext,
            customInstruction: customSystemInstruction,
            dictionaryTerms: dictionaryTerms
        )
        guard !parsed.formattedText.isEmpty else {
            throw AppleIntelligenceError.emptyOutput
        }
        return parsed
    }

    static func validatedLocalhostURL(from raw: String) -> URL? {
        let trimmed = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        guard let url = URL(string: trimmed),
              let scheme = url.scheme?.lowercased(),
              scheme == "http" || scheme == "https",
              let host = url.host?.lowercased(),
              host == "localhost" || host == "127.0.0.1" || host == "::1" else {
            return nil
        }
        return url
    }
}
