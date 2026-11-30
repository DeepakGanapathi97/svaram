import 'server-only';

export type LogLevel = 'info' | 'warn' | 'error';

export interface LogContext {
  requestId?: string;
  userId?: string;
  event: string;
  durationMs?: number;
  [key: string]: unknown;
}

function sanitize(context: LogContext): Record<string, unknown> {
  const sanitized: Record<string, unknown> = {};

  for (const [key, value] of Object.entries(context)) {
    // Redact sensitive or forbidden fields strictly
    const lowerKey = key.toLowerCase();
    if (
      lowerKey.includes('token') ||
      lowerKey.includes('secret') ||
      lowerKey.includes('key') ||
      lowerKey.includes('audio') ||
      lowerKey.includes('transcript') ||
      lowerKey.includes('password') ||
      lowerKey.includes('authorization')
    ) {
      if (typeof value === 'string') {
        sanitized[key] = `[REDACTED_LEN_${value.length}]`;
      } else if (Buffer.isBuffer(value) || value instanceof Uint8Array) {
        sanitized[key] = `[REDACTED_BYTES_${value.byteLength}]`;
      } else {
        sanitized[key] = '[REDACTED]';
      }
      continue;
    }

    sanitized[key] = value;
  }

  return sanitized;
}

function emit(level: LogLevel, context: LogContext): void {
  const payload = {
    timestamp: new Date().toISOString(),
    level,
    ...sanitize(context),
  };

  const line = JSON.stringify(payload);
  if (level === 'error') {
    console.error(line);
  } else if (level === 'warn') {
    console.warn(line);
  } else {
    console.log(line);
  }
}

export const log = {
  info: (context: LogContext) => emit('info', context),
  warn: (context: LogContext) => emit('warn', context),
  error: (context: LogContext) => emit('error', context),
};
