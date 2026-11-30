import { NextResponse } from 'next/server';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

interface RouteContext {
  params: Promise<{
    platform: string;
  }>;
}

export async function GET(req: Request, context: RouteContext): Promise<Response> {
  const platform = (await context.params).platform.toLowerCase();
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
      // Direct binary/appinstaller download for Windows MSIX (WIN-11 distribution target)
      return NextResponse.redirect(
        new URL('https://github.com/deepakganapathi/svaram/releases/latest/download/Svaram.appinstaller'),
        { status: 302 }
      );

    default:
      return NextResponse.redirect(new URL('/download', url.origin), { status: 302 });
  }
}
