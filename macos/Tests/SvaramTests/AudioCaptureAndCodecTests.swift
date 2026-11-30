import Foundation
import Testing
import SvaramCore

@Suite("Audio Capture, WAV Codecs, VAD & AAC")
struct AudioCaptureAndCodecTests {
    @Test("WAV chunk walking ignores spoofed 'data' bytes in metadata chunks & pads 0.25s silence (BUG-09)")
    func wavChunkWalkingAndVad() {
        let zeroSamples = [Int16](repeating: 0, count: 16000)
        let oddMetadataPayload = Data("artist data track 1!".utf8)
        let oddFllrPayload = Data([0x7F, 0x7F, 0x7F])

        let silentWavWithFakeDataTag = makeSyntheticWAV(
            samples: zeroSamples,
            extraChunksBeforeData: [
                ("FLLR", oddFllrPayload),
                ("LIST", Data(repeating: 0x7F, count: 64) + oddMetadataPayload)
            ]
        )

        #expect(!AudioCaptureService.hasAudibleSpeech(in: silentWavWithFakeDataTag))

        let paddedSpoofWav = AudioCaptureService.appendTrailingSilence(to: silentWavWithFakeDataTag, seconds: 0.25)
        #expect(paddedSpoofWav.count == silentWavWithFakeDataTag.count + 8000)
        #expect(!AudioCaptureService.hasAudibleSpeech(in: paddedSpoofWav))

        let voicedSamples = (0..<16000).map { i in Int16(8000.0 * sin(2.0 * .pi * 400.0 * Double(i) / 16000.0)) }
        let voicedWavWithOddChunks = makeSyntheticWAV(
            samples: voicedSamples,
            extraChunksBeforeData: [("FLLR", oddFllrPayload), ("INFO", oddMetadataPayload)]
        )
        #expect(AudioCaptureService.hasAudibleSpeech(in: voicedWavWithOddChunks))

        let paddedVoicedWav = AudioCaptureService.appendTrailingSilence(to: voicedWavWithOddChunks)
        #expect(paddedVoicedWav.count == voicedWavWithOddChunks.count + 8000)
        let riffAfterPad = paddedVoicedWav.subdata(in: 4..<8).withUnsafeBytes {
            UInt32(littleEndian: $0.loadUnaligned(as: UInt32.self))
        }
        #expect(Int(riffAfterPad) == paddedVoicedWav.count - 8)
        #expect(AudioCaptureService.hasAudibleSpeech(in: paddedVoicedWav))

        let noiseSamples = (0..<32000).map { Int16(($0 % 300) - 150) }
        #expect(!AudioCaptureService.hasAudibleSpeech(in: makeSyntheticWAV(samples: noiseSamples)))

        let shortWav = makeSyntheticWAV(samples: [Int16](repeating: 15000, count: 400))
        #expect(!AudioCaptureService.hasAudibleSpeech(in: shortWav))
    }

    @Test("PCM duration calculation handles plain & padded WAV chunks")
    func pcmDurationCalculation() throws {
        let oneSecondSamples = (0..<16000).map { i in Int16(4000.0 * sin(2.0 * .pi * 440.0 * Double(i) / 16000.0)) }
        let plainWav = makeSyntheticWAV(samples: oneSecondSamples)
        let oddChunkWav = makeSyntheticWAV(
            samples: oneSecondSamples,
            extraChunksBeforeData: [(fourCC: "FLLR", payload: Data([1, 2, 3, 4, 5]))]
        )

        let d1 = try #require(AudioCaptureService.pcmDurationSeconds(in: plainWav))
        #expect(abs(d1 - 1.0) < 0.01)

        let d2 = try #require(AudioCaptureService.pcmDurationSeconds(in: oddChunkWav))
        #expect(abs(d2 - 1.0) < 0.01)

        #expect(AudioCaptureService.pcmDurationSeconds(in: Data("not_a_wav".utf8)) == nil)
    }

    /// Stress test (2026-11-30): with variable bitrate, quiet stretches encode to tiny frames, the
    /// provider's bitrate-based length estimate ran short, and the last second of speech was dropped
    /// ("for a cache", "macOS fourteen"). Constant bitrate keeps bytes proportional to duration.
    @Test("AAC is constant bitrate, so loud speech then silence still sizes to its full duration")
    func aacIsConstantBitrate() throws {
        let loud = (0..<16_000).map { i in Int16(9000.0 * sin(2.0 * .pi * 330.0 * Double(i) / 16000.0) + Double((i * 7919) % 2000) - 1000) }
        let quiet = [Int16](repeating: 0, count: 32_000)
        let aac = try #require(AudioCaptureService.compressPCMToAACADTS(wavData: makeSyntheticWAV(samples: loud + quiet)))
        let expectedBytes = 24_000.0 * 3.0 / 8.0
        #expect(Double(aac.count) > expectedBytes * 0.85, "got \(aac.count) bytes, expected about \(Int(expectedBytes))")
        #expect(Double(aac.count) < expectedBytes * 1.2, "got \(aac.count) bytes, expected about \(Int(expectedBytes))")
    }

    @Test("In-RAM ADTS AAC 24 kbps compression ratio, ADTS headers & error guards")
    func aacAdtsCompression() throws {
        let oneSecSine = (0..<16_000).map { i in Int16(8000.0 * sin(2.0 * .pi * 440.0 * Double(i) / 16000.0)) }
        let threeSecSine = (0..<48_000).map { i in Int16(8000.0 * sin(2.0 * .pi * 440.0 * Double(i) / 16000.0)) }
        let wav1s = makeSyntheticWAV(samples: oneSecSine)
        let wav3s = makeSyntheticWAV(samples: threeSecSine)
        let wavOddMeta = makeSyntheticWAV(
            samples: oneSecSine,
            extraChunksBeforeData: [(fourCC: "FLLR", payload: Data([1, 2, 3, 4, 5]))]
        )

        let aac1s = try #require(AudioCaptureService.compressPCMToAACADTS(wavData: wav1s))
        let aac3s = try #require(AudioCaptureService.compressPCMToAACADTS(wavData: wav3s))
        let aacOdd = try #require(AudioCaptureService.compressPCMToAACADTS(wavData: wavOddMeta))

        #expect(aac1s.count > 100 && aac1s[0] == 0xFF && (aac1s[1] & 0xF0) == 0xF0)
        #expect(Double(wav1s.count) / Double(aac1s.count) >= 6.0)
        #expect(Double(wav3s.count) / Double(aac3s.count) >= 7.0)
        #expect(aacOdd[0] == 0xFF && (aacOdd[1] & 0xF0) == 0xF0)

        #expect(AudioCaptureService.compressPCMToAACADTS(wavData: Data("not_a_wav".utf8)) == nil)
        #expect(AudioCaptureService.compressPCMToAACADTS(wavData: makeSyntheticWAV(samples: Array(oneSecSine.prefix(100)))) == nil)
    }

    @Test("AudioCaptureService sound cue injection, idle disconnect & stop guards")
    @MainActor
    func audioCaptureServiceLifecycleAndSoundCues() {
        let audio = AudioCaptureService(checkPermissions: false)
        var events: [String] = []
        audio.onPlayStartSound = { events.append("start") }
        audio.onPlayCompletionSound = { events.append("complete") }
        audio.onPlayAbortSound = { events.append("abort") }

        audio.playStartSound()
        audio.playCompletionSound()
        audio.playAbortSound()
        #expect(events == ["start", "complete", "abort"])

        #expect(SoundCuePlayer.startSoundName == "Tink")
        #expect(SoundCuePlayer.completionSoundName == "Tink")
        #expect(SoundCuePlayer.abortSoundName == "Pop")

        var interruptedCount = 0
        audio.onRecordingInterrupted = { interruptedCount += 1 }
        audio.handleDeviceDisconnected(nil)
        #expect(interruptedCount == 0)

        #expect(!audio.isRecording)
        #expect(audio.stopRecording() == nil)
        audio.cancelRecording(playAbortSound: false)
        #expect(!audio.isRecording)
    }
}
