package com.deepakganapathi.svaram.ui.screens

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.widget.Toast
import androidx.compose.animation.core.animateDpAsState
import androidx.compose.animation.core.tween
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
import androidx.compose.material.icons.filled.Delete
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
import com.deepakganapathi.svaram.ui.components.MarkdownText
import com.deepakganapathi.svaram.ui.theme.*
import java.text.SimpleDateFormat
import java.util.*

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
    val colors = SvaramTheme.colors

    Column(
        modifier = Modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(16.dp)
    ) {
        // Hero Dictation Trigger Card (macOS Pure White Card in Light Mode)
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = colors.cardBg),
            shape = RoundedCornerShape(16.dp),
            border = CardDefaults.outlinedCardBorder().copy(
                brush = if (isRecording) Brush.horizontalGradient(
                    listOf(WaveformCyan, WaveformPurple)
                ) else Brush.horizontalGradient(listOf(colors.cardBorder, colors.cardBorder))
            )
        ) {
            Column(
                modifier = Modifier
                    .fillMaxWidth()
                    .padding(24.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.spacedBy(14.dp)
            ) {
                // Subtle Shortcut Badge Pill (matching macOS)
                Box(
                    modifier = Modifier
                        .clip(RoundedCornerShape(12.dp))
                        .background(colors.badgeBg)
                        .border(1.dp, colors.badgeStroke, RoundedCornerShape(12.dp))
                        .padding(horizontal = 10.dp, vertical = 4.dp)
                ) {
                    Text(
                        text = "⌨ Shortcut: Quick Settings / Floating Pill",
                        color = colors.accentPrimary,
                        fontSize = 11.sp,
                        fontWeight = FontWeight.Medium
                    )
                }

                // Large Circular Glowing Record Button with macOS Outer Ring
                Box(
                    modifier = Modifier
                        .size(92.dp)
                        .clip(CircleShape)
                        .background(if (isRecording) Color(0x33EF4444) else colors.blueRing),
                    contentAlignment = Alignment.Center
                ) {
                    val innerBg = if (isRecording) {
                        Brush.radialGradient(listOf(Color(0xFFEF4444), Color(0xFFDC2626)))
                    } else {
                        Brush.radialGradient(listOf(colors.accentPrimary, Color(0xFF0944A1)))
                    }

                    Box(
                        modifier = Modifier
                            .size(76.dp)
                            .clip(CircleShape)
                            .background(innerBg)
                            .clickable { onToggleRecording() },
                        contentAlignment = Alignment.Center
                    ) {
                        Icon(
                            imageVector = if (isRecording) Icons.Default.Stop else Icons.Default.Mic,
                            contentDescription = "Dictate",
                            tint = Color.White,
                            modifier = Modifier.size(34.dp)
                        )
                    }
                }

                Text(
                    text = if (isRecording) "Listening... Tap to Stop" else "Tap to Speak",
                    color = colors.textPrimary,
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
                        text = "Your spoken words are polished and automatically typed into your active app.",
                        color = colors.textSecondary,
                        fontSize = 12.sp,
                        lineHeight = 16.sp,
                        modifier = Modifier.padding(horizontal = 16.dp),
                        textAlign = androidx.compose.ui.text.style.TextAlign.Center
                    )
                }
            }
        }

        // Style Preset Horizontal Pills (macOS Capsule Selectors)
        Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(
                text = "DEFAULT OUTPUT STYLE",
                color = colors.textSecondary,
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
                    val chipBg = if (isSelected) {
                        if (colors.isDark) Color(0xFF3B82F6) else Color(0xFF1F1F1F)
                    } else {
                        colors.cardBg
                    }
                    val chipTextColor = if (isSelected) Color.White else colors.textPrimary
                    val chipBorderColor = if (isSelected) chipBg else colors.cardBorder

                    Box(
                        modifier = Modifier
                            .clip(RoundedCornerShape(20.dp))
                            .background(chipBg)
                            .border(1.dp, chipBorderColor, RoundedCornerShape(20.dp))
                            .clickable { prefsManager.setActiveMode(mode) }
                            .padding(horizontal = 14.dp, vertical = 8.dp)
                    ) {
                        Text(
                            text = mode.title,
                            color = chipTextColor,
                            fontSize = 12.sp,
                            fontWeight = if (isSelected) FontWeight.SemiBold else FontWeight.Normal
                        )
                    }
                }
            }
        }

        // Latest Dictation Preview Card
        if (latestRecord != null) {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(
                    text = "LATEST DICTATION",
                    color = colors.textSecondary,
                    fontSize = 11.sp,
                    fontWeight = FontWeight.Bold,
                    letterSpacing = 1.sp
                )

                Card(
                    modifier = Modifier.fillMaxWidth(),
                    colors = CardDefaults.cardColors(containerColor = colors.cardBg),
                    shape = RoundedCornerShape(14.dp),
                    border = CardDefaults.outlinedCardBorder().copy(
                        brush = Brush.horizontalGradient(listOf(colors.cardBorder, colors.cardBorder))
                    )
                ) {
                    Column(
                        modifier = Modifier.padding(16.dp),
                        verticalArrangement = Arrangement.spacedBy(10.dp)
                    ) {
                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceBetween,
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            val timeStr = SimpleDateFormat("hh:mm a", Locale.getDefault()).format(Date(latestRecord.timestamp))
                            Row(
                                horizontalArrangement = Arrangement.spacedBy(8.dp),
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Text(
                                    text = timeStr,
                                    color = colors.textSecondary,
                                    fontSize = 12.sp,
                                    fontWeight = FontWeight.Medium
                                )
                                Box(
                                    modifier = Modifier
                                        .clip(RoundedCornerShape(10.dp))
                                        .background(colors.badgeBg)
                                        .border(1.dp, colors.badgeStroke, RoundedCornerShape(10.dp))
                                        .padding(horizontal = 7.dp, vertical = 2.dp)
                                ) {
                                    Text(
                                        text = latestRecord.modeTitle,
                                        color = colors.accentPrimary,
                                        fontSize = 10.sp,
                                        fontWeight = FontWeight.SemiBold
                                    )
                                }
                            }

                            // Copy Action
                            IconButton(
                                onClick = {
                                    val cm = context.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
                                    cm.setPrimaryClip(ClipData.newPlainText("Svaram Dictation", latestRecord.structuredOutput))
                                    Toast.makeText(context, "Copied to clipboard", Toast.LENGTH_SHORT).show()
                                },
                                modifier = Modifier.size(28.dp)
                            ) {
                                Icon(
                                    imageVector = Icons.Default.ContentCopy,
                                    contentDescription = "Copy",
                                    tint = colors.textSecondary,
                                    modifier = Modifier.size(16.dp)
                                )
                            }
                        }

                        HorizontalDivider(thickness = 0.8.dp, color = colors.cardBorder)

                        MarkdownText(
                            text = latestRecord.structuredOutput,
                            color = colors.textPrimary,
                            fontSize = 14.sp,
                            lineHeight = 20.sp
                        )
                    }
                }
            }
        }
    }
}
