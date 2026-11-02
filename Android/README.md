# Svaram for Android (`/Android`) — Architecture & Implementation Guide

Svaram for Android is a high-performance, private voice-to-text dictation app for Android (API 33+, Android 13 through Android 15), maintaining strict 1:1 design and functional parity with the Svaram macOS desktop application. It connects to the hosted Svaram prepaid wallet pipeline (`/api/v1/dictations`).

---

## 🏗️ Architecture: Dual-Process Separation

Modeled after robust modern Android architectures, Svaram splits responsibilities into two isolated OS processes:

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
│  │ AudioCaptureService│      │   SvaramApiClient    │  │
│  │ (16kHz Mono AAC    │      │ (Hosted API Client   │  │
│  │  ADTS streaming)   │      │  Prepaid Wallet)     │  │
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
│  │  • Active App Context Monitor (Package/Label)    │  │
│  │  • Tier 1: InputMethod (Direct commitText)       │  │
│  │  • Tier 2: TextSpliceUtil (ACTION_SET_TEXT)      │  │
│  │  • Tier 3: Non-destructive clipboard paste       │  │
│  └──────────────────────────────────────────────────┘  │
└───────────────────────────┘
```

### Why Dual Processes?
1. **OS Kill Isolation:** If the background UI or heavy network operations trigger memory pressure in `:main`, the Android Accessibility subsystem will never terminate `:accessibility`. This prevents users from having to re-enable accessibility permissions in Android Settings.
2. **Crash Resilience:** An unexpected network timeout or JSON parsing error does not restart the system input pipeline.

---

## ⚡ Android-Specific Advantages Leveraged

1. **Android 14+ (API 34+) Direct `InputMethod` Hook:**
   - Svaram uses `AccessibilityService.onCreateInputMethod()` to acquire an active `InputConnection` directly on modern Android devices.
   - Text is inserted instantly via `inputConnection.commitText(text, 1, null)` without touching the clipboard.
2. **3-Tier Cascading Insertion Engine:**
   - **Tier 1 (Android 14+):** `InputConnection.commitText()` via `AccessibilityService.InputMethod`.
   - **Tier 2 (Android 13+):** `TextSpliceUtil` splices dictation at the cursor position via `ACTION_SET_TEXT` and restores selection with `ACTION_SET_SELECTION`.
   - **Tier 3 (Universal fallback):** Non-destructive clipboard copy + `ACTION_PASTE`, restoring previous clipboard contents afterward.
3. **Active App Context Awareness:**
   - Svaram observes window state changes and extracts the active app's package name and user-facing display label.
   - Target app context enables context-aware formatting (e.g., casual punctuation for WhatsApp vs concise code/bullets for Slack or IDEs).
4. **Quick Settings (QS) Tile (`SvaramTileService`):**
   - Users can toggle the floating pill or trigger immediate voice dictation directly from the Android Quick Settings drawer.
5. **System-Wide Draggable Floating Pill (`WindowManager` + Jetpack Compose):**
   - Rendered using `WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY`.
   - Built entirely in Jetpack Compose (`SvaramPillOverlay`) with real-time audio amplitude waveform bars, state transitions (Listening, Processing, Success, Error), and retry affordances.
6. **Hosted Prepaid Wallet Integration:**
   - Native Wallet screen showing trial and paid minutes remaining (₹1 = 60s speech) with instant top-up packs.

---

## 🎨 macOS Svaram UI Parity

Svaram for Android strictly reproduces the design tokens, typography, and layout of the Svaram macOS desktop app using `SvaramTokens`:

- **Design Tokens:** Ink canvas (`#0E0C17` dark, `#FBFAFC` light), surface cards, and Amber accent (`#F2A649`).
- **8 Output Modes:**
  1. `Smart Contextual` (Default): Intelligently adapts formatting based on destination app and speech semantics.
  2. `Polish`: Fixes grammar and hesitations while keeping natural tone.
  3. `Direct`: Verbatim transcription without LLM rewriting for fastest response.
  4. `Structured Prompt`: Formats spoken thoughts into actionable specifications.
  5. `Key points`: High-level summary bullets.
  6. `Formal`: Executive and professional tone.
  7. `Short`: Brief, concise condensation.
  8. `Long`: Detailed, comprehensive expansion.
- **Custom Dictionaries Screen:** Add, edit, remove, and toggle custom vocabulary terms for speech biasing.
- **History Screen:** Local Room SQLite database of dictations with duration, word count, WPM metrics, and native markdown rendering (`MarkdownText`).
- **Wallet Screen:** Displays total, paid, and trial minutes with low-balance alert and top-up integration.

---

## 🛠️ Building and Running

### Prerequisites
- Android SDK Platform 35 (`compileSdk = 35`, `targetSdk = 35`, `minSdk = 33`)
- Java Development Kit (JDK) 17+
- Android device or emulator running Android 13 (API 33) through Android 15 (API 35+)

### Command-Line Build
```bash
cd Android
./gradlew assembleDebug
```

The compiled debug APK will be generated at:
```
Android/app/build/outputs/apk/debug/app-debug.apk
```

### Release Signing
Release builds use R8 minification and resource shrinking. To configure release signing, copy `keystore.properties.example` to `keystore.properties` (never committed to git) and configure your release keystore credentials:
```bash
cd Android
./gradlew assembleRelease
```
