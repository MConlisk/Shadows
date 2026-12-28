import { clamp01 } from './num';
import { approachVector, distance, type TraitVector } from './traits';

/**
 * The Hush hunts walkers. It is faster than anyone can run, but only in a world it has learned.
 * Change the world enough and it loses its footing; stay the same and it catches up.
 */
export type Hush =
  | { readonly kind: 'elsewhere'; readonly wake: number; readonly rest: number }
  | {
      readonly kind: 'hunting';
      readonly x: number;
      readonly speed: number;
      readonly attuned: TraitVector;
      /** 1 when the world is exactly what it learned, 0 when it can no longer hold on. */
      readonly grip: number;
      readonly slipping: number;
      readonly age: number;
    };

export interface HushRules {
  /** Trait distance a walker can cover before the Hush notices. */
  readonly patience: number;
  /** Seconds of peace after it loses you. */
  readonly rest: number;
  readonly runningIsLouder: number;
  readonly wakeFade: number;
  /** Trait distance at which its grip reaches zero. */
  readonly hold: number;
  /** How quickly it learns a new world, in trait distance per second. */
  readonly learning: number;
  readonly slowest: number;
  readonly fastest: number;
  /** Seconds without grip before it lets go. */
  readonly letGo: number;
  readonly touch: number;
}

export const HUSH_RULES: HushRules = {
  patience: 0.6,
  rest: 18,
  runningIsLouder: 1.5,
  wakeFade: 0.008,
  hold: 0.3,
  learning: 0.012,
  slowest: 1.6,
  fastest: 9.6,
  letGo: 1.6,
  touch: 1.1,
};

export const HUSH_ELSEWHERE: Hush = { kind: 'elsewhere', wake: 0, rest: 0 };

export interface HushContext {
  readonly dt: number;
  readonly awake: boolean;
  /** Trait distance the walker shifted this step. */
  readonly shifted: number;
  readonly running: boolean;
  readonly here: TraitVector;
  readonly walkerX: number;
  /** Where it would come in: out of sight, behind the walker. */
  readonly entryX: number;
}

export type HushOutcome = 'none' | 'noticed' | 'lost-you' | 'caught-you';

export const stepHush = (hush: Hush, c: HushContext, rules: HushRules = HUSH_RULES): { readonly hush: Hush; readonly outcome: HushOutcome } => {
  if (hush.kind === 'elsewhere') {
    if (!c.awake) return { hush: hush.wake === 0 ? hush : HUSH_ELSEWHERE, outcome: 'none' };
    const rest = Math.max(0, hush.rest - c.dt);
    const wake = rest > 0 ? 0 : Math.max(0, hush.wake + c.shifted * (c.running ? rules.runningIsLouder : 1) - rules.wakeFade * c.dt);
    if (wake < rules.patience) return { hush: { kind: 'elsewhere', wake, rest }, outcome: 'none' };
    return {
      hush: { kind: 'hunting', x: c.entryX, speed: 0, attuned: c.here, grip: 1, slipping: 0, age: 0 },
      outcome: 'noticed',
    };
  }

  const attuned = approachVector(hush.attuned, c.here, rules.learning * c.dt);
  const grip = 1 - clamp01(distance(attuned, c.here) / rules.hold);
  const slipping = grip < 0.12 ? hush.slipping + c.dt : 0;
  if (slipping >= rules.letGo) return { hush: { kind: 'elsewhere', wake: 0, rest: rules.rest }, outcome: 'lost-you' };

  const goal = rules.slowest + (rules.fastest - rules.slowest) * grip;
  const speed = hush.speed + (goal - hush.speed) * Math.min(1, 1.8 * c.dt);
  const gap = c.walkerX - hush.x;
  if (Math.abs(gap) <= rules.touch) return { hush: { kind: 'elsewhere', wake: 0, rest: rules.rest }, outcome: 'caught-you' };
  const x = hush.x + Math.sign(gap) * Math.min(speed * c.dt, Math.abs(gap));
  return { hush: { kind: 'hunting', x, speed, attuned, grip, slipping, age: hush.age + c.dt }, outcome: 'none' };
};
