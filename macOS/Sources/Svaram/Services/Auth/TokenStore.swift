// macOS/Sources/Svaram/Services/Auth/TokenStore.swift
// Secure token storage: refresh token in macOS Keychain, access token in-memory only (SEC-20).

import Foundation
import Security

public final class TokenStore: @unchecked Sendable {
    public static let shared = TokenStore()

    private let serviceName = "com.deepakganapathi.svaram"
    private let legacyServiceName = "com.deepakganapathi.svara"
    private let refreshTokenAccount = "svaram_refresh_token"
    private let legacyApiKeyAccount = "gemini_api_key"

    // In-memory access token storage (never written to disk or Keychain, SEC-20)
    private let lock = NSLock()
    private var _accessToken: String?
    private var _tokenExpirationDate: Date?

    public init() {
        clearLegacyKeys()
    }

    public var accessToken: String? {
        lock.lock()
        defer { lock.unlock() }
        return _accessToken
    }

    public var hasValidAccessToken: Bool {
        lock.lock()
        defer { lock.unlock() }
        guard let token = _accessToken, !token.isEmpty,
              let expiresAt = _tokenExpirationDate else {
            return false
        }
        // Buffer by 45 seconds to refresh before actual expiration
        return expiresAt > Date().addingTimeInterval(45)
    }

    public func setAccessToken(_ token: String, expiresIn: TimeInterval) {
        lock.lock()
        defer { lock.unlock() }
        self._accessToken = token
        self._tokenExpirationDate = Date().addingTimeInterval(expiresIn)
    }

    public func clearAccessToken() {
        lock.lock()
        defer { lock.unlock() }
        self._accessToken = nil
        self._tokenExpirationDate = nil
    }

    // MARK: - Keychain Refresh Token Operations

    public func saveRefreshToken(_ token: String) {
        if CommandLine.arguments.contains("--validate-ui") { return }
        let trimmed = token.trimmingCharacters(in: .whitespacesAndNewlines)
        deleteRefreshToken()

        guard !trimmed.isEmpty, let data = trimmed.data(using: .utf8) else { return }

        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: serviceName,
            kSecAttrAccount as String: refreshTokenAccount,
            kSecValueData as String: data,
            kSecAttrAccessible as String: kSecAttrAccessibleAfterFirstUnlock
        ]

        SecItemAdd(query as CFDictionary, nil)
    }

    public func loadRefreshToken() -> String? {
        if CommandLine.arguments.contains("--validate-ui") {
            return "mock-refresh-token-for-ui-testing"
        }

        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: serviceName,
            kSecAttrAccount as String: refreshTokenAccount,
            kSecReturnData as String: true,
            kSecMatchLimit as String: kSecMatchLimitOne
        ]

        var item: CFTypeRef?
        let status = SecItemCopyMatching(query as CFDictionary, &item)
        if status == errSecSuccess, let data = item as? Data, let token = String(data: data, encoding: .utf8) {
            return token
        }
        return nil
    }

    public func deleteRefreshToken() {
        if CommandLine.arguments.contains("--validate-ui") { return }

        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: serviceName,
            kSecAttrAccount as String: refreshTokenAccount
        ]
        SecItemDelete(query as CFDictionary)
    }

    /// Cleans up legacy API key entries from BYOK days to maintain security hygiene
    public func clearLegacyKeys() {
        if CommandLine.arguments.contains("--validate-ui") { return }

        for service in [serviceName, legacyServiceName] {
            let legacyQuery: [String: Any] = [
                kSecClass as String: kSecClassGenericPassword,
                kSecAttrService as String: service,
                kSecAttrAccount as String: legacyApiKeyAccount
            ]
            SecItemDelete(legacyQuery as CFDictionary)
        }
    }
}
