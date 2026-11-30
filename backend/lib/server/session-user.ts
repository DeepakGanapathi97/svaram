import 'server-only';
import { createRemoteJWKSet } from 'jose';
import { getServerEnv } from './env';
import { AppError } from './errors';
import { bearerToken, verifyUserToken, type TokenVerifierConfig, type VerifiedUser } from './user-token';

let cached: TokenVerifierConfig | null = null;

// The key set is fetched lazily and cached by jose for the life of the instance.
export function tokenConfig(): TokenVerifierConfig {
  if (!cached) {
    const base = getServerEnv().NEXT_PUBLIC_SUPABASE_URL.replace(/\/$/, '');
    cached = {
      jwks: createRemoteJWKSet(new URL(`${base}/auth/v1/.well-known/jwks.json`)),
      issuer: `${base}/auth/v1`,
    };
  }
  return cached;
}

// Any signed-in user, whatever their approval status.
export async function requireUser(req: Request): Promise<VerifiedUser> {
  const token = bearerToken(req);
  if (!token) throw new AppError('UNAUTHENTICATED', 'Sign in to Svaram to continue.');
  const result = await verifyUserToken(token, tokenConfig());
  if (!result.ok) throw new AppError('UNAUTHENTICATED', 'Your session has expired. Sign in again.');
  return result;
}
