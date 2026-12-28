import { inSight, reachAt, type Horizon } from './horizon';
import { easing, mod } from './num';
import { hash01 } from './random';
import { pickStop, type StopIndex, type TraitVector } from './traits';

export const SPECIES = ['deer', 'hare', 'crane', 'moth', 'whale'] as const;
export type Species = (typeof SPECIES)[number];

export interface Animal {
  readonly key: string;
  readonly species: Species;
  readonly x: number;
  readonly z: number;
  /** Height above the ground at x. */
  readonly altitude: number;
  readonly facing: -1 | 1;
  /** Position in the gait or wingbeat, 0 to 1. */
  readonly gait: number;
  readonly scale: number;
  readonly alarmed: boolean;
}

type Mutable<T> = { -readonly [K in keyof T]: T[K] };
interface Body extends Mutable<Animal> {
  readonly homeX: number;
  readonly homeAltitude: number;
  readonly offset: number;
  speed: number;
}

export interface Surroundings {
  readonly time: number;
  readonly walkerX: number;
  readonly walkerSpeed: number;
  readonly hushX: number | null;
}

/** One strategy per species: how many come, where they settle, and how they carry themselves. */
interface Nature {
  /** Share of the places it could settle that it does. */
  readonly common: number;
  readonly herd: readonly [number, number];
  readonly depth: readonly [number, number];
  readonly altitude: readonly [number, number];
  readonly spread: number;
  readonly scale: readonly [number, number];
  live(self: Body, dt: number, around: Surroundings): void;
}

const TREE_LINE = -13;

/** Which way to run, or 0 when nothing is wrong. */
const dread = (self: Body, around: Surroundings, shyness: number): -1 | 0 | 1 => {
  if (around.hushX !== null && Math.abs(around.hushX - self.x) < 34) return self.x >= around.hushX ? 1 : -1;
  // Out by the tree line nobody can bother them.
  if (self.z < TREE_LINE) return 0;
  const gap = self.x - around.walkerX;
  const shy = shyness * (around.walkerSpeed > 5.5 ? 1.8 : around.walkerSpeed > 0.5 ? 1 : 0.4);
  return Math.abs(gap) < shy ? (gap >= 0 ? 1 : -1) : 0;
};

const onFoot =
  (shyness: number, flight: number, stroll: number, stride: number): Nature['live'] =>
  (self, dt, around) => {
    const away = dread(self, around, shyness);
    self.alarmed = away !== 0;
    const wandering = Math.sin(around.time * 0.23 + self.offset * 40) > 0.45;
    const goal = away !== 0 ? flight * (0.8 + 0.5 * self.offset) : wandering ? stroll : 0;
    if (away !== 0) self.facing = away;
    else if (wandering && self.speed < 0.1) self.facing = Math.sin(self.offset * 91 + Math.floor(around.time / 9)) > 0 ? 1 : -1;
    self.speed += (goal - self.speed) * easing(away !== 0 ? 6 : 2.5, dt);
    self.x += self.facing * self.speed * dt;
    // They bolt for the trees, not down the path, so a running walker never herds them along.
    if (away !== 0 && self.z > TREE_LINE - 2) self.z -= self.speed * 0.45 * dt;
    self.gait = self.speed < 0.15 ? 0 : mod(self.gait + (self.speed * dt) / stride, 1);
  };

const NATURES: Readonly<Record<Species, Nature>> = {
  deer: { common: 0.6, herd: [2, 3], depth: [-2.2, -9], altitude: [0, 0], spread: 7, scale: [2.3, 3], live: onFoot(6, 8.5, 0.9, 3.2) },
  hare: { common: 0.65, herd: [2, 4], depth: [-1.4, -5], altitude: [0, 0], spread: 6, scale: [1.05, 1.35], live: onFoot(3.6, 7.5, 1.4, 1.7) },
  crane: {
    common: 0.5,
    herd: [4, 6],
    depth: [-5, -14],
    altitude: [6.5, 10],
    spread: 9,
    scale: [2.5, 3.3],
    live: (self, dt, around) => {
      const away = dread(self, around, 0);
      self.alarmed = away !== 0;
      if (away !== 0) self.facing = away;
      self.speed += ((away !== 0 ? 9 : 2.6) - self.speed) * easing(2, dt);
      self.x += self.facing * self.speed * dt;
      self.altitude = self.homeAltitude + Math.sin(around.time * 0.7 + self.offset * 9) * 0.5;
      self.gait = mod(self.gait + dt * (0.9 + self.speed * 0.08), 1);
    },
  },
  moth: {
    common: 0.7,
    herd: [8, 13],
    depth: [1.2, -6],
    altitude: [0.8, 3.4],
    spread: 9,
    scale: [0.5, 0.8],
    live: (self, dt, around) => {
      const away = dread(self, around, 0);
      self.alarmed = away !== 0;
      // Moths come to the lantern, unless something worse is near.
      const drawn = away === 0 && Math.abs(around.walkerX - self.homeX) < 7 ? 0.55 : 0;
      const homeX = self.homeX + (around.walkerX - self.homeX) * drawn + away * 4;
      const t = around.time;
      const goalX = homeX + Math.sin(t * 0.8 + self.offset * 50) * 1.5 + Math.sin(t * 2.1 + self.offset * 13) * 0.4;
      const previous = self.x;
      self.x += (goalX - self.x) * easing(1.6, dt);
      self.altitude = self.homeAltitude + Math.sin(t * 1.3 + self.offset * 31) * 0.6;
      self.facing = self.x >= previous ? 1 : -1;
      self.gait = mod(self.gait + dt * 3.2, 1);
    },
  },
  whale: {
    common: 0.3,
    herd: [1, 1],
    depth: [-26, -32],
    altitude: [14, 19],
    spread: 16,
    scale: [10, 15],
    live: (self, dt, around) => {
      self.speed += (0.9 - self.speed) * easing(1, dt);
      self.x += self.facing * self.speed * dt;
      self.altitude = self.homeAltitude + Math.sin(around.time * 0.25 + self.offset * 7) * 1.1;
      self.gait = mod(self.gait + dt * 0.16, 1);
    },
  },
};

const CELL = 15;
const APPEAR = 2.5;
const VANISH = 10;

const between = (range: readonly [number, number], t: number): number => range[0] + (range[1] - range[0]) * t;

/** The herd that settles in one cell of one shadow. */
export const herdIn = (seed: number, cell: number, shadow: TraitVector): { species: Species; animals: readonly Animal[] } | null => {
  const roll = (salt: number): number => hash01(seed + 7000 + salt, cell);
  const stop: StopIndex = pickStop(shadow.animals, roll(2));
  const species = SPECIES[stop];
  const nature = NATURES[species];
  if (roll(1) > nature.common) return null;
  const count = Math.round(between(nature.herd, roll(3)));
  const facing = roll(4) > 0.5 ? 1 : -1;
  const animals = Array.from({ length: count }, (_, i): Body => {
    const own = (salt: number): number => hash01(seed + 7100 + salt + i * 17, cell);
    const x = (cell + 0.5) * CELL + (own(1) - 0.5) * nature.spread;
    const altitude = between(nature.altitude, own(2));
    return {
      key: `${cell}:${i}`,
      species,
      x,
      homeX: x,
      z: between(nature.depth, own(3)),
      altitude,
      homeAltitude: altitude,
      facing,
      gait: own(4),
      scale: between(nature.scale, own(5)),
      offset: own(6),
      speed: 0,
      alarmed: false,
    };
  });
  return { species, animals };
};

/** Every animal in sight. */
export class Fauna {
  private readonly settled = new Set<number>();
  private bodies: Body[] = [];

  constructor(private readonly seed: number) {}

  get animals(): readonly Animal[] {
    return this.bodies;
  }

  forget(): void {
    this.settled.clear();
    this.bodies = [];
  }

  look(h: Horizon, beyond: TraitVector): void {
    const reach = h.halfWidth + CELL;
    const from = Math.floor((h.center - reach) / CELL);
    const to = Math.floor((h.center + reach) / CELL);
    for (let cell = from; cell <= to; cell++) {
      // A herd is decided whole, just before its first member would show.
      const near = Math.abs((cell + 0.5) * CELL - h.center) - CELL / 2;
      if (this.settled.has(cell) || near > h.halfWidth + APPEAR) continue;
      this.settled.add(cell);
      const herd = herdIn(this.seed, cell, beyond);
      if (herd) this.bodies.push(...(herd.animals as readonly Body[]));
    }
    for (const cell of this.settled) if (cell < from - 1 || cell > to + 1) this.settled.delete(cell);
    this.bodies = this.bodies.filter((b) => Math.abs(b.x - h.center) < reachAt(h, b.z) + VANISH + b.scale || inSight(h, b.x, b.z, VANISH));
  }

  live(dt: number, around: Surroundings): void {
    for (const b of this.bodies) NATURES[b.species].live(b, dt, around);
  }
}
