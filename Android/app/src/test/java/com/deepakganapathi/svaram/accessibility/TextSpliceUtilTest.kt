package com.deepakganapathi.svaram.accessibility

import org.junit.Assert.assertEquals
import org.junit.Test

class TextSpliceUtilTest {

    @Test
    fun testSpliceIntoEmptyString() {
        val result = TextSpliceUtil.spliceAtCursor(
            originalText = "",
            dictation = "Hello world",
            selectionStart = 0,
            selectionEnd = 0
        )
        assertEquals("Hello world", result.newText)
        assertEquals(11, result.cursorPosition)
    }

    @Test
    fun testSpliceWithNullOriginal() {
        val result = TextSpliceUtil.spliceAtCursor(
            originalText = null,
            dictation = "Hello world",
            selectionStart = 0,
            selectionEnd = 0
        )
        assertEquals("Hello world", result.newText)
        assertEquals(11, result.cursorPosition)
    }

    @Test
    fun testSpliceAtMiddleCursor() {
        val result = TextSpliceUtil.spliceAtCursor(
            originalText = "Hello world",
            dictation = " beautiful",
            selectionStart = 5,
            selectionEnd = 5
        )
        assertEquals("Hello beautiful world", result.newText)
        assertEquals(15, result.cursorPosition)
    }

    @Test
    fun testSpliceAtStartCursor() {
        val result = TextSpliceUtil.spliceAtCursor(
            originalText = "world",
            dictation = "Hello ",
            selectionStart = 0,
            selectionEnd = 0
        )
        assertEquals("Hello world", result.newText)
        assertEquals(6, result.cursorPosition)
    }

    @Test
    fun testSpliceAtEndCursor() {
        val result = TextSpliceUtil.spliceAtCursor(
            originalText = "Hello",
            dictation = " world",
            selectionStart = 5,
            selectionEnd = 5
        )
        assertEquals("Hello world", result.newText)
        assertEquals(11, result.cursorPosition)
    }

    @Test
    fun testSpliceReplacingSelection() {
        val result = TextSpliceUtil.spliceAtCursor(
            originalText = "Hello replace me world",
            dictation = "beautiful",
            selectionStart = 6,
            selectionEnd = 16
        )
        assertEquals("Hello beautiful world", result.newText)
        assertEquals(15, result.cursorPosition)
    }

    @Test
    fun testSpliceReversedSelection() {
        val result = TextSpliceUtil.spliceAtCursor(
            originalText = "Hello replace me world",
            dictation = "beautiful",
            selectionStart = 16,
            selectionEnd = 6
        )
        assertEquals("Hello beautiful world", result.newText)
        assertEquals(15, result.cursorPosition)
    }

    @Test
    fun testSpliceWithNegativeIndicesAppendsToEnd() {
        val result = TextSpliceUtil.spliceAtCursor(
            originalText = "Existing text",
            dictation = " appended",
            selectionStart = -1,
            selectionEnd = -1
        )
        assertEquals("Existing text appended", result.newText)
        assertEquals(22, result.cursorPosition)
    }

    @Test
    fun testSpliceOutOfBoundsCoerced() {
        val result = TextSpliceUtil.spliceAtCursor(
            originalText = "Short",
            dictation = " more",
            selectionStart = 100,
            selectionEnd = 100
        )
        assertEquals("Short more", result.newText)
        assertEquals(10, result.cursorPosition)
    }
}
