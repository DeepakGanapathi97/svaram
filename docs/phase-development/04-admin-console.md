# 04 · Admin Console

The admin console is for one operator: the founder. It answers five questions every morning: who is waiting for approval, is the service healthy, are we making money on each minute, which model route is serving traffic, and is usage growing. It is not a payments back office: no payments UI, no GST export, no roles management (D-P2-09).

## Context

The current console was built for the old credits model and lives in `web/admin-console/` (moving to `web/svaram/` in FND-03).

| File | Lines | Problem |
|---|---|---|
| `components/AdminDashboard.tsx` | 810 | One client component for everything; fetches the full users list with `select *` and no pagination; claims the audit log is "cryptographically verifiable" (line ~673), which is false |
| `app/login/page.tsx` | 129 | Repeats the false audit claim (line ~124); passes the `next` parameter straight into a redirect (SEC-10) |
| `lib/auth.ts` | 60 | Hard-coded admin emails (SEC-11) |
| `middleware.ts` and `lib/supabase/middleware.ts` | | Session refresh only; no admin check at the edge |
| `app/api/admin/{approve,reject,adjust-quota,users,audit-logs}/route.ts` | | Accept negative or unbounded amounts, no idempotency, no Origin check, call the old credit RPCs |
| `app/globals.css`, `tailwind.config.js` | | Inter and JetBrains Mono instead of the brand fonts |
| (missing) | | No sign-out route (UX-17) |

Live data (2 November 2026): the admin RPCs exist in production but take credits and request counts; `admin_audit_logs` exists. The Vercel project has no service-role key, so the admin client runs as anon today (SEC-06), fixed by FND-03.

## Principles for this console

1. **Server components by default.** Pages fetch data on the server through `web/svaram/lib/server/admin/*`. Only interactive widgets (search box, dialogs, toggles) are client components. Admin data never goes through a public API route.
2. **Every read is a SQL function or view, every write is a ledger function.** No ad-hoc table reads from TypeScript. Reporting functions live in one migration and are executable by `service_role` only.
3. **Every mutation is a server action** that checks the admin allowlist, checks the `Origin` header against the site URL, validates input with a schema, passes an idempotency key generated when the form renders, and writes `admin_audit_logs` inside the same database transaction (done by the SQL function, not by TypeScript).
4. **Cheap charts.** Inline SVG sparklines and bar charts built from a small shared component. No charting library. Each page's client JavaScript stays under 30 KB gzipped.
5. **No text from dictations, ever.** The console shows counts, durations, latencies, costs, and error codes. `dictation_events` holds no text by design.
6. **Numbers in India format** (₹1,23,456) and times in IST.

## Information architecture

| Route (under `web/svaram/app/(admin)/admin/`) | Purpose |
|---|---|
| `page.tsx` (Overview) | Today at a glance: pending approvals count, dictations today, p50 and p95 latency today, error rate, revenue this month net of GST, provider cost this month, free-minute budget used, kill-switch state |
| `users/page.tsx` | Search by email or name, filter by status (pending, active, suspended), keyset pagination of 50 |
| `users/[id]/page.tsx` | Profile, wallet (trial seconds and expiry, paid seconds), last 50 ledger entries, last 50 dictation events (no text), referrals made, actions |
| `economics/page.tsx` | Daily and monthly revenue, provider cost, gross margin per paid minute, cost per route, free-minute spend against the monthly cap, top 20 heaviest users by seconds |
| `reliability/page.tsx` | Latency p50 and p95 by platform, route, and app version; error rate by code; provider retries; recent `ENGINE_UNAVAILABLE` and `INTERNAL` events with request ids |
| `routing/page.tsx` | Active route per mode, fallback route, prompt version, kill switch, minimum client versions, provider price table with effective dates |
| `growth/page.tsx` | Funnel, weekly growth, referrals, founding cohort |
| `audit/page.tsx` | Admin audit log, newest first, filter by actor and action |

## Tickets

### ADM-01 · Auth hardening and console shell
- **Depends on:** FND-03.
- **Files:**
  - `web/svaram/lib/server/admin/guard.ts` (new; reads `ADMIN_EMAILS` through `env.ts`, verifies the session user's email is on the list and verified, returns the admin's user id; used by every admin page, layout, and server action)
  - `web/svaram/middleware.ts` (redirect non-admins away from `/admin` early; this is a convenience, the guard is the real check)
  - `web/svaram/lib/auth.ts` (delete the hard-coded emails, SEC-11; keep only shared helpers or delete the file)
  - `web/svaram/app/(admin)/admin/layout.tsx` (new; sidebar navigation, admin email, sign-out button, brand fonts from tokens)
  - `web/svaram/app/(admin)/admin/signout/route.ts` (new; POST only, clears the session, redirects to `/`; UX-17)
  - `web/svaram/app/(admin)/admin/login/page.tsx` (from `app/login/page.tsx`; accept only a `next` value that starts with a single `/` and is not `//` or a URL, SEC-10; remove the false audit claim)
  - `web/svaram/lib/server/admin/actions.ts` (new; the shared wrapper for server actions: guard, Origin check, schema validation, idempotency key, error mapping)
  - `web/svaram/components/AdminDashboard.tsx` (split into `web/svaram/components/admin/*`, then delete; remove the false audit claim)
  - `web/svaram/app/api/admin/*` (delete once the server actions replace them)
- **Acceptance:** a signed-in non-admin gets a 404 on every `/admin` path and every admin action; `?next=//evil.example` redirects to `/admin`; a cross-origin POST to an admin action is rejected.

### ADM-02 · Reporting functions
- **Depends on:** FND-06, FND-07, FND-08.
- **Files:** `supabase/migrations/<timestamp>_admin_reporting.sql` (new), `supabase/tests/admin_reporting.test.sql` (new), `web/svaram/lib/server/admin/queries.ts` (new; one typed wrapper per function).
- **Change:** add these functions, executable by `service_role` only:
  - `admin_user_list(search, status, after_cursor, limit)`: keyset pagination ordered by created time and id; returns only the columns the list shows.
  - `admin_user_detail(user_id)`: profile, wallet, referral counts.
  - `admin_overview(day)`: the Overview tiles in one call.
  - `admin_economics(from, to)`: per IST day, revenue net of GST from paid top-ups minus refunds, provider cost from `dictation_events` usage times `provider_prices` effective on that day, paid seconds consumed, free seconds consumed, and gross margin per paid minute.
  - `admin_reliability(from, to)`: p50 and p95 server and client latency, error counts by code, grouped by platform, route, and app version, using `percentile_cont`.
  - `admin_growth(from, to)`: weekly signups, approvals, first dictation, 7-day active users, first top-up, repeat top-up, and referrals granted.
  - Add indexes that these need, at least `dictation_events (created_at)` and `(user_id, created_at)`, and `ledger_entries (user_id, created_at)`.
- **Acceptance:** each function returns in under 200 ms on 100,000 synthetic dictation events (seed locally, measure with `explain analyze`, record the numbers here); tests prove `anon` and `authenticated` cannot execute them.
- **Complexity:** High.

### ADM-03 · Users list and detail
- **Depends on:** ADM-01, ADM-02.
- **Files:** `web/svaram/app/(admin)/admin/users/page.tsx`, `users/[id]/page.tsx`, `web/svaram/components/admin/UserTable.tsx`, `UserActions.tsx` (client; dialogs), `LedgerList.tsx`, `EventList.tsx` (all new).
- **Change:** actions call ledger functions only:
  - **Approve:** sets status active and calls `grant_trial` (60 minutes; 20 minutes if the default route is two-pass, from the D-P2-10 outcome).
  - **Reject** and **Suspend** and **Reactivate:** status changes with a required reason.
  - **Founding credit:** calls `admin_adjust` with kind `founding_credit` for ₹100 worth of seconds, once per user (idempotency key derived from the user id).
  - **Adjust:** positive or negative seconds within the `admin_adjust` limit, reason required.
  Show amounts as minutes with the rupee value beside them.
- **Acceptance:** double-clicking Approve grants the trial once; a negative adjustment cannot push paid seconds below the overdraw floor; every action appears in the audit page.

### ADM-04 · Economics
- **Depends on:** ADM-02.
- **Files:** `web/svaram/app/(admin)/admin/economics/page.tsx`, `web/svaram/components/admin/charts/Sparkline.tsx`, `BarChart.tsx`, `StatTile.tsx` (new; server-rendered SVG, accessible titles and a data table fallback).
- **Change:** show gross margin per paid minute against the council's floor, and free-minute spend against the monthly caps (₹5,000 for trial and referral, then ₹2,500 for the 10-minute fallback). Highlight in amber when margin or budget crosses 80% of its limit.
- **Acceptance:** totals reconcile with the ledger: revenue equals the sum of top-up entries minus refunds for the same period.

### ADM-05 · Reliability
- **Depends on:** ADM-02, FND-11 (metrics beacon).
- **Files:** `web/svaram/app/(admin)/admin/reliability/page.tsx`, `web/svaram/components/admin/LatencyTable.tsx` (new).
- **Change:** show server latency next to client-reported key-up-to-inserted latency for each platform against the NFR-01 targets (p50 1.5 s, p95 3 s). Request ids link to Vercel logs by search URL.
- **Acceptance:** a seeded slow route shows red against the target.

### ADM-06 · Routing, kill switch, prices
- **Depends on:** FND-08, FND-10.
- **Files:** `web/svaram/app/(admin)/admin/routing/page.tsx`, `web/svaram/components/admin/RouteEditor.tsx`, `PriceTable.tsx` (new), `supabase/migrations/<timestamp>_admin_routing.sql` (new; `admin_set_route`, `admin_set_flag`, `admin_add_provider_price`, each audited and `service_role` only).
- **Change:** switching a mode's route, toggling the kill switch (`SERVICE_PAUSED` for all dictation), and setting minimum client versions take effect within the router's 60-second cache. Provider prices are append-only with an effective date; never edit history. Model ids appear here and nowhere in consumer UI.
- **Acceptance:** flipping the kill switch makes `/api/v1/dictations` return `SERVICE_PAUSED` within 60 seconds and restores within 60 seconds.

### ADM-07 · Growth
- **Depends on:** ADM-02, FND-07.
- **Files:** `web/svaram/app/(admin)/admin/growth/page.tsx`, `web/svaram/components/admin/Funnel.tsx`, `CohortTable.tsx` (new).
- **Change:** weekly growth rate with the 10% weekly target line; the funnel from signup to repeat top-up; referral counts by referrer with the 20-per-month cap; the founding cohort panel tracking the council's test: of the 25 founding users, how many topped up again on their own (target 10).
- **Acceptance:** numbers match `admin_growth` exactly; the founding cohort panel lists the 25 users by email with their top-up count.
