import type { InputSource } from '../../application/ports';
import type { Intent } from '../../application/walk';
import { TRAITS, type Pull, type TraitId, type Will } from '../../domain/traits';

const LEFT = new Set(['KeyA', 'ArrowLeft']);
const RIGHT = new Set(['KeyD', 'ArrowRight']);
const RUN = new Set(['ShiftLeft', 'ShiftRight']);
const HOMEWARD = 'KeyQ';
const STRANGER = 'KeyE';
const UP = new Set(['KeyW', 'ArrowUp']);
const DOWN = new Set(['KeyS', 'ArrowDown']);
/** Pressing this close to the side of the screen, as a share of its width, means run. */
const RUNNING_EDGE = 0.17;

/** Keyboard, mouse and touch, folded into one intent. */
export class Controls implements InputSource {
  chosen: TraitId = 'light';
  /** Set by tapping an arrow; stays on until tapped again, so one thumb is free to walk. */
  latched: Will | null = null;
  /** Which hints make sense: what the player last touched. */
  device: 'keys' | 'touch' = matchMedia('(pointer: coarse)').matches ? 'touch' : 'keys';
  /** Off while a page or the journal is open. */
  enabled = true;
  private readonly held = new Set<string>();
  private press: { readonly id: number; share: number } | null = null;

  constructor(surface: HTMLElement, onGesture: () => void) {
    addEventListener('keydown', (e) => {
      onGesture();
      this.device = 'keys';
      if (!this.enabled || e.metaKey || e.ctrlKey || e.altKey) return;
      if (e.code.startsWith('Arrow')) e.preventDefault();
      this.held.add(e.code);
      if (UP.has(e.code)) this.choose(-1);
      if (DOWN.has(e.code)) this.choose(1);
      if (/^Digit[1-5]$/.test(e.code)) this.chosen = TRAITS[Number(e.code.slice(5)) - 1] ?? this.chosen;
      if (e.code === HOMEWARD || e.code === STRANGER) this.latched = null;
    });
    addEventListener('keyup', (e) => this.held.delete(e.code));
    addEventListener('blur', () => this.release());
    addEventListener('pointerdown', onGesture);

    const share = (e: PointerEvent): number => {
      const box = surface.getBoundingClientRect();
      return (e.clientX - box.left) / box.width;
    };
    surface.addEventListener('pointerdown', (e) => {
      if (e.pointerType !== 'mouse') this.device = 'touch';
      this.press = { id: e.pointerId, share: share(e) };
      surface.setPointerCapture(e.pointerId);
    });
    surface.addEventListener('pointermove', (e) => {
      if (this.press?.id === e.pointerId) this.press.share = share(e);
    });
    for (const end of ['pointerup', 'pointercancel', 'lostpointercapture'] as const)
      surface.addEventListener(end, (e) => {
        if (this.press?.id === e.pointerId) this.press = null;
      });
    surface.addEventListener('contextmenu', (e) => e.preventDefault());
  }

  read(): Intent {
    if (!this.enabled) return { walk: 0, running: false, will: null };
    const any = (keys: ReadonlySet<string>): boolean => [...keys].some((k) => this.held.has(k));
    const byKeys = Number(any(RIGHT)) - Number(any(LEFT));
    const byPress = this.press ? (this.press.share >= 0.5 ? 1 : -1) : 0;
    const atEdge = this.press !== null && Math.min(this.press.share, 1 - this.press.share) < RUNNING_EDGE;
    return {
      walk: (byKeys || byPress) as Intent['walk'],
      running: any(RUN) || (byKeys === 0 && atEdge),
      will: this.will,
    };
  }

  get will(): Will | null {
    const pull = Number(this.held.has(STRANGER)) - Number(this.held.has(HOMEWARD));
    return pull !== 0 ? { trait: this.chosen, pull: pull as Pull } : this.latched;
  }

  toggle(trait: TraitId, pull: Pull): void {
    this.chosen = trait;
    this.latched = this.latched?.trait === trait && this.latched.pull === pull ? null : { trait, pull };
  }

  release(): void {
    this.held.clear();
    this.press = null;
  }

  private choose(step: number): void {
    this.chosen = TRAITS[(TRAITS.indexOf(this.chosen) + step + TRAITS.length) % TRAITS.length] ?? this.chosen;
  }
}
