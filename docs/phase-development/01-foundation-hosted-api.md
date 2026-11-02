# 01 · Foundation: Hosted API and Minutes Wallet

Everything else in this phase depends on this document. It turns today's scattered, partly hosted setup into one Next.js app on Vercel with one AI key, a minutes ledger, native-app sign-in, and Razorpay top-ups.

## Context: what is live today (audited 2 November 2026)

| Piece | Where | State |
|---|---|---|
| Supabase project `svaram` | ref `bphgqkpyuebnqaoosszg`, region `ap-south-1` (Mumbai), Postgres 17 | Tables `profiles`, `wallets`, `transactions`, `admin_audit_logs`. RPCs `admin_approve_user`, `admin_reject_user`, `admin_adjust_quota`, `credit_wallet_topup`, `deduct_wallet_usage`, `deduct_transform_usage`. Billing in credits and "free requests", not seconds. **None of this is in git** (ARCH-03). |
| Supabase Edge Functions | `dictate`, `transform`, `wallet`, `create-topup-link`, `razorpay-webhook` | Live. `dictate` is a two-pass pipeline (transcribe model, then rewrite model with minimal thinking) using the server key. Source exists only on the unmerged branch `feat/macos-payg-wallet` and in the deployed bundle. Defects: key in the URL (SEC-09), client-reported duration (SEC-04), deduction errors ignored (SEC-05), base64 WAV body, webhook credits both `payment.captured` and `payment_link.paid` with different ids (SEC-07), email matching for `razorpay.me` payments. |
| Supabase secrets | | Includes `GEMINI_API_KEY` and `RAZORPAY_WEBHOOK_SECRET`. |
| Vercel project `svaram-admin-console` | `bom1`, Next.js 14.2.15, from `web/admin-console` | Env vars: `GEMINI_API_KEY` (secret), `ADMIN_EMAILS`, `GOOGLE_CLIENT_ID`, `NEXT_PUBLIC_SUPABASE_URL`, `NEXT_PUBLIC_SUPABASE_ANON_KEY` (production only). **No service-role key**, so `lib/supabase/admin.ts` silently runs as anon (SEC-06). |
| Vercel project `svaram` | `iad1`, framework "Other", root `.` | Serves the static landing page from `web/landing-page`. |
| `backend/` | Bun and Express, 5 files | Not deployed, not called by any client on `main`. |
| Clients on `main` | macOS, Android | Bring-your-own-key, calling the provider directly. |

The two-pass `dictate` function proves the hosted flow works. This plan keeps its useful ideas (server key, minimal thinking on the rewrite, silent-audio short-circuit) and moves them into the unified app with correct billing.

## Target structure

### Repository layout after this phase

| Path | Purpose |
|---|---|
| `web/svaram/` | The unified Next.js app (renamed from `web/admin-console/` with `git mv` so history is kept). |
| `web/svaram/app/(marketing)/` | Landing and legal pages (doc 06). Statically generated. |
| `web/svaram/app/(account)/` | Sign-in, account and wallet, top-up, connect (native sign-in hand-off), payment return. |
| `web/svaram/app/(admin)/admin/` | Admin console (doc 04). |
| `web/svaram/app/api/v1/` | The only dictation and wallet API. |
| `web/svaram/lib/server/` | Server-only modules: environment, auth, errors, validation, database client, billing, audio parsing, model router and providers, prompts, Razorpay. Every file here imports the `server-only` guard. |
| `web/svaram/lib/shared/` | Types and constants safe for both server and browser (error codes, mode ids, display formatting of minutes and rupees). |
| `supabase/` (repo root) | `config.toml`, `migrations/`, `tests/` (SQL tests run with `supabase test db`), `seed.sql` for local development only. |
| `eval/` (repo root) | Blind-test and golden-set harness inputs and results (FND-05). Audio fixtures stay out of git if they contain real users' voices; store a manifest and keep audio locally. |

Retired by FND-17: `backend/`, `web/admin-console/app/api/transcribe/`, the five Edge Functions, `web/landing-page/` (after doc 06 ports it), and the Vercel project that is not kept.

### Which Vercel project survives

Keep the existing `svaram-admin-console` project as the unified app's project, because it is already Next.js, already in `bom1`, and already holds the key. Rename it to `svaram-web` in the Vercel dashboard and point its root directory at `web/svaram`. When the marketing pages are ported (WEB-02), move the production domain to it and delete the `svaram` project. This keeps the key in a single project from day one.

### Environment variables (names only; the founder sets values)

| Name | Scope | Notes |
|---|---|---|
| `GEMINI_API_KEY` | Production, Preview | The single AI key. Server only. Never sent in a URL. |
| `SUPABASE_SECRET_KEY` | Production, Preview | The service-role (secret) key. Missing means the server must refuse to start (SEC-06). |
| `NEXT_PUBLIC_SUPABASE_URL` | All | Public. |
| `NEXT_PUBLIC_SUPABASE_PUBLISHABLE_KEY` | All | Public (anon or publishable). Today it is set for Production only; add Preview and Development. |
| `ADMIN_EMAILS` | Production, Preview | Comma-separated owner allowlist. Replaces the hard-coded emails in `lib/auth.ts` (SEC-11). |
| `RAZORPAY_KEY_ID`, `RAZORPAY_KEY_SECRET`, `RAZORPAY_WEBHOOK_SECRET` | Production (live), Preview (test) | Test-mode keys in Preview. |
| `APP_BASE_URL` | All | Absolute site URL used for redirects and links (Q-01 domain). |

A single module, `web/svaram/lib/server/env.ts`, reads and validates all of these at startup with a schema and throws a clear error naming the missing variable (never its value). No other file reads `process.env` directly.

## API contract (`/api/v1`)

All routes run on the Node.js runtime in `bom1`. All responses carry an `X-Request-Id` header. All errors use one envelope: a stable `code`, a consumer-safe `message` with no vendor or model names, a `retryable` flag, and the `request_id`.

| Method and path | Auth | Purpose |
|---|---|---|
| `GET /api/v1/health` | None | Liveness. Also used by clients to pre-warm the connection when recording starts. Must not touch the database. |
| `GET /api/v1/config` | Optional | Minimum client version per platform, the list of modes and style presets (ids, display labels, icons), feature flags, the kill-switch state, price display values (₹1 per minute, ₹10 minimum, the promise date). Cacheable for 5 minutes. |
| `GET /api/v1/me` | User | Profile status (`pending_approval`, `approved`, `suspended`), referral code, wallet summary. |
| `GET /api/v1/wallet` | User | Trial seconds, trial expiry, paid seconds, low-balance flag, display strings in minutes and rupees. |
| `GET /api/v1/wallet/entries` | User | Paginated ledger entries for the account page and the apps' usage list. |
| `POST /api/v1/dictations` | User | Multipart: one `audio` part and one `meta` JSON part. Returns the final text. Details below. |
| `POST /api/v1/dictations/{id}/metrics` | User | Client-measured stage timings for that dictation (the field list is in [doc 07 §3](07-performance-and-code-standards.md#3-one-measurement-scheme-everywhere)) and the insertion result. Fire-and-forget from clients. The dictation response also carries a `Server-Timing` header (`auth`, `db`, `provider`, `total`). |
| `POST /api/v1/transforms` | User | Re-style existing text into another mode (history re-style, quick compose). |
| `POST /api/v1/topups` | User | Creates a Razorpay Order for a GST-inclusive amount in paise and returns what Checkout needs. |
| `GET /api/v1/topups/{id}` | User | Top-up status for the payment-return page. |
| `POST /api/v1/webhooks/razorpay` | Signature | The only path that credits paid minutes. |

Error codes: `UNAUTHENTICATED` (401), `ACCOUNT_PENDING` (403), `ACCOUNT_SUSPENDED` (403), `INSUFFICIENT_BALANCE` (402), `INVALID_REQUEST` (400), `AUDIO_TOO_LONG` (413), `AUDIO_UNSUPPORTED` (415), `NO_SPEECH_DETECTED` (422, never charged), `CLIENT_UPDATE_REQUIRED` (426), `RATE_LIMITED` (429), `ENGINE_UNAVAILABLE` (503, charge reversed), `SERVICE_PAUSED` (503, kill switch), `INTERNAL` (500). The consumer copy for each lives in [UI/UX §9.4](../03-ui-ux-design-system.md#94-error-catalog-server-code--user-copy); keep them in sync.

### `POST /api/v1/dictations` in detail

**Request.** The `Idempotency-Key` header carries a client-generated UUID that also becomes the dictation id. The `meta` part holds: mode id (enum from `/config`), style preset id or none, optional custom style text (at most 1,000 characters), app context (display name at most 80 characters, category enum, bundle or package id at most 120 characters), opt-in surrounding text (at most 1,500 characters), dictionary terms (at most 200 terms of at most 48 characters, control characters stripped), the client's own duration estimate, platform, and client version. Unknown fields are rejected.

**Audio limits.** AAC in ADTS (`audio/aac`) or Ogg Opus (`audio/ogg`) up to 600 seconds and 3 MB. WAV (`audio/wav`) only up to 60 seconds, which keeps the body under Vercel's 4.5 MB request limit. The server sniffs the container from the bytes, not from the declared type.

**Server-measured duration (fixes SEC-04).** `lib/server/audio.ts` computes duration from the container without decoding: ADTS frame count times 1,024 samples divided by the sample rate; Ogg from the final granule position; WAV from the data chunk size. If the client's estimate differs from the server value by more than 10%, the server bills the server value and records a fraud flag on the dictation event.

**Processing order (latency-critical; see doc 07 for the budget).**
1. Verify the JWT locally against the project's JWKS (cached in module memory). No network call to Supabase Auth per request.
2. Parse and validate `meta`, read the audio part into memory once, sniff the format, compute duration.
3. One database round trip: call `begin_dictation`, which checks profile status, the kill switch, the per-user rate cap, and the balance; holds the charge (trial bucket first, then paid); and inserts the dictation event row. It returns either "proceed" with the bucket split or a specific refusal code.
4. Call the provider through the router (below) with the route chosen for this mode. One call for single-pass routes, two sequential calls for two-pass.
5. If the provider reports no speech, or returns an empty result, call `reverse_dictation` and return `NO_SPEECH_DETECTED`. If the provider fails after retries, reverse and return `ENGINE_UNAVAILABLE`.
6. Return the response immediately: dictation id, final text, the transcript only when the route produced one (D-P2-11), the Smart decision label when present (for example "Chat message"), billed seconds, the new balance, and a low-balance flag (under 30 minutes).
7. After the response is sent (Next.js `after()`), call `complete_dictation` with token usage, computed cost, model latency, and status. This keeps telemetry writes off the user's critical path.

**Insufficient balance rule.** If the wallet has some balance but less than the billed seconds, the dictation proceeds and the paid bucket may go negative by up to 60 seconds. Further dictations are refused with `INSUFFICIENT_BALANCE` until a top-up repays it. A wallet at zero is refused before any provider call.

**Rate cap.** At most 30 dictations per user per minute and 1,200 per day, enforced inside `begin_dictation` (no extra round trip). Add a Vercel Firewall rate-limit rule on `/api/v1/dictations` per IP as an outer guard (Founder action).

### Model router and prompt registry

| File | Responsibility |
|---|---|
| `lib/server/models/router.ts` | Loads `model_routes` and `provider_prices` from the database, caches them in module memory for 60 seconds, and returns the route for a mode: provider model ids, single-pass or two-pass, generation settings, prompt version, and fallback route. Applies the kill switch. |
| `lib/server/models/gemini.ts` | The only file that talks to the provider. Sends the key in the request header, never the URL. Sets minimal thinking, a low temperature, and `maxOutputTokens` sized from audio length (about 8 tokens per second of audio plus 256, capped at 4,096). Uses a module-level keep-alive HTTP agent so warm function instances reuse the TLS connection. Applies a 20-second timeout per call. Retries once only on connection errors and 5xx, never on 4xx (fixes BUG-09's pattern). Returns text plus usage metadata (input, audio, output, and thinking tokens). Never returns upstream error bodies to callers. |
| `lib/server/prompts/modes.ts` | Server copies of every mode and style preset, ported from macOS: `OutputMode.defaultSystemInstruction`, `ModeStylePreset.presets(for:)`, and `PromptStructurePreset` in `macOS/Sources/Svaram/Models/AppModels.swift` (around lines 61 to 632). Each has a stable id that matches what clients send. |
| `lib/server/prompts/smart.ts` | The Smart Contextual directives and category mapping, ported from `smartTransformText` and `parseDecisionAndText` in `macOS/Sources/Svaram/Services/GeminiService.swift` (around lines 196 to 311). The server strips the decision line and returns it as a label. |
| `lib/server/prompts/build.ts` | Assembles the final prompt. User-supplied strings (custom style, app name, surrounding text, dictionary) go only inside clearly delimited slots that the system prompt marks as data, never as instructions (SEC-08). **The dictionary is included in single-pass and in the transcription step of two-pass**; today macOS never sends it to transcription. Records a `PROMPT_VERSION` on every dictation. |

Routes are data. The initial rows are: a two-pass route (transcription model, then the light rewrite model with minimal thinking) and a single-pass route (light model receives audio and returns final text). FND-05 decides which is the default. The Direct mode always uses a transcription-only path. The expensive flagship model is never a default route.

### Minutes ledger (migration `0002`)

Units: **seconds** for balances and usage, **paise** for money. ₹1 buys 60 seconds (stored in the pricing row so the promise is data, not code).

| Table | Key columns and rules |
|---|---|
| `wallets` | One row per user: trial seconds, trial expiry timestamp, paid seconds (may be negative down to minus 60), status. Clients can read their own row through RLS; nobody writes except functions. |
| `ledger_entries` | Append-only. Kind (`trial_grant`, `trial_expiry`, `referral_grant`, `founding_credit`, `topup`, `usage`, `usage_reversal`, `refund`, `adjustment`, `price_cut`), bucket (`trial` or `paid`), signed seconds, balances after, idempotency key, reference id (dictation, top-up, or referral), actor id and mandatory reason for admin entries, created time. Unique on kind plus idempotency key. Index on user and created time. |
| `pricing` | Seconds per rupee (60), minimum top-up (1,000 paise), maximum single top-up (1,000,000 paise), price-lock date (2028-01-01), transform billing rule, effective-from date. Read by `/config`. |
| `topups` | Id, user, amount in paise (GST-inclusive), GST portion in paise computed as 18/118 of the amount and stored for reporting, seconds to credit, Razorpay order id (unique), Razorpay payment id (unique, nullable until paid), status (`created`, `paid`, `failed`, `refunded`), timestamps. |

Functions, all `security definer`, `search_path` set to empty, schema-qualified identifiers, row locks on the wallet, executable by `service_role` only:

| Function | Behavior |
|---|---|
| `grant_trial(user, granted_by)` | Idempotent per user. Grants 60 minutes (or 20 if the current default route is two-pass), valid 30 days, if the trial-and-referral budget can commit its projected cost. Otherwise grants 10 minutes from the fallback budget. Otherwise grants nothing and records why. |
| `begin_dictation(...)` | As described above. Returns proceed or a refusal code. Idempotent on the dictation id: a retry with the same id returns the original outcome without charging again. |
| `reverse_dictation(dictation_id, reason)` | Writes `usage_reversal` entries for exactly what was held. Idempotent. |
| `complete_dictation(dictation_id, telemetry)` | Writes tokens, cost, latency, and status to the event. Adds actual cost to the free-minute budget spend if trial or referral seconds were used. |
| `charge_transform(...)` | Bills a transform at one second per 20 output tokens, minimum one second. Free while the user still has trial seconds. |
| `credit_topup(payment_id, order_id, amount_paise)` | Looks the top-up up by order id, never by email. Credits seconds once per payment id. Grants the referral reward if this is the referred user's first paid top-up. |
| `refund_topup(payment_id, refund_id, amount_paise)` | Negative paid entry, proportional to the refunded amount. Balance may go negative. |
| `admin_adjust(actor, user, seconds, reason, idempotency_key)` | For founding credit and corrections. Reason required. At most 12,000 seconds (₹200) per call. Writes the audit log in the same transaction. |
| `expire_trials()` | Daily job (Supabase cron): writes `trial_expiry` entries for expired trial seconds and releases their uncommitted budget. |
| `apply_price_cut(new_pricing_id)` | Honors the second half of the promise ("₹1 a minute will not rise before 1 January 2028, and every price cut reaches existing balances"). For every wallet with positive paid seconds, writes one `price_cut` entry adding paid seconds × (new seconds per rupee ÷ old seconds per rupee − 1), rounded down, with the pricing row id plus user id as the idempotency key. Trial and referral seconds are not repriced. Refuses any new pricing row with fewer seconds per rupee before the lock date. |

**Existing data (Q-02).** The migration converts existing wallets: old credits become paid minutes at 1 credit = 60 seconds, `free_requests_left` is dropped, and already-approved users are re-granted the trial through `grant_trial`. The old `transactions` table is kept read-only for history and is not written again.

### Free-minute budget and referrals (migration `0003`)

| Table | Rules |
|---|---|
| `free_minute_budget` | One row per calendar month in India Standard Time: trial-and-referral cap (500,000 paise), fallback cap (250,000 paise), committed and spent amounts for each. |
| `referrals` | Referrer, referred user, code used, status (`signed_up`, `rewarded`, `rejected`), reward entry id. One reward per referred user. At most 20 rewards per referrer per month. |
| `profiles` additions | Referral code (short, unique, generated at sign-up), `referred_by` (set once from the `ref` parameter on the connect page). |

**Commitment accounting.** When a trial or referral is granted, its projected compute cost (granted seconds times the current default route's average cost per second from `provider_prices` and recent `dictation_events`) is added to `committed`. Grants are refused when committed plus spent would pass the cap. Expired or unused commitments are released by `expire_trials()`. This guarantees the caps without ever taking minutes away from a user who already received them.

### Telemetry and routing tables (migration `0004`)

| Table | Contents (no user text or audio, ever) |
|---|---|
| `dictation_events` | Id (the idempotency key), user, platform, client version, mode, route id, prompt version, audio format and bytes, server-measured seconds, client-estimated seconds, fraud flag, billed seconds per bucket, token counts by type, cost in micro-USD, server stage timings (body read, database, model, total), status and error code, client stage timings, network type, connection reuse, and insertion outcome (filled by the metrics endpoint), timestamps. |
| `model_routes` | Id, mode or "default", kind (single-pass, two-pass, transcription-only), provider model ids, generation settings, prompt version, fallback route id, enabled flag, updated by and when. |
| `provider_prices` | Model id, price per million tokens by type (text input, audio input, output), USD-to-INR rate used for accounting, effective from. Admin-editable (doc 04). |
| `app_flags` | Hosted dictation enabled (kill switch) with a consumer message, minimum client version per platform, maintenance banner. |

### Lock-down migration (migration `0001`, fixes SEC-01, SEC-02, SEC-03)

Revoke execute on every existing wallet and admin function from `public`, `anon`, and `authenticated`, and grant it to `service_role` only. Set default privileges so future functions are closed. Add a trigger on `profiles` that rejects changes to `role`, `status`, and billing columns unless the caller is `service_role`. Restrict client updates on `profiles` to display name and avatar. Admin functions stop trusting a caller-supplied admin id; the caller must be `service_role`, and the actor is passed explicitly by the server after it has checked the allowlist.

## Native sign-in (FND-14)

The apps never see a password or the AI key. They use Supabase Auth's Google provider with PKCE through the system browser.

1. The app generates a PKCE verifier and challenge and opens the browser to the web app's `/connect` page with the challenge, the platform, and an optional referral code.
2. `/connect` starts Supabase's Google OAuth with the PKCE challenge and a redirect to the platform callback.
3. Callbacks: macOS and Windows use the custom scheme `svaram://auth/callback`. Android uses an App Link on the production domain (`/auth/android`), verified by `/.well-known/assetlinks.json`, which the web app serves.
4. The app exchanges the code and verifier with Supabase Auth's token endpoint for an access token and a refresh token.
5. The refresh token goes into secure storage (macOS Keychain, Android Keystore-backed storage, Windows Credential Manager). The access token stays in memory and is refreshed shortly before expiry (fixes SEC-20).
6. While `/me` says `pending_approval`, the app shows a "Waiting for approval" screen and checks `/me` every 30 seconds while that screen is visible.

Each client implements this as a small auth module against the documented Supabase Auth REST endpoints, not a full Supabase SDK, to keep binaries small. **Founder action:** add the exact callback URLs to Supabase Auth's redirect allowlist and remove any wildcard entries.

### Recorded Supabase Auth Redirect Allowlist (FND-14)
The following exact callback URLs are configured in Supabase Auth:
- `svaram://auth/callback` (macOS and Windows native app OAuth PKCE callback)
- `https://svaram.app/auth/android` (Android App Link verified by `/.well-known/assetlinks.json`)
- `https://svaram.app/auth/callback` (Web application session callback, hardened against open redirects per SEC-10)
- `http://localhost:3000/auth/callback` (Local development callback)

## Top-ups (FND-15)

1. Apps open the browser to `/account/topup` with an optional suggested amount. The page lists ₹10, ₹50, ₹100, ₹200, ₹500 and a custom amount (₹10 to ₹10,000), each with the minutes it buys.
2. The page calls `POST /api/v1/topups`, which creates a `topups` row and a Razorpay Order carrying the top-up id and user id in its notes, and returns the order id and public key id.
3. Razorpay Checkout opens on the page (UPI first).
4. Razorpay calls `POST /api/v1/webhooks/razorpay`. The handler reads the **raw** body, verifies the HMAC signature, and handles only `payment.captured` (credit), `payment.failed` (mark failed), and `refund.processed` (refund). It calls the matching function with the payment id as the idempotency key and always answers quickly with 200 once the event is recorded.
5. The `/pay/return` page shows "Adding minutes…" and polls `GET /api/v1/topups/{id}` until it is paid (target under 10 seconds, FR-WAL-04). The client redirect never credits anything.

**Founder action:** in the Razorpay dashboard, point the webhook at the new URL, enable only `payment.captured`, `payment.failed`, and `refund.processed`, and disable `payment_link.paid`. Stop sharing `razorpay.me` links.

## Account pages (FND-16)

`/account` (server-rendered, cookie session): balance as "142 minutes" with rupees beneath, trial status and expiry, a Top up button, recent usage from the ledger (date, minutes, app category; never text), the referral link with a copy button and count of rewards, and download links. Copy follows UI/UX §9; no model or vendor names.

## Tickets

Each ticket lists **Files** with the reason for each, the **Change**, **Acceptance** criteria, and **Verify** steps. Dates and dependencies are on the [task board](08-task-board.md).

### FND-01 · Pull the live schema into git
- **Files:** `supabase/config.toml` (new; project settings for the CLI), `supabase/migrations/<timestamp>_baseline.sql` (new; exact copy of production so all later SQL starts from truth), `docs/04-security-and-known-issues.md` (record checklist results).
- **Change:** **Founder action:** run `npx supabase@latest link --project-ref bphgqkpyuebnqaoosszg` (needs the database password) and `npx supabase@latest db pull`. The agent then reviews the baseline, runs the five checklist queries from doc 04's live-environment section through the Supabase SQL editor or a read-only connection, and records results.
- **Acceptance:** the baseline file defines every table and function listed in "Context". SEC-01, SEC-02, SEC-03, and SEC-06 move from `Verify` to `Open` or `Not affected` with evidence.
- **Verify:** `npx supabase@latest db diff --linked` shows no difference after the pull.

### FND-02 · Lock down grants and profile writes
- **Files:** `supabase/migrations/<timestamp>_lockdown.sql` (new; SEC-01 to SEC-03 fixes described above), `supabase/tests/lockdown.test.sql` (new; proves anon and authenticated cannot execute money or admin functions and cannot change `role` or `status`).
- **Change:** as in "Lock-down migration". Apply to a local database first (`supabase start` needs Docker; Rancher Desktop is installed), then **Founder action** to apply to production with `supabase db push` after reviewing the diff.
- **Acceptance:** calling `credit_wallet_topup` through the REST endpoint with the public key returns a permission error, not a parameter error.
- **Verify:** `supabase test db`, then the curl check in SEC-01.

### FND-03 · Create the unified web app
- **Files:** `web/admin-console/` moved to `web/svaram/` with `git mv` (keeps history). `web/svaram/package.json` (upgrade Next.js to the latest stable release found with `npm view next version`; at minimum 14.2.25 for CVE-2025-29927, SEC-14; add `zod`, `jose` only if `getClaims` is unavailable, and `server-only`). `web/svaram/lib/server/env.ts` (new; validated environment). `web/svaram/lib/supabase/{admin,server,client,middleware}.ts` (remove every hard-coded URL and key fallback, SEC-06 and SEC-21; `admin.ts` imports `server-only`). `web/svaram/vercel.json` (region `bom1`; `maxDuration` 60 for the dictation route). Root `.vercelignore` (stop excluding the new path). `docs/README.md` repo map.
- **Change:** create the route groups `(marketing)`, `(account)`, `(admin)` and move the current dashboard under `(admin)/admin` without changing behavior. Leave `app/api/transcribe` in place until FND-17.
- **Founder action:** rename the Vercel project `svaram-admin-console` to `svaram-web`, set root directory `web/svaram`, add `SUPABASE_SECRET_KEY` and the public key for Preview and Development.
- **Acceptance:** the admin console works at `/admin` on a preview deployment. The build fails with a readable message if `SUPABASE_SECRET_KEY` is missing.
- **Verify:** `npm run build` locally, then the preview URL.

### FND-04 · Audio format spike
- **Files:** `eval/audio-format-spike.md` (new; method and results), `docs/phase-development/07-performance-and-code-standards.md` (record the chosen formats and measured sizes).
- **Change:** take 20 real recordings (founder supplies; mixed English and Hinglish), encode each as WAV, AAC in ADTS at 24 kbps, and Ogg Opus at 24 kbps, all 16 kHz mono. Send each to both candidate routes. Compare word error rate against a hand-corrected transcript, payload size, and provider latency.
- **Acceptance:** a written recommendation confirming D-P2-12, or a fallback (for example FLAC) if a format is rejected or degrades accuracy by more than 1 point of word error rate.

### FND-05 · Blind quality test (council gate)
- **Files:** `eval/README.md` (new; how to run), `eval/run-blind-test` script in the web app's `scripts/` folder or `eval/` (new; sends each clip through both routes using the server key from a local environment file that is never committed), `eval/results/2026-11-<day>-blind-test.json` (new; scores only, no audio).
- **Change:** 200 real dictations, half English and half Hinglish, across Smart, Polish, and Direct. For each, produce the single-pass and two-pass outputs, shuffle them, and have the founder score blind (pass or fail, plus a 1 to 5 quality score). Report the single-pass score as a percentage of the two-pass score, plus median latency and cost per minute for each route.
- **Acceptance:** the default route is chosen by the rule in D-P2-10 and recorded in the README decisions table.

### FND-06 · Minutes ledger
- **Files:** `supabase/migrations/<timestamp>_minutes_ledger.sql` (new; tables and functions above plus the data conversion), `supabase/tests/ledger.test.sql` (new), `docs/02-system-architecture.md` §6 (mark implemented, note differences).
- **Acceptance:** 20 parallel `begin_dictation` calls on a wallet with 60 seconds bill exactly what the rules allow and refuse the rest. A replayed idempotency key never charges twice. Reversal restores exact buckets.
- **Complexity:** High.

### FND-07 · Free-minute budget and referrals
- **Files:** `supabase/migrations/<timestamp>_free_budget_referrals.sql` (new), `supabase/tests/budget.test.sql` (new).
- **Acceptance:** with the trial-and-referral cap nearly committed, the next `grant_trial` grants the 10-minute fallback; with both caps exhausted it grants nothing; month rollover resets. A referred user's second top-up does not reward again.
- **Complexity:** High.

### FND-08 · Telemetry, routes, prices, flags
- **Files:** `supabase/migrations/<timestamp>_events_routes_flags.sql` (new; tables above, seeded with the two routes and current provider prices), `supabase/tests/events.test.sql` (new; RLS denies all client access).
- **Acceptance:** no client role can read `dictation_events`, `model_routes`, or `provider_prices`.

### FND-09 · Server core modules
- **Files (all new under `web/svaram/lib/server/`):** `auth.ts` (local JWT verification with the cached JWKS, using Supabase's `getClaims` when the project uses asymmetric keys, otherwise `jose` against the JWKS URL; returns the user id only from the token), `errors.ts` (the envelope and code-to-status map, consumer-safe messages), `validate.ts` (request schemas with size limits and unknown-field rejection), `request.ts` (request ids and timing helpers), `log.ts` (structured JSON logs without text, audio, or headers), `db.ts` (service client creation, once per instance). `web/svaram/lib/shared/errors.ts` (codes shared with the UI).
- **Acceptance:** unit tests cover token rejection (expired, wrong issuer, missing), the envelope shape, and validation limits.

### FND-10 · Router, provider client, prompt registry
- **Files:** the five files in "Model router and prompt registry", plus unit tests for prompt assembly (user text stays inside delimited slots, dictionary present in every route) and for decision-line parsing.
- **Acceptance:** with the provider mocked, each mode resolves to the right route and prompt version; `maxOutputTokens` is always set; the key never appears in a URL.
- **Complexity:** High.

### FND-11 · Dictations endpoint
- **Files:** `web/svaram/app/api/v1/dictations/route.ts` (new), `web/svaram/app/api/v1/dictations/[id]/metrics/route.ts` (new), `web/svaram/lib/server/audio.ts` (new; sniffing and duration), `web/svaram/lib/server/billing.ts` (new; wrappers for the ledger functions), tests with fixture audio files of known length in each format.
- **Acceptance:** a 30-second fixture declared as 1 second bills 30 seconds and sets the fraud flag (SEC-04). A provider failure reverses the charge (SEC-05). Silence returns `NO_SPEECH_DETECTED` with no charge. Response time excluding the provider stays under 120 ms p95 on a warm instance.
- **Complexity:** High.

### FND-12 · Transforms endpoint
- **Files:** `web/svaram/app/api/v1/transforms/route.ts` (new), reusing the router and `charge_transform`.
- **Acceptance:** re-styling to Smart never leaks the decision line into the text (fixes the macOS re-style leak noted in doc 02).

### FND-13 · Me, wallet, entries, config
- **Files:** `web/svaram/app/api/v1/{health,config,me,wallet,wallet/entries}/route.ts` (new).
- **Acceptance:** `/health` responds without a database call; `/config` lists every mode and preset id that `lib/server/prompts/modes.ts` defines, with consumer labels only.

### FND-14 · Native sign-in
- **Files:** `web/svaram/app/(account)/connect/page.tsx` (new), `web/svaram/app/auth/android/route.ts` (new; App Link landing), `web/svaram/app/.well-known/assetlinks.json/route.ts` (new), `web/svaram/app/auth/callback/route.ts` (fix the open redirect, SEC-10: allow only relative paths on an allowlist), `docs/phase-development/01-foundation-hosted-api.md` (record final callback URLs).
- **Acceptance:** a scripted PKCE round trip from a test harness obtains tokens for a test Google account; a `next` parameter pointing off-site is ignored.

### FND-15 · Razorpay top-ups
- **Files:** `web/svaram/app/api/v1/topups/route.ts`, `web/svaram/app/api/v1/topups/[id]/route.ts`, `web/svaram/app/api/v1/webhooks/razorpay/route.ts`, `web/svaram/lib/server/razorpay.ts` (Orders API and signature verification), `web/svaram/app/(account)/account/topup/page.tsx`, `web/svaram/app/(account)/pay/return/page.tsx` (all new).
- **Acceptance (test mode):** replaying one webhook five times and sending duplicate events for one payment credits exactly once (SEC-07). A refund creates a negative entry. An unknown order id is recorded and ignored, never matched by email.
- **Complexity:** High.

### FND-16 · Account page
- **Files:** `web/svaram/app/(account)/account/page.tsx` and small components under `web/svaram/components/account/` (new).
- **Acceptance:** shows minutes and rupees that match `/api/v1/wallet`; renders in under 1 second on a warm instance; no vendor names.

### FND-17 · Retire old gateways and consolidate the key
- **Depends on:** macOS and Android shipping on `/api/v1` (MAC-05, AND-03) and the landing port (WEB-02).
- **Files:** delete `web/svaram/app/api/transcribe/`, delete `backend/`, delete `web/landing-page/`; update `docs/README.md` repo map, `docs/02-system-architecture.md` §2 and §15, and doc 04 (ARCH-01 fixed).
- **Founder actions:** `npx supabase@latest functions delete <name>` for the five functions; remove `GEMINI_API_KEY` from Supabase secrets; move the production domain to `svaram-web` and delete the `svaram` Vercel project; rotate the AI key once (new key only in `svaram-web`).
- **Acceptance:** a repo-wide search for the provider's host name finds it only in `web/svaram/lib/server/models/gemini.ts`. `vercel env ls` shows `GEMINI_API_KEY` in one project only.

### FND-18 · Web CI
- **Files:** `.github/workflows/web.yml` (new; install, typecheck, lint, unit tests, build for `web/svaram`), `.github/workflows/db.yml` (new; `supabase db lint` and `supabase test db` on a local stack).
- **Acceptance:** both workflows pass on the current branch.

### FND-19 · Billing and webhook test suite
- **Files:** `web/svaram/tests/` (new; integration tests against a local Supabase: concurrency, idempotency, webhook replay, duration fraud, budget caps), doc 04 (mark SEC-04, SEC-05, SEC-07 verified).
- **Acceptance:** every "Verify" step in SEC-04, SEC-05, and SEC-07 is automated and green.
