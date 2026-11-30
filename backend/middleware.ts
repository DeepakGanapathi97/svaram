import { updateSession } from './lib/supabase/middleware';
import { NextResponse, type NextRequest } from 'next/server';

export async function middleware(request: NextRequest) {
  const response = await updateSession(request);

  // Early convenience redirect for /admin routes when no auth session cookie is present
  if (request.nextUrl.pathname.startsWith('/admin')) {
    const hasAuthCookie = request.cookies
      .getAll()
      .some((c) => c.name.startsWith('sb-') && c.name.endsWith('-auth-token'));

    if (!hasAuthCookie) {
      return NextResponse.redirect(new URL('/login?next=/admin', request.url));
    }
  }

  return response;
}

export const config = {
  matcher: [
    /*
     * Match all request paths except for:
     * - _next/static (static files)
     * - _next/image (image optimization files)
     * - favicon.ico (favicon file)
     * - images/svg assets
     * - /api/v1/gemini (the proxy needs no session; skipping it avoids a Supabase
     *   auth round trip on every dictation)
     */
    '/((?!_next/static|_next/image|favicon.ico|api/v1/gemini|.*\\.(?:svg|png|jpg|jpeg|gif|webp)$).*)',
  ],
};
