'use client';

import React, { useState, useTransition } from 'react';
import { setRouteAction } from '../../lib/server/admin/actions';

export interface ModelRouteItem {
  id: string;
  mode: string;
  kind: string;
  provider_models: Record<string, string>;
  generation_settings: Record<string, unknown>;
  prompt_version: string;
  fallback_route_id: string | null;
  is_enabled: boolean;
  updated_at: string;
}

interface RouteEditorProps {
  routes: ModelRouteItem[];
}

export function RouteEditor({ routes }: RouteEditorProps) {
  const [routeList, setRouteList] = useState(routes);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [isPending, startTransition] = useTransition();
  const [feedback, setFeedback] = useState<string | null>(null);

  // Form state for editing
  const [editModel, setEditModel] = useState('');
  const [editKind, setEditKind] = useState('single-pass');
  const [editTemperature, setEditTemperature] = useState(0.2);
  const [editMaxTokens, setEditMaxTokens] = useState(2048);

  const startEdit = (route: ModelRouteItem) => {
    setEditingId(route.id);
    const primary =
      route.provider_models?.primary ||
      route.provider_models?.rewrite ||
      route.provider_models?.transcribe ||
      'gemini-3.5-flash-lite';
    setEditModel(primary);
    setEditKind(route.kind);
    setEditTemperature(
      typeof route.generation_settings?.temperature === 'number'
        ? route.generation_settings.temperature
        : 0.2
    );
    setEditMaxTokens(
      typeof route.generation_settings?.max_output_tokens === 'number'
        ? route.generation_settings.max_output_tokens
        : 2048
    );
  };

  const handleSave = (route: ModelRouteItem) => {
    startTransition(async () => {
      try {
        let providerModels: Record<string, string> = {};
        if (editKind === 'single-pass') {
          providerModels = { primary: editModel };
        } else if (editKind === 'two-pass') {
          providerModels = { transcribe: editModel, rewrite: editModel };
        } else {
          providerModels = { transcribe: editModel };
        }

        const genSettings = {
          temperature: editTemperature,
          max_output_tokens: editMaxTokens,
          minimal_thinking: true,
        };

        await setRouteAction(
          route.id,
          route.mode,
          editKind,
          providerModels,
          genSettings,
          route.prompt_version,
          route.fallback_route_id || undefined,
          route.is_enabled
        );

        setRouteList((prev) =>
          prev.map((r) =>
            r.id === route.id
              ? {
                  ...r,
                  kind: editKind,
                  provider_models: providerModels,
                  generation_settings: genSettings,
                  updated_at: new Date().toISOString(),
                }
              : r
          )
        );

        setEditingId(null);
        setFeedback(`Route ${route.id} updated successfully. Router cache cleared.`);
      } catch (err: unknown) {
        setFeedback(`Error: ${(err as Error).message}`);
      }
    });
  };

  const handleToggleEnable = (route: ModelRouteItem) => {
    startTransition(async () => {
      try {
        const nextEnabled = !route.is_enabled;
        await setRouteAction(
          route.id,
          route.mode,
          route.kind,
          route.provider_models,
          route.generation_settings,
          route.prompt_version,
          route.fallback_route_id || undefined,
          nextEnabled
        );

        setRouteList((prev) =>
          prev.map((r) => (r.id === route.id ? { ...r, is_enabled: nextEnabled } : r))
        );
        setFeedback(`Route ${route.id} is now ${nextEnabled ? 'ENABLED' : 'DISABLED'}.`);
      } catch (err: unknown) {
        setFeedback(`Error: ${(err as Error).message}`);
      }
    });
  };

  return (
    <div className="bg-zinc-900 border border-zinc-800 rounded-xl overflow-hidden shadow-sm">
      <div className="px-6 py-4 border-b border-zinc-800 flex flex-wrap items-center justify-between gap-2">
        <div>
          <h2 className="text-base font-semibold text-zinc-100">
            Model Routing & Execution Config
          </h2>
          <p className="text-xs text-zinc-400 mt-0.5">
            Configure provider model selection, execution pipeline (single-pass vs two-pass), and parameters
          </p>
        </div>
      </div>

      {feedback && (
        <div className="mx-6 mt-4 px-3 py-2 bg-zinc-800 text-zinc-200 text-xs font-mono rounded">
          {feedback}
        </div>
      )}

      <div className="overflow-x-auto">
        <table className="w-full text-left text-sm border-collapse">
          <thead>
            <tr className="bg-zinc-950/60 text-zinc-400 text-xs uppercase tracking-wider border-b border-zinc-800">
              <th className="px-4 py-3">Route ID</th>
              <th className="px-4 py-3">Mode</th>
              <th className="px-4 py-3">Pipeline Kind</th>
              <th className="px-4 py-3">Model(s)</th>
              <th className="px-4 py-3">Parameters</th>
              <th className="px-4 py-3 text-center">Status</th>
              <th className="px-4 py-3 text-right">Actions</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-zinc-800/80 text-zinc-200">
            {routeList.map((route) => {
              const isEditing = editingId === route.id;
              const modelsStr = Object.entries(route.provider_models || {})
                .map(([k, v]) => `${k}: ${v}`)
                .join(', ');

              return (
                <tr key={route.id} className="hover:bg-zinc-800/40 transition-colors">
                  <td className="px-4 py-3 font-mono text-xs font-medium text-zinc-100">
                    {route.id}
                  </td>
                  <td className="px-4 py-3 text-xs">
                    <span className="font-semibold text-zinc-300 uppercase">{route.mode}</span>
                  </td>
                  <td className="px-4 py-3 text-xs">
                    {isEditing ? (
                      <select
                        value={editKind}
                        onChange={(e) => setEditKind(e.target.value)}
                        className="bg-zinc-950 border border-zinc-700 text-zinc-100 px-2 py-1 rounded text-xs"
                      >
                        <option value="single-pass">single-pass</option>
                        <option value="two-pass">two-pass</option>
                        <option value="transcription-only">transcription-only</option>
                      </select>
                    ) : (
                      <span className="font-mono text-zinc-400">{route.kind}</span>
                    )}
                  </td>
                  <td className="px-4 py-3 text-xs">
                    {isEditing ? (
                      <input
                        type="text"
                        value={editModel}
                        onChange={(e) => setEditModel(e.target.value)}
                        className="bg-zinc-950 border border-zinc-700 text-zinc-100 px-2 py-1 rounded text-xs font-mono w-48"
                      />
                    ) : (
                      <span className="font-mono text-zinc-300">{modelsStr}</span>
                    )}
                  </td>
                  <td className="px-4 py-3 text-xs font-mono text-zinc-400">
                    {isEditing ? (
                      <div className="flex gap-2">
                        <input
                          type="number"
                          step="0.05"
                          min="0"
                          max="1"
                          value={editTemperature}
                          onChange={(e) => setEditTemperature(parseFloat(e.target.value))}
                          className="bg-zinc-950 border border-zinc-700 text-zinc-100 px-1 py-1 rounded text-xs w-16"
                          title="Temperature"
                        />
                        <input
                          type="number"
                          step="128"
                          min="256"
                          max="4096"
                          value={editMaxTokens}
                          onChange={(e) => setEditMaxTokens(parseInt(e.target.value))}
                          className="bg-zinc-950 border border-zinc-700 text-zinc-100 px-1 py-1 rounded text-xs w-20"
                          title="Max Output Tokens"
                        />
                      </div>
                    ) : (
                      `temp: ${route.generation_settings?.temperature ?? 0.2}, max: ${
                        route.generation_settings?.max_output_tokens ?? 2048
                      }`
                    )}
                  </td>
                  <td className="px-4 py-3 text-center">
                    <button
                      type="button"
                      onClick={() => handleToggleEnable(route)}
                      disabled={isPending}
                      className={`px-2 py-0.5 rounded text-xs font-semibold border ${
                        route.is_enabled
                          ? 'bg-emerald-950/60 text-emerald-300 border-emerald-800'
                          : 'bg-zinc-800 text-zinc-400 border-zinc-700'
                      }`}
                    >
                      {route.is_enabled ? 'Active' : 'Disabled'}
                    </button>
                  </td>
                  <td className="px-4 py-3 text-right">
                    {isEditing ? (
                      <div className="flex justify-end gap-2">
                        <button
                          type="button"
                          onClick={() => handleSave(route)}
                          disabled={isPending}
                          className="px-2 py-1 bg-emerald-600 hover:bg-emerald-500 text-white rounded text-xs font-medium"
                        >
                          Save
                        </button>
                        <button
                          type="button"
                          onClick={() => setEditingId(null)}
                          className="px-2 py-1 bg-zinc-800 hover:bg-zinc-700 text-zinc-300 rounded text-xs"
                        >
                          Cancel
                        </button>
                      </div>
                    ) : (
                      <button
                        type="button"
                        onClick={() => startEdit(route)}
                        className="px-2.5 py-1 bg-zinc-800 hover:bg-zinc-700 text-zinc-200 rounded text-xs font-medium"
                      >
                        Edit
                      </button>
                    )}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </div>
  );
}
