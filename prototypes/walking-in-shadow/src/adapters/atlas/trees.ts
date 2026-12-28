import type { RandomSource } from '../../domain/random';
import { clump, ink, limb, oval, poly, type Pen } from './ink';

/** Every tree is drawn in a 512 square, rooted at the middle of its bottom edge. */
type Painter = (pen: Pen, random: RandomSource, variant: number) => void;
const FLOOR = 508;

interface Growth {
  readonly depth: number;
  readonly spread: number;
  readonly shrink: number;
  readonly lift: number;
}

const grow = (pen: Pen, random: RandomSource, x: number, y: number, angle: number, length: number, width: number, g: Growth, tips: [number, number][]): void => {
  const bend = angle + (random() - 0.5) * 0.24;
  const x2 = x + Math.cos(bend) * length;
  const y2 = y + Math.sin(bend) * length;
  const lit = 0.3 + 0.4 * Math.max(0, Math.cos(bend));
  limb(pen, x, y, width / 2, x2, y2, (width * g.shrink) / 2, ink(lit, 0));
  limb(pen, x + width * 0.2, y, width * 0.14, x2 + width * 0.12, y2, width * 0.09, ink(lit + 0.28, 0));
  if (g.depth <= 0) {
    tips.push([x2, y2]);
    return;
  }
  if (g.depth <= 2) tips.push([x2, y2]);
  const forks = random() > 0.7 ? 3 : 2;
  for (let i = 0; i < forks; i++) {
    const side = forks === 2 ? (i === 0 ? -1 : 1) : i - 1;
    const out = bend + side * g.spread * (0.7 + random() * 0.6);
    const up = out + Math.sin(-Math.PI / 2 - out) * g.lift;
    grow(pen, random, x2, y2, up, length * (0.68 + random() * 0.16), width * g.shrink, { ...g, depth: g.depth - 1 }, tips);
  }
};

const oak: Painter = (pen, random, variant) => {
  const tips: [number, number][] = [];
  const lean = [0, -0.1, 0.12][variant] ?? 0;
  for (const s of [-1, 0, 1]) limb(pen, 256 + s * 22, FLOOR, 9, 256 + s * 6, FLOOR - 56, 11, ink(0.34 + s * 0.12, 0));
  grow(pen, random, 256, FLOOR - 6, -Math.PI / 2 + lean, [132, 118, 146][variant] ?? 130, 42, { depth: 3, spread: 0.62, shrink: 0.66, lift: 0.12 }, tips);
  const crown = tips.sort((a, b) => a[1] - b[1]);
  for (const [x, y] of crown) clump(pen, random, x, y + 14, 58, 44, { count: 46, size: [9, 17], crown: 1, lit: [0.12, 0.42] });
  for (const [x, y] of crown) {
    const high = 1 - y / 420;
    clump(pen, random, x + 6, y - 6, 50, 36, { count: 64, size: [6, 12], crown: 1, lit: [0.26 + high * 0.1, 0.72 + high * 0.28] });
  }
};

const pine: Painter = (pen, random, variant) => {
  const top = [26, 66, 12][variant] ?? 26;
  const wide = [128, 146, 104][variant] ?? 128;
  limb(pen, 256, FLOOR, 17, 256, top + 20, 3, ink(0.34, 0));
  limb(pen, 262, FLOOR, 5, 258, top + 60, 2, ink(0.6, 0));
  const tiers = 15;
  for (let i = tiers; i >= 0; i--) {
    const f = i / tiers;
    const y = top + 18 + f * (FLOOR - 82 - top);
    const half = (10 + wide * f ** 0.86) * (0.88 + random() * 0.24);
    for (let k = 0; k < 40; k++) {
      const s = random() * 2 - 1;
      const droop = Math.abs(s) ** 1.4 * (18 + 26 * f);
      const x = 256 + s * half;
      const lit = 0.3 + 0.32 * s + 0.24 * (1 - f) + random() * 0.22 - 0.2 * Math.abs(s) * f;
      const length = 10 + 16 * f + random() * 8;
      oval(pen, x, y + droop - random() * 9, length, 4 + random() * 3.5, Math.sign(s) * (0.35 + 0.35 * Math.abs(s)), ink(Math.max(0.1, lit), 1));
    }
  }
  limb(pen, 256, top + 30, 5, 256, top - 8, 1, ink(0.72, 1));
};

const bare: Painter = (pen, random, variant) => {
  const tips: [number, number][] = [];
  const lean = [0.08, -0.14, 0.02][variant] ?? 0;
  for (const s of [-1, 1]) limb(pen, 256 + s * 20, FLOOR, 7, 256 + s * 5, FLOOR - 50, 9, ink(0.32 + s * 0.12, 0));
  grow(pen, random, 256, FLOOR - 4, -Math.PI / 2 + lean, [118, 128, 108][variant] ?? 118, 30, { depth: 6, spread: 0.46, shrink: 0.68, lift: 0.16 }, tips);
  // The last few leaves, still holding on.
  for (const [x, y] of tips) if (random() < 0.34) oval(pen, x + random() * 8 - 4, y + random() * 8, 5 + random() * 3, 3, random() * 3, ink(0.55 + random() * 0.45, 1));
};

const cap = (pen: Pen, random: RandomSource, x: number, y: number, rx: number, ry: number, tilt: number): void => {
  pen.save();
  pen.translate(x, y);
  pen.rotate(tilt);
  // Gills in shadow under the brim.
  oval(pen, 0, 0, rx * 0.95, ry * 0.25, 0, ink(0.3, 0, 0.1));
  for (let i = -11; i <= 11; i++) limb(pen, i * 1.6, -2, 1, (i / 11.5) * rx * 0.92, ry * 0.2 * Math.sqrt(1 - (i / 12) ** 2), 1, ink(0.62, 0, 0.32));
  const shade = pen.createLinearGradient(-rx, 0, rx, -ry * 0.6);
  shade.addColorStop(0, ink(0.24, 1));
  shade.addColorStop(0.55, ink(0.62, 1));
  shade.addColorStop(1, ink(0.98, 1));
  pen.beginPath();
  pen.moveTo(-rx, 0);
  pen.bezierCurveTo(-rx * 1.02, -ry * 0.75, -rx * 0.5, -ry * 1.12, 0, -ry * 1.1);
  pen.bezierCurveTo(rx * 0.5, -ry * 1.12, rx * 1.02, -ry * 0.75, rx, 0);
  pen.quadraticCurveTo(0, ry * 0.2, -rx, 0);
  pen.fillStyle = shade;
  pen.fill();
  for (let i = 0; i < 13; i++) {
    const a = -Math.PI * (0.1 + 0.8 * random());
    const r = 0.35 + 0.52 * random();
    const size = rx * (0.035 + 0.07 * random());
    oval(pen, Math.cos(a) * rx * r, Math.sin(a) * ry * r - ry * 0.12, size, size * 0.72, 0, ink(1, 0, 0.55 + random() * 0.35));
  }
  pen.restore();
};

const fungal: Painter = (pen, random, variant) => {
  const plan = [
    [[340, 356, 66, 44, 0.1, 13], [170, 300, 78, 52, -0.12, 15], [262, 150, 158, 112, 0.03, 27]],
    [[158, 372, 58, 40, -0.16, 12], [288, 128, 132, 118, 0.08, 24], [372, 304, 74, 50, 0.16, 13]],
    [[262, 226, 176, 100, -0.04, 30], [392, 398, 52, 34, 0.1, 10], [140, 404, 60, 38, -0.1, 11]],
  ][variant] ?? [];
  for (const [x = 256, y = 200, rx = 100, ry = 70, tilt = 0, stalk = 20] of plan) {
    const foot = 256 + (x - 256) * 0.55;
    const middle = (x + foot) / 2 + (x - 256) * 0.18;
    const half = (y + FLOOR) / 2;
    limb(pen, foot, FLOOR, stalk * 1.35, middle, half, stalk * 0.92, ink(0.42, 0));
    limb(pen, middle, half, stalk * 0.92, x, y, stalk * 0.8, ink(0.42, 0));
    limb(pen, foot + stalk * 0.55, FLOOR, stalk * 0.5, middle + stalk * 0.4, half, stalk * 0.36, ink(0.78, 0));
    limb(pen, middle + stalk * 0.4, half, stalk * 0.36, x + stalk * 0.3, y, stalk * 0.3, ink(0.78, 0));
    oval(pen, x, y + ry * 0.42, stalk * 1.5, stalk * 0.42, tilt, ink(0.6, 0, 0.12));
    cap(pen, random, x, y, rx, ry, tilt);
  }
};

const shard = (pen: Pen, x: number, y: number, angle: number, length: number, width: number, bright: number): void => {
  const ax = Math.cos(angle);
  const ay = Math.sin(angle);
  const px = -ay * width;
  const py = ax * width;
  const at = (along: number, across: number): readonly [number, number] => [x + ax * length * along + px * across, y + ay * length * along + py * across];
  const rightLit = px > 0 ? 1 : -1;
  poly(pen, [at(0, -0.6), at(0.72, -1), at(1, 0), at(0.72, 0.2), at(0, 0.15)], ink((rightLit < 0 ? 0.9 : 0.34) * bright, 1, 0.1));
  poly(pen, [at(0, 0.15), at(0.72, 0.2), at(1, 0), at(0.72, 1), at(0, 0.6)], ink((rightLit > 0 ? 0.9 : 0.34) * bright, 1, 0.16));
  pen.lineWidth = 2;
  pen.strokeStyle = ink(1, 1, 0.75);
  pen.beginPath();
  pen.moveTo(...at(0.06, 0.15));
  pen.lineTo(...at(0.72, 0.2));
  pen.lineTo(...at(1, 0));
  pen.stroke();
};

const crystal: Painter = (pen, random, variant) => {
  const lean = [0.05, -0.1, 0.14][variant] ?? 0;
  const tall = [300, 270, 330][variant] ?? 300;
  const branches = Array.from({ length: 8 }, (_, i) => ({ up: 0.24 + (i / 8) * 0.66, side: i % 2 === 0 ? -1 : 1, r: random() }));
  const trunkAt = (f: number): readonly [number, number] => [256 + Math.sin(lean) * tall * f, FLOOR - Math.cos(lean) * tall * f];
  for (const b of branches) {
    const [x, y] = trunkAt(b.up);
    shard(pen, x, y, -Math.PI / 2 + lean + b.side * (0.55 + b.r * 0.55), (205 - b.up * 105) * (0.75 + b.r * 0.4), 17 + 9 * (1 - b.up), 0.72 + b.r * 0.2);
  }
  shard(pen, 256, FLOOR + 6, -Math.PI / 2 + lean, tall * 1.42, 32, 1);
  for (const b of branches.slice(1, 6)) {
    const [x, y] = trunkAt(b.up * 0.96);
    shard(pen, x, y, -Math.PI / 2 + lean + b.side * (0.3 + b.r * 0.35), (120 - b.up * 40) * (0.7 + b.r * 0.4), 16, 1);
  }
  for (const s of [-1, 1, -0.55, 0.6]) shard(pen, 256 + s * 26, FLOOR + 4, -Math.PI / 2 + s * 0.75, 62 + random() * 44, 10, 0.85);
};

export const TREE_PAINTERS: readonly Painter[] = [oak, pine, bare, fungal, crystal];

export const paintBoulder: Painter = (pen, random) => {
  const rim = Array.from({ length: 13 }, (_, i): readonly [number, number] => {
    const a = Math.PI + (i / 12) * Math.PI;
    const r = 0.86 + random() * 0.18;
    return [256 + Math.cos(a) * 214 * r, FLOOR + Math.sin(a) * 236 * r];
  });
  poly(pen, [...rim, [470, FLOOR], [42, FLOOR]], ink(0.34, 0));
  poly(pen, [rim[5] ?? [0, 0], rim[7] ?? [0, 0], rim[9] ?? [0, 0], [360, 380], [262, 372]], ink(0.86, 0));
  poly(pen, [rim[9] ?? [0, 0], rim[11] ?? [0, 0], [440, FLOOR], [356, FLOOR], [360, 380]], ink(0.62, 0));
  poly(pen, [rim[3] ?? [0, 0], rim[5] ?? [0, 0], [262, 372], [196, 420]], ink(0.52, 0));
  // Moss on top, whatever colour grass is here.
  for (let i = 0; i < 90; i++) {
    const a = Math.PI * (1.18 + random() * 0.62);
    oval(pen, 256 + Math.cos(a) * 200 * (0.92 + random() * 0.1), FLOOR + Math.sin(a) * 222 * (0.9 + random() * 0.12), 14, 7, random(), ink(0.4 + random() * 0.5, 1));
  }
};

export const paintBush: Painter = (pen, random) => {
  for (let i = 0; i < 9; i++) {
    const f = i / 8;
    const a = -Math.PI * (0.08 + 0.84 * f);
    const length = 200 + random() * 110;
    let [x, y] = [256 + (f - 0.5) * -46, FLOOR];
    let turn = a;
    const lit = 0.34 + 0.4 * (1 - f) + random() * 0.14;
    for (let s = 0; s < 15; s++) {
      const nx = x + (Math.cos(turn) * length) / 15;
      const ny = y + (Math.sin(turn) * length) / 15;
      limb(pen, x, y, 2.4, nx, ny, 2, ink(lit * 0.7, 1));
      const leaf = 46 * Math.sin((s / 15) * Math.PI * 0.86 + 0.35);
      for (const side of [-1, 1]) oval(pen, nx + Math.cos(turn + side * 1.1) * leaf * 0.5, ny + Math.sin(turn + side * 1.1) * leaf * 0.5, leaf * 0.55, 5.5, turn + side * 1.1, ink(lit + side * 0.09, 1));
      [x, y] = [nx, ny];
      turn += Math.cos(a) > 0 ? 0.075 : -0.075;
    }
  }
};
