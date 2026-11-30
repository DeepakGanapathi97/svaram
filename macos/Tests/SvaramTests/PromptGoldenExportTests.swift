import Foundation
import Testing
import SvaramCore

/// Exports the exact prompts the macOS client builds today, so Svaram Cloud's server-built prompts
/// can be checked against them byte for byte. Writes only when SVARAM_PROMPT_GOLDENS names a file:
///   SVARAM_PROMPT_GOLDENS=/abs/path/prompt-goldens.json swift test --filter PromptGoldenExport, then gzip -9 it into backend/tests/fixtures/
@Suite("Prompt golden export")
struct PromptGoldenExportTests {
    static let contexts: [(String, ActiveAppContext)] = [
        ("empty", .empty),
        ("studio", .studio),
        ("cursor", ActiveAppContext(
            appName: "Cursor", bundleId: "com.todesktop.230313mzl4w4u92", category: "Code / IDE",
            windowTitle: "SmartPromptBuilder.swift — svaram", documentName: "Sources/SmartPromptBuilder.swift",
            selectedText: "func buildResult() -> Icon { resolve(<tag> & \"x\") }", surroundingText: "let a = 1\nlet b = 2")),
        ("cursor_long_selection", ActiveAppContext(
            appName: "Cursor", bundleId: "com.todesktop.cursor", category: "Code / IDE",
            selectedText: String(repeating: "protocol migration constraint verification ", count: 4))),
        ("chrome_chatgpt", ActiveAppContext(
            appName: "Google Chrome", bundleId: "com.google.Chrome", category: "General",
            windowTitle: "ChatGPT", surroundingText: "Ask anything")),
        ("safari_gmail", ActiveAppContext(
            appName: "Safari", bundleId: "com.apple.Safari", category: "General", windowTitle: "Inbox (3) - Gmail")),
        ("arc_github", ActiveAppContext(
            appName: "Arc", bundleId: "company.thebrowser.Browser", category: "General",
            windowTitle: "Pull request #42 · acme/api", documentName: "https://github.com/acme/api/pull/42")),
        ("slack", ActiveAppContext(appName: "Slack", bundleId: "com.tinyspeck.slackmacgap", category: "Messaging / Chat",
            windowTitle: "#eng-launch", surroundingText: "Priya: are we shipping today?")),
        ("mail", ActiveAppContext(appName: "Mail", bundleId: "com.apple.mail", category: "Email", windowTitle: "Re: Q3 plan")),
        ("notion", ActiveAppContext(appName: "Notion", bundleId: "notion.id", category: "Notes / Docs", documentName: "Pilot notes")),
        ("secure", ActiveAppContext(appName: "1Password", bundleId: "com.1password", category: "General",
            windowTitle: "Vault", selectedText: "secret", isSecureField: true)),
        ("unnamed", ActiveAppContext(appName: "", bundleId: "", category: "", windowTitle: "notes.py")),
    ]

    static let sources: [(String, String?)] = [
        ("none", nil),
        ("short_question", "what does this function return?"),
        ("command", "rename buildResult icon helper to resolveActionIcon and run the tests"),
        ("explicit_role", "work as a senior security engineer and review the auth flow for token leaks"),
        ("named_role", "reply as Priya and tell the team the launch moves to Friday"),
        ("negated_role", "do not act as a reviewer, just fix the typo in the header"),
        ("deep", "design the multi-tenant architecture with zero trust key rotation, list the trade-offs, acceptance criteria and non-goals for the distributed cache"),
        ("spec_long", "we need to refactor the authentication pipeline, define the requirements and constraints, cover edge cases and failure modes, keep the latency budget under two hundred milliseconds and add verification steps for every protocol change we make in this migration"),
        ("hinglish", "kal ki meeting prepone karo aur sabko 2 lakh budget wala deck bhej do"),
        ("escape", "compare <div> & <span> handling in R&D's \"parser\""),
    ]

    static let dictionaries: [[String]] = [[], ["Svaram", "SwiftUI", "prepone", "R&D <beta>"]]
    static let customs: [String] = ["", "Write it as a haiku about <code> & tests."]

    struct Case: Encodable {
        let id: String
        let kind: String
        let params: [String: AnyEncodable]
        let systemInstruction: String
        let userText: String
    }

    struct AnyEncodable: Encodable {
        let value: Encodable
        init(_ value: Encodable) { self.value = value }
        func encode(to encoder: Encoder) throws { try value.encode(to: encoder) }
    }

    struct ContextJSON: Encodable {
        let appName, bundleId, category, windowTitle, documentName, selectedText, surroundingText: String
        let isSecureField: Bool
        init(_ c: ActiveAppContext) {
            appName = c.appName; bundleId = c.bundleId; category = c.category; windowTitle = c.windowTitle
            documentName = c.documentName; selectedText = c.selectedText; surroundingText = c.surroundingText
            isSecureField = c.isSecureField
        }
    }

    static func buildCases() -> [Case] {
        var cases: [Case] = []
        // Dictation (audio): every mode, skip-polishing, cursor/persona toggles, durations.
        for (ctxName, ctx) in contexts {
            for mode in OutputMode.allCases {
                for dict in dictionaries {
                    for custom in (mode == .smartContextual || mode == .structuredPrompt || mode == .polish ? customs : [""]) {
                        for (include, persona) in [(true, true), (false, true), (true, false)] {
                            for duration in [nil, 3.0, 25.0] as [Double?] {
                                if ctxName != "cursor" && ctxName != "slack" && (dict.count > 0 || !custom.isEmpty) && duration != nil { continue }
                                for skip in (mode == .smartContextual ? [false, true] : [false]) {
                                    let system = SmartPromptBuilder.buildSystemInstruction(
                                        mode: mode, skipPolishing: skip, appContext: ctx, dictionaryTerms: dict,
                                        customInstruction: custom, includeCursorContext: include,
                                        enableDynamicPersona: persona, sourceText: nil, audioDurationSeconds: duration)
                                    let styled = mode != .direct && !skip
                                    var params: [String: AnyEncodable] = [
                                        "mode": AnyEncodable(mode.rawValue), "skipPolishing": AnyEncodable(skip),
                                        "appContext": AnyEncodable(ContextJSON(ctx)), "dictionaryTerms": AnyEncodable(dict),
                                        "customInstruction": AnyEncodable(custom), "includeCursorContext": AnyEncodable(include),
                                        "enableDynamicPersona": AnyEncodable(persona),
                                    ]
                                    if let duration { params["audioDurationSeconds"] = AnyEncodable(duration) }
                                    cases.append(Case(
                                        id: "dictate/\(ctxName)/\(mode.rawValue)/d\(dict.count)/c\(custom.isEmpty ? 0 : 1)/i\(include)/p\(persona)/t\(duration.map { String($0) } ?? "nil")/s\(skip)",
                                        kind: "dictate", params: params, systemInstruction: system,
                                        userText: GeminiService.dictationUserText(isSmartOrStyled: styled)))
                                }
                            }
                        }
                    }
                }
            }
        }
        // Smart re-style of existing text (Transcripts and Studio).
        for (ctxName, ctx) in contexts {
            for (srcName, src) in sources where src != nil {
                for (include, persona) in [(true, true), (false, true), (true, false)] {
                    let dict = ctxName == "cursor" ? dictionaries[1] : []
                    let system = SmartPromptBuilder.buildSystemInstruction(
                        mode: .smartContextual, skipPolishing: false, appContext: ctx, dictionaryTerms: dict,
                        includeCursorContext: include, enableDynamicPersona: persona, sourceText: src)
                    cases.append(Case(
                        id: "smart_transform/\(ctxName)/\(srcName)/i\(include)/p\(persona)", kind: "smart_transform",
                        params: [
                            "sourceText": AnyEncodable(src!), "appContext": AnyEncodable(ContextJSON(ctx)),
                            "dictionaryTerms": AnyEncodable(dict), "includeCursorContext": AnyEncodable(include),
                            "enableDynamicPersona": AnyEncodable(persona),
                        ],
                        systemInstruction: system, userText: GeminiService.smartTransformUserText(sourceText: src!)))
                }
            }
        }
        // Named-mode text transforms.
        for (ctxName, ctx) in contexts where ["empty", "studio", "cursor", "slack", "mail", "unnamed"].contains(ctxName) {
            for mode in OutputMode.allCases where mode != .direct {
                for (srcName, src) in sources where src != nil {
                    for custom in (mode == .structuredPrompt ? customs : [""]) {
                        for persona in [true, false] {
                            let dict = ctxName == "cursor" ? dictionaries[1] : []
                            let system = GeminiService.buildTextTransformSystemInstruction(
                                targetMode: mode, customSystemInstruction: custom, appContext: ctx, dictionaryTerms: dict,
                                includeCursorContext: true, enableDynamicPersona: persona, sourceText: src)
                            cases.append(Case(
                                id: "transform/\(ctxName)/\(mode.rawValue)/\(srcName)/c\(custom.isEmpty ? 0 : 1)/p\(persona)",
                                kind: "transform",
                                params: [
                                    "mode": AnyEncodable(mode.rawValue), "sourceText": AnyEncodable(src!),
                                    "customInstruction": AnyEncodable(custom), "appContext": AnyEncodable(ContextJSON(ctx)),
                                    "dictionaryTerms": AnyEncodable(dict), "includeCursorContext": AnyEncodable(true),
                                    "enableDynamicPersona": AnyEncodable(persona),
                                ],
                                systemInstruction: system,
                                userText: GeminiService.transformUserText(targetMode: mode, sourceText: src!)))
                        }
                    }
                }
            }
        }
        return cases
    }

    @Test("Export prompt goldens when SVARAM_PROMPT_GOLDENS is set")
    func exportGoldens() throws {
        let cases = Self.buildCases()
        #expect(cases.count > 300)
        #expect(Set(cases.map(\.id)).count == cases.count)
        guard let path = ProcessInfo.processInfo.environment["SVARAM_PROMPT_GOLDENS"], !path.isEmpty else { return }
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]
        try encoder.encode(cases).write(to: URL(fileURLWithPath: path))
    }
}
