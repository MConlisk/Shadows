import { SPECIES, type Species } from '../../domain/fauna';
import { LANDMARKS, type LandmarkKind } from '../../domain/quest';
import { createRandom } from '../../domain/random';
import { ContractViolation } from '../../domain/errors';
import { ANIMAL_POSES, FRAMES } from './animals';
import type { Pen } from './ink';
import { LANDMARK_BUILDERS } from './landmarks';
import { TREE_PAINTERS, paintBoulder, paintBush } from './trees';

/** How far each kind of tree is scaled down to fit its cell. */
const CROWN_FIT = [0.76, 0.96, 0.9, 0.94, 1] as const;

export interface Cell {
  readonly x: number;
  readonly y: number;
  readonly size: number;
}

/** Everything drawable, painted once at start-up into a single sheet. */
export class Atlas {
  static readonly width = 4096;
  static readonly height = 2560;
  readonly canvas: HTMLCanvasElement;
  private readonly cells = new Map<string, Cell>();

  constructor() {
    this.canvas = document.createElement('canvas');
    this.canvas.width = Atlas.width;
    this.canvas.height = Atlas.height;
    const pen = this.canvas.getContext('2d');
    if (!pen) throw new ContractViolation('2D canvas is unavailable');

    let slot = 0;
    const big = (key: string, paint: (pen: Pen) => void): void => {
      this.place(pen, key, { x: (slot % 8) * 512, y: Math.floor(slot / 8) * 512, size: 512 }, paint);
      slot++;
    };
    TREE_PAINTERS.forEach((paint, species) => {
      for (let v = 0; v < 3; v++) big(`tree:${species}:${v}`, (p) => {
          // Crowns are painted freely, then drawn in a little so no leaf touches the edge of the cell.
          const fit = CROWN_FIT[species] ?? 1;
          p.translate(256 * (1 - fit), 508 * (1 - fit));
          p.scale(fit, fit);
          paint(p, createRandom(100 + species * 10 + v), v);
        });
    });
    big('boulder', (p) => paintBoulder(p, createRandom(5), 0));
    big('bush', (p) => paintBush(p, createRandom(9), 0));
    LANDMARKS.forEach((kind, i) => big(`landmark:${kind}`, (p) => LANDMARK_BUILDERS[kind](p, createRandom(40 + i))));

    let small = 0;
    for (const species of SPECIES)
      for (let f = 0; f < FRAMES; f++) {
        this.place(pen, `animal:${species}:${f}`, { x: (small % 16) * 256, y: 1536 + Math.floor(small / 16) * 256, size: 256 }, (p) => ANIMAL_POSES[species](p, f));
        small++;
      }
  }

  tree(species: number, variant: number): Cell {
    return this.cell(`tree:${species}:${variant}`);
  }
  animal(species: Species, frame: number): Cell {
    return this.cell(`animal:${species}:${frame}`);
  }
  landmark(kind: LandmarkKind): Cell {
    return this.cell(`landmark:${kind}`);
  }
  get boulder(): Cell {
    return this.cell('boulder');
  }
  get bush(): Cell {
    return this.cell('bush');
  }

  private cell(key: string): Cell {
    const found = this.cells.get(key);
    if (!found) throw new ContractViolation(`nothing painted for ${key}`);
    return found;
  }

  private place(pen: Pen, key: string, cell: Cell, paint: (pen: Pen) => void): void {
    pen.save();
    pen.beginPath();
    pen.rect(cell.x + 2, cell.y + 2, cell.size - 4, cell.size - 4);
    pen.clip();
    pen.translate(cell.x, cell.y);
    pen.lineCap = 'round';
    pen.lineJoin = 'round';
    paint(pen);
    pen.restore();
    this.cells.set(key, cell);
  }
}
