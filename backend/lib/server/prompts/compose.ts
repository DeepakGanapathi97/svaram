// Turns a client request (kind + parameters) into the exact Gemini request the macOS client
// used to build itself: system instruction, user text, and generation config. Pure.

import { EMPTY_CONTEXT, type AppContext } from './context.ts';
import { OUTPUT_MODES, type OutputMode } from './output-modes.ts';
import {
  buildSystemInstruction,
  buildTextTransformSystemInstruction,
  dictationUserText,
  smartTransformUserText,
  transformUserText,
} from './builder.ts';

export const PROMPT_VERSION = '2026-11-30.1';
export const MAX_OUTPUT_TOKENS = 8192;

export const ENVELOPE_SCHEMA = {
  type: 'object',
  properties: {
    original_transcript: { type: 'string' },
    decision: { type: 'string' },
    formatted_text: { type: 'string' },
  },
  required: ['original_transcript', 'decision', 'formatted_text'],
  propertyOrdering: ['original_transcript', 'decision', 'formatted_text'],
};

export type ComposeKind = 'dictate' | 'smart_transform' | 'transform';

export type ComposeParams = {
  mode?: OutputMode;
  skipPolishing?: boolean;
  appContext?: Partial<AppContext>;
  dictionaryTerms?: string[];
  customInstruction?: string;
  includeCursorContext?: boolean;
  enableDynamicPersona?: boolean;
  audioDurationSeconds?: number | null;
  sourceText?: string;
};

export type Composed = {
  systemInstruction: string;
  userText: string;
  generationConfig: Record<string, unknown>;
};

export function normalizeContext(input: Partial<AppContext> | undefined): AppContext {
  const str = (v: unknown, fallback: string) => (typeof v === 'string' ? v : fallback);
  return {
    appName: str(input?.appName, EMPTY_CONTEXT.appName),
    bundleId: str(input?.bundleId, ''),
    category: str(input?.category, 'General'),
    windowTitle: str(input?.windowTitle, ''),
    documentName: str(input?.documentName, ''),
    selectedText: str(input?.selectedText, ''),
    surroundingText: str(input?.surroundingText, ''),
    isSecureField: input?.isSecureField === true,
  };
}

export function isOutputMode(value: unknown): value is OutputMode {
  return typeof value === 'string' && (OUTPUT_MODES as readonly string[]).includes(value);
}

export function compose(kind: ComposeKind, p: ComposeParams): Composed {
  const appContext = normalizeContext(p.appContext);
  const dictionaryTerms = p.dictionaryTerms ?? [];
  const includeCursorContext = p.includeCursorContext ?? true;
  const enableDynamicPersona = p.enableDynamicPersona ?? true;

  if (kind === 'dictate') {
    const mode = p.mode ?? 'smart_contextual';
    const skipPolishing = p.skipPolishing ?? false;
    const styled = mode !== 'direct' && !skipPolishing;
    return {
      systemInstruction: buildSystemInstruction({
        mode,
        skipPolishing,
        appContext,
        dictionaryTerms,
        customInstruction: p.customInstruction ?? '',
        includeCursorContext,
        enableDynamicPersona,
        sourceText: null,
        audioDurationSeconds: p.audioDurationSeconds ?? null,
      }),
      userText: dictationUserText(styled),
      generationConfig: {
        maxOutputTokens: MAX_OUTPUT_TOKENS,
        temperature: 0,
        ...(styled ? { responseMimeType: 'application/json', responseSchema: ENVELOPE_SCHEMA } : {}),
        thinkingConfig: { thinkingLevel: 'minimal' },
      },
    };
  }

  const sourceText = p.sourceText ?? '';
  if (kind === 'smart_transform') {
    return {
      systemInstruction: buildSystemInstruction({
        mode: 'smart_contextual',
        skipPolishing: false,
        appContext,
        dictionaryTerms,
        includeCursorContext,
        enableDynamicPersona,
        sourceText,
      }),
      userText: smartTransformUserText(sourceText),
      generationConfig: {
        maxOutputTokens: MAX_OUTPUT_TOKENS,
        temperature: 0,
        responseMimeType: 'application/json',
        responseSchema: ENVELOPE_SCHEMA,
        thinkingConfig: { thinkingLevel: 'minimal' },
      },
    };
  }

  const mode = p.mode ?? 'polish';
  return {
    systemInstruction: buildTextTransformSystemInstruction({
      targetMode: mode,
      customSystemInstruction: p.customInstruction ?? '',
      appContext,
      dictionaryTerms,
      includeCursorContext,
      enableDynamicPersona,
      sourceText,
    }),
    userText: transformUserText(mode, sourceText),
    generationConfig: {
      maxOutputTokens: MAX_OUTPUT_TOKENS,
      temperature: mode === 'direct' ? 0 : 0.2,
      thinkingConfig: { thinkingLevel: 'minimal' },
    },
  };
}

// ---- Request parsing for POST /api/v1/compose ----

const AUDIO_MIME_TYPES = ['audio/wav', 'audio/aac', 'audio/mp4', 'audio/ogg', 'audio/webm', 'audio/mpeg'];
const LIMITS = {
  text: 8_000,
  sourceText: 40_000,
  customInstruction: 8_000,
  dictionaryTerms: 400,
  dictionaryTerm: 120,
};

export type ComposeRequest = { kind: ComposeKind; params: ComposeParams; audio?: { mimeType: string; data: string } };

function clip(value: unknown, max: number): string | undefined {
  return typeof value === 'string' ? value.slice(0, max) : undefined;
}

export function parseComposeRequest(raw: unknown): { ok: true; request: ComposeRequest } | { ok: false; message: string } {
  if (!raw || typeof raw !== 'object' || Array.isArray(raw)) return { ok: false, message: 'Body must be a JSON object.' };
  const r = raw as Record<string, unknown>;
  const kind = r.kind;
  if (kind !== 'dictate' && kind !== 'smart_transform' && kind !== 'transform') {
    return { ok: false, message: 'kind must be dictate, smart_transform or transform.' };
  }
  const p = (r.params && typeof r.params === 'object' ? r.params : {}) as Record<string, unknown>;
  if (p.mode !== undefined && !isOutputMode(p.mode)) return { ok: false, message: 'Unknown mode.' };
  const ctx = (p.appContext && typeof p.appContext === 'object' ? p.appContext : {}) as Record<string, unknown>;
  const terms = Array.isArray(p.dictionaryTerms)
    ? p.dictionaryTerms.filter((t): t is string => typeof t === 'string').slice(0, LIMITS.dictionaryTerms).map((t) => t.slice(0, LIMITS.dictionaryTerm))
    : [];
  const duration = typeof p.audioDurationSeconds === 'number' && Number.isFinite(p.audioDurationSeconds) && p.audioDurationSeconds >= 0
    ? p.audioDurationSeconds
    : null;

  const params: ComposeParams = {
    mode: p.mode as OutputMode | undefined,
    skipPolishing: p.skipPolishing === true,
    appContext: {
      appName: clip(ctx.appName, 200),
      bundleId: clip(ctx.bundleId, 200),
      category: clip(ctx.category, 60),
      windowTitle: clip(ctx.windowTitle, 500),
      documentName: clip(ctx.documentName, 500),
      selectedText: clip(ctx.selectedText, LIMITS.text),
      surroundingText: clip(ctx.surroundingText, LIMITS.text),
      isSecureField: ctx.isSecureField === true,
    },
    dictionaryTerms: terms,
    customInstruction: clip(p.customInstruction, LIMITS.customInstruction) ?? '',
    includeCursorContext: p.includeCursorContext !== false,
    enableDynamicPersona: p.enableDynamicPersona !== false,
    audioDurationSeconds: duration,
    sourceText: clip(p.sourceText, LIMITS.sourceText),
  };

  let audio: ComposeRequest['audio'];
  if (kind === 'dictate') {
    const a = r.audio as Record<string, unknown> | undefined;
    if (!a || typeof a.data !== 'string' || typeof a.mimeType !== 'string') return { ok: false, message: 'dictate needs audio.mimeType and audio.data.' };
    if (!AUDIO_MIME_TYPES.includes(a.mimeType)) return { ok: false, message: 'Unsupported audio type.' };
    if (!/^[A-Za-z0-9+/]+={0,2}$/.test(a.data) || a.data.length < 64) return { ok: false, message: 'audio.data must be base64.' };
    audio = { mimeType: a.mimeType, data: a.data };
  } else if (!params.sourceText || params.sourceText.trim() === '') {
    return { ok: false, message: 'Text requests need params.sourceText.' };
  }
  return { ok: true, request: { kind, params, audio } };
}

// The Gemini streamGenerateContent body, shaped exactly as the macOS client sent it.
export function geminiBody(request: ComposeRequest): string {
  const composed = compose(request.kind, request.params);
  const parts: Record<string, unknown>[] = [];
  if (request.audio) parts.push({ inline_data: { mime_type: request.audio.mimeType, data: request.audio.data } });
  parts.push({ text: composed.userText });
  return JSON.stringify({
    contents: [{ role: 'user', parts }],
    generationConfig: composed.generationConfig,
    systemInstruction: { parts: [{ text: composed.systemInstruction }] },
  });
}

export function usageMode(request: ComposeRequest): string {
  if (request.kind === 'dictate') return request.params.mode ?? 'smart_contextual';
  return 'transform';
}
