#!/usr/bin/env node

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const ROOT = path.resolve(__dirname, '../..');
const ICONS_DIR = path.join(ROOT, 'design/icons');
const TOKENS_PATH = path.join(ROOT, 'design/tokens.json');

// Master 24x24 single-stroke geometric SVG icon specs (Lucide-aligned pure Bezier/line primitives).
// Strictly matches design system rule: 1.85px stroke, round caps & joins, zero emojis, 1:1 macOS/Windows/Android parity.
const SVG_SPECS = {
  // Navigation & Top Command Bar
  'mic': `<rect x="9" y="2" width="6" height="11" rx="3"/><path d="M19 10v2c0 3.866-3.134 7-7 7s-7-3.134-7-7v-2"/><line x1="12" y1="19" x2="12" y2="22"/><line x1="8" y1="22" x2="16" y2="22"/>`,
  'history': `<path d="M3 12c0 4.97 4.03 9 9 9s9-4.03 9-9-4.03-9-9-9c-2.5 0-4.78 1.02-6.42 2.68L3 8"/><polyline points="3 3 3 8 8 8"/><polyline points="12 7 12 12 15 14"/>`,
  'book': `<path d="M2 4h6c2.21 0 4 1.79 4 4v12c0-1.66-1.34-3-3-3H2V4Z"/><path d="M22 4h-6c-2.21 0-4 1.79-4 4v12c0-1.66 1.34-3 3-3h7V4Z"/>`,
  'sliders': `<line x1="21" y1="4" x2="14" y2="4"/><line x1="10" y1="4" x2="3" y2="4"/><line x1="21" y1="12" x2="12" y2="12"/><line x1="8" y1="12" x2="3" y2="12"/><line x1="21" y1="20" x2="16" y2="20"/><line x1="12" y1="20" x2="3" y2="20"/><line x1="14" y1="2" x2="14" y2="6"/><line x1="8" y1="10" x2="8" y2="14"/><line x1="16" y1="18" x2="16" y2="22"/>`,
  'help': `<circle cx="12" cy="12" r="9"/><path d="M9.1 9c.5-1.55 2.05-2.45 3.65-2.05 1.35.35 2.25 1.55 2.25 2.9 0 1.95-3 2.65-3 2.65"/><line x1="12" y1="16.5" x2="12.01" y2="16.5"/>`,

  // 8 Output Modes
  'waveform': `<line x1="3" y1="12" x2="5" y2="12"/><line x1="7" y1="8" x2="7" y2="16"/><line x1="11" y1="4" x2="11" y2="20"/><line x1="15" y1="9" x2="15" y2="15"/><line x1="19" y1="6" x2="19" y2="18"/><line x1="21" y1="12" x2="22" y2="12"/>`,
  'compass': `<circle cx="12" cy="12" r="9"/><polygon points="16.24 7.76 14.12 14.12 7.76 16.24 9.88 9.88 16.24 7.76"/>`,
  'terminal': `<rect x="3" y="4" width="18" height="16" rx="2"/><polyline points="7 15 10 12 7 9"/><line x1="13" y1="15" x2="17" y2="15"/>`,
  'feather': `<path d="M20.24 12.24c2.34-2.34 2.34-6.14 0-8.48s-6.14-2.34-8.48 0L5 10.5V19h8.5l6.74-6.76Z"/><line x1="16" y1="8" x2="2" y2="22"/><line x1="17.5" y1="15" x2="9" y2="15"/>`,
  'list': `<line x1="8" y1="6" x2="21" y2="6"/><line x1="8" y1="12" x2="21" y2="12"/><line x1="8" y1="18" x2="21" y2="18"/><line x1="3" y1="6" x2="3.01" y2="6"/><line x1="3" y1="12" x2="3.01" y2="12"/><line x1="3" y1="18" x2="3.01" y2="18"/>`,
  'briefcase': `<rect x="2" y="7" width="20" height="14" rx="2"/><path d="M16 21V5c0-1.1-.9-2-2-2h-4c-1.1 0-2 .9-2 2v16"/>`,
  'compress': `<polyline points="4 14 10 14 10 20"/><polyline points="20 10 14 10 14 4"/><line x1="14" y1="10" x2="21" y2="3"/><line x1="3" y1="21" x2="10" y2="14"/>`,
  'expand': `<line x1="3" y1="6" x2="21" y2="6"/><line x1="3" y1="10" x2="17" y2="10"/><line x1="3" y1="14" x2="21" y2="14"/><line x1="3" y1="18" x2="14" y2="18"/>`,

  // Actions, Chrome & Status
  'stop': `<rect x="6" y="6" width="12" height="12" rx="2"/>`,
  'check': `<polyline points="20 6 9 17 4 12"/>`,
  'close': `<line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/>`,
  'copy': `<rect x="9" y="9" width="12" height="12" rx="2"/><path d="M5 15H4c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h9c1.1 0 2 .9 2 2v1"/>`,
  'clipboard': `<rect x="8" y="2" width="8" height="4" rx="1"/><path d="M16 4h2c1.1 0 2 .9 2 2v14c0 1.1-.9 2-2 2H6c-1.1 0-2-.9-2-2V6c0-1.1.9-2 2-2h2"/>`,
  'mic-plus': `<rect x="6" y="2" width="6" height="10" rx="3"/><path d="M15 9v2c0 3.31-2.69 6-6 6s-6-2.69-6-6V9"/><line x1="9" y1="17" x2="9" y2="21"/><line x1="19" y1="3" x2="19" y2="9"/><line x1="16" y1="6" x2="22" y2="6"/>`,
  'trash': `<polyline points="3 6 5 6 21 6"/><path d="M19 6v14c0 1.1-.9 2-2 2H7c-1.1 0-2-.9-2-2V6m3 0V4c0-1.1.9-2 2-2h4c1.1 0 2 .9 2 2v2"/>`,
  'search': `<circle cx="11" cy="11" r="7"/><line x1="21" y1="21" x2="16.65" y2="16.65"/>`,
  'plus': `<line x1="12" y1="5" x2="12" y2="19"/><line x1="5" y1="12" x2="19" y2="12"/>`,
  'keyboard': `<rect x="2" y="4" width="20" height="16" rx="2"/><line x1="6" y1="8" x2="6.01" y2="8"/><line x1="10" y1="8" x2="10.01" y2="8"/><line x1="14" y1="8" x2="14.01" y2="8"/><line x1="18" y1="8" x2="18.01" y2="8"/><line x1="7" y1="16" x2="17" y2="16"/>`,
  'globe': `<circle cx="12" cy="12" r="9"/><line x1="3" y1="12" x2="21" y2="12"/><path d="M12 3c2.5 2.7 3.8 5.8 3.8 9s-1.3 6.3-3.8 9c-2.5-2.7-3.8-5.8-3.8-9s1.3-6.3 3.8-9Z"/>`,
  'shield-check': `<path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10Z"/><polyline points="9 12 11 14 15 10"/>`,
  'alert': `<path d="M10.29 3.86 1.82 18c-.75 1.3.19 2.95 1.71 2.95h16.94c1.52 0 2.46-1.65 1.71-2.95L13.71 3.86c-.76-1.31-2.66-1.31-3.42 0Z"/><line x1="12" y1="9" x2="12" y2="13"/><line x1="12" y1="17" x2="12.01" y2="17"/>`,
  'refresh': `<path d="M3 12c0 4.97 4.03 9 9 9s9-4.03 9-9-4.03-9-9-9c-2.63 0-5 1.13-6.64 2.93L3 8"/><polyline points="3 3 3 8 8 8"/>`,
  'chevron-down': `<polyline points="6 9 12 15 18 9"/>`,
  'external': `<line x1="7" y1="17" x2="17" y2="7"/><polyline points="7 7 17 7 17 17"/>`,
  'pill': `<rect x="2" y="7" width="20" height="10" rx="5"/><line x1="7" y1="11" x2="7" y2="13"/><line x1="10.5" y1="10" x2="10.5" y2="14"/><line x1="14" y1="10.5" x2="14" y2="13.5"/><line x1="17.5" y1="11" x2="17.5" y2="13"/>`,
  'bolt': `<polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"/>`
};

// Parse simple SVG child elements -> array of ops [{type:'M'|'L'|'C'|'Z', pts:[...]}]
function numAttr(attrs, key, def = 0) {
  const m = new RegExp(`\\b${key}="([^"]+)"`).exec(attrs);
  return m ? parseFloat(m[1]) : def;
}

function strAttr(attrs, key) {
  const m = new RegExp(`\\b${key}="([^"]+)"`).exec(attrs);
  return m ? m[1] : '';
}

function tokenizePath(d) {
  const tokens = d.match(/[a-zA-Z]|[-+]?(?:\d*\.\d+|\d+\.?)(?:[eE][-+]?\d+)?/g) || [];
  const ops = [];
  let i = 0;
  let cmd = '';
  let cx = 0, cy = 0, sx = 0, sy = 0;

  const isCmd = t => /^[a-zA-Z]$/.test(t);
  const nextNum = () => parseFloat(tokens[i++]);

  while (i < tokens.length) {
    if (isCmd(tokens[i])) {
      cmd = tokens[i++];
    } else if (!cmd) {
      break;
    }

    switch (cmd) {
      case 'M': {
        cx = nextNum(); cy = nextNum(); sx = cx; sy = cy;
        ops.push({ type: 'M', pts: [cx, cy] });
        cmd = 'L';
        break;
      }
      case 'm': {
        cx += nextNum(); cy += nextNum(); sx = cx; sy = cy;
        ops.push({ type: 'M', pts: [cx, cy] });
        cmd = 'l';
        break;
      }
      case 'L': {
        cx = nextNum(); cy = nextNum();
        ops.push({ type: 'L', pts: [cx, cy] });
        break;
      }
      case 'l': {
        cx += nextNum(); cy += nextNum();
        ops.push({ type: 'L', pts: [cx, cy] });
        break;
      }
      case 'H': {
        cx = nextNum();
        ops.push({ type: 'L', pts: [cx, cy] });
        break;
      }
      case 'h': {
        cx += nextNum();
        ops.push({ type: 'L', pts: [cx, cy] });
        break;
      }
      case 'V': {
        cy = nextNum();
        ops.push({ type: 'L', pts: [cx, cy] });
        break;
      }
      case 'v': {
        cy += nextNum();
        ops.push({ type: 'L', pts: [cx, cy] });
        break;
      }
      case 'C': {
        const x1 = nextNum(), y1 = nextNum(), x2 = nextNum(), y2 = nextNum(), x = nextNum(), y = nextNum();
        ops.push({ type: 'C', pts: [x1, y1, x2, y2, x, y] });
        cx = x; cy = y;
        break;
      }
      case 'c': {
        const x1 = cx + nextNum(), y1 = cy + nextNum(), x2 = cx + nextNum(), y2 = cy + nextNum(), x = cx + nextNum(), y = cy + nextNum();
        ops.push({ type: 'C', pts: [x1, y1, x2, y2, x, y] });
        cx = x; cy = y;
        break;
      }
      case 's': {
        // Reflected control point approximation from previous C
        const prev = ops[ops.length - 1];
        const rx = prev && prev.type === 'C' ? 2 * cx - prev.pts[2] : cx;
        const ry = prev && prev.type === 'C' ? 2 * cy - prev.pts[3] : cy;
        const x2 = cx + nextNum(), y2 = cy + nextNum(), x = cx + nextNum(), y = cy + nextNum();
        ops.push({ type: 'C', pts: [rx, ry, x2, y2, x, y] });
        cx = x; cy = y;
        break;
      }
      case 'S': {
        const prev = ops[ops.length - 1];
        const rx = prev && prev.type === 'C' ? 2 * cx - prev.pts[2] : cx;
        const ry = prev && prev.type === 'C' ? 2 * cy - prev.pts[3] : cy;
        const x2 = nextNum(), y2 = nextNum(), x = nextNum(), y = nextNum();
        ops.push({ type: 'C', pts: [rx, ry, x2, y2, x, y] });
        cx = x; cy = y;
        break;
      }
      case 'Z':
      case 'z': {
        ops.push({ type: 'Z', pts: [] });
        cx = sx; cy = sy;
        cmd = '';
        break;
      }
      default:
        throw new Error(`Unsupported SVG path command "${cmd}" in "${d}"`);
    }
  }
  return ops;
}

function roundedRectOps(x, y, w, h, rx) {
  const r = Math.min(rx, w / 2, h / 2);
  if (r <= 0.001) {
    return [
      { type: 'M', pts: [x, y] },
      { type: 'L', pts: [x + w, y] },
      { type: 'L', pts: [x + w, y + h] },
      { type: 'L', pts: [x, y + h] },
      { type: 'Z', pts: [] }
    ];
  }
  const k = 0.5522847498 * r;
  return [
    { type: 'M', pts: [x + r, y] },
    { type: 'L', pts: [x + w - r, y] },
    { type: 'C', pts: [x + w - r + k, y, x + w, y + r - k, x + w, y + r] },
    { type: 'L', pts: [x + w, y + h - r] },
    { type: 'C', pts: [x + w, y + h - r + k, x + w - r + k, y + h, x + w - r, y + h] },
    { type: 'L', pts: [x + r, y + h] },
    { type: 'C', pts: [x + r - k, y + h, x, y + h - r + k, x, y + h - r] },
    { type: 'L', pts: [x, y + r] },
    { type: 'C', pts: [x, y + r - k, x + r - k, y, x + r, y] },
    { type: 'Z', pts: [] }
  ];
}

function circleOps(cx, cy, r) {
  const k = 0.5522847498 * r;
  return [
    { type: 'M', pts: [cx, cy - r] },
    { type: 'C', pts: [cx + k, cy - r, cx + r, cy - k, cx + r, cy] },
    { type: 'C', pts: [cx + r, cy + k, cx + k, cy + r, cx, cy + r] },
    { type: 'C', pts: [cx - k, cy + r, cx - r, cy + k, cx - r, cy] },
    { type: 'C', pts: [cx - r, cy - k, cx - k, cy - r, cx, cy - r] },
    { type: 'Z', pts: [] }
  ];
}

function parseSvgBody(body) {
  const ops = [];
  const tagRegex = /<(path|rect|circle|line|polyline|polygon)\b([^>]*)\/>/g;
  let match;
  while ((match = tagRegex.exec(body)) !== null) {
    const [, tag, attrs] = match;
    if (tag === 'path') {
      ops.push(...tokenizePath(strAttr(attrs, 'd')));
    } else if (tag === 'rect') {
      ops.push(...roundedRectOps(numAttr(attrs, 'x'), numAttr(attrs, 'y'), numAttr(attrs, 'width'), numAttr(attrs, 'height'), numAttr(attrs, 'rx', 0)));
    } else if (tag === 'circle') {
      ops.push(...circleOps(numAttr(attrs, 'cx'), numAttr(attrs, 'cy'), numAttr(attrs, 'r')));
    } else if (tag === 'line') {
      ops.push({ type: 'M', pts: [numAttr(attrs, 'x1'), numAttr(attrs, 'y1')] });
      ops.push({ type: 'L', pts: [numAttr(attrs, 'x2'), numAttr(attrs, 'y2')] });
    } else if (tag === 'polyline' || tag === 'polygon') {
      const nums = strAttr(attrs, 'points').trim().split(/[\s,]+/).map(parseFloat);
      for (let idx = 0; idx + 1 < nums.length; idx += 2) {
        ops.push({ type: idx === 0 ? 'M' : 'L', pts: [nums[idx], nums[idx + 1]] });
      }
      if (tag === 'polygon') ops.push({ type: 'Z', pts: [] });
    }
  }
  return ops;
}

function opsToPathString(ops) {
  const fmt = n => Number(n.toFixed(3));
  return ops.map(op => {
    if (op.type === 'Z') return 'Z';
    if (op.type === 'M') return `M ${fmt(op.pts[0])} ${fmt(op.pts[1])}`;
    if (op.type === 'L') return `L ${fmt(op.pts[0])} ${fmt(op.pts[1])}`;
    if (op.type === 'C') return `C ${op.pts.map(fmt).join(' ')}`;
    return '';
  }).join(' ');
}

function ensureSvgFiles(checkMode) {
  if (!fs.existsSync(ICONS_DIR)) fs.mkdirSync(ICONS_DIR, { recursive: true });
  for (const [name, body] of Object.entries(SVG_SPECS)) {
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.85" stroke-linecap="round" stroke-linejoin="round">\n  ${body}\n</svg>\n`;
    const file = path.join(ICONS_DIR, `${name}.svg`);
    if (checkMode) {
      if (!fs.existsSync(file) || fs.readFileSync(file, 'utf8').replace(/\r\n/g, '\n') !== svg.replace(/\r\n/g, '\n')) {
        throw new Error(`Stale or missing SVG icon master: ${file}`);
      }
    } else {
      fs.writeFileSync(file, svg, 'utf8');
    }
  }
}

function toCamel(s) {
  return s.replace(/-([a-z0-9])/g, (_, c) => c.toUpperCase());
}

function toPascal(s) {
  const c = toCamel(s);
  return c.charAt(0).toUpperCase() + c.slice(1);
}

function hexToRgbTuple(hex) {
  const h = hex.replace('#', '');
  const r = parseInt(h.slice(0, 2), 16) / 255;
  const g = parseInt(h.slice(2, 4), 16) / 255;
  const b = parseInt(h.slice(4, 6), 16) / 255;
  const a = h.length === 8 ? parseInt(h.slice(6, 8), 16) / 255 : 1.0;
  return { r: r.toFixed(4), g: g.toFixed(4), b: b.toFixed(4), a: a.toFixed(4) };
}

function flattenColors(obj, prefix = []) {
  let out = [];
  for (const [k, v] of Object.entries(obj)) {
    if (typeof v === 'string') {
      out.push({ key: [...prefix, k].join('.'), swiftName: toCamel([...prefix, k].join('-')), pascalName: toPascal([...prefix, k].join('-')), hex: v });
    } else {
      out.push(...flattenColors(v, [...prefix, k]));
    }
  }
  return out;
}

function generateSwiftTokens(tokens) {
  const colors = flattenColors(tokens.color);
  const colorLines = colors.map(c => {
    const { r, g, b, a } = hexToRgbTuple(c.hex);
    return `    public static let ${c.swiftName} = Color(red: ${r}, green: ${g}, blue: ${b}, opacity: ${a}) // ${c.hex}`;
  }).join('\n');

  const nsColorLines = colors.map(c => {
    const { r, g, b, a } = hexToRgbTuple(c.hex);
    return `    public static let ns${c.pascalName} = NSColor(srgbRed: ${r}, green: ${g}, blue: ${b}, alpha: ${a})`;
  }).join('\n');

  return `// GENERATED FILE - DO NOT EDIT BY HAND
// Source: design/tokens.json via scripts/design/build.mjs

import SwiftUI
import AppKit
import CoreText

public enum SvaramTokens {
    // MARK: - Colors
${colorLines}

    // MARK: - AppKit Colors
${nsColorLines}

    // MARK: - Radii
    public static let cardRadius: CGFloat = ${tokens.radius.card}
    public static let controlRadius: CGFloat = ${tokens.radius.control}
    public static let compactRadius: CGFloat = ${tokens.radius.compact}
    public static let pillRadius: CGFloat = ${tokens.radius.pill}
    public static let iconStrokeWidth: CGFloat = ${tokens.icon.strokeWidth}

    // MARK: - Spacing
    public static let spaceXs: CGFloat = ${tokens.spacing.xs}
    public static let spaceSm: CGFloat = ${tokens.spacing.sm}
    public static let spaceMd: CGFloat = ${tokens.spacing.md}
    public static let spaceLg: CGFloat = ${tokens.spacing.lg}
    public static let spaceXl: CGFloat = ${tokens.spacing.xl}
    public static let spaceXxl: CGFloat = ${tokens.spacing.xxl}
}

private final class SvaramResourceAnchor {}

public enum SvaramFonts {
    private static var registered = false

    private static var candidateBundles: [Bundle] {
        var list: [Bundle] = [Bundle.main, Bundle(for: SvaramResourceAnchor.self)]
        if let execDir = Bundle.main.executableURL?.deletingLastPathComponent() {
            let sidecar = execDir.appendingPathComponent("Svaram_SvaramCore.bundle")
            if let b = Bundle(url: sidecar) {
                list.append(b)
            }
        }
        if let resDir = Bundle.main.resourceURL {
            let nested = resDir.appendingPathComponent("Svaram_SvaramCore.bundle")
            if let b = Bundle(url: nested) {
                list.append(b)
            }
        }
        return list
    }

    public static func registerBundledFonts() {
        guard !registered else { return }
        registered = true

        let fileNames = [
            "PlusJakartaSans-Regular",
            "PlusJakartaSans-Medium",
            "PlusJakartaSans-SemiBold",
            "PlusJakartaSans-Bold",
            "JetBrainsMono-Regular",
            "JetBrainsMono-Medium",
            "JetBrainsMono-SemiBold"
        ]

        for bundle in candidateBundles {
            for name in fileNames {
                let candidate = bundle.url(forResource: name, withExtension: "ttf", subdirectory: "Resources/Fonts")
                    ?? bundle.url(forResource: name, withExtension: "ttf", subdirectory: "Fonts")
                    ?? bundle.url(forResource: name, withExtension: "ttf")
                if let url = candidate {
                    CTFontManagerRegisterFontsForURL(url as CFURL, .process, nil)
                }
            }
        }
    }

    public static func sans(_ size: CGFloat, weight: Font.Weight = .regular) -> Font {
        registerBundledFonts()
        let psName: String
        switch weight {
        case .bold, .heavy, .black:
            psName = "PlusJakartaSans-Bold"
        case .semibold:
            psName = "PlusJakartaSans-SemiBold"
        case .medium:
            psName = "PlusJakartaSans-Medium"
        default:
            psName = "PlusJakartaSans-Regular"
        }
        if NSFont(name: psName, size: size) != nil {
            return .custom(psName, size: size)
        }
        return .system(size: size, weight: weight, design: .default)
    }

    public static func mono(_ size: CGFloat, weight: Font.Weight = .regular) -> Font {
        registerBundledFonts()
        let psName: String
        switch weight {
        case .semibold, .bold:
            psName = "JetBrainsMono-SemiBold"
        case .medium:
            psName = "JetBrainsMono-Medium"
        default:
            psName = "JetBrainsMono-Regular"
        }
        if NSFont(name: psName, size: size) != nil {
            return .custom(psName, size: size)
        }
        return .system(size: size, weight: weight, design: .monospaced)
    }
}
`;
}

function generateSwiftIcons(parsedIcons) {
  const enumCases = Object.keys(parsedIcons).map(k => `    case ${toCamel(k)} = "${k}"`).join('\n');
  const opCases = Object.entries(parsedIcons).map(([name, ops]) => {
    const swiftOps = ops.map(op => {
      if (op.type === 'Z') return '                .close';
      if (op.type === 'M') return `                .move(${op.pts[0].toFixed(3)}, ${op.pts[1].toFixed(3)})`;
      if (op.type === 'L') return `                .line(${op.pts[0].toFixed(3)}, ${op.pts[1].toFixed(3)})`;
      if (op.type === 'C') return `                .curve(${op.pts.map(n => n.toFixed(3)).join(', ')})`;
      return '';
    }).join(',\n');
    return `        case .${toCamel(name)}:\n            return [\n${swiftOps}\n            ]`;
  }).join('\n');

  return `// GENERATED FILE - DO NOT EDIT BY HAND
// Source: design/icons/*.svg via scripts/design/build.mjs

import SwiftUI

public enum SvaramPathOp: Sendable {
    case move(CGFloat, CGFloat)
    case line(CGFloat, CGFloat)
    case curve(CGFloat, CGFloat, CGFloat, CGFloat, CGFloat, CGFloat)
    case close
}

public enum SvaramIconName: String, CaseIterable, Sendable {
${enumCases}

    public var operations: [SvaramPathOp] {
        switch self {
${opCases}
        }
    }
}

public struct SvaramIconShape: Shape {
    public let ops: [SvaramPathOp]

    public init(ops: [SvaramPathOp]) {
        self.ops = ops
    }

    public func path(in rect: CGRect) -> Path {
        let side = min(rect.width, rect.height)
        let scale = side / 24.0
        let ox = rect.minX + (rect.width - side) / 2.0
        let oy = rect.minY + (rect.height - side) / 2.0

        var p = Path()
        for op in ops {
            switch op {
            case .move(let x, let y):
                p.move(to: CGPoint(x: ox + x * scale, y: oy + y * scale))
            case .line(let x, let y):
                p.addLine(to: CGPoint(x: ox + x * scale, y: oy + y * scale))
            case .curve(let x1, let y1, let x2, let y2, let x, let y):
                p.addCurve(
                    to: CGPoint(x: ox + x * scale, y: oy + y * scale),
                    control1: CGPoint(x: ox + x1 * scale, y: oy + y1 * scale),
                    control2: CGPoint(x: ox + x2 * scale, y: oy + y2 * scale)
                )
            case .close:
                p.closeSubpath()
            }
        }
        return p
    }
}

public struct SvaramIcon: View {
    public let name: SvaramIconName
    public var size: CGFloat
    public var lineWidth: CGFloat

    public init(_ name: SvaramIconName, size: CGFloat = 15, lineWidth: CGFloat = 1.85) {
        self.name = name
        self.size = size
        self.lineWidth = lineWidth
    }

    public var body: some View {
        SvaramIconShape(ops: name.operations)
            .stroke(
                style: StrokeStyle(
                    lineWidth: lineWidth,
                    lineCap: .round,
                    lineJoin: .round
                )
            )
            .frame(width: size, height: size)
    }
}
`;
}

function generateWindowsTokens(tokens) {
  const colors = flattenColors(tokens.color);
  const resLines = colors.map(c =>
    `    <Color x:Key="Color${c.pascalName}">${c.hex}</Color>\n    <SolidColorBrush x:Key="Brush${c.pascalName}" Color="{StaticResource Color${c.pascalName}}"/>`
  ).join('\n');

  return `<!-- GENERATED FILE - DO NOT EDIT BY HAND -->
<!-- Source: design/tokens.json via scripts/design/build.mjs -->
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    xmlns:sys="clr-namespace:System;assembly=System.Runtime">
${resLines}

    <CornerRadius x:Key="RadiusCard">${tokens.radius.card}</CornerRadius>
    <CornerRadius x:Key="RadiusControl">${tokens.radius.control}</CornerRadius>
    <CornerRadius x:Key="RadiusCompact">${tokens.radius.compact}</CornerRadius>
    <CornerRadius x:Key="RadiusPill">${tokens.radius.pill}</CornerRadius>

    <sys:Double x:Key="SpaceXs">${tokens.spacing.xs}</sys:Double>
    <sys:Double x:Key="SpaceSm">${tokens.spacing.sm}</sys:Double>
    <sys:Double x:Key="SpaceMd">${tokens.spacing.md}</sys:Double>
    <sys:Double x:Key="SpaceLg">${tokens.spacing.lg}</sys:Double>
    <sys:Double x:Key="SpaceXl">${tokens.spacing.xl}</sys:Double>
    <sys:Double x:Key="SpaceXxl">${tokens.spacing.xxl}</sys:Double>
    <sys:Double x:Key="IconStrokeWidth">${tokens.icon.strokeWidth}</sys:Double>

    <FontFamily x:Key="FontSans">/Assets/Fonts/#${tokens.typography.sans}, Segoe UI Variable Text, sans-serif</FontFamily>
    <FontFamily x:Key="FontMono">/Assets/Fonts/#${tokens.typography.mono}, Consolas, monospace</FontFamily>
</ResourceDictionary>
`;
}

function generateWindowsIcons(parsedIcons) {
  const geomLines = Object.entries(parsedIcons).map(([name, ops]) => {
    const d = opsToPathString(ops);
    return `    <Geometry x:Key="Icon${toPascal(name)}">${d}</Geometry>`;
  }).join('\n');

  return `<!-- GENERATED FILE - DO NOT EDIT BY HAND -->
<!-- Source: design/icons/*.svg via scripts/design/build.mjs -->
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <!-- Usage: <Path Data="{StaticResource IconMic}" Stroke="{DynamicResource BrushTextPrimary}" StrokeThickness="1.85" StrokeStartLineCap="Round" StrokeEndLineCap="Round" StrokeLineJoin="Round" Width="16" Height="16" Stretch="Uniform"/> -->
${geomLines}
</ResourceDictionary>
`;
}

function generateAndroidTokens(tokens) {
  const colors = flattenColors(tokens.color);
  const colorLines = colors.map(c => {
    const clean = c.hex.replace('#', '');
    const argb = clean.length === 8 ? clean.slice(6, 8) + clean.slice(0, 6) : 'FF' + clean;
    return `    val ${c.swiftName} = Color(0x${argb.toUpperCase()})`;
  }).join('\n');

  return `// GENERATED FILE - DO NOT EDIT BY HAND
// Source: design/tokens.json via scripts/design/build.mjs

package com.deepakganapathi.svaram.ui.theme

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp

object SvaramColors {
${colorLines}
}

object SvaramRadii {
    val card = ${tokens.radius.card}.dp
    val control = ${tokens.radius.control}.dp
    val compact = ${tokens.radius.compact}.dp
    val pill = ${tokens.radius.pill}.dp
}

object SvaramSpacing {
    val xs = ${tokens.spacing.xs}.dp
    val sm = ${tokens.spacing.sm}.dp
    val md = ${tokens.spacing.md}.dp
    val lg = ${tokens.spacing.lg}.dp
    val xl = ${tokens.spacing.xl}.dp
    val xxl = ${tokens.spacing.xxl}.dp
}

object SvaramTypography {
    const val sansFamily = "${tokens.typography.sans}"
    const val monoFamily = "${tokens.typography.mono}"
    const val regularFont = "${tokens.typography.weights.regular}"
    const val mediumFont = "${tokens.typography.weights.medium}"
    const val semiBoldFont = "${tokens.typography.weights.semiBold}"
    const val boldFont = "${tokens.typography.weights.bold}"
    const val monoRegularFont = "${tokens.typography.weights.monoRegular}"
    const val monoMediumFont = "${tokens.typography.weights.monoMedium}"
    const val monoSemiBoldFont = "${tokens.typography.weights.monoSemiBold}"
    const val iconStrokeWidthDp = ${tokens.icon.strokeWidth}f
}
`;
}

function generateAndroidIcons(parsedIcons) {
  const entries = Object.entries(parsedIcons).map(([name, ops]) => {
    const cmds = ops.map(op => {
      if (op.type === 'Z') return '                close()';
      if (op.type === 'M') return `                moveTo(${op.pts[0].toFixed(3)}f, ${op.pts[1].toFixed(3)}f)`;
      if (op.type === 'L') return `                lineTo(${op.pts[0].toFixed(3)}f, ${op.pts[1].toFixed(3)}f)`;
      if (op.type === 'C') return `                curveTo(${op.pts.map(n => n.toFixed(3) + 'f').join(', ')})`;
      return '';
    }).join('\n');
    return `    val ${toPascal(name)}: ImageVector by lazy {
        ImageVector.Builder(
            name = "${name}",
            defaultWidth = 24.dp,
            defaultHeight = 24.dp,
            viewportWidth = 24f,
            viewportHeight = 24f
        ).apply {
            path(
                fill = null,
                stroke = SolidColor(Color.Black),
                strokeLineWidth = 1.85f,
                strokeLineCap = StrokeCap.Round,
                strokeLineJoin = StrokeJoin.Round
            ) {
${cmds}
            }
        }.build()
    }`;
  }).join('\n\n');

  return `// GENERATED FILE - DO NOT EDIT BY HAND
// Source: design/icons/*.svg via scripts/design/build.mjs

package com.deepakganapathi.svaram.ui.theme

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.vector.path
import androidx.compose.ui.unit.dp

object SvaramIcons {
${entries}
}
`;
}

function writeOrCheck(filePath, content, checkMode) {
  const dir = path.dirname(filePath);
  if (checkMode) {
    if (!fs.existsSync(filePath)) {
      throw new Error(`Missing generated file: ${path.relative(ROOT, filePath)}`);
    }
    const existing = fs.readFileSync(filePath, 'utf8').replace(/\r\n/g, '\n');
    if (existing !== content.replace(/\r\n/g, '\n')) {
      throw new Error(`Out-of-date generated file: ${path.relative(ROOT, filePath)}. Run node scripts/design/build.mjs`);
    }
  } else {
    fs.mkdirSync(dir, { recursive: true });
    fs.writeFileSync(filePath, content, 'utf8');
  }
}

function main() {
  const checkMode = process.argv.includes('--check');
  ensureSvgFiles(checkMode);

  const tokens = JSON.parse(fs.readFileSync(TOKENS_PATH, 'utf8'));
  const parsedIcons = {};
  for (const name of Object.keys(SVG_SPECS)) {
    const svgText = fs.readFileSync(path.join(ICONS_DIR, `${name}.svg`), 'utf8');
    const ops = parseSvgBody(svgText);
    if (!ops.length) throw new Error(`Parsed 0 vector ops for ${name}`);
    parsedIcons[name] = ops;
  }

  const outputs = [
    [path.join(ROOT, 'macos/Sources/Svaram/Views/Theme/SvaramTokens.swift'), generateSwiftTokens(tokens)],
    [path.join(ROOT, 'macos/Sources/Svaram/Views/Theme/SvaramIcons.swift'), generateSwiftIcons(parsedIcons)],
    [path.join(ROOT, 'design/generated/windows/SvaramTokens.xaml'), generateWindowsTokens(tokens)],
    [path.join(ROOT, 'design/generated/windows/SvaramIcons.xaml'), generateWindowsIcons(parsedIcons)],
    [path.join(ROOT, 'design/generated/android/SvaramTokens.kt'), generateAndroidTokens(tokens)],
    [path.join(ROOT, 'design/generated/android/SvaramIcons.kt'), generateAndroidIcons(parsedIcons)]
  ];

  for (const [target, content] of outputs) {
    writeOrCheck(target, content, checkMode);
  }

  console.log(`${checkMode ? 'Verified' : 'Generated'} ${Object.keys(parsedIcons).length} vector icons and tokens across macOS SwiftUI, Windows WPF XAML, and Android Compose.`);
}

main();
