# Svaram Marketing Video Compositions & Pipeline (VID-01)

This directory contains HyperFrames HTML motion graphics and video compositions used for Svaram's landing page, marketing loops, and social releases.

---

## 🛠️ Tooling & Pinned Version

All video compositions use the pinned HyperFrames engine:
```json
"hyperframes@0.8.169"
```

### Development & Preview Loop
To run and preview a composition in the local browser with hot reloading:
```bash
cd videos/svaram-launch
npm run dev
# Or directly:
npx --yes hyperframes@0.8.169 preview
```

### Static Analysis & Linter Check
To validate composition HTML attributes, timing metadata, and asset integrity:
```bash
cd videos/svaram-launch
npm run check
# Or directly:
npx --yes hyperframes@0.8.169 check
```

### Deterministic Headless Render
To render the composition into high-quality video frames and MP4:
```bash
cd videos/svaram-launch
npm run render
# Or directly:
npx --yes hyperframes@0.8.169 render
```

---

## 🚀 Encoding Pipeline (`scripts/encode-video.sh`)

Once a video is rendered from HyperFrames, run the production encoding script to compress, strip audio tracks for web background loops, generate first-frame posters, and enforce byte-size budgets:

### 1. Hero Loop (V1)
```bash
./scripts/encode-video.sh --hero videos/svaram-launch/renders/launch.mp4 svaram-hero web/svaram/public/media
```
Outputs:
- `svaram-hero-1080p.mp4` (Desktop, H.264, yuv420p, +faststart — max 4.0 MB)
- `svaram-hero-720p.mp4` (Mobile, H.264 — max 2.5 MB)
- `svaram-hero-720p.webm` (Mobile, VP9 — max 2.5 MB)
- `svaram-hero-poster.jpg` (First frame — max 150 KB)

### 2. Feature Loops (V2, V3, V4)
```bash
./scripts/encode-video.sh --feature <input.mp4> svaram-smart web/svaram/public/media
```
Outputs:
- `<name>.mp4` (720p, H.264 — max 1.5 MB)
- `<name>.webm` (720p, VP9 — max 1.5 MB)
- `<name>-poster.jpg` (First frame — max 150 KB)

---

## 📊 Strict Size Budgets (06-landing-page-and-videos.md §2)

| Deliverable | Resolution | Format | Max Budget |
| :--- | :--- | :--- | :--- |
| **Hero Loop (Desktop)** | 1080p | H.264 MP4 | **4.0 MB** |
| **Hero Loop (Mobile)** | 720p | H.264 MP4 & VP9 WebM | **2.5 MB** |
| **Feature Loops (V2-V4)**| 720p | H.264 MP4 & VP9 WebM | **1.5 MB** |
| **Poster Images** | Frame 0 | JPEG | **150 KB** |
| **Total Media Assets** | All loops combined | MP4, WebM, JPG | **< 15.0 MB** |

The encoding pipeline (`scripts/encode-video.sh`) automatically inspects the output file sizes and **fails with exit code 1** if any budget is exceeded.

---

## 🔒 Version Control Policy

- **Tracked in Git:**
  - `index.html` (composition structure and DOM elements)
  - `main.js` (GSAP timelines and animation logic)
  - `hyperframes.json` (composition schema and asset paths)
  - `package.json` (pinned scripts and dependencies)
  - `meta.json` (dimensions, duration, framerate)
  - `AGENTS.md` (composition instructions)
  - SVG and small image assets in `assets/`
- **Ignored in Git (`.gitignore`):**
  - Rendered video outputs (`**/renders/`)
  - Intermediate frame caches (`**/frames/`)
  - HyperFrames local caches (`**/.hyperframes/`)
  - Heavy raw audio files (`**/audio/*.wav`, `*.mp3`)
