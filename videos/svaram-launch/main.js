// main.js
// Svaram 30.0s Product Launch Video - Master Animation & Physics Controller

// 1. PRNG: Seeded mulberry32 (seed 7)
function mulberry32(a) {
  return function() {
    var t = a += 0x6D2B79F5;
    t = Math.imul(t ^ t >>> 15, t | 1);
    t ^= t + Math.imul(t ^ t >>> 7, t | 61);
    return ((t ^ t >>> 14) >>> 0) / 4294967296;
  };
}
const rng = mulberry32(7);

// 2. Physics Presets & Solvers (240 Hz timestep)
const PRESETS = {
  SNAP:   { k: 420, c: 26, m: 1.0 },
  SETTLE: { k: 180, c: 18, m: 1.0 },
  HEAVY:  { k: 90,  c: 14, m: 2.2 },
  FLOAT:  { k: 40,  c: 10, m: 1.0 }
};

function solveSpring({ k, c, m, x0, v0, target, durationSec }) {
  const fps = 60;
  const totalFrames = Math.round(durationSec * fps);
  const subSteps = 4; // 240 Hz
  const dt = (1 / fps) / subSteps;
  const out = new Float32Array(totalFrames);
  let x = x0, v = v0;
  for (let f = 0; f < totalFrames; f++) {
    for (let s = 0; s < subSteps; s++) {
      const a = (-k * (x - target) - c * v) / m;
      v += a * dt;
      x += v * dt;
    }
    out[f] = x;
  }
  return out;
}

function solveGravityBounce({ y0, v0, floorY, g = 2400, restitution = 0.35, durationSec }) {
  const fps = 60;
  const totalFrames = Math.round(durationSec * fps);
  const subSteps = 4;
  const dt = (1 / fps) / subSteps;
  const pos = new Float32Array(totalFrames);
  const sy = new Float32Array(totalFrames);
  const sx = new Float32Array(totalFrames);
  let y = y0, v = v0;
  let squash = 1.0, sqV = 0.0;
  const kSq = 420, cSq = 26;

  for (let f = 0; f < totalFrames; f++) {
    for (let s = 0; s < subSteps; s++) {
      v += g * dt;
      y += v * dt;
      if (y >= floorY) {
        y = floorY;
        if (Math.abs(v) > 30) {
          v = -v * restitution;
          squash = 0.72;
          sqV = 0.0;
        } else {
          v = 0;
        }
      }
      const fSq = -kSq * (squash - 1.0) - cSq * sqV;
      sqV += fSq * dt;
      squash += sqV * dt;
    }
    pos[f] = y;
    sy[f] = squash;
    sx[f] = 1.0 + (1.0 - squash) * 0.78;
  }
  return { pos, sy, sx };
}

// Precompute Scene 1 Amber Bar drop (lands at f36 / 0.6s at floorY=540)
const amberDropSim = solveGravityBounce({
  y0: -150,
  v0: 200,
  floorY: 540,
  g: 2400,
  restitution: 0.35,
  durationSec: 1.5
});

// 3. MASTER GSAP TIMELINE (Seekable, deterministic 0 to 30.0s)
const tl = gsap.timeline({ paused: true });

// Register timeline for HyperFrames capture runner
window.__timelines = window.__timelines || {};
window.__timelines["svaram-launch"] = tl;

// Initial GSAP Setup & Transforms (Zero conflicts with CSS)
gsap.set("#s1-keycap", { y: 240, opacity: 0 });
gsap.set("#s1-transition-line", { xPercent: -50, yPercent: -50, opacity: 0 });
gsap.set("#s2-editor", { xPercent: -50, yPercent: -50, rotateX: 0, opacity: 0 });
gsap.set("#s2-pill", { xPercent: -50, y: 0, opacity: 0 });
gsap.set(".code-line", { y: 12, opacity: 0 });
gsap.set(".transcript-word", { y: 10, opacity: 0 });
gsap.set("#launch-capsule", { xPercent: -50, yPercent: -50, opacity: 0 });
gsap.set("#s3-container", { xPercent: -50, yPercent: -50, rotateX: -180, opacity: 0 });
gsap.set("#s4-container", { xPercent: -50, yPercent: -50, rotateY: -180, opacity: 0 });
gsap.set("#price-stamp", { y: -80, opacity: 0 });
gsap.set("#obsidian-wipe", { xPercent: -50, yPercent: -50, scale: 0 });
gsap.set("#s5-lockup", { xPercent: -50, yPercent: -50, opacity: 0 });
gsap.set("#s5-badge", { scale: 0, opacity: 0 });
gsap.set(".wm-letter", { y: 60, opacity: 0 });
gsap.set("#phonetic-hint", { opacity: 0 });
gsap.set("#svg-cursor", { opacity: 0 });

// Camera FLOAT Drift (continuous slow orbit around 960, 540)
tl.to("#camera-rig", {
  duration: 30.0,
  ease: "none",
  onUpdate: function() {
    const p = this.progress();
    const t = p * 30.0;
    const driftX = Math.sin(t * 0.4) * 12;
    const driftY = Math.cos(t * 0.35) * 8;
    const driftScale = 1.0 + 0.02 * Math.sin(t * 0.25);
    const driftRot = Math.sin(t * 0.3) * 0.35;
    gsap.set("#camera-rig", {
      x: driftX,
      y: driftY,
      scale: driftScale,
      rotation: driftRot
    });
  }
}, 0);

// --- SCENE 1: HOOK (0.0 - 4.0s) ---
// Initial Ribbon position: centered at (960, 540)
gsap.set("#ribbon-container", {
  x: 960 - 70,
  y: 540 - 40,
  opacity: 1
});
// Bars 1, 2, 3, 5 are initially hidden behind bar 4
gsap.set(["#rbar-1", "#rbar-2", "#rbar-3", "#rbar-5"], {
  opacity: 0,
  scaleX: 0,
  x: 0
});
// Amber Bar 4 starts dropped from above
gsap.set("#rbar-4", {
  transformOrigin: "center bottom"
});

// 0.0 - 1.2s: Amber bar drops and bounces using precomputed physics
tl.to({}, {
  duration: 1.5,
  ease: "none",
  onUpdate: function() {
    const frame = Math.min(amberDropSim.pos.length - 1, Math.round(this.progress() * (1.5 * 60)));
    const yPos = amberDropSim.pos[frame];
    const sY = amberDropSim.sy[frame];
    const sX = amberDropSim.sx[frame];
    gsap.set("#ribbon-container", { y: yPos - 40 });
    gsap.set("#rbar-4", { scaleY: sY, scaleX: sX });
  }
}, 0.0);

// 0.8 - 1.9s: Line 1 word tiles drop in word by word (70ms apart)
const wordTiles = document.querySelectorAll(".word-tile");
wordTiles.forEach((tile, idx) => {
  const dropStart = 0.8 + idx * 0.07;
  tl.fromTo(tile, {
    y: -80,
    opacity: 0,
    rotation: (idx % 2 === 0 ? 5 : -5)
  }, {
    y: 0,
    opacity: 1,
    rotation: 0,
    duration: 0.35,
    ease: "back.out(1.8)"
  }, dropStart);
});

// 2.0 - 3.6s: Line 2 types letter-by-letter slow (~50 wpm)
const line2Text = "Your keyboard doesn't.";
const s1Line2El = document.getElementById("s1-line2");
tl.to({}, {
  duration: 1.6,
  ease: "none",
  onUpdate: function() {
    const chars = Math.floor(this.progress() * line2Text.length);
    s1Line2El.textContent = line2Text.slice(0, chars);
  }
}, 2.0);

// 2.4s (f144): 4 ivory bars burst sideways on SNAP with overshoot
tl.to(["#rbar-1", "#rbar-2", "#rbar-3", "#rbar-5"], {
  duration: 0.45,
  opacity: 1,
  scaleX: 1,
  stagger: 0.04,
  ease: "elastic.out(1.1, 0.45)"
}, 2.4);

// 3.0s: ⌥ Option keycap rises from below on SETTLE
tl.to("#s1-keycap", {
  duration: 0.7,
  y: 40,
  opacity: 1,
  ease: "back.out(1.4)"
}, 3.0);

// 3.75s (f225): Keycap presses 14px down, impulse jolts ribbon bars upward
tl.to("#s1-keycap", {
  duration: 0.08,
  y: 54,
  borderBottomWidth: "4px",
  ease: "power2.in"
}, 3.75);
tl.to("#ribbon-container", {
  duration: 0.12,
  y: "-=18",
  ease: "power2.out"
}, 3.78);
tl.to("#ribbon-container", {
  duration: 0.25,
  y: "+=18",
  ease: "bounce.out"
}, 3.9);

// 4.0s (f240) Transition: Line 1 & Line 2 sucked upward; 2px horizontal line shoots outward
tl.to(["#s1-line1", "#s1-line2", "#s1-keycap"], {
  duration: 0.35,
  y: "-=300",
  opacity: 0,
  ease: "power3.in"
}, 4.0);
tl.fromTo("#s1-transition-line", {
  width: 0,
  opacity: 1
}, {
  width: 1280,
  opacity: 1,
  duration: 0.4,
  ease: "power2.out"
}, 4.0);
tl.to("#s1-transition-line", {
  opacity: 0,
  duration: 0.15
}, 4.4);

// --- SCENE 2: PUSH-TO-TALK & AUTO-PASTE (4.0 - 10.0s) ---
// 4.0 - 4.8s: Dark code editor unfolds from center line
tl.fromTo("#s2-editor", {
  opacity: 0,
  scaleX: 0.2,
  scaleY: 0.02
}, {
  opacity: 1,
  scaleX: 1.0,
  duration: 0.4,
  ease: "power2.out"
}, 4.0);
tl.to("#s2-editor", {
  scaleY: 1.0,
  rotateX: 12,
  duration: 0.5,
  ease: "back.out(1.2)"
}, 4.4);

// 4.8s (f288): Ribbon drops to y=880; obsidian pill expands around it
tl.to("#ribbon-container", {
  duration: 0.5,
  x: 960 - 70,
  y: 860,
  ease: "power2.inOut"
}, 4.8);
tl.fromTo("#s2-pill", {
  opacity: 0,
  width: 80
}, {
  opacity: 1,
  width: 760,
  duration: 0.5,
  ease: "elastic.out(1.0, 0.55)"
}, 4.8);

// 5.0 - 8.4s: Dictation words appear in pill one by one
const pWords = [
  "pw-1", "pw-2", "pw-3", "pw-4", "pw-5", "pw-6", "pw-7", "pw-8",
  "pw-9", "pw-10", "pw-11", "pw-12", "pw-13", "pw-14", "pw-15", "pw-16"
];
pWords.forEach((id, idx) => {
  const wordTime = 5.0 + idx * 0.2;
  tl.to(`#${id}`, {
    opacity: 1,
    y: 0,
    duration: 0.15,
    ease: "back.out(2.0)"
  }, wordTime);
});

// 5.0 - 8.4s: Ribbon waveform audio-reactive dancing during listening
tl.to({}, {
  duration: 3.4,
  ease: "none",
  onUpdate: function() {
    const t = this.progress() * 3.4;
    const h1 = 20 + 26 * Math.abs(Math.sin(t * 12 + 0.2));
    const h2 = 24 + 32 * Math.abs(Math.sin(t * 15 + 1.1));
    const h3 = 28 + 36 * Math.abs(Math.sin(t * 14 + 2.3));
    const h4 = 22 + 30 * Math.abs(Math.sin(t * 16 + 0.8));
    const h5 = 18 + 22 * Math.abs(Math.sin(t * 13 + 3.0));
    gsap.set("#rbar-1", { height: h1 });
    gsap.set("#rbar-2", { height: h2 });
    gsap.set("#rbar-3", { height: h3 });
    gsap.set("#rbar-4", { height: h4 });
    gsap.set("#rbar-5", { height: h5 });
  }
}, 5.0);

// 6.6s (f396): "a python script that downloads videos" struck through and tumble out!
tl.to(["#pw-3", "#pw-4", "#pw-5", "#pw-6", "#pw-7", "#pw-8"], {
  className: "+=struck-out",
  duration: 0.05
}, 6.6);
tl.to(["#pw-3", "#pw-4", "#pw-5", "#pw-6", "#pw-7", "#pw-8"], {
  y: 120,
  opacity: 0,
  rotation: (i) => (i % 2 === 0 ? 35 : -35),
  duration: 0.45,
  stagger: 0.03,
  ease: "power2.in"
}, 6.7);

// 8.4s (f504): Hotkey released! ✓ pulses, emerald dot turns amber
tl.to("#pill-status-dot", {
  backgroundColor: "#F59E0B",
  boxShadow: "0 0 14px rgba(245, 158, 11, 0.8)",
  scale: 1.3,
  duration: 0.15,
  yoyo: true,
  repeat: 1
}, 8.4);
tl.to("#pill-ok-btn", {
  scale: 1.25,
  duration: 0.12,
  yoyo: true,
  repeat: 1
}, 8.4);

// 8.6s (f516): Transcript crushes into glowing amber capsule, launches to editor cursor!
tl.fromTo("#launch-capsule", {
  x: 960,
  y: 890,
  scale: 0.4,
  opacity: 1
}, {
  x: 960,
  y: 480,
  scale: 1.0,
  opacity: 1,
  duration: 0.38,
  ease: "power3.inOut"
}, 8.6);
tl.to("#launch-capsule", {
  opacity: 0,
  scale: 2.2,
  duration: 0.08
}, 8.98);

// 9.0s (f540): Impact! Editor recoils 8px and wobbles back on SETTLE
tl.to("#s2-editor", {
  y: "-=8",
  duration: 0.06,
  ease: "power2.out"
}, 9.0);
tl.to("#s2-editor", {
  y: "+=8",
  duration: 0.35,
  ease: "elastic.out(1.2, 0.35)"
}, 9.06);

// 9.0 - 9.6s: Async Python lines cascade in (40ms apart)
const codeLines = ["cline-1", "cline-2", "cline-4", "cline-5", "cline-6", "cline-7"];
codeLines.forEach((id, idx) => {
  tl.to(`#${id}`, {
    opacity: 1,
    y: 0,
    duration: 0.25,
    ease: "back.out(1.6)"
  }, 9.08 + idx * 0.04);
});

// 9.0 - 9.6s: Pill sinks off bottom; ribbon flies to park centered above editor
tl.to("#s2-pill", {
  y: 350,
  opacity: 0,
  duration: 0.5,
  ease: "power2.in"
}, 9.0);
tl.to("#ribbon-container", {
  x: 960 - 70,
  y: 190,
  duration: 0.6,
  ease: "power2.out"
}, 9.0);

// 10.0s (f600) Transition: Editor 180° rotateX flip into Svaram Hub
tl.to("#s2-editor", {
  rotateX: 180,
  opacity: 0,
  duration: 0.6,
  ease: "power2.in"
}, 10.0);
tl.fromTo("#s3-container", {
  rotateX: -180,
  opacity: 0
}, {
  rotateX: 0,
  opacity: 1,
  duration: 0.6,
  ease: "power2.out"
}, 10.3);

// --- SCENE 3: STRUCTURING & 6 STYLES (10.0 - 18.0s) ---
// Ribbon docks at top center of Hub card
tl.to("#ribbon-container", {
  x: 960 - 70,
  y: 226,
  duration: 0.4,
  ease: "power2.out"
}, 10.4);

// Latency counter counts up to 640 ms
const latencyEl = document.getElementById("s3-latency");
tl.to({}, {
  duration: 0.6,
  ease: "power2.out",
  onUpdate: function() {
    const val = Math.round(this.progress() * 640);
    latencyEl.textContent = `⚡ ${String(val).padStart(3, '0')} ms · instant`;
  }
}, 10.4);

// 10.4 - 11.4s: 6 style pills drop from above and clack into centered row
const stylePills = ["sp-1", "sp-2", "sp-3", "sp-4", "sp-5", "sp-6"];
stylePills.forEach((id, idx) => {
  tl.fromTo(`#${id}`, {
    y: -40,
    opacity: 0
  }, {
    y: 0,
    opacity: 1,
    duration: 0.35,
    ease: "back.out(2.0)"
  }, 10.4 + idx * 0.08);
});

// Active pill starts on Structured Prompt (sp-1)
tl.set("#active-style-pill", {
  width: 154,
  x: -285,
  opacity: 1
}, 11.4);
tl.set("#sp-1", { className: "+=active" }, 11.4);

// 12.0s (f720): SVG cursor glides in and clicks Structured Prompt
tl.fromTo("#svg-cursor", {
  x: 1050,
  y: 650,
  opacity: 0
}, {
  x: 710,
  y: 330,
  opacity: 1,
  duration: 0.5,
  ease: "power2.out"
}, 11.5);
tl.to("#sp-1", {
  scale: 0.94,
  duration: 0.08,
  yoyo: true,
  repeat: 1
}, 12.0);

// 12.2s: Word tiles shatter and reassemble into OBJECTIVE, CONTEXT, REQUIREMENTS
tl.fromTo([".section-card"], {
  scaleY: 0.7,
  opacity: 0
}, {
  scaleY: 1.0,
  opacity: 1,
  stagger: 0.1,
  duration: 0.4,
  ease: "back.out(1.5)"
}, 12.2);

// 14.0s (f840): Cursor clicks Key Points (sp-3)
tl.to("#svg-cursor", {
  x: 935,
  y: 330,
  duration: 0.4,
  ease: "power2.out"
}, 13.5);
tl.to("#active-style-pill", {
  x: -42,
  width: 106,
  duration: 0.3,
  ease: "elastic.out(1.1, 0.45)"
}, 14.0);
tl.set(".style-pill", { className: "style-pill" }, 14.0);
tl.set("#sp-3", { className: "+=active" }, 14.0);
tl.to("#s3-content-area", {
  scaleY: 0.85,
  duration: 0.3,
  ease: "power2.out"
}, 14.0);

// 15.0s (f900): Cursor clicks Polish (sp-2)
tl.to("#svg-cursor", {
  x: 825,
  y: 330,
  duration: 0.35,
  ease: "power2.out"
}, 14.6);
tl.to("#active-style-pill", {
  x: -168,
  width: 82,
  duration: 0.3,
  ease: "elastic.out(1.1, 0.45)"
}, 15.0);
tl.set(".style-pill", { className: "style-pill" }, 15.0);
tl.set("#sp-2", { className: "+=active" }, 15.0);
tl.to("#s3-content-area", {
  scaleY: 0.95,
  duration: 0.3,
  ease: "power2.out"
}, 15.0);

// 16.0s (f960): Cursor clicks Short (sp-5) -> squashes to single line
tl.to("#active-style-pill", {
  x: 138,
  width: 76,
  duration: 0.25,
  ease: "power2.out"
}, 16.0);
tl.to("#s3-content-area", {
  scaleY: 0.45,
  duration: 0.25,
  ease: "power2.inOut"
}, 16.0);

// 16.5s (f990): Cursor clicks Long (sp-6) -> stretches tall
tl.to("#active-style-pill", {
  x: 232,
  width: 76,
  duration: 0.25,
  ease: "power2.out"
}, 16.5);
tl.to("#s3-content-area", {
  scaleY: 1.15,
  duration: 0.3,
  ease: "elastic.out(1.2, 0.4)"
}, 16.5);

// 17.0s (f1020): Back to Structured Prompt (sp-1)
tl.to("#active-style-pill", {
  x: -285,
  width: 154,
  duration: 0.3,
  ease: "elastic.out(1.1, 0.45)"
}, 17.0);
tl.to("#s3-content-area", {
  scaleY: 1.0,
  duration: 0.3,
  ease: "back.out(1.4)"
}, 17.0);
tl.to("#svg-cursor", {
  opacity: 0,
  duration: 0.2
}, 17.4);

// 18.0s (f1080) Transition: Hub card flips 180° on rotateY into Dictionary & Privacy
tl.to("#s3-container", {
  rotateY: 180,
  opacity: 0,
  duration: 0.55,
  ease: "power2.in"
}, 18.0);
tl.fromTo("#s4-container", {
  rotateY: -180,
  opacity: 0
}, {
  rotateY: 0,
  opacity: 1,
  duration: 0.55,
  ease: "power2.out"
}, 18.2);

// --- SCENE 4: DICTIONARY & PRIVACY (18.0 - 24.0s) ---
// 18.2 - 19.2s: 6 dictionary tiles fall in and snap into grid
const dictTiles = ["dt-1", "dt-2", "dt-3", "dt-4", "dt-5", "dt-6"];
dictTiles.forEach((id, idx) => {
  tl.fromTo(`#${id}`, {
    y: -120,
    rotation: (idx % 2 === 0 ? 12 : -12),
    opacity: 0
  }, {
    y: 0,
    rotation: 0,
    opacity: 1,
    duration: 0.4,
    ease: "back.out(1.8)"
  }, 18.3 + idx * 0.08);
});

// 19.5s (f1170): Svaram tile glows amber, phonetic wave & split-flap fix
tl.to("#ribbon-container", {
  x: 880,
  y: 410,
  scale: 0.5,
  duration: 0.4,
  ease: "power2.out"
}, 19.4);
tl.to("#phonetic-hint", {
  opacity: 1,
  duration: 0.3
}, 19.5);

// Split-flap animation: "Swaram is great" -> "Svaram is great"
const flapEl = document.getElementById("flap-text");
tl.set({}, {
  onComplete: () => { flapEl.textContent = "Swaram is great"; }
}, 19.2);
tl.to({}, {
  duration: 0.4,
  ease: "none",
  onUpdate: function() {
    if (this.progress() > 0.5) {
      flapEl.innerHTML = '<span style="color:#F59E0B; font-weight:700;">Sv</span>aram is great';
    }
  }
}, 19.8);

// 21.0s (f1260): Shield glyph verifies privacy and security
tl.fromTo("#key-verify-badge", {
  scale: 0.9
}, {
  scale: 1.05,
  duration: 0.15,
  yoyo: true,
  repeat: 1,
  ease: "power2.out"
}, 21.0);

// 21.5s (f1290): $0 / month stamp drops with HEAVY impact
tl.to("#price-stamp", {
  y: 0,
  opacity: 1,
  duration: 0.35,
  ease: "bounce.out"
}, 21.5);
tl.to("#s4-card", {
  y: "+=6",
  duration: 0.08,
  yoyo: true,
  repeat: 1
}, 21.65);

// 22.0 - 23.5s: Retention puck slides across 30d -> 7d -> 24h -> 1h on beats
const puckOffsets = [0, 48, 94, 142];
[22.0, 22.5, 23.0, 23.5].forEach((time, idx) => {
  tl.to("#retention-puck", {
    x: puckOffsets[idx],
    duration: 0.22,
    ease: "elastic.out(1.1, 0.45)"
  }, time);
});

// 24.0s (f1440) Transition: Gravitational implosion into center point (960, 540)
tl.to("#s4-container", {
  scale: 0.05,
  opacity: 0,
  duration: 0.45,
  ease: "power3.in"
}, 24.0);
tl.to("#ribbon-container", {
  x: 960 - 70,
  y: 540 - 40,
  scale: 0.1,
  duration: 0.45,
  ease: "power3.in"
}, 24.0);

// --- SCENE 5: LOGO LOCKUP (24.0 - 30.0s) ---
// 24.4s (f1464): Obsidian circle expands to fill screen (geometric wipe)
tl.to("#obsidian-wipe", {
  scale: 1.0,
  duration: 0.55,
  ease: "power3.out"
}, 24.4);
tl.to("#radial-glow", {
  opacity: 1,
  duration: 0.8,
  ease: "power2.out"
}, 24.6);

// 24.6 - 25.4s: 220px squircle springs out on HEAVY (rotateY -25°, scale 0.4 -> 1.06 -> 1.0)
tl.fromTo("#s5-lockup", {
  opacity: 1
}, {
  opacity: 1,
  duration: 0.01
}, 24.6);
tl.fromTo("#official-squircle-box", {
  scale: 0.4,
  rotateY: -25,
  opacity: 0
}, {
  scale: 1.0,
  rotateY: 0,
  opacity: 1,
  duration: 0.8,
  ease: "elastic.out(1.0, 0.4)"
}, 24.6);

// 25.0 - 26.0s: 5 bars drop into squircle sequentially (bars 3, 2, 5, 1, then amber 4)
const barDropOrder = [
  { id: "s5-bar-3", time: 25.0 }, // f1500
  { id: "s5-bar-2", time: 25.25 }, // f1515
  { id: "s5-bar-5", time: 25.5 }, // f1530
  { id: "s5-bar-1", time: 25.75 }, // f1545
  { id: "s5-bar-4", time: 26.0 }  // f1560 (Amber downbeat chime)
];

barDropOrder.forEach((b) => {
  tl.fromTo(`#${b.id}`, {
    y: -80,
    opacity: 0
  }, {
    y: 0,
    opacity: 1,
    duration: 0.35,
    ease: "back.out(2.2)"
  }, b.time);
});

// Amber 4th bar lands on 26.0s downbeat with glow bloom
tl.to("#s5-bar-4", {
  filter: "drop-shadow(0 0 24px rgba(245, 158, 11, 0.9))",
  duration: 0.25,
  yoyo: true,
  repeat: 1
}, 26.0);

// 26.4s (f1584): "Svaram" wordmark rises letter-by-letter on SNAP
const wmLetters = document.querySelectorAll(".wm-letter");
wmLetters.forEach((l, idx) => {
  tl.to(l, {
    y: 0,
    opacity: 1,
    duration: 0.4,
    ease: "back.out(1.8)"
  }, 26.4 + idx * 0.04);
});

// 27.2s: Tagline mask reveals from center outward
tl.to("#s5-tagline", {
  clipPath: "inset(0 0% 0 0%)",
  duration: 0.65,
  ease: "power2.inOut"
}, 27.2);

// 27.8s (f1668): "Available now" badge pops in on SNAP
tl.to("#s5-badge", {
  scale: 1.0,
  opacity: 1,
  duration: 0.45,
  ease: "elastic.out(1.1, 0.5)"
}, 27.8);

// 28.0 - 30.0s: Ambient breathing glow and amber bar soft pulse
tl.to("#radial-glow", {
  opacity: 0.85,
  duration: 1.0,
  yoyo: true,
  repeat: 1,
  ease: "sine.inOut"
}, 28.0);
tl.to("#s5-bar-4", {
  scaleY: 1.04,
  transformOrigin: "center center",
  duration: 0.8,
  yoyo: true,
  repeat: 2,
  ease: "sine.inOut"
}, 28.0);

// Expose seek function for HyperFrames headless driver
window.__hf = {
  seek: function(timeSec) {
    tl.seek(timeSec);
  }
};
