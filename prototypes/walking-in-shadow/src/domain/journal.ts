import type { DimensionId } from './dimension';

/** The dimensions a walker has set foot in, oldest first. Immutable. */
export class Journal {
  private constructor(
    private readonly order: readonly DimensionId[],
    private readonly known: ReadonlySet<DimensionId>,
  ) {}

  static readonly blank = new Journal([], new Set());

  static of(entries: Iterable<DimensionId>): Journal {
    const known = new Set(entries);
    return new Journal([...known], known);
  }

  get entries(): readonly DimensionId[] {
    return this.order;
  }
  get size(): number {
    return this.order.length;
  }
  has(id: DimensionId): boolean {
    return this.known.has(id);
  }
  with(id: DimensionId): Journal {
    return this.known.has(id) ? this : new Journal([...this.order, id], new Set([...this.known, id]));
  }
}
