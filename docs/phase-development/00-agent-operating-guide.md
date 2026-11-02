# 00 · Agent Operating Guide (for Gemini 3.8 Flash)

This guide tells the coding agent how to execute the tickets in this folder. It is written for Gemini 3.8 Flash running in Antigravity or a similar IDE agent, but any agent can follow it. Read it fully once per session.

## 1. Why this guide exists

Fast models do their best work when the task is small, explicit, and self-checking. They do their worst work when they guess at APIs, rewrite whole files, or carry assumptions from one task to the next. Every rule below exists to keep each change small, grounded in the real code, and verified before it is reported.

## 2. Non-negotiable rules (restate these in your plan for every ticket)

1. **Paths.** The macOS app lives in `macOS/` (capital OS). Android in `Android/`. The unified web app will live in `web/svaram/` after FND-03. Windows in `Windows/`.
2. **Secrets.** Never print, log, paste, or commit a secret. Never open `.env`, `.env.local`, or anything in `.vercel/`. Refer to environment variables by name only. When a ticket needs a secret set, write a **Founder action** line telling Deepak which variable to set and where, and stop.
3. **Git safety.** Never run `git checkout -- .`, `git stash`, `git clean`, `git reset --hard`, or force pushes. Do not create branches or commits unless the founder asks in this session. The working tree often holds large uncommitted changes.
4. **No vendor or model names** in any consumer-facing UI, copy, error message, or API response. Internal admin pages and server logs may name models.
5. **Money logic lives on the server**, inside Postgres functions that only `service_role` can execute, with idempotency keys. Clients display balances; they never compute or change them.
6. **Update the issue register.** When you find or fix an issue, update [`docs/04-security-and-known-issues.md`](../04-security-and-known-issues.md) in the same change, using the next free ID.
7. **Bounded commands only.** No infinite loops, no `log stream` without a timeout, no watchers left running. Background long builds.
8. **`build_app.sh` installs into `/Applications` and relaunches Svaram.** To check that macOS compiles, run `swift build` from the **repo root** instead (`Package.swift` lives at the root and points at `macOS/Sources/Svaram`).
9. **Never write test or sample data into real user locations** (lesson from SEC-22 and BUG-06). Fixtures go in temp directories or `#if DEBUG` code.

## 3. The ticket loop

Work one ticket per session. A ticket is "done" only when every step below is complete.

### Step 1: Load context (read, do not edit)
- Read the ticket section in its workstream document, including **Files**, **Change**, **Acceptance**, and **Verify**.
- Open every file listed under **Files**. For files over 400 lines, read the specific line ranges cited and search for the named types or functions rather than reading top to bottom.
- Check the dependencies listed on the [task board](08-task-board.md) are marked done. If not, stop and report.

### Step 2: Write a plan in the chat before editing
The plan must contain:
- The non-negotiable rules from section 2 that apply to this ticket, restated in one line each.
- Each file you will create, modify, move, or delete, with one sentence on why.
- The order of edits, smallest safe step first.
- The exact commands you will use to verify.
- Any assumption you are making. If an assumption concerns money, auth, the database schema, or user data, stop and ask instead.

### Step 3: Edit in small, verifiable steps
- Prefer targeted edits over rewriting files. Never regenerate an entire file to change a few lines.
- **Splitting a large file:** first move code verbatim into the new files with no behavior change, build, and only then refactor. Do these as two separate passes.
- **Keep each ticket under about 400 changed lines.** If it will be larger, split it, note the split on the task board, and finish the first part.
- Re-read each file after editing it to confirm the edit landed where intended and nothing else changed.
- Delete dead code you replace. Do not leave commented-out blocks, `TODO` stubs, or placeholder implementations.

### Step 4: Ground every API you use
Fast models sometimes invent method names, flags, or package versions. Before using any library or platform API:
- Check the version actually installed (lockfiles: `package-lock.json` or `bun.lock`, `Package.resolved`, Gradle files, `.csproj`).
- Confirm the API exists in that version: search the dependency's source or type definitions in the repo, or the official documentation. If you cannot confirm it, say so in the report and choose an API you can confirm.
- For "latest version" decisions (Next.js, .NET SDK, NuGet packages, AndroidX), query the registry (`npm view <pkg> version`, NuGet search, Maven Central) instead of relying on memory, and record the version you chose in the ticket report.
- Today's date matters for versions and support windows. Use the system date, not your training cutoff.

### Step 5: Verify
Run the ticket's **Verify** commands and paste a short summary of the results. Use these defaults when a ticket does not say otherwise:

| Area | Verify |
|---|---|
| Web (`web/svaram`) | `npm run typecheck`, `npm run lint`, `npm test`, `npm run build` |
| Database | `supabase db lint` and the ticket's SQL checks against a local or branch database. Never run untested SQL against production. |
| macOS | `swift build` from the repo root, then `swift test` from the repo root once MAC-01 lands |
| Android | `cd Android && ./gradlew :app:testDebugUnitTest :app:assembleDebug` |
| Windows | CI build (`.github/workflows/windows.yml`) plus a **Founder action** to run it on the Windows PC |

If a check fails twice for the same reason after two different fixes, stop and report what you tried.

### Step 6: Update docs
- Tick the ticket on the [task board](08-task-board.md) (status column) and note any split or follow-up ticket.
- Update doc 04 for any issue found or fixed, doc 01, 02, or 03 for any behavior they describe that you changed, and this folder for anything now inaccurate.

### Step 7: Report
End with this exact structure:
1. **Outcome:** done, partly done (what remains), or blocked (why).
2. **Changes:** each file with one line on what changed.
3. **Verification:** commands run and results.
4. **Founder actions:** anything Deepak must do (set a variable, click a dashboard setting, test on a device).
5. **Risks or follow-ups:** with ticket IDs if you created new ones.

## 4. Stop and ask when

- The change touches balances, the ledger, prices, refunds, or payment webhooks, and the ticket does not fully specify the behavior.
- You need a secret, a dashboard setting, a signing certificate, or a device you do not have.
- A migration would modify or delete existing production rows.
- The code contradicts this plan in a way that changes the design (for example, a table already exists with a different shape). Report the contradiction instead of choosing.
- A ticket asks for something the platform does not allow (for example, a permission Google Play forbids).

## 5. Thinking effort

If your harness exposes a thinking or reasoning level, use the high level for tickets marked **Complexity: High** on the task board (ledger, billing, auth, hooks, insertion, refactors of files over 1,000 lines) and the default level for the rest. Planning and verification deserve more effort than typing.

## 6. Context management

- Load only the files a ticket names, plus files you discover are direct dependencies. Do not load whole folders.
- When a file is very large (`HubWindowView.swift` is 2,259 lines, `AppState.swift` 1,149), work from search results and cited line ranges.
- Do not carry assumptions between tickets. Re-read the current file state at the start of each ticket, because the founder may have edited it.
- Keep the plan and the report in the chat. Do not create scratch files in the repo.

## 7. Style rules for code you write

- Match the surrounding code: naming, file layout, error handling, and comment density.
- Comments explain constraints the code cannot show (an OS quirk, a billing rule, a timing requirement). Never write comments that narrate the next line or explain why your change is correct.
- One responsibility per file. Target under 400 lines per source file. New UI screens get their own file.
- Errors are typed and handled. No empty `catch` blocks, no `try?` that silently swallows a failure the user should see.
- No magic numbers for timings, limits, or prices. Name them in one constants location per module, and prices only on the server.
- See [07 · Performance and code standards](07-performance-and-code-standards.md) for per-stack rules.

## 8. Glossary for the agent

| Term | Meaning |
|---|---|
| Unified web app | The Next.js project at `web/svaram/` serving landing, account, admin, and API. |
| Route (model route) | A row in `model_routes` naming the provider models and prompt version used for a mode. Single-pass sends audio to one model that returns final text. Two-pass transcribes first, then rewrites. |
| Trial bucket, paid bucket | The two balances in seconds in each wallet. Usage spends trial first. |
| Free-minute budget | The monthly rupee caps on compute spent for trial, referral, and fallback minutes. |
| Founding users | The first 25 users approved by hand, each given ₹100 of credit by the owner. |
| Pill | The floating status capsule shown while recording and processing. |
| Hub | The main app window with tabs. |
