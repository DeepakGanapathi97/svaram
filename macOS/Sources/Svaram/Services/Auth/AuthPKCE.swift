// macOS/Sources/Svaram/Services/Auth/AuthPKCE.swift
// PKCE utilities and auth transport models for Svaram authentication.

import Foundation
import CryptoKit

enum PKCEHelper {
    static func generateCodeVerifier() -> String {
        var bytes = [UInt8](repeating: 0, count: 32)
        _ = SecRandomCopyBytes(kSecRandomDefault, bytes.count, &bytes)
        return Data(bytes).base64EncodedString()
            .replacingOccurrences(of: "+", with: "-")
            .replacingOccurrences(of: "/", with: "_")
            .replacingOccurrences(of: "=", with: "")
    }

    static func generateCodeChallenge(for verifier: String) -> String {
        let digest = SHA256.hash(data: Data(verifier.utf8))
        return Data(digest).base64EncodedString()
            .replacingOccurrences(of: "+", with: "-")
            .replacingOccurrences(of: "/", with: "_")
            .replacingOccurrences(of: "=", with: "")
    }
}

struct SupabaseTokenResponse: Codable {
    let access_token: String
    let refresh_token: String
    let expires_in: TimeInterval
}

struct MeAPIResponse: Codable {
    let user_id: String
    let email: String?
    let full_name: String?
    let avatar_url: String?
    let status: String
}
