import { STOPS, type TraitVector } from './traits';
import { clamp01, smoothstep } from './num';
import { noise1 } from './random';

type Profile = (seed: number, x: number) => number;

/** Ground under the path, one profile per stop of the `land` trait. Kept gentle: the walk should never be a climb. */
const PROFILES: readonly Profile[] = [
  /* meadow    */ (s, x) => 0.5 * noise1(s, x / 22) + 0.12 * noise1(s + 1, x / 7),
  /* downs     */ (s, x) => 1.5 * noise1(s, x / 30) + 0.25 * noise1(s + 1, x / 9),
  /* mesa      */ (s, x) => 1.7 * smoothstep(-0.28, 0.28, noise1(s, x / 26)) - 0.6 + 0.12 * noise1(s + 1, x / 6),
  /* alpine    */ (s, x) => 2.0 * noise1(s, x / 28) + 0.45 * noise1(s + 1, x / 8),
  /* shattered */ (s, x) => 1.0 * noise1(s, x / 18) + 0.4 * noise1(s + 1, x / 5),
];

export const groundHeight = (seed: number, x: number, land: number): number => {
  const scaled = clamp01(land) * (STOPS - 1);
  const i = Math.min(Math.floor(scaled), STOPS - 2);
  const f = scaled - i;
  const a = PROFILES[i];
  const b = PROFILES[i + 1];
  return a && b ? a(seed, x) * (1 - f) + b(seed, x) * f : 0;
};

/** The field tilts up away from the path and falls off in front of it. The renderer mirrors this in GLSL. */
export const depthRise = (z: number): number => (z < -4 ? (-4 - z) * 0.06 : z > 3 ? (3 - z) * 0.05 : 0);

/** How thickly things grow, by land and by what is growing. */
export const treeDensity = (v: TraitVector): number => {
  const byLand = [0.55, 0.5, 0.36, 0.52, 0.44] as const;
  const scaled = clamp01(v.land) * (STOPS - 1);
  const i = Math.min(Math.floor(scaled), STOPS - 2);
  return (byLand[i] ?? 0.5) + ((byLand[i + 1] ?? 0.5) - (byLand[i] ?? 0.5)) * (scaled - i);
};
