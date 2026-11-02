# Phase 2 Development Plan (November 2026 to January 2027)

This folder is the implementation plan for Svaram's next phase. It is written to be handed to an AI coding agent (Gemini 3.8 Flash) one ticket at a time. It contains no code. It names the files to change, explains why each changes, and describes the target structure and behavior in prose.

- **Written:** 2 November 2026, after the Roast Room pricing council and a live audit of Supabase, Vercel, and GitHub.
- **Owner:** Deepak (founder). Every ticket that needs secrets, dashboards, payments, signing certificates, or a Windows PC is marked **Founder action**.
- **Status:** Approved plan. Update a document in the same change that makes it wrong.

## Read order for an agent

1. `AGENTS.md` at the repo root, then [`docs/README.md`](../README.md).
2. [The gotchas in doc 04](../04-security-and-known-issues.md#agent-and-developer-gotchas).
3. [00 · Agent operating guide](00-agent-operating-guide.md). How to work. Mandatory.
4. [07 · Performance and code standards](07-performance-and-code-standards.md). Rules every change must meet.
5. [08 · Task board](08-task-board.md). Pick the next unblocked ticket.
6. The workstream document that owns the ticket, reading only that ticket's section plus the document's "Context" section.

## Documents

| # | Document | Scope |
|---|---|---|
| 00 | [Agent operating guide](00-agent-operating-guide.md) | How Gemini 3.8 Flash should plan, edit, verify, and report. Stop conditions. |
| 01 | [Foundation: hosted API and wallet](01-foundation-hosted-api.md) | One Next.js app on Vercel (Mumbai), one AI key, `/api/v1`, minutes ledger, Razorpay, sign-in for native apps, retiring the three old gateways. |
| 02 | [macOS: hosted mode and rebrand](02-macos-hosted-and-rebrand.md) | Move macOS to the hosted API, remove BYOK, adopt the Svaram identity, cut latency, split the god objects. |
| 03 | [Android: latency and hosted mode](03-android-latency-and-hosted.md) | Ranked latency fixes, hosted mode, insertion fixes, parity with macOS. |
| 04 | [Admin console](04-admin-console.md) | Users and wallets, reliability, unit economics, model routing, growth. |
| 05 | [Windows rebuild](05-windows-rebuild.md) | WPF on .NET 10, full macOS parity, visual fidelity process, packaging. |
| 06 | [Landing page and videos](06-landing-page-and-videos.md) | Wispr Flow-class marketing site with pre-rendered HyperFrames video, pricing, legal pages. |
| 07 | [Performance and code standards](07-performance-and-code-standards.md) | Latency budget by stage, measurement, per-stack rules for fast and clean code. |
| 08 | [Task board](08-task-board.md) | Every ticket in order, with dependencies and dates. |

## Phase goals

1. **One key, hosted.** The single AI provider key lives only in the Vercel project's environment. A user installs the app, signs in through the browser, and dictates. No client contains or asks for an API key.
2. **Prepaid minutes wallet** as decided by the council (`~/Projects/roast-room/sessions/2026-11-02-svaram-wallet-pricing/verdict.md`): ₹1 per minute GST-included, ₹10 minimum top-up, balances never expire, 60-minute one-time trial, referral minutes, free-minute spend capped in code, price promise to 1 January 2028.
3. **Fast.** Hotkey stop to text inserted: p50 ≤ 1.5 s and p95 ≤ 3.0 s for dictations up to 30 s, on every platform (NFR-01).
4. **One identity.** Ink and amber Svaram brand, Instrument Serif and Geist, on macOS, Android, Windows, web, and video.
5. **Founding-user launch on 15 December 2026** on macOS and Android with 25 hand-approved users. Windows follows for the 15 January 2027 public-launch decision.

## Decisions taken for this phase

These were decided with the founder on 2 November 2026. IDs continue the PRD's `D-*` series with a `P2` prefix.

| ID | Decision | Consequence |
|---|---|---|
| D-P2-01 | Hosting: **one Next.js app on Vercel in `bom1` (Mumbai)**. Landing at `/`, account and wallet at `/account`, admin at `/admin`, API at `/api/v1`. Supabase (project `svaram`, `ap-south-1`) only for Auth and Postgres. | Supersedes ADR-001 (Cloud Run). The Express `backend/`, the Supabase Edge Functions, and the admin console's `/api/transcribe` are retired. |
| D-P2-02 | **One AI key**, stored only as `GEMINI_API_KEY` in the Vercel project that serves the unified app. | Remove the copies in Supabase secrets and in the `svaram-admin-console` Vercel project once cut over (FND-17). |
| D-P2-03 | **Pricing from the council verdict.** ₹1 = 60 seconds. GST-inclusive display. Trial 60 min once (20 min if the default route is the two-pass fallback), valid 30 days. Paid minutes never expire. Referral: 15 min to the referrer on the friend's first top-up. Free-minute compute caps: ₹5,000 per month for trials and referrals, then ₹2,500 per month for a 10-minute fallback trial, then zero. | Supersedes PRD §5.1 trial length and D-05. Ledger design in doc 01. |
| D-P2-04 | **Manual approval gate stays** as the founding-user gate. Approval grants the trial. | Open sign-up is a later decision, after the 10-of-25 repeat top-up test. |
| D-P2-05 | **Brand:** the Svaram identity (ink, amber, Instrument Serif, Geist) everywhere, from one shared token file. | Retires `EloquentTheme` and the Google sparkle (UX-01). |
| D-P2-06 | **BYOK removed** from consumer builds on every platform. No developer flag. | Closes D-10 and ADR-006 as "remove". |
| D-P2-07 | **Windows stack: WPF on .NET 10** with the Fluent theme, rebuilt from scratch with macOS as the specification. | Supersedes ADR-007's "WinUI" mention for Windows. |
| D-P2-08 | **Landing motion:** HyperFrames compositions pre-rendered to MP4 and WebM, embedded with posters. The page stays light HTML and CSS. | Clips double as launch Reels (council condition). |
| D-P2-09 | **Admin scope:** users and wallets, reliability, unit economics, model routing, growth. Not in this phase: payments UI, GST export, roles UI. | Admin access stays an owner allowlist from an environment variable, checked server-side. |
| D-P2-10 | **Default model route is decided by the blind test** (FND-05): single-pass if it scores at least 95% of today's two-pass on 200 real dictations, otherwise two-pass. Never the most expensive model by default. | The route is data in `model_routes`, switchable from the admin console without a client release. |
| D-P2-11 | **Hosted responses return the final text.** The verbatim transcript is returned only when the route produced one (two-pass). Clients hide "See original" when it is absent. | Saves output tokens and 150 to 700 ms per dictation on single-pass routes. |
| D-P2-12 | **Audio format:** compressed on the device. AAC (ADTS) on macOS and Android, Ogg Opus on Windows, both at 16 kHz mono, about 24 kbps. WAV accepted only as a fallback. | Confirmed by the FND-04 spike before clients change. |

Open items the founder must settle during the phase (each is blocking only for the ticket named):

| ID | Question | Needed by |
|---|---|---|
| Q-01 | Production domain. Docs and code mention `svaram.in`; ownership is unverified. Until confirmed, use the Vercel production URL. | WEB-01, WEB-05, FND-14 |
| Q-02 | How existing test wallets convert: default is 1 old credit = 1 minute, `free_requests_left` dropped, approved users re-granted the trial. | FND-06 |
| Q-03 | Apple Developer Program membership for notarization. Without it founding users see Gatekeeper warnings. | MAC-09 |
| Q-04 | Windows code-signing route (Azure Trusted Signing availability for an India-based publisher, or an OV certificate). | WIN-11 |
| Q-05 | Razorpay account state: KYC complete, live keys available, webhook URL changeable. | FND-15 |

## Timeline

| Window | Milestone | Tickets |
|---|---|---|
| 2 to 8 Nov | Schema in git and locked down. Unified web app skeleton. Audio format spike and blind quality test. Legal pages live (Razorpay KYC needs them). | FND-01 to FND-05, DSN-01, WEB-01 |
| 9 to 22 Nov | Hosted API, minutes ledger, budget caps, sign-in, Razorpay test mode, account page. Landing page v1. Video storyboards. | FND-06 to FND-16, FND-18, FND-19, WEB-02 to WEB-05, VID-01 |
| 23 to 30 Nov | macOS on the hosted API with the new brand. **Wallet live on 30 Nov** (council). | MAC-01 to MAC-09 |
| 1 to 10 Dec | Android latency and hosted mode. | AND-01 to AND-11 |
| 8 to 14 Dec | Admin console. Old gateways retired, single key confirmed. | ADM-01 to ADM-07, FND-17 |
| **15 Dec** | **Founding-user launch** (macOS and Android, 25 approved users, ₹100 hand-loaded each). | LCH-01 |
| 15 Dec to 15 Jan | Windows rebuild. Videos rendered and embedded. 21 clips in 7 days. | WIN-01 to WIN-11, VID-02 to VID-05, WEB-06, MAC-10 |
| **15 Jan 2027** | **Public-launch decision**: 10 of 25 repeat top-ups, clip results, latency SLO met. | LCH-02 |

## Dependency overview

```mermaid
flowchart LR
  FND01[FND-01..02 schema in git, locked] --> FND06[FND-06..08 ledger, budget, telemetry]
  FND03[FND-03 unified web app] --> FND09[FND-09..13 /api/v1]
  FND04[FND-04 audio spike] --> FND11[FND-11 dictations]
  FND05[FND-05 blind test] --> FND10[FND-10 router default]
  FND06 --> FND11
  FND09 --> FND11
  FND14[FND-14 native sign-in] --> MAC[macOS MAC-*]
  FND11 --> MAC
  FND11 --> AND[Android AND-*]
  FND14 --> AND
  DSN01[DSN-01 tokens] --> MAC
  DSN01 --> WEB[Landing WEB-*]
  DSN01 --> WIN[Windows WIN-*]
  FND08 --> ADM[Admin ADM-*]
  MAC --> FND17[FND-17 retire old gateways]
  AND --> FND17
  FND11 --> WIN
  VID[Videos VID-*] --> WEB06[WEB-06 embed]
```

## Definition of done for the phase

- A new user on macOS or Android signs in with Google through the browser, is approved by the owner, receives the trial, dictates, tops up with UPI, and sees minutes and rupees, with no API key anywhere on the device.
- `GEMINI_API_KEY` exists in exactly one place: the Vercel project serving `web/svaram`.
- `/api/v1` is the only dictation path. The Express backend, Edge Functions, and legacy route are deleted.
- Client-reported p50 and p95 latency meet NFR-01 for 7 consecutive days on macOS and Android, visible in the admin reliability page.
- Free-minute spend never exceeds its caps (enforced in SQL, visible in admin economics).
- All Critical and High items in doc 04 are `Fixed` or `Not affected`.
- Windows reaches visual and functional parity with macOS on the parity checklist in doc 05, verified on the founder's PC.
