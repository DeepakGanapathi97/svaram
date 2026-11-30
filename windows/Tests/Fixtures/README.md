# Windows Golden Fixtures

**Generated files — do not edit by hand.** All `*.json.gz` fixtures in this directory are exported deterministically from the macOS Swift codebase (`macos/Tests/SvaramTests/WindowsGoldenExportTests.swift`) and compressed with `gzip -9 -n` (no timestamp or filename header).

## Regenerate and Verify

Regenerate all four fixtures on macOS:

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
