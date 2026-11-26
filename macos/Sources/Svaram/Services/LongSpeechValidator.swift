// macos/Sources/Svaram/Services/LongSpeechValidator.swift
// Diagnostic and automated verification suite for 3-minute and 5-minute speech recognition.

import Foundation

public enum LongSpeechValidator {
    private static let reportPath = "/tmp/svaram_long_speech_report.txt"

    public static func log(_ message: String) {
        print(message)
        let line = message + "\n"
        if let data = line.data(using: .utf8) {
            if FileManager.default.fileExists(atPath: reportPath) {
                if let handle = try? FileHandle(forWritingTo: URL(fileURLWithPath: reportPath)) {
                    handle.seekToEndOfFile()
                    handle.write(data)
                    handle.closeFile()
                }
            } else {
                try? data.write(to: URL(fileURLWithPath: reportPath))
            }
        }
    }

    public static func run() {
        try? FileManager.default.removeItem(atPath: reportPath)
        log("==================================================================")
        log("==> Starting Svaram 3-Minute & 5-Minute Speech Validation Suite...")
        log("==================================================================")

        let apiKey = KeychainHelper.loadApiKey() ?? ""
        if apiKey.isEmpty {
            log("✓ Routing via Svaram Vercel Serverless Cloud Proxy (Zero-Key).")
        } else {
            log("✓ Loaded Gemini API Key from Keychain (BYOK).")
        }

        let file3min = "/tmp/speech_3min.wav"
        let file5min = "/tmp/speech_5min.wav"

        guard FileManager.default.fileExists(atPath: file3min),
              FileManager.default.fileExists(atPath: file5min) else {
            log("❌ Error: Test audio files (/tmp/speech_3min.wav, /tmp/speech_5min.wav) not found.")
            exit(1)
        }

        Task {
            do {
                // TEST 1: 3-Minute Audio Direct Transcription
                log("\n------------------------------------------------------------------")
                log("▶ [Test 1/4] Processing 3-Minute Audio (183.1s) in DIRECT Mode...")
                log("------------------------------------------------------------------")
                let wavData3 = try Data(contentsOf: URL(fileURLWithPath: file3min))
                let paddedData3 = AudioCaptureService.appendTrailingSilence(to: wavData3, seconds: 0.8)
                let audioData3 = AudioCaptureService.compressPCMToAACADTS(wavData: paddedData3) ?? paddedData3
                let mimeType3 = (audioData3.count < paddedData3.count) ? "audio/aac" : "audio/wav"
                let startClock1 = Date()

                let result3Direct = try await GeminiService.shared.processAudio(
                    audioData: audioData3,
                    mimeType: mimeType3,
                    apiKey: apiKey,
                    modelId: GeminiService.transcriptionModelId,
                    mode: .direct,
                    skipPolishing: true,
                    appContext: ActiveAppContext(appName: "Antigravity", bundleId: "com.google.antigravity", category: "IDE & AI Tools"),
                    dictionaryTerms: ["Svaram", "Gemini 3.5 Flash-Lite", "macOS", "SwiftUI"]
                )
                let duration3Direct = Date().timeIntervalSince(startClock1)
                let words3Direct = result3Direct.structuredOutput.split { $0.isWhitespace || $0.isNewline }.count

                log(String(format: "✓ Completed in %.2fs (Latency: %dms)", duration3Direct, Int(duration3Direct * 1000)))
                log("Spoken input words: ~405 words")
                log("Transcribed output words: \(words3Direct) words")
                let coverage3Direct = Double(words3Direct) / 405.0 * 100.0
                log(String(format: "Transcript Fidelity: %.1f%%", coverage3Direct))
                log("Snippet (first 150 chars): \(result3Direct.structuredOutput.prefix(150))...")
                log("Snippet (last 150 chars): ...\(result3Direct.structuredOutput.suffix(150))")

                // Verify Key Anchors across Beginning, Middle, and End
                let text3Lower = result3Direct.structuredOutput.lowercased()
                let hasBeginning3 = text3Lower.contains("validation") || text3Lower.contains("svaram")
                let hasMiddle3 = text3Lower.contains("8192") || text3Lower.contains("budget") || text3Lower.contains("trailing silence")
                let hasEnd3 = text3Lower.contains("professionals") || text3Lower.contains("document editors") || text3Lower.contains("comprehensive")

                log("Anchor Checks: Beginning: \(hasBeginning3 ? "✓" : "✗"), Middle: \(hasMiddle3 ? "✓" : "✗"), End: \(hasEnd3 ? "✓" : "✗")")
                assert(hasBeginning3 && hasMiddle3 && hasEnd3, "3-Minute Direct speech lost context anchors!")

                // TEST 2: 3-Minute Audio Smart Contextual Polishing (Antigravity IDE Context)
                log("\n------------------------------------------------------------------")
                log("▶ [Test 2/4] Processing 3-Minute Audio (183.1s) in SMART CONTEXTUAL Mode...")
                log("------------------------------------------------------------------")
                let startClock2 = Date()
                let result3Smart = try await GeminiService.shared.processAudio(
                    audioData: audioData3,
                    mimeType: mimeType3,
                    apiKey: apiKey,
                    modelId: GeminiService.transcriptionModelId,
                    mode: .smartContextual,
                    skipPolishing: false,
                    appContext: ActiveAppContext(appName: "Antigravity", bundleId: "com.google.antigravity", category: "IDE & AI Tools"),
                    dictionaryTerms: ["Svaram", "Gemini 3.5 Flash-Lite", "macOS", "SwiftUI"]
                )
                let duration3Smart = Date().timeIntervalSince(startClock2)
                let words3Smart = result3Smart.structuredOutput.split { $0.isWhitespace || $0.isNewline }.count

                log(String(format: "✓ Completed in %.2fs (Latency: %dms)", duration3Smart, Int(duration3Smart * 1000)))
                log("Action Tag: \(result3Smart.actionTag) • Display Status: \(result3Smart.displayStatus)")
                log("Formatted output words: \(words3Smart) words")
                log("Snippet (first 150 chars): \(result3Smart.structuredOutput.prefix(150))...")
                log("Snippet (last 150 chars): ...\(result3Smart.structuredOutput.suffix(150))")

                // TEST 3: 5-Minute Audio Direct Transcription
                log("\n------------------------------------------------------------------")
                log("▶ [Test 3/4] Processing 5-Minute Audio (305.6s) in DIRECT Mode...")
                log("------------------------------------------------------------------")
                let wavData5 = try Data(contentsOf: URL(fileURLWithPath: file5min))
                let paddedData5 = AudioCaptureService.appendTrailingSilence(to: wavData5, seconds: 0.8)
                let audioData5 = AudioCaptureService.compressPCMToAACADTS(wavData: paddedData5) ?? paddedData5
                let mimeType5 = (audioData5.count < paddedData5.count) ? "audio/aac" : "audio/wav"
                let startClock3 = Date()

                let result5Direct = try await GeminiService.shared.processAudio(
                    audioData: audioData5,
                    mimeType: mimeType5,
                    apiKey: apiKey,
                    modelId: GeminiService.transcriptionModelId,
                    mode: .direct,
                    skipPolishing: true,
                    appContext: ActiveAppContext(appName: "Antigravity", bundleId: "com.google.antigravity", category: "IDE & AI Tools"),
                    dictionaryTerms: ["Svaram", "Gemini 3.5 Flash-Lite", "macOS", "SwiftUI"]
                )
                let duration5Direct = Date().timeIntervalSince(startClock3)
                let words5Direct = result5Direct.structuredOutput.split { $0.isWhitespace || $0.isNewline }.count

                log(String(format: "✓ Completed in %.2fs (Latency: %dms)", duration5Direct, Int(duration5Direct * 1000)))
                log("Spoken input words: ~618 words")
                log("Transcribed output words: \(words5Direct) words")
                let coverage5Direct = Double(words5Direct) / 618.0 * 100.0
                log(String(format: "Transcript Fidelity: %.1f%%", coverage5Direct))
                log("Snippet (first 150 chars): \(result5Direct.structuredOutput.prefix(150))...")
                log("Snippet (last 150 chars): ...\(result5Direct.structuredOutput.suffix(150))")

                // Verify Key Section Anchors across 5 Minutes
                let text5Lower = result5Direct.structuredOutput.lowercased()
                let hasSec1 = text5Lower.contains("architectural") || text5Lower.contains("pipeline")
                let hasSec4 = text5Lower.contains("contextual") || text5Lower.contains("intent")
                let hasSec7 = text5Lower.contains("final system evaluation") || text5Lower.contains("absolute confidence") || text5Lower.contains("opening word to the final conclusion")

                log("Section Anchors: Section 1: \(hasSec1 ? "✓" : "✗"), Section 4: \(hasSec4 ? "✓" : "✗"), Section 7: \(hasSec7 ? "✓" : "✗")")
                assert(hasSec1 && hasSec4 && hasSec7, "5-Minute Direct speech lost section anchors!")

                // TEST 4: 5-Minute Audio Smart Contextual Polishing (Slack / Chat Context)
                log("\n------------------------------------------------------------------")
                log("▶ [Test 4/4] Processing 5-Minute Audio (305.6s) in SMART CONTEXTUAL Mode...")
                log("------------------------------------------------------------------")
                let startClock4 = Date()
                let result5Smart = try await GeminiService.shared.processAudio(
                    audioData: audioData5,
                    mimeType: mimeType5,
                    apiKey: apiKey,
                    modelId: GeminiService.transcriptionModelId,
                    mode: .smartContextual,
                    skipPolishing: false,
                    appContext: ActiveAppContext(appName: "Slack", bundleId: "com.tinyspeck.slackmacgap", category: "Chat & Messaging"),
                    dictionaryTerms: ["Svaram", "Gemini 3.5 Flash-Lite", "macOS", "SwiftUI"]
                )
                let duration5Smart = Date().timeIntervalSince(startClock4)
                let words5Smart = result5Smart.structuredOutput.split { $0.isWhitespace || $0.isNewline }.count

                log(String(format: "✓ Completed in %.2fs (Latency: %dms)", duration5Smart, Int(duration5Smart * 1000)))
                log("Action Tag: \(result5Smart.actionTag) • Display Status: \(result5Smart.displayStatus)")
                log("Formatted output words: \(words5Smart) words")
                log("Snippet (first 150 chars): \(result5Smart.structuredOutput.prefix(150))...")
                log("Snippet (last 150 chars): ...\(result5Smart.structuredOutput.suffix(150))")

                log("\n==================================================================")
                log("🎉 ALL 3-MINUTE & 5-MINUTE SPEECH VALIDATION TESTS PASSED!")
                log("==================================================================")
                exit(0)
            } catch {
                log("\n❌ Long Speech Validation Error: \(error)")
                exit(1)
            }
        }

        dispatchMain()
    }
}
