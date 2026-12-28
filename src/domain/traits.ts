import { approach, clamp, clamp01 } from './num';

/**
 * A shadow is a point in trait space. Every axis runs from 0, exactly like home, to 1, as strange as it gets.
 * Five stops per axis give the named looks; everything between two stops is a blend of them.
 */
export const TRAITS = ['light', 'grass', 'land', 'trees', 'animals'] as const;
export type TraitId = (typeof TRAITS)[number];
export type TraitVector = Readonly<Record<TraitId, number>>;

export const STOPS = 5;
export type StopIndex = 0 | 1 | 2 | 3 | 4;
export type StopVector = Readonly<Record<TraitId, StopIndex>>;

/** -1 pulls a trait back toward home, +1 pushes it toward the strange. */
export type Pull = -1 | 1;
export interface Will {
  readonly trait: TraitId;
  readonly pull: Pull;
}

export const mapTraits = <T>(f: (trait: TraitId) => T): Record<TraitId, T> => ({
  light: f('light'),
  grass: f('grass'),
  land: f('land'),
  trees: f('trees'),
  animals: f('animals'),
});

export const HOME: TraitVector = Object.freeze(mapTraits(() => 0));

export const stopOf = (value: number): StopIndex => clamp(Math.round(value * (STOPS - 1)), 0, STOPS - 1) as StopIndex;
export const valueOf = (stop: StopIndex): number => stop / (STOPS - 1);

export const drift = (v: TraitVector, will: Will, amount: number): TraitVector => {
  const next = clamp01(v[will.trait] + will.pull * amount);
  return next === v[will.trait] ? v : { ...v, [will.trait]: next };
};

export const distance = (a: TraitVector, b: TraitVector): number =>
  Math.sqrt(TRAITS.reduce((sum, t) => sum + (a[t] - b[t]) ** 2, 0));

/** Moves every axis of `from` toward `to` by at most `maxStep`. */
export const approachVector = (from: TraitVector, to: TraitVector, maxStep: number): TraitVector =>
  mapTraits((t) => approach(from[t], to[t], maxStep));

/**
 * Which of two neighbouring stops a single thing shows. A blend of 0.3 means three things in ten have already
 * crossed over, and because each thing keeps its own `threshold`, a thing never flips back while the trait climbs.
 */
export const pickStop = (value: number, threshold: number): StopIndex => {
  const scaled = clamp01(value) * (STOPS - 1);
  const lower = Math.min(Math.floor(scaled), STOPS - 2);
  const fraction = scaled - lower;
  return (fraction > threshold ? lower + 1 : lower) as StopIndex;
};
