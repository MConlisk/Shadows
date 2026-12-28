import * as THREE from 'three';
import { rgb, type Rgb } from '../../content/palette';
import { COMMON } from './common.glsl';
import type { SharedUniforms } from './shared';

export type Point = readonly [number, number];

const VERTEX = /* glsl */ `
${COMMON}
attribute vec4 paint; // colour, own light
varying vec3 vWorld; varying vec4 vPaint;
void main() { vec4 w = modelMatrix * vec4(position, 1.0); vWorld = w.xyz; vPaint = paint; gl_Position = projectionMatrix * viewMatrix * w; }`;
const FRAGMENT = /* glsl */ `
${COMMON}
uniform float uColourless; // the Hush has nothing left to lose
varying vec3 vWorld; varying vec4 vPaint;
void main() {
  float fx = curtain(vWorld);
  float light = traits(fx).x;
  vec3 c = haze(illuminate(vPaint.rgb, 0.78, light, vWorld), light, vWorld.z);
  c = mix(c, vPaint.rgb, vPaint.a);
  gl_FragColor = vec4(mix(finish(c, fx), c, uColourless), 1.0);
}`;

const MAX_VERTICES = 6000;

/** A paper puppet redrawn every frame from circles, limbs and ribbons. Later shapes lie on top of earlier ones. */
export class Puppet {
  readonly mesh: THREE.Mesh;
  private readonly position = new Float32Array(MAX_VERTICES * 3);
  private readonly paint = new Float32Array(MAX_VERTICES * 4);
  private readonly geometry = new THREE.BufferGeometry();
  private n = 0;
  private layer = 0;
  private flip = 1;

  constructor(shared: SharedUniforms, renderOrder: number, colourless = 0) {
    this.geometry.setAttribute('position', new THREE.BufferAttribute(this.position, 3).setUsage(THREE.DynamicDrawUsage));
    this.geometry.setAttribute('paint', new THREE.BufferAttribute(this.paint, 4).setUsage(THREE.DynamicDrawUsage));
    this.mesh = new THREE.Mesh(
      this.geometry,
      new THREE.ShaderMaterial({ uniforms: { ...shared.all, uColourless: { value: colourless } }, vertexShader: VERTEX, fragmentShader: FRAGMENT, side: THREE.DoubleSide }),
    );
    this.mesh.frustumCulled = false;
    this.mesh.renderOrder = renderOrder;
  }

  begin(facing: -1 | 1): void {
    this.n = 0;
    this.layer = 0;
    this.flip = facing;
  }

  end(): void {
    this.geometry.setDrawRange(0, this.n);
    for (const name of ['position', 'paint']) this.geometry.getAttribute(name).needsUpdate = true;
  }

  /** Any shape whose centre can see all of its rim. */
  shape(points: readonly Point[], colour: string | Rgb, glow = 0): void {
    const c = typeof colour === 'string' ? rgb(colour) : colour;
    const cx = points.reduce((s, p) => s + p[0], 0) / points.length;
    const cy = points.reduce((s, p) => s + p[1], 0) / points.length;
    this.layer++;
    points.forEach((p, i) => {
      const q = points[(i + 1) % points.length] ?? p;
      this.vertex(cx, cy, c, glow);
      this.vertex(p[0], p[1], c, glow);
      this.vertex(q[0], q[1], c, glow);
    });
  }

  oval(x: number, y: number, rx: number, ry: number, turn: number, colour: string | Rgb, glow = 0): void {
    const cos = Math.cos(turn);
    const sin = Math.sin(turn);
    this.shape(
      Array.from({ length: 22 }, (_, i): Point => {
        const a = (i / 22) * Math.PI * 2;
        const px = Math.cos(a) * rx;
        const py = Math.sin(a) * ry;
        return [x + px * cos - py * sin, y + px * sin + py * cos];
      }),
      colour,
      glow,
    );
  }

  limb(a: Point, ra: number, b: Point, rb: number, colour: string | Rgb, glow = 0): void {
    const t = Math.atan2(b[1] - a[1], b[0] - a[0]);
    const arc = (c: Point, r: number, from: number): Point[] =>
      Array.from({ length: 8 }, (_, i): Point => {
        const s = from + (i / 7) * Math.PI;
        return [c[0] + Math.cos(s) * r, c[1] + Math.sin(s) * r];
      });
    this.shape([...arc(a, ra, t + Math.PI / 2), ...arc(b, rb, t - Math.PI / 2)], colour, glow);
  }

  ribbon(points: readonly Point[], width: (t: number) => number, colour: string | Rgb, glow = 0): void {
    const c = typeof colour === 'string' ? rgb(colour) : colour;
    this.layer++;
    const sides = points.map((p, i): readonly [Point, Point] => {
      const before = points[Math.max(0, i - 1)] ?? p;
      const after = points[Math.min(points.length - 1, i + 1)] ?? p;
      const dx = after[0] - before[0];
      const dy = after[1] - before[1];
      const d = Math.hypot(dx, dy) || 1;
      const w = width(i / (points.length - 1)) / 2;
      return [[p[0] - (dy / d) * w, p[1] + (dx / d) * w], [p[0] + (dy / d) * w, p[1] - (dx / d) * w]];
    });
    for (let i = 1; i < sides.length; i++) {
      const a = sides[i - 1];
      const b = sides[i];
      if (!a || !b) continue;
      for (const p of [a[0], a[1], b[0], b[0], a[1], b[1]]) this.vertex(p[0], p[1], c, glow);
    }
  }

  private vertex(x: number, y: number, c: Rgb, glow: number): void {
    if (this.n >= MAX_VERTICES) return;
    this.position.set([x * this.flip, y, this.layer * 0.003], this.n * 3);
    this.paint.set([c[0], c[1], c[2], glow], this.n * 4);
    this.n++;
  }
}

/** Two equal bones reaching from a to b, bending toward `side`. Returns the joint. */
export const joint = (a: Point, b: Point, bone: number, side: -1 | 1): Point => {
  const dx = b[0] - a[0];
  const dy = b[1] - a[1];
  const d = Math.max(1e-4, Math.min(Math.hypot(dx, dy), bone * 1.999));
  const angle = Math.atan2(dy, dx) + side * Math.acos(d / (2 * bone));
  return [a[0] + Math.cos(angle) * bone, a[1] + Math.sin(angle) * bone];
};
