#!/bin/bash
set -euo pipefail

cd "$(dirname "$0")"

echo "==> Compiling Svara (Release arm64)..."
swift build -c release

APP_DIR="Svara.app"
rm -rf "$APP_DIR"
mkdir -p "$APP_DIR/Contents/MacOS"
mkdir -p "$APP_DIR/Contents/Resources"

cp ".build/release/Svara" "$APP_DIR/Contents/MacOS/Svara"
cp "Info.plist" "$APP_DIR/Contents/Info.plist"
chmod +x "$APP_DIR/Contents/MacOS/Svara"

echo "==> Signing $APP_DIR for macOS TCC (Microphone & Accessibility)..."
codesign --force --deep --sign - "$APP_DIR"

echo "==> Done! Built $(pwd)/$APP_DIR"
ls -lh "$APP_DIR/Contents/MacOS/Svara"
