/** Every failure the game raises on purpose derives from this, so callers can tell ours from the platform's. */
export abstract class ShadowsError extends Error {
  abstract readonly code: string;
  constructor(message: string, options?: ErrorOptions) {
    super(message, options);
    this.name = new.target.name;
  }
}

/** A caller broke a precondition. Always a bug, never player-facing. */
export class ContractViolation extends ShadowsError {
  readonly code = 'contract-violation';
}

/** The device can't draw the game. Player-facing. */
export class RenderingUnavailable extends ShadowsError {
  readonly code = 'rendering-unavailable';
}

export type Result<T, E> = { readonly ok: true; readonly value: T } | { readonly ok: false; readonly error: E };
export const ok = <T>(value: T): Result<T, never> => ({ ok: true, value });
export const err = <E>(error: E): Result<never, E> => ({ ok: false, error });

export function requires(condition: boolean, message: string): asserts condition {
  if (!condition) throw new ContractViolation(message);
}
