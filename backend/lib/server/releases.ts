// Version comparison for the app update check. No imports, so tests load it directly.

export type ReleaseInfo = {
  latest: string;
  minSupported: string;
};

export type UpdateState = 'current' | 'available' | 'required';

export function compareVersions(a: string, b: string): -1 | 0 | 1 {
  const pa = a.split('.').map((p) => Number.parseInt(p, 10) || 0);
  const pb = b.split('.').map((p) => Number.parseInt(p, 10) || 0);
  for (let i = 0; i < Math.max(pa.length, pb.length); i++) {
    const x = pa[i] ?? 0;
    const y = pb[i] ?? 0;
    if (x !== y) return x < y ? -1 : 1;
  }
  return 0;
}

export function updateState(clientVersion: string | null, release: ReleaseInfo | null): UpdateState {
  if (!release) return 'current';
  if (!clientVersion) return 'available';
  if (compareVersions(clientVersion, release.minSupported) < 0) return 'required';
  if (compareVersions(clientVersion, release.latest) < 0) return 'available';
  return 'current';
}
