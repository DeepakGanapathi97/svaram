#!/usr/bin/env swift
import Foundation
import AppKit
import CoreGraphics

// ============================================================================
// Svaram macOS Icon Generator (.iconset / .icns, 1024 PNG, and SVG master)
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
            // Warm Amber / Gold Accent (#FBBF24 -> #D97706) from design-system/README.md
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

let fm = FileManager.default
let cwdURL = URL(fileURLWithPath: fm.currentDirectoryPath, isDirectory: true)
let macosRootURL: URL = {
    let directPkg = cwdURL.appendingPathComponent("Package.swift")
    if fm.fileExists(atPath: directPkg.path) && cwdURL.lastPathComponent == "macos" {
        return cwdURL
    }
    return cwdURL.appendingPathComponent("macos", isDirectory: true)
}()
let iconsOutDir = macosRootURL.appendingPathComponent("Packaging/Icons", isDirectory: true)
try? fm.createDirectory(at: iconsOutDir, withIntermediateDirectories: true)

// 1. Create macOS .iconset and compile AppIcon.icns
let iconsetDir = iconsOutDir.appendingPathComponent("AppIcon.iconset", isDirectory: true).path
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

// Save 1024x1024 bundle PNG
let master1024 = renderIconImage(size: 1024, includeSquirclePadding: true)
if let data = pngData(from: master1024, pixelSize: 1024) {
    try data.write(to: iconsOutDir.appendingPathComponent("AppIcon-1024.png"))
}

print("Generated macOS iconset and 1024px PNG into Packaging/Icons/.")
