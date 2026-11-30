import React from 'react';
import { emailsById, listFeedback } from '@/lib/server/admin/pilot-data';
import { setFeedbackStatusAction } from '@/lib/server/admin/pilot-actions';
import { FeedbackView } from '@/components/pilot-admin/views';

export const dynamic = 'force-dynamic';

export default async function FeedbackPage(props: { searchParams: Promise<{ status?: string }> }) {
  const { status } = await props.searchParams;
  const view = status === 'resolved' ? 'resolved' : 'open';
  const items = await listFeedback(view);
  const emails = await emailsById(Array.from(new Set(items.map((f) => f.user_id as string))));
  return (
    <FeedbackView
      view={view}
      setStatus={setFeedbackStatusAction}
      items={items.map((f) => ({ ...f, email: emails.get(f.user_id) ?? null, error_codes: f.error_codes ?? [], recent_latency_ms: f.recent_latency_ms ?? [] }))}
    />
  );
}
