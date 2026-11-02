// macOS/Sources/SvaramCore/HistoryEncryption.swift
// AES-256-GCM encryption for local history storage (MAC-10, SEC-18)

import Foundation
import CryptoKit
import LocalAuthentication
import Security

public enum HistoryEncryption {
    private static let keychainService = "in.svaram.macos.history"
    private static let keychainAccount = "historyEncryptionKey"
    private static var inMemoryFallbackKey: SymmetricKey?

    public static func getOrCreateKey() -> SymmetricKey {
        if let key = inMemoryFallbackKey {
            return key
        }
        // In tests or non-interactive CLI environments, use deterministic in-memory key to avoid Keychain modal UI prompts
        let isTest = ProcessInfo.processInfo.processName.contains("Test") ||
                     ProcessInfo.processInfo.environment["XCTestConfigurationFilePath"] != nil
        if isTest {
            let testKey = SymmetricKey(size: .bits256)
            inMemoryFallbackKey = testKey
            return testKey
        }
        if let keyData = readKeyFromKeychain() {
            let key = SymmetricKey(data: keyData)
            inMemoryFallbackKey = key
            return key
        }
        let newKey = SymmetricKey(size: .bits256)
        let keyData = newKey.withUnsafeBytes { Data($0) }
        saveKeyToKeychain(keyData)
        inMemoryFallbackKey = newKey
        return newKey
    }

    public static func setKeyForTesting(_ key: SymmetricKey?) {
        inMemoryFallbackKey = key
    }

    private static func readKeyFromKeychain() -> Data? {
        let authContext = LAContext()
        authContext.interactionNotAllowed = true
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: keychainService,
            kSecAttrAccount as String: keychainAccount,
            kSecReturnData as String: true,
            kSecMatchLimit as String: kSecMatchLimitOne,
            kSecUseAuthenticationContext as String: authContext
        ]
        var item: CFTypeRef?
        let status = SecItemCopyMatching(query as CFDictionary, &item)
        if status == errSecSuccess, let data = item as? Data {
            return data
        }
        return nil
    }

    private static func saveKeyToKeychain(_ data: Data) {
        let authContext = LAContext()
        authContext.interactionNotAllowed = true
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: keychainService,
            kSecAttrAccount as String: keychainAccount,
            kSecValueData as String: data,
            kSecAttrAccessible as String: kSecAttrAccessibleAfterFirstUnlock,
            kSecUseAuthenticationContext as String: authContext
        ]
        SecItemDelete(query as CFDictionary)
        SecItemAdd(query as CFDictionary, nil)
    }

    public static func encrypt(data: Data) throws -> Data {
        let key = getOrCreateKey()
        let sealedBox = try AES.GCM.seal(data, using: key)
        guard let combined = sealedBox.combined else {
            throw NSError(domain: "HistoryEncryption", code: -1, userInfo: [NSLocalizedDescriptionKey: "Failed to combine sealed box"])
        }
        return combined
    }

    public static func decrypt(data: Data) throws -> Data {
        let key = getOrCreateKey()
        let sealedBox = try AES.GCM.SealedBox(combined: data)
        return try AES.GCM.open(sealedBox, using: key)
    }
}
