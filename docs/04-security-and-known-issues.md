# Security, Flaw Checks & Known Issues

> **Living document.** This file is the single register of known vulnerabilities, bugs, architectural
> bottlenecks, and documentation drift in Svaram. Every agent or developer who finds, fixes, or
> verifies an issue must update the relevant row in the same change. See [How to maintain this file](#how-to-maintain-this-file).

- **Last full audit:** 2026-11-02, against `main` with uncommitted working-tree changes plus the unmerged branch `origin/feat/macos-payg-wallet`.
- **Live CLI audit (same day):** project inventory through `npx supabase@latest` and `npx vercel@latest` (names and regions only; no secret values printed). Findings are recorded on SEC-06, SEC-07, ARCH-12, and SEC-23 onward. Schema names came from `supabase gen types typescript --project-id` and Edge Function source from `supabase functions download --use-api` into `/tmp` (outside the repo).
- **Audit scope:** `macOS/`, `Android/`, `backend/`, `web/admin-console/`, `web/landing-page/`, `Windows/`, `tests/`, `build_app.sh`, the branch's `backend/supabase/**`, `docs/`, plus the live Supabase project `svaram` (`bphgqkpyuebnqaoosszg`, `ap-south-1`) and Vercel projects `svaram-admin-console` (`bom1`) and `svaram` (`iad1`).
- **Still not in scope:** grant and policy *values* on the live database (the FND-01 checklist queries have not been run; SEC-01 to SEC-03 stay `Verify`), the Razorpay dashboard, and Google Cloud quotas. The implementation plan is in [`docs/phase-development/`](phase-development/README.md).

---

## Contents

1. [Severity and status definitions](#severity-and-status-definitions)
2. [Top priorities (fix before any paid launch)](#top-priorities-fix-before-any-paid-launch)
3. [Security issues (SEC)](#security-issues-sec)
4. [Functional bugs (BUG)](#functional-bugs-bug)
5. [Architectural bottlenecks (ARCH)](#architectural-bottlenecks-arch)
6. [Documentation drift (DOC)](#documentation-drift-doc)
7. [Live-environment verification checklist](#live-environment-verification-checklist)
8. [Agent and developer gotchas](#agent-and-developer-gotchas)
9. [Security baseline for all new code](#security-baseline-for-all-new-code)
10. [How to maintain this file](#how-to-maintain-this-file)

---

## Severity and status definitions

| Severity | Meaning |
|---|---|
| **Critical** | Direct financial loss, account takeover, or privilege escalation is possible by an unauthenticated or ordinary user. Blocks launch. |
| **High** | Revenue leakage, data loss, or serious privacy exposure under realistic conditions. Fix before paid beta. |
| **Medium** | Exploitable only with preconditions, or degrades reliability or user trust. Fix in the next milestone. |
| **Low** | Hygiene, polish, or defense-in-depth. |

| Status | Meaning |
|---|---|
| `Open` | Confirmed in code; not fixed. |
| `Verify` | Code strongly suggests the issue, but it depends on live configuration that is not in the repo. Run the check in the "Verify" column, then change the status to `Open` or `Not affected`. |
| `In progress` | A branch or PR exists. Put its link in the Notes. |
| `Fixed` | Merged, with the verification step recorded. Keep the row for at least one release. |
| `Not affected` | Verified as not exploitable. Record how. |

---

## Top priorities (fix before any paid launch)

These are ordered by blast radius. Items 1 to 4 can be checked in minutes on the live database (see the [checklist](#live-environment-verification-checklist)).

1. **SEC-01**: Wallet RPCs are `SECURITY DEFINER` with no `REVOKE`. Any signed-in user, or anyone holding the public anon key, may be able to mint credits or drain other wallets.
2. **SEC-02**: Users can update their own `profiles` row with no column restriction, while admin access is derived from `profiles.role`. This allows self-promotion to admin.
3. **SEC-03**: The admin RPCs take `p_admin_id` from the caller, and their SQL is not in the repo.
4. **SEC-06**: The server falls back silently to the anon key when `SUPABASE_SERVICE_ROLE_KEY` is missing.
5. **SEC-04 and SEC-05**: Billing trusts a client-reported duration and charges after inference while ignoring deduction errors. The result is free or under-billed usage.
6. **SEC-07**: The Razorpay webhook can double-credit and credits users by matching an unverified email.
7. **BUG-02**: Android insertion overwrites the user's entire text field.
8. **BUG-01**: Pressing Esc in any macOS app cancels in-flight processing and plays a sound.
9. **SEC-24**: The AI provider key exists in Vercel and in Supabase secrets.
10. **SEC-25**: Admin approve and adjust-quota accept unbounded amounts with no idempotency.

---

## Security issues (SEC)

### SEC-01 · Critical · `In progress`: Wallet RPCs callable by anon or authenticated users

- **Where:** Live Supabase database `bphgqkpyuebnqaoosszg`, baseline migration `supabase/migrations/20261021133706_svaram_payg_schema.sql`. Functions `deduct_wallet_usage(p_user_id, p_audio_seconds, p_session_id)`, `credit_wallet_topup(p_user_id, p_credits_to_add, p_payment_id, p_amount_inr, p_pack_name)`, and `deduct_transform_usage(...)`.
- **Confirmed live (2 Nov 2026):** `has_function_privilege('anon', p.oid, 'EXECUTE')` and `has_function_privilege('authenticated', ...)` are both `TRUE` on `credit_wallet_topup`, `deduct_wallet_usage`, `deduct_transform_usage`, `admin_approve_user`, `admin_reject_user`, `admin_adjust_quota`, and `handle_new_user`. All are `SECURITY DEFINER` with `search_path = NULL`. Anyone holding the public anon key can call these functions directly through PostgREST.
- **Problem:** All three are `SECURITY DEFINER`, so they run as the owner and bypass RLS. They take the target `p_user_id` as a parameter, and the migration never runs `REVOKE EXECUTE ... FROM PUBLIC, anon, authenticated`. In Postgres, functions are executable by `PUBLIC` by default, and Supabase exposes every function in the `public` schema at `POST /rest/v1/rpc/<name>`. Anyone with the anon key (which ships in every client and in this repo) could call `credit_wallet_topup` with any `p_user_id` and any amount, or call `deduct_wallet_usage` against someone else's wallet.
- **Fix:** Authored in `supabase/migrations/20261102000001_lockdown.sql` (FND-02) and verified by `supabase/tests/lockdown.test.sql`:
  ```sql
  revoke execute on function public.credit_wallet_topup(uuid, numeric, text, numeric, text) from public, anon, authenticated;
  revoke execute on function public.deduct_wallet_usage(uuid, integer, text)                from public, anon, authenticated;
  revoke execute on function public.deduct_transform_usage(uuid, text, integer, text)       from public, anon, authenticated;
  revoke execute on function public.handle_new_user()                                       from public, anon, authenticated;
  grant  execute on function public.credit_wallet_topup(uuid, numeric, text, numeric, text) to service_role;
  grant  execute on function public.deduct_wallet_usage(uuid, integer, text)                to service_role;
  grant  execute on function public.deduct_transform_usage(uuid, text, integer, text)       to service_role;
  grant  execute on function public.handle_new_user()                                       to service_role;
  alter default privileges in schema public revoke execute on functions from public, anon, authenticated;
  ```
  Functions hardened with `set search_path = ''` and fully-qualified identifiers. Pending production push by founder.
- **Verify:** Run the grant query in the [checklist](#live-environment-verification-checklist) or run `supabase/tests/lockdown.test.sql`. Then confirm that `curl -X POST "$SUPABASE_URL/rest/v1/rpc/credit_wallet_topup" -H "apikey: $ANON" -H "Content-Type: application/json" -d '{}'` returns a permission error and not a parameter error.

### SEC-02 · Critical · `In progress`: Self-service privilege escalation through `profiles`

- **Where:** Live Supabase database `bphgqkpyuebnqaoosszg`, baseline migration `supabase/migrations/20261021133706_svaram_payg_schema.sql` and `20261022000000_baseline.sql`.
- **Confirmed live (2 Nov 2026):** Policy `"Users can update own profile"` on `public.profiles` has `cmd = 'UPDATE'`, `roles = {public}`, `qual = (auth.uid() = id)`, `with_check = NULL`. Querying `information_schema.column_privileges` confirms `authenticated` has UPDATE privilege on all columns of `profiles` including `role`, `status`, and `approved_at`.
- **Problem:** Any signed-in user can execute `supabase.from('profiles').update({ role: 'owner', status: 'approved' }).eq('id', myId)` from browser console using anon key, escalating directly to admin.
- **Fix:** Authored in `supabase/migrations/20261102000001_lockdown.sql` (FND-02):
  1. Revoked `UPDATE` on `public.profiles` from `anon` and `authenticated`.
  2. Granted `UPDATE (full_name, avatar_url)` on `public.profiles` to `authenticated` only.
  3. Added `BEFORE UPDATE` trigger `protect_profile_fields_trigger` on `profiles` that raises an exception if `role`, `status`, `approved_at`, `id`, or `email` is modified by non-service_role callers.
  4. Restricted RLS policy to authenticated users with matching check.
  5. Revoked direct write access (`INSERT, UPDATE, DELETE, TRUNCATE`) on `wallets`, `transactions`, `admin_audit_logs`.
- **Verify:** Run `select * from pg_policies where schemaname = 'public' and tablename = 'profiles';` and check column privileges with `select grantee, privilege_type, column_name from information_schema.column_privileges where table_name = 'profiles';` or run `supabase/tests/lockdown.test.sql`.

### SEC-03 · Critical · `In progress`: Admin RPCs trust the caller-supplied `p_admin_id`

- **Where:** `web/admin-console/app/api/admin/{approve,reject,adjust-quota}/route.ts` call `admin_approve_user`, `admin_reject_user`, and `admin_adjust_quota`. Definitions captured in `supabase/migrations/20261022000000_baseline.sql`.
- **Confirmed live (2 Nov 2026):** Functions are `SECURITY DEFINER` with `search_path = NULL`, take `p_admin_id uuid` from caller with no caller verification against `auth.uid()`, and have `anon_exec = true` and `auth_exec = true`. Anyone with the anon key can approve themselves or grant unlimited quota directly via PostgREST RPC.
- **Problem:** The Next.js routes check admin status before calling, which is good. But if the functions are `SECURITY DEFINER`, executable by `anon` or `authenticated`, and trust `p_admin_id` instead of checking `auth.uid()`, anyone can call them directly through PostgREST and approve themselves or grant unlimited quota. The audit log would also record a forged admin id.
- **Fix:** Authored in `supabase/migrations/20261102000001_lockdown.sql` (FND-02):
  1. Revoked `EXECUTE` on `admin_approve_user`, `admin_reject_user`, `admin_adjust_quota` from `public`, `anon`, `authenticated`.
  2. Granted `EXECUTE` exclusively to `service_role`.
  3. Hardened functions with `SET search_path = ''` and fully-qualified table identifiers.
- **Verify:** Run `select proname, prosecdef, proacl from pg_proc where proname like 'admin_%';`, then run the grant query in the checklist or run `supabase/tests/lockdown.test.sql`.

### SEC-04 · High · `Fixed (FND-11 / 2026-11-02)`: Billing trusts the client-reported audio duration

- **Where:**
  - `backend/src/routes/transcribe.ts:70` (`audioSeconds = 5` default, used at `:97`)
  - `web/admin-console/app/api/transcribe/route.ts:63` and `:158`
  - Branch: `backend/supabase/functions/dictate/index.ts` (`audio_duration_seconds`)
- **Problem:** The client says how long the audio was. A modified client can send a 10-minute recording with `audioSeconds: 1` and pay for one second. If the field is omitted, the default of 5 seconds applies.
- **Fix:** In FND-11, implemented `web/svaram/lib/server/audio.ts` which computes duration directly from container headers without full decoding (RIFF byte rate for WAV, ADTS frames for AAC, and granule position for Ogg Opus). In `POST /api/v1/dictations`, server measures actual audio duration; if client estimate deviates by >10%, server bills server-measured duration and sets `fraud_flag = true` on `dictation_events`.
- **Verify:** Automated in `web/svaram/tests/dictations-fnd11.test.mjs`: a 30-second fixture declared as 1 second is billed for 30 seconds with `fraudFlag: true`.

### SEC-05 · High · `Fixed (FND-11 / 2026-11-02)`: Charge-after-inference with ignored deduction errors and a racy balance check

- **Where:** `backend/src/routes/transcribe.ts` checks the quota at about line 59, calls Gemini, then deducts at lines 94 to 98 and ignores the RPC `error`. `web/admin-console/app/api/transcribe/route.ts` does the same: check at line 52, deduct at line 155. On the branch, `functions/dictate/index.ts` deducts after inference and only logs failures.
- **Problem:**
  1. **Concurrency overdraft:** N parallel requests all pass the "balance > 0" check before any deduction lands.
  2. **Free usage:** If the deduction raises an error (for example, insufficient balance), the transcript has already been returned.
  3. **Minimum-charge gap:** On the branch, a balance between 0 and the 0.10 minimum is allowed through, but the deduction then fails.
  4. **No session idempotency:** The session id is `ses_${Date.now()}_${Math.random()}` (`transcribe.ts:93`), so a client retry is charged twice.
- **Fix:** In FND-11, implemented hold-before-inference via `begin_dictation` (`SELECT ... FOR UPDATE` row lock, balance verification with 60s grace, and usage hold). On inference failure or silence detection, `reverse_dictation` automatically restores held trial and paid balances and records `usage_reversal`. Retries with the same client UUID idempotency key replay safely without double-charging.
- **Verify:** Automated in `web/svaram/tests/dictations-fnd11.test.mjs` verifying exact trial and paid bucket restoration on provider reversal.

### SEC-06 · High · `Fixed (FND-03 / 2026-11-02)`: Silent fallback from the service-role key to the anon key

- **Where:** `web/svaram/lib/supabase/admin.ts` (formerly `web/admin-console/lib/supabase/admin.ts:5`).
- **Problem:** If the variable is missing, the "admin" client silently runs as `anon`. Most reads then fail under RLS and look like "profile not found", which is an outage that is hard to diagnose. Worse, anything that *does* work under anon means those RPCs are exposed to the public (see SEC-01 and SEC-03). The fallback also hides misconfiguration in CI.
- **Fix:** In FND-03, created `web/svaram/lib/server/env.ts` with Zod validation and `import 'server-only'`. `web/svaram/lib/supabase/admin.ts` now uses `getServerEnv().SUPABASE_SECRET_KEY` and refuses to start if missing. All hardcoded keys and URL fallbacks were deleted.
- **Verify:** Run `npm run build` in `web/svaram` with missing `SUPABASE_SECRET_KEY` to confirm it throws a clean error instead of falling back to anon.

### SEC-07 · High · `Fixed (FND-15 / 2026-11-02)`: Razorpay webhook can double-credit or credit the wrong user

- **Where:** live Edge Function `razorpay-webhook` (downloaded 2 Nov 2026; credits on both `payment.captured` and `payment_link.paid` and matches `razorpay.me` payments by email) and the branch `credit_wallet_topup`. The same defects exist in production today.
- **Problems:**
  1. The handler processes both `payment_link.paid` (where it uses the `plink_…` entity id) and `payment.captured` (where it uses `pay_…`). One payment fires both events with different reference ids, so the idempotency check does not catch it and the user is **credited twice**.
  2. The idempotency check in `credit_wallet_topup` is a `SELECT` that runs before the row lock, and `transactions.reference_id` has **no unique index**. Concurrent retries from Razorpay, which retries on timeouts, can both insert.
  3. The fallback reference id is `` `rzp_${Date.now()}` ``, which is never idempotent.
  4. `razorpay.me` payments are matched to users by the **payer-entered email** and by amount tiers. The payer can type anyone's email, and unmatched payments are silently lost.
  5. Refunds and disputes (`refund.processed`, `payment.dispute.*`) are not handled, so a refunded top-up keeps its credits.
- **Fix:** In FND-15, implemented server-side Razorpay Orders API (`web/svaram/lib/server/razorpay.ts`) bound to `topups` rows with unique `order_id` in notes. Replaced webhook with `POST /api/v1/webhooks/razorpay`, which verifies HMAC SHA-256 over raw request text before parsing JSON. Handled only `payment.captured` (calls `credit_topup` with `SELECT ... FOR UPDATE` and unique constraint on idempotency key) and `refund.processed` (calls `refund_topup`). Orphan payments lacking `order_id` are logged and ignored, never matched by email.
- **Verify:** Automated in `web/svaram/tests/topups-fnd15.test.mjs`: replaying webhook 5 times credits exactly once, refund creates proportional debit, and orphan payments lacking `order_id` are safely ignored.

### SEC-08 · High · `Fixed`: Prompt injection and cost abuse through client-controlled prompts

- **Where:** `backend/src/services/gemini.ts` and `web/admin-console/app/api/transcribe/route.ts` previously interpolated client fields directly without caps.
- **Problem:** In a hosted, prepaid model, Svaram pays for tokens. A client could send custom instructions to turn the endpoint into an unbounded general-purpose proxy.
- **Fix:** Implemented in FND-10 (`lib/server/prompts/build.ts` and `lib/server/models/gemini.ts`). Prompts are server-owned, versioned (`PROMPT_VERSION`), and client text is strictly confined to delimited data tags (`<USER_DATA>`, `<INPUT_SPEECH>`, `<DICTIONARY>`) with closing tag sanitization. `maxOutputTokens` is strictly computed from audio duration (~8 tokens/sec + 256, capped between 256 and 4,096).
- **Verify:** Automated unit test suite `web/svaram/tests/models-router.test.mjs` verifies delimiter injection defenses and output token boundaries.

### SEC-09 · Medium · `Fixed`: Gemini API key sent in the URL query string

- **Where:** `backend/src/services/gemini.ts:49` and `web/admin-console/app/api/transcribe/route.ts:97` previously passed `?key=${geminiApiKey}` in URL query parameters.
- **Problem:** URLs end up in proxy, CDN, and APM logs and in error traces.
- **Fix:** Implemented in FND-10 (`lib/server/models/gemini.ts`). The API key is sent strictly via the `x-goog-api-key` HTTP header, with zero key query parameters in the request URL.
- **Verify:** Verified in FND-10 test suite; endpoint URL construction never includes `key=` parameters.

### SEC-10 · Medium · `Fixed`: Open redirect in the OAuth callback

- **Where:** `web/svaram/app/auth/callback/route.ts`, where `new URL(next, requestUrl.origin)` previously trusted caller-supplied `next`.
- **Problem:** `next=//evil.example` or `next=https://evil.example` resolves to an external origin, so a phishing link can bounce users through real login.
- **Fix:** Fixed in FND-14 via `getSafeRedirectPath`. Only accepts paths matching `^/(?!/)` without backslashes (`\`) or protocol specifiers (`:`), falling back strictly to `/`. Proved in automated test suite.

### SEC-11 · Medium · `Fixed`: Hardcoded admin emails in source

- **Where:** `web/svaram/lib/auth.ts` (`PRIMARY_ADMIN_EMAILS` previously held hardcoded Gmail addresses).
- **Problem:** Admin access cannot be revoked without a deploy, personal emails are published in the source, and anyone who compromises one of those Google accounts has permanent admin access.
- **Fix:** Fixed in ADM-01: deleted `PRIMARY_ADMIN_EMAILS` from source; admin access is enforced via `ADMIN_EMAILS` environment variable and `profiles.role` database verification in `guard.ts`, returning 404 to unauthorized users.

### SEC-12 · Medium · `Open`: No rate limiting, wildcard CORS, and a 50 MB body limit

- **Where:** `backend/src/index.ts:13-21`.
- **Problem:** The API is meant to be called by native clients and the admin console, yet any origin can call it from a browser. There are no per-user or per-IP limits, so one user can saturate the Gemini quota for everyone. The 50 MB JSON body limit makes memory exhaustion easy.
- **Fix:** Use a CORS allowlist (admin console origin and landing page only). Native clients don't need CORS. Rate-limit per user (for example, 30 dictations per minute and 5 concurrent) and per IP for auth endpoints. Accept a multipart audio upload capped at 10 MB, matched to the maximum recording length. Put the gateway behind Cloud Armor or an equivalent.

### SEC-13 · Medium · `Open`: Internal errors and vendor details leaked to clients

- **Where:** `err.message` is returned from every API route (`backend/src/routes/transcribe.ts:110` and `web/admin-console/app/api/**/route.ts`). The macOS client surfaces raw Gemini error bodies, and Android shows `take(35)` of raw errors (`SvaramOverlayService.kt:331`).
- **Problem:** Stack and SQL details leak, and model and vendor names leak too, which contradicts the product goal of not exposing the model choice.
- **Fix:** Return the stable error envelope `{ error: { code, message, retryable, request_id } }` defined in the architecture doc. Log details server-side under `request_id`.

### SEC-14 · Medium · `Fixed (FND-03 / 2026-11-02)`: Outdated Next.js

- **Where:** `web/svaram/package.json` (formerly `web/admin-console/package.json`).
- **Problem:** Several Next.js security advisories have been fixed in later 14.2.x releases. The most notable is the `x-middleware-subrequest` middleware authorization bypass, CVE-2025-29927, fixed in 14.2.25.
- **Fix:** Upgraded `next` to `14.2.35` in `web/svaram/package.json`.

### SEC-15 · Medium · `Review (MAC-09 / 2026-11-02)`: macOS app is ad-hoc signed, not notarized, and over-entitled

- **Where:** `build_app.sh:50` (`codesign --sign -`) and `macOS/Svaram.entitlements` (`com.apple.security.cs.allow-jit` and `com.apple.security.automation.apple-events`, neither required). The README tells users to run `xattr -cr`.
- **Problem:** Users must bypass Gatekeeper, which you cannot ask paying customers to do. Ad-hoc signatures change on every build, so macOS **revokes Accessibility and Microphone grants after each update** (this is the root cause of many "paste stopped working" reports). Unneeded entitlements widen the attack surface.
- **Fix:** Trimmed `macOS/Svaram.entitlements` to strictly `com.apple.security.device.audio-input` (removed unneeded `allow-jit` and `apple-events`). Implemented `scripts/macos-release.sh` and `.github/workflows/macos.yml` for automated release packaging, Developer ID code signing with hardened runtime, notarization submission via `xcrun notarytool`, ticket stapling via `xcrun stapler`, and DMG artifact generation. **Founder action:** Configure Apple Developer Program membership credentials (`APPLE_SIGNING_IDENTITY` and `NOTARY_KEYCHAIN_PROFILE` / App Store Connect API Key, Q-03).

### SEC-16 · Medium · `Fixed (AND-10 / 2026-11-02)`: Android release signed with the debug key; no minification

- **Where:** `Android/app/build.gradle.kts` (the release `signingConfig` uses the debug keystore; `isMinifyEnabled = false`).
- **Problem:** Debug keystores are per machine and not protected, so losing or regenerating one means you can never ship an update to existing installs. Play rejects debug-signed bundles. Without R8, the app is larger and trivially decompiled.
- **Fix:** Fixed in AND-10: Configured R8 minification (`isMinifyEnabled = true`) and resource shrinking (`isShrinkResources = true`) with comprehensive keep rules for AIDL IPC, Room, OkHttp, data models, and Coroutines in `Android/app/proguard-rules.pro`. Configured release signing from local, uncommitted `keystore.properties` (template provided in `Android/keystore.properties.example`; `.gitignore` updated with keystore files). **Founder action:** generate the production upload keystore and place credentials into `Android/keystore.properties`.
- **Verify:** `./gradlew assembleRelease` successfully compiles release APK with R8 and resource shrinking (~3.0 MB).

### SEC-17 · Medium · `Fixed (AND-06 / 2026-11-02)`: Android accessibility service is over-privileged and a Play policy risk

- **Where:** `Android/app/src/main/res/xml/accessibility_service_config.xml`.
- **Problem:** The service previously requested key-event filtering (`flagRequestFilterKeyEvents`, `canRequestFilterKeyEvents`, a keylogging capability) and gestures (`canPerformGestures`) it didn't use. Declaring `isAccessibilityTool="true"` claimed the app was primarily for users with disabilities, triggering strict Google Play policy rejection risks.
- **Fix:** Fixed in AND-06: Configured minimal event types (`typeViewFocused|typeViewClicked|typeWindowStateChanged`), added `flagInputMethodEditor`, removed key-event filtering and gesture flags, set `isAccessibilityTool="false"`, and raised `notificationTimeout` to 100 ms.
- **Verify:** Verified via `Android/app/src/main/res/xml/accessibility_service_config.xml` and `./gradlew testDebugUnitTest`.

### SEC-18 · Medium · `Fixed (MAC-08, MAC-10, AND-06, WIN-09 / 2026-11-02)`: Privacy: on-screen context, clipboard, and encrypted history

- **Where:**
  - macOS: `AccessibilityBridge.swift`, `Stores/HistoryStore.swift`, `SvaramCore/HistoryEncryption.swift`.
  - Android: `accessibility/SvaramAccessibilityService.kt`, `data/PreferencesManager.kt`.
  - Windows: `Svaram.Platform/Storage/ProtectedFile.cs`, `Svaram.Core/Storage/HistoryStore.cs`.
- **Fix:** Resolved across macOS, Android, and Windows:
  - macOS local history encrypted with AES-256-GCM using Keychain-backed key (`HistoryEncryption.swift`, MAC-10). Plaintext legacy files seamlessly migrated to ciphertext on first launch.
  - Windows local history encrypted on disk via Windows DPAPI (`DataProtectionScope.CurrentUser`) in `ProtectedFile.cs` (WIN-09). Raw bytes on disk are unreadable ciphertext.
  - Automated retention purge runs on launch and hourly across all platforms (24 hours, 7 days, 30 days, or never).
  - Clipboard restore on by default across macOS (`TextInsertionService`, MAC-08), Android (AND-06), and Windows (`ClipboardTransaction.cs`, WIN-06) with Win+V history exclusion formats.
  - Context transmission strictly limited to target app bundle ID and app label; no on-screen text captured without user opt-in.
  - Server audio dropped immediately after inference; zero audio retention (FND-11).
- **Verify:** Verified via `SvaramCoreTests`, `Svaram.Platform.Tests`, `Svaram.Core.Tests` (DPAPI/AES roundtrip, non-plaintext ciphertext validation, retention purge tests) and Android unit tests.

### SEC-19 · Low · `Fixed (AND-01 / 2026-11-02)`: Android secure storage silently falls back to plaintext

- **Where:** `Android/app/src/main/java/com/deepakganapathi/svaram/data/PreferencesManager.kt:27-29`. On any exception, it previously used plain `SharedPreferences` for the API key.
- **Fix:** Resolved in AND-01: Removed silent fallback to `svaram_fallback_prefs`. Encrypted storage is initialized lazily off the main startup thread. Failed initialization logs and surfaces a `SecurityException`, refusing to persist secrets in plaintext.
- **Verify:** Run `./gradlew test` in `Android/`. Trigger secure storage without valid keys and verify it throws `SecurityException` rather than writing unencrypted.

### SEC-20 · Low · `Fixed (MAC-04 / 2026-11-02)`: Hosted client keeps only the short-lived JWT, and the backend URL can be overridden

- **Where:** `macOS/Sources/Svaram/Services/Auth/TokenStore.swift`, `AuthService.swift`, and `SvaramCore/ClientConfig.swift`.
- **Fix:** Implemented PKCE authentication through system browser to `/connect?platform=macos`. Refresh token is securely persisted in macOS Keychain (`kSecAttrAccessibleAfterFirstUnlock`). Access token is stored strictly in-memory (never written to disk or Keychain), refreshing before expiry. Production URLs and Supabase configurations are compiled into `SvaramConfig`. Overrides restricted to test builds.

### SEC-21 · Low · `Fixed (FND-03 / 2026-11-02)`: Public Supabase project identifiers hardcoded everywhere

- **Where:** `web/svaram/lib/supabase/*.ts` (formerly `web/admin-console/lib/supabase/*.ts`).
- **Fix:** Removed all hardcoded URLs and JWT fallbacks from `lib/supabase/{admin,client,server,middleware}.ts`. Configuration is now strictly centralized in `lib/server/env.ts` and standard environment variables.

### SEC-22 · Low · `Fixed (MAC-08 / 2026-11-02)`: UI-validation mode writes to real user data and developer paths

- **Where:** `macOS/Sources/Svaram/SvaramApp.swift:29-33` and `:61-65`.
- **Fix:** Compiled validation mode under `#if DEBUG`, accepts `--output <dir>` argument or defaults to an isolated `NSTemporaryDirectory()` folder. Uses an ephemeral in-memory `AppState`, ephemeral `UserDefaults` suite, and temporary storage URLs, completely isolating validation runs so real user data and Application Support are never overwritten. Ticket: MAC-08.
- **Verify:** Run `swift run Svaram --validate-ui`; verify logs output snapshots to `NSTemporaryDirectory()` without modifying `~/Library/Application Support/Svaram/`.

### SEC-23 · High · `Open`: Live Edge `dictate` bills from the client and ignores deduction errors

- **Where:** live Edge Function `dictate` (downloaded 2 Nov 2026 into `/tmp`, not in git). Two-pass pipeline (`gemini-3.5-transcribe`, then `gemini-3.5-flash-lite` with thinking minimal). The provider key is placed in the request URL. Duration is taken from the client. Deduction-RPC errors are ignored.
- **Problem:** Same class as SEC-04, SEC-05, and SEC-09, confirmed live. Anyone who can call the function with a valid JWT can under-report duration or get free usage when the wallet RPC fails. The key in the URL is written to provider and CDN logs.
- **Fix:** Retire the function in FND-17. Until then, do not point new clients at it. The replacement is `POST /api/v1/dictations` (FND-11): server-measured duration, charge-then-reverse, key in the header only.
- **Verify:** After FND-17, `npx supabase@latest functions list` shows none of `dictate`, `transform`, `wallet`, `create-topup-link`, or `razorpay-webhook`.

### SEC-24 · High · `Open`: The AI provider key exists in two hosted places

- **Where:** Vercel project `svaram-admin-console` (`GEMINI_API_KEY`, secret) and Supabase project secrets (same name, listed 2 Nov 2026; value not read).
- **Problem:** Two copies means two rotation surfaces and two places a leak can come from. The end goal is one key, only in the Vercel project that serves `web/svaram` (D-P2-02).
- **Fix:** FND-17: delete the five Edge Functions, remove the Supabase secret, keep the key only on `svaram-web`, then rotate once.
- **Verify:** `npx vercel@latest env ls` shows the key in one project; `npx supabase@latest secrets list` no longer lists it.

### SEC-25 · High · `Open`: Admin approve and adjust-quota accept unbounded amounts with no idempotency

- **Where:** `web/admin-console/app/api/admin/approve/route.ts` and `adjust-quota/route.ts`. The client modal caps 1–1,000 "requests"; the routes do not. No idempotency key. Double-clicking Approve or +Quota grants twice.
- **Problem:** A crafted POST, or a retried form, can grant an arbitrary quota or a negative one. Combined with SEC-06 (admin client running as anon) and SEC-01 (if the RPCs are publicly executable), this is a minting path.
- **Fix:** ADM-03: every mutation is a server action that calls `grant_trial` or `admin_adjust` (reason required, at most 12,000 seconds per call, idempotency key generated when the form renders). Delete the old routes.
- **Verify:** Replaying Approve five times grants the trial once; a request for 1,000,000 seconds is rejected.

### SEC-26 · Medium · `Open`: Admin console claims a cryptographically verifiable audit log

- **Where:** `web/admin-console/components/AdminDashboard.tsx` (~line 673) and `app/login/page.tsx` (~line 124).
- **Problem:** `admin_audit_logs` is an ordinary table. Nothing is signed or hash-chained. The claim is false and would mislead a reviewer or a user who asked for an audit.
- **Fix:** ADM-01: delete the wording. Keep an honest append-only log written inside the same transaction as the mutation (the SQL function does this, not TypeScript).
- **Verify:** a search of `web/svaram` for "cryptograph" returns nothing.

### SEC-27 · Medium · `Open`: Admin POST routes have no Origin or CSRF check

- **Where:** `web/admin-console/app/api/admin/*`. They parse `request.json()` with no content-type or Origin check and rely on Supabase's `SameSite=Lax` cookies.
- **Problem:** A cross-site request from a page the admin is viewing could approve a user or adjust a quota. Lax cookies stop most classic CSRF on POST from other sites, but not same-site siblings or browser extensions, and they do not bind the request to a fresh user intent.
- **Fix:** ADM-01: server actions check `Origin` against the site URL and carry an idempotency key from the rendered form.
- **Verify:** a cross-origin POST to an admin action is rejected.

### SEC-28 · Medium · `Open`: Live `dictate` and `/api/transcribe` interpolate client prompt fields

- **Where:** live Edge `dictate` and `web/admin-console/app/api/transcribe/route.ts` (~lines 84–95). Same class as SEC-08, confirmed on the live transcribe route.
- **Problem:** Hosted callers can inject a custom system instruction and unbounded dictionary terms. Svaram pays.
- **Fix:** FND-10 and FND-11: server-owned prompts; user strings only in delimited slots; `maxOutputTokens` sized to audio length.
- **Verify:** the red-team cases in FND-10's prompt-assembly tests.

---

## Functional bugs (BUG)

| ID | Sev | Status | Platform | Where | Problem | Fix |
|---|---|---|---|---|---|---|
| BUG-01 | High | Fixed (MAC-08 / 2026-11-02) | macOS | `Services/GlobalHotkeyService.swift:105-110`, `Services/AudioCaptureService.swift:111` | The global Esc `keyDown` monitor previously called `onCancelRecording` unconditionally, playing the "Pop" sound when idle. | Resolved in MAC-08: Only handles Esc while `isCurrentlyRecording?() == true`. `AudioCaptureService.cancelRecording()` only plays sound when actively recording. |
| BUG-02 | High | Fixed (AND-06 / 2026-11-02) | Android | `res/xml/accessibility_service_config.xml`, `accessibility/SvaramAccessibilityService.kt:103-117` | Tier 1 (`InputMethod.commitText`, API 33+) never activated because `flagInputMethodEditor` was missing. Tier 2 `ACTION_SET_TEXT` **replaced the whole field**, losing existing text. | Resolved in AND-06: Added `flagInputMethodEditor` for Tier 1 `commitText`. In Tier 2, `TextSpliceUtil` splices dictation at cursor position, sets text with `ACTION_SET_TEXT`, then restores cursor with `ACTION_SET_SELECTION`. Tier 3 clipboard paste restores prior clipboard after paste. |
| BUG-03 | Medium | Fixed (MAC-05, MAC-07 / 2026-11-02) | macOS | `Views/Pill/PillView.swift`, `Stores/SessionStore.swift` | The processing pill ignores its `message`. On success the pill goes straight to `.resting`, so the computed `displayStatus` ("Polished for Slack", "Pasted raw") is never shown, and users get no confirmation. | Resolved in MAC-05 & MAC-07: Displays `completed(label)` state for 1.2 s rendering `result.displayStatus` before dismissing, and shows live status messages during processing. |
| BUG-04 | Medium | Fixed (MAC-03, AND-09 / 2026-11-02) | macOS, Android | `Views/Components/MarkdownText.swift`, `Android/app/.../MarkdownText.kt` | `Text(record.displayedText)` previously took a runtime `String`, displaying raw `**` in History and Latest Dictation. | Resolved in MAC-03 (macOS) & AND-09 (Android): created `MarkdownText` component parsing inline markdown, eliminating literal asterisks in History and Latest Dictation (UX-02). |
| BUG-05 | Medium | Fixed (MAC-03 / 2026-11-02) | macOS | `Views/Components/FlowLayout.swift` | Horizontal chip `ScrollView`s previously clipped the last chip mid-word with no scroll affordance. | Resolved in MAC-03: created custom SwiftUI `FlowLayout` wrapping mode and filter chips across lines naturally. |
| BUG-06 | Medium | Fixed (MAC-08 / 2026-11-02) | macOS | `Stores/HistoryStore.swift`, `Stores/DictionaryStore.swift`, `Stores/WalletStore.swift` | First launch previously seeded developer dictations and fake usage events. Default dictionary contained model names. | Resolved in MAC-08: Removed all seeding from release builds (`#else` initializes empty arrays). Fixtures confined strictly to `#if DEBUG`. |
| BUG-07 | Medium | Fixed (MAC-05 / 2026-11-02) | macOS | `Stores/SessionStore.swift`, `Views/Pill/PillView.swift` | Recordings shorter than 1.2 s are silently discarded. Users who tap the key briefly think the app is broken. | Resolved in MAC-05: Threshold lowered to 0.6 s. Short taps show the pill hint "Hold on, keep talking" for 1.5 s before resting. |
| BUG-08 | Medium | Open | macOS | `Services/GeminiService.swift:~179` | The rewrite pass is wrapped in `try?`, so on any failure the raw transcript is pasted with no indication. | Propagate the error. Paste the raw transcript, but show "Pasted unformatted (formatting unavailable)" in the pill, and don't bill the rewrite. |
| BUG-09 | Medium | Fixed (MAC-05 / 2026-11-02) | macOS | `Services/API/SvaramAPIClient.swift`, `Stores/SessionStore.swift` | **Any** error from `generateContent` (including 400, 401, and 429) triggers a retry through the Interactions API. This doubles latency and cost and hides the real error. | Resolved in MAC-05: Cut over to hosted pipeline `/api/v1/dictations`. Errors present clear user-facing messages in the pill; manual Retry button reuses the exact same UUID idempotency key without double-charging. |
| BUG-10 | Medium | Fixed (MAC-05 / 2026-11-02) | All | Audio pipeline | 16 kHz PCM WAV is about 32 KB/s, or about 42.7 KB/s as base64 JSON. Vercel's 4.5 MB request limit caps the admin-console route at about **105 s** of audio, and Gemini's ~20 MB inline limit caps any route at about **7.8 min**. The macOS URLSession timeout is 45 s. No client enforces a maximum duration. The landing page promises "speak ten seconds or ten minutes". | Resolved in MAC-05: Encodes AAC ADTS at 24 kbps (0xFFF sync word, ~3 KB/s, 10.7x payload reduction). Uploads RFC 7578 multipart/form-data. |
| BUG-11 | Low | Fixed (MAC-08 / 2026-11-02) | macOS | `Services/TextInsertionService.swift`, `Stores/SettingsStore.swift` | The clipboard was not restored by default, and restore handled plain strings only, losing images and rich text. | Resolved in MAC-08: Created `TextInsertionService.swift` snapshotting every `NSPasteboardItem` type and restoring asynchronously after paste. Restore clipboard on by default. |
| BUG-12 | Low | Fixed (MAC-08 / 2026-11-02) | macOS | `Services/GlobalHotkeyService.swift:97` | The Fn/Globe trigger guard previously fired on keys that set the `.function` flag (arrows, F-keys). | Resolved in MAC-08: Strictly tracks Fn press and release through `flagsChanged` with keyCode 63 only. |
| BUG-13 | Low | Fixed (MAC-08 / 2026-11-02) | macOS | `App/AppDelegate.swift` | "Default Output Style" in the menu bar had no effect while Smart Contextual was on. | Resolved in MAC-08: `SvaramAppDelegate` implements `NSMenuDelegate`; disables style submenu with note "Auto (Smart)" while Smart is on, and shows checkmark on active mode otherwise. |
| BUG-14 | Low | Fixed (AND-07 / 2026-11-02) | Android | `overlay/SvaramOverlayService.kt:331` | Errors were previously truncated to 35 characters and showed raw API text. | Resolved in AND-07: Created `DictationSession` mapping `SvaramApiException` to consumer catalog copy titles and network errors to clear status without leaking stack traces or vendor names. |
| BUG-15 | Low | Fixed (AND-08 / 2026-11-02) | Android | `overlay/SvaramOverlayService.kt:132` | `START_STICKY` previously restarted microphone foreground service after process kill, crashing on Android 14+ background launch restrictions. `RECEIVE_BOOT_COMPLETED` was declared without receiver. | Resolved in AND-08: Returns `START_NOT_STICKY`, passes explicit `FOREGROUND_SERVICE_TYPE_MICROPHONE`, synchronizes tile listening state with `TileService.requestListeningState`, and removed unused `RECEIVE_BOOT_COMPLETED`. |
| BUG-16 | Low | Fixed (AND-01 / 2026-11-02) | Android | `data/PreferencesManager.kt`, `overlay/SvaramOverlayService.kt:103`, `SvaramApp.kt`, `di/AppContainer.kt` | **Corrected 2 Nov 2026.** Values from `EncryptedSharedPreferences` are current per process (they are not stale). The real costs were a second `PreferencesManager` in the overlay service plus a third Keystore init in `:accessibility`. | Resolved in AND-01: Created `AppContainer` providing singletons for `:main` process. `SvaramApp.onCreate()` checks `isMainProcess` and skips all container, Room, and Keystore init in `:accessibility`. `SvaramOverlayService` reuses `app.preferencesManager`. Encrypted storage initialized lazily off main thread. |
| BUG-17 | Low | Open | Web | `web/landing-page/index.html:335`, `:258` | The signup form posts to `/api/auth/register`, which exists in no backend. The footer links to GitHub source for a proprietary project. | Point CTAs to the download page and the in-app sign-up. Remove the source link. |
| BUG-18 | Low | Fixed (MAC-04 / 2026-11-02) | macOS | `Services/AppState.swift:~466` | Fetches FX rates from `open.er-api.com` or `frankfurter.app` on every launch, which is a third-party call that leaks the user's IP and is pointless in an INR-billed product. | Removed FX rate fetching, BYOK credentials card, and pricing estimator from macOS client. Native Account card connected to Svaram hosted wallet. |
| BUG-19 | Low | Fixed (AND-10 / 2026-11-02) | Android | `Android/README.md`, `build.gradle.kts` | The README previously claimed Android 8.0+ and v1.1.0, but `minSdk = 33` (Android 13) and `versionName = 1.0.0`/`versionCode = 1`. | Resolved in AND-10: Corrected `Android/README.md` to accurately document `minSdk = 33` (Android 13+) through Android 15 (API 35), `versionName = 1.0.0`, hosted prepaid wallet, and modern 8-mode architecture. |
| BUG-20 | Medium | Open | macOS | `Services/GeminiService.swift:474` | The transcription request never sends the system prompt (the model id contains "transcribe"), so the dictionary and app context never reach speech-to-text. Only the rewrite pass sees them. | Include the dictionary in the transcription step of two-pass, and in the single-pass prompt (FND-10). |
| BUG-21 | Medium | Open | macOS | `Services/AppState.swift` `selectOrGenerateVariant` | Re-styling a history card to Smart goes through `transformText`, not `parseDecisionAndText`, so a `[DECISION:]` line can leak into the stored and pasted text. | Route Smart re-style through the same parser, or (hosted) through `/api/v1/transforms`, which strips the line (FND-12). |
| BUG-22 | Medium | Fixed (AND-07 / 2026-11-02) | Android | `overlay/SvaramOverlayService.kt:269-342`, `SvaramPillOverlay.kt:221` | ✕ during processing previously only cancelled recorder; network job kept running and later overwrote pill. A second toggle started a concurrent session. | Resolved in AND-07: Single job handle in `DictationSession` cancelled on ✕. Double-toggle during processing ignored with gentle tick haptic. Failed audio retained 10s for Retry with identical idempotency key. |
| BUG-23 | Low | Fixed (AND-07 / 2026-11-02) | Android | `overlay/SvaramOverlayService.kt:314-321` | Pill previously displayed "Copied to Clipboard" when auto-paste was off or binder missing even if clipboard write was never performed. | Resolved in AND-07: `InsertionOutcome.COPIED` is emitted strictly after successful `ClipboardManager` write; displays "Could not insert" if copy fails. |
| BUG-24 | Medium | Fixed (AND-02 / 2026-11-02) | Android | `audio/AudioCaptureService.kt:101` | The read loop was previously cancelled without join, dropping the last 40–120 ms of audio (often the last word). | Resolved in AND-02: `stopRecording()` calls `recordJob?.cancelAndJoin()` before releasing AudioRecord, preserving trailing buffers. |
| BUG-25 | Low | Fixed (AND-03 / 2026-11-02) | Android | `ui/screens/HowItWorksScreen.kt:87-91` | Advertised a Volume-key / accessibility-button trigger that no code handled. | Resolved in AND-03: Removed obsolete copy from `HowItWorksScreen.kt`. |
| BUG-26 | Low | Fixed (AND-03 / 2026-11-02) | Android | `api/GeminiService.kt:42` | The model filter `contains("gemini")` admitted embedding, TTS, and image models. | Resolved in AND-03: Removed BYOK model picker; server owns model routing; deleted `GeminiService.kt`. |
| BUG-27 | Low | Fixed (MAC-07 / 2026-11-02) | macOS | `Views/Pill/StatusPillWindow.swift` | Fade-in is written as 150 ms but skips `animator()`, so the pill pops in. | Resolved in MAC-07: Uses `NSAnimationContext.runAnimationGroup` animating `alphaValue` through `animator()`. |
| BUG-28 | Low | Fixed (DSN-01 / 2026-11-02) | Build | `.gitignore:4` | The pattern `*.app/` intended for macOS application bundles erroneously matched Windows WinUI project directories named `Windows/src/Svaram.App/`. | Add negative pattern `!Windows/**/*.App/` to `.gitignore`. | Verified by checking `git status` shows `Windows/src/Svaram.App/Theme/SvaramTokens.xaml` tracked. |

---

## Architectural bottlenecks (ARCH)

| ID | Sev | Status | Problem | Direction |
|---|---|---|---|---|
| ARCH-01 | High | Fixed (FND-17 / 2026-11-02) | **Three divergent gateways consolidated:** Express `backend/`, legacy `/api/transcribe`, and old landing page retired and removed. All traffic, ledger mutations, and model routing live strictly on `/api/v1` in `web/svaram` on Vercel `bom1`. | Consolidate on `/api/v1` in one Next.js app (ADR-008, FND-11, FND-17). Supersedes Cloud Run and Edge Functions. |
| ARCH-02 | High | Open | Clients on `main` are **BYOK only**. The hosted wallet client exists only on the unmerged branch, under **`macos/`** (lowercase). `main` uses **`macOS/`**. On default case-insensitive APFS, merging the branch silently mixes the two trees. | Re-implement the branch's `SvaramBackendService` on top of `main` under `macOS/`, or rename on the branch with `git mv` in two steps (`macos` → `macos_tmp` → `macOS`) before merging. |
| ARCH-03 | High | Fixed (FND-01 / 2026-11-02) | The database schema is not version-controlled on `main`. Production has columns, RPCs, and tables (`profiles.status`, `profiles.role`, `admin_*` RPCs, `admin_audit_logs`) that no migration defines. The branch migration conflicts with them (no role or status). | Linked project `bphgqkpyuebnqaoosszg`, initialized `supabase/config.toml`, added remote migration `20261021133706_svaram_payg_schema.sql` and baseline diff `20261022000000_baseline.sql`. Schema is now fully version-controlled in `supabase/migrations/`. |
| ARCH-04 | High | Open | Prompts and model IDs are duplicated and inconsistent: Swift (`gemini-3.5-transcribe` and `gemini-3.5-flash-lite`), Kotlin (`gemini-3.8-flash`, user-selectable), and TypeScript (`gemini-2.5-flash`). Switching models requires releasing three clients. | Server-side model router plus versioned prompt registry; clients never name a model. See architecture doc §7. |
| ARCH-05 | Medium | Open | The trial is defined as **10 requests** (plus 20 transforms) in the live DB and as **"10 free minutes"** on the landing page. A "request" has unbounded length. The product decision is now **60 minutes** (3,600 s; 20 minutes on the two-pass route), granted at approval (D-P2-03). | Track the trial as `trial_seconds` in the ledger (FND-06). |
| ARCH-06 | Medium | Open | Credits are `NUMERIC(12,2)` with a 0.10-credit (6 s) minimum per dictation. A 1-second "yes" is billed at 6×. Rounding is per call. | Store and bill **integer seconds**, with a minimum billable unit of 1 s, and round once at settlement. Store money in **integer paise**. |
| ARCH-07 | Medium | macOS Fixed (MAC-02, MAC-03 / 2026-11-02) | God objects: `AppState.swift` (1,149 lines), `HubWindowView.swift` (2,259 lines), Android `SettingsScreen.kt` (~570 lines). | Resolved macOS god objects in MAC-02 and MAC-03: `AppState` split into focused stores (`SettingsStore`, `HistoryStore`, `DictionaryStore`, `WalletStore`, `SessionStore`, and `AppEnvironment` root). `HubWindowView` split into modular views (`HubSidebar`, `HubRootView`, `RecordTab`, `HistoryTab`, `DictionaryTab`, `SettingsTab`, `HelpTab`), every file strictly < 400 lines. Android `SettingsScreen` split scheduled for AND workstream. |
| ARCH-08 | Medium | Fixed | Tests don't test production code: `macOS/Tests/SvaramTests/main.swift` previously re-implemented copies of the logic. | Resolved in MAC-01. Created pure `SvaramCore` library target in `Package.swift`, made `Svaram` depend on it, deleted dummy `SvaramTests/main.swift`, and implemented real `SvaramCoreTests` using native Swift Testing exercising production history retention, WPM calculation, and config decoding. |
| ARCH-09 | Medium | Open | No observability: no request ids, structured logs, latency histograms, or per-model cost accounting. Cost is *estimated on the client* from constants in `Models/AppModels.swift` (`GeminiPricingEstimator`). | Record `usageMetadata` (input, audio, and output tokens) per call and compute cost from a server price table. Use OpenTelemetry traces and a dashboard with p50/p95 latency by route and model. |
| ARCH-10 | Medium | Open | Android lacks Smart Contextual and Direct modes. It uses a single-pass `[ORIGINAL_TRANSCRIPT]`/`[STRUCTURED_OUTPUT]` split and exposes a model picker. | Converge on the shared `/v1/dictations` contract so modes are server-defined. |
| ARCH-11 | Low | Open | The Windows client was removed (commit `c5a54ed`), but `Windows/README.md` describes it as if it exists. The deleted code was WPF on .NET 8 (not WinUI), with three compile errors. | Rebuild per [phase-development/05](phase-development/05-windows-rebuild.md) (ADR-009). |
| ARCH-12 | Low | Open | **Regions confirmed 2 Nov 2026:** Supabase `ap-south-1`, admin Vercel `bom1`, landing Vercel `iad1` (US). Provider calls from Edge and from `/api/transcribe` go to the global AI Studio endpoint, not a Mumbai regional one. | Serve `/api/v1` from Vercel `bom1` (FND-03). Measure RTT from Indian ISPs after cut-over. Pin the provider to a Mumbai endpoint if one is offered. |
| ARCH-13 | Medium | Fixed (MAC-05 / 2026-11-02) | macOS captures accessibility context on the main thread **before** the microphone starts, then writes history and usage **before** inserting text. Both add latency the user feels. | Resolved in MAC-05: Accessibility context captured asynchronously off main thread with 150 ms strict timeout (`ContextCaptureService`); text inserted immediately on the critical path before history and analytics write. |
| ARCH-14 | High | Open | The AI provider key is stored in two hosted projects (SEC-24) and the admin console also holds a copy used by `/api/transcribe`. | One key, in `svaram-web` only (FND-17). |

---

## Documentation drift (DOC)

| ID | Doc | Claim | Reality |
|---|---|---|---|
| DOC-01 | `docs/phase-two-handoff.md` | Capture uses AVAudioEngine. Pill holds a 2.2 s decision tag. "21 test suites". Paths are `macos/`. | Capture uses `AVAudioRecorder`. The pill dismisses immediately (BUG-03). Tests are copies (ARCH-08). Paths are `macOS/`. |
| DOC-02 | `docs/smart-contextual-polishing.md` | "₹100 lasts 3-4 months". Latency figures. | These were BYOK estimates and are not measured. Pricing now lives in the PRD. |
| DOC-03 | `README.md` | BYOK positioning. Option+Space and Control+Space hotkeys. Android 8.0+. | The hosted wallet is the direction. Only Right Option, Left Option, and Fn are implemented (`HotkeyOption`). `minSdk` is 33. |
| DOC-04 | `backend/README.md` and landing page | "Powered by Gemini 3.8 Flash". | `backend/` and the admin console call `gemini-2.5-flash`; macOS calls `gemini-3.5-*`. Model names should not be marketed at all (product decision). |
| DOC-05 | `Windows/README.md` | Describes a working WinUI 3 client. | No code exists. |
| DOC-06 | `docs/architecture-macos.md` | Reverse-engineering notes on a competitor's internals. | Keep these as research notes only. Do not copy competitor branding, assets, or proprietary code (see UX-01 about the Google "Eloquent" palette clone). |
| DOC-07 | `macOS/ui/README.md` | Fixed (MAC-03 / 2026-11-02) | Rewritten in MAC-03 to accurately document Svaram tokens, 8 modes, press-to-toggle hotkeys (Right/Left Option, Fn), and the 260×64 pill. | Previously described stale ⌥ Space hotkeys, legacy modes, and a 360×48 pill. |
| DOC-08 | `docs/02-system-architecture.md` §2.4 | Described the macOS app as a `MenuBarExtra` shell. | **Corrected 2 Nov 2026:** `NSApplicationDelegate` with an `NSStatusItem` and an `NSWindow` (`SvaramApp.swift`). |
| DOC-09 | `docs/01` §5.1 and `docs/02` §6 (before 2 Nov 2026) | 10-minute (600 s) trial; paid-balance expiry still open (D-05); no referrals or free-minute caps. | Updated 2 Nov 2026 to the council verdict (60-minute trial, no paid expiry, referrals, caps, price promise). Phase plan is the source of truth where they still disagree. |

---

## Live-environment verification checklist

Run these against **production** (or a fresh `supabase db pull` of it), paste the results into the PR that updates this file, then change each `Verify` status.

```sql
-- 1. Which public functions can anon/authenticated execute? (SEC-01, SEC-03)
select p.proname,
       pg_get_function_identity_arguments(p.oid) as args,
       p.prosecdef as security_definer,
       has_function_privilege('anon',          p.oid, 'EXECUTE') as anon_exec,
       has_function_privilege('authenticated', p.oid, 'EXECUTE') as auth_exec
from pg_proc p join pg_namespace n on n.oid = p.pronamespace
where n.nspname = 'public'
order by security_definer desc, p.proname;
-- Expected after fix: every wallet/admin function -> anon_exec = false AND auth_exec = false.

-- 2. Policies on sensitive tables (SEC-02)
select tablename, policyname, cmd, roles, qual, with_check
from pg_policies where schemaname = 'public'
  and tablename in ('profiles','wallets','transactions','admin_audit_logs');

-- 3. Column-level UPDATE privileges on profiles (SEC-02)
select grantee, column_name, privilege_type
from information_schema.column_privileges
where table_schema = 'public' and table_name = 'profiles' and privilege_type = 'UPDATE';

-- 4. RLS enabled everywhere it should be
select relname, relrowsecurity, relforcerowsecurity
from pg_class where relnamespace = 'public'::regnamespace and relkind = 'r';

-- 5. Idempotency guarantees (SEC-07)
select indexname, indexdef from pg_indexes
where schemaname = 'public' and tablename = 'transactions';
```

Outside the database (checked 2 Nov 2026 unless marked still open):

- [x] `npx vercel@latest env ls` on `svaram-admin-console` (names only): **no service-role key** (SEC-06 confirmed `Open`).
- [x] Supabase project `svaram` is `ap-south-1`; admin Vercel is `bom1`; landing Vercel is `iad1` (ARCH-12 now `Open`).
- [x] Edge Functions `dictate`, `transform`, `wallet`, `create-topup-link`, `razorpay-webhook` are live (ARCH-01, SEC-23).
- [x] Supabase secrets list includes `GEMINI_API_KEY` and `RAZORPAY_WEBHOOK_SECRET` (names only; SEC-24).
- [x] The five checklist SQL queries above (SEC-01, SEC-02, SEC-03). Ran against live database `bphgqkpyuebnqaoosszg` on 2026-11-02 (FND-01): SEC-01, SEC-02, SEC-03 confirmed `Open`.
- [ ] The Razorpay dashboard lists the webhook events that are enabled, and only `payment.captured`, `order.paid`, and the refund events should be on (SEC-07, Q-05).
- [ ] The Supabase Auth settings show the allowed redirect URLs (exact matches only), email confirmation on, and auth rate limits configured.
- [ ] Google Cloud quotas are set: per-minute request limits and a budget alert on the provider project.
- [ ] Rotate the AI key after FND-17 so it exists in one place. Never commit `.env.local` or `.vercel/`.

---

## Agent and developer gotchas

Read these before your first change. Each one has cost real time.

1. **Path casing.** `main` uses `macOS/` and `Android/`. The branch `feat/macos-payg-wallet` uses `macos/`. macOS file systems are case-insensitive by default, so `git` can show a clean tree while the paths are mixed. Always use `macOS/` on `main`.
2. **`build_app.sh` is not a pure build.** It kills the running Svaram, ad-hoc signs, **installs into `/Applications`**, and launches the app. To check compilation only, run `swift build` from the **repo root** (`Package.swift` lives there and points at `macOS/Sources/Svaram`). Outside the agent sandbox, because `sandbox-exec` blocks SwiftPM's own sandbox.
3. **Every rebuild resets macOS permissions.** Ad-hoc signatures change, so TCC drops the Accessibility and Microphone grants. If paste "suddenly" stops working after a build, re-grant Accessibility before debugging code. `AccessibilityBridge` calls `tccutil reset` in some paths, so read it before touching permissions.
4. **`--validate-ui` mutates real state.** It writes fake usage and settings into the real `~/Library/Application Support/Svaram/` and PNGs into hardcoded developer paths (SEC-22). Back up that folder or fix SEC-22 first.
5. **Tests do not exercise production code** (ARCH-08). A green `SvaramUnitTests` run proves nothing about `AppState` or `GeminiService`.
6. **The database schema is not in git** (ARCH-03). Never write SQL against what you *think* production looks like. Pull it first.
7. **There are three gateways** (ARCH-01). Before changing request or response fields, check `backend/src/routes/transcribe.ts`, `web/admin-console/app/api/transcribe/route.ts`, and the branch Edge Functions.
8. **Model IDs in code are not the product's model.** The product spec says "Gemini 3.8 Flash", but the code uses three other IDs (ARCH-04). Don't "fix" one in isolation; route through the model registry when it exists.
9. **Never print or commit secrets.** `web/admin-console/.env.local` and `.vercel/` contain live keys and are gitignored. Keep them that way. Redact values when quoting environment files.
10. **Older docs are partly stale** (DOC-01 to DOC-06). Trust order: code > this file > `docs/01`-`03` > older docs.
11. **Uncommitted work.** The maintainer often has large uncommitted changes in `macOS/Sources/**` and `macOS/ui/*.png`. Never run `git checkout -- .`, `git stash`, or `git clean` without asking.
12. **Don't run blocking loops in the terminal** (polling `log stream`, `while true`). Use bounded commands or background them with a timeout.
13. **CLIs are not installed globally.** Use `npx -y supabase@latest` and `npx -y vercel@latest`. Auth tokens already exist on this machine (Keychain "Supabase CLI" and `~/.local/share/com.vercel.cli/auth.json`). Never print, log, or commit their contents. First runs can take several minutes while npm fetches the package.
14. **Phase 2 tickets live in [`docs/phase-development/`](phase-development/README.md).** Read the [agent operating guide](phase-development/00-agent-operating-guide.md) before implementing any of them. Next free IDs after this audit: `SEC-29`, `BUG-29`, `ARCH-15`, `DOC-10`.

---

## Security baseline for all new code

New server code must satisfy all of these. Reviewers should reject PRs that don't.

- **AuthN:** Every `/v1` route except webhooks and health requires a Supabase JWT. Verify it server-side (`auth.getUser` or JWKS) and derive `user_id` **only** from the token.
- **AuthZ:** Admin capabilities come from `user_roles`, never from a user-writable row or a request parameter.
- **Money:** All balance mutations go through `SECURITY DEFINER` functions that are executable only by `service_role`, use `set search_path = ''`, lock the row, and enforce a unique idempotency key. Never `UPDATE wallets` from application code.
- **Inputs:** Validate with a schema (Zod or Valibot) using explicit size limits. Reject unknown fields.
- **Prompts:** Prompts live server-side. User strings go only into delimited slots and are length-capped. Every model call sets `maxOutputTokens`.
- **Secrets:** Read from the environment or a secret manager, and fail fast if missing. Never put a secret in a URL. Never log headers or bodies.
- **Errors:** Return the stable envelope with a `request_id`. Never return `err.message` or upstream bodies.
- **Logging:** Structured JSON. No transcripts, audio, or context text in logs (log lengths and hashes instead).
- **Dependencies:** Pin versions and keep Renovate or Dependabot on. Run `npm audit`/`bun audit` and Gradle dependency checks in CI.

---

## How to maintain this file

- **Adding an issue:** Take the next free ID in its section (`SEC-29`, `BUG-29`, `ARCH-15`, `DOC-10`). Never reuse or renumber IDs; other docs and commits reference them. Include **Where** (path:line), **Problem**, **Fix**, and **Verify**.
- **Fixing an issue:** Set the status to `Fixed (vX.Y / PR link / date)` and describe how it was verified. Delete fixed rows only after they have been fixed for one full release.
- **Referencing issues:** Mention IDs in commit messages (`fix(billing): server-side duration (SEC-04)`) so `git log --grep SEC-04` finds the history.
- **Re-auditing:** When you finish a full audit, update the "Last full audit" line at the top.
