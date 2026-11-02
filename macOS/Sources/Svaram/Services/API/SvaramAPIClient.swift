// macOS/Sources/Svaram/Services/API/SvaramAPIClient.swift
// Client networking layer for Svaram hosted API endpoints (/api/v1).

import Foundation
import SvaramCore

public final class SvaramAPIClient: @unchecked Sendable {
    public static let shared = SvaramAPIClient()

    private let session: URLSession

    public init() {
        let config = URLSessionConfiguration.default
        config.timeoutIntervalForRequest = 20.0
        config.timeoutIntervalForResource = 60.0
        config.httpAdditionalHeaders = [
            "User-Agent": "Svaram-macOS/1.2.1"
        ]
        self.session = URLSession(configuration: config)
    }

    // MARK: - Transform Text (/api/v1/transforms)

    public func transformText(
        sourceText: String,
        targetMode: OutputMode,
        appContext: ActiveAppContext,
        customSystemInstruction: String? = nil,
        dictionaryTerms: [String] = []
    ) async throws -> String {
        if CommandLine.arguments.contains("--validate-ui") {
            return sourceText
        }

        let token = try await AuthService.shared.refreshSessionIfNeeded()
        let url = SvaramConfig.apiBaseURL.appendingPathComponent("transforms")

        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue(UUID().uuidString, forHTTPHeaderField: "Idempotency-Key")

        let payload: [String: Any] = [
            "text": sourceText,
            "target_mode": targetMode.rawValue,
            "app_context": [
                "name": appContext.appName,
                "category": appContext.category
            ],
            "dictionary": dictionaryTerms
        ]

        request.httpBody = try JSONSerialization.data(withJSONObject: payload)

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else {
            throw NSError(domain: "SvaramAPIClient", code: 0, userInfo: [NSLocalizedDescriptionKey: "Invalid network response"])
        }

        guard (200...299).contains(http.statusCode) else {
            if let errEnv = try? JSONDecoder().decode(SvaramErrorEnvelope.self, from: data) {
                throw NSError(domain: "SvaramAPIClient", code: http.statusCode, userInfo: [NSLocalizedDescriptionKey: errEnv.error.message])
            }
            throw NSError(domain: "SvaramAPIClient", code: http.statusCode, userInfo: [NSLocalizedDescriptionKey: "Transform failed with status \(http.statusCode)"])
        }

        let decoded = try JSONDecoder().decode(TransformResponsePayload.self, from: data)
        return decoded.text
    }

    // MARK: - Process Audio (/api/v1/dictations)

    public func processAudio(
        wavData: Data,
        durationSeconds: Double,
        mode: OutputMode,
        skipPolishing: Bool,
        customSystemInstruction: String? = nil,
        appContext: ActiveAppContext,
        dictionaryTerms: [String] = [],
        onStatusUpdate: @escaping (String) -> Void
    ) async throws -> (structuredOutput: String, originalTranscript: String) {
        if CommandLine.arguments.contains("--validate-ui") {
            onStatusUpdate("Polished for \(appContext.appName)")
            return (
                structuredOutput: "Automated test dictation output for \(appContext.appName).",
                originalTranscript: "automated test dictation output"
            )
        }

        onStatusUpdate("Uploading audio...")
        let token = try await AuthService.shared.refreshSessionIfNeeded()
        let url = SvaramConfig.apiBaseURL.appendingPathComponent("dictations")

        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")
        let boundary = "Boundary-\(UUID().uuidString)"
        request.setValue("multipart/form-data; boundary=\(boundary)", forHTTPHeaderField: "Content-Type")
        request.setValue(UUID().uuidString, forHTTPHeaderField: "Idempotency-Key")

        var body = Data()

        func appendField(name: String, value: String) {
            body.append("--\(boundary)\r\n".data(using: .utf8)!)
            body.append("Content-Disposition: form-data; name=\"\(name)\"\r\n\r\n".data(using: .utf8)!)
            body.append("\(value)\r\n".data(using: .utf8)!)
        }

        appendField(name: "declared_duration_seconds", value: String(format: "%.1f", durationSeconds))
        appendField(name: "target_mode", value: mode.rawValue)
        appendField(name: "app_name", value: appContext.appName)
        appendField(name: "app_category", value: appContext.category)
        if skipPolishing {
            appendField(name: "skip_polishing", value: "true")
        }

        // Audio file part
        body.append("--\(boundary)\r\n".data(using: .utf8)!)
        body.append("Content-Disposition: form-data; name=\"audio\"; filename=\"audio.wav\"\r\n".data(using: .utf8)!)
        body.append("Content-Type: audio/wav\r\n\r\n".data(using: .utf8)!)
        body.append(wavData)
        body.append("\r\n".data(using: .utf8)!)
        body.append("--\(boundary)--\r\n".data(using: .utf8)!)

        request.httpBody = body

        onStatusUpdate("Processing...")
        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else {
            throw NSError(domain: "SvaramAPIClient", code: 0, userInfo: [NSLocalizedDescriptionKey: "Invalid server response"])
        }

        guard (200...299).contains(http.statusCode) else {
            if let errEnv = try? JSONDecoder().decode(SvaramErrorEnvelope.self, from: data) {
                throw NSError(domain: "SvaramAPIClient", code: http.statusCode, userInfo: [NSLocalizedDescriptionKey: errEnv.error.message])
            }
            throw NSError(domain: "SvaramAPIClient", code: http.statusCode, userInfo: [NSLocalizedDescriptionKey: "Dictation failed (\(http.statusCode))"])
        }

        let decoded = try JSONDecoder().decode(DictationResponsePayload.self, from: data)
        let displayStatus = decoded.display_status ?? "Polished for \(appContext.appName)"
        onStatusUpdate(displayStatus)
        return (
            structuredOutput: decoded.text,
            originalTranscript: decoded.transcript ?? decoded.text
        )
    }
}
