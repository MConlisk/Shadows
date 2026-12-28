import type { Species } from '../../domain/fauna';
import { ink, limb, oval, poly, type Pen } from './ink';

export const FRAMES = 6;
/** Animals are drawn facing right in a 256 square. Walkers stand on y = 250; frame 0 is them standing still. */
type Pose = (pen: Pen, frame: number) => void;
const FLOOR = 250;
const TURN = Math.PI * 2;

/** Bends a two-part leg so that it reaches from hip to foot. */
const leg = (pen: Pen, hx: number, hy: number, fx: number, fy: number, bone: number, back: number, r: number, fill: string): void => {
  const dx = fx - hx;
  const dy = fy - hy;
  const d = Math.min(Math.hypot(dx, dy), bone * 1.98);
  const a = Math.atan2(dy, dx) + back * Math.acos(Math.min(1, d / (2 * bone)));
  const kx = hx + Math.cos(a) * bone;
  const ky = hy + Math.sin(a) * bone;
  limb(pen, hx, hy, r, kx, ky, r * 0.55, fill);
  limb(pen, kx, ky, r * 0.55, fx, fy, r * 0.42, fill);
};

const deer: Pose = (pen, frame) => {
  const still = frame === 0;
  const phase = (frame - 1) / (FRAMES - 1);
  const bob = still ? 0 : Math.sin(phase * TURN * 2) * 3;
  const foot = (x: number, offset: number): readonly [number, number] => {
    if (still) return [x, FLOOR];
    const a = (phase + offset) * TURN;
    return [x + Math.cos(a) * 24, FLOOR - Math.max(0, Math.sin(a)) * 18];
  };
  const top = 156 + bob;
  const far = ink(0.3, 0.85);
  leg(pen, 88, top, ...foot(86, 0.5), 52, -1, 11, far);
  leg(pen, 150, top + 2, ...foot(154, 0), 50, 1, 9, far);

  poly(pen, [[62, 130 + bob], [74, 118 + bob], [70, 146 + bob]], ink(0.98, 0.7));
  pen.beginPath();
  pen.moveTo(70, 128 + bob);
  pen.bezierCurveTo(88, 110 + bob, 134, 120 + bob, 162, 112 + bob);
  pen.bezierCurveTo(180, 118 + bob, 178, 150 + bob, 160, 164 + bob);
  pen.bezierCurveTo(134, 176 + bob, 96, 170 + bob, 80, 168 + bob);
  pen.bezierCurveTo(62, 160 + bob, 62, 140 + bob, 70, 128 + bob);
  const coat = pen.createLinearGradient(0, 108, 0, 176);
  coat.addColorStop(0, ink(0.95, 1));
  coat.addColorStop(0.55, ink(0.62, 1));
  coat.addColorStop(1, ink(0.4, 0.9));
  pen.fillStyle = coat;
  pen.fill();
  for (const [x, y] of [[92, 130], [104, 138], [116, 130], [128, 137], [140, 128], [100, 126], [122, 143]] as const) oval(pen, x, y + bob, 3, 2.2, 0, ink(1, 0.62));

  const nx = still ? 196 : 202;
  const ny = (still ? 78 : 84) + bob;
  limb(pen, 162, 130 + bob, 19, nx - 4, ny + 4, 9, ink(0.74, 1));
  limb(pen, 170, 134 + bob, 6, nx, ny + 12, 4, ink(0.98, 0.8));
  oval(pen, nx + 9, ny, 17, 9.5, 0.3, ink(0.82, 1));
  oval(pen, nx + 24, ny + 5, 6, 5, 0.3, ink(0.3, 0));
  oval(pen, nx + 8, ny - 3, 2, 2, 0, ink(0.05, 0));
  oval(pen, nx - 9, ny - 9, 11, 4.5, -2.5, ink(0.62, 0.9));
  for (const [lit, dx] of [[0.4, -5], [0.72, 2]] as const) {
    const bx = nx + dx;
    const by = ny - 7;
    limb(pen, bx, by, 2.6, bx - 9, by - 24, 2.2, ink(lit, 0));
    limb(pen, bx - 9, by - 24, 2.2, bx + 3, by - 48, 1.4, ink(lit, 0));
    limb(pen, bx - 8, by - 22, 1.9, bx + 11, by - 30, 1.2, ink(lit, 0));
    limb(pen, bx - 5, by - 35, 1.7, bx - 17, by - 48, 1.1, ink(lit, 0));
  }
  leg(pen, 80, top - 2, ...foot(74, 0.1), 54, -1, 13, ink(0.6, 0.95));
  leg(pen, 158, top, ...foot(164, 0.6), 52, 1, 10, ink(0.66, 0.95));
};

const hare: Pose = (pen, frame) => {
  const still = frame === 0;
  const phase = (frame - 1) / (FRAMES - 1);
  const reach = still ? 0 : Math.sin(phase * TURN);
  const lift = still ? 0 : Math.max(0, Math.sin(phase * TURN + 0.5)) * 34;
  const y = 196 - lift;
  const near = ink(0.66, 1);
  const long = 1 + reach * 0.2;
  if (still) {
    oval(pen, 96, 212, 44, 36, -0.2, ink(0.62, 1));
    oval(pen, 88, 226, 34, 24, 0, ink(0.78, 1));
    limb(pen, 80, 246, 7, 124, 247, 6, ink(0.6, 0.9));
    limb(pen, 134, 200, 17, 146, 246, 6, near);
    oval(pen, 128, 194, 28, 32, 0.5, ink(0.74, 1));
  } else {
    limb(pen, 78, y + 8, 15, 62 - reach * 40, y + 44, 6, ink(0.42, 0.9));
    limb(pen, 148, y + 6, 10, 170 + reach * 42, y + 40, 5, ink(0.42, 0.9));
    oval(pen, 114, y, 62 * long, 27 / long, -0.08, ink(0.68, 1));
    oval(pen, 114, y + 12, 50 * long, 15, -0.08, ink(0.95, 0.75));
    oval(pen, 76, y - 2, 28, 25, 0, ink(0.62, 1));
    limb(pen, 80, y + 8, 16, 48 - reach * 44, y + 46, 7, near);
    limb(pen, 152, y + 8, 10, 186 + reach * 40, y + 42, 5, near);
  }
  oval(pen, still ? 56 : 48, still ? 214 : y - 10, 12, 10, 0, ink(1, 0.6));
  const hx = still ? 154 : 180 + reach * 8;
  const hy = still ? 158 : y - 22;
  const back = still ? 0.12 : 0.85;
  for (const [lit, d] of [[0.42, -7], [0.8, 3]] as const) limb(pen, hx - 6 + d, hy - 12, 6, hx - 10 + d - Math.sin(back) * 62, hy - 12 - Math.cos(back) * 62, 4.5, ink(lit, 1));
  oval(pen, hx, hy, 22, 17, 0.2, ink(0.8, 1));
  oval(pen, hx + 14, hy + 6, 10, 8, 0.2, ink(0.95, 0.8));
  oval(pen, hx + 6, hy - 4, 3, 3, 0, ink(0.04, 0));
};

const crane: Pose = (pen, frame) => {
  const beat = Math.cos((frame / FRAMES) * TURN);
  const y = 128 + beat * 9;
  const wing = (lit: number, dx: number, scale: number): void => {
    const tipY = y - beat * 92 * scale;
    const tipX = 92 + dx - Math.abs(beat) * 6;
    poly(pen, [[104 + dx, y - 6], [142 + dx, y - 4], [134 + dx, y - beat * 46 * scale], [tipX + 22, tipY], [tipX, tipY + 5], [98 + dx, y - beat * 40 * scale]], ink(lit, 1));
    poly(pen, [[tipX + 30, tipY + beat * 18], [tipX + 22, tipY], [tipX - 8, tipY + 7], [tipX + 4, tipY + beat * 26]], ink(lit * 0.7, 0));
  };
  wing(0.5, 10, 0.92);
  limb(pen, 82, y + 3, 4, 14, y + 14, 1.8, ink(0.4, 0));
  limb(pen, 82, y + 6, 4, 18, y + 21, 1.8, ink(0.3, 0));
  oval(pen, 116, y, 44, 14, -0.04, ink(0.86, 1));
  oval(pen, 112, y + 6, 36, 7, -0.04, ink(0.55, 1));
  poly(pen, [[78, y - 6], [56, y + 2], [80, y + 9]], ink(0.42, 0));
  limb(pen, 152, y - 4, 8, 206, y - 14, 3.6, ink(0.92, 1));
  oval(pen, 212, y - 15, 9, 6, 0, ink(0.95, 1));
  oval(pen, 211, y - 19, 6, 3, 0, ink(0.5, 0));
  limb(pen, 218, y - 14, 2.6, 244, y - 10, 0.8, ink(0.62, 0));
  wing(1, 0, 1);
};

const moth: Pose = (pen, frame) => {
  const open = 0.28 + 0.72 * Math.abs(Math.cos((frame / FRAMES) * Math.PI));
  for (const s of [-1, 1]) {
    pen.beginPath();
    pen.moveTo(128, 120);
    pen.bezierCurveTo(128 + s * 40 * open, 40, 128 + s * 118 * open, 44, 128 + s * 108 * open, 104);
    pen.bezierCurveTo(128 + s * 96 * open, 136, 128 + s * 40 * open, 140, 128, 136);
    pen.fillStyle = ink(0.95, 1, 0.62);
    pen.fill();
    pen.beginPath();
    pen.moveTo(128, 132);
    pen.bezierCurveTo(128 + s * 60 * open, 136, 128 + s * 86 * open, 176, 128 + s * 52 * open, 204);
    pen.bezierCurveTo(128 + s * 26 * open, 206, 128 + s * 6 * open, 170, 128, 150);
    pen.fillStyle = ink(0.8, 1, 0.5);
    pen.fill();
    oval(pen, 128 + s * 70 * open, 92, 13 * open, 14, 0, ink(0.7, 0, 0.12));
    limb(pen, 128, 100, 2, 128 + s * 20, 66, 1.4, ink(0.8, 0, 0.2));
  }
  limb(pen, 128, 104, 9, 128, 170, 5, ink(0.75, 0.3, 0.25));
};

const whale: Pose = (pen, frame) => {
  const a = (frame / FRAMES) * TURN;
  const tail = Math.sin(a) * 15;
  const y = 128;
  limb(pen, 128, y + 14, 11, 96 + Math.cos(a) * 6, y + 56 + Math.sin(a) * 10, 5, ink(0.28, 1));
  pen.beginPath();
  pen.moveTo(244, y - 6);
  pen.bezierCurveTo(232, y - 42, 176, y - 46, 134, y - 32);
  pen.bezierCurveTo(98, y - 22, 66, y - 12 + tail * 0.5, 30, y - 5 + tail);
  pen.lineTo(30, y + 4 + tail);
  pen.bezierCurveTo(70, y + 12 + tail * 0.4, 104, y + 28, 142, y + 32);
  pen.bezierCurveTo(192, y + 36, 240, y + 22, 244, y - 6);
  const hide = pen.createLinearGradient(0, y - 42, 0, y + 34);
  hide.addColorStop(0, ink(0.95, 1));
  hide.addColorStop(0.5, ink(0.62, 1));
  hide.addColorStop(1, ink(0.4, 0.7));
  pen.fillStyle = hide;
  pen.fill();
  pen.lineWidth = 1.6;
  pen.strokeStyle = ink(0.86, 0.6);
  for (let i = 0; i < 6; i++) {
    pen.beginPath();
    pen.moveTo(238 - i * 2, y + 6 + i * 4.2);
    pen.quadraticCurveTo(190, y + 14 + i * 4.4, 136 - i * 3, y + 9 + i * 4);
    pen.stroke();
  }
  poly(pen, [[36, y + tail - 4], [8, y - 26 + tail * 1.5], [2, y - 21 + tail * 1.5], [18, y + 1 + tail], [0, y + 20 + tail * 1.4], [6, y + 25 + tail * 1.4], [36, y + 4 + tail]], ink(0.72, 1));
  limb(pen, 168, y + 16, 12, 132 + Math.cos(a) * 9, y + 66 + Math.sin(a) * 13, 5, ink(0.74, 1));
  poly(pen, [[112, y - 26], [92, y - 40], [90, y - 18]], ink(0.8, 1));
  oval(pen, 216, y - 2, 3.4, 3.4, 0, ink(0.05, 0));
  for (let i = 0; i < 26; i++) {
    const f = i / 26;
    oval(pen, 60 + f * 164, y - 6 - 20 * Math.sin(f * 2.7) + 9 * Math.sin(i * 2.4), 1.8 + (i % 3), 1.6 + (i % 3) * 0.7, 0, ink(1, 0, 0.95));
  }
};

export const ANIMAL_POSES: Readonly<Record<Species, Pose>> = { deer, hare, crane, moth, whale };

/** Which frame shows this moment of the gait. */
export const frameOf = (species: Species, gait: number): number =>
  species === 'deer' || species === 'hare' ? (gait === 0 ? 0 : 1 + Math.min(FRAMES - 2, Math.floor(gait * (FRAMES - 1)))) : Math.min(FRAMES - 1, Math.floor(gait * FRAMES));
