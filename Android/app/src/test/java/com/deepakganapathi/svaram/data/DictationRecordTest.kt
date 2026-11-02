package com.deepakganapathi.svaram.data

import com.deepakganapathi.svaram.models.DictationRecord
import org.junit.Assert.*
import org.junit.Test

class DictationRecordTest {

    @Test
    fun testDefaultValuesForNewColumns() {
        val record = DictationRecord(
            originalTranscript = "Hello world",
            structuredOutput = "Hello world.",
            modeTitle = "Smart"
        )

        assertEquals(0L, record.durationMs)
        assertEquals(0, record.billedSeconds)
        assertEquals(0L, record.latencyMs)
        assertEquals("", record.stageTimingsJson)
        assertEquals("", record.targetAppPackage)
        assertEquals("", record.targetAppName)
    }

    @Test
    fun testExplicitValuesPreserved() {
        val record = DictationRecord(
            id = 42,
            timestamp = 1700000000000L,
            originalTranscript = "Testing timings",
            structuredOutput = "Testing timings.",
            modeTitle = "Direct",
            targetAppPackage = "com.whatsapp",
            targetAppName = "WhatsApp",
            durationMs = 4500,
            billedSeconds = 5,
            latencyMs = 1200,
            stageTimingsJson = "{\"total_latency_ms\":1200}"
        )

        assertEquals(42L, record.id)
        assertEquals(1700000000000L, record.timestamp)
        assertEquals("Testing timings", record.originalTranscript)
        assertEquals("Testing timings.", record.structuredOutput)
        assertEquals("Direct", record.modeTitle)
        assertEquals("com.whatsapp", record.targetAppPackage)
        assertEquals("WhatsApp", record.targetAppName)
        assertEquals(4500L, record.durationMs)
        assertEquals(5, record.billedSeconds)
        assertEquals(1200L, record.latencyMs)
        assertEquals("{\"total_latency_ms\":1200}", record.stageTimingsJson)
    }
}
