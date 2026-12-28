import * as THREE from 'three';
import { createRandom } from '../../domain/random';
import { COMMON } from './common.glsl';
import type { SharedUniforms } from './shared';

const COUNT = 420;

const VERTEX = /* glsl */ `
${COMMON}
uniform float uPixels;
attribute vec4 seed;
varying vec4 vColour;
void main() {
  float z = mix(-18.0, 9.0, seed.z);
  float tile = 2.0 * uEye.z * (uEye.w - z) / uEye.w + 4.0;
  // Decide what this mote is from where it was born, then let it move the way such things move.
  float x0 = seed.x * tile; x0 += floor((uEye.x - x0) / tile + 0.5) * tile;
  vec4 t = traits(curtain(vec3(x0, 0.0, z)));
  float snow = stop(t.z, 3.0), spore = stop(t.w, 3.0), glint = stop(t.w, 4.0), leaf = stop(t.w, 2.0);
  float pollen = 1.0 - max(max(snow, spore), max(glint, leaf));
  float kind = seed.w;
  float isSnow = step(kind, snow), isSpore = step(kind, spore) * (1.0 - isSnow), isLeaf = step(kind, leaf) * (1.0 - isSnow) * (1.0 - isSpore);
  float isGlint = step(kind, glint) * (1.0 - isSnow) * (1.0 - isSpore);
  float fall = -1.5 * isSnow - 0.8 * isLeaf + 0.4 * isSpore + 0.1 * (1.0 - isSnow - isLeaf - isSpore);
  float blow = -0.9 * isSnow - 1.4 * isLeaf - 0.3;
  float x = seed.x * tile + uTime * blow * (0.6 + seed.y) + sin(uTime * 0.8 + seed.w * 40.0) * 0.5;
  x += floor((uEye.x - x) / tile + 0.5) * tile;
  float high = 15.0;
  float y = uEye.y - 5.0 + mod(seed.y * high + uTime * fall * (0.7 + 0.6 * seed.w) + sin(uTime * 0.6 + seed.x * 30.0) * 0.3, high);
  vec4 h = traits(curtain(vec3(x, 0.0, z)));
  vec3 sun = ramp(uSun, h.x);
  vec3 c = sun;
  c = mix(c, vec3(0.97, 0.99, 1.0) * mix(ramp(uTint, h.x), vec3(1.0), 0.4), isSnow);
  c = mix(c, vec3(1.0, 0.82, 0.5), isSpore);
  c = mix(c, vec3(0.86, 0.42, 0.22) * ramp(uTint, h.x), isLeaf);
  c = mix(c, vec3(0.72, 0.96, 1.0), isGlint);
  float a = 0.36 * pollen * step(kind, 0.45) + 0.85 * isSnow + 0.8 * isSpore + 0.9 * isLeaf;
  a += isGlint * 0.9 * pow(0.5 + 0.5 * sin(uTime * 3.0 + seed.w * 60.0), 6.0);
  vColour = vec4(finish(c, curtain(vec3(x, y, z))), min(a, 1.0));
  gl_Position = projectionMatrix * viewMatrix * vec4(x, y, z, 1.0);
  gl_PointSize = uPixels * (0.045 + 0.05 * seed.y + 0.05 * isLeaf + 0.03 * isSnow) * 34.0 / gl_Position.w;
}`;
const FRAGMENT = 'varying vec4 vColour; void main() { float d = length(gl_PointCoord - 0.5) * 2.0; gl_FragColor = vec4(vColour.rgb, vColour.a * smoothstep(1.0, 0.35, d)); }';

/** Pollen, snow, falling leaves, spores and glints: whatever the air carries here. */
export class Motes {
  readonly mesh: THREE.Points;
  private readonly pixels = { value: 40 };

  constructor(shared: SharedUniforms) {
    const random = createRandom(77);
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(new Float32Array(COUNT * 3), 3));
    g.setAttribute('seed', new THREE.BufferAttribute(Float32Array.from({ length: COUNT * 4 }, random), 4));
    this.mesh = new THREE.Points(g, new THREE.ShaderMaterial({ uniforms: { ...shared.all, uPixels: this.pixels }, vertexShader: VERTEX, fragmentShader: FRAGMENT, transparent: true, depthWrite: false }));
    this.mesh.frustumCulled = false;
    this.mesh.renderOrder = 20;
  }

  resize(pixelsPerUnit: number): void {
    this.pixels.value = pixelsPerUnit;
  }
}
