import { ImageResponse } from 'next/og';

export const runtime = 'edge';
export const alt = 'Svaram · Voice-to-Text for India';
export const size = {
  width: 1200,
  height: 630,
};
export const contentType = 'image/png';

export default async function Image() {
  return new ImageResponse(
    (
      <div
        style={{
          background: '#0c0a09',
          width: '100%',
          height: '100%',
          display: 'flex',
          flexDirection: 'column',
          justifyContent: 'space-between',
          padding: '80px',
          fontFamily: 'sans-serif',
          color: '#f5f5f4',
          border: '16px solid #1c1917',
        }}
      >
        {/* Top Header */}
        <div style={{ display: 'flex', alignItems: 'center', gap: '20px' }}>
          <div
            style={{
              width: '64px',
              height: '64px',
              borderRadius: '20px',
              background: 'rgba(245, 158, 11, 0.15)',
              border: '2px solid rgba(245, 158, 11, 0.4)',
              color: '#f59e0b',
              fontSize: '36px',
              fontWeight: 700,
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
            }}
          >
            S
          </div>
          <div style={{ fontSize: '32px', fontWeight: 700, letterSpacing: '-0.02em', color: '#ffffff' }}>
            Svaram
          </div>
        </div>

        {/* Center Headline */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: '16px' }}>
          <div
            style={{
              fontSize: '64px',
              fontWeight: 800,
              letterSpacing: '-0.03em',
              lineHeight: 1.15,
              color: '#ffffff',
            }}
          >
            Speak. Svaram writes it.
          </div>
          <div
            style={{
              fontSize: '28px',
              fontWeight: 400,
              color: '#a8a29e',
              lineHeight: 1.4,
            }}
          >
            Voice-to-text with prepaid wallet for India. Instant text insertion in any app.
          </div>
        </div>

        {/* Bottom Feature Badges */}
        <div style={{ display: 'flex', gap: '16px' }}>
          <div
            style={{
              padding: '12px 24px',
              borderRadius: '9999px',
              background: '#1c1917',
              border: '1px solid #292524',
              color: '#f59e0b',
              fontSize: '18px',
              fontWeight: 600,
            }}
          >
            ₹1 / minute
          </div>
          <div
            style={{
              padding: '12px 24px',
              borderRadius: '9999px',
              background: '#1c1917',
              border: '1px solid #292524',
              color: '#d6d3d1',
              fontSize: '18px',
              fontWeight: 500,
            }}
          >
            Works in every app
          </div>
          <div
            style={{
              padding: '12px 24px',
              borderRadius: '9999px',
              background: '#1c1917',
              border: '1px solid #292524',
              color: '#d6d3d1',
              fontSize: '18px',
              fontWeight: 500,
            }}
          >
            Hinglish & Indian English
          </div>
          <div
            style={{
              padding: '12px 24px',
              borderRadius: '9999px',
              background: 'rgba(245, 158, 11, 0.1)',
              border: '1px solid rgba(245, 158, 11, 0.3)',
              color: '#f59e0b',
              fontSize: '18px',
              fontWeight: 600,
            }}
          >
            60 Free Minutes
          </div>
        </div>
      </div>
    ),
    {
      ...size,
    }
  );
}
