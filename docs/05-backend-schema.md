# Svaram Backend Schema Document
**Local Persistence, Data Models & Serialization Standards**  
*Document ID: DOC-DATA-05 • Version: 2.0.0 • Target: `main` Branch (macOS Active, Web Edge Proxy Active, Android Paused; Windows Removed via TCK-909)*

---

## 1. Storage Architecture & Persistence Principles

To protect user privacy and deliver instant offline retrieval, Svaram on the `main` branch operates as a **zero-cloud-retention, client-side-first** application:
1. **Zero Unstructured Models:** All entities are strongly typed (`Sendable` Swift structs, Kotlin data classes).
2. **Atomic Serialized Writes:** File persistence executes via temporary file write (`.tmp`) followed by atomic rename on a dedicated background I/O queue (`storageQueue`) to guarantee zero file corruption during unexpected power cuts or reboots.
3. **Hardware Key Encryption:** Optional BYOK API keys are never stored in plaintext JSON; they are secured in platform credential vaults (macOS Keychain, Android Keystore).
4. **Auto-Purge Retention Windows:** Recording history is strictly bounded (max 200 items) and automatically expires records based on user preference (`1 Hour`, `24 Hours`, `7 Days`, `30 Days`).

---

## 2. Local JSON Schemas (macOS `DictationRecord` & Telemetry)

### 2.1 Dictation History Record (`history.json`)
Location:
- macOS: `~/Library/Application Support/Svaram/history.json`

*(Note: Swift `DictationRecord` uses camelCase `CodingKeys` on disk: `id`, `timestamp`, `durationSeconds`, `activeMode`, `modelId`, `targetAppName`, `actionTag`, `targetBundleId`, `targetAppCategory`, `windowTitle`, `documentName`, `originalTranscript`, `variants`, `isShowingOriginal`, `latencyMs`, `promptTokens`, `candidateTokens`, `estimatedCostUSD`, with backward-compatible `init(from:)` decoding via `decodeIfPresent`.)*

```json
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "title": "DictationHistory",
  "type": "array",
  "items": {
    "type": "object",
    "required": [
      "id",
      "timestamp",
      "original_transcript",
      "formatted_text",
      "active_mode",
      "target_app_name"
    ],
    "properties": {
      "id": {
        "type": "string",
        "format": "uuid",
        "description": "Unique immutable identifier for this dictation session."
      },
      "timestamp": {
        "type": "string",
        "format": "date-time",
        "description": "ISO-8601 recording completion timestamp."
      },
      "audio_duration_seconds": {
        "type": "number",
        "minimum": 0.0,
        "description": "Captured audio duration in seconds."
      },
      "original_transcript": {
        "type": "string",
        "description": "Verbatim speech-to-text transcript returned by Gemini."
      },
      "formatted_text": {
        "type": "string",
        "description": "Structured, polished text generated for the target application."
      },
      "decision_summary": {
        "type": "string",
        "description": "Brief rationale produced by Gemini intent routing."
      },
      "active_mode": {
        "type": "string",
        "enum": [
          "smartContextual",
          "polish",
          "direct",
          "structuredPrompt",
          "keyPoints",
          "formal",
          "short",
          "long"
        ],
        "description": "The active output mode used for formatting."
      },
      "action_tag": {
        "type": ["string", "null"],
        "description": "Smart Contextual action label (`actionTag`), e.g. 'Agent Directive', 'Debug Brief', 'Executive Email'."
      },
      "target_app_name": {
        "type": "string",
        "description": "Name of the foreground app (`targetAppName`, e.g., 'VS Code', 'Chrome', 'Slack')."
      },
      "target_bundle_id": {
        "type": "string",
        "description": "Bundle identifier of the target app (`targetBundleId`, e.g., 'com.microsoft.VSCode') for context reuse across Enhance/re-style."
      },
      "target_app_category": {
        "type": "string",
        "description": "Resolved app category (`targetAppCategory`, e.g., 'Code / IDE', 'Notes / Docs')."
      },
      "window_title": {
        "type": "string",
        "description": "Captured window title (`windowTitle`) preserved for Enhance and re-style transforms."
      },
      "document_name": {
        "type": "string",
        "description": "Sanitized URL or document name (`documentName`) with query strings stripped."
      },
      "word_count": {
        "type": "integer",
        "minimum": 0,
        "description": "Total word count of the formatted text (`wordCount`), whereas `wordsPerMinute` uses `spokenWordCount` from `originalTranscript`."
      },
      "words_per_minute": {
        "type": "integer",
        "minimum": 0,
        "description": "Calculated speaking rate during capture."
      },
      "latency_ms": {
        "type": "integer",
        "minimum": 0,
        "description": "Elapsed latency from audio stop to final text generation."
      },
      "audio_record_ms": {
        "type": "integer",
        "minimum": 0,
        "description": "Duration of audio recording in milliseconds."
      },
      "api_total_ms": {
        "type": "integer",
        "minimum": 0,
        "description": "Turnaround duration of the Gemini API roundtrip."
      },
      "text_insertion_ms": {
        "type": "integer",
        "minimum": 0,
        "description": "Target window text insertion / paste duration."
      },
      "total_turnaround_ms": {
        "type": "integer",
        "minimum": 0,
        "description": "Total end-to-end turnaround latency from mic cutoff to target insertion."
      },
      "insertion_method": {
        "type": "string",
        "enum": ["DirectUiaOrSendInput", "ClipboardFallback", "ClipboardCopy"],
        "description": "Text delivery method used for active window insertion."
      },
      "input_tokens": {
        "type": "integer",
        "minimum": 0,
        "description": "Gemini input token consumption."
      },
      "output_tokens": {
        "type": "integer",
        "minimum": 0,
        "description": "Gemini output token consumption."
      },
      "cost_usd": {
        "type": "number",
        "minimum": 0.0,
        "description": "Calculated cost in USD at official Gemini rates."
      },
      "cost_inr": {
        "type": "number",
        "minimum": 0.0,
        "description": "Calculated cost in INR using daily cached ECB rate."
      },
      "is_showing_original": {
        "type": "boolean",
        "default": false,
        "description": "UI state indicating whether original transcript view is expanded."
      }
    }
  }
}
```

### 2.2 Telemetry & Usage Log (`usage.json`)
Location:
- macOS: `~/Library/Application Support/Svaram/usage.json`

```json
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "title": "UsageEvents",
  "type": "array",
  "items": {
    "type": "object",
    "required": ["id", "timestamp", "audio_duration_seconds", "cost_usd"],
    "properties": {
      "id": { "type": "string", "format": "uuid" },
      "timestamp": { "type": "string", "format": "date-time" },
      "audio_duration_seconds": { "type": "number" },
      "input_tokens": { "type": "integer" },
      "output_tokens": { "type": "integer" },
      "cost_usd": { "type": "number" },
      "cost_inr": { "type": "number" },
      "mode": { "type": "string" },
      "target_app_name": { "type": "string" }
    }
  }
}
```

### 2.3 Personal Dictionary (`dictionary.json`)
```json
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "title": "PersonalDictionary",
  "type": "array",
  "items": {
    "type": "object",
    "required": ["id", "term", "added_at"],
    "properties": {
      "id": { "type": "string", "format": "uuid" },
      "term": { "type": "string", "minLength": 1, "maxLength": 100 },
      "added_at": { "type": "string", "format": "date-time" }
    }
  }
}
```

---

## 3. Configuration & Preferences Schema

Settings are stored via native OS preference engines (`UserDefaults` on macOS, `SharedPreferences` on Android):

| Key | Type | Default | Allowed Values / Purpose |
| :--- | :--- | :--- | :--- |
| `svara.selectedMode` | `String` | `"smartContextual"` | One of the 8 canonical output modes. |
| `svara.selectedHotkey` | `String` | `"rightOption"` | `"rightOption"`, `"leftOption"`, `"fnGlobe"`. |
| `svara.historyRetention` | `String` | `"thirtyDays"` | `"oneHour"`, `"twentyFourHours"`, `"sevenDays"`, `"thirtyDays"`. |
| `svara.selectedCurrency` | `String` | Auto-detect | `"INR"`, `"USD"`. |
| `svara.autoPaste` | `Boolean` | `true` | When true, pastes output directly into target app via virtual Cmd+V / Ctrl+V. |
| `svara.restoreClipboard` | `Boolean` | `true` | Restores prior clipboard content 500ms after auto-pasting. |
| `svara.showFloatingPill` | `Boolean` | `true` | Shows floating status panel during speech capture. |
| `svara.showDailyStatistics` | `Boolean` | `true` | Shows today's speech and word metrics in sidebar footer. |

---

## 4. Android SQLite Database Schema (Room)

Defined in `Android/app/.../data/AppDatabase.kt`:

```sql
CREATE TABLE IF NOT EXISTS dictation_history (
    id TEXT PRIMARY KEY NOT NULL,
    timestamp INTEGER NOT NULL,
    audio_duration_seconds REAL NOT NULL,
    original_transcript TEXT NOT NULL,
    formatted_text TEXT NOT NULL,
    decision_summary TEXT,
    active_mode TEXT NOT NULL,
    target_app_name TEXT,
    word_count INTEGER NOT NULL DEFAULT 0,
    words_per_minute INTEGER NOT NULL DEFAULT 0,
    cost_usd REAL NOT NULL DEFAULT 0.0
);

CREATE TABLE IF NOT EXISTS dictionary_terms (
    id TEXT PRIMARY KEY NOT NULL,
    term TEXT NOT NULL,
    added_at INTEGER NOT NULL
);
```

---

## 5. Serverless Cloud Proxy Edge Schema (Vercel)

For Phase 1 centralized routing without local user key requirements, Svaram deploys an Edge Runtime Next.js 14 proxy at `svaram-admin-console.vercel.app`:

### 5.1 Environment Configuration Schema
| Variable | Scope | Purpose |
| :--- | :--- | :--- |
| `GEMINI_API_KEY` | Vercel Project Encrypted Environment | Server-side Gemini API key injected into upstream Google Gemini calls. Never exposed to clients. |
| `SVARAM_BACKEND_URL` | Client Environment (Optional Override) | Base URL override for testing custom edge proxy endpoints (default: `https://svaram-admin-console.vercel.app/api/v1/gemini`). |

### 5.2 Edge Proxy Route Contracts
1. **Health Check (`GET /api/v1/gemini/health`):**
   - Returns: `{"status": "ok", "timestamp": "...", "upstream": "https://generativelanguage.googleapis.com"}` (HTTP 200).
   - Used for zero-latency socket prewarming and health monitoring.
2. **Models List (`GET /api/v1/gemini/models`):**
   - Proxies Google's model catalog while injecting `GEMINI_API_KEY`.
   - Used for backend connectivity validation.
3. **Catch-All Transparent Stream Proxy (`ALL /api/v1/gemini/[...path]`):**
   - Strips Next.js route query parameters (e.g. `path`).
   - Forwards headers and JSON payload to `https://generativelanguage.googleapis.com/v1beta/${cleanPath}${queryString}`.
   - Injects `x-goog-api-key: process.env.GEMINI_API_KEY`.
   - Streams `text/event-stream` SSE chunks back without buffering or storing.

