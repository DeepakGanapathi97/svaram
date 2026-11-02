#!/bin/bash
# ==============================================================================
# Svaram macOS Production Packaging, Signing, and Notarization Script (MAC-09)
# ==============================================================================
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
cd "$REPO_ROOT"

APP_NAME="Svaram"
DIST_DIR="$REPO_ROOT/dist"
STAGING_DIR="$REPO_ROOT/.build/dist-staging"
ARCH="$(uname -m)"

# Extract default version from Info.plist
DEFAULT_VERSION=$(/usr/libexec/PlistBuddy -c "Print :CFBundleShortVersionString" "$REPO_ROOT/macOS/Info.plist" 2>/dev/null || echo "1.2.1")
VERSION="${VERSION:-$DEFAULT_VERSION}"

SIGN_IDENTITY="${APPLE_SIGNING_IDENTITY:-${SIGN_IDENTITY:-}}"
KEYCHAIN_PROFILE="${KEYCHAIN_PROFILE:-}"
NOTARY_KEY_ID="${NOTARY_KEY_ID:-}"
NOTARY_ISSUER="${NOTARY_ISSUER:-}"
NOTARY_KEY_FILE="${NOTARY_KEY_FILE:-}"

echo "================================================================="
echo " Building $APP_NAME v$VERSION for macOS ($ARCH)"
echo "================================================================="

# Clean build and staging directories
rm -rf "$STAGING_DIR"
mkdir -p "$STAGING_DIR" "$DIST_DIR"

# 1. Compile Swift executable in Release mode
echo "==> Compiling $APP_NAME in release configuration..."
swift build -c release

# 2. Ensure macOS AppIcon exists
if [ ! -f "assets/icons/macos/AppIcon.icns" ]; then
    echo "==> Generating AppIcon.icns..."
    swift scripts/generate_icons.swift
    iconutil -c icns "assets/icons/macos/AppIcon.iconset" -o "assets/icons/macos/AppIcon.icns"
    rm -rf "assets/icons/macos/AppIcon.iconset"
fi

# 3. Assemble Svaram.app bundle
BUNDLE_DIR="$STAGING_DIR/$APP_NAME.app"
mkdir -p "$BUNDLE_DIR/Contents/MacOS"
mkdir -p "$BUNDLE_DIR/Contents/Resources"

cp ".build/release/$APP_NAME" "$BUNDLE_DIR/Contents/MacOS/$APP_NAME"
cp "macOS/Info.plist" "$BUNDLE_DIR/Contents/Info.plist"
cp "assets/icons/macos/AppIcon.icns" "$BUNDLE_DIR/Contents/Resources/AppIcon.icns"
cp "assets/icons/svaram-icon-1024.png" "$BUNDLE_DIR/Contents/Resources/AppIcon.png"
chmod +x "$BUNDLE_DIR/Contents/MacOS/$APP_NAME"

# 4. Code Signing
if [ -n "$SIGN_IDENTITY" ]; then
    echo "==> Signing with Developer ID Application: $SIGN_IDENTITY (Hardened Runtime)..."
    codesign --force --deep --options runtime \
        --entitlements "macOS/Svaram.entitlements" \
        --sign "$SIGN_IDENTITY" \
        "$BUNDLE_DIR"
    echo "==> Verifying signature..."
    codesign --verify --verbose=2 "$BUNDLE_DIR"
    spctl --assess --type execute --verbose=2 "$BUNDLE_DIR" || true
else
    echo "==> WARNING: No Developer ID identity found (APPLE_SIGNING_IDENTITY not set)."
    echo "==> Applying ad-hoc signature with stable designated requirement for local testing..."
    codesign --force --deep \
        --entitlements "macOS/Svaram.entitlements" \
        --sign - \
        -r='designated => identifier "com.deepakganapathi.svaram"' \
        "$BUNDLE_DIR"
fi

# 5. Create Drag-to-Applications DMG Installer
DMG_NAME="${APP_NAME}-v${VERSION}-macos-${ARCH}.dmg"
DMG_PATH="$DIST_DIR/$DMG_NAME"
DMG_STAGE="$STAGING_DIR/dmg"

echo "==> Creating DMG installer: $DMG_NAME..."
rm -rf "$DMG_STAGE" "$DMG_PATH"
mkdir -p "$DMG_STAGE"
cp -R "$BUNDLE_DIR" "$DMG_STAGE/"
ln -s /Applications "$DMG_STAGE/Applications"

hdiutil create -volname "$APP_NAME" \
    -srcfolder "$DMG_STAGE" \
    -ov -format UDZO \
    "$DMG_PATH"
rm -rf "$DMG_STAGE"

# 6. Notarization (if credentials configured)
if [ -n "$KEYCHAIN_PROFILE" ]; then
    echo "==> Submitting $DMG_NAME to Apple Notary Service via keychain-profile '$KEYCHAIN_PROFILE'..."
    xcrun notarytool submit "$DMG_PATH" --keychain-profile "$KEYCHAIN_PROFILE" --wait
    echo "==> Stapling notarization ticket to DMG..."
    xcrun stapler staple "$DMG_PATH"
elif [ -n "$NOTARY_KEY_FILE" ] && [ -n "$NOTARY_KEY_ID" ] && [ -n "$NOTARY_ISSUER" ]; then
    echo "==> Submitting $DMG_NAME to Apple Notary Service via API Key..."
    xcrun notarytool submit "$DMG_PATH" \
        --key "$NOTARY_KEY_FILE" \
        --key-id "$NOTARY_KEY_ID" \
        --issuer "$NOTARY_ISSUER" \
        --wait
    echo "==> Stapling notarization ticket to DMG..."
    xcrun stapler staple "$DMG_PATH"
else
    echo "==> Notice: Notary credentials not supplied. Skipping notarization (requires Q-03)."
fi

# 7. Create ZIP archive
ZIP_NAME="${APP_NAME}-v${VERSION}-macos-${ARCH}.zip"
ZIP_PATH="$DIST_DIR/$ZIP_NAME"
echo "==> Creating ZIP archive: $ZIP_NAME..."
ditto -c -k --sequesterRsrc --keepParent "$BUNDLE_DIR" "$ZIP_PATH"

# 8. Create canonical generic links for release direct downloads
cp "$DMG_PATH" "$DIST_DIR/${APP_NAME}.dmg"
cp "$ZIP_PATH" "$DIST_DIR/${APP_NAME}.zip"

# 9. Generate SHA256 checksums
echo "==> Generating SHA256 checksums..."
(
    cd "$DIST_DIR"
    shasum -a 256 *.dmg *.zip > SHA256SUMS.txt
)

echo "================================================================="
echo " Packaging completed successfully!"
echo " Artifacts located in: $DIST_DIR"
ls -lh "$DIST_DIR"
echo "================================================================="
