// Usage metering for proxied dictations. Pure Web APIs, no imports, so tests
// load it directly. Nothing here keeps or logs request or response text: the
// stream is scanned only for Gemini's numeric `usageMetadata`.

export type TokenUsage = {
  promptTokens: number;
  outputTokens: number;
  thinkingTokens: number;
  audioTokens?: number;
};

export type ClientMeta = {
  mode: string | null;
  appCategory: string | null;
  audioSeconds: number | null;
  speechSeconds: number | null;
  clientVersion: string | null;
};

export const MODES = [
  'smart_contextual',
  'direct',
  'structured_prompt',
  'polish',
  'key_points',
  'formal',
  'short',
  'long',
  'edit_selection',
  'transform',
] as const;

export const APP_CATEGORIES = ['code', 'ai_assistant', 'email', 'chat', 'notes', 'general'] as const;

const MAX_CLIP_SECONDS = 1800;
// gemini-3.5-flash-lite list price, USD per million tokens.
const INPUT_USD_PER_M = 0.3;
const OUTPUT_USD_PER_M = 2.5;

function count(value: unknown): number {
  return typeof value === 'number' && Number.isFinite(value) && value >= 0 ? Math.floor(value) : 0;
}

export function extractUsage(sse: string): TokenUsage | null {
  let found: TokenUsage | null = null;
  for (const line of sse.split(/\r?\n/)) {
    if (!line.startsWith('data:') || !line.includes('usageMetadata')) continue;
    try {
      const meta = JSON.parse(line.slice(5).trim())?.usageMetadata;
      if (!meta || typeof meta !== 'object') continue;
      const audio = Array.isArray(meta.promptTokensDetails)
        ? meta.promptTokensDetails.find((d: { modality?: string }) => d?.modality === 'AUDIO')
        : undefined;
      found = {
        promptTokens: count(meta.promptTokenCount),
        outputTokens: count(meta.candidatesTokenCount),
        thinkingTokens: count(meta.thoughtsTokenCount),
        audioTokens: count(audio?.tokenCount),
      };
    } catch {
      // A malformed chunk never blocks the stream; it is just not metered.
    }
  }
  return found;
}

// Tokens times USD per million tokens equals micro-dollars.
export function costUsdMicros(usage: TokenUsage): number {
  return Math.round(
    usage.promptTokens * INPUT_USD_PER_M + (usage.outputTokens + usage.thinkingTokens) * OUTPUT_USD_PER_M
  );
}

// Returns a stream that yields the upstream bytes unchanged and calls `onDone`
// once with the usage (or null if the client aborted or none was sent). Only
// lines carrying usageMetadata are retained, so memory stays bounded.
export function meterStream(
  source: ReadableStream<Uint8Array>,
  onDone: (usage: TokenUsage | null) => void
): ReadableStream<Uint8Array> {
  const decoder = new TextDecoder();
  let pending = '';
  let usageLines = '';
  let reported = false;
  const report = (usage: TokenUsage | null) => {
    if (reported) return;
    reported = true;
    onDone(usage);
  };
  const scan = (text: string, final: boolean) => {
    pending += text;
    const lines = pending.split('\n');
    pending = final ? '' : lines.pop() ?? '';
    for (const line of lines) if (line.includes('usageMetadata')) usageLines = line;
  };

  const reader = source.getReader();
  return new ReadableStream<Uint8Array>({
    async pull(controller) {
      try {
        const { done, value } = await reader.read();
        if (done) {
          scan(decoder.decode(), true);
          controller.close();
          report(extractUsage(usageLines));
          return;
        }
        scan(decoder.decode(value, { stream: true }), false);
        controller.enqueue(value);
      } catch (err) {
        report(null);
        controller.error(err);
      }
    },
    async cancel(reason) {
      report(null);
      await reader.cancel(reason);
    },
  });
}

function pick<T extends string>(value: string | null, allowed: readonly T[]): T | null {
  return value && (allowed as readonly string[]).includes(value) ? (value as T) : null;
}

function seconds(value: string | null): number | null {
  if (value === null || !/^\d{1,4}(\.\d{1,3})?$/.test(value)) return null;
  const n = Number(value);
  return n >= 0 && n <= MAX_CLIP_SECONDS ? n : null;
}

export function parseClientMeta(headers: Headers): ClientMeta {
  const version = headers.get('x-svaram-client-version');
  return {
    mode: pick(headers.get('x-svaram-mode'), MODES),
    appCategory: pick(headers.get('x-svaram-app-category'), APP_CATEGORIES),
    audioSeconds: seconds(headers.get('x-svaram-audio-seconds')),
    speechSeconds: seconds(headers.get('x-svaram-speech-seconds')),
    clientVersion: version && /^\d{1,4}(\.\d{1,4}){0,3}$/.test(version) ? version : null,
  };
}
