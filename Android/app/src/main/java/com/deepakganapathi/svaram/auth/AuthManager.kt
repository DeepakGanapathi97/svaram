package com.deepakganapathi.svaram.auth

import android.content.Context
import android.net.Uri
import android.util.Base64
import android.util.Log
import androidx.browser.customtabs.CustomTabsIntent
import com.deepakganapathi.svaram.net.HttpClientProvider
import kotlinx.coroutines.*
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import org.json.JSONObject
import java.security.MessageDigest
import java.security.SecureRandom

/**
 * AuthManager handles PKCE authentication, token refresh, and user profile sync (AND-03).
 */
class AuthManager(
    private val context: Context,
    private val tokenStore: TokenStore,
    private val httpClientProvider: HttpClientProvider
) {
    companion object {
        private const val TAG = "AuthManager"
        const val SUPABASE_URL = "https://bphgqkpyuebnqaoosszg.supabase.co"
        const val SUPABASE_ANON_KEY = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6ImJwaGdxa3B5dWVibnFhb29zc3pnIiwicm9sZSI6ImFub24iLCJpYXQiOjE3OTI1ODQ4NzEsImV4cCI6MjEwODE2MDg3MX0.m1PD9FNq12XXOyFbHOrnyGWaAcWkszRoDHQG3Y3luDQ"
        const val CONNECT_URL = "https://svaram.in/connect"
        const val API_ME_URL = "https://api.svaram.in/api/v1/me"
    }

    private val authScope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val _authStatusFlow = MutableStateFlow<AuthStatus>(AuthStatus.SignedOut)
    val authStatusFlow: StateFlow<AuthStatus> = _authStatusFlow.asStateFlow()

    @Volatile
    private var pendingCodeVerifier: String? = null

    init {
        authScope.launch { checkInitialAuth() }
    }

    suspend fun checkInitialAuth() {
        val refreshToken = tokenStore.loadRefreshToken()
        if (refreshToken.isNullOrBlank()) {
            _authStatusFlow.value = AuthStatus.SignedOut
            return
        }

        try {
            refreshSession(refreshToken)
            fetchUserProfile()
        } catch (e: Exception) {
            Log.w(TAG, "Initial auth check failed: ${e.message}")
            tokenStore.clear()
            _authStatusFlow.value = AuthStatus.SignedOut
        }
    }

    fun startSignIn(activityContext: Context) {
        val verifier = generateCodeVerifier()
        pendingCodeVerifier = verifier
        val challenge = generateCodeChallenge(verifier)

        val uri = Uri.parse(CONNECT_URL).buildUpon()
            .appendQueryParameter("code_challenge", challenge)
            .appendQueryParameter("code_challenge_method", "S256")
            .appendQueryParameter("platform", "android")
            .build()

        _authStatusFlow.value = AuthStatus.SigningIn
        try {
            val customTabsIntent = CustomTabsIntent.Builder().setShowTitle(true).build()
            customTabsIntent.launchUrl(activityContext, uri)
        } catch (e: Exception) {
            Log.e(TAG, "Failed to launch Custom Tab: ${e.message}")
            _authStatusFlow.value = AuthStatus.SignedOut
        }
    }

    suspend fun handleCallbackUri(uri: Uri): Boolean {
        val code = uri.getQueryParameter("code")
        val error = uri.getQueryParameter("error") ?: uri.getQueryParameter("error_description")

        if (!error.isNullOrBlank()) {
            Log.w(TAG, "Auth callback error: $error")
            _authStatusFlow.value = AuthStatus.SignedOut
            return false
        }

        if (code.isNullOrBlank()) {
            Log.w(TAG, "Missing code in callback URI")
            _authStatusFlow.value = AuthStatus.SignedOut
            return false
        }

        val verifier = pendingCodeVerifier
        if (verifier.isNullOrBlank()) {
            Log.w(TAG, "Missing pending code verifier")
            _authStatusFlow.value = AuthStatus.SignedOut
            return false
        }

        return try {
            exchangeCodeForTokens(code, verifier)
            pendingCodeVerifier = null
            fetchUserProfile()
            true
        } catch (e: Exception) {
            Log.e(TAG, "Token exchange failed", e)
            _authStatusFlow.value = AuthStatus.SignedOut
            false
        }
    }

    suspend fun refreshSessionIfNeeded(): String {
        if (tokenStore.hasValidAccessToken) {
            return tokenStore.accessToken ?: error("Token unavailable")
        }

        val refreshToken = tokenStore.loadRefreshToken()
            ?: throw IllegalStateException("No refresh token stored. Sign in required.")

        return refreshSession(refreshToken)
    }

    private suspend fun exchangeCodeForTokens(authCode: String, verifier: String) = withContext(Dispatchers.IO) {
        val url = "$SUPABASE_URL/auth/v1/token?grant_type=pkce"
        val payload = JSONObject().apply {
            put("auth_code", authCode)
            put("code_verifier", verifier)
        }

        val body = payload.toString().toRequestBody("application/json".toMediaType())
        val request = Request.Builder()
            .url(url)
            .post(body)
            .header("apikey", SUPABASE_ANON_KEY)
            .header("Content-Type", "application/json")
            .build()

        val response = httpClientProvider.okHttpClient.newCall(request).execute()
        val respBody = response.body?.string() ?: ""
        if (!response.isSuccessful) {
            throw IllegalStateException("Token exchange failed: HTTP ${response.code} - $respBody")
        }

        val json = JSONObject(respBody)
        val accessToken = json.getString("access_token")
        val expiresIn = json.getLong("expires_in")
        val refreshToken = json.getString("refresh_token")

        tokenStore.setAccessToken(accessToken, expiresIn)
        tokenStore.saveRefreshToken(refreshToken)
    }

    private suspend fun refreshSession(refreshToken: String): String = withContext(Dispatchers.IO) {
        val url = "$SUPABASE_URL/auth/v1/token?grant_type=refresh_token"
        val payload = JSONObject().apply {
            put("refresh_token", refreshToken)
        }

        val body = payload.toString().toRequestBody("application/json".toMediaType())
        val request = Request.Builder()
            .url(url)
            .post(body)
            .header("apikey", SUPABASE_ANON_KEY)
            .header("Content-Type", "application/json")
            .build()

        val response = httpClientProvider.okHttpClient.newCall(request).execute()
        val respBody = response.body?.string() ?: ""
        if (!response.isSuccessful) {
            throw IllegalStateException("Token refresh failed: HTTP ${response.code}")
        }

        val json = JSONObject(respBody)
        val accessToken = json.getString("access_token")
        val expiresIn = json.getLong("expires_in")
        val newRefreshToken = json.optString("refresh_token", refreshToken)

        tokenStore.setAccessToken(accessToken, expiresIn)
        tokenStore.saveRefreshToken(newRefreshToken)
        accessToken
    }

    suspend fun fetchUserProfile(): SvaramUser = withContext(Dispatchers.IO) {
        val token = refreshSessionIfNeeded()
        val request = Request.Builder()
            .url(API_ME_URL)
            .get()
            .header("Authorization", "Bearer $token")
            .build()

        val response = httpClientProvider.okHttpClient.newCall(request).execute()
        val respBody = response.body?.string() ?: ""
        if (!response.isSuccessful) {
            throw IllegalStateException("Fetch profile failed: HTTP ${response.code}")
        }

        val json = JSONObject(respBody)
        val userJson = json.optJSONObject("user") ?: json
        val user = SvaramUser(
            id = userJson.optString("id", ""),
            email = if (userJson.has("email") && !userJson.isNull("email")) userJson.getString("email") else null,
            fullName = if (userJson.has("full_name") && !userJson.isNull("full_name")) userJson.getString("full_name")
                       else if (userJson.has("name") && !userJson.isNull("name")) userJson.getString("name") else null,
            avatarUrl = if (userJson.has("avatar_url") && !userJson.isNull("avatar_url")) userJson.getString("avatar_url") else null,
            status = userJson.optString("status", "active")
        )

        if (user.status == "pending") {
            _authStatusFlow.value = AuthStatus.PendingApproval(user.email ?: "")
        } else {
            _authStatusFlow.value = AuthStatus.SignedIn(user)
        }
        user
    }

    fun signOut() {
        tokenStore.clear()
        _authStatusFlow.value = AuthStatus.SignedOut
    }

    private fun generateCodeVerifier(): String {
        val bytes = ByteArray(32)
        SecureRandom().nextBytes(bytes)
        return Base64.encodeToString(bytes, Base64.URL_SAFE or Base64.NO_PADDING or Base64.NO_WRAP)
    }

    private fun generateCodeChallenge(verifier: String): String {
        val digest = MessageDigest.getInstance("SHA-256")
        val hash = digest.digest(verifier.toByteArray(Charsets.US_ASCII))
        return Base64.encodeToString(hash, Base64.URL_SAFE or Base64.NO_PADDING or Base64.NO_WRAP)
    }
}
