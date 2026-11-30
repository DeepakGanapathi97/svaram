# Svaram Backend

Next.js 14 (App Router) app deployed to Vercel project `svaram-admin-console` in region `bom1`. It serves the Gemini proxy that the macOS app calls by default, plus the earlier marketing, account and admin pages and the Supabase-backed `/api/v1` routes.

This folder is self-contained: `cd backend` installs, tests, builds and deploys without touching sibling folders.

## Gemini proxy

Base URL: `https://svaram-admin-console.vercel.app/api/v1/gemini`. The routes in `app/api/v1/gemini/` run on the edge runtime and share one guard, `lib/server/gemini-proxy.ts`.

### Client contract

| Method | Path | Notes |
| :--- | :--- | :--- |
| `HEAD` | `/models?pageSize=N` | Connection prewarm. Answered by the proxy itself; never calls Gemini. |
| `GET` | `/models?pageSize=N` | Lists models. `pageSize` is an integer from 1 to 1000. |
| `POST` | `/models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse` | JSON body (max 8 MB), streamed back as SSE. |
| `GET` | `/health` | Local health check. |
| `POST` | `/stream` | Legacy alias for the stream call. Same guard; only `gemini-3.5-flash-lite`. |

Everything else is rejected before any upstream call: other paths `404`, other models `403`, wrong methods `405`, unknown query parameters or a missing `alt=sse` `400`, non-JSON bodies `415`/`400`, oversized bodies `413`. Errors use Gemini's shape: `{"error":{"code","message","status"}}`. Upstream URLs are built from constants, and a `key` query parameter is dropped.

Headers the client sends:

- `X-Svaram-Client-Key: <key>`: required when `SVARAM_CLIENT_KEY` is set on the server (compared in constant time). Missing or wrong returns `401 UNAUTHENTICATED`. When the variable is unset the check is skipped, so builds without the header keep working.
- `x-goog-api-key: <user key>` (optional): the request uses that key instead of the server key and skips the client-key check. The allowlist still applies.
- `User-Agent: Svaram/<version> (macOS; arm64)`.

### Rate limit

60 requests per IP per 60-second fixed window, across all proxy routes, including `HEAD` prewarms. Over the limit returns `429 RESOURCE_EXHAUSTED` with `Retry-After`. Responses carry `X-RateLimit-Limit` and `X-RateLimit-Remaining`. The counter lives in memory per edge instance, so it is best-effort. For a global limit, add a Vercel Firewall rate-limit rule on `/api/v1/gemini/*`.

The middleware skips `/api/v1/gemini`, so proxy calls never wait on a Supabase session lookup.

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

## Local run

Requires Node.js 22.18 or later (tests load TypeScript directly).

```bash
cd backend
npm ci
npm test
npm run build
npm run dev
```

`npm test` runs `tests/gemini-proxy.test.mjs` with `node --test` and mocked upstream calls. With `npm run dev`, try `curl -I "http://localhost:3000/api/v1/gemini/models?pageSize=1"`.

## Deploy

The Vercel project builds this folder when its Root Directory is `backend`. `vercel.json` pins `regions: ["bom1"]` and a 60 s `maxDuration` for API routes. Pushes to `main` create production deployments; manual deploys use `vercel --prod` from this folder.

After a deploy, check that:

1. `HEAD /models?pageSize=1` returns `200`.
2. `POST /models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse` streams `data:` lines.
3. Another model returns `403` and another path returns `404`.
4. With `SVARAM_CLIENT_KEY` set, a request without the header returns `401`.
