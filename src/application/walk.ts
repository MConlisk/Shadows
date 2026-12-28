import { crossInto, dimensionAt, heartOf, type DimensionId } from '../domain/dimension';
import { requires } from '../domain/errors';
import { Fauna, type Animal } from '../domain/fauna';
import { Flora, type Plant } from '../domain/flora';
import { MAX_HALF_WIDTH, reachAt, type Horizon } from '../domain/horizon';
import { HUSH_ELSEWHERE, stepHush, type Hush } from '../domain/hush';
import { Journal } from '../domain/journal';
import { approach, clamp, easing, mod, smoothstep } from '../domain/num';
import { answers, wantedTraits, type Bearing, type LandmarkKind, type Sketch } from '../domain/quest';
import { createRandom, type RandomSource } from '../domain/random';
import { StampedStrip, gradualStamp } from '../domain/stampedStrip';
import { depthRise, groundHeight } from '../domain/terrain';
import { HOME, TRAITS, distance, drift, mapTraits, type TraitVector, type Will } from '../domain/traits';
import type { SavedWalk } from './savedWalk';

export const RULES = {
  walkSpeed: 4.2,
  runSpeed: 8,
  acceleration: 24,
  /** Trait distance covered per unit walked: one full axis takes 110 units, about 26 s at a walk. */
  driftPerUnit: 1 / 110,
  embers: 3,
  /** Steepest change allowed between neighbouring columns, per unit. Turning round must not leave a seam. */
  steepestBlend: 1 / 26,
  /** Steepest rise under the path, per unit. */
  steepestGround: 0.75,
  columnSpacing: 0.5,
  columns: 256,
  farthestDepth: -34,
  stride: { walk: 2.1, run: 3.3 },
} as const;

/** What the walker wants this instant, whatever device it came from. */
export interface Intent {
  readonly walk: -1 | 0 | 1;
  readonly running: boolean;
  readonly will: Will | null;
}

export type Command =
  | { readonly type: 'turn-page' }
  | { readonly type: 'set-out'; readonly dimension: DimensionId }
  | { readonly type: 'forget-return' }
  | { readonly type: 'begin-again' };

export type GameEvent =
  | { readonly type: 'crossed'; readonly dimension: DimensionId; readonly firstTime: boolean }
  | { readonly type: 'footfall'; readonly running: boolean }
  | { readonly type: 'landmark-sighted'; readonly landmark: LandmarkKind }
  | { readonly type: 'arrived'; readonly sketch: Sketch }
  | { readonly type: 'returned'; readonly dimension: DimensionId }
  | { readonly type: 'set-out' }
  | { readonly type: 'page-turned' }
  | { readonly type: 'hush-noticed' }
  | { readonly type: 'hush-lost' }
  | { readonly type: 'caught'; readonly embers: number }
  | { readonly type: 'woke'; readonly atRefuge: boolean };

export type Page = { readonly kind: 'intro' } | { readonly kind: 'arrival'; readonly sketch: Sketch };
export type Scene =
  | { readonly kind: 'page'; readonly page: Page }
  | { readonly kind: 'walking' }
  | { readonly kind: 'taken'; readonly elapsed: number; readonly thrown: boolean };

export interface Walker {
  readonly x: number;
  readonly speed: number;
  readonly facing: -1 | 1;
  /** Position in the stride, 0 to 1. */
  readonly stride: number;
}

export interface Landmark {
  readonly kind: LandmarkKind;
  readonly x: number;
  readonly z: number;
  readonly sighted: boolean;
}

/** Read-only window on the game for everything that draws, plays or prints it. */
export interface WalkView {
  readonly time: number;
  readonly scene: Scene;
  readonly walker: Walker;
  readonly horizon: Horizon;
  /** The world being willed into place past the edge of sight. */
  readonly heading: TraitVector;
  /** The world underfoot. */
  readonly here: TraitVector;
  readonly dimension: DimensionId;
  readonly will: Will | null;
  readonly field: StampedStrip;
  readonly heights: StampedStrip;
  readonly plants: Iterable<Plant>;
  readonly plantRevision: number;
  readonly animals: readonly Animal[];
  readonly landmark: Landmark | null;
  readonly hush: Hush;
  /** How much colour the Hush has taken, 0 to 1. */
  readonly grey: number;
  readonly embers: number;
  readonly journal: Journal;
  readonly bearing: Bearing | null;
  readonly chapter: number;
  groundAt(x: number, z: number): number;
}

const TAKEN = { fall: 0.8, whole: 1.9 } as const;
const LANDMARK_DEPTH = -3;
const IDLE: Intent = { walk: 0, running: false, will: null };

/**
 * One walk through shadow: the aggregate that owns every rule of the game. It has no idea how it is drawn, heard or
 * controlled, so the same class can sit behind three.js today and another engine tomorrow.
 */
export class Walk implements WalkView {
  readonly field = new StampedStrip(RULES.columnSpacing, RULES.columns, TRAITS.length);
  readonly heights = new StampedStrip(RULES.columnSpacing, RULES.columns, 1);
  private readonly flora: Flora;
  private readonly fauna: Fauna;
  private readonly random: RandomSource;
  private readonly events: GameEvent[] = [];

  time = 0;
  scene: Scene;
  walker: Walker = { x: 0, speed: 0, facing: 1, stride: 0 };
  horizon: Horizon = { center: 0, halfWidth: 16, depth: 34 };
  heading: TraitVector;
  here: TraitVector;
  dimension: DimensionId;
  will: Will | null = null;
  landmark: Landmark | null = null;
  hush: Hush = HUSH_ELSEWHERE;
  embers: number;
  journal: Journal;
  chapter: number;
  private refuge: TraitVector;
  private returning: DimensionId | null = null;

  constructor(
    private readonly seed: number,
    private readonly sketches: readonly Sketch[],
    saved: SavedWalk | null = null,
  ) {
    this.flora = new Flora(seed);
    this.fauna = new Fauna(seed);
    this.random = createRandom(seed ^ 0x51ed);
    this.heading = this.here = saved?.heading ?? HOME;
    this.refuge = saved?.refuge ?? HOME;
    this.chapter = Math.min(saved?.chapter ?? 0, sketches.length);
    this.embers = clamp(saved?.embers ?? RULES.embers, 1, RULES.embers);
    this.dimension = dimensionAt(this.here);
    this.journal = Journal.of(saved?.journal ?? []).with(this.dimension);
    this.scene = saved?.begun ? { kind: 'walking' } : { kind: 'page', page: { kind: 'intro' } };
    this.look();
  }

  get plants(): Iterable<Plant> {
    return this.flora;
  }
  get plantRevision(): number {
    return this.flora.revision;
  }
  get animals(): readonly Animal[] {
    return this.fauna.animals;
  }
  get bearing(): Bearing | null {
    if (this.returning !== null) return { kind: 'return', dimension: this.returning };
    const sketch = this.sketches[this.chapter];
    return sketch ? { kind: 'sketch', sketch } : null;
  }
  get grey(): number {
    if (this.scene.kind !== 'taken') return 0;
    const t = this.scene.elapsed;
    return t < TAKEN.fall ? smoothstep(0, TAKEN.fall, t) : 1 - smoothstep(TAKEN.fall + 0.25, TAKEN.whole, t);
  }

  groundAt(x: number, z: number): number {
    return this.heights.sample(x, 0) + depthRise(z);
  }

  /** The renderer reports how much of the world it can show; that is what "in sight" means. */
  frame(halfWidth: number, depth: number): void {
    requires(halfWidth > 0 && depth > 0, 'the horizon must be open');
    this.horizon = { ...this.horizon, halfWidth: Math.min(halfWidth, MAX_HALF_WIDTH), depth };
    this.look();
  }

  save(): SavedWalk {
    return {
      version: 1,
      begun: !(this.scene.kind === 'page' && this.scene.page.kind === 'intro'),
      chapter: this.chapter,
      embers: this.embers,
      heading: this.heading,
      refuge: this.refuge,
      journal: this.journal.entries,
    };
  }

  command(c: Command): readonly GameEvent[] {
    switch (c.type) {
      case 'turn-page':
        if (this.scene.kind === 'page') {
          this.scene = { kind: 'walking' };
          this.events.push({ type: 'page-turned' });
        }
        break;
      case 'set-out':
        if (this.journal.has(c.dimension) && c.dimension !== this.dimension) {
          this.returning = c.dimension;
          this.landmark = null;
          this.events.push({ type: 'set-out' });
        }
        break;
      case 'forget-return':
        this.returning = null;
        break;
      case 'begin-again':
        this.chapter = 0;
        this.embers = RULES.embers;
        this.refuge = HOME;
        this.returning = null;
        this.hush = HUSH_ELSEWHERE;
        this.journal = Journal.blank;
        this.wakeIn(HOME);
        this.scene = { kind: 'page', page: { kind: 'intro' } };
        break;
    }
    return this.drain();
  }

  /** Advances the game by `dt` seconds and reports what happened. */
  step(dt: number, wanted: Intent): readonly GameEvent[] {
    requires(dt > 0 && dt <= 0.1, 'steps must be short');
    this.time += dt;
    const free = this.scene.kind === 'walking';
    const intent = free ? wanted : IDLE;
    this.will = intent.will;

    const moved = this.move(dt, intent);
    const shifted = this.shift(moved, intent.will);
    this.turnEye(dt);
    this.look();
    this.here = mapTraits((t) => this.field.sample(this.walker.x, TRAITS.indexOf(t)));

    if (free) {
      this.noticeBorder();
      this.placeLandmark();
      this.follow(dt, shifted, intent.running && moved > 0);
      this.arrive();
    } else if (this.scene.kind === 'taken') {
      this.beTaken(dt, this.scene);
    }

    this.fauna.live(dt, {
      time: this.time,
      walkerX: this.walker.x,
      walkerSpeed: Math.abs(this.walker.speed),
      hushX: this.hush.kind === 'hunting' ? this.hush.x : null,
    });
    return this.drain();
  }

  private drain(): readonly GameEvent[] {
    return this.events.splice(0);
  }

  private move(dt: number, intent: Intent): number {
    const { x, speed, facing, stride } = this.walker;
    const goal = intent.walk * (intent.running ? RULES.runSpeed : RULES.walkSpeed);
    const step = RULES.acceleration * dt;
    const next = Math.abs(goal - speed) <= step ? goal : speed + Math.sign(goal - speed) * step;
    const dx = next * dt;
    const pace = clamp((Math.abs(next) - RULES.walkSpeed) / (RULES.runSpeed - RULES.walkSpeed), 0, 1);
    const length = RULES.stride.walk + (RULES.stride.run - RULES.stride.walk) * pace;
    const phase = next === 0 ? stride : mod(stride + Math.abs(dx) / length, 1);
    if (Math.floor(phase * 2) !== Math.floor(stride * 2)) this.events.push({ type: 'footfall', running: pace > 0.5 });
    this.walker = { x: x + dx, speed: next, facing: intent.walk === 0 ? facing : intent.walk, stride: phase };
    return Math.abs(dx);
  }

  /** Wanting only works on the move: no distance, no change. */
  private shift(moved: number, will: Will | null): number {
    if (!will || moved === 0) return 0;
    const before = this.heading;
    this.heading = drift(before, will, moved * RULES.driftPerUnit);
    return distance(before, this.heading);
  }

  private turnEye(dt: number): void {
    const { x, facing, speed } = this.walker;
    const ahead = facing * Math.min(5, this.horizon.halfWidth * 0.3) * (Math.abs(speed) > 0.5 ? 1 : 0.7);
    const center = this.horizon.center + (x + ahead - this.horizon.center) * easing(1.9, dt);
    // However fast the walker goes, they stay in the picture.
    const slack = this.horizon.halfWidth * 0.6;
    this.horizon = { ...this.horizon, center: clamp(center, x - slack, x + slack) };
  }

  private look(): void {
    const h = this.horizon;
    const { steepestBlend, columnSpacing } = RULES;
    this.field.look(h.center, h.halfWidth + 1.5, gradualStamp((c) => this.heading[TRAITS[c] ?? 'light'], TRAITS.length, steepestBlend * columnSpacing));
    const far = Math.min(reachAt(h, RULES.farthestDepth) + 6, (RULES.columns * columnSpacing) / 2 - 1);
    const landChannel = TRAITS.indexOf('land');
    this.heights.look(h.center, far, (column, data, offset, neighbour) => {
      const x = column * columnSpacing;
      // Past the edge of sight the field simply repeats its last column, which is what is about to be stamped.
      const goal = groundHeight(this.seed, x, this.field.sample(x, landChannel));
      data[offset] = neighbour < 0 ? goal : approach(data[neighbour] ?? goal, goal, RULES.steepestGround * columnSpacing);
    });
    this.flora.look(h, this.heading);
    this.fauna.look(h, this.heading);
  }

  private noticeBorder(): void {
    const next = crossInto(this.dimension, this.here);
    if (next === this.dimension) return;
    this.dimension = next;
    const firstTime = !this.journal.has(next);
    this.journal = this.journal.with(next);
    this.events.push({ type: 'crossed', dimension: next, firstTime });
    if (this.returning === next) {
      this.returning = null;
      this.events.push({ type: 'returned', dimension: next });
    }
  }

  /** A place in the sketchbook appears past the edge of sight once the world out there matches the drawing. */
  private placeLandmark(): void {
    const { center, halfWidth } = this.horizon;
    const bearing = this.bearing;
    const matches = bearing?.kind === 'sketch' && answers(wantedTraits(bearing), this.heading);
    if (this.landmark) {
      const away = Math.abs(this.landmark.x - center);
      if (away > halfWidth + 18 || (away > halfWidth + 8 && !matches)) this.landmark = null;
      else if (!this.landmark.sighted && away < halfWidth - 1) {
        this.landmark = { ...this.landmark, sighted: true };
        this.events.push({ type: 'landmark-sighted', landmark: this.landmark.kind });
      }
    } else if (matches && this.walker.speed !== 0) {
      this.landmark = {
        kind: bearing.sketch.landmark,
        x: center + Math.sign(this.walker.speed) * (halfWidth + 8),
        z: LANDMARK_DEPTH,
        sighted: false,
      };
    }
  }

  private follow(dt: number, shifted: number, running: boolean): void {
    const { center, halfWidth } = this.horizon;
    const { hush, outcome } = stepHush(this.hush, {
      dt,
      awake: this.chapter > 0 && !this.landmark?.sighted,
      shifted,
      running,
      here: this.here,
      walkerX: this.walker.x,
      entryX: center - this.walker.facing * (halfWidth + 5),
    });
    this.hush = hush;
    if (outcome === 'noticed') this.events.push({ type: 'hush-noticed' });
    if (outcome === 'lost-you') this.events.push({ type: 'hush-lost' });
    if (outcome === 'caught-you') {
      this.embers--;
      this.scene = { kind: 'taken', elapsed: 0, thrown: false };
      this.events.push({ type: 'caught', embers: this.embers });
    }
  }

  /** Being caught throws the walker somewhere else; with no embers left, back to the last place that was safe. */
  private beTaken(dt: number, scene: Extract<Scene, { kind: 'taken' }>): void {
    const elapsed = scene.elapsed + dt;
    if (!scene.thrown && elapsed >= TAKEN.fall) {
      const atRefuge = this.embers <= 0;
      if (atRefuge) this.embers = RULES.embers;
      this.wakeIn(atRefuge ? this.refuge : this.scattered());
      this.scene = { kind: 'taken', elapsed, thrown: true };
      this.events.push({ type: 'woke', atRefuge });
      return;
    }
    this.scene = elapsed >= TAKEN.whole ? { kind: 'walking' } : { ...scene, elapsed };
  }

  private scattered(): TraitVector {
    return mapTraits((t) => {
      const jolt = this.random() < 0.6 ? (this.random() < 0.5 ? -1 : 1) * (0.2 + this.random() * 0.3) : 0;
      return clamp(this.here[t] + jolt, 0, 1);
    });
  }

  private wakeIn(shadow: TraitVector): void {
    this.heading = this.here = shadow;
    this.landmark = null;
    this.walker = { ...this.walker, speed: 0 };
    this.horizon = { ...this.horizon, center: this.walker.x };
    this.field.forget();
    this.heights.forget();
    this.flora.forget();
    this.fauna.forget();
    this.look();
    this.dimension = dimensionAt(shadow);
    this.journal = this.journal.with(this.dimension);
  }

  private arrive(): void {
    const sketch = this.sketches[this.chapter];
    if (this.scene.kind !== 'walking' || !sketch || this.landmark?.kind !== sketch.landmark) return;
    if (Math.abs(this.landmark.x - this.walker.x) > 1.2) return;
    this.chapter++;
    this.embers = RULES.embers;
    this.refuge = heartOf(this.dimension);
    this.hush = HUSH_ELSEWHERE;
    this.scene = { kind: 'page', page: { kind: 'arrival', sketch } };
    this.events.push({ type: 'arrived', sketch });
  }
}
