package com.deepakganapathi.svaram.data

import android.content.Context
import android.content.SharedPreferences
import androidx.security.crypto.EncryptedSharedPreferences
import androidx.security.crypto.MasterKey
import com.deepakganapathi.svaram.models.OutputMode
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import org.json.JSONArray

class PreferencesManager(context: Context) {

    // Lazy MasterKey and EncryptedSharedPreferences (AND-01, BUG-16)
    // Avoids expensive Keystore initialization on the main startup thread.
    private val masterKey by lazy {
        MasterKey.Builder(context.applicationContext)
            .setKeyScheme(MasterKey.KeyScheme.AES256_GCM)
            .build()
    }

    // SEC-19: Stop silent plaintext fallback. Surface error instead.
    private val encryptedPrefs: SharedPreferences by lazy {
        try {
            EncryptedSharedPreferences.create(
                context.applicationContext,
                "svaram_encrypted_prefs",
                masterKey,
                EncryptedSharedPreferences.PrefKeyEncryptionScheme.AES256_SIV,
                EncryptedSharedPreferences.PrefValueEncryptionScheme.AES256_GCM
            )
        } catch (e: Exception) {
            android.util.Log.e("PreferencesManager", "SEC-19: Encrypted storage initialization failed", e)
            throw SecurityException("Secure storage unavailable: ${e.message}", e)
        }
    }

    private val standardPrefs: SharedPreferences =
        context.getSharedPreferences("svaram_general_prefs", Context.MODE_PRIVATE)

    // Reactive StateFlows for UI observation
    private val _apiKeyFlow by lazy { MutableStateFlow(getApiKey()) }
    val apiKeyFlow: StateFlow<String> get() = _apiKeyFlow.asStateFlow()

    private val _activeModeFlow = MutableStateFlow(getActiveMode())
    val activeModeFlow: StateFlow<OutputMode> = _activeModeFlow.asStateFlow()

    private val _dictionaryFlow = MutableStateFlow(getDictionaryTerms())
    val dictionaryFlow: StateFlow<List<String>> = _dictionaryFlow.asStateFlow()

    private val _themeFlow = MutableStateFlow(getAppTheme())
    val themeFlow: StateFlow<String> = _themeFlow.asStateFlow()

    // App Theme ("light", "dark", "system")
    fun getAppTheme(): String = standardPrefs.getString(KEY_THEME, "light") ?: "light"

    fun setAppTheme(theme: String) {
        standardPrefs.edit().putString(KEY_THEME, theme).apply()
        _themeFlow.value = theme
    }

    // API Key (SEC-19: Safe read and strict error surfacing)
    fun getApiKey(): String {
        return try {
            encryptedPrefs.getString(KEY_API_KEY, "") ?: ""
        } catch (e: Exception) {
            android.util.Log.e("PreferencesManager", "SEC-19: Failed to read API key from secure storage", e)
            ""
        }
    }

    fun setApiKey(key: String) {
        try {
            encryptedPrefs.edit().putString(KEY_API_KEY, key.trim()).apply()
            _apiKeyFlow.value = key.trim()
        } catch (e: Exception) {
            android.util.Log.e("PreferencesManager", "SEC-19: Refusing plaintext fallback for secret", e)
            throw SecurityException("Unable to securely persist secret: ${e.message}", e)
        }
    }

    // Active Mode (Defaults to SMART_CONTEXTUAL for parity with macOS and backend)
    fun getActiveMode(): OutputMode {
        val raw = standardPrefs.getString(KEY_MODE, OutputMode.SMART_CONTEXTUAL.id) ?: OutputMode.SMART_CONTEXTUAL.id
        return OutputMode.fromId(raw)
    }

    fun setActiveMode(mode: OutputMode) {
        standardPrefs.edit().putString(KEY_MODE, mode.id).apply()
        _activeModeFlow.value = mode
    }

    // Active Preset per mode
    fun getActivePresetId(modeId: String): String? {
        return standardPrefs.getString("${KEY_PRESET_PREFIX}_$modeId", null)
    }

    fun setActivePresetId(modeId: String, presetId: String) {
        standardPrefs.edit().putString("${KEY_PRESET_PREFIX}_$modeId", presetId).apply()
    }

    // Custom Style Text (up to 1,000 characters)
    fun getCustomStyle(): String = standardPrefs.getString(KEY_CUSTOM_STYLE, "") ?: ""

    fun setCustomStyle(style: String) {
        val trimmed = style.take(1000)
        standardPrefs.edit().putString(KEY_CUSTOM_STYLE, trimmed).apply()
    }

    // Config Cache for offline display
    fun getCachedConfig(): String? = standardPrefs.getString(KEY_CACHED_CONFIG, null)
    fun setCachedConfig(configJson: String) = standardPrefs.edit().putString(KEY_CACHED_CONFIG, configJson).apply()

    // Custom System Prompt Template
    fun getCustomPrompt(): String = standardPrefs.getString(KEY_CUSTOM_PROMPT, "") ?: ""

    fun setCustomPrompt(prompt: String) {
        standardPrefs.edit().putString(KEY_CUSTOM_PROMPT, prompt).apply()
    }

    // Dictionary Vocabulary
    fun getDictionaryTerms(): List<String> {
        val raw = standardPrefs.getString(KEY_DICTIONARY_TERMS, null) ?: return emptyList()
        val list = mutableListOf<String>()
        val arr = JSONArray(raw)
        for (i in 0 until arr.length()) {
            list.add(arr.getString(i))
        }
        return list
    }

    fun addDictionaryTerm(term: String) {
        val trimmed = term.trim()
        if (trimmed.isBlank()) return
        val current = getDictionaryTerms().toMutableList()
        if (!current.contains(trimmed)) {
            current.add(trimmed)
            val arr = JSONArray(current)
            standardPrefs.edit().putString(KEY_DICTIONARY_TERMS, arr.toString()).apply()
            _dictionaryFlow.value = current
        }
    }

    fun removeDictionaryTerm(term: String) {
        val current = getDictionaryTerms().toMutableList()
        if (current.remove(term)) {
            val arr = JSONArray(current)
            standardPrefs.edit().putString(KEY_DICTIONARY_TERMS, arr.toString()).apply()
            _dictionaryFlow.value = current
        }
    }

    // Settings Toggles
    fun isAutoPasteEnabled(): Boolean = standardPrefs.getBoolean(KEY_AUTO_PASTE, true)
    fun setAutoPasteEnabled(enabled: Boolean) = standardPrefs.edit().putBoolean(KEY_AUTO_PASTE, enabled).apply()

    fun isHapticsEnabled(): Boolean = standardPrefs.getBoolean(KEY_HAPTICS, true)
    fun setHapticsEnabled(enabled: Boolean) = standardPrefs.edit().putBoolean(KEY_HAPTICS, enabled).apply()

    fun isFloatingPillEnabled(): Boolean = standardPrefs.getBoolean(KEY_FLOATING_PILL, true)
    fun setFloatingPillEnabled(enabled: Boolean) = standardPrefs.edit().putBoolean(KEY_FLOATING_PILL, enabled).apply()

    companion object {
        private const val KEY_API_KEY = "svaram_api_key"
        private const val KEY_MODE = "svaram_active_mode"
        private const val KEY_CUSTOM_PROMPT = "svaram_custom_prompt"
        private const val KEY_DICTIONARY_TERMS = "svaram_dictionary_terms"
        private const val KEY_AUTO_PASTE = "svaram_auto_paste"
        private const val KEY_HAPTICS = "svaram_haptics"
        private const val KEY_FLOATING_PILL = "svaram_floating_pill"
        private const val KEY_THEME = "svaram_app_theme"
        private const val KEY_PRESET_PREFIX = "svaram_preset"
        private const val KEY_CUSTOM_STYLE = "svaram_custom_style"
        private const val KEY_CACHED_CONFIG = "svaram_cached_config"
    }
}
