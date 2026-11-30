# Svaram Backend

The hosted side of Svaram: a Next.js 16 app on Vercel (project `svaram-admin-console`, region `bom1`, Node.js 24). Its main job is the **Svaram Cloud** Gemini proxy that the macOS app uses by default, so the app ships without an API key. The same app also holds the earlier marketing, account and admin pages and the Supabase-backed `/api/v1` routes, which are kept for the planned sign-up and approval flow.

This folder is self-contained: `cd backend` installs, tests, builds and deploys without touching sibling folders.

## How a dictation flows

```text
macOS app ──HTTPS──▶ /api/v1/gemini/* (Vercel bom1, Node.js) ──HTTPS──▶ Gemini API (gemini-3.5-flash-lite)
              X-Svaram-Client-Key                 server GEMINI_API_KEY
              ◀────────── SSE stream passed through unchanged ◀──────────
```

The proxy never stores audio, prompts or output. It writes one metadata line per request to the Vercel logs (see [Observability](#observability)).

## Gemini proxy

Base URL: `https://svaram-admin-console.vercel.app/api/v1/gemini`. All four routes in `app/api/v1/gemini/` share one guard, `lib/server/gemini-proxy.ts`.

### Client contract

| Method | Path | Notes |
| :--- | :--- | :--- |
| `HEAD` | `/models?pageSize=N` | Connection prewarm. Answered by the proxy itself; never calls Gemini. |
| `GET` | `/models?pageSize=N` | Lists models. `pageSize` is an integer from 1 to 1000. |
| `POST` | `/models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse` | JSON body (max 8 MB), streamed back as SSE. |
| `GET` | `/health` | Local health check. |
| `POST` | `/stream` | Legacy alias for the stream call. Same guard; only `gemini-3.5-flash-lite`. |

Request order inside the guard: rate limit, then exact path, method, query and model match, then caller check, then the upstream call to a URL built from constants. Everything outside the contract is rejected before Gemini is called.

| Status | `error.status` | When |
| :--- | :--- | :--- |
| 400 | `INVALID_ARGUMENT` | Unknown query parameter, bad `pageSize`, missing `alt=sse`, body not a JSON object |
| 401 | `UNAUTHENTICATED` | `SVARAM_CLIENT_KEY` is set and `X-Svaram-Client-Key` is missing or wrong |
| 403 | `PERMISSION_DENIED` | Any model other than `gemini-3.5-flash-lite` |
| 404 | `NOT_FOUND` | Any other path (`files`, `cachedContents`, `generateContent`, ...) |
| 405 | `METHOD_NOT_ALLOWED` | Wrong method for the path |
| 413 / 415 | `INVALID_ARGUMENT` | Body over 8 MB / not `application/json` |
| 429 | `RESOURCE_EXHAUSTED` | Rate limit hit (`Retry-After` is set) |
| 500 / 502 | `INTERNAL` / `BAD_GATEWAY` | Server key missing / Gemini unreachable |

Errors use Gemini's own shape, `{"error":{"code","message","status"}}`, so the client parses proxy and Gemini errors the same way. Gemini's own errors (for example quota) pass through with their status.

### Headers the client sends

- `X-Svaram-Client-Key: <key>`: required whenever `SVARAM_CLIENT_KEY` is set on the server, compared in constant time. When the variable is unset the check is skipped, so older builds keep working during a rollout.
- `x-goog-api-key: <user key>` (optional): the request uses that key instead of the server key and skips the client-key check. The allowlist still applies.
- `User-Agent: Svaram/<version> (macOS; arm64)`.

### Rate limit

60 requests per IP per 60-second fixed window across all proxy routes, `HEAD` prewarms included. Responses carry `X-RateLimit-Limit` and `X-RateLimit-Remaining`. The counter lives in memory per function instance, so it is best-effort; for a hard global limit add a Vercel Firewall rate-limit rule on `/api/v1/gemini/*`.

### Observability

Each proxy request logs one JSON line, for example:

```json
{"event":"gemini_proxy","route":"stream","method":"POST","status":200,"ms":412,"own_key":false}
```

`ms` is the time until response headers (time to first byte from Gemini). The line never contains keys, IP addresses, or request or response bodies. Filter Vercel runtime logs on `gemini_proxy` to watch error rates and latency.

## Security baseline

- Dependencies: Next.js 16.4, React 19, Zod 4, `@supabase/ssr` 0.12; `npm audit` reports 0 known vulnerabilities. CI fails on any high or critical advisory in production dependencies.
- Secrets: only Vercel environment variables. `.env.local.example` is the sole tracked env file, and its values are blank.
- Response headers on every route: `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`, `X-Frame-Options: DENY`, `Permissions-Policy` (camera, microphone, geolocation off), no `X-Powered-By`. HSTS comes from Vercel.
- CORS: no `Access-Control-Allow-Origin` header, so scripts on other websites cannot read proxy responses, and their JSON POSTs fail the preflight.
- Caching: model lists may be cached privately for 5 minutes; everything else is `no-store`.
- The session proxy (`proxy.ts`, Next.js 16's name for middleware) skips `/api/v1/gemini`, so dictations never wait on a Supabase session lookup.
- Supabase: admin and wallet RPCs run as `SECURITY DEFINER` with a fixed `search_path` and are executable only by `service_role`; clients can edit only `full_name` and `avatar_url` on their profile.

## Environment variables

Copy `.env.local.example` to `.env.local` for local runs. Never commit real values.

| Variable | Used by | Required |
| :--- | :--- | :--- |
| `GEMINI_API_KEY` | Gemini proxy and server pipeline | Yes, for the proxy |
| `SVARAM_CLIENT_KEY` | Gemini proxy caller check | Optional. Set it once shipped app builds send the header |
| `NEXT_PUBLIC_SUPABASE_URL`, `NEXT_PUBLIC_SUPABASE_ANON_KEY` | Supabase auth and pages | For account and admin pages |
| `SUPABASE_SERVICE_ROLE_KEY` (or `SUPABASE_SECRET_KEY`) | Server-side Supabase RPCs | For `/api/v1` data routes |
| `ADMIN_EMAILS` | Admin console guard | For `/admin` |
| `APP_BASE_URL`, `RAZORPAY_KEY_ID`, `RAZORPAY_KEY_SECRET`, `RAZORPAY_WEBHOOK_SECRET` | Wallet top-ups | Only for the archived wallet flow |

Vercel applies a new or changed variable only to deployments created after the change.

## Local development

Requires Node.js 24 (tests load TypeScript directly through Node's type stripping).

```bash
cd backend
npm ci
npm test
npm run typecheck
npm run build
npm run dev
```

| Script | What it does |
| :--- | :--- |
| `npm test` | `node --test` over `tests/*.test.mjs` with a mocked upstream (16 proxy tests) |
| `npm run typecheck` | `tsc --noEmit` |
| `npm run audit` | `npm audit --omit=dev --audit-level=high` |
| `npm run build` | Production build (`next build`) |

With `npm run dev` running, try `curl -I "http://localhost:3000/api/v1/gemini/models?pageSize=1"`.

## CI and deploy

- `.github/workflows/backend.yml` runs `npm ci`, the audit, typecheck, tests and build on every pull request and every push to `main` that touches `backend/`.
- Vercel builds this folder (Root Directory `backend`). Pull requests get preview deployments, which sit behind Vercel Authentication; pushes to `main` deploy to production.
- `vercel.json` pins `regions: ["bom1"]`, a 60 s `maxDuration` for API routes and 120 s for the Gemini routes.
- Roll back by promoting the previous production deployment in Vercel (Deployments, then Promote), or with `vercel rollback`.

After a deploy, check that:

1. `HEAD /models?pageSize=1` returns `200`.
2. `POST /models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse` streams `data:` lines.
3. Another model returns `403` and another path returns `404`.
4. With `SVARAM_CLIENT_KEY` set, a request without the header returns `401`.
