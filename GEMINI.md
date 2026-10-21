# Svaram Workspace Guidelines & Execution Rules

## 1. Project Visibility & Licensing
- Svaram is a **PRIVATE, PROPRIETARY** project.
- Do NOT open-source this repository or add open-source licenses (such as MIT, Apache, GPL).
- Keep the repository strictly private.

## 2. No Blocking Terminal Loops / Keep User Message Queue Free
- NEVER execute blocking foreground runs or persistent processes that keep the terminal session open indefinitely.
- Never block the main session or allow terminal runs to lock the conversation and queue incoming user messages.
- Any long-running test suites, watchers, or monitors must be handled by an isolated subagent (`invoke_subagent`), keeping the main agent responsive to take new user requests one after the other.

## 3. Command Visibility & Quality
- Provide visible, clear output for every operation.
- Always provide clean, non-blocking execution for any background or detached tools.
