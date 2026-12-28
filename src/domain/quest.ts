import { decodeStops, type DimensionId } from './dimension';
import { STOPS, TRAITS, type StopIndex, type TraitId, type TraitVector } from './traits';

export const LANDMARKS = ['gate', 'bell', 'lighthouse', 'stair', 'house'] as const;
export type LandmarkKind = (typeof LANDMARKS)[number];

/** A drawing in the sketchbook. Traits it says nothing about are free. */
export interface Sketch {
  readonly id: string;
  readonly title: string;
  readonly landmark: LandmarkKind;
  readonly traits: Readonly<Partial<Record<TraitId, StopIndex>>>;
  /** What she wrote beside the drawing, one line per trait it pins down. */
  readonly clues: Readonly<Partial<Record<TraitId, string>>>;
  /** What the walker finds on arriving. */
  readonly found: readonly string[];
  /** Her note on the back. */
  readonly note: string;
}

/** Where the walker is headed: a place in the sketchbook, or back to a dimension they have already seen. */
export type Bearing =
  | { readonly kind: 'sketch'; readonly sketch: Sketch }
  | { readonly kind: 'return'; readonly dimension: DimensionId };

export const wantedTraits = (b: Bearing): Readonly<Partial<Record<TraitId, StopIndex>>> =>
  b.kind === 'sketch' ? b.sketch.traits : decodeStops(b.dimension);

/**
 * How far from a stop, in stops, still counts as being there. Tighter than the grip a border has on the walker
 * (0.58 out of the old stop is 0.42 from the new one), so whoever matches a drawing is always truly in that dimension.
 */
export const LIKENESS = 0.4;

export const unmetTraits = (wanted: Readonly<Partial<Record<TraitId, StopIndex>>>, v: TraitVector): readonly TraitId[] =>
  TRAITS.filter((t) => {
    const stop = wanted[t];
    return stop !== undefined && Math.abs(v[t] * (STOPS - 1) - stop) > LIKENESS;
  });

export const answers = (wanted: Readonly<Partial<Record<TraitId, StopIndex>>>, v: TraitVector): boolean =>
  unmetTraits(wanted, v).length === 0;
