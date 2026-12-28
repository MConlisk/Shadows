import type { InputSource, Lens, Presenter, SaveSlot } from './ports';
import { serialiseWalk } from './savedWalk';
import type { Command, GameEvent, Walk } from './walk';

const STEP = 1 / 60;
/** After a stall the game slows down instead of leaping ahead. */
const MAX_STEPS = 6;

const WORTH_SAVING: ReadonlySet<GameEvent['type']> = new Set<GameEvent['type']>(['crossed', 'arrived', 'page-turned', 'woke', 'returned']);

export interface GameDependencies {
  readonly walk: Walk;
  readonly input: InputSource;
  readonly lens: Lens;
  readonly presenters: readonly Presenter[];
  readonly slot: SaveSlot;
}

/** Runs the walk at a fixed rate, whatever the display does, and keeps everything around it informed. */
export class Game {
  private owed = 0;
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
    const elapsed = this.last === null ? STEP : Math.min((nowMs - this.last) / 1000, STEP * MAX_STEPS);
    this.last = nowMs;
    this.owed += elapsed;
    const intent = input.read();
    while (this.owed >= STEP) {
      this.owed -= STEP;
      this.publish(walk.step(STEP, intent));
    }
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
