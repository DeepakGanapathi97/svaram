#!/usr/bin/env bash
# scripts/encode-video.sh
# Production video encoding pipeline for Svaram web loops (VID-01).
# Encodes to H.264 MP4 (yuv420p, +faststart), VP9 WebM, and first-frame poster JPEG.
# Enforces strict byte size budgets per 06-landing-page-and-videos.md §2.

set -euo pipefail

usage() {
  cat <<EOF
Usage: $0 [OPTIONS] <input-video> <base-name> [output-dir]

Options:
  --hero        Encode as hero loop (Budget: 4.0 MB for 1080p, 2.5 MB for 720p)
  --feature     Encode as feature loop (Budget: 1.5 MB)
  --check-only <file> <max-bytes>   Check whether a file is within budget

Budgets:
  Hero 1080p:    4,194,304 bytes (4.0 MB)
  Hero 720p:     2,621,440 bytes (2.5 MB)
  Feature loop:  1,572,864 bytes (1.5 MB)
  Poster image:    153,600 bytes (150 KB)
EOF
  exit 1
}

# Standalone check mode
if [[ "${1:-}" == "--check-only" ]]; then
  file="${2:-}"
  max_bytes="${3:-}"
  if [[ ! -f "$file" ]]; then
    echo "Error: File $file does not exist" >&2
    exit 1
  fi
  actual_bytes=$(stat -f%z "$file" 2>/dev/null || stat -c%s "$file" 2>/dev/null)
  if (( actual_bytes > max_bytes )); then
    echo "FAIL: $file ($actual_bytes bytes) exceeds budget of $max_bytes bytes" >&2
    exit 1
  else
    echo "PASS: $file ($actual_bytes bytes <= $max_bytes bytes)"
    exit 0
  fi
fi

MODE="--feature"
if [[ "${1:-}" == "--hero" || "${1:-}" == "--feature" ]]; then
  MODE="$1"
  shift
fi

if [[ $# -lt 2 ]]; then
  usage
fi

INPUT="$1"
NAME="$2"
OUTDIR="${3:-web/svaram/public/media}"

if [[ ! -f "$INPUT" ]]; then
  echo "Error: Input file '$INPUT' does not exist." >&2
  exit 1
fi

mkdir -p "$OUTDIR"

# Maximum budgets in bytes
MAX_HERO_1080P=4194304    # 4.0 MB
MAX_HERO_720P=2621440     # 2.5 MB
MAX_FEATURE=1572864       # 1.5 MB
MAX_POSTER=153600         # 150 KB

echo "=================================================="
echo "Svaram Video Encode Pipeline (VID-01)"
echo "Input:  $INPUT"
echo "Target: $NAME ($MODE)"
echo "OutDir: $OUTDIR"
echo "=================================================="

# Helper function to check file size against budget
check_size() {
  local f="$1"
  local max="$2"
  local label="$3"
  local sz
  sz=$(stat -f%z "$f" 2>/dev/null || stat -c%s "$f" 2>/dev/null)
  if (( sz > max )); then
    echo "❌ ERROR: $label ($f) is $sz bytes, exceeding budget of $max bytes!" >&2
    exit 1
  else
    echo "✔ OK: $label ($f) is $sz bytes (limit: $max bytes)"
  fi
}

# 1. Extract first-frame poster JPEG
POSTER_JPG="$OUTDIR/${NAME}-poster.jpg"
echo "Generating poster frame..."
ffmpeg -y -ss 00:00:00.000 -i "$INPUT" -vframes 1 -q:v 2 "$POSTER_JPG" 2>/dev/null

# 2. Encode videos
if [[ "$MODE" == "--hero" ]]; then
  # 1080p Desktop H.264 MP4
  MP4_1080="$OUTDIR/${NAME}-1080p.mp4"
  echo "Encoding 1080p MP4..."
  ffmpeg -y -i "$INPUT" -an -vf "scale=-2:1080" -c:v libx264 -preset slow -crf 24 -pix_fmt yuv420p -movflags +faststart "$MP4_1080" 2>/dev/null

  # 720p Mobile H.264 MP4
  MP4_720="$OUTDIR/${NAME}-720p.mp4"
  echo "Encoding 720p MP4..."
  ffmpeg -y -i "$INPUT" -an -vf "scale=-2:720" -c:v libx264 -preset slow -crf 26 -pix_fmt yuv420p -movflags +faststart "$MP4_720" 2>/dev/null

  # 720p WebM
  WEBM_720="$OUTDIR/${NAME}-720p.webm"
  echo "Encoding 720p WebM..."
  ffmpeg -y -i "$INPUT" -an -vf "scale=-2:720" -c:v libvpx-vp9 -b:v 0 -crf 34 "$WEBM_720" 2>/dev/null

  check_size "$POSTER_JPG" "$MAX_POSTER" "Poster Frame"
  check_size "$MP4_1080" "$MAX_HERO_1080P" "Hero 1080p MP4"
  check_size "$MP4_720" "$MAX_HERO_720P" "Hero 720p MP4"
  check_size "$WEBM_720" "$MAX_HERO_720P" "Hero 720p WebM"

else
  # Feature Loop (720p default, budget: 1.5 MB)
  MP4_FEAT="$OUTDIR/${NAME}.mp4"
  echo "Encoding Feature Loop MP4..."
  ffmpeg -y -i "$INPUT" -an -vf "scale=-2:720" -c:v libx264 -preset slow -crf 26 -pix_fmt yuv420p -movflags +faststart "$MP4_FEAT" 2>/dev/null

  WEBM_FEAT="$OUTDIR/${NAME}.webm"
  echo "Encoding Feature Loop WebM..."
  ffmpeg -y -i "$INPUT" -an -vf "scale=-2:720" -c:v libvpx-vp9 -b:v 0 -crf 34 "$WEBM_FEAT" 2>/dev/null

  check_size "$POSTER_JPG" "$MAX_POSTER" "Poster Frame"
  check_size "$MP4_FEAT" "$MAX_FEATURE" "Feature Loop MP4"
  check_size "$WEBM_FEAT" "$MAX_FEATURE" "Feature Loop WebM"
fi

echo "=================================================="
echo "Encoding and budget verification complete! 🎉"
echo "=================================================="
