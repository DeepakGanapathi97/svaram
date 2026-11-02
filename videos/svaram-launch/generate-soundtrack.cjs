// generate-soundtrack.cjs
// Procedural audio synthesizer for Svaram 30.0s Product Launch Video
// 120 BPM, D minor pentatonic analog pad & pluck bed + exact frame-accurate SFX
// 48 kHz 16-bit stereo PCM WAV, master peak < -1 dBTP

const fs = require('fs');
const path = require('path');

const SAMPLE_RATE = 48000;
const DURATION_SEC = 30.0;
const TOTAL_SAMPLES = Math.floor(SAMPLE_RATE * DURATION_SEC); // 1,440,000
const FPS = 60.0;
const SAMPLES_PER_FRAME = SAMPLE_RATE / FPS; // 800 samples per frame

const leftChannel = new Float32Array(TOTAL_SAMPLES);
const rightChannel = new Float32Array(TOTAL_SAMPLES);

console.log(`Synthesizing 30.0s audio bed at 120 BPM (${TOTAL_SAMPLES} samples)...`);

// Envelopes & DSP utilities
function clamp(val, min, max) {
  return Math.max(min, Math.min(max, val));
}

function adsr(t, a, d, s, r, len) {
  if (t < 0 || t > len) return 0;
  if (t < a) return a <= 0 ? 1 : t / a;
  if (t < a + d) return 1.0 - (1.0 - s) * ((t - a) / d);
  if (t < len - r) return s;
  return s * (1.0 - (t - (len - r)) / Math.max(0.001, r));
}

// 1. HARMONIC MUSIC BED (120 BPM in D minor pentatonic)
// 120 BPM -> 1 beat = 0.5s, 1 bar = 2.0s (120 frames).
// 15 bars total (0 to 30.0s).
// Chords:
// Bars 1-2 (0-4s): Dm9 (D2=73.42, D3=146.83, A3=220.00, C4=261.63, E4=329.63, F4=349.23)
// Bars 3-5 (4-10s): Bbmaj7 / Gm9 (Bb1=58.27, Bb2=116.54, F3=174.61, A3=220.00, D4=293.66)
// Bars 6-9 (10-18s): Fmaj9 -> Dm11 -> C9sus4 -> Dm9
// Bars 10-12 (18-24s): Gm9 -> Bbmaj7 -> Asus4 -> Dm
// Bars 13-15 (24-30s): D1/D2 low resonant root, Dm chord bloom, D5 bell chime at 26.0s (f1560)

for (let i = 0; i < TOTAL_SAMPLES; i++) {
  const t = i / SAMPLE_RATE;

  // Master fade: soft 0.3s fade-in, strict 0.6s fade-out at end (29.4s - 30.0s)
  let masterFade = 1.0;
  if (t < 0.3) masterFade = t / 0.3;
  if (t > 29.4) masterFade = Math.max(0, (30.0 - t) / 0.6);

  // Pad frequencies selection
  let baseFreq = 73.42; // D2
  let f1 = 146.83, f2 = 220.00, f3 = 261.63, f4 = 329.63, f5 = 349.23;

  if (t >= 4.0 && t < 10.0) {
    baseFreq = 58.27; // Bb1
    f1 = 116.54; f2 = 174.61; f3 = 220.00; f4 = 293.66; f5 = 349.23;
  } else if (t >= 10.0 && t < 14.0) {
    baseFreq = 87.31; // F2
    f1 = 174.61; f2 = 220.00; f3 = 261.63; f4 = 329.63; f5 = 392.00;
  } else if (t >= 14.0 && t < 18.0) {
    baseFreq = 73.42; // D2
    f1 = 146.83; f2 = 196.00; f3 = 220.00; f4 = 261.63; f5 = 329.63;
  } else if (t >= 18.0 && t < 21.0) {
    baseFreq = 49.00; // G1
    f1 = 98.00; f2 = 146.83; f3 = 174.61; f4 = 220.00; f5 = 261.63;
  } else if (t >= 21.0 && t < 24.0) {
    baseFreq = 58.27; // Bb1
    f1 = 116.54; f2 = 174.61; f3 = 220.00; f4 = 293.66; f5 = 329.63;
  } else if (t >= 24.0) {
    baseFreq = 36.71; // D1 deep sub
    f1 = 73.42; f2 = 146.83; f3 = 220.00; f4 = 293.66; f5 = 440.00;
  }

  // Dual detuned warmth oscillators
  const detune = 1.002;
  const lfo = Math.sin(2 * Math.PI * 0.25 * t); // 0.25 Hz slow breath
  const filterCutoff = 0.65 + 0.15 * lfo;

  const oscSub = Math.sin(2 * Math.PI * baseFreq * t);
  const osc1 = 0.5 * (Math.sin(2 * Math.PI * f1 * t) + Math.sin(2 * Math.PI * f1 * detune * t));
  const osc2 = 0.5 * (Math.sin(2 * Math.PI * f2 * t) + Math.sin(2 * Math.PI * f2 * (1 / detune) * t));
  const osc3 = 0.5 * (Math.sin(2 * Math.PI * f3 * t) + Math.sin(2 * Math.PI * f3 * detune * t));
  const osc4 = 0.4 * (Math.sin(2 * Math.PI * f4 * t) + Math.sin(2 * Math.PI * f4 * (1 / detune) * t));
  const osc5 = 0.3 * (Math.sin(2 * Math.PI * f5 * t));

  const padSignal = (oscSub * 0.25 + osc1 * 0.2 + osc2 * 0.18 + osc3 * 0.15 + osc4 * 0.12 + osc5 * 0.08) * filterCutoff * 0.22;

  // Arpeggio pluck layer (16th notes = 0.125s at 120 BPM)
  const arpBeat = (t % 0.5) / 0.5;
  const arpNoteIdx = Math.floor((t % 2.0) / 0.125) % 8;
  const arpNotes = [f1, f2, f3, f4, f5, f4, f3, f2];
  const arpFreq = arpNotes[arpNoteIdx] * (t >= 24.0 ? 2.0 : 1.0);
  const arpT = (t % 0.125);
  const arpEnv = Math.exp(-arpT * 22.0);
  const arpSignal = Math.sin(2 * Math.PI * arpFreq * t) * arpEnv * 0.045;

  leftChannel[i] += (padSignal * 0.9 + arpSignal * 1.1) * masterFade;
  rightChannel[i] += (padSignal * 1.1 + arpSignal * 0.9) * masterFade;
}

// 2. HELPER TO INJECT SOUNDS AT EXACT FRAMES
function addSoundAtFrame(frame, durationSec, synthFn) {
  const startSample = Math.round(frame * SAMPLES_PER_FRAME);
  const totalSoundSamples = Math.round(durationSec * SAMPLE_RATE);
  for (let s = 0; s < totalSoundSamples; s++) {
    const idx = startSample + s;
    if (idx >= TOTAL_SAMPLES) break;
    const t = s / SAMPLE_RATE;
    const [l, r] = synthFn(t, s);
    leftChannel[idx] += l;
    rightChannel[idx] += r;
  }
}

// 3. SCENE DOWNBEAT KICK + SUB-DROP
// Downbeats at 0.0s (f0), 4.0s (f240), 10.0s (f600), 18.0s (f1080), 24.0s (f1440)
[0, 240, 600, 1080, 1440].forEach((f, idx) => {
  addSoundAtFrame(f, 0.9, (t) => {
    // 808 style pitch-drop kick
    const freq = 55 * Math.exp(-t * 9.0) + 40;
    const env = Math.exp(-t * (idx === 4 ? 3.0 : 5.0)); // Scene 5 has deep long sub-drop
    const sig = Math.sin(2 * Math.PI * freq * t) * env * (idx === 4 ? 0.65 : 0.45);
    const click = (t < 0.008) ? (1.0 - t / 0.008) * (Math.random() * 2 - 1) * 0.2 : 0;
    return [sig + click, sig + click];
  });
});

// 4. SCENE 1 EXACT SFX
// f36 (0.6s): Amber bar thud (low heavy thump + squash)
addSoundAtFrame(36, 0.35, (t) => {
  const freq = 120 * Math.exp(-t * 20.0) + 45;
  const env = Math.exp(-t * 14.0);
  const click = (t < 0.005) ? (Math.random() * 2 - 1) * 0.35 : 0;
  const thump = Math.sin(2 * Math.PI * freq * t) * env * 0.55;
  return [thump + click, thump + click];
});

// f52 & f62: Bounce ticks
[52, 62].forEach((f, idx) => {
  addSoundAtFrame(f, 0.08, (t) => {
    const freq = (idx === 0 ? 320 : 420);
    const env = Math.exp(-t * 45.0);
    const sig = Math.sin(2 * Math.PI * freq * t) * env * 0.18;
    return [sig * 0.9, sig * 1.1];
  });
});

// f48-f114: Word-tile taps (every 70ms = ~4.2 frames)
const wordTileFrames = [48, 53, 57, 61, 65, 70, 74, 78, 82, 87, 91, 95, 100, 104, 108, 114];
wordTileFrames.forEach((f, idx) => {
  addSoundAtFrame(f, 0.06, (t) => {
    const pitch = 380 + (idx * 25);
    const env = Math.exp(-t * 60.0);
    const tap = (Math.sin(2 * Math.PI * pitch * t) + (Math.random() - 0.5) * 0.4) * env * 0.12;
    return [tap * (0.8 + 0.4 * (idx % 2)), tap * (1.2 - 0.4 * (idx % 2))];
  });
});

// f120-f216: Slow keystrokes (~50 wpm, ~f120, f132, f144, f156, f168, f180, f192, f204, f216)
for (let f = 120; f <= 216; f += 12) {
  addSoundAtFrame(f, 0.05, (t) => {
    const env = Math.exp(-t * 80.0);
    const noise = (Math.random() * 2 - 1) * env * 0.09;
    const body = Math.sin(2 * Math.PI * 520 * t) * env * 0.08;
    return [noise + body, noise + body];
  });
}

// f144 (2.4s): 4 ivory bars burst sideways whoosh
addSoundAtFrame(144, 0.4, (t) => {
  const env = adsr(t, 0.05, 0.15, 0.2, 0.2, 0.4);
  const filterFreq = 300 + 1400 * (t / 0.4);
  const noise = (Math.random() * 2 - 1) * env * 0.16;
  return [noise * (1.0 - t / 0.4), noise * (t / 0.4)];
});

// f225 (3.75s): Mechanical ⌥ keycap click
addSoundAtFrame(225, 0.12, (t) => {
  const env1 = Math.exp(-t * 70.0);
  const click = (t < 0.003 ? 1.0 : 0.0) * 0.4;
  const resonance = Math.sin(2 * Math.PI * 1850 * t) * env1 * 0.22;
  const thud = Math.sin(2 * Math.PI * 160 * t) * Math.exp(-t * 30.0) * 0.35;
  return [click + resonance + thud, click + resonance + thud];
});

// 5. SCENE 2 EXACT SFX
// f240 (4.0s): Window unfold swish
addSoundAtFrame(240, 0.5, (t) => {
  const env = adsr(t, 0.08, 0.15, 0.3, 0.15, 0.5);
  const noise = (Math.random() * 2 - 1) * env * 0.18;
  return [noise * 1.1, noise * 0.9];
});

// f288 (4.8s): Rubbery pill stretch
addSoundAtFrame(288, 0.3, (t) => {
  const env = Math.exp(-t * 12.0);
  const pitch = 220 + 380 * (1 - Math.exp(-t * 15.0));
  const sig = Math.sin(2 * Math.PI * pitch * t) * env * 0.18;
  return [sig, sig];
});

// f300-f504 (5.0-8.4s): Breathy mic flutter bed
addSoundAtFrame(300, 3.4, (t) => {
  const lfo = Math.sin(2 * Math.PI * 5.0 * t); // 5 Hz syllable bounce
  const noise = (Math.random() * 2 - 1) * (0.015 + 0.012 * lfo);
  return [noise, noise];
});

// f396 (6.6s): Falling words (falling whistle / downward chirp)
addSoundAtFrame(396, 0.45, (t) => {
  const env = Math.exp(-t * 6.0);
  const pitch = 1400 * Math.exp(-t * 6.0) + 120;
  const sig = Math.sin(2 * Math.PI * pitch * t) * env * 0.22;
  return [sig * 1.2, sig * 0.8];
});

// f504 (8.4s): Key release
addSoundAtFrame(504, 0.08, (t) => {
  const env = Math.exp(-t * 60.0);
  const click = Math.sin(2 * Math.PI * 1400 * t) * env * 0.18;
  return [click, click];
});

// f516 (8.6s): Launch whoosh
addSoundAtFrame(516, 0.4, (t) => {
  const env = adsr(t, 0.08, 0.12, 0.3, 0.15, 0.4);
  const pitch = 250 + 1200 * (t / 0.4);
  const noise = (Math.random() * 2 - 1) * env * 0.22;
  const sweep = Math.sin(2 * Math.PI * pitch * t) * env * 0.15;
  return [noise + sweep, noise + sweep];
});

// f540 (9.0s): Paste impact (whoosh + staple snap / recoil hit)
addSoundAtFrame(540, 0.35, (t) => {
  const snap = (t < 0.004) ? 0.6 : 0;
  const body = Math.sin(2 * Math.PI * 130 * t) * Math.exp(-t * 18.0) * 0.45;
  const metallic = Math.sin(2 * Math.PI * 2400 * t) * Math.exp(-t * 40.0) * 0.25;
  return [snap + body + metallic, snap + body + metallic];
});

// f544-f580: Code-line ticks (40ms = 2.4 frames apart)
for (let f = 544; f <= 580; f += 3) {
  addSoundAtFrame(f, 0.04, (t) => {
    const env = Math.exp(-t * 90.0);
    const tick = Math.sin(2 * Math.PI * 920 * t) * env * 0.12;
    return [tick, tick];
  });
}

// 6. SCENE 3 EXACT SFX
// f600 (10.0s): Card 3D flip whoosh
addSoundAtFrame(600, 0.5, (t) => {
  const env = adsr(t, 0.1, 0.15, 0.2, 0.15, 0.5);
  const noise = (Math.random() * 2 - 1) * env * 0.25;
  const sub = Math.sin(2 * Math.PI * 80 * t) * env * 0.3;
  return [noise + sub, noise + sub];
});

// f624-f684 (10.4-11.4s): 6 style pill clacks
const pillClackFrames = [624, 636, 648, 660, 672, 684];
pillClackFrames.forEach((f, idx) => {
  addSoundAtFrame(f, 0.08, (t) => {
    const pitch = 480 + idx * 40;
    const env = Math.exp(-t * 50.0);
    const clack = (Math.sin(2 * Math.PI * pitch * t) + (Math.random() - 0.5) * 0.5) * env * 0.18;
    return [clack * (0.8 + 0.4 * (idx % 2)), clack * (1.2 - 0.4 * (idx % 2))];
  });
});

// Style magnetic clicks: f720, f840, f900, f960, f990, f1020
[720, 840, 900, 960, 990, 1020].forEach((f) => {
  addSoundAtFrame(f, 0.09, (t) => {
    const env = Math.exp(-t * 60.0);
    const click = (t < 0.003 ? 0.45 : 0);
    const ring = Math.sin(2 * Math.PI * 1760 * t) * env * 0.22;
    const thud = Math.sin(2 * Math.PI * 220 * t) * Math.exp(-t * 30.0) * 0.25;
    return [click + ring + thud, click + ring + thud];
  });
});

// f760 (12.67s): Label slams (squash impact)
addSoundAtFrame(760, 0.2, (t) => {
  const env = Math.exp(-t * 22.0);
  const slam = Math.sin(2 * Math.PI * 110 * t) * env * 0.4;
  return [slam, slam];
});

// 7. SCENE 4 EXACT SFX
// f1080 (18.0s): Card 180 flip
addSoundAtFrame(1080, 0.45, (t) => {
  const env = adsr(t, 0.08, 0.15, 0.2, 0.15, 0.45);
  const noise = (Math.random() * 2 - 1) * env * 0.22;
  return [noise, noise];
});

// f1092-f1150 (18.2-19.17s): 6 dictionary tile collisions
const dictTileFrames = [1092, 1104, 1116, 1128, 1140, 1150];
dictTileFrames.forEach((f, idx) => {
  addSoundAtFrame(f, 0.07, (t) => {
    const env = Math.exp(-t * 55.0);
    const pitch = 350 + idx * 50;
    const hit = Math.sin(2 * Math.PI * pitch * t) * env * 0.16;
    return [hit, hit];
  });
});

// f1170 (19.5s): Phonetic tone (harmonics for [svah-rahm])
addSoundAtFrame(1170, 0.4, (t) => {
  const env = adsr(t, 0.02, 0.1, 0.4, 0.2, 0.4);
  const tone1 = Math.sin(2 * Math.PI * 440 * t);
  const tone2 = Math.sin(2 * Math.PI * 880 * t) * 0.5;
  const tone3 = Math.sin(2 * Math.PI * 1320 * t) * 0.25;
  const sig = (tone1 + tone2 + tone3) * env * 0.18;
  return [sig, sig];
});

// f1260 (21.0s): Key turn mechanical click
addSoundAtFrame(1260, 0.15, (t) => {
  const env = Math.exp(-t * 40.0);
  const click = (t < 0.003 ? 0.4 : 0);
  const latch = Math.sin(2 * Math.PI * 1650 * t) * env * 0.22;
  return [click + latch, click + latch];
});

// f1290 (21.5s): $0/mo stamp thud
addSoundAtFrame(1290, 0.35, (t) => {
  const env = Math.exp(-t * 14.0);
  const thud = Math.sin(2 * Math.PI * 95 * t) * env * 0.55;
  const clap = (t < 0.005 ? 0.4 : 0);
  return [thud + clap, thud + clap];
});

// f1320, f1350, f1380, f1410 (22.0, 22.5, 23.0, 23.5s): Retention ticks
[1320, 1350, 1380, 1410].forEach((f, idx) => {
  addSoundAtFrame(f, 0.06, (t) => {
    const env = Math.exp(-t * 60.0);
    const tick = Math.sin(2 * Math.PI * (800 + idx * 80) * t) * env * 0.16;
    return [tick, tick];
  });
});

// 8. SCENE 5 EXACT SFX
// f1440 (24.0s): Implosion + deep sub-drop
addSoundAtFrame(1440, 0.8, (t) => {
  const env = Math.exp(-t * 4.0);
  const freq = 160 * Math.exp(-t * 7.0) + 35;
  const sub = Math.sin(2 * Math.PI * freq * t) * env * 0.7;
  return [sub, sub];
});

// f1464 (24.4s): Iris whoosh
addSoundAtFrame(1464, 0.5, (t) => {
  const env = adsr(t, 0.1, 0.15, 0.25, 0.15, 0.5);
  const noise = (Math.random() * 2 - 1) * env * 0.2;
  return [noise, noise];
});

// f1500-f1545: Pentatonic bar ticks (order: bar 3, 2, 5, 1)
const pentaFrames = [1500, 1515, 1530, 1545];
const pentaFreqs = [349.23, 293.66, 440.00, 261.63]; // F4, D4, A4, C4
pentaFrames.forEach((f, idx) => {
  addSoundAtFrame(f, 0.15, (t) => {
    const env = Math.exp(-t * 30.0);
    const tone = Math.sin(2 * Math.PI * pentaFreqs[idx] * t) * env * 0.25;
    return [tone, tone];
  });
});

// f1560 (26.0s): Amber 4th bar metallic chime in D (D5 = 587.33 Hz)
addSoundAtFrame(1560, 2.8, (t) => {
  const env = adsr(t, 0.002, 0.4, 0.35, 1.8, 2.8);
  const fundamental = Math.sin(2 * Math.PI * 587.33 * t);
  const harm2 = Math.sin(2 * Math.PI * 1174.66 * t) * 0.45;
  const harm3 = Math.sin(2 * Math.PI * 1762.0 * t) * 0.2;
  const shimmer = Math.sin(2 * Math.PI * 2349.32 * t) * 0.1;
  const sig = (fundamental + harm2 + harm3 + shimmer) * env * 0.48;
  return [sig * 0.95, sig * 1.05];
});

// f1584-f1620 (26.4-27.0s): Letter ticks ("S-v-a-r-a-m", 40ms = ~2.4 frames apart)
const letterFrames = [1584, 1591, 1598, 1605, 1612, 1620];
letterFrames.forEach((f, idx) => {
  addSoundAtFrame(f, 0.05, (t) => {
    const env = Math.exp(-t * 70.0);
    const tick = Math.sin(2 * Math.PI * (640 + idx * 35) * t) * env * 0.12;
    return [tick, tick];
  });
});

// f1668 (27.8s): Badge pop
addSoundAtFrame(1668, 0.12, (t) => {
  const env = Math.exp(-t * 40.0);
  const freq = 450 + 550 * Math.exp(-t * 25.0);
  const pop = Math.sin(2 * Math.PI * freq * t) * env * 0.22;
  return [pop, pop];
});

// 9. NORMALIZATION & 16-BIT STEREO PCM ENCODING
// Ensure peak is below -1 dBTP (~0.89 max amplitude)
let maxPeak = 0;
for (let i = 0; i < TOTAL_SAMPLES; i++) {
  const pL = Math.abs(leftChannel[i]);
  const pR = Math.abs(rightChannel[i]);
  if (pL > maxPeak) maxPeak = pL;
  if (pR > maxPeak) maxPeak = pR;
}

const targetPeak = 0.88; // -1.1 dBTP
const scale = maxPeak > targetPeak ? targetPeak / maxPeak : 1.0;
console.log(`Peak audio amplitude was ${maxPeak.toFixed(3)}, normalized with scale ${scale.toFixed(3)}.`);

const byteRate = SAMPLE_RATE * 2 * 2; // 48000 * 2 channels * 2 bytes = 192,000 bytes/sec
const dataSize = TOTAL_SAMPLES * 2 * 2; // 1,440,000 * 4 = 5,760,000 bytes
const buffer = Buffer.alloc(44 + dataSize);

// Write standard WAV Header
buffer.write('RIFF', 0);
buffer.writeUInt32LE(36 + dataSize, 4);
buffer.write('WAVE', 8);
buffer.write('fmt ', 12);
buffer.writeUInt32LE(16, 16); // Subchunk1Size (16 for PCM)
buffer.writeUInt16LE(1, 20);  // AudioFormat (1 = PCM)
buffer.writeUInt16LE(2, 22);  // NumChannels (2 = stereo)
buffer.writeUInt32LE(SAMPLE_RATE, 24);
buffer.writeUInt32LE(byteRate, 28);
buffer.writeUInt16LE(4, 32);  // BlockAlign
buffer.writeUInt16LE(16, 34); // BitsPerSample
buffer.write('data', 36);
buffer.writeUInt32LE(dataSize, 40);

let offset = 44;
for (let i = 0; i < TOTAL_SAMPLES; i++) {
  const sL = clamp(leftChannel[i] * scale, -1.0, 1.0);
  const sR = clamp(rightChannel[i] * scale, -1.0, 1.0);
  const intL = Math.round(sL < 0 ? sL * 32768 : sL * 32767);
  const intR = Math.round(sR < 0 ? sR * 32768 : sR * 32767);
  buffer.writeInt16LE(intL, offset);
  buffer.writeInt16LE(intR, offset + 2);
  offset += 4;
}

const outputPath = path.join(__dirname, 'audio', 'soundtrack.wav');
fs.writeFileSync(outputPath, buffer);
console.log(`Successfully generated ${outputPath} (${buffer.length} bytes, ${(buffer.length / (1024 * 1024)).toFixed(2)} MB).`);
