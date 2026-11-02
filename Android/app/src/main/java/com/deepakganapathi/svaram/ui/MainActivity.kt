package com.deepakganapathi.svaram.ui

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalLifecycleOwner
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.content.ContextCompat
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import androidx.lifecycle.lifecycleScope
import com.deepakganapathi.svaram.R
import com.deepakganapathi.svaram.SvaramApp
import com.deepakganapathi.svaram.overlay.SvaramOverlayService
import com.deepakganapathi.svaram.ui.screens.*
import com.deepakganapathi.svaram.ui.screens.onboarding.OnboardingScreen
import com.deepakganapathi.svaram.ui.theme.*
import com.deepakganapathi.svaram.util.PermissionUtils
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {

    private val micPermissionLauncher = registerForActivityResult(
        ActivityResultContracts.RequestPermission()
    ) { isGranted ->
        if (isGranted) {
            checkAndStartOverlayService()
        }
    }

    private val notificationPermissionLauncher = registerForActivityResult(
        ActivityResultContracts.RequestPermission()
    ) {}

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        val app = application as SvaramApp
        val prefs = app.preferencesManager
        val authManager = app.authManager

        handleAuthIntent(intent)
        requestPermissionsIfNeeded()

        setContent {
            val appTheme by prefs.themeFlow.collectAsState()
            val authStatus by authManager.authStatusFlow.collectAsState()
            val systemDark = isSystemInDarkTheme()
            val isDark = when (appTheme) {
                "dark" -> true
                "light" -> false
                else -> systemDark
            }

            SvaramTheme(darkTheme = isDark) {
                if (authStatus.isAuthenticated) {
                    MainHubScaffold(
                        app = app,
                        onToggleOverlayService = {
                            toggleOverlayService()
                        }
                    )
                } else {
                    OnboardingScreen(authManager = authManager)
                }
            }
        }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        setIntent(intent)
        handleAuthIntent(intent)
    }

    private fun handleAuthIntent(intent: Intent?) {
        val uri = intent?.data ?: return
        lifecycleScope.launch {
            (application as? SvaramApp)?.authManager?.handleCallbackUri(uri)
        }
    }

    private fun requestPermissionsIfNeeded() {
        if (ContextCompat.checkSelfPermission(this, Manifest.permission.RECORD_AUDIO) != PackageManager.PERMISSION_GRANTED) {
            micPermissionLauncher.launch(Manifest.permission.RECORD_AUDIO)
        } else {
            checkAndStartOverlayService()
        }

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            if (ContextCompat.checkSelfPermission(this, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED) {
                notificationPermissionLauncher.launch(Manifest.permission.POST_NOTIFICATIONS)
            }
        }
    }

    private fun checkAndStartOverlayService() {
        if (Settings.canDrawOverlays(this)) {
            val intent = Intent(this, SvaramOverlayService::class.java)
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                startForegroundService(intent)
            } else {
                startService(intent)
            }
        }
    }

    private fun toggleOverlayService() {
        if (!Settings.canDrawOverlays(this)) {
            val intent = Intent(
                Settings.ACTION_MANAGE_OVERLAY_PERMISSION,
                Uri.parse("package:$packageName")
            )
            startActivity(intent)
            return
        }

        val intent = Intent(this, SvaramOverlayService::class.java).apply {
            action = SvaramOverlayService.ACTION_TOGGLE_RECORDING
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            startForegroundService(intent)
        } else {
            startService(intent)
        }
    }
}

enum class NavigationTab(val title: String, val icon: ImageVector) {
    RECORD("Record", Icons.Default.Mic),
    HISTORY("History", Icons.Default.History),
    DICTIONARIES("Dictionary", Icons.Default.MenuBook),
    WALLET("Wallet", Icons.Default.AccountBalanceWallet),
    SETTINGS("Settings", Icons.Default.Settings),
    HOW_IT_WORKS("Guide", Icons.Default.HelpOutline)
}

@Composable
fun MainHubScaffold(
    app: SvaramApp,
    onToggleOverlayService: () -> Unit
) {
    val context = LocalContext.current
    val lifecycleOwner = LocalLifecycleOwner.current
    val colors = SvaramTheme.colors

    var selectedTab by remember { mutableStateOf(NavigationTab.RECORD) }
    val dictations by app.database.dictationDao().getAllDictations().collectAsState(initial = emptyList())
    val latestRecord = dictations.firstOrNull()

    var isRecordingLocal by remember { mutableStateOf(false) }

    // Live refresh of accessibility status when user returns from system settings
    var isAccessibilityActive by remember { mutableStateOf(PermissionUtils.isAccessibilityServiceEnabled(context)) }

    DisposableEffect(lifecycleOwner) {
        val observer = LifecycleEventObserver { _, event ->
            if (event == Lifecycle.Event.ON_RESUME) {
                isAccessibilityActive = PermissionUtils.isAccessibilityServiceEnabled(context)
            }
        }
        lifecycleOwner.lifecycle.addObserver(observer)
        onDispose {
            lifecycleOwner.lifecycle.removeObserver(observer)
        }
    }

    Scaffold(
        topBar = {
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .background(colors.windowBg)
                    .padding(horizontal = 18.dp, vertical = 14.dp),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Row(
                    horizontalArrangement = Arrangement.spacedBy(8.dp),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Image(
                        painter = painterResource(id = R.mipmap.ic_launcher),
                        contentDescription = "Svaram Icon",
                        modifier = Modifier
                            .size(28.dp)
                            .clip(RoundedCornerShape(6.dp))
                    )
                    Text(
                        text = "Svaram",
                        color = colors.textPrimary,
                        fontSize = 18.sp,
                        fontWeight = FontWeight.Bold
                    )
                }

                // Quick Action Pill
                Box(
                    modifier = Modifier
                        .clip(RoundedCornerShape(16.dp))
                        .background(colors.activePill)
                        .padding(horizontal = 10.dp, vertical = 5.dp)
                ) {
                    Text(
                        text = "Prepaid Wallet",
                        color = colors.activePillText,
                        fontSize = 11.sp,
                        fontWeight = FontWeight.SemiBold
                    )
                }
            }
        },
        bottomBar = {
            NavigationBar(
                containerColor = colors.windowBg,
                contentColor = colors.textPrimary
            ) {
                NavigationTab.entries.forEach { tab ->
                    val isSelected = tab == selectedTab
                    NavigationBarItem(
                        selected = isSelected,
                        onClick = { selectedTab = tab },
                        icon = {
                            Icon(
                                imageVector = tab.icon,
                                contentDescription = tab.title,
                                tint = if (isSelected) colors.activePillText else colors.inactiveNavText
                            )
                        },
                        label = {
                            Text(
                                text = tab.title,
                                color = if (isSelected) colors.activePillText else colors.inactiveNavText,
                                fontSize = 11.sp,
                                fontWeight = if (isSelected) FontWeight.SemiBold else FontWeight.Normal
                            )
                        },
                        colors = NavigationBarItemDefaults.colors(
                            indicatorColor = colors.activePill
                        )
                    )
                }
            }
        },
        containerColor = colors.canvasBg
    ) { innerPadding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(innerPadding)
        ) {
            // Prominent Accessibility Prompt Banner if disabled
            if (!isAccessibilityActive) {
                Card(
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(horizontal = 16.dp, vertical = 8.dp)
                        .clickable {
                            val intent = Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)
                            context.startActivity(intent)
                        },
                    colors = CardDefaults.cardColors(
                        containerColor = if (colors.isDark) Color(0xFF382314) else Color(0xFFFFF7ED)
                    ),
                    shape = RoundedCornerShape(12.dp),
                    border = BorderStroke(1.dp, if (colors.isDark) Color(0xFFF97316) else Color(0xFFFDBA74))
                ) {
                    Row(
                        modifier = Modifier.padding(12.dp),
                        verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.spacedBy(10.dp)
                    ) {
                        Icon(
                            imageVector = Icons.Default.Warning,
                            contentDescription = "Accessibility Warning",
                            tint = Color(0xFFEA580C),
                            modifier = Modifier.size(24.dp)
                        )
                        Column(modifier = Modifier.weight(1f)) {
                            Text(
                                text = "Enable Accessibility Service",
                                fontSize = 13.sp,
                                fontWeight = FontWeight.SemiBold,
                                color = if (colors.isDark) Color(0xFFFED7AA) else Color(0xFF9A3412)
                            )
                            Text(
                                text = "Required for automatic text insertion into active cursor position across apps.",
                                fontSize = 11.sp,
                                color = if (colors.isDark) Color(0xFFFED7AA).copy(alpha = 0.85f) else Color(0xFF9A3412).copy(alpha = 0.85f),
                                lineHeight = 15.sp
                            )
                        }
                        Button(
                            onClick = {
                                val intent = Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)
                                context.startActivity(intent)
                            },
                            colors = ButtonDefaults.buttonColors(containerColor = Color(0xFFEA580C)),
                            contentPadding = PaddingValues(horizontal = 10.dp, vertical = 4.dp),
                            shape = RoundedCornerShape(8.dp)
                        ) {
                            Text("Enable", fontSize = 11.sp, color = Color.White)
                        }
                    }
                }
            }

            Box(
                modifier = Modifier
                    .fillMaxSize()
                    .weight(1f)
            ) {
                when (selectedTab) {
                    NavigationTab.RECORD -> RecordScreen(
                        prefsManager = app.preferencesManager,
                        latestRecord = latestRecord,
                        isRecording = isRecordingLocal,
                        waveformBars = listOf(0.2f, 0.5f, 0.9f, 0.6f, 0.3f),
                        onToggleRecording = {
                            if (!isAccessibilityActive) {
                                val intent = Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)
                                context.startActivity(intent)
                            }
                            onToggleOverlayService()
                            isRecordingLocal = !isRecordingLocal
                        }
                    )
                    NavigationTab.HISTORY -> HistoryScreen(database = app.database)
                    NavigationTab.DICTIONARIES -> DictionariesScreen(prefsManager = app.preferencesManager)
                    NavigationTab.WALLET -> WalletScreen(apiClient = app.apiClient)
                    NavigationTab.SETTINGS -> SettingsScreen(prefsManager = app.preferencesManager, authManager = app.authManager)
                    NavigationTab.HOW_IT_WORKS -> HowItWorksScreen()
                }
            }
        }
    }
}
