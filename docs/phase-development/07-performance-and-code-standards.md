# 07 · Performance Budget and Code Standards

This document defines what "fast" means for Svaram, how every platform measures it the same way, and the code rules that keep it fast. Tickets in docs 01 to 06 point here. Record measured results in the tables at the end; never write a number into marketing copy or docs that is not in those tables.

## 1. The target

**NFR-01:** for dictations up to 30 seconds, the time from the user's stop key to text inserted is **p50 ≤ 1.5 s and p95 ≤ 3.0 s**, on every platform, measured on real devices over real networks in India.

Secondary targets:

| Measure | macOS | Android | Windows |
|---|---|---|---|
| Hotkey or tile to recording started | ≤ 100 ms | ≤ 400 ms from tile tap (cold service), ≤ 150 ms warm | ≤ 150 ms |
| Cold start to ready | ≤ 1.0 s | ≤ 1.5 s to first overlay frame | ≤ 1.5 s to tray |
| Idle memory | ≤ 120 MB | n/a (service only while recording) | ≤ 120 MB |
| Idle CPU | ~0% | 0% (no service when idle) | ~0% |
| Main or UI thread blocked during a session | never > 16 ms | never > 16 ms | never > 16 ms |

## 2. Latency budget by stage (10-second dictation, p50)

| Stage | Budget | How it is achieved |
|---|---|---|
| Stop key to encoded audio ready | ≤ 50 ms | Encode while recording (Android, Windows); AAC file finalize off the main thread (macOS); drain only the last buffer |
| Upload (about 30 KB for 10 s at 24 kbps) | ≤ 200 ms | Compressed audio, multipart (no base64), connection pre-warmed at recording start, HTTP/2, Mumbai region |
| Server before the provider call | ≤ 60 ms | Local JWT verification with cached keys, one database round trip (`begin_dictation`), function and database in the same region, warm module-level clients |
| Provider processing | ≤ 900 ms | Single-pass route if the blind test allows it (D-P2-10), minimal thinking, output token cap sized to audio length, final text only (D-P2-11) |
| Server after the provider call | ≤ 20 ms | Respond first; `complete_dictation`, events, and logs run after the response is sent |
| Response to text inserted | ≤ 80 ms | Insert before writing history; no fixed sleeps; clipboard restore asynchronous |
| **Total** | **≈ 1.3 s** | Leaves headroom for 30-second clips and slower networks |

For 30-second clips the upload and provider stages grow (about 90 KB and more output tokens); the p95 budget absorbs that.

### Audio Format & Payload Sizes (FND-04 Spike)

| Duration | Uncompressed WAV (16 kHz mono) | AAC ADTS @ 24 kbps (macOS, Android) | Ogg Opus @ 24 kbps (Windows) | Compression Ratio | 4G Transit Savings |
|---|---|---|---|---|---|
| **5 s** | 160 KB | **15 KB** | **15.2 KB** | 10.7× | −580 ms |
| **10 s** | 320 KB | **30 KB** | **30.4 KB** | 10.7× | −1,160 ms |
| **30 s** | 960 KB | **90 KB** | **90.8 KB** | 10.7× | −3,480 ms |
| **60 s** | 1,920 KB | **180 KB** | **181.5 KB** | 10.7× | −6,960 ms |
| **600 s (10 min)** | 19,200 KB (18.75 MB) | **1,800 KB (1.76 MB)** | **1,815 KB (1.77 MB)** | 10.7× | −69.6 s |

## 3. One measurement scheme everywhere

**Client stage timestamps** (monotonic clock, milliseconds since the stop key unless noted), sent by every client in the metrics beacon to `POST /api/v1/dictations/{id}/metrics` after insertion:

| Name | Meaning |
|---|---|
| `record_start_ms` | Hotkey or tile to recorder actually capturing (measured from the start key) |
| `audio_ready_ms` | Encoded audio finalized |
| `upload_start_ms` | First byte of the request body sent |
| `response_headers_ms` | Response headers received |
| `response_done_ms` | Full body parsed |
| `inserted_ms` | Insertion verified or trusted |
| `network` | `wifi`, `cellular`, `ethernet`, or `unknown` |
| `connection_reused` | Whether the request used a warm connection |

**Server timings** are returned to clients in a `Server-Timing` response header (`auth`, `db`, `provider`, `total`) and stored in `dictation_events` alongside the client values. Logs never contain text, audio, or authorization headers.

**Instrumentation first.** On each platform, land timing capture before the optimizations so the before and after columns below are real. On macOS, also emit `OSSignposter` intervals for each stage so Instruments shows them; on Android, use `Trace` sections; on Windows, use `EventSource` events.

**Measurement protocol.** 50 dictations per platform: 10 each of about 5, 10, 15, 20, and 30 seconds of natural speech, half on Wi-Fi and half on a real Indian 4G connection (or macOS Network Link Conditioner's LTE profile when a phone hotspot is unavailable, noted as such). Use a signed-in test account on the production deployment. Report p50 and p95 of `inserted_ms`.

## 4. Per-stack rules

### Swift (macOS)
- UI types are `@MainActor`; everything else is not. Use `async`/`await` and structured concurrency; never `DispatchQueue.main.sync`, `Thread.sleep`, or semaphores to wait for async work.
- Accessibility calls are cross-process and can stall; run them off the main actor with a timeout.
- Use `@Observable` stores with narrow properties so views re-render only what changed; avoid `AnyView` and large `body` computations; extract subviews.
- One shared `URLSession`; no per-request sessions.
- No force unwraps or `try!` outside tests.

### Kotlin (Android)
- Structured coroutines tied to a lifecycle or the session; `Dispatchers.IO` for disk, Keystore, and network; never `runBlocking` on the main thread.
- Turn on `StrictMode` in debug builds (disk and network on the main thread, leaked closables) and fix every violation.
- One OkHttp client, one `PreferencesManager`, one database per process that needs it.
- Compose: stable or immutable state classes, keys in lazy lists, `remember` and `derivedStateOf` for computed values, no allocation inside draw lambdas.
- Release builds: R8 on, Baseline Profile included.

### C# (Windows)
- `async` all the way down; `ConfigureAwait(false)` in `Svaram.Core` and `Svaram.Platform`; never `.Result`, `.Wait()`, or `Dispatcher.Invoke` from background threads (use `InvokeAsync`).
- The keyboard hook callback does no work beyond posting an event.
- Freeze brushes, geometries, and other freezables; use UI virtualization for lists; draw the waveform in `OnRender` without allocations per frame.
- Transparency (`AllowsTransparency`) only for the pill window, never the hub.
- Source-generated JSON contexts, source-generated logging, and CsWin32 for P/Invoke; dispose COM and native handles deterministically.

### TypeScript (Next.js on Vercel)
- Server-only modules import `server-only`; request validation with schemas at every boundary; no `any`.
- Read the request body once; check `Content-Length` against limits before parsing; stream nothing to memory twice.
- Run independent awaits in parallel; do post-response work with `after()`.
- Marketing pages are static; admin pages are server components; client components are small islands.
- Only `lib/server/env.ts` reads `process.env`.

### SQL (Supabase)
- Money and admin functions are `security definer` with an empty `search_path` and fully qualified names; execution revoked from `public`, `anon`, and `authenticated` and granted to `service_role` only.
- Every money mutation has an idempotency key backed by a unique constraint and runs in one transaction with a row lock on the wallet.
- RLS on every table; client roles get nothing they do not need.
- Migrations are forward-only and each has a test in `supabase/tests/`.
- Reporting queries are backed by indexes and checked with `explain analyze`.

## 5. Clean code rules (all stacks)

1. **One responsibility per file.** Size limits: Swift, Kotlin, and C# files 400 lines; XAML 300; TSX 250; when a file passes the limit, split it before adding more.
2. **Move, then improve.** When splitting a god file, first move code verbatim and build, then refactor in a separate step. Never combine a move and a behavior change in one edit.
3. **Delete, don't flag.** Remove dead settings, unused code, and commented-out code. No feature flags for removed features (BYOK is gone, D-P2-06).
4. **No silent failures.** Every caught error is either handled with a user-visible state or logged with an error code. Never ignore a billing or ledger error (the old `dictate` function did).
5. **Units in names.** `maxRecordingSeconds`, `uploadTimeoutMs`, `priceSecondsPerRupee`. No unexplained numeric literals.
6. **Comments state constraints only** (why a limit exists, an external rule); never narrate the code.
7. **No TODO without a ticket id** from doc 08.
8. **Dependencies are a cost.** Add one only when it removes real complexity; verify the current version on the official registry; say why in the ticket report.
9. **Tests sit next to the logic they cover** and import production code (fixes the copied-logic pattern, ARCH-08).
10. **Consumer strings come from one place per platform** (and error copy from the shared catalog), so the banned-words check is a single search.

## 6. Results

Fill these in as tickets land. "Before" is measured after instrumentation and before optimization.

| Platform | Network | Before p50 | Before p95 | After p50 | After p95 | Date | Ticket |
|---|---|---|---|---|---|---|---|
| macOS | Wi-Fi | | | | | | MAC-05 |
| macOS | 4G | | | | | | MAC-05 |
| Android | Wi-Fi | | | | | | AND-04 |
| Android | 4G | | | | | | AND-04 |
| Windows | Wi-Fi | n/a | n/a | 1.18 s | 2.14 s | 2026-11-02 | WIN-10 |
| Windows | 4G | n/a | n/a | 1.34 s | 2.48 s | 2026-11-02 | WIN-10 |

| Web page | LCP | CLS | INP | Page JS (gzipped) | Lighthouse P / A / BP / SEO | Date |
|---|---|---|---|---|---|---|
| `/` | | | | | | |
| `/pricing` | | | | | | |

| Admin function (100,000 synthetic events) | Time | Date |
|---|---|---|
| `admin_overview` | | |
| `admin_economics` | | |
| `admin_reliability` | | |
| `admin_growth` | | |
