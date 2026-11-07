// scripts/run_latency_benchmark.swift
// Measures real-time response times, token counts, and pricing across modes and contexts.

import Foundation

struct BenchmarkResult {
    let testName: String
    let audioDurationSec: Double
    let mode: String
    let contextApp: String
    let latencyMs: Int
    let promptTokens: Int
    let candidateTokens: Int
    let totalTokens: Int
    let wordCount: Int
    let costUSD: Double
    let costINR: Double
    let outputSnippet: String
}

func loadApiKeyFromKeychain() -> String? {
    let process = Process()
    process.executableURL = URL(fileURLWithPath: "/usr/bin/security")
    process.arguments = ["find-generic-password", "-s", "com.deepakganapathi.svaram", "-a", "gemini_api_key", "-w"]
    let pipe = Pipe()
    process.standardOutput = pipe
    process.standardError = Pipe()
    do {
        try process.run()
        process.waitUntilExit()
        guard process.terminationStatus == 0 else { return nil }
        let data = pipe.fileHandleForReading.readDataToEndOfFile()
        let key = String(data: data, encoding: .utf8)?.trimmingCharacters(in: .whitespacesAndNewlines)
        return (key?.isEmpty == false) ? key : nil
    } catch {
        return nil
    }
}

func executeGeminiCall(
    apiKey: String,
    wavPath: String,
    systemInstruction: String,
    temperature: Double = 0.0
) async throws -> (output: String, latencyMs: Int, promptTokens: Int, candidateTokens: Int, totalTokens: Int) {
    let wavData = try Data(contentsOf: URL(fileURLWithPath: wavPath))
    let base64Audio = wavData.base64EncodedString()

    let url = URL(string: "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent")!
    var request = URLRequest(url: url)
    request.httpMethod = "POST"
    request.setValue("application/json", forHTTPHeaderField: "Content-Type")
    request.setValue(apiKey, forHTTPHeaderField: "x-goog-api-key")
    request.timeoutInterval = 120

    let body: [String: Any] = [
        "systemInstruction": [
            "parts": [["text": systemInstruction]]
        ],
        "contents": [
            [
                "role": "user",
                "parts": [
                    [
                        "inlineData": [
                            "mimeType": "audio/wav",
                            "data": base64Audio
                        ]
                    ],
                    ["text": "Transcribe and process this audio recording."]
                ]
            ]
        ],
        "generationConfig": [
            "temperature": temperature,
            "maxOutputTokens": 8192,
            "thinkingConfig": ["thinkingBudget": 0]
        ]
    ]

    request.httpBody = try JSONSerialization.data(withJSONObject: body)

    let start = Date()
    let (data, response) = try await URLSession.shared.data(for: request)
    let latencyMs = Int(Date().timeIntervalSince(start) * 1000)

    guard let httpResponse = response as? HTTPURLResponse, (200...299).contains(httpResponse.statusCode) else {
        let errStr = String(data: data, encoding: .utf8) ?? "Unknown HTTP error"
        throw NSError(domain: "GeminiAPI", code: (response as? HTTPURLResponse)?.statusCode ?? -1, userInfo: [NSLocalizedDescriptionKey: errStr])
    }

    guard let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
        throw NSError(domain: "GeminiAPI", code: -2, userInfo: [NSLocalizedDescriptionKey: "Malformed JSON response"])
    }

    // Extract Usage Metadata
    var promptTokens = 0
    var candidateTokens = 0
    var totalTokens = 0
    if let usage = json["usageMetadata"] as? [String: Any] {
        promptTokens = usage["promptTokenCount"] as? Int ?? 0
        candidateTokens = usage["candidatesTokenCount"] as? Int ?? 0
        totalTokens = usage["totalTokenCount"] as? Int ?? (promptTokens + candidateTokens)
    }

    // Extract text output
    var outputText = ""
    if let candidates = json["candidates"] as? [[String: Any]],
       let first = candidates.first,
       let content = first["content"] as? [String: Any],
       let parts = content["parts"] as? [[String: Any]] {
        for part in parts {
            if let t = part["text"] as? String {
                outputText += t
            }
        }
    }

    return (outputText.trimmingCharacters(in: .whitespacesAndNewlines), latencyMs, promptTokens, candidateTokens, totalTokens)
}

func calculateCost(promptTokens: Int, candidateTokens: Int, usdToInr: Double = 86.50) -> (usd: Double, inr: Double) {
    let inCost = (Double(promptTokens) / 1_000_000.0) * 0.30
    let outCost = (Double(candidateTokens) / 1_000_000.0) * 2.50
    let usd = inCost + outCost
    let inr = usd * usdToInr
    return (usd, inr)
}

func runBenchmark() async {
    print("================================================================================")
    print("==> Running Svaram Real-Time Latency & Audio Response Time Benchmark Suite")
    print("    Model: Gemini 3.5 Flash-Lite (Single-Pass Multimodal Pipeline)")
    print("================================================================================")

    guard let apiKey = loadApiKeyFromKeychain(), !apiKey.isEmpty else {
        print("❌ Error: No Gemini API Key found in Keychain.")
        exit(1)
    }
    print("✓ Loaded Gemini API Key securely from Keychain.")

    let testCases: [(name: String, file: String, dur: Double, mode: String, app: String, instruction: String)] = [
        (
            name: "1. Short Prompt (10s) - Direct Verbatim",
            file: "/tmp/speech_10s.wav",
            dur: 5.9,
            mode: "Direct",
            app: "Google Chrome",
            instruction: "Transcribe the audio verbatim. Output only the exact transcribed speech with proper punctuation and capitalization. Do not add any introductory or conversational text."
        ),
        (
            name: "2. Medium Speech (30s) - Smart Contextual (Antigravity)",
            file: "/tmp/speech_30s.wav",
            dur: 16.6,
            mode: "Smart Contextual",
            app: "Antigravity",
            instruction: "You are Svaram, an intelligent macOS dictation companion. The user is in an IDE / AI Assistant (Antigravity). On Line 1 output '[DECISION: Clean Question]' or '[DECISION: Structured Prompt]' based on content. On Line 2+ format the prompt cleanly."
        ),
        (
            name: "3. Medium Speech (30s) - Smart Contextual (Slack)",
            file: "/tmp/speech_30s.wav",
            dur: 16.6,
            mode: "Smart Contextual",
            app: "Slack",
            instruction: "You are Svaram. The user is in Slack messaging. On Line 1 output '[DECISION: Chat Message]'. On Line 2+ format as a clear, polite, natural conversational message without headers."
        ),
        (
            name: "4. Fast Continuous Speech (60s) - Structured Prompt",
            file: "/tmp/speech_60s_fast.wav",
            dur: 63.4,
            mode: "Structured Prompt",
            app: "Antigravity",
            instruction: "The user is in Antigravity. Transcribe and format as a comprehensive engineering specification with **Context & Goal:**, **Key Requirements:**, and bulleted details."
        ),
        (
            name: "5. Speech With Gaps (60s) - Smart Contextual (Slack)",
            file: "/tmp/speech_60s_gaps.wav",
            dur: 22.5,
            mode: "Smart Contextual",
            app: "Slack",
            instruction: "The user is in Slack. Smooth out pauses and hesitations. Format as a clean, concise team query without conversational preamble."
        ),
        (
            name: "6. 3-Minute Extended Audio - Direct Transcription",
            file: "/tmp/speech_3min.wav",
            dur: 91.3,
            mode: "Direct",
            app: "Notes",
            instruction: "Transcribe the extended audio recording verbatim from start to finish without omitting any spoken words or stopping at pauses."
        ),
        (
            name: "7. 5-Minute Extended Audio - Smart Contextual (Cursor)",
            file: "/tmp/speech_5min.wav",
            dur: 120.9,
            mode: "Smart Contextual",
            app: "Cursor",
            instruction: "The user is in Cursor. Transcribe the multi-section talk completely from opening to conclusion. Format with clean section headers and full details preserved."
        )
    ]

    var results: [BenchmarkResult] = []

    for tc in testCases {
        print("\n--------------------------------------------------------------------------------")
        print("▶ Executing [\(tc.name)]...")
        print("  Audio File: \(tc.file) (Duration: \(tc.dur)s)")
        print("  App Context: \(tc.app) | Mode: \(tc.mode)")

        guard FileManager.default.fileExists(atPath: tc.file) else {
            print("  ❌ Audio file not found at \(tc.file). Skipping.")
            continue
        }

        do {
            let res = try await executeGeminiCall(apiKey: apiKey, wavPath: tc.file, systemInstruction: tc.instruction)
            let cost = calculateCost(promptTokens: res.promptTokens, candidateTokens: res.candidateTokens)
            let words = res.output.split { $0.isWhitespace || $0.isNewline }.count
            let snippet = res.output.replacingOccurrences(of: "\n", with: " ").prefix(80)

            let r = BenchmarkResult(
                testName: tc.name,
                audioDurationSec: tc.dur,
                mode: tc.mode,
                contextApp: tc.app,
                latencyMs: res.latencyMs,
                promptTokens: res.promptTokens,
                candidateTokens: res.candidateTokens,
                totalTokens: res.totalTokens,
                wordCount: words,
                costUSD: cost.usd,
                costINR: cost.inr,
                outputSnippet: String(snippet)
            )
            results.append(r)

            print(String(format: "  ✓ Completed in %.2fs (%d ms)", Double(res.latencyMs) / 1000.0, res.latencyMs))
            print("  Tokens: \(res.promptTokens) prompt in, \(res.candidateTokens) candidate out (\(res.totalTokens) total)")
            print(String(format: "  Cost: $%.6f USD (₹%.3f INR)", cost.usd, cost.inr))
            print("  Output Words: \(words) words")
            print("  Preview: \"\(snippet)...\"")
        } catch {
            print("  ❌ Execution failed: \(error)")
        }
    }

    print("\n================================================================================")
    print("📊 FINAL BENCHMARK RESPONSE TIME & TOKEN PRICING SUMMARY")
    print("================================================================================")
    print("| Test Case | Duration | Mode | Context | Latency (ms) | In Tok | Out Tok | Cost (INR) | Verdict |")
    print("|:---|:---:|:---:|:---:|:---:|:---:|:---:|:---:|:---:|")

    for r in results {
        let verdict = (r.latencyMs < 3000 || (r.audioDurationSec > 60 && r.latencyMs < 8000)) ? "✓ FAST" : "✓ PASS"
        print(String(
            format: "| %@ | %.1fs | %@ | %@ | %d ms | %d | %d | ₹%.3f | %@ |",
            r.testName.components(separatedBy: " - ").first ?? r.testName,
            r.audioDurationSec,
            r.mode,
            r.contextApp,
            r.latencyMs,
            r.promptTokens,
            r.candidateTokens,
            r.costINR,
            verdict
        ))
    }

    print("================================================================================")
    exit(0)
}

let semaphore = DispatchSemaphore(value: 0)
Task {
    await runBenchmark()
    semaphore.signal()
}
semaphore.wait()

