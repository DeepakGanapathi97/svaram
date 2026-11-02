package com.deepakganapathi.svaram.overlay

import android.annotation.SuppressLint
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.*
import android.content.pm.ServiceInfo
import android.graphics.PixelFormat
import android.os.*
import android.service.quicksettings.TileService
import android.view.*
import androidx.compose.runtime.collectAsState
import androidx.compose.ui.platform.ComposeView
import androidx.core.app.NotificationCompat
import com.deepakganapathi.svaram.R
import com.deepakganapathi.svaram.SvaramApp
import com.deepakganapathi.svaram.accessibility.AccessibilityBridgeService
import com.deepakganapathi.svaram.api.DictationResult
import com.deepakganapathi.svaram.api.SvaramApiClient
import com.deepakganapathi.svaram.audio.AudioCaptureService
import com.deepakganapathi.svaram.data.AppDatabase
import com.deepakganapathi.svaram.data.PreferencesManager
import com.deepakganapathi.svaram.ipc.ISvaramAccessibilityService
import com.deepakganapathi.svaram.ipc.ISvaramCallback
import com.deepakganapathi.svaram.models.DictationRecord
import com.deepakganapathi.svaram.models.PillState
import com.deepakganapathi.svaram.session.DictationSession
import com.deepakganapathi.svaram.session.InsertionOutcome
import com.deepakganapathi.svaram.session.ToggleAction
import com.deepakganapathi.svaram.tiles.SvaramTileService
import com.deepakganapathi.svaram.ui.MainActivity
import kotlinx.coroutines.*

class SvaramOverlayService : Service() {

    companion object {
        const val ACTION_START_RECORDING = "com.deepakganapathi.svaram.ACTION_START_RECORDING"
        const val ACTION_STOP_RECORDING = "com.deepakganapathi.svaram.ACTION_STOP_RECORDING"
        const val ACTION_TOGGLE_RECORDING = "com.deepakganapathi.svaram.ACTION_TOGGLE_RECORDING"
        const val ACTION_HIDE_PILL = "com.deepakganapathi.svaram.ACTION_HIDE_PILL"
        private const val NOTIFICATION_CHANNEL_ID = "svaram_overlay_channel"
        private const val NOTIFICATION_ID = 1001
        var isServiceRunning = false; private set
    }

    private val serviceScope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private lateinit var windowManager: WindowManager
    private lateinit var prefsManager: PreferencesManager
    private lateinit var database: AppDatabase
    private lateinit var apiClient: SvaramApiClient
    private lateinit var dictationSession: DictationSession
    private val audioCapture = AudioCaptureService()
    private var overlayContainer: BubbleOverlayContainer? = null
    private var overlayParams: WindowManager.LayoutParams? = null
    private var vibrator: Vibrator? = null
    private var accessibilityBinder: ISvaramAccessibilityService? = null
    private var isBoundToAccessibility = false
    private var activeTargetPackage: String = ""
    private var activeTargetAppLabel: String = ""

    private val accessibilityCallback = object : ISvaramCallback.Stub() {
        override fun onFocusStateChanged(isFocused: Boolean, packageName: String) {
            if (isFocused && prefsManager.isFloatingPillEnabled()) {
                serviceScope.launch { overlayContainer?.visibility = View.VISIBLE }
            }
        }
        override fun onTypingDetected() {
            if (dictationSession.pillState.value is PillState.Resting) return
        }
    }

    private val serviceConnection = object : ServiceConnection {
        override fun onServiceConnected(name: ComponentName?, service: IBinder?) {
            accessibilityBinder = ISvaramAccessibilityService.Stub.asInterface(service)
            isBoundToAccessibility = true
            try { accessibilityBinder?.registerCallback(accessibilityCallback) } catch (_: Exception) {}
        }
        override fun onServiceDisconnected(name: ComponentName?) {
            accessibilityBinder = null; isBoundToAccessibility = false; scheduleAccessibilityRebind()
        }
        override fun onBindingDied(name: ComponentName?) {
            accessibilityBinder = null; isBoundToAccessibility = false; scheduleAccessibilityRebind()
        }
    }

    override fun onCreate() {
        super.onCreate()
        isServiceRunning = true
        windowManager = getSystemService(Context.WINDOW_SERVICE) as WindowManager
        val app = application as SvaramApp
        prefsManager = app.preferencesManager; database = app.database; apiClient = app.apiClient
        vibrator = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            (getSystemService(Context.VIBRATOR_MANAGER_SERVICE) as? VibratorManager)?.defaultVibrator
        } else {
            @Suppress("DEPRECATION") getSystemService(Context.VIBRATOR_SERVICE) as? Vibrator
        }
        dictationSession = DictationSession(
            scope = serviceScope, apiClient = apiClient,
            onTextReceived = { res, dur, lat -> handleDictationResult(res, dur, lat) },
            onHaptic = { type -> triggerHaptic(type) }
        )
        audioCapture.onDurationWarning = { triggerHaptic(DictationSession.HapticType.TICK) }
        audioCapture.onMaxDurationReached = { stopVoiceCaptureAndProcess() }
        createNotificationChannel()
        val fgsType = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE or ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE
        } else ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE
        startForeground(NOTIFICATION_ID, buildForegroundNotification(), fgsType)
        updateTileState()
        bindToAccessibilityService()
        setupOverlayView()
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        when (intent?.action) {
            ACTION_START_RECORDING -> startVoiceCapture()
            ACTION_STOP_RECORDING -> stopVoiceCaptureAndProcess()
            ACTION_TOGGLE_RECORDING -> {
                when (dictationSession.handleToggle()) {
                    ToggleAction.START -> startVoiceCapture()
                    ToggleAction.STOP -> stopVoiceCaptureAndProcess()
                    ToggleAction.IGNORED_PROCESSING -> {}
                }
            }
            ACTION_HIDE_PILL -> dismissPill()
        }
        return START_NOT_STICKY
    }

    override fun onDestroy() {
        super.onDestroy()
        isServiceRunning = false
        updateTileState()
        serviceScope.cancel()
        dictationSession.cancel()
        audioCapture.cancelRecording()
        removeOverlayView()
        unbindFromAccessibilityService()
    }

    private fun updateTileState() {
        try { TileService.requestListeningState(this, ComponentName(this, SvaramTileService::class.java)) } catch (_: Exception) {}
    }

    override fun onBind(intent: Intent?): IBinder? = null

    private fun bindToAccessibilityService() {
        try {
            bindService(Intent(this, AccessibilityBridgeService::class.java), serviceConnection, Context.BIND_AUTO_CREATE)
        } catch (_: Exception) {}
    }

    private fun scheduleAccessibilityRebind() {
        if (!isServiceRunning) return
        serviceScope.launch {
            delay(1000)
            if (isServiceRunning && !isBoundToAccessibility) bindToAccessibilityService()
        }
    }

    private fun unbindFromAccessibilityService() {
        if (isBoundToAccessibility) {
            try {
                accessibilityBinder?.unregisterCallback(accessibilityCallback)
                unbindService(serviceConnection)
            } catch (_: Exception) {}
            isBoundToAccessibility = false
        }
    }

    @SuppressLint("ClickableViewAccessibility")
    private fun setupOverlayView() {
        val dm = resources.displayMetrics
        val params = WindowManager.LayoutParams(
            WindowManager.LayoutParams.WRAP_CONTENT,
            WindowManager.LayoutParams.WRAP_CONTENT,
            WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
            WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE or
                WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN or
                WindowManager.LayoutParams.FLAG_HARDWARE_ACCELERATED,
            PixelFormat.TRANSLUCENT
        ).apply {
            gravity = Gravity.TOP or Gravity.START
            x = (dm.widthPixels / 2) - 180
            y = dm.heightPixels - 260
        }
        overlayParams = params

        val container = BubbleOverlayContainer(this)
        val composeView = ComposeView(this).apply {
            setContent {
                val state = dictationSession.pillState.collectAsState().value
                val waveBars = audioCapture.waveformBars.collectAsState().value
                val isPillEnabled = prefsManager.isFloatingPillEnabled()

                SvaramPillOverlay(
                    pillState = state,
                    waveformBars = waveBars,
                    showRestingPill = isPillEnabled,
                    onStartRecording = {
                        when (dictationSession.handleToggle()) {
                            ToggleAction.START -> startVoiceCapture()
                            ToggleAction.STOP -> stopVoiceCaptureAndProcess()
                            ToggleAction.IGNORED_PROCESSING -> {}
                        }
                    },
                    onDone = { stopVoiceCaptureAndProcess() },
                    onCancel = { cancelVoiceCapture() },
                    onRetry = { dictationSession.retry() }
                )
            }
        }

        container.setOnTouchListener(object : View.OnTouchListener {
            private var initX = 0; private var initY = 0; private var touchX = 0f; private var touchY = 0f
            override fun onTouch(v: View?, event: MotionEvent?): Boolean {
                if (event == null) return false
                when (event.action) {
                    MotionEvent.ACTION_DOWN -> {
                        initX = params.x; initY = params.y; touchX = event.rawX; touchY = event.rawY
                        return false
                    }
                    MotionEvent.ACTION_MOVE -> {
                        val dx = (event.rawX - touchX).toInt(); val dy = (event.rawY - touchY).toInt()
                        if (Math.abs(dx) > 10 || Math.abs(dy) > 10) {
                            params.x = initX + dx; params.y = initY + dy
                            try { windowManager.updateViewLayout(container, params) } catch (_: Exception) {}
                            return true
                        }
                    }
                }
                return false
            }
        })

        container.addView(composeView)
        overlayContainer = container
        try {
            windowManager.addView(container, params)
        } catch (_: Exception) {}
    }

    private fun removeOverlayView() {
        overlayContainer?.let {
            it.destroy()
            try { windowManager.removeView(it) } catch (_: Exception) {}
        }
        overlayContainer = null
    }

    private fun startVoiceCapture() {
        val started = audioCapture.startRecording(serviceScope)
        if (started) {
            dictationSession.startListening()
            serviceScope.launch(Dispatchers.IO) {
                activeTargetPackage = try { accessibilityBinder?.currentPackageName ?: "" } catch (_: Exception) { "" }
                activeTargetAppLabel = try { accessibilityBinder?.currentAppLabel ?: "" } catch (_: Exception) { "" }
            }
            (application as? SvaramApp)?.appContainer?.httpClientProvider?.prewarm()
        } else {
            dictationSession.cancel()
        }
    }

    private fun stopVoiceCaptureAndProcess() {
        if (!audioCapture.isRecording) return
        val mode = prefsManager.getActiveMode()
        val targetPackage = activeTargetPackage
        val targetAppLabel = activeTargetAppLabel
        val dictTerms = prefsManager.getDictionaryTerms()
        val activePresetId = prefsManager.getActivePresetId(mode.id)
        val customStyle = prefsManager.getCustomStyle()

        serviceScope.launch {
            val captureResult = withContext(Dispatchers.IO) { audioCapture.stopRecording() }
            dictationSession.processAudio(
                audioBytes = captureResult.audioData,
                mimeType = captureResult.mimeType,
                durationSeconds = captureResult.durationSeconds,
                modeId = mode.id,
                stylePresetId = activePresetId,
                customStyle = customStyle,
                targetPackage = targetPackage,
                appLabel = targetAppLabel,
                dictionary = dictTerms,
                processingStatusText = mode.processingStatusText
            )
        }
    }

    private suspend fun handleDictationResult(
        result: DictationResult,
        durationMs: Long,
        latencyMs: Long
    ): InsertionOutcome {
        val autoPaste = prefsManager.isAutoPasteEnabled()
        val inserted = if (autoPaste) {
            withContext(Dispatchers.IO) {
                try { accessibilityBinder?.insertText(result.text) ?: false } catch (_: Exception) { false }
            }
        } else false

        val outcome = if (inserted) {
            InsertionOutcome.INSERTED
        } else {
            val copied = copyToClipboard(result.text)
            if (copied) InsertionOutcome.COPIED else InsertionOutcome.FAILED
        }

        val timings = com.deepakganapathi.svaram.net.StageTimings(audioDurationMs = durationMs, totalLatencyMs = latencyMs)
        serviceScope.launch(Dispatchers.IO) {
            database.dictationDao().insertDictation(
                DictationRecord(
                    originalTranscript = result.transcript ?: result.text,
                    structuredOutput = result.text,
                    modeTitle = prefsManager.getActiveMode().title,
                    targetAppPackage = activeTargetPackage,
                    durationMs = durationMs,
                    billedSeconds = result.billedSeconds.coerceAtLeast(1),
                    latencyMs = latencyMs,
                    stageTimingsJson = timings.toJson()
                )
            )
            (application as? SvaramApp)?.appContainer?.httpClientProvider?.sendMetricsBeacon(
                dictationId = result.id,
                outcome = if (outcome == InsertionOutcome.INSERTED) "inserted" else "copied",
                timings = timings.toMap(),
                connectionReused = false
            )
        }
        return outcome
    }

    private fun copyToClipboard(text: String): Boolean {
        return try {
            val cm = getSystemService(Context.CLIPBOARD_SERVICE) as? ClipboardManager ?: return false
            val clip = ClipData.newPlainText("Svaram Dictation", text)
            cm.setPrimaryClip(clip)
            true
        } catch (_: Exception) {
            false
        }
    }

    private fun cancelVoiceCapture() {
        audioCapture.cancelRecording()
        dictationSession.cancel()
    }

    private fun dismissPill() = cancelVoiceCapture()

    private fun triggerHaptic(type: DictationSession.HapticType) {
        if (!prefsManager.isHapticsEnabled()) return
        val v = vibrator ?: return
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val effect = when (type) {
                DictationSession.HapticType.START -> VibrationEffect.createOneShot(35, VibrationEffect.DEFAULT_AMPLITUDE)
                DictationSession.HapticType.TICK -> VibrationEffect.createOneShot(20, 80)
                DictationSession.HapticType.SUCCESS -> VibrationEffect.createWaveform(longArrayOf(0, 40, 60, 40), -1)
                DictationSession.HapticType.ERROR -> VibrationEffect.createWaveform(longArrayOf(0, 80, 80, 80), -1)
            }
            v.vibrate(effect)
        } else {
            @Suppress("DEPRECATION") v.vibrate(50)
        }
    }

    private fun createNotificationChannel() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val channel = NotificationChannel(NOTIFICATION_CHANNEL_ID, getString(R.string.notification_channel_name), NotificationManager.IMPORTANCE_LOW).apply {
                description = getString(R.string.notification_channel_desc)
                setShowBadge(false)
            }
            getSystemService(NotificationManager::class.java)?.createNotificationChannel(channel)
        }
    }

    private fun buildForegroundNotification(): Notification {
        val flags = PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        val pendingOpenApp = PendingIntent.getActivity(this, 0, Intent(this, MainActivity::class.java), flags)
        val pendingToggle = PendingIntent.getService(this, 1, Intent(this, SvaramOverlayService::class.java).apply { action = ACTION_TOGGLE_RECORDING }, flags)
        return NotificationCompat.Builder(this, NOTIFICATION_CHANNEL_ID)
            .setContentTitle("Svaram Dictation Active")
            .setContentText("Tap to speak or open settings")
            .setSmallIcon(R.mipmap.ic_launcher)
            .setContentIntent(pendingOpenApp)
            .addAction(R.mipmap.ic_launcher, "Speak / Toggle", pendingToggle)
            .setPriority(NotificationCompat.PRIORITY_LOW)
            .setOngoing(true)
            .build()
    }
}
