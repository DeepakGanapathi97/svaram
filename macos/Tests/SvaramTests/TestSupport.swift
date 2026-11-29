import Foundation
import SvaramCore

struct RecordedHTTPRequest: Sendable {
    let url: String
    let method: String
    let headers: [String: String]
    let bodyData: Data?

    var bodyJSON: [String: Any]? {
        guard let bodyData else { return nil }
        return try? JSONSerialization.jsonObject(with: bodyData) as? [String: Any]
    }
}

final class MockProtocolStore: @unchecked Sendable {
    private let lock = NSLock()
    private var requests: [RecordedHTTPRequest] = []
    private var handler: (@Sendable (Int, URLRequest) throws -> (delay: TimeInterval, status: Int, data: Data))?
    private var contentType: String = "application/json"

    func reset(
        contentType: String = "application/json",
        handler: @escaping @Sendable (Int, URLRequest) throws -> (delay: TimeInterval, status: Int, data: Data)
    ) {
        lock.lock()
        requests = []
        self.contentType = contentType
        self.handler = handler
        lock.unlock()
    }

    func recordAndPrepare(_ request: URLRequest) -> (
        index: Int,
        contentType: String,
        handler: (@Sendable (Int, URLRequest) throws -> (delay: TimeInterval, status: Int, data: Data))?
    ) {
        let bodyData = readRequestBodyData(from: request)
        let rec = RecordedHTTPRequest(
            url: request.url?.absoluteString ?? "",
            method: request.httpMethod ?? "GET",
            headers: request.allHTTPHeaderFields ?? [:],
            bodyData: bodyData
        )
        lock.lock()
        requests.append(rec)
        let idx = requests.count
        let ct = contentType
        let h = handler
        lock.unlock()
        return (idx, ct, h)
    }

    func recordedRequests() -> [RecordedHTTPRequest] {
        lock.lock()
        defer { lock.unlock() }
        return requests
    }
}

private func readRequestBodyData(from request: URLRequest) -> Data? {
    if let direct = request.httpBody {
        return direct
    }
    guard let stream = request.httpBodyStream else { return nil }
    stream.open()
    defer { stream.close() }
    var data = Data()
    var buffer = [UInt8](repeating: 0, count: 4096)
    while stream.hasBytesAvailable {
        let count = stream.read(&buffer, maxLength: buffer.count)
        if count > 0 {
            data.append(buffer, count: count)
        } else {
            break
        }
    }
    return data
}

/// Shared URLProtocol implementation parameterized by each concrete subclass's static `MockProtocolStore`.
class BaseMockURLProtocol: URLProtocol, @unchecked Sendable {
    private let cancelLock = NSLock()
    private var isStopped = false

    class var store: MockProtocolStore {
        fatalError("Subclasses must provide their own isolated MockProtocolStore")
    }

    override class func canInit(with request: URLRequest) -> Bool { true }
    override class func canonicalRequest(for request: URLRequest) -> URLRequest { request }

    override func startLoading() {
        let (idx, ct, handler) = Self.store.recordAndPrepare(request)
        do {
            let result = try (handler?(idx, request) ?? (delay: 0.0, status: 500, data: Data()))
            let respond: @Sendable () -> Void = { [weak self] in
                guard let self else { return }
                self.cancelLock.lock()
                let stopped = self.isStopped
                self.cancelLock.unlock()
                guard !stopped else { return }
                let response = HTTPURLResponse(
                    url: self.request.url!,
                    statusCode: result.status,
                    httpVersion: "HTTP/1.1",
                    headerFields: ["Content-Type": ct]
                )!
                self.client?.urlProtocol(self, didReceive: response, cacheStoragePolicy: .notAllowed)
                self.client?.urlProtocol(self, didLoad: result.data)
                self.client?.urlProtocolDidFinishLoading(self)
            }
            if result.delay > 0 {
                DispatchQueue.global(qos: .userInitiated).asyncAfter(deadline: .now() + result.delay, execute: respond)
            } else {
                respond()
            }
        } catch {
            client?.urlProtocol(self, didFailWithError: error)
        }
    }

    override func stopLoading() {
        cancelLock.lock()
        isStopped = true
        cancelLock.unlock()
    }
}

final class MockGeminiURLProtocol: BaseMockURLProtocol, @unchecked Sendable {
    private static let sharedStore = MockProtocolStore()
    override class var store: MockProtocolStore { sharedStore }

    static func reset(
        contentType: String = "application/json",
        handler: @escaping @Sendable (URLRequest) throws -> (Int, Data)
    ) {
        sharedStore.reset(contentType: contentType) { _, req in
            let (status, data) = try handler(req)
            return (delay: 0.0, status: status, data: data)
        }
    }

    static func recordedRequests() -> [RecordedHTTPRequest] {
        sharedStore.recordedRequests()
    }
}

final class AppStateMockURLProtocol: BaseMockURLProtocol, @unchecked Sendable {
    private static let sharedStore = MockProtocolStore()
    override class var store: MockProtocolStore { sharedStore }

    static func reset(
        contentType: String = "application/json",
        handler: @escaping @Sendable (URLRequest) throws -> (Int, Data)
    ) {
        sharedStore.reset(contentType: contentType) { _, req in
            let (status, data) = try handler(req)
            return (delay: 0.0, status: status, data: data)
        }
    }

    static func recordedRequests() -> [RecordedHTTPRequest] {
        sharedStore.recordedRequests()
    }
}

final class DelayedMockGeminiURLProtocol: BaseMockURLProtocol, @unchecked Sendable {
    private static let sharedStore = MockProtocolStore()
    override class var store: MockProtocolStore { sharedStore }

    static func reset(
        handler: @escaping @Sendable (Int, URLRequest) -> (delay: TimeInterval, status: Int, data: Data)
    ) {
        sharedStore.reset(contentType: "application/json", handler: handler)
    }

    static func recordedRequests() -> [RecordedHTTPRequest] {
        sharedStore.recordedRequests()
    }
}

func makeMockGeminiService() -> GeminiService {
    let config = URLSessionConfiguration.ephemeral
    config.protocolClasses = [MockGeminiURLProtocol.self]
    return GeminiService(session: URLSession(configuration: config))
}

func makeAppStateMockGeminiService() -> GeminiService {
    let config = URLSessionConfiguration.ephemeral
    config.protocolClasses = [AppStateMockURLProtocol.self]
    return GeminiService(session: URLSession(configuration: config))
}

func makeDelayedMockGeminiService() -> GeminiService {
    let config = URLSessionConfiguration.ephemeral
    config.protocolClasses = [DelayedMockGeminiURLProtocol.self]
    return GeminiService(session: URLSession(configuration: config))
}

func makeGeminiCandidateJSON(
    text: String,
    promptTokens: Int = 120,
    candidateTokens: Int = 45,
    includeThought: Bool = false
) -> Data {
    var parts: [[String: Any]] = []
    if includeThought {
        parts.append(["thought": true, "text": "INTERNAL_THOUGHT_LEAK"])
    }
    parts.append(["text": text])
    let payload: [String: Any] = [
        "candidates": [
            [
                "content": [
                    "parts": parts
                ]
            ]
        ],
        "usageMetadata": [
            "promptTokenCount": promptTokens,
            "candidatesTokenCount": candidateTokens,
            "totalTokenCount": promptTokens + candidateTokens
        ]
    ]
    return try! JSONSerialization.data(withJSONObject: payload)
}

func makeGeminiSSEData(
    chunks: [(text: String, includeThought: Bool)],
    promptTokens: Int = 250,
    candidateTokens: Int = 48,
    thoughtsTokens: Int = 12
) -> Data {
    var sseString = ""
    for (idx, chunk) in chunks.enumerated() {
        var parts: [[String: Any]] = []
        if chunk.includeThought {
            parts.append(["thought": true, "text": "INTERNAL_THOUGHT_LEAK"])
        }
        parts.append(["text": chunk.text])
        var obj: [String: Any] = [
            "candidates": [
                ["content": ["parts": parts]]
            ]
        ]
        if idx == chunks.count - 1 {
            obj["usageMetadata"] = [
                "promptTokenCount": promptTokens,
                "candidatesTokenCount": candidateTokens,
                "thoughtsTokenCount": thoughtsTokens,
                "totalTokenCount": promptTokens + candidateTokens + thoughtsTokens
            ]
        }
        let lineData = try! JSONSerialization.data(withJSONObject: obj)
        sseString += "data: " + String(data: lineData, encoding: .utf8)! + "\n\n"
    }
    sseString += "data: [DONE]\n\n"
    return Data(sseString.utf8)
}

func makeSyntheticWAV(
    samples: [Int16],
    extraChunksBeforeData: [(fourCC: String, payload: Data)] = []
) -> Data {
    var pcmData = Data(capacity: samples.count * 2)
    for s in samples {
        var le = s.littleEndian
        withUnsafeBytes(of: &le) { pcmData.append(contentsOf: $0) }
    }

    var body = Data("WAVE".utf8)
    body.append(Data("fmt ".utf8))
    var fmtSize = UInt32(16).littleEndian
    withUnsafeBytes(of: &fmtSize) { body.append(contentsOf: $0) }
    var audioFormat = UInt16(1).littleEndian
    var numChannels = UInt16(1).littleEndian
    var sampleRate = UInt32(16000).littleEndian
    var byteRate = UInt32(32000).littleEndian
    var blockAlign = UInt16(2).littleEndian
    var bitsPerSample = UInt16(16).littleEndian
    withUnsafeBytes(of: &audioFormat) { body.append(contentsOf: $0) }
    withUnsafeBytes(of: &numChannels) { body.append(contentsOf: $0) }
    withUnsafeBytes(of: &sampleRate) { body.append(contentsOf: $0) }
    withUnsafeBytes(of: &byteRate) { body.append(contentsOf: $0) }
    withUnsafeBytes(of: &blockAlign) { body.append(contentsOf: $0) }
    withUnsafeBytes(of: &bitsPerSample) { body.append(contentsOf: $0) }

    for chunk in extraChunksBeforeData {
        precondition(chunk.fourCC.utf8.count == 4)
        body.append(Data(chunk.fourCC.utf8))
        var sz = UInt32(chunk.payload.count).littleEndian
        withUnsafeBytes(of: &sz) { body.append(contentsOf: $0) }
        body.append(chunk.payload)
        if chunk.payload.count % 2 != 0 {
            body.append(0)
        }
    }

    body.append(Data("data".utf8))
    var dataSize = UInt32(pcmData.count).littleEndian
    withUnsafeBytes(of: &dataSize) { body.append(contentsOf: $0) }
    body.append(pcmData)

    var wav = Data("RIFF".utf8)
    var riffSize = UInt32(body.count).littleEndian
    withUnsafeBytes(of: &riffSize) { wav.append(contentsOf: $0) }
    wav.append(body)
    return wav
}

@MainActor
func waitUntil(timeout: TimeInterval = 2.0, _ condition: @MainActor () -> Bool) async {
    let deadline = Date().addingTimeInterval(timeout)
    while !condition() && Date() < deadline {
        try? await Task.sleep(nanoseconds: 5_000_000)
    }
}

@MainActor
func withIsolatedAppState(
    geminiService: GeminiService = makeAppStateMockGeminiService(),
    preseedDefaults: ((UserDefaults) -> Void)? = nil,
    reuseSuite: String? = nil,
    reuseStorageDir: URL? = nil,
    cleanup: Bool = true,
    _ body: @MainActor (AppState, UserDefaults, URL) async throws -> Void
) async throws {
    let suiteName = reuseSuite ?? "com.deepakganapathi.svaram.test.\(UUID().uuidString)"
    let defaults = UserDefaults(suiteName: suiteName)!
    if reuseSuite == nil {
        defaults.removePersistentDomain(forName: suiteName)
    }
    preseedDefaults?(defaults)
    let storageDir = reuseStorageDir ?? FileManager.default.temporaryDirectory.appendingPathComponent("svaram_test_\(UUID().uuidString)", isDirectory: true)
    try? FileManager.default.createDirectory(at: storageDir, withIntermediateDirectories: true)

    let state = AppState(
        defaults: defaults,
        storageDirectory: storageDir,
        enableSystemMonitors: false,
        useKeychain: false,
        geminiService: geminiService
    )
    do {
        try await body(state, defaults, storageDir)
    } catch {
        if cleanup {
            defaults.removePersistentDomain(forName: suiteName)
            try? FileManager.default.removeItem(at: storageDir)
        }
        throw error
    }
    if cleanup {
        defaults.removePersistentDomain(forName: suiteName)
        try? FileManager.default.removeItem(at: storageDir)
    }
}
