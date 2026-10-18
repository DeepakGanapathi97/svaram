package com.deepakganapathi.svaram.accessibility

import android.app.Service
import android.content.Intent
import android.os.IBinder
import com.deepakganapathi.svaram.ipc.ISvaramAccessibilityService
import com.deepakganapathi.svaram.ipc.ISvaramCallback

/**
 * Companion AIDL IPC Bridge Service running inside the `:accessibility` process.
 * Matches Wispr Flow's AccessibilityBridgeService pattern: since AccessibilityService.onBind()
 * is final and reserved by the Android OS framework, a secondary service in the same process
 * hosts the AIDL interface and connects directly to the AccessibilityService instance.
 */
class AccessibilityBridgeService : Service() {

    companion object {
        private val callbacks = mutableListOf<ISvaramCallback>()
        private val callbackLock = Any()

        fun dispatchFocusEvent(isFocused: Boolean, pkg: String) {
            synchronized(callbackLock) {
                callbacks.forEach {
                    try {
                        it.onFocusStateChanged(isFocused, pkg)
                    } catch (_: Exception) {}
                }
            }
        }

        fun dispatchTypingEvent() {
            synchronized(callbackLock) {
                callbacks.forEach {
                    try {
                        it.onTypingDetected()
                    } catch (_: Exception) {}
                }
            }
        }
    }

    private val binder = object : ISvaramAccessibilityService.Stub() {
        override fun insertText(text: String): Boolean {
            val service = SvaramAccessibilityService.instance
            return service?.performCascadingTextInsert(text) ?: false
        }

        override fun getCurrentPackageName(): String {
            val service = SvaramAccessibilityService.instance
            return service?.getCurrentPackageName() ?: ""
        }

        override fun registerCallback(callback: ISvaramCallback) {
            synchronized(callbackLock) {
                if (!callbacks.contains(callback)) {
                    callbacks.add(callback)
                    try {
                        callback.asBinder().linkToDeath({
                            synchronized(callbackLock) {
                                callbacks.remove(callback)
                            }
                        }, 0)
                    } catch (_: Exception) {}
                }
            }
        }

        override fun unregisterCallback(callback: ISvaramCallback) {
            synchronized(callbackLock) {
                callbacks.remove(callback)
            }
        }

        override fun ping(): Boolean = SvaramAccessibilityService.instance != null
    }

    override fun onBind(intent: Intent?): IBinder = binder
}
