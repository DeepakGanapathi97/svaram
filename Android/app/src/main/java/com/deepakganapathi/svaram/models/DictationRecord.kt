package com.deepakganapathi.svaram.models

import androidx.room.Entity
import androidx.room.PrimaryKey

@Entity(tableName = "dictations")
data class DictationRecord(
    @PrimaryKey(autoGenerate = true)
    val id: Long = 0,
    val timestamp: Long = System.currentTimeMillis(),
    val originalTranscript: String,
    val structuredOutput: String,
    val modeTitle: String,
    val targetAppPackage: String = "",
    val targetAppName: String = "",
    val durationMs: Long = 0,
    val billedSeconds: Int = 0,
    val latencyMs: Long = 0,
    val stageTimingsJson: String = ""
)
