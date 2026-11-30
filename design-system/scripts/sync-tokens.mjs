#!/usr/bin/env node

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const DESIGN_DIR = path.resolve(__dirname, '..');
const ROOT = path.resolve(DESIGN_DIR, '..');
const ICONS_DIR = path.join(DESIGN_DIR, 'icons');
const TOKENS_PATH = path.join(DESIGN_DIR, 'tokens.json');

// Icons are Lucide originals (ISC, see icons/LICENSE-lucide.txt) stored verbatim in icons/.
// icons/manifest.json maps Svaram's semantic icon names to Lucide file names, so any icon can be
// swapped by editing one line. Stroke width comes from tokens.json (icon.strokeWidth), not the file.
const MANIFEST_PATH = path.join(ICONS_DIR, 'manifest.json');

function loadIconManifest() {
  const manifest = JSON.parse(fs.readFileSync(MANIFEST_PATH, 'utf8'));
  if (!manifest.icons || typeof manifest.icons !== 'object') {
    throw new Error('icons/manifest.json must contain an "icons" object');
  }
  return manifest.icons;
}

// Parse simple SVG child elements -> array of ops [{type:'M'|'L'|'C'|'Z', pts:[...]}]
function numAttr(attrs, key, def = 0) {
  const m = new RegExp(`\\b${key}="([^"]+)"`).exec(attrs);
  return m ? parseFloat(m[1]) : def;
}

function strAttr(attrs, key) {
  const m = new RegExp(`\\b${key}="([^"]+)"`).exec(attrs);
  return m ? m[1] : '';
}

// SVG endpoint arc -> cubic Bezier segments of at most 90 degrees (SVG 1.1 implementation notes F.6).
function arcToCubics(x1, y1, rx, ry, phiDeg, largeArc, sweep, x2, y2) {
  if (rx === 0 || ry === 0 || (x1 === x2 && y1 === y2)) {
    return [{ type: 'L', pts: [x2, y2] }];
  }
  rx = Math.abs(rx); ry = Math.abs(ry);
  const phi = phiDeg * Math.PI / 180;
  const cosPhi = Math.cos(phi), sinPhi = Math.sin(phi);
  const dx = (x1 - x2) / 2, dy = (y1 - y2) / 2;
  const x1p = cosPhi * dx + sinPhi * dy;
  const y1p = -sinPhi * dx + cosPhi * dy;
  const lambda = (x1p * x1p) / (rx * rx) + (y1p * y1p) / (ry * ry);
  if (lambda > 1) { const k = Math.sqrt(lambda); rx *= k; ry *= k; }
  const num = rx * rx * ry * ry - rx * rx * y1p * y1p - ry * ry * x1p * x1p;
  const den = rx * rx * y1p * y1p + ry * ry * x1p * x1p;
  let coef = Math.sqrt(Math.max(0, num / den));
  if (largeArc === sweep) coef = -coef;
  const cxp = coef * (rx * y1p) / ry;
  const cyp = coef * -(ry * x1p) / rx;
  const centerX = cosPhi * cxp - sinPhi * cyp + (x1 + x2) / 2;
  const centerY = sinPhi * cxp + cosPhi * cyp + (y1 + y2) / 2;
  const angle = (ux, uy, vx, vy) => {
    const a = Math.atan2(ux * vy - uy * vx, ux * vx + uy * vy);
    return a;
  };
  const theta1 = angle(1, 0, (x1p - cxp) / rx, (y1p - cyp) / ry);
  let delta = angle((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry);
  if (!sweep && delta > 0) delta -= 2 * Math.PI;
  if (sweep && delta < 0) delta += 2 * Math.PI;
  const segments = Math.max(1, Math.ceil(Math.abs(delta) / (Math.PI / 2) - 1e-9));
  const step = delta / segments;
  const t = 4 / 3 * Math.tan(step / 4);
  const point = th => {
    const ex = rx * Math.cos(th), ey = ry * Math.sin(th);
    return [cosPhi * ex - sinPhi * ey + centerX, sinPhi * ex + cosPhi * ey + centerY];
  };
  const deriv = th => {
    const ex = -rx * Math.sin(th), ey = ry * Math.cos(th);
    return [cosPhi * ex - sinPhi * ey, sinPhi * ex + cosPhi * ey];
  };
  const out = [];
  let th = theta1;
  for (let n = 0; n < segments; n++) {
    const p0 = point(th), d0 = deriv(th);
    const thn = th + step;
    const p3 = point(thn), d3 = deriv(thn);
    out.push({ type: 'C', pts: [p0[0] + t * d0[0], p0[1] + t * d0[1], p3[0] - t * d3[0], p3[1] - t * d3[1], p3[0], p3[1]] });
    th = thn;
  }
  // Snap the final point exactly onto the requested endpoint.
  const last = out[out.length - 1].pts;
  last[4] = x2; last[5] = y2;
  return out;
}

function tokenizePath(d) {
  const tokens = d.match(/[a-zA-Z]|[-+]?(?:\d*\.\d+|\d+\.?)(?:[eE][-+]?\d+)?/g) || [];
  const ops = [];
  let i = 0;
  let cmd = '';
  let cx = 0, cy = 0, sx = 0, sy = 0;

  const isCmd = t => /^[a-zA-Z]$/.test(t);
  const nextNum = () => parseFloat(tokens[i++]);
  // Arc flags may be packed without separators ("a1 1 0 011 1"): take one digit at a time.
  const nextFlag = () => {
    const t = tokens[i];
    if (t.length > 1 && (t[0] === '0' || t[0] === '1')) {
      tokens[i] = t.slice(1);
      return t[0] === '1';
    }
    i++;
    return parseFloat(t) !== 0;
  };
  const pushArc = (x, y) => {
    const rx = nextNum(), ry = nextNum(), rot = nextNum();
    const large = nextFlag(), sweep = nextFlag();
    const ex = x(nextNum()), ey = y(nextNum());
    ops.push(...arcToCubics(cx, cy, rx, ry, rot, large, sweep, ex, ey));
    cx = ex; cy = ey;
  };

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
      case 'A': {
        pushArc(v => v, v => v);
        break;
      }
      case 'a': {
        const ox = cx, oy = cy;
        pushArc(v => ox + v, v => oy + v);
        break;
      }
      case 'Q':
      case 'q': {
        const rel = cmd === 'q';
        const qx = (rel ? cx : 0) + nextNum(), qy = (rel ? cy : 0) + nextNum();
        const x = (rel ? cx : 0) + nextNum(), y = (rel ? cy : 0) + nextNum();
        ops.push({ type: 'C', pts: [cx + 2 / 3 * (qx - cx), cy + 2 / 3 * (qy - cy), x + 2 / 3 * (qx - x), y + 2 / 3 * (qy - y), x, y] });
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
  const tagRegex = /<(path|rect|circle|ellipse|line|polyline|polygon)\b([^>]*)\/>/g;
  let match;
  while ((match = tagRegex.exec(body)) !== null) {
    const [, tag, attrs] = match;
    if (tag === 'path') {
      ops.push(...tokenizePath(strAttr(attrs, 'd')));
    } else if (tag === 'rect') {
      ops.push(...roundedRectOps(numAttr(attrs, 'x'), numAttr(attrs, 'y'), numAttr(attrs, 'width'), numAttr(attrs, 'height'), numAttr(attrs, 'rx', 0)));
    } else if (tag === 'circle') {
      ops.push(...circleOps(numAttr(attrs, 'cx'), numAttr(attrs, 'cy'), numAttr(attrs, 'r')));
    } else if (tag === 'ellipse') {
      const ecx = numAttr(attrs, 'cx'), ecy = numAttr(attrs, 'cy'), erx = numAttr(attrs, 'rx'), ery = numAttr(attrs, 'ry');
      ops.push({ type: 'M', pts: [ecx + erx, ecy] });
      ops.push(...arcToCubics(ecx + erx, ecy, erx, ery, 0, false, true, ecx - erx, ecy));
      ops.push(...arcToCubics(ecx - erx, ecy, erx, ery, 0, false, true, ecx + erx, ecy));
      ops.push({ type: 'Z', pts: [] });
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

function swiftColorLiteral(hex) {
  const { r, g, b, a } = hexToRgbTuple(hex);
  return `NSColor(srgbRed: ${r}, green: ${g}, blue: ${b}, alpha: ${a})`;
}

function semanticColors(tokens) {
  const out = [];
  for (const [group, roles] of Object.entries(tokens.color.semantic)) {
    for (const [role, value] of Object.entries(roles)) {
      if (!value.light || !value.dark) throw new Error(`color.semantic.${group}.${role} needs light and dark`);
      out.push({ path: `${group}.${role}`, name: toCamel(`${group}-${role}`), light: value.light, dark: value.dark });
    }
  }
  return out;
}

function hudColors(tokens) {
  return Object.entries(tokens.color.hud).map(([role, hex]) => ({ path: `hud.${role}`, name: toCamel(`hud-${role}`), hex }));
}

function generateSwiftTokens(tokens) {
  const semantic = semanticColors(tokens);
  const hud = hudColors(tokens);
  const byPath = Object.fromEntries([...semantic, ...hud].map(c => [c.path, c.name]));
  const pascal = n => n.charAt(0).toUpperCase() + n.slice(1);

  const nsLines = [
    ...semantic.map(c => `    public static let ns${pascal(c.name)} = SvaramColorFactory.adaptive(light: ${swiftColorLiteral(c.light)}, dark: ${swiftColorLiteral(c.dark)}) // ${c.light} / ${c.dark}`),
    ...hud.map(c => `    public static let ns${pascal(c.name)} = ${swiftColorLiteral(c.hex)} // ${c.hex}`)
  ].join('\n');
  const colorLines = [...semantic, ...hud].map(c => `    public static let ${c.name} = Color(nsColor: ns${pascal(c.name)})`).join('\n');
  const aliasLines = Object.entries(tokens.color.legacyAliases || {}).map(([legacy, target]) => {
    const targetName = byPath[target];
    if (!targetName) throw new Error(`legacyAliases.${legacy} points at unknown ${target}`);
    return `    public static let ${legacy} = ${targetName}\n    public static let ns${pascal(legacy)} = ns${pascal(targetName)}`;
  }).join('\n');

  const t = tokens.typography;
  const weightCase = w => ({ regular: '.regular', medium: '.medium', semibold: '.semibold' }[w]);
  if (!t || !t.scale) throw new Error('typography.scale missing');
  const scaleLines = Object.entries(t.scale).map(([role, spec]) => {
    const base = `sans(${spec.size}, weight: ${weightCase(spec.weight)})`;
    return `    public static var ${role}: Font { ${spec.tabular ? `${base}.monospacedDigit()` : base} }\n    public static let ${role}LineHeight: CGFloat = ${spec.lineHeight}`;
  }).join('\n');
  const [e1, e2, e3, e4] = tokens.motion.easing;

  return `// GENERATED FILE - DO NOT EDIT BY HAND
// Source: design-system/tokens.json via design-system/scripts/sync-tokens.mjs

import SwiftUI
import AppKit
import CoreText
import SvaramResources

/// Builds colors that resolve their light or dark value from the current appearance.
public enum SvaramColorFactory {
    public static func adaptive(light: NSColor, dark: NSColor) -> NSColor {
        NSColor(name: nil) { appearance in
            appearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua ? dark : light
        }
    }
}

public enum SvaramTokens {
    // MARK: - AppKit colors (semantic: light / dark; hud: fixed dark)
${nsLines}

    // MARK: - SwiftUI colors
${colorLines}

${aliasLines ? `    // MARK: - Legacy aliases\n${aliasLines}\n\n` : ''}    // MARK: - Radii
    public static let cardRadius: CGFloat = ${tokens.radius.card}
    public static let controlRadius: CGFloat = ${tokens.radius.control}
    public static let compactRadius: CGFloat = ${tokens.radius.compact}
    public static let microRadius: CGFloat = ${tokens.radius.micro}
    public static let pillRadius: CGFloat = ${tokens.radius.pill}

    // MARK: - Icons
    public static let iconStrokeWidth: CGFloat = ${tokens.icon.strokeWidth}
    public static let iconSizeSmall: CGFloat = ${tokens.icon.sizeSmall}
    public static let iconSizeDefault: CGFloat = ${tokens.icon.sizeDefault}

    // MARK: - Spacing
    public static let spaceXs: CGFloat = ${tokens.spacing.xs}
    public static let spaceSm: CGFloat = ${tokens.spacing.sm}
    public static let spaceMd: CGFloat = ${tokens.spacing.md}
    public static let spaceLg: CGFloat = ${tokens.spacing.lg}
    public static let spaceXl: CGFloat = ${tokens.spacing.xl}
    public static let spaceXxl: CGFloat = ${tokens.spacing.xxl}
    public static let spaceXxxl: CGFloat = ${tokens.spacing.xxxl}
}

public enum SvaramMotion {
    public static let fastDuration: Double = ${tokens.motion.fast}
    public static let standardDuration: Double = ${tokens.motion.standard}
    public static let smoothDuration: Double = ${tokens.motion.smooth}

    public static func easeOut(_ duration: Double = standardDuration) -> Animation {
        .timingCurve(${e1}, ${e2}, ${e3}, ${e4}, duration: duration)
    }
}

private final class SvaramResourceAnchor {}

@MainActor
public enum SvaramFonts {
    private static var registered = false
    public static let familyName = "${t.family}"
    private static let fontFileName = "${t.file.replace(/\.ttf$/, '')}"

    private static var candidateBundles: [Bundle] {
        var list: [Bundle] = [SvaramResources.bundle, Bundle.main, Bundle(for: SvaramResourceAnchor.self)]
        if let execDir = Bundle.main.executableURL?.deletingLastPathComponent() {
            for bundleName in ["Svaram_SvaramResources.bundle", "Svaram_SvaramCore.bundle"] {
                let sidecar = execDir.appendingPathComponent(bundleName)
                if let b = Bundle(url: sidecar) {
                    list.append(b)
                }
            }
        }
        if let resDir = Bundle.main.resourceURL {
            for bundleName in ["Svaram_SvaramResources.bundle", "Svaram_SvaramCore.bundle"] {
                let nested = resDir.appendingPathComponent(bundleName)
                if let b = Bundle(url: nested) {
                    list.append(b)
                }
            }
        }
        return list
    }

    public static func registerBundledFonts() {
        guard !registered else { return }
        registered = true
        for bundle in candidateBundles {
            let candidate = bundle.url(forResource: fontFileName, withExtension: "ttf", subdirectory: "Resources/Fonts")
                ?? bundle.url(forResource: fontFileName, withExtension: "ttf", subdirectory: "Fonts")
                ?? bundle.url(forResource: fontFileName, withExtension: "ttf")
            if let url = candidate {
                CTFontManagerRegisterFontsForURL(url as CFURL, .process, nil)
                return
            }
        }
    }

    /// Interface text in ${t.family}. Weights above semibold are not part of the system.
    public static func sans(_ size: CGFloat, weight: Font.Weight = .regular) -> Font {
        registerBundledFonts()
        let psName: String
        switch weight {
        case .semibold, .bold, .heavy, .black:
            psName = "${t.weights.semibold}"
        case .medium:
            psName = "${t.weights.medium}"
        default:
            psName = "${t.weights.regular}"
        }
        if NSFont(name: psName, size: size) != nil {
            return .custom(psName, size: size)
        }
        return .system(size: size, weight: weight, design: .default)
    }

    /// Code inside dictated output only: the platform's system monospaced font.
    public static func code(_ size: CGFloat, weight: Font.Weight = .regular) -> Font {
        .system(size: size, weight: weight, design: .monospaced)
    }

    // MARK: - Semantic type scale (weights 400 and 500)
${scaleLines}

    // MARK: - Legacy roles (former monospace styles now use tabular ${t.family})
    public static var monoFigure: Font { figure }
    public static var monoBody: Font { body.monospacedDigit() }
    public static var monoBodyStrong: Font { bodyStrong.monospacedDigit() }
    public static var monoMeta: Font { caption.monospacedDigit() }
    public static var monoMetaStrong: Font { captionStrong.monospacedDigit() }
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
// Source: design-system/icons/*.svg via design-system/scripts/sync-tokens.mjs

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

    public init(_ name: SvaramIconName, size: CGFloat = 16, lineWidth: CGFloat = SvaramTokens.iconStrokeWidth) {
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


// Web copy for Svaram Cloud (backend/). Scoped to `.sv-theme` so pages adopt it one surface at a time;
// light by default, dark under prefers-color-scheme, matching the macOS system-following appearance.
function kebab(name) {
  return name.replace(/([a-z0-9])([A-Z])/g, '$1-$2').toLowerCase();
}

function generateWebTokens(tokens) {
  const sem = tokens.color.semantic;
  const light = [];
  const dark = [];
  for (const [group, roles] of Object.entries(sem)) {
    for (const [role, value] of Object.entries(roles)) {
      const name = `--sv-${kebab(group)}-${kebab(role)}`;
      light.push(`  ${name}: ${value.light};`);
      dark.push(`    ${name}: ${value.dark};`);
    }
  }
  const radius = Object.entries(tokens.radius).map(([k, v]) => `  --sv-radius-${kebab(k)}: ${v}px;`);
  const spacing = Object.entries(tokens.spacing).map(([k, v]) => `  --sv-space-${kebab(k)}: ${v}px;`);
  const [x1, y1, x2, y2] = tokens.motion.easing;
  const motion = [
    `  --sv-ease: cubic-bezier(${x1}, ${y1}, ${x2}, ${y2});`,
    `  --sv-duration-fast: ${Math.round(tokens.motion.fast * 1000)}ms;`,
    `  --sv-duration-standard: ${Math.round(tokens.motion.standard * 1000)}ms;`,
    `  --sv-duration-smooth: ${Math.round(tokens.motion.smooth * 1000)}ms;`,
  ];
  const weights = { regular: 400, medium: 500, semibold: 600 };
  const type = Object.entries(tokens.typography.scale).map(([k, v]) =>
    `.sv-theme .sv-${kebab(k)} { font-size: ${v.size}px; line-height: ${v.lineHeight}px; font-weight: ${weights[v.weight] ?? 400}; }`);
  return `/* Generated by design-system/scripts/sync-tokens.mjs from tokens.json v${tokens.version}. Do not edit. */

.sv-theme {
  color-scheme: light dark;
${light.join('\n')}
${radius.join('\n')}
${spacing.join('\n')}
${motion.join('\n')}
  --sv-icon-stroke: ${tokens.icon.strokeWidth};
  --sv-icon-small: ${tokens.icon.sizeSmall}px;
  --sv-icon-default: ${tokens.icon.sizeDefault}px;
}

@media (prefers-color-scheme: dark) {
  .sv-theme {
${dark.join('\n')}
  }
}

${type.join('\n')}
.sv-theme .sv-figure { font-variant-numeric: tabular-nums; }
`;
}

function escapeXml(value) {
  return String(value)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&apos;');
}

function byteToHex(value) {
  return Math.max(0, Math.min(255, Math.round(value))).toString(16).padStart(2, '0').toUpperCase();
}

function toXamlColor(raw) {
  const s = String(raw).trim();
  if (s.startsWith('#')) {
    const h = s.slice(1);
    if (/^[0-9a-fA-F]{6}$/.test(h)) {
      return `#${h.toUpperCase()}`;
    }
    if (/^[0-9a-fA-F]{3}$/.test(h)) {
      const [r, g, b] = h.toUpperCase().split('');
      return `#${r}${r}${g}${g}${b}${b}`;
    }
    if (/^[0-9a-fA-F]{8}$/.test(h)) {
      // CSS hex uses #RRGGBBAA; WinUI XAML uses #AARRGGBB.
      return `#${h.slice(6, 8).toUpperCase()}${h.slice(0, 6).toUpperCase()}`;
    }
    if (/^[0-9a-fA-F]{4}$/.test(h)) {
      const [r, g, b, a] = h.toUpperCase().split('');
      return `#${a}${a}${r}${r}${g}${g}${b}${b}`;
    }
    throw new Error(`Unsupported hex color "${raw}" for XAML`);
  }

  const rgba = /^rgba?\(\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)\s*,\s*(\d+(?:\.\d+)?)(?:\s*,\s*(\d*(?:\.\d+)?))?\s*\)$/i.exec(s);
  if (rgba) {
    const rr = byteToHex(parseFloat(rgba[1]));
    const gg = byteToHex(parseFloat(rgba[2]));
    const bb = byteToHex(parseFloat(rgba[3]));
    if (rgba[4] !== undefined) {
      const aa = byteToHex(parseFloat(rgba[4]) * 255);
      return `#${aa}${rr}${gg}${bb}`;
    }
    return `#${rr}${gg}${bb}`;
  }

  throw new Error(`Unsupported color "${raw}" for XAML`);
}

function formatTimeSpan(seconds) {
  const totalMs = Math.round(seconds * 1000);
  const hours = Math.floor(totalMs / 3_600_000);
  const minutes = Math.floor((totalMs % 3_600_000) / 60_000);
  const secs = Math.floor((totalMs % 60_000) / 1000);
  const ms = totalMs % 1000;
  return `${hours}:${minutes}:${secs}.${String(ms).padStart(3, '0')}`;
}

const HIGH_CONTRAST_SYSTEM_COLORS = {
  'bg.canvas': 'SystemColorWindowColor',
  'bg.surface': 'SystemColorWindowColor',
  'bg.raised': 'SystemColorButtonFaceColor',
  'bg.inset': 'SystemColorButtonFaceColor',
  'bg.selected': 'SystemColorHighlightColor',
  'text.primary': 'SystemColorWindowTextColor',
  'text.secondary': 'SystemColorWindowTextColor',
  'text.muted': 'SystemColorGrayTextColor',
  'text.onSelected': 'SystemColorHighlightTextColor',
  'text.onAccent': 'SystemColorHighlightTextColor',
  'border.hairline': 'SystemColorGrayTextColor',
  'border.strong': 'SystemColorWindowTextColor',
  'accent.base': 'SystemColorHighlightColor',
  'accent.strong': 'SystemColorHighlightColor',
  'accent.ink': 'SystemColorHighlightColor',
  'accent.wash': 'SystemColorButtonFaceColor',
  'accent.washStrong': 'SystemColorButtonFaceColor',
  'accent.ring': 'SystemColorHighlightColor',
  'status.success': 'SystemColorHighlightColor',
  'status.successInk': 'SystemColorWindowTextColor',
  'status.successWash': 'SystemColorButtonFaceColor',
  'status.error': 'SystemColorHighlightColor',
  'status.errorInk': 'SystemColorWindowTextColor',
  'status.errorWash': 'SystemColorButtonFaceColor',
  'status.warning': 'SystemColorHighlightColor',
};

function generateXamlTokens(tokens) {
  const semantic = semanticColors(tokens);
  const hud = hudColors(tokens);
  const t = tokens.typography;
  if (!t || !t.scale) throw new Error('typography.scale missing');

  const xamlWeight = w => {
    const mapped = { regular: 'Normal', medium: 'Medium', semibold: 'SemiBold' }[w];
    if (!mapped) throw new Error(`Unsupported typography weight "${w}" for XAML`);
    return mapped;
  };

  const renderThemeColors = mode => semantic.flatMap(c => {
    const keyBase = `Sv${toPascal(c.name)}`;
    const hex = toXamlColor(c[mode]);
    return [
      `      <Color x:Key="${keyBase}Color">${hex}</Color>`,
      `      <SolidColorBrush x:Key="${keyBase}Brush" Color="${hex}" />`,
    ];
  }).join('\n');

  const highContrastLines = semantic.map(c => {
    const sysColor = HIGH_CONTRAST_SYSTEM_COLORS[c.path];
    if (!sysColor) {
      throw new Error(`Missing HighContrast mapping for semantic color "${c.path}"`);
    }
    const keyBase = `Sv${toPascal(c.name)}`;
    return `      <SolidColorBrush x:Key="${keyBase}Brush" Color="{ThemeResource ${sysColor}}" />`;
  }).join('\n');

  const hudLines = hud.flatMap(c => {
    const keyBase = `Sv${toPascal(c.name)}`;
    const hex = toXamlColor(c.hex);
    return [
      `  <Color x:Key="${keyBase}Color">${hex}</Color>`,
      `  <SolidColorBrush x:Key="${keyBase}Brush" Color="${hex}" />`,
    ];
  }).join('\n');

  const radiusLines = Object.entries(tokens.radius)
    .map(([k, v]) => `  <CornerRadius x:Key="SvRadius${toPascal(k)}">${v}</CornerRadius>`)
    .join('\n');

  const spacingLines = Object.entries(tokens.spacing)
    .map(([k, v]) => `  <x:Double x:Key="SvSpacing${toPascal(k)}">${v}</x:Double>`)
    .join('\n');

  const [e1, e2, e3, e4] = tokens.motion.easing;
  const typeLines = Object.entries(t.scale).flatMap(([role, spec]) => {
    const roleName = toPascal(role);
    const lines = [];
    if (spec.tabular) {
      lines.push('  <!-- Tabular role: apply Typography.NumeralAlignment="Tabular" on the TextBlock -->');
    }
    lines.push(
      `  <x:Double x:Key="SvType${roleName}Size">${spec.size}</x:Double>`,
      `  <x:Double x:Key="SvType${roleName}LineHeight">${spec.lineHeight}</x:Double>`,
      `  <FontWeight x:Key="SvType${roleName}Weight">${xamlWeight(spec.weight)}</FontWeight>`,
    );
    return lines;
  }).join('\n');

  return `<?xml version="1.0" encoding="utf-8" ?>
<!--
  GENERATED FILE - DO NOT EDIT BY HAND
  Source: design-system/tokens.json (v${escapeXml(tokens.version)})
  Regenerate: node design-system/scripts/sync-tokens.mjs
-->
<ResourceDictionary
  xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
  xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <ResourceDictionary.ThemeDictionaries>
    <ResourceDictionary x:Key="Light">
${renderThemeColors('light')}
    </ResourceDictionary>

    <ResourceDictionary x:Key="Dark">
${renderThemeColors('dark')}
    </ResourceDictionary>

    <ResourceDictionary x:Key="HighContrast">
      <!--
        HighContrast system color mapping:
          bg.canvas, bg.surface                                    -> SystemColorWindowColor
          bg.raised, bg.inset, *Wash, *WashStrong                  -> SystemColorButtonFaceColor
          bg.selected, accent.{base,strong,ink,ring}, status.base  -> SystemColorHighlightColor
          text.onSelected, text.onAccent                           -> SystemColorHighlightTextColor
          text.primary, text.secondary, border.strong, *Ink        -> SystemColorWindowTextColor
          text.muted, border.hairline                              -> SystemColorGrayTextColor
      -->
${highContrastLines}
    </ResourceDictionary>
  </ResourceDictionary.ThemeDictionaries>

  <!-- Fixed HUD colors (floating pill stays dark in all themes) -->
${hudLines}

  <!-- Radii -->
${radiusLines}

  <!-- Spacing -->
${spacingLines}

  <!-- Icons (stroke width stays ${tokens.icon.strokeWidth} regardless of scale) -->
  <x:Double x:Key="SvIconStroke">${tokens.icon.strokeWidth}</x:Double>
  <x:Double x:Key="SvIconSmall">${tokens.icon.sizeSmall}</x:Double>
  <x:Double x:Key="SvIconDefault">${tokens.icon.sizeDefault}</x:Double>

  <!-- Motion -->
  <x:String x:Key="SvMotionFast">${formatTimeSpan(tokens.motion.fast)}</x:String>
  <x:String x:Key="SvMotionStandard">${formatTimeSpan(tokens.motion.standard)}</x:String>
  <x:String x:Key="SvMotionSmooth">${formatTimeSpan(tokens.motion.smooth)}</x:String>
  <x:Double x:Key="SvMotionEaseX1">${e1}</x:Double>
  <x:Double x:Key="SvMotionEaseY1">${e2}</x:Double>
  <x:Double x:Key="SvMotionEaseX2">${e3}</x:Double>
  <x:Double x:Key="SvMotionEaseY2">${e4}</x:Double>

  <!-- Typography -->
  <FontFamily x:Key="SvFontFamily">ms-appx:///Fonts/${escapeXml(t.file)}#${escapeXml(t.family)}</FontFamily>
${typeLines}
</ResourceDictionary>
`;
}

function generateXamlIcons(parsedIcons, meta = {}) {
  const entries = Object.entries(parsedIcons);
  const tokensVersion = meta.tokensVersion ?? JSON.parse(fs.readFileSync(TOKENS_PATH, 'utf8')).version;
  const lucideSource = meta.source ?? JSON.parse(fs.readFileSync(MANIFEST_PATH, 'utf8')).source ?? 'lucide-static (ISC license)';
  const lines = entries.map(([name, ops]) => {
    const key = `SvIcon${toPascal(name)}`;
    const pathData = opsToPathString(ops);
    return `  <x:String x:Key="${escapeXml(key)}">${escapeXml(pathData)}</x:String>`;
  }).join('\n');

  return `<?xml version="1.0" encoding="utf-8" ?>
<!--
  GENERATED FILE - DO NOT EDIT BY HAND
  Source: design-system/icons/*.svg + design-system/icons/manifest.json via design-system/scripts/sync-tokens.mjs
  Tokens: design-system/tokens.json (v${escapeXml(tokensVersion)})
  Icons: ${entries.length} icons from ${escapeXml(lucideSource)}
  Grid: 24x24 Lucide viewBox (M, L, C, Z commands; arcs pre-converted to cubics)
  Regenerate: node design-system/scripts/sync-tokens.mjs
-->
<ResourceDictionary
  xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
  xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
${lines}
</ResourceDictionary>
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
      throw new Error(`Out-of-date generated file: ${path.relative(ROOT, filePath)}. Run node design-system/scripts/sync-tokens.mjs`);
    }
  } else {
    fs.mkdirSync(dir, { recursive: true });
    fs.writeFileSync(filePath, content, 'utf8');
  }
}

// WCAG 2.1 contrast audit: text pairs need 4.5:1, accent marks and focus need 3:1, in both themes.
function relativeLuminance(hex) {
  const h = hex.replace('#', '').slice(0, 6);
  const ch = [0, 2, 4].map(i => parseInt(h.slice(i, i + 2), 16) / 255)
    .map(v => (v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4));
  return 0.2126 * ch[0] + 0.7152 * ch[1] + 0.0722 * ch[2];
}

function contrastRatio(a, b) {
  const la = relativeLuminance(a), lb = relativeLuminance(b);
  return (Math.max(la, lb) + 0.05) / (Math.min(la, lb) + 0.05);
}

function auditContrast(tokens) {
  const sem = tokens.color.semantic;
  const get = (p, mode) => { const [g, r] = p.split('.'); return mode ? sem[g][r][mode] : tokens.color.hud[r]; };
  const surfaces = ['bg.canvas', 'bg.surface', 'bg.raised', 'bg.inset'];
  const pairs = [];
  for (const fg of ['text.primary', 'text.secondary', 'text.muted']) for (const bg of surfaces) pairs.push([fg, bg, 4.5]);
  pairs.push(['accent.ink', 'bg.surface', 4.5], ['accent.ink', 'accent.wash', 4.5], ['text.onSelected', 'bg.selected', 4.5],
    ['status.successInk', 'status.successWash', 4.5], ['status.errorInk', 'status.errorWash', 4.5],
    ['status.errorInk', 'bg.surface', 4.5], ['accent.strong', 'bg.surface', 3], ['text.onAccent', 'accent.base', 4.5]);
  const failures = [];
  let checked = 0;
  for (const mode of ['light', 'dark']) {
    for (const [fg, bg, min] of pairs) {
      const ratio = contrastRatio(get(fg, mode), get(bg, mode));
      checked++;
      if (ratio < min) failures.push(`${mode}: ${fg} on ${bg} = ${ratio.toFixed(2)} (needs ${min})`);
    }
  }
  for (const fg of ['hud.text', 'hud.textMuted', 'hud.live', 'hud.success', 'hud.error']) {
    const ratio = contrastRatio(get(fg), get('hud.bg'));
    checked++;
    if (ratio < 4.5) failures.push(`hud: ${fg} on hud.bg = ${ratio.toFixed(2)} (needs 4.5)`);
  }
  if (failures.length) throw new Error(`Contrast audit failed:\n  ${failures.join('\n  ')}`);
  return checked;
}

function main() {
  const checkMode = process.argv.includes('--check');
  const tokens = JSON.parse(fs.readFileSync(TOKENS_PATH, 'utf8'));
  const contrastPairs = auditContrast(tokens);
  const manifestData = JSON.parse(fs.readFileSync(MANIFEST_PATH, 'utf8'));
  const manifest = loadIconManifest();
  const parsedIcons = {};
  for (const [name, lucideFile] of Object.entries(manifest)) {
    const file = path.join(ICONS_DIR, `${lucideFile}.svg`);
    if (!fs.existsSync(file)) throw new Error(`Missing icon ${lucideFile}.svg for "${name}"`);
    const ops = parseSvgBody(fs.readFileSync(file, 'utf8'));
    if (!ops.length) throw new Error(`Parsed 0 vector ops for ${name} (${lucideFile}.svg)`);
    parsedIcons[name] = ops;
  }

  const outputs = [
    [path.join(ROOT, 'macos/Sources/Svaram/Frontend/Design/SvaramTokens.swift'), generateSwiftTokens(tokens)],
    [path.join(ROOT, 'macos/Sources/Svaram/Frontend/Design/SvaramIcons.swift'), generateSwiftIcons(parsedIcons)],
    [path.join(ROOT, 'backend/app/svaram-tokens.css'), generateWebTokens(tokens)],
    [path.join(ROOT, 'windows/Sources/Frontend/Design/SvaramTokens.xaml'), generateXamlTokens(tokens)],
    [path.join(ROOT, 'windows/Sources/Frontend/Design/SvaramIcons.xaml'), generateXamlIcons(parsedIcons, { tokensVersion: tokens.version, source: manifestData.source })]
  ];

  for (const [target, content] of outputs) {
    writeOrCheck(target, content, checkMode);
  }

  console.log(`${checkMode ? 'Verified' : 'Generated'} ${Object.keys(parsedIcons).length} vector icons and tokens for macOS SwiftUI, Windows WinUI XAML and Svaram Cloud CSS; ${contrastPairs} contrast pairs pass WCAG AA in light and dark.`);
}

main();
