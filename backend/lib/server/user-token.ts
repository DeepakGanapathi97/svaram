// Local verification of Supabase access tokens for the proxy and /api/v1 routes.
// Tokens are ES256-signed; the key set is fetched once per instance and cached
// by jose, so verifying a token adds no network round trip on the hot path.
// The `svaram_status` claim comes from the custom access token hook in the
// pilot migration and mirrors `profiles.status`.

import { jwtVerify, type JWTVerifyGetKey } from 'jose';

export type AccountStatus = 'pending_approval' | 'approved' | 'restricted';

export type VerifiedUser = {
  ok: true;
  userId: string;
  email: string | null;
  status: AccountStatus;
};

export type TokenFailure = { ok: false; reason: string };

export type TokenVerifierConfig = {
  jwks: JWTVerifyGetKey;
  issuer: string;
};

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const STATUSES: readonly AccountStatus[] = ['pending_approval', 'approved', 'restricted'];

export async function verifyUserToken(
  token: string,
  config: TokenVerifierConfig
): Promise<VerifiedUser | TokenFailure> {
  try {
    const { payload } = await jwtVerify(token, config.jwks, {
      issuer: config.issuer,
      audience: 'authenticated',
      algorithms: ['ES256', 'RS256'],
    });
    if (payload.role !== 'authenticated' || typeof payload.sub !== 'string' || !UUID.test(payload.sub)) {
      return { ok: false, reason: 'not a signed-in user token' };
    }
    const claim = payload.svaram_status;
    const status = STATUSES.includes(claim as AccountStatus) ? (claim as AccountStatus) : 'pending_approval';
    const email = typeof payload.email === 'string' && payload.email ? payload.email : null;
    return { ok: true, userId: payload.sub, email, status };
  } catch {
    return { ok: false, reason: 'invalid or expired token' };
  }
}

export function bearerToken(req: Request): string | null {
  const header = req.headers.get('authorization');
  if (!header) return null;
  const match = /^Bearer\s+(\S+)$/i.exec(header.trim());
  return match ? match[1] : null;
}
