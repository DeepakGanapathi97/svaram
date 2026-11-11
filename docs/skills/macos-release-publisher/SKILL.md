---
name: macos-release-publisher
description: >
  End-to-end standard operating procedure (SOP) for packaging, signing, tagging,
  and publishing production macOS app releases on GitHub, with user-friendly
  download badges, Gatekeeper troubleshooting, and release documentation.
---

# macOS App GitHub Release SOP & Publishing Guide

This skill provides a battle-tested, repeatable workflow for packaging, signing, and distributing macOS desktop applications (`.dmg` and `.zip`) via GitHub Releases.

---

## 1. Release Architecture & Asset Standards

Every macOS release must provide uniform, predictable assets for end users and package managers:

| Asset Name Format | Format | Target Architecture | Description |
| :--- | :--- | :--- | :--- |
| `{AppName}-v{Version}-macos-arm64.dmg` | DMG Installer | Apple Silicon (M1/M2/M3/M4) | Drag-and-drop installer for Apple Silicon Macs |
| `{AppName}-v{Version}-macos-x86_64.dmg` | DMG Installer | Intel x86_64 | Drag-and-drop installer for Intel Macs (if built) |
| `{AppName}-v{Version}-macos-universal.dmg`| DMG Installer | Universal 2 (arm64 + x86_64)| Single DMG supporting all Macs |
| `{AppName}-v{Version}-macos.zip` | ZIP Archive | Platform default | Standalone portable `.app` bundle |
| `SHA256SUMS.txt` | Plain Text | All | Checksum verification file for all attached assets |

### Versioning Rules
- Follow **Semantic Versioning (SemVer)**: `vMAJOR.MINOR.PATCH` (e.g., `v1.0.0`, `v2.3.0`).
- Prefix Git tags with `v` (e.g. `git tag -a v1.0.0 -m "Release v1.0.0"`).
- Always include `CFBundleShortVersionString` (e.g. `1.0.0`) and `CFBundleVersion` (e.g. `1`) in `Info.plist`.

---

## 2. Packaging & Asset Generation Workflow

### Step 2.1: Compile Release Binary
Compile with release optimizations for arm64 (or universal):
```bash
# Clean build
swift package clean
swift build -c release --arch arm64
```

### Step 2.2: Construct the `.app` Bundle
```bash
APP_NAME="Svaram"
APP_DIR="${APP_NAME}.app"
rm -rf "$APP_DIR"

mkdir -p "$APP_DIR/Contents/MacOS"
mkdir -p "$APP_DIR/Contents/Resources"

# Copy binary, Info.plist, and Icon
cp ".build/arm64-apple-macosx/release/${APP_NAME}" "$APP_DIR/Contents/MacOS/${APP_NAME}"
cp "macos/Info.plist" "$APP_DIR/Contents/Info.plist"
cp "assets/icons/macos/AppIcon.icns" "$APP_DIR/Contents/Resources/AppIcon.icns"
chmod +x "$APP_DIR/Contents/MacOS/${APP_NAME}"
```

### Step 2.3: Code Signing & Hardened Runtime
Sign the bundle with entitlements and designated requirements:

**A. Apple Developer ID (Official Distribution):**
```bash
codesign --force --deep --options runtime \
  --entitlements "macos/${APP_NAME}.entitlements" \
  --sign "Developer ID Application: Your Name (TEAM_ID)" \
  "$APP_DIR"
```

**B. Ad-Hoc / Self-Signed (Local Development / Internal Builds):**
```bash
codesign --force --deep \
  --entitlements "macos/${APP_NAME}.entitlements" \
  --sign - \
  -r="designated => identifier \"com.yourdomain.${APP_NAME,,}\"" \
  "$APP_DIR"
```

### Step 2.4: Create `.dmg` and `.zip` Artifacts
```bash
DIST_DIR="dist"
VERSION="1.0.0"
mkdir -p "$DIST_DIR"

# 1. Create ZIP Archive
ZIP_NAME="${APP_NAME}-v${VERSION}-macos-arm64.zip"
ditto -c -k --sequesterRsrc --keepParent "$APP_DIR" "${DIST_DIR}/${ZIP_NAME}"

# 2. Create Drag-to-Applications DMG Installer
DMG_NAME="${APP_NAME}-v${VERSION}-macos-arm64.dmg"
DMG_STAGING="dmg_staging"
rm -rf "$DMG_STAGING" "${DIST_DIR}/${DMG_NAME}"
mkdir -p "$DMG_STAGING"
cp -R "$APP_DIR" "$DMG_STAGING/"
ln -s /Applications "$DMG_STAGING/Applications"

hdiutil create -volname "${APP_NAME}" \
  -srcfolder "$DMG_STAGING" \
  -ov -format UDZO \
  "${DIST_DIR}/${DMG_NAME}"
rm -rf "$DMG_STAGING"

# 3. Generate SHA256 Checksums
cd "$DIST_DIR"
shasum -a 256 *.dmg *.zip > SHA256SUMS.txt
cd ..
```

---

## 3. GitHub Release Publishing Process

### Option A: Using GitHub CLI (`gh release`) [Automated / Scriptable]
```bash
TAG="v1.0.0"
TITLE="Release 1.0.0 — Official Launch"

gh release create "$TAG" \
  dist/*.dmg dist/*.zip dist/SHA256SUMS.txt \
  --title "$TITLE" \
  --notes-file "docs/releases/v1.0.0-notes.md" \
  --latest
```

### Option B: Using GitHub Web UI [Manual]
1. Navigate to `https://github.com/{owner}/{repo}/releases/new`.
2. Click **Choose a tag**, enter `v1.0.0`, and select **Create new tag on publish**.
3. Target branch: `main`.
4. Release title: `Release 1.0.0`.
5. Paste the standardized Release Notes Markdown (see Section 4).
6. Drag and drop all files from `dist/` (`.dmg`, `.zip`, `SHA256SUMS.txt`) into the **Attach binaries** dropzone.
7. Check **Set as the latest release**.
8. Click **Publish release**.

---

## 4. Standardized Release Notes Template

Use this format for every release changelog:

```markdown
## What's New in v1.0.0 🎉
- **Feature 1:** Summary of main capability.
- **Feature 2:** Voice/AI workflow improvements.

## Enhancements & Polish ⚡
- Reduced audio transcription roundtrip latency.
- Upgraded local credential storage to encrypted macOS Keychain.

## Bug Fixes 🛠️
- Fixed accessibility window focus reactivation on macOS 14+ Sonoma.
- Resolved memory leak in background polling timers.

## Downloads & Checksums
| File | Architecture | Size | SHA256 Hash |
| :--- | :--- | :--- | :--- |
| `Svaram-v1.0.0-macos-arm64.dmg` | Apple Silicon (M1/M2/M3/M4) | ~3.5 MB | `[sha256]` |
| `Svaram-v1.0.0-macos-arm64.zip` | Apple Silicon (Portable) | ~3.2 MB | `[sha256]` |

> **First-time Mac users:** If macOS Gatekeeper shows a warning, see [Installation & Gatekeeper Guide](https://github.com/{owner}/{repo}#macos-installation--gatekeeper).
```

---

## 5. Plug-and-Play README Installation Section

Include this section in the project's root `README.md` to ensure non-technical users can install the application with zero friction:

```markdown
## 📥 Download & Installation

[![Latest Release](https://img.shields.io/github/v/release/{owner}/{repo}?label=Download%20Latest%20Release&color=0B57D0&style=for-the-badge)](https://github.com/{owner}/{repo}/releases/latest)

### Quick Install (macOS)

1. Download **`Svaram-v1.0.0-macos-arm64.dmg`** from the [Latest Releases](https://github.com/{owner}/{repo}/releases/latest) page.
2. Open the downloaded `.dmg` file and drag **Svaram** into your **Applications** folder.
3. Open **Svaram** from Launchpad or Applications.
4. On first launch, grant **Microphone** and **Accessibility** permissions when prompted in System Settings.

---

### 🛡️ macOS Gatekeeper & "Unverified Developer" Notice

Because standalone macOS builds distributed outside the Mac App Store may be ad-hoc signed rather than notarized, macOS may display a Gatekeeper dialog stating:
> *"Svaram can't be opened because Apple cannot check it for malicious software"* or *"developer cannot be verified"*.

**To open Svaram:**
1. Open **System Settings** > **Privacy & Security**.
2. Scroll down to the **Security** section where you will see:
   > *"Svaram was blocked from use because it is not from an identified developer."*
3. Click **Open Anyway** and enter your Mac password or Touch ID.
4. Svaram will open and run normally.

**Or via Terminal (one-line bypass):**
```bash
xattr -cr /Applications/Svaram.app
```
*(This simply clears the quarantine attribute macOS sets on internet-downloaded files).*
```

---

## 6. Clean Latest-Build-Only Rule (Local Machine Hygiene)

Every time you build and install the latest macOS application locally, do NOT leave older builds or stale installers cluttering the machine:

1. **Stop older running app processes silently** before replacing `/Applications/${APP_NAME}.app` so an old binary never remains active in memory.
2. **Silently clear previous `.app` bundles and local build clutter** (`lsregister -u` + remove duplicate `~/Applications`, workspace `./*.app`, staging dirs, and stale `./dist/*.dmg` / `./dist/*.zip` archives unless `KEEP_DIST=1` is explicitly needed for an active GitHub Release upload). Preserve user preferences (`~/Library/Preferences`), `Application Support`, and Keychain entries.
3. **Install one canonical `/Applications/${APP_NAME}.app` and launch it** (`open -a /Applications/${APP_NAME}.app`, unless `NO_LAUNCH=1` in CI) so the latest validated build is immediately running.
4. **Rely on Git for rollback:** Never stockpile old local `.app` versions on disk; if the user explicitly asks to go back to an older version, check out that commit/change in Git, build it cleanly, and clear the superseded build.

---

## 7. Pre-Publish Verification Checklist

- [ ] Release binary compiles with zero warnings under `swift build -c release`.
- [ ] Automated unit test suites pass (`swift run SvaramUnitTests`).
- [ ] `Info.plist` has valid `CFBundleShortVersionString` and `CFBundleVersion`.
- [ ] App bundle signed with proper entitlements and designated requirement.
- [ ] DMG mounts cleanly and contains symlink to `/Applications`.
- [ ] App launches from `/Applications` and requests Accessibility & Mic without crash.
- [ ] `SHA256SUMS.txt` accurately hashes all distribution archives.
- [ ] Git tag matches release version (`vX.Y.Z`).
