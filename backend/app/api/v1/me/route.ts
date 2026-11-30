// The signed-in user's account state, pending notices and update status.
// The app calls it at launch and every 6 hours. DELETE removes the account.

import 'server-only';
import { after } from 'next/server';
import { getRequestId } from '../../../../lib/server/request';
import { requireUser } from '../../../../lib/server/session-user';
import { getDbClient } from '../../../../lib/server/db';
import { toErrorResponse } from '../../../../lib/server/errors';
import { json, latestRelease } from '../../../../lib/server/release-store';
import { parseClientMeta } from '../../../../lib/server/usage-meter';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

function normalizeStatus(status: string | null | undefined): 'pending_approval' | 'approved' | 'restricted' {
  if (status === 'approved' || status === 'pending_approval') return status;
  return status ? 'restricted' : 'pending_approval';
}

export async function GET(req: Request): Promise<Response> {
  const requestId = getRequestId(req);
  try {
    const user = await requireUser(req);
    const db = getDbClient();
    const clientVersion = parseClientMeta(req.headers).clientVersion;

    const [profileRes, release, noticesRes, readsRes] = await Promise.all([
      db.from('profiles').select('email, full_name, status').eq('id', user.userId).maybeSingle(),
      latestRelease('macos', clientVersion),
      db
        .from('notices')
        .select('id, user_id, title, body, created_at, expires_at')
        .or(`user_id.is.null,user_id.eq.${user.userId}`)
        .order('created_at', { ascending: false })
        .limit(20),
      db.from('notice_reads').select('notice_id').eq('user_id', user.userId),
    ]);
    if (profileRes.error) throw profileRes.error;
    if (noticesRes.error) throw noticesRes.error;

    const read = new Set((readsRes.data ?? []).map((r) => r.notice_id));
    const now = Date.now();
    const notices = (noticesRes.data ?? [])
      .filter((n) => !read.has(n.id) && (!n.expires_at || Date.parse(n.expires_at) > now))
      .map((n) => ({ id: n.id, title: n.title, body: n.body, created_at: n.created_at }));

    const status = normalizeStatus(profileRes.data?.status);
    // Notices are delivered once; the app shows them as soon as it receives them.
    after(async () => {
      if (notices.length > 0) {
        await db.from('notice_reads').upsert(
          notices.map((n) => ({ notice_id: n.id, user_id: user.userId })),
          { ignoreDuplicates: true }
        );
      }
      await db
        .from('profiles')
        .update({ last_seen_at: new Date().toISOString(), ...(clientVersion ? { client_version: clientVersion } : {}) })
        .eq('id', user.userId);
    });

    return json(
      {
        user_id: user.userId,
        email: profileRes.data?.email ?? user.email,
        full_name: profileRes.data?.full_name ?? null,
        status,
        // The token's status claim lags the database until the next refresh.
        refresh_session: status !== user.status,
        notices,
        update: release,
      },
      200,
      requestId
    );
  } catch (err) {
    return toErrorResponse(err, requestId);
  }
}

export async function DELETE(req: Request): Promise<Response> {
  const requestId = getRequestId(req);
  try {
    const user = await requireUser(req);
    // Cascades to profiles, usage_events, feedback and notice_reads.
    const { error } = await getDbClient().auth.admin.deleteUser(user.userId);
    if (error) throw error;
    return json(null, 204, requestId);
  } catch (err) {
    return toErrorResponse(err, requestId);
  }
}
