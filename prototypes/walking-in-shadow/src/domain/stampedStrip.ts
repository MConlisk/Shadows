import { requires } from './errors';
import { approach, mod } from './num';

/** Fills one column. `neighbour` is the offset of the adjacent, already stamped column, or -1 for the first one. */
export type Stamp = (column: number, data: Float32Array, offset: number, neighbour: number) => void;

/**
 * The land the walker can currently see, as columns in a ring buffer.
 *
 * Invariants:
 *  - a column is written once, when it comes into sight, and never again while it stays in sight
 *  - a column that leaves sight is forgotten; coming back stamps it afresh
 *
 * Those two rules are the whole fiction of the game: the world never changes while you look at it, only where you
 * haven't looked yet. Storage is flat and cache-friendly so it can be handed to a GPU as is.
 */
export class StampedStrip {
  readonly data: Float32Array;
  /** Bumped on every change, so a renderer can skip uploads. */
  revision = 0;
  private first = 0;
  private last = -1;

  constructor(
    readonly spacing: number,
    readonly capacity: number,
    readonly channels: number,
  ) {
    requires(spacing > 0 && capacity > 1 && channels > 0, 'a strip needs positive dimensions');
    this.data = new Float32Array(capacity * channels);
  }

  get isEmpty(): boolean {
    return this.last < this.first;
  }
  get firstColumn(): number {
    return this.first;
  }
  get lastColumn(): number {
    return this.last;
  }
  get lo(): number {
    return this.first * this.spacing;
  }
  get hi(): number {
    return this.last * this.spacing;
  }

  offsetOf(column: number): number {
    return mod(column, this.capacity) * this.channels;
  }

  forget(): void {
    this.last = this.first - 1;
    this.revision++;
  }

  /** Slides the window to [center - half, center + half], stamping whatever comes into sight. */
  look(center: number, half: number, stamp: Stamp): void {
    const lo = Math.floor((center - half) / this.spacing);
    const hi = Math.ceil((center + half) / this.spacing);
    requires(hi - lo < this.capacity, `window of ${hi - lo + 1} columns exceeds capacity ${this.capacity}`);

    if (this.isEmpty || lo > this.last || hi < this.first) {
      const middle = Math.round(center / this.spacing);
      stamp(middle, this.data, this.offsetOf(middle), -1);
      this.first = this.last = middle;
      this.revision++;
    }
    while (this.last < hi) {
      if (this.last - this.first + 1 >= this.capacity) this.first++;
      const column = this.last + 1;
      stamp(column, this.data, this.offsetOf(column), this.offsetOf(this.last));
      this.last = column;
      this.revision++;
    }
    while (this.first > lo) {
      if (this.last - this.first + 1 >= this.capacity) this.last--;
      const column = this.first - 1;
      stamp(column, this.data, this.offsetOf(column), this.offsetOf(this.first));
      this.first = column;
      this.revision++;
    }
    this.first = Math.max(this.first, lo);
    this.last = Math.min(this.last, hi);
  }

  sample(x: number, channel: number): number {
    requires(!this.isEmpty, 'nothing has been stamped yet');
    const at = Math.min(Math.max(x / this.spacing, this.first), this.last);
    const i = Math.min(Math.floor(at), this.last);
    const j = Math.min(i + 1, this.last);
    const a = this.data[this.offsetOf(i) + channel] ?? 0;
    const b = this.data[this.offsetOf(j) + channel] ?? 0;
    return a + (b - a) * (at - i);
  }
}

/** A stamp that heads for `target` but never leaves a visible seam beside the neighbouring column. */
export const gradualStamp =
  (target: (channel: number) => number, channels: number, maxStep: number): Stamp =>
  (_column, data, offset, neighbour) => {
    for (let c = 0; c < channels; c++) {
      const goal = target(c);
      data[offset + c] = neighbour < 0 ? goal : approach(data[neighbour + c] ?? goal, goal, maxStep);
    }
  };
