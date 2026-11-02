package com.deepakganapathi.svaram

import com.deepakganapathi.svaram.models.OutputMode
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Test

class OutputModeTest {

    @Test
    fun testAllOutputModesHaveNonEmptyDescriptionsAndPresets() {
        val modes = OutputMode.entries
        assertEquals(8, modes.size)

        for (mode in modes) {
            assertNotNull(mode.id)
            assertNotNull(mode.title)
            assertNotNull(mode.shortLabel)
            assertNotNull(mode.summary)
            assertNotNull(mode.description)
            assertTrue(mode.presets.isNotEmpty())
        }
    }

    @Test
    fun testSmartContextualDefaultMode() {
        val mode = OutputMode.SMART_CONTEXTUAL
        assertEquals("Smart Contextual", mode.title)
        assertEquals("smart_contextual", mode.id)
        assertEquals("Smart", mode.shortLabel)
    }

    @Test
    fun testDirectTranscriptMode() {
        val mode = OutputMode.DIRECT
        assertEquals("Direct Transcript", mode.title)
        assertEquals("direct", mode.id)
        assertEquals("Direct", mode.shortLabel)
    }

    @Test
    fun testStructuredPromptMode() {
        val mode = OutputMode.STRUCTURED_PROMPT
        assertEquals("Structured Prompt", mode.title)
    }

    @Test
    fun testFromId() {
        assertEquals(OutputMode.SMART_CONTEXTUAL, OutputMode.fromId("smart_contextual"))
        assertEquals(OutputMode.POLISH, OutputMode.fromId("polish"))
        assertEquals(OutputMode.DIRECT, OutputMode.fromId("direct"))
        assertEquals(OutputMode.KEY_POINTS, OutputMode.fromId("key_points"))
        assertEquals(OutputMode.FORMAL, OutputMode.fromId("formal"))
        assertEquals(OutputMode.SHORT, OutputMode.fromId("short"))
        assertEquals(OutputMode.LONG, OutputMode.fromId("long"))
        assertEquals(OutputMode.STRUCTURED_PROMPT, OutputMode.fromId("structured_prompt"))
        // Fallback default is SMART_CONTEXTUAL
        assertEquals(OutputMode.SMART_CONTEXTUAL, OutputMode.fromId("non_existent_id"))
    }

    @Test
    fun testFromTitle() {
        assertEquals(OutputMode.SMART_CONTEXTUAL, OutputMode.fromTitle("Smart Contextual"))
        assertEquals(OutputMode.POLISH, OutputMode.fromTitle("Polish"))
        assertEquals(OutputMode.DIRECT, OutputMode.fromTitle("Direct Transcript"))
        assertEquals(OutputMode.KEY_POINTS, OutputMode.fromTitle("Key points"))
        assertEquals(OutputMode.FORMAL, OutputMode.fromTitle("Formal"))
        assertEquals(OutputMode.SHORT, OutputMode.fromTitle("Short"))
        assertEquals(OutputMode.LONG, OutputMode.fromTitle("Long"))
        assertEquals(OutputMode.STRUCTURED_PROMPT, OutputMode.fromTitle("Structured Prompt"))
        // Fallback default is SMART_CONTEXTUAL
        assertEquals(OutputMode.SMART_CONTEXTUAL, OutputMode.fromTitle("UnknownMode"))
    }

    @Test
    fun testConfigPayloadDecoding() {
        val configJson = org.json.JSONObject("""
            {
                "client_version": "1.0.0",
                "min_supported_version": "1.0.0",
                "pricing": {
                    "inr_per_minute": 1,
                    "seconds_per_rupee": 60
                },
                "modes": [
                    {
                        "id": "smart_contextual",
                        "title": "Smart Contextual",
                        "short_label": "Smart",
                        "presets": [
                            {"id": "smart_auto", "title": "Smart Contextual (Adaptive)"}
                        ]
                    }
                ]
            }
        """.trimIndent())

        assertEquals("1.0.0", configJson.getString("client_version"))
        val pricing = configJson.getJSONObject("pricing")
        assertEquals(1, pricing.getInt("inr_per_minute"))
        assertEquals(60, pricing.getInt("seconds_per_rupee"))

        val modesArr = configJson.getJSONArray("modes")
        assertEquals(1, modesArr.length())
        val firstMode = modesArr.getJSONObject(0)
        val mode = OutputMode.fromId(firstMode.getString("id"))
        assertEquals(OutputMode.SMART_CONTEXTUAL, mode)
    }
}
