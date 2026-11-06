import Foundation
import AVFoundation
import AppKit

@MainActor
public final class AudioCaptureService: NSObject, ObservableObject {
    @Published public var isRecording: Bool = false
    @Published public var waveformLevels: [CGFloat] = Array(repeating: 0.12, count: 14)
    @Published public var recordingDuration: TimeInterval = 0
    @Published public var micPermissionGranted: Bool = false

    private var audioRecorder: AVAudioRecorder?
    private var meterTimer: Timer?
    private var currentFileURL: URL?
    private var startTime: Date?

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

        NSSound(named: "Tink")?.play()

        self.meterTimer = Timer.scheduledTimer(withTimeInterval: 1.0 / 30.0, repeats: true) { [weak self] _ in
            Task { @MainActor [weak self] in
                self?.sampleWaveform()
            }
        }
    }

    public func stopRecording() -> (wavData: Data, duration: TimeInterval)? {
        guard isRecording, let recorder = audioRecorder, let fileURL = currentFileURL else {
            stopRecordingCleanup()
            return nil
        }

        let duration = startTime.map { Date().timeIntervalSince($0) } ?? recorder.currentTime
        recorder.stop()
        stopRecordingCleanup()

        // Crisp, clean completion confirmation sound
        NSSound(named: "Tink")?.play()

        defer {
            try? FileManager.default.removeItem(at: fileURL)
        }

        guard let rawData = try? Data(contentsOf: fileURL), rawData.count > 1024 else {
            return nil
        }
        let paddedData = Self.appendTrailingSilence(to: rawData, seconds: 0.8)
        return (wavData: paddedData, duration: duration)
    }

    /// Appends trailing silence frames to the PCM WAV buffer to prevent the speech decoder from clipping trailing phonemes.
    nonisolated public static func appendTrailingSilence(to wavData: Data, seconds: Double = 0.8) -> Data {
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

    public func cancelRecording() {
        if let recorder = audioRecorder {
            recorder.stop()
        }
        if let fileURL = currentFileURL {
            try? FileManager.default.removeItem(at: fileURL)
        }
        stopRecordingCleanup()
        // Distinct abort/cancel sound (only plays when cancelling in between)
        NSSound(named: "Pop")?.play()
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
