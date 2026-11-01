package com.deepakganapathi.svaram.accessibility

import android.accessibilityservice.AccessibilityService
import android.accessibilityservice.InputMethod
import android.os.Build
import android.view.inputmethod.EditorInfo
import androidx.annotation.RequiresApi

@RequiresApi(Build.VERSION_CODES.UPSIDE_DOWN_CAKE)
class SvaramInputMethod(
    private val service: AccessibilityService,
    private val onInputStarted: () -> Unit = {},
    private val onInputFinished: () -> Unit = {}
) : InputMethod(service) {

    @Volatile
    var isInputActive: Boolean = false
        private set

    @Volatile
    var activePackageName: String = ""
        private set

    override fun onStartInput(attribute: EditorInfo, restarting: Boolean) {
        super.onStartInput(attribute, restarting)
        isInputActive = true
        activePackageName = attribute.packageName?.toString() ?: ""
        onInputStarted()
    }

    override fun onFinishInput() {
        super.onFinishInput()
        isInputActive = false
        onInputFinished()
    }

    fun commitTextToFocusedEditor(text: String): Boolean {
        return try {
            val ic = currentInputConnection ?: return false
            ic.commitText(text, 1, null)
            true
        } catch (e: Exception) {
            e.printStackTrace()
            false
        }
    }
}
