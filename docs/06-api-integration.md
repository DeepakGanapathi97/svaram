# Svaram API Integration & Services Specification
**External Third-Party APIs, Network Protocols & Endpoint Contracts**  
*Document ID: DOC-API-06 • Version: 2.0.0 • Target: `main` Branch (macOS Active, Web Edge Proxy Active, Android Paused; Windows Removed via TCK-909)*

---

## 1. External Third-Party Services Inventory

Svaram minimizes external cloud dependencies, communicating strictly with two authorized cloud APIs:

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│ Svaram Third-Party Services Topology                                                  │
├───────────────────────────────┬─────────────────────────────┬──────────────────────────┤
│ Service / Provider            │ Endpoint Base               │ Role                     │
├───────────────────────────────┼─────────────────────────────┼──────────────────────────┤
│ 1. Svaram Vercel Edge Proxy   │ svaram-admin-console.       │ Centralized serverless   │
│    (Default Zero-Key Route)   │ vercel.app/api/v1/gemini    │ edge proxy injecting     │
│                               │                             │ remote GEMINI_API_KEY    │
├───────────────────────────────┼─────────────────────────────┼──────────────────────────┤
│ 2. Google Gemini API          │ generativelanguage.         │ Multimodal single-pass   │
│    (Google AI Studio - BYOK)  │ googleapis.com/v1beta       │ audio transcription and  │
│                               │                             │ contextual formatting    │
├───────────────────────────────┼─────────────────────────────┼──────────────────────────┤
│ 3. European Central Bank      │ api.frankfurter.app /       │ Daily USD/INR FX rate    │
│    & ExchangeRate-API         │ api.exchangerate-api.com    │ caching for token math   │
└───────────────────────────────┴─────────────────────────────┴──────────────────────────┘
```

Zero user analytics, tracking pixels, crash telemetries, or third-party advertising SDKs are linked into the Svaram client binaries.

---

## 2. Google Gemini API & Edge Proxy Specification

### 2.1 Dual-Routing Architecture (Zero-Key Default vs. BYOK Override)

Svaram implements a dual-path routing engine in `GeminiService.swift`:

1. **Pathway A: Centralized Edge Proxy (Default Out-of-the-Box):**
   - Active when no local API key is configured.
   - Streaming Endpoint: `POST https://svaram-admin-console.vercel.app/api/v1/gemini/models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse`
   - Unary Fallback: `POST https://svaram-admin-console.vercel.app/api/v1/gemini/models/gemini-3.5-flash-lite:generateContent`
   - Headers: `Content-Type: application/json`, `User-Agent: Svaram/1.2.1 (macOS; arm64)`.
   - Client Key Header: **Omitted** (server injects `GEMINI_API_KEY` on Vercel Edge Runtime).
   - Prewarm: Dispatches lightweight probe to `/models?pageSize=1` or `/health`.

2. **Pathway B: Bring Your Own Key (BYOK Override):**
   - Active when user supplies a custom API key in Settings.
   - Streaming Endpoint: `POST https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse`
   - Unary Fallback: `POST https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent`
   - Headers: `x-goog-api-key: {USER_BYOK_KEY}`, `User-Agent: Svaram/1.2.1 (macOS; arm64)`.
   - Direct TLS 1.3 socket to Google without traversing any intermediary.

### 2.2 Model Configuration
- **Model:** `gemini-3.5-flash-lite` (locked across all desktop and mobile targets).
- **Socket Prewarm:** During early speech capture (after 100ms of audio), a lightweight probe is dispatched to warm HTTP/2 connection sockets before audio buffer dispatch.

### 2.2 Request Headers
```http
POST /v1beta/models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse HTTP/2
Host: generativelanguage.googleapis.com
Content-Type: application/json
x-goog-api-key: {USER_BYOK_KEY}
User-Agent: Svaram/1.2.1 (macOS; arm64)
```

### 2.3 Request Payload Structure
The multimodal payload dispatches the recorded audio PCM/AAC buffer alongside XML-escaped application context:

```json
{
  "contents": [
    {
      "parts": [
        {
          "text": "System prompt framing and user instructions..."
        },
        {
          "inlineData": {
            "mimeType": "audio/aac", // "audio/aac" (macOS/Android ADTS 24kbps) or "audio/wav"
            "data": "{BASE64_ENCODED_AUDIO_BUFFER}"
          }
        },
        {
          "text": "<target_context trust=\"untrusted_reference_data\">\n<app_name>Visual Studio Code</app_name>\n<window_title>AppState.swift - Svaram</window_title>\n<surrounding_text>func pasteText(</surrounding_text>\n</target_context>"
        }
      ]
    }
  ],
  "generationConfig": {
    "temperature": 0.2, // 0.0 for Direct Transcript, 0.2 for Smart Contextual & rewrite presets (preserved across HTTP 400 fallback)
    "topP": 0.95,
    "maxOutputTokens": 8192,
    "responseMimeType": "application/json",
    "responseSchema": {
      "type": "OBJECT",
      "properties": {
        "decision": { "type": "STRING" },
        "original_transcript": { "type": "STRING" },
        "formatted_text": { "type": "STRING" }
      },
      "required": ["original_transcript", "formatted_text"]
    },
    "thinkingConfig": {
      "thinkingLevel": "minimal"
    }
  }
}
```

### 2.4 Streaming Response & Truncated-JSON Parser
Responses arrive as Server-Sent Events (`data: { ... }`). Svaram implements a specialized parser (`extractJSONStringField` and `looksLikeEnvelopeDictionary`) that recovers complete sentences from truncated or streamed JSON chunks before closing braces arrive, minimizing perceived latency.

### 2.5 HTTP 400 Fallback Handling
If a regional Google endpoint rejects `responseSchema` or `propertyOrdering` with HTTP `400`:
1. The client intercepts the error.
2. Strips `responseSchema` and `thinkingConfig` from `generationConfig`.
3. Retries once with standard text response.
4. Normalizes output via regex extraction.

---

## 3. FX Exchange Rate API Specification

To display accurate local costs without network latency during dictation, Svaram caches the live USD to INR exchange rate once every 24 hours:

### 3.1 Primary Endpoint (Frankfurter ECB)
```http
GET https://api.frankfurter.app/latest?from=USD&to=INR HTTP/2
Host: api.frankfurter.app
```
**Response:**
```json
{
  "amount": 1.0,
  "base": "USD",
  "date": "2026-11-14",
  "rates": {
    "INR": 86.42
  }
}
```

### 3.2 Secondary Fallback Endpoint (ExchangeRate-API)
```http
GET https://api.exchangerate-api.com/v4/latest/USD HTTP/2
Host: api.exchangerate-api.com
```

### 3.3 Cache Invariant
- **Cache TTL:** 86,400 seconds (24 hours).
- **Hard Fallback:** If offline or network unreachable, falls back to static baseline `1 USD = 86.00 INR`.
