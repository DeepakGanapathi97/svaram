import Foundation
import AVFoundation
import CoreGraphics

public struct AudioCaptureResult: Sendable {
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
    /// Callback fired if the underlying audio recorder stops unexpectedly mid-session
    public var onRecordingInterrupted: (() -> Void)?
    /// Optional injected cue handlers so AudioCaptureService stays decoupled from AppKit
    public var onPlayStartSound: (@MainActor () -> Void)?
    public var onPlayCompletionSound: (@MainActor () -> Void)?
    public var onPlayAbortSound: (@MainActor () -> Void)?

    private var audioRecorder: AVAudioRecorder?
    private var meterTimer: Timer?
    private var currentFileURL: URL?
    private var startTime: Date?

    private var consecutiveSpeechFrames: Int = 0
    private var totalSpeechFrames: Int = 0
    private var maxPeakPower: Float = -160.0
    private var maxAveragePower: Float = -160.0
    nonisolated(unsafe) private var disconnectObserver: NSObjectProtocol?

    public override init() {
        super.init()
        refreshPermissionStatus()
        installDeviceDisconnectObserver()
    }

    public init(checkPermissions: Bool) {
        super.init()
        if checkPermissions {
            refreshPermissionStatus()
        }
        installDeviceDisconnectObserver()
    }

    deinit {
        if let observer = disconnectObserver {
            NotificationCenter.default.removeObserver(observer)
        }
    }

    private func installDeviceDisconnectObserver() {
        disconnectObserver = NotificationCenter.default.addObserver(
            forName: AVCaptureDevice.wasDisconnectedNotification,
            object: nil,
            queue: .main
        ) { [weak self] notification in
            let isAudioDevice = (notification.object as? AVCaptureDevice)?.hasMediaType(.audio) ?? true
            Task { @MainActor [weak self] in
                self?.handleDeviceDisconnect(isAudioDevice: isAudioDevice)
            }
        }
    }

    public func handleDeviceDisconnected(_ device: AVCaptureDevice? = nil) {
        handleDeviceDisconnect(isAudioDevice: device?.hasMediaType(.audio) ?? true)
    }

    private func handleDeviceDisconnect(isAudioDevice: Bool) {
        guard isAudioDevice, isRecording else { return }
        cancelRecording(playAbortSound: false)
        onRecordingInterrupted?()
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
        onPlayStartSound?()
    }

    public func playCompletionSound() {
        onPlayCompletionSound?()
    }

    public func playAbortSound() {
        onPlayAbortSound?()
    }

    public func startRecording() throws {
        stopRecordingCleanup()

        let tempDir = FileManager.default.temporaryDirectory
        let fileURL = tempDir.appendingPathComponent("svaram_capture_\(UUID().uuidString).wav")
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
        guard recorder.prepareToRecord() else {
            try? FileManager.default.removeItem(at: fileURL)
            self.currentFileURL = nil
            throw NSError(
                domain: "AudioCaptureService",
                code: -1,
                userInfo: [NSLocalizedDescriptionKey: "Failed to prepare microphone capture. Check Microphone permissions in System Settings."]
            )
        }

        // Play start chime before activating recorder so start cue does not lead PCM capture
        playStartSound()

        guard recorder.record() else {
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
        let paddedData = AudioCodec.appendTrailingSilence(to: rawData, seconds: 0.25)
        return AudioCaptureResult(
            wavData: paddedData,
            duration: duration,
            hasDetectedSpeech: detected,
            peakPower: peak,
            averagePower: avg
        )
    }

    // MARK: - Forwarding Codec Entry Points
    nonisolated public static func pcmDurationSeconds(in wavData: Data) -> Double? {
        AudioCodec.pcmDurationSeconds(in: wavData)
    }

    nonisolated public static func appendTrailingSilence(to wavData: Data, seconds: Double = 0.25) -> Data {
        AudioCodec.appendTrailingSilence(to: wavData, seconds: seconds)
    }

    nonisolated public static func hasAudibleSpeech(in wavData: Data) -> Bool {
        AudioCodec.hasAudibleSpeech(in: wavData)
    }

    nonisolated public static func compressPCMToAACADTS(wavData: Data, bitrate: UInt32 = 24_000) -> Data? {
        AudioCodec.compressPCMToAACADTS(wavData: wavData, bitrate: bitrate)
    }

    public func cancelRecording(playAbortSound shouldPlaySound: Bool = true) {
        if let recorder = audioRecorder {
            recorder.stop()
        }
        if let fileURL = currentFileURL {
            try? FileManager.default.removeItem(at: fileURL)
        }
        stopRecordingCleanup()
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
        guard let recorder = audioRecorder else { return }
        guard recorder.isRecording else {
            cancelRecording(playAbortSound: false)
            onRecordingInterrupted?()
            return
        }
        recorder.updateMeters()
        if let start = startTime {
            recordingDuration = Date().timeIntervalSince(start)
        }

        let avgPower = recorder.averagePower(forChannel: 0)
        let peakPower = recorder.peakPower(forChannel: 0)

        if avgPower > maxAveragePower { maxAveragePower = avgPower }
        if peakPower > maxPeakPower { maxPeakPower = peakPower }

        let pastChimeTransient = recordingDuration >= 0.22
        let isVoiced = pastChimeTransient && (avgPower > -42.0 || peakPower > -28.0)
        if isVoiced {
            consecutiveSpeechFrames += 1
            if consecutiveSpeechFrames >= 3 {
                hasDetectedSpeech = true
                totalSpeechFrames += 1
            }
        } else {
            consecutiveSpeechFrames = 0
        }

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
