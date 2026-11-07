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

    /// Appends trailing silence frames to the PCM WAV buffer to prevent the speech decoder from clipping trailing phonemes.
    nonisolated public static func appendTrailingSilence(to wavData: Data, seconds: Double = 0.25) -> Data {
        guard wavData.count >= 44 else { return wavData }
        let sampleRate: Double = 16000.0
        let bytesPerSample = 2 // 16-bit mono
        let silenceBytesCount = Int(sampleRate * Double(bytesPerSample) * seconds)
        let silenceData = Data(repeating: 0, count: silenceBytesCount)

        var extended = wavData
        extended.append(silenceData)

        // Update RIFF chunk size at byte offset 4..7 (fileSize - 8)
        var riffChunkSize = UInt32(extended.count - 8).littleEndian
        let riffBytes = withUnsafeBytes(of: &riffChunkSize) { Data($0) }
        extended.replaceSubrange(4..<8, with: riffBytes)

        // Find "data" subchunk header and update its length
        if let dataRange = extended.range(of: Data("data".utf8)) {
            let lengthOffset = dataRange.upperBound
            if lengthOffset + 4 <= extended.count {
                var dataSize = UInt32(extended.count - lengthOffset - 4).littleEndian
                let sizeBytes = withUnsafeBytes(of: &dataSize) { Data($0) }
                extended.replaceSubrange(lengthOffset..<(lengthOffset + 4), with: sizeBytes)
            }
        }

        return extended
    }

    /// Code-level validation of linear PCM audio data to verify actual human speech energy.
    nonisolated public static func hasAudibleSpeech(in wavData: Data) -> Bool {
        guard wavData.count > 44 else { return false }

        var dataStart = 44
        if let dataRange = wavData.range(of: Data("data".utf8)) {
            dataStart = dataRange.upperBound + 4
        }
        guard dataStart < wavData.count else { return false }

        let pcmData = wavData.subdata(in: dataStart..<wavData.count)
        let sampleCount = pcmData.count / 2
        guard sampleCount > 0 else { return false }

        // Analyze 50ms windows (800 samples at 16kHz)
        let windowSize = 800
        var voicedWindows = 0
        var maxPeak: Double = 0

        pcmData.withUnsafeBytes { rawBuffer in
            guard let ptr = rawBuffer.bindMemory(to: Int16.self).baseAddress else { return }
            let totalWindows = sampleCount / windowSize
            for w in 0..<totalWindows {
                var sumSquare: Double = 0
                let offset = w * windowSize
                for i in 0..<windowSize {
                    let s = Double(ptr[offset + i])
                    let absVal = abs(s)
                    if absVal > maxPeak {
                        maxPeak = absVal
                    }
                    sumSquare += s * s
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

    public func cancelRecording() {
        if let recorder = audioRecorder {
            recorder.stop()
        }
        if let fileURL = currentFileURL {
            try? FileManager.default.removeItem(at: fileURL)
        }
        stopRecordingCleanup()
        // Distinct abort/cancel sound (only plays when cancelling in between)
        playAbortSound()
    }

    private func stopRecordingCleanup() {
        meterTimer?.invalidate()
        meterTimer = nil
        audioRecorder = nil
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
