package com.deepakganapathi.svaram.accessibility

import android.app.Service
import android.content.Intent
import android.os.IBinder
import com.deepakganapathi.svaram.ipc.ISvaramAccessibilityService
import com.deepakganapathi.svaram.ipc.ISvaramCallback

/**
 * Companion AIDL IPC Bridge Service running inside the `:accessibility` process.
 * Hosts the AIDL interface and connects directly to the AccessibilityService instance.
 */
class AccessibilityBridgeService : Service() {

    private class CallbackEntry(
        val callback: ISvaramCallback,
        val deathRecipient: IBinder.DeathRecipient
    )

    companion object {
        private val callbackMap = mutableMapOf<IBinder, CallbackEntry>()
        private val callbackLock = Any()

        fun dispatchFocusEvent(isFocused: Boolean, pkg: String) {
            synchronized(callbackLock) {
                callbackMap.values.forEach {
                    try {
                        it.callback.onFocusStateChanged(isFocused, pkg)
                    } catch (_: Exception) {}
                }
            }
        }

        fun dispatchTypingEvent() {
            synchronized(callbackLock) {
                callbackMap.values.forEach {
                    try {
                        it.callback.onTypingDetected()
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

        override fun getCurrentAppLabel(): String {
            val service = SvaramAccessibilityService.instance
            return service?.getCurrentAppLabel() ?: ""
        }

        override fun registerCallback(callback: ISvaramCallback) {
            val binder = callback.asBinder()
            synchronized(callbackLock) {
                if (!callbackMap.containsKey(binder)) {
                    val recipient = IBinder.DeathRecipient {
                        synchronized(callbackLock) {
                            val removed = callbackMap.remove(binder)
                            try {
                                removed?.callback?.asBinder()?.unlinkToDeath(removed.deathRecipient, 0)
                            } catch (_: Exception) {}
                        }
                    }
                    try {
                        binder.linkToDeath(recipient, 0)
                        callbackMap[binder] = CallbackEntry(callback, recipient)
                    } catch (_: Exception) {}
                }
            }
        }

        override fun unregisterCallback(callback: ISvaramCallback) {
            val binder = callback.asBinder()
            synchronized(callbackLock) {
                val removed = callbackMap.remove(binder)
                try {
                    removed?.callback?.asBinder()?.unlinkToDeath(removed.deathRecipient, 0)
                } catch (_: Exception) {}
            }
        }

        override fun ping(): Boolean = SvaramAccessibilityService.instance != null
    }

    override fun onBind(intent: Intent?): IBinder = binder

    override fun onDestroy() {
        super.onDestroy()
        synchronized(callbackLock) {
            for ((binder, entry) in callbackMap) {
                try {
                    binder.unlinkToDeath(entry.deathRecipient, 0)
                } catch (_: Exception) {}
            }
            callbackMap.clear()
        }
    }
}
