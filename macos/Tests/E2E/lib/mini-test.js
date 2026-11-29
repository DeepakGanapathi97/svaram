/**
 * Shared Playwright / standalone Node test harness for Svaram E2E contract specs.
 * Uses @playwright/test when installed, otherwise provides matching assertions via Node.
 */
function createMiniRunner() {
  try {
    return require('@playwright/test');
  } catch (_) {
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
      toBeLessThan(expected) {
        if (typeof actual !== 'number' || actual >= expected) {
          throw new Error(`Expected ${actual} < ${expected}`);
        }
      },
      toBeCloseTo(expected, delta = 0.001) {
        if (Math.abs(actual - expected) > delta) {
          throw new Error(`Expected ${actual} to be close to ${expected} (+/- ${delta})`);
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
              throw new Error('Expected non-null value');
            }
          }
        };
      }
    });

    const tests = [];
    const expect = (actual) => matchers(actual);
    const test = (name, fn) => {
      tests.push({ name, fn });
    };
    test.describe = (suiteName, fn) => {
      console.log(`\nRunning Suite: ${suiteName}`);
      fn();
    };

    setTimeout(async () => {
      let passed = 0;
      let failed = 0;
      for (const item of tests) {
        try {
          await item.fn();
          console.log(`  ✓ ${item.name}`);
          passed++;
        } catch (err) {
          console.error(`  ✗ ${item.name}:`, err.message);
          failed++;
        }
      }
      console.log(`\nResults: ${passed} passed, ${failed} failed (${tests.length} total)`);
      if (failed > 0) process.exit(1);
    }, 0);

    return { test, expect };
  }
}

module.exports = createMiniRunner();
