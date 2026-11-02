# 03 · Android: Latency, Hosted Mode, and Parity

Android users feel the delay most. Today a 10-second dictation takes about 3.5 s from stop to text, and a 30-second one about 6.5 s, on a typical Indian 4G uplink (estimates from the code audit; nothing is measured yet). This workstream brings both under the 1.5 s p50 target, moves Android onto `/api/v1`, fixes text insertion, and closes the main feature gaps with macOS.

## Context

Paths below are relative to `Android/app/src/main/java/com/deepakganapathi/svaram/` unless they start with `Android/`. The app runs in two processes: `:main` (UI, overlay service, network) and `:accessibility` (the accessibility service that reads the focused app and inserts text), joined by an AIDL bridge.

| File | Lines | Role today |
|---|---|---|
| `overlay/SvaramOverlayService.kt` | 408 | Foreground service, pill overlay host, the whole dictation flow, runs on the main dispatcher |
| `overlay/SvaramPillOverlay.kt` | 326 | Compose pill UI |
| `audio/AudioCaptureService.kt` | 148 | `AudioRecord` at 16 kHz mono PCM into a `ByteArrayOutputStream` |
| `audio/WavEncoder.kt` | 57 | WAV header plus another full copy |
| `api/GeminiService.kt` | 238 | Direct provider calls with `HttpURLConnection`, base64 JSON, no generation config, asks for the transcript and the output |
| `accessibility/SvaramAccessibilityService.kt` | 140 | Insertion tiers; Tier 1 is dead and Tier 2 replaces the whole field (BUG-02) |
| `accessibility/AccessibilityBridgeService.kt` | 78 | AIDL service in `:accessibility` |
| `data/PreferencesManager.kt` | 166 | Encrypted preferences; created once per process plus once more in the service |
| `ui/screens/SettingsScreen.kt` | 571 | God file with the API key, model picker, and prompt editor (ARCH-07) |
| `ui/MainActivity.kt` | 339 | Tabs, permissions, record button |
| `SvaramApp.kt` | 20 | Application class; initializes preferences and Room in both processes |
| `Android/app/build.gradle.kts` | | Release unminified and signed with the debug key (SEC-16); `minSdk` 33 |

### Ranked latency contributors (code audit estimates, 3 Mbps up, 60 to 120 ms RTT)

| Rank | Cause | 10 s clip | 30 s clip | Fix ticket |
|---|---|---|---|---|
| 1 | Uncompressed WAV sent as base64 JSON (427 KB and 1.28 MB) | 0.7 to 1.7 s | 2.0 to 5.1 s | AND-02, AND-03 |
| 2 | No generation config, so the model thinks at its default level; Pro models selectable | 0.5 to 3 s | 0.5 to 3 s | AND-03 (server owns settings) |
| 3 | Transcript generated twice, non-streaming | 0.15 to 0.3 s | 0.4 to 0.7 s | AND-03 (D-P2-11) |
| 4 | Cold connection: DNS, TCP, TLS, radio wake-up, HTTP/1.1 only, no pre-warm | 0.3 to 0.7 s | 0.3 to 0.7 s | AND-04 |
| 5 | Provider endpoint possibly routed outside India | 0.15 to 0.3 s | 0.15 to 0.3 s | AND-03 (Mumbai gateway) |
| 6 | Synchronous binder insertion from the `:main` main thread | 20 to 150 ms | 20 to 150 ms | AND-05, AND-06 |
| 7 | Room insert before insertion | 5 to 100 ms | 5 to 100 ms | AND-05 |
| 8 | Base64, JSON quoting, and five full buffer copies (GC risk) | 10 to 35 ms | 30 to 100 ms | AND-02 |
| 9 | Cold start of the service and two Keystore initializations (delays recording start by 0.4 to 1.2 s) | start only | start only | AND-01, AND-10 |

Expected after AND-01 to AND-06: about 1.2 to 1.6 s for 10 s clips and 1.5 to 2.2 s for 30 s clips. Measure with AND-04's timings and record results in doc 07.

**Other defects found** (add to doc 04 as you fix them): the ✕ during processing does not cancel the network job; a second toggle during processing starts a concurrent session; "Copied to Clipboard" is shown when nothing was copied; the read loop is cancelled without joining, clipping the last 40 to 120 ms of audio; `typeViewTextChanged` with a 10 ms notification timeout sends a callback for every keystroke in every app; the binder is never re-bound after disconnect; the Help screen advertises a Volume-key trigger that does not exist; the model filter admits non-audio models; UI copy names a competitor and says "open-source" and "BYOK".

## Target structure

| Path | Responsibility |
|---|---|
| `SvaramApp.kt` | Detects the process. In `:main`, builds one app-scoped container (`AppContainer`) with preferences, the HTTP client, the API client, the auth manager, and Room. In `:accessibility`, builds nothing except what the accessibility service needs. |
| `di/AppContainer.kt` (new) | Plain Kotlin container (no DI framework). Single instances, created lazily off the main thread where they touch Keystore. |
| `net/HttpClientProvider.kt` (new) | One OkHttp client: HTTP/2, connection pool kept for 5 minutes, connect timeout 5 s, call timeout 20 s, one retry on connection failure only, an `EventListener` that records DNS, connect, TLS, request, and response timings. |
| `api/SvaramApiClient.kt` (new; replaces `api/GeminiService.kt`) | `/api/v1` calls: config, me, wallet, entries, dictations (multipart), metrics, transforms. Typed results and error codes. |
| `auth/AuthManager.kt`, `auth/TokenStore.kt` (new) | PKCE sign-in through Custom Tabs, App Link callback, refresh-token storage backed by Android Keystore, access token in memory. |
| `audio/AudioCaptureService.kt` | `AudioRecord` feeding an AAC encoder in the same IO loop. |
| `audio/AacEncoder.kt` (new; replaces `WavEncoder.kt` except as fallback) | `MediaCodec` AAC-LC at 16 kHz mono, about 24 kbps, writing ADTS frames to an in-memory buffer as they are produced. |
| `session/DictationSession.kt` (new) | The state machine (idle, recording, uploading, inserting, completed, failed) with a single job handle, cancellation, retry with the same idempotency key, and timing capture. Moved out of `SvaramOverlayService.kt`. |
| `overlay/SvaramOverlayService.kt` | Hosts the pill and delegates every decision to `DictationSession`. |
| `accessibility/*` | Insertion at the cursor (Tier 1 working, Tier 2 splicing), node work on the accessibility service's own main handler. |
| `ui/screens/settings/` (new folder) | `SettingsScreen.kt` split into `GeneralSection`, `ModesSection`, `ShortcutsSection`, `PrivacySection`, `AboutSection`. |
| `ui/screens/WalletScreen.kt` (new) | Minutes and rupees, trial expiry, Top up (opens Custom Tab at `/account/topup`), usage list, referral link. |
| `ui/screens/onboarding/` (new) | Sign in, waiting for approval, permissions with the accessibility prominent disclosure ([UI/UX §6.4](../03-ui-ux-design-system.md#64-android-accessibility-prominent-disclosure-copy-required-before-enabling)). |
| `ui/theme/` | `SvaramTokens.kt` generated by DSN-01; `Color.kt`, `Type.kt`, `Theme.kt` rebuilt from it (UX-01). |

Distribution for the founding launch: a signed APK from the `downloads` bucket (PRD D-03 option c). Play Store distribution is a separate decision because of the accessibility-service and billing policies.

## Tickets

### AND-01 · App-scoped dependencies and process-aware startup
- **Files:** `SvaramApp.kt` (process detection; build the container only in `:main`), `di/AppContainer.kt` (new), `overlay/SvaramOverlayService.kt` (use the container's preferences instead of creating a second `PreferencesManager`, around line 103), `data/PreferencesManager.kt` (initialize encrypted storage lazily on an IO dispatcher; stop the silent plaintext fallback and surface an error instead, SEC-19), `docs/04-security-and-known-issues.md` (correct BUG-16: values were current, the cost was duplicate Keystore initialization).
- **Acceptance:** one `PreferencesManager` instance per process; `:accessibility` start no longer opens Room or encrypted preferences.

### AND-02 · Compressed audio while recording
- **Files:** `audio/AudioCaptureService.kt` (feed each `AudioRecord` buffer to the encoder inside the existing IO loop; on stop, `cancelAndJoin` the loop before finalizing so the last buffer is kept; add a 0.6-second minimum with a "keep talking" hint and a 10-minute maximum with a 30-second warning), `audio/AacEncoder.kt` (new), `audio/WavEncoder.kt` (keep only as a fallback when the encoder fails to configure), unit tests for ADTS framing and duration.
- **Change:** write a 7-byte ADTS header before each encoded frame so the result is a valid `audio/aac` stream the server can measure without decoding.
- **Acceptance:** a 30-second dictation produces about 90 KB instead of 960 KB; the last word is no longer clipped (verify with a recording that ends on a plosive).
- **Complexity:** High.

### AND-03 · Hosted API client and sign-in; remove BYOK
- **Depends on:** FND-11, FND-13, FND-14.
- **Files:** `api/SvaramApiClient.kt` (new), `net/HttpClientProvider.kt` (new), `auth/*` (new), `Android/app/src/main/AndroidManifest.xml` (App Link intent filter with auto-verify for the callback; remove `RECEIVE_BOOT_COMPLETED`), `api/GeminiService.kt` (delete), `ui/screens/SettingsScreen.kt` (remove the API key, model picker, and global prompt; UX-04), `ui/screens/onboarding/*` (new), `ui/MainActivity.kt` and `ui/screens/HowItWorksScreen.kt` (remove competitor names, "open-source", "BYOK", and the nonexistent Volume-key trigger), `Android/app/build.gradle.kts` (add OkHttp and AndroidX Browser at versions verified on Maven Central).
- **Change:** the dictation request sends the mode id, style preset, app context (package, display label, category), and dictionary; the server picks the model and prompt. The response's final text is what gets inserted and stored.
- **Acceptance:** no provider host name or model id anywhere under `Android/app/src`; sign-in survives process death; a pending account shows Waiting for approval.

### AND-04 · Connection pre-warm and stage timing
- **Files:** `session/DictationSession.kt` (on recording start, send `GET /api/v1/health` through the shared client so the connection is warm at stop), `net/HttpClientProvider.kt` (`EventListener` timings), `models/DictationRecord.kt` and `data/AppDatabase.kt` (add duration, billed seconds, latency, and stage-timing columns with a Room migration from version 1 to 2; turn on schema export so future migrations are checked), `api/SvaramApiClient.kt` (send the metrics beacon after insertion).
- **Acceptance:** the first dictation after 5 minutes idle shows no DNS, connect, or TLS time in its timings.

### AND-05 · Critical path off the main thread and reordered
- **Files:** `overlay/SvaramOverlayService.kt` (around lines 281 to 326: read settings from memory, not Keystore, per dictation; capture the target package when recording starts instead of after stop; insert text before writing Room and firing the haptic), `Android/app/src/main/aidl/com/deepakganapathi/svaram/ipc/ISvaramAccessibilityService.aidl` and `ISvaramCallback.aidl` (make `insertText` one-way with a result callback, or call it from an IO dispatcher), `session/DictationSession.kt`.
- **Acceptance:** no binder call on the `:main` main thread during a session; text appears before the history row is written.

### AND-06 · Insertion at the cursor
- **Files:** `Android/app/src/main/res/xml/accessibility_service_config.xml` (add `flagInputMethodEditor` so Tier 1 works on API 33 and later; remove `typeViewTextChanged`; raise the notification timeout from 10 ms to at least 100 ms), `accessibility/SvaramAccessibilityService.kt` (Tier 2 reads the node's text and selection, splices the dictation at the cursor, sets the text, then restores the cursor; Tier 3 restores the clipboard afterwards; all node work on the service's main handler), `accessibility/SvaramInputMethod.kt`, `accessibility/AccessibilityBridgeService.kt` (unlink death recipients; the overlay service re-binds on disconnect).
- **Acceptance:** dictating into a field that already has text inserts at the cursor without losing anything, in WhatsApp, Gmail, Chrome, and Google Docs (BUG-02).
- **Complexity:** High.

### AND-07 · Session state machine, cancellation, errors
- **Files:** `session/DictationSession.kt`, `overlay/SvaramOverlayService.kt` (around lines 269 to 342), `overlay/SvaramPillOverlay.kt` (render the processing message; Retry affordance).
- **Change:** one job handle; ✕ cancels the network job; a toggle during processing is ignored with a gentle haptic instead of starting a second session; errors map to catalog copy (BUG-14) instead of 35 characters of raw text; failed audio is kept for 10 seconds for Retry with the same idempotency key; "Copied to clipboard" appears only when the clipboard was actually written.
- **Acceptance:** rapid double-toggle, cancel during upload, airplane mode, and `INSUFFICIENT_BALANCE` each produce the right pill state.

### AND-08 · Service lifecycle and manifest hygiene
- **Files:** `overlay/SvaramOverlayService.kt` (return `START_NOT_STICKY`; pass the microphone foreground-service type explicitly; start only from user-visible actions, BUG-15), `Android/app/src/main/AndroidManifest.xml` (remove unused `ACCESS_NETWORK_STATE` if it stays unused), `tiles/SvaramTileService.kt`.
- **Acceptance:** killing the app from recents does not crash or restart a microphone service on Android 14 and 15.

### AND-09 · Parity with macOS
- **Depends on:** FND-13.
- **Files:** `models/OutputMode.kt` (replace the hard-coded six modes with modes and presets decoded from `/api/v1/config`, cached for offline display), `ui/screens/RecordScreen.kt` and `ui/screens/settings/ModesSection.kt` (Smart on by default, Direct, per-mode style presets, custom style text up to 1,000 characters), `ui/screens/WalletScreen.kt` (new), `ui/screens/HistoryScreen.kt` (show duration, words, and WPM; Markdown rendering through a shared composable, UX-02; hide "See original" when there is no transcript), `accessibility/SvaramAccessibilityService.kt` (send the app's display label, not only the package name).
- **Acceptance:** every mode and preset that macOS offers is selectable on Android with the same labels.

### AND-10 · Release build, brand, and start-up speed
- **Depends on:** DSN-01.
- **Files:** `Android/app/build.gradle.kts` (R8 and resource shrinking on for release with keep rules for AIDL and Room; real release signing read from a local, uncommitted properties file, SEC-16; Baseline Profile for service start and the first overlay frame), `Android/app/proguard-rules.pro`, `ui/theme/*` (from tokens; remove the copied Eloquent palette, UX-01), `Android/README.md` (fix version and minimum Android claims, BUG-19).
- **Acceptance:** a release APK installs and dictates; tile tap to recording start under 400 ms on a mid-range device after first launch. **Founder action:** create the release keystore and keep it out of git.

### AND-11 · Tests
- **Files:** `Android/app/src/test/` (JVM tests for ADTS framing and duration, splice logic, the session state machine with a fake API client, error-code mapping, config decoding).
- **Acceptance:** `./gradlew :app:testDebugUnitTest` covers every ticket above that has logic.
