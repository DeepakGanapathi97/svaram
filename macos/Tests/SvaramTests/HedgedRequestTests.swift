import Foundation
import Testing
import SvaramCore

final class HedgeMockURLProtocol: BaseMockURLProtocol, @unchecked Sendable {
    private static let sharedStore = MockProtocolStore()
    override class var store: MockProtocolStore { sharedStore }

    static func reset(handler: @escaping @Sendable (Int, URLRequest) -> (delay: TimeInterval, status: Int, data: Data)) {
        sharedStore.reset(contentType: "application/json", handler: handler)
    }

    static func recordedRequests() -> [RecordedHTTPRequest] { sharedStore.recordedRequests() }
}

private func makeHedgeService(_ policy: GeminiService.HedgePolicy) -> GeminiService {
    let config = URLSessionConfiguration.ephemeral
    config.protocolClasses = [HedgeMockURLProtocol.self]
    return GeminiService(session: URLSession(configuration: config), hedgePolicy: policy)
}

private func directPayload(_ text: String) -> Data {
    let payload: [String: Any] = [
        "candidates": [["content": ["parts": [["text": text]]]]],
        "usageMetadata": ["promptTokenCount": 100, "candidatesTokenCount": 10, "totalTokenCount": 110]
    ]
    return try! JSONSerialization.data(withJSONObject: payload)
}

private func speechWAV(seconds: Double = 2.0) -> Data {
    let count = Int(16_000 * seconds)
    return makeSyntheticWAV(samples: (0..<count).map { i in Int16(9000.0 * sin(2.0 * .pi * 220.0 * Double(i) / 16_000.0)) })
}

/// User feedback (2026-11-30): some dictations stall for 5 to 15 s at the provider. A backup request
/// fires when the first one is slow, and whichever finishes first wins.
@Suite("Backup request for slow responses", .serialized)
struct HedgedRequestTests {
    @Test("A slow first request triggers one backup, and the faster answer wins")
    func slowPrimaryIsHedged() async throws {
        HedgeMockURLProtocol.reset { index, _ in
            index == 1
                ? (delay: 2.0, status: 200, data: directPayload("slow answer"))
                : (delay: 0.0, status: 200, data: directPayload("fast answer"))
        }
        let service = makeHedgeService(.init(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5, outputTokensPerSecond: 150))
        let start = Date()
        let result = try await service.processAudio(
            wavData: speechWAV(), apiKey: "AIzaHedgeTestKey", mode: .direct, skipPolishing: true,
            appContext: .empty, dictionaryTerms: []
        )
        #expect(result.structuredOutput.contains("fast answer"))
        #expect(Date().timeIntervalSince(start) < 1.5)
        let sent = HedgeMockURLProtocol.recordedRequests().count
        #expect(sent == 2, "sent \(sent)")
    }

    @Test("A prompt first request never sends a backup")
    func fastPrimaryIsNotHedged() async throws {
        HedgeMockURLProtocol.reset { _, _ in (delay: 0.0, status: 200, data: directPayload("only answer")) }
        let service = makeHedgeService(.init(firstTokenDelaySeconds: 0.3, completionGraceSeconds: 5, outputTokensPerSecond: 150))
        let result = try await service.processAudio(
            wavData: speechWAV(), apiKey: "AIzaHedgeTestKey", mode: .direct, skipPolishing: true,
            appContext: .empty, dictionaryTerms: []
        )
        #expect(result.structuredOutput.contains("only answer"))
        try await Task.sleep(nanoseconds: 500_000_000)
        #expect(HedgeMockURLProtocol.recordedRequests().count == 1)
    }

    @Test("A client error on the first request is not duplicated by the backup")
    func clientErrorIsNotHedged() async throws {
        HedgeMockURLProtocol.reset { _, _ in (delay: 0.0, status: 400, data: Data(#"{"error":{"message":"bad request"}}"#.utf8)) }
        let service = makeHedgeService(.init(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5, outputTokensPerSecond: 150))
        await #expect(throws: (any Error).self) {
            _ = try await service.processAudio(
                wavData: speechWAV(), apiKey: "AIzaHedgeTestKey", mode: .direct, skipPolishing: true,
                appContext: .empty, dictionaryTerms: []
            )
        }
        try await Task.sleep(nanoseconds: 400_000_000)
        #expect(HedgeMockURLProtocol.recordedRequests().count == 1)
    }

    /// Stress test (2026-11-30): a stalled HTTP/2 connection stalled the backup too, because both
    /// shared one connection pool, and the dictation took 21 s. The backup must use its own session.
    @Test("The backup request goes out on a separate connection pool")
    func backupUsesSeparateSession() async throws {
        HedgeMockURLProtocol.reset { _, _ in (delay: 3.0, status: 200, data: directPayload("stalled connection")) }
        BackupSessionMockURLProtocol.reset { _, _ in (delay: 0.0, status: 200, data: directPayload("fresh connection")) }
        let primaryConfig = URLSessionConfiguration.ephemeral
        primaryConfig.protocolClasses = [HedgeMockURLProtocol.self]
        let backupConfig = URLSessionConfiguration.ephemeral
        backupConfig.protocolClasses = [BackupSessionMockURLProtocol.self]
        let service = GeminiService(
            session: URLSession(configuration: primaryConfig),
            backupSession: URLSession(configuration: backupConfig),
            hedgePolicy: .init(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5, outputTokensPerSecond: 150)
        )
        let start = Date()
        let result = try await service.processAudio(
            wavData: speechWAV(), apiKey: "AIzaHedgeTestKey", mode: .direct, skipPolishing: true,
            appContext: .empty, dictionaryTerms: []
        )
        #expect(result.structuredOutput.contains("fresh connection"))
        #expect(Date().timeIntervalSince(start) < 1.5)
        #expect(HedgeMockURLProtocol.recordedRequests().count == 1)
        #expect(BackupSessionMockURLProtocol.recordedRequests().count == 1)
    }

    /// Stress test (2026-11-30): when the first request and its backup both stalled, each waited for a
    /// socket timeout (about 19 s) and the dictation took 40 s. A stall deadline now cancels both and
    /// retries once on a fresh connection.
    @Test("When the request and its backup both stall, both are cancelled and one retry answers")
    func doubleStallHitsDeadline() async throws {
        HedgeMockURLProtocol.reset { index, _ in
            index <= 2
                ? (delay: 6.0, status: 200, data: directPayload("stalled"))
                : (delay: 0.0, status: 200, data: directPayload("recovered"))
        }
        let service = makeHedgeService(.init(
            firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5, outputTokensPerSecond: 150, stallDeadlineSeconds: 0.6
        ))
        let start = Date()
        let result = try await service.processAudio(
            wavData: speechWAV(), apiKey: "AIzaHedgeTestKey", mode: .direct, skipPolishing: true,
            appContext: .empty, dictionaryTerms: []
        )
        #expect(result.structuredOutput.contains("recovered"))
        #expect(Date().timeIntervalSince(start) < 2.5)
        #expect(HedgeMockURLProtocol.recordedRequests().count == 3)
    }

    /// Stress test (2026-11-30): once the long-lived connection got slow, every later request
    /// stalled 2.5 s before its backup answered. A winning backup's connection becomes the primary.
    @Test("After a backup on a fresh connection wins, later requests use that connection first")
    func winningBackupBecomesPrimary() async throws {
        HedgeMockURLProtocol.reset { _, _ in (delay: 3.0, status: 200, data: directPayload("slow pool")) }
        BackupSessionMockURLProtocol.reset { _, _ in (delay: 0.0, status: 200, data: directPayload("fresh pool")) }
        let primaryConfig = URLSessionConfiguration.ephemeral
        primaryConfig.protocolClasses = [HedgeMockURLProtocol.self]
        let service = GeminiService(
            session: URLSession(configuration: primaryConfig),
            hedgePolicy: .init(firstTokenDelaySeconds: 0.2, completionGraceSeconds: 5, outputTokensPerSecond: 150),
            freshSessionFactory: {
                let config = URLSessionConfiguration.ephemeral
                config.protocolClasses = [BackupSessionMockURLProtocol.self]
                return URLSession(configuration: config)
            }
        )
        for _ in 0..<2 {
            let result = try await service.processAudio(
                wavData: speechWAV(), apiKey: "AIzaHedgeTestKey", mode: .direct, skipPolishing: true, appContext: .empty, dictionaryTerms: []
            )
            #expect(result.structuredOutput.contains("fresh pool"))
        }
        #expect(HedgeMockURLProtocol.recordedRequests().count == 1)
        #expect(BackupSessionMockURLProtocol.recordedRequests().count == 2)
    }

    @Test("The stall deadline grows with the upload size")
    func stallDeadlineScalesWithUpload() {
        let policy = GeminiService.HedgePolicy.default
        #expect(policy.stallDeadline(uploadBytes: 40_000) < 10)
        #expect(policy.stallDeadline(uploadBytes: 900_000) > 15)
    }

    @Test("Default policy waits 2.5 s for a first word before sending a backup")
    func defaultPolicy() {
        #expect(GeminiService.HedgePolicy.default.firstTokenDelaySeconds == 2.5)
        #expect(GeminiService.HedgePolicy.default.isEnabled)
    }
}

final class BackupSessionMockURLProtocol: BaseMockURLProtocol, @unchecked Sendable {
    private static let sharedStore = MockProtocolStore()
    override class var store: MockProtocolStore { sharedStore }

    static func reset(handler: @escaping @Sendable (Int, URLRequest) -> (delay: TimeInterval, status: Int, data: Data)) {
        sharedStore.reset(contentType: "application/json", handler: handler)
    }

    static func recordedRequests() -> [RecordedHTTPRequest] { sharedStore.recordedRequests() }
}

final class DirectHeaderMockURLProtocol: BaseMockURLProtocol, @unchecked Sendable {
    private static let sharedStore = MockProtocolStore()
    override class var store: MockProtocolStore { sharedStore }

    static func reset(handler: @escaping @Sendable (Int, URLRequest) -> (delay: TimeInterval, status: Int, data: Data)) {
        sharedStore.reset(contentType: "application/json", handler: handler)
    }

    static func recordedRequests() -> [RecordedHTTPRequest] { sharedStore.recordedRequests() }
}

/// Direct Gemini contract: requests carry x-goog-api-key to generativelanguage.googleapis.com,
/// never carry X-Svaram-Client-Key, and fail fast before any I/O when the key is missing.
@Suite("Direct Gemini headers and missing-key guard", .serialized)
struct DirectGeminiHeaderTests {
    private func makeService(hedgePolicy: GeminiService.HedgePolicy = .disabled) -> GeminiService {
        let config = URLSessionConfiguration.ephemeral
        config.protocolClasses = [DirectHeaderMockURLProtocol.self]
        return GeminiService(session: URLSession(configuration: config), hedgePolicy: hedgePolicy)
    }

    @Test("Requests with the user's own Google key target generativelanguage.googleapis.com without X-Svaram-Client-Key")
    func directKeySendsGoogleHeaderOnly() async throws {
        DirectHeaderMockURLProtocol.reset { _, _ in (delay: 0.0, status: 200, data: directPayload("ok")) }
        _ = try await makeService().processAudio(
            wavData: speechWAV(), apiKey: "  user-key  ", mode: .direct, skipPolishing: true, appContext: .empty, dictionaryTerms: []
        )
        let req = try #require(DirectHeaderMockURLProtocol.recordedRequests().first)
        #expect(URL(string: req.url)?.host == "generativelanguage.googleapis.com")
        #expect(req.headers["x-goog-api-key"] == "user-key")
        #expect(req.headers["X-Svaram-Client-Key"] == nil)
        #expect(req.headers["User-Agent"] == nil)
    }

    @Test("Empty key throws missingApiKey and records zero requests even when hedging is enabled")
    func emptyKeyThrowsBeforeHedgedIO() async throws {
        DirectHeaderMockURLProtocol.reset { _, _ in
            Issue.record("Unexpected request without API key")
            return (delay: 0.0, status: 500, data: Data())
        }
        let service = makeService(hedgePolicy: .init(firstTokenDelaySeconds: 0.1, completionGraceSeconds: 1, outputTokensPerSecond: 150))
        do {
            _ = try await service.processAudio(
                wavData: speechWAV(), apiKey: "   ", mode: .direct, skipPolishing: true, appContext: .empty, dictionaryTerms: []
            )
            Issue.record("Expected GeminiServiceError.missingApiKey")
        } catch GeminiServiceError.missingApiKey {}
        #expect(DirectHeaderMockURLProtocol.recordedRequests().isEmpty)
    }

    @Test("Hedged backup request also sends x-goog-api-key to generativelanguage.googleapis.com without X-Svaram-Client-Key")
    func hedgedBackupUsesDirectHeaders() async throws {
        DirectHeaderMockURLProtocol.reset { index, _ in
            index == 1
                ? (delay: 2.0, status: 200, data: directPayload("slow"))
                : (delay: 0.0, status: 200, data: directPayload("fast"))
        }
        let service = makeService(hedgePolicy: .init(firstTokenDelaySeconds: 0.15, completionGraceSeconds: 5, outputTokensPerSecond: 150))
        let result = try await service.processAudio(
            wavData: speechWAV(), apiKey: "user-key-hedged", mode: .direct, skipPolishing: true, appContext: .empty, dictionaryTerms: []
        )
        #expect(result.structuredOutput == "fast")
        let reqs = DirectHeaderMockURLProtocol.recordedRequests()
        #expect(reqs.count == 2)
        for req in reqs {
            #expect(URL(string: req.url)?.host == "generativelanguage.googleapis.com")
            #expect(req.headers["x-goog-api-key"] == "user-key-hedged")
            #expect(req.headers["X-Svaram-Client-Key"] == nil)
            #expect(req.headers["User-Agent"] == nil)
        }
    }
}
