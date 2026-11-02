package com.deepakganapathi.svaram.accessibility

import android.accessibilityservice.AccessibilityService
import android.accessibilityservice.InputMethod
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.accessibility.AccessibilityEvent
import android.view.accessibility.AccessibilityNodeInfo

class SvaramAccessibilityService : AccessibilityService() {

    private var activeInputMethod: SvaramInputMethod? = null
    private val mainHandler = Handler(Looper.getMainLooper())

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
        }
    }

    override fun onInterrupt() {}

    fun getCurrentPackageName(): String {
        return lastFocusedPackage.ifEmpty {
            rootInActiveWindow?.packageName?.toString() ?: ""
        }
    }

    fun getCurrentAppLabel(): String {
        val pkg = getCurrentPackageName()
        if (pkg.isEmpty() || pkg == packageName) return ""
        return try {
            val pm = packageManager
            val appInfo = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                pm.getApplicationInfo(pkg, android.content.pm.PackageManager.ApplicationInfoFlags.of(0))
            } else {
                @Suppress("DEPRECATION") pm.getApplicationInfo(pkg, 0)
            }
            pm.getApplicationLabel(appInfo).toString()
        } catch (_: Exception) {
            ""
        }
    }

    // Android 13+ (API 33+) Hook for Direct InputConnection
    override fun onCreateInputMethod(): InputMethod {
        return if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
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
     * 3-Tier Cascading Text Insertion with cursor preservation.
     * Tier 1: InputMethod.commitText (API 33+)
     * Tier 2: AccessibilityNodeInfo ACTION_SET_TEXT + ACTION_SET_SELECTION with spliced text
     * Tier 3: Clipboard paste fallback with clipboard restoration
     */
    fun performCascadingTextInsert(text: String): Boolean {
        // Tier 1: Try Android 13+ (API 33+) InputMethod direct commit
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            val im = activeInputMethod
            if (im != null && im.isInputActive) {
                val committed = im.commitTextToFocusedEditor(text)
                if (committed) return true
            }
        }

        // Tier 2 & Tier 3: Interacting with AccessibilityNodeInfo
        val root = rootInActiveWindow
        val focusedNode = root?.findFocus(AccessibilityNodeInfo.FOCUS_INPUT)
            ?: root?.findFocus(AccessibilityNodeInfo.FOCUS_ACCESSIBILITY)
            ?: findFirstEditableNode(root)

        if (focusedNode != null && focusedNode.isEditable) {
            val currentText = focusedNode.text
            val selStart = focusedNode.textSelectionStart
            val selEnd = focusedNode.textSelectionEnd

            val splice = TextSpliceUtil.spliceAtCursor(currentText, text, selStart, selEnd)

            val setTextArgs = Bundle().apply {
                putCharSequence(
                    AccessibilityNodeInfo.ACTION_ARGUMENT_SET_TEXT_CHARSEQUENCE,
                    splice.newText
                )
            }
            val setOk = focusedNode.performAction(AccessibilityNodeInfo.ACTION_SET_TEXT, setTextArgs)
            if (setOk) {
                val selArgs = Bundle().apply {
                    putInt(AccessibilityNodeInfo.ACTION_ARGUMENT_SELECTION_START_INT, splice.cursorPosition)
                    putInt(AccessibilityNodeInfo.ACTION_ARGUMENT_SELECTION_END_INT, splice.cursorPosition)
                }
                focusedNode.performAction(AccessibilityNodeInfo.ACTION_SET_SELECTION, selArgs)
                return true
            }
        }

        // Tier 3: Clipboard Paste Fallback with restoration
        return copyToClipboardAndPaste(text, focusedNode)
    }

    private fun findFirstEditableNode(root: AccessibilityNodeInfo?): AccessibilityNodeInfo? {
        if (root == null) return null
        if (root.isEditable) return root
        for (i in 0 until root.childCount) {
            val child = root.getChild(i) ?: continue
            val found = findFirstEditableNode(child)
            if (found != null) return found
        }
        return null
    }

    private fun copyToClipboardAndPaste(text: String, targetNode: AccessibilityNodeInfo?): Boolean {
        return try {
            val cm = getSystemService(Context.CLIPBOARD_SERVICE) as? ClipboardManager ?: return false
            val priorClip = if (cm.hasPrimaryClip()) cm.primaryClip else null

            val clip = ClipData.newPlainText("Svaram Dictation", text)
            cm.setPrimaryClip(clip)

            val pasteOk = targetNode?.performAction(AccessibilityNodeInfo.ACTION_PASTE) ?: false

            if (priorClip != null) {
                mainHandler.postDelayed({
                    try {
                        cm.setPrimaryClip(priorClip)
                    } catch (_: Exception) {}
                }, 300)
            }
            pasteOk
        } catch (e: Exception) {
            e.printStackTrace()
            false
        }
    }
}
