package com.deepakganapathi.svaram.api

import android.util.Base64
import com.deepakganapathi.svaram.models.ActiveAppContext
import com.deepakganapathi.svaram.models.OutputMode
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import org.json.JSONArray
import org.json.JSONObject
import java.io.InputStream
import java.net.HttpURLConnection
import java.net.URL

class GeminiService {

    data class ProcessResult(
        val originalTranscript: String,
        val structuredOutput: String
    )

    // Verify API Key and fetch list of models
    suspend fun verifyApiKey(apiKey: String): List<String> = withContext(Dispatchers.IO) {
        val trimmed = apiKey.trim()
        if (trimmed.isEmpty()) throw Exception("API Key cannot be empty")

        val url = URL("https://generativelanguage.googleapis.com/v1beta/models?pageSize=100")
        val conn = (url.openConnection() as HttpURLConnection).apply {
            requestMethod = "GET"
            setRequestProperty("x-goog-api-key", trimmed)
            connectTimeout = 15000
            readTimeout = 20000
        }

        if (conn.responseCode in 200..299) {
            val responseText = conn.inputStream.bufferedReader().use { it.readText() }
            val json = JSONObject(responseText)
            val models = json.optJSONArray("models") ?: JSONArray()
            val result = mutableListOf<String>()
            for (i in 0 until models.length()) {
                val m = models.getJSONObject(i)
                val name = m.getString("name").replace("models/", "")
                if (name.contains("flash") || name.contains("pro") || name.contains("gemini")) {
                    result.add(name)
                }
            }
            result.distinct()
        } else {
            val err = conn.errorStream?.bufferedReader()?.use { it.readText() } ?: "HTTP ${conn.responseCode}"
            throw Exception("Failed to verify API key: $err")
        }
    }

    // Process Voice Audio -> (Verbatim Transcript + Structured Output)
    suspend fun processAudio(
        audioBytes: ByteArray,
        apiKey: String,
        modelId: String,
        mode: OutputMode,
        customInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: List<String>,
        mimeType: String? = null
    ): ProcessResult = withContext(Dispatchers.IO) {
        val trimmed = apiKey.trim()
        if (trimmed.isEmpty()) throw Exception("Please set your Gemini API Key in Settings")
        if (audioBytes.size < 256) throw Exception("No audio captured. Speak clearly into the microphone.")

        val detectedMime = mimeType ?: com.deepakganapathi.svaram.audio.AudioCaptureService.getAudioMimeType(audioBytes)
        val base64Audio = Base64.encodeToString(audioBytes, Base64.NO_WRAP)
        val systemPrompt = buildSystemInstruction(mode, customInstruction, appContext, dictionaryTerms)

        val directive = """
            Listen carefully to the audio and produce two separate outputs formatted exactly as shown below:
            
            [ORIGINAL_TRANSCRIPT]
            (Type the verbatim, accurate spoken transcript here with no deletions, preserving all spoken words)
            
            [STRUCTURED_OUTPUT]
            (Transform the transcript applying the '${mode.title}' style rules specified in your system instructions)
        """.trimIndent()

        val endpoint = "https://generativelanguage.googleapis.com/v1beta/models/$modelId:generateContent"
        val requestPayload = JSONObject().apply {
            put("system_instruction", JSONObject().apply {
                put("parts", JSONArray().apply {
                    put(JSONObject().put("text", systemPrompt))
                })
            })
            put("contents", JSONArray().apply {
                put(JSONObject().apply {
                    put("parts", JSONArray().apply {
                        put(JSONObject().apply {
                            put("inline_data", JSONObject().apply {
                                put("mime_type", detectedMime)
                                put("data", base64Audio)
                            })
                        })
                        put(JSONObject().put("text", directive))
                    })
                })
            })
        }

        val url = URL(endpoint)
        val conn = (url.openConnection() as HttpURLConnection).apply {
            requestMethod = "POST"
            setRequestProperty("Content-Type", "application/json")
            setRequestProperty("x-goog-api-key", trimmed)
            doOutput = true
            connectTimeout = 30000
            readTimeout = 45000
        }

        conn.outputStream.use { it.write(requestPayload.toString().toByteArray()) }

        val responseText = if (conn.responseCode in 200..299) {
            conn.inputStream.bufferedReader().use { it.readText() }
        } else {
            val err = conn.errorStream?.bufferedReader()?.use { it.readText() } ?: "HTTP ${conn.responseCode}"
            throw Exception("Gemini API Error: $err")
        }

        val parsedText = extractCandidateText(responseText)
        splitOriginalAndStructured(parsedText)
    }

    // Transform Existing Text Into Another Style Preset
    suspend fun transformText(
        sourceText: String,
        apiKey: String,
        modelId: String,
        targetMode: OutputMode,
        customInstruction: String,
        dictionaryTerms: List<String>
    ): String = withContext(Dispatchers.IO) {
        val trimmed = apiKey.trim()
        if (trimmed.isEmpty()) throw Exception("Please set your Gemini API Key in Settings")

        val systemPrompt = buildSystemInstruction(targetMode, customInstruction, ActiveAppContext.EMPTY, dictionaryTerms)
        val prompt = """
            Transform the following text using the '${targetMode.title}' style rules in your system instructions.
            Output ONLY the final transformed text with no preamble or commentary:

            $sourceText
        """.trimIndent()

        val endpoint = "https://generativelanguage.googleapis.com/v1beta/models/$modelId:generateContent"
        val requestPayload = JSONObject().apply {
            put("system_instruction", JSONObject().apply {
                put("parts", JSONArray().apply {
                    put(JSONObject().put("text", systemPrompt))
                })
            })
            put("contents", JSONArray().apply {
                put(JSONObject().apply {
                    put("parts", JSONArray().apply {
                        put(JSONObject().put("text", prompt))
                    })
                })
            })
        }

        val url = URL(endpoint)
        val conn = (url.openConnection() as HttpURLConnection).apply {
            requestMethod = "POST"
            setRequestProperty("Content-Type", "application/json")
            setRequestProperty("x-goog-api-key", trimmed)
            doOutput = true
            connectTimeout = 25000
            readTimeout = 35000
        }

        conn.outputStream.use { it.write(requestPayload.toString().toByteArray()) }

        val responseText = if (conn.responseCode in 200..299) {
            conn.inputStream.bufferedReader().use { it.readText() }
        } else {
            val err = conn.errorStream?.bufferedReader()?.use { it.readText() } ?: "HTTP ${conn.responseCode}"
            throw Exception("Gemini API Error: $err")
        }

        extractCandidateText(responseText)
    }

    private fun buildSystemInstruction(
        mode: OutputMode,
        customInstruction: String,
        appContext: ActiveAppContext,
        dictionaryTerms: List<String>
    ): String {
        val base = if (customInstruction.isNotBlank()) customInstruction else mode.defaultSystemInstruction
        val sb = StringBuilder(base)

        if (dictionaryTerms.isNotEmpty()) {
            sb.append("\n\n### Custom Domain Vocabulary / Dictionary:\n")
            sb.append("When phonetic speech resembles these terms, always prioritize these exact spellings:\n")
            dictionaryTerms.forEach { sb.append("- ").append(it).append("\n") }
        }

        if (appContext.packageName.isNotBlank()) {
            sb.append("\n\n### Target Application Context:\n")
            sb.append("The user is actively typing into application package: ").append(appContext.packageName)
            if (appContext.appName.isNotBlank()) {
                sb.append(" (").append(appContext.appName).append(")")
            }
            sb.append(". Adapt tone and formatting appropriately for this application.")
        }

        return sb.toString()
    }

    private fun extractCandidateText(jsonResponse: String): String {
        val json = JSONObject(jsonResponse)
        val candidates = json.optJSONArray("candidates") ?: return ""
        if (candidates.length() == 0) return ""
        val candidate = candidates.getJSONObject(0)
        val content = candidate.optJSONObject("content") ?: return ""
        val parts = content.optJSONArray("parts") ?: return ""
        val sb = StringBuilder()
        for (i in 0 until parts.length()) {
            sb.append(parts.getJSONObject(i).optString("text", ""))
        }
        return sb.toString().trim()
    }

    private fun splitOriginalAndStructured(raw: String): ProcessResult {
        val origTag = "[ORIGINAL_TRANSCRIPT]"
        val structTag = "[STRUCTURED_OUTPUT]"

        if (raw.contains(origTag) && raw.contains(structTag)) {
            val origPart = raw.substringAfter(origTag).substringBefore(structTag).trim()
            val structPart = raw.substringAfter(structTag).trim()
            return ProcessResult(
                originalTranscript = origPart.ifBlank { raw },
                structuredOutput = structPart.ifBlank { origPart.ifBlank { raw } }
            )
        }
        return ProcessResult(originalTranscript = raw, structuredOutput = raw)
    }
}
