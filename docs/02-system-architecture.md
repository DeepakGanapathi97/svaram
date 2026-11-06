# System Architecture & Tech Stack

> **Audience:** engineers and AI coding agents working on any Svaram component.
> **Status:** §2 describes the system **as built** (audited 2026-11-02). §3 onward describes the **target**
> architecture for the hosted prepaid wallet product. Anything marked *Proposed* needs an accepted ADR (§15)
> before implementation.
> **Related:** [PRD](01-product-requirements.md) · [UI/UX](03-ui-ux-design-system.md) · [Security & Known Issues](04-security-and-known-issues.md)
>
> **Phase 2 update (2 November 2026):** the [phase development plan](phase-development/README.md) supersedes parts of §3 to §14. The gateway is **one Next.js app on Vercel `bom1`** serving `/api/v1/*`, not Cloud Run (ADR-008 supersedes ADR-001). `backend/`, the Supabase Edge Functions, and `/api/transcribe` are retired. Windows is **WPF on .NET 10** (ADR-009). Audio is AAC on macOS and Android, Ogg Opus on Windows (ADR-010). Where this document and the phase plan disagree on paths, endpoints, or hosting, the phase plan wins; the ledger, routing, and state-machine concepts here still apply.

---

## Contents

1. [Architectural principles](#1-architectural-principles)
2. [As-built architecture](#2-as-built-architecture)
3. [Target architecture](#3-target-architecture)
4. [Tech stack](#4-tech-stack)
5. [API contract v1](#5-api-contract-v1)
6. [Wallet, ledger, and billing](#6-wallet-ledger-and-billing)
7. [Multi-model abstraction layer](#7-multi-model-abstraction-layer)
8. [Authentication and identity](#8-authentication-and-identity)
9. [Client architecture (macOS, Android)](#9-client-architecture-macos-android)
10. [Windows client plan](#10-windows-client-plan)
11. [Audio pipeline and latency budget](#11-audio-pipeline-and-latency-budget)
12. [Environments, configuration, CI/CD, and release](#12-environments-configuration-cicd-and-release)
13. [Observability and SLOs](#13-observability-and-slos)
14. [Migration plan from today](#14-migration-plan-from-today)
15. [Architecture decision records](#15-architecture-decision-records)

---

## 1. Architectural principles

1. **Thin clients, smart server.** Clients capture audio, read app context, insert text, and render UI. Prompts, model choice, pricing, and billing live on the server, so they change without an app release.
2. **The server is the only source of truth for money.** Clients display balances; they never compute charges. Duration is measured on the server.
3. **Every money movement is an idempotent ledger entry.** Balances are a cache of the ledger.
4. **Never lose what the user said.** Speech that was captured must reach the user's text field or history, even when billing, formatting, or the network fails. Degrade to the raw transcript and keep the audio locally until a retry succeeds.
5. **Models are an implementation detail.** No model or vendor name appears in client code, UI, API responses, or error messages.
6. **Privacy by default.** Send the minimum context, retain no audio or transcripts server-side beyond the request, and log metadata, not content.
7. **One contract, many clients.** A single OpenAPI spec defines `/v1`. macOS, Android, and the future Windows client implement against it.

---

## 2. As-built architecture

### 2.1 Today's topology

```mermaid
flowchart LR
  subgraph Clients
    MAC["macOS app (main)<br/>SwiftUI + AppKit<br/>BYOK"]
    AND["Android app (main)<br/>Compose, 2 processes<br/>BYOK"]
    MACB["macOS app (branch feat/macos-payg-wallet)<br/>SvaramBackendService"]
  end

  subgraph Google
    GEM["Gemini API<br/>(AI Studio, API key)"]
  end

  subgraph "Hosted (partially deployed)"
    EXP["backend/ Express on Bun<br/>POST /api/transcribe"]
    NXT["web/admin-console Next.js 14 (Vercel bom1)<br/>POST /api/transcribe + /api/admin/*"]
    EDGE["Supabase Edge Functions (branch only)<br/>dictate, transform, wallet,<br/>create-topup-link, razorpay-webhook"]
    SB[("Supabase Postgres + Auth<br/>profiles, wallets, transactions,<br/>admin_audit_logs")]
    RZP["Razorpay"]
  end

  MAC -- "user's API key" --> GEM
  AND -- "user's API key" --> GEM
  MACB -- "JWT" --> EDGE
  EXP --> GEM
  NXT --> GEM
  EDGE --> GEM
  EXP --> SB
  NXT --> SB
  EDGE --> SB
  RZP -- webhook --> EDGE
  LAND["web/landing-page (static)"] -.-> |"POST /api/auth/register<br/>(does not exist)"| NXT
```

### 2.2 Component inventory

| Component | Path | Stack | State |
|---|---|---|---|
| macOS app | `macOS/` | Swift 5.9+, SwiftPM executable (no `.xcodeproj`), SwiftUI + AppKit, macOS 14+ | Shipping (v1.2.1, build 4) as BYOK. Ad-hoc signed. |
| Android app | `Android/` | Kotlin, Jetpack Compose, minSdk 33 / targetSdk 35, Room, `:main` + `:accessibility` processes with an AIDL bridge | BYOK. v1.0.0 (versionCode 1). Release is debug-signed. |
| Express backend | `backend/` | Bun 1.1 (Docker, Alpine), Express, `@supabase/supabase-js` | **Retired & deleted (FND-17 / ARCH-01).** Consolidated into `web/svaram/app/api/v1/*`. |
| Admin console | `web/admin-console/` (now `web/svaram`) | Next.js 14.2.15 App Router, Supabase SSR, Tailwind, Vercel (`bom1`) | Unified into `web/svaram` (ADR-008). Hosts marketing, account, admin UI, and `/api/v1/*`. |
| Landing page | `web/landing-page/` | Static HTML/CSS (`tokens.css`, dark plum + amber) | **Retired & deleted (FND-17).** Ported to `web/svaram/app/(marketing)`. |
| Edge Functions + PAYG schema | branch `feat/macos-payg-wallet`: `backend/supabase/**` | Deno, Supabase Edge Runtime, SQL migration | **Retired (FND-17).** Logic moved to server-side Postgres functions and Next.js `/api/v1`. |
| Windows | `Windows/` | .NET 10 LTS, C# 13, WPF Fluent, NAudio, Concentus, P/Invoke | Implemented in Phase 2 (WIN-01 to WIN-11). |

### 2.3 Gateway comparison (ARCH-01)

> **Resolved in FND-17:** Express `backend/`, legacy `/api/transcribe`, and branch Edge Functions have all been retired and deleted. All client platforms (macOS, Android, Windows) and web features connect exclusively to `/api/v1/*` in the unified `web/svaram` Next.js application on Vercel `bom1`.

| | Express `backend/` (Retired) | Next.js `/api/transcribe` (Retired) | Edge `dictate` (Retired) | Unified `/api/v1/dictations` (Active) |
|---|---|---|---|---|
| Request | JSON `{audioBase64, ...}` | Same as Express | JSON `{audio_base64, ...}` | Multipart form data with compressed audio (`audio/m4a`, `audio/aac`, `audio/ogg; codecs=opus`) |
| Model | `gemini-2.5-flash` | `gemini-2.5-flash` | `gemini-3.5-transcribe` | Server-routed via `model_routes` (e.g. `gemini-2.5-flash`) |
| Gate | `profiles.status = approved` | Same | Wallet credits | Server-side wallet balance + active account check |
| Billing input | Client `audioSeconds` | Client `audioSeconds` | Client `audio_duration_seconds` | Server-probed audio duration via container parser (SEC-04) |
| Charge timing | After inference | After inference | After inference | Atomic `charge_dictation` reservation + settlement |
| Limits | 50 MB JSON, CORS `*` | Vercel ~4.5 MB body | Edge runtime limits | Strict payload limits (< 5 MB compressed), CORS origin whitelist |

### 2.4 macOS client internals (today)

- **Entry:** `SvaramApp.swift` (`@main`; `NSApplicationDelegate` with an `NSStatusItem` and an `NSWindow` hub — not `MenuBarExtra`; forced light `.aqua` appearance).
- **State:** `Services/AppState.swift`, a 1,149-line `@MainActor ObservableObject` that owns recording, history, dictionary, settings, usage estimation, FX rates, permissions, and pill state.
- **Capture:** `Services/AudioCaptureService.swift` uses `AVAudioRecorder` to write 16 kHz mono 16-bit PCM WAV to a temp file, with no max duration.
- **Hotkeys:** `Services/GlobalHotkeyService.swift` uses `NSEvent` global and local monitors (which cannot consume events). Options are Right Option, Left Option, and Fn/Globe.
- **Context and insertion:** `Services/AccessibilityBridge.swift` reads the frontmost app, `AXSelectedText`, and the last 600 characters of `AXValue`. To insert, it writes the pasteboard, waits for modifier release, re-activates the target, posts Cmd+V through `CGEvent`, verifies through AX, and falls back to setting `AXSelectedText` or HID typing.
- **Model calls:** `Services/GeminiService.swift` (an `actor`) runs two passes: transcription with `gemini-3.5-transcribe`, then a rewrite with `gemini-3.5-flash-lite` (smart contextual via a `[DECISION: tag]` prefix). On any error it falls back to the Interactions API (BUG-09).
- **UI:** `Views/HubWindowView.swift` (a 2,259-line single struct) and `Views/StatusPillWindow.swift` (a non-activating `NSPanel` using the private `_setPreventsActivation:`).
- **Secrets:** `Services/KeychainHelper.swift` stores the BYOK key with `kSecAttrAccessibleAfterFirstUnlock`.
- **Persistence:** JSON files in `~/Library/Application Support/Svaram/` (history capped at 200, usage at 1,000), plus `UserDefaults`.

### 2.5 Android client internals (today)

- **Processes:** `:main` runs the UI and `overlay/SvaramOverlayService` (a microphone + `specialUse` foreground service with a `TYPE_APPLICATION_OVERLAY` pill). `:accessibility` runs `accessibility/SvaramAccessibilityService`, which also provides `SvaramInputMethod` on API 33+. They communicate through the AIDL `AccessibilityBridgeService`.
- **Capture:** `audio/AudioCaptureService.kt` uses `AudioRecord` PCM and writes WAV.
- **Insertion tiers:**
  1. `InputMethod.commitText`. Inactive because `flagInputMethodEditor` is missing.
  2. `ACTION_SET_TEXT`. Overwrites the whole field.
  3. Clipboard plus `ACTION_PASTE`.

  See BUG-02.
- **Model call:** `api/GeminiService.kt` makes a single pass with `x-goog-api-key` and a user-selectable model (default `gemini-3.8-flash`). The response is split on `[ORIGINAL_TRANSCRIPT]` / `[STRUCTURED_OUTPUT]`.
- **Data:** Room (history, unencrypted) and `PreferencesManager` (EncryptedSharedPreferences with a silent plaintext fallback).

---

## 3. Target architecture

### 3.1 Topology (*Proposed*: ADR-001, ADR-002)

```mermaid
flowchart LR
  subgraph Clients
    MAC["macOS<br/>SwiftUI"]
    AND["Android<br/>Compose"]
    WIN["Windows (Phase 2)<br/>.NET 8"]
  end

  subgraph "Google Cloud asia-south1 (Mumbai)"
    GW["Svaram API gateway<br/>Cloud Run · TypeScript (Bun or Node)<br/>/v1/*"]
    ROUTER["Model router<br/>(module inside gateway)"]
  end

  subgraph Supabase
    AUTH["Supabase Auth<br/>Google OAuth, PKCE"]
    DB[("Postgres<br/>wallets, ledger_entries,<br/>topups, dictations_meta,<br/>model_routes, user_roles")]
  end

  subgraph Providers
    P1["Gemini 3.8 Flash<br/>(primary)"]
    P2["Fallback model / region"]
  end

  RZP["Razorpay<br/>Orders / Payment Links"]
  ADMIN["Admin console<br/>Next.js on Vercel (UI only)"]

  MAC & AND & WIN -- "OAuth (PKCE)" --> AUTH
  MAC & AND & WIN -- "HTTPS + JWT" --> GW
  GW -- "verify JWT (JWKS)" --> AUTH
  GW -- "service_role RPCs" --> DB
  GW --> ROUTER --> P1
  ROUTER -. "breaker / failover" .-> P2
  GW -- "create order" --> RZP
  RZP -- "webhook payment.captured" --> GW
  ADMIN -- "admin JWT" --> GW
```

### 3.2 Why one gateway on Cloud Run

| Option | Pros | Cons | Verdict |
|---|---|---|---|
| **Cloud Run (asia-south1)** running the existing `backend/` TypeScript service | Large request bodies and long timeouts. Streaming. Min instances avoid cold starts. Same region as Vertex AI Mumbai. Revision traffic splitting for canaries. Already Dockerized. | One more platform to operate. | **Recommended** for `/v1/*` including webhooks. |
| Supabase Edge Functions | Close to the DB. Already written on the branch. Simple deploy. | Tight CPU-time and memory limits, unsuitable for audio parsing or transcoding. Deno-only. Harder to run canaries and model failover. Webhook raw-body handling is fiddly. | Keep for small jobs only (for example, a scheduled job that expires reservations), or not at all. |
| Next.js API routes on Vercel | Already deployed next to the admin UI. | About 4.5 MB request body limit (≈105 s of WAV), function duration limits, and couples the consumer API to the admin UI deploy. | **Retire** `/api/transcribe`. Keep the admin UI only. |

The Supabase project should be in, or close to, the Mumbai region. Record the actual region in §12 once it has been verified (ARCH-12).

### 3.3 Request lifecycle: dictation

```mermaid
sequenceDiagram
  autonumber
  participant C as Client
  participant G as Gateway
  participant D as Postgres
  participant M as Model router
  C->>C: Hotkey down → record (Opus/AAC) → hotkey up
  C->>G: POST /v1/dictations (multipart audio + metadata, Idempotency-Key)
  G->>G: Verify JWT · validate schema · measure duration from audio
  G->>D: charge_dictation(user, dictation_id, seconds)
  alt insufficient balance
    D-->>G: insufficient_balance
    G-->>C: 402 INSUFFICIENT_BALANCE (+ balance, packs)
  else charged
    D-->>G: charged (new balance)
    G->>M: run route "dictation.smart" (prompt vN)
    alt model success
      M-->>G: {transcript, output, label, usage}
      G->>D: record dictation_meta (no content) + cost
      G-->>C: 200 {output, label, billed_seconds, wallet}
    else model failure after retries
      G->>D: reverse_dictation_charge(dictation_id)
      G-->>C: 503 ENGINE_UNAVAILABLE (retryable)
    end
  end
  C->>C: Insert text · pill "Polished for Slack" · save local history
```

---

## 4. Tech stack

| Layer | Choice | Notes |
|---|---|---|
| macOS client | Swift 5.10+, SwiftUI + AppKit, SwiftPM. Split into a `SvaramCore` library and the `Svaram` executable. | Add `supabase-swift` (Auth only), Sparkle 2 (updates), and swift-openapi-generator (API client), or keep a hand-written client. |
| Android client | Kotlin 2.x, Compose, Room (+ SQLCipher or an encrypted store), Credential Manager, OkHttp, kotlinx.serialization | Replace alpha `security-crypto` with Keystore + Tink. |
| Windows client (Phase 2) | C# .NET 8, WinUI 3 (or WPF), MSIX | See §10. |
| API gateway | TypeScript on Bun (or Node 22 LTS) using **Hono** (or Express 5), Zod validation, Docker → Cloud Run asia-south1 | Evolve the existing `backend/`. OpenAPI spec in `backend/openapi.yaml`. |
| Database and auth | Supabase Postgres 15+, Supabase Auth (Google OAuth; phone OTP optional) | Schema in `supabase/migrations/` (ARCH-03). |
| Payments | Razorpay Orders or Payment Links + webhooks. Google Play Billing for Play-distributed Android (decision D-03 in the PRD). | Webhook-only crediting. |
| AI providers | Gemini 3.8 Flash (primary), accessed through the model router; Vertex AI (asia-south1) for production, AI Studio for development | Confirm exact model id strings per provider when the registry is configured. |
| Admin console | Next.js (upgrade off 14.2.15) on Vercel, UI only, calling `/v1/admin/*` | |
| Observability | OpenTelemetry → Cloud Trace/Monitoring (or Grafana Cloud). Sentry for clients with PII scrubbing. | §13 |
| CI/CD | GitHub Actions; Cloud Build or Actions → Cloud Run; notarytool for macOS; Gradle Play Publisher for Android | §12 |

---

## 5. API contract v1

The canonical definition will live in `backend/openapi.yaml`. This section is the human summary and must stay consistent with it.

**Conventions**

- Base URL: `https://api.svaram.in/v1`. The base URL is compiled into release builds; overrides are allowed only in debug builds.
- Auth: `Authorization: Bearer <supabase_access_token>` on every route except `/v1/health` and `/v1/webhooks/*`.
- Idempotency: `Idempotency-Key: <uuid v4>` is required on `POST /v1/dictations`, `POST /v1/transforms`, and `POST /v1/topups`. The key doubles as the `dictation_id`.
- Client identification: the `X-Svaram-Client: macos/1.3.0 (build 7)` header lets the server enforce a minimum version.
- Money and time: durations are integer **seconds**; money is integer **paise** with `currency: "INR"`. Clients format these for display.

### 5.1 Endpoints

| Method | Path | Purpose |
|---|---|---|
| `GET` | `/v1/health` | Liveness (no auth). |
| `GET` | `/v1/config` | Feature flags, active packs, minimum client version, maximum recording seconds, and the support URL. Cache for 10 minutes. |
| `GET` | `/v1/me` | Profile and wallet summary. |
| `GET` | `/v1/wallet` | `{trial_seconds, paid_seconds, available_seconds, low_balance, trial_expires_at}` |
| `GET` | `/v1/wallet/entries?cursor=` | Paginated ledger for the Wallet screen (usage summarized per day). |
| `POST` | `/v1/dictations` | Audio in, formatted text out (§5.2). |
| `POST` | `/v1/transforms` | Re-style existing text: "Rewrite as formal", "Key points". Text in, text out. |
| `POST` | `/v1/topups` | `{pack_id}` → `{topup_id, checkout_url, expires_at}` |
| `GET` | `/v1/topups/{id}` | `{status: created \| paid \| failed \| expired, credited_seconds}`. The client polls this after checkout. |
| `POST` | `/v1/webhooks/razorpay` | Server-to-server. Verified by HMAC over the raw body. |
| `GET/POST` | `/v1/admin/*` | Users, ledger adjustments (with a reason), refunds, model routes, kill switches. Requires the `admin` role from `user_roles`. |
| `DELETE` | `/v1/me` | Account deletion (DPDP). Anonymizes the ledger and keeps the minimum required for tax records. |

### 5.2 `POST /v1/dictations`

Request: `multipart/form-data`

| Part | Type | Rules |
|---|---|---|
| `audio` | file | `audio/ogg; codecs=opus`, `audio/mp4` (AAC), `audio/flac`, or `audio/wav`. At most 10 MB, and at most `config.max_recording_seconds` (default 600). |
| `metadata` | JSON | See below. |

```json
{
  "mode": "smart",
  "app_context": {
    "category": "chat",
    "app_name": "Slack",
    "bundle_id": "com.tinyspeck.slackmacgap",
    "field_hint": "message"
  },
  "context_text": null,
  "dictionary": ["Svaram", "Razorpay", "Kubernetes"],
  "locale": "en-IN",
  "client_recorded_seconds": 12.4
}
```

- `mode` is one of `smart | polish | verbatim | prompt | key_points | formal | concise | expand`. Mode definitions live on the server.
- `app_context.category` is one of `code | chat | email | docs | notes | browser | other`. The client derives it from a local bundle-id table that can be refreshed through `/v1/config`.
- `context_text` (selected or preceding text) is sent **only** if the user opted in. At most 1,500 characters. Never sent from secure fields.
- `dictionary`: at most 200 items of at most 48 characters each.
- `client_recorded_seconds` is used only for fraud detection, never for billing (SEC-04).

Response `200`:

```json
{
  "dictation_id": "7f6c…",
  "output": "Sounds good, I'll send the deck by 5 pm.",
  "output_format": "plain",
  "transcript": "sounds good i'll send the deck by five pm",
  "label": "Polished for chat",
  "billed_seconds": 13,
  "wallet": { "available_seconds": 1187, "low_balance": false }
}
```

`label` is user-facing copy chosen by the server, such as "Polished for chat", "Formatted as prompt", or "Verbatim". It never mentions a model.

### 5.3 Error envelope and codes

```json
{ "error": { "code": "INSUFFICIENT_BALANCE", "message": "You're out of minutes.", "retryable": false, "request_id": "req_01J…", "details": { "available_seconds": 0 } } }
```

| HTTP | `code` | Retryable | Client behavior |
|---|---|---|---|
| 400 | `INVALID_REQUEST` | no | Bug. Report it with `request_id`. |
| 401 | `UNAUTHENTICATED` | after refresh | Refresh the token once, then prompt sign-in. |
| 402 | `INSUFFICIENT_BALANCE` | no | Keep the audio locally. Show the top-up sheet. Offer "Retry after top-up". |
| 403 | `ACCOUNT_SUSPENDED` | no | Show support contact. |
| 409 | `DUPLICATE_REQUEST` | no | Return the original result (the server replays it). |
| 413 | `AUDIO_TOO_LONG` / `AUDIO_TOO_LARGE` | no | The client should have prevented this. Show the limit. |
| 415 | `UNSUPPORTED_AUDIO` | no | Bug. |
| 422 | `NO_SPEECH_DETECTED` | no | Pill: "Didn't catch that". **No charge** (reverse the charge). |
| 426 | `CLIENT_UPGRADE_REQUIRED` | no | Show the update prompt. |
| 429 | `RATE_LIMITED` | yes (`Retry-After`) | Back off. |
| 503 | `ENGINE_UNAVAILABLE` | yes | Charge reversed. Retry once automatically, then keep the audio for manual retry. |
| 504 | `ENGINE_TIMEOUT` | yes | Same as 503. |

---

## 6. Wallet, ledger, and billing

### 6.1 Units and rules

- **Billing unit:** integer seconds of server-measured speech audio, rounded **up** to whole seconds per dictation. There is no minimum charge above 1 s (ARCH-06). Optionally trim leading and trailing silence before measuring, which is user-friendly and also lowers cost.
- **Buckets:** `trial` (granted at approval: 3,600 s, or 1,200 s on the two-pass route, expires after 30 days; referral rewards also land here) and `paid` (from top-ups; never expires, D-05 decided). Usage drains `trial` first. Trial and referral grants are limited by the monthly free-minute budgets; the as-planned schema is in [phase-development/01](phase-development/01-foundation-hosted-api.md#minutes-ledger-migration-0002), which supersedes the SQL sketch below.
- **Grace:** a dictation that has already been spoken may push `paid` down to `-grace_seconds` (default 60), so a user never loses a long dictation for lack of a few seconds. The next top-up repays the negative balance first.
- **Transforms:** billed in seconds using a token-to-seconds conversion (for example, 1 s per 50 output words, at least 1 s) and configured server-side. Free transforms during the trial are a PRD decision.
- **Failures:** model failure, timeout, or `NO_SPEECH_DETECTED` reverses the charge.

### 6.2 Schema (*Implemented in migration `20261102000002_minutes_ledger.sql` / FND-06*)

> [!NOTE]
> Implemented via migration `supabase/migrations/20261102000002_minutes_ledger.sql` with test suite `supabase/tests/ledger.test.sql`.
> Key production enhancements from the initial sketch:
> - `ledger_entries`: Includes `founding_credit` and `price_cut` kinds; records explicit `trial_balance_after` and `paid_balance_after`; unique constraint on `(kind, bucket, idempotency_key)`.
> - `pricing`: Replaces static pack enum with dynamic pricing configuration (`seconds_per_rupee = 60`, `min_topup_paise = 1000`, `price_lock_date = 2028-01-01`, `transform_tokens_per_second = 20`).
> - `topups`: Incorporates statutory GST breakdown (`gst_portion_paise` = 18/118) and Razorpay order/payment linkage.
> - Functions: Canonical RPC suite (`grant_trial`, `begin_dictation`, `reverse_dictation`, `complete_dictation`, `charge_transform`, `credit_topup`, `refund_topup`, `admin_adjust`, `expire_trials`, `apply_price_cut`), all `SECURITY DEFINER`, `SET search_path = ''`, `service_role` only.

```sql
-- Money is stored in paise, usage in seconds. All tables RLS-enabled.
create table public.wallets (
  user_id          uuid primary key references auth.users(id) on delete cascade,
  trial_seconds    integer not null default 0 check (trial_seconds >= 0),
  paid_seconds     integer not null default 0,           -- may dip to -grace via usage, or negative via refunds
  status           text    not null default 'active' check (status in ('active','suspended','closed')),
  trial_expires_at timestamptz,
  updated_at       timestamptz not null default now()
);

create table public.ledger_entries (
  id               bigint generated always as identity primary key,
  user_id          uuid    not null references auth.users(id),
  kind             text    not null check (kind in
                     ('trial_grant','trial_expiry','topup','usage','usage_reversal',
                      'refund','chargeback','adjustment')),
  bucket           text    not null check (bucket in ('trial','paid')),
  seconds_delta    integer not null,
  amount_paise     integer,                               -- money moved (topups/refunds only)
  idempotency_key  text    not null,                      -- dictation_id, razorpay payment id, etc.
  reference        jsonb   not null default '{}'::jsonb,  -- e.g. {"topup_id": "...", "route": "dictation.smart"}
  actor_id         uuid,                                  -- admin who made an adjustment
  reason           text,                                  -- required for adjustments
  created_at       timestamptz not null default now(),
  unique (kind, bucket, idempotency_key)
);
create index on public.ledger_entries (user_id, created_at desc);

create table public.pricing_packs (
  id            text primary key,                         -- 'inr_10', 'inr_100', ...
  amount_paise  integer not null check (amount_paise >= 1000),
  seconds       integer not null check (seconds > 0),
  active        boolean not null default true,
  sort_order    integer not null default 0
);

create table public.topups (
  id                   uuid primary key default gen_random_uuid(),
  user_id              uuid not null references auth.users(id),
  pack_id              text not null references public.pricing_packs(id),
  amount_paise         integer not null,
  seconds              integer not null,                  -- snapshot of pack at purchase time
  provider             text not null check (provider in ('razorpay','play')),
  provider_order_id    text unique,
  provider_payment_id  text unique,
  status               text not null default 'created'
                         check (status in ('created','paid','failed','expired','refunded','partially_refunded')),
  created_at           timestamptz not null default now(),
  paid_at              timestamptz
);

create table public.dictations_meta (                      -- no transcript or audio, ever
  id               uuid primary key,                      -- = Idempotency-Key
  user_id          uuid not null references auth.users(id),
  billed_seconds   integer not null,
  mode             text not null,
  app_category     text,
  route_id         text not null,
  prompt_version   text not null,
  provider_model   text not null,                         -- internal only; never returned to clients
  input_tokens     integer, audio_tokens integer, output_tokens integer,
  cost_micro_usd   bigint,
  latency_ms       integer,
  status           text not null,                         -- ok | reversed | failed
  created_at       timestamptz not null default now()
);

create table public.user_roles (
  user_id uuid references auth.users(id) on delete cascade,
  role    text not null check (role in ('admin','owner','support')),
  primary key (user_id, role)
);

alter table public.wallets         enable row level security;
alter table public.ledger_entries  enable row level security;
alter table public.topups          enable row level security;
alter table public.dictations_meta enable row level security;
alter table public.user_roles      enable row level security;
alter table public.pricing_packs   enable row level security;

create policy "own wallet"  on public.wallets        for select to authenticated using (user_id = (select auth.uid()));
create policy "own ledger"  on public.ledger_entries for select to authenticated using (user_id = (select auth.uid()));
create policy "own topups"  on public.topups         for select to authenticated using (user_id = (select auth.uid()));
create policy "packs read"  on public.pricing_packs  for select to anon, authenticated using (active);
-- No INSERT/UPDATE/DELETE policies: all writes go through service_role functions below.
```

### 6.3 Charging function

```sql
create or replace function public.charge_dictation(
  p_user_id uuid, p_dictation_id uuid, p_seconds integer, p_grace_seconds integer default 60)
returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  w          public.wallets%rowtype;
  from_trial integer;
  from_paid  integer;
begin
  if p_seconds is null or p_seconds <= 0 then
    raise exception 'invalid_seconds';
  end if;

  select * into w from public.wallets where user_id = p_user_id for update;
  if not found or w.status <> 'active' then
    return jsonb_build_object('status', 'wallet_inactive');
  end if;

  -- Idempotency check happens under the row lock.
  if exists (select 1 from public.ledger_entries
             where kind = 'usage' and idempotency_key = p_dictation_id::text) then
    return jsonb_build_object('status', 'duplicate');
  end if;

  if w.trial_expires_at is not null and w.trial_expires_at < now() and w.trial_seconds > 0 then
    insert into public.ledger_entries (user_id, kind, bucket, seconds_delta, idempotency_key)
    values (p_user_id, 'trial_expiry', 'trial', -w.trial_seconds, p_user_id::text);
    w.trial_seconds := 0;
  end if;

  if w.trial_seconds + w.paid_seconds + p_grace_seconds < p_seconds then
    return jsonb_build_object('status', 'insufficient_balance',
                              'available_seconds', greatest(w.trial_seconds + w.paid_seconds, 0));
  end if;

  from_trial := least(w.trial_seconds, p_seconds);
  from_paid  := p_seconds - from_trial;

  update public.wallets
     set trial_seconds = w.trial_seconds - from_trial,
         paid_seconds  = w.paid_seconds  - from_paid,
         updated_at    = now()
   where user_id = p_user_id;

  if from_trial > 0 then
    insert into public.ledger_entries (user_id, kind, bucket, seconds_delta, idempotency_key)
    values (p_user_id, 'usage', 'trial', -from_trial, p_dictation_id::text);
  end if;
  if from_paid > 0 then
    insert into public.ledger_entries (user_id, kind, bucket, seconds_delta, idempotency_key)
    values (p_user_id, 'usage', 'paid', -from_paid, p_dictation_id::text);
  end if;

  return jsonb_build_object('status', 'charged',
                            'available_seconds', (w.trial_seconds - from_trial) + (w.paid_seconds - from_paid));
end $$;

revoke execute on function public.charge_dictation(uuid, uuid, integer, integer) from public, anon, authenticated;
grant  execute on function public.charge_dictation(uuid, uuid, integer, integer) to service_role;
```

Companion functions follow the same pattern: `set search_path = ''`, a `FOR UPDATE` lock on the wallet, an idempotency check under the lock, the unique index as a backstop, and execution granted to `service_role` only.

- `reverse_dictation_charge(p_dictation_id)` inserts `usage_reversal` entries that mirror each `usage` entry and credits the same buckets.
- `credit_topup(p_topup_id, p_provider_payment_id, p_amount_paise)` locks the `topups` row, requires `status = 'created'` and a matching amount, sets it to `paid`, and adds `seconds` to `paid_seconds`, where a negative balance is repaid first by simple addition. It inserts a `topup` entry keyed by the payment id.
- `refund_topup(p_provider_payment_id, p_amount_paise)` debits seconds pro rata, may take `paid_seconds` negative, and marks the topup `refunded`.
- `admin_adjust(p_user_id, p_seconds, p_reason, p_actor_id)` is called only by the gateway after it has checked `user_roles` from the JWT's `sub`. Reason is required.
- `grant_trial(p_user_id)` is idempotent per user and called by the sign-up trigger or gateway after any trial-eligibility checks (PRD §5.3).

Add `alter default privileges in schema public revoke execute on functions from public, anon, authenticated;` to the first migration.

**Reconciliation job (daily):** for every wallet, assert `trial_seconds = sum(seconds_delta where bucket='trial')` and do the same for `paid`. Alert on any mismatch. Also reconcile `topups.status='paid'` against Razorpay settlements.

### 6.4 Top-up flow (Razorpay) (*Proposed*: ADR-005)

```mermaid
sequenceDiagram
  autonumber
  participant C as Client
  participant G as Gateway
  participant D as Postgres
  participant R as Razorpay
  participant B as Browser / Custom Tab
  C->>G: POST /v1/topups {pack_id} (Idempotency-Key)
  G->>D: insert topups(status=created, amount, seconds snapshot)
  G->>R: Create Payment Link / Order (amount, reference_id = topup_id, notes.user_id)
  R-->>G: short_url / order_id
  G-->>C: {topup_id, checkout_url}
  C->>B: open checkout_url (UPI intent/QR, cards, netbanking)
  B->>R: user pays
  R->>G: webhook payment.captured (signed)
  G->>G: verify X-Razorpay-Signature over RAW body
  G->>D: credit_topup(topup_id, payment.id, amount)
  B-->>C: redirect https://svaram.in/pay/return → svaram://topup/{id}
  loop every 2s up to 2 min (or until deep link)
    C->>G: GET /v1/topups/{id}
  end
  G-->>C: status=paid, credited_seconds
```

Rules:

- Credit **only** from the webhook, never from the client redirect.
- Subscribe to `payment.captured` (or `order.paid`) and `refund.processed`. Ignore `payment_link.paid` for crediting (SEC-07).
- Look up the user from `topups.user_id` through `reference_id` or `notes.topup_id`, never from the payer email.
- Expire `created` topups after 30 minutes and reject late captures by refunding automatically, or credit them if the policy allows (decide in the PRD).
- Android distributed through Google Play: see PRD decision D-03. If Play Billing is required, its purchases call the same `credit_topup` with `provider = 'play'` and `provider_payment_id = purchaseToken`, after server-side verification through the Play Developer API, then consume the purchase.

---

## 7. Multi-model abstraction layer

### 7.1 Goals

- Switch models, providers, regions, and prompts **without a client release** and without users noticing.
- Choose the fastest reliable path per request and fail over automatically.
- Measure the real cost per dictation from provider usage metadata.

### 7.2 Concepts

| Concept | Definition |
|---|---|
| **Task** | A product capability: `dictation` (audio → text) or `transform` (text → text). |
| **Route** | Task + mode + optional segment, for example `dictation.smart`, `dictation.verbatim`, `transform.formal`. |
| **Pipeline** | `single_pass` (audio + instructions → structured JSON in one call; the default for Gemini 3.8 Flash), `two_pass` (STT model, then text model; useful for specialist STT or Indic languages), or `stt_only`. |
| **Target** | `{provider, model_id, region, timeout_ms, max_output_tokens, params}`. |
| **Route config** | A primary target, an ordered list of fallbacks, a prompt version, an optional canary target with a percentage, and a hedging policy. |
| **Prompt template** | A versioned, server-side template (`prompts/dictation.smart@4.md`) with typed slots: `{{app_category}}`, `{{app_name}}`, `{{dictionary}}`, `{{context_text}}`, `{{locale}}`. |

### 7.3 Interfaces

```ts
// backend/src/models/types.ts
export type Task = 'dictation' | 'transform';

export interface ProviderRequest {
  systemInstruction: string;
  parts: Array<{ text: string } | { audio: Uint8Array; mimeType: string }>;
  responseSchema?: object;          // JSON schema for structured output
  maxOutputTokens: number;
  temperature?: number;
  timeoutMs: number;
}

export interface ProviderResult {
  text: string;                     // raw model text (JSON when responseSchema is set)
  usage: { inputTokens: number; audioTokens?: number; outputTokens: number };
  modelId: string;                  // internal only
  latencyMs: number;
}

export interface ModelProvider {
  readonly id: string;              // 'gemini-vertex-asia-south1', 'gemini-ai-studio', ...
  generate(req: ProviderRequest, signal: AbortSignal): Promise<ProviderResult>;
  classifyError(err: unknown): 'retryable' | 'fatal' | 'rate_limited' | 'safety_blocked';
}

export interface DictationResult {
  transcript: string;
  output: string;
  outputFormat: 'plain' | 'markdown';
  label: string;                    // user-facing, model-agnostic
  usage: ProviderResult['usage'];
  routeId: string;
  promptVersion: string;
  modelId: string;
}
```

### 7.4 Route configuration (stored in the `model_routes` table, cached 60 s in the gateway)

```json
{
  "route_id": "dictation.smart",
  "pipeline": "single_pass",
  "prompt_version": "dictation.smart@4",
  "primary":   { "provider": "gemini-vertex-asia-south1", "model_id": "gemini-3.8-flash", "timeout_ms": 8000,  "max_output_tokens": 2048 },
  "fallbacks": [
               { "provider": "gemini-ai-studio",          "model_id": "gemini-3.8-flash", "timeout_ms": 8000,  "max_output_tokens": 2048 },
               { "provider": "gemini-ai-studio",          "model_id": "<cheaper-or-older-flash>", "timeout_ms": 10000, "max_output_tokens": 2048 }
  ],
  "canary":    { "target": { "provider": "gemini-vertex-asia-south1", "model_id": "<candidate>" }, "percent": 5 },
  "hedge":     { "enabled": false, "after_ms": 1800, "max_audio_seconds": 20 },
  "breaker":   { "failure_threshold": 5, "window_s": 30, "open_s": 60 }
}
```

Model ids in this file are placeholders. Confirm the exact id strings in the provider's model list before enabling a route.

### 7.5 Router behavior

1. Resolve the route from `mode`, then pick the canary or primary target.
2. Skip any target whose circuit breaker is **open**. The breaker opens after N retryable failures in a window, or when p95 latency exceeds the budget.
3. Call the provider with an `AbortSignal` deadline.
   - On `retryable` or `rate_limited` errors, move to the next fallback.
   - On `fatal` errors (4xx validation), stop and return `ENGINE_UNAVAILABLE` with the charge reversed.
   - On `safety_blocked`, return the raw transcript if available, with `label = "Verbatim"`.
4. **Optional hedging** for short utterances: if no response arrives within `after_ms`, send the same request to the next target, take the first success, and cancel the other. This costs extra on the hedged fraction only, so enable it only when tail latency justifies it.
5. Parse the structured output (`{transcript, output, label_key}`), validate it with Zod, and map `label_key` to user-facing copy.
6. Emit metrics: route, target, latency, tokens, cost, outcome.

### 7.6 Prompting rules

- The output schema is fixed and validated. Free-text prefixes like `[DECISION: tag]` (macOS today) or `[ORIGINAL_TRANSCRIPT]` (Android today) are retired.
- User-provided strings (dictionary, app name, context text, custom style) go only into delimited slots, are length-capped, and have control characters stripped (SEC-08).
- Each prompt version has a changelog entry and an evaluation run (§7.7) before promotion.
- The default locale is `en-IN`, with code-switching (Hinglish) preserved as spoken unless the mode requests translation.

### 7.7 Evaluation harness

- **Golden set** (`backend/eval/`): about 200 consented clips, 3-60 s each, covering Indian English accents across regions, Hinglish code-switching, technical vocabulary (code identifiers, product names), noisy rooms, numbers and dates and currency ("₹2.5 lakh", "5 pm"), and long-form (2-10 min) samples.
- **Metrics:** WER against the reference transcript, formatting adherence (rubric- or LLM-graded), dictionary-term recall, p50/p95 latency, and cost per minute.
- **Gate:** a new route config or prompt version ships only if WER does not regress by more than 0.5 points, cost stays within budget, and p95 latency stays within the SLO. Results are stored in `eval/results/<date>-<route>.json`.

### 7.8 Cost accounting

Cost per call is computed from `usage` multiplied by a server-side `provider_prices` table (versioned, in micro-USD, with an INR conversion at the month's fixed rate). The finance view needs:

- cost per billed minute by route,
- gross margin per pack,
- trial cost per new user.

The client-side `GeminiPricingEstimator` in `macOS/Sources/Svaram/Models/AppModels.swift` is removed in hosted mode.

---

## 8. Authentication and identity

| Platform | Flow | Token storage |
|---|---|---|
| macOS | Supabase OAuth (Google) with **PKCE** through `ASWebAuthenticationSession`, redirect `svaram://auth/callback` | Keychain, `kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly`, for the access and **refresh** tokens. |
| Android | Credential Manager "Sign in with Google" → Google ID token → `supabase.auth.signInWithIdToken(provider = Google, idToken, nonce)` | Encrypted DataStore (Keystore AES-GCM key). |
| Windows | System browser + loopback redirect (RFC 8252) with PKCE | DPAPI-protected file or Windows Credential Manager. |
| Admin console | Supabase SSR cookies, Google OAuth | httpOnly cookies. |

**Gateway verification:** verify JWTs locally against the Supabase project's JWKS (asymmetric signing keys) and cache the keys. If the project still uses a legacy shared secret, verify with the secret held in Secret Manager, or call `auth.getUser` and accept the extra round-trip. Derive `user_id` from `sub` only.

**Account lifecycle:** sign-up → `profiles` + `wallets` rows created (trigger) → trial granted (subject to the eligibility rules in PRD §5.3) → sign-in on additional devices reuses the same wallet. Deletion goes through `DELETE /v1/me`.

**Roles:** `user_roles` table (§6.2). The admin console and `/v1/admin/*` check it server-side. Remove `PRIMARY_ADMIN_EMAILS` (SEC-11) and stop reading `profiles.role` (SEC-02).

**Retire the approval gate:** `profiles.status = 'pending_approval'` was a demo-era gate. The hosted product is self-serve; keep `status` only for `suspended` accounts.

---

## 9. Client architecture (macOS, Android)

### 9.1 Shared client responsibilities

| Concern | Client owns | Server owns |
|---|---|---|
| Hotkey or tile trigger, recording, encoding | ✅ | |
| App context detection (bundle id → category) | ✅ (table refreshable via `/v1/config`) | Category list |
| Text insertion and clipboard hygiene | ✅ | |
| Prompts, modes, model choice, labels | | ✅ |
| Duration measurement and billing | | ✅ |
| Balance display, top-up launch, polling | ✅ | Source of truth |
| History | ✅ local, encrypted | No content stored |
| Offline queue (audio kept until success) | ✅ | |

### 9.2 Dictation state machine (both platforms)

```mermaid
stateDiagram-v2
  [*] --> Idle
  Idle --> Recording: hotkey down / tile tap
  Recording --> Idle: cancel (Esc / tap ✕) or < min duration
  Recording --> Uploading: hotkey up
  Uploading --> Processing: upload complete
  Processing --> Inserting: 200 OK
  Processing --> Failed: error (code)
  Inserting --> Completed: insert verified
  Inserting --> CopiedFallback: insert failed → text on clipboard
  Completed --> Idle: after 1.2 s
  CopiedFallback --> Idle: after 2.5 s
  Failed --> Idle: dismiss / retry
  Failed --> Uploading: retry (audio kept)
```

The pill renders **only** from this state (see the UI/UX doc §5). The Esc and cancel paths apply only in `Recording` (BUG-01).

### 9.3 macOS target layout

```
macOS/
  Package.swift              # targets: SvaramCore (library), Svaram (executable), SvaramCoreTests (test)
  Sources/SvaramCore/
    API/          SvaramAPIClient.swift · DTOs.swift · APIError.swift
    Auth/         AuthService.swift (supabase-swift) · TokenStore.swift (Keychain)
    Dictation/    DictationSession.swift (state machine §9.2) · DictationQueue.swift (offline retry)
    Audio/        Recorder.swift (AVAudioRecorder, AAC 16 kHz mono) · AudioLimits.swift
    Insertion/    TextInserter.swift · ClipboardSnapshot.swift · FocusTarget.swift
    Context/      AppContextProvider.swift (bundle → category, secure-field detection)
    Stores/       HistoryStore.swift (encrypted) · DictionaryStore.swift · WalletStore.swift · SettingsStore.swift
  Sources/Svaram/
    App/          SvaramApp.swift · AppDelegate.swift · MenuBar.swift
    Features/     Home/ · History/ · Dictionary/ · Wallet/ · Settings/ · Onboarding/
    Pill/         PillPanel.swift (NSPanel) · PillView.swift
    DesignSystem/ Tokens.swift · Components/ (Card, Chip, StatusBadge, BalanceMeter, KeyCap…)
  Tests/SvaramCoreTests/     # XCTest / Swift Testing against real SvaramCore code
```

Migration notes:

- Split `AppState` into `DictationSession`, `HistoryStore`, `DictionaryStore`, `WalletStore`, `SettingsStore`, and `PermissionsStore`, all `@Observable` (macOS 14+).
- Split `HubWindowView` into one view per feature, plus design-system components.
- Keep BYOK `GeminiService` only behind a `#if DEVELOPER_MODE` compile flag for internal testing, or delete it (ADR-006).
- Port `SvaramBackendService` from the branch, then fix SEC-20 by adding refresh tokens and a compiled base URL.

### 9.4 Android target layout

```
Android/app/src/main/java/com/deepakganapathi/svaram/
  core/api/        SvaramApi.kt (OkHttp + kotlinx.serialization) · ApiError.kt
  core/auth/       AuthRepository.kt (Credential Manager + Supabase) · TokenStore.kt (Keystore)
  core/dictation/  DictationSession.kt (state machine) · DictationQueue.kt (WorkManager retry)
  core/audio/      Recorder.kt (MediaRecorder OGG/Opus 16 kHz mono, API 29+)
  core/data/       AppDatabase.kt (encrypted) · HistoryDao.kt · SettingsRepository.kt (single instance)
  accessibility/   SvaramAccessibilityService.kt · SvaramInputMethod.kt · Inserter.kt (splice, never overwrite)
  overlay/         OverlayService.kt (START_NOT_STICKY) · PillView.kt
  ui/              home/ · history/ · wallet/ · settings/ · onboarding/ · theme/ (Svaram tokens)
```

Insertion order:

1. `InputMethod.currentInputConnection.commitText`, which requires `flagInputMethodEditor`.
2. Clipboard + `ACTION_PASTE`, restoring the clipboard after 500 ms.
3. `ACTION_SET_TEXT` with **splicing** at the selection, then `ACTION_SET_SELECTION`.
4. Keep the text on the clipboard and show the "Copied, tap to paste" pill.

### 9.5 Contract sharing

`backend/openapi.yaml` is the source of truth. Generate DTOs, or hand-write them, and keep a contract test per client that decodes the example payloads from the spec. CI fails if the spec changes without client DTO updates (a snapshot test of the spec hash).

---

## 10. Windows client plan

The thin-client architecture makes Windows cheap once `/v1` exists. Prerequisites: §5 shipped, server-side prompts (§7), and auth (§8).

| Capability | macOS today | Windows equivalent |
|---|---|---|
| Global push-to-talk on a modifier key | `NSEvent` monitors (Right Option, Fn) | `SetWindowsHookEx(WH_KEYBOARD_LL)` to detect Right Alt / Right Ctrl hold. `RegisterHotKey` can't bind a modifier alone. |
| Floating non-activating pill | `NSPanel` + `_setPreventsActivation:` | Top-level window with `WS_EX_NOACTIVATE | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_LAYERED`. |
| Focused app and text context | AX API (`AXFocusedUIElement`, `AXSelectedText`) | UI Automation (`IUIAutomation::GetFocusedElement`, `TextPattern`). Skip `IsPassword` fields. |
| Insertion | Pasteboard + `CGEvent` Cmd+V | Clipboard snapshot (all formats) + `SendInput` Ctrl+V, with UIA `ValuePattern` fallback. Elevated (admin) windows can't receive input from a non-elevated app (UIPI), so tell the user. |
| Audio | `AVAudioRecorder` | WASAPI through NAudio, or `Windows.Media.Capture` → Opus (Concentus) or AAC (Media Foundation). |
| Secrets | Keychain | DPAPI / Credential Manager. |
| Distribution | Developer ID + notarization | MSIX signed with an OV/EV certificate or Azure Trusted Signing (avoids SmartScreen warnings). WinGet listing. |
| Updates | Sparkle | MSIX App Installer auto-update or Velopack. |

Stack (**decided, ADR-009**): **C# on .NET 10 LTS with WPF and the Fluent theme**, built with macOS as the specification. CsWin32 provides typed P/Invoke definitions, Concentus provides pure managed 16 kHz Ogg Opus encoding, Windows Credential Manager and DPAPI manage secure storage (WIN-09), and `Windows/packaging/build-msix.ps1` produces MSIX packages distributed and auto-updated via `Svaram.appinstaller` (WIN-11). The download endpoint `/download/windows` routes directly to the MSIX/AppInstaller release channel. The full plan, solution layout, parity matrix, and tickets are in [phase-development/05](phase-development/05-windows-rebuild.md). All module boundaries mirror macOS `SvaramCore`.

---

## 11. Audio pipeline and latency budget

### 11.1 Encoding

| Format | Approx. size per second (16 kHz mono) | Notes |
|---|---|---|
| WAV PCM 16-bit (today) | 32 KB/s (42.7 KB/s as base64 JSON) | Simple but large. Breaks the Vercel and inline limits (BUG-10). |
| FLAC | ~15-20 KB/s | Lossless. A safe first step if a lossy format proves risky for accuracy. |
| AAC-LC 24 kbps (macOS `AVAudioRecorder`, `kAudioFormatMPEG4AAC`) | ~3 KB/s | Native on macOS and Windows. |
| Opus 16-24 kbps in Ogg (Android `MediaRecorder`, API 29+) | ~2-3 KB/s | Best quality per bit for speech. |

**Decided (ADR-010):** AAC-LC in ADTS on macOS and Android and Opus in Ogg on Windows (the Media Foundation AAC encoder only accepts 44.1 or 48 kHz input), all 16 kHz mono at about 24 kbps; WAV only as a fallback. The FND-04 spike confirms the model accepts both directly; there is no server-side transcoding on Vercel.

Before switching, confirm that the chosen model route accepts the MIME type directly. If it doesn't, the gateway transcodes (ffmpeg in the Cloud Run image, about 30-80 ms for short clips). Validate WER on the golden set for each format; Opus or AAC at 24 kbps is not expected to change speech-recognition accuracy materially, but this must be measured.

### 11.2 Limits

- Maximum recording: 10 minutes by default (`/v1/config.max_recording_seconds`). The pill shows a countdown during the last 30 s.
- Minimum recording: about 0.6 s of detected speech. Shorter recordings get a "Hold to talk" hint (BUG-07).
- Inline request size: keep payloads well below the provider's inline limit. Above 2 minutes, use the provider's file-upload API, or chunk at silence boundaries and join the results.

### 11.3 Latency budget (targets; measure and update)

Budget from end of speech (hotkey release) to text inserted, for an utterance of 30 s or less:

| Stage | p50 target | Techniques |
|---|---|---|
| Finalize and encode | ≤ 50 ms | Encode while recording. |
| Upload (~90 KB) | ≤ 250 ms | Keep a warm HTTP/2 connection, opened on hotkey *down*. Optionally stream chunks during recording. |
| Gateway (auth + charge) | ≤ 40 ms | Local JWKS verification, a single RPC, co-located DB. |
| Model | ≤ 900 ms | Single-pass route, regional endpoint, `max_output_tokens` sized to the audio, minimal "thinking". |
| Insert + verify | ≤ 150 ms | |
| **Total** | **≤ 1.4 s p50 / ≤ 3.0 s p95** | Cloud Run min instances ≥ 1 in asia-south1. |

---

## 12. Environments, configuration, CI/CD, and release

### 12.1 Environments

| Env | Supabase | Razorpay | Gateway | Clients |
|---|---|---|---|---|
| `local` | `supabase start` (Docker) | Test mode | `bun run dev` | Debug builds pointing to localhost (debug-only override). |
| `staging` | Separate project | Test mode | Cloud Run `svaram-api-staging` | Internal TestFlight-equivalent: macOS notarized beta, Play internal track. |
| `prod` | Production project (region: *record here*) | Live mode | Cloud Run `svaram-api` (asia-south1), min instances ≥ 1 | Release builds. |

### 12.2 Gateway configuration (environment variables, from Secret Manager)

| Variable | Required | Notes |
|---|---|---|
| `SUPABASE_URL` | yes | |
| `SUPABASE_SERVICE_ROLE_KEY` | yes | Boot fails if missing (SEC-06). |
| `SUPABASE_JWKS_URL` or `SUPABASE_JWT_SECRET` | yes | JWT verification. |
| `RAZORPAY_KEY_ID`, `RAZORPAY_KEY_SECRET`, `RAZORPAY_WEBHOOK_SECRET` | yes | |
| `GOOGLE_CLOUD_PROJECT`, `VERTEX_LOCATION` | prod | Vertex AI via the service account (no API key). |
| `GEMINI_API_KEY` | dev/staging | AI Studio. Sent as the `x-goog-api-key` header only (SEC-09). |
| `ALLOWED_ORIGINS` | yes | Admin console and landing page (SEC-12). |
| `MIN_CLIENT_VERSIONS` | no | JSON, for example `{"macos":"1.3.0","android":"1.1.0"}`. |

### 12.3 CI (GitHub Actions)

| Workflow | Trigger | Steps |
|---|---|---|
| `backend.yml` | `backend/**`, `supabase/**` | Install, typecheck, lint, unit tests (billing, router, webhook), `supabase db lint`, migration dry-run against an ephemeral DB, OpenAPI validation. |
| `macos.yml` | `macOS/**` | `swift build` and `swift test` on `macos-14`/`macos-15`. On tags: build, sign, notarize, staple, Sparkle appcast. |
| `android.yml` | `Android/**` | `./gradlew lint testDebugUnitTest assembleRelease` (R8 on). On tags: bundle and upload to the Play internal track. |
| `web.yml` | `web/**` | `next build`, lint. |
| `eval.yml` | Manual, or on changes under `backend/prompts/**` and `model_routes` | Golden-set evaluation; posts a WER, latency, and cost diff on the PR. |

### 12.4 Release

- **macOS:** Developer ID Application certificate, hardened runtime, minimal entitlements (`com.apple.security.device.audio-input` only, plus Accessibility through TCC at runtime), `notarytool submit --wait`, `stapler staple`, DMG, and Sparkle 2 (EdDSA). Bump `CFBundleShortVersionString`/`CFBundleVersion` in `macOS/Info.plist`. Release notes go in `docs/releases/`.
- **Android:** Play App Signing with an upload key from a secret store, R8 on, `versionCode` incremented by CI, and Play staged rollout.
- **Gateway:** Cloud Run revisions. Shift 10%, then 50%, then 100% traffic while watching the error rate and p95.

---

## 13. Observability and SLOs

| SLI | SLO |
|---|---|
| `/v1/dictations` availability (non-5xx, excluding 402 and 4xx client errors) | ≥ 99.5% per 30 days |
| End-to-end dictation latency, ≤ 30 s audio (client-reported: hotkey up → inserted) | p50 ≤ 1.5 s, p95 ≤ 3.0 s |
| Webhook-to-credit delay | p95 ≤ 10 s |
| Ledger reconciliation mismatches | 0 |

- **Server telemetry:** OpenTelemetry spans for `auth`, `charge`, `model.call` (attributes: route, provider, model, tokens, outcome), and `reverse`. Structured logs with `request_id`, `user_id` hash, and lengths only; **never** content.
- **Client telemetry (opt-out, privacy-reviewed):** stage timings, error codes, and insertion tier used. No text or audio.
- **Alerts:** 5xx rate above 2% for 5 minutes, a circuit breaker open, p95 latency above SLO for 15 minutes, a webhook signature failure spike, a daily provider spend above budget, and any reconciliation mismatch.
- **Dashboards:** latency by stage, cost per billed minute by route, trial-to-paid conversion, top-up success rate.

---

## 14. Migration plan from today

Ordered and incremental, so each step can ship on its own. Issue IDs refer to [04-security-and-known-issues.md](04-security-and-known-issues.md).

1. **Lock down production (same day):** run the verification checklist. Revoke RPC execute grants (SEC-01, SEC-03), restrict `profiles` updates and move roles (SEC-02), and fail fast on the missing service-role key (SEC-06).
2. **Schema into git:** `supabase db pull` → `supabase/migrations/0000_baseline.sql` (ARCH-03).
3. **Gateway v1:** evolve `backend/` into `/v1` with server-side duration, `charge_dictation` and reversal, the error envelope, the model router with one route (`dictation.smart`), header-based keys, and rate limits. Deploy to Cloud Run staging.
4. **Ledger migration:** create the new tables. Backfill wallets by converting `balance_credits` to seconds (1 credit = 60 s) and `free_requests_left` dropped, and already-approved users re-granted the trial (Q-02 default in the phase plan). Freeze the old RPCs.
5. **Payments:** implement `/v1/topups` and the webhook with Razorpay test mode, plus refund handling. Remove `razorpay.me` matching (SEC-07).
6. **macOS hosted client:** port the branch's backend client onto `main` under `macOS/` (ARCH-02), add PKCE auth, the Wallet screen, and the pill states. Remove the seeding, FX, and BYOK UI.
7. **Android hosted client:** same contract, plus the insertion fixes (BUG-02), the policy cleanup (SEC-17), and release signing (SEC-16).
8. **Retire** `web/admin-console/app/api/transcribe` and the branch Edge Functions once clients have migrated. Enforce `MIN_CLIENT_VERSIONS`.
9. **Admin console:** move it to `/v1/admin/*` and add ledger, refund, and model-route management.

---

## 15. Architecture decision records

Record decisions here (short form). Use the next number and never rewrite an accepted ADR; supersede it instead.

| ADR | Title | Status | Summary |
|---|---|---|---|
| ADR-001 | Single API gateway on Cloud Run asia-south1 | Superseded by ADR-008 | Consolidate three gateways into `/v1` built from `backend/`. Rationale in §3.2. |
| ADR-002 | Keep Supabase for Auth and Postgres | Proposed | Already in use, RLS, managed auth with Google, low operations. |
| ADR-003 | Integer-seconds ledger with paise money | Proposed | Exact accounting, no rounding drift, user-understandable "minutes". |
| ADR-004 | Server-owned prompts and model routing | Proposed | Model changes without client releases; product hides model names. |
| ADR-005 | Razorpay hosted checkout, webhook-only crediting | Proposed | UPI-first, works on desktop; idempotent by payment id. |
| ADR-006 | Remove BYOK from consumer builds | Accepted (amended by D-P2-06) | One billing path. No developer-mode flag either; internal testing uses the hosted API with a test account. |
| ADR-007 | Native UI per platform (SwiftUI, Compose, WinUI) | Accepted (Windows part amended by ADR-009) | Deep OS integration (AX, accessibility services, UIA) makes cross-platform UI frameworks a poor fit. |
| ADR-008 | One Next.js app on Vercel `bom1` for web, account, admin, and `/api/v1` | Accepted (2 Nov 2026) | Supersedes ADR-001. The admin console's Vercel project already runs in Mumbai next to Supabase `ap-south-1`; one deploy, one key (`GEMINI_API_KEY` only there), no container to operate. Audio is compressed on device so requests stay far below function body limits; `maxDuration` 60 s on the dictation route. Revisit if dictations need streaming responses or bodies beyond the platform limit. |
| ADR-009 | Windows client on WPF with .NET 10 LTS and the Fluent theme | Accepted (2 Nov 2026) | Mature low-level window control for the non-activating pill and hook thread, smaller footprint than WinUI 3, LTS support to November 2028. Builds on macOS with `EnableWindowsTargeting`; runs and is verified on a real Windows PC. |
| ADR-010 | Compressed audio on device: AAC (macOS, Android), Ogg Opus (Windows) | Accepted pending FND-04 | About 10 times smaller than WAV, the largest single latency win on mobile networks; the server measures duration from container headers without decoding. |
| ADR-011 | Retire legacy backend, transcribe route, and static landing page | Accepted (2 Nov 2026) | Deletes `backend/`, `web/landing-page/`, and legacy `/api/transcribe` in `web/svaram/`. All traffic consolidated into Next.js App Router on Vercel `bom1` under `/api/v1/*` with single server Gemini API key (ARCH-01, FND-17). |
| ADR-012 | Standardize on single-pass Gemini 3.5 Flash-Lite across all routes | Accepted (3 Nov 2026) | Unifies all routes (`smart`, `default`, `direct`) and transforms on `gemini-3.5-flash-lite`. Retires expensive specialized ASR models (`gemini-3.5-transcribe`), reducing provider inference costs to ~₹0.10/minute and locking in ~88% gross margins. |

Template for new ADRs (append below the table):

### ADR-011: Retire legacy backend, transcribe route, and static landing page
- Status: Accepted (2 Nov 2026)
- Context: Prior to Phase 2, three duplicate gateways existed (`backend/` Express, `web/admin-console/app/api/transcribe`, and Edge Functions), alongside a separate static landing page with an unhandled registration form (BUG-17). Multiple copies of AI keys and database credentials were scattered across environments.
- Decision: Completely delete `backend/`, `web/landing-page/`, and legacy `app/api/transcribe`. Consolidate all web, auth, API, and admin traffic into the unified Next.js App Router application (`web/svaram`) deployed on Vercel `bom1` with a single server-side `GEMINI_API_KEY`.
- Consequences: Resolves ARCH-01, eliminating duplicate gateway drift and reducing attack surface. Clients talk strictly to `/api/v1/*`. Legacy endpoints return 404. All marketing traffic serves from `web/svaram/app/(marketing)`.
- Date / Author: 2 Nov 2026 / Svaram Engineering (FND-17)

### ADR-012: Standardize on single-pass Gemini 3.5 Flash-Lite across all routes
- Status: Accepted (3 Nov 2026)
- Context: Svaram explored multi-pass pipelines using `gemini-3.5-transcribe` for raw speech and `gemini-3.5-flash-lite` for rewriting. However, `gemini-3.5-transcribe` costs ~$0.005/min (~₹0.44/min), which is ~4x more expensive due to timestamp and diarization features Svaram's dictation pill does not use. `gemini-3.5-flash-lite` natively accepts audio input (~32 tokens/second) and applies contextual formatting in a single pass at ~$0.0012/min (~₹0.10/min).
- Decision: Standardize all model routes (`smart`, `default`, `direct`) and text transforms on `gemini-3.5-flash-lite` in single-pass mode. Retires `gemini-3.5-transcribe` and older Flash versions from default routes.
- Consequences: Provider costs drop by ~75% compared to `gemini-3.5-transcribe`, locking in an ~88% gross margin under the ₹1/min pricing promise. Single-pass inference removes an extra network hop and reduces pipeline complexity.
- Date / Author: 3 Nov 2026 / Svaram Engineering

```
### ADR-NNN: Title
- Status: Proposed | Accepted | Superseded by ADR-MMM
- Context: …
- Decision: …
- Consequences: …
- Date / Author: …
```
