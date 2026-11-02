package com.deepakganapathi.svaram.api

import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test

class SvaramApiClientTest {

    @Test
    fun testErrorCodeCatalogMapping() {
        val insufficientBalance = SvaramErrorCode.fromCode("INSUFFICIENT_BALANCE")
        assertEquals(SvaramErrorCode.INSUFFICIENT_BALANCE, insufficientBalance)
        assertEquals("Out of minutes", insufficientBalance.title)
        assertEquals("Your dictation is saved. Add minutes from ₹10.", insufficientBalance.body)
        assertFalse(insufficientBalance.isRetryable)

        val noSpeech = SvaramErrorCode.fromCode("NO_SPEECH_DETECTED")
        assertEquals(SvaramErrorCode.NO_SPEECH_DETECTED, noSpeech)
        assertEquals("Didn't catch that", noSpeech.title)
        assertTrue(noSpeech.isRetryable)

        val pending = SvaramErrorCode.fromCode("ACCOUNT_PENDING")
        assertEquals("Approval pending", pending.title)
        assertEquals("Your account is in the founding access queue.", pending.body)

        val unknown = SvaramErrorCode.fromCode("UNKNOWN_CODE")
        assertEquals(SvaramErrorCode.INTERNAL, unknown)
        assertEquals("Something went wrong", unknown.title)
    }

    @Test
    fun testDictationResultParsing() {
        val jsonStr = """
            {
                "dictation_id": "test-uuid-1234",
                "text": "Hello world from Svaram",
                "transcript": "hello world from svaram",
                "action_tag": "PASSED",
                "display_status": "Cleaned & Pasted",
                "billed_seconds": 15,
                "new_balance_seconds": 3600,
                "low_balance": false
            }
        """.trimIndent()

        val json = JSONObject(jsonStr)
        val result = DictationResult(
            id = json.getString("dictation_id"),
            text = json.getString("text"),
            transcript = json.optString("transcript", null),
            actionTag = json.optString("action_tag", null),
            displayStatus = json.optString("display_status", null),
            billedSeconds = json.getInt("billed_seconds"),
            newBalanceSeconds = json.getInt("new_balance_seconds"),
            lowBalance = json.getBoolean("low_balance")
        )

        assertEquals("test-uuid-1234", result.id)
        assertEquals("Hello world from Svaram", result.text)
        assertEquals("hello world from svaram", result.transcript)
        assertEquals(15, result.billedSeconds)
        assertEquals(3600, result.newBalanceSeconds)
        assertFalse(result.lowBalance)
    }

    @Test
    fun testWalletInfoCalculations() {
        val wallet = WalletInfo(
            trialSeconds = 3600,
            paidSeconds = 6000,
            totalSeconds = 9600,
            isLowBalance = false
        )

        assertEquals(160, wallet.totalMinutes)
        assertEquals(100.0, wallet.paidRupees, 0.01)
        assertFalse(wallet.isLowBalance)
    }
}
