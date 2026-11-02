package com.deepakganapathi.svaram.net

import android.content.Context
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import android.util.Log
import okhttp3.*
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.RequestBody.Companion.toRequestBody
import java.io.IOException
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.Proxy
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.TimeUnit

/**
 * HttpClientProvider manages the single OkHttpClient instance with HTTP/2,
 * connection pooling, stage-timing EventListener, connection pre-warming,
 * and metrics beacons (AND-04).
 */
class HttpClientProvider(private val context: Context? = null) {

    companion object {
        private const val TAG = "HttpClientProvider"
        const val DEFAULT_BASE_URL = "https://api.svaram.in/api/v1"
        const val DEFAULT_HEALTH_URL = "https://api.svaram.in/api/v1/health"
    }

    data class CallTiming(
        var dnsStartMs: Long = 0,
        var dnsMs: Long = 0,
        var connectStartMs: Long = 0,
        var connectMs: Long = 0,
        var tlsStartMs: Long = 0,
        var tlsMs: Long = 0,
        var requestStartMs: Long = 0,
        var requestUploadMs: Long = 0,
        var responseStartMs: Long = 0,
        var responseMs: Long = 0,
        var connectionReused: Boolean = false,
        var connectAttempted: Boolean = false
    )

    private val activeTimings = ConcurrentHashMap<Call, CallTiming>()

    val eventListenerFactory = EventListener.Factory { call ->
        object : EventListener() {
            private val timing = CallTiming().also { activeTimings[call] = it }

            override fun dnsStart(call: Call, domainName: String) {
                timing.dnsStartMs = System.currentTimeMillis()
            }

            override fun dnsEnd(call: Call, domainName: String, inetAddressList: List<InetAddress>) {
                timing.dnsMs = (System.currentTimeMillis() - timing.dnsStartMs).coerceAtLeast(0)
            }

            override fun connectStart(call: Call, inetSocketAddress: InetSocketAddress, proxy: Proxy) {
                timing.connectAttempted = true
                timing.connectStartMs = System.currentTimeMillis()
            }

            override fun secureConnectStart(call: Call) {
                timing.tlsStartMs = System.currentTimeMillis()
            }

            override fun secureConnectEnd(call: Call, handshake: Handshake?) {
                timing.tlsMs = (System.currentTimeMillis() - timing.tlsStartMs).coerceAtLeast(0)
            }

            override fun connectEnd(
                call: Call,
                inetSocketAddress: InetSocketAddress,
                proxy: Proxy,
                protocol: Protocol?
            ) {
                timing.connectMs = (System.currentTimeMillis() - timing.connectStartMs).coerceAtLeast(0)
            }

            override fun connectionAcquired(call: Call, connection: Connection) {
                if (!timing.connectAttempted) {
                    timing.connectionReused = true
                }
            }

            override fun requestHeadersStart(call: Call) {
                timing.requestStartMs = System.currentTimeMillis()
            }

            override fun requestBodyEnd(call: Call, byteCount: Long) {
                timing.requestUploadMs = (System.currentTimeMillis() - timing.requestStartMs).coerceAtLeast(0)
            }

            override fun responseHeadersStart(call: Call) {
                timing.responseStartMs = System.currentTimeMillis()
            }

            override fun responseBodyEnd(call: Call, byteCount: Long) {
                timing.responseMs = (System.currentTimeMillis() - timing.responseStartMs).coerceAtLeast(0)
            }
        }
    }

    val okHttpClient: OkHttpClient by lazy {
        OkHttpClient.Builder()
            .protocols(listOf(Protocol.HTTP_2, Protocol.HTTP_1_1))
            .connectionPool(ConnectionPool(5, 5, TimeUnit.MINUTES))
            .connectTimeout(5, TimeUnit.SECONDS)
            .callTimeout(20, TimeUnit.SECONDS)
            .readTimeout(20, TimeUnit.SECONDS)
            .writeTimeout(20, TimeUnit.SECONDS)
            .retryOnConnectionFailure(true)
            .eventListenerFactory(eventListenerFactory)
            .build()
    }

    fun getTimingForCall(call: Call): CallTiming? {
        return activeTimings.remove(call)
    }

    fun prewarm(baseUrl: String = DEFAULT_BASE_URL) {
        val healthUrl = if (baseUrl.endsWith("/health")) {
            baseUrl
        } else if (baseUrl.endsWith("/api/v1")) {
            "$baseUrl/health"
        } else {
            "${baseUrl.trimEnd('/')}/api/v1/health"
        }

        val request = Request.Builder()
            .url(healthUrl)
            .get()
            .header("User-Agent", "Svaram-Android/1.0.0")
            .build()

        okHttpClient.newCall(request).enqueue(object : Callback {
            override fun onFailure(call: Call, e: IOException) {
                Log.d(TAG, "Pre-warm ping ignored: ${e.message}")
                activeTimings.remove(call)
            }

            override fun onResponse(call: Call, response: Response) {
                response.close()
                val timing = activeTimings.remove(call)
                Log.d(TAG, "Pre-warm complete: reused=${timing?.connectionReused}, dns=${timing?.dnsMs}ms, tls=${timing?.tlsMs}ms")
            }
        })
    }

    fun sendMetricsBeacon(
        dictationId: String,
        outcome: String,
        timings: Map<String, Any>,
        connectionReused: Boolean,
        authToken: String = "",
        baseUrl: String = DEFAULT_BASE_URL
    ) {
        if (dictationId.isBlank()) return

        val metricsUrl = if (baseUrl.endsWith("/api/v1")) {
            "$baseUrl/dictations/$dictationId/metrics"
        } else {
            "${baseUrl.trimEnd('/')}/api/v1/dictations/$dictationId/metrics"
        }

        val networkType = getNetworkType()
        val jsonPayload = org.json.JSONObject().apply {
            put("insertion_outcome", outcome)
            put("timings", org.json.JSONObject(timings))
            put("network", networkType)
            put("connection_reused", connectionReused)
        }

        val body = jsonPayload.toString().toRequestBody("application/json; charset=utf-8".toMediaType())
        val reqBuilder = Request.Builder()
            .url(metricsUrl)
            .post(body)
            .header("User-Agent", "Svaram-Android/1.0.0")

        if (authToken.isNotBlank()) {
            reqBuilder.header("Authorization", "Bearer $authToken")
        }

        okHttpClient.newCall(reqBuilder.build()).enqueue(object : Callback {
            override fun onFailure(call: Call, e: IOException) {
                Log.w(TAG, "Metrics beacon failed: ${e.message}")
                activeTimings.remove(call)
            }

            override fun onResponse(call: Call, response: Response) {
                response.close()
                activeTimings.remove(call)
            }
        })
    }

    private fun getNetworkType(): String {
        val ctx = context ?: return "unknown"
        val cm = ctx.getSystemService(Context.CONNECTIVITY_SERVICE) as? ConnectivityManager ?: return "unknown"
        val network = cm.activeNetwork ?: return "none"
        val caps = cm.getNetworkCapabilities(network) ?: return "unknown"
        return when {
            caps.hasTransport(NetworkCapabilities.TRANSPORT_WIFI) -> "wifi"
            caps.hasTransport(NetworkCapabilities.TRANSPORT_CELLULAR) -> "cellular"
            caps.hasTransport(NetworkCapabilities.TRANSPORT_ETHERNET) -> "ethernet"
            else -> "other"
        }
    }
}
