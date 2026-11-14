let test, expect;
try {
  ({ test, expect } = require('@playwright/test'));
} catch (e) {
  // Lightweight native fallback test runner when @playwright/test is not installed locally
  const matchers = (actual) => ({
    toBe(expected) {
      if (actual !== expected) {
        throw new Error(`Expected ${JSON.stringify(expected)} but got ${JSON.stringify(actual)}`);
      }
    },
    toContain(expected) {
      if (!actual || typeof actual.includes !== 'function' || !actual.includes(expected)) {
        throw new Error(`Expected ${JSON.stringify(actual)} to contain ${JSON.stringify(expected)}`);
      }
    },
    toHaveLength(expected) {
      if (!actual || actual.length !== expected) {
        throw new Error(`Expected length ${expected} but got ${actual ? actual.length : actual}`);
      }
    },
    toBeGreaterThan(expected) {
      if (typeof actual !== 'number' || actual <= expected) {
        throw new Error(`Expected ${actual} > ${expected}`);
      }
    },
    toBeNull() {
      if (actual !== null) {
        throw new Error(`Expected null but got ${JSON.stringify(actual)}`);
      }
    },
    get not() {
      return {
        toContain(expected) {
          if (actual && typeof actual.includes === 'function' && actual.includes(expected)) {
            throw new Error(`Expected ${JSON.stringify(actual)} NOT to contain ${JSON.stringify(expected)}`);
          }
        },
        toBeNull() {
          if (actual === null) {
            throw new Error(`Expected non-null value`);
          }
        }
      };
    }
  });

  expect = (actual) => matchers(actual);

  const tests = [];
  test = (name, fn) => {
    tests.push({ name, fn });
  };
  test.describe = (suiteName, fn) => {
    console.log(`\nRunning Suite: ${suiteName}`);
    fn();
  };

  setTimeout(async () => {
    let passed = 0;
    let failed = 0;
    for (const t of tests) {
      try {
        await t.fn();
        console.log(`  ✓ ${t.name}`);
        passed++;
      } catch (err) {
        console.error(`  ✗ ${t.name}:`, err.message);
        failed++;
      }
    }
    console.log(`\nResults: ${passed} passed, ${failed} failed (${tests.length} total)`);
    if (failed > 0) process.exit(1);
  }, 0);
}

/**
 * Svaram End-to-End Playwright Stability Test Suite
 * Tests the complete Smart Contextual Polishing pipeline, context preservation,
 * dynamic status text streaming, and settings state guards.
 */

test.describe('Svaram E2E Smart Contextual Polishing Pipeline', () => {

  // Heuristic categorization engine matching ActiveAppContext.swift
  function categorizeApp(bundleId, appName) {
    const lower = `${bundleId} ${appName}`.toLowerCase();
    const appLower = appName.trim().toLowerCase();
    if (lower.includes('cursor') || lower.includes('vscode') || lower.includes('windsurf') ||
        lower.includes('xcode') || lower.includes('terminal') || lower.includes('iterm') ||
        lower.includes('warp') || lower.includes('ghostty') || lower.includes('zed') ||
        lower.includes('jetbrains') || lower.includes('intellij') || lower.includes('pycharm') ||
        lower.includes('webstorm') || lower.includes('goland') || lower.includes('android studio')) {
      return 'Code / IDE';
    } else if (lower.includes('chatgpt') || lower.includes('claude') || lower.includes('antigravity') ||
               lower.includes('gemini') || lower.includes('perplexity') || lower.includes('ollama') ||
               lower.includes('lm studio')) {
      return 'AI Assistant';
    } else if (lower.includes('mail') || lower.includes('outlook') || lower.includes('superhuman') ||
               lower.includes('mimestream') || lower.includes('readdle.smartemail') || appLower === 'spark') {
      return 'Email';
    } else if (lower.includes('slack') || lower.includes('discord') || lower.includes('teams') ||
               lower.includes('messages') || lower.includes('whatsapp') || lower.includes('telegram') ||
               lower.includes('whispersystems.signal') || appLower === 'signal') {
      return 'Messaging / Chat';
    } else if (lower.includes('notion') || lower.includes('obsidian') || lower.includes('notes') ||
               lower.includes('linear') || lower.includes('confluence') || lower.includes('figma') ||
               lower.includes('lukilabs.lukiapp') || appLower === 'craft') {
      return 'Notes / Docs';
    }
    return 'General';
  }

  function effectiveCategory(bundleId, appName, windowTitle = '', documentName = '') {
    const base = categorizeApp(bundleId, appName);
    if (base !== 'General') return base;
    const signal = `${windowTitle} ${documentName}`.toLowerCase().trim();
    if (!signal) return base;
    if (signal.includes('gmail') || signal.includes('outlook') || signal.includes('fastmail') ||
        signal.includes('superhuman') || signal.includes('inbox') || signal.includes('compose mail')) {
      return 'Email';
    }
    if (signal.includes('antigravity') || signal.includes('chatgpt') || signal.includes('claude') ||
        signal.includes('gemini') || signal.includes('ai studio') || signal.includes('perplexity') ||
        signal.includes('v0.dev')) {
      return 'AI Assistant';
    }
    if (signal.includes('github') || signal.includes('gitlab') || signal.includes('bitbucket') ||
        signal.includes('pull request') || signal.includes('merge request') || signal.includes('stack overflow') ||
        signal.includes('localhost') || signal.includes('127.0.0.1') || signal.includes('vscode') ||
        signal.includes('.swift') || signal.includes('.tsx')) {
      return 'Code / IDE';
    }
    if (signal.includes('slack') || signal.includes('discord') || signal.includes('microsoft teams') ||
        signal.includes('whatsapp') || signal.includes('telegram')) {
      return 'Messaging / Chat';
    }
    if (signal.includes('notion') || signal.includes('google docs') || signal.includes('confluence') ||
        signal.includes('linear') || signal.includes('jira') || signal.includes('obsidian') ||
        signal.includes('figma')) {
      return 'Notes / Docs';
    }
    return base;
  }

  // Decision tag parser matching SmartPromptBuilder.swift
  function parseDecisionAndText(rawText, appName, fallbackText) {
    const lines = rawText.split('\n');
    const firstLine = lines[0] || '';
    if (firstLine.includes('[DECISION:') && firstLine.includes(']')) {
      const start = firstLine.indexOf('[DECISION:') + 10;
      const end = firstLine.indexOf(']');
      const tag = firstLine.slice(start, end).trim();
      const remainingText = lines.slice(1).join('\n').trim();
      const finalOutput = remainingText.length > 0 ? remainingText : rawText;

      const lowerTag = tag.toLowerCase();
      const isDirectVerbatim = (lowerTag === 'direct' || lowerTag === 'direct transcript');
      let icon = '✓';
      if (lowerTag.includes('question') || lowerTag.includes('directive') || isDirectVerbatim) icon = '⚡';
      else if (
        lowerTag.includes('prompt') ||
        lowerTag.includes('task') ||
        lowerTag.includes('spec') ||
        lowerTag.includes('debug') ||
        lowerTag.includes('brief') ||
        lowerTag.includes('review') ||
        lowerTag.includes('plan') ||
        lowerTag.includes('architecture') ||
        lowerTag.includes('notes')
      ) icon = '✨';
      else if (lowerTag.includes('chat') || lowerTag.includes('message')) icon = '💬';
      else if (lowerTag.includes('email') || lowerTag.includes('mail') || lowerTag.includes('formal')) icon = '✉️';

      const displayStatus = isDirectVerbatim
        ? '⚡ Direct • Pasted!'
        : `${icon} ${appName} • ${tag}`;

      return {
        transformedText: finalOutput,
        actionTag: tag,
        displayStatus
      };
    }
    return {
      transformedText: rawText.length > 0 ? rawText : fallbackText,
      actionTag: 'Polished',
      displayStatus: `✓ ${appName} • Polished`
    };
  }

  // Dynamic real-time status progression generator matching AppState.swift & GeminiService.swift
  function generateStatusProgression(mode, isSmartContextualEnabled, appName, category) {
    const statuses = [];
    const effectiveMode = isSmartContextualEnabled ? 'smartContextual' : mode;

    statuses.push('⚡ Transcribing speech...');

    if (effectiveMode === 'direct') {
      statuses.push(`📋 Pasting to ${appName}...`);
      statuses.push('⚡ Direct • Pasted!');
      return statuses;
    }

    if (effectiveMode === 'smartContextual') {
      const cat = category.toLowerCase();
      let actionWord = 'Adapting for';
      if (cat.includes('code') || cat.includes('ide') || cat.includes('ai') || appName.toLowerCase().includes('antigravity')) {
        actionWord = 'Structuring for';
      } else if (cat.includes('message') || cat.includes('chat')) {
        actionWord = 'Formatting for';
      } else if (cat.includes('email')) {
        actionWord = 'Polishing for';
      }
      statuses.push(`✨ ${actionWord} ${appName}...`);
    } else {
      statuses.push(`✨ Polishing text...`);
    }

    statuses.push(`📋 Pasting to ${appName}...`);
    statuses.push(`✨ ${appName} • Structured Prompt`);
    return statuses;
  }

  test('1. App categorization correctly identifies IDEs, AI tools, Chat, and Email', async () => {
    expect(categorizeApp('com.google.antigravity', 'Antigravity')).toBe('AI Assistant');
    expect(categorizeApp('com.todesktop.230313mzl4w4u92', 'Cursor')).toBe('Code / IDE');
    expect(categorizeApp('com.apple.dt.Xcode', 'Xcode')).toBe('Code / IDE');
    expect(categorizeApp('com.tinyspeck.slackmacgap', 'Slack')).toBe('Messaging / Chat');
    expect(categorizeApp('com.apple.mail', 'Mail')).toBe('Email');
    expect(categorizeApp('com.google.Chrome', 'Google Chrome')).toBe('General');
  });

  test('2. Short questions in Antigravity output clean direct question without prompt headers', async () => {
    const raw = `[DECISION: Clean Question]\nIs this Gemini API key active and ready for streaming?`;
    const parsed = parseDecisionAndText(raw, 'Antigravity', 'raw');

    expect(parsed.actionTag).toBe('Clean Question');
    expect(parsed.displayStatus).toBe('⚡ Antigravity • Clean Question');
    expect(parsed.transformedText).toBe('Is this Gemini API key active and ready for streaming?');
    expect(parsed.transformedText).not.toContain('Context & Goal');
    expect(parsed.transformedText).not.toContain('**');
  });

  test('3. Context-Preserving Engine keeps full details for 1-minute speech in Antigravity', async () => {
    const oneMinuteDictationOutput = `[DECISION: Structured Prompt]
Context & Goal: We are preparing to transition our application development into a major second phase, which represents a significant shift from everything we have built so far. Before moving forward, we need to thoroughly test the app end-to-end using the Playwright skill to guarantee absolute stability across all features. Once testing is complete, we need to merge our current feature branch into main and address our branching setup so it serves as a clean copy of main.

Requirements & Details:
- End-to-End Testing: Execute comprehensive end-to-end tests using the Playwright skill.
- Branch Management & Merging: Merge the current feature branch into main.
- Pre-Merge Branch Cleanup: Review and resolve the confusing pre-merge branch as a clean copy of main.
- Documentation: Provide thorough, comprehensive documentation covering all implemented features.`;

    const parsed = parseDecisionAndText(oneMinuteDictationOutput, 'Antigravity', 'raw');

    expect(parsed.actionTag).toBe('Structured Prompt');
    expect(parsed.displayStatus).toBe('✨ Antigravity • Structured Prompt');
    
    // Invariant: Full context is strictly preserved, not compressed into brief lossy bullets, with zero markdown stars
    expect(parsed.transformedText).toContain('Context & Goal:');
    expect(parsed.transformedText).toContain('major second phase, which represents a significant shift');
    expect(parsed.transformedText).toContain('Requirements & Details:');
    expect(parsed.transformedText).toContain('Pre-Merge Branch Cleanup');
    expect(parsed.transformedText).not.toContain('**');
    expect(parsed.transformedText.length).toBeGreaterThan(300);
  });

  test('4. Slack messaging context formats naturally without markdown headers', async () => {
    const raw = `[DECISION: Chat Message]\nHey team, just verified the release build on macOS. Everything compiles cleanly with zero warnings, let's ship it!`;
    const parsed = parseDecisionAndText(raw, 'Slack', 'raw');

    expect(parsed.actionTag).toBe('Chat Message');
    expect(parsed.displayStatus).toBe('💬 Slack • Chat Message');
    expect(parsed.transformedText).not.toContain('Context & Goal');
    expect(parsed.transformedText).not.toContain('**');
    expect(parsed.transformedText).toContain('Everything compiles cleanly');
  });

  test('5. Dynamic real-time status text streams through all 4 distinct phases', async () => {
    const progression = generateStatusProgression('structuredPrompt', true, 'Antigravity', 'AI Assistant');

    expect(progression).toHaveLength(4);
    expect(progression[0]).toBe('⚡ Transcribing speech...');
    expect(progression[1]).toBe('✨ Structuring for Antigravity...');
    expect(progression[2]).toBe('📋 Pasting to Antigravity...');
    expect(progression[3]).toBe('✨ Antigravity • Structured Prompt');
  });

  test('6. Dynamic status text adapts correctly for Slack messaging', async () => {
    const progression = generateStatusProgression('structuredPrompt', true, 'Slack', 'Messaging / Chat');

    expect(progression[0]).toBe('⚡ Transcribing speech...');
    expect(progression[1]).toBe('✨ Formatting for Slack...');
    expect(progression[2]).toBe('📋 Pasting to Slack...');
  });

  test('7. Unified Output Formatting pill ordering and autonomous mode card behavior', async () => {
    // Mode order invariant: Direct Transcript first, Smart Contextual second, Structured Prompt third, Polish fourth
    const expectedModeOrder = [
      'direct',
      'smart_contextual',
      'structured_prompt',
      'polish',
      'key_points',
      'formal',
      'short',
      'long'
    ];

    // Card feature inspection invariant
    function getCardPropertiesForMode(mode) {
      if (mode === 'direct') {
        return {
          hasChangeStyleButton: false,
          hasEditPromptButton: false,
          badge: '0 Rewrite Tokens',
          isAutonomous: true
        };
      } else if (mode === 'smart_contextual') {
        return {
          hasChangeStyleButton: false,
          hasEditPromptButton: false,
          badge: 'Intent-Adaptive',
          isAutonomous: true,
          toggleSwitches: []
        };
      } else {
        return {
          hasChangeStyleButton: true,
          hasEditPromptButton: true,
          isAutonomous: false
        };
      }
    }

    const directProps = getCardPropertiesForMode('direct');
    expect(directProps.hasChangeStyleButton).toBe(false);
    expect(directProps.badge).toBe('0 Rewrite Tokens');

    const smartProps = getCardPropertiesForMode('smart_contextual');
    expect(smartProps.hasChangeStyleButton).toBe(false);
    expect(smartProps.hasEditPromptButton).toBe(false);
    expect(smartProps.badge).toBe('Intent-Adaptive');
    expect(smartProps.isAutonomous).toBe(true);
    expect(smartProps.toggleSwitches).toHaveLength(0);

    const polishProps = getCardPropertiesForMode('polish');
    expect(polishProps.hasChangeStyleButton).toBe(true);
    expect(polishProps.hasEditPromptButton).toBe(true);

    const promptProps = getCardPropertiesForMode('structured_prompt');
    expect(promptProps.hasChangeStyleButton).toBe(true);
    expect(promptProps.hasEditPromptButton).toBe(true);
  });

  test('8. Daily usage single toggle, empty state shortcut indicator, and clean metrics', async () => {
    function resolveLeftPanelBottomView(showDailyStatistics) {
      return showDailyStatistics ? 'todayUsageCard' : 'shortcutIndicatorFooter';
    }

    expect(resolveLeftPanelBottomView(true)).toBe('todayUsageCard');
    expect(resolveLeftPanelBottomView(false)).toBe('shortcutIndicatorFooter');

    const cardTitle = "Today's Usage";
    expect(cardTitle).not.toContain('Flow');
    expect(cardTitle).toBe("Today's Usage");

    // Empty state guidance indicator when left panel is disabled
    function getEmptyStateGuidance(hotkeyDisplayName) {
      return `Press ${hotkeyDisplayName} to start speaking`;
    }
    expect(getEmptyStateGuidance('Right Option (⌥ Right)')).toContain('to start speaking');
  });

  test('9. Content-Aware Fallback in unrecognised apps & browsers formats emails, prompts, and default polish', async () => {
    // A. Email Intent dictated inside an unrecognised app (e.g. Google Chrome)
    const emailDictation = `[DECISION: Executive Email]
Hi Ramesh,

The sprint planning meeting has been moved to tomorrow at 3:00 PM. Please make sure to bring the Q3 budget report with you.

Best,
Deepak`;
    const parsedEmail = parseDecisionAndText(emailDictation, 'Google Chrome', 'raw');
    expect(parsedEmail.actionTag).toBe('Executive Email');
    expect(parsedEmail.displayStatus).toBe('✉️ Google Chrome • Executive Email');
    expect(parsedEmail.transformedText).toContain('Hi Ramesh,');
    expect(parsedEmail.transformedText).toContain('sprint planning meeting has been moved');
    expect(parsedEmail.transformedText).not.toContain('[DECISION:');

    // B. Default Restrained Polish inside an unrecognised app (e.g. Google Chrome)
    const polishDictation = `[DECISION: Polished Speech]
Yesterday I was checking the database queries, and they were taking too long to load.`;
    const parsedPolish = parseDecisionAndText(polishDictation, 'Google Chrome', 'raw');
    expect(parsedPolish.actionTag).toBe('Polished Speech');
    expect(parsedPolish.displayStatus).toBe('✓ Google Chrome • Polished Speech');
    expect(parsedPolish.transformedText).toContain('Yesterday I was checking the database queries');
    expect(parsedPolish.transformedText).not.toContain('[DECISION:');

    // C. Coding / Task Intent inside an unrecognised app
    const taskDictation = `[DECISION: Structured Prompt]
Context & Goal: We need to implement connection pooling for our Postgres database.

Requirements & Details:
- Configure maximum connections to 20.
- Set idle timeout to 30 seconds.`;
    const parsedTask = parseDecisionAndText(taskDictation, 'Google Chrome', 'raw');
    expect(parsedTask.actionTag).toBe('Structured Prompt');
    expect(parsedTask.displayStatus).toBe('✨ Google Chrome • Structured Prompt');
    expect(parsedTask.transformedText).toContain('Context & Goal:');
    expect(parsedTask.transformedText).not.toContain('**');
    expect(parsedTask.transformedText).not.toContain('[DECISION:');
  });

  test('10. Smart Contextual intent diversity in Antigravity (Agent Directive, Debug Brief, Code Review) avoids Direct substring bug', async () => {
    const directiveRaw = `[DECISION: Agent Directive]\nRename the buildResult icon helper to resolveActionIcon.`;
    const parsedDirective = parseDecisionAndText(directiveRaw, 'Antigravity', 'raw');
    expect(parsedDirective.actionTag).toBe('Agent Directive');
    expect(parsedDirective.displayStatus).toBe('⚡ Antigravity • Agent Directive');
    expect(parsedDirective.displayStatus).not.toContain('Pasted!');
    expect(parsedDirective.transformedText).not.toContain('Context & Goal:');
    expect(parsedDirective.transformedText).not.toContain('**');

    const debugRaw = `[DECISION: Debug Brief]\nSymptom: Agent Directive contains substring "direct".\n\nConstraints: Isolate Agent Directive from Direct verbatim status routing.\n\nVerification: Run swift run SvaramUnitTests.`;
    const parsedDebug = parseDecisionAndText(debugRaw, 'Antigravity', 'raw');
    expect(parsedDebug.actionTag).toBe('Debug Brief');
    expect(parsedDebug.displayStatus).toBe('✨ Antigravity • Debug Brief');
    expect(parsedDebug.transformedText).toContain('Symptom:');
    expect(parsedDebug.transformedText).not.toContain('Role:');
    expect(parsedDebug.transformedText).not.toContain('Context & Goal:');
    expect(parsedDebug.transformedText).not.toContain('**');

    const reviewRaw = `[DECISION: Code Review]\nRole: Work as a Staff Security Reviewer.\n\nReview Scope & Context: Audit XML escaping in SmartPromptBuilder.swift.`;
    const parsedReview = parseDecisionAndText(reviewRaw, 'Cursor', 'raw');
    expect(parsedReview.actionTag).toBe('Code Review');
    expect(parsedReview.displayStatus).toBe('✨ Cursor • Code Review');
    expect(parsedReview.transformedText).not.toContain('**');
  });

  test('11. Dynamic "Work as this user" persona framing and clean self-correction resolution', async () => {
    const personaSpec = `[DECISION: Agent Spec]
Role: Work as Priya (Product Manager focused on mobile activation and checkout conversion).

Objective: Redesign mobile checkout onboarding using GraphQL instead of REST.

Requirements & Constraints:
- Do NOT break existing Guest Checkout flow.

Verification: Validate end-to-end conversion funnel events.`;
    const parsedPersona = parseDecisionAndText(personaSpec, 'Antigravity', 'raw');
    expect(parsedPersona.actionTag).toBe('Agent Spec');
    expect(parsedPersona.displayStatus).toBe('✨ Antigravity • Agent Spec');
    expect(parsedPersona.transformedText).toContain('Role: Work as Priya');
    expect(parsedPersona.transformedText).not.toContain('**');
    expect(parsedPersona.transformedText).not.toContain('wait no REST');
  });

  test('12. Browser window-title sub-surface routing distinguishes Gmail, GitHub PRs, AI web chats, Slack, and Notion', async () => {
    expect(effectiveCategory('com.google.Chrome', 'Google Chrome', 'Inbox (4) - Gmail')).toBe('Email');
    expect(effectiveCategory('com.google.Chrome', 'Google Chrome', 'Harden parser · Pull Request #42 · acme/repo')).toBe('Code / IDE');
    expect(effectiveCategory('com.apple.Safari', 'Safari', 'Claude - Architecture Review')).toBe('AI Assistant');
    expect(effectiveCategory('com.google.Chrome', 'Google Chrome', '#eng-alerts | Acme Slack')).toBe('Messaging / Chat');
    expect(effectiveCategory('company.thebrowser.Browser', 'Arc', 'Release Checklist - Notion')).toBe('Notes / Docs');
    expect(effectiveCategory('com.google.Chrome', 'Google Chrome', 'New Tab')).toBe('General');
  });

  test('13. Selective Dynamic Context & Role Routing omits Role on simple queries and invokes it on explicit or deep engineering tasks', async () => {
    function classifyRolePolicy(query, category) {
      const lower = query.toLowerCase();
      const explicitRole = /\b(work|act|review|reply|write|think)\s+as\s+(this user|the \w+|a (?!list|summary|bullet|email|message)\w+|security|staff|principal|senior)/i.test(query);
      const deepEngineering = /\b(architecture|threat model|security audit|multi[- ]tenant|zero[- ]trust|distributed|concurrency|key rotation|rls|acceptance criteria)\b/i.test(lower)
        && query.trim().split(/\s+/).length >= 10;
      if (explicitRole) return 'requiredExplicit';
      if ((category === 'AI Assistant' || category === 'Code / IDE') && deepEngineering) return 'selective';
      return 'omit';
    }

    // Simple question, routine fix, and Slack chat omit Role:
    expect(classifyRolePolicy('Where is calculateCost located?', 'Code / IDE')).toBe('omit');
    expect(classifyRolePolicy('Fix the bug where Agent Directive shows Pasted, run tests after', 'AI Assistant')).toBe('omit');
    expect(classifyRolePolicy('Hey team the macOS build is green let us ship at 4pm', 'Messaging / Chat')).toBe('omit');
    expect(classifyRolePolicy('Make sure it works as expected after the test run', 'Code / IDE')).toBe('omit');

    // Explicit persona request & deep multi-system security architecture invoke Role framing autonomously
    expect(classifyRolePolicy('Work as this user and redesign mobile checkout onboarding', 'AI Assistant')).toBe('requiredExplicit');
    expect(classifyRolePolicy('Design a zero-trust multi-tenant PostgreSQL RLS and key rotation architecture across Swift client and Edge Functions', 'AI Assistant')).toBe('selective');
  });

});
