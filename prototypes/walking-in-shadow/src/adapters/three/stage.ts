import * as THREE from 'three';
import type { Lens, Presenter } from '../../application/ports';
import type { GameEvent, WalkView } from '../../application/walk';
import { WALKER, rgb } from '../../content/palette';
import { RenderingUnavailable } from '../../domain/errors';
import { MAX_HALF_WIDTH } from '../../domain/horizon';
import { easing, lerp } from '../../domain/num';
import type { Atlas } from '../atlas/atlas';
import { Backdrop } from './backdrop';
import { COMMON } from './common.glsl';
import { HushFigure, WalkerFigure } from './figures';
import { Meadow } from './meadow';
import { Motes } from './motes';
import { SharedUniforms } from './shared';
import { Sprites } from './sprites';

const DEPTH = 34;
const HALF_HEIGHT = 8.2;
const NARROWEST = 8.4;
const EYE_ABOVE_GROUND = 3.9;

const GLOW_FRAGMENT = /* glsl */ `
${COMMON}
varying vec2 vUv;
void main() {
  float d = length(vUv - 0.5) * 2.0;
  float night = nightAt(traits(uLantern.x).x);
  gl_FragColor = vec4(uFlame, (exp(-d * d * 7.0) * 0.5 + exp(-d * d * 60.0) * 0.4) * uLantern.w * (0.35 + 0.75 * night) * (1.0 - uHush.z) * smoothstep(1.0, 0.7, d));
}`;

/** The picture: turns a WalkView into three.js, and tells the rules how much of the world fits in it. */
export class Stage implements Presenter, Lens {
  readonly depth = DEPTH;
  halfWidth = 16;
  private readonly renderer: THREE.WebGLRenderer;
  private readonly scene = new THREE.Scene();
  private readonly camera = new THREE.PerspectiveCamera(30, 1, 1, 600);
  private readonly shared = new SharedUniforms();
  private readonly backdrop: Backdrop;
  private readonly meadow: Meadow;
  private readonly sprites: Sprites;
  private readonly walker: WalkerFigure;
  private readonly hush: HushFigure;
  private readonly motes: Motes;
  private readonly glow: THREE.Mesh;
  private readonly listeners: (() => void)[] = [];
  private aspect = 1;
  private eyeY = Number.NaN;
  private tremor = 0;
  private slowness = 0;
  private sharpness: number;

  constructor(
    private readonly canvas: HTMLCanvasElement,
    atlas: Atlas,
  ) {
    try {
      this.renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
    } catch (cause) {
      throw new RenderingUnavailable('This browser could not start WebGL 2', { cause });
    }
    const handheld = matchMedia('(pointer: coarse)').matches;
    this.sharpness = Math.min(devicePixelRatio, handheld ? 1.75 : 2);
    this.backdrop = new Backdrop(this.shared);
    this.meadow = new Meadow(this.shared, handheld ? 9000 : 17000);
    this.sprites = new Sprites(this.shared, atlas, Math.min(4, this.renderer.capabilities.getMaxAnisotropy()));
    this.walker = new WalkerFigure(this.shared);
    this.hush = new HushFigure(this.shared);
    this.motes = new Motes(this.shared);
    this.glow = new THREE.Mesh(
      new THREE.PlaneGeometry(1, 1),
      new THREE.ShaderMaterial({
        uniforms: this.shared.all,
        vertexShader: 'varying vec2 vUv; void main() { vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }',
        fragmentShader: GLOW_FRAGMENT,
        transparent: true,
        depthWrite: false,
        blending: THREE.AdditiveBlending,
      }),
    );
    this.glow.scale.setScalar(5.6);
    this.glow.renderOrder = 15;
    this.scene.add(this.backdrop.group, this.meadow.group, this.sprites.group, this.walker.group, this.hush.group, this.motes.mesh, this.glow);
    this.resize();
    new ResizeObserver(() => this.resize()).observe(canvas);
  }

  onChange(listener: () => void): void {
    this.listeners.push(listener);
  }

  notice(event: GameEvent, _view: WalkView): void {
    if (event.type === 'caught') this.tremor = 1;
    if (event.type === 'hush-noticed') this.tremor = 0.45;
  }

  present(view: WalkView, dt: number): void {
    const { horizon, walker } = view;
    const y = view.groundAt(walker.x, 0);
    const goal = view.groundAt(horizon.center, 0) * 0.7 + y * 0.3 + EYE_ABOVE_GROUND;
    this.eyeY = Number.isNaN(this.eyeY) || view.grey > 0.98 ? goal : lerp(this.eyeY, goal, easing(1.8, dt));
    this.tremor = Math.max(0, this.tremor - dt * 1.4);
    const shake = this.tremor * this.tremor * 0.16;

    this.shared.update(view, this.eyeY);
    const burning = this.walker.update(view, walker.x, y, dt);
    const drained = this.hush.update(view, dt);
    const { uHush, uLantern, uEdge, uFlame } = this.shared.all;
    uHush.value.set(this.hush.group.position.x, drained, view.grey, 0);
    uLantern.value.set(this.walker.lantern.x, this.walker.lantern.y, 4.4 + burning * 1.8, burning * (1 - view.grey));
    uFlame.value.set(...rgb(WALKER.flame));
    const making = view.will && Math.abs(walker.speed) > 0.5 ? 1 : 0;
    uEdge.value.x = walker.speed < 0 ? view.field.lo + 1.5 : view.field.hi - 1.5;
    uEdge.value.y = lerp(uEdge.value.y, making, easing(4, dt));

    this.backdrop.update(view, this.aspect);
    this.meadow.update(view, walker.x);
    this.sprites.update(view, walker.x);
    this.glow.position.set(this.walker.lantern.x, this.walker.lantern.y, 0.6);
    this.camera.position.set(horizon.center + Math.sin(view.time * 61) * shake, this.eyeY + Math.cos(view.time * 53) * shake, DEPTH);
    this.renderer.render(this.scene, this.camera);
    this.easeOff(dt);
  }

  /** If the device can't keep up, trade sharpness for smoothness, once every couple of seconds at most. */
  private easeOff(dt: number): void {
    this.slowness = lerp(this.slowness, dt > 1 / 27 ? 1 : 0, 0.02);
    if (this.slowness < 0.75 || this.sharpness <= 0.8) return;
    this.slowness = 0;
    this.sharpness = Math.max(0.8, this.sharpness * 0.8);
    this.resize();
  }

  private resize(): void {
    const width = Math.max(1, this.canvas.clientWidth);
    const height = Math.max(1, this.canvas.clientHeight);
    this.aspect = width / height;
    const halfHeight = Math.min(Math.max(HALF_HEIGHT, NARROWEST / this.aspect), MAX_HALF_WIDTH / this.aspect);
    this.halfWidth = halfHeight * this.aspect;
    this.camera.fov = THREE.MathUtils.radToDeg(2 * Math.atan(halfHeight / DEPTH));
    this.camera.aspect = this.aspect;
    this.camera.updateProjectionMatrix();
    this.renderer.setPixelRatio(this.sharpness);
    this.renderer.setSize(width, height, false);
    this.motes.resize((height * this.sharpness) / (2 * halfHeight));
    for (const listener of this.listeners) listener();
  }
}
