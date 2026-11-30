import React from 'react';
import { emailsById, listNotices } from '@/lib/server/admin/pilot-data';
import { sendNoticeAction } from '@/lib/server/admin/pilot-actions';
import { NoticesView } from '@/components/pilot-admin/views';

export const dynamic = 'force-dynamic';

export default async function NoticesPage() {
  const notices = await listNotices();
  const emails = await emailsById(notices.map((n) => n.user_id).filter(Boolean) as string[]);
  return (
    <NoticesView
      send={sendNoticeAction}
      notices={notices.map((n) => ({ ...n, audience: n.user_id ? emails.get(n.user_id) ?? 'Deleted user' : null }))}
    />
  );
}
