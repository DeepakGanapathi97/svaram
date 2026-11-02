# Svaram Documentation

Start here. This folder is the source of truth for product, architecture, design, and known issues. It is written so that a new developer **or an AI coding agent** can make safe changes without tribal knowledge.

## Documents

| # | Document | Read it when you are… | Kind |
|---|---|---|---|
| 00 | [Assessment, November 2026](00-assessment-2026-11.md) | Getting the big picture: scores, viability verdict, top 10 actions | Snapshot (do not update) |
| 01 | [Product Requirements (PRD)](01-product-requirements.md) | Building any user-facing feature, pricing, trial, wallet, or roadmap item | Living |
| 02 | [System Architecture & Tech Stack](02-system-architecture.md) | Touching the backend, API, auth, payments, model routing, or client structure | Living |
| 03 | [UI/UX Guidelines & Design System](03-ui-ux-design-system.md) | Changing any screen, copy, color, the pill, or onboarding | Living |
| 04 | [Security, Flaw Checks & Known Issues](04-security-and-known-issues.md) | Before **any** change, and whenever you find or fix a bug | Living register |
| — | **[Phase 2 development plan](phase-development/README.md)** | Implementing the hosted wallet, landing page, admin console, macOS/Android cut-over, or the Windows rebuild (Nov 2026 – Jan 2027) | Living plan |

Older and supporting docs:

| Document | Status |
|---|---|
| [architecture-macos.md](architecture-macos.md) | Research notes on how Wispr Flow-class apps work on macOS. Useful background; not a spec. |
| [smart-contextual-polishing.md](smart-contextual-polishing.md) | Feature notes from the BYOK era. Pricing and latency claims are superseded by docs 01 and 02. |
| [phase-two-handoff.md](phase-two-handoff.md) | Historical handoff. Several claims are stale (see DOC-01). |
| [releases/](releases/) | Release notes per version. |
| [skills/macos-release-publisher/SKILL.md](skills/macos-release-publisher/SKILL.md) | Agent skill for publishing macOS releases. |

## Source-of-truth order

When sources disagree, trust them in this order, and fix the lower one in the same PR:

1. **The code** on `main`, plus the production database once its schema is in git.
2. **[04-security-and-known-issues.md](04-security-and-known-issues.md)**, which records where code and intent diverge.
3. **[phase-development/](phase-development/README.md)** for anything this phase will change (hosting, ledger, clients, landing, admin). It supersedes older target sections in docs 01 and 02 where they disagree.
4. **Docs 01-03.** Where they describe the *target* state, the text says so (sections marked *Proposed* or *target*).
5. Older docs, READMEs in subfolders, and the landing page.

## Agent quick start

1. Read the [gotchas](04-security-and-known-issues.md#agent-and-developer-gotchas). Fourteen items, about two minutes, and they will save you hours.
2. If you are implementing Phase 2 work, read the [agent operating guide](phase-development/00-agent-operating-guide.md) and pick a ticket from the [task board](phase-development/08-task-board.md).
3. Find your area in the repo map below, then read the matching section of doc 02 or 03.
4. Before changing request or response shapes, billing, or prompts, check [phase-development/01](phase-development/01-foundation-hosted-api.md) (the `/api/v1` contract), not the Cloud Run sketch in Architecture §5.
5. Reference requirement and issue IDs (`FR-WAL-04`, `SEC-07`, `UX-02`, `FND-11`) in commits and PRs.
6. When you finish, update doc 04 for any issue you found or fixed, and any doc whose statements your change made false.

### Repo map

| Path | What it is | Build or check |
|---|---|---|
| `macOS/` | SwiftPM macOS app (SwiftUI + AppKit). **Capital `OS`.** `Package.swift` is at the **repo root**. | `swift build` from the repo root (outside the agent sandbox). `./build_app.sh` also **installs into /Applications and relaunches**. |
| `Android/` | Kotlin + Compose app (`:main` + `:accessibility` processes) | `cd Android && ./gradlew assembleDebug` |
| `backend/` | TypeScript (Bun/Express) gateway. **Retired in FND-17**; do not extend. | — |
| `web/svaram/` | Unified Next.js app (admin console, landing, account, `/api/v1`). | `cd web/svaram && npm i && npm run build` |
| `web/landing-page/` | Static marketing site. **Ported then deleted in WEB-02 / FND-17.** | Open `index.html` |
| `Windows/` | Rebuild planned (WPF on .NET 10). See [phase-development/05](phase-development/05-windows-rebuild.md). | — |
| `videos/` | HyperFrames compositions. **Gitignored today**; VID-01 brings sources under version control. | — |
| `tests/` | JS e2e spec (doesn't exercise production code yet; see ARCH-08) | — |
| `docs/` | You are here | — |
| `docs/phase-development/` | Phase 2 implementation plan (tickets FND, MAC, AND, ADM, WIN, WEB, VID, LCH) | — |

### Conventions

- **IDs:**
  - `FR-*`, `NFR-*`, `D-*` for the PRD.
  - `ADR-*` for architecture decisions.
  - `UX-*` for design work.
  - `SEC-*`, `BUG-*`, `ARCH-*`, `DOC-*` for issues.
  - `FND-*`, `MAC-*`, `AND-*`, `ADM-*`, `WIN-*`, `WEB-*`, `VID-*`, `DSN-*`, `LCH-*` for Phase 2 tickets.

  IDs are never reused or renumbered.
- **Units:** seconds for usage, paise for money, OKLCH for colors (hex is derived).
- **Naming in UI:** never name models or vendors (see [UI/UX §9.2](03-ui-ux-design-system.md#92-banned-words-and-phrases-in-consumer-ui)).
- **Secrets:** never commit or print them. `.env.local` and `.vercel/` are gitignored and must stay that way.
- **Diagrams:** Mermaid, inline in Markdown, so they render on GitHub and diff cleanly.

## Keeping docs alive

- A PR that changes behavior described in docs 01-04 must update those docs in the same PR.
- New architecture decisions get an ADR row in [02 §15](02-system-architecture.md#15-architecture-decision-records).
- The next full review creates `00-assessment-YYYY-MM.md`. Don't edit old assessments.
