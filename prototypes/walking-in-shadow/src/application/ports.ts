import type { Command, GameEvent, Intent, WalkView } from './walk';

/** Driving side: whatever turns a device into intent. */
export interface InputSource {
  read(): Intent;
}

/** Driven side: anything that shows or sounds the game. Receives every event once, then the state each frame. */
export interface Presenter {
  notice(event: GameEvent, view: WalkView): void;
  present(view: WalkView, dt: number): void;
}

/** Reports how much of the world fits on screen. */
export interface Lens {
  readonly halfWidth: number;
  readonly depth: number;
  onChange(listener: () => void): void;
}

/** One saved game, wherever it is kept. Must never throw: a game that can't save is still a game. */
export interface SaveSlot {
  read(): string | null;
  write(text: string): void;
}

export type Dispatch = (command: Command) => void;
