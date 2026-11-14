package com.deepakganapathi.svaram.ui.screens

import android.content.Context
import android.content.Intent
import android.net.Uri
import android.provider.Settings
import android.widget.Toast
import androidx.compose.animation.*
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.deepakganapathi.svaram.api.GeminiService
import com.deepakganapathi.svaram.data.PreferencesManager
import com.deepakganapathi.svaram.ui.theme.*
import com.deepakganapathi.svaram.util.PermissionUtils
import kotlinx.coroutines.launch

@Composable
fun SettingsScreen(prefsManager: PreferencesManager) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    val geminiService = remember { GeminiService() }
    val colors = SvaramTheme.colors

    var apiKeyInput by remember { mutableStateOf(prefsManager.getApiKey()) }
    var isApiKeyMasked by remember { mutableStateOf(true) }
    var verificationStatus by remember { mutableStateOf<String?>(null) }
    var isVerifying by remember { mutableStateOf(false) }

    val activeModel by prefsManager.activeModelFlow.collectAsState()
    val availableModels = remember { prefsManager.getAvailableModels() }
    val currentTheme by prefsManager.themeFlow.collectAsState()

    // Accordion Expansion States (Collapsed by default per macOS UI rule #4)
    var isModelAccordionExpanded by remember { mutableStateOf(false) }
    var isPromptEditorExpanded by remember { mutableStateOf(false) }
    var isDiagnosticsExpanded by remember { mutableStateOf(false) }

    var customPromptText by remember { mutableStateOf(prefsManager.getCustomPrompt()) }

    var autoPasteEnabled by remember { mutableStateOf(prefsManager.isAutoPasteEnabled()) }
    var hapticsEnabled by remember { mutableStateOf(prefsManager.isHapticsEnabled()) }
    var floatingPillEnabled by remember { mutableStateOf(prefsManager.isFloatingPillEnabled()) }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(16.dp)
    ) {
        // 1. App Appearance Theme Selector Card (macOS Pure White vs Dark)
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = colors.cardBg),
            shape = RoundedCornerShape(14.dp),
            border = BorderStroke(1.dp, colors.cardBorder)
        ) {
            Column(
                modifier = Modifier.padding(16.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column {
                        Text(
                            text = "App Appearance",
                            color = colors.textPrimary,
                            fontSize = 15.sp,
                            fontWeight = FontWeight.SemiBold
                        )
                        Text(
                            text = "Matches macOS Svaram Unified Pure White & Canvas (UDS)",
                            color = colors.textSecondary,
                            fontSize = 12.sp
                        )
                    }
                    Icon(
                        imageVector = if (colors.isDark) Icons.Default.DarkMode else Icons.Default.LightMode,
                        contentDescription = "Theme Icon",
                        tint = colors.accentPrimary
                    )
                }

                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    val themeOptions = listOf(
                        "light" to "Pure White",
                        "dark" to "Dark",
                        "system" to "System"
                    )

                    themeOptions.forEach { (key, label) ->
                        val isSelected = currentTheme == key
                        Box(
                            modifier = Modifier
                                .weight(1f)
                                .clip(RoundedCornerShape(10.dp))
                                .background(if (isSelected) colors.activePill else colors.badgeBg)
                                .border(
                                    width = 1.dp,
                                    color = if (isSelected) colors.accentPrimary else colors.cardBorder,
                                    shape = RoundedCornerShape(10.dp)
                                )
                                .clickable {
                                    prefsManager.setAppTheme(key)
                                }
                                .padding(vertical = 10.dp),
                            contentAlignment = Alignment.Center
                        ) {
                            Text(
                                text = label,
                                color = if (isSelected) colors.activePillText else colors.textSecondary,
                                fontSize = 12.sp,
                                fontWeight = if (isSelected) FontWeight.Bold else FontWeight.Medium
                            )
                        }
                    }
                }
            }
        }

        // 2. Google Gemini API Key Card
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = colors.cardBg),
            shape = RoundedCornerShape(14.dp),
            border = BorderStroke(1.dp, colors.cardBorder)
        ) {
            Column(
                modifier = Modifier.padding(16.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                Text(
                    text = "Google Gemini API Key",
                    color = colors.textPrimary,
                    fontSize = 15.sp,
                    fontWeight = FontWeight.SemiBold
                )

                Text(
                    text = "Connect your Google AI Studio key directly. No Svaram subscription is required. Your key is stored securely in hardware Keystore and never sent to any third party or Svaram server.",
                    color = colors.textSecondary,
                    fontSize = 12.sp,
                    lineHeight = 17.sp
                )

                OutlinedTextField(
                    value = apiKeyInput,
                    onValueChange = { apiKeyInput = it },
                    modifier = Modifier.fillMaxWidth(),
                    singleLine = true,
                    placeholder = { Text("AIzaSy...", color = colors.textSecondary) },
                    visualTransformation = if (isApiKeyMasked) PasswordVisualTransformation() else VisualTransformation.None,
                    trailingIcon = {
                        IconButton(onClick = { isApiKeyMasked = !isApiKeyMasked }) {
                            Icon(
                                imageVector = if (isApiKeyMasked) Icons.Default.Visibility else Icons.Default.VisibilityOff,
                                contentDescription = "Toggle Visibility",
                                tint = colors.textSecondary
                            )
                        }
                    },
                    shape = RoundedCornerShape(10.dp),
                    colors = OutlinedTextFieldDefaults.colors(
                        focusedBorderColor = colors.accentPrimary,
                        unfocusedBorderColor = colors.cardBorder,
                        focusedTextColor = colors.textPrimary,
                        unfocusedTextColor = colors.textPrimary,
                        cursorColor = colors.accentPrimary
                    )
                )

                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Button(
                        onClick = {
                            if (apiKeyInput.isNotBlank()) {
                                isVerifying = true
                                verificationStatus = "Verifying with Google Gemini..."
                                scope.launch {
                                    try {
                                        val models = geminiService.verifyApiKey(apiKeyInput)
                                        prefsManager.setApiKey(apiKeyInput)
                                        prefsManager.setAvailableModels(models)
                                        verificationStatus = "Verified! Found ${models.size} models."
                                        isVerifying = false
                                        isApiKeyMasked = true
                                    } catch (e: Exception) {
                                        verificationStatus = "Verification Error: ${e.message}"
                                        isVerifying = false
                                    }
                                }
                            }
                        },
                        shape = RoundedCornerShape(10.dp),
                        colors = ButtonDefaults.buttonColors(containerColor = colors.accentPrimary),
                        enabled = !isVerifying
                    ) {
                        if (isVerifying) {
                            CircularProgressIndicator(modifier = Modifier.size(16.dp), color = Color.White, strokeWidth = 2.dp)
                            Spacer(modifier = Modifier.width(6.dp))
                        }
                        Text("Save & Verify Key", color = Color.White)
                    }

                    TextButton(
                        onClick = {
                            val browserIntent = Intent(Intent.ACTION_VIEW, Uri.parse("https://aistudio.google.com/app/apikey"))
                            context.startActivity(browserIntent)
                        }
                    ) {
                        Text("Get Free Key ↗", color = colors.accentPrimary, fontSize = 12.sp)
                    }
                }

                if (verificationStatus != null) {
                    val isSuccess = verificationStatus?.startsWith("Verified") == true
                    Box(
                        modifier = Modifier
                            .fillMaxWidth()
                            .clip(RoundedCornerShape(8.dp))
                            .background(if (isSuccess) SuccessGreenLight else Color(0x22EF4444))
                            .padding(10.dp)
                    ) {
                        Text(
                            text = verificationStatus ?: "",
                            color = if (isSuccess) SuccessGreen else Color(0xFFEF4444),
                            fontSize = 12.sp
                        )
                    }
                }
            }
        }

        // 3. Model Selector Accordion
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = colors.cardBg),
            shape = RoundedCornerShape(14.dp),
            border = BorderStroke(1.dp, colors.cardBorder)
        ) {
            Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                Row(
                    modifier = Modifier
                        .fillMaxWidth()
                        .clickable { isModelAccordionExpanded = !isModelAccordionExpanded },
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column {
                        Text("Gemini Model", color = colors.textPrimary, fontSize = 15.sp, fontWeight = FontWeight.SemiBold)
                        Text(activeModel, color = colors.accentPrimary, fontSize = 12.sp)
                    }
                    Icon(
                        imageVector = if (isModelAccordionExpanded) Icons.Default.ExpandLess else Icons.Default.ExpandMore,
                        contentDescription = "Expand",
                        tint = colors.textSecondary
                    )
                }

                AnimatedVisibility(visible = isModelAccordionExpanded) {
                    Column(modifier = Modifier.padding(top = 10.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        // Pinned Active Model with "Active" badge
                        Box(
                            modifier = Modifier
                                .fillMaxWidth()
                                .clip(RoundedCornerShape(8.dp))
                                .background(colors.activePill)
                                .border(1.dp, colors.accentPrimary, RoundedCornerShape(8.dp))
                                .padding(12.dp)
                        ) {
                            Row(
                                modifier = Modifier.fillMaxWidth(),
                                horizontalArrangement = Arrangement.SpaceBetween,
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Text(activeModel, color = colors.activePillText, fontWeight = FontWeight.SemiBold, fontSize = 13.sp)
                                Box(
                                    modifier = Modifier
                                        .clip(RoundedCornerShape(4.dp))
                                        .background(colors.accentPrimary)
                                ) {
                                    Text("ACTIVE", color = Color.White, fontSize = 10.sp, fontWeight = FontWeight.Bold)
                                }
                            }
                        }

                        // Deduplicated list of alternative models
                        val alternativeModels = availableModels.filter { it != activeModel }
                        if (alternativeModels.isNotEmpty()) {
                            Text("Alternative Models:", color = colors.textSecondary, fontSize = 11.sp, fontWeight = FontWeight.Bold)
                            alternativeModels.forEach { model ->
                                Box(
                                    modifier = Modifier
                                        .fillMaxWidth()
                                        .clip(RoundedCornerShape(8.dp))
                                        .background(colors.badgeBg)
                                        .border(1.dp, colors.cardBorder, RoundedCornerShape(8.dp))
                                        .clickable {
                                            prefsManager.setActiveModel(model)
                                            Toast.makeText(context, "Switched to $model", Toast.LENGTH_SHORT).show()
                                        }
                                        .padding(12.dp)
                                ) {
                                    Text(model, color = colors.textPrimary, fontSize = 13.sp)
                                }
                            }
                        }
                    }
                }
            }
        }

        // 4. Prompt Editor Accordion (Monospace system prompt editor)
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = colors.cardBg),
            shape = RoundedCornerShape(14.dp),
            border = BorderStroke(1.dp, colors.cardBorder)
        ) {
            Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                Row(
                    modifier = Modifier
                        .fillMaxWidth()
                        .clickable { isPromptEditorExpanded = !isPromptEditorExpanded },
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column {
                        Text("Prompt Editor", color = colors.textPrimary, fontSize = 15.sp, fontWeight = FontWeight.SemiBold)
                        Text("Customize system instructions template", color = colors.textSecondary, fontSize = 12.sp)
                    }
                    Icon(
                        imageVector = if (isPromptEditorExpanded) Icons.Default.ExpandLess else Icons.Default.ExpandMore,
                        contentDescription = "Expand",
                        tint = colors.textSecondary
                    )
                }

                AnimatedVisibility(visible = isPromptEditorExpanded) {
                    Column(modifier = Modifier.padding(top = 10.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedTextField(
                            value = customPromptText,
                            onValueChange = {
                                customPromptText = it
                                prefsManager.setCustomPrompt(it)
                            },
                            modifier = Modifier
                                .fillMaxWidth()
                                .height(160.dp),
                            placeholder = { Text("Leave blank to use Svaram's default mode instructions...", color = colors.textSecondary) },
                            textStyle = LocalTextStyle.current.copy(fontFamily = FontFamily.Monospace, fontSize = 12.sp),
                            shape = RoundedCornerShape(10.dp),
                            colors = OutlinedTextFieldDefaults.colors(
                                focusedBorderColor = colors.accentPrimary,
                                unfocusedBorderColor = colors.cardBorder,
                                focusedTextColor = colors.textPrimary,
                                unfocusedTextColor = colors.textPrimary
                            )
                        )
                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.End
                        ) {
                            TextButton(onClick = {
                                customPromptText = ""
                                prefsManager.setCustomPrompt("")
                                Toast.makeText(context, "Reset to default instructions", Toast.LENGTH_SHORT).show()
                            }) {
                                Text("Reset to Default", color = Color(0xFFEF4444), fontSize = 12.sp)
                            }
                        }
                    }
                }
            }
        }

        // 5. Permissions & System Diagnostics Accordion
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = colors.cardBg),
            shape = RoundedCornerShape(14.dp),
            border = BorderStroke(1.dp, colors.cardBorder)
        ) {
            Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                Row(
                    modifier = Modifier
                        .fillMaxWidth()
                        .clickable { isDiagnosticsExpanded = !isDiagnosticsExpanded },
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column {
                        Text("System Permissions & Diagnostics", color = colors.textPrimary, fontSize = 15.sp, fontWeight = FontWeight.SemiBold)
                        Text("Accessibility & Display Over Other Apps", color = colors.textSecondary, fontSize = 12.sp)
                    }
                    Icon(
                        imageVector = if (isDiagnosticsExpanded) Icons.Default.ExpandLess else Icons.Default.ExpandMore,
                        contentDescription = "Expand",
                        tint = colors.textSecondary
                    )
                }

                AnimatedVisibility(visible = isDiagnosticsExpanded) {
                    Column(modifier = Modifier.padding(top = 10.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                        DiagnosticRow(
                            label = "Display Over Other Apps",
                            isGranted = PermissionUtils.hasOverlayPermission(context),
                            colors = colors,
                            onGrantClick = {
                                val intent = Intent(
                                    Settings.ACTION_MANAGE_OVERLAY_PERMISSION,
                                    Uri.parse("package:${context.packageName}")
                                )
                                context.startActivity(intent)
                            }
                        )

                        DiagnosticRow(
                            label = "Accessibility Service (Automatic Typing)",
                            isGranted = PermissionUtils.isAccessibilityServiceEnabled(context),
                            colors = colors,
                            onGrantClick = {
                                val intent = Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)
                                context.startActivity(intent)
                            }
                        )
                    }
                }
            }
        }

        // 6. Switches & Preferences
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = colors.cardBg),
            shape = RoundedCornerShape(14.dp),
            border = BorderStroke(1.dp, colors.cardBorder)
        ) {
            Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column(modifier = Modifier.weight(1f)) {
                        Text("Direct Text Insertion", color = colors.textPrimary, fontSize = 14.sp, fontWeight = FontWeight.Medium)
                        Text("Insert text directly into active cursor position", color = colors.textSecondary, fontSize = 12.sp)
                    }
                    Switch(
                        checked = autoPasteEnabled,
                        onCheckedChange = {
                            autoPasteEnabled = it
                            prefsManager.setAutoPasteEnabled(it)
                        }
                    )
                }

                HorizontalDivider(color = colors.cardBorder, thickness = 1.dp)

                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column(modifier = Modifier.weight(1f)) {
                        Text("Haptic Feedback", color = colors.textPrimary, fontSize = 14.sp, fontWeight = FontWeight.Medium)
                        Text("Vibrate on start, stop, and successful text commit", color = colors.textSecondary, fontSize = 12.sp)
                    }
                    Switch(
                        checked = hapticsEnabled,
                        onCheckedChange = {
                            hapticsEnabled = it
                            prefsManager.setHapticsEnabled(it)
                        }
                    )
                }

                HorizontalDivider(color = colors.cardBorder, thickness = 1.dp)

                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column(modifier = Modifier.weight(1f)) {
                        Text("Floating Pill Overlay", color = colors.textPrimary, fontSize = 14.sp, fontWeight = FontWeight.Medium)
                        Text("Keep floating voice capsule accessible on screen edge", color = colors.textSecondary, fontSize = 12.sp)
                    }
                    Switch(
                        checked = floatingPillEnabled,
                        onCheckedChange = {
                            floatingPillEnabled = it
                            prefsManager.setFloatingPillEnabled(it)
                        }
                    )
                }
            }
        }
    }
}

@Composable
private fun DiagnosticRow(
    label: String,
    isGranted: Boolean,
    colors: SvaramPalette,
    onGrantClick: () -> Unit
) {
    Row(
        modifier = Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(8.dp))
            .background(colors.badgeBg)
            .border(1.dp, colors.cardBorder, RoundedCornerShape(8.dp))
            .padding(12.dp),
        horizontalArrangement = Arrangement.SpaceBetween,
        verticalAlignment = Alignment.CenterVertically
    ) {
        Column(modifier = Modifier.weight(1f)) {
            Text(label, color = colors.textPrimary, fontSize = 13.sp, fontWeight = FontWeight.Medium)
            Text(
                text = if (isGranted) "Granted & Active" else "Permission Required",
                color = if (isGranted) SuccessGreen else Color(0xFFF97316),
                fontSize = 11.sp
            )
        }

        if (!isGranted) {
            Button(
                onClick = onGrantClick,
                shape = RoundedCornerShape(8.dp),
                colors = ButtonDefaults.buttonColors(containerColor = colors.accentPrimary),
                contentPadding = PaddingValues(horizontal = 10.dp, vertical = 6.dp)
            ) {
                Text("Enable", fontSize = 11.sp, color = Color.White)
            }
        } else {
            Icon(Icons.Default.CheckCircle, contentDescription = "Active", tint = SuccessGreen, modifier = Modifier.size(20.dp))
        }
    }
}
