'use client';

import React, { useState, useTransition } from 'react';
import { toggleKillSwitchAction } from '../../lib/server/admin/actions';

interface KillSwitchControlProps {
  initialFlag?: {
    enabled?: boolean;
    message?: string;
    updated_at?: string;
  };
}

export function KillSwitchControl({ initialFlag }: KillSwitchControlProps) {
  const [enabled, setEnabled] = useState(Boolean(initialFlag?.enabled));
  const [message, setMessage] = useState(
    initialFlag?.message || 'Svaram service is temporarily paused for maintenance.'
  );
  const [isPending, startTransition] = useTransition();
  const [feedback, setFeedback] = useState<string | null>(null);

  const handleToggle = () => {
    const nextState = !enabled;
    const confirmMsg = nextState
      ? 'Are you sure you want to PAUSE all hosted dictations? All client requests will immediately return SERVICE_PAUSED (503).'
      : 'Resume all hosted dictations?';

    if (!window.confirm(confirmMsg)) return;

    startTransition(async () => {
      try {
        await toggleKillSwitchAction(nextState, message);
        setEnabled(nextState);
        setFeedback(
          nextState
            ? 'Kill switch ACTIVATED. Dictations paused across all clients.'
            : 'Kill switch DEACTIVATED. Svaram is operational.'
        );
      } catch (err: unknown) {
        setFeedback(`Error: ${(err as Error).message}`);
      }
    });
  };

  const handleUpdateMessage = (e: React.FormEvent) => {
    e.preventDefault();
    startTransition(async () => {
      try {
        await toggleKillSwitchAction(enabled, message);
        setFeedback('Kill switch message updated.');
      } catch (err: unknown) {
        setFeedback(`Error: ${(err as Error).message}`);
      }
    });
  };

  return (
    <div
      className={`border rounded-xl p-6 transition-colors shadow-sm ${
        enabled
          ? 'bg-rose-950/40 border-rose-800'
          : 'bg-zinc-900 border-zinc-800'
      }`}
    >
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <div className="flex items-center gap-2">
            <span
              className={`w-3 h-3 rounded-full ${
                enabled ? 'bg-rose-500 animate-pulse' : 'bg-emerald-400'
              }`}
            />
            <h2 className="text-base font-semibold text-zinc-100">
              Global Service Kill Switch
            </h2>
          </div>
          <p className="text-xs text-zinc-400 mt-1 max-w-xl">
            {enabled
              ? 'ACTIVE: Hosted voice-to-text dictations are PAUSED. All requests reject with SERVICE_PAUSED within 60s.'
              : 'NORMAL: Hosted voice-to-text dictations are OPERATIONAL.'}
          </p>
        </div>

        <div>
          <button
            type="button"
            onClick={handleToggle}
            disabled={isPending}
            className={`px-4 py-2 rounded-lg text-sm font-semibold transition-all shadow-sm ${
              enabled
                ? 'bg-emerald-600 hover:bg-emerald-500 text-white'
                : 'bg-rose-600 hover:bg-rose-500 text-white'
            } disabled:opacity-50`}
          >
            {isPending
              ? 'Updating…'
              : enabled
              ? 'Resume Service'
              : 'Pause Service (Kill Switch)'}
          </button>
        </div>
      </div>

      {feedback && (
        <div
          className={`mt-4 px-3 py-2 rounded text-xs font-mono ${
            enabled ? 'bg-rose-900/60 text-rose-200' : 'bg-zinc-800 text-zinc-200'
          }`}
        >
          {feedback}
        </div>
      )}

      {/* Message Customizer */}
      <form onSubmit={handleUpdateMessage} className="mt-4 pt-4 border-t border-zinc-800/80">
        <label className="block text-xs font-medium text-zinc-400 mb-1.5">
          Service Pause Notice (Returned to Clients in 503 Envelope)
        </label>
        <div className="flex gap-2">
          <input
            type="text"
            value={message}
            onChange={(e) => setMessage(e.target.value)}
            disabled={isPending}
            className="flex-1 bg-zinc-950 border border-zinc-800 rounded-lg px-3 py-1.5 text-xs text-zinc-200 focus:outline-none focus:border-zinc-600"
            placeholder="Svaram service is temporarily paused for maintenance."
          />
          <button
            type="submit"
            disabled={isPending}
            className="px-3 py-1.5 bg-zinc-800 hover:bg-zinc-700 text-zinc-200 text-xs font-medium rounded-lg disabled:opacity-50"
          >
            Update Notice
          </button>
        </div>
      </form>
    </div>
  );
}
