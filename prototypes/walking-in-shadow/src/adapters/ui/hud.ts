import type { Dispatch, Presenter } from '../../application/ports';
import { RULES, type GameEvent, type Page, type WalkView } from '../../application/walk';
import { ANIMALS, GRASS, LAND, LIGHT, TREES } from '../../content/palette';
import { INTRO, SKETCHES } from '../../content/story';
import { TRAIT_COPY } from '../../content/traits';
import { DIMENSION_COUNT, decodeStops, dimensionName, type DimensionId } from '../../domain/dimension';
import { ContractViolation } from '../../domain/errors';
import { unmetTraits, wantedTraits } from '../../domain/quest';
import { TRAITS, distance, stopOf, type Pull, type TraitId } from '../../domain/traits';
import type { Controls } from '../input/controls';
import type { PostcardPainter } from './postcard';

const $ = <T extends HTMLElement>(id: string): T => {
  const found = document.getElementById(id);
  if (!found) throw new ContractViolation(`#${id} is missing from the page`);
  return found as T;
};
const make = <K extends keyof HTMLElementTagNameMap>(tag: K, text = '', className = ''): HTMLElementTagNameMap[K] => {
  const node = document.createElement(tag);
  node.textContent = text;
  if (className) node.className = className;
  return node;
};
const svg = (box: string, path: string): SVGSVGElement => {
  const node = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  node.setAttribute('viewBox', box);
  const p = document.createElementNS('http://www.w3.org/2000/svg', 'path');
  p.setAttribute('d', path);
  node.append(p);
  return node;
};

const TRACK: Readonly<Record<TraitId, readonly string[]>> = { light: LIGHT.mid, grass: GRASS.tip, land: LAND.ridge, trees: TREES.crown, animals: ANIMALS.coat };
const describe = (id: DimensionId): string => {
  const stops = decodeStops(id);
  const words = TRAITS.map((t) => TRAIT_COPY[t].phrases[stops[t]]);
  const text = words.join(', ');
  return text.charAt(0).toUpperCase() + text.slice(1);
};

interface Row {
  readonly root: HTMLElement;
  readonly stop: HTMLElement;
  readonly here: HTMLElement;
  readonly ahead: HTMLElement;
  readonly pulls: ReadonlyMap<Pull, HTMLElement>;
}

/** Everything printed on top of the picture. */
export class Hud implements Presenter {
  private readonly rows = new Map<TraitId, Row>();
  private readonly drawn = new Map<string, string>();
  private readonly learnt = { walk: false, want: false, wait: false, flights: 0 };
  private dispatch: Dispatch = () => undefined;
  private view: WalkView | null = null;

  constructor(
    private readonly controls: Controls,
    private readonly painter: PostcardPainter,
    sound: { readonly on: boolean; toggle(): boolean },
  ) {
    for (const t of TRAITS) this.rows.set(t, this.weave(t));
    for (let i = 0; i < RULES.embers; i++) $('embers').append(svg('0 0 16 22', 'M8 0c1 5 7 8 7 14a7 7 0 0 1-14 0c0-3 2-5 3-7 1 1 1 2 2 3 2-3 3-6 2-10z'));
    $('page-turn').addEventListener('click', () => this.dispatch({ type: 'turn-page' }));
    $('sketch-toggle').addEventListener('click', () => $('sketch').classList.toggle('open'));
    $('sketch-drop').addEventListener('click', () => this.dispatch({ type: 'forget-return' }));
    $('journal-open').addEventListener('click', () => this.openJournal());
    $('journal-close').addEventListener('click', () => this.closeJournal());
    $('begin-again').addEventListener('click', () => {
      this.closeJournal();
      this.dispatch({ type: 'begin-again' });
    });
    const label = (on: boolean): void => {
      $('sound').textContent = on ? 'Sound on' : 'Sound off';
      $('sound').setAttribute('aria-pressed', String(on));
    };
    label(sound.on);
    $('sound').addEventListener('click', (e) => {
      label(sound.toggle());
      (e.currentTarget as HTMLElement).blur();
    });
    addEventListener('keydown', (e) => {
      if (e.code === 'Escape') this.closeJournal();
      if (e.code !== 'KeyJ' || !$('page').hidden) return;
      if ($('journal').hidden) this.openJournal();
      else this.closeJournal();
    });
  }

  connect(dispatch: Dispatch): void {
    this.dispatch = dispatch;
  }

  notice(event: GameEvent, view: WalkView): void {
    if (event.type === 'crossed' || event.type === 'woke') {
      const name = $('place-name');
      name.classList.remove('fresh');
      void name.offsetWidth;
      name.classList.add('fresh');
    }
    if (event.type === 'hush-noticed') this.learnt.flights++;
    if (event.type === 'arrived') this.controls.latched = null;
    if (event.type === 'set-out') this.closeJournal();
    this.view = view;
  }

  present(view: WalkView): void {
    this.view = view;
    const page = view.scene.kind === 'page' ? view.scene.page : null;
    this.controls.enabled = !page && $('journal').hidden === true;
    this.showPage(page);
    this.once('place', String(view.dimension), () => {
      $('place-name').textContent = dimensionName(view.dimension);
      $('place-traits').textContent = describe(view.dimension);
    });
    this.once('embers', String(view.embers), () => {
      [...$('embers').children].forEach((e, i) => e.classList.toggle('out', i >= view.embers));
      $('embers').setAttribute('aria-label', `${view.embers} of ${RULES.embers} embers left`);
    });
    this.once('count', String(view.journal.size), () => ($('journal-count').textContent = String(view.journal.size)));
    this.showLoom(view);
    this.showBearing(view);
    this.showHint(view, page !== null);
  }

  /** Touches the DOM only when what it shows has changed. */
  private once(key: string, value: string, draw: () => void): void {
    if (this.drawn.get(key) === value) return;
    this.drawn.set(key, value);
    draw();
  }

  private weave(trait: TraitId): Row {
    const copy = TRAIT_COPY[trait];
    const root = make('div', '', 'row');
    const pulls = new Map<Pull, HTMLElement>();
    const puller = (pull: Pull): HTMLElement => {
      const b = make('button', '', 'pull');
      b.append(svg('0 0 16 16', pull < 0 ? 'M10 3 5 8l5 5' : 'm6 3 5 5-5 5'));
      b.dataset['key'] = pull < 0 ? 'Q' : 'E';
      b.setAttribute('aria-label', `${copy.label}: ${pull < 0 ? 'more like home' : 'stranger'}`);
      b.addEventListener('click', () => {
        this.controls.toggle(trait, pull);
        b.blur();
      });
      pulls.set(pull, b);
      return b;
    };
    const middle = make('button', '', 'middle');
    middle.addEventListener('click', () => {
      this.controls.chosen = trait;
      middle.blur();
    });
    const stop = make('span', '', 'stop');
    const track = make('span', '', 'track');
    track.style.background = `linear-gradient(90deg, ${TRACK[trait].join(', ')})`;
    const ahead = make('i', '', 'ahead');
    const here = make('i', '', 'here');
    track.append(ahead, here);
    middle.append(make('span', copy.label, 'name'), stop, track);
    root.append(puller(-1), middle, puller(1));
    $('loom').append(root);
    return { root, stop, here, ahead, pulls };
  }

  private showLoom(view: WalkView): void {
    const will = this.controls.will;
    this.once('device', this.controls.device, () => $('loom').classList.toggle('keys', this.controls.device === 'keys'));
    for (const [t, row] of this.rows) {
      const here = Math.round(view.here[t] * 200) / 2;
      const ahead = Math.round(view.heading[t] * 200) / 2;
      const pull = will?.trait === t ? will.pull : 0;
      this.once(`loom:${t}`, `${here}:${ahead}:${pull}:${this.controls.chosen === t}`, () => {
        row.here.style.left = `${here}%`;
        row.ahead.style.left = `${ahead}%`;
        row.stop.textContent = TRAIT_COPY[t].stops[stopOf(view.heading[t])];
        row.root.classList.toggle('chosen', this.controls.chosen === t);
        for (const [p, b] of row.pulls) b.classList.toggle('on', p === pull);
      });
    }
  }

  private showBearing(view: WalkView): void {
    const b = view.bearing;
    const key = !b ? 'none' : b.kind === 'sketch' ? b.sketch.id : `back:${b.dimension}`;
    this.once('bearing', key, () => {
      $('sketch').hidden = !b;
      if (!b) return;
      const canvas = $<HTMLCanvasElement>('sketch-picture');
      if (b.kind === 'sketch') this.painter.sketch(canvas, b.sketch);
      else this.painter.dimension(canvas, b.dimension);
      $('sketch-title').textContent = b.kind === 'sketch' ? b.sketch.title : `Back to ${dimensionName(b.dimension)}`;
      $('sketch-drop').hidden = b.kind === 'sketch';
      const wanted = wantedTraits(b);
      $('sketch-clues').replaceChildren(
        ...TRAITS.filter((t) => wanted[t] !== undefined).map((t) => {
          const phrase = TRAIT_COPY[t].phrases[wanted[t] ?? 0];
          const li = make('li', b.kind === 'sketch' ? (b.sketch.clues[t] ?? '') : phrase.charAt(0).toUpperCase() + phrase.slice(1));
          li.dataset['trait'] = t;
          li.append(svg('0 0 16 16', 'm2 9 4 4 8-10'));
          return li;
        }),
      );
      this.drawn.delete('met');
    });
    if (!b) return;
    this.once('found', String(view.landmark?.sighted ?? false), () => $('sketch').classList.toggle('found', view.landmark?.sighted ?? false));
    const unmet = unmetTraits(wantedTraits(b), view.heading);
    this.once('met', unmet.join(), () => {
      for (const li of $('sketch-clues').children) li.classList.toggle('met', !unmet.includes((li as HTMLElement).dataset['trait'] as TraitId));
    });
  }

  private showHint(view: WalkView, reading: boolean): void {
    const { learnt } = this;
    const touch = this.controls.device === 'touch';
    if (Math.abs(view.walker.x) > 7) learnt.walk = true;
    if (view.chapter > 0 || distance(view.heading, view.here) > 0.1) learnt.want = true;
    if (view.chapter > 0 || (learnt.want && distance(view.here, { light: 0, grass: 0, land: 0, trees: 0, animals: 0 }) > 0.1)) learnt.wait = true;
    const hunted = view.hush.kind === 'hunting';
    const matched = view.bearing?.kind === 'sketch' && unmetTraits(wantedTraits(view.bearing), view.heading).length === 0;

    let hint = '';
    if (reading || view.scene.kind === 'taken') hint = '';
    else if (hunted && learnt.flights <= 3) hint = touch ? 'The birds have gone quiet. Hold the edge of the screen to run, and change something.' : 'The birds have gone quiet. Hold <Shift> to run, and change something.';
    else if (!learnt.walk) hint = touch ? 'Press and hold the right side to walk.' : 'Hold <D> or <→> to walk.';
    else if (!learnt.want) hint = touch ? 'Tap an arrow beside a trait, then walk. The world only changes on the move.' : 'Hold <E> while you walk to make the light stranger, <Q> to bring it home. <W> and <S> pick a trait.';
    else if (!learnt.wait) hint = 'The ring is the world you’re making, out past the edge of sight. The dot is where you stand.';
    else if (matched && !view.landmark?.sighted) hint = 'This is the place she drew. Keep walking.';
    this.once('hint', `${hint}:${hunted}`, () => {
      const parts = hint.split(/<(.+?)>/).map((part, i) => (i % 2 === 1 ? make('kbd', part) : document.createTextNode(part)));
      $('hint').replaceChildren(...parts);
      $('hint').classList.toggle('danger', hunted);
    });
  }

  private showPage(page: Page | null): void {
    this.once('page', !page ? '' : page.kind === 'intro' ? 'intro' : page.sketch.id, () => {
      const cover = $('page');
      cover.hidden = !page;
      $('game').classList.toggle('reading', page !== null);
      if (!page) return;
      const intro = page.kind === 'intro';
      cover.classList.toggle('opening', intro);
      cover.firstElementChild?.classList.toggle('opening', intro);
      const canvas = $<HTMLCanvasElement>('page-picture');
      canvas.hidden = intro;
      if (!intro) this.painter.sketch(canvas, page.sketch);
      $('page-title').textContent = intro ? INTRO.title : page.sketch.title;
      $('page-lines').replaceChildren(...(intro ? INTRO.lines : page.sketch.found).map((line) => make('p', line)));
      $('page-note').textContent = intro ? INTRO.note : page.sketch.note;
      $('page-turn').textContent = intro ? 'Start walking' : page.sketch === SKETCHES.at(-1) ? 'Keep wandering' : 'Walk on';
      this.controls.release();
      $('page-turn').focus({ preventScroll: true });
    });
  }

  private openJournal(): void {
    const view = this.view;
    if (!view) return;
    this.controls.release();
    $('journal-summary').textContent = `${view.journal.size} of ${DIMENSION_COUNT.toLocaleString('en')} dimensions walked`;
    // Newest first, and only as many pictures as anyone will scroll through.
    const recent = [...view.journal.entries].reverse().slice(0, 60);
    $('journal-pages').replaceChildren(
      ...recent.map((id) => {
        const section = make('section');
        const canvas = make('canvas');
        canvas.width = 336;
        canvas.height = 216;
        this.painter.dimension(canvas, id);
        section.append(canvas, make('h3', dimensionName(id)), make('p', describe(id)));
        if (id === view.dimension) section.append(make('p', 'You are here.'));
        else {
          const go = make('button', 'Find the way back');
          go.addEventListener('click', () => this.dispatch({ type: 'set-out', dimension: id }));
          section.append(go);
        }
        return section;
      }),
    );
    $('journal').hidden = false;
    $('journal-close').focus({ preventScroll: true });
  }

  private closeJournal(): void {
    $('journal').hidden = true;
  }
}
