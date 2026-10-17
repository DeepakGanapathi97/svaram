# Svaram for Android (`/android`) — Workspace & Architecture Specification

This directory is prepared for **Phase 4: Wispr Flow Android (`.apk`) Reverse Engineering & Svaram Android Port**.

## Planned Android Architecture (Modeled on Wispr Flow Android)

1. **`SvaramInputMethodService` (`android.inputmethodservice.InputMethodService`) & Floating Voice Overlay**:
   - System-wide voice keyboard / IME switch and optional floating accessibility overlay pill (`TYPE_APPLICATION_OVERLAY` / `AccessibilityService`) with **Done (`✓`)** and **Close (`✕`)** controls.
2. **`SvaramAccessibilityService` (`android.accessibilityservice.AccessibilityService`)**:
   - Reads active app package name and focused `AccessibilityNodeInfo` text context.
   - Performs direct text insertion into the focused input node using `AccessibilityNodeInfo.ACTION_SET_TEXT` / `InputConnection.commitText()` without requiring manual clipboard paste.
3. **16 kHz Mono PCM WAV Audio Recorder (`AudioRecord`)**:
   - Captures low-latency 16 kHz 16-bit mono PCM audio and streams real-time RMS amplitude levels to the Eloquent-style waveform pill.
4. **Zero-Local-LLM Gemini API Engine (`EncryptedSharedPreferences`)**:
   - Stores the user's Gemini API key locally in Android Keystore (`EncryptedSharedPreferences`), locking and masking the key (`••••••••••••••••••••••••••••••••`) once **Save & Verify** succeeds.
   - Supports all 6 Eloquent style transforms (`Structured Prompt`, `Polish`, `Key points`, `Formal`, `Short`, `Long`).
