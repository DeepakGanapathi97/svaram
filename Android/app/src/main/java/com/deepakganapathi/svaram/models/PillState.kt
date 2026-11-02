package com.deepakganapathi.svaram.models

sealed class PillState {
    data object Resting : PillState()
    data object Listening : PillState()
    data class Processing(val message: String = "") : PillState()
    data class Completed(val message: String = "") : PillState()
    data class Error(val message: String = "", val canRetry: Boolean = false) : PillState()
}
