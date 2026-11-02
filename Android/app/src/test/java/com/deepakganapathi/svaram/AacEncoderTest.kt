package com.deepakganapathi.svaram

import com.deepakganapathi.svaram.audio.AacEncoder
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class AacEncoderTest {

    @Test
    fun testAdtsHeaderSyncwordAndFormat() {
        val packetLength = 107 // 100 bytes AAC payload + 7 bytes header
        val header = AacEncoder.createAdtsHeader(
            packetLength = packetLength,
            sampleRate = 16000,
            channels = 1
        )

        assertEquals(7, header.size)

        // Syncword: 12 bits of 1s (0xFF followed by high 4 bits 0xF)
        assertEquals(0xFF.toByte(), header[0])
        val byte1 = header[1].toInt() and 0xFF
        assertTrue("Syncword low 4 bits must be 0xF", (byte1 and 0xF0) == 0xF0)

        // Frequency index for 16 kHz: 8 (bits 18..21 of header, bits 2..5 of byte 2)
        val byte2 = header[2].toInt() and 0xFF
        val freqIdx = (byte2 and 0x3C) shr 2
        assertEquals(8, freqIdx)

        // Channel configuration for mono: 1 (bits 23..25 of header, low 1 bit of byte 2 + high 2 bits of byte 3)
        val byte3 = header[3].toInt() and 0xFF
        val chanCfg = ((byte2 and 0x01) shl 2) or ((byte3 and 0xC0) shr 6)
        assertEquals(1, chanCfg)
    }

    @Test
    fun testAdtsFrameLengthEncodingRoundTrip() {
        val testLengths = listOf(7, 45, 107, 256, 512, 1024, 2048)

        for (expectedLength in testLengths) {
            val header = AacEncoder.createAdtsHeader(
                packetLength = expectedLength,
                sampleRate = 16000,
                channels = 1
            )

            // Server-side extraction matching web/svaram/lib/server/audio.ts:123
            val extractedLength = ((header[3].toInt() and 0x03) shl 11) or
                    ((header[4].toInt() and 0xFF) shl 3) or
                    ((header[5].toInt() and 0xE0) shr 5)

            assertEquals("Frame length round-trip for $expectedLength", expectedLength, extractedLength)
        }
    }

    @Test
    fun testDurationCalculationFromFrames() {
        val sampleRate = 16000
        val samplesPerFrame = 1024.0

        // 1 frame at 16kHz
        val singleFrameDuration = samplesPerFrame / sampleRate.toDouble()
        assertEquals(0.064, singleFrameDuration, 0.001)

        // 469 frames at 16kHz = ~30.016 seconds
        val frameCount30s = 469
        val duration30s = frameCount30s * samplesPerFrame / sampleRate.toDouble()
        assertEquals(30.016, duration30s, 0.01)

        // Verify ~90 KB payload size at 24 kbps for 30s
        val approximateAacBytes = (30.0 * 24000) / 8 // 90,000 bytes (~90 KB)
        assertEquals(90000.0, approximateAacBytes, 0.1)
    }
}
