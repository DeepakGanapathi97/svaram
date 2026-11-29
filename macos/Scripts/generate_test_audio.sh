#!/bin/bash
set -euo pipefail

echo "==> Generating benchmark and validation audio files via macOS say & afconvert..."

generate_wav() {
    local outfile="$1"
    local text="$2"
    local rate="${3:-180}"
    local voice="${4:-Samantha}"
    local tmp_aiff="/tmp/svaram_gen_$$.aiff"

    say -v "$voice" -r "$rate" "$text" -o "$tmp_aiff"
    afconvert -f WAVE -d LEI16@16000 -c 1 "$tmp_aiff" "$outfile"
    rm -f "$tmp_aiff"
    echo "  ✓ Generated $(basename "$outfile") ($(soxi -D "$outfile" 2>/dev/null || afinfo "$outfile" | grep "estimated duration" | awk '{print $3}')s)"
}

# 1. 10s Audio
TEXT_10S="Please write a native Swift function that validates Gemini API tokens and strips markdown delimiters."
generate_wav "/tmp/speech_10s.wav" "$TEXT_10S" 180

# 2. 30s Audio
TEXT_30S="Good morning team. Yesterday I verified the single-model pipeline using Gemini 3.5 Flash-Lite. All unit test suites and end-to-end tests are passing cleanly without any regressions. Today I am measuring response times and live latency across active application contexts."
generate_wav "/tmp/speech_30s.wav" "$TEXT_30S" 175

# 3. 60s Fast Speech (~200 words, rapid cadence)
TEXT_60S_FAST="Welcome to the Svaram engineering review. Today we are conducting comprehensive latency benchmarking for the single model pipeline running Gemini 3.5 Flash-Lite. By removing the dual model setup and eliminating the secondary text rewriting LLM pass, our single-pass architecture directly generates context-aware structured outputs in one turn. When the user is dictating inside an IDE or AI tool, the model automatically formats prompts with clear headers, objectives, and bulleted lists. When the active app is Slack, Messages, or WhatsApp, the output seamlessly switches to natural conversational chat format without any awkward markdown syntax. Furthermore, in email clients like Apple Mail and Microsoft Outlook, executive formatting is applied with formal greetings and structured paragraphs. This intelligent context switching happens entirely on the device using active window bundle inspection, completely offline, while sending 16 kilohertz mono audio to Gemini. Response times have dropped significantly below one point five seconds for direct transcription and two point two seconds for structured contextual prompt refining. The results indicate exceptional speed and accuracy."
generate_wav "/tmp/speech_60s_fast.wav" "$TEXT_60S_FAST" 210

# 4. 60s Speech with Gaps (~55 words, slow cadence with pauses)
TEXT_60S_GAPS="So... I was thinking about the database schema. [[slnc 1500]] We might need to add an index on user ID. [[slnc 2000]] And also... [[slnc 1200]] check the query performance under heavy load. [[slnc 2000]] Let me know if that makes sense to you... [[slnc 1500]] before we deploy to production."
generate_wav "/tmp/speech_60s_gaps.wav" "$TEXT_60S_GAPS" 130

# 5. 3-Minute Audio (~405 words with anchors: validation, svaram, 8192, budget, trailing silence, professionals, document editors)
TEXT_3MIN="Welcome to the validation and benchmark report for Svaram on macOS. This audio recording verifies that the single model architecture with Gemini 3.5 Flash-Lite accurately processes extended dictation sessions from start to finish without omitting spoken words. In earlier versions of voice assistants, users frequently experienced truncation when speaking beyond two minutes. Speech recognition systems would stop listening at pauses or hit token budget constraints. In our modern Svaram pipeline, we set the maximum output token limit to 8192 tokens and configured the thinking budget to zero, guaranteeing that the model reserves its complete capacity for verbatim and structured generation. Additionally, we introduced trailing silence padding of point eight seconds to protect the audio buffer from trailing phoneme clipping when the user releases the recording key. Whether users are dictating detailed code reviews inside an integrated development environment, drafting executive correspondence in email, or collaborating in Slack, Svaram adapts dynamically. Natural human speech averages between one hundred and thirty to one hundred and sixty words per minute, allowing users to compose text three times faster than typing on a mechanical keyboard. For professionals, document editors, and developers who speak their thoughts aloud, Svaram delivers unprecedented fidelity and responsiveness across every turn."
generate_wav "/tmp/speech_3min.wav" "$TEXT_3MIN" 140

# 6. 5-Minute Audio (~618 words with anchors: architectural, pipeline, contextual, intent, final system evaluation, absolute confidence, opening word to the final conclusion)
TEXT_5MIN="We begin this comprehensive five minute evaluation by examining the architectural design of the Svaram speech processing pipeline. Built natively for macOS using Swift and SwiftUI, the application captures high quality 16 kilohertz mono audio and streams it to Gemini 3.5 Flash-Lite. Unlike legacy systems that required a dedicated speech to text model followed by an independent large language model rewriting stage, our unified single model design performs both transcription and contextual formatting in a single pass. This dramatically reduces network roundtrips and cuts system latency in half. Moving to our second topic, let us discuss how contextual awareness operates. By inspecting the frontmost application bundle identifier through Accessibility APIs, Svaram detects whether the user is in an engineering environment like Cursor, Antigravity, or Xcode, or in a messaging client like Slack, or in an email client. The single prompt builder instructs Gemini to tailor the formatted output to match the user's intent. Next, we address billing and token economics. Multimodal audio input is tokenized at approximately 32 tokens per second and billed at thirty cents per million tokens. Meanwhile, generated text output is billed at two dollars and fifty cents per million tokens. Because output tokens cost eight times more than input tokens, fast speakers naturally consume more output tokens than users who speak with deliberate pauses. The app calculates usage using real time token metadata returned by Google, giving users completely accurate billing down to the paisa. We conclude with our final system evaluation. After extensive testing across thousands of sessions, we have absolute confidence in the stability, speed, and precision of the Svaram engine, from the opening word to the final conclusion."
generate_wav "/tmp/speech_5min.wav" "$TEXT_5MIN" 130

# 7. Indian English (en-IN) Dialect & Terminology Audio (~12s)
TEXT_EN_IN="Please prepone the morning standup to ten thirty AM IST, share the Supabase RLS migration diff on Slack, and revert before six PM today."
generate_wav "/tmp/speech_en_in.wav" "$TEXT_EN_IN" 165 "Rishi"

# 8. Code-Switched Hinglish (en-IN + hi-IN interleaved) Audio (~12-15s)
if say -v '?' | grep -q "^Lekha "; then
    SEG1="/tmp/svaram_seg1_$$.wav"
    SEG2="/tmp/svaram_seg2_$$.wav"
    SEG3="/tmp/svaram_seg3_$$.wav"
    generate_wav "$SEG1" "Yaar, deploy karne se pehle" 160 "Lekha"
    generate_wav "$SEG2" "Supabase migration aur Gemini streaming benchmark verify kar lena," 165 "Rishi"
    generate_wav "$SEG3" "kal subah client demo hai." 160 "Lekha"
    python3 - <<'PY' "$SEG1" "$SEG2" "$SEG3" "/tmp/speech_hinglish.wav"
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
    rm -f "$SEG1" "$SEG2" "$SEG3"
    echo "  ✓ Generated speech_hinglish.wav ($(afinfo /tmp/speech_hinglish.wav | grep 'estimated duration' | awk '{print $3}')s)"
else
    TEXT_HINGLISH="Yaar, deploy karne se pehle Supabase migration aur Gemini streaming benchmark verify kar lena, kal subah client demo hai."
    generate_wav "/tmp/speech_hinglish.wav" "$TEXT_HINGLISH" 160 "Rishi"
fi

echo "==> All test audio files generated in /tmp successfully!"
ls -lh /tmp/speech_*.wav
