package com.deepakganapathi.svaram.overlay

import androidx.compose.animation.*
import androidx.compose.animation.core.*
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.CheckCircle
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.filled.Done
import androidx.compose.material.icons.filled.Mic
import androidx.compose.material.icons.filled.Warning
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.deepakganapathi.svaram.models.PillState

@Composable
fun SvaramPillOverlay(
    pillState: PillState,
    waveformBars: List<Float>,
    showRestingPill: Boolean = true,
    onStartRecording: () -> Unit = {},
    onDone: () -> Unit,
    onCancel: () -> Unit,
    onRetry: () -> Unit = {}
) {
    if (pillState is PillState.Resting && !showRestingPill) return

    val borderBrush = when (pillState) {
        is PillState.Listening -> Brush.horizontalGradient(
            listOf(Color(0xFF4285F4), Color(0xFF9C52E0))
        )
        is PillState.Processing -> Brush.horizontalGradient(
            listOf(Color(0xFF4285F4), Color(0xFF8B5CF6))
        )
        is PillState.Completed -> Brush.horizontalGradient(
            listOf(Color(0xFF10B981), Color(0xFF34D399))
        )
        is PillState.Error -> Brush.horizontalGradient(
            listOf(Color(0xFFEF4444), Color(0xFFF97316))
        )
        PillState.Resting -> Brush.horizontalGradient(
            listOf(Color(0xFF0B57D0).copy(alpha = 0.6f), Color(0xFF4285F4).copy(alpha = 0.6f))
        )
    }

    Box(
        modifier = Modifier
            .wrapContentSize()
            .clip(RoundedCornerShape(36.dp))
            .background(Color(0xF0171A21))
            .border(1.5.dp, borderBrush, RoundedCornerShape(36.dp))
            .padding(horizontal = if (pillState is PillState.Resting) 12.dp else 16.dp, vertical = if (pillState is PillState.Resting) 6.dp else 10.dp),
        contentAlignment = Alignment.Center
    ) {
        when (pillState) {
            is PillState.Listening -> {
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(11.dp)
                ) {
                    // Brand Dot + "Svaram"
                    Row(
                        verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.spacedBy(6.dp)
                    ) {
                        Box(
                            modifier = Modifier
                                .size(7.dp)
                                .clip(CircleShape)
                                .background(Color(0xFF59A6FF))
                        )
                        Text(
                            text = "Svaram",
                            color = Color.White,
                            fontSize = 13.sp,
                            fontWeight = FontWeight.SemiBold
                        )
                    }

                    // 5 Dynamic Waveform Bars
                    Row(
                        verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.spacedBy(3.dp),
                        modifier = Modifier.height(20.dp)
                    ) {
                        waveformBars.forEach { level ->
                            val animatedHeight = animateDpAsState(
                                targetValue = (level * 20).coerceIn(4f, 20f).dp,
                                animationSpec = tween(durationMillis = 40, easing = LinearEasing),
                                label = "waveBar"
                            )
                            Box(
                                modifier = Modifier
                                    .width(3.dp)
                                    .height(animatedHeight.value)
                                    .clip(RoundedCornerShape(1.5.dp))
                                    .background(
                                        Brush.verticalGradient(
                                            listOf(Color.White, Color(0xFF73B8FF))
                                        )
                                    )
                            )
                        }
                    }

                    // Done Button (✓)
                    Box(
                        modifier = Modifier
                            .size(22.dp)
                            .clip(CircleShape)
                            .background(Color(0x3373C7FF))
                            .clickable(
                                interactionSource = remember { MutableInteractionSource() },
                                indication = null,
                                onClick = onDone
                            ),
                        contentAlignment = Alignment.Center
                    ) {
                        Icon(
                            imageVector = Icons.Default.Done,
                            contentDescription = "Finish and Insert",
                            tint = Color(0xFF73C7FF),
                            modifier = Modifier.size(15.dp)
                        )
                    }

                    // Close Button (✕)
                    Box(
                        modifier = Modifier
                            .size(22.dp)
                            .clip(CircleShape)
                            .background(Color(0x22FFFFFF))
                            .clickable(
                                interactionSource = remember { MutableInteractionSource() },
                                indication = null,
                                onClick = onCancel
                            ),
                        contentAlignment = Alignment.Center
                    ) {
                        Icon(
                            imageVector = Icons.Default.Close,
                            contentDescription = "Cancel",
                            tint = Color(0xCCFFFFFF),
                            modifier = Modifier.size(14.dp)
                        )
                    }
                }
            }

            is PillState.Processing -> {
                val infiniteTransition = rememberInfiniteTransition(label = "processing_wave")
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(11.dp)
                ) {
                    // Brand Dot + "Svaram" or message
                    Row(
                        verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.spacedBy(6.dp)
                    ) {
                        Box(
                            modifier = Modifier
                                .size(7.dp)
                                .clip(CircleShape)
                                .background(Color(0xFF59A6FF))
                        )
                        Text(
                            text = pillState.message.ifEmpty { "Svaram" },
                            color = Color.White,
                            fontSize = 13.sp,
                            fontWeight = FontWeight.SemiBold
                        )
                    }

                    // Abstract Wave Animation (Replaces real-time step descriptions)
                    Row(
                        verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.spacedBy(3.dp),
                        modifier = Modifier.height(20.dp)
                    ) {
                        for (i in 0 until 5) {
                            val animHeight by infiniteTransition.animateFloat(
                                initialValue = 5f,
                                targetValue = 18f,
                                animationSpec = infiniteRepeatable(
                                    animation = tween(durationMillis = 500, delayMillis = i * 110, easing = FastOutSlowInEasing),
                                    repeatMode = RepeatMode.Reverse
                                ),
                                label = "wave_bar_$i"
                            )
                            Box(
                                modifier = Modifier
                                    .width(3.dp)
                                    .height(animHeight.dp)
                                    .clip(RoundedCornerShape(1.5.dp))
                                    .background(
                                        Brush.verticalGradient(
                                            listOf(Color(0xFF73C7FF), Color(0xFF9C52E0))
                                        )
                                    )
                            )
                        }
                    }

                    CloseIconButton(onCancel)
                }
            }

            is PillState.Completed -> {
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(9.dp)
                ) {
                    Icon(
                        imageVector = Icons.Default.CheckCircle,
                        contentDescription = "Success",
                        tint = Color(0xFF10B981),
                        modifier = Modifier.size(16.dp)
                    )
                    Text(
                        text = pillState.message.ifEmpty { "Polished & Pasted" },
                        color = Color.White,
                        fontSize = 13.sp,
                        fontWeight = FontWeight.SemiBold
                    )
                    CloseIconButton(onCancel)
                }
            }

            is PillState.Error -> {
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    Icon(
                        imageVector = Icons.Default.Warning,
                        contentDescription = "Error",
                        tint = Color(0xFFF97316),
                        modifier = Modifier.size(16.dp)
                    )
                    Text(
                        text = pillState.message.ifEmpty { "Sign in required" },
                        color = Color.White,
                        fontSize = 13.sp,
                        fontWeight = FontWeight.SemiBold,
                        maxLines = 1
                    )
                    if (pillState.canRetry) {
                        Box(
                            modifier = Modifier
                                .clip(RoundedCornerShape(12.dp))
                                .background(Color(0xFF2563EB))
                                .clickable(
                                    interactionSource = remember { MutableInteractionSource() },
                                    indication = null,
                                    onClick = onRetry
                                )
                                .padding(horizontal = 8.dp, vertical = 2.dp)
                        ) {
                            Text(
                                text = "Retry",
                                color = Color.White,
                                fontSize = 11.sp,
                                fontWeight = FontWeight.Bold
                            )
                        }
                    }
                    CloseIconButton(onCancel)
                }
            }

            PillState.Resting -> {
                Row(
                    modifier = Modifier
                        .clickable(
                            interactionSource = remember { MutableInteractionSource() },
                            indication = null,
                            onClick = onStartRecording
                        ),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    Box(
                        modifier = Modifier
                            .size(24.dp)
                            .clip(CircleShape)
                            .background(Color(0xFF0B57D0)),
                        contentAlignment = Alignment.Center
                    ) {
                        Icon(
                            imageVector = Icons.Default.Mic,
                            contentDescription = "Tap to Dictate",
                            tint = Color.White,
                            modifier = Modifier.size(14.dp)
                        )
                    }
                    Text(
                        text = "Svaram",
                        color = Color.White,
                        fontSize = 13.sp,
                        fontWeight = FontWeight.SemiBold
                    )
                }
            }
        }
    }
}

@Composable
private fun CloseIconButton(onCancel: () -> Unit) {
    Box(
        modifier = Modifier
            .size(20.dp)
            .clip(CircleShape)
            .background(Color(0x22FFFFFF))
            .clickable(
                interactionSource = remember { MutableInteractionSource() },
                indication = null,
                onClick = onCancel
            ),
        contentAlignment = Alignment.Center
    ) {
        Icon(
            imageVector = Icons.Default.Close,
            contentDescription = "Dismiss",
            tint = Color(0xCCFFFFFF),
            modifier = Modifier.size(13.dp)
        )
    }
}
