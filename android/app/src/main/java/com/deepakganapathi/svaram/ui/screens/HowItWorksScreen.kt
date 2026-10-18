package com.deepakganapathi.svaram.ui.screens

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.deepakganapathi.svaram.models.OutputMode
import com.deepakganapathi.svaram.ui.theme.*

@Composable
fun HowItWorksScreen() {
    Column(
        modifier = Modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(16.dp)
    ) {
        // Hero Overview Card
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = DarkCardBackground),
            shape = RoundedCornerShape(14.dp)
        ) {
            Column(modifier = Modifier.padding(18.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(
                    text = "How Svaram Works on Android",
                    color = DarkTextPrimary,
                    fontSize = 17.sp,
                    fontWeight = FontWeight.SemiBold
                )
                Text(
                    text = "You speak 3× faster than you type. Svaram captures your voice from anywhere on your phone, transforms it into clean polished writing using Google Gemini, and types it directly into whatever app you have open.",
                    color = DarkTextSecondary,
                    fontSize = 13.sp,
                    lineHeight = 18.sp
                )
            }
        }

        // 3 Ways to Trigger Dictation on Android
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = DarkCardBackground),
            shape = RoundedCornerShape(14.dp)
        ) {
            Column(modifier = Modifier.padding(18.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                Text(
                    text = "3 WAYS TO DICTATE ON ANDROID",
                    color = WaveformCyan,
                    fontSize = 11.sp,
                    fontWeight = FontWeight.Bold,
                    letterSpacing = 1.sp
                )

                TriggerMethodItem(
                    number = "1",
                    title = "Floating Voice Pill Overlay",
                    description = "A tiny capsule pill floats on the screen edge across WhatsApp, Slack, Gmail, or any browser. Tap once to start speaking, tap 'Done' (✓) to finish and insert."
                )

                TriggerMethodItem(
                    number = "2",
                    title = "Quick Settings (QS) Tile",
                    description = "Swipe down your Android notification panel and tap the 'Svaram Dictation' tile to immediately start recording or summon the pill."
                )

                TriggerMethodItem(
                    number = "3",
                    title = "Accessibility Shortcut",
                    description = "Use the Android accessibility floating button or Volume Up + Down button shortcut to trigger instant voice transcription."
                )
            }
        }

        // Style Presets Breakdown
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = DarkCardBackground),
            shape = RoundedCornerShape(14.dp)
        ) {
            Column(modifier = Modifier.padding(18.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                Text(
                    text = "THE 6 STYLE PRESETS",
                    color = WaveformCyan,
                    fontSize = 11.sp,
                    fontWeight = FontWeight.Bold,
                    letterSpacing = 1.sp
                )

                OutputMode.entries.forEach { mode ->
                    Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
                        Text(
                            text = mode.title,
                            color = AccentPrimary,
                            fontSize = 13.sp,
                            fontWeight = FontWeight.SemiBold
                        )
                        Text(
                            text = mode.description,
                            color = DarkTextSecondary,
                            fontSize = 12.sp,
                            lineHeight = 16.sp
                        )
                    }
                }
            }
        }

        // Zero Subscription & Privacy
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = DarkCardBackground),
            shape = RoundedCornerShape(14.dp)
        ) {
            Column(modifier = Modifier.padding(18.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                Text(
                    text = "Privacy & Zero Subscriptions",
                    color = SuccessGreen,
                    fontSize = 14.sp,
                    fontWeight = FontWeight.SemiBold
                )
                Text(
                    text = "• 100% Free & Open-Source (Bring Your Own Gemini API Key)\n• Audio is sent straight to Google's official Gemini endpoint and never passes through any Svaram server.\n• Zero account creation required.",
                    color = DarkTextSecondary,
                    fontSize = 12.sp,
                    lineHeight = 18.sp
                )
            }
        }
    }
}

@Composable
private fun TriggerMethodItem(
    number: String,
    title: String,
    description: String
) {
    Row(
        modifier = Modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        Box(
            modifier = Modifier
                .size(24.dp)
                .background(AccentPrimaryLight, RoundedCornerShape(6.dp)),
            contentAlignment = androidx.compose.ui.Alignment.Center
        ) {
            Text(number, color = AccentPrimary, fontSize = 12.sp, fontWeight = FontWeight.Bold)
        }
        Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
            Text(title, color = DarkTextPrimary, fontSize = 13.sp, fontWeight = FontWeight.SemiBold)
            Text(description, color = DarkTextSecondary, fontSize = 12.sp, lineHeight = 16.sp)
        }
    }
}
