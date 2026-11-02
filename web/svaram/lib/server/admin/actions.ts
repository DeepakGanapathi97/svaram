'use server';

import { revalidatePath } from 'next/cache';
import { assertAdminAction } from './guard';
import { getDbClient } from '../db';
import { AppError } from '../errors';
import { invalidateRouteCache } from '../models/router';

export async function approveUserAction(userId: string) {
  const session = await assertAdminAction();
  const db = getDbClient();

  // 1. Update profile status to approved
  const { error: profileError } = await db
    .from('profiles')
    .update({
      status: 'approved',
      approved_at: new Date().toISOString(),
    })
    .eq('id', userId);

  if (profileError) {
    throw new AppError('INTERNAL', `Failed to approve profile: ${profileError.message}`);
  }

  // 2. Grant trial (60 minutes standard)
  const { data: trialResult, error: trialError } = await db.rpc('grant_trial', {
    p_user_id: userId,
    p_granted_by: session.adminId,
  });

  // 3. Write audit log
  await db.from('admin_audit_logs').insert({
    admin_id: session.adminId,
    target_user_id: userId,
    action: 'approve',
    details: { result: trialResult, error: trialError?.message },
  });

  revalidatePath('/admin');
  revalidatePath('/admin/users');
  revalidatePath(`/admin/users/${userId}`);
  return { success: true, result: trialResult };
}

export async function rejectUserAction(userId: string, reason: string) {
  if (!reason || reason.trim().length < 3) {
    throw new AppError('INVALID_REQUEST', 'A reason of at least 3 characters is required to reject');
  }

  const session = await assertAdminAction();
  const db = getDbClient();

  const { error: profileError } = await db
    .from('profiles')
    .update({
      status: 'rejected',
    })
    .eq('id', userId);

  if (profileError) {
    throw new AppError('INTERNAL', `Failed to reject profile: ${profileError.message}`);
  }

  await db.from('admin_audit_logs').insert({
    admin_id: session.adminId,
    target_user_id: userId,
    action: 'reject',
    details: { reason: reason.trim() },
  });

  revalidatePath('/admin');
  revalidatePath('/admin/users');
  revalidatePath(`/admin/users/${userId}`);
  return { success: true };
}

export async function suspendUserAction(userId: string, reason: string) {
  if (!reason || reason.trim().length < 3) {
    throw new AppError('INVALID_REQUEST', 'A reason of at least 3 characters is required to suspend');
  }

  const session = await assertAdminAction();
  const db = getDbClient();

  const { error: profileError } = await db
    .from('profiles')
    .update({
      status: 'suspended',
    })
    .eq('id', userId);

  if (profileError) {
    throw new AppError('INTERNAL', `Failed to suspend profile: ${profileError.message}`);
  }

  await db
    .from('wallets')
    .update({ status: 'suspended' })
    .eq('user_id', userId);

  await db.from('admin_audit_logs').insert({
    admin_id: session.adminId,
    target_user_id: userId,
    action: 'suspend',
    details: { reason: reason.trim() },
  });

  revalidatePath('/admin');
  revalidatePath('/admin/users');
  revalidatePath(`/admin/users/${userId}`);
  return { success: true };
}

export async function reactivateUserAction(userId: string, reason: string) {
  if (!reason || reason.trim().length < 3) {
    throw new AppError('INVALID_REQUEST', 'A reason of at least 3 characters is required to reactivate');
  }

  const session = await assertAdminAction();
  const db = getDbClient();

  const { error: profileError } = await db
    .from('profiles')
    .update({
      status: 'approved',
    })
    .eq('id', userId);

  if (profileError) {
    throw new AppError('INTERNAL', `Failed to reactivate profile: ${profileError.message}`);
  }

  await db
    .from('wallets')
    .update({ status: 'active' })
    .eq('user_id', userId);

  await db.from('admin_audit_logs').insert({
    admin_id: session.adminId,
    target_user_id: userId,
    action: 'reactivate',
    details: { reason: reason.trim() },
  });

  revalidatePath('/admin');
  revalidatePath('/admin/users');
  revalidatePath(`/admin/users/${userId}`);
  return { success: true };
}

export async function grantFoundingCreditAction(userId: string) {
  const session = await assertAdminAction();
  const db = getDbClient();

  // 100 minutes = 6,000 seconds = ₹100 worth
  const { data, error } = await db.rpc('admin_adjust', {
    p_actor_id: session.adminId,
    p_user_id: userId,
    p_seconds: 6000,
    p_reason: 'Founding user promotional credit (₹100 / 100 minutes)',
    p_idempotency_key: `founding-credit-${userId}`,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to grant founding credit: ${error.message}`);
  }

  await db.from('admin_audit_logs').insert({
    admin_id: session.adminId,
    target_user_id: userId,
    action: 'founding_credit',
    details: { result: data },
  });

  revalidatePath('/admin');
  revalidatePath('/admin/users');
  revalidatePath(`/admin/users/${userId}`);
  return { success: true, result: data };
}

export async function adjustUserMinutesAction(
  userId: string,
  minutesDelta: number,
  reason: string
) {
  if (typeof minutesDelta !== 'number' || minutesDelta === 0) {
    throw new AppError('INVALID_REQUEST', 'Adjustment delta in minutes must be a non-zero number');
  }

  if (!reason || reason.trim().length < 3) {
    throw new AppError('INVALID_REQUEST', 'A reason of at least 3 characters is required');
  }

  const session = await assertAdminAction();
  const db = getDbClient();
  const secondsDelta = Math.round(minutesDelta * 60);

  const idempotencyKey = `adj-${userId}-${Date.now()}-${Math.random().toString(36).substring(2, 8)}`;

  const { data, error } = await db.rpc('admin_adjust', {
    p_actor_id: session.adminId,
    p_user_id: userId,
    p_seconds: secondsDelta,
    p_reason: reason.trim(),
    p_idempotency_key: idempotencyKey,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to adjust minutes: ${error.message}`);
  }

  await db.from('admin_audit_logs').insert({
    admin_id: session.adminId,
    target_user_id: userId,
    action: 'adjust_quota',
    details: { minutesDelta, secondsDelta, reason: reason.trim(), result: data },
  });

  revalidatePath('/admin');
  revalidatePath('/admin/users');
  revalidatePath(`/admin/users/${userId}`);
  return { success: true, result: data };
}

export async function setRouteAction(
  routeId: string,
  mode: string,
  kind: string,
  providerModels: Record<string, string>,
  generationSettings: Record<string, unknown>,
  promptVersion: string = 'p_v1',
  fallbackRouteId?: string,
  isEnabled: boolean = true
) {
  const session = await assertAdminAction();
  const db = getDbClient();

  const { data, error } = await db.rpc('admin_set_route', {
    p_actor_id: session.adminId,
    p_route_id: routeId,
    p_mode: mode,
    p_kind: kind,
    p_provider_models: providerModels,
    p_generation_settings: generationSettings,
    p_prompt_version: promptVersion,
    p_fallback_route_id: fallbackRouteId || null,
    p_is_enabled: isEnabled,
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to set model route: ${error.message}`);
  }

  // Clear 60-second module cache immediately
  invalidateRouteCache();
  revalidatePath('/admin/routing');
  return { success: true, result: data };
}

export async function toggleKillSwitchAction(enabled: boolean, message?: string) {
  const session = await assertAdminAction();
  const db = getDbClient();

  const defaultMsg = 'Svaram service is temporarily paused for maintenance.';
  const payload = {
    enabled,
    message: message?.trim() || defaultMsg,
    updated_by: session.adminId,
    updated_at: new Date().toISOString(),
  };

  const { data, error } = await db.rpc('admin_set_flag', {
    p_actor_id: session.adminId,
    p_key: 'kill_switch',
    p_value: payload,
    p_description: 'Global kill switch for hosted dictations',
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to toggle kill switch: ${error.message}`);
  }

  invalidateRouteCache();
  revalidatePath('/admin');
  revalidatePath('/admin/routing');
  return { success: true, result: data };
}

export async function setMinClientVersionsAction(versions: Record<string, string>) {
  const session = await assertAdminAction();
  const db = getDbClient();

  const { data, error } = await db.rpc('admin_set_flag', {
    p_actor_id: session.adminId,
    p_key: 'min_client_versions',
    p_value: versions,
    p_description: 'Minimum supported client application versions',
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to set min client versions: ${error.message}`);
  }

  invalidateRouteCache();
  revalidatePath('/admin/routing');
  return { success: true, result: data };
}

export async function addProviderPriceAction(
  modelId: string,
  priceTextInput: number,
  priceAudioInput: number,
  priceOutput: number,
  usdToInr: number = 88.0,
  effectiveFrom?: string
) {
  const session = await assertAdminAction();
  const db = getDbClient();

  const { data, error } = await db.rpc('admin_add_provider_price', {
    p_actor_id: session.adminId,
    p_model_id: modelId,
    p_text_input: priceTextInput,
    p_audio_input: priceAudioInput,
    p_output: priceOutput,
    p_usd_to_inr: usdToInr,
    p_effective_from: effectiveFrom || new Date().toISOString(),
  });

  if (error) {
    throw new AppError('INTERNAL', `Failed to add provider price: ${error.message}`);
  }

  invalidateRouteCache();
  revalidatePath('/admin/routing');
  return { success: true, result: data };
}
