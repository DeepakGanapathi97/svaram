import React from 'react';
import Link from 'next/link';

export function DownloadBadges() {
  return (
    <div className="bg-zinc-900 border border-zinc-800 rounded-2xl p-6 sm:p-8 shadow-sm">
      <div className="mb-4">
        <h2 className="text-base font-semibold text-zinc-100">
          Download Svaram Apps
        </h2>
        <p className="text-xs text-zinc-400 mt-0.5">
          Connect your account across your devices for seamless voice-to-text
        </p>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
        {/* macOS */}
        <Link
          href="/download"
          className="p-4 bg-zinc-950/70 border border-zinc-800 hover:border-zinc-700 rounded-xl transition-all flex items-center gap-3 group"
        >
          <div className="w-10 h-10 rounded-lg bg-zinc-800 flex items-center justify-center text-zinc-300 group-hover:text-white">
            <svg className="w-5 h-5" fill="currentColor" viewBox="0 0 24 24">
              <path d="M18.71 19.5c-.83 1.24-1.71 2.45-3.05 2.47-1.34.03-1.77-.79-3.29-.79-1.53 0-2 .77-3.27.82-1.31.05-2.3-1.32-3.14-2.53C4.25 17 2.94 12.45 4.7 9.39c.87-1.52 2.43-2.48 4.12-2.51 1.28-.02 2.5.87 3.29.87.78 0 2.26-1.07 3.81-.91.65.03 2.47.26 3.64 1.98-.09.06-2.17 1.28-2.15 3.81.03 3.02 2.65 4.03 2.68 4.04-.03.07-.42 1.44-1.38 2.83M15.97 6.37c.62-.75 1.04-1.8 1.01-2.87-.96.04-2.13.65-2.82 1.45-.6.7-.1.14 1.77-.99 2.87 1.07-.03 2.18-.7 2.8-1.45z" />
            </svg>
          </div>
          <div>
            <div className="text-sm font-semibold text-zinc-100">macOS</div>
            <div className="text-[11px] text-zinc-400">Apple Silicon & Intel</div>
          </div>
        </Link>

        {/* Android */}
        <Link
          href="/download"
          className="p-4 bg-zinc-950/70 border border-zinc-800 hover:border-zinc-700 rounded-xl transition-all flex items-center gap-3 group"
        >
          <div className="w-10 h-10 rounded-lg bg-zinc-800 flex items-center justify-center text-zinc-300 group-hover:text-white">
            <svg className="w-5 h-5" fill="currentColor" viewBox="0 0 24 24">
              <path d="M17.523 15.3414c-.5511 0-.9993-.4486-.9993-1.0003s.4482-1.0003.9993-1.0003c.5516 0 .9998.4486.9998 1.0003s-.4482 1.0003-.9998 1.0003m-11.046 0c-.5511 0-.9993-.4486-.9993-1.0003s.4482-1.0003.9993-1.0003c.5516 0 .9998.4486.9998 1.0003s-.4482 1.0003-.9998 1.0003m11.4045-6.02l1.996-3.4566a.4158.4158 0 00-.1523-.5676.416.416 0 00-.568.1523l-2.0224 3.5028c-1.4886-.6796-3.1534-1.0664-4.9348-1.0664s-3.4462.3868-4.9348 1.0664L5.2386 5.45c-.152-.264-.49-.354-.754-.202-.264.152-.354.49-.202.754l1.996 3.4566C2.868 11.236 0 14.896 0 19.167h24c0-4.271-2.868-7.931-6.1185-9.8456" />
            </svg>
          </div>
          <div>
            <div className="text-sm font-semibold text-zinc-100">Android</div>
            <div className="text-[11px] text-zinc-400">Direct APK & Store</div>
          </div>
        </Link>

        {/* Windows */}
        <div className="p-4 bg-zinc-950/40 border border-zinc-800/50 rounded-xl flex items-center gap-3 opacity-60">
          <div className="w-10 h-10 rounded-lg bg-zinc-800/80 flex items-center justify-center text-zinc-400">
            <svg className="w-5 h-5" fill="currentColor" viewBox="0 0 24 24">
              <path d="M0 3.449L9.75 2.1v9.451H0m10.949-9.602L24 0v11.4H10.949M0 12.6h9.75v9.451L0 20.699M10.949 12.6H24V24l-12.949-1.801" />
            </svg>
          </div>
          <div>
            <div className="text-sm font-semibold text-zinc-300">Windows</div>
            <div className="text-[11px] text-zinc-500">Coming Soon</div>
          </div>
        </div>
      </div>
    </div>
  );
}
