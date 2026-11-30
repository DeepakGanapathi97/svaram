// Public update check: GET /api/v1/app-version?platform=macos&version=1.4.0

import 'server-only';
import { getRequestId } from '../../../../lib/server/request';
import { AppError, toErrorResponse } from '../../../../lib/server/errors';
import { json, latestRelease } from '../../../../lib/server/release-store';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

export async function GET(req: Request): Promise<Response> {
  const requestId = getRequestId(req);
  try {
    const params = new URL(req.url).searchParams;
    const platform = params.get('platform') ?? 'macos';
    if (platform !== 'macos' && platform !== 'windows') {
      throw new AppError('INVALID_REQUEST', 'platform must be macos or windows.');
    }
    const version = params.get('version');
    const clientVersion = version && /^\d{1,4}(\.\d{1,4}){0,3}$/.test(version) ? version : null;
    const release = await latestRelease(platform, clientVersion);
    if (!release) return json({ release: null }, 200, requestId, 'public, max-age=60');
    return json(release, 200, requestId, 'public, max-age=60');
  } catch (err) {
    return toErrorResponse(err, requestId);
  }
}
