# Svaram Assessment: November 2026

> **Point-in-time snapshot** (2026-11-02). It records what was found and why the recommendations in the other
> docs exist. Do not keep it up to date. Track live issues in [04-security-and-known-issues.md](04-security-and-known-issues.md),
> and start a new dated assessment file for the next full review.

**Scope:** `main` (including uncommitted working-tree changes) and the unmerged branch `origin/feat/macos-payg-wallet`. Components: macOS, Android, `backend/`, `web/admin-console/`, `web/landing-page/`, `Windows/`, tests, build scripts, and docs. The live Supabase, Vercel, and Razorpay configuration was **not** accessible, so findings that depend on it are marked "verify".

---

## 1. Executive summary

- **The product core is strong.** Hold-to-talk dictation, a non-activating floating pill, accessibility-based insertion with fallbacks, and smart per-app formatting are the hard parts of a Wispr Flow-class tool, and they work on macOS today. The working tree compiles (`swift build`).
- **The hosted business is not yet safe to launch.** The billing backend is split across three gateways. It trusts client-reported durations and charges after inference. The wallet functions appear callable by any user. The payment webhook can double-credit. The four most serious issues can be checked and contained on the production database in under an hour (SEC-01, 02, 03, 06).
- **The prepaid wallet model is viable for India, with conditions:** price per minute at least 1.7× the measured cost, payment friction no more than 3 taps over UPI, contained trial abuse, and a decided Android billing route. ₹1/min list pricing with ₹10 entry packs works on paper at today's *estimated* cost of about ₹0.49/min. This must be measured.
- **Model abstraction does not exist yet.** Five different model IDs are hardcoded across clients and servers, and prompts live in the clients. A server-side router with versioned prompts is the prerequisite for "switch models without users noticing", and it also makes Windows cheap.
- **The UI is clean but not yet Svaram's.** The apps clone Google's "Eloquent" visual identity. Settings exposes model names, API keys, and FX rates. The pill shows no text. History shows raw Markdown. All of this is fixable in one focused pass.

## 2. Business model viability

**Verdict: viable with conditions.**

### Why it can work

- Small prepaid UPI payments (₹10-₹100) are normal behavior in India (mobile and DTH recharges). Pay-as-you-go removes the subscription objection for light and medium users.
- Minutes are an intuitive unit. Everyone understands "talk-time".
- A closed-system balance (usable only for Svaram, with no withdrawal or transfer) avoids RBI prepaid-instrument authorization (PRD §7). The legal setup stays light.
- A 10-minute trial costs at most about ₹4.90 per sign-up at the estimated cost, which is cheap acquisition for a product people try in a few minutes.

### What can break it

| Risk | Why it matters | Mitigation |
|---|---|---|
| Free alternatives | macOS Dictation and Gboard voice typing are free and decent at raw transcription, including Hinglish on Gboard. | Sell the *formatting*: per-app tone, prompt structuring, vocabulary, and reliability into any field. Keep a "Verbatim" mode but don't lead with it. |
| Margin sensitivity | Margin swings with model price, the share of two-pass routing, and output length. | Measure cost per route from `usageMetadata`. Price rule R-1 (≥ 1.7× cost). Cap output tokens (SEC-08). Route Verbatim to cheaper pipelines. |
| Google Play billing | If Android ships on Play, digital top-ups may have to use Play Billing (its fee is far above Razorpay's). At ₹0.83/min and a 15% fee, margin falls to about 18%. | Decision D-03: price Android packs separately, or use India's alternative or user-choice billing where permitted. Beta outside Play billing. |
| Heavy-user ceiling | At 60 min/day, prepaid spend exceeds a typical subscription, and the most engaged users churn. | Monthly fair-use pass in Phase 2 (PRD R-4). |
| Trial abuse | Every new account costs money. | Google-only sign-in, device limits, velocity rules, and OTP on risk signals (PRD §5.3). |
| GST on advances | GST is generally due when the top-up is received, before usage. Unused balance still bears tax. | Factor this into cash planning. Confirm with a CA. |
| Payment support load | ₹10 top-ups multiply transactions and "paid but not credited" tickets. | Webhook-only crediting, fast polling UI, automatic reconciliation, ₹100 pre-selected. |

### Unit economics at a glance

The estimated cost is about ₹0.49/min, derived from the repo's own estimator constants rather than measured. At a GST-inclusive ₹1.00/min with a Razorpay fee of about 2.36%, net revenue is about ₹0.83/min, for a **41% gross margin**. The largest proposed pack (₹0.83/min effective) gives about **29%**. The full table and rules are in [PRD §6.3](01-product-requirements.md#63-unit-economics-framework).

## 3. Scorecard

Scores run from 1 (blocking problems) to 5 (production-grade).

| Area | Score | Notes |
|---|---|---|
| Product core (dictation UX) | 4 | Hotkey, pill, insertion fallbacks, smart formatting. Parity gap on Android. |
| macOS code structure | 2.5 | Works, but `AppState` (1,149 lines) and `HubWindowView` (2,259 lines) are god objects, and failure handling is silent (`try?`, retry-on-any-error). |
| Android code structure | 2.5 | Good dual-process and AIDL design. The insertion bug overwrites user text. Policy risks in the accessibility config. Debug-signed release. |
| Backend and billing | 1.5 | Three divergent gateways, client-trusted billing, non-atomic charging, schema not in git. |
| Security posture | 1 (verify) | Possible privilege escalation and credit minting through RPCs and RLS. Open redirect. Key in URL. |
| Model abstraction | 1 | Model IDs and prompts hardcoded in clients. No router, no evaluation, no cost accounting. |
| Testing and CI | 1 | Tests re-implement logic instead of importing it. No CI. |
| UI visual design | 3 | Clean layout, but borrowed identity, exposed internals, and missing states. |
| Accessibility | 1.5 | No accessibility labels on macOS. Hold-only interaction. |
| Release and distribution | 1.5 | Ad-hoc signed macOS (permissions reset on update), debug-signed Android, no updater. |
| Documentation | 2 → 4 | Older docs were partly stale. This `docs/` set is the replacement. |

## 4. Cross-platform assessment

| Platform | State | Key gaps | Effort to hosted beta (relative) |
|---|---|---|---|
| **macOS** | Most mature. BYOK on `main`; a hosted client exists on the branch under the conflicting `macos/` path. | Auth with refresh tokens, wallet UI, pill states, notarization and Sparkle, splitting `AppState` | Medium |
| **Android** | Solid architecture (`:accessibility` process, AIDL, IME on API 33+). | BUG-02 overwrite, missing `flagInputMethodEditor`, Play policy (SEC-17), release signing, parity with Smart modes, billing decision D-03 | Medium-High |
| **Windows** | Not started (README only). | Everything, but it is mostly OS integration: low-level keyboard hook, UI Automation, SendInput, a no-activate overlay, MSIX signing | Medium, **after** `/v1` and server-side prompts exist |
| **Web** | Landing page and admin console. | Broken sign-up CTA, model marketing, admin sign-out, outdated Next.js | Low |

**Recommendation:** stay native per platform (ADR-007). The shared surface between clients is thin (API DTOs and the dictation state machine), and the OS integration is the bulk of each client, so a cross-platform UI framework would add risk without saving much. Share the **contract** (OpenAPI) and the **behavior spec** (state machine, pill states, copy), not code.

## 5. Model abstraction assessment

| Today | Target |
|---|---|
| macOS: `gemini-3.5-transcribe`, then `gemini-3.5-flash-lite` (two passes); Android: `gemini-3.8-flash` (user-selectable); servers: `gemini-2.5-flash` | One server-side registry of routes → pipelines → targets with fallbacks (Architecture §7) |
| Prompts in Swift, Kotlin, and TypeScript, all different | Versioned server prompts with typed, length-capped slots |
| Free-text output markers (`[DECISION: tag]`, `[ORIGINAL_TRANSCRIPT]`) | A JSON schema-constrained output, validated |
| Retry on any error through a second API (doubles cost) | Error classification, circuit breakers, ordered fallbacks, optional hedging |
| Cost estimated on the client from constants | Cost measured from `usageMetadata` per call |
| No evaluation | A golden set with Indian English and Hinglish clips; WER, latency, and cost gates |

For Gemini 3.8 Flash specifically, test a **single-pass** route (audio plus instructions to structured output) against today's two-pass flow. One round trip should cut latency noticeably. Keep two-pass available for routes where a specialist transcription model wins on accuracy.

## 6. Code and UX audit highlights

The full lists, with file and line references, are in [04-security-and-known-issues.md](04-security-and-known-issues.md) and [03-ui-ux-design-system.md §12](03-ui-ux-design-system.md#12-prioritized-improvement-backlog).

- **Silent failures:**
  - Rewrite errors swallowed by `try?` (BUG-08).
  - Recordings shorter than 1.2 s dropped silently (BUG-07).
  - Android secure storage falling back to plaintext (SEC-19).
  - The server falling back to the anon key (SEC-06).
- **Data loss:** Android `ACTION_SET_TEXT` replaces the whole field (BUG-02). The clipboard is not restored (BUG-11).
- **Global side effects:** Esc anywhere cancels processing and plays a sound (BUG-01). `--validate-ui` writes to real data and absolute developer paths (SEC-22). `build_app.sh` installs into `/Applications`.
- **Shipping hygiene:** seeded personal dictations and fake spend on first launch (BUG-06). FX lookups to third parties (BUG-18). Docs that contradict the code (DOC-01 to DOC-06).
- **Limits:** WAV over base64 JSON breaks at about 105 s on Vercel and about 7.8 min inline, while marketing promises 10 minutes (BUG-10).
- **UX:**
  - The pill shows no status text.
  - Listening and Processing look almost identical.
  - Markdown is shown raw.
  - Chips are clipped.
  - Internals are exposed in Settings.
  - There is no onboarding.
  - Dark Mode is forced off.

## 7. Top 10 actions, in order

1. Run the [live verification checklist](04-security-and-known-issues.md#live-environment-verification-checklist). Revoke RPC grants and lock down `profiles` (SEC-01, 02, 03). Make the service-role key required (SEC-06).
2. Pull the production schema into git and add CI (ARCH-03, ARCH-08).
3. Build `/v1/dictations` in `backend/` with server-measured duration, `charge_dictation` with reversal, and the error envelope. Deploy to Cloud Run asia-south1 (SEC-04, SEC-05, ARCH-01).
4. Add the model router with server prompts and output caps, one route first (ARCH-04, SEC-08).
5. Rebuild top-ups on Razorpay orders or links with webhook-only, idempotent crediting, and handle refunds (SEC-07).
6. Fix BUG-01 (Esc), BUG-02 (Android overwrite), and BUG-06 (seeded data).
7. macOS: hosted auth, Wallet, pill states, onboarding, Svaram tokens, Markdown rendering (UX-01 to UX-12, UX-20).
8. Sign and notarize macOS with Sparkle updates. Set up Android release signing and the Play policy cleanup (SEC-15, 16, 17).
9. Measure the real cost per minute and latency in a closed beta, then lock pricing (D-01, D-02) and the Android billing route (D-03).
10. Then begin Windows against the stable `/v1` contract.
