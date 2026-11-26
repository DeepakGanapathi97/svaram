import 'server-only';
import { decodeJwt } from 'jose';
import { AppError } from './errors';
import { getDbClient } from './db';

export interface AuthenticatedUser {
  userId: string;
  email?: string;
}

export function extractBearerToken(req: Request): string {
  const authHeader = req.headers.get('authorization') || req.headers.get('Authorization');
  if (!authHeader) {
    throw new AppError('UNAUTHENTICATED', 'Missing Authorization header');
  }

  const parts = authHeader.trim().split(/\s+/);
  if (parts.length !== 2 || parts[0].toLowerCase() !== 'bearer') {
    throw new AppError('UNAUTHENTICATED', 'Invalid Authorization header format. Expected Bearer <token>');
  }

  const token = parts[1].trim();
  if (!token) {
    throw new AppError('UNAUTHENTICATED', 'Empty bearer token');
  }

  return token;
}

export async function verifyAuth(req: Request): Promise<AuthenticatedUser> {
  const token = extractBearerToken(req);

  // Fast pre-check: verify token structure and expiration locally
  try {
    const claims = decodeJwt(token);
    if (!claims.sub) {
      throw new AppError('UNAUTHENTICATED', 'Token is missing subject claim (sub)');
    }

    if (claims.exp && claims.exp < Math.floor(Date.now() / 1000)) {
      throw new AppError('UNAUTHENTICATED', 'Session expired. Please sign in again.');
    }
  } catch (err) {
    if (err instanceof AppError) {
      throw err;
    }
    throw new AppError('UNAUTHENTICATED', 'Malformed or invalid JWT token');
  }

  // Authoritative server-side verification with Supabase
  const supabase = getDbClient();
  const { data: { user }, error } = await supabase.auth.getUser(token);

  if (error || !user) {
    throw new AppError('UNAUTHENTICATED', 'Authentication failed or user session has been revoked');
  }

  return {
    userId: user.id,
    email: user.email,
  };
}
