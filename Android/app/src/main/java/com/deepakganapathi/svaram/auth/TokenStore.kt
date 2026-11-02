package com.deepakganapathi.svaram.auth

import android.content.Context
import android.content.SharedPreferences
import androidx.security.crypto.EncryptedSharedPreferences
import androidx.security.crypto.MasterKey

/**
 * TokenStore manages token persistence:
 * Refresh tokens are persisted in Android Keystore backed EncryptedSharedPreferences.
 * Access tokens are kept strictly in-memory (AND-03, SEC-19).
 */
class TokenStore(context: Context) {

    companion object {
        private const val PREFS_FILE = "svaram_auth_secure"
        private const val KEY_REFRESH_TOKEN = "refresh_token"
    }

    private val masterKey by lazy {
        MasterKey.Builder(context.applicationContext)
            .setKeyScheme(MasterKey.KeyScheme.AES256_GCM)
            .build()
    }

    private val encryptedPrefs: SharedPreferences by lazy {
        EncryptedSharedPreferences.create(
            context.applicationContext,
            PREFS_FILE,
            masterKey,
            EncryptedSharedPreferences.PrefKeyEncryptionScheme.AES256_SIV,
            EncryptedSharedPreferences.PrefValueEncryptionScheme.AES256_GCM
        )
    }

    @Volatile
    var accessToken: String? = null
        private set

    @Volatile
    private var expiresAtMs: Long = 0L

    val hasValidAccessToken: Boolean
        get() {
            val token = accessToken
            return !token.isNullOrBlank() && System.currentTimeMillis() < (expiresAtMs - 60_000L)
        }

    fun setAccessToken(token: String, expiresInSeconds: Long) {
        this.accessToken = token
        this.expiresAtMs = System.currentTimeMillis() + (expiresInSeconds * 1000L)
    }

    fun saveRefreshToken(refreshToken: String) {
        encryptedPrefs.edit().putString(KEY_REFRESH_TOKEN, refreshToken).apply()
    }

    fun loadRefreshToken(): String? {
        return try {
            encryptedPrefs.getString(KEY_REFRESH_TOKEN, null)
        } catch (_: Exception) {
            null
        }
    }

    fun deleteRefreshToken() {
        encryptedPrefs.edit().remove(KEY_REFRESH_TOKEN).apply()
    }

    fun clear() {
        accessToken = null
        expiresAtMs = 0L
        deleteRefreshToken()
    }
}
