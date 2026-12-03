#include <algorithm>
#include <cctype>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <fstream>
#include <iostream>
#include <sstream>
#include <string>
#ifdef _WIN32
#include <process.h>
#else
#include <unistd.h>
#endif
#include <vector>

#include "transcribe.h"
#include "vad.h"

namespace {

static void stderr_log_cb(transcribe_log_level /*level*/, const char * text, void * /*user_data*/) {
    if (text && *text) {
        std::fprintf(stderr, "[transcribe] %s\n", text);
    }
}

static std::string json_escape(const std::string & in) {
    std::string out;
    out.reserve(in.size() + 16);
    for (unsigned char c : in) {
        switch (c) {
            case '\"': out += "\\\""; break;
            case '\\': out += "\\\\"; break;
            case '\b': out += "\\b"; break;
            case '\f': out += "\\f"; break;
            case '\n': out += "\\n"; break;
            case '\r': out += "\\r"; break;
            case '\t': out += "\\t"; break;
            default:
                if (c < 0x20) {
                    char buf[8];
                    std::snprintf(buf, sizeof(buf), "\\u%04x", c);
                    out += buf;
                } else {
                    out.push_back(static_cast<char>(c));
                }
        }
    }
    return out;
}

static std::string extract_json_string(const std::string & line, const std::string & key) {
    const std::string needle = "\"" + key + "\"";
    std::size_t pos = line.find(needle);
    if (pos == std::string::npos) return "";
    pos = line.find(':', pos + needle.size());
    if (pos == std::string::npos) return "";
    pos++;
    while (pos < line.size() && std::isspace(static_cast<unsigned char>(line[pos]))) pos++;
    if (pos >= line.size() || line[pos] != '\"') return "";
    pos++;
    std::string out;
    while (pos < line.size()) {
        char c = line[pos++];
        if (c == '\"') return out;
        if (c == '\\' && pos < line.size()) {
            char esc = line[pos++];
            switch (esc) {
                case '\"': out.push_back('\"'); break;
                case '\\': out.push_back('\\'); break;
                case '/':  out.push_back('/'); break;
                case 'n':  out.push_back('\n'); break;
                case 'r':  out.push_back('\r'); break;
                case 't':  out.push_back('\t'); break;
                default:   out.push_back(esc); break;
            }
        } else {
            out.push_back(c);
        }
    }
    return "";
}

static bool load_wav_pcm16_float(const std::string & path, std::vector<float> & out_pcm, std::string & out_err) {
    std::ifstream f(path, std::ios::binary | std::ios::ate);
    if (!f) {
        out_err = "Could not open WAV file: " + path;
        return false;
    }
    const std::streamsize size = f.tellg();
    if (size < 44) {
        out_err = "WAV file too small";
        return false;
    }
    f.seekg(0, std::ios::beg);
    std::vector<uint8_t> bytes(static_cast<std::size_t>(size));
    if (!f.read(reinterpret_cast<char *>(bytes.data()), size)) {
        out_err = "Could not read WAV file bytes";
        return false;
    }
    if (std::memcmp(bytes.data(), "RIFF", 4) != 0 || std::memcmp(bytes.data() + 8, "WAVE", 4) != 0) {
        out_err = "Invalid RIFF/WAVE header";
        return false;
    }

    uint16_t channels = 1;
    uint32_t sample_rate = 16000;
    uint16_t bits_per_sample = 16;
    std::size_t data_offset = 0;
    std::size_t data_size = 0;

    std::size_t offset = 12;
    while (offset + 8 <= bytes.size()) {
        uint32_t chunk_sz = static_cast<uint32_t>(bytes[offset + 4])
                          | (static_cast<uint32_t>(bytes[offset + 5]) << 8)
                          | (static_cast<uint32_t>(bytes[offset + 6]) << 16)
                          | (static_cast<uint32_t>(bytes[offset + 7]) << 24);
        if (std::memcmp(bytes.data() + offset, "fmt ", 4) == 0 && offset + 8 + 16 <= bytes.size()) {
            const uint8_t * p = bytes.data() + offset + 8;
            channels = static_cast<uint16_t>(p[2] | (p[3] << 8));
            sample_rate = static_cast<uint32_t>(p[4]) | (static_cast<uint32_t>(p[5]) << 8)
                        | (static_cast<uint32_t>(p[6]) << 16) | (static_cast<uint32_t>(p[7]) << 24);
            bits_per_sample = static_cast<uint16_t>(p[14] | (p[15] << 8));
        } else if (std::memcmp(bytes.data() + offset, "data", 4) == 0) {
            data_offset = offset + 8;
            data_size = std::min<std::size_t>(chunk_sz, bytes.size() - data_offset);
            break;
        }
        std::size_t padded = static_cast<std::size_t>(chunk_sz) + (chunk_sz & 1U);
        if (offset + 8 + padded <= offset) break;
        offset += 8 + padded;
    }

    if (data_offset == 0 || data_size < 2) {
        out_err = "Missing PCM data chunk in WAV";
        return false;
    }
    if (bits_per_sample != 16 || channels < 1 || sample_rate != 16000) {
        out_err = "Expected 16 kHz 16-bit PCM WAV";
        return false;
    }

    const std::size_t frame_bytes = static_cast<std::size_t>(channels) * 2U;
    const std::size_t n_frames = data_size / frame_bytes;
    out_pcm.resize(n_frames);
    for (std::size_t i = 0; i < n_frames; ++i) {
        double sum = 0.0;
        for (uint16_t ch = 0; ch < channels; ++ch) {
            std::size_t idx = data_offset + i * frame_bytes + ch * 2U;
            int16_t s = static_cast<int16_t>(bytes[idx] | (bytes[idx + 1] << 8));
            sum += static_cast<double>(s) / 32768.0;
        }
        out_pcm[i] = static_cast<float>(sum / static_cast<double>(channels));
    }
    return !out_pcm.empty();
}

struct EngineState {
    struct transcribe_model * asr_model = nullptr;
    struct transcribe_session * asr_session = nullptr;
    std::string asr_path;
    std::string asr_backend_mode = "auto";

    struct transcribe_model * vad_model = nullptr;
    struct transcribe_vad_session * vad_session = nullptr;
    std::string vad_path;

    void clear_asr() {
        if (asr_session) { transcribe_session_free(asr_session); asr_session = nullptr; }
        if (asr_model) { transcribe_model_free(asr_model); asr_model = nullptr; }
        asr_path.clear();
    }

    void clear_vad() {
        if (vad_session) { transcribe_vad_session_free(vad_session); vad_session = nullptr; }
        if (vad_model) { transcribe_model_free(vad_model); vad_model = nullptr; }
        vad_path.clear();
    }
};

static void write_json(const std::string & json) {
    std::printf("%s\n", json.c_str());
    std::fflush(stdout);
}

static void write_error(int code, const std::string & message) {
    write_json("{\"ok\":false,\"code\":" + std::to_string(code) + ",\"error\":\"" + json_escape(message) + "\"}");
}

}  // namespace

int main() {
    transcribe_log_set(stderr_log_cb, nullptr);
    EngineState state;

    std::string line;
    while (std::getline(std::cin, line)) {
        if (!line.empty() && line.back() == '\r') line.pop_back();
        if (line.empty()) continue;
        const std::string cmd = extract_json_string(line, "cmd");

        if (cmd == "ping") {
            write_json("{\"ok\":true,\"version\":\"" + json_escape(transcribe_version()) + "\"}");
            continue;
        }

        if (cmd == "unload" || cmd == "quit") {
            write_json("{\"ok\":true,\"unloaded\":true}");
            std::fflush(stdout);
            std::fflush(stderr);
            _exit(0);
        }

        if (cmd == "load_vad") {
            const std::string path = extract_json_string(line, "path");
            if (path.empty()) {
                write_error(TRANSCRIBE_ERR_INVALID_ARG, "Missing VAD model path");
                continue;
            }
            if (state.vad_session && state.vad_path == path) {
                write_json("{\"ok\":true,\"vad_loaded\":true}");
                continue;
            }
            state.clear_vad();
            struct transcribe_model_load_params lparams;
            transcribe_model_load_params_init(&lparams);
            lparams.backend = TRANSCRIBE_BACKEND_CPU;

            struct transcribe_model * m = nullptr;
            transcribe_status st = transcribe_model_load_file(path.c_str(), &lparams, &m);
            if (st != TRANSCRIBE_OK || !m) {
                write_error(st, std::string("VAD load failed: ") + transcribe_status_string(st));
                continue;
            }
            struct transcribe_vad_session_params vparams;
            transcribe_vad_session_params_init(&vparams);
            struct transcribe_vad_session * vs = nullptr;
            st = transcribe_vad_session_init(m, &vparams, &vs);
            if (st != TRANSCRIBE_OK || !vs) {
                transcribe_model_free(m);
                write_error(st, std::string("VAD session failed: ") + transcribe_status_string(st));
                continue;
            }
            state.vad_model = m;
            state.vad_session = vs;
            state.vad_path = path;
            write_json("{\"ok\":true,\"vad_loaded\":true}");
            continue;
        }

        if (cmd == "load_asr") {
            const std::string path = extract_json_string(line, "path");
            const std::string backend = extract_json_string(line, "backend");
            const std::string req_backend = backend.empty() ? "auto" : backend;
            if (path.empty()) {
                write_error(TRANSCRIBE_ERR_INVALID_ARG, "Missing ASR model path");
                continue;
            }
            if (state.asr_session && state.asr_path == path && state.asr_backend_mode == req_backend) {
                const char * bk = transcribe_model_backend(state.asr_model);
                write_json("{\"ok\":true,\"backend\":\"" + json_escape(bk ? bk : "unknown") + "\"}");
                continue;
            }
            state.clear_asr();

            struct transcribe_model_load_params lparams;
            transcribe_model_load_params_init(&lparams);
            lparams.backend = (req_backend == "cpu") ? TRANSCRIBE_BACKEND_CPU : TRANSCRIBE_BACKEND_AUTO;

            struct transcribe_model * m = nullptr;
            transcribe_status st = transcribe_model_load_file(path.c_str(), &lparams, &m);
            if (st != TRANSCRIBE_OK || !m) {
                write_error(st, std::string("Model load failed: ") + transcribe_status_string(st));
                continue;
            }

            struct transcribe_session_params sparams;
            transcribe_session_params_init(&sparams);
            struct transcribe_session * s = nullptr;
            st = transcribe_session_init(m, &sparams, &s);
            if (st != TRANSCRIBE_OK || !s) {
                transcribe_model_free(m);
                write_error(st, std::string("Session init failed: ") + transcribe_status_string(st));
                continue;
            }

            state.asr_model = m;
            state.asr_session = s;
            state.asr_path = path;
            state.asr_backend_mode = req_backend;
            const char * bk = transcribe_model_backend(m);
            const char * arch = transcribe_model_arch_string(m);
            write_json(
                std::string("{\"ok\":true,\"backend\":\"") + json_escape(bk ? bk : "unknown") +
                "\",\"arch\":\"" + json_escape(arch ? arch : "") + "\"}"
            );
            continue;
        }

        if (cmd == "transcribe_wav") {
            if (!state.asr_session) {
                write_error(TRANSCRIBE_ERR_INVALID_ARG, "No ASR model loaded");
                continue;
            }
            const std::string wav_path = extract_json_string(line, "wav_path");
            const std::string lang = extract_json_string(line, "language");
            std::vector<float> pcm;
            std::string wav_err;
            if (!load_wav_pcm16_float(wav_path, pcm, wav_err)) {
                write_error(TRANSCRIBE_ERR_INVALID_ARG, wav_err);
                continue;
            }

            struct transcribe_run_params rparams;
            transcribe_run_params_init(&rparams);
            rparams.language = lang.empty() ? nullptr : lang.c_str();
            rparams.pnc = transcribe_model_supports(state.asr_model, TRANSCRIBE_FEATURE_PNC)
                ? TRANSCRIBE_PNC_MODE_ON
                : TRANSCRIBE_PNC_MODE_DEFAULT;

            std::vector<std::pair<std::size_t, std::size_t>> spans;
            constexpr std::size_t kThirtySeconds = 16000U * 30U;
            if (state.vad_session && pcm.size() > kThirtySeconds) {
                struct transcribe_vad_params vad_params;
                transcribe_vad_params_init(&vad_params);
                vad_params.max_speech_ms = 28000;
                vad_params.min_silence_ms = 150;
                vad_params.speech_pad_ms = 40;
                if (transcribe_vad_run(state.vad_session, pcm.data(), static_cast<int>(pcm.size()), &vad_params) == TRANSCRIBE_OK) {
                    struct transcribe_vad_result vres;
                    transcribe_vad_result_init(&vres);
                    if (transcribe_vad_get_result(state.vad_session, &vres) == TRANSCRIBE_OK && vres.n_segments > 0) {
                        for (int i = 0; i < vres.n_segments; ++i) {
                            struct transcribe_vad_segment seg;
                            transcribe_vad_segment_init(&seg);
                            if (transcribe_vad_get_segment(state.vad_session, i, &seg) == TRANSCRIBE_OK) {
                                std::size_t s = static_cast<std::size_t>(std::max<int64_t>(0, seg.start_sample));
                                std::size_t e = static_cast<std::size_t>(std::min<int64_t>(static_cast<int64_t>(pcm.size()), seg.end_sample));
                                if (e > s) spans.emplace_back(s, e);
                            }
                        }
                    }
                }
            }
            if (spans.empty()) {
                // Chunk fallback without VAD if audio exceeds 30s
                for (std::size_t off = 0; off < pcm.size(); off += kThirtySeconds) {
                    spans.emplace_back(off, std::min(pcm.size(), off + kThirtySeconds));
                }
            }

            std::string combined;
            std::string detected_lang;
            bool aborted_with_err = false;
            int err_code = 0;
            std::string err_msg;

            for (const auto & span : spans) {
                const int n_seg = static_cast<int>(span.second - span.first);
                if (n_seg <= 0) continue;
                transcribe_status st = transcribe_run(state.asr_session, pcm.data() + span.first, n_seg, &rparams);
                if (st != TRANSCRIBE_OK) {
                    aborted_with_err = true;
                    err_code = static_cast<int>(st);
                    err_msg = std::string("Transcription failed: ") + transcribe_status_string(st);
                    break;
                }
                const char * txt = transcribe_full_text(state.asr_session);
                if (txt && *txt) {
                    if (!combined.empty() && combined.back() != ' ' && txt[0] != ' ') {
                        combined.push_back(' ');
                    }
                    combined += txt;
                }
                if (detected_lang.empty()) {
                    const char * dl = transcribe_detected_language(state.asr_session);
                    if (dl && *dl) detected_lang = dl;
                }
            }

            if (aborted_with_err) {
                write_error(err_code, err_msg);
                continue;
            }
            const char * bk = transcribe_model_backend(state.asr_model);
            write_json(
                std::string("{\"ok\":true,\"text\":\"") + json_escape(combined) +
                "\",\"language\":\"" + json_escape(detected_lang) +
                "\",\"backend\":\"" + json_escape(bk ? bk : "unknown") + "\"}"
            );
            continue;
        }

        write_error(TRANSCRIBE_ERR_INVALID_ARG, "Unknown command: " + cmd);
    }

    _exit(0);
}
