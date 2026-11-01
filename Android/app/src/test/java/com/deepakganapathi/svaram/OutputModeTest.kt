package com.deepakganapathi.svaram

import com.deepakganapathi.svaram.models.OutputMode
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Test

class OutputModeTest {

    @Test
    fun testAllOutputModesHaveNonEmptyPrompts() {
        val modes = OutputMode.values()
        assertEquals(6, modes.size)

        for (mode in modes) {
            assertNotNull(mode.title)
            assertNotNull(mode.description)
            assert(mode.defaultSystemInstruction.isNotEmpty())
        }
    }

    @Test
    fun testStructuredPromptMode() {
        val mode = OutputMode.STRUCTURED_PROMPT
        assertEquals("Structured Prompt", mode.title)
    }

    @Test
    fun testFromTitle() {
        assertEquals(OutputMode.POLISH, OutputMode.fromTitle("Polish"))
        assertEquals(OutputMode.KEY_POINTS, OutputMode.fromTitle("Key points"))
        assertEquals(OutputMode.FORMAL, OutputMode.fromTitle("Formal"))
        assertEquals(OutputMode.SHORT, OutputMode.fromTitle("Short"))
        assertEquals(OutputMode.LONG, OutputMode.fromTitle("Long"))
        assertEquals(OutputMode.STRUCTURED_PROMPT, OutputMode.fromTitle("Structured Prompt"))
        // Fallback default
        assertEquals(OutputMode.POLISH, OutputMode.fromTitle("UnknownMode"))
    }
}
