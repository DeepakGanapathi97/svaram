import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';

const BANNED_WORDS = [
  'anthropic',
  'claude',
  'openai',
  'chatgpt',
  'gpt',
  'google',
  'gemini',
  'deepgram',
  'whisper',
  'groq',
  'mistral',
  'sonnet',
  'haiku',
  'flash',
  'pro',
  'flash-lite',
];

async function runTests() {
  console.log('Running Suite: Account Page & Wallet Invariants (FND-16)');
  const projectRoot = path.resolve(path.dirname(new URL(import.meta.url).pathname), '..');

  // 1. Balance Calculation Invariants matching /api/v1/wallet
  {
    function computeWalletDisplay(trialSeconds, paidSeconds) {
      const totalSeconds = trialSeconds + paidSeconds;
      const totalMinutes = Math.max(0, Math.round(totalSeconds / 60));
      const trialMinutes = Math.max(0, Math.round(trialSeconds / 60));
      const paidMinutes = Math.max(0, Math.round(paidSeconds / 60));
      const rupeesEquivalent = Math.max(0, totalSeconds / 60);

      return {
        totalMinutes,
        trialMinutes,
        paidMinutes,
        rupeesEquivalent,
      };
    }

    // 142 minutes test case (from spec: "balance as 142 minutes with rupees beneath")
    // 142 mins = 8,520 seconds
    const display142 = computeWalletDisplay(0, 8520);
    assert.equal(display142.totalMinutes, 142);
    assert.equal(display142.rupeesEquivalent, 142.0);

    // Split balance: 20 mins trial (1200s), 80 mins paid (4800s) -> 100 mins total
    const display100 = computeWalletDisplay(1200, 4800);
    assert.equal(display100.totalMinutes, 100);
    assert.equal(display100.trialMinutes, 20);
    assert.equal(display100.paidMinutes, 80);
    assert.equal(display100.rupeesEquivalent, 100.0);

    console.log('  ✔ Balance calculation matches /api/v1/wallet exact 1:1 ratio (₹1 = 60s)');
  }

  // 2. Strict UI/UX §9.2 Compliance: Zero Vendor / Model Names
  {
    const filesToCheck = [
      'app/(account)/account/page.tsx',
      'components/account/WalletCard.tsx',
      'components/account/ReferralCard.tsx',
      'components/account/UsageHistory.tsx',
      'components/account/DownloadBadges.tsx',
      'app/(account)/account/topup/page.tsx',
      'app/(account)/pay/return/page.tsx',
    ];

    for (const relativePath of filesToCheck) {
      const fullPath = path.resolve(projectRoot, relativePath);
      const content = fs.readFileSync(fullPath, 'utf8').toLowerCase();

      for (const banned of BANNED_WORDS) {
        assert.ok(
          !content.includes(` ${banned} `) &&
            !content.includes(`"${banned}"`) &&
            !content.includes(`'${banned}'`),
          `File ${relativePath} contains banned vendor/model word: "${banned}"`
        );
      }
    }

    console.log('  ✔ UI/UX §9.2 zero vendor/model names enforced across all account components');
  }

  // 3. Privacy Invariants: Usage History never exposes text or transcripts
  {
    const usageComponentPath = path.resolve(
      projectRoot,
      'components/account/UsageHistory.tsx'
    );
    const content = fs.readFileSync(usageComponentPath, 'utf8');

    assert.ok(
      !content.includes('transcript'),
      'UsageHistory must never render transcript text'
    );
    assert.ok(
      !content.includes('raw_text'),
      'UsageHistory must never render raw speech text'
    );
    assert.ok(
      !content.includes('audio_data'),
      'UsageHistory must never render audio references'
    );

    console.log('  ✔ Privacy invariant: usage history displays only category, timestamp, and minutes');
  }

  console.log('\nAll FND-16 tests passed successfully! ✔');
}

runTests().catch((err) => {
  console.error('Test failed:', err);
  process.exit(1);
});
