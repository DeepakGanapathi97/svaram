#!/usr/bin/env bash
# scripts/verify_pre_push.sh
# Pre-push regression, design token parity, functionality, and latency/token parity gate.
# Ensures every feature stays unbroken and response times/prompt sizes stay intact vs. previous version.

set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
MACOS_DIR="$ROOT_DIR/macos"
WINDOWS_DIR="$ROOT_DIR/windows"
cd "$ROOT_DIR"

SKIP_UI="${SKIP_UI:-0}"
SKIP_BASELINE="${SKIP_BASELINE:-0}"
SKIP_WINDOWS="${SKIP_WINDOWS:-0}"
KEEP_UI_SNAPSHOTS="${KEEP_UI_SNAPSHOTS:-0}"
LIVE_BENCH="${LIVE_BENCH:-0}"
ZERO_OID="0000000000000000000000000000000000000000"

TMP_DIR="$(mktemp -d /tmp/svaram_pre_push.XXXXXX)"
PREV_WORKTREE=""
UI_RESTORE_LIST=""

restore_clean_ui_snapshots() {
    if [ -n "$UI_RESTORE_LIST" ] && [ "$KEEP_UI_SNAPSHOTS" != "1" ]; then
        while IFS= read -r rel; do
            [ -z "$rel" ] && continue
            git -C "$ROOT_DIR" checkout -- "$rel" >/dev/null 2>&1 || true
        done <<< "$UI_RESTORE_LIST"
    fi
}

cleanup() {
    restore_clean_ui_snapshots
    if [ -n "$PREV_WORKTREE" ] && [ -d "$PREV_WORKTREE" ]; then
        git -C "$ROOT_DIR" worktree remove --force "$PREV_WORKTREE" >/dev/null 2>&1 || rm -rf "$PREV_WORKTREE"
    fi
    rm -rf "$TMP_DIR"
}
trap cleanup EXIT INT TERM

log_step() {
    printf "\n================================================================================\n"
    printf "▶ %s\n" "$1"
    printf "================================================================================\n"
}

resolve_pkg_dir() {
    local worktree_root="$1"
    if [ -f "$worktree_root/macos/Package.swift" ]; then
        echo "$worktree_root/macos"
    else
        echo "$worktree_root"
    fi
}

compile_parity_runner() {
    local bin_dir="$1"
    local out_bin="$2"
    local bench_src="$3"
    local -a objs=()

    shopt -s nullglob
    local obj_candidate
    for obj_candidate in "$bin_dir"/Svaram*.o; do
        [ "$(basename "$obj_candidate")" = "Svaram.o" ] && continue
        objs+=("$obj_candidate")
    done
    shopt -u nullglob

    if [ "${#objs[@]}" -eq 0 ]; then
        while IFS= read -r -d '' obj; do
            case "$obj" in
                */Svaram.build/*|*/SvaramTests*.build/*|*/SvaramUnitTests*.build/*)
                    continue
                    ;;
            esac
            objs+=("$obj")
        done < <(find "$bin_dir" -path '*/Svaram*.build/*.o' -print0 2>/dev/null || true)
    fi

    if [ "${#objs[@]}" -eq 0 ]; then
        echo "❌ Could not locate compiled Svaram module object files under: $bin_dir" >&2
        return 1
    fi

    local -a include_flags=("-I" "$bin_dir")
    if [ -d "$bin_dir/Modules" ]; then
        include_flags+=("-I" "$bin_dir/Modules")
    fi

    swiftc -O "${include_flags[@]}" "${objs[@]}" \
        "$bench_src" \
        -framework AppKit -framework AVFoundation -framework AudioToolbox -framework Carbon \
        -framework ApplicationServices -framework Security -framework SwiftUI -framework CoreText \
        -framework Speech -framework FoundationModels \
        -o "$out_bin"
}

resolve_compare_ref() {
    local head_sha
    head_sha="$(git rev-parse HEAD)"

    if [ -n "${COMPARE_REF:-}" ] && [ "$COMPARE_REF" != "$ZERO_OID" ]; then
        local resolved
        if resolved="$(git rev-parse --verify "${COMPARE_REF}^{commit}" 2>/dev/null)"; then
            if git diff --quiet && git diff --cached --quiet && [ "$resolved" = "$head_sha" ]; then
                git rev-parse --verify HEAD~1 2>/dev/null || true
                return 0
            fi
            echo "$resolved"
            return 0
        fi
    fi

    if ! git diff --quiet || ! git diff --cached --quiet; then
        if git rev-parse --verify origin/main >/dev/null 2>&1; then
            git rev-parse origin/main
        else
            echo "$head_sha"
        fi
        return 0
    fi

    if git rev-parse --verify origin/main >/dev/null 2>&1; then
        local origin_sha
        origin_sha="$(git rev-parse origin/main)"
        if [ "$origin_sha" != "$head_sha" ]; then
            echo "$origin_sha"
            return 0
        fi
    fi

    git rev-parse --verify HEAD~1 2>/dev/null || true
}

BASELINE_SHA="$(resolve_compare_ref)"

is_windows_relevant_path() {
    case "$1" in
        windows/*|design-system/*|macos/Sources/Svaram/Backend/*|macos/Tests/SvaramTests/WindowsGoldenExportTests.swift|scripts/check_windows_fixtures.sh)
            return 0
            ;;
        *)
            return 1
            ;;
    esac
}

windows_gate_required() {
    if [ -z "${BASELINE_SHA:-}" ]; then
        return 0
    fi

    local changed wt_unstaged wt_staged wt_untracked all_changed path
    changed="$(git diff --name-only --no-renames "${BASELINE_SHA}...HEAD" 2>/dev/null || git diff --name-only --no-renames "${BASELINE_SHA}" HEAD 2>/dev/null || true)"
    wt_unstaged="$(git diff --name-only --no-renames 2>/dev/null || true)"
    wt_staged="$(git diff --name-only --no-renames --cached 2>/dev/null || true)"
    wt_untracked="$(git ls-files --others --exclude-standard 2>/dev/null || true)"
    all_changed="${changed}"$'\n'"${wt_unstaged}"$'\n'"${wt_staged}"$'\n'"${wt_untracked}"

    while IFS= read -r path; do
        [ -z "$path" ] && continue
        if is_windows_relevant_path "$path"; then
            return 0
        fi
    done <<< "$all_changed"

    return 1
}

# ------------------------------------------------------------------------------
# Step 1: Design System Token & Icon Parity Check
# ------------------------------------------------------------------------------
log_step "Step 1/8: Design System Token & Vector Icon Verification"
node "$ROOT_DIR/design-system/scripts/sync-tokens.mjs" --check

# ------------------------------------------------------------------------------
# Step 2: Isolated Native macOS Core Unit & Stress Suites
# ------------------------------------------------------------------------------
log_step "Step 2/8: Native macOS Unit & Stress Suites (cd macos && swift test)"
UNIT_LOG="$TMP_DIR/unit_tests.log"
(cd "$MACOS_DIR" && swift test) 2>&1 | tee "$UNIT_LOG"
if ! grep -Eq "Test run with [0-9]+ tests? in [0-9]+ suites? passed" "$UNIT_LOG"; then
    echo "❌ Expected Swift Testing pass summary banner missing!" >&2
    exit 1
fi

# ------------------------------------------------------------------------------
# Step 3: Node E2E Context & Polishing Verification
# ------------------------------------------------------------------------------
log_step "Step 3/8: E2E Sequence & Smart Polishing Specs"
node "$MACOS_DIR/Tests/E2E/e2e-sequence-tests.spec.js"
node "$MACOS_DIR/Tests/E2E/e2e-smart-polishing.spec.js"

# ------------------------------------------------------------------------------
# Step 4: Competitor & Workspace Hygiene Scrubbing Gate
# ------------------------------------------------------------------------------
log_step "Step 4/8: Competitor & Workspace Hygiene Gate"
COMP_PAT="wis""pr|whis""per flow|elo""quent"
if git grep -iE "$COMP_PAT" -- macos/Sources macos/Tests/E2E macos/Scripts design-system scripts windows ':!windows/Tests/Fixtures/*.gz'; then
    echo "❌ Competitor string found in macos/, design-system/, scripts/, or windows/!" >&2
    exit 1
fi
# AGENTS.md is exempt: its section 5 names the knowledge vault so agents sync documents into it.
VAULT_PAT="Sec""ond Brain|obsid""ian vault|\.obsid""ian/|docs/01-"
if git grep -iE "$VAULT_PAT" -- README.md design-system macos/README.md windows android ':!scripts/verify_pre_push.sh' ':!windows/Tests/Fixtures/*.gz'; then
    echo "❌ External vault or retired docs reference found in repository documentation/scripts!" >&2
    exit 1
fi
echo "✓ Cleanliness check passed (0 competitor hits, 0 vault/retired-doc leaks)."

# ------------------------------------------------------------------------------
# Step 5: Ephemeral UI Snapshot Validation (--validate-ui)
# ------------------------------------------------------------------------------
log_step "Step 5/8: UI Render Validation (cd macos && swift run Svaram --validate-ui)"
if [ "$SKIP_UI" = "1" ]; then
    echo "↷ Skipped UI render validation (SKIP_UI=1)."
else
    DIRTY_UI_BEFORE="$(git status --porcelain -- macos/ui | awk '{print $2}' || true)"
    for png_file in "$MACOS_DIR"/ui/*.png; do
        [ -e "$png_file" ] || continue
        rel="macos/ui/$(basename "$png_file")"
        if ! printf '%s\n' "$DIRTY_UI_BEFORE" | grep -qx "$rel"; then
            UI_RESTORE_LIST="${UI_RESTORE_LIST}${rel}"$'\n'
        fi
    done

    (cd "$MACOS_DIR" && swift run Svaram --validate-ui)

    EXPECTED_PNGS=(
        "01_record_tab.png" "02_history_tab.png" "03_dictionaries_tab.png"
        "04_settings_compact_default.png" "04b_settings_direct_verbatim_mode.png"
        "05_settings_model_selector_expanded.png" "06_settings_style_presets_expanded.png"
        "07_settings_prompt_editor_expanded.png" "08_settings_shortcuts_and_diagnostics_expanded.png"
        "09_setup_tab.png" "10_floating_pill_listening.png"
        "11_floating_pill_processing.png" "12_floating_pill_completed.png"
        "13_studio_dark.png" "14_transcripts_dark.png" "15_preferences_dark.png" "16_studio_empty.png"
    )
    for png in "${EXPECTED_PNGS[@]}"; do
        png_path="$MACOS_DIR/ui/$png"
        if [ ! -s "$png_path" ]; then
            echo "❌ Missing or empty UI snapshot: macos/ui/$png" >&2
            exit 1
        fi
    done
    echo "✓ Verified all ${#EXPECTED_PNGS[@]} UI snapshots rendered cleanly."

    if [ "$KEEP_UI_SNAPSHOTS" != "1" ]; then
        restore_clean_ui_snapshots
        UI_RESTORE_LIST=""
        echo "✓ Restored clean unmodified macos/ui/*.png snapshots per AGENTS.md."
    fi
fi

# ------------------------------------------------------------------------------
# Step 6: Release Build + Baseline vs. Current Latency & Token Parity Gate
# ------------------------------------------------------------------------------
log_step "Step 6/8: Release Build & Baseline Parity Gate (Compare vs ${BASELINE_SHA:0:7})"
(cd "$MACOS_DIR" && swift build -c release)
CUR_BIN="$(cd "$MACOS_DIR" && swift build -c release --show-bin-path)"
if [ ! -x "$CUR_BIN/Svaram" ]; then
    echo "❌ Missing Release executable at $CUR_BIN/Svaram" >&2
    exit 1
fi
CUR_SIZE="$(du -h "$CUR_BIN/Svaram" | awk '{print $1}')"
echo "✓ Current Release binary built ($CUR_SIZE at $CUR_BIN/Svaram)"

PARITY_BENCH="$MACOS_DIR/Scripts/parity_benchmark.swift"
compile_parity_runner "$CUR_BIN" "$TMP_DIR/cur_bench" "$PARITY_BENCH"
"$TMP_DIR/cur_bench" --json > "$TMP_DIR/cur_parity.json" 2>"$TMP_DIR/cur_bench.err"

if [ "$SKIP_BASELINE" = "1" ] || [ -z "$BASELINE_SHA" ]; then
    echo "↷ Skipped baseline comparison (SKIP_BASELINE=$SKIP_BASELINE, BASELINE_SHA='${BASELINE_SHA:-none}')."
    python3 - <<'PY' "$TMP_DIR/cur_parity.json"
import json, sys
cur = json.load(open(sys.argv[1]))
print("=== CURRENT RELEASE BASELINE SNAPSHOT ===")
for k, v in sorted(cur["prompt_chars"].items()):
    print(f"  prompt {k:24s}: {v:5d} chars (~{cur['prompt_est_tokens'][k]:4d} tok)")
for k, v in sorted(cur["latency_us"].items()):
    print(f"  latency {k:38s}: {v/1000.0:7.3f} ms")
PY
else
    PREV_WORKTREE="$(mktemp -d /tmp/svaram_baseline.XXXXXX)"
    rmdir "$PREV_WORKTREE"
    git worktree add --detach "$PREV_WORKTREE" "$BASELINE_SHA" >/dev/null
    PREV_PKG_DIR="$(resolve_pkg_dir "$PREV_WORKTREE")"
    PREV_BENCH_SRC="$PREV_WORKTREE/macos/Scripts/parity_benchmark.swift"
    if [ ! -f "$PREV_BENCH_SRC" ]; then
        PREV_BENCH_SRC="$PREV_WORKTREE/scripts/parity_benchmark.swift"
    fi
    if [ ! -f "$PREV_BENCH_SRC" ]; then
        PREV_BENCH_SRC="$PARITY_BENCH"
    fi

    echo "▶ Building Release baseline $BASELINE_SHA in isolated worktree ($PREV_PKG_DIR)..."
    (cd "$PREV_PKG_DIR" && swift build -c release)
    PREV_BIN="$(cd "$PREV_PKG_DIR" && swift build -c release --show-bin-path)"

    if ! compile_parity_runner "$PREV_BIN" "$TMP_DIR/prev_bench" "$PREV_BENCH_SRC"; then
        echo "❌ Failed compiling parity_benchmark.swift against baseline $BASELINE_SHA" >&2
        exit 1
    fi
    "$TMP_DIR/prev_bench" --json > "$TMP_DIR/prev_parity.json" 2>"$TMP_DIR/prev_bench.err"

    python3 - <<'PY' "$BASELINE_SHA" "$TMP_DIR/prev_parity.json" "$TMP_DIR/cur_parity.json"
import json, sys

baseline_sha = sys.argv[1][:7]
prev = json.load(open(sys.argv[2]))
cur = json.load(open(sys.argv[3]))

failures = []

print(f"\n=== PROMPT PREFILL SIZE PARITY ({baseline_sha} vs Current) ===")
print(f"{'Feature / Surface':30s} | {'Prev':>8s} | {'Cur':>8s} | {'Delta':>9s} | Status")
print("-" * 76)
for key in sorted(cur["prompt_chars"].keys()):
    p = prev["prompt_chars"].get(key)
    c = cur["prompt_chars"][key]
    if p is None:
        print(f"{key:30s} | {'N/A':>8s} | {c:8d} | {'NEW':>9s} | PASS")
        continue
    pct = ((c - p) / p * 100.0) if p > 0 else 0.0
    if key == "direct_verbatim":
        limit = max(p * 1.15, p + 120)
    elif key.startswith("smart_"):
        limit = max(p * 1.15, p + 250)
    else:
        limit = max(p * 1.30, p + 700)
    ok = c <= limit
    status = "PASS" if ok else f"FAIL (> {int(limit)})"
    if not ok:
        failures.append(f"Prompt size regression in '{key}': {p} -> {c} chars (limit {int(limit)})")
    print(f"{key:30s} | {p:8d} | {c:8d} | {pct:+8.1f}% | {status}")

print(f"\n=== FEATURE PIPELINE LATENCY PARITY ({baseline_sha} vs Current) ===")
print(f"{'Pipeline Benchmark':40s} | {'Prev(ms)':>8s} | {'Cur(ms)':>8s} | {'Ratio':>6s} | Status")
print("-" * 82)
for key in sorted(cur["latency_us"].keys()):
    p_us = prev["latency_us"].get(key)
    c_us = cur["latency_us"][key]
    if p_us is None:
        print(f"{key:40s} | {'N/A':>8s} | {c_us/1000.0:8.3f} | {'NEW':>6s} | PASS")
        continue
    p_ms = p_us / 1000.0
    c_ms = c_us / 1000.0
    ratio = (c_ms / p_ms) if p_ms > 0 else 1.0
    if p_ms < 5.0:
        limit_ms = max(p_ms * 1.65 + 0.05, p_ms + 0.25)
    else:
        limit_ms = max(p_ms * 1.35 + 2.0, p_ms + 10.0)
    ok = c_ms <= limit_ms
    if ok:
        status = "FASTER" if c_ms < p_ms * 0.92 else "PASS"
    else:
        status = f"FAIL (> {limit_ms:.3f}ms)"
        failures.append(f"Latency regression in '{key}': {p_ms:.3f}ms -> {c_ms:.3f}ms (limit {limit_ms:.3f}ms)")
    print(f"{key:40s} | {p_ms:8.3f} | {c_ms:8.3f} | {ratio:5.2f}x | {status}")

if failures:
    print("\n❌ PARITY GATE FAILED:")
    for f in failures:
        print(f"  - {f}")
    sys.exit(1)

print("\n✓ All prompt sizes and per-feature latencies are within parity/improved bounds!")
PY
fi

# ------------------------------------------------------------------------------
# Step 7: Windows Portable Tests
# ------------------------------------------------------------------------------
WINDOWS_REQUIRED=0
if windows_gate_required; then
    WINDOWS_REQUIRED=1
fi

log_step "Step 7/8: Windows Portable Tests (cd windows && dotnet test Svaram.Portable.slnx)"
if [ "$SKIP_WINDOWS" = "1" ]; then
    echo "⚠️  WARNING: SKIP_WINDOWS=1 is set — skipping Windows portable tests! Do NOT push Windows or shared changes without running them."
elif [ "$WINDOWS_REQUIRED" -eq 0 ]; then
    echo "↷ Skipped Windows portable tests (no changes touching windows/, design-system/, macos/Sources/Svaram/Backend/, WindowsGoldenExportTests.swift, or check_windows_fixtures.sh)."
else
    if ! command -v dotnet >/dev/null 2>&1; then
        echo "❌ 'dotnet' is required for Windows portable tests but was not found on PATH." >&2
        echo "   Install the .NET 10 SDK with: brew install dotnet@10" >&2
        exit 1
    fi
    (cd "$WINDOWS_DIR" && dotnet test Svaram.Portable.slnx)
fi

# ------------------------------------------------------------------------------
# Step 8: Windows Parity Fixtures
# ------------------------------------------------------------------------------
log_step "Step 8/8: Windows Parity Fixtures (./scripts/check_windows_fixtures.sh)"
if [ "$SKIP_WINDOWS" = "1" ]; then
    echo "⚠️  WARNING: SKIP_WINDOWS=1 is set — skipping Windows parity fixtures! Do NOT push Windows or shared changes without verifying golden parity."
elif [ "$WINDOWS_REQUIRED" -eq 0 ]; then
    echo "↷ Skipped Windows parity fixtures (no changes touching windows/, design-system/, macos/Sources/Svaram/Backend/, WindowsGoldenExportTests.swift, or check_windows_fixtures.sh)."
else
    "$ROOT_DIR/scripts/check_windows_fixtures.sh"
fi

# ------------------------------------------------------------------------------
# Optional Live Gemini API Latency Benchmark (when GEMINI_API_KEY or LIVE_BENCH=1)
# ------------------------------------------------------------------------------
if [ -n "${GEMINI_API_KEY:-}" ] || [ "$LIVE_BENCH" = "1" ]; then
    log_step "Bonus: Live Gemini 3.5 Flash-Lite API SLA Verification"
    if [ ! -f /tmp/speech_10s.wav ]; then
        bash "$MACOS_DIR/Scripts/generate_test_audio.sh"
    fi
    LIVE_LOG="$TMP_DIR/live_bench.log"
    swift "$MACOS_DIR/Scripts/run_latency_benchmark.swift" 2>&1 | tee "$LIVE_LOG"
    python3 - <<'PY' "$LIVE_LOG"
import re, sys

text = open(sys.argv[1]).read()
failures = []
checked = 0
for line in text.splitlines():
    m = re.match(r"^\|\s*([^|]+)\|\s*[^|]+\|\s*([^|]+)\|\s*[^|]+\|\s*(\d+)\s*ms\s*\|", line)
    if not m:
        continue
    name, mode, ms_str = m.group(1).strip(), m.group(2).strip(), int(m.group(3))
    checked += 1
    if "Short Prompt" in name and mode == "Direct" and ms_str > 1600:
        failures.append(f"Direct Short SLA exceeded: {ms_str}ms > 1600ms")
    elif "Medium Speech" in name and mode == "Smart Contextual" and ms_str > 3500:
        failures.append(f"Smart Contextual Medium SLA exceeded: {ms_str}ms > 3500ms")
    elif "Fast Continuous" in name and mode == "Structured Prompt" and ms_str > 4500:
        failures.append(f"Structured Prompt SLA exceeded: {ms_str}ms > 4500ms")

if checked == 0:
    failures.append("Live benchmark produced zero completed rows.")
if failures:
    print("\n❌ LIVE SLA GATE FAILED:")
    for f in failures:
        print(f"  - {f}")
    sys.exit(1)
print(f"\n✓ Verified {checked} live Gemini SLA rows.")
PY
else
    printf "\n[LIVE_BENCH] Skipped live Gemini API call (set GEMINI_API_KEY=... or LIVE_BENCH=1 to include live network SLAs).\n"
fi

printf "\n🎉 PRE-PUSH VERIFICATION PASSED COMPLETELY!\n"
