package com.deepakganapathi.svaram.ui.screens

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.text.format.DateUtils
import android.widget.Toast
import androidx.compose.animation.*
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.deepakganapathi.svaram.data.AppDatabase
import com.deepakganapathi.svaram.models.DictationRecord
import com.deepakganapathi.svaram.ui.components.MarkdownText
import com.deepakganapathi.svaram.ui.theme.*
import kotlinx.coroutines.launch
import java.util.Locale

@Composable
fun HistoryScreen(database: AppDatabase) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    val colors = SvaramTheme.colors
    var searchQuery by remember { mutableStateOf("") }

    val dictations by remember(searchQuery) {
        if (searchQuery.isBlank()) {
            database.dictationDao().getAllDictations()
        } else {
            database.dictationDao().searchDictations(searchQuery)
        }
    }.collectAsState(initial = emptyList())

    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp)
    ) {
        // Search & Clear Header
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.spacedBy(8.dp),
            verticalAlignment = Alignment.CenterVertically
        ) {
            OutlinedTextField(
                value = searchQuery,
                onValueChange = { searchQuery = it },
                modifier = Modifier.weight(1f),
                placeholder = { Text("Search dictations...", color = colors.textSecondary) },
                leadingIcon = { Icon(Icons.Default.Search, contentDescription = "Search", tint = colors.textSecondary) },
                singleLine = true,
                shape = RoundedCornerShape(12.dp),
                colors = OutlinedTextFieldDefaults.colors(
                    focusedBorderColor = colors.accentPrimary,
                    unfocusedBorderColor = colors.cardBorder,
                    focusedTextColor = colors.textPrimary,
                    unfocusedTextColor = colors.textPrimary,
                    focusedContainerColor = colors.cardBg,
                    unfocusedContainerColor = colors.cardBg,
                    cursorColor = colors.accentPrimary
                )
            )

            if (dictations.isNotEmpty()) {
                IconButton(
                    onClick = {
                        scope.launch { database.dictationDao().clearAll() }
                    }
                ) {
                    Icon(Icons.Default.DeleteSweep, contentDescription = "Clear All", tint = colors.textSecondary)
                }
            }
        }

        if (dictations.isEmpty()) {
            Box(
                modifier = Modifier.fillMaxSize(),
                contentAlignment = Alignment.Center
            ) {
                Text(
                    text = if (searchQuery.isBlank()) "No dictations yet.\nTap to speak or use the floating pill!" else "No matching dictations.",
                    color = colors.textSecondary,
                    fontSize = 14.sp,
                    lineHeight = 20.sp,
                    textAlign = androidx.compose.ui.text.style.TextAlign.Center
                )
            }
        } else {
            LazyColumn(
                modifier = Modifier.fillMaxSize(),
                verticalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                items(dictations, key = { it.id }) { record ->
                    HistoryItemCard(
                        record = record,
                        colors = colors,
                        onCopy = {
                            val cm = context.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
                            cm.setPrimaryClip(ClipData.newPlainText("Svaram Dictation", record.structuredOutput))
                            Toast.makeText(context, "Copied to clipboard", Toast.LENGTH_SHORT).show()
                        },
                        onDelete = {
                            scope.launch { database.dictationDao().deleteById(record.id) }
                        }
                    )
                }
            }
        }
    }
}

@Composable
private fun HistoryItemCard(
    record: DictationRecord,
    colors: SvaramPalette,
    onCopy: () -> Unit,
    onDelete: () -> Unit
) {
    var expanded by remember { mutableStateOf(false) }
    val relativeTime = DateUtils.getRelativeTimeSpanString(
        record.timestamp,
        System.currentTimeMillis(),
        DateUtils.MINUTE_IN_MILLIS
    ).toString()

    val words = record.structuredOutput.trim().split("\\s+".toRegex()).filter { it.isNotBlank() }.size
    val durationSec = if (record.durationMs > 0) record.durationMs / 1000.0 else record.billedSeconds.toDouble()
    val wpm = if (durationSec > 0 && words > 0) ((words / durationSec) * 60).toInt() else 0
    val metricsStr = if (words > 0) "${String.format(Locale.US, "%.1f", durationSec)}s • $words words • $wpm wpm" else "${String.format(Locale.US, "%.1f", durationSec)}s"

    Card(
        modifier = Modifier.fillMaxWidth(),
        colors = CardDefaults.cardColors(containerColor = colors.cardBg),
        shape = RoundedCornerShape(12.dp),
        border = BorderStroke(1.dp, colors.cardBorder)
    ) {
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .padding(14.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            // Header: Mode Badge + Relative Time + Actions
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Row(
                    horizontalArrangement = Arrangement.spacedBy(8.dp),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Box(
                        modifier = Modifier
                            .clip(RoundedCornerShape(6.dp))
                            .background(colors.activePill)
                            .padding(horizontal = 8.dp, vertical = 3.dp)
                    ) {
                        Text(
                            text = record.modeTitle,
                            color = colors.activePillText,
                            fontSize = 11.sp,
                            fontWeight = FontWeight.SemiBold
                        )
                    }

                    Text(
                        text = "$relativeTime • $metricsStr",
                        color = colors.textSecondary,
                        fontSize = 11.sp
                    )
                }

                Row(horizontalArrangement = Arrangement.spacedBy(4.dp)) {
                    IconButton(onClick = onCopy, modifier = Modifier.size(28.dp)) {
                        Icon(Icons.Default.ContentCopy, contentDescription = "Copy", tint = colors.textSecondary, modifier = Modifier.size(16.dp))
                    }
                    IconButton(onClick = onDelete, modifier = Modifier.size(28.dp)) {
                        Icon(Icons.Default.DeleteOutline, contentDescription = "Delete", tint = Color(0xFFEF4444), modifier = Modifier.size(16.dp))
                    }
                }
            }

            // Structured Output Text (Rendered via MarkdownText to prevent raw asterisks, UX-02)
            MarkdownText(
                text = record.structuredOutput,
                color = colors.textPrimary,
                fontSize = 13.sp,
                lineHeight = 19.sp
            )

            // Original Speech toggle (Hidden when there is no transcript or it matches output)
            val hasTranscript = !record.originalTranscript.isNullOrBlank() && record.originalTranscript != record.structuredOutput
            if (hasTranscript) {
                Text(
                    text = if (expanded) "Hide original transcript" else "Show original transcript",
                    color = colors.accentPrimary,
                    fontSize = 11.sp,
                    fontWeight = FontWeight.Medium,
                    modifier = Modifier.clickable { expanded = !expanded }
                )

                AnimatedVisibility(visible = expanded) {
                    Box(
                        modifier = Modifier
                            .fillMaxWidth()
                            .clip(RoundedCornerShape(8.dp))
                            .background(colors.badgeBg)
                            .border(1.dp, colors.badgeStroke, RoundedCornerShape(8.dp))
                            .padding(10.dp)
                    ) {
                        Text(
                            text = record.originalTranscript,
                            color = colors.textSecondary,
                            fontSize = 12.sp,
                            lineHeight = 17.sp
                        )
                    }
                }
            }
        }
    }
}
