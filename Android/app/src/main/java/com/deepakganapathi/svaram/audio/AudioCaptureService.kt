package com.deepakganapathi.svaram.audio

import android.annotation.SuppressLint
import android.media.AudioFormat
import android.media.AudioRecord
import android.media.MediaRecorder
import kotlinx.coroutines.*
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import java.io.ByteArrayOutputStream
import java.nio.ByteBuffer
import java.nio.ByteOrder

data class AudioCaptureResult(
    val audioData: ByteArray,
    val durationSeconds: Double,
    val mimeType: String,
    val filename: String
)

class AudioCaptureService {

    companion object {
        const val SAMPLE_RATE = 16000
        const val CHANNEL_CONFIG = AudioFormat.CHANNEL_IN_MONO
        const val AUDIO_FORMAT = AudioFormat.ENCODING_PCM_16BIT
        const val MIN_DURATION_SECONDS = 0.6
        const val WARNING_DURATION_SECONDS = 570.0 // 9m 30s
        const val MAX_DURATION_SECONDS = 600.0 // 10m
        private const val NOISE_FLOOR_DB = -50.0f
        private const val TARGET_SNR = 30.0f
    }

    private var audioRecord: AudioRecord? = null
    @Volatile
    var isRecording = false
        private set

    private var recordJob: Job? = null
    private var aacEncoder: AacEncoder? = null
    private val pcmOutputStream = ByteArrayOutputStream()
    private var captureStartTime: Long = 0L
    private var warningTriggered = false
    private var backgroundAudioLevelDB = NOISE_FLOOR_DB

    private val _amplitude = MutableStateFlow(0f)
    val amplitude: StateFlow<Float> = _amplitude.asStateFlow()

    // 5-bar normalized waveform values for Svaram pill UI
    private val _waveformBars = MutableStateFlow(listOf(0.15f, 0.25f, 0.4f, 0.25f, 0.15f))
    val waveformBars: StateFlow<List<Float>> = _waveformBars.asStateFlow()

    private val _recordingDuration = MutableStateFlow(0.0)
    val recordingDuration: StateFlow<Double> = _recordingDuration.asStateFlow()

    var onDurationWarning: (() -> Unit)? = null
    var onMaxDurationReached: (() -> Unit)? = null

    @SuppressLint("MissingPermission")
    fun startRecording(scope: CoroutineScope): Boolean {
        if (isRecording) return true
        val bufferSize = Math.max(
            AudioRecord.getMinBufferSize(SAMPLE_RATE, CHANNEL_CONFIG, AUDIO_FORMAT),
            2048
        )

        return try {
            val recorder = AudioRecord(
                MediaRecorder.AudioSource.MIC,
                SAMPLE_RATE,
                CHANNEL_CONFIG,
                AUDIO_FORMAT,
                bufferSize
            )
            if (recorder.state != AudioRecord.STATE_INITIALIZED) {
                recorder.release()
                return false
            }

            // AND-02: Configure AAC encoder; fall back to PCM if encoder is unavailable
            aacEncoder = try {
                AacEncoder(SAMPLE_RATE, 24000, 1).apply { start() }
            } catch (e: Exception) {
                android.util.Log.w("AudioCaptureService", "MediaCodec AAC unavailable, falling back to WAV", e)
                null
            }

            audioRecord = recorder
            pcmOutputStream.reset()
            captureStartTime = System.currentTimeMillis()
            warningTriggered = false
            _recordingDuration.value = 0.0

            recorder.startRecording()
            isRecording = true

            recordJob = scope.launch(Dispatchers.IO) {
                val buffer = ByteArray(bufferSize)
                var tick = 0
                while (isActive && isRecording) {
                    val bytesRead = audioRecord?.read(buffer, 0, buffer.size) ?: 0
                    if (bytesRead > 0) {
                        if (aacEncoder != null) {
                            aacEncoder?.encodePcm(buffer, bytesRead, false)
                        } else {
                            pcmOutputStream.write(buffer, 0, bytesRead)
                        }

                        val elapsedSec = (System.currentTimeMillis() - captureStartTime) / 1000.0
                        _recordingDuration.value = elapsedSec

                        // 30-second warning before 10-minute cap (BUG-10)
                        if (elapsedSec >= WARNING_DURATION_SECONDS && !warningTriggered) {
                            warningTriggered = true
                            onDurationWarning?.invoke()
                        }

                        // 10-minute maximum cap
                        if (elapsedSec >= MAX_DURATION_SECONDS) {
                            onMaxDurationReached?.invoke()
                            break
                        }

                        val level = calculateNormalizedLevel(buffer, bytesRead)
                        _amplitude.value = level

                        tick++
                        if (tick % 2 == 0) {
                            val b1 = (level * 0.7f + 0.1f).coerceIn(0.1f, 1.0f)
                            val b2 = (level * 0.95f + 0.15f).coerceIn(0.15f, 1.0f)
                            val b3 = (level * 1.2f + 0.2f).coerceIn(0.2f, 1.0f)
                            val b4 = (level * 0.85f + 0.15f).coerceIn(0.15f, 1.0f)
                            val b5 = (level * 0.65f + 0.1f).coerceIn(0.1f, 1.0f)
                            _waveformBars.value = listOf(b1, b2, b3, b4, b5)
                        }
                    }
                }
            }
            true
        } catch (e: Exception) {
            e.printStackTrace()
            isRecording = false
            false
        }
    }

    suspend fun stopRecording(): AudioCaptureResult {
        isRecording = false
        // BUG-24: cancelAndJoin ensures the last buffer of audio is read before stopping
        recordJob?.cancelAndJoin()
        recordJob = null

        try {
            audioRecord?.stop()
            audioRecord?.release()
        } catch (_: Exception) {}
        audioRecord = null
        _amplitude.value = 0f
        _waveformBars.value = listOf(0.15f, 0.25f, 0.4f, 0.25f, 0.15f)

        val duration = Math.max(0.0, (System.currentTimeMillis() - captureStartTime) / 1000.0)

        return if (aacEncoder != null) {
            val aacData = aacEncoder!!.stopAndGetAac()
            val finalDuration = Math.max(duration, aacEncoder!!.durationSeconds)
            aacEncoder = null
            AudioCaptureResult(
                audioData = aacData,
                durationSeconds = finalDuration,
                mimeType = "audio/aac",
                filename = "recording.aac"
            )
        } else {
            val pcmData = pcmOutputStream.toByteArray()
            val wavData = WavEncoder.encodePcmToWav(pcmData, SAMPLE_RATE, 1, 16)
            AudioCaptureResult(
                audioData = wavData,
                durationSeconds = duration,
                mimeType = "audio/wav",
                filename = "recording.wav"
            )
        }
    }

    fun cancelRecording() {
        isRecording = false
        recordJob?.cancel()
        recordJob = null
        try {
            audioRecord?.stop()
            audioRecord?.release()
        } catch (_: Exception) {}
        audioRecord = null
        aacEncoder = null
        pcmOutputStream.reset()
        _amplitude.value = 0f
        _waveformBars.value = listOf(0.15f, 0.25f, 0.4f, 0.25f, 0.15f)
    }

    private fun calculateNormalizedLevel(buffer: ByteArray, bytesRead: Int): Float {
        if (bytesRead <= 0) return 0.0f
        val sampleCount = bytesRead / 2
        val bb = ByteBuffer.wrap(buffer, 0, bytesRead).order(ByteOrder.LITTLE_ENDIAN)

        var sumSquares = 0.0
        for (i in 0 until sampleCount) {
            val norm = bb.short / 32767.0
            sumSquares += norm * norm
        }

        val rms = Math.sqrt(sumSquares / sampleCount)
        val db = Math.log10(rms + 1.0E-9) * 20.0
        if (db < backgroundAudioLevelDB) {
            backgroundAudioLevelDB = Math.max(NOISE_FLOOR_DB, db.toFloat())
        }
        return Math.max(0.0f, Math.min(1.0f, ((db - backgroundAudioLevelDB) / TARGET_SNR).toFloat()))
    }
}
