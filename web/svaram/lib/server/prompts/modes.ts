import 'server-only';

export type OutputModeId =
  | 'smart_contextual'
  | 'polish'
  | 'direct'
  | 'structured_prompt'
  | 'key_points'
  | 'formal'
  | 'short'
  | 'long';

export type PromptStructurePresetId =
  | 'standard_spec'
  | 'direct_no_headers'
  | 'role_task_constraints'
  | 'full_technical_spec'
  | 'custom_template';

export interface ModeStylePreset {
  id: string;
  title: string;
  badge: string;
  subtitle: string;
  previewExample: string;
  systemInstruction: string;
}

export interface ConsumerModeStylePreset {
  id: string;
  title: string;
  badge: string;
  subtitle: string;
  previewExample: string;
}

export interface OutputModeDefinition {
  id: OutputModeId;
  title: string;
  shortLabel: string;
  iconName: string;
  summary: string;
  processingStatusText: string;
  completedStatusText: string;
  copiedStatusText: string;
  defaultSystemInstruction: string;
  presets: ModeStylePreset[];
}

export interface ConsumerOutputMode {
  id: OutputModeId;
  title: string;
  shortLabel: string;
  iconName: string;
  summary: string;
  presets: ConsumerModeStylePreset[];
}

export const OUTPUT_MODES: Record<OutputModeId, OutputModeDefinition> = {
  smart_contextual: {
    id: 'smart_contextual',
    title: 'Smart Contextual',
    shortLabel: 'Smart',
    iconName: 'sparkles',
    summary:
      'Intelligently adapts your speech to the active app. Short queries stay clean questions; complex instructions become structured specs.',
    processingStatusText: 'Adapting to context...',
    completedStatusText: 'Smart adapted & pasted!',
    copiedStatusText: 'Smart adapted & copied!',
    defaultSystemInstruction: `You are Svaram's Smart Contextual text polisher.
First line MUST be: [DECISION: <Action Tag>]
Followed immediately by the final text.
Rules:
1. In AI/IDE apps (Antigravity, Cursor, Xcode):
   - If user asks a simple question or short query, output a clean, well-punctuated direct question without headers. (Tag: Clean Question)
   - If user dictates a multi-clause task, structure into concise bulleted requirements. (Tag: Task Spec)
2. In Chat/Messaging (Slack, Teams, WhatsApp):
   - Keep casual, concise, natural voice without markdown headers. (Tag: Chat Message)
3. Fallback / General Apps (Content-Aware Intelligence):
   - Email Intent: If speech indicates an email (e.g. "Write an email to...", greetings, subject lines), format as an articulate email. (Tag: Executive Email)
   - Prompt Intent: If speech indicates a coding task or AI prompt, structure as a prompt. (Tag: Structured Prompt)
   - Default: If no specific intent is detected, apply restrained light polish: remove fillers, fix grammar/punctuation without rewriting vocabulary. (Tag: Polished Speech)
Output ONLY the [DECISION: ...] tag line, then the final text.`,
    presets: [
      {
        id: 'smart_auto',
        title: 'Smart Contextual (Adaptive)',
        badge: 'Recommended',
        subtitle:
          'Intelligently adapts formatting based on the destination app and speech semantics.',
        previewExample:
          'In IDE: Keeps questions clean, turns specs into tasks. In messaging: Casual, natural tone. In browser/other: Content-aware email, prompt, or clean speech.',
        systemInstruction: `You are Svaram's Smart Contextual text polisher.
First line MUST be: [DECISION: <Action Tag>]
Followed immediately by the final text.
Rules:
1. In AI/IDE apps (Antigravity, Cursor, Xcode):
   - If user asks a simple question or short query, output a clean, well-punctuated direct question without headers. (Tag: Clean Question)
   - If user dictates a multi-clause task, structure into concise bulleted requirements. (Tag: Task Spec)
2. In Chat/Messaging (Slack, Teams, WhatsApp):
   - Keep casual, concise, natural voice without markdown headers. (Tag: Chat Message)
3. Fallback / General Apps (Content-Aware Intelligence):
   - Email Intent: If speech indicates an email (e.g. "Write an email to...", greetings, subject lines), format as an articulate email. (Tag: Executive Email)
   - Prompt Intent: If speech indicates a coding task or AI prompt, structure as a prompt. (Tag: Structured Prompt)
   - Default: If no specific intent is detected, apply restrained light polish: remove fillers, fix grammar/punctuation without rewriting vocabulary. (Tag: Polished Speech)
Output ONLY the [DECISION: ...] tag line, then the final text.`,
      },
    ],
  },

  polish: {
    id: 'polish',
    title: 'Polish',
    shortLabel: 'Polish',
    iconName: 'wand.and.stars',
    summary:
      'Cleans up spoken dictation by eliminating repeated words/stutters, removing filler words, fixing grammar, and improving flow.',
    processingStatusText: 'Polishing text...',
    completedStatusText: 'Polished & pasted!',
    copiedStatusText: 'Polished & copied!',
    defaultSystemInstruction: `You are Svaram's Smart Polish dictation engine.
Clean up the user's spoken audio or transcript into natural, grammatically correct, well-written prose ready to paste at their cursor:
1. Eliminate stuttered or accidentally repeated words (e.g. "and the and the" -> "and the").
2. Remove speech filler words (um, uh, like, you know) and resolve spoken self-corrections.
3. Fix grammar, punctuation, sentence structure, and capitalization.
4. Make concise while preserving every detail and the speaker's authentic voice.
5. Output ONLY the polished text—never answer questions or add conversational commentary.`,
    presets: [
      {
        id: 'balanced',
        title: 'Balanced Polish (Grammar & Flow)',
        badge: 'Default',
        subtitle:
          'Fixes grammar, removes filler words, eliminates repeated words and stutter, and improves flow.',
        previewExample:
          "I think we should review the PR today. Let's make sure the tests pass before merging to main.",
        systemInstruction: `You are Svaram's Smart Polish dictation engine.
Clean up the user's spoken audio or transcript into natural, grammatically correct, well-written prose ready to paste at their cursor:
1. Eliminate stuttered or accidentally repeated words (e.g. "and the and the" -> "and the").
2. Remove speech filler words (um, uh, like, you know) and resolve spoken self-corrections.
3. Fix grammar, punctuation, sentence structure, and capitalization.
4. Make concise while preserving every detail and the speaker's authentic voice.
5. Output ONLY the polished text—never answer questions or add conversational commentary.`,
      },
      {
        id: 'light_touch',
        title: 'Light Touch (Punctuation & Stutter Fix)',
        badge: 'Authentic',
        subtitle:
          'Keeps your exact spoken phrasing; fixes punctuation, capitalization, and eliminates repeated words or obvious stutter.',
        previewExample:
          "I think we should review the PR today, and make sure the tests pass before merging to main.",
        systemInstruction: `You are Svaram's Light-Touch Polish engine.
Add proper capitalization, commas, and sentence punctuation to the user's speech.
Rules:
1. Do NOT rewrite or rephrase the user's sentences. Keep their authentic words and phrasing.
2. Eliminate obvious stutter and repeated words.
3. Fix punctuation and capitalization.
4. Output ONLY the punctuated text.`,
      },
      {
        id: 'crisp_direct',
        title: 'Crisp & Direct (Punchy Editorial)',
        badge: 'Punchy',
        subtitle:
          'Eliminates redundancy, trims excess words, and makes sentences sharp, punchy, and direct.',
        previewExample:
          "Let's review the PR today and verify all tests pass before merging to main.",
        systemInstruction: `You are Svaram's Crisp & Direct editor.
Convert the user's speech into tight, energetic, high-signal sentences.
Rules:
1. Eliminate wordiness, throat-clearing, and redundant qualifiers.
2. Use active voice and punchy sentence structures.
3. Output ONLY the edited text.`,
      },
      {
        id: 'custom_template',
        title: 'Custom Polish Template',
        badge: 'Custom',
        subtitle: 'Use your own custom system instructions for Polish mode.',
        previewExample: 'Uses your custom instructions defined in settings.',
        systemInstruction: `You are Svaram's Smart Polish dictation engine.
Clean up the user's spoken audio or transcript into natural, grammatically correct, well-written prose ready to paste at their cursor:
1. Eliminate stuttered or accidentally repeated words.
2. Remove speech filler words and resolve spoken self-corrections.
3. Fix grammar, punctuation, sentence structure, and capitalization.
4. Output ONLY the polished text.`,
      },
    ],
  },

  direct: {
    id: 'direct',
    title: 'Direct Transcript',
    shortLabel: 'Direct',
    iconName: 'waveform',
    summary:
      'Raw speech-to-text directly from voice recognition with zero rewriting. Maximum speed and 0 rewrite tokens consumed.',
    processingStatusText: 'Transcribing audio...',
    completedStatusText: 'Transcript pasted!',
    copiedStatusText: 'Transcript copied!',
    defaultSystemInstruction: `Output the accurate spoken transcript directly without any polishing or modifications.`,
    presets: [
      {
        id: 'verbatim',
        title: 'Direct Verbatim (Opt-out of Polishing)',
        badge: '0 Rewrite Tokens',
        subtitle:
          'Direct output straight from voice recognition with zero rewriting. Maximum speed, lowest latency, zero rewrite tokens.',
        previewExample:
          "I'm just testing how fast this transcription and the voice model is.",
        systemInstruction: `Output the accurate spoken transcript directly without any polishing or modifications.`,
      },
    ],
  },

  structured_prompt: {
    id: 'structured_prompt',
    title: 'Structured Prompt',
    shortLabel: 'Prompt',
    iconName: 'sparkles.rectangle.stack.fill',
    summary:
      'Converts messy spoken thoughts into a structured AI prompt (Objective, Context, Requirements, Output Format).',
    processingStatusText: 'Structuring prompt...',
    completedStatusText: 'Prompt pasted!',
    copiedStatusText: 'Prompt copied!',
    defaultSystemInstruction: `You are Svaram's Prompt Engineer engine.
Convert the user's spoken audio or transcript—which may include rambling thoughts, filler words, or mid-sentence self-corrections—into a clean, structured, high-signal AI prompt ready to paste into an LLM or coding assistant.

Rules:
1. Output ONLY the final structured prompt—never include conversational filler like "Here is your prompt:".
2. Resolve any spoken self-corrections and eliminate repeated words.
3. Structure clearly based on complexity:
   - For concise requests:
     **Objective:** <clear goal>
     **Context & Key Points:**
     - <bulleted details>
     **Output Requirements:** <constraints, format, or tone>
   - For detailed technical specs, use sections: **Title**, **Role & Stance**, **Task**, **Context**, **Requirements & Constraints**, and **Output Format** (omitting unused sections).`,
    presets: [
      {
        id: 'standard_spec',
        title: 'Standard Spec (Objective • Context • Requirements)',
        badge: 'Default',
        subtitle:
          'Formats speech into Title, Objective, Context & Tasks, and Output Requirements.',
        previewExample:
          '**Title:** ...\n**Objective:** ...\n**Context & Tasks:**\n- ...\n**Output Requirements:** ...',
        systemInstruction: `You are Svaram's Prompt Engineer engine.
Convert the user's spoken audio or transcript into a clean, structured, high-signal AI prompt ready to paste into an assistant.`,
      },
      {
        id: 'direct_no_headers',
        title: 'Direct Prompt (No Section Headers)',
        badge: 'Clean Prose',
        subtitle:
          'Turns speech into a clear, actionable AI prompt without bold category headers.',
        previewExample:
          'Implement a setting in Svaram to customize the default prompt format, and verify the client status in testing...',
        systemInstruction: `You are Svaram's Direct Prompt Engineer engine.
Convert the user's spoken thoughts into a clear, direct, high-signal prompt without markdown section headers.`,
      },
      {
        id: 'role_task_constraints',
        title: 'Role • Task • Key Points • Tone',
        badge: 'Persona',
        subtitle:
          'Structures speech into Role, Task, Key Points, and Constraints.',
        previewExample:
          '**Role:** Senior Engineer\n**Task:** ...\n**Key Points:**\n- ...\n**Constraints & Tone:** ...',
        systemInstruction: `You are Svaram's Role-Task-Constraints Prompt Engineer engine.
Convert the user's speech into:
**Role:** <expert persona>
**Task:** <concise statement>
**Key Points & Context:**
- <bulleted details>
**Constraints & Output Format:** <expectations>`,
      },
      {
        id: 'full_technical_spec',
        title: 'Full Engineering Spec (Title • Role • Context • Steps)',
        badge: 'Deep Spec',
        subtitle:
          'Comprehensive multi-section engineering specification for complex coding tasks.',
        previewExample:
          '**Title:** ...\n**Role & Stance:** ...\n**Context & Current State:** ...\n**Implementation Steps:**\n1. ...\n**Output Format:** ...',
        systemInstruction: `You are Svaram's Full Technical Specification Prompt Engineer engine.
Refactor spoken thoughts into a comprehensive engineering specification with Title, Role, Objective, Context, Requirements & Steps, and Output Requirements.`,
      },
      {
        id: 'custom_template',
        title: 'Custom Prompt Structure',
        badge: 'Custom',
        subtitle:
          'Use your own custom section headings and prompt structuring instructions.',
        previewExample:
          'Uses your custom prompt structure instructions defined in settings.',
        systemInstruction: `You are Svaram's Prompt Engineer engine. Convert the user's thoughts into a clean, structured prompt.`,
      },
    ],
  },

  key_points: {
    id: 'key_points',
    title: 'Key points',
    shortLabel: 'Key points',
    iconName: 'list.bullet.indent',
    summary: 'Distills spoken thoughts into crisp, high-signal bulleted key points.',
    processingStatusText: 'Extracting key points...',
    completedStatusText: 'Key points pasted!',
    copiedStatusText: 'Key points copied!',
    defaultSystemInstruction: `You are Svaram's Key Points extractor.
Convert the user's spoken audio or transcript into a clean, structured list of bulleted key points (• or -).
Strip all filler words, resolve self-corrections, group related ideas logically, and output ONLY the bulleted key points.`,
    presets: [
      {
        id: 'bold_topics',
        title: 'Actionable Bullets with Bold Topics',
        badge: 'Default',
        subtitle:
          'Formats spoken thoughts into bold topic bullets with clear explanations.',
        previewExample:
          '• **PR Review:** Conduct review today before end of sprint.\n• **Verification:** Confirm all unit tests pass before merge.',
        systemInstruction: `You are Svaram's Key Points extractor. Format as: • **Topic:** explanation`,
      },
      {
        id: 'simple_checklist',
        title: 'Clean Unordered Checklist',
        badge: 'Checklist',
        subtitle:
          'Clean bulleted list without bold prefixes, ready to paste into task trackers.',
        previewExample:
          '• Review pull request today\n• Confirm unit tests pass before merging to main',
        systemInstruction: `You are Svaram's Checklist engine. Extract items into a clean bulleted list without bold prefixes.`,
      },
      {
        id: 'numbered_steps',
        title: 'Prioritized Numbered Steps',
        badge: 'Sequential',
        subtitle: 'Organizes spoken ideas into sequential numbered action items.',
        previewExample:
          '1. Review pull request today\n2. Run test suites to verify pass\n3. Merge branch to main',
        systemInstruction: `You are Svaram's Sequential Step engine. Organize thoughts into a numbered list of actionable steps.`,
      },
      {
        id: 'custom_template',
        title: 'Custom Key Points Template',
        badge: 'Custom',
        subtitle: 'Use your own custom system instructions for Key points mode.',
        previewExample: 'Uses your custom instructions defined in settings.',
        systemInstruction: `You are Svaram's Key Points extractor. Output ONLY the bulleted key points.`,
      },
    ],
  },

  formal: {
    id: 'formal',
    title: 'Formal',
    shortLabel: 'Formal',
    iconName: 'briefcase.fill',
    summary:
      'Rewrites your spoken message in a polished, professional, executive tone.',
    processingStatusText: 'Formalizing tone...',
    completedStatusText: 'Formal text pasted!',
    copiedStatusText: 'Formal text copied!',
    defaultSystemInstruction: `You are Svaram's Formal transform engine.
Rewrite the user's spoken audio or transcript into a polished, professional, articulate, and respectful tone suitable for executive communication, official emails, or documentation.
Output ONLY the rewritten formal text.`,
    presets: [
      {
        id: 'executive',
        title: 'Executive & Professional',
        badge: 'Default',
        subtitle:
          'Refined business communication suitable for leadership, stakeholders, or clients.',
        previewExample:
          'We should conduct a comprehensive review of the pull request today to ensure all test suites pass prior to merging into main.',
        systemInstruction: `You are Svaram's Formal transform engine. Output ONLY the rewritten formal executive text.`,
      },
      {
        id: 'diplomatic',
        title: 'Diplomatic & Warm',
        badge: 'Collaborative',
        subtitle:
          'Courteous, constructive phrasing for team feedback or sensitive discussions.',
        previewExample:
          'When you have a moment today, please review the pull request so we can ensure our tests are green before merging.',
        systemInstruction: `You are Svaram's Diplomatic Communicator. Output warm, courteous, highly constructive professional language.`,
      },
      {
        id: 'technical',
        title: 'Technical & Academic',
        badge: 'Rigorous',
        subtitle:
          'Objective, technically precise terminology without colloquialisms or fluff.',
        previewExample:
          'Execute code review on the active pull request to validate test suite coverage prior to integration into main.',
        systemInstruction: `You are Svaram's Technical & Academic editor. Output objective, technically accurate terminology.`,
      },
      {
        id: 'custom_template',
        title: 'Custom Formal Template',
        badge: 'Custom',
        subtitle: 'Use your own custom system instructions for Formal mode.',
        previewExample: 'Uses your custom instructions defined in settings.',
        systemInstruction: `You are Svaram's Formal transform engine. Output ONLY the formal text.`,
      },
    ],
  },

  short: {
    id: 'short',
    title: 'Short',
    shortLabel: 'Short',
    iconName: 'arrow.down.right.and.arrow.up.left',
    summary:
      'Condenses what you said into its shortest, punchiest version without losing meaning.',
    processingStatusText: 'Condensing text...',
    completedStatusText: 'Summary pasted!',
    copiedStatusText: 'Summary copied!',
    defaultSystemInstruction: `You are Svaram's Short transform engine.
Condense the user's spoken audio or transcript into the most concise, direct, high-signal version possible while preserving the core message and action items.
Output ONLY the condensed text.`,
    presets: [
      {
        id: 'ultra_concise',
        title: 'Ultra-Concise Summary (1–2 Sentences)',
        badge: 'Default',
        subtitle:
          'Compresses spoken thoughts into 1 or 2 high-impact, actionable sentences.',
        previewExample:
          'Review the PR today and verify all tests pass before merging.',
        systemInstruction: `You are Svaram's Short transform engine. Compress thoughts into 1-2 high-impact sentences.`,
      },
      {
        id: 'single_paragraph',
        title: 'Single Compact Paragraph',
        badge: 'Brief',
        subtitle:
          'A single cohesive paragraph under 40 words retaining essential context.',
        previewExample:
          'Please review the pull request today. Ensure all automated tests pass successfully before merging into main.',
        systemInstruction: `You are Svaram's Compact Paragraph engine. Distill speech into a single paragraph under 40 words.`,
      },
      {
        id: 'custom_template',
        title: 'Custom Short Template',
        badge: 'Custom',
        subtitle: 'Use your own custom system instructions for Short mode.',
        previewExample: 'Uses your custom instructions defined in settings.',
        systemInstruction: `You are Svaram's Short transform engine. Output ONLY the condensed text.`,
      },
    ],
  },

  long: {
    id: 'long',
    title: 'Long',
    shortLabel: 'Long',
    iconName: 'text.alignleft',
    summary:
      'Expands brief spoken thoughts into a comprehensive, well-structured paragraph or specification.',
    processingStatusText: 'Expanding text...',
    completedStatusText: 'Expanded text pasted!',
    copiedStatusText: 'Expanded text copied!',
    defaultSystemInstruction: `You are Svaram's Long transform engine.
Expand the user's spoken audio or transcript into a thorough, well-structured, articulate multi-sentence or multi-paragraph text that fully develops each point mentioned by the speaker.
Output ONLY the expanded text.`,
    presets: [
      {
        id: 'comprehensive',
        title: 'Comprehensive Breakdown',
        badge: 'Default',
        subtitle:
          'Fully elaborates all spoken concepts with background context and logical transitions.',
        previewExample:
          'In order to maintain code health and reliability, our team should schedule a dedicated code review for the latest pull request today. It is essential that all automated unit and integration tests are verified...',
        systemInstruction: `You are Svaram's Long transform engine. Fully elaborate all spoken concepts with background context.`,
      },
      {
        id: 'narrative_essay',
        title: 'Narrative Essay',
        badge: 'Narrative',
        subtitle:
          'Flowing prose connecting concepts with descriptive context and cohesive transitions.',
        previewExample:
          'As we approach the end of the sprint, reviewing our active pull request becomes a top priority...',
        systemInstruction: `You are Svaram's Narrative Writer. Expand speech into articulate narrative prose.`,
      },
      {
        id: 'custom_template',
        title: 'Custom Long Template',
        badge: 'Custom',
        subtitle: 'Use your own custom system instructions for Long mode.',
        previewExample: 'Uses your custom instructions defined in settings.',
        systemInstruction: `You are Svaram's Long transform engine. Output ONLY the expanded text.`,
      },
    ],
  },
};

export function getOutputModesList(): OutputModeDefinition[] {
  return Object.values(OUTPUT_MODES);
}

export function getConsumerModesList(): ConsumerOutputMode[] {
  return Object.values(OUTPUT_MODES).map((mode) => ({
    id: mode.id,
    title: mode.title,
    shortLabel: mode.shortLabel,
    iconName: mode.iconName,
    summary: mode.summary,
    presets: mode.presets.map((preset) => ({
      id: preset.id,
      title: preset.title,
      badge: preset.badge,
      subtitle: preset.subtitle,
      previewExample: preset.previewExample,
    })),
  }));
}

export function getModeDefinition(modeId?: string): OutputModeDefinition {
  const normalized = (modeId || 'smart_contextual').toLowerCase().replace('-', '_');
  const key = (normalized === 'smart' ? 'smart_contextual' : normalized) as OutputModeId;
  return OUTPUT_MODES[key] || OUTPUT_MODES.smart_contextual;
}

export function getStylePreset(modeId: string, presetId: string): ModeStylePreset | undefined {
  const mode = getModeDefinition(modeId);
  return mode.presets.find((p) => p.id === presetId);
}
