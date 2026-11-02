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
}
