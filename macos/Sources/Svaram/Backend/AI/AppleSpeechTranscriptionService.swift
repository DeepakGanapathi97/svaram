import Foundation
import AVFoundation
import Speech
import SvaramModels
import SvaramAudio

public enum AppleSpeechError: LocalizedError, Sendable {
    case unavailable(String)
    case missingLocaleAssets(String)
    case audioEncodingFailed
    case permissionDenied

    public var errorDescription: String? {
        switch self {
        case .unavailable(let detail): return detail
        case .missingLocaleAssets(let locale):
            return "Download the Apple Speech voice for \(locale) in Preferences before dictating."
        case .audioEncodingFailed:
            return "Could not prepare recorded audio for on-device recognition."
        case .permissionDenied:
            return "Speech Recognition permission is turned off in macOS System Settings."
        }
    }
}

/// Abstract protocol so unit tests can verify Apple Speech routing without hitting OS audio assets.
public protocol AppleSpeechProviding: Sendable {
    func availabilityStatus(for localeIdentifier: String) async -> AppleSpeechStatus
    func supportedLocales() async -> [(id: String, name: String)]
    func downloadLocaleAssets(localeIdentifier: String, onProgress: @escaping @Sendable (Double) -> Void) async throws
    func transcribe(wavData: Data, localeIdentifier: String) async throws -> String
}

/// Built-in macOS on-device speech recognition using macOS 26+ `SpeechAnalyzer`/`SpeechTranscriber`
/// and `AssetInventory` locale downloads, with an on-device `SFSpeechRecognizer` fallback on macOS 14-15.
public final class AppleSpeechTranscriptionService: AppleSpeechProviding, @unchecked Sendable {
    public static let shared = AppleSpeechTranscriptionService()

    public init() {}

    public static var isModernAnalyzerSupportedOnOS: Bool {
        if #available(macOS 26.0, *) {
            return SpeechTranscriber.isAvailable
        }
        return false
    }

    public func availabilityStatus(for localeIdentifier: String) async -> AppleSpeechStatus {
        let normalizedId = normalizeLocaleIdentifier(localeIdentifier)
        if #available(macOS 26.0, *) {
            guard SpeechTranscriber.isAvailable else {
                return .unsupported("Apple Speech is not available on this Mac")
            }
            let targetLocale = Locale(identifier: normalizedId)
            let transcriber = SpeechTranscriber(locale: targetLocale, preset: .transcription)
            let status = await AssetInventory.status(forModules: [transcriber])
            switch status {
            case .installed:
                return .availableInstalled
            case .downloading:
                return .downloading(0.5)
            case .supported:
                return .needsAssetDownload(displayLocaleName(for: normalizedId))
            case .unsupported:
                return .unsupported("Apple Speech does not support \(displayLocaleName(for: normalizedId))")
            @unknown default:
                return .unsupported("Apple Speech asset state unknown")
            }
        }

        let locale = Locale(identifier: normalizedId)
        guard let recognizer = SFSpeechRecognizer(locale: locale), recognizer.supportsOnDeviceRecognition else {
            return .unsupported("On-device Apple Speech requires macOS 26+ or a supported locale")
        }
        return .availableInstalled
    }

    public func supportedLocales() async -> [(id: String, name: String)] {
        if #available(macOS 26.0, *) {
            let locales = await SpeechTranscriber.supportedLocales
            if !locales.isEmpty {
                return Self.sortedLocaleDisplayList(from: locales)
            }
        }
        let legacy = Array(SFSpeechRecognizer.supportedLocales())
        if !legacy.isEmpty {
            return Self.sortedLocaleDisplayList(from: legacy)
        }
        return OpenSourceModelCatalog.builtInAppleLocaleOptions
    }

    public func downloadLocaleAssets(
        localeIdentifier: String,
        onProgress: @escaping @Sendable (Double) -> Void
    ) async throws {
        guard #available(macOS 26.0, *) else {
            throw AppleSpeechError.unavailable("On-demand Apple Speech voice downloads require macOS 26 or newer.")
        }
        let targetLocale = Locale(identifier: normalizeLocaleIdentifier(localeIdentifier))
        let transcriber = SpeechTranscriber(locale: targetLocale, preset: .transcription)
        let currentStatus = await AssetInventory.status(forModules: [transcriber])
        if currentStatus == .installed {
            onProgress(1.0)
            return
        }
        guard currentStatus != .unsupported else {
            throw AppleSpeechError.unavailable("Apple Speech does not support \(localeIdentifier).")
        }
        if let request = try await AssetInventory.assetInstallationRequest(supporting: [transcriber]) {
            let progressTask = Task {
                while !Task.isCancelled && !request.progress.isFinished {
                    onProgress(request.progress.fractionCompleted)
                    try? await Task.sleep(nanoseconds: 150_000_000)
                }
            }
            defer { progressTask.cancel() }
            try await request.downloadAndInstall()
            onProgress(1.0)
        }
    }

    public func transcribe(wavData: Data, localeIdentifier: String) async throws -> String {
        let normalizedId = normalizeLocaleIdentifier(localeIdentifier)
        if #available(macOS 26.0, *) {
            return try await transcribeWithModernSpeechAnalyzer(wavData: wavData, localeIdentifier: normalizedId)
        }
        return try await transcribeWithLegacyRecognizer(wavData: wavData, localeIdentifier: normalizedId)
    }

    @available(macOS 26.0, *)
    private func transcribeWithModernSpeechAnalyzer(wavData: Data, localeIdentifier: String) async throws -> String {
        guard SpeechTranscriber.isAvailable else {
            throw AppleSpeechError.unavailable("Apple Speech is not available on this Mac.")
        }
        let targetLocale = Locale(identifier: localeIdentifier)
        let transcriber = SpeechTranscriber(locale: targetLocale, preset: .transcription)
        let status = await AssetInventory.status(forModules: [transcriber])
        guard status == .installed else {
            throw AppleSpeechError.missingLocaleAssets(displayLocaleName(for: localeIdentifier))
        }

        let tempWavURL = FileManager.default.temporaryDirectory
            .appendingPathComponent("svaram_apple_speech_\(UUID().uuidString).wav")
        try wavData.write(to: tempWavURL, options: .atomic)
        defer { try? FileManager.default.removeItem(at: tempWavURL) }

        let audioFile = try AVAudioFile(forReading: tempWavURL)
        let analyzer = SpeechAnalyzer(modules: [transcriber])

        let collectTask = Task<String, Error> {
            var segments: [String] = []
            for try await result in transcriber.results {
                if result.isFinal {
                    let segment = String(result.text.characters).trimmingCharacters(in: .whitespacesAndNewlines)
                    if !segment.isEmpty {
                        segments.append(segment)
                    }
                }
            }
            return segments.joined(separator: " ").trimmingCharacters(in: .whitespacesAndNewlines)
        }

        _ = try await analyzer.analyzeSequence(from: audioFile)
        try await analyzer.finalizeAndFinishThroughEndOfInput()
        return try await collectTask.value
    }

    private func transcribeWithLegacyRecognizer(wavData: Data, localeIdentifier: String) async throws -> String {
        let authStatus = await requestLegacyAuthorization()
        guard authStatus == .authorized else {
            throw AppleSpeechError.permissionDenied
        }
        guard let recognizer = SFSpeechRecognizer(locale: Locale(identifier: localeIdentifier)),
              recognizer.isAvailable else {
            throw AppleSpeechError.unavailable("Apple Speech recognizer is unavailable on this Mac.")
        }
        let tempWavURL = FileManager.default.temporaryDirectory
            .appendingPathComponent("svaram_legacy_speech_\(UUID().uuidString).wav")
        try wavData.write(to: tempWavURL, options: .atomic)
        defer { try? FileManager.default.removeItem(at: tempWavURL) }

        let request = SFSpeechURLRecognitionRequest(url: tempWavURL)
        request.requiresOnDeviceRecognition = true
        request.shouldReportPartialResults = false

        return try await withCheckedThrowingContinuation { continuation in
            var resumed = false
            recognizer.recognitionTask(with: request) { result, error in
                guard !resumed else { return }
                if let error {
                    resumed = true
                    continuation.resume(throwing: error)
                    return
                }
                if let result, result.isFinal {
                    resumed = true
                    continuation.resume(returning: result.bestTranscription.formattedString)
                }
            }
        }
    }

    private func requestLegacyAuthorization() async -> SFSpeechRecognizerAuthorizationStatus {
        let current = SFSpeechRecognizer.authorizationStatus()
        if current != .notDetermined { return current }
        return await withCheckedContinuation { continuation in
            SFSpeechRecognizer.requestAuthorization { status in
                continuation.resume(returning: status)
            }
        }
    }

    private func normalizeLocaleIdentifier(_ raw: String) -> String {
        let trimmed = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        return trimmed.isEmpty ? "en_IN" : trimmed.replacingOccurrences(of: "-", with: "_")
    }

    private func displayLocaleName(for identifier: String) -> String {
        Locale.current.localizedString(forIdentifier: identifier) ?? identifier
    }

    private static func sortedLocaleDisplayList(from locales: [Locale]) -> [(id: String, name: String)] {
        let preferredOrder = ["en_IN", "en_US", "en_GB", "hi_IN", "ta_IN", "te_IN", "kn_IN", "mr_IN", "bn_IN"]
        var seen: Set<String> = []
        var items: [(id: String, name: String)] = []
        for loc in locales {
            let normalized = loc.identifier.replacingOccurrences(of: "_", with: "-")
            guard !seen.contains(normalized) else { continue }
            seen.insert(normalized)
            let name = Locale.current.localizedString(forIdentifier: loc.identifier) ?? normalized
            items.append((id: normalized, name: name))
        }
        return items.sorted { lhs, rhs in
            let lKey = lhs.id.replacingOccurrences(of: "-", with: "_")
            let rKey = rhs.id.replacingOccurrences(of: "-", with: "_")
            let lIdx = preferredOrder.firstIndex(of: lKey) ?? Int.max
            let rIdx = preferredOrder.firstIndex(of: rKey) ?? Int.max
            if lIdx != rIdx { return lIdx < rIdx }
            return lhs.name.localizedStandardCompare(rhs.name) == .orderedAscending
        }
    }
}
