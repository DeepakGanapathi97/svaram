package com.deepakganapathi.svaram

import android.app.Application
import com.deepakganapathi.svaram.data.AppDatabase
import com.deepakganapathi.svaram.data.PreferencesManager

class SvaramApp : Application() {

    lateinit var preferencesManager: PreferencesManager
        private set

    lateinit var database: AppDatabase
        private set

    override fun onCreate() {
        super.onCreate()
        preferencesManager = PreferencesManager(this)
        database = AppDatabase.getDatabase(this)
    }
}
