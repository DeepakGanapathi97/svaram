# Svaram Local Inference Engine (`engine/`)

Self-contained C++ local inference runtime bundled into `Svaram.app/Contents/Helpers/`.

## Architecture

1. **`svaram-engine`** (`src/main.cpp`):
   - Isolated child worker over newline-delimited `stdin`/`stdout` JSON commands.
   - Links pinned upstream MIT [`handy-computer/transcribe.cpp`](https://github.com/handy-computer/transcribe.cpp) (`v0.5.2`) for GGUF ASR (`parakeet`, `nemotron`, `canary`, `qwen3_asr`, `whisper`, `sensevoice`, etc.) and Silero VAD (`silero-vad-v6.2`).
   - Apple Silicon uses Metal GPU (`GGML_METAL_NO_RESIDENCY=1` set by parent supervisor) with automatic CPU fallback if backend initialization fails.
   - Unload / shutdown exits immediately via `_exit(0)` so macOS reclaims GPU and anonymous buffers cleanly.

2. **`llama/` (`llama-completion`)**:
   - Pinned upstream MIT [`ggml-org/llama.cpp`](https://github.com/ggml-org/llama.cpp) (`b12927`) isolated in its own directory (`Helpers/llama/`) so its `libggml` shared libraries never conflict with `transcribe.cpp`'s `libggml`.

## Build

```bash
cd engine
./scripts/build_macos_engine.sh
```

Outputs runtime artifacts into `engine/.build/runtime/` (gitignored) ready for `macos/build_app.sh` to copy and codesign inside `Svaram.app/Contents/Helpers/`.
