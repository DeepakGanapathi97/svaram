package com.deepakganapathi.svaram.ui.screens

import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.provider.Settings
import android.widget.Toast
import androidx.compose.animation.*
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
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
import kotlinx.coroutines.launch

@Composable
fun SettingsScreen(prefsManager: PreferencesManager) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    val geminiService = remember { GeminiService() }

    var apiKeyInput by remember { mutableStateOf(prefsManager.getApiKey()) }
    var isApiKeyMasked by remember { mutableStateOf(true) }
    var verificationStatus by remember { mutableStateOf<String?>(null) }
    var isVerifying by remember { mutableStateOf(false) }

    val activeModel by prefsManager.activeModelFlow.collectAsState()
    val availableModels = remember { prefsManager.getAvailableModels() }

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
        // 1. Google Gemini API Key Card
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = DarkCardBackground),
            shape = RoundedCornerShape(14.dp)
        ) {
            Column(
                modifier = Modifier.padding(16.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                Text(
                    text = "Google Gemini API Key",
                    color = DarkTextPrimary,
                    fontSize = 15.sp,
                    fontWeight = FontWeight.SemiBold
                )

                Text(
                    text = "Svaram is 100% free and open-source. Connect your Google AI Studio key directly. Your key is stored in hardware Keystore and never sent to any third party.",
                    color = DarkTextSecondary,
                    fontSize = 12.sp,
                    lineHeight = 17.sp
                )

                OutlinedTextField(
                    value = apiKeyInput,
                    onValueChange = { apiKeyInput = it },
                    modifier = Modifier.fillMaxWidth(),
                    singleLine = true,
                    placeholder = { Text("AIzaSy...", color = DarkTextSecondary) },
                    visualTransformation = if (isApiKeyMasked) PasswordVisualTransformation() else VisualTransformation.None,
                    trailingIcon = {
                        IconButton(onClick = { isApiKeyMasked = !isApiKeyMasked }) {
                            Icon(
                                imageVector = if (isApiKeyMasked) Icons.Default.Visibility else Icons.Default.VisibilityOff,
                                contentDescription = "Toggle Visibility",
                                tint = DarkTextSecondary
                            )
                        }
                    },
                    shape = RoundedCornerShape(10.dp),
                    colors = OutlinedTextFieldDefaults.colors(
                        focusedBorderColor = AccentPrimary,
                        unfocusedBorderColor = DarkBorderColor,
                        focusedTextColor = DarkTextPrimary,
                        unfocusedTextColor = DarkTextPrimary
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
                        colors = ButtonDefaults.buttonColors(containerColor = AccentPrimary),
                        enabled = !isVerifying
                    ) {
                        if (isVerifying) {
                            CircularProgressIndicator(modifier = Modifier.size(16.dp), color = Color.White, strokeWidth = 2.dp)
                            Spacer(modifier = Modifier.width(6.dp))
                        }
                        Text("Save & Verify Key")
                    }

                    TextButton(
                        onClick = {
                            val browserIntent = Intent(Intent.ACTION_VIEW, Uri.parse("https://aistudio.google.com/app/apikey"))
                            context.startActivity(browserIntent)
                        }
                    ) {
                        Text("Get Free Key ↗", color = WaveformCyan, fontSize = 12.sp)
                    }
                }

                if (verificationStatus != null) {
                    val isSuccess = verificationStatus?.startsWith("Verified") == true
                    Box(
                        modifier = Modifier
                            .fillMaxWidth()
                            .clip(RoundedCornerShape(8.dp))
                            .background(if (isSuccess) SuccessGreenLight else Color(0x33EF4444))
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

        // 2. Model Selector Accordion (with Model List Deduplication matching macOS Svaram UI rule #3)
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = DarkCardBackground),
            shape = RoundedCornerShape(14.dp)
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
                        Text("Gemini Model", color = DarkTextPrimary, fontSize = 15.sp, fontWeight = FontWeight.SemiBold)
                        Text(activeModel, color = WaveformCyan, fontSize = 12.sp)
                    }
                    Icon(
                        imageVector = if (isModelAccordionExpanded) Icons.Default.ExpandLess else Icons.Default.ExpandMore,
                        contentDescription = "Expand",
                        tint = DarkTextSecondary
                    )
                }

                AnimatedVisibility(visible = isModelAccordionExpanded) {
                    Column(modifier = Modifier.padding(top = 10.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        // Pinned Active Model with "Active" badge
                        Box(
                            modifier = Modifier
                                .fillMaxWidth()
                                .clip(RoundedCornerShape(8.dp))
                                .background(AccentPrimaryLight)
                                .border(1.dp, AccentPrimary, RoundedCornerShape(8.dp))
                                .padding(12.dp)
                        ) {
                            Row(
                                modifier = Modifier.fillMaxWidth(),
                                horizontalArrangement = Arrangement.SpaceBetween,
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Text(activeModel, color = Color.White, fontWeight = FontWeight.SemiBold, fontSize = 13.sp)
                                Box(
                                    modifier = Modifier
                                        .clip(RoundedCornerShape(4.dp))
                                        .background(AccentPrimary)
                                        .padding(horizontal = 6.dp, vertical = 2.dp)
                                ) {
                                    Text("ACTIVE", color = Color.White, fontSize = 10.sp, fontWeight = FontWeight.Bold)
                                }
                            }
                        }

                        // Deduplicated list of alternative models (active model excluded!)
                        val alternativeModels = availableModels.filter { it != activeModel }
                        if (alternativeModels.isNotEmpty()) {
                            Text("Alternative Models:", color = DarkTextSecondary, fontSize = 11.sp, fontWeight = FontWeight.Bold)
                            alternativeModels.forEach { model ->
                                Box(
                                    modifier = Modifier
                                        .fillMaxWidth()
                                        .clip(RoundedCornerShape(8.dp))
                                        .background(Color(0xFF18181B))
                                        .clickable {
                                            prefsManager.setActiveModel(model)
                                            Toast.makeText(context, "Switched to $model", Toast.LENGTH_SHORT).show()
                                        }
                                        .padding(12.dp)
                                ) {
                                    Text(model, color = DarkTextPrimary, fontSize = 13.sp)
                                }
                            }
                        }
                    }
                }
            }
        }

        // 3. Prompt Editor Accordion (Monospace system prompt editor)
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = DarkCardBackground),
            shape = RoundedCornerShape(14.dp)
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
                        Text("Prompt Editor", color = DarkTextPrimary, fontSize = 15.sp, fontWeight = FontWeight.SemiBold)
                        Text("Customize system instructions template", color = DarkTextSecondary, fontSize = 12.sp)
                    }
                    Icon(
                        imageVector = if (isPromptEditorExpanded) Icons.Default.ExpandLess else Icons.Default.ExpandMore,
                        contentDescription = "Expand",
                        tint = DarkTextSecondary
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
                            placeholder = { Text("Leave blank to use Svaram's default mode instructions...", color = DarkTextSecondary) },
                            textStyle = LocalTextStyle.current.copy(fontFamily = FontFamily.Monospace, fontSize = 12.sp),
                            shape = RoundedCornerShape(10.dp),
                            colors = OutlinedTextFieldDefaults.colors(
                                focusedBorderColor = AccentPrimary,
                                unfocusedBorderColor = DarkBorderColor,
                                focusedTextColor = DarkTextPrimary,
                                unfocusedTextColor = DarkTextPrimary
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

        // 4. Permissions & System Diagnostics Accordion
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = DarkCardBackground),
            shape = RoundedCornerShape(14.dp)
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
                        Text("System Permissions & Diagnostics", color = DarkTextPrimary, fontSize = 15.sp, fontWeight = FontWeight.SemiBold)
                        Text("Accessibility & Display Over Other Apps", color = DarkTextSecondary, fontSize = 12.sp)
                    }
                    Icon(
                        imageVector = if (isDiagnosticsExpanded) Icons.Default.ExpandLess else Icons.Default.ExpandMore,
                        contentDescription = "Expand",
                        tint = DarkTextSecondary
                    )
                }

                AnimatedVisibility(visible = isDiagnosticsExpanded) {
                    Column(modifier = Modifier.padding(top = 10.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                        val hasOverlayPermission = Settings.canDrawOverlays(context)

                        DiagnosticRow(
                            label = "Display Over Other Apps",
                            isGranted = hasOverlayPermission,
                            onGrantClick = {
                                val intent = Intent(
                                    Settings.ACTION_MANAGE_OVERLAY_PERMISSION,
                                    Uri.parse("package:${context.packageName}")
                                )
                                context.startActivity(intent)
                            }
                        )

                        DiagnosticRow(
                            label = "Accessibility Service (Text Insertion)",
                            isGranted = isAccessibilityServiceEnabled(context),
                            onGrantClick = {
                                val intent = Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)
                                context.startActivity(intent)
                            }
                        )
                    }
                }
            }
        }

        // 5. Switches & Preferences
        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = DarkCardBackground),
            shape = RoundedCornerShape(14.dp)
        ) {
            Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column(modifier = Modifier.weight(1f)) {
                        Text("Direct Text Insertion", color = DarkTextPrimary, fontSize = 14.sp, fontWeight = FontWeight.Medium)
                        Text("Insert text directly into active cursor position", color = DarkTextSecondary, fontSize = 12.sp)
                    }
                    Switch(
                        checked = autoPasteEnabled,
                        onCheckedChange = {
                            autoPasteEnabled = it
                            prefsManager.setAutoPasteEnabled(it)
                        }
                    )
                }

                Divider(color = DarkBorderColor, thickness = 1.dp)

                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column(modifier = Modifier.weight(1f)) {
                        Text("Haptic Feedback", color = DarkTextPrimary, fontSize = 14.sp, fontWeight = FontWeight.Medium)
                        Text("Vibrate on start, stop, and successful text commit", color = DarkTextSecondary, fontSize = 12.sp)
                    }
                    Switch(
                        checked = hapticsEnabled,
                        onCheckedChange = {
                            hapticsEnabled = it
                            prefsManager.setHapticsEnabled(it)
                        }
                    )
                }

                Divider(color = DarkBorderColor, thickness = 1.dp)

                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Column(modifier = Modifier.weight(1f)) {
                        Text("Floating Pill Overlay", color = DarkTextPrimary, fontSize = 14.sp, fontWeight = FontWeight.Medium)
                        Text("Keep floating voice pill available across apps", color = DarkTextSecondary, fontSize = 12.sp)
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
    onGrantClick: () -> Unit
) {
    Row(
        modifier = Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(8.dp))
            .background(Color(0xFF18181B))
            .padding(12.dp),
        horizontalArrangement = Arrangement.SpaceBetween,
        verticalAlignment = Alignment.CenterVertically
    ) {
        Column(modifier = Modifier.weight(1f)) {
            Text(label, color = DarkTextPrimary, fontSize = 13.sp, fontWeight = FontWeight.Medium)
            Text(if (isGranted) "Granted & Active" else "Permission Required", color = if (isGranted) SuccessGreen else Color(0xFFF97316), fontSize = 11.sp)
        }

        if (!isGranted) {
            Button(
                onClick = onGrantClick,
                shape = RoundedCornerShape(8.dp),
                colors = ButtonDefaults.buttonColors(containerColor = AccentPrimary),
                contentPadding = PaddingValues(horizontal = 10.dp, vertical = 6.dp)
            ) {
                Text("Enable", fontSize = 11.sp)
            }
        } else {
            Icon(Icons.Default.CheckCircle, contentDescription = "Active", tint = SuccessGreen, modifier = Modifier.size(20.dp))
        }
    }
}

private fun isAccessibilityServiceEnabled(context: Context): Boolean {
    val expectedComponentName = "${context.packageName}/com.deepakganapathi.svaram.accessibility.SvaramAccessibilityService"
    val enabledServices = Settings.Secure.getString(
        context.contentResolver,
        Settings.Secure.ENABLED_ACCESSIBILITY_SERVICES
    ) ?: return false
    return enabledServices.contains(expectedComponentName) || enabledServices.contains(context.packageName)
}
