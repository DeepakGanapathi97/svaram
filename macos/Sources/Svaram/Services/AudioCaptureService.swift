import Foundation
import AVFoundation
import AudioToolbox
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
    /// Callback fired if the underlying audio recorder stops unexpectedly mid-session
    public var onRecordingInterrupted: (() -> Void)?

    private var audioRecorder: AVAudioRecorder?
    private var meterTimer: Timer?
    private var currentFileURL: URL?
    private var startTime: Date?

    private var consecutiveSpeechFrames: Int = 0
    private var totalSpeechFrames: Int = 0
    private var maxPeakPower: Float = -160.0
    private var maxAveragePower: Float = -160.0
    private lazy var cachedStartSound: NSSound? = NSSound(named: "Tink")
    private lazy var cachedCompletionSound: NSSound? = NSSound(named: "Tink")
    private lazy var cachedAbortSound: NSSound? = NSSound(named: "Pop")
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
            let device = notification.object as? AVCaptureDevice
            Task { @MainActor [weak self] in
                self?.handleDeviceDisconnected(device)
            }
        }
    }

    public func handleDeviceDisconnected(_ device: AVCaptureDevice? = nil) {
        if let device, !device.hasMediaType(.audio) {
            return
        }
        guard isRecording else { return }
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
        let sound = cachedStartSound ?? NSSound(named: "Tink")
        sound?.volume = 0.45
        sound?.stop()
        sound?.play()
    }

    public func playCompletionSound() {
        let sound = cachedCompletionSound ?? NSSound(named: "Tink")
        sound?.volume = 0.65
        sound?.stop()
        sound?.play()
    }

    public func playAbortSound() {
        let sound = cachedAbortSound ?? NSSound(named: "Pop")
        sound?.volume = 0.65
        sound?.stop()
        sound?.play()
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
        let paddedData = Self.appendTrailingSilence(to: rawData, seconds: 0.25)
        return AudioCaptureResult(
            wavData: paddedData,
            duration: duration,
            hasDetectedSpeech: detected,
            peakPower: peak,
            averagePower: avg
        )
    }

    /// Walks RIFF/WAVE subchunks starting at byte offset 12 to accurately locate the named chunk header.
    nonisolated private static func findChunk(fourCC: String, in wavData: Data) -> (sizeOffset: Int, payloadOffset: Int, payloadSize: Int)? {
        guard wavData.count >= 44 else { return nil }
        guard wavData.subdata(in: 0..<4) == Data("RIFF".utf8),
              wavData.subdata(in: 8..<12) == Data("WAVE".utf8) else {
            return nil
        }

        let targetTag = Data(fourCC.utf8)
        var offset = 12
        while offset + 8 <= wavData.count {
            let chunkId = wavData.subdata(in: offset..<(offset + 4))
            let b0 = UInt32(wavData[offset + 4])
            let b1 = UInt32(wavData[offset + 5]) << 8
            let b2 = UInt32(wavData[offset + 6]) << 16
            let b3 = UInt32(wavData[offset + 7]) << 24
            let chunkSize = Int(b0 | b1 | b2 | b3)

            if chunkId == targetTag {
                return (sizeOffset: offset + 4, payloadOffset: offset + 8, payloadSize: chunkSize)
            }

            let paddedSize = chunkSize + (chunkSize & 1)
            let nextOffset = offset + 8 + paddedSize
            guard nextOffset > offset, nextOffset <= wavData.count else { break }
            offset = nextOffset
        }

        return nil
    }

    /// Walks RIFF/WAVE subchunks starting at byte offset 12 to accurately locate the "data" chunk header.
    nonisolated private static func findDataChunk(in wavData: Data) -> (sizeOffset: Int, payloadOffset: Int, payloadSize: Int)? {
        if let found = findChunk(fourCC: "data", in: wavData) {
            return found
        }
        guard wavData.count >= 44 else { return nil }
        let dataTag = Data("data".utf8)
        // Fallback search after RIFF/WAVE header if subchunk size was malformed
        if let dataRange = wavData.range(of: dataTag, options: [], in: 12..<wavData.count),
           dataRange.upperBound + 4 <= wavData.count {
            let sizeOffset = dataRange.upperBound
            let payloadOffset = sizeOffset + 4
            return (sizeOffset: sizeOffset, payloadOffset: payloadOffset, payloadSize: wavData.count - payloadOffset)
        }
        return nil
    }

    /// Estimates PCM WAV audio duration in seconds without touching hardware/AVAudioPlayer.
    nonisolated public static func pcmDurationSeconds(in wavData: Data) -> Double? {
        guard let dataChunk = findDataChunk(in: wavData) else { return nil }
        var byteRate = 32000 // Default 16kHz mono 16-bit PCM (16000 * 1 * 2)
        if let fmtChunk = findChunk(fourCC: "fmt ", in: wavData),
           fmtChunk.payloadSize >= 12,
           fmtChunk.payloadOffset + 12 <= wavData.count {
            let p = fmtChunk.payloadOffset
            let b0 = UInt32(wavData[p + 8])
            let b1 = UInt32(wavData[p + 9]) << 8
            let b2 = UInt32(wavData[p + 10]) << 16
            let b3 = UInt32(wavData[p + 11]) << 24
            let parsedRate = Int(b0 | b1 | b2 | b3)
            if parsedRate > 0 {
                byteRate = parsedRate
            }
        }
        let availableBytes = max(0, min(dataChunk.payloadSize, wavData.count - dataChunk.payloadOffset))
        return Double(availableBytes) / Double(byteRate)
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

    /// Encodes 16-bit linear PCM WAV buffers into compact 24 kbps ADTS AAC (`audio/aac`) in RAM (~9-10x smaller payload).
    /// Returns `nil` for non-PCM or malformed data so callers can safely fall back to uploading raw WAV.
    nonisolated public static func compressPCMToAACADTS(wavData: Data, bitrate: UInt32 = 24_000) -> Data? {
        guard let dataChunk = findDataChunk(in: wavData),
              dataChunk.payloadOffset >= 44,
              dataChunk.payloadOffset < wavData.count else {
            return nil
        }

        var audioFormat: UInt16 = 1
        var channels: UInt32 = 1
        var sampleRate: Double = 16_000.0
        var bitsPerSample: UInt16 = 16

        if let fmtChunk = findChunk(fourCC: "fmt ", in: wavData),
           fmtChunk.payloadSize >= 16,
           fmtChunk.payloadOffset + 16 <= wavData.count {
            let p = fmtChunk.payloadOffset
            audioFormat = UInt16(wavData[p]) | (UInt16(wavData[p + 1]) << 8)
            channels = UInt32(UInt16(wavData[p + 2]) | (UInt16(wavData[p + 3]) << 8))
            let sr = UInt32(wavData[p + 4]) |
                     (UInt32(wavData[p + 5]) << 8) |
                     (UInt32(wavData[p + 6]) << 16) |
                     (UInt32(wavData[p + 7]) << 24)
            if sr > 0 {
                sampleRate = Double(sr)
            }
            bitsPerSample = UInt16(wavData[p + 14]) | (UInt16(wavData[p + 15]) << 8)
        }

        // Only encode standard 16-bit mono/stereo linear PCM (IEEE float or non-16-bit formats fall back cleanly)
        guard audioFormat == 1,
              (1...2).contains(channels),
              bitsPerSample == 16,
              sampleRate >= 8_000 else {
            return nil
        }

        let pcmOffset = dataChunk.payloadOffset
        let rawPcmCount = max(0, min(dataChunk.payloadSize, wavData.count - pcmOffset))
        let bytesPerFrame = Int(channels * 2)
        let pcmCount = rawPcmCount - (rawPcmCount % bytesPerFrame)
        guard pcmCount >= bytesPerFrame * 400 else { return nil }

        var inDesc = AudioStreamBasicDescription(
            mSampleRate: sampleRate,
            mFormatID: kAudioFormatLinearPCM,
            mFormatFlags: kAudioFormatFlagIsSignedInteger | kAudioFormatFlagIsPacked,
            mBytesPerPacket: UInt32(bytesPerFrame),
            mFramesPerPacket: 1,
            mBytesPerFrame: UInt32(bytesPerFrame),
            mChannelsPerFrame: channels,
            mBitsPerChannel: 16,
            mReserved: 0
        )

        var outDesc = AudioStreamBasicDescription(
            mSampleRate: sampleRate,
            mFormatID: kAudioFormatMPEG4AAC,
            mFormatFlags: 0,
            mBytesPerPacket: 0,
            mFramesPerPacket: 1024,
            mBytesPerFrame: 0,
            mChannelsPerFrame: channels,
            mBitsPerChannel: 0,
            mReserved: 0
        )

        final class MemoryAACBuffer {
            var data = Data()
        }

        let sink = MemoryAACBuffer()
        sink.data.reserveCapacity(max(4096, pcmCount / 8))
        let clientData = Unmanaged.passUnretained(sink).toOpaque()

        let readProc: AudioFile_ReadProc = { _, _, _, _, _ in
            OSStatus(kAudioFilePositionError)
        }
        let writeProc: AudioFile_WriteProc = { ctx, inPosition, requestCount, buffer, actualCount -> OSStatus in
            guard inPosition >= 0, requestCount >= 0 else { return OSStatus(kAudioFilePositionError) }
            let storage = Unmanaged<MemoryAACBuffer>.fromOpaque(ctx).takeUnretainedValue()
            let pos = Int(inPosition)
            let count = Int(requestCount)
            if pos == storage.data.count {
                storage.data.append(buffer.assumingMemoryBound(to: UInt8.self), count: count)
            } else if pos < storage.data.count {
                let end = pos + count
                if end > storage.data.count {
                    storage.data.append(Data(count: end - storage.data.count))
                }
                let src = UnsafeRawBufferPointer(start: buffer, count: count)
                storage.data.replaceSubrange(pos..<end, with: src)
            } else {
                storage.data.append(Data(count: pos - storage.data.count))
                storage.data.append(buffer.assumingMemoryBound(to: UInt8.self), count: count)
            }
            actualCount.pointee = requestCount
            return noErr
        }
        let getSizeProc: AudioFile_GetSizeProc = { ctx -> Int64 in
            Int64(Unmanaged<MemoryAACBuffer>.fromOpaque(ctx).takeUnretainedValue().data.count)
        }
        let setSizeProc: AudioFile_SetSizeProc = { ctx, newSize -> OSStatus in
            guard newSize >= 0 else { return OSStatus(kAudioFilePositionError) }
            let storage = Unmanaged<MemoryAACBuffer>.fromOpaque(ctx).takeUnretainedValue()
            let target = Int(newSize)
            if target < storage.data.count {
                storage.data.removeSubrange(target..<storage.data.count)
            } else if target > storage.data.count {
                storage.data.append(Data(count: target - storage.data.count))
            }
            return noErr
        }

        return withExtendedLifetime(sink) {
            var audioFileID: AudioFileID?
            let initStatus = AudioFileInitializeWithCallbacks(
                clientData,
                readProc,
                writeProc,
                getSizeProc,
                setSizeProc,
                kAudioFileAAC_ADTSType,
                &outDesc,
                AudioFileFlags(rawValue: 0),
                &audioFileID
            )
            guard initStatus == noErr, let afID = audioFileID else {
                return nil
            }

            var extFile: ExtAudioFileRef?
            let wrapStatus = ExtAudioFileWrapAudioFileID(afID, true, &extFile)
            guard wrapStatus == noErr, let ext = extFile else {
                AudioFileClose(afID)
                return nil
            }

            let fmtStatus = ExtAudioFileSetProperty(
                ext,
                kExtAudioFileProperty_ClientDataFormat,
                UInt32(MemoryLayout<AudioStreamBasicDescription>.size),
                &inDesc
            )
            guard fmtStatus == noErr else {
                ExtAudioFileDispose(ext)
                AudioFileClose(afID)
                return nil
            }

            var converter: AudioConverterRef?
            var convSize = UInt32(MemoryLayout<AudioConverterRef?>.size)
            if ExtAudioFileGetProperty(ext, kExtAudioFileProperty_AudioConverter, &convSize, &converter) == noErr,
               let conv = converter {
                var targetBitrate = bitrate
                AudioConverterSetProperty(conv, kAudioConverterEncodeBitRate, UInt32(MemoryLayout<UInt32>.size), &targetBitrate)
                var quality = UInt32(kAudioConverterQuality_High)
                AudioConverterSetProperty(conv, kAudioConverterCodecQuality, UInt32(MemoryLayout<UInt32>.size), &quality)
            }

            let totalFrames = UInt32(pcmCount / bytesPerFrame)
            let writeStatus: OSStatus = wavData.withUnsafeBytes { rawBuffer in
                guard let basePtr = rawBuffer.baseAddress else { return OSStatus(kAudioFileUnspecifiedError) }
                let pcmPtr = UnsafeMutableRawPointer(mutating: basePtr.advanced(by: pcmOffset))
                var bufferList = AudioBufferList(
                    mNumberBuffers: 1,
                    mBuffers: AudioBuffer(
                        mNumberChannels: channels,
                        mDataByteSize: UInt32(pcmCount),
                        mData: pcmPtr
                    )
                )
                return ExtAudioFileWrite(ext, totalFrames, &bufferList)
            }

            ExtAudioFileDispose(ext)
            AudioFileClose(afID)

            guard writeStatus == noErr,
                  sink.data.count > 16,
                  sink.data[0] == 0xFF,
                  (sink.data[1] & 0xF0) == 0xF0 else {
                return nil
            }
            return sink.data
        }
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

        // Speech detection heuristics:
        // Skip first ~220ms start-chime transient so speaker bleed never falsely trips speech detection.
        // Calibrated at -42 dB avg / -28 dB peak so softer voices & distant built-in mics register cleanly.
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
