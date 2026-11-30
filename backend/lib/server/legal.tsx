import fs from 'node:fs';
import path from 'node:path';
import React from 'react';

export interface LegalDocument {
  title: string;
  lastUpdated?: string;
  content: string;
}

export function getLegalDocument(slug: string): LegalDocument {
  const filePath = path.join(process.cwd(), 'content/legal', `${slug}.md`);
  if (!fs.existsSync(filePath)) {
    throw new Error(`Legal document not found: ${slug}`);
  }

  const raw = fs.readFileSync(filePath, 'utf-8');
  const lines = raw.split('\n');

  let title = 'Legal Document';
  let lastUpdated: string | undefined;

  for (let i = 0; i < lines.length; i++) {
    const trimmed = lines[i].trim();
    if (trimmed.startsWith('# ')) {
      title = trimmed.replace('# ', '').trim();
    } else if (trimmed.startsWith('**Last Updated:**')) {
      lastUpdated = trimmed.replace('**Last Updated:**', '').replace(/\*/g, '').trim();
    }
  }

  return {
    title,
    lastUpdated,
    content: raw,
  };
}

/**
 * Render Markdown content into clean, semantic React components.
 */
export function LegalMarkdownRenderer({ content }: { content: string }) {
  const lines = content.split('\n');
  const elements: React.ReactNode[] = [];

  let currentList: string[] = [];
  let keyIndex = 0;

  function flushList() {
    if (currentList.length > 0) {
      elements.push(
        <ul key={`ul-${keyIndex++}`} className="my-4 ml-6 list-disc space-y-2 text-[var(--text-secondary)]">
          {currentList.map((item, idx) => (
            <li key={`li-${idx}`} className="leading-relaxed">
              {renderInline(item)}
            </li>
          ))}
        </ul>
      );
      currentList = [];
    }
  }

  function renderInline(text: string): React.ReactNode {
    // Basic inline renderer for bold, links, code, and emphasis
    const parts: React.ReactNode[] = [];
    let remainder = text;
    let inlineKey = 0;

    // Pattern to match [text](url) and **bold** and `code`
    const regex = /(\[.*?\]\(.*?\)|\*\*.*?\*\*|`.*?`)/;

    while (remainder.length > 0) {
      const match = remainder.match(regex);
      if (!match || match.index === undefined) {
        parts.push(remainder);
        break;
      }

      if (match.index > 0) {
        parts.push(remainder.slice(0, match.index));
      }

      const token = match[0];
      if (token.startsWith('[') && token.includes('](')) {
        const linkText = token.slice(1, token.indexOf(']('));
        const linkUrl = token.slice(token.indexOf('](') + 2, -1);
        parts.push(
          <a
            key={`link-${inlineKey++}`}
            href={linkUrl}
            className="text-[var(--accent-text)] underline hover:text-[var(--accent-fill)] transition-colors"
            target={linkUrl.startsWith('http') ? '_blank' : undefined}
            rel={linkUrl.startsWith('http') ? 'noopener noreferrer' : undefined}
          >
            {linkText}
          </a>
        );
      } else if (token.startsWith('**') && token.endsWith('**')) {
        parts.push(
          <strong key={`bold-${inlineKey++}`} className="font-semibold text-[var(--text-primary)]">
            {token.slice(2, -2)}
          </strong>
        );
      } else if (token.startsWith('`') && token.endsWith('`')) {
        parts.push(
          <code
            key={`code-${inlineKey++}`}
            className="rounded bg-[var(--bg-surface-raised)] px-1.5 py-0.5 font-mono text-sm text-[var(--accent-text)]"
          >
            {token.slice(1, -1)}
          </code>
        );
      }

      remainder = remainder.slice(match.index + token.length);
    }

    return parts;
  }

  for (let i = 0; i < lines.length; i++) {
    const line = lines[i].trim();

    if (line.startsWith('- ')) {
      currentList.push(line.slice(2));
      continue;
    } else {
      flushList();
    }

    if (!line) {
      continue;
    }

    if (line.startsWith('# ')) {
      elements.push(
        <h1
          key={`h1-${keyIndex++}`}
          className="mb-4 text-3xl md:text-4xl font-bold tracking-tight text-[var(--text-primary)]"
        >
          {line.replace('# ', '')}
        </h1>
      );
    } else if (line.startsWith('## ')) {
      elements.push(
        <h2
          key={`h2-${keyIndex++}`}
          className="mt-8 mb-3 text-xl md:text-2xl font-semibold tracking-tight text-[var(--text-primary)] border-b border-[var(--border-subtle)] pb-2"
        >
          {line.replace('## ', '')}
        </h2>
      );
    } else if (line.startsWith('### ')) {
      elements.push(
        <h3
          key={`h3-${keyIndex++}`}
          className="mt-6 mb-2 text-lg font-medium text-[var(--text-primary)]"
        >
          {line.replace('### ', '')}
        </h3>
      );
    } else if (line === '---') {
      elements.push(
        <hr key={`hr-${keyIndex++}`} className="my-6 border-[var(--border-subtle)]" />
      );
    } else if (line.startsWith('> ')) {
      elements.push(
        <blockquote
          key={`quote-${keyIndex++}`}
          className="my-4 border-l-2 border-[var(--accent-fill)] pl-4 italic text-[var(--text-secondary)]"
        >
          {renderInline(line.slice(2))}
        </blockquote>
      );
    } else {
      elements.push(
        <p key={`p-${keyIndex++}`} className="my-3 leading-relaxed text-[var(--text-secondary)]">
          {renderInline(line)}
        </p>
      );
    }
  }

  flushList();

  return <div className="space-y-1">{elements}</div>;
}
