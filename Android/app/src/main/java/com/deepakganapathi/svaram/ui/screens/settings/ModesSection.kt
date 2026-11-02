package com.deepakganapathi.svaram.ui.screens.settings

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.deepakganapathi.svaram.data.PreferencesManager
import com.deepakganapathi.svaram.models.OutputMode
import com.deepakganapathi.svaram.ui.theme.SvaramTheme

@Composable
fun ModesSection(
    prefsManager: PreferencesManager,
    modifier: Modifier = Modifier
) {
    val colors = SvaramTheme.colors
    val activeMode by prefsManager.activeModeFlow.collectAsState()
    var selectedPresetId by remember(activeMode) {
        mutableStateOf(prefsManager.getActivePresetId(activeMode.id))
    }
    var customStyleText by remember {
        mutableStateOf(prefsManager.getCustomStyle())
    }

    Card(
        modifier = modifier.fillMaxWidth(),
        colors = CardDefaults.cardColors(containerColor = colors.cardBg),
        shape = RoundedCornerShape(14.dp),
        border = BorderStroke(1.dp, colors.cardBorder)
    ) {
        Column(
            modifier = Modifier.padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp)
        ) {
            Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text(
                    text = "Formatting & Modes",
                    color = colors.textPrimary,
                    fontSize = 15.sp,
                    fontWeight = FontWeight.SemiBold
                )
                Text(
                    text = "Select default dictation style and per-mode presets matching macOS.",
                    color = colors.textSecondary,
                    fontSize = 12.sp
                )
            }

            // Mode Selector Chips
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
                    } else colors.badgeBg

                    Box(
                        modifier = Modifier
                            .clip(RoundedCornerShape(20.dp))
                            .background(chipBg)
                            .border(
                                width = 1.dp,
                                color = if (isSelected) chipBg else colors.cardBorder,
                                shape = RoundedCornerShape(20.dp)
                            )
                            .clickable {
                                prefsManager.setActiveMode(mode)
                                selectedPresetId = prefsManager.getActivePresetId(mode.id)
                            }
                            .padding(horizontal = 12.dp, vertical = 6.dp)
                    ) {
                        Text(
                            text = mode.title,
                            color = if (isSelected) Color.White else colors.textPrimary,
                            fontSize = 12.sp,
                            fontWeight = if (isSelected) FontWeight.SemiBold else FontWeight.Normal
                        )
                    }
                }
            }

            // Summary description
            Text(
                text = activeMode.summary,
                color = colors.textSecondary,
                fontSize = 12.sp,
                lineHeight = 16.sp
            )

            // Presets for active mode
            if (activeMode.presets.isNotEmpty()) {
                HorizontalDivider(color = colors.cardBorder, thickness = 0.8.dp)

                Text(
                    text = "STYLE PRESET",
                    color = colors.textSecondary,
                    fontSize = 11.sp,
                    fontWeight = FontWeight.Bold,
                    letterSpacing = 1.sp
                )

                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    activeMode.presets.forEach { preset ->
                        val isPresetActive = (selectedPresetId == preset.id)
                        Row(
                            modifier = Modifier
                                .fillMaxWidth()
                                .clip(RoundedCornerShape(8.dp))
                                .background(if (isPresetActive) colors.activePill else colors.badgeBg)
                                .border(
                                    width = 1.dp,
                                    color = if (isPresetActive) colors.accentPrimary else colors.cardBorder,
                                    shape = RoundedCornerShape(8.dp)
                                )
                                .clickable {
                                    selectedPresetId = preset.id
                                    prefsManager.setActivePresetId(activeMode.id, preset.id)
                                }
                                .padding(horizontal = 12.dp, vertical = 10.dp),
                            horizontalArrangement = Arrangement.SpaceBetween,
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Column(modifier = Modifier.weight(1f)) {
                                Text(
                                    text = preset.title,
                                    color = if (isPresetActive) colors.activePillText else colors.textPrimary,
                                    fontSize = 13.sp,
                                    fontWeight = if (isPresetActive) FontWeight.SemiBold else FontWeight.Medium
                                )
                                Text(
                                    text = preset.subtitle,
                                    color = if (isPresetActive) colors.activePillText.copy(alpha = 0.8f) else colors.textSecondary,
                                    fontSize = 11.sp
                                )
                            }
                            RadioButton(
                                selected = isPresetActive,
                                onClick = {
                                    selectedPresetId = preset.id
                                    prefsManager.setActivePresetId(activeMode.id, preset.id)
                                },
                                colors = RadioButtonDefaults.colors(
                                    selectedColor = colors.accentPrimary,
                                    unselectedColor = colors.textSecondary
                                )
                            )
                        }
                    }
                }
            }

            // Custom Style Text Field (max 1000 characters)
            HorizontalDivider(color = colors.cardBorder, thickness = 0.8.dp)

            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Text(
                    text = "CUSTOM STYLE INSTRUCTIONS",
                    color = colors.textSecondary,
                    fontSize = 11.sp,
                    fontWeight = FontWeight.Bold,
                    letterSpacing = 1.sp
                )
                Text(
                    text = "${customStyleText.length} / 1000",
                    color = if (customStyleText.length > 950) Color(0xFFEF4444) else colors.textSecondary,
                    fontSize = 11.sp
                )
            }

            OutlinedTextField(
                value = customStyleText,
                onValueChange = {
                    val capped = it.take(1000)
                    customStyleText = capped
                    prefsManager.setCustomStyle(capped)
                },
                modifier = Modifier.fillMaxWidth(),
                placeholder = {
                    Text(
                        "e.g., Use bullet points for lists, keep technical terms intact, avoid passive voice.",
                        color = colors.textSecondary.copy(alpha = 0.6f),
                        fontSize = 12.sp
                    )
                },
                maxLines = 4,
                shape = RoundedCornerShape(8.dp),
                colors = OutlinedTextFieldDefaults.colors(
                    focusedBorderColor = colors.accentPrimary,
                    unfocusedBorderColor = colors.cardBorder
                )
            )
        }
    }
}
