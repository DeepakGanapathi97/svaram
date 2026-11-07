package com.deepakganapathi.svaram.accessibility

import android.accessibilityservice.AccessibilityService
import android.accessibilityservice.InputMethod
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.Bundle
import android.view.accessibility.AccessibilityEvent
import android.view.accessibility.AccessibilityNodeInfo

class SvaramAccessibilityService : AccessibilityService() {

    private var activeInputMethod: SvaramInputMethod? = null

    @Volatile
    private var lastFocusedPackage: String = ""

    companion object {
        @Volatile
        var instance: SvaramAccessibilityService? = null
            private set
    }

    override fun onServiceConnected() {
        super.onServiceConnected()
        instance = this
    }

    override fun onUnbind(intent: Intent?): Boolean {
        instance = null
        return super.onUnbind(intent)
    }

    override fun onDestroy() {
        super.onDestroy()
        instance = null
    }

    override fun onAccessibilityEvent(event: AccessibilityEvent?) {
        if (event == null) return

        when (event.eventType) {
            AccessibilityEvent.TYPE_VIEW_FOCUSED,
            AccessibilityEvent.TYPE_VIEW_CLICKED,
            AccessibilityEvent.TYPE_WINDOW_STATE_CHANGED -> {
                val pkg = event.packageName?.toString() ?: ""
                if (pkg.isNotEmpty() && pkg != packageName) {
                    lastFocusedPackage = pkg
                    AccessibilityBridgeService.dispatchFocusEvent(true, pkg)
                }
            }
            AccessibilityEvent.TYPE_VIEW_TEXT_CHANGED -> {
                AccessibilityBridgeService.dispatchTypingEvent()
            }
        }
    }

    override fun onInterrupt() {}

    fun getCurrentPackageName(): String {
        return lastFocusedPackage.ifEmpty {
            rootInActiveWindow?.packageName?.toString() ?: ""
        }
    }

    // Android 14+ (API 34+) Hook for Direct InputConnection
    override fun onCreateInputMethod(): InputMethod {
        return if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            val im = SvaramInputMethod(
                service = this,
                onInputStarted = {
                    val pkg = activeInputMethod?.activePackageName ?: ""
                    if (pkg.isNotEmpty()) lastFocusedPackage = pkg
                    AccessibilityBridgeService.dispatchFocusEvent(true, pkg)
                },
                onInputFinished = {
                    AccessibilityBridgeService.dispatchFocusEvent(false, lastFocusedPackage)
                }
            )
            activeInputMethod = im
            im
        } else {
            super.onCreateInputMethod()
        }
    }

    /**
     * 3-Tier Cascading Text Insertion (InputMethod -> ACTION_SET_TEXT -> Clipboard Auto-Paste)
     */
    fun performCascadingTextInsert(text: String): Boolean {
        // Tier 1: Try Android 14+ InputMethod direct commit
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            val im = activeInputMethod
            if (im != null && im.isInputActive) {
                val committed = im.commitTextToFocusedEditor(text)
                if (committed) return true
            }
        }

        // Tier 2: Try AccessibilityNodeInfo ACTION_SET_TEXT
        val root = rootInActiveWindow
        val focusedNode = root?.findFocus(AccessibilityNodeInfo.FOCUS_INPUT)
            ?: root?.findFocus(AccessibilityNodeInfo.FOCUS_ACCESSIBILITY)

        if (focusedNode != null && focusedNode.isEditable) {
            val args = Bundle().apply {
                putCharSequence(
                    AccessibilityNodeInfo.ACTION_ARGUMENT_SET_TEXT_CHARSEQUENCE,
                    text
                )
            }
            val setOk = focusedNode.performAction(AccessibilityNodeInfo.ACTION_SET_TEXT, args)
            if (setOk) return true
        }

        // Tier 3: Clipboard Paste Fallback
        return copyToClipboardAndPaste(text, focusedNode)
    }

    private fun copyToClipboardAndPaste(text: String, targetNode: AccessibilityNodeInfo?): Boolean {
        return try {
            val cm = getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
            val clip = ClipData.newPlainText("Svaram Dictation", text)
            cm.setPrimaryClip(clip)

            if (targetNode != null && targetNode.performAction(AccessibilityNodeInfo.ACTION_PASTE)) {
                true
            } else {
                // Clipboard updated; user can manually paste if accessibility action was rejected
                false
            }
        } catch (e: Exception) {
            e.printStackTrace()
            false
        }
    }
}
