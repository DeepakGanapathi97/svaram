# Svaram Common Backend Gateway

A secure, high-performance API gateway and managed AI proxy serving all Svaram platforms (`macOS`, `Windows`, `Android`, and `Web`).

## Features
- **Zero Client API Keys**: Clients never touch Gemini API keys. All inference requests are authenticated using Supabase JWT tokens.
- **Access Control & Approvals**: Validates user status (`pending_approval`, `approved`, `restricted`).
- **Quota & Usage Enforcement**: Tracks dictations, deducts trial requests, and manages wallet balance via Supabase stored procedures.
- **Gemini 3.8 Flash Streaming / REST**: Ultra-fast voice transcription and style polishing.

## Endpoints
- `GET /api/health`: Healthcheck & version metadata.
- `POST /api/transcribe`: Authenticated voice-to-text proxy (`Bearer <token>`).

## Running Locally
```bash
bun install
bun run dev
```
