package com.deepakganapathi.svaram.session

import com.deepakganapathi.svaram.api.DictationResult
import com.deepakganapathi.svaram.api.SvaramApiClient
import com.deepakganapathi.svaram.api.SvaramApiException
import com.deepakganapathi.svaram.api.SvaramErrorCode
import com.deepakganapathi.svaram.models.PillState
import kotlinx.coroutines.*
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import java.io.IOException
import java.net.ConnectException
import java.net.SocketTimeoutException
import java.net.UnknownHostException
import java.util.UUID

enum class ToggleAction {
    START,
    STOP,
    IGNORED_PROCESSING
}

enum class InsertionOutcome {
    INSERTED,
    COPIED,
    FAILED
}

data class FailedAudioSession(
    val audioBytes: ByteArray,
    val mimeType: String,
    val durationSeconds: Double,
    val modeId: String,
    val stylePresetId: String? = null,
    val customStyle: String? = null,
    val targetPackage: String,
    val appLabel: String? = null,
    val dictionary: List<String>,
    val idempotencyKey: String,
    val timestamp: Long = System.currentTimeMillis()
)

class DictationSession(
    private val scope: CoroutineScope,
    private val apiClient: SvaramApiClient,
    private val onTextReceived: suspend (DictationResult, Long, Long) -> InsertionOutcome,
    private val onHaptic: (HapticType) -> Unit
) {
    enum class HapticType { START, TICK, SUCCESS, ERROR }

    private val _pillState = MutableStateFlow<PillState>(PillState.Resting)
    val pillState: StateFlow<PillState> = _pillState.asStateFlow()

    private var activeJob: Job? = null
    private var isRecording = false
    private var failedAudioSession: FailedAudioSession? = null
    private var clearFailedAudioJob: Job? = null

    fun handleToggle(): ToggleAction {
        return when {
            _pillState.value is PillState.Processing -> {
                onHaptic(HapticType.TICK) // Gentle tick haptic; ignore double-toggle during processing (BUG-22)
                ToggleAction.IGNORED_PROCESSING
            }
            isRecording -> {
                isRecording = false
                ToggleAction.STOP
            }
            else -> {
                isRecording = true
                ToggleAction.START
            }
        }
    }

    fun startListening() {
        cancelCurrentJob()
        isRecording = true
        _pillState.value = PillState.Listening
        onHaptic(HapticType.START)
    }

    fun cancel() {
        isRecording = false
        cancelCurrentJob()
        clearFailedAudioJob?.cancel()
        failedAudioSession = null
        onHaptic(HapticType.TICK)
        _pillState.value = PillState.Resting
    }

    fun retry() {
        val cached = failedAudioSession ?: return
        clearFailedAudioJob?.cancel()
        processAudio(
            audioBytes = cached.audioBytes,
            mimeType = cached.mimeType,
            durationSeconds = cached.durationSeconds,
            modeId = cached.modeId,
            stylePresetId = cached.stylePresetId,
            customStyle = cached.customStyle,
            targetPackage = cached.targetPackage,
            appLabel = cached.appLabel,
            dictionary = cached.dictionary,
            processingStatusText = "Retrying...",
            idempotencyKey = cached.idempotencyKey
        )
    }

    fun processAudio(
        audioBytes: ByteArray,
        mimeType: String,
        durationSeconds: Double,
        modeId: String,
        stylePresetId: String? = null,
        customStyle: String? = null,
        targetPackage: String,
        appLabel: String? = null,
        dictionary: List<String>,
        processingStatusText: String = "Polishing...",
        idempotencyKey: String = UUID.randomUUID().toString()
    ) {
        cancelCurrentJob()
        isRecording = false

        if (durationSeconds < 0.6) {
            _pillState.value = PillState.Error("Hold on, keep talking")
            onHaptic(HapticType.TICK)
            scheduleResting(1500)
            return
        }

        _pillState.value = PillState.Processing(processingStatusText)
        val startTime = System.currentTimeMillis()

        activeJob = scope.launch {
            try {
                val result = apiClient.postDictation(
                    audioBytes = audioBytes,
                    mimeType = mimeType,
                    modeId = modeId,
                    stylePresetId = stylePresetId,
                    customStyle = customStyle,
                    packageName = targetPackage,
                    appLabel = appLabel,
                    dictionary = dictionary,
                    idempotencyKey = idempotencyKey
                )

                val durationMs = (durationSeconds * 1000).toLong()
                val latencyMs = System.currentTimeMillis() - startTime

                val outcome = onTextReceived(result, durationMs, latencyMs)
                failedAudioSession = null

                when (outcome) {
                    InsertionOutcome.INSERTED -> {
                        onHaptic(HapticType.SUCCESS)
                        _pillState.value = PillState.Completed(result.displayStatus ?: "Polished & Pasted")
                    }
                    InsertionOutcome.COPIED -> {
                        onHaptic(HapticType.SUCCESS)
                        _pillState.value = PillState.Completed("Copied to clipboard")
                    }
                    InsertionOutcome.FAILED -> {
                        onHaptic(HapticType.ERROR)
                        _pillState.value = PillState.Error("Could not insert")
                    }
                }
                delay(1200)
                _pillState.value = PillState.Resting

            } catch (_: CancellationException) {
                // Cancelled cleanly (e.g. user tapped ✕)
                _pillState.value = PillState.Resting
            } catch (e: Exception) {
                onHaptic(HapticType.ERROR)
                val (errorTitle, isRetryable) = mapExceptionToCopy(e)

                if (isRetryable) {
                    failedAudioSession = FailedAudioSession(
                        audioBytes = audioBytes,
                        mimeType = mimeType,
                        durationSeconds = durationSeconds,
                        modeId = modeId,
                        stylePresetId = stylePresetId,
                        customStyle = customStyle,
                        targetPackage = targetPackage,
                        appLabel = appLabel,
                        dictionary = dictionary,
                        idempotencyKey = idempotencyKey
                    )
                    clearFailedAudioJob = scope.launch {
                        delay(10_000)
                        failedAudioSession = null
                        if (_pillState.value is PillState.Error) {
                            _pillState.value = PillState.Resting
                        }
                    }
                } else {
                    failedAudioSession = null
                }

                _pillState.value = PillState.Error(message = errorTitle, canRetry = isRetryable)
                if (!isRetryable) {
                    scheduleResting(2500)
                }
            }
        }
    }

    private fun cancelCurrentJob() {
        activeJob?.cancel()
        activeJob = null
    }

    private fun scheduleResting(delayMs: Long) {
        scope.launch {
            delay(delayMs)
            if (_pillState.value is PillState.Error || _pillState.value is PillState.Completed) {
                _pillState.value = PillState.Resting
            }
        }
    }

    companion object {
        fun mapExceptionToCopy(e: Throwable): Pair<String, Boolean> {
            return when (e) {
                is SvaramApiException -> Pair(e.code.title, e.retryable)
                is UnknownHostException, is ConnectException -> Pair("No connection", true)
                is SocketTimeoutException -> Pair("Connection timed out", true)
                is IOException -> Pair("Network error", true)
                else -> Pair("Something went wrong", false)
            }
        }
    }
}
