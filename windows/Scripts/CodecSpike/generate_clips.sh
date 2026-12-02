#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CLIPS_DIR="$SCRIPT_DIR/clips"
mkdir -p "$CLIPS_DIR"
rm -f "$CLIPS_DIR"/*.wav "$CLIPS_DIR"/*.aac "$CLIPS_DIR"/*.ogg "$CLIPS_DIR/manifest.json"

TMP_DIR="$(mktemp -d /tmp/svaram_codec_spike.XXXXXX)"
cleanup() {
    rm -rf "$TMP_DIR"
}
trap cleanup EXIT INT TERM

generate_clip() {
    local id="$1"
    local category="$2"
    local text="$3"
    local rate="$4"
    local voice="$5"
    local spoken_ref="$6"

    local tmp_aiff="$TMP_DIR/${id}.aiff"
    local wav_out="$CLIPS_DIR/${id}.wav"
    local aac_out="$CLIPS_DIR/${id}.aac"

    say -v "$voice" -r "$rate" "$text" -o "$tmp_aiff"
    afconvert -f WAVE -d LEI16@16000 -c 1 "$tmp_aiff" "$wav_out"
    afconvert -f adts -d aac -b 24000 -s 0 -q 127 "$wav_out" "$aac_out"

    local dur
    dur="$(afinfo "$wav_out" | awk '/estimated duration:/ {print $3}')"
    printf "  ✓ %-24s dur=%6ss wav=%7dB aac=%6dB\n" \
        "$id" "$dur" "$(wc -c < "$wav_out")" "$(wc -c < "$aac_out")"

    MANIFEST_ROWS+=("${id}"$'\t'"${category}"$'\t'"${voice}"$'\t'"${dur}"$'\t'"${spoken_ref}")
}

generate_hinglish_stitched() {
    local id="$1"
    local category="$2"
    local seg1="$3"
    local seg2="$4"
    local seg3="$5"
    local spoken_ref="$6"

    local w1="$TMP_DIR/${id}_1.wav"
    local w2="$TMP_DIR/${id}_2.wav"
    local w3="$TMP_DIR/${id}_3.wav"
    local wav_out="$CLIPS_DIR/${id}.wav"
    local aac_out="$CLIPS_DIR/${id}.aac"

    say -v "Lekha" -r 160 "$seg1" -o "$TMP_DIR/${id}_1.aiff"
    afconvert -f WAVE -d LEI16@16000 -c 1 "$TMP_DIR/${id}_1.aiff" "$w1"

    say -v "Rishi" -r 165 "$seg2" -o "$TMP_DIR/${id}_2.aiff"
    afconvert -f WAVE -d LEI16@16000 -c 1 "$TMP_DIR/${id}_2.aiff" "$w2"

    say -v "Lekha" -r 160 "$seg3" -o "$TMP_DIR/${id}_3.aiff"
    afconvert -f WAVE -d LEI16@16000 -c 1 "$TMP_DIR/${id}_3.aiff" "$w3"

    python3 - <<'PY' "$w1" "$w2" "$w3" "$wav_out"
import sys, wave
seg_paths = sys.argv[1:4]
out_path = sys.argv[4]
params = None
frames = []
for p in seg_paths:
    with wave.open(p, "rb") as w:
        if params is None:
            params = w.getparams()
        frames.append(w.readframes(w.getnframes()))
with wave.open(out_path, "wb") as out:
    out.setparams(params)
    for f in frames:
        out.writeframes(f)
PY

    afconvert -f adts -d aac -b 24000 -s 0 -q 127 "$wav_out" "$aac_out"

    local dur
    dur="$(afinfo "$wav_out" | awk '/estimated duration:/ {print $3}')"
    printf "  ✓ %-24s dur=%6ss wav=%7dB aac=%6dB\n" \
        "$id" "$dur" "$(wc -c < "$wav_out")" "$(wc -c < "$aac_out")"

    MANIFEST_ROWS+=("${id}"$'\t'"${category}"$'\t'"Lekha+Rishi"$'\t'"${dur}"$'\t'"${spoken_ref}")
}

MANIFEST_ROWS=()
echo "==> Generating 10 speech clips at 16 kHz mono PCM16 + 24 kbps ADTS AAC baseline..."

# 1. Short English engineering command
T01="Please check the retry logic and verify that Svaram handles HTTP 429 backoff cleanly without dropping the final words."
generate_clip "01_en_short_command" "English short" "$T01" 180 "Samantha" "$T01"

# 2. Short English casual email with fillers and self-correction (exercises Polish mode)
T02="Okay so, um, tell Arjun that we are like two weeks away from shipping the Windows build, no wait, make that ten days."
generate_clip "02_en_fillers_polish" "English fillers" "$T02" 175 "Samantha" "$T02"

# 3. Medium English technical dictation
T03="In Svaram 1.2.1 on Windows 11, we capture 16 kilohertz mono audio, append 0.25 seconds of trailing silence, and stream server-sent events from Gemini 3.5 Flash-Lite with thinking level set to minimal."
generate_clip "03_en_medium_tech" "English technical" "$T03" 175 "Samantha" "$T03"

# 4. Indian English (en-IN) dialect & idioms
T04="Please prepone the morning standup to ten thirty AM IST, share the Supabase RLS migration diff on Slack, and revert before six PM today."
generate_clip "04_en_in_dialect" "Indian English" "$T04" 165 "Rishi" "$T04"

# 5. Hinglish code-switched (Lekha + Rishi)
if say -v '?' | grep -q "^Lekha "; then
    generate_hinglish_stitched \
        "05_hinglish_demo" \
        "Hinglish code-switch" \
        "Yaar, deploy karne se pehle" \
        "Supabase migration aur Gemini streaming benchmark verify kar lena," \
        "kal subah client demo hai." \
        "Yaar, deploy karne se pehle Supabase migration aur Gemini streaming benchmark verify kar lena, kal subah client demo hai."

    # 6. Hinglish billing / numbers
    generate_hinglish_stitched \
        "06_hinglish_billing" \
        "Hinglish numbers" \
        "Bhai, aaj shaam ko" \
        "2 lakh users ke liye billing alert check karna hai," \
        "warna production mein issue aa jayega." \
        "Bhai, aaj shaam ko 2 lakh users ke liye billing alert check karna hai, warna production mein issue aa jayega."
else
    T05="Yaar, deploy karne se pehle Supabase migration aur Gemini streaming benchmark verify kar lena, kal subah client demo hai."
    generate_clip "05_hinglish_demo" "Hinglish code-switch" "$T05" 160 "Rishi" "$T05"
    T06="Bhai, aaj shaam ko 2 lakh users ke liye billing alert check karna hai, warna production mein issue aa jayega."
    generate_clip "06_hinglish_billing" "Hinglish numbers" "$T06" 160 "Rishi" "$T06"
fi

# 7. Hinglish engineering discussion (Rishi)
T07="Arre listen, Ogg Opus 24 kbps encoder test kar rahe hain against AAC baseline, agar latency equal ya better aayi toh Windows mein Concentus use karenge."
generate_clip "07_hinglish_codec" "Hinglish technical" "$T07" 165 "Rishi" "$T07"

# 8. Numbers, thresholds, decimals, paths
T08="Set the threshold to minus 42 decibels, peak minus 28, budget 2500 rupees, and update Config Settings dot JSON before version 2.0.1."
generate_clip "08_en_numbers_symbols" "Numbers and symbols" "$T08" 170 "Samantha" "$T08"

# 9. Clip with long pauses (exercises silence-heavy dictation & CBR/VBR behavior)
T09_SAY="So, I was thinking about the database schema. [[slnc 2500]] We might need to add an index on user ID. [[slnc 3000]] And also [[slnc 2000]] check the query performance under heavy load. [[slnc 3000]] Let me know if that makes sense [[slnc 2500]] before we deploy to production."
T09_REF="So, I was thinking about the database schema. We might need to add an index on user ID. And also check the query performance under heavy load. Let me know if that makes sense before we deploy to production."
generate_clip "09_long_pauses" "Long pauses" "$T09_SAY" 155 "Samantha" "$T09_REF"

# 10. ~60 second continuous speech clip (~195 words @ ~212 wpm -> ~59-60s)
T10="Welcome to the Svaram engineering review. Today we are conducting latency and transcription quality benchmarking for the Windows upload codec decision. When the user dictates inside an editor or AI tool, Svaram captures 16 kilohertz mono audio and streams it in a single pass to Gemini 3.5 Flash-Lite. Our goal is to determine whether managed Ogg Opus encoding at 24 kilobits per second produces transcripts and polished text that match the AAC ADTS baseline at equal or better latency. Windows 11 N editions ship without Media Foundation unless the Media Feature Pack is installed, and some build runners omit it too. Using a portable managed Opus encoder removes that native platform dependency and allows full round-trip encoding tests on any host operating system. Across short commands, Hinglish phrases, silence-heavy pauses, and continuous one-minute dictation, we measure encoded payload size, time to first token, total response duration, and word-level output differences. Please verify every number, version string, and final phrase from the opening sentence through the closing checkpoint so we can finalize the Windows audio architecture with complete confidence."
generate_clip "10_long_60s" "60s continuous" "$T10" 214 "Samantha" "$T10"

python3 - <<'PY' "$CLIPS_DIR/manifest.json" "${MANIFEST_ROWS[@]}"
import json, sys

out_path = sys.argv[1]
rows = sys.argv[2:]
clips = []
for row in rows:
    clip_id, category, voice, dur, ref = row.split("\t", 4)
    clips.append({
        "id": clip_id,
        "category": category,
        "voice": voice,
        "durationSeconds": float(dur),
        "wavFile": f"{clip_id}.wav",
        "aacFile": f"{clip_id}.aac",
        "oggFile": f"{clip_id}.ogg",
        "referenceText": ref,
    })

with open(out_path, "w", encoding="utf-8") as f:
    json.dump({"clips": clips}, f, indent=2, ensure_ascii=False)
PY

echo "==> Generated ${#MANIFEST_ROWS[@]} clips and manifest at $CLIPS_DIR/manifest.json"
