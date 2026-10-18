#!/usr/bin/env swift
import Foundation
import AppKit
import CoreGraphics

// ============================================================================
// Svaram Cross-Platform Icon Generator (macOS .icns, Windows .ico, Android PNGs)
// Design System: Industrial / Architectural (Linear, Raycast, Teenage Engineering)
// Anti-Slop: Zero diffusion blobs, zero neon purple gradients, pure vector geometry.
// Motif: Tactile obsidian squircle (#0D0E11 -> #16181E) with precision-milled
//        5-bar harmonic voice waveform that aligns into a crisp geometric "S"
//        cadence, accented with a single warm amber/gold resonant bar (#F59E0B).
// ============================================================================

func renderIconImage(size: Int, includeSquirclePadding: Bool = true) -> NSImage {
    let dim = CGFloat(size)
    let image = NSImage(size: NSSize(width: dim, height: dim))
    image.lockFocus()
    guard let ctx = NSGraphicsContext.current?.cgContext else {
        image.unlockFocus()
        return image
    }

    ctx.setAllowsAntialiasing(true)
    ctx.setShouldAntialias(true)
    ctx.interpolationQuality = .high

    let margin = includeSquirclePadding ? dim * 0.085 : 0.0
    let bodyRect = CGRect(
        x: margin,
        y: margin,
        width: dim - margin * 2.0,
        height: dim - margin * 2.0
    )
    let cornerRadius = includeSquirclePadding ? bodyRect.width * 0.225 : bodyRect.width * 0.18

    // 1. Drop shadow (macOS HIG subtle elevation)
    if includeSquirclePadding && size >= 64 {
        ctx.saveGState()
        ctx.setShadow(
            offset: CGSize(width: 0, height: -dim * 0.022),
            blur: dim * 0.055,
            color: NSColor(calibratedWhite: 0.0, alpha: 0.42).cgColor
        )
        let shadowPath = CGPath(
            roundedRect: bodyRect,
            cornerWidth: cornerRadius,
            cornerHeight: cornerRadius,
            transform: nil
        )
        ctx.setFillColor(NSColor(calibratedRed: 0.06, green: 0.065, blue: 0.08, alpha: 1.0).cgColor)
        ctx.addPath(shadowPath)
        ctx.fillPath()
        ctx.restoreGState()
    }

    // 2. Main Squircle Body (Deep Matte Obsidian #0C0D10 -> #171920)
    let squirclePath = CGPath(
        roundedRect: bodyRect,
        cornerWidth: cornerRadius,
        cornerHeight: cornerRadius,
        transform: nil
    )
    ctx.saveGState()
    ctx.addPath(squirclePath)
    ctx.clip()

    let colorSpace = CGColorSpaceCreateDeviceRGB()
    let bgColors = [
        CGColor(red: 0.105, green: 0.114, blue: 0.141, alpha: 1.0), // Top: #1B1D24
        CGColor(red: 0.051, green: 0.055, blue: 0.067, alpha: 1.0)  // Bottom: #0D0E11
    ] as CFArray
    if let bgGrad = CGGradient(colorsSpace: colorSpace, colors: bgColors, locations: [0.0, 1.0]) {
        ctx.drawLinearGradient(
            bgGrad,
            start: CGPoint(x: bodyRect.midX, y: bodyRect.maxY),
            end: CGPoint(x: bodyRect.midX, y: bodyRect.minY),
            options: []
        )
    }

    // Subtle radial top-left studio light reflection (restrained, non-neon)
    let glowColors = [
        CGColor(red: 1.0, green: 1.0, blue: 1.0, alpha: 0.065),
        CGColor(red: 1.0, green: 1.0, blue: 1.0, alpha: 0.0)
    ] as CFArray
    if let glowGrad = CGGradient(colorsSpace: colorSpace, colors: glowColors, locations: [0.0, 1.0]) {
        ctx.drawRadialGradient(
            glowGrad,
            startCenter: CGPoint(x: bodyRect.minX + bodyRect.width * 0.28, y: bodyRect.maxY - bodyRect.height * 0.22),
            startRadius: 0,
            endCenter: CGPoint(x: bodyRect.minX + bodyRect.width * 0.28, y: bodyRect.maxY - bodyRect.height * 0.22),
            endRadius: bodyRect.width * 0.68,
            options: []
        )
    }

    // 3. Precision Architectural Grid Lines (very faint 3% opacity studio reference lines)
    if size >= 128 {
        ctx.setStrokeColor(CGColor(red: 1.0, green: 1.0, blue: 1.0, alpha: 0.032))
        ctx.setLineWidth(max(1.0, dim * 0.002))
        let midY = bodyRect.midY
        ctx.move(to: CGPoint(x: bodyRect.minX + bodyRect.width * 0.14, y: midY))
        ctx.addLine(to: CGPoint(x: bodyRect.maxX - bodyRect.width * 0.14, y: midY))
        ctx.strokePath()
    }

    // 4. Core Glyph: 5 Precision Acoustic Bars + Structured Prompt Node
    //    Forms a sculptural harmonic wave where the 4th bar is the warm amber "Svaram" accent (#F59E0B)
    let w = bodyRect.width
    let cx = bodyRect.midX
    let cy = bodyRect.midY

    let barWidth = w * 0.078
    let barSpacing = w * 0.118

    // 5 bars: (indexOffset, heightFraction, verticalShiftFraction, isAccent)
    let bars: [(CGFloat, CGFloat, CGFloat, Bool)] = [
        (-2.0, 0.22, -0.04, false),
        (-1.0, 0.42,  0.03, false),
        ( 0.0, 0.56,  0.00, false),
        ( 1.0, 0.38, -0.03, true),   // Warm Amber Signal Bar (Voice -> Structured Prompt)
        ( 2.0, 0.20,  0.04, false)
    ]

    for (offset, hFrac, yShift, isAccent) in bars {
        let barH = w * hFrac
        let xCenter = cx + offset * barSpacing
        let yCenter = cy + w * yShift
        let barRect = CGRect(
            x: xCenter - barWidth / 2.0,
            y: yCenter - barH / 2.0,
            width: barWidth,
            height: barH
        )
        let pillPath = CGPath(
            roundedRect: barRect,
            cornerWidth: barWidth / 2.0,
            cornerHeight: barWidth / 2.0,
            transform: nil
        )

        ctx.saveGState()
        ctx.addPath(pillPath)
        ctx.clip()

        if isAccent {
            // Warm Amber / Gold Accent (#FBBF24 -> #D97706) from DESIGN.md
            let amberColors = [
                CGColor(red: 0.984, green: 0.749, blue: 0.141, alpha: 1.0), // #FBBF24
                CGColor(red: 0.961, green: 0.620, blue: 0.043, alpha: 1.0), // #F59E0B
                CGColor(red: 0.851, green: 0.467, blue: 0.024, alpha: 1.0)  // #D97706
            ] as CFArray
            if let amberGrad = CGGradient(colorsSpace: colorSpace, colors: amberColors, locations: [0.0, 0.55, 1.0]) {
                ctx.drawLinearGradient(
                    amberGrad,
                    start: CGPoint(x: barRect.midX, y: barRect.maxY),
                    end: CGPoint(x: barRect.midX, y: barRect.minY),
                    options: []
                )
            }
        } else {
            // Crisp Warm Titanium / Ivory (#FAFAFA -> #E4E4E7)
            let ivoryColors = [
                CGColor(red: 0.985, green: 0.985, blue: 0.988, alpha: 1.0), // #FAFAFA
                CGColor(red: 0.880, green: 0.885, blue: 0.900, alpha: 1.0)  // #E1E2E6
            ] as CFArray
            if let ivoryGrad = CGGradient(colorsSpace: colorSpace, colors: ivoryColors, locations: [0.0, 1.0]) {
                ctx.drawLinearGradient(
                    ivoryGrad,
                    start: CGPoint(x: barRect.midX, y: barRect.maxY),
                    end: CGPoint(x: barRect.midX, y: barRect.minY),
                    options: []
                )
            }
        }
        ctx.restoreGState()
    }

    // 5. Inner Specular Rim Border (1.5px metallic bezel)
    let insetBorder = bodyRect.insetBy(dx: max(0.75, dim * 0.004), dy: max(0.75, dim * 0.004))
    let borderPath = CGPath(
        roundedRect: insetBorder,
        cornerWidth: cornerRadius,
        cornerHeight: cornerRadius,
        transform: nil
    )
    ctx.addPath(borderPath)
    ctx.setStrokeColor(CGColor(red: 1.0, green: 1.0, blue: 1.0, alpha: 0.13))
    ctx.setLineWidth(max(1.0, dim * 0.006))
    ctx.strokePath()

    ctx.restoreGState()
    image.unlockFocus()
    return image
}

func pngData(from image: NSImage, pixelSize: Int) -> Data? {
    guard let rep = NSBitmapImageRep(
        bitmapDataPlanes: nil,
        pixelsWide: pixelSize,
        pixelsHigh: pixelSize,
        bitsPerSample: 8,
        samplesPerPixel: 4,
        hasAlpha: true,
        isPlanar: false,
        colorSpaceName: .deviceRGB,
        bytesPerRow: 0,
        bitsPerPixel: 0
    ) else { return nil }

    rep.size = NSSize(width: pixelSize, height: pixelSize)
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
    image.draw(
        in: NSRect(x: 0, y: 0, width: pixelSize, height: pixelSize),
        from: .zero,
        operation: .copy,
        fraction: 1.0
    )
    NSGraphicsContext.restoreGraphicsState()
    return rep.representation(using: .png, properties: [:])
}

// Build Windows .ico binary from multiple PNG frames
func createIcoData(sizes: [Int]) -> Data {
    var pngFrames: [(Int, Data)] = []
    for sz in sizes {
        let img = renderIconImage(size: sz, includeSquirclePadding: false)
        if let data = pngData(from: img, pixelSize: sz) {
            pngFrames.append((sz, data))
        }
    }

    var ico = Data()
    // ICONDIR header (6 bytes): reserved=0, type=1 (ICO), count=N
    var reserved: UInt16 = 0
    var icoType: UInt16 = 1
    var count: UInt16 = UInt16(pngFrames.count)
    ico.append(Data(bytes: &reserved, count: 2))
    ico.append(Data(bytes: &icoType, count: 2))
    ico.append(Data(bytes: &count, count: 2))

    var offset: UInt32 = UInt32(6 + pngFrames.count * 16)
    for (sz, frameData) in pngFrames {
        let wByte: UInt8 = sz >= 256 ? 0 : UInt8(sz)
        let hByte: UInt8 = sz >= 256 ? 0 : UInt8(sz)
        let colorCount: UInt8 = 0
        let resByte: UInt8 = 0
        var planes: UInt16 = 1
        var bpp: UInt16 = 32
        var bytesInRes: UInt32 = UInt32(frameData.count)
        var imgOffset: UInt32 = offset

        ico.append(wByte)
        ico.append(hByte)
        ico.append(colorCount)
        ico.append(resByte)
        ico.append(Data(bytes: &planes, count: 2))
        ico.append(Data(bytes: &bpp, count: 2))
        ico.append(Data(bytes: &bytesInRes, count: 4))
        ico.append(Data(bytes: &imgOffset, count: 4))

        offset += bytesInRes
    }

    for (_, frameData) in pngFrames {
        ico.append(frameData)
    }
    return ico
}

let fm = FileManager.default
let root = fm.currentDirectoryPath

// 1. Create macOS .iconset and compile AppIcon.icns
let iconsetDir = "\(root)/assets/icons/macos/AppIcon.iconset"
try? fm.createDirectory(atPath: iconsetDir, withIntermediateDirectories: true)

let macIconSpecs: [(String, Int)] = [
    ("icon_16x16.png", 16),
    ("icon_16x16@2x.png", 32),
    ("icon_32x32.png", 32),
    ("icon_32x32@2x.png", 64),
    ("icon_128x128.png", 128),
    ("icon_128x128@2x.png", 256),
    ("icon_256x256.png", 256),
    ("icon_256x256@2x.png", 512),
    ("icon_512x512.png", 512),
    ("icon_512x512@2x.png", 1024)
]

for (filename, px) in macIconSpecs {
    let img = renderIconImage(size: px, includeSquirclePadding: true)
    if let data = pngData(from: img, pixelSize: px) {
        try data.write(to: URL(fileURLWithPath: "\(iconsetDir)/\(filename)"))
    }
}

// Save 1024x1024 master PNG
let master1024 = renderIconImage(size: 1024, includeSquirclePadding: true)
if let data = pngData(from: master1024, pixelSize: 1024) {
    try data.write(to: URL(fileURLWithPath: "\(root)/assets/icons/svaram-icon-1024.png"))
    try data.write(to: URL(fileURLWithPath: "\(root)/assets/icons/svara-icon-1024.png"))
}

// 2. Create Windows multi-resolution Svaram.ico
let winAssetsDir = "\(root)/windows/Svaram.Windows/Assets"
let sharedWinIconDir = "\(root)/assets/icons/windows"
try? fm.createDirectory(atPath: winAssetsDir, withIntermediateDirectories: true)
try? fm.createDirectory(atPath: sharedWinIconDir, withIntermediateDirectories: true)
let icoData = createIcoData(sizes: [16, 24, 32, 48, 64, 128, 256])
try icoData.write(to: URL(fileURLWithPath: "\(winAssetsDir)/Svaram.ico"))
try icoData.write(to: URL(fileURLWithPath: "\(winAssetsDir)/Svara.ico"))
try icoData.write(to: URL(fileURLWithPath: "\(sharedWinIconDir)/Svaram.ico"))
try icoData.write(to: URL(fileURLWithPath: "\(sharedWinIconDir)/Svara.ico"))

// 3. Create Android mipmap launcher icons + Play Store 512x512 icon
let androidSpecs: [(String, Int)] = [
    ("mipmap-mdpi", 48),
    ("mipmap-hdpi", 72),
    ("mipmap-xhdpi", 96),
    ("mipmap-xxhdpi", 144),
    ("mipmap-xxxhdpi", 192)
]
for (folder, px) in androidSpecs {
    let dir = "\(root)/android/res/\(folder)"
    try? fm.createDirectory(atPath: dir, withIntermediateDirectories: true)
    let img = renderIconImage(size: px, includeSquirclePadding: false)
    if let data = pngData(from: img, pixelSize: px) {
        try data.write(to: URL(fileURLWithPath: "\(dir)/ic_launcher.png"))
    }
}
let sharedAndroidIconDir = "\(root)/assets/icons/android"
try? fm.createDirectory(atPath: sharedAndroidIconDir, withIntermediateDirectories: true)
let playImg = renderIconImage(size: 512, includeSquirclePadding: false)
if let data = pngData(from: playImg, pixelSize: 512) {
    try data.write(to: URL(fileURLWithPath: "\(sharedAndroidIconDir)/playstore-icon-512.png"))
}

// 4. Write clean vector SVG master
let svgContent = """
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1024 1024" width="1024" height="1024">
  <defs>
    <linearGradient id="bg" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#1B1D24"/>
      <stop offset="100%" stop-color="#0D0E11"/>
    </linearGradient>
    <linearGradient id="ivory" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#FAFAFA"/>
      <stop offset="100%" stop-color="#E1E2E6"/>
    </linearGradient>
    <linearGradient id="amber" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#FBBF24"/>
      <stop offset="55%" stop-color="#F59E0B"/>
      <stop offset="100%" stop-color="#D97706"/>
    </linearGradient>
  </defs>
  <rect x="87" y="87" width="850" height="850" rx="191" fill="url(#bg)" stroke="#FFFFFF" stroke-opacity="0.13" stroke-width="6"/>
  <rect x="278" y="452" width="66" height="187" rx="33" fill="url(#ivory)"/>
  <rect x="379" y="308" width="66" height="357" rx="33" fill="url(#ivory)"/>
  <rect x="479" y="274" width="66" height="476" rx="33" fill="url(#ivory)"/>
  <rect x="579" y="376" width="66" height="323" rx="33" fill="url(#amber)"/>
  <rect x="680" y="393" width="66" height="170" rx="33" fill="url(#ivory)"/>
</svg>
"""
try svgContent.write(toFile: "\(root)/assets/icons/svaram-icon.svg", atomically: true, encoding: .utf8)
try svgContent.write(toFile: "\(root)/assets/icons/svara-icon.svg", atomically: true, encoding: .utf8)

print("Generated macOS iconset, Windows Svaram.ico, Android mipmaps, and SVG master.")
