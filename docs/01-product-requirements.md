# Product Requirements Document: Svaram Hosted (India)

> **Status:** Draft v1 · 2026-11-02 · Owner: Deepak Ganapathi
> **Scope:** moving Svaram from a bring-your-own-key (BYOK) utility to a hosted, prepaid-wallet product for India on macOS and Android, with Windows next.
> **Related:** [Assessment](00-assessment-2026-11.md) · [Architecture](02-system-architecture.md) · [UI/UX](03-ui-ux-design-system.md) · [Security & Known Issues](04-security-and-known-issues.md)
>
> Requirement IDs (`FR-*`, `NFR-*`, `D-*`) are stable. Reference them in issues, PRs, and commits.
> Regulatory notes are product guidance, **not legal or tax advice**. Confirm them with a CA or lawyer before launch.

---

## Contents

1. [Summary](#1-summary)
2. [Problem and opportunity](#2-problem-and-opportunity)
3. [Goals, non-goals, and success metrics](#3-goals-non-goals-and-success-metrics)
4. [Personas and key jobs](#4-personas-and-key-jobs)
5. [Business model: freemium trial and prepaid wallet](#5-business-model-freemium-trial-and-prepaid-wallet)
6. [Pricing and localization strategy for India](#6-pricing-and-localization-strategy-for-india)
7. [Compliance and policy constraints](#7-compliance-and-policy-constraints)
8. [Functional requirements](#8-functional-requirements)
9. [Non-functional requirements](#9-non-functional-requirements)
10. [Platform scope](#10-platform-scope)
11. [Roadmap](#11-roadmap)
12. [Open decisions](#12-open-decisions)
13. [Out of scope](#13-out-of-scope)
14. [Glossary](#14-glossary)

---

## 1. Summary

Svaram turns speech into well-formatted text in any app. You hold a key (or tap a tile on Android), speak, and polished text appears at the cursor, adapted to the destination: a clean prompt in an AI IDE, a casual message in Slack or WhatsApp, a professional email in Gmail or Outlook.

Svaram Hosted removes the need for users to obtain and manage an AI API key. Users sign in with Google, get **60 free minutes** once approved, and top up a **prepaid balance from ₹10** over UPI. The service picks the best speech and language models behind the scenes (today **Gemini 3.8 Flash**) and can switch models for speed, quality, or reliability without users noticing or updating the app.

## 2. Problem and opportunity

- **BYOK blocks mainstream users.** Getting a Google AI Studio key, understanding token pricing, and pasting a key into Settings loses most non-developers. Today's Settings screen shows model names, a USD/INR FX estimator, and "API key saved" (see `macOS/ui/04_settings_compact_default.png`).
- **Subscriptions don't fit Indian usage.** Western dictation tools charge roughly $12-15/month (verify current prices before quoting them). That is high for students and many professionals in India, and wasteful for occasional users. Prepaid, pay-as-you-go spending through UPI matches existing habits (mobile recharge, ₹10-₹100 UPI payments).
- **Indian English and Hinglish are underserved.** Accents, code-switching, and Indian formatting ("₹2.5 lakh", "5 pm IST") are where a locally tuned product can win.
- **Svaram already has the hard client work:** global hotkeys, accessibility-based insertion, a non-activating pill, and smart per-app formatting. Hosted billing is what turns that into a business.

## 3. Goals, non-goals, and success metrics

### Goals

- **G1:** Launch a self-serve hosted product: sign-in, trial, top-up, and dictation, with no API key.
- **G2:** Charge in a way users understand ("minutes of talk-time") and that is accurate and fraud-resistant.
- **G3:** Keep end-to-end latency at or below 1.5 s p50 for typical utterances.
- **G4:** Earn a positive gross margin on every pack while keeping ₹10 as the entry point.
- **G5:** Keep model choice invisible and switchable on the server.

### Non-goals (this PRD)

- Real-time streaming captions, meeting transcription, or note-taking apps.
- Team or enterprise admin (Phase 3).
- Offline on-device transcription (Phase 3 exploration).
- Cloud history sync.

### Success metrics (set baselines in the beta, then commit to targets)

| Metric | Definition | Initial target |
|---|---|---|
| Activation | Users who finish a first successful dictation within 24 h of sign-up | ≥ 60% |
| Trial → paid | Users who make at least one top-up within 30 days of sign-up | ≥ 8% |
| Week-4 retention | Users with at least 3 dictation days in week 4, out of activated users | ≥ 25% |
| Insertion success | Dictations whose text landed in the target field, excluding copy-fallback | ≥ 98% |
| Latency | Hotkey release → text inserted, ≤ 30 s audio | p50 ≤ 1.5 s, p95 ≤ 3 s |
| Top-up success | Checkouts opened that end in a credited payment | ≥ 85% |
| Gross margin | (Net revenue − provider and infra cost) / net revenue, per pack | ≥ 30% |
| Billing disputes | Support tickets about wrong charges per 1,000 paying users per month | ≤ 2 |

## 4. Personas and key jobs

| Persona | Context | Jobs to be done | What matters |
|---|---|---|---|
| **P1 · Builder** | A developer in Bengaluru or Pune, using Cursor or Antigravity and ChatGPT all day | "Turn my rambling into a precise prompt or task spec." | Prompt formatting, technical vocabulary (dictionary), speed. |
| **P2 · Busy professional** | Sales, ops, or a founder, working in Gmail, Slack, and WhatsApp Web | "Reply quickly without typing; sound professional." | Tone per app, reliability, no lost text. |
| **P3 · Android-first** | A student or creator on WhatsApp and Instagram, speaking Hinglish | "Speak naturally in my mix of Hindi and English." | Code-switching, low cost, ₹10 top-ups, low data use. |
| **P4 · Accessibility user** | RSI or motor impairment | "Type less, all day." | Toggle (hands-free) mode, robustness, predictable pricing. |

## 5. Business model: freemium trial and prepaid wallet

### 5.1 Model

> **Updated 2 November 2026** by the pricing council and Phase 2 decisions D-P2-03 and D-P2-04 ([phase-development/README.md](phase-development/README.md#decisions-taken-for-this-phase)). Where this section and the phase plan disagree, the phase plan wins.

- **Unit of value:** **talk-time minutes**, measured by the server from the audio. Billing is per second and rounded up per dictation. There is no minimum charge beyond 1 second.
- **Price:** a fixed **₹1 per minute, GST included**, independent of which model serves the request. Published promise: "₹1 a minute will not rise before 1 January 2028, and every price cut reaches existing balances."
- **Trial:** **60 minutes** (3,600 s) granted once when the owner approves the account, valid for 30 days; **20 minutes** if the default route is the two-pass fallback (D-P2-10). No payment method is required, and nothing is charged automatically when the trial ends.
- **Referral:** the referrer earns **15 minutes** when a referred friend makes a first top-up, at most 20 rewards per referrer per month.
- **Free-minute caps (enforced in SQL):** trial and referral minutes may commit at most ₹5,000 of compute per IST month; after that, new approvals get a 10-minute fallback trial from a separate ₹2,500 monthly budget; after that, no free minutes until the month rolls over.
- **Founding users:** 25 hand-approved users receive ₹100 of minutes loaded by the owner. Approval stays manual during this phase (D-P2-04).
- **Prepaid balance:** top-ups from **₹10** buy minutes, which **never expire** (D-05 decided). Usage spends the trial first, then paid minutes.
- **Never lose speech:** if a dictation that is already spoken exceeds the remaining balance by up to 60 s, it still completes, and the negative balance is repaid from the next top-up.
- **No charge for failures:** failed, empty ("no speech"), or cancelled dictations are not billed.

### 5.2 Viability summary

The model is viable if four conditions hold. The detailed reasoning is in the [Assessment](00-assessment-2026-11.md#2-business-model-viability).

1. **Unit economics:** the effective price per minute stays at least 1.7× the measured variable cost per minute (see §6.3).
2. **Payment friction stays low.** UPI intent or QR checkout takes no more than 3 taps from a low-balance prompt, and the credit appears within seconds.
3. **Trial abuse is contained** (§5.3). Each trial grant costs real money.
4. **Android distribution is resolved** (D-03). If the app is on Google Play, Play's billing rules apply to digital top-ups and change the margin math.

### 5.3 Trial eligibility and abuse controls

| Control | Phase | Notes |
|---|---|---|
| Google sign-in only (no email/password) | Beta | Raises the cost of creating throwaway accounts. |
| One trial per Google account (`grant_trial` is idempotent per user) | Beta | |
| Device signal: hashed device identifier, at most 2 trials per device | Beta | macOS: a hash of `IOPlatformUUID`. Android: Play Integrity verdict plus a hashed `ANDROID_ID`. Disclose this in the privacy policy. |
| Velocity rules: sign-ups per IP or ASN per hour; disposable-domain blocks | Beta | |
| Phone OTP before the trial is granted, only when risk signals fire | Phase 2 | Indian SMS requires TRAI DLT registration of sender and templates. Budget for the SMS cost. |
| Trial reduced to 5 min plus 5 min after the first top-up of ₹10 or more | Option | A fallback if abuse becomes material. |

## 6. Pricing and localization strategy for India

### 6.1 Price display rules

- All prices are in **₹**, **GST-inclusive** ("₹99, incl. GST"), using Indian digit grouping (`₹1,00,000`, via the `en_IN` locale).
- Balances are shown in **minutes**: `42 min`, or `3 h 12 min` once they reach 60 minutes or more. Seconds appear only in the per-dictation detail view. **Never show credits, tokens, USD, or FX rates.**
- There are no bonus packs: every rupee buys 60 seconds. Top-up screens offer quick amounts and a custom amount, each showing the minutes it buys.
- Times are in IST (local device time), and dates use the `2 Nov 2026` format in `en_IN`.

### 6.2 Proposed pack ladder (superseded)

> **Superseded 2 November 2026.** The council chose a flat ₹1 per minute with no bonuses (D-01 and D-02 decided). Top-ups are any amount from ₹10 to ₹10,000, with quick buttons for ₹50, ₹100, ₹250, and ₹500. The `pricing` table in [phase-development/01](phase-development/01-foundation-hosted-api.md) replaces `pricing_packs`. The ladder below is kept for history only.

List price: **₹1 per minute**. Bonuses are modest so the largest pack still clears the margin floor in §6.3 at today's estimated cost.

| Pack id | Price (incl. GST) | Minutes | Effective ₹/min | Purpose |
|---|---|---|---|---|
| `inr_10` | ₹10 | 10 | 1.00 | Impulse and entry; "try after the trial" |
| `inr_50` | ₹50 | 52 | 0.96 | Weekly light use |
| `inr_100` | ₹100 | 110 | 0.91 | **Default highlighted pack** |
| `inr_250` | ₹250 | 285 | 0.88 | Regular users |
| `inr_500` | ₹500 | 600 | 0.83 | Power users |

Packs live in the server's `pricing_packs` table. Clients render whatever `/v1/config` returns, so prices change without a release.

### 6.3 Unit economics framework

Definitions, all per billed minute:

- `C` = variable cost: model, infrastructure, and storage.
- `P` = effective price, GST-inclusive.
- `f` = payment fee, including the 18% GST on the fee (about 2.36% if the fee is 2%; verify the current Razorpay pricing per payment method).
- Net revenue: `R = P / 1.18 × (1 − f)`.
- Gross margin: `(R − C) / R`.

**Current cost estimate (placeholder):** the macOS estimator constants (`GeminiPricingEstimator` in `macOS/Sources/Svaram/Models/AppModels.swift`) imply about **$0.00515/min ≈ ₹0.49/min** at ₹95/USD for the two-pass pipeline. This is *not* a measured Gemini 3.8 Flash price. Replace it with the measured cost from server-side `usageMetadata` during the beta (Architecture §7.8).

| Effective price `P` | Net `R` (f = 2.36%) | Margin at C = ₹0.49 | Margin at C = ₹0.30 |
|---|---|---|---|
| ₹1.00 | ₹0.83 | 41% | 64% |
| ₹0.91 | ₹0.75 | 35% | 60% |
| ₹0.83 | ₹0.69 | 29% | 56% |

**Pricing rules:**

- **R-1:** Effective `P` must be at least `1.7 × C`, which gives about 29% gross margin after GST and fees. Review monthly.
- **R-2:** The trial costs about `60 × C` per approval at full use (the council estimated ₹15.60 on the single-pass route; the two-pass route gets a 20-minute trial for this reason). Track trial cost per *paying* user as a CAC component.
- **R-3:** Route `verbatim` mode to the cheapest acceptable pipeline (STT only). Its price can stay the same, which improves margin.
- **R-4:** Heavy users (60+ min/day ≈ 1,800 min/month) would spend more than a typical subscription. Plan a **monthly fair-use pass** in Phase 2 (for example ₹399-₹499 for up to 2,000 min) to cap their spend and retain them.

### 6.4 Payments

- **Methods:** UPI first (intent on Android; QR and UPI ID on desktop), then cards, netbanking, and wallets through Razorpay hosted checkout or payment links.
- **Micro top-ups:** ₹10 is allowed, but the top-up sheet pre-selects ₹100. After two ₹10 top-ups in 7 days, suggest a larger pack ("Save 9% with ₹100").
- **Receipts:** an email receipt and in-app invoice for every top-up, with an optional GSTIN for business users (B2B invoices in Phase 3).
- **Auto top-up (Phase 2):** UPI Autopay e-mandate ("When below 10 min, add ₹100"). This must follow RBI e-mandate rules (pre-debit notification and limits) and must be opt-in, with no pre-ticked box.

### 6.5 Localization

| Area | Beta | Phase 2 |
|---|---|---|
| UI language | English (India) | Hindi UI; strings externalized from day one (`Localizable.xcstrings`, `strings.xml`) |
| Speech input | English with Indian accents; Hinglish code-switching preserved | Hindi, Tamil, Telugu, Kannada, Marathi, Bengali (route-dependent) |
| Output script | As spoken (Latin for Hinglish) | User preference: native script, transliterated, or translated to English |
| Formatting | `en_IN` numbers, ₹, lakh and crore spelled correctly, IST | Per-language punctuation rules |

## 7. Compliance and policy constraints

| Area | What applies | Product requirement |
|---|---|---|
| **RBI prepaid instruments** | A balance usable only for Svaram's own services, with no cash withdrawal and no transfer, is a *closed-system* prepaid instrument, which RBI's PPI framework does not require authorization for. | No withdrawals, no P2P transfers, no use outside Svaram. Refunds go only to the original payment method. Use "minutes or balance", not "wallet money", in legal copy. |
| **GST** | 18% GST on the service. For advance payments for services, GST is generally due when the payment is received, not when it is consumed. Registration thresholds and the e-commerce rules need confirming. | Display GST-inclusive prices. Issue a tax invoice or receipt per top-up. Capture the state for place of supply. Optional GSTIN. **Confirm with a CA.** |
| **DPDP Act 2023 and DPDP Rules** | Notice and consent, purpose limitation, data-principal rights (access, correction, erasure), grievance redressal, breach notification, and verifiable parental consent for children's data. | Privacy notice at sign-up. Opt-in for context capture. In-app data export and deletion. Named grievance contact. Minimum age 18 in the Terms (or a parental-consent flow). No server-side transcript or audio retention. |
| **Consumer Protection (E-Commerce) Rules 2020 and the 2023 Dark Patterns Guidelines** | Total price shown, a clear refund policy, a grievance officer, and no drip pricing, forced continuity, or confirmshaming. | The trial never auto-converts. No pre-selected auto-top-up. A clear "no charge for failed dictations" promise. A refund policy page. |
| **Razorpay onboarding** | KYC (PAN, bank account, business entity) and a live website with Terms, Privacy, Refund, Contact, and Pricing pages. | Publish these pages on `svaram.in` before activating live mode. |
| **Google Play payments policy** | Apps distributed on Play that sell digital services consumed in the app generally must use Play Billing, with India-specific alternative or user-choice billing options that have changed repeatedly after CCI proceedings. | Decision **D-03**. Verify the current policy at implementation time. |
| **Google Play accessibility and permissions** | Accessibility API use requires a declaration plus prominent in-app disclosure. `isAccessibilityTool` is restricted. Foreground-service type declarations apply. | Fix SEC-17 before submission. Write the disclosure copy (UI/UX doc §6.4). |
| **Apple** | Direct distribution (outside the Mac App Store) has no in-app-purchase requirement but needs Developer ID signing and notarization. | Notarize (SEC-15). A Mac App Store listing is out of scope. |

## 8. Functional requirements

Priority: **P0** blocks the beta, **P1** is needed for general availability, **P2** is a fast follow.

### 8.1 Account and onboarding

| ID | Pri | Requirement | Acceptance criteria |
|---|---|---|---|
| FR-ACC-01 | P0 | Sign in with Google on macOS (PKCE in a system web sheet) and Android (Credential Manager). One account across devices. | A fresh install signs in within 3 interactions. The session survives restarts and refreshes silently for 30 or more days. |
| FR-ACC-02 | P0 | Permission onboarding with a primer screen before each OS prompt: microphone and Accessibility on macOS; microphone, overlay, accessibility, and notifications on Android. | Each step shows a live granted or missing status and a button that deep-links to the right Settings pane. The app detects the grant without a restart. |
| FR-ACC-03 | P1 | A guided first dictation in a practice field inside the app. | The practice dictation is **not billed** (up to 30 s). Completing it marks the user as activated. |
| FR-ACC-04 | P0 | Delete the account from inside the app. | `DELETE /v1/me` completes. Local data is wiped. A confirmation email is sent. |
| FR-ACC-05 | P0 | Terms and privacy acceptance at sign-up, with a minimum age of 18 (or D-09's alternative). | The acceptance timestamp and version are stored. |
| FR-ACC-06 | P0 | Keep the approval gate (`profiles.status = pending_approval`) as the founding-user gate (D-P2-04); approval grants the trial. Open sign-up is decided after the 10-of-25 repeat top-up test. | A pending user sees "Waiting for approval" in every client and cannot dictate; approval makes the trial visible within one refresh. |

### 8.2 Trial

| ID | Pri | Requirement | Acceptance criteria |
|---|---|---|---|
| FR-TRI-01 | P0 | Grant 3,600 s (1,200 s on the two-pass route) on approval, valid for 30 days, subject to the free-minute caps in §5.1. | The ledger has one `trial_grant` per user. Home shows "60 free minutes" (or the granted amount). |
| FR-TRI-02 | P0 | Abuse controls from §5.3 (beta rows). | A second account on the same device beyond the limit gets 0 trial seconds and a clear message. |
| FR-TRI-03 | P0 | No payment method required, and no auto-charge. | |
| FR-TRI-04 | P1 | Trial progress cues: at 2 min left, the pill shows "2 min left"; at 0, a top-up prompt appears. | |
| FR-TRI-05 | P1 | In-app reminders when 7 days and 1 day remain on the trial. | No email unless the user opted into marketing. |
| FR-TRI-06 | P0 | Referral reward: 15 minutes to the referrer on the referred user's first paid top-up, at most 20 per referrer per month. | A second top-up by the same referred user never rewards again. |
| FR-TRI-07 | P0 | Free-minute caps from §5.1 enforced in SQL with commitment accounting, so granted minutes are never revoked. | With both monthly budgets exhausted, approval grants no trial and the admin console shows why. |

### 8.3 Wallet and top-ups

| ID | Pri | Requirement | Acceptance criteria |
|---|---|---|---|
| FR-WAL-01 | P0 | Show the balance in minutes in Home, the menu bar or notification, and the Wallet screen. | Updates within 2 s of a dictation response or a top-up confirmation. |
| FR-WAL-02 | P0 | Server-defined price and top-up limits, GST-inclusive, minimum ₹10, no bonuses. | Changing the `pricing` row changes what clients show without a release (within the price promise). |
| FR-WAL-03 | P0 | Top-up through Razorpay hosted checkout (UPI, cards, netbanking). | From the low-balance prompt to the payment screen takes 3 taps or fewer. |
| FR-WAL-04 | P0 | Credit only through a verified webhook, with idempotency. | Replaying webhooks never double-credits (SEC-07 test). Credit is visible in the app within 10 s p95 of capture. |
| FR-WAL-05 | P0 | No charge for failed, empty, or cancelled dictations. | Each case produces a `usage_reversal` or no `usage` entry. |
| FR-WAL-06 | P0 | Grace overdraft of up to 60 s for a dictation already spoken. Negative balance is repaid by the next top-up. | |
| FR-WAL-07 | P1 | Receipt for every top-up (email plus in-app), with an optional GSTIN. | |
| FR-WAL-08 | P1 | Usage history: minutes per day and a top-up list. | |
| FR-WAL-09 | P1 | Low-balance alert at a threshold (default 5 min, user-configurable). | Shown once per crossing, not on every dictation. |
| FR-WAL-10 | P1 | Admin refunds and adjustments with a mandatory reason and an audit trail. | |
| FR-WAL-11 | P2 | Auto top-up through UPI Autopay (opt-in). | |
| FR-WAL-12 | P2 | Monthly fair-use pass (R-4). | |

### 8.4 Dictation

| ID | Pri | Requirement | Acceptance criteria |
|---|---|---|---|
| FR-DIC-01 | P0 | Push-to-talk on macOS (Right Option by default; Left Option and Fn as alternatives), plus a **toggle mode** (tap to start, tap to stop) for accessibility. Android: floating pill and Quick Settings tile. | |
| FR-DIC-02 | P0 | Pill feedback for every state in the state machine (Architecture §9.2; UI/UX §5). | The user always knows whether Svaram is listening, working, done, or failed, and why. |
| FR-DIC-03 | P0 | Insert at the cursor **without overwriting existing text** on every platform. | Android regression test for BUG-02 passes. |
| FR-DIC-04 | P0 | If insertion fails, put the text on the clipboard and tell the user "Copied, press ⌘V". | |
| FR-DIC-05 | P0 | Restore the user's clipboard, in all its formats, after insertion. | |
| FR-DIC-06 | P0 | Esc cancels only an active recording; it does nothing otherwise. | BUG-01 test. |
| FR-DIC-07 | P0 | Maximum recording of 10 minutes (server-configurable) with a 30 s countdown in the pill. | |
| FR-DIC-08 | P1 | Failure safety: keep the audio locally (encrypted) for 24 h and allow retry from History. | |
| FR-DIC-09 | P0 | Smart formatting by app category, with server-defined modes. Users can set a per-app style override. | |
| FR-DIC-10 | P1 | Personal dictionary (up to 200 terms) that improves the spelling of names and jargon. | |
| FR-DIC-11 | P1 | Context-aware formatting using on-screen text, **opt-in only**, never from password or secure fields. | |
| FR-DIC-12 | P1 | Hinglish code-switching preserved as spoken. | Golden-set WER target defined in the beta. |
| FR-DIC-13 | P1 | Recordings shorter than the minimum show "Hold to talk" instead of silently disappearing. | BUG-07 test. |

### 8.5 History and dictionary

| ID | Pri | Requirement | Acceptance criteria |
|---|---|---|---|
| FR-HIS-01 | P0 | History is local-only and encrypted at rest, with retention of 7, 30 (default), or 90 days, or forever. | |
| FR-HIS-02 | P0 | Copy, re-insert, re-style ("Make formal", "Key points"), search, and delete. | Re-style is billed as a transform (D-08). |
| FR-HIS-03 | P0 | Markdown renders correctly (no literal `**`). | BUG-04 test. |
| FR-HIS-04 | P1 | Export history as Markdown or JSON (DPDP access right). | |

### 8.6 Settings

| ID | Pri | Requirement | Acceptance criteria |
|---|---|---|---|
| FR-SET-01 | P0 | No model, vendor, token, or USD information anywhere in the consumer UI. | A grep-based CI check over the shipped strings. |
| FR-SET-02 | P0 | Settings sections: General, Shortcuts, Formatting, Privacy, Account and Wallet, About. | |
| FR-SET-03 | P0 | A Privacy panel in plain language: what is sent, what is stored and for how long, plus toggles for context capture and history retention. | |
| FR-SET-04 | P1 | Sounds on or off, launch at login, pill position, and appearance (system, light, or dark). | |

### 8.7 Admin console

| ID | Pri | Requirement | Acceptance criteria |
|---|---|---|---|
| FR-ADM-01 | P0 | User lookup, showing wallet, ledger, top-ups, and status. | |
| FR-ADM-02 | P0 | Adjust balance (with a reason), refund a top-up, and suspend or reactivate an account. All actions are audited. | |
| FR-ADM-03 | P1 | Model-route management: view a route, change the primary and fallbacks, set the canary percentage, and roll back. Changes are audited, and an evaluation result is required to promote. | |
| FR-ADM-04 | P1 | Dashboards: sign-ups, activation, minutes, revenue, provider cost, margin, and trial conversion. | |
| FR-ADM-05 | P1 | Kill switches and a maintenance banner through `/v1/config`. | |

## 9. Non-functional requirements

| ID | Category | Requirement |
|---|---|---|
| NFR-01 | Latency | Hotkey release → inserted: p50 ≤ 1.5 s and p95 ≤ 3 s for ≤ 30 s audio on a 10 Mbps connection. With a 256 kbps uplink, ≤ 5 s p95. |
| NFR-02 | Availability | `/v1/dictations` ≥ 99.5% monthly. Degraded mode: if formatting is unavailable, return a verbatim transcript instead of an error. |
| NFR-03 | Billing integrity | Server-measured duration. Daily ledger reconciliation with zero mismatches. Idempotency for every money movement. |
| NFR-04 | Privacy | No server-side audio or transcript retention after a response. Content-free logs. DPDP rights implemented. |
| NFR-05 | Security | The baseline in [04-security-and-known-issues.md](04-security-and-known-issues.md#security-baseline-for-all-new-code). All Critical and High issues closed before the paid beta. |
| NFR-06 | Accessibility | Every control has a VoiceOver/TalkBack label. Full keyboard navigation on macOS. Supports Android font scaling up to 200%. WCAG AA contrast. Toggle mode for users who cannot hold a key. |
| NFR-07 | Localization | `en_IN` formatting everywhere. No hardcoded user-facing strings (externalized for Hindi). |
| NFR-08 | Resource use | macOS idle CPU < 1%, memory < 150 MB. Android: no wake locks while idle; the foreground service runs only while the overlay is enabled. |
| NFR-09 | Data use | ≤ 3 KB per second of audio uploaded (compressed). |
| NFR-10 | Compatibility | macOS 14+. Android 13+ (D-07 may extend to Android 10+). Windows 10 22H2+ and 11 (Phase 2). |
| NFR-11 | Supportability | Every error shown to the user includes a short reference code (`request_id` suffix) that support can look up. |

## 10. Platform scope

| Capability | macOS | Android | Windows (Phase 2) | Web |
|---|---|---|---|---|
| Dictation into any app | ✅ AX and paste | ✅ Accessibility service and IME | ✅ UIA and SendInput | Not applicable |
| Trigger | Hold a modifier key; toggle | Floating pill, QS tile | Hold a modifier key; toggle | |
| Smart per-app formatting | ✅ | ✅ (parity required, ARCH-10) | ✅ | |
| Wallet and top-up | ✅ (browser checkout) | ✅ (D-03) | ✅ (browser checkout) | ✅ Account page on `svaram.in` |
| History | Local, encrypted | Local, encrypted | Local, encrypted | ❌ |
| Admin | | | | Admin console |

## 11. Roadmap

Each phase has exit criteria. Don't start the next phase's P0s until the current phase's exit criteria pass.

### Phase 0: Stabilize and secure (now)

- Close SEC-01, 02, 03, and 06 on production, then SEC-04, 05, 07, and 08 in code.
- Fix BUG-01, 02, 03, 04, 05, and 06.
- Get the schema into git, set up CI, and run the tests against real code (ARCH-03, ARCH-08).
- **Exit:** the security checklist is green, CI is green on all components, and no seeded data remains in release builds.

### Phase 1: Hosted beta (closed, about 200 users)

- The `/v1` gateway on Cloud Run with the model router (single route `dictation.smart` plus `verbatim`).
- Ledger, trial, Razorpay top-ups (test mode, then live), receipts.
- macOS: auth, Wallet screen, pill states, onboarding, notarized builds with Sparkle.
- Android: auth, wallet, insertion fixes, release signing. Distribution per D-03 (closed testing or direct APK).
- Admin console: users, ledger, refunds, dashboards.
- **Exit:** measured cost per minute `C`, a pricing decision (D-01, D-02), p95 latency ≤ 3 s, top-up success ≥ 85%, zero reconciliation mismatches over 14 days.

### Phase 2: Public launch and growth

- Public launch on macOS (direct download) and Android (Play, if D-03 allows).
- Hindi UI. Indian-language speech routes. Output-script preferences.
- Streaming upload while recording. Hedged requests if tail latency needs them.
- UPI Autopay. A monthly pass only once 20 users top up for more than 400 minutes a month (council). (Referral minutes moved into this phase: FR-TRI-06.)
- Windows client (Architecture §10).
- **Exit:** trial → paid ≥ 8%, gross margin ≥ 30%, NPS baseline established.

### Phase 3: Teams and expansion

- Team wallets with GST B2B invoices, a seat-free pooled balance, and admin controls.
- Custom vocabularies per team. SSO.
- Offline or on-device fallback exploration for privacy-sensitive users.
- Additional markets (USD pricing) built on the same ledger.

## 12. Open decisions

| ID | Decision | Options | Recommendation | Needed by |
|---|---|---|---|---|
| D-01 | List price per minute | ₹0.75 / ₹1.00 / ₹1.25 | **Decided: ₹1.00 GST-included**, locked until 1 January 2028 (council, D-P2-03) | Done |
| D-02 | Pack ladder and bonuses | §6.2 | **Decided: no bonuses**, any amount from ₹10 (council, D-P2-03) | Done |
| D-03 | Android distribution and billing | (a) Play + Play Billing consumables; (b) Play + India user-choice/alternative billing with Razorpay; (c) direct APK only | Beta: (c) or a Play closed track without paid top-ups in the app (top up on the web). Launch: (b) if available, else (a). Model the Play fee into the Android pack prices. | Phase 1 start |
| D-04 | Trial abuse posture | Google-only / + device limit / + phone OTP | Google + device limit; OTP only on risk signals | Phase 1 start |
| D-05 | Paid balance expiry | None / 12 months / 24 months | **Decided: no expiry** for paid minutes (council, D-P2-03); trial minutes expire after 30 days | Done |
| D-06 | GST registration and invoicing | Register now / on threshold | Register before live payments, to keep invoices clean (CA to confirm) | Before live mode |
| D-07 | Android minimum SDK | 33 (today) / 29 | 29 if the beta shows demand (loses the IME tier on 29-32) | Phase 2 |
| D-08 | Transform (re-style) billing | Free / per call / per output length | Per output length, converted to seconds (Architecture §6.1). Free during the trial. | Phase 1 |
| D-09 | Under-18 users | Disallow (18+) / parental consent flow | 18+ in the beta | Phase 1 |
| D-10 | Fate of BYOK | Keep as an option / developer-only / remove | **Decided: remove** from every consumer build, no developer flag (D-P2-06) | Done |
| D-11 | Refund policy for unused balance | No refunds / within 7 days if unused / pro-rata on request | Within 7 days if unused, plus automatic refunds for duplicate payments | Before live mode |
| D-12 | Brand identity for apps | Keep the Google "Eloquent" look / adopt the landing-page identity | **Decided: adopt the Svaram identity** everywhere from shared tokens (D-P2-05) | Done |

## 13. Out of scope

Cloud history sync, meeting recording, iOS (blocked by system keyboard limitations; revisit with a custom keyboard), Linux, browser extensions, in-app chat or assistant features, and reselling model access as an API.

## 14. Glossary

| Term | Meaning |
|---|---|
| **Talk-time / minutes** | The billing unit: seconds of speech audio measured by the server. |
| **Trial minutes** | The free 60 minutes (20 on the two-pass route) granted once at approval; they expire after 30 days. |
| **Referral minutes** | 15 minutes earned by a referrer when a referred friend first tops up. |
| **Free-minute budget** | The monthly rupee caps on compute spent for trial and referral minutes, enforced in SQL. |
| **Founding users** | The first 25 hand-approved users, each given ₹100 of minutes by the owner. |
| **Paid minutes** | Minutes bought through a top-up. |
| **Top-up / pack** | A one-time purchase of minutes for ₹. |
| **Grace** | The up-to-60 s overdraft that lets an in-flight dictation finish. |
| **Route** | A server-side configuration that maps a mode to a model pipeline and prompt version. |
| **Smart formatting** | Formatting adapted to the app category of the destination (code, chat, email, docs). |
| **Verbatim** | Transcript with only light clean-up (no rewriting). Called "Direct Transcript" in today's UI. |
| **Pill** | The small floating status indicator shown while dictating. |
