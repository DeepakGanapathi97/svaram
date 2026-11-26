#!/usr/bin/env node

/**
 * scripts/tokens/build.mjs
 *
 * Single source of truth generator for Svaram macOS SwiftUI design tokens.
 * Reads design/tokens.json (v2.0.0) and writes:
 *   macos/Sources/Svaram/Views/Theme/SvaramTokens.swift
 *
 * Usage:
 *   node scripts/tokens/build.mjs          # Generates SvaramTokens.swift
 *   node scripts/tokens/build.mjs --check  # Exits 1 if stale
 */

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const ROOT = path.resolve(__dirname, '../..');

const TOKENS_PATH = path.join(ROOT, 'design/tokens.json');
const SWIFT_TARGET = path.join(ROOT, 'macos/Sources/Svaram/Views/Theme/SvaramTokens.swift');

function parseHex(hexStr) {
  const clean = String(hexStr || '#000000').replace(/^#/, '');
  let r = 0;
  let g = 0;
  let b = 0;
  let a = 1.0;

  if (clean.length === 8) {
    r = parseInt(clean.slice(0, 2), 16);
    g = parseInt(clean.slice(2, 4), 16);
    b = parseInt(clean.slice(4, 6), 16);
    a = +(parseInt(clean.slice(6, 8), 16) / 255).toFixed(4);
  } else if (clean.length === 6) {
    r = parseInt(clean.slice(0, 2), 16);
    g = parseInt(clean.slice(2, 4), 16);
    b = parseInt(clean.slice(4, 6), 16);
  }

  return {
    r: +(r / 255).toFixed(4),
    g: +(g / 255).toFixed(4),
    b: +(b / 255).toFixed(4),
    a,
    hex: `#${clean.toUpperCase()}`,
  };
}

function toCamelCase(str) {
  return str.replace(/[-_.]+(.)?/g, (_, c) => (c ? c.toUpperCase() : ''));
}

function generateSwift(tokens) {
  const colorLines = [];
  for (const [groupKey, groupVal] of Object.entries(tokens.color || {})) {
    for (const [tokenKey, tokenVal] of Object.entries(groupVal)) {
      const swiftName = `${toCamelCase(groupKey)}${tokenKey.charAt(0).toUpperCase()}${tokenKey.slice(1)}`;
      const dark = parseHex(tokenVal.dark?.hex);
      const light = parseHex(tokenVal.light?.hex);
      const desc = (tokenVal.description || '').replace(/\s+/g, ' ').trim();
      colorLines.push(`        /// ${desc} (Dark: ${dark.hex}, Light: ${light.hex})`);
      colorLines.push(
        `        public static let ${swiftName} = dynamicColor(dark: (${dark.r}, ${dark.g}, ${dark.b}, ${dark.a}), light: (${light.r}, ${light.g}, ${light.b}, ${light.a}))`
      );
    }
  }

  const spacingLines = Object.entries(tokens.spacing || {}).map(([key, val]) => {
    const swiftKey = `space${key.charAt(0).toUpperCase()}${key.slice(1)}`;
    return `        public static let ${swiftKey}: CGFloat = ${Number(val)}`;
  });

  const radiusLines = Object.entries(tokens.radius || {}).map(([key, val]) => {
    return `        public static let ${toCamelCase(key)}: CGFloat = ${Number(val)}`;
  });

  return `// AUTO-GENERATED from design/tokens.json (v${tokens.version}) via scripts/tokens/build.mjs.
// Do not edit by hand.

import SwiftUI
import AppKit

public enum SvaramTokens {
    public enum Colors {
        private static func dynamicColor(
            dark: (CGFloat, CGFloat, CGFloat, CGFloat),
            light: (CGFloat, CGFloat, CGFloat, CGFloat)
        ) -> Color {
            let nsColor = NSColor(name: nil) { appearance in
                let best = appearance.bestMatch(from: [.darkAqua, .vibrantDark, .aqua, .vibrantLight])
                let isDark = (best == .darkAqua || best == .vibrantDark)
                let c = isDark ? dark : light
                return NSColor(srgbRed: c.0, green: c.1, blue: c.2, alpha: c.3)
            }
            return Color(nsColor: nsColor)
        }

${colorLines.join('\n')}
    }

    public enum Spacing {
${spacingLines.join('\n')}
    }

    public enum Radius {
${radiusLines.join('\n')}
    }
}
`;
}

function main() {
  const isCheck = process.argv.includes('--check');
  const raw = fs.readFileSync(TOKENS_PATH, 'utf8');
  const tokens = JSON.parse(raw);
  const generated = generateSwift(tokens);

  if (isCheck) {
    if (!fs.existsSync(SWIFT_TARGET) || fs.readFileSync(SWIFT_TARGET, 'utf8') !== generated) {
      console.error(`[STALE] ${path.relative(ROOT, SWIFT_TARGET)} is out of date. Run: node scripts/tokens/build.mjs`);
      process.exit(1);
    }
    console.log('✓ SvaramTokens.swift matches design/tokens.json.');
    return;
  }

  fs.mkdirSync(path.dirname(SWIFT_TARGET), { recursive: true });
  fs.writeFileSync(SWIFT_TARGET, generated, 'utf8');
  console.log(`✓ Generated ${path.relative(ROOT, SWIFT_TARGET)}`);
}

main();
