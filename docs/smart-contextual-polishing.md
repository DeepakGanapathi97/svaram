# Svaram Smart Contextual Polishing Architecture (`main` / macOS)

> [!NOTE]
> This specification describes the shipped single-pass `Smart Contextual` pipeline on `main` (Bring Your Own Gemini API Key). Phase 2 managed-wallet SaaS billing lives separately on the hosted Phase 2 release track (`main-copy-2026-11-08`).

## 1. Core Design: Single-Pass Gemini 3.5 Flash-Lite

Rather than running separate ASR + LLM stages or forcing non-trivial prompts into a single rigid template, **Svaram executes audio transcription, intent classification, dynamic persona framing, and context-grounded formatting in one API call** using `gemini-3.5-flash-lite` (`thinkingLevel: "minimal"`, `responseMimeType: "application/json"`, max `8192` output tokens).

### Why Single-Pass XML-Grounded JSON?
1. **Halves Round-Trip Latency:** Eliminates serial ASR -> LLM hops and duplicate prompt setup.
2. **Acoustic & Visual Intent Together:** The model hears pacing, pauses, self-corrections, and emphasis directly from 16 kHz mono audio alongside `ActiveAppContext` (`appName`, `effectiveCategory`, `inferredSurface`, `windowTitle`, `documentName`, `selectedText`, and UTF-16 cursor-balanced `surroundingText`).
3. **Inspectable Original vs Formatted Pairs:** Returning both `original_transcript` and `formatted_text` lets the Hub History card toggle **"See original"** without running a second model call.

---

## 2. Intent-Adaptive Context & Persona Matrix (`SmartPromptBuilder.swift`)

```mermaid
flowchart TD
    A["16 kHz Mono WAV Audio + AX ActiveAppContext"] --> B["Accessibility Sanitization & Browser Surface Routing<br/>(AXSecureTextField redaction + XML escaping)"]
    B --> C["GeminiService.processAudio<br/>(gemini-3.5-flash-lite, responseMimeType: application/json)"]
    C --> D{"Effective Surface / Spoken Intent"}

    D -->|"AI & IDEs / Code Tabs<br/>Quick lookup question"| E["Clean Question<br/>Grounded question, zero headers"]
    D -->|"AI & IDEs / Code Tabs<br/>Short 1-2 line action command"| F["Agent Directive<br/>Crisp command with exact symbols, zero role"]
    D -->|"AI & IDEs / Routine bug fix"| G["Debug Brief<br/>Symptom + Constraints + Verification (Role omitted unless deep/explicit)"]
    D -->|"AI & IDEs / PR or security audit"| H["Code Review<br/>Scope + Audit Criteria (+ selective Role if security/deep audit)"]
    D -->|"AI & IDEs / Deep architecture or explicit 'work as...'"| I["Agent Spec / Architecture Plan<br/>Selective Role + Objective + Constraints + Done"]
    D -->|"Slack, Discord, Teams, Signal, WhatsApp"| J["Chat Message<br/>Natural conversational prose, zero headers"]
    D -->|"Mail, Outlook, Gmail, Spark, Superhuman"| K["Executive Email<br/>Calibrated email prose (respects 'write as...')"]
    D -->|"Notion, Obsidian, Linear, Google Docs, Confluence"| L["Structured Notes / Agent Spec<br/>Clean hierarchy + action items"]

    E --> M["SmartPromptBuilder.parseResponse -> Pill + Cursor Paste"]
    F --> M
    G --> M
    H --> M
    I --> M
    J --> M
    K --> M
    L --> M
```

### Selective Dynamic Context & Role Routing (`SmartPromptBuilder`)
- **Surface-Scoped Prompt Pruning (`PromptSurfaceRoute`):** Before calling Gemini, `SmartPromptBuilder.assessRoutingNeed` scopes instructions to the active surface (`aiAndIDE`, `messaging`, `email`, `notesAndDocs`, or `general`), stripping unrelated IDE/review boilerplate on chat, email, and notes to cut prompt prefill tokens and output latency.
- **Explicit Role Cues (`rolePolicy: .requiredExplicit`):** When the speaker says *"work as this user"*, *"act as..."*, *"review as..."*, or *"reply as..."*, Svaram anchors the prompt with `Role: Work as ...` (plain colon label, zero markdown asterisks) grounded in `<target_context>` without fabricating unstated facts.
- **Selective Deep-Engineering Gate (`rolePolicy: .selective`):** Implicit `Role: Work as ...` framing is invoked ONLY when the task genuinely demands deep domain-specialist or multi-system contextual engineering (architecture design, threat/security audit, distributed/cross-layer diagnosis).
- **Automatic Omission (`rolePolicy: .omit`):** Simple questions, short commands, routine single-issue bug fixes, casual team chat, and standard emails/notes strictly omit `Role:` boilerplate (`detectExplicitRoleRequest` and `detectDeepContextualEngineering` pre-route known-text transforms deterministically).
- **Zero Unauthorized Markdown Stars:** All prompt builders and `SmartPromptBuilder.stripUnauthorizedMarkdownStars` eliminate extraneous `*` and `**` emphasis or bullet stars unless explicitly requested, while preserving code spans, file globs (`*.swift`), SQL, pointers, and math operators.

---

## 3. Accessibility Context Grounding & Privacy (`AccessibilityBridge`)

1. **Passive Untrusted Data Boundary:** Window title, document path, cursor selection, and balanced cursor neighborhood are wrapped in `<target_context trust="untrusted_reference_data">...</target_context>` with `&`, `<`, and `>` XML-escaped (`SmartPromptBuilder.escapeXML`), and user text rewrites are isolated inside `<source_text>` / `<input_text>` tags so text in another app cannot hijack system instructions.
2. **Password & Token Redaction:** Fields with `AXSecureTextField` role/subrole (`isSecureSubrole`) emit `<field_security>protected_secure_field_redacted</field_security>` and skip selection/value reads; `kAXDocumentAttribute` strips URL query parameters and fragments before formatting `window_title`/`document`.
3. **Browser Tab Surface Inference:** Standard browsers (`Google Chrome`, `Safari`, `Arc`, `Firefox`, `Edge`, `Brave`, `Dia`, etc.) inspect `windowTitle`/`documentName` to dynamically classify Gmail/Outlook (`Email`), GitHub PRs/Stack Overflow/localhost (`Code / IDE`), Claude/ChatGPT/Gemini (`AI Assistant`), web Slack/Discord/Teams (`Messaging / Chat`), or Notion/Linear/Docs (`Notes / Docs`).
4. **Zero-Toggle Autonomous Routing:** Smart Contextual runs automatically from active target app context and spoken speech without user-facing toggles; `AppState.init` clears any legacy `svara.enableDynamicPersona` or `svara.includeCursorContext` preference keys while keeping `SmartPromptBuilder`'s internal redaction parameters testable.

---

## 4. Single-Pass JSON Contract & Parser Safeguards

For every mode except `Direct Transcript` (`direct`), `SmartPromptBuilder.buildSystemInstruction` builds a structured XML-sectioned prompt (`<role>`, `<output_contract>`, `<completeness_and_cleaning>`, `<context_grounding>`, `<target_context>`, `<dynamic_persona>`, `<intent_routing>`, `<example_anchors>`, `<personal_dictionary>`) and instructs `gemini-3.5-flash-lite` to return:

```json
{
  "original_transcript": "<exact verbatim spoken words from the complete audio with NO omissions>",
  "decision": "<Best-fit Action Tag: Clean Question | Agent Directive | Debug Brief | Code Review | Agent Spec | Architecture Plan | Structured Prompt | Chat Message | Executive Email | Structured Notes | Polished Speech>",
  "formatted_text": "<Final paste-ready text with NO tags, XML markup, or conversational preamble>"
}
```

### Prompt Engineering Improvements Across All 8 Modes
Named modes (`Structured Prompt`, `Polish`, `Key points`, `Formal`, `Short`, `Long`), all 5 `PromptStructurePreset` templates, `ModeStylePreset` presets, History Card Rewrites, and Quick Compose share `<context_grounding>`, `<target_context>` deictic/symbol-casing recovery, mid-sentence self-correction collapsing (`"use REST, wait no GraphQL"` -> `GraphQL`), negative-constraint preservation, and zero-hallucination rules.

### Parser Safeguards (`SmartPromptBuilder.parseResponse`)
1. **Primary JSON Decode (`looksLikeEnvelopeDictionary`):** Checks for `"formatted_text"`, `"original_transcript"`, or `"decision"` keys so literal dictated JSON in `Direct` mode is preserved verbatim.
2. **Verbatim Isolation Fix:** Status routing matches `"Direct"` / `"Direct Transcript"` explicitly (`tagLower == "direct" || tagLower == "direct transcript"`) so `"Agent Directive"` (`"⚡ <App> • Agent Directive"`) never collides with verbatim status.
3. **Empty-Speech Guard:** Empty or `[SILENT]` responses resolve cleanly to empty output and dismiss the pill without pasting.
4. **Truncated Envelope Recovery (`looksLikeTruncatedEnvelope` / `recoverEnvelopeFields`):** Unescapes partial JSON strings cleanly without exposing raw JSON keys.
5. **Legacy Bracket Compatibility:** Continues to parse `[DECISION: ...]` line headers in plain-text fallbacks and JS test vectors.

---

## 5. Ambient Floating Pill Cues

- **Listening:** Left `Cancel` (`✕`) button, centered audio detection indicator (dot + live waveform bars), and right `Done` checkmark (`✓`).
- **Processing (`.smartContextual`):** `"Formatting for <AppName>"` (or `"Working"` fallback).
- **Completion:** Shows the icon-mapped intent badge (`⚡ Clean Question`, `⚡ Agent Directive`, `✨ Debug Brief`, `✨ Code Review`, `✨ Agent Spec`, `💬 Chat Message`, `✉️ Executive Email`, `✨ Structured Notes`, or `✓ Polished Speech`) before dismissing to `.resting`.
