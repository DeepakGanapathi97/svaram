package com.deepakganapathi.svaram.ui.screens

import android.content.Intent
import android.net.Uri
import android.provider.Settings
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
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.deepakganapathi.svaram.auth.AuthManager
import com.deepakganapathi.svaram.auth.AuthStatus
import com.deepakganapathi.svaram.data.PreferencesManager
import com.deepakganapathi.svaram.ui.screens.settings.ModesSection
import com.deepakganapathi.svaram.ui.theme.*
import com.deepakganapathi.svaram.util.PermissionUtils

@Composable
fun SettingsScreen(
    prefsManager: PreferencesManager,
    authManager: AuthManager? = null
) {
    val context = LocalContext.current
    val colors = SvaramTheme.colors
    val currentTheme by prefsManager.themeFlow.collectAsState()
    val authStatus = authManager?.authStatusFlow?.collectAsState()?.value

    var autoPasteEnabled by remember { mutableStateOf(prefsManager.isAutoPasteEnabled()) }
    var hapticsEnabled by remember { mutableStateOf(prefsManager.isHapticsEnabled()) }
    var floatingPillEnabled by remember { mutableStateOf(prefsManager.isFloatingPillEnabled()) }
    var isDiagnosticsExpanded by remember { mutableStateOf(false) }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(16.dp)
    ) {
        // 1. Account Status Card
        if (authManager != null) {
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
                                text = "Account",
                                color = colors.textPrimary,
                                fontSize = 15.sp,
                                fontWeight = FontWeight.SemiBold
                            )
                            val email = when (authStatus) {
                                is AuthStatus.SignedIn -> authStatus.user.email ?: "Active Member"
                                is AuthStatus.PendingApproval -> authStatus.email
                                else -> "Signed out"
                            }
                            Text(
                                text = email,
                                color = colors.textSecondary,
                                fontSize = 12.sp
                            )
                        }

                        OutlinedButton(
                            onClick = { authManager.signOut() },
                            shape = RoundedCornerShape(8.dp),
                            contentPadding = PaddingValues(horizontal = 12.dp, vertical = 6.dp)
                        ) {
                            Text("Sign Out", color = colors.textSecondary, fontSize = 12.sp)
                        }
                    }
                }
            }
        }

        // 2. App Appearance Theme Selector Card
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
                            text = "Choose light or dark canvas theme",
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
                                .clickable { prefsManager.setAppTheme(key) }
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

        // 3. Formatting Modes & Style Presets Section (Parity with macOS)
        ModesSection(prefsManager = prefsManager)

        // 3. System Permissions & Diagnostics Accordion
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

                if (isDiagnosticsExpanded) {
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
                            label = "Accessibility Service (Text Insertion)",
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

        // 4. Switches & Preferences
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
                        Text("Keep floating pill on screen edge across apps", color = colors.textSecondary, fontSize = 12.sp)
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
