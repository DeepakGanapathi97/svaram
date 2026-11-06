#!/bin/bash
set -euo pipefail

cd "$(dirname "$0")"

echo "==> Compiling Svaram (Release arm64)..."
swift build -c release

APP_DIR="Svaram.app"
rm -rf "$APP_DIR"
mkdir -p "$APP_DIR/Contents/MacOS"
mkdir -p "$APP_DIR/Contents/Resources"

# Ensure cross-platform icons (macOS .icns, Windows .ico, Android mipmaps) exist
if [ ! -f "assets/icons/macos/AppIcon.icns" ]; then
    echo "==> Generating Svaram cross-platform icons..."
    swift scripts/generate_icons.swift
    iconutil -c icns "assets/icons/macos/AppIcon.iconset" -o "assets/icons/macos/AppIcon.icns"
    rm -rf "assets/icons/macos/AppIcon.iconset"
fi

cp ".build/release/Svaram" "$APP_DIR/Contents/MacOS/Svaram"
cp "macOS/Info.plist" "$APP_DIR/Contents/Info.plist"
cp "assets/icons/macos/AppIcon.icns" "$APP_DIR/Contents/Resources/AppIcon.icns"
cp "assets/icons/svaram-icon-1024.png" "$APP_DIR/Contents/Resources/AppIcon.png"
if compgen -G ".build/release/*.bundle" > /dev/null; then
    echo "==> Copying Swift resource bundles..."
    cp -R .build/release/*.bundle "$APP_DIR/Contents/Resources/"
fi
chmod +x "$APP_DIR/Contents/MacOS/Svaram"

INSTALL_DIR="${INSTALL_DIR:-/Applications}"
if [ ! -w "$INSTALL_DIR" ]; then
    INSTALL_DIR="${HOME}/Applications"
    mkdir -p "$INSTALL_DIR"
fi
TARGET_APP="$INSTALL_DIR/Svaram.app"

echo "==> Terminating any running Svaram instances before installation..."
killall Svaram 2>/dev/null || true
sleep 0.5

echo "==> Installing bundle to $TARGET_APP..."
rm -rf "$TARGET_APP"
# Clean up any legacy Svara.app in install directory
rm -rf "$INSTALL_DIR/Svara.app"
cp -R "$APP_DIR" "$TARGET_APP"

# Remove local duplicate Svaram.app so LaunchServices and macOS TCC only ever see the canonical bundle
/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister -u "$(pwd)/$APP_DIR" 2>/dev/null || true
rm -rf "$APP_DIR"

echo "==> Signing $TARGET_APP with macOS/Svaram.entitlements and stable designated requirement..."
codesign --force --deep --entitlements "macOS/Svaram.entitlements" --sign - -r='designated => identifier "com.deepakganapathi.svaram"' "$TARGET_APP"

touch "$TARGET_APP"
/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister -f "$TARGET_APP" 2>/dev/null || true

echo "==> Done! Installed $TARGET_APP"
ls -lh "$TARGET_APP/Contents/MacOS/Svaram" "$TARGET_APP/Contents/Resources/AppIcon.icns"

echo "==> Launching updated Svaram.app..."
open "$TARGET_APP"
