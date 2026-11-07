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

    private val masterKey = MasterKey.Builder(context)
        .setKeyScheme(MasterKey.KeyScheme.AES256_GCM)
        .build()

    private val encryptedPrefs: SharedPreferences = try {
        EncryptedSharedPreferences.create(
            context,
            "svaram_encrypted_prefs",
            masterKey,
            EncryptedSharedPreferences.PrefKeyEncryptionScheme.AES256_SIV,
            EncryptedSharedPreferences.PrefValueEncryptionScheme.AES256_GCM
        )
    } catch (_: Exception) {
        context.getSharedPreferences("svaram_fallback_prefs", Context.MODE_PRIVATE)
    }

    private val standardPrefs: SharedPreferences =
        context.getSharedPreferences("svaram_general_prefs", Context.MODE_PRIVATE)

    // Reactive StateFlows for UI observation
    private val _apiKeyFlow = MutableStateFlow(getApiKey())
    val apiKeyFlow: StateFlow<String> = _apiKeyFlow.asStateFlow()

    private val _activeModeFlow = MutableStateFlow(getActiveMode())
    val activeModeFlow: StateFlow<OutputMode> = _activeModeFlow.asStateFlow()

    private val _activeModelFlow = MutableStateFlow(getActiveModel())
    val activeModelFlow: StateFlow<String> = _activeModelFlow.asStateFlow()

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

    // API Key
    fun getApiKey(): String = encryptedPrefs.getString(KEY_API_KEY, "") ?: ""

    fun setApiKey(key: String) {
        encryptedPrefs.edit().putString(KEY_API_KEY, key.trim()).apply()
        _apiKeyFlow.value = key.trim()
    }

    // Active Model
    fun getActiveModel(): String = standardPrefs.getString(KEY_MODEL, DEFAULT_MODEL) ?: DEFAULT_MODEL

    fun setActiveModel(model: String) {
        standardPrefs.edit().putString(KEY_MODEL, model).apply()
        _activeModelFlow.value = model
    }

    // Available Models (Deduplicated list)
    fun getAvailableModels(): List<String> {
        val raw = standardPrefs.getString(KEY_AVAILABLE_MODELS, null)
        if (raw == null) {
            return listOf("gemini-3.8-flash", "gemini-2.5-flash", "gemini-2.5-pro")
        }
        val list = mutableListOf<String>()
        val arr = JSONArray(raw)
        for (i in 0 until arr.length()) {
            list.add(arr.getString(i))
        }
        return list.ifEmpty { listOf("gemini-3.8-flash", "gemini-2.5-flash", "gemini-2.5-pro") }
    }

    fun setAvailableModels(models: List<String>) {
        val arr = JSONArray(models.distinct())
        standardPrefs.edit().putString(KEY_AVAILABLE_MODELS, arr.toString()).apply()
    }

    // Active Mode
    fun getActiveMode(): OutputMode {
        val title = standardPrefs.getString(KEY_MODE, OutputMode.POLISH.title) ?: OutputMode.POLISH.title
        return OutputMode.fromTitle(title)
    }

    fun setActiveMode(mode: OutputMode) {
        standardPrefs.edit().putString(KEY_MODE, mode.title).apply()
        _activeModeFlow.value = mode
    }

    // Custom System Prompt Template
    fun getCustomPrompt(): String = standardPrefs.getString(KEY_CUSTOM_PROMPT, "") ?: ""

    fun setCustomPrompt(prompt: String) {
        standardPrefs.edit().putString(KEY_CUSTOM_PROMPT, prompt).apply()
    }

    // Dictionary Vocabulary
    fun getDictionaryTerms(): List<String> {
        val raw = standardPrefs.getString(KEY_DICTIONARY_TERMS, null) ?: return defaultDictionaryTerms
        val list = mutableListOf<String>()
        val arr = JSONArray(raw)
        for (i in 0 until arr.length()) {
            val item = arr.getString(i)
            if (!isBlacklistedTerm(item) && !item.equals("Gemini 3.8 Flash", ignoreCase = true)) {
                list.add(item)
            }
        }
        for (defaultTerm in defaultDictionaryTerms) {
            if (!list.contains(defaultTerm)) {
                list.add(defaultTerm)
            }
        }
        return list
    }

    fun addDictionaryTerm(term: String) {
        val trimmed = term.trim()
        if (trimmed.isBlank() || isBlacklistedTerm(trimmed)) return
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
        const val DEFAULT_MODEL = "gemini-3.5-flash-lite"
        private const val KEY_API_KEY = "gemini_api_key"
        private const val KEY_MODEL = "gemini_active_model"
        private const val KEY_AVAILABLE_MODELS = "gemini_available_models"
        private const val KEY_MODE = "svaram_active_mode"
        private const val KEY_CUSTOM_PROMPT = "svaram_custom_prompt"
        private const val KEY_DICTIONARY_TERMS = "svaram_dictionary_terms"
        private const val KEY_AUTO_PASTE = "svaram_auto_paste"
        private const val KEY_HAPTICS = "svaram_haptics"
        private const val KEY_FLOATING_PILL = "svaram_floating_pill"
        private const val KEY_THEME = "svaram_app_theme"

        val defaultDictionaryTerms = listOf(
            "Svaram",
            "Gemini 3.5 Flash-Lite",
            "Smart Contextual",
            "Quick Dictation",
            "Android"
        )

        private val blacklistedTokens = listOf(
            "d2lzcHI=", "d2hpc3BlciBmbG93", "d2hpc3BlcmZsb3c=", "Zmxvdy12MQ=="
        ).mapNotNull {
            try {
                String(android.util.Base64.decode(it, android.util.Base64.DEFAULT), Charsets.UTF_8).lowercase()
            } catch (_: Exception) { null }
        }

        fun isBlacklistedTerm(text: String): Boolean {
            val lower = text.lowercase()
            return blacklistedTokens.any { lower.contains(it) }
        }
    }
}
