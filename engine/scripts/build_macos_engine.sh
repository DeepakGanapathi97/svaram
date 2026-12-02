#!/usr/bin/env bash
set -euo pipefail

ENGINE_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
CACHE_DIR="${ENGINE_DIR}/.cache"
BUILD_DIR="${ENGINE_DIR}/.build"
RUNTIME_DIR="${BUILD_DIR}/runtime"
MANIFEST="${ENGINE_DIR}/manifest.json"

mkdir -p "$CACHE_DIR" "$BUILD_DIR"

ARCH="$(uname -m)"
if [ "$ARCH" = "arm64" ]; then
    TRANSCRIBE_ARCHIVE="transcribe-native-0.5.2-macos-arm64-metal.tar.gz"
    LLAMA_ARCHIVE="llama-b12927-bin-macos-arm64.tar.gz"
    ARCH_KEY="macos_arm64"
else
    TRANSCRIBE_ARCHIVE="transcribe-native-0.5.2-macos-x86_64-cpu.tar.gz"
    LLAMA_ARCHIVE="llama-b12927-bin-macos-x64.tar.gz"
    ARCH_KEY="macos_x86_64"
fi
HEADERS_ARCHIVE="TranscribeCpp.xcframework.zip"

fetch_verified() {
    local section="$1"
    local url_key="$2"
    local sha_key="$3"
    local dest="$4"

    local url expected_sha
    url="$(python3 -c "import json; d=json.load(open('$MANIFEST')); print(d['$section']['$url_key'])")"
    expected_sha="$(python3 -c "import json; d=json.load(open('$MANIFEST')); print(d['$section']['$sha_key'])")"

    if [ ! -f "$dest" ]; then
        echo "==> Downloading $(basename "$dest")..."
        curl -fsSL -L -o "${dest}.part" "$url"
        mv "${dest}.part" "$dest"
    fi

    local actual_sha
    actual_sha="$(shasum -a 256 "$dest" | awk '{print $1}')"
    if [ "$actual_sha" != "$expected_sha" ]; then
        echo "❌ SHA-256 mismatch for $(basename "$dest"): expected $expected_sha, got $actual_sha" >&2
        rm -f "$dest"
        exit 1
    fi
}

fetch_verified "transcribe_cpp" "headers_url" "headers_sha256" "${CACHE_DIR}/${HEADERS_ARCHIVE}"
fetch_verified "transcribe_cpp" "${ARCH_KEY}_url" "${ARCH_KEY}_sha256" "${CACHE_DIR}/${TRANSCRIBE_ARCHIVE}"
fetch_verified "llama_cpp" "${ARCH_KEY}_url" "${ARCH_KEY}_sha256" "${CACHE_DIR}/${LLAMA_ARCHIVE}"

STAGE_TMP="$(mktemp -d "${TMPDIR:-/tmp}/svaram-engine.XXXXXX")"
trap 'rm -rf "$STAGE_TMP"' EXIT

unzip -q "${CACHE_DIR}/${HEADERS_ARCHIVE}" -d "${STAGE_TMP}/headers"
tar -xzf "${CACHE_DIR}/${TRANSCRIBE_ARCHIVE}" -C "${STAGE_TMP}"
tar -xzf "${CACHE_DIR}/${LLAMA_ARCHIVE}" -C "${STAGE_TMP}"

HEADERS_INC="${STAGE_TMP}/headers/TranscribeCpp.xcframework/macos-arm64_x86_64/CTranscribe.framework/Versions/A/Headers"
TRANSCRIBE_DIR="$(find "${STAGE_TMP}" -maxdepth 1 -type d -name 'transcribe-native-*' | head -n 1)"
LLAMA_DIR="${STAGE_TMP}/llama-b12927"

rm -rf "$RUNTIME_DIR"
mkdir -p "${RUNTIME_DIR}/transcribe" "${RUNTIME_DIR}/llama"

cp "${TRANSCRIBE_DIR}/"*.dylib "${RUNTIME_DIR}/transcribe/"
chmod +x "${RUNTIME_DIR}/transcribe/"*.dylib

cp "${LLAMA_DIR}/llama-completion" "${RUNTIME_DIR}/llama/llama-completion"
cp -P "${LLAMA_DIR}/"libllama*.dylib "${LLAMA_DIR}/"libggml*.dylib "${LLAMA_DIR}/"libmtmd*.dylib "${RUNTIME_DIR}/llama/" 2>/dev/null || true
chmod +x "${RUNTIME_DIR}/llama/llama-completion"

echo "==> Compiling svaram-engine (${ARCH})..."
clang++ -std=c++17 -O2 \
    -arch "$ARCH" \
    -mmacosx-version-min=14.0 \
    -I"$HEADERS_INC" \
    -L"${RUNTIME_DIR}/transcribe" \
    -ltranscribe \
    -Wl,-rpath,@executable_path/transcribe \
    "${ENGINE_DIR}/src/main.cpp" \
    -o "${RUNTIME_DIR}/svaram-engine"
chmod +x "${RUNTIME_DIR}/svaram-engine"

echo "==> Built engine runtime in ${RUNTIME_DIR}"
ls -lh "${RUNTIME_DIR}/svaram-engine" "${RUNTIME_DIR}/llama/llama-completion"
