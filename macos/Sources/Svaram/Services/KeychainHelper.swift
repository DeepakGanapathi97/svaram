import Foundation
import Security

public enum KeychainHelper {
    private static let serviceName = "com.deepakganapathi.svaram"
    private static let legacyServiceName = "com.deepakganapathi.svara"
    private static let apiKeyAccount = "gemini_api_key"

    public static func saveApiKey(_ key: String) {
        if CommandLine.arguments.contains("--validate-ui") { return }
        let trimmed = key.trimmingCharacters(in: .whitespacesAndNewlines)
        deleteApiKey()

        guard !trimmed.isEmpty, let data = trimmed.data(using: .utf8) else { return }

        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: serviceName,
            kSecAttrAccount as String: apiKeyAccount,
            kSecValueData as String: data,
            kSecAttrAccessible as String: kSecAttrAccessibleAfterFirstUnlock
        ]

        SecItemAdd(query as CFDictionary, nil)
    }

    public static func loadApiKey() -> String? {
        if CommandLine.arguments.contains("--validate-ui") {
            return "AIzaSy_MOCK_GEMINI_API_KEY_FOR_TESTS"
        }
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: serviceName,
            kSecAttrAccount as String: apiKeyAccount,
            kSecReturnData as String: true,
            kSecMatchLimit as String: kSecMatchLimitOne
        ]

        var item: CFTypeRef?
        let status = SecItemCopyMatching(query as CFDictionary, &item)
        if status == errSecSuccess, let data = item as? Data, let key = String(data: data, encoding: .utf8) {
            return key
        }

        // Migrate from legacy service if available
        let legacyQuery: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: legacyServiceName,
            kSecAttrAccount as String: apiKeyAccount,
            kSecReturnData as String: true,
            kSecMatchLimit as String: kSecMatchLimitOne
        ]
        var legacyItem: CFTypeRef?
        if SecItemCopyMatching(legacyQuery as CFDictionary, &legacyItem) == errSecSuccess,
           let legacyData = legacyItem as? Data,
           let legacyKey = String(data: legacyData, encoding: .utf8),
           !legacyKey.isEmpty {
            saveApiKey(legacyKey)
            SecItemDelete(legacyQuery as CFDictionary)
            return legacyKey
        }

        return nil
    }

    public static func deleteApiKey() {
        if CommandLine.arguments.contains("--validate-ui") { return }
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: serviceName,
            kSecAttrAccount as String: apiKeyAccount
        ]
        SecItemDelete(query as CFDictionary)

        let legacyQuery: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: legacyServiceName,
            kSecAttrAccount as String: apiKeyAccount
        ]
        SecItemDelete(legacyQuery as CFDictionary)
    }
}
