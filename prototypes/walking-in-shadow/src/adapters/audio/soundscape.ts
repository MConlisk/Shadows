import type { Presenter } from '../../application/ports';
import { RULES, type GameEvent, type WalkView } from '../../application/walk';
import { clamp01, lerp } from '../../domain/num';
import { STOPS, type TraitId } from '../../domain/traits';

/** One chord per stop of the light, chosen so any two neighbours share a note and can melt into each other. */
const CHORDS: readonly (readonly number[])[] = [
  [146.83, 220.0, 369.99], // gold: D major
  [146.83, 246.94, 392.0], // amber: G major
  [123.47, 246.94, 369.99], // rose: B minor, open
  [123.47, 196.0, 329.63], // violet: E minor
  [110.0, 164.81, 329.63], // starlit: bare fifths on A
];
const SCALE = [1, 9 / 8, 5 / 4, 3 / 2, 5 / 3, 2, 9 / 4, 5 / 2, 3];

const weight = (v: number, stop: number): number => Math.max(0, 1 - Math.abs(v * (STOPS - 1) - stop));

/** Everything you hear, synthesised. Silent until the player first touches something, as browsers require. */
export class Soundscape implements Presenter {
  on = true;
  private context: AudioContext | null = null;
  private master!: GainNode;
  private pad!: BiquadFilterNode;
  private chords: GainNode[] = [];
  private wind!: GainNode;
  private windTone!: BiquadFilterNode;
  private dread!: GainNode;
  private noise!: AudioBuffer;
  private nextNote = 0;
  private nextBeat = 0;

  wake(): void {
    if (this.context) {
      if (this.context.state === 'suspended') void this.context.resume().catch(() => undefined);
      return;
    }
    try {
      this.build(new AudioContext());
    } catch {
      this.context = null; // No sound on this device. The game doesn't need it.
    }
  }

  toggle(): boolean {
    this.on = !this.on;
    if (this.context) this.master.gain.setTargetAtTime(this.on ? 0.55 : 0, this.context.currentTime, 0.08);
    return this.on;
  }

  sleep(): void {
    void this.context?.suspend().catch(() => undefined);
  }

  notice(event: GameEvent, view: WalkView): void {
    if (!this.context) return;
    const now = this.context.currentTime;
    switch (event.type) {
      case 'footfall':
        this.puff(now, event.running ? 0.1 : 0.055, 340 + 900 * weight(view.here.land, 3) + 500 * weight(view.here.land, 4), 0.07);
        break;
      case 'crossed':
        [0, 2, 4].forEach((n, i) => this.pluck(now + i * 0.09, n + (event.firstTime ? 2 : 0), view, event.firstTime ? 0.13 : 0.07));
        break;
      case 'arrived':
      case 'returned':
        [0, 2, 3, 5, 7].forEach((n, i) => this.pluck(now + i * 0.13, n, view, 0.17));
        break;
      case 'hush-noticed':
        this.puff(now, 0.35, 130, 1.8);
        break;
      case 'hush-lost':
        [5, 3, 5].forEach((n, i) => this.pluck(now + i * 0.16, n, view, 0.1));
        break;
      case 'caught':
        this.puff(now, 0.7, 210, 1.3);
        break;
      default:
        break;
    }
  }

  present(view: WalkView): void {
    if (!this.context || !this.on) return;
    const now = this.context.currentTime;
    const here = view.here;
    const glide = (p: AudioParam, v: number, t = 0.4): void => void p.setTargetAtTime(v, now, t);
    this.chords.forEach((g, i) => glide(g.gain, weight(here.light, i) * 0.05));
    const threat = view.hush.kind === 'hunting' ? clamp01(1 - Math.abs(view.hush.x - view.walker.x) / 32) * (0.4 + 0.6 * view.hush.grip) : 0;
    glide(this.pad.frequency, lerp(900 + 700 * here.trees, 190, clamp01(threat * 1.6 + view.grey)));
    glide(this.wind.gain, 0.012 + 0.05 * weight(here.land, 3) + 0.035 * weight(here.land, 4) + 0.025 * weight(here.land, 2) + 0.02 * (Math.abs(view.walker.speed) / RULES.runSpeed));
    glide(this.windTone.frequency, 420 + 260 * Math.sin(view.time * 0.31) + 500 * here.land);
    glide(this.dread.gain, threat * 0.2, 0.2);

    if (now >= this.nextNote) {
      this.nextNote = now + 1.1 + Math.random() * 3.2;
      if (threat === 0 && view.scene.kind === 'walking') this.pluck(now + 0.05, Math.floor(Math.random() * SCALE.length), view, 0.045);
    }
    if (threat > 0.05 && now >= this.nextBeat) {
      this.nextBeat = now + lerp(1.15, 0.36, threat);
      this.puff(now, 0.24 + threat * 0.3, 85, 0.13);
    }
  }

  private build(context: AudioContext): void {
    this.context = context;
    this.master = new GainNode(context, { gain: this.on ? 0.55 : 0 });
    this.master.connect(new DynamicsCompressorNode(context, { threshold: -16, ratio: 5 })).connect(context.destination);
    this.pad = new BiquadFilterNode(context, { type: 'lowpass', frequency: 900, Q: 0.4 });
    this.pad.connect(this.master);
    this.chords = CHORDS.map((chord) => {
      const gain = new GainNode(context, { gain: 0 });
      gain.connect(this.pad);
      for (const [i, frequency] of chord.entries())
        for (const detune of [-5, 6]) {
          const o = new OscillatorNode(context, { type: i === 0 ? 'triangle' : 'sine', frequency, detune: detune + i });
          o.connect(gain);
          o.start();
        }
      return gain;
    });

    this.noise = context.createBuffer(1, context.sampleRate * 2, context.sampleRate);
    const data = this.noise.getChannelData(0);
    for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
    const air = new AudioBufferSourceNode(context, { buffer: this.noise, loop: true });
    this.windTone = new BiquadFilterNode(context, { type: 'bandpass', frequency: 500, Q: 0.7 });
    this.wind = new GainNode(context, { gain: 0 });
    air.connect(this.windTone).connect(this.wind).connect(this.master);
    air.start();

    this.dread = new GainNode(context, { gain: 0 });
    const low = new BiquadFilterNode(context, { type: 'lowpass', frequency: 170 });
    low.connect(this.dread).connect(this.master);
    for (const frequency of [55, 58.4, 82.9]) {
      const o = new OscillatorNode(context, { type: 'sawtooth', frequency });
      o.connect(low);
      o.start();
    }
  }

  /** A single note, voiced by whatever trees are growing here. */
  private pluck(at: number, step: number, view: WalkView, loudness: number): void {
    const c = this.context;
    if (!c || !this.on) return;
    const v = (t: TraitId): number => view.here[t];
    const root = (CHORDS[Math.round(v('light') * (STOPS - 1))]?.[0] ?? 146.83) * 2;
    const glassy = weight(v('trees'), 4);
    const woody = weight(v('trees'), 3);
    const frequency = root * (SCALE[step % SCALE.length] ?? 1) * (glassy > 0.5 ? 2 : 1);
    const ring = 0.9 + 1.5 * glassy - 0.5 * woody;
    const gain = new GainNode(c, { gain: 0 });
    gain.gain.setValueAtTime(0, at);
    gain.gain.linearRampToValueAtTime(loudness, at + 0.012);
    gain.gain.exponentialRampToValueAtTime(0.0001, at + ring);
    gain.connect(this.master);
    for (const [ratio, level] of [[1, 1], [glassy > 0.5 ? 2.76 : 2, 0.28], [glassy > 0.5 ? 5.4 : 3, 0.09]] as const) {
      const o = new OscillatorNode(c, { type: 'sine', frequency: frequency * ratio });
      const part = new GainNode(c, { gain: level });
      o.connect(part).connect(gain);
      o.start(at);
      o.stop(at + ring + 0.05);
    }
  }

  /** A breath of filtered noise: footsteps, heartbeats, and worse. */
  private puff(at: number, loudness: number, tone: number, length: number): void {
    const c = this.context;
    if (!c || !this.on) return;
    const source = new AudioBufferSourceNode(c, { buffer: this.noise });
    const filter = new BiquadFilterNode(c, { type: 'lowpass', frequency: tone, Q: 0.8 });
    const gain = new GainNode(c, { gain: 0 });
    gain.gain.setValueAtTime(loudness, at);
    gain.gain.exponentialRampToValueAtTime(0.0001, at + length);
    source.connect(filter).connect(gain).connect(this.master);
    source.start(at, Math.random());
    source.stop(at + length + 0.02);
  }
}
