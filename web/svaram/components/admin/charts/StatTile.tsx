import React from 'react';

export interface StatTileProps {
  label: string;
  value: string | number;
  subtext?: string;
  warning?: boolean;
  warningMessage?: string;
  badge?: string;
}

export function StatTile({
  label,
  value,
  subtext,
  warning,
  warningMessage,
  badge,
}: StatTileProps) {
  return (
    <div
      className={`rounded-xl border p-5 transition-all ${
        warning
          ? 'border-amber-500/50 bg-amber-950/20 text-amber-200'
          : 'border-stone-800 bg-stone-900/60 text-stone-100'
      }`}
    >
      <div className="flex items-center justify-between text-xs font-medium text-stone-400">
        <span>{label}</span>
        {badge && (
          <span className="rounded px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wider bg-stone-800 text-stone-300">
            {badge}
          </span>
        )}
      </div>

      <div className="mt-3 text-2xl font-bold tracking-tight font-feature-settings-cv">
        {value}
      </div>

      {subtext && (
        <div className="mt-1 text-xs text-stone-400">
          {subtext}
        </div>
      )}

      {warning && warningMessage && (
        <div className="mt-2 text-xs font-medium text-amber-400 flex items-center gap-1.5">
          <svg className="h-3.5 w-3.5 shrink-0" fill="currentColor" viewBox="0 0 20 20" aria-hidden="true">
            <path
              fillRule="evenodd"
              d="M8.485 2.495c.673-1.167 2.357-1.167 3.03 0l6.28 10.875c.673 1.167-.17 2.625-1.516 2.625H3.72c-1.347 0-2.189-1.458-1.515-2.625L8.485 2.495zM10 5a.75.75 0 01.75.75v4.5a.75.75 0 01-1.5 0v-4.5A.75.75 0 0110 5zm0 10a1 1 0 100-2 1 1 0 000 2z"
              clipRule="evenodd"
            />
          </svg>
          <span>{warningMessage}</span>
        </div>
      )}
    </div>
  );
}
