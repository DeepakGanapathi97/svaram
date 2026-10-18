# Svaram for Android (`/android`) — Architecture & Implementation Guide

Svaram for Android is a high-performance, private, zero-subscription AI voice dictation app for Android, adapted from the reverse engineering of Wispr Flow (`com.wispr.flowapp.apk`) and maintaining strict 1:1 design and functional parity with the Svaram macOS desktop application.

---

## 🏗️ Architecture: Dual-Process Separation

Modeled after Wispr Flow's battle-tested Android architecture, Svaram splits responsibilities into two isolated OS processes:

```
┌────────────────────────────────────────────────────────┐
│                   Process: `:main`                     │
│                                                        │
│  ┌────────────────────┐      ┌──────────────────────┐  │
│  │ SvaramOverlayService│<────>│  Compose Floating    │  │
│  │ (Foreground Service│      │  Capsule Pill        │  │
│  │  mic|specialUse)   │      │  (TYPE_APP_OVERLAY)  │  │
│  └─────────┬──────────┘      └──────────────────────┘  │
│            │                                           │
│  ┌─────────▼──────────┐      ┌──────────────────────┐  │
│  │ AudioCaptureService│      │    GeminiService     │  │
│  │ (16kHz PCM AudioRec│      │ (Multimodal REST API │  │
│  │  + Wispr RMS dB)   │      │  BYOK / Zero-Storage)│  │
│  └────────────────────┘      └──────────────────────┘  │
└───────────────────────────┬────────────────────────────┘
                            │ AIDL IPC
                            │ (ISvaramAccessibilityService)
┌───────────────────────────▼────────────────────────────┐
│              Process: `:accessibility`                 │
│                                                        │
│  ┌──────────────────────────────────────────────────┐  │
│  │           SvaramAccessibilityService             │  │
│  │                                                  │  │
│  │  • Active App Context Monitor (Package/Class)    │  │
│  │  • Android 14+ InputMethod (Direct InputConn)    │  │
│  │  • AccessibilityNodeInfo (ACTION_SET_TEXT)       │  │
│  │  • ClipboardManager fallback paste injection     │  │
│  └──────────────────────────────────────────────────┘  │
└────────────────────────────────────────────────────────┘
```

### Why Dual Processes?
1. **OS Kill Isolation:** If the background UI or heavy network operations trigger memory pressure or ANRs in `:main`, the Android Accessibility subsystem will never terminate `:accessibility`. This prevents users from constantly having to re-enable accessibility permissions in Android Settings.
2. **Crash Resilience:** An unexpected network timeout or JSON parsing error in the Gemini pipeline does not restart the system input pipeline.

---

## ⚡ Android-Specific Advantages Leveraged

1. **Android 14+ (API 34+) Direct `InputMethod` Hook:**
   - Svaram uses `AccessibilityService.onCreateInputMethod()` to acquire an active `InputConnection` directly on modern Android devices.
   - Text is inserted instantly via `inputConnection.commitText(text, 1)` without ever touching the system clipboard or requiring users to switch away from Gboard/SwiftKey.
2. **3-Tier Cascading Insertion Engine:**
   - **Tier 1 (Android 14+):** `InputConnection.commitText()` via `AccessibilityService.InputMethod`.
   - **Tier 2 (All Android versions):** `AccessibilityNodeInfo.ACTION_SET_TEXT` on the focused edit text view.
   - **Tier 3 (Universal fallback):** Non-destructive clipboard copy + `ACTION_PASTE`.
3. **Active App Context Awareness:**
   - Svaram observes `AccessibilityEvent.TYPE_WINDOW_STATE_CHANGED` and extracts the current foreground app (e.g. `com.whatsapp`, `com.Slack`, `com.google.android.gm`).
   - App context is included in the Gemini system instruction prompt, enabling context-aware transcription formatting (e.g., casual punctuation for WhatsApp vs concise formatting for Slack).
4. **Quick Settings (QS) Tile (`SvaramTileService`):**
   - Users can toggle the floating pill or trigger immediate voice dictation directly from the Android notification shade Quick Settings drawer.
5. **System-Wide Draggable Floating Pill (`WindowManager` + Jetpack Compose):**
   - Rendered using `WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY`.
   - Built entirely in Jetpack Compose (`SvaramPillOverlay`) with real-time audio amplitude waveform bars, state transitions (Listening, Processing, Success, Error), and drag handles.
6. **Encrypted Key Storage (`EncryptedSharedPreferences`):**
   - BYOK (Bring-Your-Own-Key) Gemini API keys are encrypted with AES-256-GCM using keys stored in the hardware-backed Android KeyStore.

---

## 🎨 macOS Svaram UI Parity

Svaram for Android strictly reproduces the design tokens, color palette, typography, and layout of the Svaram macOS desktop app:

| Design Element | Token / Value | Implementation |
| :--- | :--- | :--- |
| **App Background** | `#171A21` (`BackgroundDark`) | Full-bleed dark theme |
| **Card / Surface** | `#20242D` (`CardBackground`) | Rounded corner cards |
| **Accent / Blue** | `#3B82F6` / `#60A5FA` | Recording glow & buttons |
| **Success / Green** | `#10B981` / `#34D399` | Done pill & active states |
| **Error / Red** | `#EF4444` / `#F87171` | Waveform clipping & errors |
| **Text Primary** | `#FFFFFF` | Clear contrast labels |
| **Text Secondary** | `#94A3B8` | Subtle metadata & subtitles |
| **Text Muted** | `#64748B` | Borders & timestamps |

### Features Ported from macOS:
- **Floating HUD Pill:** Identical state machine with circular mic button, pulsing audio wave levels, mode selector button, and dismiss action.
- **6 Output Mode Presets:**
  - `Structured Prompt` (Default): Raw thoughts organized into clear, actionable bullet points.
  - `Polish`: Clean transcription with grammar correction, hesitation removal, and filler filtering.
  - `Key points`: High-level summary bullets.
  - `Formal`: Business professional tone.
  - `Short`: Brief, concise single paragraph.
  - `Long`: Comprehensive, detailed output.
- **Custom Dictionaries Screen:** Add, edit, remove, and toggle custom vocabulary terms, jargon, and names for prompt biasing.
- **History Screen:** Local Room SQLite database of all dictations with search, filtering by mode, one-tap copy, and deletion.
- **Settings Screen:** BYOK Gemini API key input with hardware encryption, model selection (`gemini-2.5-flash`, `gemini-2.0-flash`, `gemini-2.5-pro`), and permission checkers.
- **How It Works Guide:** Onboarding walkthrough explaining the floating pill, accessibility text insertion, and privacy architecture.

---

## 📁 Source Code Directory Structure

```
android/
├── app/
│   ├── build.gradle.kts                # Android Gradle config with Compose, Room, AIDL
│   ├── proguard-rules.pro              # Keep rules for Room, Gson, AIDL
│   └── src/main/
│       ├── AndroidManifest.xml         # Process definitions (:main & :accessibility)
│       ├── aidl/com/deepakganapathi/svaram/ipc/
│       │   ├── ISvaramCallback.aidl             # Context callbacks from :accessibility to :main
│       │   └── ISvaramAccessibilityService.aidl # Text insertion commands from :main to :accessibility
│       ├── java/com/deepakganapathi/svaram/
│       │   ├── SvaramApp.kt                     # Application initialization
│       │   ├── accessibility/
│       │   │   ├── SvaramAccessibilityService.kt # AIDL host, app monitoring, insertion
│       │   │   └── SvaramInputMethod.kt          # Android 14+ InputMethod hook
│       │   ├── api/
│       │   │   └── GeminiService.kt              # Multimodal audio REST client + BYOK
│       │   ├── audio/
│       │   │   ├── AudioCaptureService.kt        # 16kHz mono AudioRecord + Wispr RMS dB
│       │   │   └── WavEncoder.kt                 # In-memory WAV header encoder
│       │   ├── data/
│       │   │   ├── AppDatabase.kt                # Room SQLite database
│       │   │   ├── DictationDao.kt               # Local history CRUD
│       │   │   └── PreferencesManager.kt         # Keystore EncryptedSharedPreferences
│       │   ├── models/
│       │   │   ├── ActiveAppContext.kt           # Current target app package & title
│       │   │   ├── DictationRecord.kt            # Room entity
│       │   │   ├── OutputMode.kt                 # 6 style transforms
│       │   │   └── PillState.kt                  # State machine (Idle, Recording, Thinking, etc.)
│       │   ├── overlay/
│       │   │   ├── BubbleOverlayContainer.kt     # Custom View wrapping ComposeView
│       │   │   ├── SvaramOverlayService.kt       # WindowManager foreground service + AIDL client
│       │   │   └── SvaramPillOverlay.kt          # Jetpack Compose floating capsule pill
│       │   ├── tiles/
│       │   │   └── SvaramTileService.kt          # Quick Settings notification tile
│       │   └── ui/
│       │       ├── MainActivity.kt               # Jetpack Compose root activity
│       │       ├── screens/
│       │       │   ├── DictionariesScreen.kt     # Custom jargon management
│       │       │   ├── HistoryScreen.kt          # SQLite dictation log
│       │       │   ├── HowItWorksScreen.kt       # Onboarding guide
│       │       │   ├── RecordScreen.kt           # In-app recording dashboard
│       │       │   └── SettingsScreen.kt         # API key & preferences
│       │       └── theme/
│       │           ├── Color.kt                  # macOS color tokens
│       │           ├── Theme.kt                  # Svaram dark theme definition
│       │           └── Type.kt                   # Typography styles
│       └── res/
│           ├── values/
│           │   ├── colors.xml
│           │   ├── strings.xml
│           │   └── themes.xml
│           └── xml/
│               ├── accessibility_service_config.xml
│               └── data_extraction_rules.xml
├── build.gradle.kts                    # Root build script
├── settings.gradle.kts                 # Subproject inclusion & plugin management
├── gradle.properties                   # JVM memory & AndroidX flags
└── local.properties                    # Android SDK path
```

---

## 🛠️ Building and Running

### Prerequisites
- Android SDK Platforms 34+ installed
- Java Development Kit (JDK) 17+ (e.g. `/opt/homebrew/opt/openjdk@17`)
- Android device or emulator running Android 8.0 (API 26) through Android 15 (API 35+)

### Command-Line Build
```bash
cd android
export JAVA_HOME=/opt/homebrew/opt/openjdk@17
./gradlew assembleDebug
```

The compiled APK will be generated at:
```
android/app/build/outputs/apk/debug/app-debug.apk
```

### Installation via ADB
```bash
adb install -r app/build/outputs/apk/debug/app-debug.apk
```

### Required Android Permissions
When opening Svaram for the first time:
1. **Record Audio (`RECORD_AUDIO`):** Required for 16 kHz microphone capture.
2. **Display Over Other Apps (`SYSTEM_ALERT_WINDOW`):** Required to display the floating HUD capsule over target apps (WhatsApp, Slack, Chrome, etc.).
3. **Accessibility Service (`SvaramAccessibilityService`):** Enable under `Settings -> Accessibility -> Installed Services -> Svaram Dictation`. Required to detect the active foreground application and insert transcribed text directly into focused inputs.
