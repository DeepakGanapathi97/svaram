#!/bin/bash
set -euo pipefail

cd "$(dirname "$0")"

echo "==> Compiling Svara (Release arm64)..."
swift build -c release

APP_DIR="Svara.app"
rm -rf "$APP_DIR"
mkdir -p "$APP_DIR/Contents/MacOS"
mkdir -p "$APP_DIR/Contents/Resources"

# Ensure cross-platform icons (macOS .icns, Windows .ico, Android mipmaps) exist
if [ ! -f "assets/icons/macos/AppIcon.icns" ]; then
    echo "==> Generating Svara cross-platform icons..."
    swift scripts/generate_icons.swift
    iconutil -c icns "assets/icons/macos/AppIcon.iconset" -o "assets/icons/macos/AppIcon.icns"
    rm -rf "assets/icons/macos/AppIcon.iconset"
fi

cp ".build/release/Svara" "$APP_DIR/Contents/MacOS/Svara"
cp "macos/Info.plist" "$APP_DIR/Contents/Info.plist"
cp "assets/icons/macos/AppIcon.icns" "$APP_DIR/Contents/Resources/AppIcon.icns"
chmod +x "$APP_DIR/Contents/MacOS/Svara"

echo "==> Installing canonical bundle to /Applications/Svara.app..."
rm -rf "/Applications/Svara.app"
cp -R "$APP_DIR" "/Applications/Svara.app"

# Remove local duplicate Svara.app so LaunchServices and macOS TCC only ever see /Applications/Svara.app
/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister -u "$(pwd)/$APP_DIR" 2>/dev/null || true
rm -rf "$APP_DIR"

echo "==> Signing /Applications/Svara.app with macos/Svara.entitlements and stable designated requirement..."
codesign --force --deep --entitlements "macos/Svara.entitlements" --sign - -r='designated => identifier "com.deepakganapathi.svara"' "/Applications/Svara.app"

touch "/Applications/Svara.app"
/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister -f "/Applications/Svara.app" 2>/dev/null || true

echo "==> Done! Installed canonical /Applications/Svara.app"
ls -lh "/Applications/Svara.app/Contents/MacOS/Svara" "/Applications/Svara.app/Contents/Resources/AppIcon.icns"
