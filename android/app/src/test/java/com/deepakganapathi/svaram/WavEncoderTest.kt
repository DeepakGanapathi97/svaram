package com.deepakganapathi.svaram

import com.deepakganapathi.svaram.audio.WavEncoder
import org.junit.Assert.assertEquals
import org.junit.Test
import java.nio.ByteBuffer
import java.nio.ByteOrder

class WavEncoderTest {

    @Test
    fun testWavHeaderFormat() {
        val sampleRate = 16000
        val channels = 1
        val bitsPerSample = 16
        val pcmData = ByteArray(32000) // 1 second of audio

        val wavData = WavEncoder.encodePcmToWav(
            pcmData = pcmData,
            sampleRate = sampleRate,
            channels = channels,
            bitsPerSample = bitsPerSample
        )

        assertEquals(44 + 32000, wavData.size)

        val buffer = ByteBuffer.wrap(wavData).order(ByteOrder.LITTLE_ENDIAN)

        // RIFF header
        val riff = String(wavData, 0, 4)
        assertEquals("RIFF", riff)

        val totalChunkSize = buffer.getInt(4)
        assertEquals(36 + 32000, totalChunkSize)

        val wave = String(wavData, 8, 4)
        assertEquals("WAVE", wave)

        // fmt chunk
        val fmt = String(wavData, 12, 4)
        assertEquals("fmt ", fmt)

        val subchunk1Size = buffer.getInt(16)
        assertEquals(16, subchunk1Size)

        val audioFormat = buffer.getShort(20)
        assertEquals(1.toShort(), audioFormat) // PCM

        val numChannels = buffer.getShort(22)
        assertEquals(channels.toShort(), numChannels)

        val sampleRateVal = buffer.getInt(24)
        assertEquals(sampleRate, sampleRateVal)

        // data chunk
        val dataChunk = String(wavData, 36, 4)
        assertEquals("data", dataChunk)

        val dataSize = buffer.getInt(40)
        assertEquals(pcmData.size, dataSize)
    }
}
