package com.deepakganapathi.svaram.net

import org.junit.Assert.*
import org.junit.Test

class StageTimingTrackerTest {

    @Test
    fun testStageTimingsSerializationRoundTrip() {
        val original = StageTimings(
            audioDurationMs = 12500,
            audioEncodingMs = 35,
            dnsMs = 0,
            connectMs = 0,
            tlsMs = 0,
            requestUploadMs = 120,
            serverInferenceMs = 450,
            insertionMs = 25,
            totalLatencyMs = 630,
            connectionReused = true
        )

        val json = original.toJson()
        val parsed = StageTimings.fromJson(json)

        assertEquals(original.audioDurationMs, parsed.audioDurationMs)
        assertEquals(original.audioEncodingMs, parsed.audioEncodingMs)
        assertEquals(original.dnsMs, parsed.dnsMs)
        assertEquals(original.connectMs, parsed.connectMs)
        assertEquals(original.tlsMs, parsed.tlsMs)
        assertEquals(original.requestUploadMs, parsed.requestUploadMs)
        assertEquals(original.serverInferenceMs, parsed.serverInferenceMs)
        assertEquals(original.insertionMs, parsed.insertionMs)
        assertEquals(original.totalLatencyMs, parsed.totalLatencyMs)
        assertTrue(parsed.connectionReused)
    }

    @Test
    fun testStageTimingsEmptyJsonFallback() {
        val parsed = StageTimings.fromJson("")
        assertEquals(0L, parsed.totalLatencyMs)
        assertFalse(parsed.connectionReused)
    }

    @Test
    fun testStageTimingsMapExport() {
        val timings = StageTimings(
            audioDurationMs = 5000,
            dnsMs = 15,
            connectMs = 45,
            tlsMs = 30,
            totalLatencyMs = 800,
            connectionReused = false
        )

        val map = timings.toMap()
        assertEquals(5000L, map["audio_duration_ms"])
        assertEquals(15L, map["dns_ms"])
        assertEquals(45L, map["connect_ms"])
        assertEquals(30L, map["tls_ms"])
        assertEquals(800L, map["total_latency_ms"])
        assertEquals(false, map["connection_reused"])
    }
}
