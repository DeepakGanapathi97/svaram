import 'server-only';
import { getDbClient } from './db';
import { updateState, type UpdateState } from './releases';

export type ReleasePayload = {
  latest: string;
  min_supported: string;
  download_url: string;
  sha256: string;
  notes: string;
  published_at: string;
  state: UpdateState;
};

export async function latestRelease(platform: 'macos' | 'windows', clientVersion: string | null): Promise<ReleasePayload | null> {
  const { data, error } = await getDbClient()
    .from('app_releases')
    .select('version, min_supported, download_url, sha256, notes, published_at')
    .eq('platform', platform)
    .order('published_at', { ascending: false })
    .limit(1)
    .maybeSingle();
  if (error) throw error;
  if (!data) return null;
  return {
    latest: data.version,
    min_supported: data.min_supported,
    download_url: data.download_url,
    sha256: data.sha256,
    notes: data.notes,
    published_at: data.published_at,
    state: updateState(clientVersion, { latest: data.version, minSupported: data.min_supported }),
  };
}

export function json(body: unknown, status = 200, requestId?: string, cache = 'no-store'): Response {
  return new Response(body === null ? null : JSON.stringify(body), {
    status,
    headers: {
      ...(body === null ? {} : { 'Content-Type': 'application/json' }),
      'Cache-Control': cache,
      ...(requestId ? { 'X-Request-Id': requestId } : {}),
    },
  });
}
