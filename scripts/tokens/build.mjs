#!/usr/bin/env node

/**
 * scripts/tokens/build.mjs
 *
 * Single source of truth generator for Svaram design tokens.
 * Reads design/tokens.json and writes:
 *   1. web/svaram/app/tokens.css
 *   2. macOS/Sources/Svaram/Views/Theme/SvaramTokens.swift
 *   3. Android/app/src/main/java/com/deepakganapathi/svaram/ui/theme/SvaramTokens.kt
 *   4. Windows/src/Svaram.App/Theme/SvaramTokens.xaml
 *
 * Usage:
 *   node scripts/tokens/build.mjs          # Generates files
 *   node scripts/tokens/build.mjs --check  # Verifies files are up to date (exit 1 if stale)
 */

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const ROOT = path.resolve(__dirname, '../..');

const TOKENS_PATH = path.join(ROOT, 'design/tokens.json');

const TARGETS = {
  css: path.join(ROOT, 'web/svaram/app/tokens.css'),
  swift: path.join(ROOT, 'macOS/Sources/Svaram/Views/Theme/SvaramTokens.swift'),
  kotlin: path.join(ROOT, 'Android/app/src/main/java/com/deepakganapathi/svaram/ui/theme/SvaramTokens.kt'),
  xaml: path.join(ROOT, 'Windows/src/Svaram.App/Theme/SvaramTokens.xaml'),
};

function parseHex(hexStr) {
  let clean = hexStr.replace(/^#/, '');
  let a = 1.0;
  if (clean.length === 8) {
    const r = parseInt(clean.slice(0, 2), 16);
    const g = parseInt(clean.slice(2, 4), 16);
    const b = parseInt(clean.slice(4, 6), 16);
    const alphaByte = parseInt(clean.slice(6, 8), 16);
    a = +(alphaByte / 255).toFixed(2);
    return { r, g, b, a, hex6: `#${clean.slice(0, 6)}`, hex8: `#${clean}` };
  } else if (clean.length === 6) {
    const r = parseInt(clean.slice(0, 2), 16);
    const g = parseInt(clean.slice(2, 4), 16);
    const b = parseInt(clean.slice(4, 6), 16);
    return { r, g, b, a: 1.0, hex6: `#${clean}`, hex8: `#${clean}FF` };
  } else if (clean.length === 3) {
    const r = parseInt(clean[0] + clean[0], 16);
    const g = parseInt(clean[1] + clean[1], 16);
    const b = parseInt(clean[2] + clean[2], 16);
    const full = `${clean[0]}${clean[0]}${clean[1]}${clean[1]}${clean[2]}${clean[2]}`;
    return { r, g, b, a: 1.0, hex6: `#${full}`, hex8: `#${full}FF` };
  }
  return { r: 0, g: 0, b: 0, a: 1.0, hex6: '#000000', hex8: '#000000FF' };
}

function toCamelCase(str) {
  return str.replace(/[-_.]+(.)?/g, (_, c) => (c ? c.toUpperCase() : ''));
}

function toPascalCase(str) {
  const camel = toCamelCase(str);
  return camel.charAt(0).toUpperCase() + camel.slice(1);
}

function flattenColors(colorObj) {
  const result = [];
  for (const [groupKey, groupVal] of Object.entries(colorObj)) {
    for (const [tokenKey, tokenVal] of Object.entries(groupVal)) {
      const semanticName = `${groupKey}.${tokenKey}`;
      const cssVarName = `--${groupKey}-${tokenKey.replace(/([A-Z])/g, '-$1').toLowerCase()}`;
      result.push({
        group: groupKey,
        token: tokenKey,
        semanticName,
        cssVarName,
        description: tokenVal.description || '',
        dark: {
          oklch: tokenVal.dark?.oklch || '',
          hex: tokenVal.dark?.hex || '',
          parsed: parseHex(tokenVal.dark?.hex || '#000000'),
        },
        light: {
          oklch: tokenVal.light?.oklch || '',
          hex: tokenVal.light?.hex || '',
          parsed: parseHex(tokenVal.light?.hex || '#000000'),
        },
      });
    }
  }
  return result;
}

// -------------------------------------------------------------
// 1. CSS Generator
// -------------------------------------------------------------
function generateCSS(tokens) {
  const colors = flattenColors(tokens.color);
  const darkVars = [];
  const lightVars = [];

  for (const c of colors) {
    darkVars.push(`  ${c.cssVarName}: ${c.dark.oklch}; /* ${c.dark.hex} */`);
    lightVars.push(`  ${c.cssVarName}: ${c.light.oklch}; /* ${c.light.hex} */`);
  }

  const spaceVars = [];
  for (const [key, item] of Object.entries(tokens.spacing)) {
    const cssName = `--${key.replace(/([A-Z])/g, '-$1').toLowerCase()}`;
    spaceVars.push(`  ${cssName}: ${item.web};`);
  }

  const radiusVars = [];
  for (const [key, item] of Object.entries(tokens.radius)) {
    const cssName = `--radius-${key.replace(/([A-Z])/g, '-$1').toLowerCase()}`;
    radiusVars.push(`  ${cssName}: ${item.web};`);
  }

  const motionVars = [];
  for (const [key, item] of Object.entries(tokens.motion.duration)) {
    motionVars.push(`  --dur-${key}: ${item.web};`);
  }
  for (const [key, item] of Object.entries(tokens.motion.easing)) {
    motionVars.push(`  --ease-${key}: ${item.value};`);
  }

  const fontVars = [
    `  --font-display: "${tokens.typography.fontFamily.display.value}", ui-serif, Georgia, serif;`,
    `  --font-body: "${tokens.typography.fontFamily.body.value}", -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif;`,
    `  --font-mono: "${tokens.typography.fontFamily.mono.value}", SFMono-Regular, Menlo, Monaco, Consolas, monospace;`,
  ];

  return `/* Generated by scripts/tokens/build.mjs · Do not edit manually */

:root, [data-theme="dark"] {
  color-scheme: dark;

  /* Color tokens - Dark */
${darkVars.join('\n')}

  /* Semantic Aliases for Web */
  --color-paper: var(--bg-canvas);
  --color-paper-2: var(--bg-surface);
  --color-paper-3: var(--bg-surface-raised);
  --color-ink: var(--text-primary);
  --color-ink-2: var(--text-secondary);
  --color-muted: var(--text-muted);
  --color-rule: var(--border-subtle);
  --color-rule-2: var(--border-strong);
  --color-accent: var(--accent-fill);
  --color-accent-ink: var(--accent-on-fill);
  --color-accent-2: var(--accent-secondary);
  --color-live: var(--status-live);
  --color-focus: var(--focus-ring);
  --color-error: var(--status-error);
  --color-success: var(--status-success);

  /* Spacing */
${spaceVars.join('\n')}

  /* Radii */
${radiusVars.join('\n')}

  /* Motion */
${motionVars.join('\n')}

  /* Fonts */
${fontVars.join('\n')}
}

[data-theme="light"] {
  color-scheme: light;

  /* Color tokens - Light */
${lightVars.join('\n')}
}
`;
}

// -------------------------------------------------------------
// 2. Swift Generator
// -------------------------------------------------------------
function generateSwift(tokens) {
  const colors = flattenColors(tokens.color);

  const hexDecls = [];
  const staticSwiftUIDecls = [];
  const dynamicSwiftUIDecls = [];

  for (const c of colors) {
    const pascal = toPascalCase(c.semanticName);
    const camel = toCamelCase(c.semanticName);

    hexDecls.push(`        public static let ${camel}DarkHex = "${c.dark.hex}"`);
    hexDecls.push(`        public static let ${camel}LightHex = "${c.light.hex}"`);

    const dP = c.dark.parsed;
    const lP = c.light.parsed;

    staticSwiftUIDecls.push(
      `        public static let ${camel}Dark = Color(red: ${dP.r}/255.0, green: ${dP.g}/255.0, blue: ${dP.b}/255.0, opacity: ${dP.a})`
    );
    staticSwiftUIDecls.push(
      `        public static let ${camel}Light = Color(red: ${lP.r}/255.0, green: ${lP.g}/255.0, blue: ${lP.b}/255.0, opacity: ${lP.a})`
    );

    dynamicSwiftUIDecls.push(`        /// ${c.description}
        public static let ${camel} = Color(nsColor: NSColor(name: nil, dynamicProvider: { appearance in
            appearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
                ? NSColor(srgbRed: ${dP.r}/255.0, green: ${dP.g}/255.0, blue: ${dP.b}/255.0, alpha: ${dP.a})
                : NSColor(srgbRed: ${lP.r}/255.0, green: ${lP.g}/255.0, blue: ${lP.b}/255.0, alpha: ${lP.a})
        }))`);
  }

  const spacingDecls = [];
  for (const [key, item] of Object.entries(tokens.spacing)) {
    spacingDecls.push(`        public static let ${key}: CGFloat = ${item.value}`);
  }

  const radiusDecls = [];
  for (const [key, item] of Object.entries(tokens.radius)) {
    radiusDecls.push(`        public static let ${key}: CGFloat = ${item.value}`);
  }

  const motionDecls = [];
  for (const [key, item] of Object.entries(tokens.motion.duration)) {
    const sec = (item.value / 1000).toFixed(2);
    motionDecls.push(`        public static let dur${toPascalCase(key)}: Double = ${sec}`);
  }

  return `// Generated by scripts/tokens/build.mjs · Do not edit manually

import SwiftUI
import AppKit

public enum SvaramTokens {
    public enum Colors {
        // MARK: - Hex Representations
${hexDecls.join('\n')}

        // MARK: - Static Theme Colors
${staticSwiftUIDecls.join('\n')}

        // MARK: - Dynamic Adaptive Colors
${dynamicSwiftUIDecls.join('\n\n')}
    }

    public enum Spacing {
${spacingDecls.join('\n')}
    }

    public enum Radius {
${radiusDecls.join('\n')}
    }

    public enum Motion {
${motionDecls.join('\n')}
        public static let easeOut = Animation.timingCurve(0.16, 1.0, 0.3, 1.0, duration: 0.22)
        public static let easeIn = Animation.timingCurve(0.7, 0.0, 0.84, 0.0, duration: 0.22)
    }
}
`;
}

// -------------------------------------------------------------
// 3. Kotlin Generator
// -------------------------------------------------------------
function generateKotlin(tokens) {
  const colors = flattenColors(tokens.color);

  function toComposeColorHex(parsed) {
    const alphaInt = Math.round(parsed.a * 255);
    const aHex = alphaInt.toString(16).padStart(2, '0').toUpperCase();
    const rHex = parsed.r.toString(16).padStart(2, '0').toUpperCase();
    const gHex = parsed.g.toString(16).padStart(2, '0').toUpperCase();
    const bHex = parsed.b.toString(16).padStart(2, '0').toUpperCase();
    return `0x${aHex}${rHex}${gHex}${bHex}`;
  }

  const colorDecls = [];
  for (const c of colors) {
    const pascal = toPascalCase(c.semanticName);
    const darkVal = toComposeColorHex(c.dark.parsed);
    const lightVal = toComposeColorHex(c.light.parsed);
    colorDecls.push(`        // ${c.description}`);
    colorDecls.push(`        val ${pascal}Dark = Color(${darkVal})`);
    colorDecls.push(`        val ${pascal}Light = Color(${lightVal})`);
  }

  const spacingDecls = [];
  for (const [key, item] of Object.entries(tokens.spacing)) {
    spacingDecls.push(`        val ${toPascalCase(key)}: Dp = ${item.value}.dp`);
  }

  const radiusDecls = [];
  for (const [key, item] of Object.entries(tokens.radius)) {
    radiusDecls.push(`        val ${toPascalCase(key)}: Dp = ${item.value}.dp`);
  }

  const motionDecls = [];
  for (const [key, item] of Object.entries(tokens.motion.duration)) {
    motionDecls.push(`        const val Dur${toPascalCase(key)}: Int = ${item.value}`);
  }

  return `// Generated by scripts/tokens/build.mjs · Do not edit manually

package com.deepakganapathi.svaram.ui.theme

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp

object SvaramTokens {
    object Colors {
${colorDecls.join('\n')}
    }

    object Spacing {
${spacingDecls.join('\n')}
    }

    object Radius {
${radiusDecls.join('\n')}
    }

    object Motion {
${motionDecls.join('\n')}
    }
}
`;
}

// -------------------------------------------------------------
// 4. XAML Generator
// -------------------------------------------------------------
function generateXAML(tokens) {
  const colors = flattenColors(tokens.color);

  function toXamlColorHex(parsed) {
    const alphaInt = Math.round(parsed.a * 255);
    const aHex = alphaInt.toString(16).padStart(2, '0').toUpperCase();
    const rHex = parsed.r.toString(16).padStart(2, '0').toUpperCase();
    const gHex = parsed.g.toString(16).padStart(2, '0').toUpperCase();
    const bHex = parsed.b.toString(16).padStart(2, '0').toUpperCase();
    return `#${aHex}${rHex}${gHex}${bHex}`;
  }

  const colorNodes = [];
  for (const c of colors) {
    const pascal = toPascalCase(c.semanticName);
    const darkHex = toXamlColorHex(c.dark.parsed);
    const lightHex = toXamlColorHex(c.light.parsed);

    colorNodes.push(`    <!-- ${c.description} -->`);
    colorNodes.push(`    <Color x:Key="${pascal}Dark">${darkHex}</Color>`);
    colorNodes.push(`    <SolidColorBrush x:Key="${pascal}DarkBrush" Color="{StaticResource ${pascal}Dark}" />`);
    colorNodes.push(`    <Color x:Key="${pascal}Light">${lightHex}</Color>`);
    colorNodes.push(`    <SolidColorBrush x:Key="${pascal}LightBrush" Color="{StaticResource ${pascal}Light}" />`);
  }

  const radiusNodes = [];
  for (const [key, item] of Object.entries(tokens.radius)) {
    radiusNodes.push(`    <CornerRadius x:Key="Radius${toPascalCase(key)}">${item.value}</CornerRadius>`);
  }

  const spacingNodes = [];
  for (const [key, item] of Object.entries(tokens.spacing)) {
    spacingNodes.push(`    <sys:Double x:Key="${toPascalCase(key)}">${item.value}</sys:Double>`);
  }

  const motionNodes = [];
  for (const [key, item] of Object.entries(tokens.motion.duration)) {
    motionNodes.push(`    <sys:Int32 x:Key="Dur${toPascalCase(key)}">${item.value}</sys:Int32>`);
  }

  return `<!-- Generated by scripts/tokens/build.mjs · Do not edit manually -->
<ResourceDictionary
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:sys="clr-namespace:System;assembly=mscorlib">

    <!-- Color definitions -->
${colorNodes.join('\n')}

    <!-- Corner Radii -->
${radiusNodes.join('\n')}

    <!-- Spacing -->
${spacingNodes.join('\n')}

    <!-- Motion (milliseconds) -->
${motionNodes.join('\n')}
</ResourceDictionary>
`;
}

// -------------------------------------------------------------
// Main execution
// -------------------------------------------------------------
function main() {
  const isCheck = process.argv.includes('--check');

  if (!fs.existsSync(TOKENS_PATH)) {
    console.error(`Error: Tokens file not found at ${TOKENS_PATH}`);
    process.exit(1);
  }

  const rawJson = fs.readFileSync(TOKENS_PATH, 'utf-8');
  let tokens;
  try {
    tokens = JSON.parse(rawJson);
  } catch (err) {
    console.error(`Error: Failed to parse ${TOKENS_PATH}:`, err.message);
    process.exit(1);
  }

  const outputs = {
    css: generateCSS(tokens),
    swift: generateSwift(tokens),
    kotlin: generateKotlin(tokens),
    xaml: generateXAML(tokens),
  };

  if (isCheck) {
    let stale = false;
    for (const [key, targetPath] of Object.entries(TARGETS)) {
      if (!fs.existsSync(targetPath)) {
        console.error(`[STALE] Target file does not exist: ${path.relative(ROOT, targetPath)}`);
        stale = true;
        continue;
      }
      const existing = fs.readFileSync(targetPath, 'utf-8');
      if (existing !== outputs[key]) {
        console.error(`[STALE] Target file is out of date: ${path.relative(ROOT, targetPath)}`);
        stale = true;
      }
    }

    if (stale) {
      console.error('\nRun `node scripts/tokens/build.mjs` to re-generate stale tokens.');
      process.exit(1);
    } else {
      console.log('✓ All design token artifacts are up to date.');
      process.exit(0);
    }
  }

  // Write files
  for (const [key, targetPath] of Object.entries(TARGETS)) {
    fs.mkdirSync(path.dirname(targetPath), { recursive: true });
    fs.writeFileSync(targetPath, outputs[key], 'utf-8');
    console.log(`✓ Wrote ${path.relative(ROOT, targetPath)}`);
  }
}

main();
