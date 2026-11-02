package com.deepakganapathi.svaram.net

import org.json.JSONObject

/**
 * Tracks stage timings for a dictation lifecycle (AND-04).
 */
data class StageTimings(
    val audioDurationMs: Long = 0,
    val audioEncodingMs: Long = 0,
    val dnsMs: Long = 0,
    val connectMs: Long = 0,
    val tlsMs: Long = 0,
    val requestUploadMs: Long = 0,
    val serverInferenceMs: Long = 0,
    val insertionMs: Long = 0,
    val totalLatencyMs: Long = 0,
    val connectionReused: Boolean = false
) {
    fun toJson(): String {
        val obj = JSONObject()
        obj.put("audio_duration_ms", audioDurationMs)
        obj.put("audio_encoding_ms", audioEncodingMs)
        obj.put("dns_ms", dnsMs)
        obj.put("connect_ms", connectMs)
        obj.put("tls_ms", tlsMs)
        obj.put("request_upload_ms", requestUploadMs)
        obj.put("server_inference_ms", serverInferenceMs)
        obj.put("insertion_ms", insertionMs)
        obj.put("total_latency_ms", totalLatencyMs)
        obj.put("connection_reused", connectionReused)
        return obj.toString()
    }

    fun toMap(): Map<String, Any> {
        return mapOf(
            "audio_duration_ms" to audioDurationMs,
            "audio_encoding_ms" to audioEncodingMs,
            "dns_ms" to dnsMs,
            "connect_ms" to connectMs,
            "tls_ms" to tlsMs,
            "request_upload_ms" to requestUploadMs,
            "server_inference_ms" to serverInferenceMs,
            "insertion_ms" to insertionMs,
            "total_latency_ms" to totalLatencyMs,
            "connection_reused" to connectionReused
        )
    }

    companion object {
        fun fromJson(json: String): StageTimings {
            if (json.isBlank()) return StageTimings()
            return try {
                val obj = JSONObject(json)
                StageTimings(
                    audioDurationMs = obj.optLong("audio_duration_ms", 0),
                    audioEncodingMs = obj.optLong("audio_encoding_ms", 0),
                    dnsMs = obj.optLong("dns_ms", 0),
                    connectMs = obj.optLong("connect_ms", 0),
                    tlsMs = obj.optLong("tls_ms", 0),
                    requestUploadMs = obj.optLong("request_upload_ms", 0),
                    serverInferenceMs = obj.optLong("server_inference_ms", 0),
                    insertionMs = obj.optLong("insertion_ms", 0),
                    totalLatencyMs = obj.optLong("total_latency_ms", 0),
                    connectionReused = obj.optBoolean("connection_reused", false)
                )
            } catch (_: Exception) {
                StageTimings()
            }
        }
    }
}
