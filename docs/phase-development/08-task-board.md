# 08 · Task Board

Every ticket in the phase, in the order to pick them up. Pick the first ticket whose dependencies are all `Done` and whose window has started. Open the linked document and search for the ticket id to find its section.

**Status values:** `Todo`, `In progress`, `Blocked (reason)`, `Review` (built and verified by the agent, waiting for the founder), `Done`. Update the status in the same change that completes the work. **Owner:** `Agent`, `Founder`, or `Both` (the agent builds, the founder performs a marked action or a PC check).

**Complexity:** `High` means use high thinking effort, write the plan in chat before editing, and expect more than one session.

## Week of 2 to 8 November: foundations

| ID | Title | Doc | Depends on | Complexity | Owner | Status |
|---|---|---|---|---|---|---|
| FND-01 | Pull the live schema into git | [01](01-foundation-hosted-api.md) | none | Normal | Both | Review |
| FND-02 | Lock down grants and profile writes | [01](01-foundation-hosted-api.md) | FND-01 | Normal | Both | Review |
| FND-03 | Create the unified web app | [01](01-foundation-hosted-api.md) | none | Normal | Both | Review |
| FND-04 | Audio format spike | [01](01-foundation-hosted-api.md) | none | Normal | Both | Done |
| FND-05 | Blind quality test (council gate) | [01](01-foundation-hosted-api.md) | FND-04 | Normal | Both | Review |
| DSN-01 | Shared tokens and generator | [06](06-landing-page-and-videos.md) | none | Normal | Agent | Done |
| WEB-01 | Legal pages (Razorpay KYC) | [06](06-landing-page-and-videos.md) | FND-03 | Normal | Both | Review |

## 9 to 22 November: hosted API, wallet, landing v1

| ID | Title | Doc | Depends on | Complexity | Owner | Status |
|---|---|---|---|---|---|---|
| FND-06 | Minutes ledger | [01](01-foundation-hosted-api.md) | FND-02, Q-02 | High | Agent | Review |
| FND-07 | Free-minute budget and referrals | [01](01-foundation-hosted-api.md) | FND-06 | High | Agent | Done |
| FND-08 | Telemetry, routes, prices, flags | [01](01-foundation-hosted-api.md) | FND-02 | Normal | Agent | Done |
| FND-09 | Server core modules | [01](01-foundation-hosted-api.md) | FND-03 | Normal | Agent | Done |
| FND-10 | Router, provider client, prompt registry | [01](01-foundation-hosted-api.md) | FND-08, FND-09, FND-05 | High | Agent | Done |
| FND-11 | Dictations endpoint | [01](01-foundation-hosted-api.md) | FND-04, FND-06, FND-10 | High | Agent | Done |
| FND-12 | Transforms endpoint | [01](01-foundation-hosted-api.md) | FND-10, FND-06 | Normal | Agent | Done |
| FND-13 | Me, wallet, entries, config | [01](01-foundation-hosted-api.md) | FND-06, FND-09 | Normal | Agent | Done |
| FND-14 | Native sign-in | [01](01-foundation-hosted-api.md) | FND-03 | Normal | Both | Done |
| FND-15 | Razorpay top-ups | [01](01-foundation-hosted-api.md) | FND-06, Q-05 | High | Both | Done |
| FND-16 | Account page | [01](01-foundation-hosted-api.md) | FND-13, FND-15 | Normal | Agent | Done |
| FND-18 | Web CI | [01](01-foundation-hosted-api.md) | FND-03 | Normal | Agent | Done |
| FND-19 | Billing and webhook test suite | [01](01-foundation-hosted-api.md) | FND-11, FND-15 | High | Agent | Done |
| WEB-02 | Port the landing page, remove violations | [06](06-landing-page-and-videos.md) | FND-03, DSN-01 | Normal | Agent | Done |
| WEB-03 | Pricing, calculator, comparison, FAQ | [06](06-landing-page-and-videos.md) | WEB-02, FND-13 | Normal | Agent | Done |
| WEB-04 | Downloads and sign-up path | [06](06-landing-page-and-videos.md) | WEB-02, FND-14 (download links fill in after MAC-09, AND-10) | Normal | Agent | Done |
| WEB-05 | SEO, metadata, mobile, accessibility | [06](06-landing-page-and-videos.md) | WEB-02, Q-01 | Normal | Agent | Done |
| VID-01 | Video source in git, encode pipeline | [06](06-landing-page-and-videos.md) | none | Normal | Agent | Done |

## 23 to 30 November: macOS on the hosted API (wallet live 30 November)

| ID | Title | Doc | Depends on | Complexity | Owner | Status |
|---|---|---|---|---|---|---|
| MAC-01 | Core library target and real tests | [02](02-macos-hosted-and-rebrand.md) | none (can start early) | Normal | Agent | Done |
| MAC-02 | Split `AppState` into stores | [02](02-macos-hosted-and-rebrand.md) | MAC-01 | High | Agent | Done |
| MAC-03 | Svaram identity and hub split | [02](02-macos-hosted-and-rebrand.md) | MAC-02, DSN-01 | High | Agent | Done |
| MAC-04 | Sign-in and BYOK removal | [02](02-macos-hosted-and-rebrand.md) | MAC-02, FND-14 | Normal | Agent | Done |
| MAC-05 | Hosted pipeline and latency fixes | [02](02-macos-hosted-and-rebrand.md) | MAC-02, MAC-04, FND-11, FND-04 | High | Both | Done |
| MAC-06 | Wallet in the app | [02](02-macos-hosted-and-rebrand.md) | MAC-05, FND-13, FND-15 | Normal | Agent | Done |
| MAC-07 | Pill to specification | [02](02-macos-hosted-and-rebrand.md) | MAC-03 | Normal | Agent | Done |
| MAC-08 | Bug sweep | [02](02-macos-hosted-and-rebrand.md) | MAC-02 | Normal | Agent | Done |
| MAC-09 | Signed, notarized distribution | [02](02-macos-hosted-and-rebrand.md) | MAC-05, Q-03 | Normal | Both | Review |

## 1 to 10 December: Android

| ID | Title | Doc | Depends on | Complexity | Owner | Status |
|---|---|---|---|---|---|---|
| AND-01 | App-scoped dependencies, process-aware startup | [03](03-android-latency-and-hosted.md) | none (can start early) | Normal | Agent | Done |
| AND-04 | Connection pre-warm and stage timing (land first for a real baseline) | [03](03-android-latency-and-hosted.md) | AND-01 | Normal | Agent | Done |
| AND-02 | Compressed audio while recording | [03](03-android-latency-and-hosted.md) | AND-01, FND-04 | High | Agent | Done |
| AND-03 | Hosted API client and sign-in; remove BYOK | [03](03-android-latency-and-hosted.md) | AND-01, FND-11, FND-13, FND-14 | Normal | Agent | Done |
| AND-05 | Critical path off the main thread | [03](03-android-latency-and-hosted.md) | AND-03 | Normal | Agent | Done |
| AND-06 | Insertion at the cursor | [03](03-android-latency-and-hosted.md) | AND-05 | High | Both | Done |
| AND-07 | Session state machine, cancellation, errors | [03](03-android-latency-and-hosted.md) | AND-03 | Normal | Agent | Done |
| AND-08 | Service lifecycle and manifest hygiene | [03](03-android-latency-and-hosted.md) | AND-07 | Normal | Agent | Done |
| AND-09 | Parity with macOS | [03](03-android-latency-and-hosted.md) | AND-03, FND-13 | Normal | Agent | Done |
| AND-10 | Release build, brand, start-up speed | [03](03-android-latency-and-hosted.md) | DSN-01, AND-03 | Normal | Both | Done |
| AND-11 | Tests | [03](03-android-latency-and-hosted.md) | AND-02, AND-06, AND-07 | Normal | Agent | Done |

## 8 to 14 December: admin console and cut-over

| ID | Title | Doc | Depends on | Complexity | Owner | Status |
|---|---|---|---|---|---|---|
| ADM-01 | Auth hardening and console shell | [04](04-admin-console.md) | FND-03 | Normal | Agent | Done |
| ADM-02 | Reporting functions | [04](04-admin-console.md) | FND-06, FND-07, FND-08 | High | Agent | Done |
| ADM-03 | Users list and detail | [04](04-admin-console.md) | ADM-01, ADM-02 | Normal | Agent | Done |
| ADM-04 | Economics | [04](04-admin-console.md) | ADM-02 | Normal | Agent | Done |
| ADM-05 | Reliability | [04](04-admin-console.md) | ADM-02, FND-11 | Normal | Agent | Done |
| ADM-06 | Routing, kill switch, prices | [04](04-admin-console.md) | FND-08, FND-10 | Normal | Agent | Done |
| ADM-07 | Growth | [04](04-admin-console.md) | ADM-02, FND-07 | Normal | Agent | Done |
| FND-17 | Retire old gateways, consolidate the key | [01](01-foundation-hosted-api.md) | MAC-05, AND-03, WEB-02 | Normal | Both | Review |

## 15 December: founding-user launch

| ID | Title | Depends on | Owner | Status |
|---|---|---|---|---|
| LCH-01 | Founding launch on macOS and Android | MAC-01 to MAC-09, AND-01 to AND-11, ADM-01 to ADM-03, FND-17, FND-19, WEB-01 to WEB-05 | Founder | Todo |

**LCH-01 checklist:** all Critical and High items in doc 04 are `Fixed` or `Not affected`; Razorpay in live mode with a ₹10 real top-up and refund tested end to end; kill switch tested; latency results recorded in doc 07; 25 users approved and ₹100 founding credit loaded through ADM-03; downloads live; support email monitored.

## 15 December to 15 January: Windows, videos, follow-ups

| ID | Title | Doc | Depends on | Complexity | Owner | Status |
|---|---|---|---|---|---|---|
| WIN-01 | Scaffold, conventions, CI | [05](05-windows-rebuild.md) | none (can start any time) | Normal | Agent | Done |
| WIN-02 | Core: API client, auth, state machine | [05](05-windows-rebuild.md) | WIN-01, FND-11, FND-13, FND-14 | High | Agent | Done |
| WIN-03 | Global hotkey | [05](05-windows-rebuild.md) | WIN-01 | High | Both | Done |
| WIN-04 | Audio capture and encoding | [05](05-windows-rebuild.md) | WIN-01, FND-04 | Normal | Both | Done |
| WIN-05 | Pill window | [05](05-windows-rebuild.md) | WIN-01, MAC-07, DSN-01 | Normal | Both | Done |
| WIN-06 | Context capture and text insertion | [05](05-windows-rebuild.md) | WIN-01 | High | Both | Done |
| WIN-07 | Hub window, theme, Record, History, Dictionaries | [05](05-windows-rebuild.md) | WIN-02, DSN-01, MAC-03 | Normal | Agent | Done |
| WIN-08 | Settings, Wallet, Help, onboarding, tray | [05](05-windows-rebuild.md) | WIN-07 | Normal | Agent | Done |
| WIN-09 | Local storage and privacy | [05](05-windows-rebuild.md) | WIN-02 | Normal | Agent | Done |
| WIN-10 | Parity harness and performance validation | [05](05-windows-rebuild.md) | WIN-03 to WIN-09 | Normal | Both | Review |
| WIN-11 | Packaging, signing, updates | [05](05-windows-rebuild.md) | WIN-10, Q-04 | Normal | Both | Review |
| VID-02 | Hero loop | [06](06-landing-page-and-videos.md) | VID-01, MAC-03, MAC-07 | Normal | Agent | Done |
| VID-03 | Feature loops | [06](06-landing-page-and-videos.md) | VID-02 | Normal | Agent | Done |
| VID-04 | Vertical cuts | [06](06-landing-page-and-videos.md) | VID-03 | Normal | Agent | Done |
| VID-05 | Final encode and hand-off | [06](06-landing-page-and-videos.md) | VID-04 | Normal | Agent | Done |
| WEB-06 | Embed the videos | [06](06-landing-page-and-videos.md) | VID-05, WEB-02 | Normal | Agent | Done |
| MAC-10 | Encrypt local history | [02](02-macos-hosted-and-rebrand.md) | MAC-02 | Normal | Agent | Done |

## 15 January 2027: public-launch decision

| ID | Title | Depends on | Owner | Status |
|---|---|---|---|---|
| LCH-02 | Public-launch decision | LCH-01, WIN-11, WEB-06 | Founder | Todo |

**LCH-02 criteria (from the council):** at least 10 of the 25 founding users topped up again on their own; NFR-01 met for 7 consecutive days on every shipped platform; gross margin per paid minute at or above the floor in admin economics; free-minute spend inside its caps; clip results reviewed. If the repeat top-up test fails, do not open sign-up; return to pricing and product with the data.

## Founder action summary

| When | Action | Unblocks |
|---|---|---|
| This week | Link the Supabase CLI and pull the schema; apply the lockdown migration after review | FND-01, FND-02 |
| This week | Rename the Vercel project to `svaram-web`, set root to `web/svaram`, add `SUPABASE_SECRET_KEY` | FND-03 |
| This week | Supply 20 recordings for the format spike and score the 200-clip blind test | FND-04, FND-05 |
| This week | Business details and legal wording approval; start Razorpay KYC | WEB-01, FND-15 |
| By 9 Nov | Answer Q-01 (domain), Q-02 (wallet conversion), Q-05 (Razorpay state) | WEB-05, FND-06, FND-15 |
| By 23 Nov | Apple Developer membership (Q-03) | MAC-09 |
| By 1 Dec | Android release keystore | AND-10 |
| 14 Dec | Delete Edge Functions, remove the Supabase AI key secret, move the domain, rotate the AI key | FND-17 |
| By 1 Jan | Windows signing route (Q-04); PC checks for WIN tickets as they reach Review | WIN-03 to WIN-11 |
