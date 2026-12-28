import * as fc from 'fast-check';
import { TRAITS, type StopIndex, type TraitVector, type Will } from '../src/domain/traits';

export const unit = fc.double({ min: 0, max: 1, noNaN: true });
export const vector: fc.Arbitrary<TraitVector> = fc.record({ light: unit, grass: unit, land: unit, trees: unit, animals: unit });
const stop = fc.integer({ min: 0, max: 4 }) as fc.Arbitrary<StopIndex>;
export const stops = fc.record({ light: stop, grass: stop, land: stop, trees: stop, animals: stop });
export const will: fc.Arbitrary<Will> = fc.record({ trait: fc.constantFrom(...TRAITS), pull: fc.constantFrom(-1 as const, 1 as const) });
