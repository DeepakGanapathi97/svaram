# Agent Guide

Svaram is a proprietary, cross-platform voice-to-text app (macOS and Android, Windows planned) that is moving from bring-your-own-key to a hosted prepaid wallet for India.

**Read [`docs/README.md`](docs/README.md) first.** It indexes the PRD, architecture, design system, and the living issue register.

Non-negotiables:

1. Read the [gotchas](docs/04-security-and-known-issues.md#agent-and-developer-gotchas) before your first change. In short: the macOS path is `macOS/` (not `macos/`); `build_app.sh` installs into `/Applications`; `--validate-ui` writes to real user data; tests don't import production code; the database schema isn't in git yet.
2. Never print, log, or commit secrets (`web/admin-console/.env.local`, `.vercel/`, any `.env`).
3. Never run `git checkout -- .`, `git stash`, `git clean`, or `git reset --hard` without asking. The maintainer often has large uncommitted changes.
4. No model or vendor names in user-facing UI or API responses ([UI/UX §9.2](docs/03-ui-ux-design-system.md#92-banned-words-and-phrases-in-consumer-ui)).
5. Money and billing logic lives on the server, in `service_role`-only SQL functions with idempotency keys ([Architecture §6](docs/02-system-architecture.md#6-wallet-ledger-and-billing)).
6. When you find or fix an issue, update [`docs/04-security-and-known-issues.md`](docs/04-security-and-known-issues.md) in the same change.
7. Don't run blocking or infinite terminal loops. Use bounded commands.
