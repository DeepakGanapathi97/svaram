# How Wispr Flow Actually Works on macOS — Complete Reverse-Engineering Manual

> **Research notes, not a spec.** Use these for background on macOS techniques (AX, event taps, non-activating panels) only.
> Don't copy a competitor's code, assets, or branding. Svaram's own architecture is in
> [02-system-architecture.md](02-system-architecture.md). See DOC-06.

**Target Artifact:** [Flow-v1.6.1167.dmg](file:///Users/deepakganapathi/Downloads/Flow-v1.6.1167.dmg) (`com.electron.wispr-flow`, v1.6.1167)  
**Root Manifest ID:** `agm_90a986d64597f2d4f347d4532950722efbc731ae22a55906a9db028529bf5292`  
**SHA-256:** `ef6cb15bed5c421cff52ae78f627d2d46b5b6826d415d3f224cba11b5cbdb523`

---

## 1. The Core Secret: Why Wispr Flow Uses Zero Local AI Memory or Battery

> [!IMPORTANT]
> **Observed Fact (`ev_a2bc905c...`, `ev_9190a8f9...`):** Unlike Google Eloquent (which loads a local Gemma LLM into your MacBook's unified memory and burns GPU/Neural Engine battery), **Wispr Flow ships zero local speech-to-text or LLM model weights**.
>
> There are no `.gguf`, `.mlmodelc`, `.onnx`, or Whisper binaries inside `Wispr Flow.app`. Its ~303 MB `.dmg` footprint is purely the **Electron 42 runtime** (`Electron Framework.framework`) plus onboarding `.webm`/`.mp4`/`.wav` media files.

On your MacBook, Wispr Flow is a **thin, context-aware hardware bridge** that performs 5 lightweight local operations and delegates all AI heavy lifting to the cloud:
1. **Intercepts global hardware keys** (`fn`/Globe, `Right Option`, etc.) via a native Swift helper process (`CGEventTap` + `IOHIDManager`).
2. **Renders a non-activating floating pill** at the bottom of the screen (`_setPreventsActivation:YES`) that never steals focus from your active cursor.
3. **Scrapes active window context via macOS Accessibility (`AXUIElement`)**—reading what app you're in, text before/after your cursor, highlighted text, and visible words/filenames on screen.
4. **Records 16 kHz mono audio** in 20ms chunks, compresses it to Opus in a WebAssembly worker (`opusscript_native_wasm.wasm`, 310 KB), and streams `Audio + Screen Context + Style Rules` to cloud endpoints.
5. **Pastes the structured output at your cursor** by snapshotting `NSPasteboard`, writing the result, synthesizing `Cmd+V` (`CGEventPost`), verifying insertion via `AXUIElement`, and restoring your original clipboard.

---

## 2. REA Evidence Ledger

| Subsystem | REA Tool | Evidence ID | Scratch Artifact |
| :--- | :--- | :--- | :--- |
| DMG Container & Inventory | `rea inspect-artifact` | `ev_856b59b1ee9733731340d4f44b398446241a50ca48ea72443a588cf6732dd39f` | [dmg-inventory.json](file:///Users/deepakganapathi/.gemini/antigravity/brain/8045d751-db86-4816-9fea-77d1979fbf8d/scratch/dmg-inventory.json) |
| Apple Application Graph | `rea project-apple-application-graph` | `ev_4fb29e7e2c52cd11298af8821744e0cfd75a0e23082d6b5e4accafbc8c523ecd` | [apple-graph.json](file:///Users/deepakganapathi/.gemini/antigravity/brain/8045d751-db86-4816-9fea-77d1979fbf8d/scratch/apple-graph.json) |
| Main App `Info.plist` & Signature | `rea inspect-plist` / `inspect-signature` | `ev_93ee081532e2f9507688eef0691d3e9d9a730f0d213a059d7d4a62cfc5525c83` | [main-plist.json](file:///Users/deepakganapathi/.gemini/antigravity/brain/8045d751-db86-4816-9fea-77d1979fbf8d/scratch/main-plist.json) |
| Native Swift Helper `Info.plist` | `rea inspect-plist` | `ev_8f9404f68afc3778b87c775c53a60a8f9352651e1e769d3f6cd6d4271ef195ef` | [helper-plist.json](file:///Users/deepakganapathi/.gemini/antigravity/brain/8045d751-db86-4816-9fea-77d1979fbf8d/scratch/helper-plist.json) |
| Native Swift Helper Mach-O (`Wispr Flow`) | `rea inspect-macho` | `ev_3d7897938954b12686f54dae7890e51f7153840c7cf25e71594eb62c24e4ce4f` | [helper-macho.json](file:///Users/deepakganapathi/.gemini/antigravity/brain/8045d751-db86-4816-9fea-77d1979fbf8d/scratch/helper-macho.json) |
| Non-Activating Panel Addon (`panel_activation.node`) | `rea inspect-macho` | `ev_954d4bae690fdc3d6c6039399aefc22a3a8bd29ab88a7f9a4f3a0e80a0e79b85` | [panel-macho.json](file:///Users/deepakganapathi/.gemini/antigravity/brain/8045d751-db86-4816-9fea-77d1979fbf8d/scratch/panel-macho.json) |
| Electron `app.asar` Extraction & JS Bundles | `rea extract-artifact` / `analyze-javascript-application` | `ev_9190a8f9f81a046e433ad5d11301d135ba8d3c989b2f6dc8b504c793a3c5ab94` | [asar-extract.json](file:///Users/deepakganapathi/.gemini/antigravity/brain/8045d751-db86-4816-9fea-77d1979fbf8d/scratch/asar-extract.json) |

---

## 3. Complete System Architecture

```mermaid
flowchart TB
    subgraph macOS["Your MacBook (Local Processes)"]
        direction TB
        subgraph SwiftHelper["1. Headless Swift Helper (com.electron.wispr-flow.accessibility-mac-app)"]
            KB["KeyboardService<br/>CGEventTap + IOHIDManager<br/>(Fn / Globe / Right Option / Shortcuts)"]
            AX["AccessibilityService<br/>AXUIElement SystemWide<br/>(Focused field, Selected text, Screen words)"]
            PASTE["PasteService<br/>NSPasteboard + CGEventPost(Cmd+V)<br/>+ AX Verification"]
        end

        subgraph ElectronApp["2. Electron App (com.electron.wispr-flow)"]
            MAIN["Main Process (.webpack/main/index.js)<br/>IPC Bridge + Context Assembler + Post-Processor"]
            PILL["Floating Pill (.webpack/renderer/status/index.js)<br/>panel_activation.node (_setPreventsActivation:YES)"]
            AUDIO["Audio Pipeline<br/>16 kHz Mono WebAudio -> 20ms Opus WASM"]
            HUB["Hub Window (.webpack/renderer/hub/index.js)<br/>History, Dictionary, Snippets, Transforms (Prompt Engineer)"]
            DB[("Local SQLite<br/>flow.sqlite")]
        end
    end

    subgraph Cloud["3. Cloud AI Pipeline"]
        ASR_LLM["Dictation Pipeline<br/>gRPC / Baseten (chain-o232k03l)<br/>TRANSCRIBE -> ALIGN -> FORMAT<br/>(+ OpenAI Whisper fallback)"]
        VOICE_ACTIONS["Voice Actions & Polish WebSocket<br/>/api/v1/voice-actions/realtime<br/>(claude-haiku-4-5, claude-sonnet-4-5,<br/>gpt-oss-120b on Cerebras, gpt-5.5)"]
    end

    KB -- "JSON over stdout: KeypressEvent" --> MAIN
    MAIN -- "JSON over stdin: FetchContext / Poll" --> AX
    AX -- "beforeText, selectedText, afterText, ax_context" --> MAIN
    MAIN --> PILL
    MAIN --> AUDIO
    AUDIO -- "20ms Opus chunks" --> MAIN
    MAIN -- "Audio + Context + Style Settings" --> ASR_LLM
    MAIN -- "Instruct / Transform / Prompt Engineer" --> VOICE_ACTIONS
    ASR_LLM -- "Formatted Text" --> MAIN
    VOICE_ACTIONS -- "Structured Prompt / Transformed Text" --> MAIN
    MAIN --> DB
    MAIN -- "JSON over stdin: PasteText {text, htmlText}" --> PASTE
```

---

## 4. Deep Dive Into Every Subsystem (With Extracted Prompts & Code)

### 4.1 Process Architecture & Native Helper IPC
- **Main Electron App (`com.electron.wispr-flow`)**: Runs five webpack bundles inside `Resources/app.asar`:
  1. `.webpack/main/index.js` (10.5 MB main process bundle)
  2. `.webpack/renderer/status/index.js` (1.2 MB floating pill overlay)
  3. `.webpack/renderer/hub/index.js` (5.4 MB settings, history, dictionary, and transforms dashboard)
  4. `.webpack/renderer/scratchpad/index.js` (quick note-taking window)
  5. `.webpack/renderer/meeting_recorder/index.js` (meeting transcription UI)
- **Embedded Native Swift Helper (`com.electron.wispr-flow.accessibility-mac-app`)**: Located at `Contents/Resources/swift-helper-app-dist/Wispr Flow.app/Contents/MacOS/Wispr Flow` (`ev_3d789793...`).
  - Configured with `LSUIElement: true` so it has no Dock icon or menu bar presence.
  - Spawned by Electron and controlled via **newline-delimited JSON RPC over `stdin` and `stdout`**.
  - Request types found in the Mach-O binary (`ev_3d789793...`):
    - `Poll`, `FetchContext`, `GetSelectedText`, `GetSelectedTextViaCopy`, `PasteText`, `SimulateKeyPress`, `SetShortcuts`, `UpdateBlockedKeys`, `SetupSpeechInterruption`, `StartRecording`, `StopRecording`, `RequestStatus`.
  - Event types emitted to Electron over `stdout`:
    - `KeypressEvent`, `ShortcutEvent`, `ClickEvent`, `FocusChanged`, `TextSelectionEvent`, `MediaPlaybackStarted`, `AudioConfigurationChanged`, `StaleEventTap`, `HelperReady`.

### 4.2 How the Global Push-to-Talk & Hands-Free Shortcut Works
- **Why standard shortcuts fail**: Regular macOS APIs (`NSEvent` / Electron `globalShortcut`) cannot reliably capture single modifier keys (like holding `fn`/Globe or `Right Option`) or suppress key events dynamically.
- **How Wispr Flow solves it (`Wispr_Flow.KeyboardService`, `ev_3d789793...`)**:
  1. Creates a session-level `CGEventTapCreate` listening to `keyDown`, `keyUp`, `flagsChanged`, and mouse clicks.
  2. Pairs it with `IOHIDManagerCreate` + `IOHIDManagerRegisterInputValueCallback` to capture low-level HID events for the Apple `fn`/Globe key (`kHIDUsage_AppleVendorTopCase_KeyboardFn`) and Caps Lock.
  3. Supports two activation modes reflected in the floating pill state machine:
     - **Push-to-Talk (`ACTIVE_PTT`)**: Hold key to record, release to transcribe & paste.
     - **Press-Once-Press-Once (`ACTIVE_POPO` / Hands-Free Lock)**: Double-tap (or tap) to lock recording open; shows `Cancel (X)` and `Stop (■)` buttons on the pill and plays `popo-lock.wav`.

### 4.3 How the Floating Status Pill Never Steals Focus
- When the floating pill appears at the bottom center of your active monitor, if it activated itself, your cursor in VS Code, Chrome, or Slack would lose focus and pasting would fail.
- Wispr Flow uses a two-layer defense:
  1. **Electron Window Config**: `type: "panel"`, `transparent: true`, `frame: false`, `focusable: false`, `hasShadow: false`, `alwaysOnTop: true` (`"screen-saver"` level), `setVisibleOnAllWorkspaces(true, { visibleOnFullScreen: true })`, and `setIgnoreMouseEvents(true, { forward: true })`.
  2. **Native Objective-C++ Addon (`panel_activation.node`, `ev_954d4bae...`)**: Disassembly of `_ PreventActivation(Napi::CallbackInfo const&)` at `0x100003c3c` shows it takes the Electron `NSView*` buffer, walks `[ NSApp windows ]` to find the parent `NSWindow*`, checks `styleMask & NSWindowStyleMaskNonactivatingPanel`, and calls the private AppKit selector:
     ```objc
     [window performSelector:NSSelectorFromString(@"_setPreventsActivation:") withObject:@(YES)];
     ```
- **All 16 Pill Indicator States (Extracted from Module `54103`)**:
  - `hidden`, `resting` (idle thin pill), `context-menu`, `initializing`, `ready`, `active_ptt` (Push-to-Talk waveform), `active_popo` (Hands-free locked waveform), `processing` (transcribing spinner), `polish_processing` (transforming text), `polish_completed_action`, `polish_completed_na`, `polish_failed`, `auto_cleanup_completed`, `hotkey_reminder`, `instruct_completed`, `error`.

### 4.4 How Accessibility Context (`AXUIElement`) Makes Output Smart
Before finalizing transcription, Wispr Flow gathers a rich `context` payload from your active window (`module 99593` `serializeFlowRequest`):
- **Active App Classification (`app`)**:
  - Reads `bundle_id`, `name`, and browser `url` (for Chrome/Safari/Arc).
  - Categorizes the target into `AI` (ChatGPT, Claude, Cursor chat), `Code` (VS Code, Cursor, Windsurf, Xcode), `Email` (Gmail, Apple Mail, Superhuman), `Personal` (iMessage, WhatsApp, Telegram), `Work` (Slack, Teams, Linear, Notion), or `Other`.
- **Cursor Neighborhood (`textbox_contents`)**:
  - Uses `AXFocusedUIElement` to read up to **500 characters before the cursor (`beforeText`)**, **currently highlighted text (`selectedText`)**, and **500 characters after the cursor (`afterText`)**.
  - This allows the model to match capitalization, leading/trailing spaces (`matchCasingSpacingAndPunctuation`), and mid-sentence grammar seamlessly!
  - If `AXSelectedText` returns empty on a non-compliant app, the Swift helper runs `GetSelectedTextViaCopy` (simulates `Cmd+C`, reads `NSPasteboard`, and restores the previous clipboard).
- **Screen Vocabulary (`ax_context` & `content_text`)**:
  - Enables `AXManualAccessibility` on Electron/Chromium apps and scrapes visible words, proper nouns, open IDE `file_names`, and `variable_names` on screen so names and code symbols are spelled accurately.

### 4.5 Extracted Prompts: How Wispr Flow Converts Speech into Structured Prompts & Polished Text
By inspecting both `.webpack/main/index.js` and `.webpack/renderer/hub/index.js`, we recovered the **exact prompts and rules** shipped inside the app:

#### A. The Verbatim "Prompt Engineer" Template (Module `20607` in `hub/index.js` at offset `188906`)
Wispr Flow includes a dedicated **"Prompt Engineer"** transform (`"Prompt Engineer takes messy, spoken, unstructured thoughts and converts them into a clean, optimized AI prompt"`). Its built-in structural template (`GUe.um`) is:
```markdown
**Title**
(1 concise line)

**Role & stance**
(who the model is and how it should behave)

**Task**
(what the model must do)

**Context**
(only what the model needs to know)

**Inputs available**
(explicit list)

**Output requirements**
(format, structure, tone, length — only if specified; otherwise placeholders)

**Constraints / Do-nots**
(bulleted)

**Examples / References**
(include all examples verbatim)

**Execution checklist**
(short, factual verification list)

**Conflict resolution**
(only if applicable)
```
And for shorter everyday prompts (shown in `hub_polish_example_prompt_engineer_text`), it condenses spoken thoughts into:
```markdown
Role: <role>

Task: <clear task statement>

Key points: <key points extracted from speech>

Tone: <desired tone>
```

#### B. The 7 Default "Polish" Rules (Module `20607` at offset `2892470`)
When cleaning up messy spoken dictation into structured prose, Wispr Flow uses 5 default active toggles (`Oc`) and 2 optional toggles (`A_`):
- **Default Active (`Oc`)**:
  1. `"Make more concise"`
  2. `"Reword for clarity"`
  3. `"Reorder for readability"`
  4. `"Add structure for readability"`
  5. `"Maintain your tone"`
- **Optional High-Impact (`A_`)**:
  6. `"Clarify main point"`
  7. `"Refine phrasing for impact"`

#### C. The Voice Action / Instruct Router Prompt (Module `64936` / offset `4607318` in `main/index.js`)
When you give a spoken instruction (e.g., *"Rewrite this selection to be more formal"* or *"Turn this into a structured prompt"*), Wispr Flow uses a tool-calling router (`VoiceActionsRealtimeClient`) with tools `instruct`, `transform`, `paste`, `show_in_chat`, `query_user_local_data`, `updateSettings`, and `end_session`:
- **Instruct Tool (`instruct`)**: *"Flow's general text engine: draft, compose, rewrite, edit, summarize, translate, answer, or otherwise act on text from the user's words and on-screen context."*
- **Transform Tool (`transform`)**: *"Apply one of the user's saved transforms (or the default Polish / Prompt Engineer) to existing text: the current selection or text from a prior step."*

### 4.6 How Instant Pasting Works (`PasteText`)
1. Saves the current contents of `NSPasteboard.general`.
2. Writes the generated plain text (and optional HTML linkified text) to `NSPasteboard.general`.
3. Synthesizes `Cmd+V` (`kVK_ANSI_V = 0x09` with `kCGEventFlagMaskCommand`) via `CGEventCreateKeyboardEvent` and `CGEventPost(kCGHIDEventTap, event)`.
4. Checks `AXUIElement` to verify the text was inserted, then restores the original clipboard after a short delay (`pasteDelayMS`).
