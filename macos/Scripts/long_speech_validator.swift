// macos/Scripts/long_speech_validator.swift
// Standalone diagnostic and automated verification runner for 3-minute and 5-minute speech recognition.

import Foundation
import SvaramCore

enum LongSpeechValidatorScript {
    private static let reportPath = "/tmp/svaram_long_speech_report.txt"

    static func log(_ message: String) {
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

    static func run() {
        try? FileManager.default.removeItem(atPath: reportPath)
        log("==================================================================")
        log("==> Starting Svaram 3-Minute & 5-Minute Speech Validation Suite...")
        log("==================================================================")

        let apiKey = (ProcessInfo.processInfo.environment["GEMINI_API_KEY"] ?? "")
            .trimmingCharacters(in: .whitespacesAndNewlines)
        guard !apiKey.isEmpty else {
            log("❌ Error: GEMINI_API_KEY is not set. Export GEMINI_API_KEY=<your-key> and run again.")
            exit(1)
        }
        log("✓ Loaded Gemini API key from GEMINI_API_KEY.")

        let file3min = "/tmp/speech_3min.wav"
        let file5min = "/tmp/speech_5min.wav"

        guard FileManager.default.fileExists(atPath: file3min),
              FileManager.default.fileExists(atPath: file5min) else {
            log("❌ Error: Test audio files (/tmp/speech_3min.wav, /tmp/speech_5min.wav) not found.")
            exit(1)
        }

        Task {
            do {
                log("\n------------------------------------------------------------------")
                log("▶ [Test 1/4] Processing 3-Minute Audio (183.1s) in DIRECT Mode...")
                log("------------------------------------------------------------------")
                let wavData3 = try Data(contentsOf: URL(fileURLWithPath: file3min))
                let paddedData3 = AudioCodec.appendTrailingSilence(to: wavData3, seconds: 0.8)
                let audioData3 = AudioCodec.compressPCMToAACADTS(wavData: paddedData3) ?? paddedData3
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
                log("Transcribed output words: \(words3Direct) words")

                let text3Lower = result3Direct.structuredOutput.lowercased()
                let hasBeginning3 = text3Lower.contains("validation") || text3Lower.contains("svaram")
                let hasMiddle3 = text3Lower.contains("8192") || text3Lower.contains("budget") || text3Lower.contains("trailing silence")
                let hasEnd3 = text3Lower.contains("professionals") || text3Lower.contains("document editors") || text3Lower.contains("comprehensive")
                assert(hasBeginning3 && hasMiddle3 && hasEnd3, "3-Minute Direct speech lost context anchors!")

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
                log(String(format: "✓ Completed in %.2fs (Latency: %dms) [%@]", duration3Smart, Int(duration3Smart * 1000), result3Smart.actionTag))

                log("\n------------------------------------------------------------------")
                log("▶ [Test 3/4] Processing 5-Minute Audio (305.6s) in DIRECT Mode...")
                log("------------------------------------------------------------------")
                let wavData5 = try Data(contentsOf: URL(fileURLWithPath: file5min))
                let paddedData5 = AudioCodec.appendTrailingSilence(to: wavData5, seconds: 0.8)
                let audioData5 = AudioCodec.compressPCMToAACADTS(wavData: paddedData5) ?? paddedData5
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
                log(String(format: "✓ Completed in %.2fs (Latency: %dms)", duration5Direct, Int(duration5Direct * 1000)))

                let text5Lower = result5Direct.structuredOutput.lowercased()
                let hasSec1 = text5Lower.contains("architectural") || text5Lower.contains("pipeline")
                let hasSec4 = text5Lower.contains("contextual") || text5Lower.contains("intent")
                let hasSec7 = text5Lower.contains("final system evaluation") || text5Lower.contains("absolute confidence") || text5Lower.contains("opening word to the final conclusion")
                assert(hasSec1 && hasSec4 && hasSec7, "5-Minute Direct speech lost section anchors!")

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
                log(String(format: "✓ Completed in %.2fs (Latency: %dms) [%@]", duration5Smart, Int(duration5Smart * 1000), result5Smart.actionTag))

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

LongSpeechValidatorScript.run()
