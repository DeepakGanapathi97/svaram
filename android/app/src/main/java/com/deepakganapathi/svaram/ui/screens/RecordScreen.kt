package com.deepakganapathi.svaram.ui.screens

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.widget.Toast
import androidx.compose.animation.*
import androidx.compose.animation.core.*
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.ContentCopy
import androidx.compose.material.icons.filled.Mic
import androidx.compose.material.icons.filled.Stop
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.deepakganapathi.svaram.data.PreferencesManager
import com.deepakganapathi.svaram.models.DictationRecord
import com.deepakganapathi.svaram.models.OutputMode
import com.deepakganapathi.svaram.ui.theme.*

@Composable
fun RecordScreen(
    prefsManager: PreferencesManager,
    latestRecord: DictationRecord?,
    isRecording: Boolean,
    waveformBars: List<Float>,
    onToggleRecording: () -> Unit
) {
    val context = LocalContext.current
    val activeMode by prefsManager.activeModeFlow.collectAsState()

    Column(
        modifier = Modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(18.dp)
    ) {
        // Hero Dictation Trigger Card
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = DarkCardBackground),
            shape = RoundedCornerShape(16.dp),
            border = CardDefaults.outlinedCardBorder().copy(
                brush = if (isRecording) Brush.horizontalGradient(
                    listOf(WaveformCyan, WaveformPurple)
                ) else Brush.horizontalGradient(listOf(DarkBorderColor, DarkBorderColor))
            )
        ) {
            Column(
                modifier = Modifier
                    .fillMaxWidth()
                    .padding(24.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.spacedBy(16.dp)
            ) {
                // Large Glowing Record Button
                val buttonBg = if (isRecording) {
                    Brush.radialGradient(listOf(Color(0xFFEF4444), Color(0xFFDC2626)))
                } else {
                    Brush.radialGradient(listOf(AccentPrimary, Color(0xFF1D4ED8)))
                }

                Box(
                    modifier = Modifier
                        .size(80.dp)
                        .clip(CircleShape)
                        .background(buttonBg)
                        .clickable { onToggleRecording() },
                    contentAlignment = Alignment.Center
                ) {
                    Icon(
                        imageVector = if (isRecording) Icons.Default.Stop else Icons.Default.Mic,
                        contentDescription = "Dictate",
                        tint = Color.White,
                        modifier = Modifier.size(36.dp)
                    )
                }

                Text(
                    text = if (isRecording) "Listening... Tap to Stop" else "Tap to Speak",
                    color = DarkTextPrimary,
                    fontSize = 17.sp,
                    fontWeight = FontWeight.SemiBold
                )

                // Live Waveform Bars during active speech
                if (isRecording) {
                    Row(
                        modifier = Modifier.height(28.dp),
                        horizontalArrangement = Arrangement.spacedBy(4.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        waveformBars.forEach { level ->
                            val height = animateDpAsState(
                                targetValue = (level * 28).coerceIn(4f, 28f).dp,
                                animationSpec = tween(40),
                                label = "bar"
                            )
                            Box(
                                modifier = Modifier
                                    .width(4.dp)
                                    .height(height.value)
                                    .clip(RoundedCornerShape(2.dp))
                                    .background(
                                        Brush.verticalGradient(
                                            listOf(WaveformCyan, WaveformPurple)
                                        )
                                    )
                            )
                        }
                    }
                } else {
                    Text(
                        text = "Or trigger via Quick Settings tile or Floating Pill",
                        color = DarkTextSecondary,
                        fontSize = 12.sp
                    )
                }
            }
        }

        // Style Preset Horizontal Pills
        Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(
                text = "TRANSFORM STYLE",
                color = DarkTextSecondary,
                fontSize = 11.sp,
                fontWeight = FontWeight.Bold,
                letterSpacing = 1.sp
            )

            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .horizontalScroll(rememberScrollState()),
                horizontalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                OutputMode.entries.forEach { mode ->
                    val isSelected = mode == activeMode
                    Box(
                        modifier = Modifier
                            .clip(RoundedCornerShape(20.dp))
                            .background(if (isSelected) AccentPrimary else DarkCardBackground)
                            .border(
                                width = 1.dp,
                                color = if (isSelected) AccentPrimary else DarkBorderColor,
                                shape = RoundedCornerShape(20.dp)
                            )
                            .clickable { prefsManager.setActiveMode(mode) }
                            .padding(horizontal = 14.dp, vertical = 8.dp)
                    ) {
                        Text(
                            text = mode.title,
                            color = if (isSelected) Color.White else DarkTextPrimary,
                            fontSize = 12.sp,
                            fontWeight = if (isSelected) FontWeight.SemiBold else FontWeight.Normal
                        )
                    }
                }
            }
        }

        // Latest Recording Card (Original vs Polished Output)
        if (latestRecord != null) {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Text(
                        text = "LATEST DICTATION",
                        color = DarkTextSecondary,
                        fontSize = 11.sp,
                        fontWeight = FontWeight.Bold,
                        letterSpacing = 1.sp
                    )
                    IconButton(
                        onClick = {
                            val cm = context.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
                            cm.setPrimaryClip(ClipData.newPlainText("Svaram Output", latestRecord.structuredOutput))
                            Toast.makeText(context, "Copied to clipboard", Toast.LENGTH_SHORT).show()
                        },
                        modifier = Modifier.size(24.dp)
                    ) {
                        Icon(
                            imageVector = Icons.Default.ContentCopy,
                            contentDescription = "Copy",
                            tint = AccentPrimary,
                            modifier = Modifier.size(16.dp)
                        )
                    }
                }

                Card(
                    modifier = Modifier.fillMaxWidth(),
                    colors = CardDefaults.cardColors(containerColor = DarkCardBackground),
                    shape = RoundedCornerShape(12.dp),
                    border = CardDefaults.outlinedCardBorder().copy(
                        brush = Brush.horizontalGradient(listOf(DarkBorderColor, DarkBorderColor))
                    )
                ) {
                    Column(
                        modifier = Modifier.padding(16.dp),
                        verticalArrangement = Arrangement.spacedBy(12.dp)
                    ) {
                        // Polished / Structured output
                        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                            Text(
                                text = "${latestRecord.modeTitle} Output",
                                color = WaveformCyan,
                                fontSize = 11.sp,
                                fontWeight = FontWeight.SemiBold
                            )
                            Text(
                                text = latestRecord.structuredOutput,
                                color = DarkTextPrimary,
                                fontSize = 14.sp,
                                lineHeight = 20.sp
                            )
                        }

                        Divider(color = DarkBorderColor, thickness = 1.dp)

                        // Verbatim Speech
                        Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                            Text(
                                text = "Original Speech",
                                color = DarkTextSecondary,
                                fontSize = 11.sp,
                                fontWeight = FontWeight.Medium
                            )
                            Text(
                                text = latestRecord.originalTranscript,
                                color = DarkTextSecondary,
                                fontSize = 12.sp,
                                lineHeight = 17.sp
                            )
                        }
                    }
                }
            }
        }
    }
}
