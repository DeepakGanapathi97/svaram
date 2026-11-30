#!/bin/bash
set -euo pipefail

cd "$(dirname "$0")"

APP_NAME="Svaram"
BUNDLE_ID="com.deepakganapathi.svaram"
LSREGISTER="/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister"

INSTALL_DIR="${INSTALL_DIR:-/Applications}"
if [ ! -w "$INSTALL_DIR" ]; then
    INSTALL_DIR="${HOME}/Applications"
    mkdir -p "$INSTALL_DIR"
fi
TARGET_APP="${INSTALL_DIR}/${APP_NAME}.app"
LAUNCH_APP="${LAUNCH_APP:-1}"
if [ "${NO_LAUNCH:-0}" = "1" ]; then
    LAUNCH_APP="0"
fi
KEEP_DIST="${KEEP_DIST:-0}"

stop_old_instances() {
    local app_proc
    for app_proc in "Svaram" "Svara"; do
        if pgrep -x "$app_proc" >/dev/null 2>&1; then
            echo "==> Silently stopping running ${app_proc} instance..."
            pkill -TERM -x "$app_proc" >/dev/null 2>&1 || true
            local i=0
            # Up to 12s: the app finishes pasting an in-flight dictation before it quits.
            while pgrep -x "$app_proc" >/dev/null 2>&1 && [ "$i" -lt 60 ]; do
                sleep 0.2
                i=$((i + 1))
            done
            if pgrep -x "$app_proc" >/dev/null 2>&1; then
                pkill -9 -x "$app_proc" >/dev/null 2>&1 || true
            fi
        fi
    done
}

unregister_and_remove_bundle() {
    local bundle_path="$1"
    if [ -e "$bundle_path" ]; then
        "$LSREGISTER" -u "$bundle_path" >/dev/null 2>&1 || true
        rm -rf "$bundle_path"
    fi
}

clear_old_clutter() {
    echo "==> Silently clearing old Svaram/Svara app clutter (preserving user preferences & Keychain)..."
    shopt -s nullglob
    local candidate
    for candidate in \
        "$(pwd)/Svaram"*.app \
        "$(pwd)/Svara"*.app \
        "$(pwd)/dmg_staging" \
        "$(cd .. && pwd)/Svaram"*.app \
        "$(cd .. && pwd)/Svara"*.app \
        "/Applications/Svara"*.app \
        "/Applications/Svaram-"*.app \
        "${HOME}/Applications/Svaram"*.app \
        "${HOME}/Applications/Svara"*.app \
        "${INSTALL_DIR}/Svara"*.app \
        "${INSTALL_DIR}/Svaram-"*.app \
        "$TARGET_APP"
    do
        unregister_and_remove_bundle "$candidate"
    done
    if [ "$INSTALL_DIR" != "/Applications" ] && [ -w "/Applications" ]; then
        unregister_and_remove_bundle "/Applications/Svaram.app"
    fi
    if [ "$KEEP_DIST" != "1" ] && [ -d "dist" ]; then
        rm -f dist/*.dmg dist/*.zip dist/SHA256SUMS.txt
        rmdir dist >/dev/null 2>&1 || true
    fi
    shopt -u nullglob
}

echo "==> Compiling Svaram (Release arm64)..."
swift build -c release
RELEASE_BIN_PATH="$(swift build -c release --show-bin-path)"

# Ensure macOS app icons exist
if [ ! -f "Packaging/Icons/AppIcon.icns" ]; then
    echo "==> Generating Svaram macOS icons..."
    swift Scripts/generate_icons.swift
    iconutil -c icns "Packaging/Icons/AppIcon.iconset" -o "Packaging/Icons/AppIcon.icns"
    rm -rf "Packaging/Icons/AppIcon.iconset"
fi

STAGING_DIR="$(mktemp -d "${TMPDIR:-/tmp}/svaram-build.XXXXXX")"
cleanup_staging() {
    if [ -n "${STAGING_DIR:-}" ] && [ -d "$STAGING_DIR" ]; then
        unregister_and_remove_bundle "${STAGING_DIR}/${APP_NAME}.app"
        rm -rf "$STAGING_DIR"
    fi
}
trap cleanup_staging EXIT

STAGE_APP="${STAGING_DIR}/${APP_NAME}.app"
mkdir -p "${STAGE_APP}/Contents/MacOS"
mkdir -p "${STAGE_APP}/Contents/Resources/Fonts"

cp ".build/release/Svaram" "${STAGE_APP}/Contents/MacOS/Svaram"
cp "Packaging/Info.plist" "${STAGE_APP}/Contents/Info.plist"
# Client key for the hosted proxy: from SVARAM_CLIENT_KEY or an untracked file, never from the repo.
CLIENT_KEY="${SVARAM_CLIENT_KEY:-}"
CLIENT_KEY_SOURCE="environment"
if [ -z "${CLIENT_KEY}" ]; then
    for CLIENT_KEY_FILE in "${HOME}/.config/svaram/client-key" "${HOME}/.config/svaram/client_key"; do
        if [ -f "${CLIENT_KEY_FILE}" ]; then
            CLIENT_KEY="$(tr -d '[:space:]' < "${CLIENT_KEY_FILE}")"
            CLIENT_KEY_SOURCE="${CLIENT_KEY_FILE}"
            break
        fi
    done
fi
if [ -n "${CLIENT_KEY}" ]; then
    /usr/libexec/PlistBuddy -c "Add :SvaramClientKey string ${CLIENT_KEY}" "${STAGE_APP}/Contents/Info.plist" >/dev/null
    echo "==> Embedded proxy client key from ${CLIENT_KEY_SOURCE}"
else
    echo "==> No proxy client key found; the hosted proxy will refuse this build once its key check is on"
fi
cp "Packaging/Icons/AppIcon.icns" "${STAGE_APP}/Contents/Resources/AppIcon.icns"
cp "Packaging/Icons/AppIcon-1024.png" "${STAGE_APP}/Contents/Resources/AppIcon.png"
if [ -d "Sources/Svaram/Resources/Fonts" ]; then
    cp "Sources/Svaram/Resources/Fonts/"*.ttf "${STAGE_APP}/Contents/Resources/Fonts/" 2>/dev/null || true
fi
for bundle_name in "Svaram_SvaramResources.bundle" "Svaram_SvaramCore.bundle"; do
    for search_dir in "${RELEASE_BIN_PATH}" ".build/release"; do
        if [ -d "${search_dir}/${bundle_name}" ]; then
            cp -R "${search_dir}/${bundle_name}" "${STAGE_APP}/Contents/Resources/"
            break
        fi
    done
done
chmod +x "${STAGE_APP}/Contents/MacOS/Svaram"

# Replace any running or old local builds silently before installing the canonical bundle
stop_old_instances
clear_old_clutter

echo "==> Installing canonical bundle to $TARGET_APP..."
cp -R "$STAGE_APP" "$TARGET_APP"
rm -rf "$STAGING_DIR"
STAGING_DIR=""

echo "==> Signing $TARGET_APP with Packaging/Svaram.entitlements and stable designated requirement..."
codesign --force --deep --entitlements "Packaging/Svaram.entitlements" --sign - -r="designated => identifier \"${BUNDLE_ID}\"" "$TARGET_APP"

touch "$TARGET_APP"
"$LSREGISTER" -f "$TARGET_APP" >/dev/null 2>&1 || true

echo "==> Done! Installed $TARGET_APP"
ls -lh "$TARGET_APP/Contents/MacOS/Svaram" "$TARGET_APP/Contents/Resources/AppIcon.icns"

if [ "$LAUNCH_APP" = "1" ]; then
    echo "==> Launching latest $TARGET_APP..."
    open -a "$TARGET_APP"
    wait_count=0
    while ! pgrep -x "$APP_NAME" >/dev/null 2>&1 && [ "$wait_count" -lt 25 ]; do
        sleep 0.2
        wait_count=$((wait_count + 1))
    done
    sleep 1.2
    if ! pgrep -fl "${TARGET_APP}/Contents/MacOS/${APP_NAME}"; then
        echo "❌ ${APP_NAME}.app exited unexpectedly right after launch! Check ~/Library/Logs/DiagnosticReports/${APP_NAME}-*" >&2
        exit 1
    fi
fi
