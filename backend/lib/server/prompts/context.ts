// Port of macos/.../Models/AppContext.swift (ActiveAppContext). Pure, no imports.

export type AppContext = {
  appName: string;
  bundleId: string;
  category: string;
  windowTitle: string;
  documentName: string;
  selectedText: string;
  surroundingText: string;
  isSecureField: boolean;
};

export const STUDIO_BUNDLE_ID = 'com.deepakganapathi.svaram.studio';

export const EMPTY_CONTEXT: AppContext = {
  appName: 'Mac',
  bundleId: '',
  category: 'General',
  windowTitle: '',
  documentName: '',
  selectedText: '',
  surroundingText: '',
  isSecureField: false,
};

export function withoutCursorContext(ctx: AppContext): AppContext {
  return { ...ctx, windowTitle: '', documentName: '', selectedText: '', surroundingText: '', isSecureField: false };
}

const BROWSERS = [
  'chrome', 'safari', 'firefox', 'microsoft edge', 'edgemac',
  'brave', 'opera', 'orion', 'vivaldi', 'sigmaos', 'comet',
  'company.thebrowser',
];

export function isBrowserApp(ctx: AppContext): boolean {
  const lower = `${ctx.bundleId} ${ctx.appName}`.toLowerCase();
  if (BROWSERS.some((b) => lower.includes(b))) return true;
  const tokens = new Set(lower.split(/[^\p{L}\p{N}]+/u).filter(Boolean));
  return tokens.has('arc') || tokens.has('dia');
}

const CODE_EXTENSION = /\.(?:swift|tsx?|py|go|rs)(?![a-z])/;

function containsAny(haystack: string, needles: string[]): boolean {
  return needles.some((n) => haystack.includes(n));
}

export function effectiveCategory(ctx: AppContext): string {
  if (ctx.category !== 'General' && ctx.category !== '') return ctx.category;
  const signal = `${ctx.windowTitle} ${ctx.documentName}`.toLowerCase();
  if (signal.trim() === '') return ctx.category;
  if (containsAny(signal, ['gmail', 'outlook', 'fastmail', 'superhuman', 'inbox', 'compose mail'])) return 'Email';
  if (containsAny(signal, ['antigravity', 'chatgpt', 'claude', 'gemini', 'ai studio', 'perplexity', 'v0.dev'])) return 'AI Assistant';
  if (
    containsAny(signal, ['github', 'gitlab', 'bitbucket', 'pull request', 'merge request', 'stack overflow', 'localhost', '127.0.0.1', 'vscode']) ||
    CODE_EXTENSION.test(signal)
  ) {
    return 'Code / IDE';
  }
  if (containsAny(signal, ['slack', 'discord', 'microsoft teams', 'whatsapp', 'telegram'])) return 'Messaging / Chat';
  if (
    containsAny(signal, [
      'notion', 'google docs', 'docs.google.', 'sheets.google.', 'slides.google.', 'drive.google.',
      'confluence', 'linear', 'jira', 'obsidian', 'figma',
    ])
  ) {
    return 'Notes / Docs';
  }
  return ctx.category;
}

export function inferredSurface(ctx: AppContext): string {
  const cat = effectiveCategory(ctx);
  const app = ctx.appName === '' ? 'Active Application' : ctx.appName;
  if (isBrowserApp(ctx) && cat !== 'General') {
    const title = ctx.windowTitle.trim();
    if (title !== '') return `${app} [Browser Tab: ${title}] (${cat})`;
    return `${app} [Web App] (${cat})`;
  }
  if (ctx.documentName !== '') return `${app} — editing ${ctx.documentName} (${cat})`;
  return `${app} (${cat})`;
}
