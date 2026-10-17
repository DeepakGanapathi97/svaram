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

INSTALL_DIR="${INSTALL_DIR:-/Applications}"
if [ ! -w "$INSTALL_DIR" ]; then
    INSTALL_DIR="${HOME}/Applications"
    mkdir -p "$INSTALL_DIR"
fi
TARGET_APP="$INSTALL_DIR/Svara.app"

echo "==> Installing bundle to $TARGET_APP..."
rm -rf "$TARGET_APP"
cp -R "$APP_DIR" "$TARGET_APP"

# Remove local duplicate Svara.app so LaunchServices and macOS TCC only ever see the canonical bundle
/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister -u "$(pwd)/$APP_DIR" 2>/dev/null || true
rm -rf "$APP_DIR"

echo "==> Signing $TARGET_APP with macos/Svara.entitlements and stable designated requirement..."
codesign --force --deep --entitlements "macos/Svara.entitlements" --sign - -r='designated => identifier "com.deepakganapathi.svara"' "$TARGET_APP"

touch "$TARGET_APP"
/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister -f "$TARGET_APP" 2>/dev/null || true

echo "==> Done! Installed $TARGET_APP"
ls -lh "$TARGET_APP/Contents/MacOS/Svara" "$TARGET_APP/Contents/Resources/AppIcon.icns"
