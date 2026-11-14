# Svaram API Integration & Services Specification
**External Third-Party APIs, Network Protocols & Endpoint Contracts**  
*Document ID: DOC-API-06 • Version: 2.0.0 • Target: `main` Branch (macOS, Windows, Android)*

---

## 1. External Third-Party Services Inventory

Svaram minimizes external cloud dependencies, communicating strictly with two authorized cloud APIs:

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│ Svaram Third-Party Services Topology                                                  │
├───────────────────────────────┬─────────────────────────────┬──────────────────────────┤
│ Service / Provider            │ Endpoint Base               │ Role                     │
├───────────────────────────────┼─────────────────────────────┼──────────────────────────┤
│ 1. Google Gemini API          │ generativelanguage.         │ Multimodal single-pass   │
│    (Google AI Studio)         │ googleapis.com/v1beta       │ audio transcription and  │
│                               │                             │ contextual formatting    │
├───────────────────────────────┼─────────────────────────────┼──────────────────────────┤
│ 2. European Central Bank      │ api.frankfurter.app /       │ Daily USD/INR FX rate    │
│    & ExchangeRate-API         │ api.exchangerate-api.com    │ caching for token math   │
└───────────────────────────────┴─────────────────────────────┴──────────────────────────┘
```

Zero user analytics, tracking pixels, crash telemetries, or third-party advertising SDKs are linked into the Svaram client binaries.

---

## 2. Google Gemini API Specification

### 2.1 Endpoint Configuration
- **Model:** `gemini-3.5-flash-lite` (locked across all desktop and mobile targets).
- **Streaming Endpoint:** `POST https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse`
- **Unary Fallback Endpoint:** `POST https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent`
- **Socket Prewarm:** During early speech capture (after 100ms of audio), a lightweight `HEAD` request is dispatched to `https://generativelanguage.googleapis.com/` to negotiate the TLS 1.3 session and warm the HTTP/2 connection socket before the audio upload.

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
            "mimeType": "audio/aac", // "audio/aac" (macOS/Android ADTS 24kbps), "audio/ogg" (Windows Opus 24kbps), or "audio/wav"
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
    "temperature": 0.2,
    "topP": 0.95,
    "maxOutputTokens": 8192,
    "responseMimeType": "application/json",
    "responseSchema": {
      "type": "OBJECT",
      "properties": {
        "original_transcript": { "type": "STRING" },
        "decision": { "type": "STRING" },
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
