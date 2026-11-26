// web/svaram/lib/server/audio.ts
// Container-level audio sniffing and duration calculation without full decoding (SEC-04)

import { AppError } from './errors';

export type AudioContainerFormat = 'wav' | 'aac' | 'ogg';

export interface SniffedAudio {
  format: AudioContainerFormat;
  mimeType: string;
  durationSeconds: number;
  preciseDuration: number;
  fraudFlag: boolean;
  billedSeconds: number;
}

const ADTS_SAMPLE_RATES = [
  96000, 88200, 64000, 48000, 44100, 32000, 24000, 22050, 16000, 12000, 11025, 8000, 7350,
];

/**
 * Sniffs audio container format from raw byte headers.
 */
export function sniffAudioFormat(buffer: Buffer): { format: AudioContainerFormat; mimeType: string } {
  if (!buffer || buffer.length < 12) {
    throw new AppError('AUDIO_UNSUPPORTED', 'Audio payload is too short or empty.');
  }

  // 1. WAV / RIFF header check: 'RIFF' .... 'WAVE'
  if (
    buffer[0] === 0x52 &&
    buffer[1] === 0x49 &&
    buffer[2] === 0x46 &&
    buffer[3] === 0x46 &&
    buffer[8] === 0x57 &&
    buffer[9] === 0x41 &&
    buffer[10] === 0x56 &&
    buffer[11] === 0x45
  ) {
    return { format: 'wav', mimeType: 'audio/wav' };
  }

  // 2. AAC ADTS syncword check: 0xFF followed by 0xF0..0xFF (12 bits set to 1)
  if (buffer[0] === 0xff && (buffer[1] & 0xf0) === 0xf0) {
    return { format: 'aac', mimeType: 'audio/aac' };
  }

  // 3. Ogg container check: 'OggS'
  if (
    buffer[0] === 0x4f &&
    buffer[1] === 0x67 &&
    buffer[2] === 0x67 &&
    buffer[3] === 0x53
  ) {
    return { format: 'ogg', mimeType: 'audio/ogg' };
  }

  throw new AppError('AUDIO_UNSUPPORTED', 'Unsupported audio container format. Supported: AAC, Ogg Opus, WAV.');
}

/**
 * Computes WAV audio duration from RIFF chunks.
 * Limit: 60 seconds maximum.
 */
function parseWavDuration(buffer: Buffer): number {
  let offset = 12;
  let sampleRate = 16000;
  let channels = 1;
  let bitsPerSample = 16;
  let dataSize = 0;

  while (offset + 8 <= buffer.length) {
    const chunkId = buffer.toString('ascii', offset, offset + 4);
    const chunkSize = buffer.readUInt32LE(offset + 4);

    if (chunkId === 'fmt ') {
      channels = buffer.readUInt16LE(offset + 10);
      sampleRate = buffer.readUInt32LE(offset + 12);
      bitsPerSample = buffer.readUInt16LE(offset + 22);
    } else if (chunkId === 'data') {
      dataSize = chunkSize;
      break;
    }

    offset += 8 + chunkSize;
  }

  const bytesPerSample = (bitsPerSample / 8) * channels;
  const byteRate = sampleRate * bytesPerSample;

  if (byteRate <= 0 || dataSize <= 0) {
    // Fallback: estimate from total buffer size assuming 16kHz 16-bit mono
    return Math.max(1, (buffer.length - 44) / 32000);
  }

  return dataSize / byteRate;
}

/**
 * Computes AAC ADTS duration by counting frames without decoding.
 * Frame duration = 1024 samples / sampleRate.
 * Limit: 600 seconds maximum.
 */
function parseAdtsDuration(buffer: Buffer): number {
  let offset = 0;
  let frameCount = 0;
  let sampleRate = 16000;

  while (offset + 7 <= buffer.length) {
    // Check syncword 0xFFF
    if (buffer[offset] !== 0xff || (buffer[offset + 1] & 0xf0) !== 0xf0) {
      offset++;
      continue;
    }

    // Extract sample rate index (4 bits: bits 18..21 of header)
    const freqIdx = (buffer[offset + 2] & 0x3c) >> 2;
    if (freqIdx < ADTS_SAMPLE_RATES.length) {
      sampleRate = ADTS_SAMPLE_RATES[freqIdx];
    }

    // Extract frame length (13 bits: bits 30..42 of header)
    const frameLength =
      ((buffer[offset + 3] & 0x03) << 11) |
      (buffer[offset + 4] << 3) |
      ((buffer[offset + 5] & 0xe0) >> 5);

    if (frameLength <= 0 || offset + frameLength > buffer.length) {
      break;
    }

    frameCount++;
    offset += frameLength;
  }

  if (frameCount === 0) {
    // Fallback for compressed audio: ~24 kbps (3,000 bytes/sec)
    return Math.max(1, buffer.length / 3000);
  }

  return (frameCount * 1024) / sampleRate;
}

/**
 * Computes Ogg Opus duration from the final granule position.
 * Granule position represents audio samples at 48 kHz.
 * Limit: 600 seconds maximum.
 */
function parseOggDuration(buffer: Buffer): number {
  // Search backward from end of file for the last 'OggS' page header
  let offset = buffer.length - 4;
  let lastGranule = 0;

  while (offset >= 0) {
    if (
      buffer[offset] === 0x4f &&
      buffer[offset + 1] === 0x67 &&
      buffer[offset + 2] === 0x67 &&
      buffer[offset + 3] === 0x53
    ) {
      // Read 64-bit granule position at offset 6
      if (offset + 14 <= buffer.length) {
        const granuleLow = buffer.readUInt32LE(offset + 6);
        const granuleHigh = buffer.readUInt32LE(offset + 10);
        lastGranule = granuleHigh * 4294967296 + granuleLow;
        if (lastGranule > 0) {
          break;
        }
      }
    }
    offset--;
  }

  if (lastGranule <= 0) {
    // Fallback for 24 kbps Ogg Opus
    return Math.max(1, buffer.length / 3000);
  }

  // Opus clock rate is standardized at 48,000 Hz
  return lastGranule / 48000;
}

/**
 * Analyzes audio container, calculates duration, enforces length caps, and detects duration fraud (SEC-04).
 */
export function inspectAudio(
  buffer: Buffer,
  clientEstimatedSeconds?: number
): SniffedAudio {
  const { format, mimeType } = sniffAudioFormat(buffer);

  let preciseDuration: number;
  if (format === 'wav') {
    preciseDuration = parseWavDuration(buffer);
  } else if (format === 'aac') {
    preciseDuration = parseAdtsDuration(buffer);
  } else {
    preciseDuration = parseOggDuration(buffer);
  }

  const durationSeconds = Math.max(1, Math.round(preciseDuration));

  // Enforce format-specific duration limits
  if (format === 'wav' && durationSeconds > 60) {
    throw new AppError(
      'AUDIO_TOO_LONG',
      'WAV audio exceeds the 60-second limit. Use compressed AAC or Ogg Opus for recordings up to 10 minutes.'
    );
  }

  if (durationSeconds > 600) {
    throw new AppError('AUDIO_TOO_LONG', 'Recording exceeds the maximum allowed duration of 10 minutes (600 seconds).');
  }

  // Duration fraud check (SEC-04):
  // If client estimate differs from server value by more than 10%, bill server value and flag fraud.
  let fraudFlag = false;
  if (clientEstimatedSeconds && clientEstimatedSeconds > 0) {
    const diff = Math.abs(durationSeconds - clientEstimatedSeconds);
    const diffRatio = diff / durationSeconds;
    if (diffRatio > 0.10) {
      fraudFlag = true;
    }
  }

  const billedSeconds = durationSeconds;

  return {
    format,
    mimeType,
    durationSeconds,
    preciseDuration,
    fraudFlag,
    billedSeconds,
  };
}
