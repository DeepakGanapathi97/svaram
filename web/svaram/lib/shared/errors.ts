/**
 * lib/shared/errors.ts
 *
 * Canonical error codes, HTTP status mapping, and consumer-safe messages.
 * Shared across server and client UI (UI/UX §9.4).
 * Banned: Zero vendor or model names in consumer copy.
 */

export type ErrorCode =
  | 'UNAUTHENTICATED'
  | 'ACCOUNT_PENDING'
  | 'ACCOUNT_SUSPENDED'
  | 'INSUFFICIENT_BALANCE'
  | 'INVALID_REQUEST'
  | 'AUDIO_TOO_LONG'
  | 'AUDIO_UNSUPPORTED'
  | 'NO_SPEECH_DETECTED'
  | 'CLIENT_UPDATE_REQUIRED'
  | 'RATE_LIMITED'
  | 'ENGINE_UNAVAILABLE'
  | 'SERVICE_PAUSED'
  | 'INTERNAL';

export interface ErrorCatalogEntry {
  status: number;
  title: string;
  body: string;
  action?: string;
  retryable: boolean;
}

export const ERROR_CATALOG: Record<ErrorCode, ErrorCatalogEntry> = {
  INSUFFICIENT_BALANCE: {
    status: 402,
    title: 'Out of minutes',
    body: 'Your dictation is saved. Add minutes from ₹10.',
    action: 'Top up',
    retryable: false,
  },
  NO_SPEECH_DETECTED: {
    status: 422,
    title: "Didn't catch that",
    body: 'No charge. Try again a little closer to the mic.',
    action: 'Retry',
    retryable: true,
  },
  ENGINE_UNAVAILABLE: {
    status: 503,
    title: "Couldn't finish",
    body: "Saved to History. We'll retry automatically.",
    action: 'Retry',
    retryable: true,
  },
  RATE_LIMITED: {
    status: 429,
    title: 'One moment',
    body: "You're going fast. Try again in a few seconds.",
    retryable: true,
  },
  UNAUTHENTICATED: {
    status: 401,
    title: 'Please sign in again',
    body: 'Your session expired.',
    action: 'Sign in',
    retryable: false,
  },
  ACCOUNT_PENDING: {
    status: 403,
    title: 'Account pending approval',
    body: "Your early access registration is under review. We'll notify you as soon as your account is approved.",
    action: 'Check status',
    retryable: false,
  },
  ACCOUNT_SUSPENDED: {
    status: 403,
    title: 'Account paused',
    body: 'Contact support to restore access.',
    action: 'Contact',
    retryable: false,
  },
  CLIENT_UPDATE_REQUIRED: {
    status: 426,
    title: 'Update Svaram',
    body: 'This version is no longer supported.',
    action: 'Update',
    retryable: false,
  },
  AUDIO_TOO_LONG: {
    status: 413,
    title: 'That was a long one',
    body: 'Dictations can be up to 10 minutes. Try splitting it.',
    retryable: false,
  },
  AUDIO_UNSUPPORTED: {
    status: 415,
    title: 'Unsupported audio format',
    body: 'Please record audio using AAC, Opus, or WAV.',
    retryable: false,
  },
  SERVICE_PAUSED: {
    status: 503,
    title: 'Service paused',
    body: 'Svaram service is temporarily paused for scheduled maintenance.',
    retryable: true,
  },
  INVALID_REQUEST: {
    status: 400,
    title: 'Invalid request',
    body: 'The request payload or parameters were malformed.',
    retryable: false,
  },
  INTERNAL: {
    status: 500,
    title: 'Something went wrong',
    body: 'An unexpected internal error occurred. Please try again.',
    action: 'Retry',
    retryable: true,
  },
};
