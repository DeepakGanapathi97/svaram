package com.deepakganapathi.svaram

import com.deepakganapathi.svaram.audio.AacEncoder
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class AacEncoderTest {

    @Test
    fun testAdtsHeaderConstruction() {
        val packet = ByteArray(7)
        val packetLen = 100 // 7 bytes header + 93 bytes payload
        val sampleRate = 16000
        val channelCount = 1

        AacEncoder.addAdtsHeader(packet, packetLen, sampleRate, channelCount)

        // Syncword is 0xFF and top 4 bits of second byte 0xF0
        assertEquals(0xFF.toByte(), packet[0])
        assertEquals(0xF0.toByte(), (packet[1].toInt() and 0xF0).toByte())

        // Sample rate index for 16000 is 8 (0b1000)
        // Profile is 2 (AAC LC) -> profile - 1 = 1 (0b01)
        // Byte 2: (1 << 6) | (8 << 2) | (1 >> 2) = 0x40 | 0x20 = 0x60
        assertEquals(0x60.toByte(), packet[2])

        // Verify total frame length encoded in bytes 3, 4, 5
        val extractedLength = ((packet[3].toInt() and 0x03) shl 11) or
                ((packet[4].toInt() and 0xFF) shl 3) or
                ((packet[5].toInt() and 0xE0) ushr 5)
        assertEquals(packetLen, extractedLength)
    }

    @Test
    fun testEmptyInputReturnsEmptyByteArray() {
        val result = AacEncoder.encodePcmToAac(ByteArray(0))
        assertTrue(result.isEmpty())
    }
}
