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

class AudioCaptureService {

    companion object {
        const val SAMPLE_RATE = 16000
        const val CHANNEL_CONFIG = AudioFormat.CHANNEL_IN_MONO
        const val AUDIO_FORMAT = AudioFormat.ENCODING_PCM_16BIT
        private const val NOISE_FLOOR_DB = -50.0f
        private const val TARGET_SNR = 30.0f

        fun getAudioMimeType(data: ByteArray): String {
            if (data.size >= 4 && data[0] == 'R'.code.toByte() && data[1] == 'I'.code.toByte()) {
                return "audio/wav"
            }
            return "audio/aac"
        }
    }

    private var audioRecord: AudioRecord? = null
    @Volatile
    var isRecording = false
        private set

    @Volatile
    var hasDetectedSpeech = false
        private set

    @Volatile
    var recordingStartTime: Long = 0L
        private set

    var onSilenceTimeout: (() -> Unit)? = null

    private var recordJob: Job? = null
    private var backgroundAudioLevelDB = NOISE_FLOOR_DB

    private val _amplitude = MutableStateFlow(0f)
    val amplitude: StateFlow<Float> = _amplitude.asStateFlow()

    // 5-bar normalized waveform values for Svaram pill UI
    private val _waveformBars = MutableStateFlow(listOf(0.15f, 0.25f, 0.4f, 0.25f, 0.15f))
    val waveformBars: StateFlow<List<Float>> = _waveformBars.asStateFlow()

    private val pcmOutputStream = ByteArrayOutputStream()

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

            audioRecord = recorder
            pcmOutputStream.reset()
            recorder.startRecording()
            isRecording = true
            hasDetectedSpeech = false
            recordingStartTime = System.currentTimeMillis()

            recordJob = scope.launch(Dispatchers.IO) {
                try {
                    android.os.Process.setThreadPriority(android.os.Process.THREAD_PRIORITY_URGENT_AUDIO)
                } catch (_: Exception) {}
                val buffer = ByteArray(bufferSize)
                var tick = 0
                var consecutiveSpeechTicks = 0
                while (isActive && isRecording) {
                    val bytesRead = audioRecord?.read(buffer, 0, buffer.size) ?: 0
                    if (bytesRead > 0) {
                        pcmOutputStream.write(buffer, 0, bytesRead)
                        val level = calculateNormalizedLevel(buffer, bytesRead)
                        _amplitude.value = level

                        if (level > 0.18f) {
                            consecutiveSpeechTicks++
                            if (consecutiveSpeechTicks >= 3) {
                                hasDetectedSpeech = true
                            }
                        } else {
                            consecutiveSpeechTicks = 0
                        }

                        val elapsed = System.currentTimeMillis() - recordingStartTime
                        if (elapsed >= 4000L && !hasDetectedSpeech) {
                            onSilenceTimeout?.invoke()
                            break
                        }

                        tick++
                        if (tick % 2 == 0) {
                            // Update dynamic 5-bar waveform levels matching macOS animation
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

    fun stopRecording(): ByteArray {
        isRecording = false
        recordJob?.cancel()
        try {
            audioRecord?.stop()
            audioRecord?.release()
        } catch (_: Exception) {}
        audioRecord = null
        _amplitude.value = 0f
        _waveformBars.value = listOf(0.15f, 0.25f, 0.4f, 0.25f, 0.15f)

        val pcmData = pcmOutputStream.toByteArray()
        val aac = AacEncoder.encodePcmToAac(pcmData, SAMPLE_RATE, 1)
        return if (aac.isNotEmpty()) aac else WavEncoder.encodePcmToWav(pcmData, SAMPLE_RATE, 1, 16)
    }

    fun cancelRecording() {
        isRecording = false
        recordJob?.cancel()
        try {
            audioRecord?.stop()
            audioRecord?.release()
        } catch (_: Exception) {}
        audioRecord = null
        pcmOutputStream.reset()
        _amplitude.value = 0f
        _waveformBars.value = listOf(0.15f, 0.25f, 0.4f, 0.25f, 0.15f)
    }

    /**
     * Calculates VoiceRecorder meterValue RMS decibel formula
     */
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
