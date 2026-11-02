package com.deepakganapathi.svaram

import android.app.ActivityManager
import android.app.Application
import android.content.Context
import android.os.Build
import android.os.Process
import com.deepakganapathi.svaram.data.AppDatabase
import com.deepakganapathi.svaram.data.PreferencesManager
import com.deepakganapathi.svaram.di.AppContainer

class SvaramApp : Application() {

    var appContainer: AppContainer? = null
        private set

    val isMainProcess: Boolean by lazy {
        val currentProcess = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {
            getProcessName()
        } else {
            val pid = Process.myPid()
            val am = getSystemService(Context.ACTIVITY_SERVICE) as? ActivityManager
            am?.runningAppProcesses?.firstOrNull { it.pid == pid }?.processName ?: packageName
        }
        currentProcess == packageName
    }

    val preferencesManager: PreferencesManager
        get() = appContainer?.preferencesManager
            ?: error("PreferencesManager is only accessible in :main process")

    val database: AppDatabase
        get() = appContainer?.database
            ?: error("AppDatabase is only accessible in :main process")

    val httpClientProvider: com.deepakganapathi.svaram.net.HttpClientProvider
        get() = appContainer?.httpClientProvider
            ?: error("HttpClientProvider is only accessible in :main process")

    val authManager: com.deepakganapathi.svaram.auth.AuthManager
        get() = appContainer?.authManager
            ?: error("AuthManager is only accessible in :main process")

    val apiClient: com.deepakganapathi.svaram.api.SvaramApiClient
        get() = appContainer?.apiClient
            ?: error("SvaramApiClient is only accessible in :main process")

    override fun onCreate() {
        super.onCreate()
        // Process-aware startup: initialize container strictly in :main (AND-01, BUG-16)
        if (isMainProcess) {
            appContainer = AppContainer(this)
        }
    }
}
