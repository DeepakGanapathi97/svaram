import { NextResponse } from 'next/server';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

interface RouteContext {
  params: {
    platform: string;
  };
}

export async function GET(req: Request, { params }: RouteContext): Promise<Response> {
  const platform = params.platform.toLowerCase();
  const url = new URL(req.url);

  switch (platform) {
    case 'mac':
    case 'macos':
      // Direct binary download for macOS DMG (MAC-09 distribution target)
      return NextResponse.redirect(
        new URL('https://github.com/deepakganapathi/svaram/releases/latest/download/Svaram.dmg'),
        { status: 302 }
      );

    case 'android':
    case 'apk':
      // Direct binary download for Android APK (AND-10 distribution target)
      return NextResponse.redirect(
        new URL('https://github.com/deepakganapathi/svaram/releases/latest/download/Svaram.apk'),
        { status: 302 }
      );

    case 'windows':
    case 'win':
      // Windows is currently in development (planned for January 2027)
      return NextResponse.redirect(new URL('/download?waitlist=windows', url.origin), {
        status: 302,
      });

    default:
      return NextResponse.redirect(new URL('/download', url.origin), { status: 302 });
  }
}
