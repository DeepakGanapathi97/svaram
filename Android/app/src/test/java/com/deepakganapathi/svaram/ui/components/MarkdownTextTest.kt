package com.deepakganapathi.svaram.ui.components

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontStyle
import androidx.compose.ui.text.font.FontWeight
import org.junit.Assert.*
import org.junit.Test

class MarkdownTextTest {

    @Test
    fun testBoldAsterisksStrippedAndStyled() {
        val input = "**Context & Goal:** This is a test."
        val annotated = buildMarkdownAnnotatedString(input, Color.Black)

        // Raw ** must not appear in text
        assertFalse("Raw ** must be stripped", annotated.text.contains("**"))
        assertEquals("Context & Goal: This is a test.", annotated.text)

        // Bold style must be applied to the first span
        val boldSpans = annotated.spanStyles.filter { it.item.fontWeight == FontWeight.Bold }
        assertEquals(1, boldSpans.size)
        assertEquals(0, boldSpans[0].start)
        assertEquals("Context & Goal:".length, boldSpans[0].end)
    }

    @Test
    fun testBulletsTransformedToUnicode() {
        val input = "- First point\n* Second point\n  - Indented point"
        val annotated = buildMarkdownAnnotatedString(input, Color.Black)

        val lines = annotated.text.split("\n")
        assertEquals(3, lines.size)
        assertTrue("First line starts with bullet", lines[0].startsWith("• "))
        assertTrue("Second line starts with bullet", lines[1].startsWith("• "))
        assertTrue("Indented line preserves indent and has bullet", lines[2].startsWith("  • "))
    }

    @Test
    fun testInlineCodeAndItalicStyling() {
        val input = "Use `val x = 10` and *important notes*"
        val annotated = buildMarkdownAnnotatedString(input, Color.Black)

        assertFalse(annotated.text.contains("`"))
        assertFalse(annotated.text.contains("*"))
        assertEquals("Use val x = 10 and important notes", annotated.text)

        val italicSpans = annotated.spanStyles.filter { it.item.fontStyle == FontStyle.Italic }
        assertEquals(1, italicSpans.size)
    }
}
