package com.deepakganapathi.svaram.session

import com.deepakganapathi.svaram.api.DictationResult
import com.deepakganapathi.svaram.api.SvaramApiClient
import com.deepakganapathi.svaram.api.SvaramApiException
import com.deepakganapathi.svaram.api.SvaramErrorCode
import com.deepakganapathi.svaram.models.PillState
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.test.StandardTestDispatcher
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Before
import org.junit.Test
import java.io.IOException
import java.net.ConnectException
import java.net.SocketTimeoutException
import java.net.UnknownHostException

class FakeSvaramApiClient : SvaramApiClient() {
    var resultToReturn: DictationResult? = null
    var exceptionToThrow: Exception? = null
    var lastIdempotencyKey: String? = null
    var callCount: Int = 0

    override suspend fun postDictation(
        audioBytes: ByteArray,
        mimeType: String,
        modeId: String,
        stylePresetId: String?,
        customStyle: String?,
        packageName: String?,
        appLabel: String?,
        appCategory: String?,
        surroundingText: String?,
        dictionary: List<String>,
        idempotencyKey: String
    ): DictationResult {
        callCount++
        lastIdempotencyKey = idempotencyKey
        exceptionToThrow?.let { throw it }
        return resultToReturn ?: DictationResult(
            id = "test-id",
            text = "Test transcription",
            transcript = "Test transcription",
            actionTag = null,
            displayStatus = "Polished",
            billedSeconds = 2,
            newBalanceSeconds = 60,
            lowBalance = false
        )
    }
}

@OptIn(ExperimentalCoroutinesApi::class)
class DictationSessionTest {

    private val testDispatcher = StandardTestDispatcher()
    private lateinit var fakeApiClient: FakeSvaramApiClient
    private val hapticEvents = mutableListOf<DictationSession.HapticType>()

    @Before
    fun setUp() {
        fakeApiClient = FakeSvaramApiClient()
        hapticEvents.clear()
    }

    @Test
    fun testRapidDoubleToggleIgnoredDuringProcessing() = runTest(testDispatcher) {
        val session = DictationSession(
            scope = this,
            apiClient = fakeApiClient,
            onTextReceived = { _, _, _ -> InsertionOutcome.INSERTED },
            onHaptic = { hapticEvents.add(it) }
        )

        assertEquals(ToggleAction.START, session.handleToggle())
        assertEquals(ToggleAction.STOP, session.handleToggle())

        session.processAudio(
            audioBytes = ByteArray(100),
            mimeType = "audio/aac",
            durationSeconds = 2.0,
            modeId = "smart",
            targetPackage = "com.slack",
            dictionary = emptyList()
        )

        assertTrue(session.pillState.value is PillState.Processing)

        // Rapid double-toggle while in Processing state MUST be ignored with tick haptic (BUG-22)
        val action = session.handleToggle()
        assertEquals(ToggleAction.IGNORED_PROCESSING, action)
        assertTrue(hapticEvents.contains(DictationSession.HapticType.TICK))
    }

    @Test
    fun testCancelAbortsSessionCleanly() = runTest(testDispatcher) {
        val session = DictationSession(
            scope = this,
            apiClient = fakeApiClient,
            onTextReceived = { _, _, _ -> InsertionOutcome.INSERTED },
            onHaptic = { hapticEvents.add(it) }
        )

        session.startListening()
        assertTrue(session.pillState.value is PillState.Listening)

        session.cancel()
        assertTrue(session.pillState.value is PillState.Resting)
        assertTrue(hapticEvents.contains(DictationSession.HapticType.TICK))
    }

    @Test
    fun testShortAudioShowsHoldOnKeepTalking() = runTest(testDispatcher) {
        val session = DictationSession(
            scope = this,
            apiClient = fakeApiClient,
            onTextReceived = { _, _, _ -> InsertionOutcome.INSERTED },
            onHaptic = { hapticEvents.add(it) }
        )

        session.processAudio(
            audioBytes = ByteArray(50),
            mimeType = "audio/aac",
            durationSeconds = 0.4,
            modeId = "smart",
            targetPackage = "com.slack",
            dictionary = emptyList()
        )

        val state = session.pillState.value
        assertTrue(state is PillState.Error)
        assertEquals("Hold on, keep talking", (state as PillState.Error).message)
        assertFalse(state.canRetry)
    }

    @Test
    fun testInsufficientBalanceErrorMapping() = runTest(testDispatcher) {
        fakeApiClient.exceptionToThrow = SvaramApiException(
            SvaramErrorCode.INSUFFICIENT_BALANCE,
            "Out of balance"
        )

        val session = DictationSession(
            scope = this,
            apiClient = fakeApiClient,
            onTextReceived = { _, _, _ -> InsertionOutcome.INSERTED },
            onHaptic = { hapticEvents.add(it) }
        )

        session.processAudio(
            audioBytes = ByteArray(100),
            mimeType = "audio/aac",
            durationSeconds = 2.0,
            modeId = "smart",
            targetPackage = "com.slack",
            dictionary = emptyList()
        )

        testScheduler.runCurrent()

        val state = session.pillState.value
        assertTrue(state is PillState.Error)
        assertEquals("Out of minutes", (state as PillState.Error).message)
        assertFalse(state.canRetry)

        // After 2.5s, auto-resets to Resting
        advanceTimeBy(2600)
        assertTrue(session.pillState.value is PillState.Resting)
    }

    @Test
    fun testAirplaneModeAndNetworkErrorMapping() {
        val (errorTitle1, canRetry1) = DictationSession.mapExceptionToCopy(UnknownHostException())
        assertEquals("No connection", errorTitle1)
        assertTrue(canRetry1)

        val (errorTitle2, canRetry2) = DictationSession.mapExceptionToCopy(ConnectException())
        assertEquals("No connection", errorTitle2)
        assertTrue(canRetry2)

        val (errorTitle3, canRetry3) = DictationSession.mapExceptionToCopy(SocketTimeoutException())
        assertEquals("Connection timed out", errorTitle3)
        assertTrue(canRetry3)

        val (errorTitle4, canRetry4) = DictationSession.mapExceptionToCopy(IOException())
        assertEquals("Network error", errorTitle4)
        assertTrue(canRetry4)
    }

    @Test
    fun testCopiedToClipboardShowsOnlyWhenCopied() = runTest(testDispatcher) {
        fakeApiClient.resultToReturn = DictationResult(
            id = "d1",
            text = "Hello world",
            transcript = "Hello world",
            actionTag = null,
            displayStatus = "Polished",
            billedSeconds = 2,
            newBalanceSeconds = 100,
            lowBalance = false
        )

        // When clipboard copy succeeds
        val session1 = DictationSession(
            scope = this,
            apiClient = fakeApiClient,
            onTextReceived = { _, _, _ -> InsertionOutcome.COPIED },
            onHaptic = { hapticEvents.add(it) }
        )

        session1.processAudio(
            audioBytes = ByteArray(100),
            mimeType = "audio/aac",
            durationSeconds = 2.0,
            modeId = "smart",
            targetPackage = "com.slack",
            dictionary = emptyList()
        )

        testScheduler.runCurrent()
        val state1 = session1.pillState.value
        assertTrue(state1 is PillState.Completed)
        assertEquals("Copied to clipboard", (state1 as PillState.Completed).message)

        // When both paste and copy fail
        val session2 = DictationSession(
            scope = this,
            apiClient = fakeApiClient,
            onTextReceived = { _, _, _ -> InsertionOutcome.FAILED },
            onHaptic = { hapticEvents.add(it) }
        )

        session2.processAudio(
            audioBytes = ByteArray(100),
            mimeType = "audio/aac",
            durationSeconds = 2.0,
            modeId = "smart",
            targetPackage = "com.slack",
            dictionary = emptyList()
        )

        testScheduler.runCurrent()
        val state2 = session2.pillState.value
        assertTrue(state2 is PillState.Error)
        assertEquals("Could not insert", (state2 as PillState.Error).message)
    }

    @Test
    fun testFailedAudioRetainedForRetryWithSameIdempotencyKey() = runTest(testDispatcher) {
        fakeApiClient.exceptionToThrow = IOException("Simulated network drop")

        val session = DictationSession(
            scope = this,
            apiClient = fakeApiClient,
            onTextReceived = { _, _, _ -> InsertionOutcome.INSERTED },
            onHaptic = { hapticEvents.add(it) }
        )

        val originalKey = "idempotency-key-12345"
        session.processAudio(
            audioBytes = ByteArray(100),
            mimeType = "audio/aac",
            durationSeconds = 2.0,
            modeId = "smart",
            targetPackage = "com.slack",
            dictionary = emptyList(),
            idempotencyKey = originalKey
        )

        testScheduler.runCurrent()

        val state = session.pillState.value
        assertTrue(state is PillState.Error)
        assertTrue((state as PillState.Error).canRetry)
        assertEquals(1, fakeApiClient.callCount)
        assertEquals(originalKey, fakeApiClient.lastIdempotencyKey)

        // User hits Retry within 10 seconds
        fakeApiClient.exceptionToThrow = null
        session.retry()
        testScheduler.runCurrent()

        assertEquals(2, fakeApiClient.callCount)
        // Verify same idempotency key used on retry
        assertEquals(originalKey, fakeApiClient.lastIdempotencyKey)
        assertTrue(session.pillState.value is PillState.Completed)
    }
}
