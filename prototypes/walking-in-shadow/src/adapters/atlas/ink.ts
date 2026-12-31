import type { RandomSource } from '../../domain/random';

export type Pen = CanvasRenderingContext2D;

/**
 * The atlas holds no colours, only what a surface is made of:
 *   red   how brightly it is lit
 *   green which of its two colours it takes (0 trunk or marking, 1 crown or coat)
 *   blue  how much it glows
 * The real colours arrive in the shader, from whichever dimension the thing is standing in.
 */
export const ink = (lit: number, crown: number, glow = 0): string => {
  const byte = (v: number): number => Math.round(Math.min(1, Math.max(0, v)) * 255);
  return `rgb(${byte(lit)} ${byte(crown)} ${byte(glow)})`;
};

export const poly = (pen: Pen, points: readonly (readonly [number, number])[], fill: string): void => {
  pen.beginPath();
  points.forEach(([x, y], i) => (i === 0 ? pen.moveTo(x, y) : pen.lineTo(x, y)));
  pen.closePath();
  pen.fillStyle = fill;
  pen.fill();
};

export const oval = (pen: Pen, x: number, y: number, rx: number, ry: number, turn: number, fill: string): void => {
  pen.beginPath();
  pen.ellipse(x, y, Math.abs(rx), Math.abs(ry), turn, 0, Math.PI * 2);
  pen.fillStyle = fill;
  pen.fill();
};

/** A tapering stroke, for branches, legs and necks. */
export const limb = (pen: Pen, x1: number, y1: number, r1: number, x2: number, y2: number, r2: number, fill: string): void => {
  const a = Math.atan2(y2 - y1, x2 - x1);
  const nx = Math.sin(a);
  const ny = -Math.cos(a);
  pen.beginPath();
  pen.arc(x1, y1, r1, a + Math.PI / 2, a + Math.PI * 1.5);
  pen.lineTo(x2 + nx * r2, y2 + ny * r2);
  pen.arc(x2, y2, r2, a - Math.PI / 2, a + Math.PI / 2);
  pen.lineTo(x1 - nx * r1, y1 - ny * r1);
  pen.closePath();
  pen.fillStyle = fill;
  pen.fill();
};

export interface Dabs {
  readonly count: number;
  readonly size: readonly [number, number];
  readonly crown: number;
  readonly lit: readonly [number, number];
  readonly glow?: number;
}

/** A clump of leaves painted dab by dab, lit from the upper right. */
export const clump = (pen: Pen, random: RandomSource, x: number, y: number, rx: number, ry: number, d: Dabs): void => {
  for (let i = 0; i < d.count; i++) {
    const a = random() * Math.PI * 2;
    // Rim first, heart last: the brightest dabs end up on top.
    const r = Math.sqrt(1 - i / d.count) * (0.75 + 0.3 * random());
    const dx = Math.cos(a) * r;
    const dy = Math.sin(a) * r;
    const facing = 0.5 + 0.3 * dx - 0.5 * dy;
    const lit = d.lit[0] + (d.lit[1] - d.lit[0]) * Math.min(1, Math.max(0, facing + (random() - 0.5) * 0.35));
    const s = d.size[0] + (d.size[1] - d.size[0]) * random();
    oval(pen, x + dx * rx, y + dy * ry, s, s * (0.5 + random() * 0.3), random() * Math.PI, ink(lit, d.crown, d.glow ?? 0));
  }
};
