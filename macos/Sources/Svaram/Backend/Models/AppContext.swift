import Foundation

// MARK: - Active Window & Accessibility Context
public struct ActiveAppContext: Codable, Equatable, Sendable {
    public var appName: String
    public var bundleId: String
    public var category: String
    public var windowTitle: String
    public var documentName: String
    public var selectedText: String
    public var surroundingText: String
    public var isSecureField: Bool
    public var processIdentifier: Int32

    public init(
        appName: String,
        bundleId: String = "",
        category: String = "General",
        windowTitle: String = "",
        documentName: String = "",
        selectedText: String = "",
        surroundingText: String = "",
        isSecureField: Bool = false,
        processIdentifier: Int32 = 0
    ) {
        self.appName = appName
        self.bundleId = bundleId
        self.category = category
        self.windowTitle = windowTitle
        self.documentName = documentName
        self.selectedText = selectedText
        self.surroundingText = surroundingText
        self.isSecureField = isSecureField
        self.processIdentifier = processIdentifier
    }

    public init(from decoder: Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        self.appName = try container.decodeIfPresent(String.self, forKey: .appName) ?? "Mac"
        self.bundleId = try container.decodeIfPresent(String.self, forKey: .bundleId) ?? ""
        self.category = try container.decodeIfPresent(String.self, forKey: .category) ?? "General"
        self.windowTitle = try container.decodeIfPresent(String.self, forKey: .windowTitle) ?? ""
        self.documentName = try container.decodeIfPresent(String.self, forKey: .documentName) ?? ""
        self.selectedText = try container.decodeIfPresent(String.self, forKey: .selectedText) ?? ""
        self.surroundingText = try container.decodeIfPresent(String.self, forKey: .surroundingText) ?? ""
        self.isSecureField = try container.decodeIfPresent(Bool.self, forKey: .isSecureField) ?? false
        self.processIdentifier = try container.decodeIfPresent(Int32.self, forKey: .processIdentifier) ?? 0
    }

    /// Dictation inside Svaram's own Studio: there is no target app, so Smart Contextual infers the
    /// format only from what the speaker asks for, never from the app used before.
    public static let studio = ActiveAppContext(
        appName: "Svaram Studio",
        bundleId: "com.deepakganapathi.svaram.studio",
        category: "Studio"
    )

    public static let empty = ActiveAppContext(
        appName: "Mac",
        bundleId: "",
        category: "General",
        windowTitle: "",
        documentName: "",
        selectedText: "",
        surroundingText: "",
        isSecureField: false,
        processIdentifier: 0
    )

    public func withoutCursorContext() -> ActiveAppContext {
        ActiveAppContext(
            appName: appName,
            bundleId: bundleId,
            category: category,
            windowTitle: "",
            documentName: "",
            selectedText: "",
            surroundingText: "",
            isSecureField: false,
            processIdentifier: processIdentifier
        )
    }

    private static let codeExtensionRegex = try? NSRegularExpression(
        pattern: "\\.(?:swift|tsx?|py|go|rs)(?![a-z])",
        options: []
    )

    public var isBrowserApp: Bool {
        let lower = (bundleId + " " + appName).lowercased()
        let browsers = [
            "chrome", "safari", "firefox", "microsoft edge", "edgemac",
            "brave", "opera", "orion", "vivaldi", "sigmaos", "comet",
            "company.thebrowser"
        ]
        if browsers.contains(where: { lower.contains($0) }) {
            return true
        }
        let tokens = Set(lower.split { !($0.isLetter || $0.isNumber) }.map(String.init))
        return tokens.contains("arc") || tokens.contains("dia")
    }

    public var effectiveCategory: String {
        if category != "General" && !category.isEmpty {
            return category
        }
        let surfaceSignal = (windowTitle + " " + documentName).lowercased()
        if surfaceSignal.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            return category
        }
        if surfaceSignal.contains("gmail") || surfaceSignal.contains("outlook")
            || surfaceSignal.contains("fastmail") || surfaceSignal.contains("superhuman")
            || surfaceSignal.contains("inbox") || surfaceSignal.contains("compose mail") {
            return "Email"
        }
        if surfaceSignal.contains("antigravity") || surfaceSignal.contains("chatgpt")
            || surfaceSignal.contains("claude") || surfaceSignal.contains("gemini")
            || surfaceSignal.contains("ai studio") || surfaceSignal.contains("perplexity")
            || surfaceSignal.contains("v0.dev") {
            return "AI Assistant"
        }
        let hasCodeExtension = Self.codeExtensionRegex.map { regex in
            let ns = surfaceSignal as NSString
            return regex.firstMatch(in: surfaceSignal, options: [], range: NSRange(location: 0, length: ns.length)) != nil
        } ?? false
        if surfaceSignal.contains("github") || surfaceSignal.contains("gitlab")
            || surfaceSignal.contains("bitbucket") || surfaceSignal.contains("pull request")
            || surfaceSignal.contains("merge request") || surfaceSignal.contains("stack overflow")
            || surfaceSignal.contains("localhost") || surfaceSignal.contains("127.0.0.1")
            || surfaceSignal.contains("vscode") || hasCodeExtension {
            return "Code / IDE"
        }
        if surfaceSignal.contains("slack") || surfaceSignal.contains("discord")
            || surfaceSignal.contains("microsoft teams") || surfaceSignal.contains("whatsapp")
            || surfaceSignal.contains("telegram") {
            return "Messaging / Chat"
        }
        if surfaceSignal.contains("notion") || surfaceSignal.contains("google docs")
            || surfaceSignal.contains("docs.google.") || surfaceSignal.contains("sheets.google.")
            || surfaceSignal.contains("slides.google.") || surfaceSignal.contains("drive.google.")
            || surfaceSignal.contains("confluence") || surfaceSignal.contains("linear")
            || surfaceSignal.contains("jira") || surfaceSignal.contains("obsidian")
            || surfaceSignal.contains("figma") {
            return "Notes / Docs"
        }
        return category
    }

    public var inferredSurface: String {
        let cat = effectiveCategory
        let app = appName.isEmpty ? "Active Application" : appName
        if isBrowserApp && cat != "General" {
            let trimmedTitle = windowTitle.trimmingCharacters(in: .whitespacesAndNewlines)
            if !trimmedTitle.isEmpty {
                return "\(app) [Browser Tab: \(trimmedTitle)] (\(cat))"
            }
            return "\(app) [Web App] (\(cat))"
        }
        if !documentName.isEmpty {
            return "\(app) — editing \(documentName) (\(cat))"
        }
        return "\(app) (\(cat))"
    }

    public static func categorize(bundleId: String, appName: String) -> String {
        let lower = (bundleId + " " + appName).lowercased()
        let appLower = appName.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        if lower.contains("cursor") || lower.contains("vscode") || lower.contains("windsurf")
            || lower.contains("xcode") || lower.contains("terminal") || lower.contains("iterm")
            || lower.contains("warp") || lower.contains("ghostty") || lower.contains("zed")
            || lower.contains("alacritty") || lower.contains("kitty") || lower.contains("jetbrains")
            || lower.contains("intellij") || lower.contains("pycharm") || lower.contains("webstorm")
            || lower.contains("goland") || lower.contains("android studio") {
            return "Code / IDE"
        } else if lower.contains("chatgpt") || lower.contains("claude") || lower.contains("antigravity")
            || lower.contains("gemini") || lower.contains("perplexity") || lower.contains("ollama")
            || lower.contains("lm studio") {
            return "AI Assistant"
        } else if lower.contains("mail") || lower.contains("outlook") || lower.contains("superhuman")
            || lower.contains("mimestream") || lower.contains("readdle.smartemail") || appLower == "spark" {
            return "Email"
        } else if lower.contains("slack") || lower.contains("discord") || lower.contains("teams")
            || lower.contains("messages") || lower.contains("whatsapp") || lower.contains("telegram")
            || lower.contains("whispersystems.signal") || appLower == "signal" {
            return "Messaging / Chat"
        } else if lower.contains("notion") || lower.contains("obsidian") || lower.contains("notes")
            || lower.contains("linear") || lower.contains("confluence") || lower.contains("figma")
            || lower.contains("lukilabs.lukiapp") || appLower == "craft" {
            return "Notes / Docs"
        }
        return "General"
    }
}
