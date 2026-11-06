// web/svaram/lib/server/prompts/smart.ts
// Smart Contextual Polishing directives and decision-line parsing ported from macOS

export interface SmartDirectivesResult {
  directive: string;
  defaultTag: string;
}

export interface ParsedSmartDecision {
  text: string;
  actionTag: string;
  displayStatus: string;
}

/**
 * Returns category-specific directives based on the active application and category.
 */
export function getSmartDirectives(
  appName: string = 'Active App',
  category: string = 'General'
): SmartDirectivesResult {
  const cat = category.toLowerCase();
  const appLower = appName.toLowerCase();

  if (
    cat.includes('code') ||
    cat.includes('ide') ||
    cat.includes('developer') ||
    cat.includes('ai assistant') ||
    cat.includes('terminal') ||
    appLower.includes('antigravity') ||
    appLower.includes('cursor') ||
    appLower.includes('xcode') ||
    appLower.includes('vscode') ||
    appLower.includes('windsurf') ||
    appLower.includes('terminal') ||
    appLower.includes('warp') ||
    appLower.includes('iterm')
  ) {
    return {
      directive: `1. If user asks a simple question or short query (< 2 sentences):
   Output a clean, well-punctuated direct question without markdown headers or boilerplate. (Tag: Clean Question)
2. If user speaks detailed instructions, task descriptions, or multi-sentence thoughts:
   CRITICAL: PRESERVE ALL CONTEXT, background rationale, technical constraints, and specific details spoken by the user. Do NOT summarize or discard details into terse bullet points.
   Structure the speech into an agent-ready RTS (Role-Task-Structure) prompt:
   **Context & Goal:** [Preserve full context, background, and intent in clear, articulate prose]
   **Requirements & Details:** [Clean, comprehensive breakdown of technical requirements, specific steps, and constraints mentioned]
   (Tag: Structured Prompt)`,
      defaultTag: 'Structured Prompt',
    };
  }

  if (
    cat.includes('message') ||
    cat.includes('chat') ||
    appLower.includes('slack') ||
    appLower.includes('teams') ||
    appLower.includes('discord') ||
    appLower.includes('messages') ||
    appLower.includes('whatsapp') ||
    appLower.includes('telegram')
  ) {
    return {
      directive: `Refactor the spoken thoughts into a natural, conversational team messaging tone.
Rules:
- Strip speech fillers (um, uh, like, you know) and resolve spoken self-corrections cleanly.
- Keep the message crisp, human, and direct.
- Maintain the user's authentic voice without markdown headers or formal corporate structures. (Tag: Chat Message)`,
      defaultTag: 'Chat Message',
    };
  }

  if (
    cat.includes('email') ||
    appLower.includes('mail') ||
    appLower.includes('outlook') ||
    appLower.includes('superhuman')
  ) {
    return {
      directive: `Structure and polish the spoken thoughts into an articulate, professional email format.
Rules:
- Format into clean paragraphs with courteous, executive flow.
- Retain every specific detail, timeline, and action item mentioned.
- If the user spoke a meta-instruction (e.g., "Write an email to John saying..."), format directly into the clean email body.
- Include a clear subject line only if explicitly indicated or spoken. (Tag: Executive Email)`,
      defaultTag: 'Executive Email',
    };
  }

  // Fallback: When destination application is unrecognised, a web browser, or general text area.
  // Content-Aware Intelligence detects explicit and implicit intent from the user's speech.
  return {
    directive: `The destination app is unrecognised, a web browser, or a general text area (${appName}).
Intelligently detect the KIND OF CONTENT and INTENT from the user's speech:

1. EMAIL INTENT:
   If speech dictates an email (e.g. "write an email to...", "subject:", or email greetings/sign-offs):
   - Format into professional email with clean paragraphs and courteous flow.
   - Convert spoken meta-commands directly into the clean email body. Retain all details, dates, and names.
   - (Tag: Executive Email)

2. CODING / TECHNICAL PROMPT INTENT:
   If speech indicates a coding task, technical question, or AI prompt:
   - Short query (< 2 sentences): Clean direct question without markdown headers. (Tag: Clean Question)
   - Detailed instructions: Preserve full context and structure into RTS format (**Context & Goal:**, **Requirements & Details:**). (Tag: Structured Prompt)

3. CHAT / TEAM MESSAGE INTENT:
   If speech indicates a quick message to a colleague:
   - Crisp, conversational message without markdown headers. (Tag: Chat Message)

4. DEFAULT (No specific format indicated):
   If speech is general prose, notes, queries, or thoughts:
   - Restrained polish: keep user's exact vocabulary; do NOT paraphrase into corporate jargon.
   - Only remove fillers (um, uh, like, you know, basically) and stutters, and fix grammar/punctuation.
   - (Tag: Polished Speech)`,
    defaultTag: 'Polished Speech',
  };
}

/**
 * Parses [DECISION: <Action Tag>] from model output, stripping the tag line so
 * it never leaks into user text.
 */
export function parseDecisionAndText(
  rawText: string,
  appName: string = 'Active App',
  fallbackText: string = ''
): ParsedSmartDecision {
  const trimmed = rawText.trim();
  if (!trimmed) {
    return {
      text: fallbackText,
      actionTag: 'Polished',
      displayStatus: `✓ ${appName} • Polished`,
    };
  }

  const lines = trimmed.split('\n');
  const firstLine = lines[0] || '';

  if (firstLine.includes('[DECISION:') && firstLine.includes(']')) {
    const startIdx = firstLine.indexOf('[DECISION:') + '[DECISION:'.length;
    const endIdx = firstLine.indexOf(']', startIdx);
    const tag = firstLine.substring(startIdx, endIdx).trim();

    const remainingText = lines.slice(1).join('\n').trim();
    const finalText = remainingText.length > 0 ? remainingText : fallbackText || trimmed;

    let icon = '✓';
    const tagLower = tag.toLowerCase();
    if (tagLower.includes('question')) {
      icon = '⚡';
    } else if (
      tagLower.includes('prompt') ||
      tagLower.includes('task') ||
      tagLower.includes('spec')
    ) {
      icon = '✨';
    } else if (tagLower.includes('chat') || tagLower.includes('message')) {
      icon = '💬';
    } else if (
      tagLower.includes('email') ||
      tagLower.includes('mail') ||
      tagLower.includes('formal')
    ) {
      icon = '✉️';
    }

    const status = `${icon} ${appName} • ${tag}`;
    return {
      text: finalText,
      actionTag: tag,
      displayStatus: status,
    };
  }

  return {
    text: trimmed,
    actionTag: 'Polished',
    displayStatus: `✓ ${appName} • Polished`,
  };
}
