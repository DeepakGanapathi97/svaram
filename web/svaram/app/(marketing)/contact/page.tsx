import type { Metadata } from 'next';
import { getLegalDocument, LegalMarkdownRenderer } from '@/lib/server/legal';

export const metadata: Metadata = {
  title: 'Contact Us | Svaram',
  description: 'Get in touch with Svaram Technologies support, management, and our statutory Grievance Officer.',
};

export default function ContactPage() {
  const doc = getLegalDocument('contact');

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
