package com.deepakganapathi.svaram.ui.components

import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.TextUnit
import androidx.compose.ui.unit.sp

/**
 * Shared Markdown text renderer for Android (UX-02).
 * Eliminates literal raw markdown asterisks (**) in History and Latest Dictation.
 */
@Composable
fun MarkdownText(
    text: String,
    modifier: Modifier = Modifier,
    color: Color = Color.Unspecified,
    fontSize: TextUnit = 13.sp,
    lineHeight: TextUnit = 19.sp,
    fontWeight: FontWeight = FontWeight.Normal
) {
    val annotated = buildMarkdownAnnotatedString(text, color)
    Text(
        text = annotated,
        modifier = modifier,
        fontSize = fontSize,
        lineHeight = lineHeight,
        fontWeight = fontWeight
    )
}

fun buildMarkdownAnnotatedString(text: String, defaultColor: Color): AnnotatedString {
    return buildAnnotatedString {
        val lines = text.split("\n")
        lines.forEachIndexed { lineIdx, line ->
            var remaining = line
            var isBullet = false

            // Convert markdown bullets
            val trimmed = remaining.trimStart()
            if (trimmed.startsWith("- ") || trimmed.startsWith("* ")) {
                val bulletIndent = remaining.length - trimmed.length
                append(" ".repeat(bulletIndent))
                append("• ")
                remaining = trimmed.substring(2)
                isBullet = true
            }

            // Parse inline bold (**bold**), code (`code`), and italic (*italic*)
            var i = 0
            while (i < remaining.length) {
                if (remaining.startsWith("**", i)) {
                    val endIdx = remaining.indexOf("**", i + 2)
                    if (endIdx != -1) {
                        pushStyle(SpanStyle(fontWeight = FontWeight.Bold))
                        append(remaining.substring(i + 2, endIdx))
                        pop()
                        i = endIdx + 2
                        continue
                    }
                } else if (remaining.startsWith("`", i)) {
                    val endIdx = remaining.indexOf("`", i + 1)
                    if (endIdx != -1) {
                        pushStyle(SpanStyle(fontFamily = FontFamily.Monospace, background = Color(0x22888888)))
                        append(remaining.substring(i + 1, endIdx))
                        pop()
                        i = endIdx + 1
                        continue
                    }
                } else if (remaining.startsWith("*", i) && !remaining.startsWith("**", i)) {
                    val endIdx = remaining.indexOf("*", i + 1)
                    if (endIdx != -1 && !remaining.startsWith("**", endIdx)) {
                        pushStyle(SpanStyle(fontStyle = FontStyle.Italic))
                        append(remaining.substring(i + 1, endIdx))
                        pop()
                        i = endIdx + 1
                        continue
                    }
                }
                append(remaining[i])
                i++
            }

            if (lineIdx < lines.size - 1) {
                append("\n")
            }
        }
    }
}
