# Windows Golden Fixtures

**Generated files — do not edit by hand.** All `*.json.gz` fixtures in this directory are exported deterministically from the macOS Swift codebase (`macos/Tests/SvaramTests/WindowsGoldenExportTests.swift`, and `PromptGoldenExportTests.swift` for prompts) and compressed with `gzip -9 -n` (no timestamp or filename header).

## Regenerate and Verify

`WindowsGoldenExportTests` is skipped during normal `cd macos && swift test` runs and executes only when `SVARAM_WINDOWS_GOLDENS` is set. Every export run verifies determinism across two exports into temporary directories and compares every generated JSON file byte-for-byte before writing the output.

Regenerate all seven fixtures on macOS:

```bash
./scripts/check_windows_fixtures.sh --write
```

Verify freshness without modifying files (exits non-zero if any fixture differs):

```bash
./scripts/check_windows_fixtures.sh
```

Direct Swift export to an arbitrary directory:

```bash
cd macos && SVARAM_WINDOWS_GOLDENS=/tmp/svaram-win-goldens swift test --filter WindowsGoldenExport
```

## Files

- `post-processing.json.gz` — `cases` array testing `ResponseParser.parseResponse`, `ContentFidelityGuard.shouldFallBack`, and `AppState.sanitizeFinalOutput` across every `OutputMode`, 7 `ActiveAppContext` presets (`empty`, `studio`, `cursor`, `slack`, `mail`, `chrome_chatgpt`, `secure`), 47 raw model outputs (JSON envelopes, fenced JSON, markdown stars, bold headers, code blocks with stars, nested/doubled lists, truncated streams, legacy `[DECISION: X]` / `ORIGINAL:` tags, `[SILENT]`, Hindi/Telugu Unicode, emoji, combining marks, >8k-char text, escaped JSON strings), and explicit/implicit custom markdown instructions. Note: `expectedFinal` invokes `AppState.sanitizeFinalOutput(expected.structuredOutput, mode:, appContext:, customInstruction:, spokenOrSourceText: expected.originalTranscript)` with `appName = appContext.appName.isEmpty ? "Active App" : appContext.appName`.
- `modes-and-presets.json.gz` — `primaryPickerModes`, `morePickerModes`, every `OutputMode` string and boolean property (`rawValue`, `id`, `title`, `shortLabel`, `iconName`, `svaramIconName`, `hasSubPresets`, `pickerDescription`, `studioPickerDescription`, `summary`, `processingStatusText`, `completedStatusText`, `copiedStatusText`, `defaultSystemInstruction`), every `PromptStructurePreset`, every `ModeStylePreset`, `ModeStylePreset.isBuiltInSystemInstruction` checks, and `ModeStylePreset.combinedDisplayTitle` cases.
- `context.json.gz` — `ActiveAppContext.categorize(bundleId:appName:)` cases covering every keyword and miss, `effectiveCategory` / `inferredSurface` / `isBrowserApp` evaluations, `AccessibilityBridge.sanitizeWindowTitle`, `AccessibilityBridge.sanitizeDocumentName`, `AccessibilityBridge.capSelectedText`, `AccessibilityBridge.extractBalancedSurroundingText` (UTF-16 offsets and Unicode grapheme boundaries), and `AccessibilityBridge.isSecureSubrole`.
- `models.json.gz` — `HotkeyOption`, `HistoryRetentionOption`, `AppearancePreference`, `HubTab`, `SetupStepID` / `setupSteps`, `PreferencesKeys` names/legacy migrations/defaults, `DictionaryStore` default terms, banned tokens, and sanitization results, `StarterSeedData` normalized records, `GeminiModelInfo` and pricing/pipeline/FX constants, `GeminiPricingEstimator` and `UsageSummary` outputs, plus one sample `DictationRecord` and `UsageEvent` encoded with Swift `JSONEncoder` (`.deferredToDate` numeric timestamps) defining the Windows JSON persistence contract.
- `audio.json.gz` — `cases` array testing `AudioCodec.hasAudibleSpeech`, `AudioCodec.pcmDurationSeconds`, `AudioCodec.appendTrailingSilence` (output length and SHA-256), and `AudioCodec.findDataChunk` (`sizeOffset`, `payloadOffset`, `payloadSize`) across synthetic PCM16 WAVs (silence, modulo low noise, sine waves at multiple amplitudes, speech-like bursts, isolated under-3-window bursts, chime-length < 0.22s bursts, spoofed `"data"` in a `LIST` chunk, odd-sized metadata chunks, non-16kHz `fmt ` byte rate, zero byte-rate fallback, trailing chunks, empty `data` chunk fallback, truncated headers, and non-WAV bytes).
  - **Generator specification:** Instead of raw WAV blobs, each case carries a `generator` object. When `rawHex` is non-null, the exact hex-decoded bytes are used directly. Otherwise, `segments` are concatenated as little-endian signed 16-bit PCM samples (`constant` repeats `value`; `moduloNoise` yields `((i * step) % period) - offset`; `impulse` yields `value` when `i % period == 0` else `0`; `sine` uses range-reduced quadrant symmetry in `[0, pi/2]` and a 10-term left-to-right IEEE-754 Taylor polynomial `sin(theta)` with truncation to `Int16` clamped to `[-32768, 32767]`, eliminating OS `libm` ULP drift across macOS, Linux, and Windows). The PCM stream is wrapped in a `RIFF`/`WAVE` container with an `fmt ` chunk (`sampleRateHz`, `channels`, `byteRateOverride` or `sampleRateHz * channels * 2`), `extraChunksBeforeData` (word-aligned with 1 zero pad byte on odd payload length), optional `data` chunk (`omitDataChunk`, `declaredDataSizeOverride`), `extraChunksAfterData`, optional `trailingRawHex`, and optional `truncateToBytes` slice.
- `prompts.json.gz` — 2,976 cases from `PromptGoldenExportTests`: for each dictation, smart transform and text transform case, the exact `systemInstruction` and user turn text the macOS `SmartPromptBuilder`, `PromptRouter` and `GeminiService` user-turn builders produce.
- `gemini-requests.json.gz` — direct Gemini wire request fixtures: `opusStub` and `wavStub` media descriptors, `prewarmRequest`, `verifyApiKeyRequest`, and recorded cases with method, URL, redacted headers, and JSON body.
