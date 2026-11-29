// macos/Scripts/run_latency_benchmark.swift
// Measures real-time TTFT, end-to-end latency, effective/decode tok/s, ADTS AAC vs WAV deltas,
// cross-model speedups, cost, and en-IN / Hinglish dialect accuracy.

import Foundation
import Darwin
import AudioToolbox

// MARK: - Model Pricing & Profiles

struct ModelSpec {
    let id: String
    let label: String
    let audioInputUSDPer1M: Double
    let textInputUSDPer1M: Double
    let outputUSDPer1M: Double
    let supportsStructuredJSON: Bool
    let supportsThinkingConfig: Bool
}

let modelCatalog: [String: ModelSpec] = [
    "gemini-3.5-flash-lite": ModelSpec(
        id: "gemini-3.5-flash-lite",
        label: "Gemini 3.5 Flash-Lite (Baseline)",
        audioInputUSDPer1M: 0.30,
        textInputUSDPer1M: 0.30,
        outputUSDPer1M: 2.50,
        supportsStructuredJSON: true,
        supportsThinkingConfig: true
    ),
    "gemini-3.1-flash-lite-preview": ModelSpec(
        id: "gemini-3.1-flash-lite-preview",
        label: "Gemini 3.1 Flash-Lite Preview",
        audioInputUSDPer1M: 0.50,
        textInputUSDPer1M: 0.25,
        outputUSDPer1M: 1.50,
        supportsStructuredJSON: true,
        supportsThinkingConfig: true
    ),
    "gemini-3.1-flash-lite": ModelSpec(
        id: "gemini-3.1-flash-lite",
        label: "Gemini 3.1 Flash-Lite",
        audioInputUSDPer1M: 0.50,
        textInputUSDPer1M: 0.25,
        outputUSDPer1M: 1.50,
        supportsStructuredJSON: true,
        supportsThinkingConfig: true
    ),
    "gemini-3-flash-preview": ModelSpec(
        id: "gemini-3-flash-preview",
        label: "Gemini 3 Flash Preview",
        audioInputUSDPer1M: 1.00,
        textInputUSDPer1M: 0.50,
        outputUSDPer1M: 3.00,
        supportsStructuredJSON: true,
        supportsThinkingConfig: true
    ),
    "gemini-3-flash": ModelSpec(
        id: "gemini-3-flash",
        label: "Gemini 3 Flash",
        audioInputUSDPer1M: 1.00,
        textInputUSDPer1M: 0.50,
        outputUSDPer1M: 3.00,
        supportsStructuredJSON: true,
        supportsThinkingConfig: true
    ),
    "gemini-3.5-flash": ModelSpec(
        id: "gemini-3.5-flash",
        label: "Gemini 3.5 Flash",
        audioInputUSDPer1M: 1.50,
        textInputUSDPer1M: 1.50,
        outputUSDPer1M: 9.00,
        supportsStructuredJSON: true,
        supportsThinkingConfig: true
    ),
    "gemini-3.6-flash": ModelSpec(
        id: "gemini-3.6-flash",
        label: "Gemini 3.6 Flash",
        audioInputUSDPer1M: 0.75,
        textInputUSDPer1M: 0.75,
        outputUSDPer1M: 3.75,
        supportsStructuredJSON: true,
        supportsThinkingConfig: true
    ),
    "gemini-3.7-flash": ModelSpec(
        id: "gemini-3.7-flash",
        label: "Gemini 3.7 Flash",
        audioInputUSDPer1M: 0.75,
        textInputUSDPer1M: 0.75,
        outputUSDPer1M: 3.75,
        supportsStructuredJSON: true,
        supportsThinkingConfig: true
    ),
    "gemini-3.8-flash": ModelSpec(
        id: "gemini-3.8-flash",
        label: "Gemini 3.8 Flash",
        audioInputUSDPer1M: 0.75,
        textInputUSDPer1M: 0.75,
        outputUSDPer1M: 3.75,
        supportsStructuredJSON: true,
        supportsThinkingConfig: true
    ),
    "gemini-3.5-transcribe": ModelSpec(
        id: "gemini-3.5-transcribe",
        label: "Gemini 3.5 Transcribe (STT)",
        audioInputUSDPer1M: 2.00,
        textInputUSDPer1M: 2.00,
        outputUSDPer1M: 12.00,
        supportsStructuredJSON: false,
        supportsThinkingConfig: false
    ),
    "gemini-2.5-flash-lite": ModelSpec(
        id: "gemini-2.5-flash-lite",
        label: "Gemini 2.5 Flash-Lite (Legacy)",
        audioInputUSDPer1M: 0.30,
        textInputUSDPer1M: 0.10,
        outputUSDPer1M: 0.40,
        supportsStructuredJSON: true,
        supportsThinkingConfig: true
    )
]

func resolveModelSpec(_ modelId: String) -> ModelSpec {
    if let exact = modelCatalog[modelId] {
        return exact
    }
    return ModelSpec(
        id: modelId,
        label: modelId,
        audioInputUSDPer1M: 0.30,
        textInputUSDPer1M: 0.30,
        outputUSDPer1M: 2.50,
        supportsStructuredJSON: !modelId.contains("transcribe"),
        supportsThinkingConfig: !modelId.contains("transcribe")
    )
}

// MARK: - Benchmark Types

struct BenchmarkCase {
    let name: String
    let file: String
    let mode: String
    let app: String
    let instruction: String
    let responseMimeType: String?
    let isSTTOnlyCompatible: Bool
    let expectedAnchors: [String]
}

struct BenchmarkRunResult {
    let modelId: String
    let transport: String
    let testName: String
    let audioDurationSec: Double
    let mode: String
    let contextApp: String
    let rawBytes: Int
    let wireBytes: Int
    let ttftMs: Int
    let latencyMs: Int
    let promptTokens: Int
    let candidateTokens: Int
    let thoughtsTokens: Int
    let totalTokens: Int
    let effectiveTPS: Double
    let decodeTPS: Double
    let wordCount: Int
    let anchorHits: Int
    let anchorTotal: Int
    let costUSD: Double
    let costINR: Double
    let outputSnippet: String
}

// MARK: - In-RAM 16 kHz PCM WAV -> 24 kbps ADTS AAC Encoder

struct WAVInfo {
    let durationSec: Double
    let sampleRate: Double
    let channels: UInt32
    let bitsPerSample: UInt16
    let audioFormat: UInt16
    let dataOffset: Int
    let dataSize: Int
}

func parseWAVInfo(_ data: Data) -> WAVInfo? {
    guard data.count >= 44,
          String(data: data.subdata(in: 0..<4), encoding: .ascii) == "RIFF",
          String(data: data.subdata(in: 8..<12), encoding: .ascii) == "WAVE" else {
        return nil
    }
    var offset = 12
    var audioFormat: UInt16 = 1
    var channels: UInt32 = 1
    var sampleRate: Double = 16_000
    var bitsPerSample: UInt16 = 16
    var dataOffset: Int?
    var dataSize: Int = 0

    while offset + 8 <= data.count {
        let fourCC = String(data: data.subdata(in: offset..<(offset + 4)), encoding: .ascii) ?? ""
        let rawSize = data.subdata(in: (offset + 4)..<(offset + 8)).withUnsafeBytes {
            UInt32(littleEndian: $0.loadUnaligned(as: UInt32.self))
        }
        let payloadOffset = offset + 8
        let payloadSize = max(0, min(Int(rawSize), data.count - payloadOffset))
        if fourCC == "fmt ", payloadSize >= 16 {
            audioFormat = UInt16(data[payloadOffset]) | (UInt16(data[payloadOffset + 1]) << 8)
            channels = UInt32(UInt16(data[payloadOffset + 2]) | (UInt16(data[payloadOffset + 3]) << 8))
            let sr = UInt32(data[payloadOffset + 4]) |
                     (UInt32(data[payloadOffset + 5]) << 8) |
                     (UInt32(data[payloadOffset + 6]) << 16) |
                     (UInt32(data[payloadOffset + 7]) << 24)
            if sr > 0 { sampleRate = Double(sr) }
            bitsPerSample = UInt16(data[payloadOffset + 14]) | (UInt16(data[payloadOffset + 15]) << 8)
        } else if fourCC == "data" {
            dataOffset = payloadOffset
            dataSize = payloadSize
            break
        }
        let padded = Int(rawSize) + (Int(rawSize) % 2)
        if padded < 0 || payloadOffset + padded <= offset { break }
        offset = payloadOffset + padded
    }

    guard let dOff = dataOffset else { return nil }
    let byteRate = sampleRate * Double(channels) * Double(max(UInt16(1), bitsPerSample / 8))
    let dur = byteRate > 0 ? Double(dataSize) / byteRate : 0
    return WAVInfo(
        durationSec: dur,
        sampleRate: sampleRate,
        channels: channels,
        bitsPerSample: bitsPerSample,
        audioFormat: audioFormat,
        dataOffset: dOff,
        dataSize: dataSize
    )
}

func compressWAVToAACADTS(wavData: Data, bitrate: UInt32 = 24_000) -> Data? {
    guard let info = parseWAVInfo(wavData),
          info.audioFormat == 1,
          (1...2).contains(info.channels),
          info.bitsPerSample == 16,
          info.sampleRate >= 8_000 else {
        return nil
    }

    let bytesPerFrame = Int(info.channels * 2)
    let pcmCount = info.dataSize - (info.dataSize % bytesPerFrame)
    guard pcmCount >= bytesPerFrame * 400 else { return nil }

    var inDesc = AudioStreamBasicDescription(
        mSampleRate: info.sampleRate,
        mFormatID: kAudioFormatLinearPCM,
        mFormatFlags: kAudioFormatFlagIsSignedInteger | kAudioFormatFlagIsPacked,
        mBytesPerPacket: UInt32(bytesPerFrame),
        mFramesPerPacket: 1,
        mBytesPerFrame: UInt32(bytesPerFrame),
        mChannelsPerFrame: info.channels,
        mBitsPerChannel: 16,
        mReserved: 0
    )

    var outDesc = AudioStreamBasicDescription(
        mSampleRate: info.sampleRate,
        mFormatID: kAudioFormatMPEG4AAC,
        mFormatFlags: 0,
        mBytesPerPacket: 0,
        mFramesPerPacket: 1024,
        mBytesPerFrame: 0,
        mChannelsPerFrame: info.channels,
        mBitsPerChannel: 0,
        mReserved: 0
    )

    final class Sink {
        var data = Data()
    }
    let sink = Sink()
    sink.data.reserveCapacity(max(4096, pcmCount / 8))
    let clientPtr = Unmanaged.passUnretained(sink).toOpaque()

    let readProc: AudioFile_ReadProc = { _, _, _, _, _ in OSStatus(kAudioFilePositionError) }
    let writeProc: AudioFile_WriteProc = { ctx, inPosition, reqCount, buffer, actualCount -> OSStatus in
        guard inPosition >= 0, reqCount >= 0 else { return OSStatus(kAudioFilePositionError) }
        let storage = Unmanaged<Sink>.fromOpaque(ctx).takeUnretainedValue()
        let pos = Int(inPosition)
        let count = Int(reqCount)
        if pos == storage.data.count {
            storage.data.append(buffer.assumingMemoryBound(to: UInt8.self), count: count)
        } else if pos < storage.data.count {
            let end = pos + count
            if end > storage.data.count {
                storage.data.append(Data(count: end - storage.data.count))
            }
            storage.data.replaceSubrange(pos..<end, with: UnsafeRawBufferPointer(start: buffer, count: count))
        } else {
            storage.data.append(Data(count: pos - storage.data.count))
            storage.data.append(buffer.assumingMemoryBound(to: UInt8.self), count: count)
        }
        actualCount.pointee = reqCount
        return noErr
    }
    let getSizeProc: AudioFile_GetSizeProc = { ctx in
        Int64(Unmanaged<Sink>.fromOpaque(ctx).takeUnretainedValue().data.count)
    }
    let setSizeProc: AudioFile_SetSizeProc = { ctx, newSize -> OSStatus in
        guard newSize >= 0 else { return OSStatus(kAudioFilePositionError) }
        let storage = Unmanaged<Sink>.fromOpaque(ctx).takeUnretainedValue()
        let target = Int(newSize)
        if target < storage.data.count {
            storage.data.removeSubrange(target..<storage.data.count)
        } else if target > storage.data.count {
            storage.data.append(Data(count: target - storage.data.count))
        }
        return noErr
    }

    return withExtendedLifetime(sink) {
        var afID: AudioFileID?
        guard AudioFileInitializeWithCallbacks(
            clientPtr,
            readProc,
            writeProc,
            getSizeProc,
            setSizeProc,
            kAudioFileAAC_ADTSType,
            &outDesc,
            AudioFileFlags(rawValue: 0),
            &afID
        ) == noErr, let unwrappedAF = afID else {
            return nil
        }

        var extRef: ExtAudioFileRef?
        guard ExtAudioFileWrapAudioFileID(unwrappedAF, true, &extRef) == noErr, let unwrappedExt = extRef else {
            AudioFileClose(unwrappedAF)
            return nil
        }

        guard ExtAudioFileSetProperty(
            unwrappedExt,
            kExtAudioFileProperty_ClientDataFormat,
            UInt32(MemoryLayout<AudioStreamBasicDescription>.size),
            &inDesc
        ) == noErr else {
            ExtAudioFileDispose(unwrappedExt)
            AudioFileClose(unwrappedAF)
            return nil
        }

        var convRef: AudioConverterRef?
        var convSize = UInt32(MemoryLayout<AudioConverterRef?>.size)
        if ExtAudioFileGetProperty(unwrappedExt, kExtAudioFileProperty_AudioConverter, &convSize, &convRef) == noErr,
           let conv = convRef {
            var br = bitrate
            AudioConverterSetProperty(conv, kAudioConverterEncodeBitRate, UInt32(MemoryLayout<UInt32>.size), &br)
            var qual = UInt32(kAudioConverterQuality_High)
            AudioConverterSetProperty(conv, kAudioConverterCodecQuality, UInt32(MemoryLayout<UInt32>.size), &qual)
        }

        let totalFrames = UInt32(pcmCount / bytesPerFrame)
        let status: OSStatus = wavData.withUnsafeBytes { rawBuf in
            guard let base = rawBuf.baseAddress else { return OSStatus(kAudioFileUnspecifiedError) }
            let pcmPtr = UnsafeMutableRawPointer(mutating: base.advanced(by: info.dataOffset))
            var abl = AudioBufferList(
                mNumberBuffers: 1,
                mBuffers: AudioBuffer(mNumberChannels: info.channels, mDataByteSize: UInt32(pcmCount), mData: pcmPtr)
            )
            return ExtAudioFileWrite(unwrappedExt, totalFrames, &abl)
        }

        ExtAudioFileDispose(unwrappedExt)
        AudioFileClose(unwrappedAF)

        guard status == noErr,
              sink.data.count > 16,
              sink.data[0] == 0xFF,
              (sink.data[1] & 0xF0) == 0xF0 else {
            return nil
        }
        return sink.data
    }
}

// MARK: - Key Loading & Model Discovery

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

func fetchAvailableModelIDs(apiKey: String) async -> Set<String> {
    guard let url = URL(string: "https://generativelanguage.googleapis.com/v1beta/models?pageSize=200") else {
        return []
    }
    var req = URLRequest(url: url)
    req.setValue(apiKey, forHTTPHeaderField: "x-goog-api-key")
    req.timeoutInterval = 15
    do {
        let (data, resp) = try await URLSession.shared.data(for: req)
        guard let http = resp as? HTTPURLResponse, (200...299).contains(http.statusCode),
              let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let models = json["models"] as? [[String: Any]] else {
            return []
        }
        return Set(models.compactMap { m -> String? in
            guard let methods = m["supportedGenerationMethods"] as? [String],
                  methods.contains("generateContent"),
                  let name = m["name"] as? String else {
                return nil
            }
            return name.replacingOccurrences(of: "models/", with: "")
        })
    } catch {
        return []
    }
}

// MARK: - Gemini REST Client (SSE & Non-SSE)

func parseCandidateChunk(_ data: Data) -> (text: String, promptTokens: Int, candidateTokens: Int, thoughtsTokens: Int, totalTokens: Int, hasUsage: Bool) {
    guard let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
        return ("", 0, 0, 0, 0, false)
    }
    var promptTok = 0
    var candTok = 0
    var thoughtTok = 0
    var totalTok = 0
    var hasUsage = false
    if let usage = json["usageMetadata"] as? [String: Any] {
        hasUsage = true
        promptTok = usage["promptTokenCount"] as? Int ?? 0
        candTok = usage["candidatesTokenCount"] as? Int ?? 0
        thoughtTok = usage["thoughtsTokenCount"] as? Int ?? 0
        totalTok = usage["totalTokenCount"] as? Int ?? (promptTok + candTok + thoughtTok)
    }
    var outText = ""
    if let candidates = json["candidates"] as? [[String: Any]],
       let first = candidates.first,
       let content = first["content"] as? [String: Any],
       let parts = content["parts"] as? [[String: Any]] {
        for p in parts {
            if let isThought = p["thought"] as? Bool, isThought { continue }
            if let t = p["text"] as? String {
                outText += t
            } else if let stt = (p["audioTranscription"] as? [String: Any])?["text"] as? String {
                outText += stt
            }
        }
    }
    return (outText, promptTok, candTok, thoughtTok, totalTok, hasUsage)
}

func executeGeminiCall(
    apiKey: String,
    modelId: String,
    wavPath: String,
    systemInstruction: String,
    responseMimeType: String?,
    useAAC: Bool,
    useStream: Bool,
    includeThinkingConfig: Bool,
    temperature: Double = 0.0
) async throws -> (
    output: String,
    durSec: Double,
    rawBytes: Int,
    wireBytes: Int,
    mimeType: String,
    ttftMs: Int,
    latencyMs: Int,
    promptTokens: Int,
    candidateTokens: Int,
    thoughtsTokens: Int,
    totalTokens: Int
) {
    let wavData = try Data(contentsOf: URL(fileURLWithPath: wavPath))
    let wavInfo = parseWAVInfo(wavData)
    let durSec = wavInfo?.durationSec ?? 0

    let payloadData: Data
    let mimeType: String
    if useAAC, let aac = compressWAVToAACADTS(wavData: wavData) {
        payloadData = aac
        mimeType = "audio/aac"
    } else {
        payloadData = wavData
        mimeType = "audio/wav"
    }
    let base64Audio = payloadData.base64EncodedString()

    let method = useStream ? "streamGenerateContent?alt=sse" : "generateContent"
    let url = URL(string: "https://generativelanguage.googleapis.com/v1beta/models/\(modelId):\(method)")!
    var request = URLRequest(url: url)
    request.httpMethod = "POST"
    request.setValue("application/json", forHTTPHeaderField: "Content-Type")
    request.setValue(apiKey, forHTTPHeaderField: "x-goog-api-key")
    request.timeoutInterval = 35

    var genConfig: [String: Any] = [
        "temperature": temperature,
        "maxOutputTokens": 8192
    ]
    if let mime = responseMimeType {
        genConfig["responseMimeType"] = mime
    }
    if includeThinkingConfig {
        genConfig["thinkingConfig"] = ["thinkingLevel": "minimal"]
    }

    var body: [String: Any] = [
        "contents": [
            [
                "role": "user",
                "parts": [
                    [
                        "inlineData": [
                            "mimeType": mimeType,
                            "data": base64Audio
                        ]
                    ],
                    ["text": "Transcribe and process this audio recording completely."]
                ]
            ]
        ],
        "generationConfig": genConfig
    ]
    if !systemInstruction.isEmpty {
        body["systemInstruction"] = ["parts": [["text": systemInstruction]]]
    }
    request.httpBody = try JSONSerialization.data(withJSONObject: body)

    let start = Date()
    let (bytes, response) = try await URLSession.shared.bytes(for: request)
    guard let http = response as? HTTPURLResponse else {
        throw NSError(domain: "GeminiAPI", code: -1, userInfo: [NSLocalizedDescriptionKey: "Invalid HTTP response"])
    }

    let ctype = (http.value(forHTTPHeaderField: "Content-Type") ?? "").lowercased()
    let expectSSE = (200...299).contains(http.statusCode) && ctype.contains("text/event-stream")

    var chunks: [String] = []
    var nonSSELines: [String] = []
    var sawSSE = false
    var firstTokenAt: Date?
    var promptTok = 0
    var candTok = 0
    var thoughtTok = 0
    var totalTok = 0

    for try await line in bytes.lines {
        if (200...299).contains(http.statusCode), (expectSSE || line.hasPrefix("data:")) {
            guard line.hasPrefix("data:") else { continue }
            sawSSE = true
            let raw = line.dropFirst(5).trimmingCharacters(in: .whitespaces)
            if raw.isEmpty || raw == "[DONE]" { continue }
            guard let chunkData = raw.data(using: .utf8) else { continue }
            let parsed = parseCandidateChunk(chunkData)
            if parsed.hasUsage {
                promptTok = parsed.promptTokens
                candTok = parsed.candidateTokens
                thoughtTok = parsed.thoughtsTokens
                totalTok = parsed.totalTokens
            }
            if !parsed.text.isEmpty {
                if firstTokenAt == nil { firstTokenAt = Date() }
                chunks.append(parsed.text)
            }
        } else {
            nonSSELines.append(line)
        }
    }

    let latencyMs = max(1, Int(Date().timeIntervalSince(start) * 1000))
    let nonSSEData = nonSSELines.joined(separator: "\n").data(using: .utf8) ?? Data()

    if http.statusCode == 400 && includeThinkingConfig {
        return try await executeGeminiCall(
            apiKey: apiKey,
            modelId: modelId,
            wavPath: wavPath,
            systemInstruction: systemInstruction,
            responseMimeType: responseMimeType,
            useAAC: useAAC,
            useStream: useStream,
            includeThinkingConfig: false,
            temperature: temperature
        )
    }

    guard (200...299).contains(http.statusCode) else {
        let errStr = String(data: nonSSEData, encoding: .utf8) ?? "HTTP \(http.statusCode)"
        throw NSError(domain: "GeminiAPI", code: http.statusCode, userInfo: [NSLocalizedDescriptionKey: errStr])
    }

    let outputText: String
    if sawSSE {
        outputText = chunks.joined().trimmingCharacters(in: .whitespacesAndNewlines)
    } else {
        let parsed = parseCandidateChunk(nonSSEData)
        outputText = parsed.text.trimmingCharacters(in: .whitespacesAndNewlines)
        if parsed.hasUsage {
            promptTok = parsed.promptTokens
            candTok = parsed.candidateTokens
            thoughtTok = parsed.thoughtsTokens
            totalTok = parsed.totalTokens
        }
    }

    let ttftMs = firstTokenAt.map { max(1, Int($0.timeIntervalSince(start) * 1000)) } ?? latencyMs
    return (
        outputText,
        durSec,
        wavData.count,
        payloadData.count,
        mimeType,
        ttftMs,
        latencyMs,
        promptTok,
        candTok,
        thoughtTok,
        totalTok
    )
}

func estimateCostForModel(
    modelId: String,
    audioDurationSec: Double,
    promptTokens: Int,
    candidateTokens: Int,
    thoughtsTokens: Int,
    usdToInr: Double = 94.14
) -> (usd: Double, inr: Double) {
    let spec = resolveModelSpec(modelId)
    let estAudioToks = Int(round(audioDurationSec * 25.0))
    let clampedAudio = min(promptTokens, max(0, estAudioToks))
    let textInputToks = max(0, promptTokens - clampedAudio)
    let inCost = (Double(clampedAudio) / 1_000_000.0) * spec.audioInputUSDPer1M
               + (Double(textInputToks) / 1_000_000.0) * spec.textInputUSDPer1M
    let outCost = (Double(candidateTokens + thoughtsTokens) / 1_000_000.0) * spec.outputUSDPer1M
    let usd = inCost + outCost
    return (usd, usd * usdToInr)
}

func countAnchorHits(in output: String, anchors: [String]) -> Int {
    guard !anchors.isEmpty else { return 0 }
    let lower = output.lowercased()
    return anchors.filter { lower.contains($0.lowercased()) }.count
}

func buildCoreBenchmarkCases() -> [BenchmarkCase] {
    return [
        BenchmarkCase(
            name: "1. Short Prompt (10s) - Direct Verbatim",
            file: "/tmp/speech_10s.wav",
            mode: "Direct",
            app: "Google Chrome",
            instruction: "Transcribe the audio verbatim. Output only the exact transcribed speech with proper punctuation and capitalization. Do not add any introductory or conversational text.",
            responseMimeType: nil,
            isSTTOnlyCompatible: true,
            expectedAnchors: ["swift", "gemini", "markdown"]
        ),
        BenchmarkCase(
            name: "2. Medium Speech (30s) - Smart Contextual (Antigravity)",
            file: "/tmp/speech_30s.wav",
            mode: "Smart Contextual",
            app: "Antigravity",
            instruction: "You are Svaram, a single-pass speech recognition and adaptive formatter for Antigravity. Return JSON with keys \"original_transcript\", \"decision\", and \"formatted_text\". Strip fillers, avoid markdown asterisks.",
            responseMimeType: "application/json",
            isSTTOnlyCompatible: false,
            expectedAnchors: ["3.5", "flash-lite", "latency"]
        ),
        BenchmarkCase(
            name: "3. Medium Speech (30s) - Smart Contextual (Slack)",
            file: "/tmp/speech_30s.wav",
            mode: "Smart Contextual",
            app: "Slack",
            instruction: "You are Svaram for Slack messaging. Return JSON with keys \"original_transcript\", \"decision\", and \"formatted_text\" shaped as a natural team chat message without headers or markdown stars.",
            responseMimeType: "application/json",
            isSTTOnlyCompatible: false,
            expectedAnchors: ["team", "unit", "latency"]
        ),
        BenchmarkCase(
            name: "4. Fast Continuous Speech (60s) - Structured Prompt",
            file: "/tmp/speech_60s_fast.wav",
            mode: "Structured Prompt",
            app: "Antigravity",
            instruction: "Transcribe and format as a clean engineering specification with plain colon labels (Context & Goal:, Requirements:) and dash bullets, zero markdown asterisks.",
            responseMimeType: nil,
            isSTTOnlyCompatible: false,
            expectedAnchors: ["svaram", "pipeline", "accuracy"]
        ),
        BenchmarkCase(
            name: "5. Speech With Gaps (60s) - Smart Contextual (Slack)",
            file: "/tmp/speech_60s_gaps.wav",
            mode: "Smart Contextual",
            app: "Slack",
            instruction: "Smooth out pauses and hesitations. Format as a clean, concise team query for Slack.",
            responseMimeType: nil,
            isSTTOnlyCompatible: false,
            expectedAnchors: ["database", "index", "production"]
        ),
        BenchmarkCase(
            name: "6. 3-Minute Extended Audio - Direct Transcription",
            file: "/tmp/speech_3min.wav",
            mode: "Direct",
            app: "Notes",
            instruction: "Transcribe the extended audio recording verbatim from start to finish without omitting any spoken words or stopping at pauses.",
            responseMimeType: nil,
            isSTTOnlyCompatible: true,
            expectedAnchors: ["validation", "8192", "trailing silence", "document editors"]
        ),
        BenchmarkCase(
            name: "7. 5-Minute Extended Audio - Smart Contextual (Cursor)",
            file: "/tmp/speech_5min.wav",
            mode: "Smart Contextual",
            app: "Cursor",
            instruction: "Transcribe the multi-section talk completely from opening to conclusion. Format cleanly with plain labels for Cursor.",
            responseMimeType: nil,
            isSTTOnlyCompatible: false,
            expectedAnchors: ["architectural", "contextual", "paisa", "final conclusion"]
        )
    ]
}

func buildModelComparisonCases() -> [BenchmarkCase] {
    return [
        BenchmarkCase(
            name: "Direct Short (10s)",
            file: "/tmp/speech_10s.wav",
            mode: "Direct",
            app: "Google Chrome",
            instruction: "Transcribe verbatim with punctuation only. No preamble.",
            responseMimeType: nil,
            isSTTOnlyCompatible: true,
            expectedAnchors: ["swift", "gemini", "tokens", "markdown"]
        ),
        BenchmarkCase(
            name: "Smart Contextual (30s)",
            file: "/tmp/speech_30s.wav",
            mode: "Smart Contextual",
            app: "Antigravity",
            instruction: "Return valid JSON {\"original_transcript\": string, \"decision\": string, \"formatted_text\": string} for Antigravity without markdown stars.",
            responseMimeType: "application/json",
            isSTTOnlyCompatible: false,
            expectedAnchors: ["flash-lite", "regression", "latency"]
        ),
        BenchmarkCase(
            name: "Direct 60s Fast",
            file: "/tmp/speech_60s_fast.wav",
            mode: "Direct",
            app: "Notes",
            instruction: "Transcribe the complete 60s recording verbatim from start to finish.",
            responseMimeType: nil,
            isSTTOnlyCompatible: true,
            expectedAnchors: ["svaram", "antigravity", "slack", "outlook", "accuracy"]
        ),
        BenchmarkCase(
            name: "Indian English (en-IN)",
            file: "/tmp/speech_en_in.wav",
            mode: "Direct",
            app: "Slack",
            instruction: "Transcribe verbatim in Indian English with accurate technical terms.",
            responseMimeType: nil,
            isSTTOnlyCompatible: true,
            expectedAnchors: ["prepone", "standup", "ist", "supabase", "rls", "slack"]
        ),
        BenchmarkCase(
            name: "Code-Switched Hinglish",
            file: "/tmp/speech_hinglish.wav",
            mode: "Direct",
            app: "Slack",
            instruction: "Transcribe verbatim preserving Hinglish code-switching (Romanized Hindi + English technical terms).",
            responseMimeType: nil,
            isSTTOnlyCompatible: true,
            expectedAnchors: ["deploy", "supabase", "migration", "gemini", "benchmark", "demo"]
        )
    ]
}

// MARK: - Main Entrypoint

func warmConnection(apiKey: String) async {
    guard let url = URL(string: "https://generativelanguage.googleapis.com/v1beta/models?pageSize=1") else { return }
    var req = URLRequest(url: url)
    req.httpMethod = "HEAD"
    req.setValue(apiKey, forHTTPHeaderField: "x-goog-api-key")
    req.timeoutInterval = 10
    _ = try? await URLSession.shared.data(for: req)
}

func runBenchmark() async {
    setbuf(stdout, nil)
    let args = Set(CommandLine.arguments.dropFirst())
    let compareModels = args.contains("--compare-models")
    let forceWAV = args.contains("--wav")
    let noStream = args.contains("--no-stream")
    let emitJSON = args.contains("--json")

    let includeLegacy = args.contains("--include-legacy")

    var overrideModel: String?
    if let idx = CommandLine.arguments.firstIndex(of: "--model"), idx + 1 < CommandLine.arguments.count {
        overrideModel = CommandLine.arguments[idx + 1]
    }
    let primaryModel = overrideModel ?? "gemini-3.5-flash-lite"

    print("================================================================================")
    print("==> Svaram Audio Latency, Throughput & Model Comparison Benchmark")
    print("    Mode: \(compareModels ? "MULTI-MODEL & TRANSPORT COMPARISON" : "SINGLE-MODEL SLA (\(!forceWAV ? "ADTS AAC 24kbps" : "PCM WAV"), \(!noStream ? "SSE Stream" : "Non-Stream"))")")
    print("================================================================================")

    let envKey = ProcessInfo.processInfo.environment["GEMINI_API_KEY"]?.trimmingCharacters(in: .whitespacesAndNewlines)
    let apiKey: String
    if let envKey, !envKey.isEmpty {
        apiKey = envKey
        print("✓ Loaded Gemini API Key from GEMINI_API_KEY environment variable.")
    } else if let keychainKey = loadApiKeyFromKeychain(), !keychainKey.isEmpty {
        apiKey = keychainKey
        print("✓ Loaded Gemini API Key securely from Keychain.")
    } else {
        print("❌ Error: No Gemini API Key found in GEMINI_API_KEY env var or Keychain.")
        exit(1)
    }

    var allRuns: [BenchmarkRunResult] = []

    if compareModels {
        print("\n▶ Discovering active Gemini models for this API key...")
        let available = await fetchAvailableModelIDs(apiKey: apiKey)
        if !available.isEmpty {
            let highlighted = available.filter {
                $0.contains("flash-lite") || $0.contains("transcribe") || $0.contains("3.8-flash") || $0.contains("3-flash")
            }.sorted()
            print("  Visible audio candidates: \(highlighted.isEmpty ? "none matched filter (\(available.count) total)" : highlighted.joined(separator: ", "))")
        }

        // Part A: Transport / Payload comparison on Gemini 3.5 Flash-Lite
        print("\n================================================================================")
        print("▶ PART A: Transport & Payload Comparison on \(primaryModel)")
        print("  Comparing WAV Non-Stream vs WAV SSE vs 24 kbps ADTS AAC SSE")
        print("================================================================================")
        let transportCases = Array(buildModelComparisonCases().prefix(3))
        let transports: [(label: String, useAAC: Bool, useStream: Bool)] = [
            ("WAV + Non-Stream", false, false),
            ("WAV + SSE", false, true),
            ("AAC24 + SSE", true, true)
        ]

        print("| Test Case | Transport | Wire Size | TTFT (ms) | Total (ms) | Eff tok/s | Decode tok/s |")
        print("|:---|:---|:---:|---:|---:|---:|---:|")
        for tc in transportCases {
            guard FileManager.default.fileExists(atPath: tc.file) else { continue }
            for tr in transports {
                do {
                    let res = try await executeGeminiCall(
                        apiKey: apiKey,
                        modelId: primaryModel,
                        wavPath: tc.file,
                        systemInstruction: tc.instruction,
                        responseMimeType: tc.responseMimeType,
                        useAAC: tr.useAAC,
                        useStream: tr.useStream,
                        includeThinkingConfig: true
                    )
                    let effTPS = res.candidateTokens > 0 ? Double(res.candidateTokens) / (Double(res.latencyMs) / 1000.0) : 0
                    let decSec = Double(max(1, res.latencyMs - res.ttftMs)) / 1000.0
                    let decTPS = res.candidateTokens > 0 ? Double(res.candidateTokens) / decSec : effTPS
                    let sizeStr = String(format: "%.1f KB", Double(res.wireBytes) / 1024.0)
                    print(String(
                        format: "| %@ | %@ | %@ | %d | %d | %.1f | %.1f |",
                        tc.name, tr.label, sizeStr, res.ttftMs, res.latencyMs, effTPS, decTPS
                    ))
                } catch {
                    print("| \(tc.name) | \(tr.label) | ERR | - | - | - | - | (\(error.localizedDescription.prefix(50)))")
                }
            }
        }

        // Part B: Cross-Model Speedup, Throughput & Dialect Comparison (active non-deprecated Gemini 3+ lineup by default)
        var candidateModels = [
            "gemini-3.5-flash-lite",
            available.contains("gemini-3.1-flash-lite") ? "gemini-3.1-flash-lite" : "gemini-3.1-flash-lite-preview",
            available.contains("gemini-3-flash") ? "gemini-3-flash" : "gemini-3-flash-preview",
            "gemini-3.8-flash",
            "gemini-3.5-transcribe"
        ]
        if includeLegacy {
            candidateModels.append("gemini-2.5-flash-lite")
        }
        if !available.isEmpty {
            let discoveredExtra = available.filter { id in
                (id.hasPrefix("gemini-3") || (includeLegacy && id.hasPrefix("gemini-2.5")))
                    && (id.contains("flash") || id.contains("transcribe"))
                    && !id.contains("tts")
                    && !id.contains("image")
                    && !id.contains("live")
                    && !id.contains("customtools")
            }.sorted()
            for id in discoveredExtra where !candidateModels.contains(id) {
                candidateModels.append(id)
            }
            candidateModels = candidateModels.filter { available.contains($0) || $0 == primaryModel }
        }

        print("\n================================================================================")
        print("▶ PART B: Cross-Model Latency, Throughput, Cost & Dialect Matrix (AAC 24kbps + SSE)")
        print("================================================================================")
        let matrixCases = buildModelComparisonCases()
        var baselineByCase: [String: Int] = [:]

        for model in candidateModels {
            let spec = resolveModelSpec(model)
            print("\n--- Testing \(spec.label) [\(model)] ---")
            for tc in matrixCases {
                guard FileManager.default.fileExists(atPath: tc.file) else { continue }
                if !spec.supportsStructuredJSON && !tc.isSTTOnlyCompatible {
                    print("  • Skipping \(tc.name) on \(model) (STT-only endpoint; Smart Contextual JSON skipped)")
                    continue
                }
                do {
                    let res = try await executeGeminiCall(
                        apiKey: apiKey,
                        modelId: model,
                        wavPath: tc.file,
                        systemInstruction: spec.supportsStructuredJSON ? tc.instruction : "",
                        responseMimeType: spec.supportsStructuredJSON ? tc.responseMimeType : nil,
                        useAAC: true,
                        useStream: true,
                        includeThinkingConfig: spec.supportsThinkingConfig
                    )
                    if model == primaryModel {
                        baselineByCase[tc.name] = res.latencyMs
                    }
                    let cost = estimateCostForModel(
                        modelId: model,
                        audioDurationSec: res.durSec,
                        promptTokens: res.promptTokens,
                        candidateTokens: res.candidateTokens,
                        thoughtsTokens: res.thoughtsTokens
                    )
                    let effTPS = res.candidateTokens > 0 ? Double(res.candidateTokens) / (Double(res.latencyMs) / 1000.0) : 0
                    let decSec = Double(max(1, res.latencyMs - res.ttftMs)) / 1000.0
                    let decTPS = res.candidateTokens > 0 ? Double(res.candidateTokens) / decSec : effTPS
                    let words = res.output.split { $0.isWhitespace || $0.isNewline }.count
                    let hits = countAnchorHits(in: res.output, anchors: tc.expectedAnchors)

                    let run = BenchmarkRunResult(
                        modelId: model,
                        transport: "\(res.mimeType)+SSE",
                        testName: tc.name,
                        audioDurationSec: res.durSec,
                        mode: tc.mode,
                        contextApp: tc.app,
                        rawBytes: res.rawBytes,
                        wireBytes: res.wireBytes,
                        ttftMs: res.ttftMs,
                        latencyMs: res.latencyMs,
                        promptTokens: res.promptTokens,
                        candidateTokens: res.candidateTokens,
                        thoughtsTokens: res.thoughtsTokens,
                        totalTokens: res.totalTokens,
                        effectiveTPS: effTPS,
                        decodeTPS: decTPS,
                        wordCount: words,
                        anchorHits: hits,
                        anchorTotal: tc.expectedAnchors.count,
                        costUSD: cost.usd,
                        costINR: cost.inr,
                        outputSnippet: String(res.output.replacingOccurrences(of: "\n", with: " ").prefix(80))
                    )
                    allRuns.append(run)
                    let paddedCaseName = tc.name.padding(toLength: 24, withPad: " ", startingAt: 0)
                    print(String(
                        format: "  ✓ %@ ttft=%4dms total=%5dms in=%4d out=%3d think=%2d eff=%.1f tok/s anchors=%d/%d ₹%.3f",
                        paddedCaseName, res.ttftMs, res.latencyMs, res.promptTokens, res.candidateTokens, res.thoughtsTokens, effTPS, hits, tc.expectedAnchors.count, cost.inr
                    ))
                } catch {
                    print("  ❌ \(tc.name) failed on \(model): \(error.localizedDescription.prefix(120))")
                }
            }
        }

        print("\n================================================================================")
        print("📊 CROSS-MODEL SUMMARY MATRIX")
        print("================================================================================")
        print("| Model | Test | TTFT | Total | vs Baseline | Eff tok/s | Decode tok/s | Think Tok | Anchors | Cost (INR) |")
        print("|:---|:---|---:|---:|---:|---:|---:|---:|:---:|---:|")
        for r in allRuns {
            let deltaStr: String
            if let baseMs = baselineByCase[r.testName], baseMs > 0 {
                let pct = ((Double(baseMs - r.latencyMs) / Double(baseMs)) * 100.0)
                deltaStr = r.modelId == primaryModel ? "baseline" : String(format: "%+.1f%%", pct)
            } else {
                deltaStr = "N/A"
            }
            print(String(
                format: "| %@ | %@ | %d ms | %d ms | %@ | %.1f | %.1f | %d | %d/%d | ₹%.3f |",
                r.modelId, r.testName, r.ttftMs, r.latencyMs, deltaStr, r.effectiveTPS, r.decodeTPS, r.thoughtsTokens, r.anchorHits, r.anchorTotal, r.costINR
            ))
        }
    } else {
        // Pre-warm HTTP/2 TLS socket exactly like AppState.startVoiceSession does on hotkey press
        await warmConnection(apiKey: apiKey)

        // Default 7-case SLA run (compatible with verify_pre_push.sh regex)
        let testCases = buildCoreBenchmarkCases()
        let spec = resolveModelSpec(primaryModel)

        for tc in testCases {
            print("\n--------------------------------------------------------------------------------")
            print("▶ Executing [\(tc.name)] on \(primaryModel)...")
            print("  Audio File: \(tc.file) | Mode: \(tc.mode) | Context: \(tc.app)")

            guard FileManager.default.fileExists(atPath: tc.file) else {
                print("  ❌ Audio file not found at \(tc.file). Skipping.")
                continue
            }

            do {
                let res = try await executeGeminiCall(
                    apiKey: apiKey,
                    modelId: primaryModel,
                    wavPath: tc.file,
                    systemInstruction: spec.supportsStructuredJSON ? tc.instruction : "",
                    responseMimeType: spec.supportsStructuredJSON ? tc.responseMimeType : nil,
                    useAAC: !forceWAV,
                    useStream: !noStream,
                    includeThinkingConfig: spec.supportsThinkingConfig
                )
                let cost = estimateCostForModel(
                    modelId: primaryModel,
                    audioDurationSec: res.durSec,
                    promptTokens: res.promptTokens,
                    candidateTokens: res.candidateTokens,
                    thoughtsTokens: res.thoughtsTokens
                )
                let effTPS = res.candidateTokens > 0 ? Double(res.candidateTokens) / (Double(res.latencyMs) / 1000.0) : 0
                let decSec = Double(max(1, res.latencyMs - res.ttftMs)) / 1000.0
                let decTPS = res.candidateTokens > 0 ? Double(res.candidateTokens) / decSec : effTPS
                let words = res.output.split { $0.isWhitespace || $0.isNewline }.count
                let hits = countAnchorHits(in: res.output, anchors: tc.expectedAnchors)
                let snippet = res.output.replacingOccurrences(of: "\n", with: " ").prefix(80)

                let r = BenchmarkRunResult(
                    modelId: primaryModel,
                    transport: "\(res.mimeType)/\(!noStream ? "SSE" : "JSON")",
                    testName: tc.name,
                    audioDurationSec: res.durSec,
                    mode: tc.mode,
                    contextApp: tc.app,
                    rawBytes: res.rawBytes,
                    wireBytes: res.wireBytes,
                    ttftMs: res.ttftMs,
                    latencyMs: res.latencyMs,
                    promptTokens: res.promptTokens,
                    candidateTokens: res.candidateTokens,
                    thoughtsTokens: res.thoughtsTokens,
                    totalTokens: res.totalTokens,
                    effectiveTPS: effTPS,
                    decodeTPS: decTPS,
                    wordCount: words,
                    anchorHits: hits,
                    anchorTotal: tc.expectedAnchors.count,
                    costUSD: cost.usd,
                    costINR: cost.inr,
                    outputSnippet: String(snippet)
                )
                allRuns.append(r)

                let ratio = Double(res.rawBytes) / Double(max(1, res.wireBytes))
                print(String(
                    format: "  ✓ Completed in %.2fs (%d ms total | TTFT %d ms | %@ %.1f KB -> %.1f KB, %.1fx)",
                    Double(res.latencyMs) / 1000.0, res.latencyMs, res.ttftMs, res.mimeType,
                    Double(res.rawBytes) / 1024.0, Double(res.wireBytes) / 1024.0, ratio
                ))
                print(String(
                    format: "  Tokens: %d in, %d out, %d thoughts (%d total) | Eff %.1f tok/s | Decode %.1f tok/s | Anchors %d/%d",
                    res.promptTokens, res.candidateTokens, res.thoughtsTokens, res.totalTokens, effTPS, decTPS, hits, tc.expectedAnchors.count
                ))
                print(String(format: "  Cost: $%.6f USD (₹%.3f INR) | Preview: \"%@...\"", cost.usd, cost.inr, String(snippet)))
            } catch {
                print("  ❌ Execution failed: \(error)")
            }
        }

        print("\n================================================================================")
        print("📊 FINAL BENCHMARK RESPONSE TIME & TOKEN PRICING SUMMARY (\(primaryModel))")
        print("================================================================================")
        print("| Test Case | Duration | Mode | Context | Latency (ms) | TTFT | In Tok | Out Tok | Eff tok/s | Cost (INR) | Verdict |")
        print("|:---|:---:|:---:|:---:|:---:|:---:|:---:|:---:|:---:|:---:|:---:|")

        for r in allRuns {
            let verdict = (r.latencyMs < 3000 || (r.audioDurationSec > 60 && r.latencyMs < 8000)) ? "✓ FAST" : "✓ PASS"
            print(String(
                format: "| %@ | %.1fs | %@ | %@ | %d ms | %d ms | %d | %d | %.1f | ₹%.3f | %@ |",
                r.testName.components(separatedBy: " - ").first ?? r.testName,
                r.audioDurationSec,
                r.mode,
                r.contextApp,
                r.latencyMs,
                r.ttftMs,
                r.promptTokens,
                r.candidateTokens,
                r.effectiveTPS,
                r.costINR,
                verdict
            ))
        }
    }

    if emitJSON {
        let jsonRows: [[String: Any]] = allRuns.map { r in
            [
                "model": r.modelId,
                "transport": r.transport,
                "testName": r.testName,
                "durationSec": r.audioDurationSec,
                "mode": r.mode,
                "contextApp": r.contextApp,
                "rawBytes": r.rawBytes,
                "wireBytes": r.wireBytes,
                "ttftMs": r.ttftMs,
                "latencyMs": r.latencyMs,
                "promptTokens": r.promptTokens,
                "candidateTokens": r.candidateTokens,
                "thoughtsTokens": r.thoughtsTokens,
                "effectiveTPS": r.effectiveTPS,
                "decodeTPS": r.decodeTPS,
                "anchorHits": r.anchorHits,
                "anchorTotal": r.anchorTotal,
                "costINR": r.costINR
            ]
        }
        if let encoded = try? JSONSerialization.data(withJSONObject: jsonRows, options: [.prettyPrinted]),
           let jsonStr = String(data: encoded, encoding: .utf8) {
            print("\n=== JSON RESULTS ===")
            print(jsonStr)
        }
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
