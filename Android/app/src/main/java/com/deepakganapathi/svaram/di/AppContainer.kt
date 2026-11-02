package com.deepakganapathi.svaram.di

import android.content.Context
import com.deepakganapathi.svaram.api.SvaramApiClient
import com.deepakganapathi.svaram.auth.AuthManager
import com.deepakganapathi.svaram.auth.TokenStore
import com.deepakganapathi.svaram.data.AppDatabase
import com.deepakganapathi.svaram.data.PreferencesManager
import com.deepakganapathi.svaram.net.HttpClientProvider

/**
 * AppContainer manages app-scoped dependencies for the primary :main process.
 * Non-main processes (e.g. :accessibility) do not instantiate this container (AND-01).
 */
class AppContainer(context: Context) {
    val preferencesManager: PreferencesManager by lazy {
        PreferencesManager(context.applicationContext)
    }

    val database: AppDatabase by lazy {
        AppDatabase.getDatabase(context.applicationContext)
    }

    val httpClientProvider: HttpClientProvider by lazy {
        HttpClientProvider(context.applicationContext)
    }

    val tokenStore: TokenStore by lazy {
        TokenStore(context.applicationContext)
    }

    val authManager: AuthManager by lazy {
        AuthManager(context.applicationContext, tokenStore, httpClientProvider)
    }

    val apiClient: SvaramApiClient by lazy {
        SvaramApiClient(authManager, httpClientProvider)
    }
}
