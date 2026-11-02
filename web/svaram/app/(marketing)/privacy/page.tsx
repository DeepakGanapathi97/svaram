import type { Metadata } from 'next';
import { getLegalDocument, LegalMarkdownRenderer } from '@/lib/server/legal';

export const metadata: Metadata = {
  title: 'Privacy Policy | Svaram',
  description: 'Understand how Svaram protects your privacy with strict zero audio retention and enterprise security.',
};

export default function PrivacyPage() {
  const doc = getLegalDocument('privacy');

  return (
    <div className="py-16 md:py-24">
      <div className="mx-auto max-w-4xl px-6">
        <div className="rounded-2xl border border-[var(--border-subtle)] bg-[var(--bg-surface)] p-8 md:p-12 shadow-sm">
          <LegalMarkdownRenderer content={doc.content} />
        </div>
      </div>
    </div>
  );
}
