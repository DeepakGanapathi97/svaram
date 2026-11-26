import 'server-only';
import { ErrorCode, ERROR_CATALOG } from '../shared/errors';

export interface ErrorEnvelope {
  error: {
    code: ErrorCode;
    message: string;
    retryable: boolean;
    request_id: string;
    details?: unknown;
  };
}

export class AppError extends Error {
  public readonly code: ErrorCode;
  public readonly statusCode: number;
  public readonly retryable: boolean;
  public readonly details?: unknown;

  constructor(code: ErrorCode, customMessage?: string, details?: unknown) {
    const entry = ERROR_CATALOG[code] || ERROR_CATALOG.INTERNAL;
    super(customMessage || entry.body);
    this.name = 'AppError';
    this.code = code;
    this.statusCode = entry.status;
    this.retryable = entry.retryable;
    this.details = details;
  }
}

export function buildErrorEnvelope(
  code: ErrorCode,
  requestId: string,
  customMessage?: string,
  details?: unknown
): ErrorEnvelope {
  const entry = ERROR_CATALOG[code] || ERROR_CATALOG.INTERNAL;
  return {
    error: {
      code,
      message: customMessage || entry.body,
      retryable: entry.retryable,
      request_id: requestId,
      ...(details ? { details } : {}),
    },
  };
}

export function toErrorResponse(error: unknown, requestId: string): Response {
  if (error instanceof AppError) {
    const envelope = buildErrorEnvelope(
      error.code,
      requestId,
      error.message,
      error.details
    );
    return new Response(JSON.stringify(envelope), {
      status: error.statusCode,
      headers: {
        'Content-Type': 'application/json',
        'X-Request-Id': requestId,
      },
    });
  }

  // Handle standard or unhandled errors gracefully without leaking internals
  const envelope = buildErrorEnvelope('INTERNAL', requestId);
  return new Response(JSON.stringify(envelope), {
    status: 500,
    headers: {
      'Content-Type': 'application/json',
      'X-Request-Id': requestId,
    },
  });
}
