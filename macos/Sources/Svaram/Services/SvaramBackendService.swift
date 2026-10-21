import Foundation

public enum SvaramBackendError: LocalizedError {
    case unauthorized
    case insufficientCredits(String)
    case networkError(String)
    case serverError(Int, String)
    case invalidResponse
    case missingEndpoint

    public var errorDescription: String? {
        switch self {
        case .unauthorized:
            return "Please sign in to your Svaram account to use managed dictation."
        case .insufficientCredits(let msg):
            return msg.isEmpty ? "You have used all your dictations. Please top up your wallet to continue." : msg
        case .networkError(let msg):
            return "Network Error: \(msg)"
        case .serverError(let code, let msg):
            return "Server Error (\(code)): \(msg)"
        case .invalidResponse:
            return "Received an invalid response from Svaram backend."
        case .missingEndpoint:
            return "Backend URL is not configured."
        }
    }
}

public actor SvaramBackendService {
    public static let shared = SvaramBackendService()

    private let session: URLSession
    private let tokenAccountKey = "svaram_jwt_token"
    private let emailAccountKey = "svaram_user_email"

    // Default Supabase Edge Functions Base URL
    // Can be overridden via UserDefaults for custom environments
    public var baseUrl: String {
        get {
            UserDefaults.standard.string(forKey: "svaram.backend_url") ?? "https://bphgqkpyuebnqaoosszg.supabase.co/functions/v1"
        }
        set {
            UserDefaults.standard.set(newValue, forKey: "svaram.backend_url")
        }
    }

    public init() {
        let config = URLSessionConfiguration.default
        config.timeoutIntervalForRequest = 45
        config.timeoutIntervalForResource = 60
        self.session = URLSession(configuration: config)
    }

    // MARK: - Auth & Keychain Management
    public func saveAuthSession(jwt: String, email: String) {
        KeychainHelper.save(key: tokenAccountKey, value: jwt)
        KeychainHelper.save(key: emailAccountKey, value: email)
    }

    public func getAuthToken() -> String? {
        return KeychainHelper.load(key: tokenAccountKey)
    }

    public func getUserEmail() -> String? {
        return KeychainHelper.load(key: emailAccountKey)
    }

    public func clearAuthSession() {
        KeychainHelper.delete(key: tokenAccountKey)
        KeychainHelper.delete(key: emailAccountKey)
    }

    public func isAuthenticated() -> Bool {
        guard let token = getAuthToken(), !token.isEmpty else { return false }
        return true
    }

    // MARK: - Fetch Wallet Balance
    public func fetchWalletStatus() async throws -> WalletState {
        guard let token = getAuthToken(), !token.isEmpty else {
            return WalletState(
                email: "",
                freeRequestsLeft: 10,
                balanceCredits: 0.0,
                isAuthenticated: false,
                isActive: true
            )
        }

        let url = URL(string: "\(baseUrl)/wallet")!
        var request = URLRequest(url: url)
        request.httpMethod = "GET"
        request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else {
            throw SvaramBackendError.invalidResponse
        }

        if http.statusCode == 401 {
            clearAuthSession()
            throw SvaramBackendError.unauthorized
        }

        guard (200...299).contains(http.statusCode) else {
            let msg = extractErrorMessage(from: data) ?? "HTTP \(http.statusCode)"
            throw SvaramBackendError.serverError(http.statusCode, msg)
        }

        struct WalletResponse: Decodable {
            let email: String?
            let free_requests_left: Int?
            let free_transforms_left: Int?
            let balance_credits: Double?
            let is_active: Bool?
        }

        let decoded = try JSONDecoder().decode(WalletResponse.self, from: data)
        return WalletState(
            email: decoded.email ?? getUserEmail() ?? "",
            freeRequestsLeft: decoded.free_requests_left ?? 0,
            freeTransformsLeft: decoded.free_transforms_left ?? 20,
            balanceCredits: decoded.balance_credits ?? 0.0,
            isAuthenticated: true,
            isActive: decoded.is_active ?? true
        )
    }

    // MARK: - Dual-Engine Audio Dictation (/dictate)
    public func processAudio(
        wavData: Data,
        audioDurationSeconds: Double,
        mode: OutputMode,
        customInstruction: String,
        appName: String,
        dictionaryTerms: [String]
    ) async throws -> (originalTranscript: String, structuredOutput: String, remainingFree: Int, remainingCredits: Double, latencyMs: Int) {
        guard let token = getAuthToken(), !token.isEmpty else {
            throw SvaramBackendError.unauthorized
        }

        let base64Audio = wavData.base64EncodedString()
        let url = URL(string: "\(baseUrl)/dictate")!
        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")

        let payload: [String: Any] = [
            "audio_base64": base64Audio,
            "audio_duration_seconds": max(1.0, audioDurationSeconds),
            "mode": mode.rawValue,
            "custom_instruction": customInstruction,
            "app_name": appName,
            "dictionary_terms": dictionaryTerms
        ]

        request.httpBody = try JSONSerialization.data(withJSONObject: payload)

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else {
            throw SvaramBackendError.invalidResponse
        }

        if http.statusCode == 401 {
            clearAuthSession()
            throw SvaramBackendError.unauthorized
        }

        if http.statusCode == 402 {
            let msg = extractErrorMessage(from: data) ?? "Insufficient credits in wallet."
            throw SvaramBackendError.insufficientCredits(msg)
        }

        guard (200...299).contains(http.statusCode) else {
            let msg = extractErrorMessage(from: data) ?? "HTTP \(http.statusCode)"
            throw SvaramBackendError.serverError(http.statusCode, msg)
        }

        struct DictateResponse: Decodable {
            let original_transcript: String
            let structured_output: String
            let free_requests_left: Int?
            let balance_credits: Double?
            let latency_ms: Int?
        }

        let decoded = try JSONDecoder().decode(DictateResponse.self, from: data)
        return (
            originalTranscript: decoded.original_transcript,
            structuredOutput: decoded.structured_output,
            remainingFree: decoded.free_requests_left ?? 0,
            remainingCredits: decoded.balance_credits ?? 0.0,
            latencyMs: decoded.latency_ms ?? 0
        )
    }

    // MARK: - Text Transform (/transform) - Metered at 0.10 Credits (10 Paise) or Free Trial
    public struct BackendTransformResult {
        public let transformedText: String
        public let remainingCredits: Double
        public let remainingFreeTransforms: Int
        public let remainingFreeRequests: Int
    }

    public func transformText(
        sourceText: String,
        targetMode: OutputMode,
        customInstruction: String
    ) async throws -> BackendTransformResult {
        guard let token = getAuthToken(), !token.isEmpty else {
            throw SvaramBackendError.unauthorized
        }

        let url = URL(string: "\(baseUrl)/transform")!
        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")

        let payload: [String: Any] = [
            "source_text": sourceText,
            "target_mode": targetMode.rawValue,
            "custom_instruction": customInstruction
        ]

        request.httpBody = try JSONSerialization.data(withJSONObject: payload)

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else {
            throw SvaramBackendError.invalidResponse
        }

        if http.statusCode == 402 {
            let msg = extractErrorMessage(from: data) ?? "Low balance. Please top up your wallet to rewrite text styles."
            throw SvaramBackendError.serverError(402, msg)
        }

        guard (200...299).contains(http.statusCode) else {
            let msg = extractErrorMessage(from: data) ?? "HTTP \(http.statusCode)"
            throw SvaramBackendError.serverError(http.statusCode, msg)
        }

        struct TransformResponse: Decodable {
            let transformed_text: String
            let remaining_credits: Double?
            let remaining_free_transforms: Int?
            let remaining_free_requests: Int?
        }

        let decoded = try JSONDecoder().decode(TransformResponse.self, from: data)
        return BackendTransformResult(
            transformedText: decoded.transformed_text,
            remainingCredits: decoded.remaining_credits ?? 0.0,
            remainingFreeTransforms: decoded.remaining_free_transforms ?? 0,
            remainingFreeRequests: decoded.remaining_free_requests ?? 0
        )
    }

    // MARK: - Create Razorpay Top-Up Payment Link
    public func createTopUpLink(packId: String) async throws -> URL {
        guard let token = getAuthToken(), !token.isEmpty else {
            throw SvaramBackendError.unauthorized
        }

        let url = URL(string: "\(baseUrl)/create-topup-link")!
        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")

        let payload = ["pack": packId]
        request.httpBody = try JSONSerialization.data(withJSONObject: payload)

        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else {
            throw SvaramBackendError.invalidResponse
        }

        guard (200...299).contains(http.statusCode) else {
            let msg = extractErrorMessage(from: data) ?? "HTTP \(http.statusCode)"
            throw SvaramBackendError.serverError(http.statusCode, msg)
        }

        struct LinkResponse: Decodable {
            let payment_url: String
        }

        let decoded = try JSONDecoder().decode(LinkResponse.self, from: data)
        guard let targetUrl = URL(string: decoded.payment_url) else {
            throw SvaramBackendError.invalidResponse
        }
        return targetUrl
    }

    private func extractErrorMessage(from data: Data) -> String? {
        if let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any] {
            if let msg = json["message"] as? String { return msg }
            if let err = json["error"] as? String { return err }
        }
        return String(data: data, encoding: .utf8)
    }
}
