package com.deepakganapathi.svaram.overlay

import android.annotation.SuppressLint
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.ClipData
import android.content.ClipboardManager
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.content.ServiceConnection
import android.graphics.PixelFormat
import android.os.*
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.view.WindowManager
import androidx.compose.runtime.collectAsState
import androidx.compose.ui.platform.ComposeView
import androidx.core.app.NotificationCompat
import com.deepakganapathi.svaram.R
import com.deepakganapathi.svaram.accessibility.AccessibilityBridgeService
import com.deepakganapathi.svaram.accessibility.SvaramAccessibilityService
import com.deepakganapathi.svaram.api.GeminiService
import com.deepakganapathi.svaram.audio.AudioCaptureService
import com.deepakganapathi.svaram.data.AppDatabase
import com.deepakganapathi.svaram.data.PreferencesManager
import com.deepakganapathi.svaram.ipc.ISvaramAccessibilityService
import com.deepakganapathi.svaram.ipc.ISvaramCallback
import com.deepakganapathi.svaram.models.ActiveAppContext
import com.deepakganapathi.svaram.models.DictationRecord
import com.deepakganapathi.svaram.models.PillState
import com.deepakganapathi.svaram.ui.MainActivity
import kotlinx.coroutines.*
import kotlinx.coroutines.flow.MutableStateFlow

class SvaramOverlayService : Service() {

    companion object {
        const val ACTION_START_RECORDING = "com.deepakganapathi.svaram.ACTION_START_RECORDING"
        const val ACTION_STOP_RECORDING = "com.deepakganapathi.svaram.ACTION_STOP_RECORDING"
        const val ACTION_TOGGLE_RECORDING = "com.deepakganapathi.svaram.ACTION_TOGGLE_RECORDING"
        const val ACTION_HIDE_PILL = "com.deepakganapathi.svaram.ACTION_HIDE_PILL"

        private const val NOTIFICATION_CHANNEL_ID = "svaram_overlay_channel"
        private const val NOTIFICATION_ID = 1001

        var isServiceRunning = false
            private set
    }

    private val serviceScope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private lateinit var windowManager: WindowManager
    private lateinit var prefsManager: PreferencesManager
    private lateinit var database: AppDatabase
    private val audioCapture = AudioCaptureService()
    private val geminiService = GeminiService()

    private var overlayContainer: BubbleOverlayContainer? = null
    private var overlayParams: WindowManager.LayoutParams? = null

    private val pillStateFlow = MutableStateFlow<PillState>(PillState.Resting)
    private var vibrator: Vibrator? = null
    private var wakeLock: PowerManager.WakeLock? = null

    private fun acquireWakeLock() {
        try {
            if (wakeLock == null) {
                val pm = getSystemService(Context.POWER_SERVICE) as? PowerManager
                wakeLock = pm?.newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "Svaram:AudioRecordWakeLock")
            }
            if (wakeLock?.isHeld == false) {
                wakeLock?.acquire(60000L)
            }
        } catch (_: Exception) {}
    }

    private fun releaseWakeLock() {
        try {
            if (wakeLock?.isHeld == true) {
                wakeLock?.release()
            }
        } catch (_: Exception) {}
    }

    // IPC to SvaramAccessibilityService
    private var accessibilityBinder: ISvaramAccessibilityService? = null
    private var isBoundToAccessibility = false

    private val accessibilityCallback = object : ISvaramCallback.Stub() {
        override fun onFocusStateChanged(isFocused: Boolean, packageName: String) {
            if (isFocused && prefsManager.isFloatingPillEnabled()) {
                serviceScope.launch {
                    overlayContainer?.visibility = View.VISIBLE
                }
            }
        }
        override fun onTypingDetected() {
            // Dismiss or minimize if user starts typing manually
            if (pillStateFlow.value is PillState.Resting) return
        }
    }

    private val serviceConnection = object : ServiceConnection {
        override fun onServiceConnected(name: ComponentName?, service: IBinder?) {
            accessibilityBinder = ISvaramAccessibilityService.Stub.asInterface(service)
            isBoundToAccessibility = true
            try {
                accessibilityBinder?.registerCallback(accessibilityCallback)
            } catch (_: Exception) {}
        }

        override fun onServiceDisconnected(name: ComponentName?) {
            accessibilityBinder = null
            isBoundToAccessibility = false
        }
    }

    override fun onCreate() {
        super.onCreate()
        isServiceRunning = true
        windowManager = getSystemService(Context.WINDOW_SERVICE) as WindowManager
        prefsManager = PreferencesManager(this)
        database = AppDatabase.getDatabase(this)
        vibrator = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            val vm = getSystemService(Context.VIBRATOR_MANAGER_SERVICE) as? VibratorManager
            vm?.defaultVibrator
        } else {
            @Suppress("DEPRECATION")
            getSystemService(Context.VIBRATOR_SERVICE) as? Vibrator
        }

        createNotificationChannel()
        startForeground(NOTIFICATION_ID, buildForegroundNotification())
        bindToAccessibilityService()
        setupOverlayView()

        audioCapture.onSilenceTimeout = {
            serviceScope.launch(Dispatchers.Main) {
                if (audioCapture.isRecording) {
                    audioCapture.cancelRecording()
                    triggerHaptic(HapticType.ERROR)
                    pillStateFlow.value = PillState.Completed("No speech detected")
                    delay(1500)
                    pillStateFlow.value = PillState.Resting
                }
            }
        }
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        when (intent?.action) {
            ACTION_START_RECORDING -> startVoiceCapture()
            ACTION_STOP_RECORDING -> stopVoiceCaptureAndProcess()
            ACTION_TOGGLE_RECORDING -> {
                if (audioCapture.isRecording) {
                    stopVoiceCaptureAndProcess()
                } else {
                    startVoiceCapture()
                }
            }
            ACTION_HIDE_PILL -> dismissPill()
        }
        return START_STICKY
    }

    override fun onDestroy() {
        super.onDestroy()
        isServiceRunning = false
        serviceScope.cancel()
        audioCapture.cancelRecording()
        removeOverlayView()
        unbindFromAccessibilityService()
    }

    override fun onBind(intent: Intent?): IBinder? = null

    private fun bindToAccessibilityService() {
        val intent = Intent(this, AccessibilityBridgeService::class.java)
        try {
            bindService(intent, serviceConnection, Context.BIND_AUTO_CREATE)
        } catch (e: Exception) {
            e.printStackTrace()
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
        val displayMetrics = resources.displayMetrics
        val screenWidth = displayMetrics.widthPixels
        val screenHeight = displayMetrics.heightPixels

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
            x = (screenWidth / 2) - 180
            y = screenHeight - 260
        }
        overlayParams = params

        val container = BubbleOverlayContainer(this)
        val composeView = ComposeView(this).apply {
            setContent {
                val state = pillStateFlow.collectAsState().value
                val waveBars = audioCapture.waveformBars.collectAsState().value
                val isPillEnabled = prefsManager.isFloatingPillEnabled()

                SvaramPillOverlay(
                    pillState = state,
                    waveformBars = waveBars,
                    showRestingPill = isPillEnabled,
                    onStartRecording = { startVoiceCapture() },
                    onDone = { stopVoiceCaptureAndProcess() },
                    onCancel = { cancelVoiceCapture() }
                )
            }
        }

        // Draggable floating pill behavior with touch movement
        container.setOnTouchListener(object : View.OnTouchListener {
            private var initialX = 0
            private var initialY = 0
            private var initialTouchX = 0f
            private var initialTouchY = 0f

            override fun onTouch(v: View?, event: MotionEvent?): Boolean {
                if (event == null) return false
                when (event.action) {
                    MotionEvent.ACTION_DOWN -> {
                        initialX = params.x
                        initialY = params.y
                        initialTouchX = event.rawX
                        initialTouchY = event.rawY
                        return false
                    }
                    MotionEvent.ACTION_MOVE -> {
                        val dx = (event.rawX - initialTouchX).toInt()
                        val dy = (event.rawY - initialTouchY).toInt()
                        if (Math.abs(dx) > 10 || Math.abs(dy) > 10) {
                            params.x = initialX + dx
                            params.y = initialY + dy
                            try {
                                windowManager.updateViewLayout(container, params)
                            } catch (_: Exception) {}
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
        } catch (e: Exception) {
            e.printStackTrace()
        }
    }

    private fun removeOverlayView() {
        overlayContainer?.let {
            it.destroy()
            try {
                windowManager.removeView(it)
            } catch (_: Exception) {}
        }
        overlayContainer = null
    }

    // Dictation Flow
    private fun startVoiceCapture() {
        acquireWakeLock()
        val started = audioCapture.startRecording(serviceScope)
        if (started) {
            triggerHaptic(HapticType.START)
            pillStateFlow.value = PillState.Listening
        } else {
            releaseWakeLock()
            pillStateFlow.value = PillState.Error("Mic Permission Needed")
        }
    }

    private fun stopVoiceCaptureAndProcess() {
        if (!audioCapture.isRecording) return

        val durationSec = (System.currentTimeMillis() - audioCapture.recordingStartTime) / 1000.0
        val hasSpeech = audioCapture.hasDetectedSpeech
        releaseWakeLock()

        if (durationSec < 0.8 || !hasSpeech || (durationSec < 2.5 && !hasSpeech)) {
            audioCapture.cancelRecording()
            triggerHaptic(HapticType.ERROR)
            pillStateFlow.value = PillState.Completed("No speech detected")
            serviceScope.launch {
                delay(1500)
                pillStateFlow.value = PillState.Resting
            }
            return
        }

        triggerHaptic(HapticType.TICK)

        val mode = prefsManager.getActiveMode()
        pillStateFlow.value = PillState.Processing(mode.processingStatusText)

        serviceScope.launch {
            val audioBytes = withContext(Dispatchers.IO) {
                audioCapture.stopRecording()
            }

            val apiKey = prefsManager.getApiKey()
            val modelId = prefsManager.getActiveModel()
            val customPrompt = prefsManager.getCustomPrompt()
            val dictTerms = prefsManager.getDictionaryTerms()

            val targetPackage = accessibilityBinder?.currentPackageName ?: ""
            val appContext = ActiveAppContext(packageName = targetPackage)

            try {
                val result = geminiService.processAudio(
                    audioBytes = audioBytes,
                    apiKey = apiKey,
                    modelId = modelId,
                    mode = mode,
                    customInstruction = customPrompt,
                    appContext = appContext,
                    dictionaryTerms = dictTerms
                )

                // Save to history in Room
                withContext(Dispatchers.IO) {
                    database.dictationDao().insertDictation(
                        DictationRecord(
                            originalTranscript = result.originalTranscript,
                            structuredOutput = result.structuredOutput,
                            modeTitle = mode.title,
                            targetAppPackage = targetPackage
                        )
                    )
                }

                // Insert text via Accessibility Service with fallback to ClipboardManager
                val shouldAutoPaste = prefsManager.isAutoPasteEnabled()
                var inserted = false
                if (shouldAutoPaste) {
                    inserted = accessibilityBinder?.insertText(result.structuredOutput) ?: false
                }

                if (!inserted) {
                    // Actual system clipboard copy so user data is never lost
                    val clipboard = getSystemService(Context.CLIPBOARD_SERVICE) as? ClipboardManager
                    val clip = ClipData.newPlainText("Svaram Dictation", result.structuredOutput)
                    clipboard?.setPrimaryClip(clip)
                }

                triggerHaptic(HapticType.SUCCESS)
                pillStateFlow.value = PillState.Completed(
                    if (inserted) mode.completedStatusText else "Copied to Clipboard"
                )

                // Auto-dismiss pill after 1.2s matching macOS Svaram
                delay(1200)
                pillStateFlow.value = PillState.Resting

            } catch (e: Exception) {
                triggerHaptic(HapticType.ERROR)
                val msg = e.message ?: "Gemini API Error"
                pillStateFlow.value = PillState.Error(msg.take(35))
                delay(2500)
                pillStateFlow.value = PillState.Resting
            }
        }
    }

    private fun cancelVoiceCapture() {
        releaseWakeLock()
        audioCapture.cancelRecording()
        triggerHaptic(HapticType.TICK)
        pillStateFlow.value = PillState.Resting
    }

    private fun dismissPill() {
        cancelVoiceCapture()
        pillStateFlow.value = PillState.Resting
    }

    private enum class HapticType { START, TICK, SUCCESS, ERROR }

    private fun triggerHaptic(type: HapticType) {
        if (!prefsManager.isHapticsEnabled()) return
        val v = vibrator ?: return

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            when (type) {
                HapticType.START -> v.vibrate(VibrationEffect.createOneShot(35, VibrationEffect.DEFAULT_AMPLITUDE))
                HapticType.TICK -> v.vibrate(VibrationEffect.createOneShot(20, 80))
                HapticType.SUCCESS -> v.vibrate(VibrationEffect.createWaveform(longArrayOf(0, 40, 60, 40), -1))
                HapticType.ERROR -> v.vibrate(VibrationEffect.createWaveform(longArrayOf(0, 80, 80, 80), -1))
            }
        } else {
            @Suppress("DEPRECATION")
            v.vibrate(50)
        }
    }

    private fun createNotificationChannel() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val channel = NotificationChannel(
                NOTIFICATION_CHANNEL_ID,
                getString(R.string.notification_channel_name),
                NotificationManager.IMPORTANCE_LOW
            ).apply {
                description = getString(R.string.notification_channel_desc)
                setShowBadge(false)
            }
            val nm = getSystemService(NotificationManager::class.java)
            nm?.createNotificationChannel(channel)
        }
    }

    private fun buildForegroundNotification(): Notification {
        val openAppIntent = Intent(this, MainActivity::class.java)
        val pendingOpenApp = PendingIntent.getActivity(
            this, 0, openAppIntent,
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        )

        val toggleIntent = Intent(this, SvaramOverlayService::class.java).apply {
            action = ACTION_TOGGLE_RECORDING
        }
        val pendingToggle = PendingIntent.getService(
            this, 1, toggleIntent,
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        )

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
