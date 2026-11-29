# Svaram for Android (`android/`)

> **Status: Planned (Empty Blueprint).** Implementation is deferred until the active macOS build finishes hardening. When development starts, this folder will operate as a **100% self-contained Gradle / Kotlin workspace** building standalone from inside `android/`.

---

## Target Stack & Self-Contained Layout

- **Framework:** Native **Kotlin** + **Jetpack Compose** (`settings.gradle.kts`, `gradlew`, `app/build.gradle.kts` all inside `android/`).
- **Visual Parity:** Copy Warm Stone Light + Obsidian color tokens, typography (`Plus Jakarta Sans` & `JetBrains Mono`), adaptive launcher icon, and the `31` `1.85px` geometric icons as Compose `ImageVector` / `VectorDrawable` resources from [`../design-system/`](../design-system/README.md).

```text
android/
├── README.md
├── settings.gradle.kts
├── build.gradle.kts
├── gradlew
└── app/src/main/java/com/deepakganapathi/svaram/
    ├── app/                      # `Application`, `MainActivity`, foreground overlay service & QS tile
    ├── backend/
    │   ├── models/               # Output modes, presets, transcript records
    │   ├── stores/               # Local persistence + Android Keystore `EncryptedSharedPreferences`
    │   ├── state/                # StateFlow coordinator bridging UI & capture pipeline
    │   ├── audio/                # `AudioRecord` (16kHz PCM, urgent audio priority, 24kbps ADTS AAC) + WakeLock guard
    │   ├── ai/                   # Single-pass cloud endpoint client, SSE parser, prompt builder
    │   └── system/               # Accessibility text insertion, IME bridge, clipboard fallback
    ├── frontend/
    │   ├── design/               # Compose `Color.kt`, `Type.kt`, `Tokens.kt`, `Icons.kt`
    │   ├── components/           # Reusable markdown viewer, mode selector pills, brand mark
    │   └── features/             # Shell, FloatingOverlayPill, Studio, Transcripts, Vocabulary, Preferences, Guide
    └── res/                      # Local bundled fonts, adaptive launcher icons, strings
```

---

## Feature & Quality Parities to Match macOS

- **Low-Bandwidth Mobile Capture:** Encode 16 kHz mono capture cleanly (ADTS AAC 24 kbps / WAV) with explicit WakeLock timeout protection and silence detection.
- **Safe Text Insertion:** Route text cleanly into the focused field via Accessibility / IME with guaranteed clipboard fallback + notification so no dictation is ever silently lost.
- **Consistent Look & Copy:** Match [`design-system/README.md`](../design-system/README.md) tokens, 8 modes, and consumer-facing **Svaram Cloud Service** UX without developer jargon.
