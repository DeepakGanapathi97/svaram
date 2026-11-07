package com.deepakganapathi.svaram.models

data class ActiveAppContext(
    val packageName: String = "",
    val appName: String = "",
    val focusedText: String = ""
) {
    companion object {
        val EMPTY = ActiveAppContext()
    }
}
