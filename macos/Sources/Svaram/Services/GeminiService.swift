import Foundation

public enum GeminiServiceError: LocalizedError {
    case missingApiKey
    case emptyAudio
    case apiError(Int, String)
    case emptyModelOutput

    public var errorDescription: String? {
        switch self {
        case .missingApiKey:
            return "Please enter and save your Gemini API Key in Settings."
        case .emptyAudio:
            return "No audio was captured. Press your shortcut key to speak."
        case .apiError(let status, let message):
            return "Gemini API Error (\(status)): \(message)"
        case .emptyModelOutput:
            return "Gemini returned an empty response. Try speaking clearly or selecting another model."
        }
    }
}

public actor GeminiService {
    public static let shared = GeminiService()

    public static let transcriptionModelId = "gemini-3.5-transcribe"
    public static let rewritingModelId = "gemini-3.5-flash-lite"

    private let session: URLSession

    public init() {
        let config = URLSessionConfiguration.default
        config.timeoutIntervalForRequest = 45
        config.timeoutIntervalForResource = 60
        self.session = URLSession(configuration: config)
    }

    // MARK: - Verify API Key & Fetch Available Models
    public func verifyApiKey(_ apiKey: String) async throws -> [String] {
        let trimmed = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else {
            throw GeminiServiceError.missingApiKey
        }

        var request = URLRequest(url: URL(string: "https://generativelanguage.googleapis.com/v1beta/models?pageSize=100")!)
        request.httpMethod = "GET"
        request.setValue(trimmed, forHTTPHeaderField: "x-goog-api-key")

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else {
            throw GeminiServiceError.apiError(0, "Invalid network response")
        }

        if !(200...299).contains(http.statusCode) {
            let errText = extractErrorMessage(from: data) ?? "Invalid API key or network error"
            throw GeminiServiceError.apiError(http.statusCode, errText)
        }

        struct ModelsResponse: Decodable {
            struct ModelEntry: Decodable {
                let name: String
            }
            let models: [ModelEntry]?
        }

        let decoded = try? JSONDecoder().decode(ModelsResponse.self, from: data)
        let names = (decoded?.models ?? []).map { entry in
            entry.name.replacingOccurrences(of: "models/", with: "")
        }
        return names
    }

    // MARK: - Process Voice Audio -> (Original Verbatim Transcript + Structured Output)
    public func processAudio(
        wavData: Data,
        apiKey: String,
        modelId: String = transcriptionModelId,
        mode: OutputMode,
        skipPolishing: Bool = false,
        customSystemInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: [String],
        onStatusUpdate: ((String) -> Void)? = nil
    ) async throws -> (originalTranscript: String, structuredOutput: String, actionTag: String, displayStatus: String) {
        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedKey.isEmpty else {
            throw GeminiServiceError.missingApiKey
        }
        guard wavData.count > 1024 else {
            throw GeminiServiceError.emptyAudio
        }

        onStatusUpdate?("⚡ Transcribing speech...")

        let base64Audio = wavData.base64EncodedString()
        let transcriptionModel = Self.transcriptionModelId
        let systemPrompt = buildFullSystemInstruction(
            baseInstruction: customSystemInstruction.isEmpty ? mode.defaultSystemInstruction : customSystemInstruction,
            mode: mode,
            appContext: appContext,
            dictionaryTerms: dictionaryTerms
        )
        let userDirective = buildAudioDirective(mode: mode, modelId: transcriptionModel, appContext: appContext)

        var rawResponse = ""
        do {
            rawResponse = try await callInteractionsAPI(
                apiKey: trimmedKey,
                modelId: transcriptionModel,
                systemInstruction: systemPrompt,
                base64Audio: base64Audio,
                userDirective: userDirective
            )
        } catch {
            rawResponse = try await callGenerateContentAPI(
                apiKey: trimmedKey,
                modelId: transcriptionModel,
                systemInstruction: systemPrompt,
                base64Audio: base64Audio,
                userDirective: userDirective
            )
        }

        let cleaned = cleanModelOutput(rawResponse)
        guard !cleaned.isEmpty else {
            throw GeminiServiceError.emptyModelOutput
        }

        let appName = appContext.appName.isEmpty ? "Active App" : appContext.appName

        if transcriptionModel.contains("transcribe") {
            if mode == .direct || skipPolishing {
                // Direct transcription mode / opt-out: return raw speech directly without secondary LLM processing
                return (originalTranscript: cleaned, structuredOutput: cleaned, actionTag: "Direct", displayStatus: "⚡ Direct • Pasted!")
            }

            if mode == .smartContextual {
                let actionWord: String
                let cat = appContext.category.lowercased()
                if cat.contains("code") || cat.contains("ide") || cat.contains("ai assistant") || appContext.appName.lowercased().contains("antigravity") {
                    actionWord = "Structuring for"
                } else if cat.contains("message") || cat.contains("chat") {
                    actionWord = "Formatting for"
                } else if cat.contains("email") {
                    actionWord = "Polishing for"
                } else {
                    actionWord = "Adapting for"
                }
                onStatusUpdate?("✨ \(actionWord) \(appName)...")

                do {
                    let smartResult = try await smartTransformText(
                        sourceText: cleaned,
                        apiKey: trimmedKey,
                        modelId: Self.rewritingModelId,
                        appContext: appContext,
                        dictionaryTerms: dictionaryTerms
                    )

                    return (
                        originalTranscript: cleaned,
                        structuredOutput: smartResult.transformedText,
                        actionTag: smartResult.actionTag,
                        displayStatus: smartResult.displayStatus
                    )
                } catch {
                    print("[Svaram] Smart Contextual Polishing failed: \(error). Falling back to raw transcript.")
                    return (
                        originalTranscript: cleaned,
                        structuredOutput: cleaned,
                        actionTag: "Raw Transcript",
                        displayStatus: "⚠️ \(appName) • Pasted Raw"
                    )
                }
            }

            // For all rewriting modes (Polish, Structured Prompt, Key points, Formal, Short, Long):
            onStatusUpdate?("✨ \(mode.processingStatusText)")
            let structured = (try? await transformText(
                sourceText: cleaned,
                apiKey: trimmedKey,
                modelId: Self.rewritingModelId,
                targetMode: mode,
                customSystemInstruction: customSystemInstruction,
                appContext: appContext,
                dictionaryTerms: dictionaryTerms
            )) ?? cleaned
            return (originalTranscript: cleaned, structuredOutput: structured.isEmpty ? cleaned : structured, actionTag: mode.title, displayStatus: mode.completedStatusText)
        }

        let split = splitOriginalAndStructured(from: cleaned)
        return (originalTranscript: split.originalTranscript, structuredOutput: split.structuredOutput, actionTag: mode.title, displayStatus: mode.completedStatusText)
    }

    // MARK: - Smart Contextual Polishing (Unified Gemini 3.5 Flash-Lite Brain)
    public func smartTransformText(
        sourceText: String,
        apiKey: String,
        modelId: String = rewritingModelId,
        appContext: ActiveAppContext,
        dictionaryTerms: [String]
    ) async throws -> (transformedText: String, actionTag: String, displayStatus: String) {
        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedKey.isEmpty else {
            throw GeminiServiceError.missingApiKey
        }

        let appName = appContext.appName.isEmpty ? "Active App" : appContext.appName
        let category = appContext.category

        var dictHint = ""
        if !dictionaryTerms.isEmpty {
            dictHint = "Dictionary: \(dictionaryTerms.joined(separator: ", "))\n"
        }

        let systemPrompt = """
        You are Svaram's intelligent context-preserving text polisher for \(appName) (\(category)).
        First line MUST be: [DECISION: <Action Tag>]
        Followed immediately by the final transformed text.

        Directives:
        1. In AI Coding Environments & IDEs (\(appName) such as Antigravity, Cursor, Xcode, VS Code, Terminal):
           - If user asks a simple question or short query (< 2 sentences):
             Output a clean, well-punctuated direct question without markdown headers or boilerplate. (Tag: Clean Question)
           - If user speaks detailed instructions, task descriptions, or multi-sentence thoughts:
             CRITICAL: PRESERVE ALL CONTEXT, background rationale, technical constraints, and specific details spoken by the user. Do NOT summarize or discard details into terse bullet points.
             Structure the speech into an agent-ready prompt:
             **Context & Goal:** [Preserve full context, background, and intent in clear, articulate prose]
             **Requirements & Details:** [Clean, comprehensive breakdown of technical requirements and specific steps mentioned]
             (Tag: Structured Prompt)

        2. In Chat & Messaging Apps (Slack, Teams, WhatsApp, Messages, Discord):
           - Format into a natural, conversational messaging tone with fillers and stutters removed.
           - Maintain the user's authentic voice and full meaning without markdown headers or formal corporate structures. (Tag: Chat Message)

        3. In Email & Formal Communications (Mail, Outlook):
           - Polish into an articulate, professional email format with proper paragraphs, courteous tone, and clear flow, retaining every specific detail and action item. (Tag: Executive Email)

        4. In General & Document Apps (Browsers, Notes, Docs, Other):
           - Natural conversational polish: correct grammar, stutters, and punctuation while faithfully preserving all context, ideas, and complete thoughts. (Tag: Polished Speech)

        Output ONLY the [DECISION: ...] tag line, followed by the transformed text.
        \(dictHint)
        """

        let prompt = sourceText

        let rawResult: String
        do {
            let res = try await callInteractionsAPI(
                apiKey: trimmedKey,
                modelId: modelId,
                systemInstruction: systemPrompt,
                base64Audio: nil,
                userDirective: prompt,
                thinkingLevel: "minimal"
            )
            rawResult = res
        } catch {
            rawResult = try await callGenerateContentAPI(
                apiKey: trimmedKey,
                modelId: modelId,
                systemInstruction: systemPrompt,
                base64Audio: nil,
                userDirective: prompt,
                thinkingLevel: "minimal"
            )
        }

        let cleaned = cleanModelOutput(rawResult)
        return parseDecisionAndText(rawText: cleaned, appName: appName, fallbackText: sourceText)
    }

    public func parseDecisionAndText(
        rawText: String,
        appName: String,
        fallbackText: String
    ) -> (transformedText: String, actionTag: String, displayStatus: String) {
        let lines = rawText.components(separatedBy: .newlines)
        if let firstLine = lines.first, firstLine.contains("[DECISION:"), let tagEnd = firstLine.range(of: "]") {
            let start = firstLine.range(of: "[DECISION:")!.upperBound
            let tag = String(firstLine[start..<tagEnd.lowerBound]).trimmingCharacters(in: .whitespaces)
            let remainingText = lines.dropFirst().joined(separator: "\n").trimmingCharacters(in: .whitespacesAndNewlines)
            let finalOutput = remainingText.isEmpty ? rawText : remainingText

            let icon: String
            switch tag.lowercased() {
            case let t where t.contains("question"): icon = "⚡"
            case let t where t.contains("prompt") || t.contains("task") || t.contains("spec"): icon = "✨"
            case let t where t.contains("chat") || t.contains("message"): icon = "💬"
            case let t where t.contains("email") || t.contains("mail") || t.contains("formal"): icon = "✉️"
            default: icon = "✓"
            }

            let status = "\(icon) \(appName) • \(tag)"
            return (transformedText: finalOutput, actionTag: tag, displayStatus: status)
        }

        return (transformedText: rawText.isEmpty ? fallbackText : rawText, actionTag: "Polished", displayStatus: "✓ \(appName) • Polished")
    }

    // MARK: - Transform Existing Text (Rewriting Text with Gemini 3.5 Flash-Lite & Minimal Thinking)
    public func transformText(
        sourceText: String,
        apiKey: String,
        modelId: String = rewritingModelId,
        targetMode: OutputMode,
        customSystemInstruction: String,
        appContext: ActiveAppContext = .empty,
        dictionaryTerms: [String]
    ) async throws -> String {
        if targetMode == .direct {
            return sourceText
        }

        let trimmedKey = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmedKey.isEmpty else {
            throw GeminiServiceError.missingApiKey
        }

        let systemPrompt = buildFullSystemInstruction(
            baseInstruction: customSystemInstruction.isEmpty ? targetMode.defaultSystemInstruction : customSystemInstruction,
            mode: targetMode,
            appContext: appContext,
            dictionaryTerms: dictionaryTerms
        )

        let effectiveModel = Self.rewritingModelId
        let prompt = """
        Transform the following spoken transcript using the '\(targetMode.title)' style rules in your system instructions.
        Output ONLY the final transformed text with no preamble or commentary:

        \"\"\"
        \(sourceText)
        \"\"\"
        """

        do {
            let res = try await callInteractionsAPI(
                apiKey: trimmedKey,
                modelId: effectiveModel,
                systemInstruction: systemPrompt,
                base64Audio: nil,
                userDirective: prompt,
                thinkingLevel: "minimal"
            )
            let cleaned = cleanModelOutput(res)
            if !cleaned.isEmpty { return cleaned }
        } catch {
            // Fall through to generateContent
        }

        let fallback = try await callGenerateContentAPI(
            apiKey: trimmedKey,
            modelId: effectiveModel,
            systemInstruction: systemPrompt,
            base64Audio: nil,
            userDirective: prompt,
            thinkingLevel: "minimal"
        )
        return cleanModelOutput(fallback)
    }

    // MARK: - Interactions API (/v1beta/interactions)
    private func callInteractionsAPI(
        apiKey: String,
        modelId: String,
        systemInstruction: String,
        base64Audio: String?,
        userDirective: String,
        thinkingLevel: String? = nil
    ) async throws -> String {
        let url = URL(string: "https://generativelanguage.googleapis.com/v1beta/interactions")!
        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue(apiKey, forHTTPHeaderField: "x-goog-api-key")

        var inputItems: [[String: Any]] = []
        if let audioB64 = base64Audio {
            inputItems.append([
                "type": "audio",
                "mime_type": "audio/wav",
                "data": audioB64
            ])
        }
        inputItems.append([
            "type": "text",
            "text": userDirective
        ])

        var body: [String: Any] = [
            "model": modelId,
            "input": inputItems,
            "store": false
        ]
        if !modelId.contains("transcribe") {
            body["system_instruction"] = systemInstruction
        }

        if let level = thinkingLevel {
            body["generation_config"] = [
                "thinking_level": level
            ]
        }

        request.httpBody = try JSONSerialization.data(withJSONObject: body)

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else {
            throw GeminiServiceError.apiError(0, "No HTTP response")
        }

        guard (200...299).contains(http.statusCode) else {
            let msg = extractErrorMessage(from: data) ?? "HTTP \(http.statusCode)"
            throw GeminiServiceError.apiError(http.statusCode, msg)
        }

        if let text = parseInteractionsResponse(data: data), !text.isEmpty {
            return text
        }
        throw GeminiServiceError.emptyModelOutput
    }

    // MARK: - GenerateContent API (/v1beta/models/{model}:generateContent)
    private func callGenerateContentAPI(
        apiKey: String,
        modelId: String,
        systemInstruction: String,
        base64Audio: String?,
        userDirective: String,
        thinkingLevel: String? = nil
    ) async throws -> String {
        let encodedModel = modelId.addingPercentEncoding(withAllowedCharacters: .urlPathAllowed) ?? modelId
        let url = URL(string: "https://generativelanguage.googleapis.com/v1beta/models/\(encodedModel):generateContent")!
        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue(apiKey, forHTTPHeaderField: "x-goog-api-key")

        var parts: [[String: Any]] = []
        if let audioB64 = base64Audio {
            parts.append([
                "inlineData": [
                    "mimeType": "audio/wav",
                    "data": audioB64
                ]
            ])
        }
        parts.append([
            "text": userDirective
        ])

        var body: [String: Any] = [
            "contents": [
                [
                    "role": "user",
                    "parts": parts
                ]
            ]
        ]

        if !modelId.contains("transcribe") {
            body["systemInstruction"] = [
                "parts": [
                    ["text": systemInstruction]
                ]
            ]
        }

        if let level = thinkingLevel {
            body["generationConfig"] = [
                "thinkingConfig": [
                    "thinkingLevel": level
                ]
            ]
        }

        request.httpBody = try JSONSerialization.data(withJSONObject: body)

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else {
            throw GeminiServiceError.apiError(0, "No HTTP response")
        }

        guard (200...299).contains(http.statusCode) else {
            let msg = extractErrorMessage(from: data) ?? "HTTP \(http.statusCode)"
            throw GeminiServiceError.apiError(http.statusCode, msg)
        }

        if let text = parseGenerateContentResponse(data: data), !text.isEmpty {
            return text
        }
        throw GeminiServiceError.emptyModelOutput
    }

    // MARK: - Context & Prompt Builders
    private func buildFullSystemInstruction(
        baseInstruction: String,
        mode: OutputMode,
        appContext: ActiveAppContext,
        dictionaryTerms: [String]
    ) -> String {
        var sections: [String] = [baseInstruction]

        var contextLines: [String] = []
        if !appContext.appName.isEmpty {
            contextLines.append("- Active Application: \(appContext.appName) (Category: \(appContext.category))")
        }
        if !dictionaryTerms.isEmpty {
            contextLines.append("- Personal Dictionary / Preferred Spellings (always use these exact spellings when phonetically matched): \(dictionaryTerms.joined(separator: ", "))")
        }
        if !appContext.selectedText.isEmpty {
            contextLines.append("- Currently Highlighted Text in Active Window:\n\"\"\"\n\(appContext.selectedText.prefix(1500))\n\"\"\"")
        } else if !appContext.surroundingText.isEmpty {
            contextLines.append("- Text Immediately Before Cursor in Active Window:\n\"\"\"\n\(appContext.surroundingText.suffix(400))\n\"\"\"")
        }

        if !contextLines.isEmpty {
            sections.append("ACTIVE MACBOOK CONTEXT:\n" + contextLines.joined(separator: "\n"))
        }

        return sections.joined(separator: "\n\n")
    }

    private func buildAudioDirective(mode: OutputMode, modelId: String, appContext: ActiveAppContext) -> String {
        if modelId.contains("transcribe") {
            return "Transcribe this audio accurately."
        }
        return """
        Listen to the attached voice recording.
        If the recording is completely silent or contains no speech, output only: [SILENT]

        Otherwise, return the exact verbatim transcript first, followed by the separator `===SVARAM_SPLIT===`, followed by the final '\(mode.title)' output following your system instructions:
        <verbatim transcript>
        ===SVARAM_SPLIT===
        <final \(mode.title) output>
        """
    }

    private func splitOriginalAndStructured(from response: String) -> (originalTranscript: String, structuredOutput: String) {
        let delimiter: String?
        if response.contains("===SVARAM_SPLIT===") {
            delimiter = "===SVARAM_SPLIT==="
        } else if response.contains("===SVARA_SPLIT===") {
            delimiter = "===SVARA_SPLIT==="
        } else {
            delimiter = nil
        }

        if let sep = delimiter {
            let parts = response.components(separatedBy: sep)
            let orig = parts.first?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
            let structured = parts.dropFirst().joined(separator: "\n").trimmingCharacters(in: .whitespacesAndNewlines)
            if !structured.isEmpty {
                return (orig.isEmpty ? structured : orig, structured)
            }
        }
        return (response, response)
    }

    // MARK: - Response Parsers
    private func parseInteractionsResponse(data: Data) -> String? {
        guard let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            return nil
        }

        if let direct = json["output_text"] as? String, !direct.isEmpty {
            return direct
        }

        if let steps = json["steps"] as? [[String: Any]] {
            var texts: [String] = []
            for step in steps where (step["type"] as? String) == "model_output" {
                if let content = step["content"] as? [[String: Any]] {
                    for part in content where (part["type"] as? String) == "text" {
                        if let t = part["text"] as? String {
                            texts.append(t)
                        }
                    }
                }
            }
            if !texts.isEmpty {
                return texts.joined()
            }
        }

        if let outputs = json["outputs"] as? [[String: Any]] {
            var texts: [String] = []
            for item in outputs where (item["type"] as? String) == "text" {
                if let t = item["text"] as? String {
                    texts.append(t)
                }
            }
            if !texts.isEmpty {
                return texts.joined()
            }
        }

        return nil
    }

    private func parseGenerateContentResponse(data: Data) -> String? {
        guard let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let candidates = json["candidates"] as? [[String: Any]],
              let first = candidates.first,
              let content = first["content"] as? [String: Any],
              let parts = content["parts"] as? [[String: Any]] else {
            return nil
        }

        var texts: [String] = []
        for part in parts {
            if let isThought = part["thought"] as? Bool, isThought {
                continue
            }
            if let t = part["text"] as? String {
                texts.append(t)
            }
        }
        return texts.joined()
    }

    private func extractErrorMessage(from data: Data) -> String? {
        guard let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            return String(data: data, encoding: .utf8)
        }
        if let err = json["error"] as? [String: Any], let msg = err["message"] as? String {
            return msg
        }
        if let msg = json["message"] as? String {
            return msg
        }
        return nil
    }

    private func cleanModelOutput(_ raw: String) -> String {
        let trimmed = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        if trimmed == "[SILENT]" || trimmed == "`[SILENT]`" {
            return ""
        }
        return trimmed
    }
}
