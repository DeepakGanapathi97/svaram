import Foundation
import AVFoundation
import AppKit

public struct AudioCaptureResult {
    public let wavData: Data
    public let duration: TimeInterval
    public let hasDetectedSpeech: Bool
    public let peakPower: Float
    public let averagePower: Float

    public init(wavData: Data, duration: TimeInterval, hasDetectedSpeech: Bool, peakPower: Float, averagePower: Float) {
        self.wavData = wavData
        self.duration = duration
        self.hasDetectedSpeech = hasDetectedSpeech
        self.peakPower = peakPower
        self.averagePower = averagePower
    }
}

@MainActor
public final class AudioCaptureService: NSObject, ObservableObject {
    @Published public var isRecording: Bool = false
    @Published public var waveformLevels: [CGFloat] = Array(repeating: 0.12, count: 14)
    @Published public var recordingDuration: TimeInterval = 0
    @Published public var micPermissionGranted: Bool = false
    @Published public var hasDetectedSpeech: Bool = false

    /// Callback fired if recording has been active for 3-5 seconds with zero speech detected
    public var onSilenceTimeout: (() -> Void)?

    private var audioRecorder: AVAudioRecorder?
    private var meterTimer: Timer?
    private var currentFileURL: URL?
    private var startTime: Date?

    private var consecutiveSpeechFrames: Int = 0
    private var totalSpeechFrames: Int = 0
    private var maxPeakPower: Float = -160.0
    private var maxAveragePower: Float = -160.0

    public override init() {
        super.init()
        refreshPermissionStatus()
    }

    public init(checkPermissions: Bool) {
        super.init()
        if checkPermissions {
            refreshPermissionStatus()
        }
    }

    public func refreshPermissionStatus() {
        let status = AVCaptureDevice.authorizationStatus(for: .audio)
        self.micPermissionGranted = (status == .authorized)
    }

    public func requestMicrophonePermission() async -> Bool {
        let status = AVCaptureDevice.authorizationStatus(for: .audio)
        if status == .authorized {
            self.micPermissionGranted = true
            return true
        }
        let granted = await AVCaptureDevice.requestAccess(for: .audio)
        self.micPermissionGranted = granted
        return granted
    }

    public func playStartSound() {
        NSSound(named: "Tink")?.play()
    }

    public func playCompletionSound() {
        NSSound(named: "Tink")?.play()
    }

    public func playAbortSound() {
        NSSound(named: "Pop")?.play()
    }

    public func startRecording() throws {
        stopRecordingCleanup()

        let tempDir = FileManager.default.temporaryDirectory
        let fileURL = tempDir.appendingPathComponent("svara_capture_\(UUID().uuidString).wav")
        self.currentFileURL = fileURL

        let settings: [String: Any] = [
            AVFormatIDKey: Int(kAudioFormatLinearPCM),
            AVSampleRateKey: 16000.0,
            AVNumberOfChannelsKey: 1,
            AVLinearPCMBitDepthKey: 16,
            AVLinearPCMIsBigEndianKey: false,
            AVLinearPCMIsFloatKey: false,
            AVEncoderAudioQualityKey: AVAudioQuality.high.rawValue
        ]

        let recorder = try AVAudioRecorder(url: fileURL, settings: settings)
        recorder.isMeteringEnabled = true
        guard recorder.prepareToRecord(), recorder.record() else {
            try? FileManager.default.removeItem(at: fileURL)
            self.currentFileURL = nil
            throw NSError(
                domain: "AudioCaptureService",
                code: -1,
                userInfo: [NSLocalizedDescriptionKey: "Failed to start microphone capture. Check Microphone permissions in System Settings."]
            )
        }

        self.audioRecorder = recorder
        self.startTime = Date()
        self.recordingDuration = 0
        self.isRecording = true
        self.hasDetectedSpeech = false
        self.consecutiveSpeechFrames = 0
        self.totalSpeechFrames = 0
        self.maxPeakPower = -160.0
        self.maxAveragePower = -160.0

        playStartSound()

        self.meterTimer = Timer.scheduledTimer(withTimeInterval: 1.0 / 30.0, repeats: true) { [weak self] _ in
            Task { @MainActor [weak self] in
                self?.sampleWaveform()
            }
        }
    }

    public func stopRecording() -> AudioCaptureResult? {
        guard isRecording, let recorder = audioRecorder, let fileURL = currentFileURL else {
            stopRecordingCleanup()
            return nil
        }

        let duration = startTime.map { Date().timeIntervalSince($0) } ?? recorder.currentTime
        recorder.stop()
        let detected = self.hasDetectedSpeech
        let peak = self.maxPeakPower
        let avg = self.maxAveragePower
        stopRecordingCleanup()

        defer {
            try? FileManager.default.removeItem(at: fileURL)
        }

        guard let rawData = try? Data(contentsOf: fileURL), rawData.count > 1024 else {
            return nil
        }
        let paddedData = Self.appendTrailingSilence(to: rawData, seconds: 0.25)
        return AudioCaptureResult(
            wavData: paddedData,
            duration: duration,
            hasDetectedSpeech: detected,
            peakPower: peak,
            averagePower: avg
        )
    }

    /// Walks RIFF/WAVE subchunks starting at byte offset 12 to accurately locate the "data" chunk header.
    nonisolated private static func findDataChunk(in wavData: Data) -> (sizeOffset: Int, payloadOffset: Int, payloadSize: Int)? {
        guard wavData.count >= 44 else { return nil }
        guard wavData.subdata(in: 0..<4) == Data("RIFF".utf8),
              wavData.subdata(in: 8..<12) == Data("WAVE".utf8) else {
            return nil
        }

        let dataTag = Data("data".utf8)
        var offset = 12
        while offset + 8 <= wavData.count {
            let chunkId = wavData.subdata(in: offset..<(offset + 4))
            let b0 = UInt32(wavData[offset + 4])
            let b1 = UInt32(wavData[offset + 5]) << 8
            let b2 = UInt32(wavData[offset + 6]) << 16
            let b3 = UInt32(wavData[offset + 7]) << 24
            let chunkSize = Int(b0 | b1 | b2 | b3)

            if chunkId == dataTag {
                return (sizeOffset: offset + 4, payloadOffset: offset + 8, payloadSize: chunkSize)
            }

            let paddedSize = chunkSize + (chunkSize & 1)
            let nextOffset = offset + 8 + paddedSize
            guard nextOffset > offset, nextOffset <= wavData.count else { break }
            offset = nextOffset
        }

        // Fallback search after RIFF/WAVE header if subchunk size was malformed
        if let dataRange = wavData.range(of: dataTag, options: [], in: 12..<wavData.count),
           dataRange.upperBound + 4 <= wavData.count {
            let sizeOffset = dataRange.upperBound
            let payloadOffset = sizeOffset + 4
            return (sizeOffset: sizeOffset, payloadOffset: payloadOffset, payloadSize: wavData.count - payloadOffset)
        }
        return nil
    }

    /// Appends trailing silence frames to the PCM WAV buffer to prevent the speech decoder from clipping trailing phonemes.
    nonisolated public static func appendTrailingSilence(to wavData: Data, seconds: Double = 0.25) -> Data {
        guard wavData.count >= 44, seconds > 0 else { return wavData }
        let sampleRate: Double = 16000.0
        let bytesPerSample = 2 // 16-bit mono
        let silenceBytesCount = Int(sampleRate * Double(bytesPerSample) * seconds)
        guard silenceBytesCount > 0 else { return wavData }
        let silenceData = Data(repeating: 0, count: silenceBytesCount)

        var extended = wavData
        extended.append(silenceData)

        // Update RIFF chunk size at byte offset 4..7 (fileSize - 8)
        var riffChunkSize = UInt32(extended.count - 8).littleEndian
        let riffBytes = withUnsafeBytes(of: &riffChunkSize) { Data($0) }
        extended.replaceSubrange(4..<8, with: riffBytes)

        // Locate "data" subchunk via RIFF chunk walk and update its length
        if let dataChunk = findDataChunk(in: extended) {
            var dataSize = UInt32(extended.count - dataChunk.payloadOffset).littleEndian
            let sizeBytes = withUnsafeBytes(of: &dataSize) { Data($0) }
            extended.replaceSubrange(dataChunk.sizeOffset..<(dataChunk.sizeOffset + 4), with: sizeBytes)
        }

        return extended
    }

    /// Code-level validation of linear PCM audio data to verify actual human speech energy.
    nonisolated public static func hasAudibleSpeech(in wavData: Data) -> Bool {
        guard wavData.count > 44 else { return false }

        let dataStart: Int
        let dataEnd: Int
        if let dataChunk = findDataChunk(in: wavData) {
            dataStart = dataChunk.payloadOffset
            let expectedEnd = dataChunk.payloadOffset + max(0, dataChunk.payloadSize)
            dataEnd = (expectedEnd > dataStart && expectedEnd <= wavData.count) ? expectedEnd : wavData.count
        } else {
            dataStart = 44
            dataEnd = wavData.count
        }
        guard dataStart < dataEnd else { return false }

        let byteCount = dataEnd - dataStart
        let sampleCount = byteCount / 2
        // Analyze 50ms windows (800 samples at 16kHz)
        let windowSize = 800
        guard sampleCount >= windowSize else { return false }

        var voicedWindows = 0
        var maxPeak: Double = 0

        wavData.withUnsafeBytes { rawBuffer in
            let totalWindows = sampleCount / windowSize
            for w in 0..<totalWindows {
                var sumSquare: Double = 0
                let sampleOffset = w * windowSize
                for i in 0..<windowSize {
                    let byteIdx = dataStart + ((sampleOffset + i) * 2)
                    let lo = UInt16(rawBuffer[byteIdx])
                    let hi = UInt16(rawBuffer[byteIdx + 1]) << 8
                    let sample = Double(Int16(bitPattern: lo | hi))
                    let absVal = abs(sample)
                    if absVal > maxPeak {
                        maxPeak = absVal
                    }
                    sumSquare += sample * sample
                }
                let rms = sqrt(sumSquare / Double(windowSize))
                // Voiced frame threshold: RMS > 350.0 (~-39 dBFS) corresponds to active voice presence
                if rms > 350.0 {
                    voicedWindows += 1
                }
            }
        }

        // Speech presence requires at least ~150ms of voiced frames (>= 3 windows) and peak amplitude > 1200 (~-28 dBFS)
        return voicedWindows >= 3 && maxPeak > 1200
    }

    public func cancelRecording(playAbortSound shouldPlaySound: Bool = true) {
        if let recorder = audioRecorder {
            recorder.stop()
        }
        if let fileURL = currentFileURL {
            try? FileManager.default.removeItem(at: fileURL)
        }
        stopRecordingCleanup()
        // Distinct abort/cancel sound (only plays when aborting an active recording/session)
        if shouldPlaySound {
            playAbortSound()
        }
    }

    private func stopRecordingCleanup() {
        meterTimer?.invalidate()
        meterTimer = nil
        audioRecorder = nil
        currentFileURL = nil
        isRecording = false
        waveformLevels = Array(repeating: 0.12, count: 14)
    }

    private func sampleWaveform() {
        guard let recorder = audioRecorder, recorder.isRecording else { return }
        recorder.updateMeters()
        if let start = startTime {
            recordingDuration = Date().timeIntervalSince(start)
        }

        let avgPower = recorder.averagePower(forChannel: 0)
        let peakPower = recorder.peakPower(forChannel: 0)

        if avgPower > maxAveragePower { maxAveragePower = avgPower }
        if peakPower > maxPeakPower { maxPeakPower = peakPower }

        // Speech detection heuristics:
        // Ambient room noise is typically < -42 dB avgPower. Human speech reliably exceeds -36 dB avg or -24 dB peak.
        let isVoiced = avgPower > -36.0 || peakPower > -24.0
        if isVoiced {
            consecutiveSpeechFrames += 1
            if consecutiveSpeechFrames >= 3 {
                hasDetectedSpeech = true
                totalSpeechFrames += 1
            }
        } else {
            consecutiveSpeechFrames = 0
        }

        // Silence timeout: If user popped the pill and hasn't spoken for >= 4.0s (within 3-5s requirement)
        if recordingDuration >= 4.0 && !hasDetectedSpeech {
            onSilenceTimeout?()
            return
        }

        let clamped = max(-52.0, min(-2.0, avgPower))
        let normalized = CGFloat((clamped + 52.0) / 50.0)
        let curved = max(0.10, min(1.0, pow(normalized, 1.25)))

        var next = waveformLevels
        if !next.isEmpty {
            next.removeFirst()
        }
        next.append(curved)
        waveformLevels = next
    }
}
