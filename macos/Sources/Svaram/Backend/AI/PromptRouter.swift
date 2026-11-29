import Foundation
import SvaramModels

public enum PromptSurfaceRoute: String, Equatable, Sendable {
    case aiAndIDE = "ai_and_ide"
    case messaging = "messaging"
    case email = "email"
    case notesAndDocs = "notes_and_docs"
    case general = "general"
    case studio = "studio"

    public static func from(appContext: ActiveAppContext) -> PromptSurfaceRoute {
        switch appContext.effectiveCategory {
        case "AI Assistant", "Code / IDE":
            return .aiAndIDE
        case "Messaging / Chat":
            return .messaging
        case "Email":
            return .email
        case "Notes / Docs":
            return .notesAndDocs
        case "Studio":
            return .studio
        default:
            return .general
        }
    }
}

public enum RoleFramingPolicy: String, Equatable, Sendable {
    case omit
    case explicitOnly
    case selective
    case requiredExplicit
}

public enum ConversionTechnique: String, Equatable, Sendable {
    case verbatim
    case conversational
    case conciseDirect
    case focusedStructured
    case specialistStructured
    case executiveEmail
    case structuredNotes
    case namedStyle
}

public struct PromptRoutingDecision: Equatable, Sendable {
    public let surfaceRoute: PromptSurfaceRoute
    public let technique: ConversionTechnique
    public let rolePolicy: RoleFramingPolicy
    public let hasExplicitRoleRequest: Bool
    public let needsDeepContextualEngineering: Bool
    public let isSimpleOrConciseQuery: Bool
    public let reason: String

    public init(
        surfaceRoute: PromptSurfaceRoute,
        technique: ConversionTechnique,
        rolePolicy: RoleFramingPolicy,
        hasExplicitRoleRequest: Bool,
        needsDeepContextualEngineering: Bool,
        isSimpleOrConciseQuery: Bool,
        reason: String
    ) {
        self.surfaceRoute = surfaceRoute
        self.technique = technique
        self.rolePolicy = rolePolicy
        self.hasExplicitRoleRequest = hasExplicitRoleRequest
        self.needsDeepContextualEngineering = needsDeepContextualEngineering
        self.isSimpleOrConciseQuery = isSimpleOrConciseQuery
        self.reason = reason
    }
}

/// Pure heuristics determining target surface, conversion technique, and selective persona framing.
public enum PromptRouter {
    private static let explicitRoleMainRegex = try? NSRegularExpression(
        pattern: #"\b(?:work|act|behave|think|reason|respond|reply|write|draft|review|audit|evaluate|design|analyze|analyse|speak)\s+as\s+(?:this\s+(?:user|person|engineer|pm|founder|customer|client|reviewer|author)\b|the\s+(?:user|customer|client|pm|product\s+manager|engineering\s+manager|manager|owner|author|reviewer|architect|auditor|founder|lead)\b|(?:staff|senior|principal|lead|chief|security|privacy|product|engineering|backend|frontend|ios|macos|android|qa|devops|cloud|database|distributed|systems?|ai|ml|ux|legal|financial)\b|(?:a|an)\s+(?!(?:list|bullet|bullets|email|mail|message|note|notes|summary|paragraph|prompt|spec|json|markdown|table|checklist|question|command|sentence|example|test|mock|fallback|bridge|proxy|service|helper|wrapper|alternative|reminder|update)\b)[a-z]{2,}(?:\s+[a-z]{2,}){0,2})"#,
        options: [.caseInsensitive]
    )
    private static let explicitRoleNamedPersonRegex = try? NSRegularExpression(
        pattern: #"\b(?:work|act|think|reply|write|review)\s+as\s+[A-Z][a-z]{1,20}(?:\s+[A-Z][a-z]{1,20})?\b"#,
        options: []
    )
    private static let explicitRolePerspectiveRegex = try? NSRegularExpression(
        pattern: #"\b(?:from\s+(?:this|the)\s+(?:user|customer|client|pm|architect|reviewer|auditor|security)(?:'s)?\s+perspective|adopt\s+(?:the\s+|a\s+)?(?:persona|role|perspective|viewpoint)\s+of|in\s+the\s+(?:persona|role)\s+of|pretend\s+(?:to\s+be|you\s+are))\b"#,
        options: [.caseInsensitive]
    )
    private static let deepEngineeringRegex = try? NSRegularExpression(
        pattern: #"\b(?:architect(?:ure|ural)?|system\s+design|multi[- ]tenant|zero[- ]trust|threat\s+model|security\s+audit|pen(?:etration)?\s+test|vulnerability\s+audit|distributed\s+(?:system|consensus|locking|cache)|state\s+machine\s+design|schema\s+migration|end[- ]to[- ]end\s+(?:pipeline|architecture|spec)|cross[- ]layer|memory\s+leak|race\s+condition|deadlock|concurrency\s+model|key\s+rotation|rls\s+polic|bottleneck|trade[- ]?offs?|acceptance\s+criteria|non[- ]goals|deep\s+contextual\s+engineering|domain[- ]specific)\b"#,
        options: [.caseInsensitive]
    )
    private static let specEngineeringRegex = try? NSRegularExpression(
        pattern: #"\b(?:design|architect|audit|refactor|migrate|spec\s+out|specification|requirements?|constraints?|verification|latency\s+budget|sla|failure\s+modes?|edge\s+cases?|pipeline|protocol|authentication|authorization|rbac)\b"#,
        options: [.caseInsensitive]
    )

    public static func detectExplicitRoleRequest(_ text: String) -> Bool {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return false }

        let lower = trimmed.lowercased()
        guard lower.contains(" as ")
            || lower.contains("perspective")
            || lower.contains("persona")
            || lower.contains("role")
            || lower.contains("viewpoint")
            || lower.contains("pretend") else {
            return false
        }

        let nsText = trimmed as NSString
        let fullRange = NSRange(location: 0, length: nsText.length)

        let regexes = [explicitRoleMainRegex, explicitRoleNamedPersonRegex, explicitRolePerspectiveRegex].compactMap { $0 }
        for regex in regexes {
            for match in regex.matches(in: trimmed, options: [], range: fullRange) {
                let prefixStart = max(0, match.range.location - 28)
                let prefixRange = NSRange(location: prefixStart, length: match.range.location - prefixStart)
                let prefix = nsText.substring(with: prefixRange).lowercased()
                let negatedOrMeta = prefix.contains("don't ")
                    || prefix.contains("do not ")
                    || prefix.contains("never ")
                    || prefix.contains("without ")
                    || prefix.contains("omit ")
                    || prefix.contains("no role")
                    || prefix.contains("avoid ")
                    || prefix.contains("not ")
                if !negatedOrMeta {
                    return true
                }
            }
        }
        return false
    }

    public static func detectDeepContextualEngineering(
        _ text: String,
        appContext: ActiveAppContext = .empty
    ) -> Bool {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return false }

        let words = trimmed.split { $0.isWhitespace || $0.isNewline }
        let wordCount = words.count
        guard wordCount >= 7 else { return false }

        let nsText = trimmed as NSString
        let fullRange = NSRange(location: 0, length: nsText.length)

        let deepHits = deepEngineeringRegex?.numberOfMatches(in: trimmed, options: [], range: fullRange) ?? 0
        if deepHits >= 1 && (wordCount >= 10 || deepHits >= 2) {
            return true
        }

        let specHits = specEngineeringRegex?.numberOfMatches(in: trimmed, options: [], range: fullRange) ?? 0
        if specHits >= 3 && wordCount >= 22 {
            return true
        }

        let surface = PromptSurfaceRoute.from(appContext: appContext)
        if surface == .aiAndIDE
            && appContext.selectedText.trimmingCharacters(in: .whitespacesAndNewlines).count >= 120
            && specHits >= 2
            && wordCount >= 18 {
            return true
        }

        return false
    }

    public static func assessRoutingNeed(
        sourceText: String? = nil,
        appContext: ActiveAppContext,
        mode: OutputMode,
        enableDynamicPersona: Bool,
        audioDurationSeconds: TimeInterval? = nil
    ) -> PromptRoutingDecision {
        let surfaceRoute = PromptSurfaceRoute.from(appContext: appContext)
        let trimmed = sourceText?.trimmingCharacters(in: .whitespacesAndNewlines)
        let hasText = (trimmed?.isEmpty == false)

        if mode == .direct {
            return PromptRoutingDecision(
                surfaceRoute: surfaceRoute,
                technique: .verbatim,
                rolePolicy: .omit,
                hasExplicitRoleRequest: false,
                needsDeepContextualEngineering: false,
                isSimpleOrConciseQuery: true,
                reason: "Direct mode bypasses rewriting and role framing."
            )
        }

        let explicitRole = hasText ? detectExplicitRoleRequest(trimmed!) : false
        let deepEng = hasText ? detectDeepContextualEngineering(trimmed!, appContext: appContext) : false
        let wordCount = hasText ? trimmed!.split { $0.isWhitespace || $0.isNewline }.count : 0
        let lower = trimmed?.lowercased() ?? ""
        let isShortQuestion = hasText && wordCount <= 22 && (
            lower.hasSuffix("?")
            || lower.hasPrefix("what ")
            || lower.hasPrefix("where ")
            || lower.hasPrefix("why ")
            || lower.hasPrefix("how ")
            || lower.hasPrefix("is ")
            || lower.hasPrefix("does ")
            || lower.hasPrefix("can ")
        )
        let isSimpleOrConcise: Bool
        if hasText {
            isSimpleOrConcise = !explicitRole && !deepEng && (wordCount <= 20 || isShortQuestion || surfaceRoute == .messaging)
        } else if let dur = audioDurationSeconds {
            isSimpleOrConcise = dur <= 4.0
        } else {
            isSimpleOrConcise = false
        }

        if mode != .smartContextual {
            let rolePolicy: RoleFramingPolicy
            if !enableDynamicPersona {
                rolePolicy = .omit
            } else if mode == .structuredPrompt {
                if hasText {
                    if explicitRole {
                        rolePolicy = .requiredExplicit
                    } else if deepEng {
                        rolePolicy = .selective
                    } else {
                        rolePolicy = .omit
                    }
                } else {
                    rolePolicy = .selective
                }
            } else if mode == .formal {
                if hasText {
                    rolePolicy = explicitRole ? .requiredExplicit : .omit
                } else {
                    rolePolicy = .explicitOnly
                }
            } else {
                rolePolicy = explicitRole && hasText ? .requiredExplicit : .omit
            }

            return PromptRoutingDecision(
                surfaceRoute: surfaceRoute,
                technique: .namedStyle,
                rolePolicy: rolePolicy,
                hasExplicitRoleRequest: explicitRole,
                needsDeepContextualEngineering: deepEng,
                isSimpleOrConciseQuery: isSimpleOrConcise,
                reason: "Named mode '\(mode.rawValue)' with selective role policy '\(rolePolicy.rawValue)'."
            )
        }

        if hasText {
            let rolePolicy: RoleFramingPolicy
            if !enableDynamicPersona {
                rolePolicy = .omit
            } else if explicitRole {
                rolePolicy = .requiredExplicit
            } else if (surfaceRoute == .aiAndIDE && deepEng) || (surfaceRoute == .general && deepEng && wordCount >= 20) {
                rolePolicy = .selective
            } else {
                rolePolicy = .omit
            }

            let technique: ConversionTechnique
            if explicitRole || deepEng {
                technique = .specialistStructured
            } else if surfaceRoute == .messaging {
                technique = .conversational
            } else if surfaceRoute == .email {
                technique = .executiveEmail
            } else if isSimpleOrConcise {
                technique = .conciseDirect
            } else if surfaceRoute == .notesAndDocs {
                technique = .structuredNotes
            } else if surfaceRoute == .aiAndIDE {
                technique = .focusedStructured
            } else {
                technique = .conciseDirect
            }

            return PromptRoutingDecision(
                surfaceRoute: surfaceRoute,
                technique: technique,
                rolePolicy: rolePolicy,
                hasExplicitRoleRequest: explicitRole,
                needsDeepContextualEngineering: deepEng,
                isSimpleOrConciseQuery: isSimpleOrConcise,
                reason: "Text pre-routed to '\(technique.rawValue)' on '\(surfaceRoute.rawValue)' with role policy '\(rolePolicy.rawValue)'."
            )
        } else {
            let rolePolicy: RoleFramingPolicy
            if !enableDynamicPersona {
                rolePolicy = .omit
            } else if surfaceRoute == .messaging {
                rolePolicy = .omit
            } else if surfaceRoute == .email || surfaceRoute == .notesAndDocs {
                rolePolicy = .explicitOnly
            } else if surfaceRoute == .general, let dur = audioDurationSeconds, dur <= 4.0 {
                rolePolicy = .explicitOnly
            } else {
                rolePolicy = .selective
            }

            let technique: ConversionTechnique
            switch surfaceRoute {
            case .messaging:
                technique = .conversational
            case .email:
                technique = .executiveEmail
            case .notesAndDocs:
                technique = .structuredNotes
            case .aiAndIDE:
                technique = isSimpleOrConcise ? .conciseDirect : .focusedStructured
            case .general, .studio:
                technique = isSimpleOrConcise ? .conciseDirect : .conversational
            }

            return PromptRoutingDecision(
                surfaceRoute: surfaceRoute,
                technique: technique,
                rolePolicy: rolePolicy,
                hasExplicitRoleRequest: false,
                needsDeepContextualEngineering: false,
                isSimpleOrConciseQuery: isSimpleOrConcise,
                reason: "Audio surface-routed to '\(surfaceRoute.rawValue)' with role policy '\(rolePolicy.rawValue)'."
            )
        }
    }
}
