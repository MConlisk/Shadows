import { requires } from './errors';

/** How far the walker can see. Nearer things leave sight sooner than distant ones, which is why depth matters. */
export interface Horizon {
  readonly center: number;
  /** Half the visible width at the path (z = 0). */
  readonly halfWidth: number;
  /** Distance from the eye to the path. */
  readonly depth: number;
}

export const MAX_HALF_WIDTH = 32;

/** Half the visible width at depth z, where negative z is further away. */
export const reachAt = (h: Horizon, z: number): number => {
  requires(z < h.depth, 'cannot see behind the eye');
  return (h.halfWidth * (h.depth - z)) / h.depth;
};

export const inSight = (h: Horizon, x: number, z: number, margin: number): boolean =>
  Math.abs(x - h.center) <= reachAt(h, z) + margin;
