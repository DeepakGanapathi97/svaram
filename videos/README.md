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

## 📦 Final Delivered Media Sizes (VID-05)

Recorded on 2026-11-02. All media under `web/svaram/public/media/`:

| Asset | Format | Resolution | Actual Size | Budget Limit | Status |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Hero 1080p (V1)** | H.264 MP4 | 1920x1080 | **2.21 MB** (2,270,141 B) | 4.0 MB | ✔ PASS |
| **Hero 720p (V1)** | H.264 MP4 | 1280x720 | **941 KB** (963,242 B) | 2.5 MB | ✔ PASS |
| **Hero 720p (V1)** | VP9 WebM | 1280x720 | **1.25 MB** (1,313,915 B) | 2.5 MB | ✔ PASS |
| **Hero Poster** | JPEG | 1920x1080 | **56 KB** (57,191 B) | 150 KB | ✔ PASS |
| **Smart Context (V2)** | H.264 MP4 | 1280x720 | **314 KB** (321,288 B) | 1.5 MB | ✔ PASS |
| **Smart Context (V2)** | VP9 WebM | 1280x720 | **479 KB** (490,809 B) | 1.5 MB | ✔ PASS |
| **Smart Context Poster** | JPEG | 1280x720 | **77 KB** (78,464 B) | 150 KB | ✔ PASS |
| **Languages (V3)** | H.264 MP4 | 1280x720 | **243 KB** (248,910 B) | 1.5 MB | ✔ PASS |
| **Languages (V3)** | VP9 WebM | 1280x720 | **328 KB** (336,048 B) | 1.5 MB | ✔ PASS |
| **Languages Poster** | JPEG | 1280x720 | **89 KB** (91,537 B) | 150 KB | ✔ PASS |
| **Pricing (V4)** | H.264 MP4 | 1280x720 | **196 KB** (200,733 B) | 1.5 MB | ✔ PASS |
| **Pricing (V4)** | VP9 WebM | 1280x720 | **232 KB** (237,722 B) | 1.5 MB | ✔ PASS |
| **Pricing Poster** | JPEG | 1280x720 | **79 KB** (80,981 B) | 150 KB | ✔ PASS |
| **Vertical Reel (V5)** | H.264 MP4 | 1080x1920 | **795 KB** (814,136 B) | 2.5 MB | ✔ PASS |
| **Vertical Reel (V5)** | VP9 WebM | 1080x1920 | **1.00 MB** (1,033,151 B) | 2.5 MB | ✔ PASS |
| **Vertical Poster** | JPEG | 1080x1920 | **28 KB** (28,630 B) | 150 KB | ✔ PASS |
| **Total Media Assets** | **Combined** | — | **10.1 MB** (10,360 KB) | **15.0 MB** | ✔ **PASS** |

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
