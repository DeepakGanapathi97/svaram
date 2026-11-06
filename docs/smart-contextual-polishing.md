# Svaram Smart Contextual Polishing & SaaS Architecture Specification

> **Partly superseded (audited 2026-11-02).** Pricing, latency, and SaaS architecture claims here come from the BYOK era and
> are not measured. Current sources: [PRD](01-product-requirements.md) (pricing, trial, wallet) and
> [Architecture §7](02-system-architecture.md#7-multi-model-abstraction-layer) (server-side prompts and model routing). See DOC-02.

## 1. Product Vision & Market Disruption

### 1.1 The "Paisa-Vasool" Micro-Pricing SaaS Model
- **Competitor Flaw (Wispr Flow):** Charges a rigid, recurring monthly subscription (\$12–\$15/mo / ~₹1,000–₹1,300/mo) regardless of whether the user speaks 5 times or 500 times.
- **Svaram's Market Disruption:** Svaram operates as a **prepaid wallet micro-billing SaaS**.
  - A user loads **₹100**, which powers **3 to 4 months** of daily productivity (~₹25/month effective cost).
  - All legacy BYOK (Bring Your Own Key) friction is deprecated and replaced by a managed, zero-friction backend wallet.
  - Rewriting via **Gemini 3.5 Flash-Lite** costs less than a single paisa per turn, making each user wallet last remarkably long while delivering premium intelligence.

---

## 2. Core AI Brain: Unified Gemini 3.5 Flash-Lite

Rather than brittle local regex heuristics that fail on edge cases, **Gemini 3.5 Flash-Lite acts as the single unified brain** on every voice turn. It evaluates the raw transcript along with the active application context in a single, ultra-fast pass ($\text{TTFT} \sim 180\text{–}220\text{ms}$).

### 2.1 Dual-Context Decision Matrix

```mermaid
flowchart TD
    A["Voice Input Captured"] --> B["Gemini 3.5 Transcribe (Raw Text)"]
    B --> C["Gemini 3.5 Flash-Lite (Unified Brain)"]
    
    subgraph Single-Pass Contextual Intelligence
        C --> D{"App Context: Antigravity / Cursor"}
        D -->|"Short Question ('Is this API key valid?')\n[DECISION: Clean Question]"| E["Is this API key valid?"]
        D -->|"Complex Task Briefing\n[DECISION: Task Spec]"| F["**Task:** ...\n**Requirements:** ..."]
        
        C --> G{"App Context: Slack / Teams / Chat"}
        G -->|"Conversational Chat Message\n[DECISION: Chat Message]"| H["Hey, are we meeting at 3:00 PM?"]
        
        C --> I{"App Context: Unknown / Browser / General"}
        I -->|"Content-Aware: Spoken Email Intent\n[DECISION: Executive Email]"| J1["Articulate email body with paragraphs & sign-off"]
        I -->|"Content-Aware: Spoken Prompt Intent\n[DECISION: Structured Prompt]"| J2["**Context & Goal:** ...\n**Requirements & Details:** ..."]
        I -->|"Content-Aware: Spoken Simple Question\n[DECISION: Clean Question]"| J3["Clean, direct question without headers"]
        I -->|"Default Fallback: General Speech\n[DECISION: Polished Speech]"| J4["Restrained polish: authentic words, fillers fixed, no corporate jargon"]
    end

    E --> L["Paste at Cursor & Update Pill: '⚡ Antigravity • Clean Question'"]
    F --> M["Paste at Cursor & Update Pill: '✨ Antigravity • Structured Prompt'"]
    H --> N["Paste at Cursor & Update Pill: '💬 Slack • Chat Message'"]
    J1 --> O1["Paste at Cursor & Update Pill: '✉️ Chrome • Executive Email'"]
    J2 --> O2["Paste at Cursor & Update Pill: '✨ Chrome • Structured Prompt'"]
    J3 --> O3["Paste at Cursor & Update Pill: '⚡ Chrome • Clean Question'"]
    J4 --> O4["Paste at Cursor & Update Pill: '✓ Chrome • Polished Speech'"]
```

---

## 3. The 70-Token Micro-Prompt Specification

To prevent token waste and keep latency under $400\text{ms}$, the prompt sent to Gemini 3.5 Flash-Lite is stripped of all multi-paragraph bloat.

### System Prompt Template (`rewritingSystemPrompt`)

```markdown
Role: In-place text polisher for {app_name}.
Output format: First line must be '[DECISION: <Action Tag>]', followed by the final text.

Rules:
1. In {app_name} (AI/IDE like Antigravity, Cursor):
   - If the user asks a simple question, output a clean, well-punctuated direct question. Do NOT add markdown headers.
   - If the user dictates a complex task or code spec, structure it into concise bulleted requirements.
2. In Chat/Messaging (Slack, Teams, WhatsApp):
   - Keep casual, concise, natural voice. Remove fillers (um/uh). Zero markdown headers.
3. Fallback (Unknown app, Browser, General):
   - Apply light conversational polish (fix grammar, stutters, punctuation). If content is technical, format cleanly.
4. Output ONLY the decision tag and the final text.
```

### Example Input / Output Pairs

#### Case A: Quick Question in Antigravity
- **Spoken Input:** *"is this api key valid or not"*
- **Target App:** Antigravity
- **Model Output:**
  ```
  [DECISION: Clean Question]
  Is this API key valid or not?
  ```
- **Pill Display:** `⚡ Antigravity • Clean Question`
- **Pasted Text:** `Is this API key valid or not?`

#### Case B: Multi-clause Task in Antigravity
- **Spoken Input:** *"hey write a swift function to parse json and handle network timeouts with three retries"*
- **Target App:** Antigravity
- **Model Output:**
  ```
  [DECISION: Task Spec]
  **Task:** Write a Swift function to parse JSON.
  **Requirements:**
  - Handle network timeouts with a maximum of 3 retries.
  ```
- **Pill Display:** `✨ Antigravity • Task Spec`
- **Pasted Text:** The structured prompt.

#### Case C: Casual Chat in Slack
- **Spoken Input:** *"yeah um sounds good let's catch up after lunch"*
- **Target App:** Slack
- **Model Output:**
  ```
  [DECISION: Chat Message]
  Yeah, sounds good. Let's catch up after lunch.
  ```
- **Pill Display:** `💬 Slack • Chat Message`

#### Case D: Spoken Email in Unknown Browser Window
- **Spoken Input:** *"write an email to ramesh saying the sprint planning is moved to tomorrow at 3 pm and make sure he brings the budget report thanks deepak"*
- **Target App:** Chrome / General
- **Model Output:**
  ```
  [DECISION: Executive Email]
  Hi Ramesh,

  The sprint planning meeting has been moved to tomorrow at 3:00 PM. Please make sure to bring the budget report with you.

  Thanks,
  Deepak
  ```
- **Pill Display:** `✉️ Chrome • Executive Email`

#### Case E: General Speech in Unknown Browser Window (Restrained Default)
- **Spoken Input:** *"yesterday um i was checking the database queries and they were like taking too long to load maybe around 5 seconds each"*
- **Target App:** Chrome / General
- **Model Output:**
  ```
  [DECISION: Polished Speech]
  Yesterday I was checking the database queries, and they were taking too long to load, maybe around 5 seconds each.
  ```
- **Pill Display:** `✓ Chrome • Polished Speech`

---

## 4. Floating Pill Ambient Feedback UX

The Floating Pill provides instant, non-intrusive feedback on the exact decision taken:

1. **During Processing:**
   `[ ⟳ Svaram • Thinking... ]`
2. **On Completion (Shows Decision for 2.2 seconds):**
   - For Clean Question: `[ ⚡ Antigravity • Clean Question ]`
   - For Structured Prompt: `[ ✨ Antigravity • Structured Prompt ]`
   - For Slack Chat: `[ 💬 Slack • Chat Message ]`
   - For Email: `[ ✉️ Chrome • Executive Email ]`
   - For Restrained Default: `[ ✓ Chrome • Polished Speech ]`
3. **Transition to Resting:**
   Fades out smoothly into resting state.
