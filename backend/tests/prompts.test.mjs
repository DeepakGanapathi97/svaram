// Parity: server-built prompts must equal what the macOS client built, byte for byte.
// Goldens come from macos/Tests/SvaramTests/PromptGoldenExportTests.swift.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { compose } from '../lib/server/prompts/compose.ts';

const goldens = JSON.parse(gunzipSync(readFileSync(new URL('./fixtures/prompt-goldens.json.gz', import.meta.url))).toString('utf8'));

function firstDiff(a, b) {
  let i = 0;
  while (i < a.length && a[i] === b[i]) i++;
  return `at ${i}\n  server: ${JSON.stringify(a.slice(Math.max(0, i - 60), i + 80))}\n  client: ${JSON.stringify(b.slice(Math.max(0, i - 60), i + 80))}`;
}

test(`server prompts match all ${goldens.length} client goldens`, () => {
  const failures = [];
  for (const g of goldens) {
    const out = compose(g.kind, g.params);
    if (out.systemInstruction !== g.systemInstruction) failures.push(`${g.id} system ${firstDiff(out.systemInstruction, g.systemInstruction)}`);
    else if (out.userText !== g.userText) failures.push(`${g.id} user ${firstDiff(out.userText, g.userText)}`);
  }
  assert.equal(failures.length, 0, `${failures.length} mismatches. First:\n${failures.slice(0, 3).join('\n')}`);
});

test('generation config follows the client', () => {
  assert.equal(compose('dictate', { mode: 'direct' }).generationConfig.responseMimeType, undefined);
  assert.equal(compose('dictate', { mode: 'polish' }).generationConfig.responseMimeType, 'application/json');
  assert.equal(compose('dictate', { mode: 'smart_contextual', skipPolishing: true }).generationConfig.responseSchema, undefined);
  assert.equal(compose('transform', { mode: 'formal', sourceText: 'x' }).generationConfig.temperature, 0.2);
  assert.equal(compose('smart_transform', { sourceText: 'x' }).generationConfig.temperature, 0);
});
