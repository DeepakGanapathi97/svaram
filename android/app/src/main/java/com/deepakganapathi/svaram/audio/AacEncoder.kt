package com.deepakganapathi.svaram.audio

import android.media.MediaCodec
import android.media.MediaCodecInfo
import android.media.MediaFormat
import java.io.ByteArrayOutputStream

/**
 * High-performance, in-RAM AAC-LC encoder with ADTS framing.
 * Encodes 16 kHz 16-bit mono PCM into standard ADTS AAC at 24 kbps,
 * matching macOS Svaram AVAudioConverter compression and reducing cellular
 * upload payload sizes by > 90% compared to uncompressed WAV.
 */
object AacEncoder {
    private const val MIME_TYPE = "audio/mp4a-latm"
    private const val BIT_RATE = 24000 // 24 kbps
    private const val TIMEOUT_US = 10000L

    fun encodePcmToAac(pcmData: ByteArray, sampleRate: Int = 16000, channelCount: Int = 1): ByteArray {
        if (pcmData.isEmpty()) return ByteArray(0)

        val outputStream = ByteArrayOutputStream()
        var codec: MediaCodec? = null

        try {
            val format = MediaFormat.createAudioFormat(MIME_TYPE, sampleRate, channelCount).apply {
                setInteger(MediaFormat.KEY_AAC_PROFILE, MediaCodecInfo.CodecProfileLevel.AACObjectLC)
                setInteger(MediaFormat.KEY_BIT_RATE, BIT_RATE)
                setInteger(MediaFormat.KEY_MAX_INPUT_SIZE, 16384)
            }

            codec = MediaCodec.createEncoderByType(MIME_TYPE)
            codec.configure(format, null, null, MediaCodec.CONFIGURE_FLAG_ENCODE)
            codec.start()

            val bufferInfo = MediaCodec.BufferInfo()
            var pcmOffset = 0
            var isInputDone = false

            while (true) {
                if (!isInputDone) {
                    val inputBufferIndex = codec.dequeueInputBuffer(TIMEOUT_US)
                    if (inputBufferIndex >= 0) {
                        val inputBuffer = codec.getInputBuffer(inputBufferIndex) ?: continue
                        inputBuffer.clear()

                        val remaining = pcmData.size - pcmOffset
                        val bytesToCopy = Math.min(inputBuffer.remaining(), remaining)

                        if (bytesToCopy > 0) {
                            inputBuffer.put(pcmData, pcmOffset, bytesToCopy)
                            pcmOffset += bytesToCopy
                            codec.queueInputBuffer(inputBufferIndex, 0, bytesToCopy, 0L, 0)
                        } else {
                            codec.queueInputBuffer(inputBufferIndex, 0, 0, 0L, MediaCodec.BUFFER_FLAG_END_OF_STREAM)
                            isInputDone = true
                        }
                    }
                }

                val outputBufferIndex = codec.dequeueOutputBuffer(bufferInfo, TIMEOUT_US)
                if (outputBufferIndex >= 0) {
                    if ((bufferInfo.flags and MediaCodec.BUFFER_FLAG_CODEC_CONFIG) != 0) {
                        codec.releaseOutputBuffer(outputBufferIndex, false)
                        continue
                    }

                    if (bufferInfo.size > 0) {
                        val outputBuffer = codec.getOutputBuffer(outputBufferIndex) ?: continue
                        outputBuffer.position(bufferInfo.offset)
                        outputBuffer.limit(bufferInfo.offset + bufferInfo.size)

                        val packetSize = bufferInfo.size + 7
                        val adtsHeader = ByteArray(7)
                        addAdtsHeader(adtsHeader, packetSize, sampleRate, channelCount)

                        outputStream.write(adtsHeader)
                        val outBytes = ByteArray(bufferInfo.size)
                        outputBuffer.get(outBytes)
                        outputStream.write(outBytes)
                    }

                    codec.releaseOutputBuffer(outputBufferIndex, false)

                    if ((bufferInfo.flags and MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) {
                        break
                    }
                } else if (outputBufferIndex == MediaCodec.INFO_TRY_AGAIN_LATER && isInputDone) {
                    break
                }
            }
        } catch (e: Exception) {
            e.printStackTrace()
            return ByteArray(0)
        } finally {
            try {
                codec?.stop()
                codec?.release()
            } catch (_: Exception) {}
        }

        val result = outputStream.toByteArray()
        return if (result.isNotEmpty()) result else ByteArray(0)
    }

    internal fun addAdtsHeader(packet: ByteArray, packetLen: Int, sampleRate: Int, channelCount: Int) {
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
        val profile = 2 // AAC LC

        packet[0] = 0xFF.toByte()
        packet[1] = 0xF9.toByte()
        packet[2] = (((profile - 1) shl 6) + (freqIdx shl 2) + (channelCount shr 2)).toByte()
        packet[3] = (((channelCount and 3) shl 6) + (packetLen shr 11)).toByte()
        packet[4] = ((packetLen and 0x7FF) shr 3).toByte()
        packet[5] = (((packetLen and 7) shl 5) + 0x1F).toByte()
        packet[6] = 0xFC.toByte()
    }
}
