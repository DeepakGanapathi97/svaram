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
    appLower.includes('antigravity') ||
    appLower.includes('cursor') ||
    appLower.includes('xcode') ||
    appLower.includes('vscode')
  ) {
    return {
      directive: `1. If user asks a simple question or short query (< 2 sentences):
   Output a clean, well-punctuated direct question without markdown headers or boilerplate. (Tag: Clean Question)
2. If user speaks detailed instructions, task descriptions, or multi-sentence thoughts:
   CRITICAL: PRESERVE ALL CONTEXT, background rationale, technical constraints, and specific details spoken by the user. Do NOT summarize or discard details into terse bullet points.
   Structure the speech into an agent-ready prompt:
   **Context & Goal:** [Preserve full context, background, and intent in clear, articulate prose]
   **Requirements & Details:** [Clean, comprehensive breakdown of technical requirements and specific steps mentioned]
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
    appLower.includes('messages')
  ) {
    return {
      directive: `Format into a natural, conversational messaging tone with fillers and stutters removed.
Maintain the user's authentic voice and full meaning without markdown headers or formal corporate structures. (Tag: Chat Message)`,
      defaultTag: 'Chat Message',
    };
  }

  if (
    cat.includes('email') ||
    appLower.includes('mail') ||
    appLower.includes('outlook')
  ) {
    return {
      directive: `Polish into an articulate, professional email format with proper paragraphs, courteous tone, and clear flow, retaining every specific detail and action item. (Tag: Executive Email)`,
      defaultTag: 'Executive Email',
    };
  }

  return {
    directive: `Natural conversational polish: correct grammar, stutters, and punctuation while faithfully preserving all context, ideas, and complete thoughts. (Tag: Polished Speech)`,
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
