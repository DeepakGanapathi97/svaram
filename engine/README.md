# Svaram Local Inference Engine (`engine/`)

Self-contained C++ local inference runtime bundled into `Svaram.app/Contents/Helpers/` on macOS and `Helpers/` on Windows.

## Architecture

1. **`svaram-engine`** (`src/main.cpp`):
   - Isolated child worker over newline-delimited `stdin`/`stdout` JSON commands.
   - Links pinned upstream MIT [`handy-computer/transcribe.cpp`](https://github.com/handy-computer/transcribe.cpp) (`v0.5.2`) for GGUF ASR (`parakeet`, `nemotron`, `canary`, `qwen3_asr`, `whisper`, `sensevoice`, etc.) and Silero VAD (`silero-vad-v6.2`).
   - Apple Silicon uses Metal GPU (`GGML_METAL_NO_RESIDENCY=1` set by parent supervisor) with automatic CPU fallback if backend initialization fails.
   - Windows uses the pinned CPU/Vulkan `transcribe.cpp` runtime and falls back to CPU when GPU initialization fails.
   - Unload / shutdown exits immediately via `_exit(0)` so macOS reclaims GPU and anonymous buffers cleanly.

2. **`llama-completion`** (`llama/` runtime folder):
   - Pinned upstream MIT [`ggml-org/llama.cpp`](https://github.com/ggml-org/llama.cpp) (`b12927`) isolated in its own runtime directory so its `libggml` shared libraries never conflict with `transcribe.cpp`'s `libggml`.

## Build

`manifest.json` pins every upstream release and SHA-256 checksum. The build scripts download, verify, stage, and compile the worker.

macOS (auto-detects Apple Silicon or Intel):

```bash
cd engine
./scripts/build_macos_engine.sh
```

Windows (x64 or ARM64):

```powershell
cd engine
pwsh ./scripts/build_windows_engine.ps1 -Architecture x64
```

Outputs:

- macOS: `engine/.build/runtime/`
- Windows: `engine/.build/windows-<arch>/runtime/`

The platform build scripts stage the runtime into `Svaram.app/Contents/Helpers/` (macOS, then codesign it) or `Helpers/` (Windows, through the app project).
