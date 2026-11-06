// macOS/Sources/Svaram/Services/API/SvaramAPIClient.swift
// Client networking layer for Svaram hosted API endpoints (/api/v1).

import Foundation
import SvaramCore

public struct DictationAPIResult: Sendable {
    public let dictationId: String
    public let structuredOutput: String
    public let originalTranscript: String
    public let displayStatus: String
    public let billedSeconds: Int
    public let newBalanceSeconds: Int
    public let lowBalance: Bool
    public let timings: [String: Double]
}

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

    // MARK: - Pre-warm (/api/v1/health)

    public func prewarm() {
        guard !CommandLine.arguments.contains("--validate-ui") else { return }
        let url = SvaramConfig.apiBaseURL.appendingPathComponent("health")
        var request = URLRequest(url: url)
        request.httpMethod = "GET"
        request.timeoutInterval = 5.0
        Task.detached(priority: .utility) { [session] in
            _ = try? await session.data(for: request)
        }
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
        audioData: Data,
        durationSeconds: Double,
        mode: OutputMode,
        skipPolishing: Bool,
        appContext: ActiveAppContext,
        dictionaryTerms: [String] = [],
        mimeType: String = "audio/aac",
        filename: String = "audio.aac",
        idempotencyKey: String = UUID().uuidString,
        onStatusUpdate: @escaping (String) -> Void
    ) async throws -> DictationAPIResult {
        if CommandLine.arguments.contains("--validate-ui") {
            onStatusUpdate("Polished for \(appContext.appName)")
            return DictationAPIResult(
                dictationId: "val_\(UUID().uuidString)",
                structuredOutput: "Automated test dictation output for \(appContext.appName).",
                originalTranscript: "automated test dictation output",
                displayStatus: "Polished for \(appContext.appName)",
                billedSeconds: Int(durationSeconds),
                newBalanceSeconds: 3600,
                lowBalance: false,
                timings: [:]
            )
        }

        onStatusUpdate("Uploading audio...")
        let uploadStartMs = Date().timeIntervalSince1970 * 1000

        let token = try await AuthService.shared.refreshSessionIfNeeded()
        let url = SvaramConfig.apiBaseURL.appendingPathComponent("dictations")

        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")
        request.setValue(idempotencyKey, forHTTPHeaderField: "Idempotency-Key")

        var multipart = MultipartFormData()
        multipart.append(name: "declared_duration_seconds", value: String(format: "%.1f", durationSeconds))
        multipart.append(name: "target_mode", value: mode.rawValue)
        multipart.append(name: "app_name", value: appContext.appName)
        multipart.append(name: "app_category", value: appContext.category)
        if skipPolishing {
            multipart.append(name: "skip_polishing", value: "true")
        }

        let resolvedMode = skipPolishing ? "direct" : (mode == .smartContextual ? "smart" : mode.rawValue)
        let metaPayload: [String: Any] = [
            "mode": resolvedMode,
            "estimated_seconds": Int(max(1, round(durationSeconds))),
            "app_context": [
                "name": appContext.appName,
                "category": appContext.category.lowercased(),
                "bundle_id": appContext.bundleId
            ],
            "dictionary": dictionaryTerms,
            "platform": "macOS",
            "client_version": "1.0.0"
        ]
        if let metaData = try? JSONSerialization.data(withJSONObject: metaPayload),
           let metaString = String(data: metaData, encoding: .utf8) {
            multipart.append(name: "meta", value: metaString)
        }

        multipart.append(name: "audio", filename: filename, mimeType: mimeType, data: audioData)

        request.setValue(multipart.contentType, forHTTPHeaderField: "Content-Type")
        request.httpBody = multipart.finalize()

        onStatusUpdate("Processing speech...")
        let (data, response) = try await session.data(for: request)
        let responseDoneMs = Date().timeIntervalSince1970 * 1000

        guard let http = response as? HTTPURLResponse else {
            throw NSError(domain: "SvaramAPIClient", code: 0, userInfo: [NSLocalizedDescriptionKey: "Invalid server response"])
        }

        guard (200...299).contains(http.statusCode) else {
            if let errEnv = try? JSONDecoder().decode(SvaramErrorEnvelope.self, from: data) {
                let userMsg = errEnv.error.code.title
                throw SvaramAPIError(code: errEnv.error.code, message: userMsg, retryable: errEnv.error.retryable)
            }
            throw SvaramAPIError(code: .internalError, message: "Dictation failed (\(http.statusCode))")
        }

        let decoded = try JSONDecoder().decode(DictationResponsePayload.self, from: data)
        let displayStatus = decoded.display_status ?? "Polished for \(appContext.appName)"
        onStatusUpdate(displayStatus)

        let timings: [String: Double] = [
            "upload_start_ms": uploadStartMs,
            "response_done_ms": responseDoneMs,
            "roundtrip_ms": responseDoneMs - uploadStartMs
        ]

        return DictationAPIResult(
            dictationId: decoded.dictation_id,
            structuredOutput: decoded.text,
            originalTranscript: decoded.transcript ?? decoded.text,
            displayStatus: displayStatus,
            billedSeconds: decoded.billed_seconds,
            newBalanceSeconds: decoded.new_balance_seconds,
            lowBalance: decoded.low_balance,
            timings: timings
        )
    }

    // MARK: - Metrics Beacon (/api/v1/dictations/{id}/metrics)

    public func sendMetricsBeacon(
        dictationId: String,
        timings: [String: Double],
        insertionOutcome: String = "pasted",
        network: String = "wifi",
        connectionReused: Bool = true
    ) {
        guard !CommandLine.arguments.contains("--validate-ui"), !dictationId.isEmpty else { return }
        Task.detached(priority: .utility) { [session] in
            guard let token = try? await AuthService.shared.refreshSessionIfNeeded() else { return }
            let url = SvaramConfig.apiBaseURL.appendingPathComponent("dictations/\(dictationId)/metrics")
            var request = URLRequest(url: url)
            request.httpMethod = "POST"
            request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")
            request.setValue("application/json", forHTTPHeaderField: "Content-Type")

            let payload: [String: Any] = [
                "insertion_outcome": insertionOutcome,
                "timings": timings,
                "network": network,
                "connection_reused": connectionReused
            ]
            request.httpBody = try? JSONSerialization.data(withJSONObject: payload)
            _ = try? await session.data(for: request)
        }
    }

    // MARK: - Fetch Wallet (/api/v1/wallet)

    public func fetchWalletBalance() async throws -> WalletResponsePayload {
        if CommandLine.arguments.contains("--validate-ui") {
            return WalletResponsePayload(
                trial_seconds: 3600,
                paid_seconds: 6000,
                total_seconds: 9600,
                status: "active",
                trial_expires_at: nil,
                is_low_balance: false,
                display: .init(trial_minutes: 60, paid_minutes: 100, total_minutes: 160, paid_rupees: 100.0)
            )
        }

        let token = try await AuthService.shared.refreshSessionIfNeeded()
        let url = SvaramConfig.apiBaseURL.appendingPathComponent("wallet")
        var request = URLRequest(url: url)
        request.httpMethod = "GET"
        request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else {
            throw SvaramAPIError(code: .internalError, message: "Invalid network response")
        }

        guard http.statusCode == 200 else {
            if let errEnv = try? JSONDecoder().decode(SvaramErrorEnvelope.self, from: data) {
                throw SvaramAPIError(code: errEnv.error.code, message: errEnv.error.message)
            }
            throw SvaramAPIError(code: .internalError, message: "Wallet request failed with HTTP \(http.statusCode)")
        }

        return try JSONDecoder().decode(WalletResponsePayload.self, from: data)
    }
}
