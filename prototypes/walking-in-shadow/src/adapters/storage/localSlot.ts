import type { SaveSlot } from '../../application/ports';

/** Browser storage, falling back to memory where it is blocked or full. Never throws. */
export class LocalSlot implements SaveSlot {
  private memory: string | null = null;
  constructor(private readonly key: string) {}

  read(): string | null {
    try {
      return localStorage.getItem(this.key) ?? this.memory;
    } catch {
      return this.memory;
    }
  }

  write(text: string): void {
    this.memory = text;
    try {
      localStorage.setItem(this.key, text);
    } catch {
      // Private browsing or a full disk: the walk simply won't outlive this tab.
    }
  }
}
