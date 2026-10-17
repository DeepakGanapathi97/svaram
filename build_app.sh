#!/bin/bash
set -euo pipefail

cd "$(dirname "$0")"

echo "==> Compiling Svara (Release arm64)..."
swift build -c release

APP_DIR="Svara.app"
rm -rf "$APP_DIR"
mkdir -p "$APP_DIR/Contents/MacOS"
mkdir -p "$APP_DIR/Contents/Resources"

# Generate AppIcon.icns if not yet generated
if [ ! -f "AppIcon.icns" ]; then
    echo "==> Generating Svara AppIcon.icns..."
    ICONSET_DIR="AppIcon.iconset"
    rm -rf "$ICONSET_DIR"
    mkdir -p "$ICONSET_DIR"
    swift -e '
import AppKit
func renderIcon(size: Int, outPath: String) {
    let img = NSImage(size: NSSize(width: size, height: size))
    img.lockFocus()
    let rect = NSRect(x: 0, y: 0, width: size, height: size)
    let inset = CGFloat(size) * 0.08
    let cardRect = rect.insetBy(dx: inset, dy: inset)
    let radius = CGFloat(size) * 0.22
    let bgPath = NSBezierPath(roundedRect: cardRect, xRadius: radius, yRadius: radius)
    NSColor.white.setFill()
    bgPath.fill()

    // Draw 4-point Eloquent-style gradient sparkle star
    let cx = CGFloat(size) * 0.5
    let cy = CGFloat(size) * 0.5
    let r = CGFloat(size) * 0.30
    let star = NSBezierPath()
    star.move(to: NSPoint(x: cx, y: cy + r))
    star.curve(to: NSPoint(x: cx + r, y: cy), controlPoint1: NSPoint(x: cx, y: cy), controlPoint2: NSPoint(x: cx, y: cy))
    star.curve(to: NSPoint(x: cx, y: cy - r), controlPoint1: NSPoint(x: cx, y: cy), controlPoint2: NSPoint(x: cx, y: cy))
    star.curve(to: NSPoint(x: cx - r, y: cy), controlPoint1: NSPoint(x: cx, y: cy), controlPoint2: NSPoint(x: cx, y: cy))
    star.curve(to: NSPoint(x: cx, y: cy + r), controlPoint1: NSPoint(x: cx, y: cy), controlPoint2: NSPoint(x: cx, y: cy))
    star.close()

    let grad = NSGradient(colors: [
        NSColor(calibratedRed: 0.16, green: 0.52, blue: 0.98, alpha: 1.0),
        NSColor(calibratedRed: 0.20, green: 0.72, blue: 0.48, alpha: 1.0),
        NSColor(calibratedRed: 0.96, green: 0.32, blue: 0.28, alpha: 1.0)
    ])
    grad?.draw(in: star, angle: -45)
    img.unlockFocus()

    if let tiff = img.tiffRepresentation,
       let rep = NSBitmapImageRep(data: tiff),
       let png = rep.representation(using: .png, properties: [:]) {
        try? png.write(to: URL(fileURLWithPath: outPath))
    }
}
let sizes = [16, 32, 64, 128, 256, 512, 1024]
for s in sizes {
    renderIcon(size: s, outPath: "AppIcon.iconset/icon_\(s)x\(s).png")
    if s <= 512 {
        renderIcon(size: s * 2, outPath: "AppIcon.iconset/icon_\(s)x\(s)@2x.png")
    }
}
'
    iconutil -c icns "$ICONSET_DIR" -o "AppIcon.icns" || true
    rm -rf "$ICONSET_DIR"
fi

cp ".build/release/Svara" "$APP_DIR/Contents/MacOS/Svara"
cp "Info.plist" "$APP_DIR/Contents/Info.plist"
if [ -f "AppIcon.icns" ]; then
    cp "AppIcon.icns" "$APP_DIR/Contents/Resources/AppIcon.icns"
fi
chmod +x "$APP_DIR/Contents/MacOS/Svara"

echo "==> Installing canonical bundle to /Applications/Svara.app..."
rm -rf "/Applications/Svara.app"
cp -R "$APP_DIR" "/Applications/Svara.app"

# Remove local duplicate Svara.app so LaunchServices and macOS TCC only ever see /Applications/Svara.app
/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister -u "$(pwd)/$APP_DIR" 2>/dev/null || true
rm -rf "$APP_DIR"

echo "==> Signing /Applications/Svara.app with Svara.entitlements and stable designated requirement..."
codesign --force --deep --entitlements "Svara.entitlements" --sign - -r='designated => identifier "com.deepakganapathi.svara"' "/Applications/Svara.app"

/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister -f "/Applications/Svara.app" 2>/dev/null || true

echo "==> Done! Installed canonical /Applications/Svara.app"
ls -lh "/Applications/Svara.app/Contents/MacOS/Svara"
