import React from 'react';

const APPS = [
  { name: 'VS Code', role: 'Code comments & docs' },
  { name: 'Slack', role: 'Team updates & threads' },
  { name: 'WhatsApp', role: 'Hinglish & quick chats' },
  { name: 'Gmail', role: 'Polished client emails' },
  { name: 'Notion', role: 'Meeting notes & specs' },
  { name: 'Cursor', role: 'Prompts & refactors' },
  { name: 'Linear', role: 'Issue descriptions' },
  { name: 'Docs', role: 'Long-form proposals' },
];

export function AppStrip() {
  return (
    <section className="border-y border-[var(--border-subtle)] bg-[var(--bg-surface)] py-12">
      <div className="mx-auto max-w-6xl px-6">
        <p className="text-center text-xs font-semibold uppercase tracking-widest text-[var(--text-muted)] mb-8">
          Works directly at your cursor in every application
        </p>

        <div className="grid grid-cols-2 sm:grid-cols-4 lg:grid-cols-8 gap-4 text-center">
          {APPS.map((app) => (
            <div
              key={app.name}
              className="flex flex-col items-center justify-center p-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-surface-raised)]/60 hover:bg-[var(--bg-surface-raised)] transition-all"
            >
              <span className="text-sm font-semibold text-[var(--text-primary)]">{app.name}</span>
              <span className="text-[11px] text-[var(--text-muted)] mt-1">{app.role}</span>
            </div>
          ))}
        </div>
      </div>
    </section>
  );
}
