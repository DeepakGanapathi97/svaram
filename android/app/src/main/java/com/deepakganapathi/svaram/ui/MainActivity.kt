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
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.CircleShape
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
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.content.ContextCompat
import com.deepakganapathi.svaram.R
import com.deepakganapathi.svaram.SvaramApp
import com.deepakganapathi.svaram.audio.AudioCaptureService
import com.deepakganapathi.svaram.overlay.SvaramOverlayService
import com.deepakganapathi.svaram.ui.screens.*
import com.deepakganapathi.svaram.ui.theme.*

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
        val database = app.database

        requestPermissionsIfNeeded()

        setContent {
            SvaramTheme {
                MainHubScaffold(
                    app = app,
                    onToggleOverlayService = {
                        toggleOverlayService()
                    }
                )
            }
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
    SETTINGS("Settings", Icons.Default.Settings),
    HOW_IT_WORKS("Guide", Icons.Default.HelpOutline)
}

@Composable
fun MainHubScaffold(
    app: SvaramApp,
    onToggleOverlayService: () -> Unit
) {
    var selectedTab by remember { mutableStateOf(NavigationTab.RECORD) }
    val dictations by app.database.dictationDao().getAllDictations().collectAsState(initial = emptyList())
    val latestRecord = dictations.firstOrNull()

    var isRecordingLocal by remember { mutableStateOf(false) }

    Scaffold(
        topBar = {
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .background(DarkWindowBackground)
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
                        color = DarkTextPrimary,
                        fontSize = 18.sp,
                        fontWeight = FontWeight.Bold
                    )
                }

                // Quick Action Pill
                Box(
                    modifier = Modifier
                        .clip(RoundedCornerShape(16.dp))
                        .background(AccentPrimaryLight)
                        .padding(horizontal = 10.dp, vertical = 5.dp)
                ) {
                    Text(
                        text = "BYOK Zero-Sub",
                        color = AccentPrimary,
                        fontSize = 11.sp,
                        fontWeight = FontWeight.SemiBold
                    )
                }
            }
        },
        bottomBar = {
            NavigationBar(
                containerColor = DarkCardBackground,
                contentColor = DarkTextPrimary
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
                                tint = if (isSelected) AccentPrimary else DarkTextSecondary
                            )
                        },
                        label = {
                            Text(
                                text = tab.title,
                                color = if (isSelected) AccentPrimary else DarkTextSecondary,
                                fontSize = 11.sp,
                                fontWeight = if (isSelected) FontWeight.SemiBold else FontWeight.Normal
                            )
                        },
                        colors = NavigationBarItemDefaults.colors(
                            indicatorColor = AccentPrimaryLight
                        )
                    )
                }
            }
        },
        containerColor = DarkWindowBackground
    ) { innerPadding ->
        Box(
            modifier = Modifier
                .fillMaxSize()
                .padding(innerPadding)
        ) {
            when (selectedTab) {
                NavigationTab.RECORD -> RecordScreen(
                    prefsManager = app.preferencesManager,
                    latestRecord = latestRecord,
                    isRecording = isRecordingLocal,
                    waveformBars = listOf(0.2f, 0.5f, 0.9f, 0.6f, 0.3f),
                    onToggleRecording = {
                        onToggleOverlayService()
                        isRecordingLocal = !isRecordingLocal
                    }
                )
                NavigationTab.HISTORY -> HistoryScreen(database = app.database)
                NavigationTab.DICTIONARIES -> DictionariesScreen(prefsManager = app.preferencesManager)
                NavigationTab.SETTINGS -> SettingsScreen(prefsManager = app.preferencesManager)
                NavigationTab.HOW_IT_WORKS -> HowItWorksScreen()
            }
        }
    }
}
