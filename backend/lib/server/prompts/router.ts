// Port of macos/.../AI/PromptRouter.swift. Pure; imports only sibling pure modules.

import { effectiveCategory, type AppContext } from './context.ts';
import type { OutputMode } from './output-modes.ts';

export type SurfaceRoute = 'ai_and_ide' | 'messaging' | 'email' | 'notes_and_docs' | 'general' | 'studio';
export type RolePolicy = 'omit' | 'explicitOnly' | 'selective' | 'requiredExplicit';
export type Technique =
  | 'verbatim' | 'conversational' | 'conciseDirect' | 'focusedStructured'
  | 'specialistStructured' | 'executiveEmail' | 'structuredNotes' | 'namedStyle';

export type RoutingDecision = {
  surfaceRoute: SurfaceRoute;
  technique: Technique;
  rolePolicy: RolePolicy;
  isSimpleOrConciseQuery: boolean;
};

export function surfaceRoute(ctx: AppContext): SurfaceRoute {
  switch (effectiveCategory(ctx)) {
    case 'AI Assistant':
    case 'Code / IDE':
      return 'ai_and_ide';
    case 'Messaging / Chat':
      return 'messaging';
    case 'Email':
      return 'email';
    case 'Notes / Docs':
      return 'notes_and_docs';
    case 'Studio':
      return 'studio';
    default:
      return 'general';
  }
}

const EXPLICIT_ROLE_MAIN = String.raw`\b(?:work|act|behave|think|reason|respond|reply|write|draft|review|audit|evaluate|design|analyze|analyse|speak)\s+as\s+(?:this\s+(?:user|person|engineer|pm|founder|customer|client|reviewer|author)\b|the\s+(?:user|customer|client|pm|product\s+manager|engineering\s+manager|manager|owner|author|reviewer|architect|auditor|founder|lead)\b|(?:staff|senior|principal|lead|chief|security|privacy|product|engineering|backend|frontend|ios|macos|android|qa|devops|cloud|database|distributed|systems?|ai|ml|ux|legal|financial)\b|(?:a|an)\s+(?!(?:list|bullet|bullets|email|mail|message|note|notes|summary|paragraph|prompt|spec|json|markdown|table|checklist|question|command|sentence|example|test|mock|fallback|bridge|proxy|service|helper|wrapper|alternative|reminder|update)\b)[a-z]{2,}(?:\s+[a-z]{2,}){0,2})`;
const EXPLICIT_ROLE_NAMED = String.raw`\b(?:work|act|think|reply|write|review)\s+as\s+[A-Z][a-z]{1,20}(?:\s+[A-Z][a-z]{1,20})?\b`;
const EXPLICIT_ROLE_PERSPECTIVE = String.raw`\b(?:from\s+(?:this|the)\s+(?:user|customer|client|pm|architect|reviewer|auditor|security)(?:'s)?\s+perspective|adopt\s+(?:the\s+|a\s+)?(?:persona|role|perspective|viewpoint)\s+of|in\s+the\s+(?:persona|role)\s+of|pretend\s+(?:to\s+be|you\s+are))\b`;
const DEEP_ENGINEERING = String.raw`\b(?:architect(?:ure|ural)?|system\s+design|multi[- ]tenant|zero[- ]trust|threat\s+model|security\s+audit|pen(?:etration)?\s+test|vulnerability\s+audit|distributed\s+(?:system|consensus|locking|cache)|state\s+machine\s+design|schema\s+migration|end[- ]to[- ]end\s+(?:pipeline|architecture|spec)|cross[- ]layer|memory\s+leak|race\s+condition|deadlock|concurrency\s+model|key\s+rotation|rls\s+polic|bottleneck|trade[- ]?offs?|acceptance\s+criteria|non[- ]goals|deep\s+contextual\s+engineering|domain[- ]specific)\b`;
const SPEC_ENGINEERING = String.raw`\b(?:design|architect|audit|refactor|migrate|spec\s+out|specification|requirements?|constraints?|verification|latency\s+budget|sla|failure\s+modes?|edge\s+cases?|pipeline|protocol|authentication|authorization|rbac)\b`;

function countMatches(source: string, flags: string, text: string): number {
  return Array.from(text.matchAll(new RegExp(source, flags))).length;
}

function words(text: string): string[] {
  return text.split(/\s+/).filter(Boolean);
}

const graphemes = new Intl.Segmenter(undefined, { granularity: 'grapheme' });
function graphemeCount(text: string): number {
  let n = 0;
  for (const _ of graphemes.segment(text)) n += 1;
  return n;
}

export function detectExplicitRoleRequest(text: string): boolean {
  const trimmed = text.trim();
  if (trimmed === '') return false;
  const lower = trimmed.toLowerCase();
  if (![' as ', 'perspective', 'persona', 'role', 'viewpoint', 'pretend'].some((k) => lower.includes(k))) return false;

  const patterns: [string, string][] = [
    [EXPLICIT_ROLE_MAIN, 'gi'],
    [EXPLICIT_ROLE_NAMED, 'g'],
    [EXPLICIT_ROLE_PERSPECTIVE, 'gi'],
  ];
  for (const [source, flags] of patterns) {
    for (const match of trimmed.matchAll(new RegExp(source, flags))) {
      const at = match.index ?? 0;
      const prefix = trimmed.slice(Math.max(0, at - 28), at).toLowerCase();
      const negated = ['don\'t ', 'do not ', 'never ', 'without ', 'omit ', 'no role', 'avoid ', 'not '].some((p) => prefix.includes(p));
      if (!negated) return true;
    }
  }
  return false;
}

export function detectDeepContextualEngineering(text: string, ctx: AppContext): boolean {
  const trimmed = text.trim();
  if (trimmed === '') return false;
  const wordCount = words(trimmed).length;
  if (wordCount < 7) return false;

  const deepHits = countMatches(DEEP_ENGINEERING, 'gi', trimmed);
  if (deepHits >= 1 && (wordCount >= 10 || deepHits >= 2)) return true;

  const specHits = countMatches(SPEC_ENGINEERING, 'gi', trimmed);
  if (specHits >= 3 && wordCount >= 22) return true;

  return surfaceRoute(ctx) === 'ai_and_ide' && graphemeCount(ctx.selectedText.trim()) >= 120 && specHits >= 2 && wordCount >= 18;
}

export function assessRoutingNeed(args: {
  sourceText?: string | null;
  ctx: AppContext;
  mode: OutputMode;
  enableDynamicPersona: boolean;
  audioDurationSeconds?: number | null;
}): RoutingDecision {
  const { ctx, mode, enableDynamicPersona } = args;
  const route = surfaceRoute(ctx);
  const trimmed = args.sourceText?.trim() ?? null;
  const hasText = trimmed !== null && trimmed !== '';
  const duration = args.audioDurationSeconds ?? null;

  if (mode === 'direct') {
    return { surfaceRoute: route, technique: 'verbatim', rolePolicy: 'omit', isSimpleOrConciseQuery: true };
  }

  const explicitRole = hasText ? detectExplicitRoleRequest(trimmed!) : false;
  const deepEng = hasText ? detectDeepContextualEngineering(trimmed!, ctx) : false;
  const wordCount = hasText ? words(trimmed!).length : 0;
  const lower = trimmed?.toLowerCase() ?? '';
  const isShortQuestion =
    hasText && wordCount <= 22 &&
    (lower.endsWith('?') || ['what ', 'where ', 'why ', 'how ', 'is ', 'does ', 'can '].some((p) => lower.startsWith(p)));

  let simple: boolean;
  if (hasText) simple = !explicitRole && !deepEng && (wordCount <= 20 || isShortQuestion || route === 'messaging');
  else if (duration !== null) simple = duration <= 4.0;
  else simple = false;

  if (mode !== 'smart_contextual') {
    let rolePolicy: RolePolicy;
    if (!enableDynamicPersona) rolePolicy = 'omit';
    else if (mode === 'structured_prompt') {
      if (hasText) rolePolicy = explicitRole ? 'requiredExplicit' : deepEng ? 'selective' : 'omit';
      else rolePolicy = 'selective';
    } else if (mode === 'formal') {
      rolePolicy = hasText ? (explicitRole ? 'requiredExplicit' : 'omit') : 'explicitOnly';
    } else {
      rolePolicy = explicitRole && hasText ? 'requiredExplicit' : 'omit';
    }
    return { surfaceRoute: route, technique: 'namedStyle', rolePolicy, isSimpleOrConciseQuery: simple };
  }

  if (hasText) {
    let rolePolicy: RolePolicy;
    if (!enableDynamicPersona) rolePolicy = 'omit';
    else if (explicitRole) rolePolicy = 'requiredExplicit';
    else if ((route === 'ai_and_ide' && deepEng) || (route === 'general' && deepEng && wordCount >= 20)) rolePolicy = 'selective';
    else rolePolicy = 'omit';

    let technique: Technique;
    if (explicitRole || deepEng) technique = 'specialistStructured';
    else if (route === 'messaging') technique = 'conversational';
    else if (route === 'email') technique = 'executiveEmail';
    else if (simple) technique = 'conciseDirect';
    else if (route === 'notes_and_docs') technique = 'structuredNotes';
    else if (route === 'ai_and_ide') technique = 'focusedStructured';
    else technique = 'conciseDirect';
    return { surfaceRoute: route, technique, rolePolicy, isSimpleOrConciseQuery: simple };
  }

  let rolePolicy: RolePolicy;
  if (!enableDynamicPersona) rolePolicy = 'omit';
  else if (route === 'messaging') rolePolicy = 'omit';
  else if (route === 'email' || route === 'notes_and_docs') rolePolicy = 'explicitOnly';
  else if (route === 'general' && duration !== null && duration <= 4.0) rolePolicy = 'explicitOnly';
  else rolePolicy = 'selective';

  let technique: Technique;
  switch (route) {
    case 'messaging': technique = 'conversational'; break;
    case 'email': technique = 'executiveEmail'; break;
    case 'notes_and_docs': technique = 'structuredNotes'; break;
    case 'ai_and_ide': technique = simple ? 'conciseDirect' : 'focusedStructured'; break;
    default: technique = simple ? 'conciseDirect' : 'conversational';
  }
  return { surfaceRoute: route, technique, rolePolicy, isSimpleOrConciseQuery: simple };
}
