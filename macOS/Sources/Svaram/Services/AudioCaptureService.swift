import Foundation
import AVFoundation
import AppKit

public struct AudioCaptureResult: Sendable {
    public let audioData: Data
    public let duration: TimeInterval
    public let mimeType: String
    public let filename: String

    public init(
        audioData: Data,
        duration: TimeInterval,
        mimeType: String = "audio/aac",
        filename: String = "audio.aac"
    ) {
        self.audioData = audioData
        self.duration = duration
        self.mimeType = mimeType
        self.filename = filename
    }
}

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
        let fileURL = tempDir.appendingPathComponent("svaram_capture_\(UUID().uuidString).aac")
        self.currentFileURL = fileURL

        // D-P2-12: AAC ADTS at 16 kHz mono, 24 kbps (0xFFF sync word)
        let settings: [String: Any] = [
            AVFormatIDKey: Int(kAudioFormatMPEG4AAC),
            AVSampleRateKey: 16000.0,
            AVNumberOfChannelsKey: 1,
            AVEncoderBitRateKey: 24000,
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

    public func stopRecording() async -> AudioCaptureResult? {
        guard isRecording, let recorder = audioRecorder, let fileURL = currentFileURL else {
            stopRecordingCleanup()
            return nil
        }

        let duration = startTime.map { Date().timeIntervalSince($0) } ?? recorder.currentTime
        recorder.stop()
        stopRecordingCleanup()

        // Crisp completion confirmation sound
        NSSound(named: "Tink")?.play()

        // Read the finished file off the main thread (MAC-05)
        let fileData = await Task.detached(priority: .userInitiated) {
            return try? Data(contentsOf: fileURL)
        }.value

        defer {
            try? FileManager.default.removeItem(at: fileURL)
        }

        guard let rawData = fileData, rawData.count > 100 else {
            return nil
        }

        return AudioCaptureResult(
            audioData: rawData,
            duration: duration,
            mimeType: "audio/aac",
            filename: "audio.aac"
        )
    }

    public func cancelRecording() {
        // BUG-01: Only abort and play sound if actively recording; never beep or cancel when idle
        guard isRecording || audioRecorder != nil else { return }
        if let recorder = audioRecorder {
            recorder.stop()
        }
        if let fileURL = currentFileURL {
            try? FileManager.default.removeItem(at: fileURL)
        }
        stopRecordingCleanup()
        // Distinct abort/cancel sound (only plays when cancelling an active recording)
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
