import { requires } from './errors';
import { STOPS, TRAITS, mapTraits, stopOf, valueOf, type StopIndex, type StopVector, type TraitVector } from './traits';

declare const dimensionBrand: unique symbol;
/** One of the 3,125 named dimensions: a cell of trait space, one stop per trait. */
export type DimensionId = number & { readonly [dimensionBrand]: true };

export const DIMENSION_COUNT = STOPS ** TRAITS.length;

export const isDimensionId = (n: unknown): n is DimensionId =>
  typeof n === 'number' && Number.isInteger(n) && n >= 0 && n < DIMENSION_COUNT;

export const encodeStops = (stops: StopVector): DimensionId =>
  TRAITS.reduce((id, t) => id * STOPS + stops[t], 0) as DimensionId;

export const decodeStops = (id: DimensionId): StopVector => {
  requires(isDimensionId(id), `not a dimension: ${id}`);
  return mapTraits((t) => (Math.floor(id / STOPS ** (TRAITS.length - 1 - TRAITS.indexOf(t))) % STOPS) as StopIndex);
};

export const dimensionAt = (v: TraitVector): DimensionId => encodeStops(mapTraits((t) => stopOf(v[t])));

/** The heart of a dimension, where every trait sits exactly on its stop. */
export const heartOf = (id: DimensionId): TraitVector => {
  const stops = decodeStops(id);
  return mapTraits((t) => valueOf(stops[t]));
};

/** Extra ground, in stops, that must be covered before a border counts as crossed. Stops flicker on the line. */
const BORDER_GRIP = 0.08;

export const crossInto = (current: DimensionId, v: TraitVector): DimensionId => {
  const held = decodeStops(current);
  return encodeStops(
    mapTraits((t) => (Math.abs(v[t] * (STOPS - 1) - held[t]) > 0.5 + BORDER_GRIP ? stopOf(v[t]) : held[t])),
  );
};

const HEADS = ['Ash', 'Bel', 'Cor', 'Dun', 'Eld', 'Fen', 'Gar', 'Hal', 'Is', 'Jor', 'Kel', 'Lor', 'Mar', 'Nev', 'Or', 'Pell', 'Quill', 'Ros', 'Sel', 'Thal', 'Ul', 'Ver', 'Wen', 'Yar', 'Zeph'] as const;
const HEARTS = ['a', 'e', 'i', 'o', 'u', 'am', 'an', 'ar', 'el', 'en', 'er', 'il', 'im', 'in', 'ir', 'ol', 'om', 'on', 'or', 'ul', 'um', 'un', 'ur', 'ae', 'ia'] as const;
const TAILS = ['dh', 'mere', 'ness', 'th', 'wick'] as const;

/**
 * Every dimension has its own name. The affine step (1877 is coprime with 5^5) scatters neighbours, so crossing one
 * border changes the whole name and not just its last syllable.
 */
export const dimensionName = (id: DimensionId): string => {
  const n = (id * 1877 + 911) % DIMENSION_COUNT;
  const head = HEADS[Math.floor(n / 125)] ?? '';
  const heart = HEARTS[Math.floor(n / 5) % 25] ?? '';
  return `${head}${heart}${TAILS[n % 5] ?? ''}`;
};
