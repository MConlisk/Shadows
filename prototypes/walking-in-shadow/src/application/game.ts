import type { InputSource, Lens, Presenter, SaveSlot } from './ports';
import { serialiseWalk } from './savedWalk';
import type { Command, GameEvent, Walk } from './walk';

const LONGEST_STEP = 1 / 60;
/** After a stall the game slows down instead of leaping ahead. */
const LONGEST_FRAME = 0.1;

const WORTH_SAVING: ReadonlySet<GameEvent['type']> = new Set<GameEvent['type']>(['crossed', 'arrived', 'page-turned', 'woke', 'returned']);

export interface GameDependencies {
  readonly walk: Walk;
  readonly input: InputSource;
  readonly lens: Lens;
  readonly presenters: readonly Presenter[];
  readonly slot: SaveSlot;
}

/**
 * Runs the walk and keeps everything around it informed. Each frame is split into equal steps that add up to exactly
 * the time that passed, so motion is smooth on a display of any speed and no step is ever long enough to misbehave.
 */
export class Game {
  private last: number | null = null;

  constructor(private readonly deps: GameDependencies) {
    const refit = (): void => deps.walk.frame(deps.lens.halfWidth, deps.lens.depth);
    refit();
    deps.lens.onChange(refit);
  }

  readonly dispatch = (command: Command): void => {
    this.publish(this.deps.walk.command(command));
  };

  frame(nowMs: number): void {
    const { walk, input, presenters } = this.deps;
    const elapsed = this.last === null ? LONGEST_STEP : Math.min((nowMs - this.last) / 1000, LONGEST_FRAME);
    if (elapsed <= 0) return;
    this.last = nowMs;
    const intent = input.read();
    const steps = Math.ceil(elapsed / LONGEST_STEP - 1e-6);
    for (let i = 0; i < steps; i++) this.publish(walk.step(elapsed / steps, intent));
    for (const p of presenters) p.present(walk, elapsed);
  }

  save(): void {
    this.deps.slot.write(serialiseWalk(this.deps.walk.save()));
  }

  private publish(events: readonly GameEvent[]): void {
    for (const event of events) for (const p of this.deps.presenters) p.notice(event, this.deps.walk);
    if (events.some((e) => WORTH_SAVING.has(e.type))) this.save();
  }
}
