package com.deepakganapathi.svaram.api

/**
 * Consumer error catalog mapping server error codes to user-friendly titles and bodies.
 * Strictly adheres to UI/UX §9.2: zero vendor or model names in consumer-facing copy (AND-03).
 */
enum class SvaramErrorCode(val code: String, val title: String, val body: String, val isRetryable: Boolean) {
    UNAUTHENTICATED("UNAUTHENTICATED", "Sign in required", "Please sign in to continue using Svaram.", false),
    ACCOUNT_PENDING("ACCOUNT_PENDING", "Approval pending", "Your account is in the founding access queue.", false),
    ACCOUNT_SUSPENDED("ACCOUNT_SUSPENDED", "Account suspended", "Please contact support@svaram.app.", false),
    INSUFFICIENT_BALANCE("INSUFFICIENT_BALANCE", "Out of minutes", "Your dictation is saved. Add minutes from ₹10.", false),
    INVALID_REQUEST("INVALID_REQUEST", "Something went wrong", "Please try again in a moment.", false),
    AUDIO_TOO_LONG("AUDIO_TOO_LONG", "Recording too long", "Maximum recording length is 10 minutes.", false),
    AUDIO_UNSUPPORTED("AUDIO_UNSUPPORTED", "Something went wrong", "Please try again in a moment.", false),
    NO_SPEECH_DETECTED("NO_SPEECH_DETECTED", "Didn't catch that", "No charge. Try again a little closer to the mic.", true),
    CLIENT_UPDATE_REQUIRED("CLIENT_UPDATE_REQUIRED", "Update required", "A newer version of Svaram is required.", false),
    RATE_LIMITED("RATE_LIMITED", "Slow down", "Too many requests. Please wait a few seconds.", false),
    ENGINE_UNAVAILABLE("ENGINE_UNAVAILABLE", "Couldn't finish", "Saved to History. We'll retry automatically.", true),
    SERVICE_PAUSED("SERVICE_PAUSED", "Service paused", "Svaram is temporarily paused for maintenance.", false),
    INTERNAL("INTERNAL", "Something went wrong", "Please try again in a moment.", false);

    companion object {
        fun fromCode(codeStr: String): SvaramErrorCode {
            return entries.firstOrNull { it.code.equals(codeStr, ignoreCase = true) } ?: INTERNAL
        }
    }
}

class SvaramApiException(
    val code: SvaramErrorCode,
    override val message: String,
    val retryable: Boolean = code.isRetryable
) : Exception(message)

data class DictationResult(
    val id: String,
    val text: String,
    val transcript: String?,
    val actionTag: String?,
    val displayStatus: String?,
    val billedSeconds: Int,
    val newBalanceSeconds: Int,
    val lowBalance: Boolean
)

data class WalletInfo(
    val trialSeconds: Int,
    val paidSeconds: Int,
    val totalSeconds: Int,
    val isLowBalance: Boolean,
    val totalMinutes: Int = totalSeconds / 60,
    val paidRupees: Double = paidSeconds / 60.0
)

data class ConfigMode(
    val id: String,
    val title: String,
    val description: String,
    val iconName: String,
    val processingText: String,
    val completedText: String
)
