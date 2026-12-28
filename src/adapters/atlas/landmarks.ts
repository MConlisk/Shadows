import type { LandmarkKind } from '../../domain/quest';
import type { RandomSource } from '../../domain/random';
import { clump, ink, limb, oval, poly, type Pen } from './ink';

type Builder = (pen: Pen, random: RandomSource) => void;
const FLOOR = 506;

/** Courses of stone inside whatever shape is currently clipped. */
const masonry = (pen: Pen, random: RandomSource, x: number, y: number, w: number, h: number, course: number, crown: number): void => {
  for (let row = 0; row * course < h; row++) {
    let at = x - random() * course;
    while (at < x + w) {
      const long = course * (1.1 + random() * 1.3);
      const lit = 0.38 + 0.4 * ((at - x) / w) + random() * 0.2;
      pen.fillStyle = ink(lit, crown);
      pen.fillRect(at + 1, y + row * course + 1, long - 2, course - 2);
      at += long;
    }
  }
};

const clipped = (pen: Pen, points: readonly (readonly [number, number])[], base: string, draw: () => void): void => {
  poly(pen, points, base);
  pen.save();
  pen.beginPath();
  points.forEach(([x, y], i) => (i === 0 ? pen.moveTo(x, y) : pen.lineTo(x, y)));
  pen.clip();
  draw();
  pen.restore();
};

const wall = (pen: Pen, random: RandomSource, x: number, y: number, w: number, h: number, course: number, crown = 1): void =>
  clipped(pen, [[x, y], [x + w, y], [x + w, y + h], [x, y + h]], ink(0.22, crown), () => masonry(pen, random, x, y, w, h, course, crown));

const gate: Builder = (pen, random) => {
  wall(pen, random, 8, 400, 120, 110, 20);
  wall(pen, random, 384, 406, 122, 104, 20);
  wall(pen, random, 118, 226, 44, 284, 26);
  wall(pen, random, 350, 226, 44, 284, 26);
  for (const x of [140, 372]) {
    poly(pen, [[x - 32, 226], [x + 32, 226], [x + 24, 206], [x - 24, 206]], ink(0.86, 1));
    oval(pen, x, 192, 18, 18, 0, ink(0.7, 1));
    oval(pen, x + 5, 187, 9, 9, 0, ink(1, 1));
  }
  // An arch of bare briar.
  for (let i = 0; i < 26; i++) {
    const a = Math.PI + (i / 26) * Math.PI;
    const b = Math.PI + ((i + 1) / 26) * Math.PI;
    const r = 116 + (i % 3) * 5;
    limb(pen, 256 + Math.cos(a) * r, 206 + Math.sin(a) * r * 1.05, 5, 256 + Math.cos(b) * (r + 3), 206 + Math.sin(b) * r * 1.05, 5, ink(0.4 + 0.3 * (i / 26), 0));
    if (random() < 0.75) oval(pen, 256 + Math.cos(a) * (r + 8), 206 + Math.sin(a) * (r + 8), 9, 5, a, ink(0.7 + random() * 0.3, 0.55, 0.12));
  }
  // The gate itself, ajar, with its crooked latch.
  for (let i = 0; i < 7; i++) {
    const x = 170 + i * 27;
    const top = 286 - Math.sin((i / 6) * Math.PI) * 30;
    limb(pen, x, 496, 6, x, top, 6, ink(0.4 + i * 0.06, 0));
    limb(pen, x + 3, 494, 2, x + 3, top + 3, 2, ink(0.8, 0));
  }
  limb(pen, 166, 330, 6, 338, 330, 6, ink(0.62, 0));
  limb(pen, 166, 462, 6, 338, 462, 6, ink(0.56, 0));
  limb(pen, 168, 460, 5, 336, 334, 5, ink(0.5, 0));
  limb(pen, 322, 396, 5, 356, 384, 4, ink(1, 0, 0.25));
};

const bell: Builder = (pen, random) => {
  poly(pen, [[92, FLOOR], [420, FLOOR], [396, 470], [116, 470]], ink(0.5, 1));
  poly(pen, [[116, 470], [396, 470], [380, 446], [132, 446]], ink(0.78, 1));
  clipped(pen, [[140, 446], [186, 446], [196, 130], [160, 130]], ink(0.2, 1), () => masonry(pen, random, 138, 130, 60, 320, 26, 1));
  clipped(pen, [[326, 446], [372, 446], [352, 130], [316, 130]], ink(0.2, 1), () => masonry(pen, random, 312, 130, 62, 320, 26, 1));
  poly(pen, [[112, 134], [400, 134], [384, 102], [128, 102]], ink(0.7, 1));
  poly(pen, [[134, 102], [378, 102], [256, 22]], ink(0.46, 0));
  poly(pen, [[256, 22], [378, 102], [272, 102]], ink(0.82, 0));
  limb(pen, 176, 158, 9, 336, 158, 9, ink(0.5, 0));
  const metal = pen.createLinearGradient(176, 0, 338, 0);
  metal.addColorStop(0, ink(0.3, 0.25));
  metal.addColorStop(0.62, ink(1, 0.25, 0.22));
  metal.addColorStop(1, ink(0.55, 0.25));
  pen.beginPath();
  pen.moveTo(228, 172);
  pen.bezierCurveTo(212, 214, 218, 282, 180, 322);
  pen.lineTo(332, 322);
  pen.bezierCurveTo(294, 282, 300, 214, 284, 172);
  pen.closePath();
  pen.fillStyle = metal;
  pen.fill();
  oval(pen, 256, 322, 77, 12, 0, ink(0.2, 0.2));
  oval(pen, 256, 334, 13, 15, 0, ink(0.7, 0.2, 0.3));
  limb(pen, 198, 300, 3, 314, 300, 3, ink(0.9, 0.2, 0.15));
};

const lighthouse: Builder = (pen, random) => {
  poly(pen, [[120, FLOOR], [392, FLOOR], [352, 462], [170, 462]], ink(0.42, 0));
  masonry(pen, random, 150, 470, 214, 36, 18, 0.1);
  const at = (y: number): number => 34 + ((y - 128) / 340) * 32;
  clipped(pen, [[256 - at(128), 128], [256 + at(128), 128], [256 + at(468), 468], [256 - at(468), 468]], ink(0.6, 1), () => {
    for (let i = 0; i < 5; i++) {
      const body = pen.createLinearGradient(196, 0, 320, 0);
      const crown = i % 2 === 0 ? 1 : 0;
      body.addColorStop(0, ink(0.32, crown));
      body.addColorStop(0.68, ink(1, crown));
      body.addColorStop(1, ink(0.72, crown));
      pen.fillStyle = body;
      pen.fillRect(180, 128 + i * 68, 152, 69);
    }
  });
  for (const y of [210, 300, 380]) poly(pen, [[250, y], [264, y], [264, y + 22], [250, y + 22]], ink(0.9, 0, y === 300 ? 0.95 : 0));
  poly(pen, [[240, 468], [240, 432], [248, 422], [264, 422], [272, 432], [272, 468]], ink(0.16, 0));
  poly(pen, [[204, 130], [308, 130], [300, 114], [212, 114]], ink(0.62, 0));
  poly(pen, [[222, 114], [290, 114], [290, 66], [222, 66]], ink(1, 1, 1));
  for (const x of [222, 239, 256, 273, 290]) limb(pen, x, 114, 2, x, 66, 2, ink(0.3, 0));
  poly(pen, [[212, 68], [300, 68], [256, 28]], ink(0.55, 0));
  poly(pen, [[256, 28], [300, 68], [262, 68]], ink(0.9, 0));
  limb(pen, 256, 30, 2, 256, 8, 1.5, ink(0.7, 0));
};

const stair: Builder = (pen, random) => {
  const steps = 14;
  const outline: [number, number][] = [[34, FLOOR]];
  for (let i = 0; i < steps; i++) {
    const x = 34 + i * 29;
    const y = FLOOR - (i + 1) * 30;
    outline.push([x, y], [x + 29, y]);
  }
  outline.push([440, FLOOR - steps * 30], [476, FLOOR - steps * 30], [476, FLOOR]);
  clipped(pen, outline, ink(0.22, 1), () => masonry(pen, random, 34, 60, 446, 450, 25, 1));
  // Arches underneath, open to the sky behind.
  pen.save();
  pen.globalCompositeOperation = 'destination-out';
  for (const [x, w, top] of [[214, 62, 372], [308, 72, 276], [410, 46, 186]] as const) {
    pen.beginPath();
    pen.moveTo(x - w / 2, FLOOR);
    pen.lineTo(x - w / 2, top + w / 2);
    pen.arc(x, top + w / 2, w / 2, Math.PI, 0);
    pen.lineTo(x + w / 2, FLOOR);
    pen.fill();
  }
  pen.restore();
  for (let i = 0; i < steps; i++) {
    const x = 34 + i * 29;
    const y = FLOOR - (i + 1) * 30;
    poly(pen, [[x - 4, y], [x + 30, y], [x + 30, y + 7], [x - 4, y + 7]], ink(0.98, 1));
  }
  poly(pen, [[436, 86], [480, 86], [480, 94], [436, 94]], ink(1, 1));
  clump(pen, random, 70, 492, 34, 16, { count: 40, size: [5, 9], crown: 0, lit: [0.3, 0.8] });
  clump(pen, random, 458, 494, 28, 14, { count: 40, size: [5, 9], crown: 0, lit: [0.3, 0.8] });
  oval(pen, 458, 72, 7, 10, 0, ink(1, 0, 0.9));
  poly(pen, [[449, 86], [467, 86], [464, 80], [452, 80]], ink(0.6, 0));
};

const house: Builder = (pen, random) => {
  wall(pen, random, 356, 96, 44, 120, 15, 0.15);
  poly(pen, [[350, 98], [406, 98], [402, 86], [354, 86]], ink(0.8, 0.1));
  wall(pen, random, 92, 262, 332, 246, 22);
  poly(pen, [[52, 276], [462, 276], [388, 138], [128, 138]], ink(0.42, 0));
  for (let r = 0; r < 7; r++)
    for (let i = 0; i < 22; i++) {
      const f = r / 7;
      const left = 128 - f * 76;
      const w = (260 + f * 150) / 22;
      oval(pen, left + (i + 0.5) * w, 142 + f * 134 + 10, w * 0.56, 12, 0, ink(0.4 + 0.42 * (i / 22) + random() * 0.18, 0));
    }
  // Kitchen window, lit.
  poly(pen, [[296, 322], [380, 322], [380, 398], [296, 398]], ink(0.4, 0));
  poly(pen, [[303, 329], [373, 329], [373, 391], [303, 391]], ink(1, 1, 1));
  limb(pen, 338, 329, 2.5, 338, 391, 2.5, ink(0.4, 0));
  limb(pen, 303, 360, 2.5, 373, 360, 2.5, ink(0.4, 0));
  oval(pen, 256, 218, 17, 17, 0, ink(0.35, 0));
  oval(pen, 256, 218, 12, 12, 0, ink(1, 1, 0.7));
  // Door, porch, and the step that wobbles.
  poly(pen, [[158, 506], [158, 340], [236, 340], [236, 506]], ink(0.3, 0));
  poly(pen, [[166, 506], [166, 348], [228, 348], [228, 506]], ink(0.6, 0, 0.1));
  oval(pen, 219, 432, 4, 4, 0, ink(1, 0, 0.6));
  poly(pen, [[126, 338], [268, 338], [250, 306], [144, 306]], ink(0.72, 0));
  for (const x of [134, 260]) limb(pen, x, 504, 6, x, 338, 6, ink(0.66, 0));
  poly(pen, [[120, FLOOR], [276, FLOOR + 2], [272, 492], [124, 488]], ink(0.86, 1));
  // The bench, with room on it.
  limb(pen, 300, 462, 5, 404, 462, 5, ink(0.74, 0));
  for (const x of [310, 394]) limb(pen, x, 462, 5, x, 504, 5, ink(0.44, 0));
  clump(pen, random, 74, 486, 38, 26, { count: 60, size: [6, 11], crown: 0.85, lit: [0.3, 0.85] });
  clump(pen, random, 446, 480, 42, 32, { count: 60, size: [6, 11], crown: 0.85, lit: [0.3, 0.95] });
};

export const LANDMARK_BUILDERS: Readonly<Record<LandmarkKind, Builder>> = { gate, bell, lighthouse, stair, house };

/** Height in the world, and the two colours each is built from. */
export const LANDMARK_LOOKS: Readonly<Record<LandmarkKind, { readonly size: number; readonly stone: string; readonly timber: string }>> = {
  gate: { size: 6.4, stone: '#b9ab98', timber: '#5d4634' },
  bell: { size: 9.5, stone: '#c9a48c', timber: '#8a5a34' },
  lighthouse: { size: 15, stone: '#f1ece4', timber: '#b8403a' },
  stair: { size: 12, stone: '#aeb6c6', timber: '#5f7a5a' },
  house: { size: 11, stone: '#e6d8bd', timber: '#7c4a34' },
};
