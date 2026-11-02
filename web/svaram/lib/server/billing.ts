// web/svaram/lib/server/billing.ts
// Wrappers for minutes ledger SQL functions and dictation event telemetry

import { getDbClient } from './db';
import { AppError } from './errors';

export interface BeginDictationResult {
  status: 'proceed' | 'refused';
  code?: string;
  replayed?: boolean;
  dictation_id: string;
  billed_seconds?: number;
  from_trial?: number;
  from_paid?: number;
  remaining_trial?: number;
  remaining_paid?: number;
  available_seconds?: number;
}

export interface ReverseDictationResult {
  status: 'reversed' | 'already_reversed' | 'not_found';
  dictation_id: string;
  reversed_seconds?: number;
  remaining_trial?: number;
  remaining_paid?: number;
}

export interface DictationEventData {
  id: string;
  user_id: string;
  platform: string;
  client_version: string;
  mode: string;
  route_id: string;
  prompt_version: string;
  audio_format: string;
  audio_bytes: number;
  server_duration_seconds: number;
  client_estimated_seconds?: number | null;
  fraud_flag: boolean;
  billed_trial_seconds: number;
  billed_paid_seconds: number;
  input_tokens?: number;
  audio_tokens?: number;
  output_tokens?: number;
  thinking_tokens?: number;
  cost_micro_usd?: number;
  timings_server: Record<string, number>;
  timings_client?: Record<string, number>;
  status: 'ok' | 'reversed' | 'failed' | 'refused';
  error_code?: string | null;
  insertion_outcome?: string | null;
  network_type?: string | null;
  connection_reused?: boolean | null;
}

/**
 * Initiates dictation billing, checks user status, wallet balance, and inserts usage ledger hold.
 */
export async function beginDictation(
  userId: string,
  dictationId: string,
  estimatedSeconds: number,
  graceSeconds: number = 60
): Promise<BeginDictationResult> {
  const db = getDbClient();
  const { data, error } = await db.rpc('begin_dictation', {
    p_user_id: userId,
    p_dictation_id: dictationId,
    p_estimated_seconds: estimatedSeconds,
    p_grace_seconds: graceSeconds,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to initiate dictation billing: ${error.message}`);
  }

  const result = data as BeginDictationResult;
  if (result.status === 'refused') {
    switch (result.code) {
      case 'ACCOUNT_PENDING':
        throw new AppError('ACCOUNT_PENDING', 'Your account is pending founder approval.');
      case 'ACCOUNT_SUSPENDED':
        throw new AppError('ACCOUNT_SUSPENDED', 'Your account has been suspended.');
      case 'INSUFFICIENT_BALANCE':
        throw new AppError('INSUFFICIENT_BALANCE', 'Insufficient wallet balance. Please top up your minutes.');
      case 'WALLET_INACTIVE':
        throw new AppError('ACCOUNT_PENDING', 'Your wallet is not active.');
      case 'INVALID_SECONDS':
        throw new AppError('INVALID_REQUEST', 'Invalid dictation duration specified.');
      default:
        throw new AppError('INTERNAL', `Dictation refused with code: ${result.code}`);
    }
  }

  return result;
}

/**
 * Reverses held usage on speech engine error or no-speech detection (SEC-05).
 */
export async function reverseDictation(
  dictationId: string,
  reason?: string
): Promise<ReverseDictationResult> {
  const db = getDbClient();
  const { data, error } = await db.rpc('reverse_dictation', {
    p_dictation_id: dictationId,
    p_reason: reason || 'dictation_cancelled',
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to reverse dictation: ${error.message}`);
  }

  return data as ReverseDictationResult;
}

/**
 * Completes dictation by attaching final telemetry to ledger entry metadata.
 */
export async function completeDictation(
  dictationId: string,
  telemetry: Record<string, unknown>
): Promise<void> {
  const db = getDbClient();
  const { error } = await db.rpc('complete_dictation', {
    p_dictation_id: dictationId,
    p_telemetry: telemetry,
  });

  if (error) {
    console.error(`[completeDictation] Failed for ${dictationId}:`, error.message);
  }
}

/**
 * Inserts or updates a dictation event row in dictation_events table.
 */
export async function recordDictationEvent(
  event: DictationEventData
): Promise<void> {
  const db = getDbClient();
  const { error } = await db.from('dictation_events').upsert(event);

  if (error) {
    console.error(`[recordDictationEvent] Failed for ${event.id}:`, error.message);
  }
}
