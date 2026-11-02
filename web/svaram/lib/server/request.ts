import 'server-only';
import { randomUUID } from 'node:crypto';

export function getRequestId(req: Request): string {
  const incoming = req.headers.get('x-request-id');
  if (incoming && incoming.trim().length > 0) {
    return incoming.trim();
  }
  return randomUUID();
}

export class TimingTracker {
  private startTime: number;
  private stages: Map<string, number> = new Map();
  private openTimers: Map<string, number> = new Map();

  constructor() {
    this.startTime = Date.now();
  }

  start(stage: string): void {
    this.openTimers.set(stage, Date.now());
  }

  stop(stage: string): number {
    const started = this.openTimers.get(stage);
    if (!started) {
      return 0;
    }
    const duration = Date.now() - started;
    this.stages.set(stage, (this.stages.get(stage) || 0) + duration);
    this.openTimers.delete(stage);
    return duration;
  }

  getDuration(stage: string): number {
    return this.stages.get(stage) || 0;
  }

  getTotalDuration(): number {
    return Date.now() - this.startTime;
  }

  getStagesObject(): Record<string, number> {
    const obj: Record<string, number> = {};
    this.stages.forEach((val, key) => {
      obj[key] = val;
    });
    obj.total = this.getTotalDuration();
    return obj;
  }

  formatServerTiming(): string {
    const timings: string[] = [];
    this.stages.forEach((dur, stage) => {
      timings.push(`${stage};dur=${dur}`);
    });
    timings.push(`total;dur=${this.getTotalDuration()}`);
    return timings.join(', ');
  }
}
