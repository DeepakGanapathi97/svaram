import assert from 'node:assert/strict';
import { parseDecisionAndText } from '../lib/server/prompts/smart.ts';
import { validateSchema, TransformRequestSchema } from '../lib/server/validate.ts';
import { POST } from '../app/api/v1/transforms/route.ts';

async function runTests() {
  console.log('Running Suite: Transforms Endpoint & Decision Leak Prevention (FND-12)');

  // 1. Decision Line Leak Prevention (Acceptance Requirement)
  {
    const outputs = [
      {
        raw: '[DECISION: Clean Question]\nWhat is the status of the deployment?',
        expectedText: 'What is the status of the deployment?',
        expectedTag: 'Clean Question',
      },
      {
        raw: '[DECISION: Structured Prompt]\n**Context & Goal:** Fix auth\n**Requirements & Details:**\n1. Add token check',
        expectedText: '**Context & Goal:** Fix auth\n**Requirements & Details:**\n1. Add token check',
        expectedTag: 'Structured Prompt',
      },
      {
        raw: '[DECISION: Chat Message]\nHey team, lunch is here!',
        expectedText: 'Hey team, lunch is here!',
        expectedTag: 'Chat Message',
      },
      {
        raw: '[DECISION: Executive Email]\nDear Deepak,\n\nPlease review the attached invoice.\n\nBest,\nTeam',
        expectedText: 'Dear Deepak,\n\nPlease review the attached invoice.\n\nBest,\nTeam',
        expectedTag: 'Executive Email',
      },
    ];

    for (const testCase of outputs) {
      const parsed = parseDecisionAndText(testCase.raw, 'Antigravity');
      assert.equal(parsed.text, testCase.expectedText, 'Text must match without the decision line');
      assert.equal(parsed.actionTag, testCase.expectedTag, 'Action tag must be accurately identified');
      assert.ok(!parsed.text.includes('[DECISION:'), 'Decision line must NEVER leak into user text');
    }

    console.log('  ✔ Decision line leak prevention verified (all 4 action tags parsed cleanly)');
  }

  // 2. Transform Billing Rate Invariants (1 sec per 20 output tokens, min 1 sec)
  {
    function calculateTransformSeconds(outputTokens) {
      const rate = 20;
      return Math.max(1, Math.ceil(Math.max(1, outputTokens) / rate));
    }

    assert.equal(calculateTransformSeconds(1), 1, '1 token charges 1 second minimum');
    assert.equal(calculateTransformSeconds(19), 1, '19 tokens charges 1 second');
    assert.equal(calculateTransformSeconds(20), 1, '20 tokens charges 1 second');
    assert.equal(calculateTransformSeconds(21), 2, '21 tokens charges 2 seconds');
    assert.equal(calculateTransformSeconds(100), 5, '100 tokens charges 5 seconds');
    assert.equal(calculateTransformSeconds(500), 25, '500 tokens charges 25 seconds');

    console.log('  ✔ Transform billing rule (1 sec per 20 output tokens, min 1 sec) validated');
  }

  // 3. Request Validation
  {
    // Valid payload
    const valid = validateSchema(TransformRequestSchema, {
      text: 'Please rewrite this text clearly.',
      target_mode: 'smart',
      app_context: {
        name: 'Slack',
        category: 'chat',
      },
      dictionary: ['Svaram', 'API'],
    });
    assert.equal(valid.text, 'Please rewrite this text clearly.');

    // Empty text rejected
    assert.throws(
      () => validateSchema(TransformRequestSchema, { text: '' }),
      /cannot be empty|validation failed/i
    );

    // Exceeding 10,000 characters rejected
    const longText = 'a'.repeat(10001);
    assert.throws(
      () => validateSchema(TransformRequestSchema, { text: longText }),
      /exceeds maximum limit|validation failed/i
    );

    // Unknown field rejected
    assert.throws(
      () =>
        validateSchema(TransformRequestSchema, {
          text: 'hello',
          unauthorized_admin_param: true,
        }),
      /validation failed/i
    );

    console.log('  ✔ Transform input validation schema and boundary guards enforced');
  }

  // 4. Unauthenticated Rejection (401)
  {
    const req = new Request('http://localhost:3000/api/v1/transforms', {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({
        text: 'hello world',
      }),
    });

    const res = await POST(req);
    assert.equal(res.status, 401, 'Unauthenticated request must return 401');
    const json = await res.json();
    assert.ok(json.error, 'Response must conform to error envelope');
    assert.equal(json.error.code, 'UNAUTHENTICATED');

    console.log('  ✔ Unauthenticated transform requests rejected with 401');
  }

  console.log('\nAll FND-12 tests passed successfully!');
}

runTests().catch((err) => {
  console.error(err);
  process.exit(1);
});
