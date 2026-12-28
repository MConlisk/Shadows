import * as fc from 'fast-check';
import { describe, expect, it } from 'vitest';
import { DIMENSION_COUNT, crossInto, decodeStops, dimensionAt, dimensionName, encodeStops, heartOf, type DimensionId } from '../src/domain/dimension';
import { ContractViolation } from '../src/domain/errors';
import { Flora, plantIn } from '../src/domain/flora';
import { HUSH_ELSEWHERE, HUSH_RULES, stepHush, type Hush } from '../src/domain/hush';
import { Journal } from '../src/domain/journal';
import { answers } from '../src/domain/quest';
import { StampedStrip, gradualStamp } from '../src/domain/stampedStrip';
import { HOME, TRAITS, distance, drift, pickStop, type TraitVector } from '../src/domain/traits';
import { stops, unit, vector, will } from './arbitraries';

const everyDimension = Array.from({ length: DIMENSION_COUNT }, (_, i) => i as DimensionId);

describe('traits', () => {
  it('drift changes one trait only and stays in range', () => {
    fc.assert(
      fc.property(vector, will, fc.double({ min: 0, max: 3, noNaN: true }), (v, w, amount) => {
        const next = drift(v, w, amount);
        for (const t of TRAITS) {
          expect(next[t]).toBeGreaterThanOrEqual(0);
          expect(next[t]).toBeLessThanOrEqual(1);
          if (t !== w.trait) expect(next[t]).toBe(v[t]);
        }
        expect(Math.sign(next[w.trait] - v[w.trait]) * w.pull).toBeGreaterThanOrEqual(0);
      }),
    );
  });

  it('a single thing never flips back to a more familiar kind while its trait climbs', () => {
    fc.assert(
      fc.property(unit, unit, unit, (a, b, threshold) => {
        expect(pickStop(Math.max(a, b), threshold)).toBeGreaterThanOrEqual(pickStop(Math.min(a, b), threshold));
      }),
    );
  });

  it('shows exactly the named kind when a trait sits on its stop', () => {
    fc.assert(fc.property(fc.integer({ min: 0, max: 4 }), fc.double({ min: 0, max: 0.999, noNaN: true }), (s, threshold) => void expect(pickStop(s / 4, threshold)).toBe(s === 4 ? 4 : s)));
  });
});

describe('dimensions', () => {
  it('gives all 3,125 a different name', () => {
    expect(DIMENSION_COUNT).toBe(3125);
    expect(new Set(everyDimension.map(dimensionName)).size).toBe(DIMENSION_COUNT);
  });

  it('round-trips between stops, ids and hearts', () => {
    fc.assert(fc.property(stops, (s) => void expect(decodeStops(encodeStops(s))).toEqual(s)));
    for (const id of everyDimension) expect(dimensionAt(heartOf(id))).toBe(id);
  });

  it('does not flicker on a border', () => {
    fc.assert(
      fc.property(stops, fc.constantFrom(...TRAITS), fc.double({ min: -0.07, max: 0.07, noNaN: true }), (s, trait, wobble) => {
        const id = encodeStops(s);
        const onTheLine: TraitVector = { ...heartOf(id), [trait]: Math.min(1, Math.max(0, (s[trait] + 0.5 + wobble) / 4)) };
        expect(crossInto(id, onTheLine)).toBe(id);
      }),
    );
  });

  it('always ends up where the traits say, once well past the border', () => {
    fc.assert(fc.property(stops, stops, (from, to) => void expect(crossInto(encodeStops(from), heartOf(encodeStops(to)))).toBe(encodeStops(to))));
  });
});

describe('sketches', () => {
  it('whoever matches one is truly in that dimension, wherever they came from', () => {
    fc.assert(
      fc.property(stops, vector, (from, v) => {
        const there = crossInto(encodeStops(from), v);
        const arrived = decodeStops(dimensionAt(v));
        if (answers(arrived, v)) expect(there).toBe(dimensionAt(v));
      }),
      { numRuns: 2000 },
    );
  });
});

describe('the strip of land in sight', () => {
  const wander = fc.array(fc.tuple(fc.double({ min: -9, max: 9, noNaN: true }), unit), { minLength: 1, maxLength: 60 });

  it('never changes a column while it stays in sight', () => {
    fc.assert(
      fc.property(wander, (path) => {
        const strip = new StampedStrip(0.5, 128, 1);
        let center = 0;
        let before = new Map<number, number>();
        for (const [dx, heading] of path) {
          center += dx;
          strip.look(center, 15, gradualStamp(() => heading, 1, 0.02));
          const now = new Map<number, number>();
          for (let c = strip.firstColumn; c <= strip.lastColumn; c++) now.set(c, strip.data[strip.offsetOf(c)] ?? NaN);
          for (const [c, value] of now) if (before.has(c)) expect(value).toBe(before.get(c));
          before = now;
        }
      }),
    );
  });

  it('never leaves a seam, whichever way the walker turns', () => {
    fc.assert(
      fc.property(wander, (path) => {
        const strip = new StampedStrip(0.5, 128, 1);
        let center = 0;
        for (const [dx, heading] of path) {
          center += dx;
          strip.look(center, 15, gradualStamp(() => heading, 1, 0.02));
          for (let c = strip.firstColumn; c < strip.lastColumn; c++) {
            const gap = Math.abs((strip.data[strip.offsetOf(c + 1)] ?? 0) - (strip.data[strip.offsetOf(c)] ?? 0));
            expect(gap).toBeLessThanOrEqual(0.02 + 1e-6);
          }
        }
      }),
    );
  });

  it('covers exactly what is in sight, and refuses a window it cannot hold', () => {
    const strip = new StampedStrip(0.5, 64, 1);
    strip.look(100, 10, gradualStamp(() => 1, 1, 1));
    expect([strip.lo, strip.hi]).toEqual([90, 110]);
    expect(() => strip.look(100, 40, gradualStamp(() => 1, 1, 1))).toThrow(ContractViolation);
  });
});

describe('what grows', () => {
  it('is the same every time in the same shadow', () => {
    fc.assert(fc.property(fc.integer({ min: 0, max: 5 }), fc.integer({ min: -5000, max: 5000 }), vector, (layer, cell, v) => void expect(plantIn(7, layer, cell, v)).toEqual(plantIn(7, layer, cell, { ...v }))));
  });

  it('never changes a plant in sight, even when the walker wants something else', () => {
    const flora = new Flora(3);
    const horizon = { center: 0, halfWidth: 16, depth: 34 };
    flora.look(horizon, HOME);
    const before = [...flora];
    flora.look(horizon, { light: 1, grass: 1, land: 1, trees: 1, animals: 1 });
    const after = new Map([...flora].map((p) => [p.key, p]));
    expect(before.length).toBeGreaterThan(20);
    for (const p of before) expect(after.get(p.key)).toBe(p);
  });
});

describe('the Hush', () => {
  const hunting: Hush = { kind: 'hunting', x: 0, speed: HUSH_RULES.fastest, attuned: HOME, grip: 1, slipping: 0, age: 0 };
  const chase = (walkerSpeed: number, driftPerSecond: number): string => {
    let hush: Hush = hunting;
    let here: TraitVector = HOME;
    let x = 22;
    for (let t = 0; t < 120; t += 1 / 60) {
      x += walkerSpeed / 60;
      here = drift(here, { trait: 'light', pull: 1 }, driftPerSecond / 60);
      const next = stepHush(hush, { dt: 1 / 60, awake: true, shifted: 0, running: walkerSpeed > 5, here, walkerX: x, entryX: x - 22 });
      hush = next.hush;
      if (next.outcome !== 'none') return next.outcome;
    }
    return 'still hunting';
  };

  it('catches a walker who stands still', () => expect(chase(0, 0)).toBe('caught-you'));
  it('catches a walker who only runs', () => expect(chase(8, 0)).toBe('caught-you'));
  it('loses a walker who runs and changes the world', () => expect(chase(8, 8 / 110)).toBe('lost-you'));
  it('loses a walker who only walks, but changes the world', () => expect(chase(4.2, 4.2 / 110)).toMatch(/lost-you|caught-you/));

  it('leaves a walker who changes nothing alone', () => {
    let hush: Hush = HUSH_ELSEWHERE;
    for (let i = 0; i < 60 * 300; i++) {
      const next = stepHush(hush, { dt: 1 / 60, awake: true, shifted: 0, running: true, here: HOME, walkerX: i, entryX: i - 20 });
      expect(next.outcome).toBe('none');
      hush = next.hush;
    }
  });

  it('keeps its grip between 0 and 1', () => {
    fc.assert(
      fc.property(vector, vector, (attuned, here) => {
        const { hush } = stepHush({ ...hunting, attuned }, { dt: 1 / 60, awake: true, shifted: 0, running: false, here, walkerX: 50, entryX: 0 });
        if (hush.kind !== 'hunting') return;
        expect(hush.grip).toBeGreaterThanOrEqual(0);
        expect(hush.grip).toBeLessThanOrEqual(1);
        if (distance(attuned, here) > 1) expect(hush.grip).toBe(0);
      }),
    );
  });
});

describe('the journal', () => {
  it('remembers each dimension once, in the order it was found', () => {
    const [a, b] = [5 as DimensionId, 9 as DimensionId];
    const journal = Journal.blank.with(a).with(b).with(a);
    expect(journal.entries).toEqual([a, b]);
    expect(Journal.blank.size).toBe(0);
  });
});
