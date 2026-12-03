#!/usr/bin/env bash
# scripts/check_windows_fixtures.sh
# Exports Windows golden fixtures from macOS Swift tests and verifies byte-for-byte freshness
# against windows/Tests/Fixtures/*.json.gz (or updates them with --write).

set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
FIXTURES_DIR="$ROOT_DIR/windows/Tests/Fixtures"
REGEN_CMD="./scripts/check_windows_fixtures.sh --write"

WRITE_MODE=0
for arg in "$@"; do
    case "$arg" in
        --write)
            WRITE_MODE=1
            ;;
        -h|--help)
            printf "Usage: %s [--write]\n" "$(basename "$0")"
            printf "  (default)  Export macOS goldens to a temp dir and fail if any fixture differs.\n"
            printf "  --write    Regenerate windows/Tests/Fixtures/*.json.gz.\n"
            exit 0
            ;;
        *)
            printf "Unknown argument: %s\n" "$arg" >&2
            printf "Usage: %s [--write]\n" "$(basename "$0")" >&2
            exit 2
            ;;
    esac
done

TMP_DIR="$(mktemp -d "${TMPDIR:-/tmp}/svaram_windows_fixtures.XXXXXX")"
trap 'rm -rf "$TMP_DIR"' EXIT INT TERM

RAW_DIR="$TMP_DIR/raw"
GZ_DIR="$TMP_DIR/gz"
mkdir -p "$RAW_DIR" "$GZ_DIR"

(cd "$ROOT_DIR/macos" && SVARAM_WINDOWS_GOLDENS="$RAW_DIR" swift test --filter WindowsGoldenExport)
(cd "$ROOT_DIR/macos" && SVARAM_PROMPT_GOLDENS="$RAW_DIR/prompts.json" swift test --filter PromptGoldenExport)

FIXTURE_NAMES=(
    "post-processing.json"
    "modes-and-presets.json"
    "context.json"
    "models.json"
    "audio.json"
    "prompts.json"
    "gemini-requests.json"
)

for name in "${FIXTURE_NAMES[@]}"; do
    src="$RAW_DIR/$name"
    if [ ! -s "$src" ]; then
        printf "Missing or empty exported fixture: %s\n" "$src" >&2
        exit 1
    fi
    gzip -9 -n -c "$src" > "$GZ_DIR/${name}.gz"
done

if [ "$WRITE_MODE" -eq 1 ]; then
    mkdir -p "$FIXTURES_DIR"
    for name in "${FIXTURE_NAMES[@]}"; do
        cp "$GZ_DIR/${name}.gz" "$FIXTURES_DIR/${name}.gz"
        printf "Wrote windows/Tests/Fixtures/%s.gz\n" "$name"
    done
    exit 0
fi

DIFF_COUNT=0
for name in "${FIXTURE_NAMES[@]}"; do
    gz_file="${name}.gz"
    expected="$FIXTURES_DIR/$gz_file"
    actual="$GZ_DIR/$gz_file"
    if [ ! -f "$expected" ]; then
        printf "DIFF: windows/Tests/Fixtures/%s is missing.\n" "$gz_file" >&2
        DIFF_COUNT=$((DIFF_COUNT + 1))
    elif ! cmp -s "$actual" "$expected"; then
        printf "DIFF: windows/Tests/Fixtures/%s differs from macOS export.\n" "$gz_file" >&2
        DIFF_COUNT=$((DIFF_COUNT + 1))
    fi
done

if [ "$DIFF_COUNT" -ne 0 ]; then
    printf "Windows golden fixtures are stale (%d file(s) differ). Regenerate with:\n  %s\n" "$DIFF_COUNT" "$REGEN_CMD" >&2
    exit 1
fi

printf "No differences: all %d Windows golden fixtures match macOS.\n" "${#FIXTURE_NAMES[@]}"
