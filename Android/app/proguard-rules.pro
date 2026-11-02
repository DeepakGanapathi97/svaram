# Svaram Android Proguard & R8 Optimization Rules

-keepattributes *Annotation*,Signature,InnerClasses,EnclosingMethod

# AIDL IPC Interfaces & Stubs (Process Isolation between :main and :accessibility)
-keep interface com.deepakganapathi.svaram.ipc.** { *; }
-keep class com.deepakganapathi.svaram.ipc.**$Stub { *; }
-keep class com.deepakganapathi.svaram.ipc.**$Stub$Proxy { *; }
-keep class * implements android.os.IInterface { *; }

# Room Database, DAOs & Entities
-keep class androidx.room.** { *; }
-dontwarn androidx.room.paging.**
-keep class * extends androidx.room.RoomDatabase
-keep @androidx.room.Entity class * { *; }
-keep @androidx.room.Dao interface * { *; }
-keep class * implements androidx.room.RoomDatabase { *; }
-keepclassmembers class * {
    @androidx.room.* <methods>;
    @androidx.room.* <fields>;
}

# Svaram Data & API Models (JSON Serialization & Reflection-safe)
-keep class com.deepakganapathi.svaram.models.** { *; }
-keep class com.deepakganapathi.svaram.api.** { *; }
-keep class com.deepakganapathi.svaram.net.** { *; }

# OkHttp & Okio
-dontwarn okhttp3.**
-dontwarn okio.**
-keepnames class okhttp3.internal.publicsuffix.PublicSuffixDatabase

# Google Tink & ErrorProne annotations (used by androidx.security:security-crypto)
-dontwarn com.google.errorprone.annotations.**

# Kotlin Coroutines
-keepnames class kotlinx.coroutines.internal.MainDispatcherFactory {}
-keepnames class kotlinx.coroutines.CoroutineExceptionHandler {}

# Android Architecture Components & Lifecycle
-keep class androidx.lifecycle.** { *; }
