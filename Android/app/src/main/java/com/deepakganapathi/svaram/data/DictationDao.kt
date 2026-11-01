package com.deepakganapathi.svaram.data

import androidx.room.*
import com.deepakganapathi.svaram.models.DictationRecord
import kotlinx.coroutines.flow.Flow

@Dao
interface DictationDao {
    @Query("SELECT * FROM dictations ORDER BY timestamp DESC")
    fun getAllDictations(): Flow<List<DictationRecord>>

    @Query("SELECT * FROM dictations WHERE originalTranscript LIKE '%' || :query || '%' OR structuredOutput LIKE '%' || :query || '%' ORDER BY timestamp DESC")
    fun searchDictations(query: String): Flow<List<DictationRecord>>

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun insertDictation(record: DictationRecord): Long

    @Query("DELETE FROM dictations WHERE id = :id")
    suspend fun deleteById(id: Long)

    @Query("DELETE FROM dictations")
    suspend fun clearAll()
}
