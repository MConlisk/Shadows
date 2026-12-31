import { inSight, reachAt, type Horizon } from './horizon';
import { hash01 } from './random';
import { treeDensity } from './terrain';
import { pickStop, type StopIndex, type TraitVector } from './traits';

export type PlantKind = 'tree' | 'bush' | 'boulder';

export interface Plant {
  readonly key: string;
  readonly kind: PlantKind;
  readonly species: StopIndex;
  readonly variant: 0 | 1 | 2;
  readonly x: number;
  readonly z: number;
  readonly scale: number;
  readonly mirrored: boolean;
}

interface Stratum {
  readonly name: string;
  readonly kind: PlantKind;
  readonly cell: number;
  readonly near: number;
  readonly far: number;
  readonly abundance: number;
  readonly scale: readonly [number, number];
}

const STRATA: readonly Stratum[] = [
  { name: 'far', kind: 'tree', cell: 2.7, near: -19, far: -31, abundance: 1.15, scale: [7.5, 11.5] },
  { name: 'mid', kind: 'tree', cell: 4.2, near: -9, far: -16, abundance: 0.95, scale: [8, 12] },
  { name: 'near', kind: 'tree', cell: 9.5, near: -3.2, far: -6, abundance: 0.95, scale: [8.5, 12.5] },
  { name: 'stone', kind: 'boulder', cell: 13, near: -2, far: -12, abundance: 0.9, scale: [0.9, 2.2] },
  { name: 'bush', kind: 'bush', cell: 6, near: -1.8, far: -9, abundance: 1.1, scale: [1.1, 2] },
  { name: 'front', kind: 'bush', cell: 15, near: 6.5, far: 4, abundance: 1.1, scale: [1.6, 2.6] },
];

/** Margins keep a tree's crown from popping at the edge of the picture. */
const APPEAR = 5;
const VANISH = 7;

/** What grows in one cell of one shadow. Pure: the same shadow is always the same place. */
export const plantIn = (seed: number, stratumIndex: number, cell: number, shadow: TraitVector): Plant | null => {
  const s = STRATA[stratumIndex];
  if (!s) return null;
  const roll = (salt: number): number => hash01(seed + stratumIndex * 101 + salt, cell);
  if (roll(1) > treeDensity(shadow) * s.abundance) return null;
  return {
    key: `${s.name}:${cell}`,
    kind: s.kind,
    species: pickStop(shadow.trees, roll(2)),
    variant: Math.min(2, Math.floor(roll(3) * 3)) as 0 | 1 | 2,
    x: (cell + 0.15 + roll(4) * 0.7) * s.cell,
    z: s.near + (s.far - s.near) * roll(5),
    scale: s.scale[0] + (s.scale[1] - s.scale[0]) * roll(6),
    mirrored: roll(7) > 0.5,
  };
};

/** Everything growing in sight. Plants are decided as they come into view and dropped once they leave it. */
export class Flora {
  private readonly standing = new Map<string, Plant | null>();
  revision = 0;

  constructor(private readonly seed: number) {}

  *[Symbol.iterator](): IterableIterator<Plant> {
    for (const p of this.standing.values()) if (p) yield p;
  }

  forget(): void {
    this.standing.clear();
    this.revision++;
  }

  look(h: Horizon, beyond: TraitVector): void {
    STRATA.forEach((s, index) => {
      const reach = reachAt(h, Math.min(s.near, s.far)) + APPEAR;
      const from = Math.floor((h.center - reach) / s.cell);
      const to = Math.ceil((h.center + reach) / s.cell);
      for (let cell = from; cell <= to; cell++) {
        const key = `${s.name}:${cell}`;
        if (this.standing.has(key)) continue;
        const plant = plantIn(this.seed, index, cell, beyond);
        if (plant && !inSight(h, plant.x, plant.z, APPEAR)) continue;
        this.standing.set(key, plant);
        if (plant) this.revision++;
      }
      for (const [key, plant] of this.standing) {
        if (!key.startsWith(`${s.name}:`)) continue;
        const cell = Number(key.slice(s.name.length + 1));
        const gone = plant ? !inSight(h, plant.x, plant.z, VANISH) : cell < from - 1 || cell > to + 1;
        if (!gone) continue;
        this.standing.delete(key);
        if (plant) this.revision++;
      }
    });
  }
}
