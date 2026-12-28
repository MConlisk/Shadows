import * as THREE from 'three';
import { RULES, type WalkView } from '../../application/walk';
import { HUSH, WALKER, mixRgb, rgb } from '../../content/palette';
import { clamp01, easing, lerp, smoothstep } from '../../domain/num';
import { Puppet, joint, type Point } from './puppet';
import type { SharedUniforms } from './shared';

const TURN = Math.PI * 2;
const HIP = 0.98;
const BONE = 0.5;

/** A scarf with a mind of its own: a short chain of points that trails behind whatever it is tied to. */
class Trail {
  private readonly points: { x: number; y: number }[];
  constructor(
    count: number,
    private readonly link: number,
    private readonly fall: number,
  ) {
    this.points = Array.from({ length: count }, () => ({ x: Number.NaN, y: 0 }));
  }

  follow(x: number, y: number, wind: number, time: number, dt: number): readonly Point[] {
    this.points.forEach((p, i) => {
      if (i === 0 || Number.isNaN(p.x) || Math.abs(p.x - x) > 12) {
        p.x = i === 0 ? x : x - i * this.link * 0.4;
        p.y = i === 0 ? y : y - i * this.link * 0.7;
        return;
      }
      const before = this.points[i - 1];
      if (!before) return;
      const f = i / this.points.length;
      p.x += (wind + Math.sin(time * 5.2 - i * 0.75) * 0.5 * f) * dt;
      p.y += (Math.sin(time * 6.4 - i * 0.95) * 1.5 * f - this.fall) * dt;
      const dx = p.x - before.x;
      const dy = p.y - before.y;
      const d = Math.hypot(dx, dy) || 1;
      p.x = before.x + (dx / d) * this.link;
      p.y = before.y + (dy / d) * this.link;
    });
    return this.points.map((p): Point => [p.x, p.y]);
  }
}

/** The walker: coat, satchel, scarf, and a lantern that brightens when they want something. */
export class WalkerFigure {
  readonly group = new THREE.Group();
  readonly lantern = new THREE.Vector2();
  private readonly puppet: Puppet;
  private readonly scarf = new Trail(13, 0.13, 1.5);
  private raised = 0;
  private turned = 1;

  constructor(shared: SharedUniforms) {
    this.puppet = new Puppet(shared, 0);
    this.group.add(this.puppet.mesh);
  }

  /** Returns how brightly the lantern burns. */
  update(view: WalkView, x: number, y: number, dt: number): number {
    const { walker, time } = view;
    const pace = Math.abs(walker.speed);
    const going = smoothstep(0.2, 2.2, pace);
    const run = smoothstep(RULES.walkSpeed + 0.4, RULES.runSpeed, pace);
    this.raised = lerp(this.raised, view.will ? 1 : 0, easing(7, dt));
    this.turned = lerp(this.turned, walker.facing, easing(16, dt));
    const facing = this.turned >= 0 ? 1 : -1;
    const squeeze = Math.max(0.25, Math.abs(this.turned));

    const p = this.puppet;
    const phase = walker.stride;
    const reach = lerp(0.46, 0.72, run) * going;
    const breath = Math.sin(time * 1.7) * 0.012 * (1 - going);
    const bob = Math.abs(Math.sin(phase * TURN)) * lerp(0.035, 0.1, run) * going + breath;
    const lean = lerp(0.04, 0.26, run) * going;
    const hip: Point = [0, HIP - 0.05 * going + bob];
    const neck: Point = [lean * 0.72 + 0.02, hip[1] + 0.66 - lean * 0.08];

    const foot = (offset: number, rest: number): Point => {
      const a = (phase + offset) * TURN;
      const lift = Math.max(0, Math.sin(a)) * lerp(0.2, 0.42, run) * going;
      return [lerp(rest, Math.cos(a) * -reach + lean * 0.15, going), 0.07 + lift];
    };
    const drawLeg = (f: Point, shade: number): void => {
      const knee = joint(hip, f, BONE, 1);
      p.limb(hip, 0.12, knee, 0.085, mixRgb(rgb(WALKER.trouser), [0, 0, 0], shade));
      p.limb(knee, 0.085, f, 0.062, mixRgb(rgb(WALKER.trouser), [0, 0, 0], shade));
      p.limb([f[0] - 0.03, f[1] + 0.03], 0.088, [f[0] + 0.14, f[1] - 0.012], 0.06, mixRgb(rgb(WALKER.boot), [0, 0, 0], shade));
    };

    p.begin(facing);
    drawLeg(foot(0.5, -0.1), 0.35);

    // The scarf is simulated in the world and brought back into the puppet's own frame to be drawn.
    const windy = -walker.speed * 0.55 - 1.5;
    const tail = this.scarf.follow(x + facing * neck[0] * squeeze - facing * 0.08, y + neck[1] + 0.02, windy, time, dt);
    const local = tail.map(([tx, ty]): Point => [((tx - x) * facing) / squeeze, ty - y]);
    p.ribbon(local.map(([a, b]): Point => [a + 0.02, b - 0.05]), (t) => 0.17 * (1 - 0.3 * t), mixRgb(rgb(WALKER.scarf), [0.25, 0, 0.08], 0.42));

    // Far arm.
    const swing = Math.sin(phase * TURN) * lerp(0.3, 0.55, run) * going;
    const shoulder: Point = [neck[0] - 0.03, neck[1] - 0.11];
    const farHand: Point = [shoulder[0] + swing * 0.9 + 0.05, shoulder[1] - 0.52 + Math.abs(swing) * 0.16];
    const farElbow = joint(shoulder, farHand, 0.28, -1);
    p.limb(shoulder, 0.08, farElbow, 0.07, mixRgb(rgb(WALKER.coat), [0, 0, 0], 0.35));
    p.limb(farElbow, 0.07, farHand, 0.055, mixRgb(rgb(WALKER.coat), [0, 0, 0], 0.35));

    drawLeg(foot(0, 0.1), 0);

    // Long coat, its hem swinging with the stride.
    const flare = Math.sin(phase * TURN * 2) * 0.05 * going;
    const back = -0.3 - 0.24 * going - 0.2 * run + flare;
    const hem = 0.52 + 0.06 * run;
    p.shape([[neck[0] - 0.16, neck[1] - 0.02], [neck[0] + 0.13, neck[1] - 0.03], [neck[0] + 0.19, neck[1] - 0.3], [0.2 + lean * 0.3, hip[1]], [0.26 + flare, hem + 0.05], [0.05, hem - 0.02], [back * 0.6, hem - 0.03], [back, hem + 0.05 + 0.08 * going], [-0.21, hip[1] + 0.04], [neck[0] - 0.22, neck[1] - 0.32]], WALKER.coat);
    p.shape([[neck[0] + 0.03, neck[1] - 0.05], [neck[0] + 0.13, neck[1] - 0.05], [neck[0] + 0.185, neck[1] - 0.3], [0.19 + lean * 0.3, hip[1]], [0.25 + flare, hem + 0.05], [0.14 + flare, hem + 0.01], [0.09, hip[1]]], WALKER.coatLight);

    // Satchel with the sketchbook in it.
    p.limb([neck[0] + 0.07, neck[1] - 0.08], 0.018, [-0.16, hip[1] + 0.05], 0.018, '#7a5228');
    p.shape([[-0.33, hip[1] + 0.09], [-0.05, hip[1] + 0.07], [-0.03, hip[1] - 0.17], [-0.33, hip[1] - 0.15]], WALKER.bag);
    p.shape([[-0.34, hip[1] + 0.1], [-0.04, hip[1] + 0.08], [-0.05, hip[1] - 0.03], [-0.19, hip[1] - 0.07], [-0.34, hip[1] - 0.02]], '#8b5d2e');
    p.shape([[-0.29, hip[1] + 0.15], [-0.1, hip[1] + 0.14], [-0.1, hip[1] + 0.08], [-0.29, hip[1] + 0.09]], '#efe8d6');

    // Head: hood down, dark hair, face into the wind.
    const head: Point = [neck[0] + 0.045 + lean * 0.12, neck[1] + 0.2];
    p.shape([[neck[0] - 0.24, neck[1] + 0.03], [neck[0] - 0.13, neck[1] + 0.13], [neck[0] + 0.1, neck[1] + 0.07], [neck[0] + 0.13, neck[1] - 0.06], [neck[0] - 0.1, neck[1] - 0.12]], WALKER.hood);
    p.oval(head[0], head[1], 0.155, 0.175, -0.1, WALKER.skin);
    p.shape([[head[0] + 0.13, head[1] + 0.03], [head[0] + 0.19, head[1] - 0.02], [head[0] + 0.13, head[1] - 0.045]], WALKER.skin);
    p.oval(head[0] + 0.095, head[1] + 0.012, 0.016, 0.026, 0, '#1b1a24');
    p.shape([[head[0] + 0.14, head[1] + 0.1], [head[0] + 0.08, head[1] + 0.2], [head[0] - 0.06, head[1] + 0.22], [head[0] - 0.19, head[1] + 0.12], [head[0] - 0.21, head[1] - 0.06], [head[0] - 0.11, head[1] - 0.13], [head[0] - 0.05, head[1] + 0.0], [head[0] + 0.03, head[1] + 0.07]], '#2a1d23');
    const wisp = Math.sin(time * 4.1) * 0.02 - 0.05 * going;
    p.shape([[head[0] - 0.14, head[1] + 0.14], [head[0] - 0.31 + wisp, head[1] + 0.07 + wisp], [head[0] - 0.2, head[1] - 0.03]], '#2a1d23');

    // Scarf, wound once and flying.
    p.ribbon(local, (t) => 0.18 * (1 - 0.35 * t), WALKER.scarf);
    p.limb([neck[0] - 0.13, neck[1] + 0.035], 0.075, [neck[0] + 0.12, neck[1] + 0.02], 0.07, WALKER.scarf);

    // Lantern arm: low while strolling, held out when wanting.
    const near: Point = [neck[0] + 0.02, neck[1] - 0.12];
    const hand: Point = [lerp(near[0] + 0.24 - swing * 0.3, near[0] + 0.52, this.raised), lerp(near[1] - 0.4, near[1] + 0.03, this.raised)];
    const elbow = joint(near, hand, 0.285, -1);
    const sway = Math.sin(time * 2.2) * 0.03 - swing * 0.12 - lean * 0.25;
    const lamp: Point = [hand[0] + sway, hand[1] - 0.24];
    p.limb(hand, 0.012, [lamp[0], lamp[1] + 0.12], 0.012, WALKER.brass);
    p.shape([[lamp[0] - 0.085, lamp[1] + 0.09], [lamp[0], lamp[1] + 0.15], [lamp[0] + 0.085, lamp[1] + 0.09]], WALKER.brass);
    const flicker = 0.94 + 0.06 * Math.sin(time * 11) * Math.sin(time * 7.3);
    p.shape([[lamp[0] - 0.07, lamp[1] + 0.09], [lamp[0] + 0.07, lamp[1] + 0.09], [lamp[0] + 0.08, lamp[1] - 0.09], [lamp[0] - 0.08, lamp[1] - 0.09]], WALKER.flame, 0.85);
    p.oval(lamp[0], lamp[1] - 0.005, 0.034, 0.06 * flicker, 0, '#fffbe8', 1);
    p.shape([[lamp[0] - 0.1, lamp[1] - 0.085], [lamp[0] + 0.1, lamp[1] - 0.085], [lamp[0] + 0.09, lamp[1] - 0.125], [lamp[0] - 0.09, lamp[1] - 0.125]], WALKER.brass);
    p.limb(near, 0.088, elbow, 0.074, WALKER.coatLight);
    p.limb(elbow, 0.074, hand, 0.052, WALKER.coatLight);
    p.oval(hand[0], hand[1], 0.05, 0.05, 0, WALKER.skin);
    p.end();

    p.mesh.scale.x = squeeze;
    this.group.position.set(x, y, 0);
    this.lantern.set(x + facing * squeeze * lamp[0], y + lamp[1]);
    return (0.62 + 0.38 * this.raised) * flicker;
  }
}

/** The Hush: too tall, too thin, no face to speak of. Its legs keep walking even when it stands still. */
export class HushFigure {
  readonly group = new THREE.Group();
  private readonly puppet: Puppet;
  private readonly veils = Array.from({ length: 5 }, (_, i) => new Trail(11, 0.42 + i * 0.05, 1.1));
  private travelled = 0;
  private lastX = 0;
  private presence = 0;

  constructor(shared: SharedUniforms) {
    this.puppet = new Puppet(shared, 1, 1);
    this.group.add(this.puppet.mesh);
    this.group.visible = false;
  }

  /** Returns how strongly it drains the colour around it. */
  update(view: WalkView, dt: number): number {
    const { hush, time } = view;
    const hunting = hush.kind === 'hunting';
    this.presence = lerp(this.presence, hunting ? 0.35 + 0.65 * hush.grip : 0, easing(hunting ? 2.4 : 3.4, dt));
    this.group.visible = this.presence > 0.02;
    if (!this.group.visible) return 0;
    if (hunting) {
      if (hush.age < dt * 2) this.travelled = 0;
      else this.travelled += Math.abs(hush.x - this.lastX);
      this.lastX = hush.x;
    }
    const x = this.lastX;
    const ground = (dx: number): number => view.groundAt(x + dx, -1);
    const y = ground(0);
    const facing = view.walker.x >= x ? 1 : -1;
    const p = this.puppet;
    p.begin(1);

    const cycle = this.travelled / 5.2 + time * 0.045;
    const sway = Math.sin(time * 0.9) * 0.12;
    const hips: Point = [-0.5 * facing, 5.1 + Math.sin(cycle * TURN * 2) * 0.14];
    const chest: Point = [0.75 * facing, 5.5 + Math.sin(cycle * TURN * 2 + 1) * 0.12];
    const leg = (from: Point, offset: number, rest: number, colour: string): void => {
      const a = (cycle + offset) * TURN;
      const fx = from[0] + rest * facing - Math.cos(a) * 1.25 * facing;
      const f: Point = [fx, ground(fx) - y + Math.max(0, Math.sin(a)) * 1.05];
      const k = joint(from, f, 3.05, facing > 0 ? -1 : 1);
      p.limb(from, 0.2, k, 0.1, colour);
      p.limb(k, 0.12, f, 0.04, colour);
    };
    this.veils.forEach((veil, i) => {
      const at = i / 4;
      const tail = veil.follow(x + lerp(hips[0], chest[0], at), y + lerp(hips[1], chest[1], at) + 0.1, -facing * 3.2, time + i * 1.7, dt);
      p.ribbon(tail.map(([tx, ty]): Point => [tx - x, ty - y]), (t) => 0.95 * (1 - t) + 0.05, i % 2 === 0 ? HUSH.veil : HUSH.body);
    });
    leg(hips, 0.5, -0.4, HUSH.limb);
    leg(chest, 0.25, 0.4, HUSH.limb);
    p.limb(hips, 0.52, chest, 0.66, HUSH.body);
    leg(hips, 0, -0.1, HUSH.body);
    leg(chest, 0.75, 0.7, HUSH.body);
    // It leans down to look for you.
    const head: Point = [chest[0] + (1.55 + sway) * facing, chest[1] + 0.35 - 0.5 * this.presence + sway];
    p.limb(chest, 0.42, [chest[0] + 0.8 * facing, chest[1] + 0.8], 0.24, HUSH.body);
    p.limb([chest[0] + 0.8 * facing, chest[1] + 0.8], 0.24, head, 0.2, HUSH.body);
    p.oval(head[0], head[1], 0.46, 0.62, 0.25 * facing, HUSH.body);
    p.oval(head[0] + 0.1 * facing, head[1] - 0.02, 0.3, 0.47, 0.25 * facing, HUSH.face, 0.8);
    p.end();

    this.group.position.set(x, y, -1);
    this.group.scale.y = 0.35 + 0.65 * clamp01(this.presence * 1.4);
    return this.presence;
  }
}
