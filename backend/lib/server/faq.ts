import 'server-only';
import fs from 'node:fs';
import path from 'node:path';

export interface FaqItem {
  question: string;
  answer: string;
}

export function getFaqItems(): FaqItem[] {
  const filePath = path.join(process.cwd(), 'content/faq.md');
  if (!fs.existsSync(filePath)) {
    return [];
  }

  const raw = fs.readFileSync(filePath, 'utf-8');
  const items: FaqItem[] = [];

  const sections = raw.split(/\n###\s+/);
  for (let i = 1; i < sections.length; i++) {
    const section = sections[i].trim();
    const newlineIndex = section.indexOf('\n');
    if (newlineIndex !== -1) {
      const question = section.substring(0, newlineIndex).trim();
      const answer = section.substring(newlineIndex + 1).trim();
      if (question && answer) {
        items.push({ question, answer });
      }
    }
  }

  return items;
}
