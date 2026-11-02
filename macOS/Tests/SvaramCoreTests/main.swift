// macOS/Tests/SvaramCoreTests/main.swift
// Real unit tests exercising production SvaramCore library target

import Foundation
import SvaramCore

print("Running Suite: SvaramCore Tests (MAC-01)")

// 1. History Retention Rules
do {
    let now = Date()
    let thirtyMinutesAgo = now.addingTimeInterval(-1800)
    let twoHoursAgo = now.addingTimeInterval(-7200)
    let threeDaysAgo = now.addingTimeInterval(-3 * 24 * 3600)
    let fourteenDaysAgo = now.addingTimeInterval(-14 * 24 * 3600)
    let fortyFiveDaysAgo = now.addingTimeInterval(-45 * 24 * 3600)

    assert(HistoryRetentionOption.oneHour.shouldRetain(recordTimestamp: thirtyMinutesAgo, now: now))
    assert(!HistoryRetentionOption.oneHour.shouldRetain(recordTimestamp: twoHoursAgo, now: now))

    assert(HistoryRetentionOption.twentyFourHours.shouldRetain(recordTimestamp: twoHoursAgo, now: now))
    assert(!HistoryRetentionOption.twentyFourHours.shouldRetain(recordTimestamp: threeDaysAgo, now: now))

    assert(HistoryRetentionOption.sevenDays.shouldRetain(recordTimestamp: threeDaysAgo, now: now))
    assert(!HistoryRetentionOption.sevenDays.shouldRetain(recordTimestamp: fourteenDaysAgo, now: now))

    assert(HistoryRetentionOption.thirtyDays.shouldRetain(recordTimestamp: fourteenDaysAgo, now: now))
    assert(!HistoryRetentionOption.thirtyDays.shouldRetain(recordTimestamp: fortyFiveDaysAgo, now: now))

    print("  ✔ History retention options evaluate timestamps accurately")
}

// 2. Words Per Minute (WPM) & Word Count
do {
    assert(calculateWordsPerMinute(wordCount: 150, durationSeconds: 60.0) == 150)
    assert(calculateWordsPerMinute(wordCount: 75, durationSeconds: 30.0) == 150)
    assert(calculateWordsPerMinute(wordCount: 40, durationSeconds: 15.0) == 160)
    assert(calculateWordsPerMinute(wordCount: 60, durationSeconds: 12.0) == 300)
    assert(calculateWordsPerMinute(wordCount: 0, durationSeconds: 30.0) == 0)
    assert(calculateWordsPerMinute(wordCount: 10, durationSeconds: 0.5) == 0)

    let record = DictationRecord(
        durationSeconds: 12.0,
        activeMode: .smartContextual,
        targetAppName: "Antigravity",
        originalTranscript: "One two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty",
        structuredOutput: "One two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty",
        latencyMs: 850
    )
    assert(record.wordCount == 20)
    assert(record.wordsPerMinute == 100)

    print("  ✔ Words Per Minute and word count metrics validated")
}

// 3. Server /config Mode Metadata Decoding
do {
    let json = """
    {
        "modes": [
            {
                "id": "smart_contextual",
                "title": "Smart Contextual",
                "shortLabel": "Smart",
                "iconName": "sparkles",
                "summary": "Context-aware polishing",
                "presets": [
                    {
                        "id": "smart_auto",
                        "title": "Smart Auto-Adapt",
                        "badge": "Contextual",
                        "subtitle": "Adapts to app",
                        "previewExample": "Clean Question"
                    }
                ]
            },
            {
                "id": "polish",
                "title": "Polish",
                "shortLabel": "Polish",
                "iconName": "wand.and.stars",
                "summary": "Gentle cleanup",
                "presets": []
            }
        ],
        "pricing": {
            "secondsPerRupee": 60,
            "effectiveRate": "₹1 per minute",
            "pricePromise": "No price increases before 2028"
        },
        "clientVersions": {
            "macOS": "1.0.0",
            "Android": "1.0.0"
        }
    }
    """.data(using: .utf8)!

    let decoder = JSONDecoder()
    let config = try decoder.decode(AppConfigResponse.self, from: json)

    assert(config.modes.count == 2)
    assert(config.modes[0].id == .smartContextual)
    assert(config.modes[0].presets.count == 1)
    assert(config.modes[0].presets[0].id == "smart_auto")
    assert(config.modes[1].id == .polish)
    assert(config.pricing.secondsPerRupee == 60)
    assert(config.clientVersions["macOS"] == "1.0.0")

    print("  ✔ AppConfigResponse decodes server config JSON accurately")
}

// 4. Consumer Error Catalog Mapping
do {
    let err = SvaramErrorCode.insufficientBalance
    assert(err.title == "Out of minutes")
    assert(err.body == "Your dictation is saved. Add minutes from ₹10.")
    assert(!err.isRetryable)

    let retryableErr = SvaramErrorCode.noSpeechDetected
    assert(retryableErr.title == "Didn't catch that")
    assert(retryableErr.isRetryable)

    print("  ✔ Consumer error mapping strips vendor names and defines retryability")
}

// 5. Wallet Response Payload Decoding (MAC-06)
do {
    let walletJson = """
    {
        "trial_seconds": 3600,
        "trial_expires_at": "2026-12-02T00:00:00.000Z",
        "paid_seconds": 6000,
        "total_seconds": 9600,
        "is_low_balance": false,
        "display": {
            "trial_minutes": 60,
            "paid_minutes": 100,
            "total_minutes": 160,
            "paid_rupees": 100.0
        },
        "status": "active"
    }
    """.data(using: .utf8)!

    let payload = try JSONDecoder().decode(WalletResponsePayload.self, from: walletJson)
    assert(payload.trial_seconds == 3600)
    assert(payload.paid_seconds == 6000)
    assert(payload.total_seconds == 9600)
    assert(payload.is_low_balance == false)
    assert(payload.display?.total_minutes == 160)
    assert(payload.display?.paid_rupees == 100.0)

    print("  ✔ WalletResponsePayload decodes API v1 wallet response accurately")
}

// 6. History Encryption Roundtrip & Ciphertext Verification (MAC-10, SEC-18)
do {
    let sampleRecord = DictationRecord(
        durationSeconds: 45.0,
        activeMode: .smartContextual,
        targetAppName: "Xcode",
        originalTranscript: "Secret user speech transcript that must never be in plaintext",
        structuredOutput: "Secret user speech transcript that must never be in plaintext.",
        latencyMs: 720
    )
    let records = [sampleRecord]
    let plaintextData = try JSONEncoder().encode(records)
    assert(plaintextData.first == 0x5B, "Plaintext JSON starts with '['")

    let encryptedData = try HistoryEncryption.encrypt(data: plaintextData)
    assert(encryptedData != plaintextData, "Encrypted data must not match plaintext")
    assert((try? JSONDecoder().decode([DictationRecord].self, from: encryptedData)) == nil, "Encrypted data must NOT decode as valid JSON directly")
    let plaintextString = String(data: encryptedData, encoding: .utf8) ?? ""
    assert(!plaintextString.contains("Secret user speech"), "Ciphertext must not leak words in plaintext")

    let decryptedData = try HistoryEncryption.decrypt(data: encryptedData)
    let decodedRecords = try JSONDecoder().decode([DictationRecord].self, from: decryptedData)
    assert(decodedRecords.count == 1)
    assert(decodedRecords[0].id == sampleRecord.id)
    assert(decodedRecords[0].originalTranscript == sampleRecord.originalTranscript)

    print("  ✔ HistoryEncryption AES-GCM encryption & decryption roundtrip verified (SEC-18)")
}

print("\nAll SvaramCore tests passed successfully!")
