import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import * as fc from 'fast-check';
import { describe, expect, it } from 'vitest';
import { Game } from '../src/application/game';
import type { Lens, Presenter, SaveSlot } from '../src/application/ports';
import { parseWalk, serialiseWalk, type SavedWalk } from '../src/application/savedWalk';
import { Walk, type GameEvent, type Intent } from '../src/application/walk';
import { SKETCHES } from '../src/content/story';
import { DIMENSION_COUNT, dimensionAt, type DimensionId } from '../src/domain/dimension';
import { HOME, TRAITS, distance } from '../src/domain/traits';
import { vector, will } from './arbitraries';
import { autopilot } from './autopilot';

const DT = 1 / 60;
const begun = (over: Partial<SavedWalk> = {}): SavedWalk => ({ version: 1, begun: true, chapter: 0, embers: 3, heading: HOME, refuge: HOME, journal: [], ...over });

describe('walking in shadow', () => {
  it('wanting without walking changes nothing', () => {
    fc.assert(
      fc.property(vector, will, (heading, w) => {
        const walk = new Walk(1, SKETCHES, begun({ heading }));
        for (let i = 0; i < 90; i++) walk.step(DT, { walk: 0, running: true, will: w });
        expect(walk.heading).toEqual(heading);
      }),
      { numRuns: 20 },
    );
  });

  it('walking without wanting changes nothing', () => {
    const walk = new Walk(1, SKETCHES, begun());
    for (let i = 0; i < 1200; i++) walk.step(DT, { walk: 1, running: true, will: null });
    expect(walk.walker.x).toBeGreaterThan(100);
    expect(distance(walk.here, HOME)).toBe(0);
    expect(walk.journal.size).toBe(1);
  });

  it('the world changes out of sight first, and underfoot only once you get there', () => {
    const walk = new Walk(1, SKETCHES, begun());
    const intent: Intent = { walk: 1, running: false, will: { trait: 'grass', pull: 1 } };
    for (let i = 0; i < 90; i++) walk.step(DT, intent);
    expect(walk.heading.grass).toBeGreaterThan(0.03);
    expect(walk.here.grass).toBe(0);
    for (let i = 0; i < 900; i++) walk.step(DT, intent);
    expect(walk.here.grass).toBeGreaterThan(0.2);
    expect(walk.here.grass).toBeLessThan(walk.heading.grass);
  });

  it('the walker never leaves the picture or falls through the ground', () => {
    const paces = fc.array(fc.record({ walk: fc.constantFrom(-1 as const, 0 as const, 1 as const), running: fc.boolean(), will }), { minLength: 1, maxLength: 12 });
    fc.assert(
      fc.property(paces, fc.integer(), (moves, seed) => {
        const walk = new Walk(seed, SKETCHES, begun());
        for (const m of moves)
          for (let i = 0; i < 60; i++) {
            walk.step(DT, m);
            expect(Math.abs(walk.walker.x - walk.horizon.center)).toBeLessThan(walk.horizon.halfWidth);
            const y = walk.groundAt(walk.walker.x, 0);
            const rise = Math.abs(walk.groundAt(walk.walker.x + 0.5, 0) - y);
            expect(Number.isFinite(y)).toBe(true);
            expect(rise).toBeLessThan(0.6);
          }
      }),
      { numRuns: 25 },
    );
  });

  it.each([1, 7, 42, 2026])('the whole story can be finished (seed %i)', (seed) => {
    const walk = new Walk(seed, SKETCHES);
    const seen: GameEvent[] = [];
    let seconds = 0;
    while (walk.chapter < SKETCHES.length && seconds < 1500) {
      if (walk.scene.kind === 'page') seen.push(...walk.command({ type: 'turn-page' }));
      seen.push(...walk.step(DT, autopilot(walk)));
      seconds += DT;
    }
    const count = (type: GameEvent['type']): number => seen.filter((e) => e.type === type).length;
    console.info(`seed ${seed}: ${Math.round(seconds)} s, ${walk.journal.size} dimensions, noticed ${count('hush-noticed')}, escaped ${count('hush-lost')}, caught ${count('caught')}`);
    expect(count('arrived')).toBe(SKETCHES.length);
    expect(count('hush-noticed')).toBeGreaterThan(1);
    expect(walk.bearing).toBeNull();
  });

  it('can find the way back to a dimension in the journal', () => {
    const target = dimensionAt({ light: 0.5, grass: 0, land: 0, trees: 0.25, animals: 0 });
    const walk = new Walk(5, SKETCHES, begun({ chapter: SKETCHES.length, journal: [target] }));
    walk.command({ type: 'set-out', dimension: target });
    const types: string[] = [];
    for (let i = 0; i < 60 * 240 && walk.dimension !== target; i++) types.push(...walk.step(DT, autopilot(walk)).map((e) => e.type));
    expect(walk.dimension).toBe(target);
    expect(types).toContain('returned');
    expect(walk.bearing).toBeNull();
  });

  it('starting the story again keeps the journal', () => {
    const walk = new Walk(5, SKETCHES, begun({ chapter: 3, journal: [7 as DimensionId, 9 as DimensionId] }));
    const known = walk.journal.size;
    walk.command({ type: 'begin-again' });
    expect(walk.chapter).toBe(0);
    expect(walk.scene).toEqual({ kind: 'page', page: { kind: 'intro' } });
    expect(walk.here).toEqual(HOME);
    expect(walk.journal.size).toBeGreaterThanOrEqual(known);
  });

  it('standing still while hunted costs an ember, and the last one sends you to your refuge', () => {
    const refuge = { ...HOME, light: 0.25 };
    const walk = new Walk(5, SKETCHES, begun({ chapter: 1, embers: 1, refuge }));
    const types: string[] = [];
    const go = (n: number, intent: Intent): void => {
      for (let i = 0; i < n; i++) types.push(...walk.step(DT, intent).map((e) => e.type));
    };
    for (let i = 0; i < 6000 && walk.hush.kind === 'elsewhere'; i++) go(1, { walk: 1, running: true, will: { trait: 'trees', pull: 1 } });
    go(1200, { walk: 0, running: false, will: null });
    expect(types).toContain('caught');
    expect(types).toContain('woke');
    expect(walk.embers).toBe(3);
    expect(walk.here).toEqual(refuge);
  });
});

describe('saving', () => {
  const saved: fc.Arbitrary<SavedWalk> = fc.record({
    version: fc.constant(1 as const),
    begun: fc.boolean(),
    chapter: fc.nat(5),
    embers: fc.nat(3),
    heading: vector,
    refuge: vector,
    journal: fc.uniqueArray(fc.integer({ min: 0, max: DIMENSION_COUNT - 1 }) as fc.Arbitrary<DimensionId>),
  });

  it('round-trips', () => {
    fc.assert(fc.property(saved, (s) => void expect(parseWalk(serialiseWalk(s))).toEqual({ ok: true, value: JSON.parse(JSON.stringify(s)) })));
  });

  it('refuses anything else without throwing', () => {
    fc.assert(fc.property(fc.oneof(fc.string(), fc.json()), (text) => void expect(parseWalk(text).ok).toBe(false)));
    expect(parseWalk('{"version":2}')).toEqual({ ok: false, error: 'from-a-newer-version' });
    expect(parseWalk(JSON.stringify({ ...begun(), heading: { ...HOME, light: 4 } }))).toEqual({ ok: false, error: 'malformed' });
  });
});

describe('the game loop', () => {
  it('keeps exact time, survives stalls and tells presenters everything', () => {
    let written = '';
    const heard: string[] = [];
    let frames = 0;
    const lens: Lens = { halfWidth: 16, depth: 34, onChange: () => undefined };
    const slot: SaveSlot = { read: () => null, write: (t) => void (written = t) };
    const presenter: Presenter = { notice: (e) => void heard.push(e.type), present: () => void frames++ };
    const walk = new Walk(1, SKETCHES);
    const game = new Game({ walk, lens, slot, presenters: [presenter], input: { read: () => ({ walk: 1, running: false, will: null }) } });
    game.frame(0);
    game.dispatch({ type: 'turn-page' });
    // An uneven display: the walk's clock must match the wall's.
    const before = walk.time;
    let wall = 0;
    for (const ms of [6.9, 16.7, 33.3, 8.3, 41]) game.frame((wall += ms));
    expect(walk.time - before).toBeCloseTo(wall / 1000, 9);
    game.frame(1_000_000);
    expect(walk.time - before).toBeCloseTo(wall / 1000 + 0.1, 9);
    expect(frames).toBe(7);
    expect(heard).toContain('page-turned');
    expect(parseWalk(written).ok).toBe(true);
  });
});

describe('architecture', () => {
  const filesIn = (dir: string): string[] => readdirSync(dir, { withFileTypes: true }).flatMap((e) => (e.isDirectory() ? filesIn(join(dir, e.name)) : [join(dir, e.name)]));
  const importsOf = (file: string): string[] => [...readFileSync(file, 'utf8').matchAll(/from '([^']+)'/g)].map((m) => m[1] ?? '');

  it('keeps the rules free of three.js, the browser and the adapters', () => {
    for (const file of filesIn('src/domain')) for (const i of importsOf(file)) expect(i, file).toMatch(/^\.\//);
    for (const file of filesIn('src/application')) for (const i of importsOf(file)) expect(i, file).toMatch(/^(\.\/|\.\.\/domain\/)/);
    for (const file of [...filesIn('src/domain'), ...filesIn('src/application')]) expect(readFileSync(file, 'utf8'), file).not.toMatch(/\b(window|document|localStorage)\s*[.[]|\brequestAnimationFrame\b/);
  });

  it('every sketch pins down something, and has a clue for each thing it pins down', () => {
    for (const s of SKETCHES) {
      const pinned = TRAITS.filter((t) => s.traits[t] !== undefined);
      expect(pinned.length).toBeGreaterThan(1);
      expect(TRAITS.filter((t) => s.clues[t] !== undefined)).toEqual(pinned);
    }
  });
});
