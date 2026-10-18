package com.deepakganapathi.svaram.util

import android.content.Context
import android.provider.Settings

object PermissionUtils {

    /**
     * Checks if Svaram's Accessibility Service is currently active in Android OS settings.
     */
    fun isAccessibilityServiceEnabled(context: Context): Boolean {
        val expectedComponentName = "${context.packageName}/com.deepakganapathi.svaram.accessibility.SvaramAccessibilityService"
        val enabledServices = Settings.Secure.getString(
            context.contentResolver,
            Settings.Secure.ENABLED_ACCESSIBILITY_SERVICES
        ) ?: return false
        return enabledServices.contains(expectedComponentName) || enabledServices.contains(context.packageName)
    }

    /**
     * Checks if the app has permission to draw floating overlays across apps.
     */
    fun hasOverlayPermission(context: Context): Boolean {
        return Settings.canDrawOverlays(context)
    }
}
