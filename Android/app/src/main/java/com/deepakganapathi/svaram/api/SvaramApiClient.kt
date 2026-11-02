package com.deepakganapathi.svaram.api

import android.util.Log
import com.deepakganapathi.svaram.auth.AuthManager
import com.deepakganapathi.svaram.net.HttpClientProvider
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import okhttp3.*
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.RequestBody.Companion.toRequestBody
import org.json.JSONArray
import org.json.JSONObject
import java.io.IOException
import java.util.UUID

/**
 * SvaramApiClient executes authenticated calls to /api/v1 on the hosted Svaram backend.
 * Replaces legacy provider API calls (AND-03).
 */
open class SvaramApiClient(
    private val authManager: AuthManager? = null,
    private val httpClientProvider: HttpClientProvider? = null,
    private val baseUrl: String = HttpClientProvider.DEFAULT_BASE_URL
) {
    companion object {
        private const val TAG = "SvaramApiClient"
        private const val CLIENT_VERSION = "1.0.0"
        private const val PLATFORM = "android"
    }

    open suspend fun postDictation(
        audioBytes: ByteArray,
        mimeType: String,
        modeId: String,
        stylePresetId: String? = null,
        customStyle: String? = null,
        packageName: String? = null,
        appLabel: String? = null,
        appCategory: String? = null,
        surroundingText: String? = null,
        dictionary: List<String> = emptyList(),
        idempotencyKey: String = UUID.randomUUID().toString()
    ): DictationResult = withContext(Dispatchers.IO) {
        val token = authManager?.refreshSessionIfNeeded() ?: ""
        val url = "$baseUrl/dictations"

        val metaJson = JSONObject().apply {
            put("mode", modeId)
            if (!stylePresetId.isNullOrBlank()) put("style_preset_id", stylePresetId)
            if (!customStyle.isNullOrBlank()) put("custom_style", customStyle)
            if (!surroundingText.isNullOrBlank()) put("surrounding_text", surroundingText)
            put("platform", PLATFORM)
            put("client_version", CLIENT_VERSION)

            val dictArray = JSONArray()
            dictionary.forEach { dictArray.put(it) }
            put("dictionary", dictArray)

            if (!packageName.isNullOrBlank() || !appLabel.isNullOrBlank()) {
                val appCtx = JSONObject().apply {
                    put("package_name", packageName ?: "")
                    put("display_label", appLabel ?: "")
                    put("category", appCategory ?: "other")
                }
                put("app_context", appCtx)
            }
        }

        val filename = if (mimeType.contains("aac")) "audio.aac" else "audio.wav"
        val audioRequestBody = audioBytes.toRequestBody(mimeType.toMediaType())

        val multipartBody = MultipartBody.Builder()
            .setType(MultipartBody.FORM)
            .addFormDataPart("meta", metaJson.toString())
            .addFormDataPart("audio", filename, audioRequestBody)
            .build()

        val request = Request.Builder()
            .url(url)
            .post(multipartBody)
            .header("Authorization", "Bearer $token")
            .header("Idempotency-Key", idempotencyKey)
            .header("User-Agent", "Svaram-Android/$CLIENT_VERSION")
            .build()

        val client = httpClientProvider?.okHttpClient ?: throw IOException("Client not configured")
        val response = client.newCall(request).execute()
        val respBody = response.body?.string() ?: ""

        if (!response.isSuccessful) {
            handleErrorResponse(response.code, respBody)
        }

        val json = JSONObject(respBody)
        DictationResult(
            id = json.optString("dictation_id", idempotencyKey),
            text = json.getString("text"),
            transcript = if (json.has("transcript") && !json.isNull("transcript")) json.getString("transcript") else null,
            actionTag = if (json.has("action_tag") && !json.isNull("action_tag")) json.getString("action_tag") else null,
            displayStatus = if (json.has("display_status") && !json.isNull("display_status")) json.getString("display_status") else null,
            billedSeconds = json.optInt("billed_seconds", 0),
            newBalanceSeconds = json.optInt("new_balance_seconds", 0),
            lowBalance = json.optBoolean("low_balance", false)
        )
    }

    suspend fun fetchWallet(): WalletInfo = withContext(Dispatchers.IO) {
        val token = authManager?.refreshSessionIfNeeded() ?: ""
        val url = "$baseUrl/wallet"

        val request = Request.Builder()
            .url(url)
            .get()
            .header("Authorization", "Bearer $token")
            .header("User-Agent", "Svaram-Android/$CLIENT_VERSION")
            .build()

        val client = httpClientProvider?.okHttpClient ?: throw IOException("Client not configured")
        val response = client.newCall(request).execute()
        val respBody = response.body?.string() ?: ""

        if (!response.isSuccessful) {
            handleErrorResponse(response.code, respBody)
        }

        val json = JSONObject(respBody)
        WalletInfo(
            trialSeconds = json.optInt("trial_seconds", 0),
            paidSeconds = json.optInt("paid_seconds", 0),
            totalSeconds = json.optInt("total_seconds", 0),
            isLowBalance = json.optBoolean("is_low_balance", false)
        )
    }

    suspend fun fetchConfig(): JSONObject = withContext(Dispatchers.IO) {
        val url = "$baseUrl/config"
        val request = Request.Builder()
            .url(url)
            .get()
            .header("User-Agent", "Svaram-Android/$CLIENT_VERSION")
            .build()

        val client = httpClientProvider?.okHttpClient ?: throw IOException("Client not configured")
        val response = client.newCall(request).execute()
        val respBody = response.body?.string() ?: "{}"
        if (!response.isSuccessful) {
            throw IOException("Config request failed: HTTP ${response.code}")
        }
        JSONObject(respBody)
    }

    private fun handleErrorResponse(statusCode: Int, bodyString: String): Nothing {
        var codeEnum = SvaramErrorCode.INTERNAL
        var message = "Request failed with HTTP $statusCode"
        var retryable = false

        try {
            val root = JSONObject(bodyString)
            val errObj = root.optJSONObject("error")
            if (errObj != null) {
                val codeStr = errObj.optString("code", "")
                codeEnum = SvaramErrorCode.fromCode(codeStr)
                message = errObj.optString("message", codeEnum.body)
                retryable = errObj.optBoolean("retryable", codeEnum.isRetryable)
            }
        } catch (_: Exception) {
            if (statusCode == 401) codeEnum = SvaramErrorCode.UNAUTHENTICATED
            if (statusCode == 429) codeEnum = SvaramErrorCode.RATE_LIMITED
            if (statusCode == 503) codeEnum = SvaramErrorCode.ENGINE_UNAVAILABLE
        }

        Log.w(TAG, "Server error [${codeEnum.code}]: $message")
        throw SvaramApiException(codeEnum, message, retryable)
    }
}
