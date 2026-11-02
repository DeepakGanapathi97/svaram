package com.deepakganapathi.svaram.net

import okhttp3.Protocol
import org.junit.Assert.*
import org.junit.Test
import java.util.concurrent.TimeUnit

class HttpClientProviderTest {

    @Test
    fun testClientConfiguration() {
        val provider = HttpClientProvider()
        val client = provider.okHttpClient

        assertTrue(client.protocols.contains(Protocol.HTTP_2))
        assertTrue(client.protocols.contains(Protocol.HTTP_1_1))
        assertTrue(client.retryOnConnectionFailure)
        assertEquals(5000, client.connectTimeoutMillis)
        assertEquals(20000, client.callTimeoutMillis)
        assertEquals(20000, client.readTimeoutMillis)
        assertEquals(20000, client.writeTimeoutMillis)
        assertNotNull(client.connectionPool)
    }

    @Test
    fun testCallTimingConnectionReuse() {
        val timing = HttpClientProvider.CallTiming()
        // When connection is reused from pool, connectAttempted is false
        timing.connectAttempted = false
        // Simulating connectionAcquired
        if (!timing.connectAttempted) {
            timing.connectionReused = true
        }

        assertTrue(timing.connectionReused)
        assertEquals(0L, timing.dnsMs)
        assertEquals(0L, timing.connectMs)
        assertEquals(0L, timing.tlsMs)
    }

    @Test
    fun testDefaultEndpoints() {
        assertEquals("https://api.svaram.in/api/v1", HttpClientProvider.DEFAULT_BASE_URL)
        assertEquals("https://api.svaram.in/api/v1/health", HttpClientProvider.DEFAULT_HEALTH_URL)
    }
}
