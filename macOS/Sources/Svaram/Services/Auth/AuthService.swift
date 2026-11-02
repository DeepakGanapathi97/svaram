// macOS/Sources/Svaram/Services/Auth/AuthService.swift
// PKCE authentication via browser, token exchange, session management, and approval polling.

import Foundation
import CryptoKit
import AppKit
import SvaramCore

@MainActor
public final class AuthService: ObservableObject {
    public static let shared = AuthService()

    @Published public private(set) var authStatus: AuthStatus = .signedOut
    @Published public private(set) var errorMessage: String?
    @Published public private(set) var isBusy: Bool = false

    private let tokenStore: TokenStore
    private var pendingCodeVerifier: String?
    private var approvalPollTask: Task<Void, Never>?

    public var isAuthenticated: Bool {
        authStatus.isAuthenticated
    }

    public var isPendingApproval: Bool {
        authStatus.isPendingApproval
    }

    public var currentUser: SvaramUser? {
        if case .signedIn(let user) = authStatus {
            return user
        }
        return nil
    }

    public init(tokenStore: TokenStore = .shared) {
        self.tokenStore = tokenStore
    }

    // MARK: - Initial Startup Check

    public func checkInitialAuth() async {
        if CommandLine.arguments.contains("--validate-ui") {
            self.authStatus = .signedIn(
                user: SvaramUser(
                    id: "ui-test-user",
                    email: "founder@svaram.app",
                    fullName: "Founding User",
                    avatarUrl: nil,
                    status: "active"
                )
            )
            return
        }

        guard let refreshToken = tokenStore.loadRefreshToken(), !refreshToken.isEmpty else {
            self.authStatus = .signedOut
            return
        }

        do {
            try await refreshSession(using: refreshToken)
            await fetchUserProfile()
        } catch {
            self.authStatus = .signedOut
            tokenStore.deleteRefreshToken()
        }
    }

    // MARK: - Sign-in & PKCE

    public func signIn() {
        self.errorMessage = nil
        let verifier = generateCodeVerifier()
        self.pendingCodeVerifier = verifier
        let challenge = generateCodeChallenge(for: verifier)

        var components = URLComponents(url: SvaramConfig.webConnectURL, resolvingAgainstBaseURL: false)
        components?.queryItems = [
            URLQueryItem(name: "code_challenge", value: challenge),
            URLQueryItem(name: "code_challenge_method", value: "S256"),
            URLQueryItem(name: "platform", value: "macos")
        ]

        guard let url = components?.url else {
            self.errorMessage = "Failed to construct sign-in URL"
            return
        }

        self.authStatus = .signingIn
        NSWorkspace.shared.open(url)
    }

    // MARK: - Deep Link Callback

    public func handleCallbackURL(_ url: URL) async {
        guard url.scheme == SvaramConfig.callbackScheme else { return }

        let components = URLComponents(url: url, resolvingAgainstBaseURL: false)
        var queryMap: [String: String] = [:]
        for item in components?.queryItems ?? [] {
            if let val = item.value {
                queryMap[item.name] = val
            }
        }

        if let error = queryMap["error_description"] ?? queryMap["error"] {
            self.errorMessage = error
            self.authStatus = .signedOut
            return
        }

        guard let code = queryMap["code"] else {
            self.errorMessage = "Missing authorization code in callback"
            self.authStatus = .signedOut
            return
        }

        guard let verifier = pendingCodeVerifier else {
            self.errorMessage = "Missing PKCE code verifier"
            self.authStatus = .signedOut
            return
        }

        self.isBusy = true
        defer { self.isBusy = false }

        do {
            try await exchangeCodeForTokens(authCode: code, codeVerifier: verifier)
            self.pendingCodeVerifier = nil
            await fetchUserProfile()
        } catch {
            self.errorMessage = error.localizedDescription
            self.authStatus = .signedOut
        }
    }

    // MARK: - Token Exchange

    private func exchangeCodeForTokens(authCode: String, codeVerifier: String) async throws {
        let tokenURL = SvaramConfig.supabaseURL.appendingPathComponent("auth/v1/token")
        var urlComponents = URLComponents(url: tokenURL, resolvingAgainstBaseURL: false)!
        urlComponents.queryItems = [URLQueryItem(name: "grant_type", value: "pkce")]

        var request = URLRequest(url: urlComponents.url!)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue(SvaramConfig.supabaseAnonKey, forHTTPHeaderField: "apikey")

        let body: [String: String] = [
            "auth_code": authCode,
            "code_verifier": codeVerifier
        ]
        request.httpBody = try JSONSerialization.data(withJSONObject: body)

        let (data, response) = try await URLSession.shared.data(for: request)
        guard let http = response as? HTTPURLResponse, (200...299).contains(http.statusCode) else {
            throw NSError(domain: "AuthService", code: 401, userInfo: [NSLocalizedDescriptionKey: "Authentication exchange failed"])
        }

        let decoded = try JSONDecoder().decode(SupabaseTokenResponse.self, from: data)
        tokenStore.setAccessToken(decoded.access_token, expiresIn: decoded.expires_in)
        tokenStore.saveRefreshToken(decoded.refresh_token)
    }

    // MARK: - Token Refresh (In-memory Access Token Maintenance)

    public func refreshSessionIfNeeded() async throws -> String {
        if tokenStore.hasValidAccessToken, let token = tokenStore.accessToken {
            return token
        }

        guard let refreshToken = tokenStore.loadRefreshToken() else {
            throw NSError(domain: "AuthService", code: 401, userInfo: [NSLocalizedDescriptionKey: "No refresh token available"])
        }

        try await refreshSession(using: refreshToken)
        guard let newToken = tokenStore.accessToken else {
            throw NSError(domain: "AuthService", code: 401, userInfo: [NSLocalizedDescriptionKey: "Failed to acquire new access token"])
        }
        return newToken
    }

    private func refreshSession(using refreshToken: String) async throws {
        let tokenURL = SvaramConfig.supabaseURL.appendingPathComponent("auth/v1/token")
        var urlComponents = URLComponents(url: tokenURL, resolvingAgainstBaseURL: false)!
        urlComponents.queryItems = [URLQueryItem(name: "grant_type", value: "refresh_token")]

        var request = URLRequest(url: urlComponents.url!)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue(SvaramConfig.supabaseAnonKey, forHTTPHeaderField: "apikey")

        let body: [String: String] = ["refresh_token": refreshToken]
        request.httpBody = try JSONSerialization.data(withJSONObject: body)

        let (data, response) = try await URLSession.shared.data(for: request)
        guard let http = response as? HTTPURLResponse, (200...299).contains(http.statusCode) else {
            throw NSError(domain: "AuthService", code: 401, userInfo: [NSLocalizedDescriptionKey: "Token refresh failed"])
        }

        let decoded = try JSONDecoder().decode(SupabaseTokenResponse.self, from: data)
        tokenStore.setAccessToken(decoded.access_token, expiresIn: decoded.expires_in)
        tokenStore.saveRefreshToken(decoded.refresh_token)
    }

    // MARK: - Profile & Approval Polling

    public func fetchUserProfile() async {
        guard let accessToken = tokenStore.accessToken else { return }

        let meURL = SvaramConfig.apiBaseURL.appendingPathComponent("me")
        var request = URLRequest(url: meURL)
        request.httpMethod = "GET"
        request.setValue("Bearer \(accessToken)", forHTTPHeaderField: "Authorization")

        do {
            let (data, response) = try await URLSession.shared.data(for: request)
            if let http = response as? HTTPURLResponse {
                if http.statusCode == 403 {
                    // Check for ACCOUNT_PENDING
                    if let errEnv = try? JSONDecoder().decode(SvaramErrorEnvelope.self, from: data),
                       errEnv.error.code == .accountPending {
                        startApprovalPolling()
                        return
                    }
                }

                if (200...299).contains(http.statusCode) {
                    let meResponse = try JSONDecoder().decode(MeAPIResponse.self, from: data)
                    let user = SvaramUser(
                        id: meResponse.user_id,
                        email: meResponse.email,
                        fullName: meResponse.full_name,
                        avatarUrl: meResponse.avatar_url,
                        status: meResponse.status
                    )

                    if user.status == "pending_approval" {
                        self.authStatus = .pendingApproval(email: user.email ?? "")
                        startApprovalPolling()
                    } else {
                        stopApprovalPolling()
                        self.authStatus = .signedIn(user: user)
                    }
                    return
                }
            }
        } catch {
            // Silently retain current state on intermittent network failure
        }
    }

    private func startApprovalPolling() {
        guard approvalPollTask == nil else { return }
        approvalPollTask = Task { [weak self] in
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: 30 * 1_000_000_000)
                guard !Task.isCancelled, let self = self else { break }
                await self.fetchUserProfile()
                if self.isAuthenticated { break }
            }
        }
    }

    private func stopApprovalPolling() {
        approvalPollTask?.cancel()
        approvalPollTask = nil
    }

    // MARK: - Sign-out

    public func signOut() {
        stopApprovalPolling()
        tokenStore.clearAccessToken()
        tokenStore.deleteRefreshToken()
        self.authStatus = .signedOut
        self.errorMessage = nil
    }

    // MARK: - PKCE Utilities

    private func generateCodeVerifier() -> String {
        var bytes = [UInt8](repeating: 0, count: 32)
        _ = SecRandomCopyBytes(kSecRandomDefault, bytes.count, &bytes)
        return Data(bytes).base64EncodedString()
            .replacingOccurrences(of: "+", with: "-")
            .replacingOccurrences(of: "/", with: "_")
            .replacingOccurrences(of: "=", with: "")
    }

    private func generateCodeChallenge(for verifier: String) -> String {
        let digest = SHA256.hash(data: Data(verifier.utf8))
        return Data(digest).base64EncodedString()
            .replacingOccurrences(of: "+", with: "-")
            .replacingOccurrences(of: "/", with: "_")
            .replacingOccurrences(of: "=", with: "")
    }
}

// MARK: - Internal Transport Decoders

private struct SupabaseTokenResponse: Codable {
    let access_token: String
    let refresh_token: String
    let expires_in: TimeInterval
}

private struct MeAPIResponse: Codable {
    let user_id: String
    let email: String?
    let full_name: String?
    let avatar_url: String?
    let status: String
}
