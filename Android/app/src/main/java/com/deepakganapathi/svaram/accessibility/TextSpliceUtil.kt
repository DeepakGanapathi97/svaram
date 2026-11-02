package com.deepakganapathi.svaram.accessibility

data class SpliceResult(
    val newText: String,
    val cursorPosition: Int
)

object TextSpliceUtil {
    fun spliceAtCursor(
        originalText: CharSequence?,
        dictation: String,
        selectionStart: Int,
        selectionEnd: Int
    ): SpliceResult {
        val original = originalText?.toString() ?: ""
        if (original.isEmpty()) {
            return SpliceResult(newText = dictation, cursorPosition = dictation.length)
        }

        if (selectionStart < 0 && selectionEnd < 0) {
            return SpliceResult(
                newText = original + dictation,
                cursorPosition = original.length + dictation.length
            )
        }

        val rawStart = if (selectionStart < 0) original.length else selectionStart
        val rawEnd = if (selectionEnd < 0) rawStart else selectionEnd

        val start = minOf(rawStart, rawEnd).coerceIn(0, original.length)
        val end = maxOf(rawStart, rawEnd).coerceIn(0, original.length)

        val prefix = original.substring(0, start)
        val suffix = original.substring(end)
        val newText = prefix + dictation + suffix
        val newCursor = start + dictation.length

        return SpliceResult(newText = newText, cursorPosition = newCursor)
    }
}
