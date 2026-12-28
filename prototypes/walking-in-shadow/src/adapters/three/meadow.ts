import * as THREE from 'three';
import { RULES, type WalkView } from '../../application/walk';
import { createRandom } from '../../domain/random';
import { COMMON } from './common.glsl';
import type { SharedUniforms } from './shared';

const GROUND_VERTEX = /* glsl */ `
${COMMON}
uniform float uSnap;
varying vec3 vWorld;
void main() {
  vec3 w = vec3(position.x + uSnap, 0.0, position.z);
  w.y = heightAt(w.x) + rise(w.z);
  vWorld = w;
  gl_Position = projectionMatrix * viewMatrix * vec4(w, 1.0);
}`;

const GROUND_FRAGMENT = /* glsl */ `
${COMMON}
varying vec3 vWorld;
void main() {
  float fx = curtain(vWorld);
  vec4 t = traits(fx);
  float light = t.x, land = t.z;
  vec2 q = vWorld.xz;
  float patchy = fbm(q * vec2(0.22, 0.5));
  float grain = n2(q * vec2(3.0, 7.0));
  vec3 turf = mix(ramp(uRoot, t.y), ramp(uTip, t.y), 0.18 + 0.42 * patchy);
  vec3 soil = ramp(uSoil, land) * (0.82 + 0.3 * grain);

  float bare = 0.06 + 0.1 * stop(land, 1.0) + 0.52 * stop(land, 2.0) + 0.28 * stop(land, 3.0) + 0.46 * stop(land, 4.0);
  vec3 albedo = mix(turf, soil, smoothstep(0.08, -0.04, fbm(q * vec2(0.3, 0.7) + 40.0) - bare));
  float snow = stop(land, 3.0) * 0.8 * smoothstep(0.34, 0.62, fbm(q * vec2(0.16, 0.42) + 90.0));
  albedo = mix(albedo, vec3(0.93, 0.96, 1.0), snow);

  float wander = 0.16 * sin(q.x * 0.55) + 0.12 * (n1(q.x * 1.7) - 0.5);
  float path = smoothstep(1.05, 0.7, abs(q.y + wander) + 0.3 * (grain - 0.5));
  albedo = mix(albedo, mix(soil * 1.12, albedo, 0.22), path);

  float lit = 0.42 + 0.34 * patchy + 0.12 * path + 0.12 * snow;
  lit *= mix(1.0, 0.42, smoothstep(2.0, 13.0, vWorld.z));
  vec3 c = haze(illuminate(albedo, lit, light, vWorld), light, vWorld.z);
  gl_FragColor = vec4(finish(c, fx), 1.0);
}`;

const GRASS_VERTEX = /* glsl */ `
${COMMON}
uniform vec2 uTread;   // walker x, how fast
attribute vec3 seed;   // place along the tile, depth, chance
attribute vec2 nature; // height, second chance
attribute float petal; // 1 on the flower head, folded away on tufts that don't bloom
varying vec3 vColour;
void main() {
  float z = seed.y;
  float tile = 2.0 * uEye.z * (uEye.w - z) / uEye.w + 5.0;
  float px = seed.x * tile;
  float x = px + floor((uEye.x - px) / tile + 0.5) * tile;
  vec3 root = vec3(x, heightAt(x) + rise(z), z);
  float fx = curtain(root);
  vec4 t = traits(fx);
  float light = t.x, grass = t.y, land = t.z;

  float lush = 1.0 - 0.1 * stop(land, 1.0) - 0.62 * stop(land, 2.0) - 0.45 * stop(land, 3.0) - 0.5 * stop(land, 4.0);
  float clump = n2(vec2(x * 0.3, z * 0.55) + 20.0);
  float tall = nature.x * (0.45 + 0.95 * clump) * (1.0 + 0.4 * stop(grass, 1.0) + 0.2 * stop(grass, 3.0));
  tall *= smoothstep(0.0, 0.12, lush + 0.12 - nature.y);
  float wander = 0.16 * sin(x * 0.55);
  // Kept low on the path, and lower than the line of sight to it in front, so feet and trail stay visible.
  float off = z + wander;
  tall *= off < 0.0 ? mix(0.1, 1.0, smoothstep(0.75, 1.7, -off)) : mix(0.1, 1.0, smoothstep(0.7, 7.5, off));

  float bloom = step(0.945, seed.z) * smoothstep(0.75, 0.4, stop(land, 2.0));
  float up = position.y * mix(1.0, bloom, petal);
  float wind = 0.34 * sin(x * 0.32 - uTime * 1.5 + z * 0.4) + 0.16 * sin(x * 1.1 - uTime * 2.9 + seed.z * 6.0) + 0.14;
  float d = x - uTread.x;
  wind += sign(d) * exp(-d * d * 1.1 - z * z * 0.5) * (0.35 + uTread.y);
  float side = position.x * mix(1.0, bloom * mix(1.0, 0.6, smoothstep(1.0, 12.0, z)), petal);
  vec3 w = root + vec3(side + position.z * up * tall, up * tall * (1.0 - 0.18 * abs(wind) * up), 0.0);
  w.x += wind * up * up * tall * 0.6;

  vec3 tip = ramp(uTip, grass);
  vec3 albedo = mix(ramp(uRoot, grass), tip, up * (0.6 + 0.4 * nature.y));
  albedo = mix(albedo, vec3(0.94, 0.97, 1.0), stop(land, 3.0) * up * 0.45);
  albedo = mix(albedo, ramp(uFlower, grass), bloom * petal);
  float lit = max(0.95 * bloom * petal, 0.22 + 0.72 * up * (0.75 + 0.35 * clump)) * mix(1.0, 0.4, smoothstep(2.0, 13.0, z));
  vec3 c = illuminate(albedo, lit, light, w);
  c += tip * stop(grass, 4.0) * up * up * 0.34 * nightAt(light);
  vColour = finish(haze(c, light, z), fx);
  gl_Position = projectionMatrix * viewMatrix * vec4(w, 1.0);
}`;

const ROWS = [-34, -28, -22, -17, -13, -10, -7.5, -5.5, -4, -2.5, -1.5, -0.8, 0, 0.8, 1.5, 3, 5, 7.5, 11, 15, 21, 29];

const groundGeometry = (): THREE.BufferGeometry => {
  const columns = RULES.columns - 4;
  const position = new Float32Array(columns * ROWS.length * 3);
  const index: number[] = [];
  ROWS.forEach((z, r) => {
    for (let c = 0; c < columns; c++) {
      position.set([(c - (columns - 1) / 2) * RULES.columnSpacing, 0, z], (r * columns + c) * 3);
      if (r === 0 || c === 0) continue;
      const a = (r - 1) * columns + c - 1;
      index.push(a, a + columns, a + 1, a + 1, a + columns, a + columns + 1);
    }
  });
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(position, 3));
  g.setIndex(index);
  return g;
};

/** One tuft: four tapering blades. position = sideways offset, height along the blade, lean. */
const tuftGeometry = (count: number): THREE.InstancedBufferGeometry => {
  const random = createRandom(11);
  const position: number[] = [];
  const index: number[] = [];
  for (let b = 0; b < 4; b++) {
    const x = (b - 1.5) * 0.085;
    const lean = (b - 1.5) * 0.16;
    const top = [1, 0.72, 0.88, 0.6][b] ?? 1;
    const wide = 0.036;
    const base = position.length / 3;
    position.push(x - wide, 0, 0, x + wide, 0, 0, x - wide * 0.8, top * 0.55, lean * 0.6, x + wide * 0.8, top * 0.55, lean * 0.6, x, top, lean);
    index.push(base, base + 1, base + 2, base + 2, base + 1, base + 3, base + 2, base + 3, base + 4);
  }
  const blades = position.length / 3;
  for (let i = 0; i < 7; i++) {
    const a = (i / 6) * Math.PI * 2;
    position.push(i === 6 ? 0 : Math.cos(a) * 0.085, 1.04 + (i === 6 ? 0 : Math.sin(a) * 0.13), 0);
    if (i < 6) index.push(blades + 6, blades + i, blades + ((i + 1) % 6));
  }
  const g = new THREE.InstancedBufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(position, 3));
  g.setAttribute('petal', new THREE.Float32BufferAttribute(Array.from({ length: position.length / 3 }, (_, i) => (i < blades ? 0 : 1)), 1));
  g.setIndex(index);
  const seed = new Float32Array(count * 3);
  const nature = new Float32Array(count * 2);
  for (let i = 0; i < count; i++) {
    // Even across the picture and not across the ground, so near and far grass look equally thick.
    const near = 1 / 13;
    const far = 1 / 66;
    const distance = 1 / (far + (near - far) * random() ** 1.5);
    seed.set([random(), 34 - distance, random()], i * 3);
    nature.set([0.42 + 0.5 * random(), random()], i * 2);
  }
  g.setAttribute('seed', new THREE.InstancedBufferAttribute(seed, 3));
  g.setAttribute('nature', new THREE.InstancedBufferAttribute(nature, 2));
  g.instanceCount = count;
  return g;
};

/** The ground underfoot and everything that sways on it. */
export class Meadow {
  readonly group = new THREE.Group();
  private readonly snap = { value: 0 };
  private readonly tread = { value: new THREE.Vector2() };

  constructor(shared: SharedUniforms, tufts: number) {
    const ground = new THREE.Mesh(
      groundGeometry(),
      new THREE.ShaderMaterial({ uniforms: { ...shared.all, uSnap: this.snap }, vertexShader: GROUND_VERTEX, fragmentShader: GROUND_FRAGMENT, side: THREE.DoubleSide }),
    );
    const grass = new THREE.Mesh(
      tuftGeometry(tufts),
      new THREE.ShaderMaterial({
        uniforms: { ...shared.all, uTread: this.tread },
        vertexShader: GRASS_VERTEX,
        fragmentShader: 'varying vec3 vColour; void main() { gl_FragColor = vec4(vColour, 1.0); }',
        side: THREE.DoubleSide,
      }),
    );
    ground.renderOrder = -50;
    grass.renderOrder = -40;
    ground.frustumCulled = grass.frustumCulled = false;
    this.group.add(ground, grass);
  }

  update(view: WalkView, walkerX: number): void {
    this.snap.value = Math.round(view.horizon.center / RULES.columnSpacing) * RULES.columnSpacing;
    this.tread.value.set(walkerX, Math.min(1, Math.abs(view.walker.speed) / RULES.runSpeed));
  }
}
