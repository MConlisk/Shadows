import type { Intent, WalkView } from '../src/application/walk';
import { unmetTraits, wantedTraits } from '../src/domain/quest';
import { stopOf, valueOf, type Will } from '../src/domain/traits';

/** Plays the way a sensible person would: fix one mismatched trait at a time, and run when hunted. */
export const autopilot = (view: WalkView): Intent => {
  if (view.scene.kind !== 'walking') return { walk: 0, running: false, will: null };
  const hunted = view.hush.kind === 'hunting';
  let will: Will | null = null;
  if (view.bearing) {
    const wanted = wantedTraits(view.bearing);
    const off = unmetTraits(wanted, view.heading)[0];
    if (off !== undefined) will = { trait: off, pull: valueOf(wanted[off] ?? 0) > view.heading[off] ? 1 : -1 };
    else if (view.bearing.kind === 'sketch' && hunted) {
      // Free traits are the ones to throw at the Hush.
      const free = (['animals', 'trees', 'land', 'grass'] as const).find((t) => wanted[t] === undefined);
      if (free) will = { trait: free, pull: stopOf(view.heading[free]) < 2 ? 1 : -1 };
    }
  }
  const goal = view.bearing?.kind === 'sketch' && view.landmark?.kind === view.bearing.sketch.landmark ? view.landmark : null;
  const walk = goal && goal.x < view.walker.x ? -1 : 1;
  return { walk, running: hunted, will };
};
