// web/svaram/tests/benchmark-live-gemini.mjs
// Benchmarking live Gemini latency, token consumption, and formatting accuracy
import { readFileSync } from 'node:fs';

import { existsSync } from 'node:fs';
import { resolve } from 'node:path';

const envPaths = [
  resolve(process.cwd(), '.env.local'),
  resolve(process.cwd(), 'web/svaram/.env.local'),
];

for (const p of envPaths) {
  if (existsSync(p)) {
    process.loadEnvFile(p);
    break;
  }
}

import { buildSinglePassPrompt } from '../lib/server/prompts/build.ts';
import { parseDecisionAndText } from '../lib/server/prompts/smart.ts';
import { callGeminiProvider } from '../lib/server/models/gemini.ts';

const SCENARIOS = [
  {
    name: '1. Email Intent in Chrome (Unrecognised App)',
    appName: 'Google Chrome',
    appCategory: 'General',
    spokenText: 'write an email to ramesh saying the sprint planning is moved to tomorrow at 3 pm and make sure he brings the Q3 budget report thanks deepak',
    expectedTag: 'Executive Email',
  },
  {
    name: '2. Coding Task Intent in Chrome (Unrecognised App)',
    appName: 'Google Chrome',
    appCategory: 'General',
    spokenText: 'write a python script to connect to postgres and fetch the active users table with retry logic',
    expectedTag: 'Structured Prompt',
  },
  {
    name: '3. Simple Question in Chrome (Unrecognised App)',
    appName: 'Google Chrome',
    appCategory: 'General',
    spokenText: 'how do I configure database migration in node js',
    expectedTag: 'Clean Question',
  },
  {
    name: '4. Team Chat in Slack',
    appName: 'Slack',
    appCategory: 'Messaging / Chat',
    spokenText: "hey team um just verified the release build on mac os everything compiles cleanly with zero warnings let's ship it",
    expectedTag: 'Chat Message',
  },
  {
    name: '5. Short Question in IDE (Antigravity)',
    appName: 'Antigravity',
    appCategory: 'Code / IDE',
    spokenText: 'is this api key active and ready for streaming or not',
    expectedTag: 'Clean Question',
  },
  {
    name: '6. Multi-clause Task in IDE (Antigravity)',
    appName: 'Antigravity',
    appCategory: 'Code / IDE',
    spokenText: 'we are preparing to transition our application development into a major second phase which represents a significant shift from everything we have built so far before moving forward we need to thoroughly test the app end to end using the playwright skill to guarantee absolute stability across all features once testing is complete we need to merge our current feature branch into main and address our branching setup so it serves as a clean copy of main',
    expectedTag: 'Structured Prompt',
  },
  {
    name: '7. Email in Apple Mail',
    appName: 'Mail',
    appCategory: 'Email',
    spokenText: 'schedule sync with design team for next tuesday at 10 am regarding mobile navigation redesign and ask them to share figma links in advance',
    expectedTag: 'Executive Email',
  },
  {
    name: '8. Restrained Default Polish in Chrome (General Speech)',
    appName: 'Google Chrome',
    appCategory: 'General',
    spokenText: 'yesterday um i was checking the database queries and they were like taking too long to load maybe around 5 seconds each',
    expectedTag: 'Polished Speech',
  },
];

async function runBenchmark(promptVariant = 'current') {
  console.log(`\n======================================================`);
  console.log(`BENCHMARK RUN: Gemini 3.5 Flash-Lite (${promptVariant})`);
  console.log(`======================================================\n`);

  const results = [];

  for (const s of SCENARIOS) {
    const prompt = buildSinglePassPrompt({
      modeId: 'smart',
      appName: s.appName,
      appCategory: s.appCategory,
    });

    const userPrompt = `<USER_DATA>\n<INPUT_SPEECH>\n${s.spokenText}\n</INPUT_SPEECH>\n</USER_DATA>`;

    const start = Date.now();
    try {
      const res = await callGeminiProvider({
        modelId: 'gemini-3.5-flash-lite',
        systemInstruction: prompt.systemInstruction,
        userPrompt,
        temperature: 0.1,
        thinkingLevel: 'MINIMAL', // test minimal thinking for speed
      });
      const durationMs = Date.now() - start;

      const parsed = parseDecisionAndText(res.text, s.appName);
      const isMatch = parsed.actionTag.toLowerCase() === s.expectedTag.toLowerCase();

      // Pricing for gemini-3.5-flash-lite:
      // Text prompt: $0.075 / 1M tokens ($0.000075 / 1K tokens)
      // Text output: $0.300 / 1M tokens ($0.000300 / 1K tokens)
      const costUsd = (res.usage.promptTokens * 0.075 + res.usage.candidatesTokens * 0.30) / 1_000_000;
      const costPaise = costUsd * 86.5 * 100; // 1 USD = ~86.5 INR, 1 INR = 100 paise

      const result = {
        name: s.name,
        expected: s.expectedTag,
        actualTag: parsed.actionTag,
        isMatch,
        durationMs,
        promptTokens: res.usage.promptTokens,
        candidatesTokens: res.usage.candidatesTokens,
        thinkingTokens: res.usage.thinkingTokens,
        totalTokens: res.usage.totalTokens,
        costPaise: costPaise.toFixed(4),
        rawOutput: res.text,
        cleanOutput: parsed.text,
      };

      results.push(result);

      console.log(`--- ${s.name} ---`);
      console.log(`Tag: [${parsed.actionTag}] (Expected: [${s.expectedTag}]) -> ${isMatch ? '✅ MATCH' : '❌ MISMATCH'}`);
      console.log(`Latency: ${durationMs}ms | Tokens: ${res.usage.promptTokens} in / ${res.usage.candidatesTokens} out (Thinking: ${res.usage.thinkingTokens})`);
      console.log(`Cost: ${costPaise.toFixed(4)} paise (~$${(costUsd * 1000).toFixed(4)} millicents)`);
      console.log(`Clean Text Output:\n"${parsed.text.replace(/\n/g, ' ')}"\n`);
    } catch (err) {
      console.error(`Error benchmarking ${s.name}:`, err.message);
    }
  }

  // Summary statistics
  const totalDuration = results.reduce((acc, r) => acc + r.durationMs, 0);
  const avgDuration = Math.round(totalDuration / results.length);
  const totalPromptTokens = results.reduce((acc, r) => acc + r.promptTokens, 0);
  const avgPromptTokens = Math.round(totalPromptTokens / results.length);
  const totalOutputTokens = results.reduce((acc, r) => acc + r.candidatesTokens, 0);
  const avgOutputTokens = Math.round(totalOutputTokens / results.length);
  const matches = results.filter((r) => r.isMatch).length;

  console.log(`\n=================== SUMMARY ===================`);
  console.log(`Accuracy: ${matches}/${results.length} (${Math.round((matches / results.length) * 100)}%)`);
  console.log(`Average Latency: ${avgDuration}ms`);
  console.log(`Average Prompt Tokens: ${avgPromptTokens}`);
  console.log(`Average Output Tokens: ${avgOutputTokens}`);
  console.log(`Average Cost per Dictation: ${(results.reduce((acc, r) => acc + parseFloat(r.costPaise), 0) / results.length).toFixed(4)} paise`);
  console.log(`===============================================\n`);

  return { results, avgDuration, avgPromptTokens, avgOutputTokens, accuracy: matches / results.length };
}

runBenchmark('Current Prompt');
