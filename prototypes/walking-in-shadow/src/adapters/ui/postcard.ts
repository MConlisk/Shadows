import { ANIMALS, GRASS, LAND, LIGHT, TREES, css, mixRgb, rgb, type Rgb } from '../../content/palette';
import { decodeStops, type DimensionId } from '../../domain/dimension';
import { SPECIES } from '../../domain/fauna';
import type { LandmarkKind, Sketch } from '../../domain/quest';
import { createRandom, noise1 } from '../../domain/random';
import type { StopIndex, TraitId } from '../../domain/traits';
import type { Atlas, Cell } from '../atlas/atlas';
import { LANDMARK_LOOKS } from '../atlas/landmarks';

type Pins = Readonly<Partial<Record<TraitId, StopIndex>>>;
interface Look {
  readonly crown: Rgb;
  readonly trunk: Rgb;
  readonly ember: Rgb;
}
const NONE: Rgb = [0, 0, 0];
const pick = (five: readonly string[], i: StopIndex): Rgb => rgb(five[i] ?? '#000000');

const RIDGES: readonly ((x: number) => number)[] = [
  (x) => 0.1 + 0.05 * noise1(3, x * 2),
  (x) => 0.2 + 0.12 * noise1(4, x * 2.6),
  (x) => (noise1(5, x * 3.2) > 0.02 ? 0.36 : 0.12) + 0.01 * noise1(6, x * 30),
  (x) => 0.12 + 0.5 * (1 - Math.abs(noise1(17, x * 3.1))) ** 2 + 0.05 * noise1(8, x * 14),
  (x) => 0.12 + 0.3 * (Math.floor((noise1(9, x * 5) + 1) * 2.5) / 5),
];

/** Paints a shadow as a picture in the sketchbook. Traits nobody wrote down are left as bare paper and pencil. */
export class PostcardPainter {
  constructor(private readonly atlas: Atlas) {}

  sketch(canvas: HTMLCanvasElement, s: Sketch): void {
    this.paint(canvas, s.traits, s.landmark);
  }

  dimension(canvas: HTMLCanvasElement, id: DimensionId): void {
    this.paint(canvas, decodeStops(id), null, id);
  }

  private paint(canvas: HTMLCanvasElement, pins: Pins, landmark: LandmarkKind | null, seed = 1): void {
    const pen = canvas.getContext('2d');
    if (!pen) return;
    const { width: W, height: H } = canvas;
    const random = createRandom(seed + 31);
    const light = pins.light;
    const tint: Rgb = light === undefined ? [1, 1, 1] : pick(LIGHT.tint, light);
    const shade: Rgb = light === undefined ? [0.5, 0.5, 0.54] : pick(LIGHT.shade, light);
    const lit = (c: Rgb, k: number): Rgb => {
      const l = mixRgb(shade, tint, k);
      return [c[0] * l[0], c[1] * l[1], c[2] * l[2]];
    };
    const floor = H * 0.76;

    pen.clearRect(0, 0, W, H);
    const sky = pen.createLinearGradient(0, 0, 0, floor);
    const skyAt = (five: readonly string[], plain: string): string => (light === undefined ? plain : css(pick(five, light)));
    sky.addColorStop(0, skyAt(LIGHT.top, '#dcdfe2'));
    sky.addColorStop(0.55, skyAt(LIGHT.mid, '#eceded'));
    sky.addColorStop(1, skyAt(LIGHT.low, '#f6f5f1'));
    pen.fillStyle = sky;
    pen.fillRect(0, 0, W, H);

    if (light !== undefined) {
      const night = light >= 3;
      pen.fillStyle = css(pick(LIGHT.sun, light));
      if (light === 4) for (let i = 0; i < 60; i++) pen.fillRect(random() * W, random() * floor * 0.8, W / 230, W / 230);
      pen.beginPath();
      pen.arc(night ? W * 0.2 : W * 0.76, H * ([0.18, 0.3, 0.52, 0.4, 0.22][light] ?? 0.3), W * 0.045, 0, Math.PI * 2);
      pen.fill();
    }

    const land = pins.land;
    const haze: Rgb = light === undefined ? [0.93, 0.93, 0.92] : pick(LIGHT.low, light);
    for (const [k, far] of [[1, 0.62], [0.62, 0.32]] as const) {
      const ridge = RIDGES[land ?? 0] ?? (() => 0.1);
      pen.beginPath();
      pen.moveTo(0, H);
      for (let i = 0; i <= 160; i++) pen.lineTo((i / 160) * W, floor - ridge(i / 160 + k * 3.7 + (seed % 97) * 0.31) * H * k);
      pen.lineTo(W, H);
      const stone = land === undefined ? ([0.8, 0.8, 0.8] as Rgb) : lit(land < 2 && pins.grass !== undefined ? mixRgb(pick(LAND.ridge, land), pick(GRASS.tip, pins.grass), 0.4) : pick(LAND.ridge, land), 0.7);
      pen.fillStyle = css(mixRgb(stone, haze, far));
      pen.fill();
    }

    const ground = pen.createLinearGradient(0, floor, 0, H);
    const grass = pins.grass;
    ground.addColorStop(0, grass === undefined ? '#dcdcd8' : css(lit(mixRgb(pick(GRASS.root, grass), pick(GRASS.tip, grass), 0.8), 0.85)));
    ground.addColorStop(1, grass === undefined ? '#c4c5c4' : css(lit(pick(GRASS.root, grass), 0.6)));
    pen.fillStyle = ground;
    pen.beginPath();
    pen.moveTo(0, H);
    for (let i = 0; i <= 40; i++) pen.lineTo((i / 40) * W, floor + noise1(12, i * 0.13) * H * 0.018);
    pen.lineTo(W, H);
    pen.fill();
    pen.lineWidth = W / 300;
    for (let i = 0; i < 240; i++) {
      const y = floor + H * 0.02 + random() ** 0.8 * (H - floor);
      const x = random() * W;
      const tall = H * (0.02 + 0.05 * ((y - floor) / (H - floor)));
      pen.strokeStyle = grass === undefined ? '#b4b5b6' : css(lit(mixRgb(pick(GRASS.root, grass), pick(GRASS.tip, grass), 0.35 + random() * 0.65), 0.9));
      pen.beginPath();
      pen.moveTo(x, y);
      pen.lineTo(x + (random() - 0.4) * tall * 0.6, y - tall);
      pen.stroke();
    }

    const stand = (cell: Cell, look: Look, x: number, y: number, size: number, mirrored = false): void => {
      const px = Math.max(8, Math.round(size * H));
      const picture = this.recolour(cell, look, tint, shade, px);
      pen.save();
      pen.translate(x * W, y * H);
      if (mirrored) pen.scale(-1, 1);
      pen.drawImage(picture, -px / 2, -px);
      pen.restore();
    };
    const trees = pins.trees;
    if (trees !== undefined) {
      const crown = trees === 0 && grass !== undefined ? mixRgb(pick(TREES.crown, trees), pick(GRASS.tip, grass), 0.3) : pick(TREES.crown, trees);
      const look: Look = { crown, trunk: pick(TREES.trunk, trees), ember: pick(TREES.glow, trees) };
      stand(this.atlas.tree(trees, 1), look, 0.44, 0.79, 0.4);
      stand(this.atlas.tree(trees, 2), look, 0.93, 0.81, 0.5, true);
      stand(this.atlas.tree(trees, 0), look, 0.12, 0.86, 0.7);
    }
    if (landmark) {
      const l = LANDMARK_LOOKS[landmark];
      stand(this.atlas.landmark(landmark), { crown: rgb(l.stone), trunk: rgb(l.timber), ember: [1, 0.8, 0.45] }, 0.66, 0.9, 0.34 + l.size * 0.026);
    }
    const animals = pins.animals;
    if (animals !== undefined) {
      const species = SPECIES[animals];
      const look: Look = { crown: pick(ANIMALS.coat, animals), trunk: pick(ANIMALS.mark, animals), ember: pick(ANIMALS.glow, animals) };
      const spots: readonly (readonly [number, number, number])[] =
        species === 'crane' ? [[0.32, 0.36, 0.17], [0.44, 0.27, 0.14], [0.2, 0.25, 0.12]]
        : species === 'whale' ? [[0.5, 0.5, 0.42]]
        : species === 'moth' ? [[0.32, 0.62, 0.07], [0.4, 0.74, 0.09], [0.5, 0.6, 0.06], [0.25, 0.76, 0.06], [0.56, 0.8, 0.08], [0.82, 0.62, 0.07]]
        : species === 'hare' ? [[0.34, 0.96, 0.15], [0.45, 0.93, 0.12]]
        : [[0.36, 0.95, 0.26], [landmark ? 0.25 : 0.62, 0.91, 0.21]];
      spots.forEach(([x, y, size], i) => {
        if (species) stand(this.atlas.animal(species, species === 'crane' ? (i * 2) % 6 : 0), look, x, y, size, i % 2 === 1 && species !== 'crane');
      });
    }

    // A torn, hand-cut edge.
    pen.globalCompositeOperation = 'destination-out';
    for (const side of [0, 1, 2, 3]) {
      const long = side % 2 === 0 ? W : H;
      pen.beginPath();
      for (let i = 0; i <= 48; i++) {
        const at = (i / 48) * long;
        const bite = W * (0.006 + 0.007 * (noise1(side + 60, i * 0.8) + 1) * 0.5);
        const [x, y] = side === 0 ? [at, bite] : side === 1 ? [W - bite, at] : side === 2 ? [W - at, H - bite] : [bite, H - at];
        if (i === 0) pen.moveTo(x, y);
        else pen.lineTo(x, y);
      }
      const corner: readonly (readonly [number, number])[] = [[W, -9], [W + 9, H], [0, H + 9], [-9, 0]];
      const start: readonly (readonly [number, number])[] = [[0, -9], [W + 9, 0], [W, H + 9], [-9, H]];
      pen.lineTo(...(corner[side] ?? [0, 0]));
      pen.lineTo(...(start[side] ?? [0, 0]));
      pen.fill();
    }
    pen.globalCompositeOperation = 'source-over';
  }

  /** The sprite shader, once, on the CPU. */
  private recolour(cell: Cell, look: Look, tint: Rgb, shade: Rgb, px: number): HTMLCanvasElement {
    const out = document.createElement('canvas');
    out.width = out.height = px;
    const pen = out.getContext('2d', { willReadFrequently: true });
    if (!pen) return out;
    pen.imageSmoothingQuality = 'high';
    pen.drawImage(this.atlas.canvas, cell.x, cell.y, cell.size, cell.size, 0, 0, px, px);
    const image = pen.getImageData(0, 0, px, px);
    const d = image.data;
    for (let i = 0; i < d.length; i += 4) {
      if (d[i + 3] === 0) continue;
      const r = (d[i] ?? 0) / 255;
      const g = (d[i + 1] ?? 0) / 255;
      const b = (d[i + 2] ?? 0) / 255;
      const own = 0.52 + 0.62 * r;
      const base = mixRgb(look.trunk, look.crown, g);
      const air = mixRgb(shade, tint, r);
      for (const c of [0, 1, 2] as const) d[i + c] = 255 * Math.min(1, (base[c] ?? 0) * own * (air[c] ?? 0) + (look.ember[c] ?? NONE[c]) * b * 0.75);
    }
    pen.putImageData(image, 0, 0);
    return out;
  }
}
