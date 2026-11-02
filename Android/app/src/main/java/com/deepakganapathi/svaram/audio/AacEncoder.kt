package com.deepakganapathi.svaram.audio

import android.media.MediaCodec
import android.media.MediaCodecInfo
import android.media.MediaFormat
import java.io.ByteArrayOutputStream
import java.nio.ByteBuffer

/**
 * Encodes raw 16-bit PCM audio to AAC LC in ADTS container format using Android's MediaCodec.
 * Generates self-contained 7-byte ADTS headers per frame for fast server-side duration sniffing (AND-02).
 */
class AacEncoder(
    private val sampleRate: Int = 16000,
    private val bitRate: Int = 24000,
    private val channels: Int = 1
) {
    private var mediaCodec: MediaCodec? = null
    private val outputStream = ByteArrayOutputStream()
    private val bufferInfo = MediaCodec.BufferInfo()
    private var isConfigured = false

    var frameCount: Int = 0
        private set

    val durationSeconds: Double
        get() = frameCount * 1024.0 / sampleRate.toDouble()

    fun start() {
        val format = MediaFormat.createAudioFormat(MediaFormat.MIMETYPE_AUDIO_AAC, sampleRate, channels).apply {
            setInteger(MediaFormat.KEY_AAC_PROFILE, MediaCodecInfo.CodecProfileLevel.AACObjectLC)
            setInteger(MediaFormat.KEY_BIT_RATE, bitRate)
            setInteger(MediaFormat.KEY_MAX_INPUT_SIZE, 16384)
        }

        val codec = MediaCodec.createEncoderByType(MediaFormat.MIMETYPE_AUDIO_AAC)
        codec.configure(format, null, null, MediaCodec.CONFIGURE_FLAG_ENCODE)
        codec.start()

        this.mediaCodec = codec
        this.outputStream.reset()
        this.frameCount = 0
        this.isConfigured = true
    }

    fun encodePcm(pcmData: ByteArray, length: Int, isEndOfStream: Boolean = false) {
        val codec = mediaCodec ?: return
        if (!isConfigured) return

        var offset = 0
        while (offset < length) {
            val inputBufferIndex = codec.dequeueInputBuffer(10_000)
            if (inputBufferIndex >= 0) {
                val inputBuffer: ByteBuffer? = codec.getInputBuffer(inputBufferIndex)
                if (inputBuffer != null) {
                    inputBuffer.clear()
                    val toCopy = Math.min(length - offset, inputBuffer.remaining())
                    inputBuffer.put(pcmData, offset, toCopy)
                    offset += toCopy

                    val flags = if (isEndOfStream && offset >= length) MediaCodec.BUFFER_FLAG_END_OF_STREAM else 0
                    codec.queueInputBuffer(inputBufferIndex, 0, toCopy, 0, flags)
                }
            } else {
                drainOutput(false)
            }
        }

        drainOutput(false)
    }

    private fun drainOutput(endOfStream: Boolean) {
        val codec = mediaCodec ?: return

        while (true) {
            val outputBufferIndex = codec.dequeueOutputBuffer(bufferInfo, if (endOfStream) 10_000 else 0)
            if (outputBufferIndex == MediaCodec.INFO_TRY_AGAIN_LATER) {
                if (!endOfStream) break else break
            } else if (outputBufferIndex >= 0) {
                val outputBuffer = codec.getOutputBuffer(outputBufferIndex)
                if (outputBuffer != null && bufferInfo.flags and MediaCodec.BUFFER_FLAG_CODEC_CONFIG == 0 && bufferInfo.size > 0) {
                    val packetLength = bufferInfo.size + 7
                    val adtsHeader = createAdtsHeader(packetLength, sampleRate, channels)
                    outputStream.write(adtsHeader)

                    val chunk = ByteArray(bufferInfo.size)
                    outputBuffer.position(bufferInfo.offset)
                    outputBuffer.limit(bufferInfo.offset + bufferInfo.size)
                    outputBuffer.get(chunk)
                    outputStream.write(chunk)

                    frameCount++
                }

                codec.releaseOutputBuffer(outputBufferIndex, false)
                if (bufferInfo.flags and MediaCodec.BUFFER_FLAG_END_OF_STREAM != 0) {
                    break
                }
            }
        }
    }

    fun stopAndGetAac(): ByteArray {
        val codec = mediaCodec ?: return outputStream.toByteArray()
        try {
            val inputIndex = codec.dequeueInputBuffer(10_000)
            if (inputIndex >= 0) {
                codec.queueInputBuffer(inputIndex, 0, 0, 0, MediaCodec.BUFFER_FLAG_END_OF_STREAM)
            }
            drainOutput(true)
            codec.stop()
            codec.release()
        } catch (_: Exception) {}

        mediaCodec = null
        isConfigured = false
        return outputStream.toByteArray()
    }

    companion object {
        /**
         * Builds a standard 7-byte ADTS header for AAC LC streaming.
         */
        fun createAdtsHeader(packetLength: Int, sampleRate: Int = 16000, channels: Int = 1): ByteArray {
            val freqIdx = when (sampleRate) {
                96000 -> 0
                88200 -> 1
                64000 -> 2
                48000 -> 3
                44100 -> 4
                32000 -> 5
                24000 -> 6
                22050 -> 7
                16000 -> 8
                12000 -> 9
                11025 -> 10
                8000 -> 11
                7350 -> 12
                else -> 8
            }
            val profile = 2 // AAC LC = 2 (in ADTS: profile - 1 = 1)
            val chanCfg = channels

            val packet = ByteArray(7)
            packet[0] = 0xFF.toByte()
            packet[1] = 0xF1.toByte() // 0xFFF syncword, MPEG-4, no CRC
            packet[2] = (((profile - 1) shl 6) or (freqIdx shl 2) or (chanCfg shr 2)).toByte()
            packet[3] = (((chanCfg and 3) shl 6) or ((packetLength shr 11) and 0x03)).toByte()
            packet[4] = ((packetLength shr 3) and 0xFF).toByte()
            packet[5] = (((packetLength and 7) shl 5) or 0x1F).toByte()
            packet[6] = 0xFC.toByte()
            return packet
        }
    }
}
