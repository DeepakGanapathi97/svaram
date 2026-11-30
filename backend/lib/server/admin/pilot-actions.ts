'use server';

import { headers } from 'next/headers';
import { revalidatePath } from 'next/cache';
import { assertAdminAction } from './guard';
import { getDbClient } from '../db';

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const VERSION = /^\d{1,4}(\.\d{1,4}){0,3}$/;

async function admin() {
  return assertAdminAction((await headers()).get('origin'));
}

function text(form: FormData, key: string): string {
  const value = form.get(key);
  return typeof value === 'string' ? value.trim() : '';
}

async function audit(adminId: string, targetUserId: string | null, action: string, details: Record<string, unknown>) {
  await getDbClient().from('admin_audit_logs').insert({ admin_id: adminId, target_user_id: targetUserId, action, details });
}

export async function setUserStatusAction(form: FormData) {
  const session = await admin();
  const userId = text(form, 'user_id');
  const status = text(form, 'status');
  if (!UUID.test(userId) || !['approved', 'restricted', 'pending_approval'].includes(status)) return;
  const { error } = await getDbClient()
    .from('profiles')
    .update({ status, ...(status === 'approved' ? { approved_at: new Date().toISOString() } : {}) })
    .eq('id', userId);
  if (error) throw new Error(error.message);
  await audit(session.adminId, userId, `status:${status}`, {});
  revalidatePath('/admin/users');
  revalidatePath('/admin');
}

export async function deleteUserAction(form: FormData) {
  const session = await admin();
  const userId = text(form, 'user_id');
  if (!UUID.test(userId) || text(form, 'confirm') !== 'DELETE') return;
  if (userId === session.adminId) return;
  await audit(session.adminId, null, 'delete_user', { user_id: userId });
  const { error } = await getDbClient().auth.admin.deleteUser(userId);
  if (error) throw new Error(error.message);
  revalidatePath('/admin/users');
  revalidatePath('/admin');
}

export async function setFeedbackStatusAction(form: FormData) {
  await admin();
  const id = Number(text(form, 'id'));
  const status = text(form, 'status');
  if (!Number.isInteger(id) || !['open', 'resolved'].includes(status)) return;
  await getDbClient().from('feedback').update({ status }).eq('id', id);
  revalidatePath('/admin/feedback');
}

export async function publishReleaseAction(form: FormData) {
  const session = await admin();
  const version = text(form, 'version');
  const downloadUrl = text(form, 'download_url');
  const sha256 = text(form, 'sha256').toLowerCase();
  const platform = text(form, 'platform') === 'windows' ? 'windows' : 'macos';
  let minSupported = text(form, 'min_supported');
  if (!minSupported) {
    // Keep the previous minimum so a routine release never locks anyone out.
    const { data: previous } = await getDbClient()
      .from('app_releases')
      .select('min_supported')
      .eq('platform', platform)
      .order('published_at', { ascending: false })
      .limit(1)
      .maybeSingle();
    minSupported = previous?.min_supported ?? version;
  }
  if (!VERSION.test(version) || !VERSION.test(minSupported)) throw new Error('Versions look like 1.4.0.');
  if (!/^https:\/\//.test(downloadUrl)) throw new Error('The download URL must start with https://.');
  if (!/^[0-9a-f]{64}$/.test(sha256)) throw new Error('SHA-256 must be 64 hex characters.');
  const { error } = await getDbClient().from('app_releases').insert({
    platform,
    version,
    min_supported: minSupported,
    download_url: downloadUrl,
    sha256,
    notes: text(form, 'notes').slice(0, 4000),
    published_by: session.adminId,
  });
  if (error) throw new Error(error.message);
  await audit(session.adminId, null, 'publish_release', { platform, version, min_supported: minSupported });
  revalidatePath('/admin/releases');
}

export async function sendNoticeAction(form: FormData) {
  const session = await admin();
  const title = text(form, 'title').slice(0, 120);
  const body = text(form, 'body').slice(0, 1000);
  const email = text(form, 'email').toLowerCase();
  const days = Number(text(form, 'expires_days'));
  if (!title || !body) throw new Error('A notice needs a title and a message.');

  let userId: string | null = null;
  if (email) {
    const { data } = await getDbClient().from('profiles').select('id').ilike('email', email).maybeSingle();
    if (!data) throw new Error(`No user with email ${email}.`);
    userId = data.id;
  }
  const { error } = await getDbClient().from('notices').insert({
    user_id: userId,
    title,
    body,
    created_by: session.adminId,
    expires_at: Number.isFinite(days) && days > 0 ? new Date(Date.now() + days * 86_400_000).toISOString() : null,
  });
  if (error) throw new Error(error.message);
  await audit(session.adminId, userId, 'send_notice', { title });
  revalidatePath('/admin/notices');
}
